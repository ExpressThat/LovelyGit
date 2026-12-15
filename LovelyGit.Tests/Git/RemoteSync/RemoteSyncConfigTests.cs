using System.Text;
using ExpressThat.LovelyGit.Services.Git.RemoteSync;
using LovelyGit.Tests.Git.Cli;

namespace LovelyGit.Tests.Git.RemoteSync;

public sealed class RemoteSyncConfigTests
{
    [Theory]
    [InlineData(8191)]
    [InlineData(8192)]
    [InlineData(8193)]
    public async Task FormatAndUpstreamAgreeAcrossTheSmallConfigBoundary(int bytes)
    {
        using var root = TemporaryDirectory.Create("lovelygit-sync-boundary-");
        var git = CreateHead(root.Path, 64);
        const string prefix = "\uFEFF[extensions]\r\nobjectFormat = sha256\r\n#";
        const string suffix = "\r\n[branch \"other\"]\nremote = unrelated\nmerge = refs/heads/main\n" +
                              "[branch \"main\"]\nremote = origin\nmerge = refs/heads/資料";
        var config = prefix + new string('a', bytes - Encoding.UTF8.GetByteCount(prefix + suffix)) + suffix;
        File.WriteAllText(Path.Combine(git, "config"), config);

        var status = await NativeRemoteSyncStatusReader.ReadAsync(root.Path, CancellationToken.None);

        Assert.Equal("main", status.BranchName);
        Assert.Equal(new string('a', 64), status.LocalHash);
        Assert.True(status.HasUpstream);
        Assert.Equal("origin/資料", status.UpstreamName);
        Assert.False(status.IsUpstreamAvailable);
    }

    [Fact]
    public async Task AlternateEncodingUsesTheStreamingDecoderForBothSettings()
    {
        using var root = TemporaryDirectory.Create("lovelygit-sync-encoding-");
        var git = CreateHead(root.Path, 64);
        File.WriteAllText(Path.Combine(git, "config"),
            "[extensions]\nobjectFormat = sha256\n[branch \"main\"]\nremote = origin\nmerge = refs/heads/work\n",
            Encoding.Unicode);

        var status = await NativeRemoteSyncStatusReader.ReadAsync(root.Path, CancellationToken.None);
        Assert.Equal(new string('a', 64), status.LocalHash);
        Assert.Equal("origin/work", status.UpstreamName);
    }

    [Fact]
    public async Task NextRefreshSeesAddedChangedAndRemovedConfig()
    {
        using var root = TemporaryDirectory.Create("lovelygit-sync-config-");
        var git = CreateHead(root.Path, 40);
        var config = Path.Combine(git, "config");
        var first = await NativeRemoteSyncStatusReader.ReadAsync(root.Path, CancellationToken.None);
        Assert.False(first.HasUpstream);
        Assert.Equal(new string('a', 40), first.LocalHash);

        foreach (var remote in new[] { "one", "two" })
        {
            File.WriteAllText(config, $"[branch \"main\"]\nremote = {remote}\nmerge = refs/heads/work\n");
            var changed = await NativeRemoteSyncStatusReader.ReadAsync(root.Path, CancellationToken.None);
            Assert.True(changed.HasUpstream);
            Assert.Equal($"{remote}/work", changed.UpstreamName);
        }
        File.Delete(config);
        var last = await NativeRemoteSyncStatusReader.ReadAsync(root.Path, CancellationToken.None);
        Assert.False(last.HasUpstream);
        Assert.Equal(first.LocalHash, last.LocalHash);
    }

    private static string CreateHead(string path, int length)
    {
        var git = Path.Combine(path, ".git");
        var heads = Directory.CreateDirectory(Path.Combine(git, "refs", "heads"));
        File.WriteAllText(Path.Combine(git, "HEAD"), "ref: refs/heads/main\n");
        File.WriteAllText(Path.Combine(heads.FullName, "main"), new string('a', length) + "\n");
        return git;
    }
}
