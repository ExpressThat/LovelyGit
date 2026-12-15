using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace LovelyGit.Tests;

public sealed class CommitGraphFrontierTests
{
    [Fact]
    public void TryGetNextCommit_DequeuesTipWhenItHasHighestPriority()
    {
        var session = new CommitGraphTraversalSession(Guid.NewGuid());
        var active = Id("a");
        var tip = Id("b");
        session.EnqueueActiveFrontier(active, Priority(active, 1));
        session.EnqueueTipFrontier(tip, Priority(tip, 2));

        var result = CommitGraphManager.TryGetNextCommit(session, out var next);

        Assert.True(result);
        Assert.Equal(tip, next);
    }

    [Fact]
    public void TryGetNextCommit_DequeuesActiveParentWhenItHasHighestPriority()
    {
        var session = new CommitGraphTraversalSession(Guid.NewGuid());
        var active = Id("a");
        var tip = Id("f");
        session.EnqueueActiveFrontier(active, Priority(active, 3));
        session.EnqueueTipFrontier(tip, Priority(tip, 2));

        var result = CommitGraphManager.TryGetNextCommit(session, out var next);

        Assert.True(result);
        Assert.Equal(active, next);
    }

    [Fact]
    public void TryGetNextCommit_DoesNotSuppressTipsWhenManyParentsArePending()
    {
        var session = new CommitGraphTraversalSession(Guid.NewGuid());
        var tip = Id("f");
        foreach (var active in Enumerable.Range(1, 32).Select(index => Id(index.ToString("x"))))
        {
            session.EnqueueActiveFrontier(active, Priority(active, 1));
        }

        session.EnqueueTipFrontier(tip, Priority(tip, 2));

        var result = CommitGraphManager.TryGetNextCommit(session, out var next);

        Assert.True(result);
        Assert.Equal(tip, next);
    }

    [Fact]
    public void FromCommit_UsesCommitterTimeForGraphPriority()
    {
        var id = Id("a");
        var commit = new GitCommit
        {
            Hash = id,
            AuthorUnixSeconds = 1,
            CommitterUnixSeconds = 2,
        };

        var priority = CommitGraphCommitPriority.FromCommit(commit);

        Assert.Equal(2, priority.Seconds);
    }

    [Fact]
    public void PendingChildWinsHashTieAndReleasesParentAfterItsLastSibling()
    {
        var session = new CommitGraphTraversalSession(Guid.NewGuid());
        var parent = Id("a");
        var first = Id("b");
        var second = Id("f");
        var firstParents = Parents(first, parent);
        var secondParents = Parents(second, parent);
        session.EnqueueTipFrontier(parent, Priority(parent, 10));
        session.TrackParents(firstParents);
        session.EnqueueTipFrontier(first, Priority(first, 10));
        session.TrackParents(secondParents);
        session.EnqueueActiveFrontier(second, Priority(second, 10));

        Assert.True(CommitGraphManager.TryGetNextCommit(session, out var next));
        Assert.Equal(first, next);
        session.ReleaseParents(firstParents);
        Assert.Equal(2, session.PendingCount);
        Assert.True(CommitGraphManager.TryGetNextCommit(session, out next));
        Assert.Equal(second, next);
        session.ReleaseParents(secondParents);
        Assert.True(CommitGraphManager.TryGetNextCommit(session, out next));
        Assert.Equal(parent, next);
        Assert.False(CommitGraphManager.TryGetNextCommit(session, out _));
        Assert.Equal(0, session.PendingCount);
    }

    [Fact]
    public void UnreadableChildCannotStrandTheRemainingHistory()
    {
        var session = new CommitGraphTraversalSession(Guid.NewGuid());
        var parent = Id("a");
        var missing = Id("b");
        session.TrackParents(Parents(missing, parent));
        session.EnqueueActiveFrontier(parent, Priority(parent, 3));
        session.EnqueueTipFrontier(missing, Priority(missing, 1));

        Assert.True(CommitGraphManager.TryGetNextCommit(session, out var next));
        Assert.Equal(missing, next);
        // No release follows a failed object read.
        Assert.True(CommitGraphManager.TryGetNextCommit(session, out next));
        Assert.Equal(parent, next);
        Assert.False(CommitGraphManager.TryGetNextCommit(session, out _));
    }

    private static CommitGraphParentSet Parents(GitObjectId hash, GitObjectId parent)
    {
        var commit = new GitCommit { Hash = hash };
        commit.AddParentHash(parent);
        return new CommitGraphParentSet(commit, false);
    }

    private static CommitGraphCommitPriority Priority(GitObjectId id, long seconds)
    {
        return new CommitGraphCommitPriority(seconds, 1, id.Value);
    }

    private static GitObjectId Id(string prefix)
    {
        return GitObjectId.Parse(prefix.PadRight(40, '0'));
    }
}
