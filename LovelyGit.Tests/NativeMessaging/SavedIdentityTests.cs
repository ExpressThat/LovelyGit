using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Configuration;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Configuration;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;
using LovelyGit.Tests.Git;

namespace LovelyGit.Tests.NativeMessaging;

[Collection(SavedCommandCollection.Name)]
public sealed class SavedIdentityTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ACheckoutMovedBetweenFieldsCannotReceiveOrRedirectTheSecondEdit(bool replace)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var id = (await fixture.Repositories.RegisterAsync(root)).Id;
        var original = Path.Combine(fixture.RootPath, "away");
        var before = File.ReadAllBytes(Path.Combine(root, ".git", "config"));
        var edits = new List<string>();
        var service = new GitCommitIdentityCommandService((_, file, key, _, _) =>
        {
            edits.Add(key);
            File.AppendAllText(file, "\n[user]\nname = Incomplete\n");
            Directory.Move(root, original);
            if (replace)
            {
                InitializedRepositoryTemplate.CopyInto(Directory.CreateDirectory(root));
                File.WriteAllText(file, "replacement owns this file");
            }
            return Task.CompletedTask;
        }, Reader(fixture));

        var result = await Edit(fixture, id, false, service);
        Assert.False(result.IsSuccess);
        Assert.Contains(replace ? "different checkout" : "saved folder", result.ErrorMessage);
        Assert.Equal(["user.name"], edits);
        Assert.Equal(before, File.ReadAllBytes(Path.Combine(original, ".git", "config")));
        Assert.Equal(replace, Directory.Exists(root));
        if (replace)
        {
            Assert.Equal(before, File.ReadAllBytes(Path.Combine(root, ".git", "config")));
            var sibling = Assert.Single(Directory.EnumerateFiles(Path.Combine(root, ".git"), ".lovelygit-identity-*"));
            Assert.Equal("replacement owns this file", File.ReadAllText(sibling));
        }
        await fixture.Repositories.RemoveAsync(id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ACommitReservesBothIdentityFieldsUntilTheCommitIsFinished(bool clear)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var store = fixture.Repositories;
        var saved = await store.RegisterAsync(root);
        var path = Path.Combine(root, ".git", "config");
        var before = File.ReadAllBytes(path);
        await store.CommitAsync(saved.Id, async _ =>
        {
            var read = await Read(fixture, saved.Id);
            Assert.True(read.IsSuccess);
            var denied = await Edit(fixture, saved.Id, clear);
            Assert.False(denied.IsSuccess);
            Assert.Contains("already running", denied.ErrorMessage);
            Assert.Equal(before, File.ReadAllBytes(path));
        });

        var retry = Assert.IsType<CommandResponse<GitCommitIdentity>>(await Edit(fixture, saved.Id, clear));
        Assert.True(retry.IsSuccess);
        Assert.Equal("identity", retry.CommandUniqueId);
        Assert.Equal(!clear, retry.Result!.HasRepositoryOverride);
        var fresh = Assert.IsType<CommandResponse<GitCommitIdentity>>(await Read(fixture, saved.Id));
        Assert.Equal(retry.Result, fresh.Result);
        if (!clear)
        {
            Assert.Equal("Dev \"R\" Stone", fresh.Result!.Name);
            Assert.Equal("stone@example.test", fresh.Result.Email);
        }
        await store.RemoveAsync(saved.Id);
        var closed = await Edit(fixture, saved.Id, clear);
        Assert.False(closed.IsSuccess);
        Assert.Contains("no longer", closed.ErrorMessage);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReplacedAndMissingTabsNeverSupplyOrReceiveIdentity(bool replace)
    {
        using var fixture = new KnownRepositoryFixture();
        var root = fixture.RepositoryPath;
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root));
        var saved = await fixture.Repositories.RegisterAsync(root);
        var original = Path.Combine(fixture.RootPath, "original");
        var before = File.ReadAllBytes(Path.Combine(root, ".git", "config"));
        Directory.Move(root, original);
        if (replace) InitializedRepositoryTemplate.CopyInto(Directory.CreateDirectory(root));

        foreach (var result in new[] { await Read(fixture, saved.Id), await Edit(fixture, saved.Id, false) })
        {
            Assert.False(result.IsSuccess);
            Assert.Contains(replace ? "different checkout" : "saved folder", result.ErrorMessage);
        }
        Assert.Equal(replace, Directory.Exists(root));
        if (replace) Assert.Equal(before, File.ReadAllBytes(Path.Combine(root, ".git", "config")));
        Assert.Equal(before, File.ReadAllBytes(Path.Combine(original, ".git", "config")));
        await fixture.Repositories.RemoveAsync(saved.Id);
    }

    private static Task<CommandResponseBase> Edit(KnownRepositoryFixture fixture, Guid id, bool clear,
        GitCommitIdentityCommandService? service = null) =>
        new ManageCommitIdentityCommandResolver(service ?? new GitCommitIdentityCommandService(
                new GitOperationService(new GitCliService()), Reader(fixture)), fixture.Repositories)
            .Resolve(new NativeCommand<ManageCommitIdentityCommandArguments>
            {
                CommandUniqueId = "identity",
                CommandType = NativeMessageType.ManageCommitIdentity,
                Arguments = new()
                {
                    RepositoryId = id,
                    ClearRepositoryOverride = clear,
                    Name = "Dev \"R\" Stone",
                    Email = "stone@example.test",
                },
            });

    private static Task<CommandResponseBase> Read(KnownRepositoryFixture fixture, Guid id) =>
        new GetCommitIdentityCommandResolver(fixture.Repositories, Reader(fixture))
            .Resolve(new NativeCommand<GetCommitIdentityCommandArguments>
            {
                CommandUniqueId = "read-identity",
                CommandType = NativeMessageType.GetCommitIdentity,
                Arguments = new() { RepositoryId = id },
            });

    private static NativeGitCommitIdentityReader Reader(KnownRepositoryFixture fixture) =>
        new(new GitIdentityReadOptions(fixture.RootPath, null, [], [], new Dictionary<string, string?>()));
}
