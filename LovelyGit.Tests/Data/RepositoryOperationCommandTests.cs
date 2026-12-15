using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Operations;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.RepositoryOperations;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Git;
using LovelyGit.Tests.Git.RepositoryOperations;

namespace LovelyGit.Tests.Data;

[Collection(SavedCheckoutCollection.Name)]
public sealed class RepositoryOperationCommandTests
{
    private readonly GitRepositoryOperationService _service = new(new GitOperationService(new GitCliService()));

    [Theory]
    [InlineData(NativeMessageType.AbortRepositoryOperation)]
    [InlineData(NativeMessageType.ContinueRepositoryOperation)]
    [InlineData(NativeMessageType.GetRepositoryOperationState)]
    public void OperationCommandsWaitForAnOutcome(NativeMessageType type) =>
        Assert.True(type.HasResponse());

    [Fact]
    public async Task FailedAbortPreservesConflictAndRetryReturnsAcknowledgement()
    {
        using var fixture = new KnownRepositoryFixture();
        using var repo = TestRepository.Create();
        await repo.SeedDivergentCommitsAsync("topic",
            new GitTestFile("shared.txt", "topic"), new GitTestFile("shared.txt", "main"));
        var head = await repo.GetHeadHashAsync();
        var merge = await _service.MergeAsync(TestCheckout.At(repo.Path), "topic", CancellationToken.None);
        Assert.False(merge.IsCompleted);
        var saved = await fixture.Repositories.RegisterAsync(repo.Path);
        var resolver = new AbortRepositoryOperationCommandResolver(_service, fixture.Repositories);
        var preview = await new GetRepositoryOperationStateCommandResolver(fixture.Repositories).Resolve(Read(saved.Id));
        var state = Assert.IsType<CommandResponse<RepositoryOperationStateResponse>>(preview).Result;
        Assert.Equal(GitRepositoryOperationKind.Merge, state!.Operation);
        Assert.NotNull(state.OperationId);
        var command = Abort(saved.Id, state.OperationId);
        var index = Path.Combine(repo.Path, ".git", "index");
        var conflict = Path.Combine(repo.Path, "shared.txt");
        var original = File.ReadAllText(conflict);
        var before = File.ReadAllBytes(index);
        File.WriteAllText(index + ".lock", "other client");

        var failure = await resolver.Resolve(command);
        Assert.False(failure.IsSuccess);
        Assert.Contains("index.lock", failure.ErrorMessage);
        Assert.Equal(head, await repo.GetHeadHashAsync());
        Assert.Equal(original, File.ReadAllText(conflict));
        Assert.Equal(before, File.ReadAllBytes(index));
        Assert.Equal("other client", File.ReadAllText(index + ".lock"));
        Assert.Equal(GitRepositoryOperationKind.Merge, await _service.GetOperationAsync(repo.Path, CancellationToken.None));

        File.Delete(index + ".lock");
        var retry = Assert.IsType<CommandResponse<EmptyCommandArguments>>(await resolver.Resolve(command));
        Assert.True(retry.IsSuccess);
        Assert.NotNull(retry.Result);
        Assert.Equal(command.CommandUniqueId, retry.CommandUniqueId);
        Assert.Equal(command.CommandType, retry.CommandType);
        Assert.Equal(head, await repo.GetHeadHashAsync());
        Assert.Equal("main", File.ReadAllText(conflict));
        Assert.Null(await _service.GetOperationAsync(repo.Path, CancellationToken.None));
    }

    [Fact]
    public async Task RemovedTabReturnsAnErrorForEveryOperationWithoutTouchingTheCheckout()
    {
        using var fixture = new KnownRepositoryFixture();
        var id = Guid.NewGuid();
        var abort = await new AbortRepositoryOperationCommandResolver(_service, fixture.Repositories)
            .Resolve(Abort(id));
        var resume = await new ContinueRepositoryOperationCommandResolver(_service, fixture.Repositories)
            .Resolve(Abort(id) with { CommandType = NativeMessageType.ContinueRepositoryOperation });
        var read = await new GetRepositoryOperationStateCommandResolver(fixture.Repositories)
            .Resolve(Read(id));
        foreach (var result in new[] { abort, resume, read })
        {
            Assert.False(result.IsSuccess);
            Assert.Contains("repository", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        }
        Assert.Empty(Directory.EnumerateFileSystemEntries(fixture.RepositoryPath));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StaleMergeCannotBeAbortedOrContinued(bool resume)
    {
        using var fixture = new KnownRepositoryFixture();
        var path = fixture.RepositoryPath;
        var head = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(path));
        var saved = await fixture.Repositories.RegisterAsync(path);
        var marker = Path.Combine(path, ".git", "MERGE_HEAD");
        File.WriteAllText(marker, new string('a', 40));
        var original = await GitOperationReview.ReadAsync(path, CancellationToken.None);
        Assert.NotNull(original);
        var stamp = File.GetLastWriteTimeUtc(marker);
        var replacement = new string('b', 40);
        File.WriteAllText(marker, replacement);
        File.SetLastWriteTimeUtc(marker, stamp);
        var command = Abort(saved.Id, original.Value.Id);
        var response = resume
            ? await new ContinueRepositoryOperationCommandResolver(_service, fixture.Repositories)
                .Resolve(command with { CommandType = NativeMessageType.ContinueRepositoryOperation })
            : await new AbortRepositoryOperationCommandResolver(_service, fixture.Repositories).Resolve(command);

        Assert.False(response.IsSuccess);
        Assert.Contains("operation changed", response.ErrorMessage);
        Assert.Equal(replacement, File.ReadAllText(marker));
        Assert.Equal(head, File.ReadAllText(Path.Combine(path, ".git", "refs", "heads", "main")).Trim());
    }

    private static NativeCommand<GetRepositoryOperationStateCommandArguments> Read(Guid id) => new()
    {
        CommandType = NativeMessageType.GetRepositoryOperationState,
        CommandUniqueId = "read",
        Arguments = new GetRepositoryOperationStateCommandArguments { RepositoryId = id },
    };

    private static NativeCommand<RepositoryOperationCommandArguments> Abort(Guid id, string? expectedId = null) => new()
    {
        CommandType = NativeMessageType.AbortRepositoryOperation,
        CommandUniqueId = "abort",
        Arguments = new RepositoryOperationCommandArguments
        {
            RepositoryId = id,
            Operation = GitRepositoryOperationKind.Merge,
            ExpectedOperationId = expectedId,
        },
    };
}
