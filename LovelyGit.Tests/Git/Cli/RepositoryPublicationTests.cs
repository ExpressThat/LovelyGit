using ExpressThat.LovelyGit.Services.Git.Cli;

namespace LovelyGit.Tests.Git.Cli;

public sealed class RepositoryPublicationTests
{
    [Fact]
    public async Task ReleasingAFileHandleAfterTheFirstRenameAllowsPublication()
    {
        using var parent = TemporaryDirectory.Create("lovelygit-publish-handle-");
        var destination = new RepositoryDestination(parent.Path, "copy");
        var calls = 0;
        var result = await destination.CreateAsync(Populate, default, (staging, final) =>
        {
            using var handle = ++calls == 1
                ? File.Open(Path.Combine(staging, "readme.txt"), FileMode.Open, FileAccess.Read, FileShare.None)
                : null;
            Directory.Move(staging, final);
        });
        Assert.Equal(Path.Combine(parent.Path, "copy"), result);
        Assert.Equal("Complete", File.ReadAllText(Path.Combine(result, "readme.txt")));
        Assert.Equal(result, Assert.Single(Directory.EnumerateFileSystemEntries(parent.Path)));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(32)]
    [InlineData(33)]
    public async Task TransientMoveFailurePublishesTheSamePreparedTreeOnce(int errorCode)
    {
        using var parent = TemporaryDirectory.Create("lovelygit-publish-busy-");
        var destination = new RepositoryDestination(parent.Path, "copy");
        var calls = 0;
        string? original = null;
        var result = await destination.CreateAsync(staging =>
        {
            Assert.Null(original);
            original = staging;
            return Populate(staging);
        }, default, (staging, final) =>
        {
            Assert.Equal(original, staging);
            Assert.False(Path.Exists(final));
            Assert.Equal("Complete", File.ReadAllText(Path.Combine(staging, "readme.txt")));
            if (++calls == 1) throw Busy(errorCode);
            Directory.Move(staging, final);
        });

        Assert.True(calls >= 2);
        Assert.Equal(Path.Combine(parent.Path, "copy"), result);
        Assert.Equal(result, Assert.Single(Directory.EnumerateFileSystemEntries(parent.Path)));
        Assert.Equal("Complete", File.ReadAllText(Path.Combine(result, "readme.txt")));
        Assert.True(Directory.Exists(Path.Combine(result, ".git")));
    }

    [Fact]
    public async Task CancellationBetweenAttemptsCleansStagingAndAllowsAnotherTry()
    {
        using var parent = TemporaryDirectory.Create("lovelygit-publish-cancel-");
        var destination = new RepositoryDestination(parent.Path, "copy");
        using var cancellation = new CancellationTokenSource();
        var calls = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            destination.CreateAsync(Populate, cancellation.Token, (_, _) =>
            {
                calls++;
                cancellation.Cancel();
                throw Busy(32);
            }));

        Assert.Equal(1, calls);
        Assert.Empty(Directory.EnumerateFileSystemEntries(parent.Path));
        var final = await destination.CreateAsync(Populate, default);
        Assert.Equal("Complete", File.ReadAllText(Path.Combine(final, "readme.txt")));
    }

    [Fact]
    public async Task ConcurrentDestinationWinsEvenDuringPublicationRetry()
    {
        using var parent = TemporaryDirectory.Create("lovelygit-publish-conflict-");
        var destination = new RepositoryDestination(parent.Path, "copy");
        var calls = 0;
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            destination.CreateAsync(Populate, default, (staging, final) =>
            {
                if (++calls == 1) throw Busy(5);
                Directory.CreateDirectory(final);
                File.WriteAllText(Path.Combine(final, "other.txt"), "Other project");
                Directory.Move(staging, final);
            }));

        Assert.Contains("already exists", error.Message);
        Assert.Equal(2, calls);
        var folder = Assert.Single(Directory.EnumerateFileSystemEntries(parent.Path));
        Assert.Equal(Path.Combine(parent.Path, "copy"), folder);
        Assert.Equal("Other project", File.ReadAllText(Assert.Single(Directory.EnumerateFiles(folder))));
        Assert.False(Directory.Exists(Path.Combine(folder, ".git")));
    }

    [Fact]
    public async Task DisappearingMetadataStopsRetriesWithoutPublishingAnIncompleteCheckout()
    {
        using var parent = TemporaryDirectory.Create("lovelygit-publish-missing-");
        var destination = new RepositoryDestination(parent.Path, "copy");
        var calls = 0;
        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            destination.CreateAsync(Populate, default, (staging, _) =>
            {
                calls++;
                Directory.Delete(Path.Combine(staging, ".git"));
                throw Busy(32);
            }));
        Assert.Contains("without creating a repository", error.Message);
        Assert.Equal(1, calls);
        Assert.Empty(Directory.EnumerateFileSystemEntries(parent.Path));
    }

    [Theory]
    [InlineData(32, true)]
    [InlineData(112, false)]
    public async Task PermanentFailurePreservesTheErrorAndNeverPublishes(int code, bool retry)
    {
        using var parent = TemporaryDirectory.Create("lovelygit-publish-error-");
        var destination = new RepositoryDestination(parent.Path, "copy");
        var calls = 0;
        var cause = Busy(code);
        var error = await Assert.ThrowsAsync<IOException>(() =>
            destination.CreateAsync(Populate, default, (_, _) =>
            {
                Assert.True(++calls <= 6);
                throw cause;
            }));

        Assert.Equal(retry, calls > 1);
        Assert.Same(cause, error);
        Assert.Empty(Directory.EnumerateFileSystemEntries(parent.Path));
    }

    private static IOException Busy(int code) =>
        new("Directory is unavailable.", unchecked((int)0x80070000) | code);

    private static Task Populate(string staging)
    {
        Directory.CreateDirectory(Path.Combine(staging, ".git"));
        File.WriteAllText(Path.Combine(staging, "readme.txt"), "Complete");
        return Task.CompletedTask;
    }
}
