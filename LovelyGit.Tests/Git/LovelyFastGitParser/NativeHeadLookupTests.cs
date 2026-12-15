using System.Text;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.LovelyFastGitParser;

public sealed class NativeHeadLookupTests
{
    private const GitObjectFormat Sha1 = GitObjectFormat.Sha1;

    [Fact]
    public async Task TargetedReadsAgreeWithGitAfterItRepacksLooseAndPackedNames()
    {
        using var root = TemporaryDirectory.Create("lovelygit-packed-head-parity-");
        var hash = InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(root.Path));
        PackedRefFixture.AddBranchRemoteTagSets(root.Path, hash, 500);
        await GitTestProcess.RunAsync(root.Path, "pack-refs", "--all");
        var git = Path.Combine(root.Path, ".git");
        Assert.False(File.Exists(Path.Combine(git, "refs", "heads", "main")));
        var refs = await GitTestProcess.RunAsync(root.Path, "show-ref");
        var lines = refs.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(1501, lines.Length);
        foreach (var line in lines.Where((_, index) => index % 75 == 0))
        {
            var name = line[(hash.Length + 1)..];
            var target = await GitHeadReader.ResolveRefAsync(git, name, Sha1, default);
            Assert.Equal(line[..hash.Length], target?.Value);
        }
        var state = await GitHeadReader.ReadAsync(git, git, Sha1, default);
        Assert.Equal("main", state.BranchName);
        Assert.Equal(hash, state.Target?.Value);
    }

    [Fact]
    public async Task ReconnectRejectsHeadBytesThatWouldDecodeToAnotherBranch()
    {
        using var root = TemporaryDirectory.Create("lovelygit-head-invalid-utf8-");
        var git = Directory.CreateDirectory(Path.Combine(root.Path, ".git"));
        git.CreateSubdirectory("objects");
        var path = Path.Combine(git.FullName, "HEAD");
        byte[] malformed = [.. "ref: refs/heads/fix-"u8, 0xff, (byte)'\n'];
        File.WriteAllBytes(path, malformed);
        Assert.Contains("invalid HEAD", await RepositoryRootCheck.GetErrorAsync(root.Path, validateHead: true));
        Assert.Equal(malformed, File.ReadAllBytes(path));

        File.WriteAllText(path, "ref: refs/heads/fix-\uFFFD\n");
        Assert.Null(await RepositoryRootCheck.GetErrorAsync(root.Path, validateHead: true));
        Assert.Equal("fix-\uFFFD", await GitRefReader.ResolveHeadBranchNameAsync(git.FullName, default));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task PackedLookupMatchesExactNamesAcrossBlocksAndPeeledTags(bool sorted, bool sha256)
    {
        using var root = TemporaryDirectory.Create("lovelygit-packed-head-");
        var format = sha256 ? GitObjectFormat.Sha256 : Sha1;
        var width = GitObjectId.GetTextLength(format);
        var records = Enumerable.Range(1, 900)
            .Select(i => (Name: $"refs/tags/équipe-東京-{i:D4}", Hash: i.ToString($"x{width}")))
            .ToArray();
        var packed = new StringBuilder(sorted ? "# pack-refs with: peeled fully-peeled sorted \n" : "# pack-refs with: peeled\n");
        foreach (var (name, hash) in sorted ? records : records.Reverse())
        {
            packed.Append(hash).Append(' ').Append(name).Append("\r\n");
            packed.Append('^').Append('b', width).Append("\r\n");
        }
        packed.Append('A', width).Append(" refs/tags/最後");
        var path = Path.Combine(root.Path, "packed-refs");
        File.WriteAllText(path, packed.ToString(), Encoding.UTF8);

        foreach (var i in new[] { 0, 1, 103, 210, 343, 449, 450, 515, 730, 898, 899 })
        {
            var target = await GitHeadReader.ResolveRefAsync(root.Path, records[i].Name, format, default);
            Assert.Equal(records[i].Hash, target?.Value);
        }
        var last = await GitHeadReader.ResolveRefAsync(root.Path, "refs/tags/最後", format, default);
        Assert.Equal(new string('a', width), last?.Value);
        Assert.Null(await GitHeadReader.ResolveRefAsync(root.Path, records[0].Name[..^1], format, default));
        Assert.Null(await GitHeadReader.ResolveRefAsync(root.Path, "refs/tags/équipe-東京-0600a", format, default));
    }

    [Theory]
    [InlineData(16320)]
    [InlineData(16383)]
    [InlineData(16384)]
    [InlineData(160000)]
    public async Task LongUnrelatedRecordsCannotHideTheNextName(int padding)
    {
        using var root = TemporaryDirectory.Create("lovelygit-packed-split-");
        var hash = new string('e', 40);
        var line = $"{hash} refs/heads/feature\n";
        File.WriteAllText(Path.Combine(root.Path, "packed-refs"),
            new string('a', padding) + "\n" + line + new string('f', 60_000));
        Assert.Equal(hash, (await GitHeadReader.ResolveRefAsync(root.Path, "refs/heads/feature", Sha1, default))?.Value);
        Assert.Null(await GitHeadReader.ResolveRefAsync(root.Path, "refs/heads/feat", Sha1, default));
    }

    [Fact]
    public async Task LooseRefsOverridePackedRefsIncludingAnUnreadableTarget()
    {
        using var root = TemporaryDirectory.Create("lovelygit-packed-shadow-");
        var branch = "refs/heads/topic";
        var loose = Path.Combine(root.Path, branch);
        Directory.CreateDirectory(Path.GetDirectoryName(loose)!);
        File.WriteAllText(Path.Combine(root.Path, "packed-refs"), $"{new string('d', 40)} {branch}\n");
        File.WriteAllText(loose, "damaged\n");
        Assert.Null(await GitHeadReader.ResolveRefAsync(root.Path, branch, Sha1, default));
        var actual = new string('a', 40);
        File.WriteAllText(loose, actual + "\n");
        Assert.Equal(actual, (await GitHeadReader.ResolveRefAsync(root.Path, branch, Sha1, default))?.Value);
    }

    [Fact]
    public async Task LookupAndGraphUseTheSelectedCheckoutForAttachedDetachedAndUnbornHeads()
    {
        using var root = TemporaryDirectory.Create("lovelygit-graph-linked-head-");
        var git = Directory.CreateDirectory(Path.Combine(root.Path, "main", ".git")).FullName;
        var admin = Directory.CreateDirectory(Path.Combine(git, "worktrees", "linked")).FullName;
        var checkout = Directory.CreateDirectory(Path.Combine(root.Path, "linked")).FullName;
        File.WriteAllText(Path.Combine(checkout, ".git"), $"gitdir: {admin}\n");
        File.WriteAllText(Path.Combine(admin, "commondir"), "../..\n");
        var main = new string('a', 40);
        var topic = new string('c', 40);
        File.WriteAllText(Path.Combine(git, "HEAD"), "ref: refs/heads/main\n");
        File.WriteAllText(Path.Combine(git, "packed-refs"), $"{main} refs/heads/main\n{topic} refs/heads/東京\n");
        var head = Path.Combine(admin, "HEAD");

        await CheckAsync("ref: refs/heads/東京", "東京", topic);
        await CheckAsync(main, null, main);
        await CheckAsync("ref: refs/heads/new", "new", null);
        await CheckAsync("ref: refs/heads/東京", "東京", topic);

        async Task CheckAsync(string value, string? branch, string? target)
        {
            File.WriteAllText(head, value + "\n");
            var state = await GitHeadReader.ReadAsync(admin, git, Sha1, default);
            Assert.Equal(branch, state.BranchName);
            Assert.Equal(target, state.Target?.Value);
            using var repository = await LovelyGitRepository.OpenAsync(checkout, default);
            Assert.Equal(state.BranchName, repository.CurrentBranchName);
            Assert.Equal(state.Target, repository.HeadTarget);
            Assert.Equal(value + "\n", File.ReadAllText(head));
        }
    }

    [Theory]
    [InlineData("ref: refs/heads/")]
    [InlineData("ref: refs/heads/1..2")]
    [InlineData("ref: refs/heads/topic\nref: refs/heads/main")]
    public async Task InvalidHeadNeverBecomesASelectedBranch(string text)
    {
        using var root = TemporaryDirectory.Create("lovelygit-graph-malformed-head-");
        var git = Directory.CreateDirectory(Path.Combine(root.Path, ".git")).FullName;
        File.WriteAllText(Path.Combine(git, "HEAD"), text);
        Assert.Null(await GitRefReader.ResolveHeadBranchNameAsync(git, default));
        Assert.Equal(default, await GitHeadReader.ReadAsync(git, git, Sha1, default));
        using var repository = await LovelyGitRepository.OpenAsync(root.Path, default);
        Assert.Null(repository.CurrentBranchName);
        Assert.Null(repository.HeadTarget);
    }

    [Fact]
    public async Task OversizedHeadIsRejectedAndCanBeRepaired()
    {
        using var root = TemporaryDirectory.Create("lovelygit-large-head-");
        var git = Directory.CreateDirectory(Path.Combine(root.Path, ".git")).FullName;
        var path = Path.Combine(git, "HEAD");
        var text = "ref: refs/heads/" + new string('x', 128_000);
        File.WriteAllText(path, text);
        await Assert.ThrowsAsync<InvalidDataException>(() => LovelyGitRepository.OpenAsync(root.Path, default));
        Assert.Equal(text, File.ReadAllText(path));
        File.WriteAllText(path, "ref: refs/heads/fixed\n");
        using var repository = await LovelyGitRepository.OpenAsync(root.Path, default);
        Assert.Equal("fixed", repository.CurrentBranchName);
    }

    [Fact]
    public async Task CancellationPrecedesMissingFilesAndCachedReads()
    {
        using var root = TemporaryDirectory.Create("lovelygit-head-cancel-");
        var token = new CancellationToken(canceled: true);
        await GitRefReader.LoadRefsAsync(root.Path, Sha1, 0, default);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => GitHeadReader.ReadAsync(root.Path, root.Path, Sha1, token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => GitHeadReader.ResolveRefAsync(root.Path, "refs/heads/missing", Sha1, token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => GitRefReader.LoadRefsAsync(root.Path, Sha1, 0, token));
        Assert.Empty(Directory.EnumerateFileSystemEntries(root.Path));
    }
}
