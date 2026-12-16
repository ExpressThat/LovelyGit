using BLite.Core.Transactions;
using ExpressThat.LovelyGit.Services.Data.Models;

namespace ExpressThat.LovelyGit.Services.Data.Repositorys
{
    public class KnownGitRepositoryOrderRepository
    {
        private const string DefaultOrderId = "default";

        private readonly AppDbContext _appDbContext;

        public KnownGitRepositoryOrderRepository(AppDbContext appDbContext)
        {
            _appDbContext = appDbContext;
        }

        public async Task<List<Guid>> GetOrderAsync()
        {
            var order = await _appDbContext.KnownGitRepositoryOrders.FindByIdAsync(DefaultOrderId);
            return order?.RepositoryIds ?? [];
        }

        internal virtual async Task WriteOrderAsync(
            KnownGitRepositoryOrder model, bool exists, ITransaction transaction)
        {
            if (!exists)
            {
                await _appDbContext.KnownGitRepositoryOrders.InsertAsync(model, transaction);
            }
            else
            {
                await _appDbContext.KnownGitRepositoryOrders.UpdateAsync(model, transaction);
            }
        }

        public async Task<List<KnownGitRepository>> ApplyOrderAsync(IReadOnlyList<KnownGitRepository> repositories)
        {
            var order = await GetOrderAsync();
            if (order.Count == 0)
            {
                return repositories.ToList();
            }

            var repositoriesById = repositories.ToDictionary(repository => repository.Id);
            var orderedRepositories = new List<KnownGitRepository>();
            var orderedIds = new HashSet<Guid>();

            foreach (var repositoryId in order)
            {
                if (repositoriesById.TryGetValue(repositoryId, out var repository) && orderedIds.Add(repositoryId))
                {
                    orderedRepositories.Add(repository);
                }
            }

            foreach (var repository in repositories)
            {
                if (orderedIds.Add(repository.Id))
                {
                    orderedRepositories.Add(repository);
                }
            }

            return orderedRepositories;
        }

        internal async Task RemoveRepositoryAsync(Guid repositoryId, ITransaction transaction)
        {
            var order = await GetOrderAsync();
            if (order.RemoveAll(id => id == repositoryId) == 0)
            {
                return;
            }

            await WriteOrderAsync(new KnownGitRepositoryOrder
            {
                Id = DefaultOrderId,
                RepositoryIds = Deduplicate(order),
            }, true, transaction);
        }

        internal async Task AppendRepositoryAsync(Guid repositoryId, ITransaction transaction)
        {
            var existing = await _appDbContext.KnownGitRepositoryOrders.FindByIdAsync(DefaultOrderId);
            var order = existing?.RepositoryIds ?? [];
            if (order.Contains(repositoryId))
            {
                return;
            }

            order.Add(repositoryId);
            await WriteOrderAsync(new KnownGitRepositoryOrder
            {
                Id = DefaultOrderId,
                RepositoryIds = Deduplicate(order),
            }, existing != null, transaction);
        }

        private static List<Guid> Deduplicate(IEnumerable<Guid> repositoryIds)
        {
            var seenRepositoryIds = new HashSet<Guid>();
            var deduplicatedRepositoryIds = new List<Guid>();

            foreach (var repositoryId in repositoryIds)
            {
                if (seenRepositoryIds.Add(repositoryId))
                {
                    deduplicatedRepositoryIds.Add(repositoryId);
                }
            }

            return deduplicatedRepositoryIds;
        }
    }
}
