using CliWrap;
using CliWrap.Buffered;
using ExpressThat.LovelyGit.Services.Git.Cli;
using System.Text;

namespace ExpressThat.LovelyGit.Services.Git.SparseCheckout;

internal sealed class GitSparseCheckoutCommandService(
    GitCliService git,
    NativeSparseCheckoutReader reader)
{
    private const int MaximumPatterns = 250_000;
    private const int MaximumPatternLength = 4_096;
    private const string RestoreCheckoutWorkerCount = "checkout.workers=6";
    internal const int MaximumPatternTextLength = 64 * 1024 * 1024;

    public async Task<SparseCheckoutState> ExecuteAsync(
        string repositoryPath,
        SparseCheckoutAction action,
        bool coneMode,
        string? patternText,
        CancellationToken cancellationToken)
    {
        var arguments = BuildArguments(action, coneMode);
        BufferedCommandResult result;
        if (action == SparseCheckoutAction.Disable)
        {
            result = await git.ExecuteBufferedAsync(
                    arguments, repositoryPath, false, cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            var normalized = NormalizePatternText(patternText, coneMode);
            result = await git.CreateCommand(arguments, repositoryPath, false)
                .WithStandardInputPipe(PipeSource.FromString(normalized, Encoding.UTF8))
                .ExecuteBufferedAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        if (result.ExitCode != 0)
        {
            var error = result.StandardError.Trim();
            if (error.Length == 0) error = result.StandardOutput.Trim();
            throw new InvalidOperationException(
                error.Length == 0 ? "Sparse checkout could not complete the operation." : error);
        }
        return await reader.ReadAsync(repositoryPath, cancellationToken).ConfigureAwait(false);
    }

    internal static string[] BuildArguments(
        SparseCheckoutAction action,
        bool coneMode)
    {
        if (action == SparseCheckoutAction.Disable)
        {
            return ["-c", RestoreCheckoutWorkerCount, "sparse-checkout", "disable"];
        }

        if (action != SparseCheckoutAction.Set)
        {
            throw new ArgumentOutOfRangeException(nameof(action));
        }

        return [
            "sparse-checkout",
            "set",
            coneMode ? "--cone" : "--no-cone",
            "--skip-checks",
            "--stdin",
        ];
    }

    internal static string NormalizePatternText(string? patternText, bool coneMode)
    {
        if (string.IsNullOrWhiteSpace(patternText) || patternText.Length > MaximumPatternTextLength)
        {
            throw new ArgumentException("The sparse-checkout specification is empty or too large.");
        }

        var normalized = patternText.Replace('\\', '/');
        var text = normalized.AsMemory();
        var capacity = Math.Min(normalized.AsSpan().Count('\n') + 1, MaximumPatterns);
        var seen = new HashSet<ReadOnlyMemory<char>>(capacity, PatternComparer.Instance);
        StringBuilder? result = null;
        foreach (var range in normalized.AsSpan().Split('\n'))
        {
            var start = range.Start.Value;
            if (start == normalized.Length) break;
            var raw = text[range];
            var pattern = raw.Trim();
            if (pattern.Length > MaximumPatternLength ||
                pattern.Span.IndexOfAny('\0', '\r') >= 0)
            {
                throw new ArgumentException("A sparse-checkout path or pattern is invalid.");
            }
            if (coneMode && !pattern.IsEmpty) pattern = ValidateConePath(pattern);
            var keep = !pattern.IsEmpty && seen.Add(pattern);
            if (seen.Count > MaximumPatterns)
            {
                throw new ArgumentException($"Choose at most {MaximumPatterns:N0} sparse paths.");
            }

            // Reuse a clean prefix until a trim, duplicate or blank line
            // makes it necessary to rebuild the output.
            if (result == null && (!keep || pattern.Length != raw.Length))
            {
                result = new StringBuilder(normalized.Length + 1);
                result.Append(normalized.AsSpan(0, start));
            }
            if (keep && result != null) result.Append(pattern.Span).Append('\n');
        }
        if (seen.Count == 0) throw new ArgumentException("Choose at least one sparse path.");
        if (result != null) return result.ToString();
        return normalized.EndsWith('\n') ? normalized : normalized + "\n";
    }

    private sealed class PatternComparer : IEqualityComparer<ReadOnlyMemory<char>>
    {
        public static readonly PatternComparer Instance = new();

        public bool Equals(ReadOnlyMemory<char> left, ReadOnlyMemory<char> right) =>
            left.Span.SequenceEqual(right.Span);

        public int GetHashCode(ReadOnlyMemory<char> value) =>
            string.GetHashCode(value.Span, StringComparison.Ordinal);
    }

    private static ReadOnlyMemory<char> ValidateConePath(ReadOnlyMemory<char> pattern)
    {
        if (Path.IsPathRooted(pattern.Span))
        {
            throw new ArgumentException("Cone-mode paths must be relative to the repository.");
        }

        pattern = pattern.Trim('/');
        if (pattern.IsEmpty || ContainsForbiddenConeSegment(pattern.Span))
        {
            throw new ArgumentException("A cone-mode sparse path is invalid.");
        }
        return pattern;
    }

    private static bool ContainsForbiddenConeSegment(ReadOnlySpan<char> pattern)
    {
        while (!pattern.IsEmpty)
        {
            var separator = pattern.IndexOf('/');
            var segment = separator < 0 ? pattern : pattern[..separator];
            if (segment.SequenceEqual("..") || segment.SequenceEqual(".git")) return true;
            if (separator < 0) break;
            pattern = pattern[(separator + 1)..];
        }
        return false;
    }
}
