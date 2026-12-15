using System.Security.Cryptography;
using ExpressThat.LovelyGit.Services.Git.Bisect;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Git.Bisect;

public sealed class BisectReviewFilesTests
{
    [Theory]
    [InlineData(0, 40)]
    [InlineData(1, 64)]
    [InlineData(12, 40)]
    [InlineData(50, 64)]
    [InlineData(81, 64)]
    public void RecognizesSplitResultsWithoutMatchingContinuationText(int split, int width)
    {
        using var fixture = TemporaryDirectory.Create("lovelygit-bisect-blocks-");
        var log = Path.Combine(fixture.Path, "BISECT_LOG");
        var candidate = new string('a', width);
        var other = new string('b', width);
        var filler = new string('x', 32768 - split - 1);
        var result = $"# first 'bad' commit: [{candidate}]";
        var embedded = $"# first bad commit: [{other}]";
        File.WriteAllText(log, $"{filler}\n{result} {new string('z', 100_000)}{embedded}\r\n");
        var format = width == 40 ? GitObjectFormat.Sha1 : GitObjectFormat.Sha256;
        Assert.Equal(candidate, Read(fixture.Path, format).FirstBadCommit);
        File.WriteAllText(log, $"{filler}\n{result}");
        Assert.Equal(candidate, Read(fixture.Path, format).FirstBadCommit);
        File.WriteAllText(log, $"\uFEFF{embedded}\r\n{result} invalid", System.Text.Encoding.UTF8);
        Assert.Equal(candidate, Read(fixture.Path, format).FirstBadCommit);
        File.WriteAllText(log, $"\uFEFF{embedded}");
        Assert.Equal(other, Read(fixture.Path, format).FirstBadCommit);
        File.WriteAllText(log, $"{new string('a', 32768)}{result}");
        Assert.Null(Read(fixture.Path, format).FirstBadCommit);
    }

    [Theory]
    [InlineData("BISECT_START")]
    [InlineData("BISECT_LOG")]
    [InlineData("BISECT_NAMES")]
    public async Task ADirectoryCannotMasqueradeAsAMissingMarker(string name)
    {
        using var repository = BisectRepository.Create();
        var git = Path.Combine(repository.Path, ".git");
        if (name != "BISECT_START") File.WriteAllText(Path.Combine(git, "BISECT_START"), "main");
        Directory.CreateDirectory(Path.Combine(git, name));
        var reader = new NativeGitBisectStateReader();
        var error = await Assert.ThrowsAsync<InvalidDataException>(() => reader.ReadAsync(repository.Path, default));
        Assert.Contains(name, error.Message);
        Assert.True(Directory.Exists(Path.Combine(git, name)));
        repository.AssertOnMain();
    }

    [Fact]
    public async Task OversizedStartingReferenceCannotSupplyAnUnboundedBranchName()
    {
        using var repository = BisectRepository.Create();
        var start = Path.Combine(repository.Path, ".git", "BISECT_START");
        var corrupt = new string('x', 256 * 1024);
        File.WriteAllText(start, corrupt);
        var reader = new NativeGitBisectStateReader();
        var error = await Assert.ThrowsAsync<InvalidDataException>(() => reader.ReadAsync(repository.Path, default));
        Assert.Contains("BISECT_START", error.Message);
        Assert.Equal(corrupt, File.ReadAllText(start));
        File.WriteAllText(start, "main\n");
        Assert.Equal("main", (await reader.ReadAsync(repository.Path, default)).StartingReference);
    }

    private static GitBisectState Read(string directory, GitObjectFormat format)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var result = new GitBisectState();
        BisectReviewFiles.Append(directory, hash, result, format, default);
        return result;
    }
}
