using System.Reflection;
using ExpressThat.LovelyGit.Services.Git.CommitSearch;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace LovelyGit.Tests.Git.CommitSearch;

public sealed class NativeCommitSearchAllocationShapeTests
{
    [Fact]
    public void SearchHotPath_KeepsSynchronousResultsAllocationFree()
    {
        var readHeader = typeof(LovelyGitRepository).GetMethod(
            nameof(LovelyGitRepository.GetCommitSearchHeaderAsync));
        var scanNext = typeof(NativeCommitSearchSession).GetMethod(
            "ScanNextAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.True(typeof(GitObjectData).IsValueType);
        Assert.Equal(typeof(ValueTask<GitCommitSearchHeader>), readHeader!.ReturnType);
        Assert.Equal(typeof(ValueTask), scanNext!.ReturnType);
    }
}
