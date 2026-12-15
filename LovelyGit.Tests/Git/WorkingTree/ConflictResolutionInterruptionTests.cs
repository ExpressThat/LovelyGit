using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class ConflictResolutionInterruptionTests(ConflictRepositoryFixture fixture)
    : IClassFixture<ConflictRepositoryFixture>
{
    [Theory]
    [InlineData("before-install")]
    [InlineData("during-install")]
    [InlineData("staged")]
    [InlineData("cancelled")]
    public async Task SaveRespectsConcurrentEditsAndCancellation(string interruption)
    {
        using var repo = fixture.CreateCopy();
        using var cancellation = new CancellationTokenSource();
        const string path = "shared.txt";
        var target = Path.Combine(repo.Path, path);
        var original = File.ReadAllText(target);
        var index = Path.Combine(repo.Path, ".git", "index");
        var expectedIndex = File.ReadAllBytes(index);
        var service = new ConflictResolutionService(new WorkingTreeIndexService(repo.Git));
        var read = await service.ReadAsync(repo.Path, path, CommitDiffViewMode.SideBySide, false, default);
        var interrupted = false;

        async ValueTask<GitRepositoryPaths> Resolve(CancellationToken token)
        {
            var paths = await TestCheckout.At(repo.Path)(token);
            if (interrupted) return paths;
            if (interruption == "before-install")
            {
                if (!Directory.EnumerateFiles(repo.Path, "*.lovelygit-result-*").Any()) return paths;
                File.WriteAllText(target, "edited before");
            }
            else
            {
                if (File.ReadAllText(target) != "candidate") return paths;
                if (interruption == "during-install") File.WriteAllText(target, "edited during");
                if (interruption == "staged")
                {
                    await repo.RunGitAsync("add", "--", path);
                    expectedIndex = File.ReadAllBytes(index);
                }
                if (interruption == "cancelled") cancellation.Cancel();
            }
            interrupted = true;
            return paths;
        }

        Task Save() => service.ResolveAsync(Resolve, path, read.WorktreeFingerprint,
            "candidate", null, false, cancellation.Token);
        if (interruption == "cancelled")
            await Assert.ThrowsAnyAsync<OperationCanceledException>(Save);
        else
        {
            var failure = await Assert.ThrowsAsync<InvalidOperationException>(Save);
            Assert.Contains(interruption == "staged" ? "stage" : "changed", failure.Message);
        }

        Assert.True(interrupted);
        Assert.Equal(expectedIndex, File.ReadAllBytes(index));
        Assert.Equal(interruption switch
        {
            "before-install" => "edited before",
            "during-install" => "edited during",
            "staged" => "candidate",
            _ => original,
        }, File.ReadAllText(target));
        Assert.Empty(Directory.EnumerateFiles(repo.Path, "*.lovelygit-result-*"));
        var backups = Directory.GetFiles(repo.Path, "*.lovelygit-backup-*");
        if (interruption is "during-install" or "staged")
            Assert.Equal(original, File.ReadAllText(Assert.Single(backups)));
        else
            Assert.Empty(backups);
    }
}
