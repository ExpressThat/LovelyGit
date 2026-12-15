using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Reset;

namespace LovelyGit.Tests.Git.Reset;

public sealed partial class GitResetCommandServiceTests
{
    private sealed class TemporaryGitRepository : IDisposable
    {
        private static readonly RepositoryTemplate<ResetHashes> Template = new(
            "lovelygit-reset-template-",
            InitializeTemplate);
        private readonly DirectoryInfo _directory;
        private readonly GitCliService _git;

        private TemporaryGitRepository(
            DirectoryInfo directory,
            GitCliService git,
            ResetHashes hashes)
        {
            _directory = directory;
            _git = git;
            Path = directory.FullName;
            FirstCommitHash = hashes.First;
            SecondCommitHash = hashes.Second;
            Service = new GitResetCommandService(new GitOperationService(git));
        }

        public string FirstCommitHash { get; }
        public string HeadHash => ReadHeadHash(Path);
        public string Path { get; }
        public GitResetCommandService Service { get; }
        public string SecondCommitHash { get; }

        public static TemporaryGitRepository Create()
        {
            var (directory, hashes) = Template.CreateCopy("lovelygit-reset-");
            var git = new GitCliService();
            return new TemporaryGitRepository(directory, git, hashes);
        }

        private static ResetHashes InitializeTemplate(DirectoryInfo directory)
        {
            var git = new GitCliService();
            InitializedRepositoryTemplate.CopyInto(directory);
            File.WriteAllText(System.IO.Path.Combine(directory.FullName, "file.txt"), "before");
            RunGit(git, directory.FullName, ["add", "file.txt"]);
            RunGit(git, directory.FullName, ["commit", "-m", "Before"]);
            var first = ReadHeadHash(directory.FullName);
            File.WriteAllText(System.IO.Path.Combine(directory.FullName, "file.txt"), "after");
            RunGit(git, directory.FullName, ["commit", "-am", "After"]);
            return new ResetHashes(first, ReadHeadHash(directory.FullName));
        }

        private static string ReadHeadHash(string repositoryPath)
        {
            var gitDirectory = System.IO.Path.Combine(repositoryPath, ".git");
            var head = File.ReadAllText(System.IO.Path.Combine(gitDirectory, "HEAD")).Trim();
            if (!head.StartsWith("ref:", StringComparison.Ordinal)) return head;
            var reference = head[4..].Trim().Replace('/', System.IO.Path.DirectorySeparatorChar);
            return File.ReadAllText(System.IO.Path.Combine(gitDirectory, reference)).Trim();
        }

        public void Dispose()
        {
            foreach (var file in _directory.EnumerateFiles("*", SearchOption.AllDirectories))
            {
                file.Attributes = FileAttributes.Normal;
            }

            _directory.Delete(recursive: true);
        }

        public string RunGit(IReadOnlyList<string> arguments)
        {
            var result = _git.ExecuteBufferedAsync(arguments, Path).GetAwaiter().GetResult();
            return result.ExitCode == 0 ? result.StandardOutput.Trim() : result.StandardError.Trim();
        }

        private static void RunGit(
            GitCliService git,
            string workingDirectory,
            IReadOnlyList<string> arguments) =>
            git.ExecuteBufferedAsync(arguments, workingDirectory).GetAwaiter().GetResult();
    }

    private readonly record struct ResetHashes(string First, string Second);
}
