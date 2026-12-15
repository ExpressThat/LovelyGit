using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using LovelyGit.Tests.Git.RepositoryOperations;

namespace LovelyGit.Tests.Git.WorkingTree;

[Collection(GitShellIntegrationCollection.Name)]
public sealed class ConflictExternalMergeToolServiceTests
    : IClassFixture<ConflictRepositoryFixture>
{
    private readonly ConflictRepositoryFixture _fixture;

    public ConflictExternalMergeToolServiceTests(ConflictRepositoryFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task OpenAsync_UsesConfiguredToolAndLeavesResolvedFileStaged()
    {
        using var repository = await CreateConflictAsync();
        await ConfigureToolAsync(repository, "cp \"$LOCAL\" \"$MERGED\"");

        await CreateService(repository).OpenAsync(TestCheckout.At(repository.Path), "shared.txt", CancellationToken.None);

        Assert.Equal("main", await File.ReadAllTextAsync(Path.Combine(repository.Path, "shared.txt")));
        Assert.Empty(await ReadUnmergedEntriesAsync(repository));
    }

    [Fact]
    public async Task OpenAsync_MissingConfiguredToolLeavesConflictUntouched()
    {
        using var repository = await CreateConflictAsync();
        var state = await CaptureStateAsync(repository);
        var runner = StubRunner((_, _, _, _) => Task.FromResult(
            new ConflictMergeToolResult(1, string.Empty, "merge tool is not configured")));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ConflictExternalMergeToolService(runner, repository.Git)
                .OpenAsync(TestCheckout.At(repository.Path), "shared.txt", CancellationToken.None));

        Assert.Contains("merge tool", error.Message, StringComparison.OrdinalIgnoreCase);
        await AssertStateUnchangedAsync(repository, state);
    }

    [Fact]
    public async Task OpenAsync_PreservesFileAndIndexWhenToolFails()
    {
        using var repository = await CreateConflictAsync();
        var state = await CaptureStateAsync(repository);
        var runner = StubRunner(async (snapshot, _, path, _) =>
        {
            await File.WriteAllTextAsync(Path.Combine(snapshot.WorkTreeDirectory, path), "tool mutation");
            return new ConflictMergeToolResult(7, string.Empty, "tool failed");
        });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ConflictExternalMergeToolService(runner, repository.Git)
                .OpenAsync(TestCheckout.At(repository.Path), "shared.txt", CancellationToken.None));

        Assert.Contains("tool failed", error.Message, StringComparison.OrdinalIgnoreCase);
        await AssertStateUnchangedAsync(repository, state);
    }

    [Fact]
    public async Task OpenAsync_RejectsToolThatStagesUnchangedConflictMarkers()
    {
        using var repository = await CreateConflictAsync();
        var state = await CaptureStateAsync(repository);
        var runner = StubRunner(async (snapshot, git, path, cancellationToken) =>
        {
            await repository.Git.CreateCommand(
                    ["add", "--", path], snapshot.WorkTreeDirectory,
                    environmentVariables: snapshot.EnvironmentForGit(git)).ExecuteAsync(cancellationToken);
            return new ConflictMergeToolResult(0, string.Empty, string.Empty);
        });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ConflictExternalMergeToolService(runner, repository.Git)
                .OpenAsync(TestCheckout.At(repository.Path), "shared.txt", CancellationToken.None));

        Assert.Contains("conflict markers", error.Message, StringComparison.OrdinalIgnoreCase);
        await AssertStateUnchangedAsync(repository, state);
    }

    [Fact]
    public async Task OpenAsync_CancellationAndUnsafePathDoNotMutateConflict()
    {
        using var repository = await CreateConflictAsync();
        var state = await CaptureStateAsync(repository);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateService(repository).OpenAsync(TestCheckout.At(repository.Path), "shared.txt", cancellation.Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateService(repository).OpenAsync(TestCheckout.At(repository.Path), "../outside.txt", CancellationToken.None));

        await AssertStateUnchangedAsync(repository, state);
    }

    [Fact]
    public async Task RepositoryTemplate_CopiesAreIsolated()
    {
        using var first = await CreateConflictAsync();
        using var second = await CreateConflictAsync();

        await File.WriteAllTextAsync(Path.Combine(first.Path, "shared.txt"), "changed");

        Assert.Contains("<<<<<<<", await File.ReadAllTextAsync(
            Path.Combine(second.Path, "shared.txt")));
        Assert.NotEmpty(await ReadUnmergedEntriesAsync(second));
    }

    private static ConflictExternalMergeToolService CreateService(TestRepository repository) =>
        new(repository.Git);

    private static IConflictMergeToolRunner StubRunner(
        Func<ConflictToolSnapshot, string, string, CancellationToken, Task<ConflictMergeToolResult>> run) =>
        new StubConflictMergeToolRunner(run);

    private Task<TestRepository> CreateConflictAsync() =>
        Task.FromResult(_fixture.CreateCopy());

    private static async Task ConfigureToolAsync(TestRepository repository, string command)
    {
        await File.AppendAllTextAsync(
            Path.Combine(repository.Path, ".git", "config"),
            $"\n[merge]\n\ttool = lovelygit-test\n" +
            $"[mergetool \"lovelygit-test\"]\n\tcmd = {command}\n\ttrustExitCode = true\n");
    }

    private static async Task<(byte[] File, byte[] Index)> CaptureStateAsync(
        TestRepository repository) =>
        (
            await File.ReadAllBytesAsync(Path.Combine(repository.Path, "shared.txt")),
            await File.ReadAllBytesAsync(Path.Combine(repository.Path, ".git", "index"))
        );

    private static async Task AssertStateUnchangedAsync(
        TestRepository repository,
        (byte[] File, byte[] Index) state)
    {
        Assert.Equal(state.File, await File.ReadAllBytesAsync(Path.Combine(repository.Path, "shared.txt")));
        Assert.Equal(state.Index, await File.ReadAllBytesAsync(Path.Combine(repository.Path, ".git", "index")));
    }

    private static async Task<IReadOnlyList<GitIndexEntry>> ReadUnmergedEntriesAsync(
        TestRepository repository) =>
        (await new GitIndexReader().ReadEntriesForPathAsync(
            Path.Combine(repository.Path, ".git"),
            GitObjectFormat.Sha1,
            "shared.txt",
            CancellationToken.None)).Where(entry => entry.Stage != 0).ToArray();

    private sealed class StubConflictMergeToolRunner(
        Func<ConflictToolSnapshot, string, string, CancellationToken, Task<ConflictMergeToolResult>> run)
        : IConflictMergeToolRunner
    {
        public Task<ConflictMergeToolResult> RunAsync(
            ConflictToolSnapshot snapshot,
            string gitDirectory,
            string path,
            CancellationToken cancellationToken) => run(snapshot, gitDirectory, path, cancellationToken);
    }

}
