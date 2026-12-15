using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class WorkingTreeWatcherBurstTests
{
    [Fact]
    public void IndexOrHeadReplacementMakesIndividualFileEventsUnreliableUntilTheNextBatch()
    {
        var pending = new List<WorkingTreeChangedFile>();
        var written = new WorkingTreeChangedFile { Path = "readme.txt", Status = "Modified" };
        var omit = WorkingTreeWatcherService.AccumulatePendingObservedChange(pending, false, written);
        Assert.False(omit);
        Assert.Same(written, Assert.Single(pending));

        omit = WorkingTreeWatcherService.AccumulatePendingObservedChange(pending, omit, null);
        Assert.True(omit);
        Assert.Empty(pending);
        Assert.True(WorkingTreeWatcherService.AccumulatePendingObservedChange(pending, omit, written));
        Assert.Empty(pending);

        Assert.False(WorkingTreeWatcherService.AccumulatePendingObservedChange(pending, false, written));
        Assert.Same(written, Assert.Single(pending));
    }

    [Fact]
    public void AccumulatorDropsOptimisticPayloadAfterBound()
    {
        var pending = new List<WorkingTreeChangedFile>();
        var overflowed = false;

        for (var index = 0; index < 100_000; index++)
        {
            overflowed = WorkingTreeWatcherService.AccumulatePendingObservedChange(
                pending,
                overflowed,
                new WorkingTreeChangedFile
                {
                    Path = $"file-{index:D6}.txt",
                    Status = "Deleted",
                    Group = WorkingTreeChangeGroup.Unstaged,
                });
        }

        Assert.True(overflowed);
        Assert.Empty(pending);
    }
}
