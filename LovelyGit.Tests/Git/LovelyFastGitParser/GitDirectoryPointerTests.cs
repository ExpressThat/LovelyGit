using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Worktrees;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

public sealed class GitDirectoryPointerTests
{
    [Theory]
    [InlineData("gitdir:")]
    [InlineData("gitdir:   \r\n")]
    [InlineData("gitdir:../metadata")]
    [InlineData("GITDIR: ../metadata")]
    [InlineData(" gitdir: ../metadata")]
    [InlineData("gitdir: ../metadata\nother")]
    [InlineData("gitdir: ../metadata\0")]
    public async Task MalformedMarkerCannotSelectTheCheckoutOrAnotherFolder(string marker)
    {
        using var root = TemporaryDirectory.Create("lovelygit-invalid-marker-");
        var checkout = Metadata(root.Path, "checkout");
        var admin = Metadata(root.Path, "metadata");
        var pointer = Path.Combine(checkout, ".git");
        File.WriteAllText(pointer, marker);

        Assert.Contains("can’t read", await RepositoryRootCheck.GetErrorAsync(checkout, validateHead: true));
        Assert.Equal(marker, File.ReadAllText(pointer));

        File.WriteAllText(pointer, "gitdir: ../metadata\r\n");
        Assert.Null(await RepositoryRootCheck.GetErrorAsync(checkout, validateHead: true));
        Assert.Equal(admin, await GitRepositoryDiscovery.ResolveGitDirectoryAsync(checkout, default));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OversizedPointersAreRejectedBeforePathResolution(bool common)
    {
        using var root = TemporaryDirectory.Create("lovelygit-long-marker-");
        var checkout = Metadata(root.Path, "checkout");
        var admin = Metadata(root.Path, "metadata");
        var marker = Path.Combine(checkout, ".git");
        File.WriteAllText(marker, "gitdir: ../metadata");
        var path = common ? Path.Combine(admin, "commondir") : marker;
        var prefix = common ? "../metadata" : "gitdir: ../metadata";
        File.WriteAllText(path, prefix + new string(' ', 256 * 1024));

        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            GitRepositoryDiscovery.ResolveRepositoryPathsAsync(checkout, default));
        Assert.Contains("too large", error.Message);
        Assert.Equal(prefix.Length + 256 * 1024, new FileInfo(path).Length);
    }

    [Fact]
    public async Task EmptyCommonPointerCannotFallBackToPrivateObjects()
    {
        using var root = TemporaryDirectory.Create("lovelygit-invalid-common-");
        var checkout = Directory.CreateDirectory(Path.Combine(root.Path, "checkout")).FullName;
        var admin = Metadata(root.Path, "admin");
        var shared = Metadata(root.Path, "données 東京");
        File.WriteAllText(Path.Combine(checkout, ".git"), $"gitdir: {admin}\n");
        var common = Path.Combine(admin, "commondir");
        File.WriteAllText(common, "\n");

        Assert.Contains("can’t read", await RepositoryRootCheck.GetErrorAsync(checkout));
        await Assert.ThrowsAsync<InvalidDataException>(() => GitWorktreeReader.ReadAsync(admin, checkout, default));
        Assert.Equal("\n", File.ReadAllText(common));

        File.WriteAllText(common, "../données 東京\r\n");
        var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(checkout, default);
        Assert.Equal(admin, paths.WorktreeGitDirectory);
        Assert.Equal(shared, paths.GitDirectory);
        Assert.Null(await RepositoryRootCheck.GetErrorAsync(checkout));
    }

    [Fact]
    public async Task InvalidUtf8CannotRedirectToADirectoryNamedWithTheReplacementCharacter()
    {
        using var root = TemporaryDirectory.Create("lovelygit-utf8-marker-");
        var checkout = Metadata(root.Path, "checkout");
        Metadata(root.Path, "metadata-\uFFFD");
        var pointer = Path.Combine(checkout, ".git");
        byte[] invalid = [.. "gitdir: ../metadata-"u8, 0xff];
        File.WriteAllBytes(pointer, invalid);

        Assert.Contains("can’t read", await RepositoryRootCheck.GetErrorAsync(checkout));
        Assert.Equal(invalid, File.ReadAllBytes(pointer));
    }

    [Fact]
    public async Task LeadingSpacesInARelativeDirectoryNameSelectTheCorrectTarget()
    {
        using var root = TemporaryDirectory.Create("lovelygit-space-marker-");
        var checkout = Metadata(root.Path, "checkout");
        var admin = Metadata(checkout, " admin");
        Metadata(checkout, "admin");
        File.WriteAllText(Path.Combine(checkout, ".git"), "gitdir:  admin\n");

        var paths = await GitRepositoryDiscovery.ResolveRepositoryPathsAsync(checkout, default);
        Assert.Equal(admin, paths.WorktreeGitDirectory);
        Assert.Equal(admin, paths.GitDirectory);
    }

    [Fact]
    public async Task PreCancelledLookupLeavesTheMarkerUntouched()
    {
        using var root = TemporaryDirectory.Create("lovelygit-cancel-marker-");
        var path = Path.Combine(root.Path, ".git");
        File.WriteAllText(path, "gitdir: ../admin");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            GitRepositoryDiscovery.ResolveRepositoryPathsAsync(root.Path, new CancellationToken(true)));
        Assert.Equal("gitdir: ../admin", File.ReadAllText(path));
    }

    private static string Metadata(string root, string name)
    {
        var directory = Directory.CreateDirectory(Path.Combine(root, name));
        directory.CreateSubdirectory("objects");
        File.WriteAllText(Path.Combine(directory.FullName, "HEAD"), "ref: refs/heads/main\n");
        return directory.FullName;
    }
}
