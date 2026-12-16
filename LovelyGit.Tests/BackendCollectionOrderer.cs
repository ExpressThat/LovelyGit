using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;
using LovelyGit.Tests.Git.WorkingTree;
using Xunit.Abstractions;
using Xunit.Sdk;

[assembly: TestCollectionOrderer("LovelyGit.Tests.BackendCollectionOrderer", "LovelyGit.Tests")]

namespace LovelyGit.Tests;

public sealed class BackendCollectionOrderer : ITestCollectionOrderer
{
    public IEnumerable<ITestCollection> OrderTestCollections(IEnumerable<ITestCollection> testCollections)
    {
        // Overlap the longer workflows and watcher waits with other tests.
        // xUnit still isolates nonparallel collections and randomizes the remaining work.
        return new DefaultTestCollectionOrderer()
            .OrderTestCollections(testCollections)
            .OrderByDescending(collection => collection.DisplayName == GitShellIntegrationCollection.Name)
            .ThenByDescending(collection => collection.DisplayName == SavedCheckoutCollection.Name)
            .ThenByDescending(collection => collection.DisplayName == WorkingTreeLocationTests.CollectionName)
            .ThenByDescending(collection => collection.DisplayName == SavedCommandCollection.Name);
    }
}
