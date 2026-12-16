using LovelyGit.Tests.Git.WorkingTree;

namespace LovelyGit.Tests.Data;

public sealed class FixtureDirectoryTests
{
    [Theory]
    [InlineData(5)]
    [InlineData(32)]
    public async Task OnlyWindowsRetriesAnUnchangedRenameAfterAnAccessOrSharingError(int code)
    {
        using var temp = TemporaryDirectory.Create("lovelygit-fixture-denied-");
        var source = Directory.CreateDirectory(Path.Combine(temp.Path, "selected")).FullName;
        var target = Path.Combine(temp.Path, "parked");
        File.WriteAllText(Path.Combine(source, "note"), "exclusive");
        var attempts = 0;

        void Move(string from, string to)
        {
            if (++attempts == 1) throw new IOException("busy", code);
            Directory.Move(from, to);
        }

        var task = FixtureDirectory.MoveAsync(source, target, Move);
        if (OperatingSystem.IsWindows())
        {
            await task;
            Assert.Equal(2, attempts);
            Assert.False(Path.Exists(source));
            Assert.Equal("exclusive", File.ReadAllText(Path.Combine(target, "note")));
        }
        else
        {
            await Assert.ThrowsAsync<IOException>(() => task);
            Assert.Equal(1, attempts);
            Assert.False(Path.Exists(target));
            Assert.Equal("exclusive", File.ReadAllText(Path.Combine(source, "note")));
        }
    }

    [Theory]
    [InlineData("persistent")]
    [InlineData("different-error")]
    [InlineData("target-exists")]
    [InlineData("source-missing")]
    public async Task FailedRenamePreservesTheFailureAndBothPaths(string scenario)
    {
        using var temp = TemporaryDirectory.Create("lovelygit-fixture-failure-");
        var source = Path.Combine(temp.Path, "selected");
        var target = Path.Combine(temp.Path, "parked");
        if (scenario != "source-missing") Directory.CreateDirectory(source);
        if (scenario == "target-exists") File.WriteAllText(target, "occupied");
        var attempts = 0;
        var failure = new IOException("not moved", scenario == "different-error" ? 112 : 5);

        var error = await Assert.ThrowsAsync<IOException>(() =>
            FixtureDirectory.MoveAsync(source, target, (_, _) =>
            {
                attempts++;
                throw failure;
            }));

        Assert.Same(failure, error);
        Assert.Equal(OperatingSystem.IsWindows() && scenario == "persistent" ? 4 : 1, attempts);
        Assert.Equal(scenario != "source-missing", Directory.Exists(source));
        if (scenario == "target-exists") Assert.Equal("occupied", File.ReadAllText(target));
        else Assert.False(Path.Exists(target));
    }
}
