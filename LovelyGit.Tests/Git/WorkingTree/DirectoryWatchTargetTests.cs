using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class DirectoryWatchTargetTests(ITestOutputHelper output)
{
    private static readonly string Root = Path.GetPathRoot(Path.GetTempPath())!;

    [Fact]
    public void HealthyCheckoutOnlyChecksItsParent()
    {
        var parent = Path.Combine(Root, "team", "project");
        var directory = Path.Combine(parent, "app");
        var examined = new List<string>();
        var target = DirectoryWatchTarget.Find(directory + Path.DirectorySeparatorChar, path =>
        {
            examined.Add(path);
            return true;
        });
        Assert.Equal(parent, Assert.Single(examined));
        Assert.Equal(new DirectoryWatchTarget(parent, "app", false), target);
        Assert.Null(DirectoryWatchTarget.Find(Root, _ => throw new InvalidOperationException()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DeepMissingCheckoutBoundsTheNumberOfFilesystemCalls(bool disconnected)
    {
        var components = Enumerable.Range(1, 1024).Select(i => $"dir-{i}").ToArray();
        var parent = Path.Combine(Root, Path.Combine(components));
        var reachable = Path.Combine(Root, Path.Combine(components[..77]));
        var calls = 0;
        var target = DirectoryWatchTarget.Find(Path.Combine(parent, "selected"), path =>
        {
            calls++;
            return !disconnected && reachable.StartsWith(path, StringComparison.Ordinal);
        });

        output.WriteLine($"Disconnected={disconnected}, probes={calls}");
        if (disconnected) Assert.Null(target);
        else Assert.Equal(new DirectoryWatchTarget(reachable, "dir-78", true), target);
        Assert.InRange(calls, 1, disconnected ? 2 : 13);
    }

    [Fact]
    public void EveryMissingComponentRetainsTheExactNameEvenAtAVolumeRoot()
    {
        Verify(Root);
        if (OperatingSystem.IsWindows()) Verify(@"\\server\share");
    }

    private static void Verify(string root)
    {
        string[] names = ["ABC", "x", "deep directory with spaces", "日本語", "repo", ".git"];
        var parents = Enumerable.Range(0, names.Length)
            .Select(count => count == 0 ? root : Path.Combine(root, Path.Combine(names[..count])))
            .ToArray();
        var path = Path.Combine(root, Path.Combine(names));
        for (var index = 0; index < names.Length; index++)
        {
            var existing = parents.Take(index + 1).ToHashSet(StringComparer.Ordinal);
            var target = DirectoryWatchTarget.Find(path, existing.Contains);
            Assert.Equal(new DirectoryWatchTarget(parents[index], names[index], index != names.Length - 1), target);
        }
    }
}
