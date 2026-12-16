using BLite.Core.Query;
using ExpressThat.LovelyGit.Services.Data.Models;

namespace ExpressThat.LovelyGit.Services.Data.Repositorys
{
    public partial class KnownGitRepositorysRepository
    {
        internal const string MissingRepositoryMessage = "This repository is no longer in your saved list.";
        private readonly AppDbContext _appDbContext;
        private readonly KnownGitRepositoryOrderRepository _orderRepository;
        private readonly SemaphoreSlim _registrationGate = new(1, 1);

        public KnownGitRepositorysRepository(
            AppDbContext appDbContext,
            KnownGitRepositoryOrderRepository orderRepository)
        {
            _appDbContext = appDbContext;
            _orderRepository = orderRepository;
        }

        public async Task<List<KnownGitRepository>> GetAllAsync()
        {
            var repositories = await _appDbContext.KnownGitRepositorys.AsQueryable().ToListAsync();
            return await _orderRepository.ApplyOrderAsync(repositories);
        }

        public Task<KnownGitRepository> AddAsync(KnownGitRepository repository) =>
            RegisterAsync(repository.Path, repository);

        public Task<KnownGitRepository> RegisterAsync(string path) => RegisterAsync(path, null);

        private async Task<KnownGitRepository> RegisterAsync(string? path, KnownGitRepository? requested)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            var pathKey = CreatePathKey(path);
            var identity = await InitialIdentityAsync(path).ConfigureAwait(false);
            // Multiple native commands can finish together. Serialize the lookup,
            // insert and order update, including removals of that same tab.
            await _registrationGate.WaitAsync();
            try
            {
                RequireIdle(pathKey);
                var existing = await FindByPathKeyAsync(pathKey);
                if (existing != null)
                {
                    return existing;
                }

                var repository = requested ?? new KnownGitRepository
                {
                    Id = Guid.NewGuid(),
                    Name = new DirectoryInfo(path).Name,
                    Path = path,
                };
                await InsertAsync(repository, pathKey, identity);
                return repository;
            }
            finally
            {
                _registrationGate.Release();
            }
        }

        private async Task InsertAsync(KnownGitRepository repository, string pathKey, string? identity)
        {
            using var transaction = _appDbContext.BeginTransaction();
            using var transactionRetention = BLiteTransactionRetention.Track(transaction);
            await _appDbContext.KnownGitRepositorys.InsertAsync(repository, transaction);
            var pathEntry = new KnownGitRepositoryPath
            {
                Id = pathKey,
                RepositoryId = repository.Id,
                CheckoutIdentity = identity,
            };
            await _appDbContext.KnownGitRepositoryPaths.InsertAsync(pathEntry, transaction);
            await _orderRepository.AppendRepositoryAsync(repository.Id, transaction);
            await _appDbContext.SaveChangesAsync(transaction);
        }

        public async Task RemoveAsync(Guid repositoryId)
        {
            await _registrationGate.WaitAsync();
            try
            {
                if (_busyCheckouts.Count > 0 && (await FindSavedEntryAsync(repositoryId))?.Path is { } path)
                {
                    RequireIdle(CreatePathKey(path));
                }
                await RemoveCoreAsync(repositoryId);
            }
            finally
            {
                _registrationGate.Release();
            }
        }

        private async Task RemoveCoreAsync(Guid repositoryId)
        {
            var repository = await FindSavedEntryAsync(repositoryId);
            var pathKey = repository?.Path is { } path ? CreatePathKey(path) : null;
            var pathEntry = pathKey == null
                ? null
                : await _appDbContext.KnownGitRepositoryPaths.FindByIdAsync(pathKey);
            using var transaction = _appDbContext.BeginTransaction();
            using var transactionRetention = BLiteTransactionRetention.Track(transaction);
            await _appDbContext.KnownGitRepositorys.DeleteAsync(repositoryId, transaction);
            if (pathEntry?.RepositoryId == repositoryId)
            {
                await _appDbContext.KnownGitRepositoryPaths.DeleteAsync(pathKey!, transaction);
            }
            await _orderRepository.RemoveRepositoryAsync(repositoryId, transaction);
            await _appDbContext.SaveChangesAsync(transaction);
        }

        public async ValueTask<KnownGitRepository> FindByIdAsync(Guid repositoryId) =>
            await TryFindByIdAsync(repositoryId).ConfigureAwait(false) ?? throw MissingRepositoryException();

        public async ValueTask<KnownGitRepository?> TryFindByIdAsync(Guid repositoryId)
        {
            var saved = await FindSavedEntryAsync(repositoryId).ConfigureAwait(false);
            if (saved != null) await VerifyCheckoutAsync(saved).ConfigureAwait(false);
            return saved;
        }

        private static InvalidOperationException MissingRepositoryException() =>
            new(MissingRepositoryMessage);

    }
}
