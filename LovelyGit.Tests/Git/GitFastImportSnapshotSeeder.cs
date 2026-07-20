using System.Text;
using CliWrap;
using CliWrap.Buffered;
using ExpressThat.LovelyGit.Services.Git.Cli;

namespace LovelyGit.Tests.Git;

internal static class GitFastImportSnapshotSeeder
{
    private const string Identity =
        "LovelyGit Test <lovelygit@example.invalid> 1704067200 +0000";

    public static async Task<string> SeedCommitAsync(
        string repositoryPath,
        string reference,
        string baseHash,
        string message,
        IReadOnlyList<GitTestFile> files,
        IReadOnlyList<GitTestGitlink>? gitlinks = null,
        CancellationToken cancellationToken = default)
    {
        var import = new StringBuilder()
            .Append("commit ").Append(reference)
            .Append("\nmark :1\nauthor ").Append(Identity)
            .Append("\ncommitter ").Append(Identity)
            .Append("\ndata ").Append(Encoding.UTF8.GetByteCount(message))
            .Append('\n').Append(message)
            .Append("\nfrom ").Append(baseHash).Append('\n');
        foreach (var file in files)
        {
            import.Append("M 100644 inline ").Append(file.Path)
                .Append("\ndata ").Append(Encoding.UTF8.GetByteCount(file.Content))
                .Append('\n').Append(file.Content).Append('\n');
        }
        if (gitlinks != null)
        {
            foreach (var gitlink in gitlinks)
            {
                import.Append("M 160000 ").Append(gitlink.CommitHash)
                    .Append(' ').Append(gitlink.Path).Append('\n');
            }
        }
        import.Append("\nget-mark :1\ndone\n");
        var result = await new GitCliService()
            .CreateCommand(["fast-import", "--quiet"], repositoryPath)
            .WithStandardInputPipe(PipeSource.FromString(import.ToString(), Encoding.UTF8))
            .ExecuteBufferedAsync(cancellationToken)
            .ConfigureAwait(false);
        return result.StandardOutput.Trim();
    }

    public static Task SeedDivergentFileBranchesAsync(
        string repositoryPath,
        string baseHash,
        string path,
        string baseContent,
        string currentContent,
        string incomingContent,
        CancellationToken cancellationToken = default)
    {
        var import = new StringBuilder();
        AppendFileCommit(import, "refs/heads/master", 1, baseHash, path, baseContent);
        AppendFileCommit(import, "refs/heads/incoming", 2, ":1", path, incomingContent);
        AppendFileCommit(import, "refs/heads/current", 3, ":1", path, currentContent);
        import.Append("done\n");
        return new GitCliService()
            .CreateCommand(["fast-import", "--quiet"], repositoryPath)
            .WithStandardInputPipe(PipeSource.FromString(import.ToString(), Encoding.UTF8))
            .ExecuteAsync(cancellationToken);
    }

    public static Task SeedDivergentFileChangesAsync(
        string repositoryPath,
        string baseHash,
        string path,
        string currentContent,
        string incomingContent,
        CancellationToken cancellationToken = default)
    {
        var import = new StringBuilder();
        AppendFileCommit(import, "refs/heads/conflict", 1, baseHash, path, incomingContent);
        AppendFileCommit(import, "refs/heads/main", 2, baseHash, path, currentContent);
        import.Append("done\n");
        return new GitCliService()
            .CreateCommand(["fast-import", "--quiet"], repositoryPath)
            .WithStandardInputPipe(PipeSource.FromString(import.ToString(), Encoding.UTF8))
            .ExecuteAsync(cancellationToken);
    }

    public static async Task<IReadOnlyList<string>> SeedIndependentFileCommitsAsync(
        string repositoryPath,
        string baseHash,
        IReadOnlyList<GitTestFile> files,
        CancellationToken cancellationToken = default)
    {
        var import = new StringBuilder();
        for (var index = 0; index < files.Count; index++)
        {
            var mark = index + 1;
            var file = files[index];
            AppendFileCommit(
                import,
                $"refs/lovelygit-fixtures/{mark}",
                mark,
                baseHash,
                file.Path,
                file.Content);
            import.Append("get-mark :").Append(mark).Append('\n');
        }
        import.Append("done\n");
        var result = await new GitCliService()
            .CreateCommand(["fast-import", "--quiet"], repositoryPath)
            .WithStandardInputPipe(PipeSource.FromString(import.ToString(), Encoding.UTF8))
            .ExecuteBufferedAsync(cancellationToken)
            .ConfigureAwait(false);
        return result.StandardOutput.Split(
            ['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
    }

    public static async Task<IReadOnlyList<string>> SeedMergeFileHistoryAsync(
        string repositoryPath,
        string baseHash,
        string path,
        IReadOnlyList<string> contents,
        CancellationToken cancellationToken = default)
    {
        if (contents.Count != 4)
        {
            throw new ArgumentException("A merge fixture requires four snapshots.", nameof(contents));
        }
        var import = new StringBuilder();
        AppendFileCommit(import, "refs/heads/master", 1, baseHash, path, contents[0]);
        AppendFileCommit(import, "refs/heads/feature-blame", 2, ":1", path, contents[1]);
        AppendFileCommit(import, "refs/heads/master", 3, ":1", path, contents[2]);
        AppendMergeFileCommit(import, path, contents[3]);
        for (var mark = 1; mark <= 4; mark++)
        {
            import.Append("get-mark :").Append(mark).Append('\n');
        }
        import.Append("done\n");
        var result = await new GitCliService()
            .CreateCommand(["fast-import", "--quiet"], repositoryPath)
            .WithStandardInputPipe(PipeSource.FromString(import.ToString(), Encoding.UTF8))
            .ExecuteBufferedAsync(cancellationToken)
            .ConfigureAwait(false);
        return result.StandardOutput.Split(
            ['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
    }

    private static void AppendFileCommit(
        StringBuilder import,
        string reference,
        int mark,
        string parent,
        string path,
        string content)
    {
        var message = $"Fixture {mark}";
        import.Append("commit ").Append(reference)
            .Append("\nmark :").Append(mark)
            .Append("\nauthor ").Append(Identity)
            .Append("\ncommitter ").Append(Identity)
            .Append("\ndata ").Append(Encoding.UTF8.GetByteCount(message))
            .Append('\n').Append(message)
            .Append("\nfrom ").Append(parent)
            .Append("\nM 100644 inline ").Append(path)
            .Append("\ndata ").Append(Encoding.UTF8.GetByteCount(content))
            .Append('\n').Append(content).Append("\n\n");
    }

    private static void AppendMergeFileCommit(
        StringBuilder import,
        string path,
        string content)
    {
        const string message = "Merge feature";
        import.Append("commit refs/heads/master\nmark :4\nauthor ").Append(Identity)
            .Append("\ncommitter ").Append(Identity)
            .Append("\ndata ").Append(Encoding.UTF8.GetByteCount(message))
            .Append('\n').Append(message)
            .Append("\nfrom :3\nmerge :2\nM 100644 inline ").Append(path)
            .Append("\ndata ").Append(Encoding.UTF8.GetByteCount(content))
            .Append('\n').Append(content).Append("\n\n");
    }
}

internal readonly record struct GitTestFile(string Path, string Content);
internal readonly record struct GitTestGitlink(string Path, string CommitHash);
