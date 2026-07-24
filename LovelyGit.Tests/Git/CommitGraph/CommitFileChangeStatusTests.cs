using ExpressThat.LovelyGit.Services.Git.CommitGraph;

namespace LovelyGit.Tests.Git.CommitGraph;

public sealed class CommitFileChangeStatusTests
{
    [Theory]
    [InlineData(null, "100644", "Added")]
    [InlineData("100644", null, "Deleted")]
    [InlineData("100644", "100644", "Modified")]
    [InlineData("100644", "100755", "ModeChanged")]
    [InlineData("100644", "120000", "SymlinkChanged")]
    [InlineData("120000", "100644", "SymlinkChanged")]
    [InlineData("100644", "160000", "SubmoduleChanged")]
    [InlineData("160000", "100644", "SubmoduleChanged")]
    [InlineData("100644", "100664", "TypeChanged")]
    public void Get_DescribesGitObjectTransition(
        string? oldMode,
        string? newMode,
        string expected)
    {
        Assert.Equal(expected, CommitFileChangeStatus.Get(oldMode, newMode));
    }
}
