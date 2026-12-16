using ExpressThat.LovelyGit.Services.Git.CommitSearch;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using LovelyGit.Tests.Git.Branches;

namespace LovelyGit.Tests.Git.CommitSearch;

public sealed partial class CommitSearchServiceSessionTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public async Task CancelOrReplaceDuringCheckoutVerificationCannotPublishAnOldSearch(int pauseAt, bool replace)
    {
        var directory = CopyHistory("lovelygit-search-delay-");
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            using var service = new CommitSearchService();
            var id = Guid.NewGuid();
            var path = directory.FullName;
            var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(path, default);
            var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
            var checks = 0;
            async ValueTask<GitRepositoryPaths> Resolve(CancellationToken token)
            {
                if (++checks == pauseAt)
                {
                    started.SetResult(token);
                    // Simulate a filesystem lookup which cannot be interrupted.
                    await resume.Task.WaitAsync(TimeSpan.FromSeconds(10));
                }
                return paths;
            }

            var pending = service.SearchAsync(id, Resolve, "commit 1", "", "", null, null, 10, false);
            Assert.Same(started.Task, await Task.WhenAny(started.Task, pending).WaitAsync(TimeSpan.FromSeconds(5)));
            var token = await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            if (replace)
            {
                var newer = await SearchAsync(service, id, path, deep: false);
                Assert.True(newer.IsPartial);
                Assert.Equal("newest session needle", Assert.Single(newer.Results).Subject);
            }
            else
            {
                service.Cancel(id);
            }
            resume.SetResult();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
            Assert.True(token.IsCancellationRequested);
            Assert.Equal(pauseAt, checks);
            Assert.Equal(replace ? 1 : 0, service.RetainedSessionCount);
            Assert.Equal(replace, service.ExpirationScheduled);

            var retry = await SearchAsync(service, id, path, deep: true);
            Assert.Equal("newest session needle", Assert.Single(retry.Results).Subject);
            Assert.Equal(CommitCount, retry.ScannedCommitCount);
            Assert.Equal(0, service.RetainedSessionCount);
        }
        finally
        {
            resume.TrySetResult();
            TemporaryGitDirectory.Delete(directory);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecheckFailureDiscardsPartialAndCompleteResultsBeforePublication(bool deep)
    {
        var directory = CopyHistory("lovelygit-search-recheck-");
        try
        {
            using var service = new CommitSearchService();
            var id = Guid.NewGuid();
            var path = directory.FullName;
            var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(path, default);
            var checks = 0;
            ValueTask<GitRepositoryPaths> Resolve(CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                if (++checks == 1) return ValueTask.FromResult(paths);
                throw new InvalidOperationException("The saved folder moved.");
            }

            if (deep) Assert.True((await SearchAsync(service, id, path, deep: false)).IsPartial);
            var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.SearchAsync(id, Resolve, "newest session needle", "", "", null, null, 10, deep));
            Assert.Equal("The saved folder moved.", failure.Message);
            Assert.Equal(2, checks);
            Assert.Equal(0, service.RetainedSessionCount);
            Assert.False(service.ExpirationScheduled);
            Assert.Equal(CommitCount, (await SearchAsync(service, id, path, deep: true)).ScannedCommitCount);
        }
        finally
        {
            TemporaryGitDirectory.Delete(directory);
        }
    }
}
