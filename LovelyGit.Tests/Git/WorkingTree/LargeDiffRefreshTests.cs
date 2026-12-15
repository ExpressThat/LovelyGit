using System.Text;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.WorkingTree;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;
using Group = ExpressThat.LovelyGit.Services.Git.WorkingTree.Models.WorkingTreeChangeGroup;
using View = ExpressThat.LovelyGit.Services.Git.CommitGraph.Models.CommitDiffViewMode;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class LargeDiffRefreshTests
{
    private const string Name = "large.txt";
    private static readonly RepositoryTemplate<string> Template = new("lovelygit-large-refresh-", Seed);

    [Theory]
    [InlineData(Group.Staged)]
    [InlineData(Group.Unstaged)]
    [InlineData(Group.Untracked)]
    public async Task LayoutSwitchReusesPayloadButNotMutableMetadata(Group group)
    {
        using var root = Copy(out _);
        var service = new WorkingTreeChangeService();
        var path = group == Group.Untracked ? "extra.txt" : Name;
        var first = await service.GetFileDiffAsync(root.Path, path, group, View.Combined, false, default);
        var rows = first.CompactLinesGzipBase64;
        var source = first.CompactSourceBundleGzipBase64;
        var virtualText = first.VirtualTextGzipBase64;
        Assert.NotEmpty(group == Group.Untracked ? virtualText : rows);
        var overrides = first.NewLineEndingOverrides.ToArray();
        first.NewLineEndingOverrides.Add(99);
        first.OldLineEndingOverrides.Add(101);
        first.Lines.Add(new CommitFileDiffLine { Text = "not a real row" });
        first.Status = "wrong";
        first.CompactLinesGzipBase64 = "changed";

        var second = await service.GetFileDiffAsync(root.Path, path, group, View.SideBySide, false, default);

        Assert.Equal(View.SideBySide, second.ViewMode);
        Assert.Equal(group == Group.Untracked ? "Added" : "Modified", second.Status);
        Assert.Equal(overrides, second.NewLineEndingOverrides);
        Assert.DoesNotContain(101, second.OldLineEndingOverrides);
        Assert.Empty(second.Lines);
        Assert.Same(rows, second.CompactLinesGzipBase64);
        Assert.Same(source, second.CompactSourceBundleGzipBase64);
        Assert.Same(virtualText, second.VirtualTextGzipBase64);
    }

    [Fact]
    public async Task SameLengthAndTimestampCannotMaskAnEditOrRestaging()
    {
        using var root = Copy(out _);
        var service = new WorkingTreeChangeService();
        var file = Path.Combine(root.Path, Name);
        var stamp = File.GetLastWriteTimeUtc(file);
        var length = new FileInfo(file).Length;
        var original = await ReadAsync(service, root.Path);
        File.WriteAllText(file, Text("delta"));
        File.SetLastWriteTimeUtc(file, stamp);
        Assert.Equal(length, new FileInfo(file).Length);
        var changed = await ReadAsync(service, root.Path);
        Assert.NotEqual(original.CompactSourceBundleGzipBase64, changed.CompactSourceBundleGzipBase64);
        Assert.True(changed.HasDifferences);
        Assert.Equal("1\t1\tlarge.txt", (await GitTestProcess.RunAsync(root.Path, "diff", "--numstat")).Trim());

        await GitTestProcess.RunAsync(root.Path, "add", Name);
        var staged = await ReadAsync(service, root.Path);
        Assert.False(staged.HasDifferences);
        Assert.NotEqual(changed.CompactSourceBundleGzipBase64, staged.CompactSourceBundleGzipBase64);
        Assert.Empty(await GitTestProcess.RunAsync(root.Path, "diff", "--numstat"));

        File.Delete(file);
        var deletion = await ReadAsync(service, root.Path);
        Assert.Equal("Deleted", deletion.Status);
        Assert.Equal("Deleted", deletion.VirtualChangeType);
        Assert.NotEmpty(deletion.VirtualTextGzipBase64);
    }

    [Fact]
    public async Task WhitespacePreferenceAndCancellationAreHonoredOnWarmReads()
    {
        using var root = Copy(out _);
        var service = new WorkingTreeChangeService();
        File.WriteAllText(Path.Combine(root.Path, Name), Text("bravo  "));
        var exact = await ReadAsync(service, root.Path);
        Assert.True(exact.HasDifferences);
        var ignored = await service.GetFileDiffAsync(
            root.Path, Name, Group.Unstaged, View.Combined, true, default);
        Assert.False(ignored.HasDifferences);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetFileDiffAsync(
            root.Path, Name, Group.Unstaged, View.SideBySide, true, new CancellationToken(true)));
        Assert.True((await ReadAsync(service, root.Path)).HasDifferences);
    }

    [Fact]
    public async Task CommittedRowsSurviveViewSwitchesWithCorrectWhitespaceAndCancellation()
    {
        using var root = Copy(out var head);
        await GitTestProcess.RunAsync(root.Path, "commit", "-m", "staged change");
        var tip = File.ReadAllText(Path.Combine(root.Path, ".git", "refs", "heads", "main")).Trim();
        using var service = new CommitFileDiffService((CommitGraphRepository)null!);
        Task<CommitFileDiffResponse> Load(View view, bool ignoreWhitespace, CancellationToken token = default) =>
            service.GetCommitComparisonFileDiffAsync(root.Path, tip, head, Name, view, ignoreWhitespace, token);

        var side = await Load(View.SideBySide, false);
        var combined = await Load(View.Combined, false);
        Assert.NotEmpty(side.CompactLinesGzipBase64);
        Assert.Same(side.CompactLinesGzipBase64, combined.CompactLinesGzipBase64);
        Assert.Equal(View.Combined, combined.ViewMode);
        Assert.Same(side.CompactSourceBundleGzipBase64, combined.CompactSourceBundleGzipBase64);
        var ignored = await Load(View.Combined, true);
        Assert.NotSame(side.CompactLinesGzipBase64, ignored.CompactLinesGzipBase64);
        Assert.Same(side.CompactSourceBundleGzipBase64, ignored.CompactSourceBundleGzipBase64);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Load(View.SideBySide, true, new CancellationToken(true)));
    }

    [Fact]
    public async Task MissingIndexBlobIsNotDisplayedAsAnEmptyFileAndCanBeRetried()
    {
        using var root = Copy(out _);
        var service = new WorkingTreeChangeService();
        var git = Path.Combine(root.Path, ".git");
        var entries = await new GitIndexReader().ReadEntriesForPathAsync(git, GitObjectFormat.Sha1, Name, default);
        var hash = Assert.Single(entries).ObjectId.Value;
        var blob = Path.Combine(git, "objects", hash[..2], hash[2..]);
        File.Move(blob, blob + ".offline");
        var failure = await Assert.ThrowsAnyAsync<IOException>(() => ReadAsync(service, root.Path));
        Assert.Contains(hash, failure.Message);
        Assert.False(File.Exists(blob));
        File.Move(blob + ".offline", blob);
        var recovered = await ReadAsync(service, root.Path);
        Assert.True(recovered.HasDifferences);
        Assert.NotEmpty(recovered.CompactSourceBundleGzipBase64);
    }

    [Fact]
    public async Task DisappearedStagedAdditionIsNotShownAsAnEmptyAddition()
    {
        using var root = Copy(out _);
        var service = new WorkingTreeChangeService();
        Task<CommitFileDiffResponse> Load() =>
            service.GetFileDiffAsync(root.Path, "extra.txt", Group.Staged, View.Combined, false, default);
        var failure = await Assert.ThrowsAsync<FileNotFoundException>(Load);
        Assert.Equal("extra.txt", failure.FileName);
        Assert.Equal(Text("extra"), File.ReadAllText(Path.Combine(root.Path, "extra.txt")));
        await GitTestProcess.RunAsync(root.Path, "add", "extra.txt");
        var response = await Load();
        Assert.Equal("Added", response.Status);
        Assert.True(response.HasDifferences);
    }

    [Fact]
    public async Task ReplacingATrackedFileWithADirectoryShowsDeletion()
    {
        using var root = Copy(out _);
        var file = Path.Combine(root.Path, Name);
        File.Delete(file);
        Directory.CreateDirectory(file);
        var response = await ReadAsync(new WorkingTreeChangeService(), root.Path);
        Assert.Equal("Deleted", response.Status);
        Assert.Equal("Deleted", response.VirtualChangeType);
        Assert.True(Directory.Exists(file));
    }

    private static Task<CommitFileDiffResponse> ReadAsync(WorkingTreeChangeService service, string repo) =>
        service.GetFileDiffAsync(repo, Name, Group.Unstaged, View.Combined, false, default);

    private static TemporaryDirectory Copy(out string head)
    {
        var root = TemporaryDirectory.Create("lovelygit-refresh-");
        head = Template.CopyInto(new DirectoryInfo(root.Path));
        return root;
    }

    private static string Seed(DirectoryInfo directory)
    {
        InitializedRepositoryTemplate.CopyInto(directory);
        var path = Path.Combine(directory.FullName, Name);
        File.WriteAllText(path, Text("alpha"));
        GitTestProcess.RunAsync(directory.FullName, "add", Name).GetAwaiter().GetResult();
        GitTestProcess.RunAsync(directory.FullName, "commit", "-m", "base").GetAwaiter().GetResult();
        File.WriteAllText(path, Text("bravo"));
        GitTestProcess.RunAsync(directory.FullName, "add", Name).GetAwaiter().GetResult();
        File.WriteAllText(path, Text("cello"));
        File.WriteAllText(Path.Combine(directory.FullName, "extra.txt"), Text("extra"));
        return File.ReadAllText(Path.Combine(directory.FullName, ".git", "refs", "heads", "main")).Trim();
    }

    private static string Text(string value)
    {
        var text = new StringBuilder(420_000);
        for (var i = 0; i < 20_000; i++)
            text.Append(i == 500 ? value : "unchanged text").Append(' ').Append(i).Append(i == 50 ? "\r\n" : "\n");
        return text.ToString();
    }
}
