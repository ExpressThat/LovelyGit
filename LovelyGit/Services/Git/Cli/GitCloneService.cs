using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using CliWrap;

namespace ExpressThat.LovelyGit.Services.Git.Cli;

internal sealed partial class GitCloneService
{
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _activeClones = new();
    private readonly GitCliService _gitCliService;

    public GitCloneService(GitCliService gitCliService)
    {
        _gitCliService = gitCliService;
    }

    public async Task<string> CloneAsync(
        Guid operationId,
        string remoteUrl,
        string parentPath,
        string directoryName,
        bool shallow,
        bool recurseSubmodules,
        Action<GitCloneProgress> onProgress,
        CancellationToken cancellationToken)
    {
        if (operationId == Guid.Empty)
        {
            throw new ArgumentException("OperationId is required.", nameof(operationId));
        }

        var normalizedRemote = NormalizeRemote(remoteUrl);
        var destination = new RepositoryDestination(parentPath, directoryName);
        using var cloneCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (!_activeClones.TryAdd(operationId, cloneCancellation))
        {
            throw new InvalidOperationException("A clone with this operation id is already running.");
        }

        var progress = new CloneProgressReporter(onProgress);
        try
        {
            cloneCancellation.Token.ThrowIfCancellationRequested();
            progress.Report(new GitCloneProgress("Preparing", "Preparing destination", null));
            var path = await destination.CreateAsync(async staging =>
            {
                progress.SetDestination(Path.GetFileName(staging), destination.FolderName);
                var arguments = BuildArguments(normalizedRemote, staging, shallow, recurseSubmodules);
                var command = _gitCliService
                    .CreateCommand(arguments, destination.Parent, validateExitCode: false)
                    .WithStandardOutputPipe(PipeTarget.ToDelegate(progress.ReportLine))
                    .WithStandardErrorPipe(PipeTarget.ToDelegate(progress.ReportLine));

                var result = await command.ExecuteAsync(cloneCancellation.Token).ConfigureAwait(false);
                if (result.ExitCode != 0)
                {
                    throw new InvalidOperationException(progress.FailureMessage ?? "Git clone failed.");
                }
            }, cloneCancellation.Token).ConfigureAwait(false);

            progress.Report(new GitCloneProgress("Complete", "Clone complete", 100), force: true);
            return path;
        }
        finally
        {
            _activeClones.TryRemove(
                new KeyValuePair<Guid, CancellationTokenSource>(operationId, cloneCancellation));
        }
    }

    public bool Cancel(Guid operationId)
    {
        if (!_activeClones.TryGetValue(operationId, out var cancellation))
        {
            return false;
        }

        try
        {
            cancellation.Cancel();
            return true;
        }
        catch (ObjectDisposedException)
        {
            // Completion won the race after the dictionary lookup.
            return false;
        }
    }

    private static IReadOnlyList<string> BuildArguments(
        string remoteUrl,
        string destinationPath,
        bool shallow,
        bool recurseSubmodules)
    {
        var arguments = new List<string> { "clone", "--progress" };
        if (shallow)
        {
            arguments.Add("--depth=1");
        }

        if (recurseSubmodules)
        {
            arguments.Add("--recurse-submodules");
            if (shallow)
            {
                arguments.Add("--shallow-submodules");
            }
        }

        arguments.Add("--");
        arguments.Add(remoteUrl);
        arguments.Add(destinationPath);
        return arguments;
    }

    private static string NormalizeRemote(string remoteUrl)
    {
        var normalized = remoteUrl.Trim();
        if (normalized.Length == 0)
        {
            throw new ArgumentException("Repository URL is required.", nameof(remoteUrl));
        }

        if (normalized.Length > 4096 || normalized.Any(char.IsControl))
        {
            throw new ArgumentException("Repository URL is not valid.", nameof(remoteUrl));
        }

        return normalized;
    }

    private sealed partial class CloneProgressReporter
    {
        private static readonly TimeSpan MinimumUpdateInterval = TimeSpan.FromMilliseconds(80);
        private readonly object _gate = new();
        private readonly Action<GitCloneProgress> _onProgress;
        private int _highestOverallPercent;
        private long _lastReportTimestamp;
        private string? _lastStage;
        private string? _stagingName;
        private string? _folderName;
        private string? _firstFatal;
        private string? _lastMessage;

        public CloneProgressReporter(Action<GitCloneProgress> onProgress)
        {
            _onProgress = onProgress;
        }

        public string? FailureMessage => _firstFatal ?? _lastMessage;

        public void SetDestination(string stagingName, string folderName)
        {
            _stagingName = stagingName;
            _folderName = folderName;
        }

        public void ReportLine(string line)
        {
            foreach (var segment in line.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var message = segment.StartsWith("remote: ", StringComparison.Ordinal)
                    ? segment["remote: ".Length..]
                    : segment;
                if (message.Length == 0)
                {
                    continue;
                }

                if (_stagingName != null)
                {
                    message = message.Replace(_stagingName, _folderName, StringComparison.Ordinal);
                }
                // Git often ends a multi-line failure with only a fragment of advice.
                if (segment.StartsWith("fatal:", StringComparison.OrdinalIgnoreCase))
                {
                    Interlocked.CompareExchange(ref _firstFatal, message, null);
                }
                _lastMessage = message;
                if (message.StartsWith("Total ", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var percentMatch = PercentRegex().Match(message);
                int? percent = percentMatch.Success &&
                    int.TryParse(percentMatch.Groups[1].Value, out var parsed)
                        ? Math.Clamp(parsed, 0, 100)
                        : null;
                Report(new GitCloneProgress(GetStage(message), message, percent));
            }
        }

    }

    [GeneratedRegex("([0-9]{1,3})%", RegexOptions.CultureInvariant)]
    private static partial Regex PercentRegex();
}
