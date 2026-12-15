using System.Text;
using System.Text.RegularExpressions;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class GitIgnoreMatcher
{
    private sealed class GitIgnoreRule
    {
        private readonly Regex? _regex;
        private readonly string? _literal;
        private readonly string? _suffix;
        private readonly string _basePrefix;
        private readonly bool _anchored;
        private readonly bool _directoryOnly;
        private readonly StringComparison _comparison;

        private GitIgnoreRule(
            Regex? regex,
            string? literal,
            string? suffix,
            string basePrefix,
            bool anchored,
            bool isNegation,
            bool directoryOnly,
            bool ignoreCase)
        {
            _regex = regex;
            _literal = literal;
            _suffix = suffix;
            _basePrefix = basePrefix;
            _anchored = anchored;
            IsNegation = isNegation;
            _directoryOnly = directoryOnly;
            _comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        }

        public bool IsNegation { get; }

        public static GitIgnoreRule Create(string pattern, string baseDirectory, bool isNegation, bool ignoreCase)
        {
            var directoryOnly = pattern.EndsWith("/", StringComparison.Ordinal);
            pattern = pattern.TrimEnd('/');
            var anchored = pattern.StartsWith("/", StringComparison.Ordinal) ||
                pattern.Contains('/', StringComparison.Ordinal);
            pattern = pattern.TrimStart('/');
            var normalizedBase = baseDirectory.Trim('/');
            var basePrefix = normalizedBase.Length == 0 ? string.Empty : normalizedBase + "/";

            if (IsSimpleSuffixGlob(pattern))
            {
                return new GitIgnoreRule(
                    null, null, pattern[1..], basePrefix, anchored,
                    isNegation, directoryOnly, ignoreCase);
            }

            if (pattern.IndexOf('*') < 0 && pattern.IndexOf('?') < 0 &&
                pattern.IndexOf('[') < 0 && pattern.IndexOf('\\') < 0)
            {
                return new GitIgnoreRule(
                    null, pattern, null, basePrefix, anchored, isNegation, directoryOnly, ignoreCase);
            }

            var regexPattern = "\\A" + ConvertGlob(pattern) + "\\z";
            var options = RegexOptions.CultureInvariant | RegexOptions.Compiled | RegexOptions.Singleline;
            if (ignoreCase) options |= RegexOptions.IgnoreCase;
            return new GitIgnoreRule(
                new Regex(regexPattern, options, TimeSpan.FromMilliseconds(100)),
                null,
                null,
                basePrefix,
                anchored,
                isNegation,
                directoryOnly,
                ignoreCase);
        }

        public bool IsMatch(ReadOnlySpan<char> path, bool isDirectory)
        {
            if (_directoryOnly && !isDirectory) return false;
            if (_basePrefix.Length > 0)
            {
                if (!path.StartsWith(_basePrefix, _comparison)) return false;
                path = path[_basePrefix.Length..];
            }

            if (!_anchored) path = path[(path.LastIndexOf('/') + 1)..];
            if (_literal != null) return path.Equals(_literal, _comparison);
            if (_suffix != null)
                return (!_anchored || !path.Contains('/')) && path.EndsWith(_suffix, _comparison);
            return _regex!.IsMatch(path);
        }

        private static bool IsSimpleSuffixGlob(string pattern) =>
            pattern.Length > 1 && pattern[0] == '*' &&
            pattern.IndexOf('*', 1) < 0 && pattern.IndexOf('?') < 0 &&
            pattern.IndexOf('[') < 0 && pattern.IndexOf('\\') < 0 &&
            pattern.IndexOf('/') < 0;

        private static string ConvertGlob(string pattern)
        {
            var builder = new StringBuilder();
            for (var i = 0; i < pattern.Length; i++)
            {
                var c = pattern[i];
                if (c == '*')
                {
                    if (i + 1 < pattern.Length && pattern[i + 1] == '*')
                    {
                        i++;
                        if (i + 1 < pattern.Length && pattern[i + 1] == '/')
                        {
                            i++;
                            builder.Append("(?:.*/)?");
                        }
                        else
                        {
                            builder.Append(".*");
                        }
                    }
                    else
                    {
                        builder.Append("[^/]*");
                    }
                }
                else if (c == '?')
                {
                    builder.Append("[^/]");
                }
                else if (c == '[')
                {
                    var end = pattern.IndexOf(']', i + 1);
                    if (end > i)
                    {
                        if (pattern[i + 1] == '!' && end > i + 2)
                            builder.Append("[^/").Append(pattern.AsSpan(i + 2, end - i - 2)).Append(']');
                        else
                            builder.Append(pattern.AsSpan(i, end - i + 1));
                        i = end;
                    }
                    else
                    {
                        builder.Append("\\[");
                    }
                }
                else if (c == '\\' && i + 1 < pattern.Length)
                {
                    i++;
                    builder.Append(Regex.Escape(pattern[i].ToString()));
                }
                else
                {
                    builder.Append(Regex.Escape(c.ToString()));
                }
            }

            return builder.ToString();
        }
    }
}
