using System.Globalization;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

internal static class GitStashReader
{
    public static async Task<IReadOnlyList<GitStashEntry>> ReadAsync(
        string gitDirectory,
        GitObjectFormat objectFormat,
        CancellationToken cancellationToken)
    {
        var logPath = Path.Combine(gitDirectory, "logs", "refs", "stash");
        if (!File.Exists(logPath))
        {
            return Array.Empty<GitStashEntry>();
        }

        var file = new FileInfo(logPath);
        var estimatedCount = (int)Math.Min(file.Length / 128 + 1, 1_000_000);
        var entries = new List<GitStashEntry>(estimatedCount);
        await ReadEntriesAsync(logPath, objectFormat, entries, cancellationToken)
            .ConfigureAwait(false);
        entries.Reverse();
        for (var index = 0; index < entries.Count; index++)
        {
            entries[index] = entries[index] with { Selector = $"stash@{{{index}}}" };
        }

        return entries;
    }

    private static Task ReadEntriesAsync(
        string path,
        GitObjectFormat objectFormat,
        List<GitStashEntry> entries,
        CancellationToken cancellationToken) =>
        PooledTextLineReader.ReadOnWorkerAsync(
            path,
            (objectFormat, entries),
            static (line, state) =>
            {
                if (TryParse(line, state.objectFormat, out var entry)) state.entries.Add(entry);
            },
            cancellationToken,
            bufferSize: 64 * 1024);

    private static bool TryParse(
        ReadOnlySpan<char> line,
        GitObjectFormat objectFormat,
        out GitStashEntry entry)
    {
        entry = default;
        var firstSpace = line.IndexOf(' ');
        if (firstSpace < 0)
        {
            return false;
        }

        var afterOldHash = line[(firstSpace + 1)..];
        var secondSpace = afterOldHash.IndexOf(' ');
        if (secondSpace < 0 ||
            !GitObjectId.TryParse(afterOldHash[..secondSpace], objectFormat, out var target))
        {
            return false;
        }

        var metadataAndMessage = afterOldHash[(secondSpace + 1)..];
        var messageSeparator = metadataAndMessage.IndexOf('\t');
        var metadata = messageSeparator >= 0
            ? metadataAndMessage[..messageSeparator]
            : metadataAndMessage;
        var message = messageSeparator >= 0
            ? metadataAndMessage[(messageSeparator + 1)..].Trim().ToString()
            : string.Empty;

        var timezoneSeparator = metadata.LastIndexOf(' ');
        var timestampEnd = timezoneSeparator > 0 ? timezoneSeparator : metadata.Length;
        var timestampStart = metadata[..timestampEnd].LastIndexOf(' ');
        long? createdAtUnixSeconds = null;
        if (timestampStart >= 0 &&
            long.TryParse(
                metadata[(timestampStart + 1)..timestampEnd],
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var unixSeconds))
        {
            createdAtUnixSeconds = unixSeconds;
        }

        entry = new GitStashEntry(
            string.Empty,
            target,
            message,
            createdAtUnixSeconds);
        return true;
    }
}

internal readonly record struct GitStashEntry(
    string Selector,
    GitObjectId Target,
    string Message,
    long? CreatedAtUnixSeconds);
