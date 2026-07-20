using System.Diagnostics;

namespace ExpressThat.LovelyGit.Services.Platform;

internal sealed class RemoteWebLauncher
{
    private readonly Func<ProcessStartInfo, Process?> _startProcess;

    public RemoteWebLauncher()
        : this(Process.Start)
    {
    }

    internal RemoteWebLauncher(Func<ProcessStartInfo, Process?> startProcess)
    {
        _startProcess = startProcess;
    }

    public Task OpenAsync(string url)
    {
        return ExternalProcessLauncher.StartAsync(
            _startProcess,
            CreateStartInfo(url),
            "The default web browser could not be opened.");
    }

    internal static ProcessStartInfo CreateStartInfo(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("Only secure web URLs can be opened.", nameof(url));
        }

        return new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true };
    }
}
