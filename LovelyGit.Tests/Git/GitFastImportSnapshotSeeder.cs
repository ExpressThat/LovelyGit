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
}

internal readonly record struct GitTestFile(string Path, string Content);
internal readonly record struct GitTestGitlink(string Path, string CommitHash);
