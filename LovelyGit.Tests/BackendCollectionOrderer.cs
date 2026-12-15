using LovelyGit.Tests.Git;
using Xunit.Abstractions;
using Xunit.Sdk;

[assembly: TestCollectionOrderer("LovelyGit.Tests.BackendCollectionOrderer", "LovelyGit.Tests")]

namespace LovelyGit.Tests;

public sealed class BackendCollectionOrderer : ITestCollectionOrderer
{
    public IEnumerable<ITestCollection> OrderTestCollections(IEnumerable<ITestCollection> testCollections)
    {
        // Start the longest sequential collection while the other workers are busy.
        // xUnit still isolates nonparallel collections and randomizes the remaining work.
        return new DefaultTestCollectionOrderer()
            .OrderTestCollections(testCollections)
            .OrderByDescending(collection => collection.DisplayName == GitShellIntegrationCollection.Name);
    }
}
