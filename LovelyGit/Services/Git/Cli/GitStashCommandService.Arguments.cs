using System.Text.RegularExpressions;

namespace ExpressThat.LovelyGit.Services.Git.Stashes;

internal sealed partial class GitStashCommandService
{
    private static bool TryGetStashIndex(string selector, out int index) =>
        int.TryParse(selector.AsSpan("stash@{".Length..^1), out index);

    private static IReadOnlyList<string> BuildCreateArguments(
        string? message,
        bool includeUntracked,
        bool hasSelectedPaths)
    {
        var arguments = new List<string>();
        if (hasSelectedPaths)
        {
            arguments.Add("--literal-pathspecs");
        }

        arguments.Add("stash");
        arguments.Add("push");
        if (includeUntracked)
        {
            arguments.Add("--include-untracked");
        }

        if (!string.IsNullOrWhiteSpace(message))
        {
            arguments.Add("--message");
            arguments.Add(message.Trim());
        }

        if (hasSelectedPaths)
        {
            arguments.Add("--pathspec-from-file=-");
            arguments.Add("--pathspec-file-nul");
        }

        return arguments;
    }

    internal static IReadOnlyList<string> BuildExistingArguments(
        string operation,
        string? selector,
        bool restoreIndex,
        bool quiet)
    {
        var normalizedSelector = selector?.Trim() ?? string.Empty;
        if (!StashSelectorRegex().IsMatch(normalizedSelector))
        {
            throw new ArgumentException("Stash selector is not valid.", nameof(selector));
        }

        var arguments = new List<string> { "stash", operation };
        if (quiet)
        {
            arguments.Add("--quiet");
        }

        if (restoreIndex)
        {
            arguments.Add("--index");
        }

        arguments.Add(normalizedSelector);
        return arguments;
    }

    [GeneratedRegex("^stash@\\{[0-9]+\\}$", RegexOptions.CultureInvariant)]
    private static partial Regex StashSelectorRegex();

    private static string NormalizeAlias(string selector) =>
        selector.Trim().Equals("stash", StringComparison.Ordinal)
            ? "stash@{0}"
            : selector;
}
