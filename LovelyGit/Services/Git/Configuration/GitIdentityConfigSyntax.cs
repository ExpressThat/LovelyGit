using System.Text;

namespace ExpressThat.LovelyGit.Services.Git.Configuration;

internal enum GitIdentityConfigSection
{
    Other,
    User,
    Author,
    Include,
    IncludeIf,
    Extensions,
}

internal static class GitIdentityConfigSyntax
{
    public static bool TryReadSection(
        ReadOnlySpan<char> line,
        out GitIdentityConfigSection section,
        out string? subsection,
        out int consumed)
    {
        section = GitIdentityConfigSection.Other;
        subsection = null;
        consumed = 0;
        if (line.Length < 3 || line[0] != '[') return false;
        var close = line.IndexOf(']');
        if (close > 0 && close != line.Length - 1 && line[..close].Contains('"')) close = FindClose(line);
        if (close < 2) return false;
        consumed = close + 1;

        var content = line[1..close].Trim();
        var separator = content.IndexOfAny(' ', '\t');
        var name = separator < 0 ? content : content[..separator];
        if (separator < 0)
        {
            section = ParseSection(name);
        }
        else if (name.Equals("includeif", StringComparison.OrdinalIgnoreCase))
        {
            section = GitIdentityConfigSection.IncludeIf;
            subsection = Unquote(content[(separator + 1)..].Trim());
        }

        return true;
    }

    private static int FindClose(ReadOnlySpan<char> line)
    {
        var quoted = false;
        for (var i = 1; i < line.Length; i++)
        {
            if (line[i] == '\\') i++;
            else if (line[i] == '"') quoted = !quoted;
            else if (line[i] == ']' && !quoted) return i;
        }
        return -1;
    }

    internal static bool Continues(ReadOnlySpan<char> line, ref bool quoted)
    {
        if (!line.EndsWith("\\")) return false;
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == '\\')
            {
                if (++i == line.Length) return true;
            }
            else if (line[i] == '"') quoted = !quoted;
            else if (!quoted && line[i] is '#' or ';') break;
        }
        return false;
    }

    public static bool TryReadValue(
        ReadOnlySpan<char> line,
        out ReadOnlySpan<char> key,
        out ReadOnlySpan<char> value)
    {
        key = default;
        value = default;
        var separator = line.IndexOf('=');
        if (separator <= 0) return false;
        key = line[..separator].Trim();
        value = StripComment(line[(separator + 1)..].Trim());
        return !key.IsEmpty;
    }

    public static bool IsEnabled(ReadOnlySpan<char> value)
    {
        value = TrimQuotes(value);
        return value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("on", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("1", StringComparison.Ordinal);
    }

    public static string Unquote(ReadOnlySpan<char> value)
    {
        if (!value.ContainsAny('"', '\\'))
        {
            return value.ToString();
        }

        var builder = new StringBuilder(value.Length);
        var escaped = false;
        foreach (var character in value)
        {
            if (!escaped && character == '"') continue;
            if (!escaped && character == '\\')
            {
                escaped = true;
                continue;
            }

            builder.Append(escaped ? Unescape(character) : character);
            escaped = false;
        }

        if (escaped) builder.Append('\\');
        return builder.ToString();
    }

    private static GitIdentityConfigSection ParseSection(ReadOnlySpan<char> name)
    {
        if (name.Equals("user", StringComparison.OrdinalIgnoreCase))
            return GitIdentityConfigSection.User;
        if (name.Equals("author", StringComparison.OrdinalIgnoreCase))
            return GitIdentityConfigSection.Author;
        if (name.Equals("include", StringComparison.OrdinalIgnoreCase))
            return GitIdentityConfigSection.Include;
        if (name.Equals("extensions", StringComparison.OrdinalIgnoreCase))
            return GitIdentityConfigSection.Extensions;
        return GitIdentityConfigSection.Other;
    }

    private static ReadOnlySpan<char> StripComment(ReadOnlySpan<char> value)
    {
        var quoted = false;
        var escaped = false;
        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];
            if (escaped) escaped = false;
            else if (character == '\\') escaped = true;
            else if (character == '"') quoted = !quoted;
            else if (!quoted && character is '#' or ';')
                return value[..index].TrimEnd();
        }

        return value;
    }

    private static ReadOnlySpan<char> TrimQuotes(ReadOnlySpan<char> value) =>
        value.Length >= 2 && value[0] == '"' && value[^1] == '"'
            ? value[1..^1]
            : value;

    private static char Unescape(char value) => value switch
    {
        'n' => '\n',
        't' => '\t',
        'b' => '\b',
        _ => value,
    };
}
