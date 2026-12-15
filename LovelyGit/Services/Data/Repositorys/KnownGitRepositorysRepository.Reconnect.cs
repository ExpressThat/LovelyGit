using ExpressThat.LovelyGit.Services.Data.Models;

namespace ExpressThat.LovelyGit.Services.Data.Repositorys;

public partial class KnownGitRepositorysRepository
{
    internal async Task<KnownGitRepository> ReconnectAsync(Guid id, string expectedPath, string newPath)
    {
        var oldKey = CreatePathKey(expectedPath);
        var newKey = CreatePathKey(newPath);
        if (oldKey == newKey)
        {
            throw new InvalidOperationException("This is already the saved folder. Use Try again to check it.");
        }

        var identity = await InitialIdentityAsync(newPath).ConfigureAwait(false);
        await _registrationGate.WaitAsync();
        try
        {
            RequireIdle(oldKey);
            RequireIdle(newKey);
            var current = await FindSavedEntryAsync(id)
                ?? throw MissingRepositoryException();
            if (current.Path == null || CreatePathKey(current.Path) != oldKey)
            {
                throw new InvalidOperationException("The saved path changed. Reopen the tab before reconnecting.");
            }
            if (await FindByPathKeyAsync(newKey) != null)
            {
                throw new InvalidOperationException("That folder already has a tab. Switch to its existing tab.");
            }

            if (identity == null) throw new InvalidOperationException(UnverifiedMessage);
            var oldIndex = await _appDbContext.KnownGitRepositoryPaths.FindByIdAsync(oldKey);
            var defaultName = new DirectoryInfo(current.Path).Name;
            var updated = current with
            {
                Path = newPath,
                Name = string.IsNullOrWhiteSpace(current.Name) || current.Name == defaultName
                    ? new DirectoryInfo(newPath).Name
                    : current.Name,
            };
            // Keep the ID and order entry. Commit both path keys and the saved row together.
            using var transaction = _appDbContext.BeginTransaction();
            using var retention = BLiteTransactionRetention.Track(transaction);
            await _appDbContext.KnownGitRepositorys.UpdateAsync(updated, transaction);
            if (oldIndex?.RepositoryId == id)
            {
                await _appDbContext.KnownGitRepositoryPaths.DeleteAsync(oldKey, transaction);
            }
            await _appDbContext.KnownGitRepositoryPaths.InsertAsync(
                new KnownGitRepositoryPath { Id = newKey, RepositoryId = id, CheckoutIdentity = identity }, transaction);
            await _appDbContext.SaveChangesAsync(transaction);
            return updated;
        }
        finally
        {
            _registrationGate.Release();
        }
    }
}
