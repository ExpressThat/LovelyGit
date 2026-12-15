using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.Cli;

namespace ExpressThat.LovelyGit.Services.Platform;

internal enum RepositoryTerminalPlatform
{
    Windows,
    MacOs,
    Linux,
}

internal sealed class RepositoryTerminalService
{
    private readonly Func<ProcessStartInfo, Process?> _startProcess;

    public RepositoryTerminalService()
        : this(Process.Start)
    {
    }

    internal RepositoryTerminalService(Func<ProcessStartInfo, Process?> startProcess)
    {
        _startProcess = startProcess;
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

        await ExternalProcessLauncher.StartAsync(
            _startProcess,
            CreateTerminalStartInfo(fullPath),
            "The terminal could not be started.").ConfigureAwait(false);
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
        GitRepositoryEnvironment.ClearInheritedPaths(startInfo.Environment);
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
