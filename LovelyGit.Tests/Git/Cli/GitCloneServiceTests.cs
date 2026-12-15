using ExpressThat.LovelyGit.Services.Git.Cli;

namespace LovelyGit.Tests.Git.Cli;

public sealed class GitCloneServiceTests
{
    [Fact]
    public async Task CloneAsync_ClonesLocalRemoteWithMonotonicProgress()
    {
        using var source = CreateCloneSource();
        using var destination = TemporaryDirectory.Create("lovelygit-clone-destination-");
        var progress = new List<GitCloneProgress>();
        var service = new GitCloneService(new GitCliService());

        var path = await service.CloneAsync(
            Guid.NewGuid(),
            source.Path,
            destination.Path,
            "copy",
            shallow: false,
            recurseSubmodules: false,
            progress.Add,
            CancellationToken.None);

        Assert.Equal(System.IO.Path.Combine(destination.Path, "copy"), path);
        Assert.Equal(path, Assert.Single(Directory.EnumerateFileSystemEntries(destination.Path)));
        Assert.True(Directory.Exists(System.IO.Path.Combine(path, ".git")));
        Assert.Equal("payload", await File.ReadAllTextAsync(System.IO.Path.Combine(path, "sample.txt")));
        Assert.Equal("Preparing", progress[0].Stage);
        Assert.Equal("Complete", progress[^1].Stage);
        Assert.DoesNotContain(progress, item => item.Message.Contains(".lovelygit-", StringComparison.Ordinal));
        Assert.Equal(100, progress[^1].Percent);
        Assert.True(progress.Zip(progress.Skip(1), (left, right) =>
            right.Percent >= left.Percent).All(value => value));
    }

    [Fact]
    public async Task CloneAsync_LosingPublishRacePreservesLocalSourceAndOtherWriter()
    {
        using var source = CreateCloneSource();
        using var parent = TemporaryDirectory.Create("lovelygit-racing-destination-");
        var objects = Path.Combine(source.Path, ".git", "objects");
        // Template copies normalize attributes, while Git creates read-only objects.
        foreach (var file in Directory.EnumerateFiles(objects, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, File.GetAttributes(file) | FileAttributes.ReadOnly);
        }
        var original = Directory.EnumerateFiles(objects, "*", SearchOption.AllDirectories)
            .ToDictionary(path => path, File.GetAttributes);
        Assert.NotEmpty(original);
        var destination = Path.Combine(parent.Path, "copy");
        var sentinel = Path.Combine(destination, "keep.txt");
        var progress = new List<GitCloneProgress>();

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new GitCloneService(new GitCliService()).CloneAsync(
                Guid.NewGuid(), source.Path, parent.Path, "copy", false, false,
                update =>
                {
                    progress.Add(update);
                    if (update.Stage != "Preparing") return;
                    Directory.CreateDirectory(destination);
                    File.WriteAllText(sentinel, "preserved");
                }, CancellationToken.None));

        Assert.Contains("already exists", failure.Message);
        Assert.DoesNotContain(progress, item => item.Stage == "Complete");
        Assert.Equal(destination, Assert.Single(Directory.EnumerateFileSystemEntries(parent.Path)));
        Assert.Equal(sentinel, Assert.Single(Directory.EnumerateFileSystemEntries(destination)));
        Assert.Equal("preserved", File.ReadAllText(sentinel));
        Assert.Equal("payload", File.ReadAllText(Path.Combine(source.Path, "sample.txt")));
        foreach (var (path, attributes) in original)
        {
            Assert.Equal(attributes, File.GetAttributes(path));
        }
    }

    [Theory]
    [InlineData("", "copy", "Repository URL is required")]
    [InlineData("remote", "..", "folder name is not valid")]
    [InlineData("remote", "nested/copy", "folder name is not valid")]
    public async Task CloneAsync_RejectsInvalidInputBeforeCreatingDestination(
        string remote,
        string directoryName,
        string expectedMessage)
    {
        using var parent = TemporaryDirectory.Create("lovelygit-clone-validation-");
        var service = new GitCloneService(new GitCliService());

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => service.CloneAsync(
            Guid.NewGuid(),
            remote,
            parent.Path,
            directoryName,
            shallow: false,
            recurseSubmodules: false,
            _ => { },
            CancellationToken.None));

        Assert.Contains(expectedMessage, exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(Directory.EnumerateFileSystemEntries(parent.Path));
    }

    [Fact]
    public async Task CloneAsync_RejectsExistingDestinationWithoutChangingIt()
    {
        using var parent = TemporaryDirectory.Create("lovelygit-clone-existing-");
        var destination = Directory.CreateDirectory(System.IO.Path.Combine(parent.Path, "copy"));
        var sentinel = System.IO.Path.Combine(destination.FullName, "keep.txt");
        await File.WriteAllTextAsync(sentinel, "unchanged");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new GitCloneService(new GitCliService()).CloneAsync(
                Guid.NewGuid(), System.IO.Path.Combine(parent.Path, "source"), parent.Path, "copy", false, false,
                _ => { }, CancellationToken.None));

        Assert.Contains("already exists", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("unchanged", await File.ReadAllTextAsync(sentinel));
    }

    [Fact]
    public async Task CloneAsync_FailedRemoteRemovesPartialDestination()
    {
        using var parent = TemporaryDirectory.Create("lovelygit-clone-failure-");
        var destination = System.IO.Path.Combine(parent.Path, "copy");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new GitCloneService(new GitCliService()).CloneAsync(
                Guid.NewGuid(),
                System.IO.Path.Combine(parent.Path, "missing-remote"),
                parent.Path,
                "copy",
                false,
                false,
                _ => { },
                CancellationToken.None));

        Assert.Contains("missing-remote", error.Message);
        Assert.False(Directory.Exists(destination));
        Assert.Empty(Directory.EnumerateFileSystemEntries(parent.Path));
    }

    [Fact]
    public async Task CloneAsync_CancelRemovesPartialDestinationAndReleasesOperationId()
    {
        using var parent = TemporaryDirectory.Create("lovelygit-clone-cancel-");
        var operationId = Guid.NewGuid();
        var service = new GitCloneService(new GitCliService());
        var cancelAccepted = false;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.CloneAsync(
            operationId,
            System.IO.Path.Combine(parent.Path, "source"),
            parent.Path,
            "copy",
            false,
            false,
            progress =>
            {
                if (progress.Stage == "Preparing") cancelAccepted = service.Cancel(operationId);
            },
            CancellationToken.None));

        Assert.True(cancelAccepted);
        Assert.False(Directory.Exists(System.IO.Path.Combine(parent.Path, "copy")));
        Assert.False(service.Cancel(operationId));
    }

    [Fact]
    public async Task DeletePartialDestinationAsync_RetriesFilesReleasedByGit()
    {
        using var parent = TemporaryDirectory.Create("lovelygit-clone-cleanup-");
        var destination = new RepositoryDestination(parent.Path, "copy");
        FileStream? pack = null;

        var cleanup = destination.CreateAsync(staging =>
        {
            var packPath = System.IO.Path.Combine(staging, "temporary.pack");
            File.WriteAllText(packPath, "partial pack");
            pack = new FileStream(packPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            throw new OperationCanceledException();
        }, CancellationToken.None);

        try
        {
            await Task.Delay(125);
            if (OperatingSystem.IsWindows()) Assert.False(cleanup.IsCompleted);
        }
        finally
        {
            pack?.Dispose();
        }
        await Assert.ThrowsAsync<OperationCanceledException>(() => cleanup);
        Assert.Empty(Directory.EnumerateFileSystemEntries(parent.Path));
    }

    [Fact]
    public async Task CloneAsync_RequiresOperationIdBeforeMutation()
    {
        using var parent = TemporaryDirectory.Create("lovelygit-clone-operation-");

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            new GitCloneService(new GitCliService()).CloneAsync(
                Guid.Empty, "remote", parent.Path, "copy", false, false,
                _ => { }, CancellationToken.None));

        Assert.Contains("OperationId", exception.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFileSystemEntries(parent.Path));
    }

    private static readonly RepositoryTemplate<string> CloneSource = new(
        "lovelygit-clone-source-template-", directory =>
        {
            InitializedRepositoryTemplate.CopyInto(directory);
            var git = new GitCliService();
            File.WriteAllText(Path.Combine(directory.FullName, "sample.txt"), "payload");
            git.ExecuteBufferedAsync(["add", "sample.txt"], directory.FullName).GetAwaiter().GetResult();
            git.ExecuteBufferedAsync(["commit", "-m", "Add sample"], directory.FullName).GetAwaiter().GetResult();
            return "sample.txt";
        });

    private static TemporaryDirectory CreateCloneSource()
    {
        var directory = TemporaryDirectory.Create("lovelygit-clone-source-");
        CloneSource.CopyInto(new DirectoryInfo(directory.Path));
        return directory;
    }
}

internal sealed class TemporaryDirectory : IDisposable
{
    private readonly DirectoryInfo _directory;

    private TemporaryDirectory(DirectoryInfo directory) => _directory = directory;

    public string Path => _directory.FullName;

    public static TemporaryDirectory Create(string prefix) =>
        new(Directory.CreateTempSubdirectory(prefix));

    public void Dispose()
    {
        foreach (var file in _directory.EnumerateFiles("*", SearchOption.AllDirectories))
        {
            file.Attributes = FileAttributes.Normal;
        }

        _directory.Delete(recursive: true);
    }
}
