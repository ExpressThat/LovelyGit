using System.Diagnostics;

namespace ExpressThat.LovelyGit.Services.Platform;

internal static class ExternalProcessLauncher
{
    private static readonly TimeSpan ObservationTimeout = TimeSpan.FromMilliseconds(100);

    public static async Task StartAsync(
        Func<ProcessStartInfo, Process?> startProcess,
        ProcessStartInfo startInfo,
        string failureMessage)
    {
        var startTask = Task.Run(() => Start(startProcess, startInfo, failureMessage));
        try
        {
            await startTask.WaitAsync(ObservationTimeout).ConfigureAwait(false);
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

    private static void Start(
        Func<ProcessStartInfo, Process?> startProcess,
        ProcessStartInfo startInfo,
        string failureMessage)
    {
        using var process = startProcess(startInfo);
        if (process == null)
        {
            throw new InvalidOperationException(failureMessage);
        }
    }
}
