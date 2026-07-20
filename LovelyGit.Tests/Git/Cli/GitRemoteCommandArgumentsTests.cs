using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;

namespace LovelyGit.Tests.Git.Cli;

public sealed class GitRemoteCommandArgumentsTests
{
    [Theory]
    [InlineData(GitPullMode.Merge, "-c", "checkout.workers=8", "pull", "--quiet")]
    [InlineData(
        GitPullMode.Rebase,
        "-c",
        "checkout.workers=8",
        "pull",
        "--quiet",
        "--rebase")]
    [InlineData(
        GitPullMode.FastForwardOnly,
        "-c",
        "checkout.workers=8",
        "pull",
        "--quiet",
        "--ff-only")]
    public void BuildPullArguments_UsesBoundedParallelCheckoutWithoutSuccessNoise(
        GitPullMode mode,
        params string[] expected)
    {
        Assert.Equal(expected, GitRemoteCommandService.BuildPullArguments(mode, null));
    }

    [Fact]
    public void BuildPullArguments_AppendsValidatedRemoteAfterOptions()
    {
        Assert.Equal(
            ["-c", "checkout.workers=8", "pull", "--quiet", "--ff-only", "origin"],
            GitRemoteCommandService.BuildPullArguments(
                GitPullMode.FastForwardOnly,
                "origin"));
    }
}
