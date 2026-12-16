using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using BLite.Core.Query;
using ExpressThat.LovelyGit.Services.Data.Models.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using System.Security.Cryptography;
using System.Text;

namespace ExpressThat.LovelyGit.Services.Data.Repositorys;

internal sealed partial class CommitFileDiffCacheRepository
{
    private async Task InsertLineEntriesBatchAsync(
        IReadOnlyList<CommitFileDiffLineCacheEntry> lineEntries,
        CancellationToken cancellationToken)
    {
        using var transaction = _gitRepoCache.BeginTransaction();
        using var transactionRetention = BLiteTransactionRetention.Track(transaction);
        foreach (var lineEntry in lineEntries)
        {
            await _gitRepoCache.CommitFileDiffLines
                .InsertAsync(lineEntry, transaction, cancellationToken)
                .ConfigureAwait(false);
        }

        await _gitRepoCache.SaveChangesAsync(transaction, cancellationToken).ConfigureAwait(false);
    }

    public async Task ClearAsync(
        Guid repositoryId,
        string hash,
        CancellationToken cancellationToken)
    {
        var entries = await _gitRepoCache.CommitFileDiffs
            .AsQueryable()
            .Where(entry => entry.RepositoryId == repositoryId && entry.Hash == hash)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        using (var transaction = _gitRepoCache.BeginTransaction())
        {
            using var transactionRetention = BLiteTransactionRetention.Track(transaction);
            foreach (var entry in entries)
            {
                await _gitRepoCache.CommitFileDiffs.DeleteAsync(entry.Id, transaction, cancellationToken).ConfigureAwait(false);
            }

            await _gitRepoCache.SaveChangesAsync(transaction, cancellationToken).ConfigureAwait(false);
        }

        foreach (var entry in entries)
        {
            await DeleteLineEntriesInBatchesAsync(entry, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task RemoveAsync(CommitDiffKey key, CancellationToken cancellationToken)
    {
        var id = MakeDiffId(key);
        var gate = GetSaveGate(id);
        var enteredGate = false;
        try
        {
            await gate.Semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
            enteredGate = true;
            var entry = await _gitRepoCache.CommitFileDiffs
                .FindByIdAsync(id, cancellationToken)
                .ConfigureAwait(false);
            if (entry == null) return;

            using (var transaction = _gitRepoCache.BeginTransaction())
            {
                using var transactionRetention = BLiteTransactionRetention.Track(transaction);
                await _gitRepoCache.CommitFileDiffs
                    .DeleteAsync(id, transaction, cancellationToken)
                    .ConfigureAwait(false);
                await _gitRepoCache.SaveChangesAsync(transaction, cancellationToken).ConfigureAwait(false);
            }

            await DeleteLineEntriesInBatchesAsync(entry, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (enteredGate) gate.Semaphore.Release();
            ReleaseSaveGate(id, gate);
        }
    }

    private async Task DeleteLineEntriesInBatchesAsync(
        CommitFileDiffCacheEntry entry,
        CancellationToken cancellationToken)
    {
        await DeleteLineEntriesInBatchesAsync(entry.Id, entry.LineCount, cancellationToken).ConfigureAwait(false);
    }

    private async Task DeleteLineEntriesInBatchesAsync(
        string diffId,
        int lineCount,
        CancellationToken cancellationToken)
    {
        var lineLookupId = MakeDiffLineLookupId(diffId);
        for (var offset = 0; offset < lineCount; offset += LineTransactionBatchSize)
        {
            using var transaction = _gitRepoCache.BeginTransaction();
            using var transactionRetention = BLiteTransactionRetention.Track(transaction);
            var end = Math.Min(offset + LineTransactionBatchSize, lineCount);
            for (var index = offset; index < end; index++)
            {
                await _gitRepoCache.CommitFileDiffLines
                    .DeleteAsync(MakeLineId(lineLookupId, index), transaction, cancellationToken)
                    .ConfigureAwait(false);
            }

            await _gitRepoCache.SaveChangesAsync(transaction, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task DeleteLineEntriesInBatchesAsync(
        IReadOnlyList<CommitFileDiffLineCacheEntry> lineEntries,
        CancellationToken cancellationToken)
    {
        for (var offset = 0; offset < lineEntries.Count; offset += LineTransactionBatchSize)
        {
            using var transaction = _gitRepoCache.BeginTransaction();
            using var transactionRetention = BLiteTransactionRetention.Track(transaction);
            var end = Math.Min(offset + LineTransactionBatchSize, lineEntries.Count);
            for (var index = offset; index < end; index++)
            {
                await _gitRepoCache.CommitFileDiffLines
                    .DeleteAsync(lineEntries[index].Id, transaction, cancellationToken)
                    .ConfigureAwait(false);
            }

            await _gitRepoCache.SaveChangesAsync(transaction, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<List<CommitFileDiffLineCacheEntry>> GetLineEntriesAsync(
        CommitFileDiffCacheEntry entry,
        CancellationToken cancellationToken)
    {
        var lineEntries = new List<CommitFileDiffLineCacheEntry>(entry.LineCount);
        var lineLookupId = MakeDiffLineLookupId(entry.Id);
        for (var index = 0; index < entry.LineCount; index++)
        {
            var lineEntry = await _gitRepoCache.CommitFileDiffLines
                .FindByIdAsync(MakeLineId(lineLookupId, index), cancellationToken)
                .ConfigureAwait(false);
            if (lineEntry != null && lineEntry.DiffId == lineLookupId && lineEntry.LineIndex == index
                && lineEntry.RepositoryId == entry.RepositoryId && lineEntry.Hash == entry.Hash
                && lineEntry.Path == entry.Path && lineEntry.ViewMode == entry.ViewMode
                && lineEntry.IgnoreWhitespace == entry.IgnoreWhitespace && lineEntry.Line != null)
            {
                lineEntries.Add(lineEntry);
            }
        }

        return lineEntries;
    }

    private static string MakeDiffId(CommitDiffKey key)
    {
        // Legacy IDs could contain either a rename or a plain diff. Never
        // reuse them. Escaping keeps a colon in either Git path unambiguous.
        var oldPath = key.OldPath == null ? "" : Uri.EscapeDataString(key.OldPath);
        var path = Uri.EscapeDataString(key.Path);
        return $"v2:{key.RepositoryId:N}:{key.CommitHash}:{key.ViewMode}:{key.IgnoreWhitespace}:{oldPath}:{path}";
    }

    private static string MakeLineId(
        string diffLineLookupId,
        int index)
    {
        return string.Create(
            diffLineLookupId.Length + 9,
            (diffLineLookupId, index),
            static (destination, state) =>
            {
                state.diffLineLookupId.AsSpan().CopyTo(destination);
                destination[state.diffLineLookupId.Length] = ':';
                state.index.TryFormat(destination[(state.diffLineLookupId.Length + 1)..], out _, "D8");
            });
    }

    private static string MakeDiffLineLookupId(string diffId)
    {
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(diffId)))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

}
