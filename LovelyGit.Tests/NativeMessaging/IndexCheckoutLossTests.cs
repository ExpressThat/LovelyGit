using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCheckoutCollection.Name)]
public sealed class IndexCheckoutLossTests
{
    [Fact]
    public async Task LostObjectStoreDuringAddReturnsCorrelatedWarningAndReleasesTheCheckout()
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var saved = await fixture.Repositories.RegisterAsync(root);
        var git = Path.Combine(root, ".git");
        var hooks = Directory.CreateDirectory(Path.Combine(git, "hooks"));
        var hook = Path.Combine(hooks.FullName, "post-index-change");
        File.WriteAllText(hook, "#!/bin/sh\nmv .git/objects .git/parked\n");
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(hook, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        File.WriteAllText(Path.Combine(root, "draft"), "ready");
        var command = new NativeCommand<UpdateWorkingTreeIndexCommandArguments>
        {
            CommandType = NativeMessageType.StageWorkingTreeFiles,
            CommandUniqueId = "stage",
            Arguments = new() { RepositoryId = saved.Id, Paths = ["draft"] },
        };
        var service = new WorkingTreeIndexService(new GitCliService());
        var response = await new StageWorkingTreeFilesCommandResolver(fixture.Repositories, service).Resolve(command);

        Assert.True(Directory.Exists(Path.Combine(git, "parked")));
        Assert.False(response.IsSuccess);
        Assert.Equal(command.CommandUniqueId, response.CommandUniqueId);
        Assert.Equal(command.CommandType, response.CommandType);
        Assert.Contains("Git may have changed", response.ErrorMessage);
        var reader = new GitIndexReader();
        Assert.Equal("draft", Assert.Single(await reader.ReadAsync(git, GitObjectFormat.Sha1, default)).Path);

        File.Delete(hook);
        Directory.Move(Path.Combine(git, "parked"), Path.Combine(git, "objects"));
        command.CommandType = NativeMessageType.UnstageWorkingTreeFiles;
        var retry = await new UnstageWorkingTreeFilesCommandResolver(fixture.Repositories, service).Resolve(command);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        Assert.Empty(await reader.ReadAsync(git, GitObjectFormat.Sha1, default));
        Assert.Equal("ready", File.ReadAllText(Path.Combine(root, "draft")));
    }
}
