using System.Diagnostics;
using ExpressThat.LovelyGit.Services.Data.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.KnownRepository;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using ExpressThat.LovelyGit.Services.Platform;

namespace LovelyGit.Tests.Data;

[Collection(PerformanceTestCollection.Name)]
public sealed class RepositoryTerminalBoundaryTests
{
    [Fact]
    public async Task RemovedOrInvalidTabDoesNotStartATerminal()
    {
        using var fixture = new KnownRepositoryFixture();
        var launches = new List<ProcessStartInfo>();
        var resolver = CreateResolver(fixture, launches);
        var missing = await ResolveAsync(resolver, Guid.NewGuid());
        var invalid = await ResolveAsync(resolver, Guid.Empty);

        Assert.False(missing.IsSuccess);
        Assert.Contains("no longer in your saved list", missing.ErrorMessage);
        Assert.False(invalid.IsSuccess);
        Assert.Equal("KnownRepositoryId is required.", invalid.ErrorMessage);
        Assert.Empty(launches);
        Assert.Empty(await fixture.Repositories.GetAllAsync());
    }

    [Fact]
    public async Task MissingOrBrokenNestedCheckoutBlocksLaunchUntilRestored()
    {
        using var fixture = new KnownRepositoryFixture();
        var launches = new List<ProcessStartInfo>();
        var resolver = CreateResolver(fixture, launches);
        var saved = await fixture.Repositories.AddAsync(new KnownGitRepository
        {
            Id = Guid.NewGuid(),
            Name = "Saved",
            Path = fixture.RepositoryPath,
        });
        var parent = CreateMetadata(fixture.RootPath);
        var metadata = Path.Combine(fixture.RepositoryPath, ".git");
        var missing = await ResolveAsync(resolver, saved.Id);

        Assert.False(missing.IsSuccess);
        Assert.Contains("Git metadata", missing.ErrorMessage);
        Assert.Empty(launches);
        Assert.False(Directory.Exists(metadata));

        File.WriteAllText(metadata, "gitdir: ../missing");
        var broken = await ResolveAsync(resolver, saved.Id);
        Assert.False(broken.IsSuccess);
        Assert.Contains("missing or inaccessible", broken.ErrorMessage);
        Assert.Empty(launches);
        Assert.Equal("gitdir: ../missing", File.ReadAllText(metadata));

        File.Delete(metadata);
        var restoredHead = CreateMetadata(fixture.RepositoryPath);
        File.WriteAllText(restoredHead, "invalid");
        var malformed = await ResolveAsync(resolver, saved.Id);
        Assert.False(malformed.IsSuccess);
        Assert.Contains("invalid HEAD", malformed.ErrorMessage);
        Assert.Empty(launches);
        Assert.Equal("invalid", File.ReadAllText(restoredHead));

        File.WriteAllText(restoredHead, "ref: refs/heads/main\n");
        var retry = await ResolveAsync(resolver, saved.Id);
        Assert.True(retry.IsSuccess, retry.ErrorMessage);
        var start = Assert.Single(launches);
        Assert.Equal(fixture.RepositoryPath, start.WorkingDirectory);
        Assert.Equal(saved, Assert.Single(await fixture.Repositories.GetAllAsync()));
        Assert.Equal("ref: refs/heads/main\n", File.ReadAllText(parent));
        Assert.Equal("ref: refs/heads/main\n", File.ReadAllText(restoredHead));
    }

    private static string CreateMetadata(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, ".git", "objects"));
        var head = Path.Combine(root, ".git", "HEAD");
        File.WriteAllText(head, "ref: refs/heads/main\n");
        return head;
    }

    private static OpenRepositoryTerminalCommandResolver CreateResolver(
        KnownRepositoryFixture fixture, List<ProcessStartInfo> launches) =>
        new(fixture.Repositories, new RepositoryTerminalService(info =>
        {
            launches.Add(info);
            return new Process();
        }));

    private static Task<CommandResponseBase> ResolveAsync(
        OpenRepositoryTerminalCommandResolver resolver, Guid id) =>
        resolver.Resolve(new NativeCommand<OpenRepositoryTerminalCommandArguments>
        {
            CommandType = NativeMessageType.OpenRepositoryTerminal,
            CommandUniqueId = "terminal",
            Arguments = new OpenRepositoryTerminalCommandArguments { KnownRepositoryId = id },
        });
}
