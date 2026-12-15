using CliWrap;
using CliWrap.Buffered;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using LovelyGit.Tests.Git.Branches;

namespace LovelyGit.Tests.Git.WorkingTree;

[Collection(GitShellIntegrationCollection.Name)]
public sealed class WorkingTreeCommitSigningTests
{
    [Fact]
    public async Task CommitStagedChangesAsync_CreatesSshSignedCommit()
    {
        using var repository = TemporaryGitRepository.Create();
        await ConfigureSshSigningAsync(repository);
        await StageFileAsync(repository, "signed.txt", "signed content");

        await CreateService(repository).CommitStagedChangesAsync(
            TestCheckout.At(repository.Path),
            "Signed commit",
            "Signed body",
            amend: false,
            sign: true,
            CancellationToken.None);

        var commit = await GitOutputAsync(repository, "cat-file", "-p", "HEAD");
        Assert.Contains("gpgsig -----BEGIN SSH SIGNATURE-----", commit, StringComparison.Ordinal);
        Assert.Equal("2", await GitOutputAsync(repository, "rev-list", "--count", "HEAD"));
    }

    [Fact]
    public async Task CommitStagedChangesAsync_SignsAmendedCommitWithoutStagedChanges()
    {
        using var repository = TemporaryGitRepository.Create();
        await ConfigureSshSigningAsync(repository);
        var originalHead = repository.ReadDefaultBranchHead();

        await CreateService(repository).CommitStagedChangesAsync(
            TestCheckout.At(repository.Path),
            "Signed amendment",
            string.Empty,
            amend: true,
            sign: true,
            CancellationToken.None,
            originalHead, "refs/heads/master");

        var amendedHead = repository.ReadDefaultBranchHead();
        var commit = await GitOutputAsync(repository, "cat-file", "-p", "HEAD");
        Assert.NotEqual(originalHead, amendedHead);
        Assert.Contains("gpgsig -----BEGIN SSH SIGNATURE-----", commit, StringComparison.Ordinal);
        Assert.Equal("1", await GitOutputAsync(repository, "rev-list", "--count", "HEAD"));
    }

    [Fact]
    public async Task CommitStagedChangesAsync_SigningFailurePreservesStateAndAllowsUnsignedRetry()
    {
        using var repository = TemporaryGitRepository.Create();
        SetSigningKey(repository, "missing-key.pub");
        await StageFileAsync(repository, "retry.txt", "retry content");
        var head = repository.ReadDefaultBranchHead();
        var indexTree = await GitOutputAsync(repository, "write-tree");
        var status = await GitOutputAsync(repository, "status", "--porcelain=v1");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateService(repository).CommitStagedChangesAsync(
                TestCheckout.At(repository.Path),
                "Retry commit",
                string.Empty,
                amend: false,
                sign: true,
                CancellationToken.None));

        Assert.Contains("could not sign", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(head, repository.ReadDefaultBranchHead());
        Assert.Equal(indexTree, await GitOutputAsync(repository, "write-tree"));
        Assert.Equal(status, await GitOutputAsync(repository, "status", "--porcelain=v1"));

        await CreateService(repository).CommitStagedChangesAsync(
            TestCheckout.At(repository.Path),
            "Retry commit",
            string.Empty,
            amend: false,
            sign: false,
            CancellationToken.None);
        Assert.Equal("2", await GitOutputAsync(repository, "rev-list", "--count", "HEAD"));
    }

    [Fact]
    public async Task CommitStagedChangesAsync_CancelledSigningDoesNotMutateRepository()
    {
        using var repository = TemporaryGitRepository.Create();
        await StageFileAsync(repository, "cancelled.txt", "cancelled content");
        var head = repository.ReadDefaultBranchHead();
        var index = await File.ReadAllBytesAsync(Path.Combine(repository.Path, ".git", "index"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateService(repository).CommitStagedChangesAsync(
                TestCheckout.At(repository.Path),
                "Cancelled commit",
                string.Empty,
                amend: false,
                sign: true,
                cancellation.Token));

        Assert.Equal(head, repository.ReadDefaultBranchHead());
        Assert.Equal(index, await File.ReadAllBytesAsync(Path.Combine(repository.Path, ".git", "index")));
    }

    private static WorkingTreeIndexService CreateService(TemporaryGitRepository repository) =>
        new(repository.GitCliService);

    private static async Task ConfigureSshSigningAsync(TemporaryGitRepository repository)
    {
        var executableName = OperatingSystem.IsWindows() ? "ssh-keygen.exe" : "ssh-keygen";
        var sshKeygen = repository.GitCliService.Installation.PathDirectories
            .Select(directory => Path.Combine(directory, executableName))
            .FirstOrDefault(File.Exists) ?? executableName;
        var keyPath = Path.Combine(repository.Path, "signing-key");
        await global::CliWrap.Cli.Wrap(sshKeygen)
            .WithArguments(["-q", "-t", "ed25519", "-N", "", "-C", "lovelygit-test", "-f", keyPath])
            .ExecuteBufferedAsync();
        SetSigningKey(repository, "signing-key.pub");
    }

    private static void SetSigningKey(TemporaryGitRepository repository, string fileName)
    {
        var path = Path.Combine(repository.Path, fileName)
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);
        File.AppendAllText(Path.Combine(repository.Path, ".git", "config"),
            $"\n[gpg]\n\tformat = ssh\n[user]\n\tsigningkey = \"{path}\"\n");
    }

    private static async Task StageFileAsync(
        TemporaryGitRepository repository,
        string path,
        string content)
    {
        await File.WriteAllTextAsync(Path.Combine(repository.Path, path), content);
        await repository.GitCliService.ExecuteBufferedAsync(["add", path], repository.Path);
    }

    private static async Task<string> GitOutputAsync(
        TemporaryGitRepository repository,
        params string[] arguments) =>
        (await repository.GitCliService.ExecuteBufferedAsync(arguments, repository.Path))
        .StandardOutput.Trim();
}
