using ExpressThat.LovelyGit.Services.Git.Checkout;
using ExpressThat.LovelyGit.Services.Git.Cli;

namespace LovelyGit.Tests.Git.Checkout;

public sealed partial class GitCheckoutCommandServiceTests
{
    [Theory]
    [InlineData("")]
    [InlineData("HEAD")]
    [InlineData("1234567")]
    [InlineData("123456789012345678901234567890123456789x")]
    public async Task TagCheckoutRequiresAFullReviewHashBeforeDiscovery(string review)
    {
        var opened = false;
        var error = await Assert.ThrowsAsync<ArgumentException>(() =>
            new GitCheckoutCommandService(new GitCliService()).CheckoutTagAsync(_ =>
            {
                opened = true;
                throw new InvalidOperationException("Unexpected checkout lookup.");
            }, "v-test", review, default));
        Assert.Contains("review", error.Message);
        Assert.False(opened);
    }

    [Fact]
    public async Task PackedNestedAnnotationChecksOutTheReviewedCommit()
    {
        using var repository = TemporaryGitRepository.Create();
        var git = repository.GitCliService;
        var root = repository.Path;
        await git.ExecuteBufferedAsync(["tag", "-a", "inner", "-m", "First", repository.FirstCommitHash], root);
        await git.ExecuteBufferedAsync(["tag", "-a", "outer", "-m", "Nested", "refs/tags/inner"], root);
        var annotation = File.ReadAllText(Path.Combine(root, ".git", "refs", "tags", "outer")).Trim();
        var resolve = TestCheckout.At(root);
        var sidebar = await GitCheckoutCommandService.ReviewTagAsync(resolve, "outer", annotation, default);
        Assert.Equal(repository.FirstCommitHash, sidebar.CommitHash);
        Assert.Equal("First", sidebar.Subject);
        await git.ExecuteBufferedAsync(["pack-refs", "--all"], root);
        Assert.False(File.Exists(Path.Combine(root, ".git", "refs", "tags", "outer")));
        var graph = await GitCheckoutCommandService.ReviewTagAsync(resolve, "outer", repository.FirstCommitHash, default);
        Assert.Equal(sidebar, graph);
        Assert.Equal(sidebar, await GitCheckoutCommandService.ReviewTagAsync(resolve, "outer", annotation, default));
        var service = new GitCheckoutCommandService(git);
        var rejected = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CheckoutTagAsync(resolve, "outer", annotation, default));
        Assert.Contains("moved", rejected.Message);
        Assert.Equal("ref: refs/heads/master", repository.Head);
        Assert.Equal("second\n", File.ReadAllText(Path.Combine(root, "tracked.txt")));
        await new GitCheckoutCommandService(git).CheckoutTagAsync(
            TestCheckout.At(root), "outer", repository.FirstCommitHash.ToUpperInvariant(), default);
        Assert.Equal(repository.FirstCommitHash, repository.Head);
        Assert.Equal("first\n", File.ReadAllText(Path.Combine(root, "tracked.txt")));
    }

    [Fact]
    public async Task TagUpdateAfterValidationCannotRedirectGit()
    {
        using var repository = TemporaryGitRepository.Create();
        var resolve = TestCheckout.At(repository.Path);
        var calls = 0;
        var git = Path.Combine(repository.Path, ".git");
        var master = repository.Master;
        await new GitCheckoutCommandService(repository.GitCliService).CheckoutTagAsync(token =>
        {
            if (++calls == 2) RemoteRepositoryTemplate.WriteRef(git, "refs/tags/v-test", master);
            return resolve(token);
        }, "v-test", repository.FirstCommitHash, default);
        Assert.Equal(master, File.ReadAllText(Path.Combine(git, "refs", "tags", "v-test")).Trim());
        Assert.Equal(repository.FirstCommitHash, repository.Head);
        Assert.Equal("first\n", File.ReadAllText(Path.Combine(repository.Path, "tracked.txt")));
    }

    [Theory]
    [InlineData("blob")]
    [InlineData("missing")]
    [InlineData("foreign hash")]
    public async Task NonCommitAndMissingTagObjectsDoNotChangeCheckout(string failure)
    {
        using var repository = TemporaryGitRepository.Create();
        var root = repository.Path;
        var git = Path.Combine(root, ".git");
        var index = File.ReadAllBytes(Path.Combine(git, "index"));
        var expected = repository.FirstCommitHash;
        var target = failure switch
        {
            "blob" => (await repository.GitCliService.ExecuteBufferedAsync(
                ["hash-object", "tracked.txt"], root)).StandardOutput.Trim(),
            "missing" => new string('f', 40),
            _ => expected,
        };
        if (failure == "foreign hash") expected = new string('a', 64);
        RemoteRepositoryTemplate.WriteRef(git, "refs/tags/v-test", target);
        var service = new GitCheckoutCommandService(repository.GitCliService);
        Task Checkout() => service.CheckoutTagAsync(TestCheckout.At(root), "v-test", expected, default);
        if (failure == "missing")
        {
            var error = await Assert.ThrowsAsync<FileNotFoundException>(Checkout);
            Assert.Contains(target, error.Message);
        }
        else
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(Checkout);
            Assert.Contains(failure == "blob" ? "does not point to a commit" : "moved", error.Message);
        }
        Assert.Equal("ref: refs/heads/master", repository.Head);
        Assert.Equal(index, File.ReadAllBytes(Path.Combine(git, "index")));
        Assert.Equal("second\n", File.ReadAllText(Path.Combine(root, "tracked.txt")));
    }
}
