using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using LovelyGit.Tests.Data;

namespace LovelyGit.Tests.Git.Reset;

public sealed partial class GitResetCommandServiceTests
{
    public sealed partial class SavedCheckoutTests
    {
        [Fact]
        public async Task RetargetedAdminPathStopsResetEvenIfWorktreePathMatches()
        {
            using var repository = TemporaryGitRepository.Create();
            var root = repository.Path;
            var paths = await TestCheckout.At(root)(default);
            var index = Path.Combine(root, ".git", "index");
            var prior = File.ReadAllBytes(index);
            var redirected = paths with { GitDirectory = Path.Combine(root, "other.git") };
            var first = true;
            ValueTask<GitRepositoryPaths> Resolve(CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                var result = first ? paths : redirected;
                first = false;
                return ValueTask.FromResult(result);
            }

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                repository.Service.ResetCurrentBranchToCommitAsync(
                    Resolve, repository.FirstCommitHash, GitResetMode.Hard, default));
            Assert.Contains("checkout changed", error.Message);
            Assert.Equal(repository.SecondCommitHash, repository.HeadHash);
            Assert.Equal(prior, File.ReadAllBytes(index));
            Assert.Equal("after", File.ReadAllText(Path.Combine(root, "file.txt")));
        }

        [Theory]
        [InlineData("review", 2, true)]
        [InlineData("reset", 2, true)]
        [InlineData("undo", 2, true)]
        [InlineData("discard", 2, true)]
        [InlineData("clean", 2, true)]
        [InlineData("discard", 3, false)]
        [InlineData("discard", 4, true)]
        public async Task MissingOrReplacedFolderStopsBeforeNextWrite(
            string action, int interruptAt, bool replace)
        {
            using var fixture = new KnownRepositoryFixture();
            using var original = TemporaryGitRepository.Create();
            using var replacement = TemporaryGitRepository.Create();
            var root = original.Path;
            var parked = Path.Combine(fixture.RootPath, "parked");
            var store = fixture.Repositories;
            var saved = await store.RegisterAsync(root);
            var index = Path.Combine(".git", "index");
            var prior = File.ReadAllBytes(Path.Combine(root, index));
            var otherIndex = File.ReadAllBytes(Path.Combine(replacement.Path, index));
            File.WriteAllText(Path.Combine(root, "file.txt"), "edit");
            File.WriteAllText(Path.Combine(root, "new.txt"), "draft");
            File.WriteAllText(Path.Combine(replacement.Path, "file.txt"), "other edit");
            File.WriteAllText(Path.Combine(replacement.Path, "new.txt"), "other draft");
            var service = new WorkingTreeIndexService(new GitCliService());
            var files = new List<WorkingTreeChangedFile>
            {
                new() { Path = "new.txt", Group = WorkingTreeChangeGroup.Untracked },
            };
            if (action != "clean")
            {
                files.Add(new() { Path = "file.txt", Group = WorkingTreeChangeGroup.Unstaged });
            }
            var review = action is "discard" or "clean"
                ? await WorkingTreeIndexService.ReviewDiscardAsync(TestCheckout.At(root), files, default)
                : null;

            Task Execute(ResolveSavedCheckout resolve)
            {
                var checks = 0;
                ValueTask<GitRepositoryPaths> Resolve(CancellationToken token)
                {
                    if (++checks == interruptAt)
                    {
                        Directory.Move(root, parked);
                        if (replace) Directory.Move(replacement.Path, root);
                    }
                    return resolve(token);
                }

                return action switch
                {
                    "reset" => original.Service.ResetCurrentBranchToCommitAsync(
                        Resolve, original.FirstCommitHash, GitResetMode.Hard, default),
                    "undo" => new UndoLastCommitService(new HeadCommitMessageService(), original.Service)
                        .UndoAsync(Resolve, original.SecondCommitHash, "refs/heads/main", default),
                    "review" => WorkingTreeIndexService.ReviewDiscardAsync(Resolve, files, default),
                    _ => service.DiscardChangesAsync(Resolve, files, default, review),
                };
            }

            var restored = interruptAt > 2;
            try
            {
                var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    store.WithVerifiedCheckoutAsync(saved.Id, Execute));
                Assert.Contains(replace ? "different checkout" : "saved folder", error.Message);
                Assert.Equal(restored, error.Message.Contains("Tracked files were restored", StringComparison.Ordinal));
                Assert.Equal(saved, Assert.Single(await store.GetAllAsync()));
            }
            finally
            {
                if (Directory.Exists(parked))
                {
                    if (Directory.Exists(root)) Directory.Move(root, replacement.Path);
                    Directory.Move(parked, root);
                }
            }

            Assert.Equal(original.SecondCommitHash, original.HeadHash);
            Assert.Equal(replacement.SecondCommitHash, replacement.HeadHash);
            Assert.Equal(restored ? "after" : "edit", File.ReadAllText(Path.Combine(root, "file.txt")));
            Assert.Equal("draft", File.ReadAllText(Path.Combine(root, "new.txt")));
            if (!restored) Assert.Equal(prior, File.ReadAllBytes(Path.Combine(root, index)));
            Assert.Equal(otherIndex, File.ReadAllBytes(Path.Combine(replacement.Path, index)));
            Assert.Equal("other edit", File.ReadAllText(Path.Combine(replacement.Path, "file.txt")));
            Assert.Equal("other draft", File.ReadAllText(Path.Combine(replacement.Path, "new.txt")));
            await store.RemoveAsync(saved.Id);
            Assert.Empty(await store.GetAllAsync());
        }
    }
}
