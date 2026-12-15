using System.Text.Json;
using ExpressThat.LovelyGit.Services;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Rebase;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.RepositoryOperations;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;
using LovelyGit.Tests.Git.Cli;
using LovelyGit.Tests.Git.RepositoryOperations;
using Microsoft.Extensions.DependencyInjection;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCheckoutCollection.Name)]
public sealed class SavedHistoryTests
{
    private static readonly NativeMessageType[] Edits =
    [
        NativeMessageType.MergeBranchIntoCurrent,
        NativeMessageType.RebaseCurrentBranchOntoBranch,
        NativeMessageType.CherryPickCommit,
        NativeMessageType.RevertCommit,
        NativeMessageType.StartInteractiveRebase,
        NativeMessageType.ContinueRepositoryOperation,
        NativeMessageType.AbortRepositoryOperation,
    ];

    [Fact]
    public async Task PausedMergeCanBeReviewedAndContinuedOnlyAfterTheCheckoutIsFree()
    {
        using var fixture = new KnownRepositoryFixture();
        using var repo = TestRepository.CreateWithConflictBranches(out _);
        await using var provider = Services(fixture, repo.Git);
        var saved = await fixture.Repositories.RegisterAsync(repo.Path);
        var before = await repo.GetHeadHashAsync();
        var start = await Send(provider, NativeMessageType.MergeBranchIntoCurrent,
            $$"""{"repositoryId":"{{saved.Id}}","branchName":"conflict"}""");
        var paused = Assert.IsType<CommandResponse<RepositoryOperationCommandResponse>>(start).Result!;
        Assert.False(paused.IsCompleted);
        Assert.Contains("conflict", paused.Message, StringComparison.OrdinalIgnoreCase);
        var state = await Send(provider, NativeMessageType.GetRepositoryOperationState,
            $$"""{"repositoryId":"{{saved.Id}}"}""");
        var review = Assert.IsType<CommandResponse<RepositoryOperationStateResponse>>(state).Result!;
        Assert.Equal(paused.Operation, review.Operation);
        Assert.NotNull(review.OperationId);
        var resume = $$"""
            {"repositoryId":"{{saved.Id}}","operation":"Merge","expectedOperationId":"{{review.OperationId}}"}
            """;
        var file = Path.Combine(repo.Path, "shared.txt");
        File.WriteAllText(file, "resolved");
        await repo.RunGitAsync("add", "--", "shared.txt");
        var index = Path.Combine(repo.Path, ".git", "index");
        var staged = File.ReadAllBytes(index);
        await fixture.Repositories.CommitAsync(saved.Id, async _ =>
        {
            foreach (var action in new[] { NativeMessageType.AbortRepositoryOperation, NativeMessageType.ContinueRepositoryOperation })
            {
                var refusal = await Send(provider, action, resume);
                Assert.False(refusal.IsSuccess);
                Assert.Contains("already running", refusal.ErrorMessage);
                Assert.Equal(staged, File.ReadAllBytes(index));
                Assert.Equal(before, await repo.GetHeadHashAsync());
                Assert.Equal("resolved", File.ReadAllText(file));
            }
        });

        var result = await Send(provider, NativeMessageType.ContinueRepositoryOperation, resume);
        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.True(Assert.IsType<CommandResponse<RepositoryOperationCommandResponse>>(result).Result!.IsCompleted);
        Assert.Equal("resolved", File.ReadAllText(file));
        Assert.False(File.Exists(Path.Combine(repo.Path, ".git", "MERGE_HEAD")));
        Assert.NotEqual(before, await repo.GetHeadHashAsync());
    }

    [Theory]
    [InlineData(NativeMessageType.MergeBranchIntoCurrent)]
    [InlineData(NativeMessageType.RebaseCurrentBranchOntoBranch)]
    public async Task BranchIntegrationDoesNotFollowATagWhenTheLocalBranchDisappears(NativeMessageType action)
    {
        using var fixture = new KnownRepositoryFixture();
        using var repo = TemporaryRemoteGitRepository.CreateForLocalBranches();
        await using var provider = Services(fixture, repo.GitCliService);
        var root = repo.ClonePath;
        var git = Path.Combine(root, ".git");
        var saved = await fixture.Repositories.RegisterAsync(root);
        var tip = repo.Head(root);
        var parent = Assert.IsType<string>((await new HeadCommitMessageService().GetAsync(root, default)).FirstParentHash);
        RemoteRepositoryTemplate.WriteRef(git, "refs/tags/topic", tip);
        repo.RunGit(root, ["reset", "--hard", parent]);
        var index = File.ReadAllBytes(Path.Combine(git, "index"));
        var command = $$"""{"repositoryId":"{{saved.Id}}","branchName":"topic"}""";

        var missing = await Send(provider, action, command);
        Assert.Equal(parent, repo.Head(root));
        Assert.False(missing.IsSuccess);
        Assert.Contains("topic", missing.ErrorMessage);
        Assert.Contains("local branch", missing.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(parent, repo.Head(root));
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(git, "index")));
        Assert.False(File.Exists(Path.Combine(root, "local.txt")));

        RemoteRepositoryTemplate.WriteRef(git, "refs/heads/topic", tip);
        RemoteRepositoryTemplate.WriteRef(git, "refs/tags/topic", parent);
        var retry = await Send(provider, action, command);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.True(Assert.IsType<CommandResponse<RepositoryOperationCommandResponse>>(retry).Result!.IsCompleted);
        Assert.Equal(tip, repo.Head(root));
        Assert.Equal("ref: refs/heads/master", File.ReadAllText(Path.Combine(git, "HEAD")).Trim());
        Assert.Equal("initial", File.ReadAllText(Path.Combine(root, "local.txt")));
        Assert.Equal(parent, File.ReadAllText(Path.Combine(git, "refs/tags/topic")).Trim());
    }

    [Fact]
    public async Task HistoryEditsCannotInterruptACommitOrActOnARemovedTab()
    {
        using var fixture = new KnownRepositoryFixture();
        using var repo = TemporaryRemoteGitRepository.CreateForLocalBranches();
        await using var provider = Services(fixture, repo.GitCliService);
        var root = repo.ClonePath;
        var git = Path.Combine(root, ".git");
        var saved = await fixture.Repositories.RegisterAsync(root);
        var head = repo.Head(root);
        var index = File.ReadAllBytes(Path.Combine(git, "index"));
        File.WriteAllText(Path.Combine(root, "local.txt"), "draft");
        RemoteRepositoryTemplate.WriteRef(git, "refs/heads/topic", head);
        var command = $$"""{"repositoryId":"{{saved.Id}}","branchName":"topic","commitHashes":["{{head}}"]}""";

        async Task CheckAll(string error)
        {
            foreach (var action in Edits)
            {
                var response = await Send(provider, action, command);
                Assert.False(response.IsSuccess);
                Assert.Contains(error, response.ErrorMessage);
            }
            Assert.Equal(head, repo.Head(root));
            Assert.Equal("draft", File.ReadAllText(Path.Combine(root, "local.txt")));
            Assert.Equal(index, File.ReadAllBytes(Path.Combine(git, "index")));
            Assert.False(Directory.Exists(Path.Combine(git, "lovelygit", "rebase")));
        }

        await fixture.Repositories.CommitAsync(saved.Id, _ => CheckAll("already running"));
        await fixture.Repositories.RemoveAsync(saved.Id);
        await CheckAll("no longer in your saved list");
    }

    [Fact]
    public async Task MissingAndReplacedCheckoutsRejectHistoryCommandsUntilTheOriginalReturns()
    {
        using var fixture = new KnownRepositoryFixture();
        using var repo = TemporaryRemoteGitRepository.CreateForLocalBranches();
        using var other = TemporaryRemoteGitRepository.CreateForLocalBranches();
        await using var provider = Services(fixture, repo.GitCliService);
        var root = repo.ClonePath;
        var saved = await fixture.Repositories.RegisterAsync(root);
        var head = repo.Head(root);
        Assert.Equal(head, other.Head(other.ClonePath));
        var parent = (await new HeadCommitMessageService().GetAsync(root, default)).FirstParentHash;
        var command = $$"""
            {"repositoryId":"{{saved.Id}}","baseCommitHash":"{{parent}}","branchName":"topic","commitHashes":["{{head}}"]}
            """;
        var parked = Path.Combine(fixture.RootPath, "parked");
        var actions = Edits.Append(NativeMessageType.GetRepositoryOperationState)
            .Append(NativeMessageType.GetInteractiveRebasePlan);

        async Task CheckAll(string message)
        {
            foreach (var action in actions)
            {
                var response = await Send(provider, action, command);
                Assert.False(response.IsSuccess);
                Assert.Contains(message, response.ErrorMessage);
            }
        }

        File.WriteAllText(Path.Combine(other.ClonePath, "local.txt"), "unsaved");
        var index = File.ReadAllBytes(Path.Combine(other.ClonePath, ".git", "index"));
        Directory.Move(root, parked);
        try
        {
            await CheckAll("saved folder");
            Assert.False(Directory.Exists(root));
            Directory.Move(other.ClonePath, root);
            await CheckAll("different checkout");
            Assert.Equal(head, repo.Head(root));
            Assert.Equal(index, File.ReadAllBytes(Path.Combine(root, ".git", "index")));
            Assert.Equal("unsaved", File.ReadAllText(Path.Combine(root, "local.txt")));
        }
        finally
        {
            if (Directory.Exists(root) && !Directory.Exists(other.ClonePath)) Directory.Move(root, other.ClonePath);
            Directory.Move(parked, root);
        }

        var retry = await Send(provider, NativeMessageType.GetInteractiveRebasePlan, command);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        var plan = Assert.IsType<CommandResponse<InteractiveRebasePlanResponse>>(retry).Result!;
        Assert.Equal(head, Assert.Single(plan.Commits).Hash);
        Assert.Equal("initial", File.ReadAllText(Path.Combine(root, "local.txt")));
        Assert.Equal(saved, Assert.Single(await fixture.Repositories.GetAllAsync()));
    }

    private static ServiceProvider Services(KnownRepositoryFixture fixture, GitCliService git) =>
        new ServiceCollection().AddLovelyGitServices().AddSingleton(fixture.Repositories)
            .AddSingleton(git).BuildServiceProvider();

    private static async Task<CommandResponseBase> Send(ServiceProvider services, NativeMessageType action, string json)
    {
        var result = await services.GetRequiredService<CommandResolver>().ResolveCommand(new NativeCommand<JsonElement>
        {
            CommandType = action,
            CommandUniqueId = "history",
            Arguments = JsonElement.Parse(json),
        });
        Assert.Equal(action, result.CommandType);
        Assert.Equal("history", result.CommandUniqueId);
        return result;
    }
}
