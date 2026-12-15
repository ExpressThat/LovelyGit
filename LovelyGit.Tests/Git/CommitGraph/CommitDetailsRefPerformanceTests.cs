using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using Xunit.Abstractions;

namespace LovelyGit.Tests.Git.CommitGraph;

[Collection(PerformanceTestCollection.Name)]
public sealed class CommitDetailsRefPerformanceTests(ITestOutputHelper output)
{
    private const int UnrelatedRefCount = 1_500;
    private static readonly RepositoryTemplate<GitObjectId> Template = new(
        "lovelygit-details-refs-template-",
        InitializeTemplate, prewarmCopies: 1);

    [Fact]
    public async Task RefHeavyRepository_DoesNotScanRefsForDetails()
    {
        var (directory, commitId) = Template.CreateCopy("lovelygit-details-refs-");
        try
        {
            var service = CreateService();
            var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
            var startedAt = Stopwatch.GetTimestamp();
            var details = await service.GetCommitDetailsAsync(
                Guid.NewGuid(),
                directory.FullName,
                commitId,
                CancellationToken.None);
            var elapsed = Stopwatch.GetElapsedTime(startedAt);
            var allocated = GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore;

            output.WriteLine(
                $"{UnrelatedRefCount:N0} unrelated refs: {elapsed.TotalMilliseconds:N2} ms; " +
                $"{allocated:N0} bytes");
            Assert.Equal(commitId.ToString(), details.Hash);
            Assert.True(elapsed < TimeSpan.FromMilliseconds(100));
            Assert.True(allocated < 500_000, $"Details allocated {allocated:N0} bytes.");
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(directory);
        }
    }

    private static CommitDetailsService CreateService() => new(
        (_, _, _) => Task.FromResult<CommitDetailsResponse?>(null),
        (_, _, _, _) => Task.CompletedTask,
        true);

    private static GitObjectId InitializeTemplate(DirectoryInfo directory)
    {
        var unrelated = InitializedRepositoryTemplate.CopyInto(directory);
        File.WriteAllText(Path.Combine(directory.FullName, "selected.txt"), "selected\n");
        Run(directory, ["add", "selected.txt"]);
        Run(directory, ["commit", "-m", "Selected"]);
        var selected = File.ReadAllText(Path.Combine(
            directory.FullName, ".git", "refs", "heads", "main")).Trim();
        PackedRefFixture.AddBranches(directory.FullName, unrelated, UnrelatedRefCount, "noise/ref-");

        return GitObjectId.Parse(selected, GitObjectFormat.Sha1);
    }

    private static CliWrap.Buffered.BufferedCommandResult Run(
        DirectoryInfo directory,
        IReadOnlyList<string> arguments) =>
        new GitCliService().ExecuteBufferedAsync(arguments, directory.FullName)
            .GetAwaiter().GetResult();
}
