using ExpressThat.LovelyGit.Services.Data.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Data.Repositorys;

public partial class KnownGitRepositorysRepository
{
    private const string ReplacedMessage =
        "A different checkout is using this saved folder. Locate the original repository, " +
        "or remove this entry and open the new checkout separately.";
    private const string UnverifiedMessage =
        "LovelyGit couldn’t verify this checkout. Check that its drive and Git folders are accessible, then try again.";
    private const string ChangedMessage = "The saved path changed. Reopen the tab to check it.";

    // Recovery, listing and forgetting a tab must remain possible while its files are unavailable.
    internal ValueTask<KnownGitRepository?> FindSavedEntryAsync(Guid id) =>
        _appDbContext.KnownGitRepositorys.FindByIdAsync(id);

    private const int MaxIdentityLength = 3 * DirectoryIdentity.Width;

    private static int CaptureIdentity(GitRepositoryPaths paths, Span<char> buffer)
    {
        if (DirectoryIdentity.Read(paths.WorkTreeDirectory) is not { } root ||
            DirectoryIdentity.Read(paths.WorktreeGitDirectory) is not { } admin) return 0;
        root.Write(buffer);
        admin.Write(buffer[DirectoryIdentity.Width..]);
        if (paths.GitDirectory == paths.WorktreeGitDirectory) return 2 * DirectoryIdentity.Width;
        if (DirectoryIdentity.Read(paths.GitDirectory) is not { } common) return 0;
        common.Write(buffer[(2 * DirectoryIdentity.Width)..]);
        return MaxIdentityLength;
    }

    private static string? StoredIdentity(GitRepositoryPaths paths)
    {
        Span<char> buffer = stackalloc char[MaxIdentityLength];
        var length = CaptureIdentity(paths, buffer);
        return length == 0 ? null : new string(buffer[..length]);
    }

    private static async ValueTask<string?> InitialIdentityAsync(string path)
    {
        var (_, paths) = await RepositoryRootCheck.InspectAsync(path).ConfigureAwait(false);
        return paths == null ? null : StoredIdentity(paths) ?? throw new InvalidOperationException(UnverifiedMessage);
    }

    internal async ValueTask<string?> CheckAvailabilityAsync(KnownGitRepository saved)
    {
        var (error, paths) = await RepositoryRootCheck.InspectAsync(saved.Path).ConfigureAwait(false);
        return paths == null ? error : await BindOrCompareAsync(saved, paths).ConfigureAwait(false);
    }

    private async ValueTask<string?> BindOrCompareAsync(KnownGitRepository saved, GitRepositoryPaths paths)
    {
        var key = CreatePathKey(saved.Path);
        var row = await _appDbContext.KnownGitRepositoryPaths.FindByIdAsync(key);
        if (row?.RepositoryId != saved.Id) return ChangedMessage;
        if (row.CheckoutIdentity != null) return CompareIdentity(row.CheckoutIdentity, paths);
        var identity = StoredIdentity(paths);
        if (identity == null) return UnverifiedMessage;

        // Upgrade older tabs on their first successful open, never during bulk startup.
        // Filesystem probes run outside the registration gate.
        await _registrationGate.WaitAsync();
        try
        {
            row = await _appDbContext.KnownGitRepositoryPaths.FindByIdAsync(key);
            if (row?.RepositoryId != saved.Id) return ChangedMessage;
            if (row.CheckoutIdentity != null) return row.CheckoutIdentity == identity ? null : ReplacedMessage;
            using var transaction = _appDbContext.BeginTransaction();
            using var retention = BLiteTransactionRetention.Track(transaction);
            await _appDbContext.KnownGitRepositoryPaths.UpdateAsync(
                row with { CheckoutIdentity = identity }, transaction);
            await _appDbContext.SaveChangesAsync(transaction);
            return null;
        }
        finally
        {
            _registrationGate.Release();
        }
    }

    private async ValueTask VerifyCheckoutAsync(KnownGitRepository saved)
    {
        if (string.IsNullOrWhiteSpace(saved.Path)) return;
        var key = CreatePathKey(saved.Path);
        var row = await _appDbContext.KnownGitRepositoryPaths.FindByIdAsync(key);
        if (row?.RepositoryId != saved.Id) throw new InvalidOperationException(ChangedMessage);
        if (row.CheckoutIdentity == null)
        {
            // An older tab has no prior identity to compare. Only bind a healthy
            // checkout and leave missing-metadata diagnostics to the command.
            var (_, candidate) = await RepositoryRootCheck.InspectAsync(saved.Path).ConfigureAwait(false);
            if (candidate != null && await BindOrCompareAsync(saved, candidate).ConfigureAwait(false) is { } failure)
                throw new InvalidOperationException(failure);
            return;
        }

        string? errorMessage;
        try
        {
            var location = await GitRepositoryDiscovery.ResolveWorktreeAsync(saved.Path, CancellationToken.None)
                .ConfigureAwait(false);
            var paths = await location.ResolvePathsAsync(CancellationToken.None).ConfigureAwait(false);
            errorMessage = CompareIdentity(row.CheckoutIdentity, paths);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException
            or ArgumentException or NotSupportedException)
        {
            throw new InvalidOperationException(UnverifiedMessage, error);
        }
        if (errorMessage != null) throw new InvalidOperationException(errorMessage);
    }

    private static string? CompareIdentity(string expected, GitRepositoryPaths paths)
    {
        Span<char> buffer = stackalloc char[MaxIdentityLength];
        var length = CaptureIdentity(paths, buffer);
        if (length == 0) return UnverifiedMessage;
        return buffer[..length].SequenceEqual(expected) ? null : ReplacedMessage;
    }
}
