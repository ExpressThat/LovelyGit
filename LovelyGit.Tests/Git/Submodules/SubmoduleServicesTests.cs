using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Submodules;

namespace LovelyGit.Tests.Git.Submodules;

[Collection(GitShellIntegrationCollection.Name)]
public sealed class SubmoduleServicesTests
{
    [Fact]
    public async Task NativeReader_TracksInitializedAndDeinitializedState()
    {
        using var fixture = SubmoduleFixture.Create();
        var reader = new NativeSubmoduleReader();
        var service = new SubmoduleCommandService(fixture.Git);

        var initialized = Assert.Single(await reader.ReadAsync(
            fixture.ParentPath,
            CancellationToken.None));
        Assert.Equal("library", initialized.Name);
        Assert.Equal("deps/library", initialized.Path);
        Assert.Equal(SubmoduleState.Current, initialized.State);
        Assert.Equal(initialized.ExpectedCommit, initialized.CurrentCommit);

        await service.ExecuteAsync(
            TestCheckout.At(fixture.ParentPath),
            "deps/library",
            SubmoduleAction.Deinitialize,
            CancellationToken.None,
            initialized.ReviewId);
        var deinitialized = Assert.Single(await reader.ReadAsync(
            fixture.ParentPath,
            CancellationToken.None));
        Assert.Equal(SubmoduleState.Uninitialized, deinitialized.State);
        Assert.Null(deinitialized.ReviewId);

        await service.ExecuteAsync(
            TestCheckout.At(fixture.ParentPath),
            "deps/library",
            SubmoduleAction.Initialize,
            CancellationToken.None);
        var reinitialized = Assert.Single(await reader.ReadAsync(
            fixture.ParentPath,
            CancellationToken.None));
        Assert.Equal(SubmoduleState.Current, reinitialized.State);
    }

    [Fact]
    public async Task CommandService_RejectsPathsOutsideRepository()
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-submodule-validation-");
        var sentinel = Path.Combine(directory.FullName, "sentinel.txt");
        await File.WriteAllTextAsync(sentinel, "unchanged");

        try
        {
            var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
                new SubmoduleCommandService(new GitCliService()).ExecuteAsync(
                    TestCheckout.At(directory.FullName),
                    "../outside",
                    SubmoduleAction.Update,
                    CancellationToken.None));

            Assert.Contains("escapes", exception.Message);
            Assert.Equal("unchanged", await File.ReadAllTextAsync(sentinel));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task NativeReader_DoesNotOpenSubmodulePathsOutsideRepository()
    {
        var root = Directory.CreateTempSubdirectory("lovelygit-submodule-boundary-");
        try
        {
            var parentPath = Path.Combine(root.FullName, "parent");
            var outsidePath = Path.Combine(root.FullName, "outside");
            Directory.CreateDirectory(parentPath);
            Directory.CreateDirectory(outsidePath);
            var parentHead = InitializeRepository(parentPath);
            InitializeRepository(outsidePath);
            const string definition =
                "[submodule \"outside\"]\n\tpath = ../outside\n\turl = ../outside\n";
            File.WriteAllText(Path.Combine(parentPath, ".gitmodules"), definition);
            await GitFastImportSnapshotSeeder.SeedCommitAsync(
                parentPath,
                "refs/heads/master",
                parentHead,
                "Add unsafe submodule definition",
                [new GitTestFile(".gitmodules", definition)]);

            var submodule = Assert.Single(await new NativeSubmoduleReader().ReadAsync(
                parentPath,
                CancellationToken.None));

            Assert.Null(submodule.CurrentCommit);
            Assert.Equal(SubmoduleState.MissingFromHead, submodule.State);
        }
        finally
        {
            foreach (var file in root.EnumerateFiles("*", SearchOption.AllDirectories))
            {
                file.Attributes = FileAttributes.Normal;
            }

            root.Delete(recursive: true);
        }
    }

    private static string InitializeRepository(string path) =>
        InitializedRepositoryTemplate.CopyInto(new DirectoryInfo(path), "master");

    private sealed class SubmoduleFixture : IDisposable
    {
        private readonly DirectoryInfo _root;

        private SubmoduleFixture(DirectoryInfo root)
        {
            _root = root;
            ParentPath = Path.Combine(root.FullName, "parent");
            Git = new GitCliService();
        }

        public GitCliService Git { get; }
        public string ParentPath { get; }

        public static SubmoduleFixture Create()
        {
            var root = SubmoduleRepositoryTemplate.CreateCopy("lovelygit-submodules-");
            return new SubmoduleFixture(root);
        }

        public void Dispose() => RepositoryTemplateLifetime.DeleteDirectory(_root);
    }
}
