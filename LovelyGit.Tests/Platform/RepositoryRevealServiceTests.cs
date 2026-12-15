using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Platform;

namespace LovelyGit.Tests.Platform;

[Collection(PerformanceTestCollection.Name)]
public sealed class RepositoryRevealServiceTests
{
    [Theory]
    [InlineData(nameof(RepositoryRevealPlatform.Windows), "explorer.exe")]
    [InlineData(nameof(RepositoryRevealPlatform.MacOs), "open")]
    [InlineData(nameof(RepositoryRevealPlatform.Linux), "xdg-open")]
    public void CreateRevealStartInfo_UsesPlatformFileManager(
        string platformName,
        string expectedFileName)
    {
        const string repositoryPath = "/repos/project";
        var platform = Enum.Parse<RepositoryRevealPlatform>(platformName);

        var startInfo =
            RepositoryRevealService.CreateRevealStartInfo(repositoryPath, platform);

        Assert.Equal(expectedFileName, startInfo.FileName);
        Assert.False(startInfo.UseShellExecute);
        Assert.True(startInfo.CreateNoWindow);
        Assert.Equal(new[] { repositoryPath }, startInfo.ArgumentList);
    }

    [Fact]
    public void CreateRevealPathStartInfo_WindowsSelectsExistingFile()
    {
        var startInfo = RepositoryRevealService.CreateRevealPathStartInfo(
            @"C:\repos\project\file.txt",
            @"C:\repos\project\file.txt",
            RepositoryRevealPlatform.Windows);

        Assert.Equal("explorer.exe", startInfo.FileName);
        Assert.Equal(new[] { @"/select,C:\repos\project\file.txt" }, startInfo.ArgumentList);
    }

    [Fact]
    public void CreateRevealPathStartInfo_LinuxOpensParentDirectory()
    {
        var startInfo = RepositoryRevealService.CreateRevealPathStartInfo(
            "/repos/project/file.txt",
            "/repos/project",
            RepositoryRevealPlatform.Linux);

        Assert.Equal("xdg-open", startInfo.FileName);
        Assert.Equal(new[] { "/repos/project" }, startInfo.ArgumentList);
    }

    [Fact]
    public async Task RevealAsync_ImmediateFailureIsSurfacedAndCanBeRetried()
    {
        var attempts = 0;
        var service = new RepositoryRevealService(_ =>
        {
            attempts++;
            return null;
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RevealAsync(Path.GetTempPath()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RevealAsync(Path.GetTempPath()));

        Assert.Equal(2, attempts);
    }

    [Fact]
    [Trait("Category", "Performance")]
    public async Task RevealAsync_SlowOperatingSystemLaunchReturnsAtObservationBudget()
    {
        using var release = new ManualResetEventSlim();
        using var finished = new ManualResetEventSlim();
        var service = new RepositoryRevealService(_ =>
        {
            release.Wait();
            finished.Set();
            return new Process();
        });
        var timer = Stopwatch.StartNew();

        try
        {
            await service.RevealAsync(Path.GetTempPath());
        }
        finally
        {
            release.Set();
        }
        timer.Stop();

        Assert.True(finished.Wait(TimeSpan.FromSeconds(1)));
        Assert.InRange(timer.Elapsed, TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(500));
    }

    [Fact]
    public async Task RevealAsync_InvalidPathDoesNotStartAProcess()
    {
        var invoked = false;
        var missingPath = Path.Combine(Path.GetTempPath(), $"lovelygit-missing-{Guid.NewGuid():N}");
        var service = new RepositoryRevealService(_ =>
        {
            invoked = true;
            return new Process();
        });

        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => service.RevealAsync(missingPath));

        Assert.False(invoked);
    }
}
