using System.Diagnostics;

namespace ExpressThat.LovelyGit.Services.Platform;

internal enum RepositoryTerminalPlatform
{
    Windows,
    MacOs,
    Linux,
}

internal sealed class RepositoryTerminalService
{
    private static readonly TimeSpan DefaultStartTimeout = TimeSpan.FromMilliseconds(100);
    private readonly Func<ProcessStartInfo, Process?> _startProcess;
    private readonly TimeSpan _startTimeout;

    public RepositoryTerminalService()
        : this(Process.Start, DefaultStartTimeout)
    {
    }

    internal RepositoryTerminalService(
        Func<ProcessStartInfo, Process?> startProcess,
        TimeSpan? startTimeout = null)
    {
        _startProcess = startProcess;
        _startTimeout = startTimeout ?? DefaultStartTimeout;
    }

    public async Task OpenAsync(string repositoryPath)
    {
        if (string.IsNullOrWhiteSpace(repositoryPath))
        {
            throw new ArgumentException("Repository path is required.", nameof(repositoryPath));
        }

        var fullPath = Path.GetFullPath(repositoryPath);
        if (!Directory.Exists(fullPath))
        {
            throw new DirectoryNotFoundException($"Repository folder was not found: {fullPath}");
        }

        var startTask = Task.Run(() => StartTerminal(fullPath));
        try
        {
            await startTask.WaitAsync(_startTimeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            _ = startTask.ContinueWith(
                task => _ = task.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }
    }

    private void StartTerminal(string repositoryPath)
    {
        using var process = _startProcess(CreateTerminalStartInfo(repositoryPath));
        if (process == null)
        {
            throw new InvalidOperationException("The terminal could not be started.");
        }
    }

    internal static ProcessStartInfo CreateTerminalStartInfo(string repositoryPath)
    {
        if (OperatingSystem.IsWindows())
        {
            return CreateTerminalStartInfo(repositoryPath, RepositoryTerminalPlatform.Windows);
        }

        if (OperatingSystem.IsMacOS())
        {
            return CreateTerminalStartInfo(repositoryPath, RepositoryTerminalPlatform.MacOs);
        }

        if (OperatingSystem.IsLinux())
        {
            return CreateTerminalStartInfo(repositoryPath, RepositoryTerminalPlatform.Linux);
        }

        throw new PlatformNotSupportedException("Opening a terminal is not supported on this platform.");
    }

    internal static ProcessStartInfo CreateTerminalStartInfo(
        string repositoryPath,
        RepositoryTerminalPlatform platform)
    {
        var startInfo = platform switch
        {
            RepositoryTerminalPlatform.Windows => new ProcessStartInfo("wt.exe"),
            RepositoryTerminalPlatform.MacOs => new ProcessStartInfo("open"),
            RepositoryTerminalPlatform.Linux => new ProcessStartInfo("x-terminal-emulator"),
            _ => throw new ArgumentOutOfRangeException(nameof(platform), platform, null),
        };

        startInfo.UseShellExecute = false;
        startInfo.CreateNoWindow = false;
        startInfo.WorkingDirectory = repositoryPath;
        AddPlatformArguments(startInfo, repositoryPath, platform);
        return startInfo;
    }

    private static void AddPlatformArguments(
        ProcessStartInfo startInfo,
        string repositoryPath,
        RepositoryTerminalPlatform platform)
    {
        if (platform == RepositoryTerminalPlatform.Windows)
        {
            startInfo.ArgumentList.Add("--title");
            startInfo.ArgumentList.Add("LovelyGit Terminal");
            startInfo.ArgumentList.Add("-d");
            startInfo.ArgumentList.Add(repositoryPath);
            return;
        }

        if (platform == RepositoryTerminalPlatform.MacOs)
        {
            startInfo.ArgumentList.Add("-a");
            startInfo.ArgumentList.Add("Terminal");
            startInfo.ArgumentList.Add(repositoryPath);
        }
    }
}
