using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Submodules;

namespace LovelyGit.Tests.Git.Submodules;

public sealed class SubmoduleDeinitializationTests
{
    [Theory]
    [InlineData("edited")]
    [InlineData("ignored")]
    [InlineData("untracked")]
    [InlineData("staged")]
    [InlineData("--assume-unchanged")]
    [InlineData("--skip-worktree")]
    public async Task DeinitializePreservesLocalContentEvenIfTheParentIgnoresChanges(string change)
    {
        var fixture = SubmoduleRepositoryTemplate.CreateCopy("lovelygit-submodule-local-");
        try
        {
            var parent = Path.Combine(fixture.FullName, "parent");
            const string relative = "deps/library";
            var child = Path.Combine(parent, relative);
            var pointer = Path.Combine(child, ".git");
            var marker = File.ReadAllText(pointer);
            var local = Path.Combine(child, change is "ignored" or "untracked" ? "local.txt" : "library.txt");
            var config = Path.Combine(parent, ".git", "config");
            File.AppendAllText(config, "\n[submodule \"library\"]\n\tignore = all\n");
            var originalConfig = File.ReadAllText(config);
            var cli = new GitCliService();
            var admin = (await TestCheckout.At(child)(default)).WorktreeGitDirectory;
            if (change == "ignored")
                File.AppendAllText(Path.Combine(admin, "info", "exclude"), "\nlocal.txt\n");
            if (change.StartsWith("--", StringComparison.Ordinal))
                await cli.ExecuteBufferedAsync(["update-index", change, "--", "library.txt"], child);
            File.WriteAllText(local, "local changes");
            if (change == "staged")
                await cli.ExecuteBufferedAsync(["add", "--", "library.txt"], child);
            var index = File.ReadAllBytes(Path.Combine(admin, "index"));
            var service = new SubmoduleCommandService(cli);

            var review = await SubmoduleRepositoryTemplate.ReviewAsync(parent);
            var error = await Record.ExceptionAsync(() =>
                service.ExecuteAsync(TestCheckout.At(parent), relative, SubmoduleAction.Deinitialize, default, review));

            Assert.True(File.Exists(local), $"Lost {change} file during deinitialization");
            Assert.Equal("local changes", File.ReadAllText(local));
            Assert.Equal(marker, File.ReadAllText(pointer));
            Assert.Equal(originalConfig, File.ReadAllText(config));
            Assert.Equal(index, File.ReadAllBytes(Path.Combine(admin, "index")));
            Assert.Contains("local", Assert.IsType<InvalidOperationException>(error).Message,
                StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(fixture);
        }
    }

    [Fact]
    public async Task IgnoredFileCreatedDuringCheckoutVerificationStillBlocksDeinitialization()
    {
        var root = SubmoduleRepositoryTemplate.CreateCopy("lovelygit-submodule-late-");
        try
        {
            var parent = Path.Combine(root.FullName, "parent");
            var child = Path.Combine(parent, "deps", "library");
            var local = Path.Combine(child, "notes");
            var admin = (await TestCheckout.At(child)(default)).WorktreeGitDirectory;
            File.AppendAllText(Path.Combine(admin, "info", "exclude"), "\nnotes\n");
            var calls = 0;
            ResolveSavedCheckout resolve = token =>
            {
                if (++calls == 2) File.WriteAllText(local, "keep");
                return TestCheckout.At(parent)(token);
            };
            var service = new SubmoduleCommandService(new GitCliService());

            var review = await SubmoduleRepositoryTemplate.ReviewAsync(parent);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.ExecuteAsync(resolve, "deps/library", SubmoduleAction.Deinitialize, default, review));

            Assert.Equal("keep", File.ReadAllText(local));
            Assert.Contains("ignored", error.Message);
            Assert.True(File.Exists(Path.Combine(child, ".git")));
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task ModifiedGitmodulesCanBlockGitWithoutSuggestingForcedRemoval()
    {
        var root = SubmoduleRepositoryTemplate.CreateCopy("lovelygit-submodule-declined-");
        try
        {
            var parent = Path.Combine(root.FullName, "parent");
            var definition = Path.Combine(parent, ".gitmodules");
            File.AppendAllText(definition, "\n# Local note\n");
            var config = File.ReadAllText(definition);
            var service = new SubmoduleCommandService(new GitCliService());

            var review = await SubmoduleRepositoryTemplate.ReviewAsync(parent);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.ExecuteAsync(TestCheckout.At(parent), "deps/library", SubmoduleAction.Deinitialize, default, review));

            Assert.Equal(config, File.ReadAllText(definition));
            Assert.True(File.Exists(Path.Combine(parent, "deps", "library", ".git")));
            Assert.True(File.Exists(Path.Combine(parent, "deps", "library", "library.txt")));
            Assert.Contains(".gitmodules", error.Message);
            Assert.DoesNotContain("'-f'", error.Message);
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(root);
        }
    }

    [Fact]
    public async Task AFileLeftBehindAfterGitReportsSuccessIsPreservedAndReported()
    {
        var root = SubmoduleRepositoryTemplate.CreateCopy("lovelygit-submodule-partial-");
        try
        {
            var parent = Path.Combine(root.FullName, "parent");
            var child = Path.Combine(parent, "deps", "library");
            var local = Path.Combine(child, "notes");
            var service = new SubmoduleCommandService(new GitCliService(), (arguments, directory, _) =>
            {
                Assert.Equal(parent, directory);
                Assert.Equal("deinit", arguments[2]);
                Directory.Move(child, Path.Combine(root.FullName, "deinitialized"));
                Directory.CreateDirectory(child);
                File.WriteAllText(local, "new work");
                return Task.FromResult<string?>(null);
            });

            var review = await SubmoduleRepositoryTemplate.ReviewAsync(parent);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.ExecuteAsync(TestCheckout.At(parent), "deps/library", SubmoduleAction.Deinitialize, default, review));

            Assert.Equal("new work", File.ReadAllText(local));
            Assert.Contains("files remain", error.Message);
            Assert.False(File.Exists(Path.Combine(child, ".git")));
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(root);
        }
    }

    [Theory]
    [InlineData("deps")]
    [InlineData("deps/*")]
    [InlineData(":(glob)deps/*")]
    [InlineData("deps/library/../library")]
    public async Task DeinitializeMustSelectOneExactRegisteredPath(string selection)
    {
        var fixture = SubmoduleRepositoryTemplate.CreateCopy("lovelygit-submodule-selected-");
        try
        {
            var parent = Path.Combine(fixture.FullName, "parent");
            var child = Path.Combine(parent, "deps", "library");
            var local = Path.Combine(child, "library.txt");
            var bytes = File.ReadAllBytes(local);
            var service = new SubmoduleCommandService(new GitCliService());

            var error = await Record.ExceptionAsync(() =>
                service.ExecuteAsync(TestCheckout.At(parent), selection, SubmoduleAction.Deinitialize, default));

            Assert.True(File.Exists(local), $"A non-exact path removed {selection}");
            Assert.Equal(bytes, File.ReadAllBytes(local));
            Assert.True(File.Exists(Path.Combine(child, ".git")));
            Assert.Contains("submodule", Assert.IsAssignableFrom<ArgumentException>(error).Message,
                StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(fixture);
        }
    }
}
