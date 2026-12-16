using System.Text;
using ExpressThat.LovelyGit.Services.Diagnostics;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.Configuration;

internal sealed class GitIdentityConfigParser
{
    private const int MaximumIncludeDepth = 16;
    private readonly string _gitDirectory;
    private readonly string? _branchName;
    private readonly string? _homeDirectory;
    private readonly HashSet<string> _activeIncludes = new(StringComparer.OrdinalIgnoreCase);

    public GitIdentityConfigParser(
        string gitDirectory,
        string? branchName,
        string? homeDirectory)
    {
        _gitDirectory = gitDirectory;
        _branchName = branchName;
        _homeDirectory = homeDirectory;
    }

    public Task<bool> ReadAsync(
        string path,
        GitIdentityValueSource source,
        GitIdentityAccumulator identity,
        CancellationToken cancellationToken,
        bool detectWorktreeConfig = false) =>
        ReadAsync(path, source, identity, 0, cancellationToken, detectWorktreeConfig);

    private async Task<bool> ReadAsync(
        string path,
        GitIdentityValueSource source,
        GitIdentityAccumulator identity,
        int depth,
        CancellationToken cancellationToken,
        bool detectWorktreeConfig)
    {
        if (depth >= MaximumIncludeDepth) return false;
        var file = new FileInfo(path);
        if (!file.Exists) return false;

        var fullPath = file.FullName;
        if (!_activeIncludes.Add(fullPath)) return false;

        try
        {
            using var trace = LovelyGitTrace.Time(
                "git.identity.config", $"{source} {Path.GetFileName(fullPath)}");
            var state = new ConfigFileState(
                this, fullPath, detectWorktreeConfig);
            static void Process(ReadOnlySpan<char> line, ConfigFileState fileState) => fileState.ProcessLine(line);
            var read = file.Length >= 64 * 1024
                ? PooledTextLineReader.ReadOnWorkerAsync(fullPath, state, Process, cancellationToken)
                : PooledTextLineReader.ReadAsync(fullPath, state, Process, cancellationToken);
            await read.ConfigureAwait(false);
            await ApplyOperationsAsync(
                state.Operations, source, identity, depth, cancellationToken)
                .ConfigureAwait(false);
            return state.WorktreeConfigEnabled;
        }
        finally
        {
            _activeIncludes.Remove(fullPath);
        }
    }

    private async Task ApplyOperationsAsync(
        List<ConfigOperation> operations,
        GitIdentityValueSource source,
        GitIdentityAccumulator identity,
        int depth,
        CancellationToken cancellationToken)
    {
        foreach (var operation in operations)
        {
            switch (operation.Kind)
            {
                case ConfigOperationKind.Name:
                    identity.ApplyName(operation.Value, source, operation.Author);
                    break;
                case ConfigOperationKind.Email:
                    identity.ApplyEmail(operation.Value, source, operation.Author);
                    break;
                case ConfigOperationKind.Include:
                    await ReadAsync(
                        operation.Value, source, identity, depth + 1,
                        cancellationToken, detectWorktreeConfig: false)
                        .ConfigureAwait(false);
                    break;
            }
        }
    }

    private sealed class ConfigFileState
    {
        private readonly GitIdentityConfigParser _parser;
        private readonly string _path;
        private readonly bool _detectWorktreeConfig;
        private GitIdentityConfigSection _section;
        private string? _subsection;
        private StringBuilder? _continuation;
        private bool _quoted;

        public ConfigFileState(
            GitIdentityConfigParser parser,
            string path,
            bool detectWorktreeConfig)
        {
            _parser = parser;
            _path = path;
            _detectWorktreeConfig = detectWorktreeConfig;
        }

        public List<ConfigOperation> Operations { get; } = [];
        public bool WorktreeConfigEnabled { get; private set; }

        public void ProcessLine(ReadOnlySpan<char> rawLine)
        {
            if (!rawLine.IsEmpty && rawLine[^1] == '\\' && GitIdentityConfigSyntax.Continues(rawLine, ref _quoted))
            {
                (_continuation ??= new StringBuilder()).Append(rawLine[..^1]);
                return;
            }
            _quoted = false;
            if (_continuation != null)
            {
                _continuation.Append(rawLine);
                rawLine = _continuation.ToString();
                _continuation = null;
            }
            var line = rawLine.TrimStart();
            if (line.IsEmpty || line[0] is '#' or ';') return;
            if (line[0] != '[' && _section == GitIdentityConfigSection.Other) return;
            if (line[0] == '[' && GitIdentityConfigSyntax.TryReadSection(
                    line, out var section, out var subsection, out var consumed))
            {
                _section = section;
                _subsection = subsection;
                line = line[consumed..].TrimStart();
                if (line.IsEmpty || line[0] is '#' or ';') return;
            }

            if (_detectWorktreeConfig && _section == GitIdentityConfigSection.Extensions &&
                line.TrimEnd().Equals("worktreeconfig", StringComparison.OrdinalIgnoreCase))
            {
                WorktreeConfigEnabled = true;
                return;
            }
            if (_section == GitIdentityConfigSection.Other ||
                !GitIdentityConfigSyntax.TryReadValue(line, out var key, out var value))
            {
                return;
            }

            if (_section is GitIdentityConfigSection.User or GitIdentityConfigSection.Author)
            {
                AddIdentity(key, value);
            }
            else if (IsMatchingInclude(key))
            {
                var includePath = GitConfigConditionMatcher.ResolveIncludePath(
                    GitIdentityConfigSyntax.Unquote(value), _parser._homeDirectory, _path);
                Operations.Add(new(ConfigOperationKind.Include, includePath));
            }
            else if (_detectWorktreeConfig &&
                     _section == GitIdentityConfigSection.Extensions &&
                     key.Equals("worktreeconfig", StringComparison.OrdinalIgnoreCase))
            {
                WorktreeConfigEnabled = GitIdentityConfigSyntax.IsEnabled(value);
            }
        }

        private void AddIdentity(ReadOnlySpan<char> key, ReadOnlySpan<char> value)
        {
            var kind = key.Equals("name", StringComparison.OrdinalIgnoreCase)
                ? ConfigOperationKind.Name
                : key.Equals("email", StringComparison.OrdinalIgnoreCase)
                    ? ConfigOperationKind.Email
                    : ConfigOperationKind.None;
            if (kind != ConfigOperationKind.None)
            {
                Operations.Add(new(kind, GitIdentityConfigSyntax.Unquote(value),
                    _section == GitIdentityConfigSection.Author));
            }
        }

        private bool IsMatchingInclude(ReadOnlySpan<char> key)
        {
            if (!key.Equals("path", StringComparison.OrdinalIgnoreCase)) return false;
            if (_section == GitIdentityConfigSection.Include) return true;
            return _section == GitIdentityConfigSection.IncludeIf &&
                   _subsection is not null &&
                   GitConfigConditionMatcher.Matches(
                       _subsection, _parser._gitDirectory, _parser._branchName,
                       _parser._homeDirectory, _path);
        }
    }

    private readonly record struct ConfigOperation(ConfigOperationKind Kind, string Value, bool Author = false);

    private enum ConfigOperationKind
    {
        None,
        Name,
        Email,
        Include,
    }
}
