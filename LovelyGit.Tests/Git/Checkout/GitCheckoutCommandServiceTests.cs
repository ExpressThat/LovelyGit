using ExpressThat.LovelyGit.Services.Git.Branches;
using ExpressThat.LovelyGit.Services.Git.Checkout;
using ExpressThat.LovelyGit.Services.Git.Cli;

namespace LovelyGit.Tests.Git.Checkout;

public sealed partial class GitCheckoutCommandServiceTests
{
    [Fact]
    public async Task CheckoutCommitDetachedAsync_DetachesHeadAtCommit()
    {
        using var repository = TemporaryGitRepository.Create();
        var checkoutService = new GitCheckoutCommandService(repository.GitCliService);

        await checkoutService.CheckoutCommitDetachedAsync(
            TestCheckout.At(repository.Path),
            repository.FirstCommitHash,
            CancellationToken.None);

        Assert.Equal(repository.FirstCommitHash, repository.Head);
        Assert.Equal("first\n", File.ReadAllText(Path.Combine(repository.Path, "tracked.txt")));
    }

    [Fact]
    public async Task CheckoutBranchAsync_SwitchesToLocalBranch()
    {
        using var repository = TemporaryGitRepository.Create();
        var checkoutService = new GitCheckoutCommandService(repository.GitCliService);

        await checkoutService.CheckoutBranchAsync(
            TestCheckout.At(repository.Path),
            "feature/test-branch",
            CancellationToken.None);

        Assert.Equal("ref: refs/heads/feature/test-branch", repository.Head);
        Assert.Equal("first\n", File.ReadAllText(Path.Combine(repository.Path, "tracked.txt")));
    }

    [Fact]
    public async Task CheckoutTagAsync_DetachesHeadAtTag()
    {
        using var repository = TemporaryGitRepository.Create();
        var checkoutService = new GitCheckoutCommandService(repository.GitCliService);

        await checkoutService.CheckoutTagAsync(
            TestCheckout.At(repository.Path),
            "v-test",
            repository.FirstCommitHash,
            CancellationToken.None);

        Assert.Equal(repository.FirstCommitHash, repository.Head);
        Assert.Equal("first\n", File.ReadAllText(Path.Combine(repository.Path, "tracked.txt")));
    }

    [Fact]
    public async Task CheckoutTagAsync_DirtyOverwriteFailsWithoutMovingHead()
    {
        using var repository = TemporaryGitRepository.Create();
        var checkoutService = new GitCheckoutCommandService(repository.GitCliService);
        var originalHead = repository.Master;
        File.WriteAllText(Path.Combine(repository.Path, "tracked.txt"), "unsaved\n");

        var exception = await Assert.ThrowsAsync<GitOperationException>(() =>
            checkoutService.CheckoutTagAsync(
                TestCheckout.At(repository.Path),
                "v-test",
                repository.FirstCommitHash,
                CancellationToken.None));

        Assert.Contains("working", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("ref: refs/heads/master", repository.Head);
        Assert.Equal(originalHead, repository.Master);
        Assert.Equal("unsaved\n", File.ReadAllText(Path.Combine(repository.Path, "tracked.txt")));
    }

    [Fact]
    public async Task CheckoutTagAsync_PreCancelledDoesNotMoveHeadOrChangeWorktree()
    {
        var missingPath = Path.Combine(Path.GetTempPath(), $"lovelygit-cancelled-{Guid.NewGuid():N}");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var checkoutService = new GitCheckoutCommandService(new GitCliService());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            checkoutService.CheckoutTagAsync(
                TestCheckout.At(missingPath),
                "v-test",
                new string('a', 40),
                cancellation.Token));

        Assert.False(Directory.Exists(missingPath));
    }

    [Fact]
    public async Task CheckoutTagAsync_InvalidTagDoesNotRunGitMutation()
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-invalid-tag-");
        var sentinel = Path.Combine(directory.FullName, "sentinel.txt");
        await File.WriteAllTextAsync(sentinel, "unchanged");

        try
        {
            var error = await Assert.ThrowsAsync<ArgumentException>(() =>
                new GitCheckoutCommandService(new GitCliService()).CheckoutTagAsync(
                    TestCheckout.At(directory.FullName),
                    "not a tag",
                    new string('a', 40),
                    CancellationToken.None));

            Assert.Contains("tag", error.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("unchanged", await File.ReadAllTextAsync(sentinel));
            Assert.False(Directory.Exists(Path.Combine(directory.FullName, ".git")));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("--quiet")]
    [InlineData("bad branch")]
    [InlineData("../outside")]
    public async Task InvalidBranchSourceFailsBeforeOpeningTheCheckout(string source)
    {
        var service = new GitBranchCommandService(new GitCliService());
        var opened = false;
        ResolveSavedCheckout resolve = _ =>
        {
            opened = true;
            throw new InvalidOperationException("Unexpected checkout lookup.");
        };
        var error = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(resolve, "created", source, default));
        Assert.Contains("Branch name", error.Message);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateBranchAsync(resolve, "created", source, default));
        Assert.False(opened);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BranchCreationRequiresTheSelectedLocalBranchEvenWhenATagRemains(bool checkout)
    {
        using var repository = TemporaryGitRepository.Create();
        var git = Path.Combine(repository.Path, ".git");
        var branch = new GitBranchCommandService(repository.GitCliService);
        var resolve = TestCheckout.At(repository.Path);
        var target = Path.Combine(git, "refs", "heads", "created");
        var master = repository.Master;
        Task Create() => checkout
            ? branch.CreateAsync(resolve, "created", "v-test", default)
            : branch.CreateBranchAsync(resolve, "created", "v-test", default);

        var error = await Assert.ThrowsAsync<GitOperationException>(Create);
        Assert.Contains("v-test", error.Message);
        Assert.False(File.Exists(target));
        Assert.Equal("ref: refs/heads/master", repository.Head);
        Assert.Equal("second\n", File.ReadAllText(Path.Combine(repository.Path, "tracked.txt")));

        RemoteRepositoryTemplate.WriteRef(git, "refs/heads/v-test", master);
        await Create();
        Assert.NotEqual(repository.FirstCommitHash, master);
        Assert.Equal(master, File.ReadAllText(target).Trim());
        Assert.Equal(checkout ? "ref: refs/heads/created" : "ref: refs/heads/master", repository.Head);
        Assert.Equal("second\n", File.ReadAllText(Path.Combine(repository.Path, "tracked.txt")));
    }

    [Fact]
    public async Task CheckoutRejectsAChangedAdminDirectoryAfterReadingTheCommit()
    {
        using var repository = TemporaryGitRepository.Create();
        var resolve = TestCheckout.At(repository.Path);
        var calls = 0;
        var index = Path.Combine(repository.Path, ".git", "index");
        var before = File.ReadAllBytes(index);
        var service = new GitCheckoutCommandService(repository.GitCliService);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CheckoutCommitDetachedAsync(async token =>
            {
                var paths = await resolve(token);
                return ++calls == 1 ? paths : paths with { GitDirectory = paths.GitDirectory + "-moved" };
            }, repository.FirstCommitHash, default));
        Assert.Contains("checkout changed", error.Message);
        Assert.Equal("ref: refs/heads/master", repository.Head);
        Assert.Equal(before, File.ReadAllBytes(index));
        Assert.Equal("second\n", File.ReadAllText(Path.Combine(repository.Path, "tracked.txt")));
    }

    private sealed class TemporaryGitRepository : IDisposable
    {
        private static readonly RepositoryTemplate<string> Template = new(
            "lovelygit-checkout-template-",
            InitializeTemplate);
        private readonly DirectoryInfo _directory;

        private TemporaryGitRepository(
            DirectoryInfo directory,
            GitCliService gitCliService,
            string firstCommitHash)
        {
            _directory = directory;
            GitCliService = gitCliService;
            FirstCommitHash = firstCommitHash;
            Path = directory.FullName;
        }

        public GitCliService GitCliService { get; }

        public string FirstCommitHash { get; }

        public string Path { get; }

        public string Head => File.ReadAllText(System.IO.Path.Combine(Path, ".git", "HEAD")).Trim();

        public string Master => File.ReadAllText(System.IO.Path.Combine(Path, ".git", "refs", "heads", "master")).Trim();

        public static TemporaryGitRepository Create()
        {
            var (directory, firstCommitHash) = Template.CreateCopy("lovelygit-checkout-");
            return new TemporaryGitRepository(directory, new GitCliService(), firstCommitHash);
        }

        private static string InitializeTemplate(DirectoryInfo directory)
        {
            var initial = InitializedRepositoryTemplate.CopyInto(directory, "master");
            var hashes = GitFastImportFixtureSeeder.SeedLinearCommitsAsync(
                directory.FullName, "refs/heads/master", initial,
                [
                    new("2024-01-01T00:00:01Z", "First", Path: "tracked.txt", Content: "first\n"),
                    new("2024-01-01T00:00:02Z", "Second", Path: "tracked.txt", Content: "second\n"),
                ]).GetAwaiter().GetResult();
            new GitCliService().ExecuteBufferedAsync(["reset", "--hard"], directory.FullName)
                .GetAwaiter().GetResult();
            var git = System.IO.Path.Combine(directory.FullName, ".git");
            RemoteRepositoryTemplate.WriteRef(git, "refs/heads/feature/test-branch", hashes[0]);
            RemoteRepositoryTemplate.WriteRef(git, "refs/tags/v-test", hashes[0]);
            return hashes[0];
        }

        public void Dispose() => RepositoryTemplateLifetime.DeleteDirectory(_directory);
    }
}
