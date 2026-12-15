using ExpressThat.LovelyGit.Services.Git.Cli;

namespace LovelyGit.Tests.Git.Cli;

public sealed class RepositoryDestinationTests
{
    [Fact]
    public async Task DisappearingParentIsNotSilentlyRecreated()
    {
        using var root = TemporaryDirectory.Create("lovelygit-disconnected-");
        var parent = Directory.CreateDirectory(Path.Combine(root.Path, "workspace"));
        var destination = new RepositoryDestination(parent.FullName, "project");
        parent.Delete();

        var failure = await Assert.ThrowsAsync<DirectoryNotFoundException>(() =>
            destination.CreateAsync(_ => throw new InvalidOperationException("Unexpected Git invocation."),
                CancellationToken.None));

        Assert.Contains("destination folder", failure.Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(root.Path));
    }

    [Fact]
    public async Task EmptyFolderCreatedDuringWorkIsNotReplaced()
    {
        using var parent = TemporaryDirectory.Create("lovelygit-empty-race-");
        var destination = new RepositoryDestination(parent.Path, "copy");
        var final = Path.Combine(parent.Path, "copy");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            destination.CreateAsync(staging =>
            {
                Directory.CreateDirectory(Path.Combine(staging, ".git"));
                Directory.CreateDirectory(final);
                return Task.CompletedTask;
            }, CancellationToken.None));

        Assert.Contains("already exists", error.Message);
        Assert.Equal(final, Assert.Single(Directory.EnumerateFileSystemEntries(parent.Path)));
        Assert.Empty(Directory.EnumerateFileSystemEntries(final));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CannotReplaceAnotherWriterAtPublishTime(bool directory)
    {
        using var parent = TemporaryDirectory.Create("lovelygit-publish-race-");
        var destination = new RepositoryDestination(parent.Path, "copy");
        var final = Path.Combine(parent.Path, "copy");
        var marker = directory ? Path.Combine(final, "keep.txt") : final;

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            destination.CreateAsync(staging =>
            {
                Assert.False(Path.Exists(final));
                Directory.CreateDirectory(Path.Combine(staging, ".git"));
                if (directory) Directory.CreateDirectory(final);
                File.WriteAllText(marker, "other writer");
                return Task.CompletedTask;
            }, CancellationToken.None));

        Assert.Contains("already exists", error.Message);
        Assert.Equal("other writer", File.ReadAllText(marker));
        Assert.Equal(final, Assert.Single(Directory.EnumerateFileSystemEntries(parent.Path)));
        if (directory) Assert.Equal(marker, Assert.Single(Directory.EnumerateFileSystemEntries(final)));
    }

    [Fact]
    public async Task LateCancellationCleansReadOnlyFilesAndAllowsRetry()
    {
        using var parent = TemporaryDirectory.Create("lovelygit-cancel-staging-");
        var destination = new RepositoryDestination(parent.Path, "project");
        using var cancellation = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            destination.CreateAsync(staging =>
            {
                var git = Directory.CreateDirectory(Path.Combine(staging, ".git"));
                var file = Path.Combine(git.FullName, "temporary.pack");
                File.WriteAllText(file, "partial pack");
                File.SetAttributes(file, FileAttributes.ReadOnly);
                cancellation.Cancel();
                return Task.CompletedTask;
            }, cancellation.Token));

        Assert.Empty(Directory.EnumerateFileSystemEntries(parent.Path));
        var result = await destination.CreateAsync(staging =>
        {
            Directory.CreateDirectory(Path.Combine(staging, ".git"));
            return Task.CompletedTask;
        }, CancellationToken.None);
        Assert.Equal(Path.Combine(parent.Path, "project"), result);
        Assert.True(Directory.Exists(Path.Combine(result, ".git")));
        Assert.Equal(result, Assert.Single(Directory.EnumerateFileSystemEntries(parent.Path)));
    }

    [Fact]
    public async Task PersistentCleanupFailureIdentifiesTheTemporaryFolderAndPreservesTheCause()
    {
        using var parent = TemporaryDirectory.Create("lovelygit-cleanup-blocked-");
        var destination = new RepositoryDestination(parent.Path, "copy");
        var cause = new IOException("Operation interrupted.");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            destination.CreateAsync(staging =>
            {
                Directory.Delete(staging);
                File.WriteAllText(staging, "replacement");
                throw cause;
            }, CancellationToken.None));

        var replacement = Assert.Single(Directory.EnumerateFileSystemEntries(parent.Path));
        Assert.NotEqual(Path.Combine(parent.Path, "copy"), replacement);
        Assert.Contains(replacement, error.Message);
        Assert.Equal("replacement", File.ReadAllText(replacement));
        Assert.Contains(cause, Assert.IsType<AggregateException>(error.InnerException).InnerExceptions);
    }

    [Fact]
    public async Task MissingGitDirectoryIsNeverPublished()
    {
        using var parent = TemporaryDirectory.Create("lovelygit-incomplete-");
        var destination = new RepositoryDestination(parent.Path, "copy");
        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            destination.CreateAsync(_ => Task.CompletedTask, CancellationToken.None));
        Assert.Contains("without creating a repository", error.Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(parent.Path));
    }

    [Theory]
    [InlineData("   ", "project", "Destination folder is required")]
    [InlineData("relative", "project", "absolute path")]
    [InlineData(null, ".git", "folder name is not valid")]
    [InlineData(null, ".GIT", "folder name is not valid")]
    [InlineData(null, ".git.", "folder name is not valid")]
    [InlineData(null, "sub\\project", "folder name is not valid")]
    public async Task InvalidDestinationsAreRejectedBeforeGitOrDiskChanges(
        string? parentPath, string name, string message)
    {
        using var parent = TemporaryDirectory.Create("lovelygit-path-check-");
        var selected = parentPath ?? parent.Path;
        var canceled = new CancellationToken(canceled: true);
        var git = new GitCliService();
        var clone = await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            new GitCloneService(git).CloneAsync(Guid.NewGuid(), "remote", selected, name,
                false, false, _ => Assert.Fail("Invalid clone started."), canceled));
        var init = await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            new GitInitializeService(git).InitializeAsync(selected, name, "main", canceled));

        Assert.Contains(message, clone.Message);
        Assert.Contains(message, init.Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(parent.Path));
    }

    [Fact]
    public async Task CancellationDuringPreparationDoesNotDeleteACompetingFolder()
    {
        using var parent = TemporaryDirectory.Create("lovelygit-cancel-race-");
        var destination = Path.Combine(parent.Path, "copy");
        var sentinel = Path.Combine(destination, "keep.txt");
        var service = new GitCloneService(new GitCliService());
        var operation = Guid.NewGuid();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.CloneAsync(
            operation, Path.Combine(parent.Path, "source"), parent.Path, "copy", false, false,
            progress =>
            {
                Assert.Equal("Preparing", progress.Stage);
                Directory.CreateDirectory(destination);
                File.WriteAllText(sentinel, "safe");
                Assert.True(service.Cancel(operation));
            },
            CancellationToken.None));

        Assert.Equal("safe", File.ReadAllText(sentinel));
        Assert.Equal(destination, Assert.Single(Directory.EnumerateFileSystemEntries(parent.Path)));
        Assert.False(service.Cancel(operation));
    }

    [Fact]
    public async Task PreparingFailurePreservesFolderCreatedByAnotherProcess()
    {
        using var parent = TemporaryDirectory.Create("lovelygit-racing-clone-");
        var destination = Path.Combine(parent.Path, "copy");
        var sentinel = Path.Combine(destination, "keep.txt");
        var service = new GitCloneService(new GitCliService());
        var operation = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<IOException>(() => service.CloneAsync(
            operation, Path.Combine(parent.Path, "source"), parent.Path, "copy", false, false,
            progress =>
            {
                Assert.Equal("Preparing", progress.Stage);
                Directory.CreateDirectory(destination);
                File.WriteAllText(sentinel, "owned elsewhere");
                throw new IOException("Progress channel closed.");
            },
            CancellationToken.None));

        Assert.Equal("Progress channel closed.", error.Message);
        Assert.True(File.Exists(sentinel), "Rollback deleted another process's destination.");
        Assert.Equal("owned elsewhere", File.ReadAllText(sentinel));
        Assert.Equal(destination, Assert.Single(Directory.EnumerateFileSystemEntries(parent.Path)));
        Assert.False(service.Cancel(operation));
    }
}
