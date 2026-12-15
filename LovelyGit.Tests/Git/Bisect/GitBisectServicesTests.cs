using ExpressThat.LovelyGit.Services.Git.Bisect;
using ExpressThat.LovelyGit.Services.Git.Cli;

namespace LovelyGit.Tests.Git.Bisect;

[Collection(GitShellIntegrationCollection.Name)]
public sealed class GitBisectServicesTests
{
    [Fact]
    public async Task BisectWorkflow_FindsFirstBadCommitAndRestoresStartingBranch()
    {
        using var repository = BisectRepository.Create();
        var commits = repository.Commits;
        var reader = new NativeGitBisectStateReader();
        var service = CreateService(reader);

        var state = await service.ExecuteAsync(
            TestCheckout.At(repository.Path),
            GitBisectAction.Start,
            commits[0],
            CancellationToken.None);
        Assert.True(state.IsActive);
        Assert.Equal("main", state.StartingReference);

        for (var step = 0; step < 8 && state.FirstBadCommit == null; step++)
        {
            var currentIndex = commits.IndexOf(state.CurrentCommit!);
            Assert.True(currentIndex >= 0, $"Unexpected bisect commit {state.CurrentCommit}");
            state = await service.ExecuteAsync(
                TestCheckout.At(repository.Path),
                currentIndex >= 2 ? GitBisectAction.MarkBad : GitBisectAction.MarkGood,
                goodCommit: null,
                CancellationToken.None, state.StateId);
        }

        Assert.Equal(commits[2], state.FirstBadCommit);
        Assert.Equal(commits[2], state.BadCommit);
        var reset = await service.ExecuteAsync(
            TestCheckout.At(repository.Path),
            GitBisectAction.Reset,
            goodCommit: null,
            CancellationToken.None, state.StateId);
        Assert.False(reset.IsActive);
        repository.AssertOnMain();
    }

    [Fact]
    public async Task Skip_MovesToAnotherCandidateWithoutEndingSession()
    {
        using var repository = BisectRepository.Create();
        var commits = repository.Commits;
        var reader = new NativeGitBisectStateReader();
        var service = CreateService(reader);
        var started = await service.ExecuteAsync(
            TestCheckout.At(repository.Path),
            GitBisectAction.Start,
            commits[0],
            CancellationToken.None);

        var skipped = await service.ExecuteAsync(
            TestCheckout.At(repository.Path),
            GitBisectAction.Skip,
            goodCommit: null,
            CancellationToken.None, started.StateId);

        Assert.True(skipped.IsActive);
        Assert.NotEqual(started.CurrentCommit, skipped.CurrentCommit);
        await service.ExecuteAsync(
            TestCheckout.At(repository.Path),
            GitBisectAction.Reset,
            goodCommit: null,
            CancellationToken.None, skipped.StateId);
    }

    private static GitBisectCommandService CreateService(NativeGitBisectStateReader reader) =>
        new(new GitOperationService(new GitCliService()), reader);
}
