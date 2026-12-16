using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using LovelyGit.Tests.Git.Cli;

namespace LovelyGit.Tests.Git;

public sealed class RepositoryTemplateTests
{
    [Fact]
    public async Task DivergedCopiesTargetTheirOwnBareRemoteAndPreserveTheCommonSeed()
    {
        using var divergent = TemporaryRemoteGitRepository.CreateDiverged();
        using var clean = TemporaryRemoteGitRepository.Create();
        Assert.NotEqual(clean.BarePath, divergent.BarePath);
        Assert.Equal(divergent.BarePath, divergent.RemoteUrl("origin"));
        Assert.Equal(clean.BarePath, clean.RemoteUrl("origin"));
        Assert.NotEqual(divergent.Head(divergent.ClonePath), divergent.Head(divergent.BarePath));
        Assert.Equal(clean.Head(clean.ClonePath), clean.Head(clean.BarePath));
        Assert.NotEqual(clean.Head(clean.BarePath), divergent.Head(divergent.BarePath));
        Assert.Equal("initial", File.ReadAllText(Path.Combine(clean.ClonePath, "local.txt")));
        Assert.Equal("local change", File.ReadAllText(Path.Combine(divergent.ClonePath, "local.txt")));
        Assert.Equal("initial", File.ReadAllText(Path.Combine(divergent.ClonePath, "remote.txt")));
        var local = await new HeadCommitMessageService().GetAsync(divergent.ClonePath, default);
        var tracking = File.ReadAllText(Path.Combine(
            divergent.ClonePath, ".git", "refs", "remotes", "origin", "master")).Trim();
        Assert.Equal(local.FirstParentHash, tracking);
        Assert.NotEqual(divergent.Head(divergent.BarePath), tracking);
    }

    [Theory]
    [InlineData("main")]
    [InlineData("master")]
    public void GitSeedsDoNotInheritMachineTemplates(string branch)
    {
        using var folder = WorkingTree.TemporaryDirectory.Create("lovelygit-seed-layout-");
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(folder.Path), branch);
        var git = Path.Combine(folder.Path, ".git");
        Assert.Equal($"ref: refs/heads/{branch}", File.ReadAllText(Path.Combine(git, "HEAD")).Trim());
        Assert.Equal(hash, File.ReadAllText(Path.Combine(git, "refs", "heads", branch)).Trim());
        Assert.True(Directory.Exists(Path.Combine(git, "info")));
        var hooks = Path.Combine(git, "hooks");
        Assert.False(Directory.Exists(hooks) && Directory.EnumerateFiles(hooks).Any(),
            "The shared seed copied machine-specific hook files.");
    }

    [Fact]
    public void PreparedCopies_AreExclusiveAndInitializeOnlyOnce()
    {
        var initializationCount = new int[1];
        var template = new RepositoryTemplate<int>(
            "lovelygit-template-test-",
            directory => Initialize(directory, initializationCount));
        template.PrepareCopies(2);
        var (first, firstState) = template.CreateCopy("unused-first-");
        var (second, secondState) = template.CreateCopy("unused-second-");
        try
        {
            File.WriteAllText(Path.Combine(first.FullName, "fixture.txt"), "changed");

            Assert.Equal(1, initializationCount[0]);
            Assert.Equal(1, firstState);
            Assert.Equal(1, secondState);
            Assert.Equal("fixture", File.ReadAllText(Path.Combine(second.FullName, "fixture.txt")));
            Assert.NotEqual(first.FullName, second.FullName);
            // Unclaimed copies must be recoverable through the same process root as the seed.
            using var process = System.Diagnostics.Process.GetCurrentProcess();
            var owner = $"{process.Id}|{process.StartTime.ToUniversalTime().Ticks}";
            foreach (var copy in new[] { first, second })
            {
                var parent = Assert.IsType<DirectoryInfo>(copy.Parent);
                Assert.StartsWith("lovelygit-template-process-", parent.Name);
                Assert.Equal(owner, File.ReadAllText(Path.Combine(parent.FullName, ".owner")));
            }
        }
        finally
        {
            first.Delete(recursive: true);
            second.Delete(recursive: true);
        }
    }

    [Fact]
    public void LifetimeCleanup_RemovesReadOnlyGitStyleFiles()
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-template-cleanup-");
        var file = new FileInfo(Path.Combine(directory.FullName, "object"));
        File.WriteAllText(file.FullName, "immutable");
        file.IsReadOnly = true;

        RepositoryTemplateLifetime.DeleteDirectory(directory);

        Assert.False(directory.Exists);
    }

    [Fact]
    public void LifetimeCleanup_LeavesAnActivelyOwnedRootUntouched()
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-owned-root-");
        var ownerPath = Path.Combine(directory.FullName, ".owner");
        using (var process = System.Diagnostics.Process.GetCurrentProcess())
        {
            File.WriteAllText(
                ownerPath,
                $"{process.Id}|{process.StartTime.ToUniversalTime().Ticks}");
            Assert.False(RepositoryTemplateLifetime.TryDeleteRoot(directory, TimeSpan.Zero));
            Assert.True(directory.Exists);
        }

        File.WriteAllText(ownerPath, $"{int.MaxValue}|0");
        Assert.True(RepositoryTemplateLifetime.TryDeleteRoot(directory, TimeSpan.Zero));
        Assert.False(directory.Exists);
    }

    [Fact]
    public void LifetimeCleanup_LeavesMalformedOwnershipForSafeInspection()
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-malformed-owner-");
        var ownerPath = Path.Combine(directory.FullName, ".owner");
        File.WriteAllText(ownerPath, "not-an-owner");

        Assert.False(RepositoryTemplateLifetime.TryDeleteRoot(directory, TimeSpan.Zero));
        Assert.True(directory.Exists);

        File.Delete(ownerPath);
        RepositoryTemplateLifetime.DeleteDirectory(directory);
    }

    private static int Initialize(DirectoryInfo directory, int[] count)
    {
        File.WriteAllText(Path.Combine(directory.FullName, "fixture.txt"), "fixture");
        return ++count[0];
    }
}
