using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;
using LovelyGit.Tests.Git.WorkingTree;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace LovelyGit.Tests;

public sealed class BackendCollectionOrdererTests
{
    [Fact]
    public void RunnerUsesTheOrdererAndRetainsTheExclusivePerformanceCollection()
    {
        var assembly = GetType().Assembly;
        var registration = Assert.Single(assembly.CustomAttributes,
            attribute => attribute.AttributeType == typeof(TestCollectionOrdererAttribute));
        Assert.Equal(typeof(BackendCollectionOrderer).FullName, registration.ConstructorArguments[0].Value);
        Assert.Equal(assembly.GetName().Name, registration.ConstructorArguments[1].Value);
        var timing = Assert.Single(typeof(PerformanceTestCollection)
            .GetCustomAttributes(typeof(CollectionDefinitionAttribute), inherit: false));
        Assert.True(Assert.IsType<CollectionDefinitionAttribute>(timing).DisableParallelization);
    }

    [Fact]
    public void SchedulesShellFirstAndPreservesEveryOtherCollectionOnce()
    {
        var assembly = new TestAssembly(Reflector.Wrap(GetType().Assembly));
        var shell = new TestCollection(assembly, null, GitShellIntegrationCollection.Name);
        var saved = new TestCollection(assembly, null, SavedCheckoutCollection.Name);
        var commands = new TestCollection(assembly, null, SavedCommandCollection.Name);
        var watchers = new TestCollection(assembly, null, WorkingTreeLocationTests.CollectionName);
        var ordinary = new TestCollection(assembly, null, "Ordinary");
        var timing = new TestCollection(assembly, null, PerformanceTestCollection.Name);
        var orderer = new BackendCollectionOrderer();

        var ordered = orderer.OrderTestCollections([ordinary, timing, commands, watchers, saved, shell]).ToList();

        Assert.Same(shell, ordered[0]);
        Assert.Same(saved, ordered[1]);
        Assert.Same(watchers, ordered[2]);
        Assert.Same(commands, ordered[3]);
        Assert.Equal(6, ordered.Count);
        Assert.Contains(ordinary, ordered);
        Assert.Contains(timing, ordered);
    }

    [Fact]
    public void FilteredRunsWithoutTheShellCollectionDoNotGainTests()
    {
        var assembly = new TestAssembly(Reflector.Wrap(GetType().Assembly));
        var only = new TestCollection(assembly, null, "Filtered");
        var orderer = new BackendCollectionOrderer();

        Assert.Empty(orderer.OrderTestCollections(Array.Empty<ITestCollection>()));
        Assert.Same(only, Assert.Single(orderer.OrderTestCollections([only])));
    }
}
