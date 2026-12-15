using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Platform;

namespace LovelyGit.Tests.Platform;

[Collection(PerformanceTestCollection.Name)]
public sealed class RepositoryTerminalServiceTests
{
    [Theory]
    [InlineData(nameof(RepositoryTerminalPlatform.MacOs), "open")]
    [InlineData(nameof(RepositoryTerminalPlatform.Linux), "x-terminal-emulator")]
    public void CreateTerminalStartInfo_UsesPlatformTerminal(
        string platformName,
        string expectedFileName)
    {
        const string repositoryPath = "/repos/project";
        var platform = Enum.Parse<RepositoryTerminalPlatform>(platformName);

        var startInfo =
            RepositoryTerminalService.CreateTerminalStartInfo(repositoryPath, platform);

        Assert.Equal(expectedFileName, startInfo.FileName);
        Assert.Equal(repositoryPath, startInfo.WorkingDirectory);
        Assert.False(startInfo.UseShellExecute);
        Assert.False(startInfo.CreateNoWindow);
    }

    [Fact]
    public void CreateTerminalStartInfo_UsesCmdKeepOpenOnWindows()
    {
        const string repositoryPath = @"C:\repos\project";

        var startInfo = RepositoryTerminalService.CreateTerminalStartInfo(
            repositoryPath,
            RepositoryTerminalPlatform.Windows);

        Assert.Equal("wt.exe", startInfo.FileName);
        Assert.False(startInfo.UseShellExecute);
        Assert.False(startInfo.CreateNoWindow);
        Assert.Equal(repositoryPath, startInfo.WorkingDirectory);
        Assert.Equal(
            new[] { "--title", "LovelyGit Terminal", "-d", repositoryPath },
            startInfo.ArgumentList);
    }

    [Fact]
    public void CreateTerminalStartInfo_OpensTerminalAppOnMacOs()
    {
        const string repositoryPath = "/repos/project";

        var startInfo = RepositoryTerminalService.CreateTerminalStartInfo(
            repositoryPath,
            RepositoryTerminalPlatform.MacOs);

        Assert.Equal(new[] { "-a", "Terminal", repositoryPath }, startInfo.ArgumentList);
    }

    [Fact]
    public void CreateTerminalStartInfo_ReliesOnWorkingDirectoryOnLinux()
    {
        const string repositoryPath = "/repos/project";

        var startInfo = RepositoryTerminalService.CreateTerminalStartInfo(
            repositoryPath,
            RepositoryTerminalPlatform.Linux);

        Assert.Empty(startInfo.ArgumentList);
    }

    [Fact]
    public async Task OpenAsync_ImmediateFailureIsSurfacedAndCanBeRetried()
    {
        var attempts = 0;
        var service = new RepositoryTerminalService(_ =>
        {
            attempts++;
            return null;
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.OpenAsync(Path.GetTempPath()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.OpenAsync(Path.GetTempPath()));

        Assert.Equal(2, attempts);
    }

    [Fact]
    [Trait("Category", "Performance")]
    public async Task OpenAsync_SlowOperatingSystemLaunchReturnsAtObservationBudget()
    {
        using var release = new ManualResetEventSlim();
        using var finished = new ManualResetEventSlim();
        var service = new RepositoryTerminalService(
            _ =>
            {
                release.Wait();
                finished.Set();
                return new Process();
            });
        var timer = Stopwatch.StartNew();

        try
        {
            await service.OpenAsync(Path.GetTempPath());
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
    public async Task OpenAsync_InvalidPathDoesNotStartAProcess()
    {
        var invoked = false;
        var missingPath = Path.Combine(Path.GetTempPath(), $"lovelygit-missing-{Guid.NewGuid():N}");
        var service = new RepositoryTerminalService(_ =>
        {
            invoked = true;
            return new Process();
        });

        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => service.OpenAsync(missingPath));

        Assert.False(invoked);
    }

    [Fact]
    public async Task OpenAsync_DisposesTheStartedProcessHandle()
    {
        var process = new TrackingProcess();
        var service = new RepositoryTerminalService(_ => process);

        await service.OpenAsync(Path.GetTempPath());

        Assert.True(process.WasDisposed);
    }

    private sealed class TrackingProcess : Process
    {
        public bool WasDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            WasDisposed = true;
            base.Dispose(disposing);
        }
    }
}
