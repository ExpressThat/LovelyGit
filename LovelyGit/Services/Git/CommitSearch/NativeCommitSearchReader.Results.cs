using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.CommitSearch;

internal static partial class NativeCommitSearchReader
{
    private const int PreviewLength = 180;

    internal static CommitSearchResult ToResult(GitCommit commit, string query)
    {
        var subject = string.IsNullOrWhiteSpace(commit.Subject)
            ? "(no commit message)"
            : commit.Subject.Trim();
        var bodyMatchIndex = commit.Body.IndexOf(query, StringComparison.OrdinalIgnoreCase);
        var result = new CommitSearchResult
        {
            Hash = commit.Hash.Value,
            Author = string.IsNullOrWhiteSpace(commit.AuthorName) ? "unknown" : commit.AuthorName,
            Email = commit.AuthorEmail,
            Date = commit.AuthorUnixSeconds,
            Subject = subject,
            Preview = bodyMatchIndex >= 0
                ? BuildPreview(commit.Body, bodyMatchIndex, subject)
                : subject,
        };
        var refs = commit.Refs;
        for (var index = 0; index < Math.Min(4, refs.Count); index++)
        {
            result.Refs.Add(refs[index].Name);
        }
        return result;
    }

    private static string BuildPreview(string body, int matchIndex, string subject)
    {
        var start = Math.Max(0, matchIndex - (PreviewLength / 3));
        var end = start + Math.Min(PreviewLength, body.Length - start);
        // Trim cut surrogate pairs before adding the ellipses at either edge.
        if (start > 0 && char.IsLowSurrogate(body[start])) start++;
        if (end < body.Length && char.IsHighSurrogate(body[end - 1])) end--;
        var source = body.AsSpan(start, end - start).Trim();
        if (source.IsEmpty) return subject;

        Span<char> preview = stackalloc char[PreviewLength + 2];
        var written = 0;
        if (start > 0) preview[written++] = '…';
        var whitespace = false;
        foreach (var character in source)
        {
            if (char.IsWhiteSpace(character))
            {
                whitespace = true;
                continue;
            }
            if (whitespace) preview[written++] = ' ';
            whitespace = false;
            preview[written++] = character;
        }

        if (end < body.Length) preview[written++] = '…';
        var text = preview[..written];
        return text.SequenceEqual(body) ? body : new string(text);
    }

    internal readonly record struct SearchResultPriority(long Date, string Hash);

    internal sealed class SearchResultPriorityComparer : IComparer<SearchResultPriority>
    {
        public static SearchResultPriorityComparer Instance { get; } = new();

        public int Compare(SearchResultPriority left, SearchResultPriority right)
        {
            var date = left.Date.CompareTo(right.Date);
            return date != 0 ? date : string.CompareOrdinal(right.Hash, left.Hash);
        }
    }
}
