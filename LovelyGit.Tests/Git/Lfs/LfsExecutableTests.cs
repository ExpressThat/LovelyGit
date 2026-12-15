using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Lfs;

namespace LovelyGit.Tests.Git.Lfs;

public sealed class LfsExecutableTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LookupSupportsSeparateInstallationsAndPrefersBundledTools(bool windows)
    {
        var root = Directory.CreateTempSubdirectory("lovelygit-lfs-path-");
        try
        {
            var bin = root.CreateSubdirectory("bin").FullName;
            var separate = root.CreateSubdirectory("external LFS").FullName;
            var helper = root.CreateSubdirectory(windows
                ? "mingw64/libexec/git-core"
                : "libexec/git-core").FullName;
            var git = new GitCliInstallation(
                windows ? GitCliOperatingSystem.Windows : GitCliOperatingSystem.Linux,
                root.FullName,
                Path.Combine(bin, windows ? "git.exe" : "git"),
                [bin]);
            var name = windows ? "git-lfs.exe" : "git-lfs";
            var external = Path.Combine(separate, name);
            File.WriteAllText(external, "");
            var path = $"relative{Path.PathSeparator}\"{separate}\"";

            Assert.Null(NativeGitLfsStateReader.FindLfsExecutable(git, null));
            Assert.Null(NativeGitLfsStateReader.FindLfsExecutable(git, "relative"));
            Assert.Equal(external, NativeGitLfsStateReader.FindLfsExecutable(git, path));

            var internalTool = Path.Combine(helper, name);
            File.WriteAllText(internalTool, "");
            Assert.Equal(internalTool, NativeGitLfsStateReader.FindLfsExecutable(git, path));

            var bundled = Path.Combine(bin, name);
            File.WriteAllText(bundled, "");
            Assert.Equal(bundled, NativeGitLfsStateReader.FindLfsExecutable(git, path));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
