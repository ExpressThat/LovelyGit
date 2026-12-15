using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(PerformanceTestCollection.Name)]
public sealed class CheckoutStagingTests
{
    [Theory]
    [InlineData(NativeMessageType.StageWorkingTreeFiles)]
    [InlineData(NativeMessageType.UnstageWorkingTreeFiles)]
    [InlineData(NativeMessageType.StageWorkingTreeHunk)]
    [InlineData(NativeMessageType.UnstageWorkingTreeHunk)]
    [InlineData(NativeMessageType.StageWorkingTreeLine)]
    [InlineData(NativeMessageType.UnstageWorkingTreeLine)]
    public async Task CannotEditIndexDuringCommitAndCanRetryAfterwards(NativeMessageType action)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var file = Path.Combine(root, "draft.txt");
        File.WriteAllText(file, "draft\n");
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        var service = new WorkingTreeIndexService(new GitCliService());
        var reverse = action is NativeMessageType.UnstageWorkingTreeFiles
            or NativeMessageType.UnstageWorkingTreeLine or NativeMessageType.UnstageWorkingTreeHunk;
        if (reverse) await service.StageAsync(root, ["draft.txt"], false, default);
        var indexPath = Path.Combine(root, ".git", "index");
        var prior = File.Exists(indexPath) ? File.ReadAllBytes(indexPath) : null;
        var group = reverse ? "Staged" : "Untracked";
        var line = new NativeCommand<StageWorkingTreeLineCommandArguments>
        {
            CommandUniqueId = "line",
            CommandType = action,
            Arguments = new()
            {
                RepositoryId = saved.Id, Path = "draft.txt", Group = group, ChangeType = "Inserted",
                NewLineNumber = 1, NewText = "draft",
            },
        };
        var hunk = new NativeCommand<StageWorkingTreeHunkCommandArguments>
        {
            CommandUniqueId = "hunk",
            CommandType = action,
            Arguments = new()
            {
                RepositoryId = saved.Id, Path = "draft.txt", Group = group,
                Lines = [new() { ChangeType = "Inserted", NewLineNumber = 1, NewText = "draft" }],
            },
        };
        var files = new NativeCommand<UpdateWorkingTreeIndexCommandArguments>
        {
            CommandUniqueId = "files",
            CommandType = action,
            Arguments = new() { RepositoryId = saved.Id, Paths = ["draft.txt"] },
        };

        Task<CommandResponseBase> Run() => action switch
        {
            NativeMessageType.StageWorkingTreeFiles => new StageWorkingTreeFilesCommandResolver(store, service).Resolve(files),
            NativeMessageType.UnstageWorkingTreeFiles => new UnstageWorkingTreeFilesCommandResolver(store, service).Resolve(files),
            NativeMessageType.StageWorkingTreeLine => new StageWorkingTreeLineCommandResolver(store, service).Resolve(line),
            NativeMessageType.UnstageWorkingTreeLine => new UnstageWorkingTreeLineCommandResolver(store, service).Resolve(line),
            _ => new WorkingTreeHunkCommandResolver(store, service).Resolve(hunk),
        };

        await store.CommitAsync(saved.Id, async _ =>
        {
            var blocked = await Run();
            Assert.False(blocked.IsSuccess);
            Assert.Contains("already running", blocked.ErrorMessage);
            Assert.Equal(prior, File.Exists(indexPath) ? File.ReadAllBytes(indexPath) : null);
        });
        var retry = await Run();
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        var entries = await new GitIndexReader().ReadEntriesForPathAsync(
            Path.Combine(root, ".git"), GitObjectFormat.Sha1,
            "draft.txt", default);
        Assert.Equal(reverse ? 0 : 1, entries.Count);
        Assert.Equal("draft\n", File.ReadAllText(file));
    }
}
