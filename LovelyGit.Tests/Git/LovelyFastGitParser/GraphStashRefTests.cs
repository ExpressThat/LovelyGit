using System.Text;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

public sealed class GraphStashRefTests
{
    [Fact]
    public async Task StartingTipsKeepHeadThenNewestStashesThenBranchesAndOptionalTags()
    {
        using var root = TemporaryDirectory.Create("lovelygit-starting-order-");
        var git = Directory.CreateDirectory(Path.Combine(root.Path, ".git"));
        git.CreateSubdirectory("objects");
        var logs = git.CreateSubdirectory(Path.Combine("logs", "refs"));
        var head = new string('1', 40);
        var newest = new string('2', 40);
        var older = new string('3', 40);
        var branch = new string('4', 40);
        var tag = new string('5', 40);
        File.WriteAllText(Path.Combine(git.FullName, "HEAD"), "ref: refs/heads/main\n");
        File.WriteAllText(Path.Combine(git.FullName, "packed-refs"),
            "# pack-refs with: peeled fully-peeled sorted\n" +
            $"{branch} refs/heads/another\n{older} refs/heads/duplicate\n" +
            $"{head} refs/heads/main\n{tag} refs/tags/v1\n");
        File.WriteAllText(Path.Combine(logs.FullName, "stash"),
            $"{head} {older} A <a@b> 120 +0000\tfirst\n{older} {newest} A <a@b> 121 +0000\tsecond\n");
        using var repository = await LovelyGitRepository.OpenAsync(root.Path, default);

        // Missing objects exercise the serial, ordered recovery callback.
        var tips = new List<string>();
        void Record(GitObjectId id) => tips.Add(id.Value);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            repository.GetStartingCommitsAsync(new CancellationToken(true), onUnreadable: Record));
        Assert.Empty(tips);
        Assert.Empty(await repository.GetStartingCommitsAsync(default, onUnreadable: Record));
        Assert.Equal([head, newest, older, branch], tips);
        tips.Clear();
        Assert.Empty(await repository.GetStartingCommitsAsync(default, includeTags: true, onUnreadable: Record));
        Assert.Equal([head, newest, older, branch, tag], tips);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(40)]
    [InlineData(41)]
    [InlineData(42)]
    [InlineData(81)]
    [InlineData(82)]
    [InlineData(83)]
    public async Task BlockSplitDoesNotRenumberStashes(int split)
    {
        using var root = TemporaryDirectory.Create("lovelygit-stash-boundary-");
        var logs = Directory.CreateDirectory(Path.Combine(root.Path, "logs", "refs"));
        var old = new string('d', 40);
        var next = new string('e', 40);
        var filler = new string('x', 64 * 1024 - split - 1);
        File.WriteAllText(Path.Combine(logs.FullName, "stash"),
            $"{filler}\n{old} {next} A <a@b> 111 +0000\treview\n{next} {old} A <a@b> 112 +0000\tnow");
        var refs = await GitRefReader.LoadRefsAsync(root.Path, GitObjectFormat.Sha1, 0, default);
        Assert.Equal(2, refs.Count);
        Assert.Equal(old, refs["refs/stash"].Target.Value);
        Assert.Equal(next, refs["refs/stash@{1}"].Target.Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GraphAndSidebarAgreeAcrossSplitHashesAndMalformedRows(bool sha256)
    {
        using var root = TemporaryDirectory.Create("lovelygit-graph-log-");
        var logs = Directory.CreateDirectory(Path.Combine(root.Path, "logs", "refs"));
        var path = Path.Combine(logs.FullName, "stash");
        var format = sha256 ? GitObjectFormat.Sha256 : GitObjectFormat.Sha1;
        var size = GitObjectId.GetTextLength(format);
        var old = new string('a', size);
        var next = new string('B', size);
        var last = new string('c', size);
        await using (var file = File.Create(path))
        {
            file.Write(Encoding.UTF8.Preamble);
            void Write(string value) => file.Write(Encoding.UTF8.GetBytes(value));
            Write($"{old} {next} A <a@b> 120 +0000\tfirst 日本語\n");
            // Place the second hash across a 64 KiB boundary.
            var padding = (64 * 1024) - (int)file.Position - size - 17;
            Write(new string('z', padding) + "\n");
            Write($"{next} {old} A <a@b> 121 +0000\tmiddle\r\n");
            Write($"invalid\n{next} {new string('g', size)} A <a@b> 122 +0000\tbad hash\n");
            Write($"{old} {next[..^1]}\r\n");
            Write($"{old} {last} A <a@b> 123 +0000\tlast");
        }

        var sidebar = await GitStashReader.ReadAsync(root.Path, format, default);
        var refs = await GitRefReader.LoadRefsAsync(root.Path, format, 0, default);
        Assert.Equal(3, sidebar.Count);
        Assert.Equal(3, refs.Count);
        for (var i = 0; i < sidebar.Count; i++)
        {
            var name = i == 0 ? "refs/stash" : $"refs/{sidebar[i].Selector}";
            Assert.Equal(sidebar[i].Target, refs[name].Target);
        }
        Assert.Equal(last, refs["refs/stash"].Target.Value);
        Assert.Equal(old, refs["refs/stash@{1}"].Target.Value);
        Assert.Equal(next.ToLowerInvariant(), refs["refs/stash@{2}"].Target.Value);
    }

    [Fact]
    public async Task LooseStashWinsAndAppendingPreservesNumberingWhileTheLogIsOpen()
    {
        using var root = TemporaryDirectory.Create("lovelygit-open-log-");
        var logs = Directory.CreateDirectory(Path.Combine(root.Path, "logs", "refs"));
        var loose = Directory.CreateDirectory(Path.Combine(root.Path, "refs"));
        var path = Path.Combine(logs.FullName, "stash");
        var old = new string('a', 40);
        var tip = new string('b', 40);
        var latest = new string('c', 40);
        File.WriteAllText(Path.Combine(loose.FullName, "stash"), latest + "\n");
        File.WriteAllText(path, $"{old} {tip} A <a@b> 120 +0000\tsecond\n");
        using var active = new FileStream(path, FileMode.Open, FileAccess.ReadWrite,
            FileShare.ReadWrite | FileShare.Delete);
        var refs = await GitRefReader.LoadRefsAsync(root.Path, GitObjectFormat.Sha1, 0, default);
        Assert.Equal(latest, Assert.Single(refs).Value.Target.Value);

        active.Position = active.Length;
        active.Write(Encoding.UTF8.GetBytes($"{tip} {latest} A <a@b> 121 +0000\tthird\n"));
        active.Flush();
        var updated = await GitRefReader.LoadRefsAsync(root.Path, GitObjectFormat.Sha1, 0, default);
        Assert.Equal(2, updated.Count);
        Assert.Equal(latest, updated["refs/stash"].Target.Value);
        Assert.Equal(tip, updated["refs/stash@{1}"].Target.Value);
    }

    [Fact]
    public async Task UnreadableLogNeverCachesAnIncompleteResultAndCanBeRetried()
    {
        using var root = TemporaryDirectory.Create("lovelygit-log-retry-");
        var logs = Directory.CreateDirectory(Path.Combine(root.Path, "logs", "refs"));
        var path = Path.Combine(logs.FullName, "stash");
        var hash = new string('a', 40);
        var text = $"{hash} {hash} A <a@b> 120 +0000\tstash\n";
        File.WriteAllText(path, text);
        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            await Assert.ThrowsAnyAsync<IOException>(() =>
                GitRefReader.LoadRefsAsync(root.Path, GitObjectFormat.Sha1, 0, default));
        }
        var refs = await GitRefReader.LoadRefsAsync(root.Path, GitObjectFormat.Sha1, 0, default);
        Assert.Equal(hash, Assert.Single(refs).Value.Target.Value);
        Assert.Equal(text, File.ReadAllText(path));
    }
}
