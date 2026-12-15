using System.Text.Json.Serialization.Metadata;
using System.Threading.Channels;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using LovelyGit.Tests.Git.Cli;

namespace LovelyGit.Tests.Git.WorkingTree;

[Collection(CollectionName)]
public sealed partial class WorkingTreeLocationTests
{
    internal const string CollectionName = "Working tree location notifications";

    [Fact]
    public async Task NotificationsCarryTheOwningRepositoryAcrossTabSwitches()
    {
        using var root = TemporaryDirectory.Create("lovelygit-identity-");
        var first = CreateRepository(root.Path, "first");
        var second = CreateRepository(root.Path, "second");
        var messages = new Changes();
        using var watcher = new WorkingTreeWatcherService(messages, null!);
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        await watcher.SwitchActiveRepositoryAsync(firstId, first);
        File.WriteAllText(Path.Combine(first, "first.txt"), "first");
        var change = await messages.ChangeAsync();
        Assert.Equal(firstId, change.RepositoryId);
        Assert.Contains(change.ObservedChanges, item => item.Path == "first.txt");

        await watcher.SwitchActiveRepositoryAsync(secondId, second);
        File.WriteAllText(Path.Combine(first, "ignored.txt"), "old");
        File.WriteAllText(Path.Combine(second, "second.txt"), "second");
        change = await messages.ChangeAsync();
        Assert.Equal(secondId, change.RepositoryId);
        Assert.Contains(change.ObservedChanges, item => item.Path == "second.txt");
        Assert.DoesNotContain(change.ObservedChanges, item => item.Path == "ignored.txt");
        File.WriteAllText(Path.Combine(second, ".git", "HEAD"), "ref: refs/heads/new\n");
        Assert.Equal(secondId, (await messages.GraphAsync()).RepositoryId);
    }

    [Fact]
    public async Task MovingActiveFolderOutAndBackResumesFileEventsWithoutASettingsChange()
    {
        using var root = TemporaryDirectory.Create("lovelygit-return-");
        var selected = CreateRepository(root.Path, "selected");
        var offline = Path.Combine(root.Path, "away");
        var id = Guid.NewGuid();
        var messages = new Changes();
        using var watcher = new WorkingTreeWatcherService(messages, null!);
        await watcher.SwitchActiveRepositoryAsync(id, selected);

        Directory.Move(selected, offline);
        Assert.Equal(id, (await messages.LocationAsync()).RepositoryId);
        Assert.False(Directory.Exists(selected));
        File.WriteAllText(Path.Combine(offline, "offline.txt"), "offline");

        Directory.Move(offline, selected);
        Assert.Equal(id, (await messages.LocationAsync()).RepositoryId);
        File.WriteAllText(Path.Combine(selected, "restored.txt"), "restored");
        var change = await messages.ChangeAsync();
        Assert.Equal(id, change.RepositoryId);
        Assert.Contains(change.ObservedChanges, file => file.Path == "restored.txt");
        Assert.DoesNotContain(change.ObservedChanges, file => file.Path == "offline.txt");
        Assert.Equal("offline", File.ReadAllText(Path.Combine(selected, "offline.txt")));
    }

    [Fact]
    public async Task MissingAtStartupWatchesOnlyTheSelectedNameAndStopsWhenDeselected()
    {
        using var root = TemporaryDirectory.Create("lovelygit-selection-");
        var selected = Path.Combine(root.Path, "selected");
        var old = Path.Combine(root.Path, "old");
        var other = CreateRepository(root.Path, "other");
        var original = CreateRepository(root.Path, "original");
        var id = Guid.NewGuid();
        var messages = new Changes();
        using var watcher = new WorkingTreeWatcherService(messages, null!);
        await watcher.SwitchActiveRepositoryAsync(Guid.NewGuid(), old);
        await watcher.SwitchActiveRepositoryAsync(id, selected);
        Directory.Move(other, old);
        Directory.Move(original, selected);
        Assert.Equal(id, (await messages.LocationAsync()).RepositoryId);
        File.WriteAllText(Path.Combine(selected, "available.txt"), "yes");
        Assert.Equal(id, (await messages.ChangeAsync()).RepositoryId);

        await watcher.SwitchActiveRepositoryAsync(null);
        Directory.Move(selected, original);
        File.WriteAllText(Path.Combine(original, "after.txt"), "no");
        await Task.Delay(240);
        Assert.False(messages.HasPendingLocation);
        Assert.False(messages.HasPendingChange);
    }

    [Fact]
    public async Task RestoringGitMetadataAtTheSamePathReopensTheSelectedRepository()
    {
        using var root = TemporaryDirectory.Create("lovelygit-metadata-");
        var selected = CreateRepository(root.Path, "selected");
        var metadata = Path.Combine(selected, ".git");
        var backup = Path.Combine(root.Path, "away");
        var id = Guid.NewGuid();
        var messages = new Changes();
        using var watcher = new WorkingTreeWatcherService(messages, null!);
        await watcher.SwitchActiveRepositoryAsync(id, selected);

        Directory.Move(metadata, backup);
        Assert.Equal(id, (await messages.LocationAsync()).RepositoryId);
        await watcher.UpdateAvailabilityAsync(id, selected, false);
        Directory.Move(backup, metadata);
        Assert.Equal(id, (await messages.LocationAsync()).RepositoryId);
        File.WriteAllText(Path.Combine(selected, "restored.txt"), "here");
        var change = await messages.ChangeAsync();
        Assert.Contains(change.ObservedChanges, file => file.Path == "restored.txt");
    }

    [Fact]
    public async Task RetryRepairsAMissingParentAndIgnoresChecksFromOtherTabsOrAnOldPath()
    {
        using var root = TemporaryDirectory.Create("lovelygit-parent-");
        var parent = Path.Combine(root.Path, "drive");
        var selected = Path.Combine(parent, "selected");
        var id = Guid.NewGuid();
        var messages = new Changes();
        using var watcher = new WorkingTreeWatcherService(messages, null!);
        await watcher.SwitchActiveRepositoryAsync(id, selected);
        CreateRepository(parent, "selected");
        await watcher.UpdateAvailabilityAsync(id, selected, true);
        await watcher.UpdateAvailabilityAsync(Guid.NewGuid(), selected, false);
        await watcher.UpdateAvailabilityAsync(id, parent, false);

        File.WriteAllText(Path.Combine(selected, "still-open.txt"), "yes");
        var change = await messages.ChangeAsync();
        Assert.Equal(id, change.RepositoryId);
        Assert.Contains(change.ObservedChanges, file => file.Path == "still-open.txt");
        Directory.Move(selected, Path.Combine(parent, "away"));
        Assert.Equal(id, (await messages.LocationAsync()).RepositoryId);
    }

    [Fact]
    public async Task CreatingNestedFilesUsesTheExistingRecursiveWindowsWatch()
    {
        using var root = TemporaryDirectory.Create("lovelygit-handles-");
        var selected = CreateRepository(root.Path, "selected");
        var messages = new Changes();
        using var watcher = new WorkingTreeWatcherService(messages, null!);
        await watcher.SwitchActiveRepositoryAsync(Guid.NewGuid(), selected);
        if (OperatingSystem.IsWindows()) Assert.Equal(2, watcher.WatcherCount);
        var nested = Directory.CreateDirectory(Path.Combine(selected, "src", "inner"));
        File.WriteAllText(Path.Combine(nested.FullName, "first.txt"), "first");
        await messages.ChangeAsync();
        File.WriteAllText(Path.Combine(nested.FullName, "second.txt"), "second");
        var change = await messages.ChangeAsync();
        Assert.Contains(change.ObservedChanges, file => file.Path == "src/inner/second.txt");
        if (OperatingSystem.IsWindows()) Assert.Equal(2, watcher.WatcherCount);
        await watcher.SwitchActiveRepositoryAsync(null);
        Assert.Equal(0, watcher.WatcherCount);
    }

    internal static string CreateRepository(string parent, string name)
    {
        var path = Path.Combine(parent, name);
        var git = Directory.CreateDirectory(Path.Combine(path, ".git"));
        git.CreateSubdirectory("objects");
        git.CreateSubdirectory("refs");
        git.CreateSubdirectory("info");
        File.WriteAllText(Path.Combine(git.FullName, "HEAD"), "ref: refs/heads/main\n");
        return path;
    }

    internal sealed class Changes : INativeMessaging
    {
        private readonly Channel<WorktreesChangedNotification> _worktrees =
            Channel.CreateUnbounded<WorktreesChangedNotification>();
        public bool HasPendingWorktrees => _worktrees.Reader.TryPeek(out _);
        public Task<WorktreesChangedNotification> WorktreesAsync() => NextAsync(_worktrees);

        private readonly Channel<RepositoryLocationNotification> _locations =
            Channel.CreateUnbounded<RepositoryLocationNotification>();
        private readonly Channel<WorkingTreeChangedNotification> _changes =
            Channel.CreateUnbounded<WorkingTreeChangedNotification>();
        private readonly Channel<CommitGraphChangedNotification> _graphs =
            Channel.CreateUnbounded<CommitGraphChangedNotification>();
        public bool HasWindow => true;
        public bool HasPendingLocation => _locations.Reader.TryPeek(out _);
        public bool HasPendingGraph => _graphs.Reader.TryPeek(out _);
        public bool HasPendingChange => _changes.Reader.TryPeek(out _);

        public Task<RepositoryLocationNotification> LocationAsync() => NextAsync(_locations);
        public Task<WorkingTreeChangedNotification> ChangeAsync() => NextAsync(_changes);
        public Task<CommitGraphChangedNotification> GraphAsync() => NextAsync(_graphs);

        private static Task<T> NextAsync<T>(Channel<T> events) =>
            events.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        public void Send<T>(NativeMessageType type, NativeMessageResponse<T> response,
            JsonTypeInfo<NativeMessageResponse<T>> jsonTypeInfo) => Record(response.Body);

        public void Send<T>(NativeMessageType type, T body,
            JsonTypeInfo<NativeMessageResponse<T>> jsonTypeInfo) => Record(body);

        private void Record(object? body)
        {
            if (body is WorktreesChangedNotification worktrees) _worktrees.Writer.TryWrite(worktrees);
            if (body is WorkingTreeChangedNotification change) _changes.Writer.TryWrite(change);
            if (body is CommitGraphChangedNotification graph) _graphs.Writer.TryWrite(graph);
            if (body is RepositoryLocationNotification location) _locations.Writer.TryWrite(location);
        }
    }
}
