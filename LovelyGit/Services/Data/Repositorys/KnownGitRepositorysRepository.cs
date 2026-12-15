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
                await InsertAsync(repository, pathKey);
                return repository;
            }
            finally
            {
                _registrationGate.Release();
            }
        }

        private async Task InsertAsync(KnownGitRepository repository, string pathKey)
        {
            using var transaction = _appDbContext.BeginTransaction();
            using var transactionRetention = BLiteTransactionRetention.Track(transaction);
            await _appDbContext.KnownGitRepositorys.InsertAsync(repository, transaction);
            var pathEntry = new KnownGitRepositoryPath
            {
                Id = pathKey,
                RepositoryId = repository.Id,
            };
            await _appDbContext.KnownGitRepositoryPaths.InsertAsync(pathEntry, transaction);
            await _appDbContext.SaveChangesAsync(transaction);
            await _orderRepository.AppendRepositoryAsync(repository.Id);
        }

        public async Task RemoveAsync(Guid repositoryId)
        {
            await _registrationGate.WaitAsync();
            try
            {
                if (_busyCheckouts.Count > 0 && (await TryFindByIdAsync(repositoryId))?.Path is { } path)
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
            var repository = await TryFindByIdAsync(repositoryId);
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
            await _appDbContext.SaveChangesAsync(transaction);
            await _orderRepository.RemoveRepositoryAsync(repositoryId);
        }

        public ValueTask<KnownGitRepository> FindByIdAsync(Guid repositoryId)
        {
            var lookup = _appDbContext.KnownGitRepositorys.FindByIdAsync(repositoryId);
            if (!lookup.IsCompletedSuccessfully)
            {
                return CompleteLookupAsync(lookup);
            }

            return lookup.Result is { } repository
                ? new ValueTask<KnownGitRepository>(repository)
                : ValueTask.FromException<KnownGitRepository>(MissingRepositoryException());
        }

        public ValueTask<KnownGitRepository?> TryFindByIdAsync(Guid repositoryId) =>
            _appDbContext.KnownGitRepositorys.FindByIdAsync(repositoryId);

        private static async ValueTask<KnownGitRepository> CompleteLookupAsync(
            ValueTask<KnownGitRepository?> lookup) =>
            await lookup.ConfigureAwait(false) ?? throw MissingRepositoryException();

        private static InvalidOperationException MissingRepositoryException() =>
            new(MissingRepositoryMessage);

    }
}
