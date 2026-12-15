using ExpressThat.LovelyGit.Services.Data.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.KnownRepository;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace LovelyGit.Tests.Data;

[Collection(PerformanceTestCollection.Name)]
public sealed class RepositoryAvailabilityTests
{
    [Fact]
    public async Task UnknownAndInvalidIds_NeverDiscoverAnUnrelatedRepository()
    {
        using var fixture = new KnownRepositoryFixture();
        var invalid = await CheckAsync(fixture, Guid.Empty);
        var missing = await CheckAsync(fixture, Guid.NewGuid());

        Assert.False(invalid.IsSuccess);
        Assert.Equal("KnownRepositoryId is required.", invalid.ErrorMessage);
        Assert.False(missing.IsSuccess);
        Assert.Contains("no longer in your saved list", missing.ErrorMessage);
        Assert.Empty(await fixture.Repositories.GetAllAsync());
    }

    [Fact]
    public async Task DisconnectedFolder_PreservesRegistrationAndRecoversAfterRestore()
    {
        using var fixture = new KnownRepositoryFixture();
        var repository = await RegisterAsync(fixture);
        var metadata = Path.Combine(fixture.RepositoryPath, ".git");
        Directory.CreateDirectory(Path.Combine(metadata, "objects"));
        File.WriteAllText(Path.Combine(metadata, "HEAD"), "ref: refs/heads/main\n");
        Assert.True((await CheckAsync(fixture, repository.Id)).IsSuccess);

        var offline = Path.Combine(fixture.RootPath, "offline");
        Directory.Move(fixture.RepositoryPath, offline);
        var result = await CheckAsync(fixture, repository.Id);

        Assert.False(result.IsSuccess);
        Assert.Contains("saved folder", result.ErrorMessage);
        Assert.False(Directory.Exists(fixture.RepositoryPath));
        Assert.Equal(repository, Assert.Single(await fixture.Repositories.GetAllAsync()));

        Directory.Move(offline, fixture.RepositoryPath);
        Assert.True((await CheckAsync(fixture, repository.Id)).IsSuccess);
        Assert.Equal("ref: refs/heads/main\n", File.ReadAllText(Path.Combine(metadata, "HEAD")));
    }

    [Theory]
    [InlineData(null, "can’t read")]
    [InlineData("invalid", "can’t read")]
    [InlineData("gitdir: ../missing", "missing or inaccessible")]
    public async Task BrokenMetadata_IsReportedWithoutRepairOrRemoval(string? pointer, string expected)
    {
        using var fixture = new KnownRepositoryFixture();
        var repository = await RegisterAsync(fixture);
        var marker = Path.Combine(fixture.RepositoryPath, ".git");
        if (pointer != null) File.WriteAllText(marker, pointer);

        var result = await CheckAsync(fixture, repository.Id);

        Assert.False(result.IsSuccess);
        Assert.Contains(expected, result.ErrorMessage);
        Assert.Equal(repository, Assert.Single(await fixture.Repositories.GetAllAsync()));
        Assert.False(Directory.Exists(marker));
        Assert.Equal(pointer, File.Exists(marker) ? File.ReadAllText(marker) : null);
    }

    [Fact]
    public async Task LinkedWorktree_RequiresBothItsOwnHeadAndCommonObjects()
    {
        using var fixture = new KnownRepositoryFixture();
        var repository = await RegisterAsync(fixture);
        var linked = Directory.CreateDirectory(Path.Combine(fixture.RootPath, "linked"));
        File.WriteAllText(Path.Combine(fixture.RepositoryPath, ".git"), "gitdir: ../linked");
        File.WriteAllText(Path.Combine(linked.FullName, "commondir"), "../common");
        File.WriteAllText(Path.Combine(linked.FullName, "HEAD"), "ref: refs/heads/topic");
        Assert.False((await CheckAsync(fixture, repository.Id)).IsSuccess);
        Directory.CreateDirectory(Path.Combine(fixture.RootPath, "common", "objects"));
        Assert.True((await CheckAsync(fixture, repository.Id)).IsSuccess);
        File.Delete(Path.Combine(linked.FullName, "HEAD"));
        Assert.False((await CheckAsync(fixture, repository.Id)).IsSuccess);
        Assert.Equal(repository, Assert.Single(await fixture.Repositories.GetAllAsync()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("ref: refs/heads/../wrong")]
    [InlineData("ref: refs/heads/broken.lock")]
    [InlineData("wrong-size")]
    [InlineData("oversize")]
    [InlineData("bad-utf8")]
    public async Task InvalidHeadKeepsTheSavedTabUnavailableUntilRepaired(string value)
    {
        using var fixture = new KnownRepositoryFixture();
        var repository = await RegisterAsync(fixture);
        var metadata = Directory.CreateDirectory(Path.Combine(fixture.RepositoryPath, ".git"));
        metadata.CreateSubdirectory("objects");
        var head = Path.Combine(metadata.FullName, "HEAD");
        byte[] content = value switch
        {
            "wrong-size" => System.Text.Encoding.ASCII.GetBytes(new string('a', 64)),
            "oversize" => new byte[4097],
            "bad-utf8" => [.. "ref: refs/heads/"u8, 0xff],
            _ => System.Text.Encoding.UTF8.GetBytes(value),
        };
        File.WriteAllBytes(head, content);

        var failed = await CheckAsync(fixture, repository.Id);
        Assert.False(failed.IsSuccess);
        Assert.Contains("invalid HEAD", failed.ErrorMessage);
        Assert.Equal(content, File.ReadAllBytes(head));
        Assert.Equal(repository, Assert.Single(await fixture.Repositories.GetAllAsync()));

        File.WriteAllText(head, "ref: refs/heads/日本語\n");
        Assert.True((await CheckAsync(fixture, repository.Id)).IsSuccess);
        Assert.Equal(repository, Assert.Single(await fixture.Repositories.GetAllAsync()));
    }

    private static Task<KnownGitRepository> RegisterAsync(KnownRepositoryFixture fixture) =>
        fixture.Repositories.AddAsync(new KnownGitRepository
        {
            Id = Guid.NewGuid(),
            Name = "Saved",
            Path = fixture.RepositoryPath,
        });

    private static Task<CommandResponseBase> CheckAsync(KnownRepositoryFixture fixture, Guid id) =>
        new CheckRepositoryAvailabilityCommandResolver(fixture.Repositories).Resolve(
            new NativeCommand<CheckRepositoryAvailabilityArguments>
            {
                CommandType = NativeMessageType.CheckRepositoryAvailability,
                CommandUniqueId = "check",
                Arguments = new CheckRepositoryAvailabilityArguments { KnownRepositoryId = id },
            });
}
