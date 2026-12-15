using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git.RepositoryOperations;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCheckoutCollection.Name)]
public sealed class SavedConflictTests(ConflictRepositoryFixture fixture)
    : IClassFixture<ConflictRepositoryFixture>
{
    private const string Shared = "shared.txt";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailedToolCannotWriteBackToAReplacementOrRecreateMissingFolders(bool replace)
    {
        using var saved = new KnownRepositoryFixture();
        using var original = fixture.CreateCopy();
        using var other = TestRepository.Create();
        var store = saved.Repositories;
        var root = original.Path;
        var entry = await store.RegisterAsync(root);
        var parked = Path.Combine(saved.RootPath, "parked");
        var originalIndex = ReadIndex(root);
        var before = File.ReadAllText(Path.Combine(root, Shared));
        File.WriteAllText(Path.Combine(other.Path, Shared), "other draft");
        var otherIndex = ReadIndex(other.Path);
        var tool = new Runner(async (folder, path, token) =>
        {
            await File.WriteAllTextAsync(Path.Combine(folder, path), "tool output", token);
            await MoveFixtureAsync(root, parked);
            if (replace) await MoveFixtureAsync(other.Path, root);
            return new ConflictMergeToolResult(1, "", "editor failed");
        });
        try
        {
            var failure = await RunTool(saved, entry.Id, tool);
            Assert.False(failure.IsSuccess);
            Assert.Contains("editor failed", failure.ErrorMessage);
            Assert.Equal(replace, Directory.Exists(root));
            if (replace)
            {
                Assert.Equal("other draft", File.ReadAllText(Path.Combine(root, Shared)));
                Assert.Equal(otherIndex, ReadIndex(root));
            }
            Assert.Equal(before, File.ReadAllText(Path.Combine(parked, Shared)));
            Assert.Equal(originalIndex, ReadIndex(parked));
        }
        finally
        {
            if (Directory.Exists(parked))
            {
                if (Directory.Exists(root))
                    await MoveFixtureAsync(root, replace ? other.Path : Path.Combine(saved.RootPath, "unexpected"));
                await MoveFixtureAsync(parked, root);
            }
        }
        await store.RemoveAsync(entry.Id);
        Assert.Empty(await store.GetAllAsync());
    }

    [Fact]
    public async Task ReplacementAfterInstallCannotReceiveAnAddOrRollback()
    {
        using var saved = new KnownRepositoryFixture();
        using var original = fixture.CreateCopy();
        using var other = TestRepository.Create();
        var root = original.Path;
        var parked = Path.Combine(saved.RootPath, "parked");
        var target = Path.Combine(root, Shared);
        var before = File.ReadAllText(target);
        var index = ReadIndex(root);
        var replacementIndex = ReadIndex(other.Path);
        File.WriteAllText(Path.Combine(other.Path, Shared), "other draft");
        var entry = await saved.Repositories.RegisterAsync(root);
        var service = new ConflictResolutionService(new WorkingTreeIndexService(original.Git));
        var opened = await service.ReadAsync(root, Shared, CommitDiffViewMode.SideBySide, false, default);
        try
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                saved.Repositories.WithVerifiedCheckoutAsync(entry.Id, async resolve =>
                {
                    async ValueTask<GitRepositoryPaths> Swap(CancellationToken token)
                    {
                        if (File.ReadAllText(target) == "candidate")
                        {
                            await MoveFixtureAsync(root, parked);
                            await MoveFixtureAsync(other.Path, root);
                        }
                        return await resolve(token);
                    }
                    await service.ResolveAsync(Swap, Shared, opened.WorktreeFingerprint,
                        "candidate", null, false, default);
                }));
            Assert.Contains("checkout", error.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("other draft", File.ReadAllText(target));
            Assert.Equal(replacementIndex, ReadIndex(root));
            Assert.Equal(index, ReadIndex(parked));
            Assert.Equal(before, File.ReadAllText(Assert.Single(Directory.GetFiles(parked, "*.lovelygit-backup-*"))));
        }
        finally
        {
            if (Directory.Exists(parked))
            {
                if (Directory.Exists(root)) await MoveFixtureAsync(root, other.Path);
                await MoveFixtureAsync(parked, root);
            }
        }
    }

    // Windows can briefly hold handles on a freshly copied test tree.
    private static async Task MoveFixtureAsync(string from, string to)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                Directory.Move(from, to);
                return;
            }
            catch (IOException) when (attempt < 5 && Directory.Exists(from) && !Directory.Exists(to))
            {
                await Task.Delay(25);
            }
        }
    }

    [Fact]
    public async Task FailedToolDoesNotEraseIndependentStagingOrConcurrentWorktreeEdits()
    {
        using var saved = new KnownRepositoryFixture();
        using var repo = fixture.CreateCopy();
        var entry = await saved.Repositories.RegisterAsync(repo.Path);
        var shared = Path.Combine(repo.Path, Shared);
        var other = Path.Combine(repo.Path, "other.txt");
        byte[]? staged = null;
        var tool = new Runner(async (folder, path, token) =>
        {
            File.WriteAllText(Path.Combine(folder, path), "tool output");
            File.WriteAllText(other, "staged elsewhere");
            await repo.RunGitAsync("add", "--", "other.txt");
            staged = ReadIndex(repo.Path);
            await File.WriteAllTextAsync(shared, "newer draft", token);
            return new ConflictMergeToolResult(1, "", "editor failed");
        });

        var failure = await RunTool(saved, entry.Id, tool);
        Assert.False(failure.IsSuccess);
        Assert.Contains("editor failed", failure.ErrorMessage);
        Assert.NotNull(staged);
        Assert.Equal(staged, ReadIndex(repo.Path));
        Assert.Equal("newer draft", File.ReadAllText(shared));
        Assert.Equal("staged elsewhere", File.ReadAllText(other));
    }

    [Fact]
    public async Task BusyCheckoutRejectsBothWritesButStillAllowsReadAndRetry()
    {
        using var saved = new KnownRepositoryFixture();
        using var repo = fixture.CreateCopy();
        var store = saved.Repositories;
        var entry = await store.RegisterAsync(repo.Path);
        var service = new ConflictResolutionService(new WorkingTreeIndexService(repo.Git));
        var get = new GetConflictResolutionCommandResolver(store, service);
        var write = new ResolveConflictCommandResolver(store, service);
        var original = File.ReadAllText(Path.Combine(repo.Path, Shared));
        var index = ReadIndex(repo.Path);
        var read = new NativeCommand<GetConflictResolutionCommandArguments>
        {
            CommandType = NativeMessageType.GetConflictResolution,
            CommandUniqueId = "read",
            Arguments = new() { RepositoryId = entry.Id, Path = Shared },
        };
        var command = new NativeCommand<ResolveConflictCommandArguments>
        {
            CommandType = NativeMessageType.ResolveConflict,
            CommandUniqueId = "save",
            Arguments = new() { RepositoryId = entry.Id, Path = Shared, ResultText = "resolved" },
        };

        await store.CommitAsync(entry.Id, async _ =>
        {
            var opened = await get.Resolve(read);
            Assert.True(opened.IsSuccess, opened.ErrorMessage);
            command.Arguments.ExpectedFingerprint =
                Assert.IsType<CommandResponse<ConflictResolutionResponse>>(opened).Result!.WorktreeFingerprint;
            var busy = await write.Resolve(command);
            Assert.False(busy.IsSuccess);
            Assert.Contains("already running", busy.ErrorMessage);
            var blocked = await RunTool(saved, entry.Id, new Runner((_, _, _) =>
                throw new InvalidOperationException("Unexpected tool launch")));
            Assert.False(blocked.IsSuccess);
            Assert.Contains("already running", blocked.ErrorMessage);
            Assert.Equal(index, ReadIndex(repo.Path));
            Assert.Equal(original, File.ReadAllText(Path.Combine(repo.Path, Shared)));
        });

        var retry = await write.Resolve(command);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.Equal("resolved", File.ReadAllText(Path.Combine(repo.Path, Shared)));
        var closed = await get.Resolve(read);
        Assert.False(closed.IsSuccess);
        Assert.Contains("no longer", closed.ErrorMessage);
    }

    private static byte[] ReadIndex(string root) => File.ReadAllBytes(Path.Combine(root, ".git", "index"));

    private static Task<CommandResponseBase> RunTool(KnownRepositoryFixture saved, Guid id, Runner runner) =>
        new OpenConflictInMergeToolCommandResolver(saved.Repositories, new ConflictExternalMergeToolService(runner))
            .Resolve(new NativeCommand<OpenConflictInMergeToolCommandArguments>
            {
                CommandType = NativeMessageType.OpenConflictInMergeTool,
                CommandUniqueId = "tool",
                Arguments = new() { RepositoryId = id, Path = Shared },
            });

    private sealed class Runner(Func<string, string, CancellationToken, Task<ConflictMergeToolResult>> run)
        : IConflictMergeToolRunner
    {
        public Task<ConflictMergeToolResult> RunAsync(
            ConflictToolSnapshot snapshot, string git, string path, CancellationToken token) =>
            run(snapshot.WorkTreeDirectory, path, token);
    }
}
