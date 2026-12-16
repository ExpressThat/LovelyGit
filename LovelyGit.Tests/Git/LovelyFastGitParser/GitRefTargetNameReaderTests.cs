using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using LovelyGit.Tests.Git.Branches;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

public sealed class GitRefTargetNameReaderTests
{
    [Theory]
    [InlineData(40, "refs/heads/z-last", "refs/heads/a-first", "a-first")]
    [InlineData(64, "refs/remotes/origin/a", "refs/heads/日本語", "日本語")]
    [InlineData(40, "refs/remotes/z/main", "refs/remotes/a/main", "a/main")]
    [InlineData(64, "refs/heads/z-local", "refs/remotes/a/main", "z-local")]
    public async Task StorageDoesNotChangeWhichIncomingNameWins(
        int width, string loose, string packed, string expected)
    {
        using var directory = TemporaryDirectory.Create("lovelygit-label-");
        var target = GitObjectId.Parse(new string('a', width));
        var file = Path.Combine(directory.Path, "packed-refs");
        var loosePath = Path.Combine(directory.Path, loose);
        Directory.CreateDirectory(Path.GetDirectoryName(loosePath)!);
        File.WriteAllText(loosePath, target.Value);
        File.WriteAllText(file, $"# pack-refs with: peeled\r\n{target.Value.ToUpperInvariant()} {packed}");
        Task<string?> Read() => GitRefTargetNameReader.FindBranchNameAsync(
            directory.Path, target.ObjectFormat, target, default);
        Assert.Equal(expected, await Read());

        // Loose refs shadow packed entries even when they now point elsewhere.
        var updated = Path.Combine(directory.Path, packed);
        Directory.CreateDirectory(Path.GetDirectoryName(updated)!);
        File.WriteAllText(updated, new string('b', width));
        Assert.Equal(loose.Split('/', 3)[2], await Read());
        File.Delete(updated);
        Assert.Equal(expected, await Read());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    public async Task HalfWrittenLocksAndInvalidPackedNamesCannotLabelAConflict(int count)
    {
        using var directory = TemporaryDirectory.Create("lovelygit-branch-label-");
        var heads = Directory.CreateDirectory(Path.Combine(directory.Path, "refs", "heads"));
        var target = GitObjectId.Parse(new string('a', 40));
        for (var index = 0; index < count; index++)
            File.WriteAllText(Path.Combine(heads.FullName, $"pending-{index}.lock"), target.Value);
        File.WriteAllLines(Path.Combine(directory.Path, "packed-refs"),
        [
            $"{target} refs/heads/../not-a-branch",
            $"{target} refs/heads/bad name",
            $"{target} refs/heads/temp.lock",
            $"{target} refs/tags/only-a-tag",
            $"^{target}",
        ]);
        Assert.Null(await GitRefTargetNameReader.FindBranchNameAsync(
            directory.Path, GitObjectFormat.Sha1, target, default));
    }

    [Fact]
    public async Task FindBranchNameAsync_PrefersLocalAndHonorsLoosePackedOverrides()
    {
        using var repository = TemporaryGitRepository.Create();
        var head = Parse(repository.HeadCommitHash);
        await RunAsync(repository, "update-ref", "refs/heads/z-feature", head.ToString());
        await RunAsync(repository, "update-ref", "refs/heads/a-feature", head.ToString());
        await RunAsync(repository, "update-ref", "refs/remotes/origin/feature", head.ToString());

        Assert.Equal(
            "a-feature",
            await GitRefTargetNameReader.FindBranchNameAsync(
                Path.Combine(repository.Path, ".git"),
                GitObjectFormat.Sha1,
                head,
                CancellationToken.None));

        await RunAsync(repository, "pack-refs", "--all", "--prune");
        await RunAsync(repository, "commit", "--allow-empty", "-m", "other");
        var other = (await repository.GitCliService.ExecuteBufferedAsync(
            ["rev-parse", "HEAD"],
            repository.Path,
            cancellationToken: CancellationToken.None)).StandardOutput.Trim();
        await RunAsync(repository, "update-ref", "refs/heads/z-feature", other);
        await RunAsync(repository, "update-ref", "refs/heads/a-feature", other);

        Assert.Equal(
            "origin/feature",
            await GitRefTargetNameReader.FindBranchNameAsync(
                Path.Combine(repository.Path, ".git"),
                GitObjectFormat.Sha1,
                head,
                CancellationToken.None));
    }

    [Fact]
    public async Task FindBranchNameAsync_HonorsCancellation()
    {
        using var repository = TemporaryGitRepository.Create();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            GitRefTargetNameReader.FindBranchNameAsync(
                Path.Combine(repository.Path, ".git"),
                GitObjectFormat.Sha1,
                Parse(repository.HeadCommitHash),
                cancellation.Token));
    }

    private static GitObjectId Parse(string value)
    {
        Assert.True(GitObjectId.TryParse(value, GitObjectFormat.Sha1, out var id));
        return id;
    }

    private static async Task RunAsync(
        TemporaryGitRepository repository,
        params string[] arguments) =>
        _ = await repository.GitCliService.ExecuteBufferedAsync(
            arguments,
            repository.Path,
            cancellationToken: CancellationToken.None);
}
