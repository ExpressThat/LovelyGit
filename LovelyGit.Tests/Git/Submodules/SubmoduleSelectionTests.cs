using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Submodules;

namespace LovelyGit.Tests.Git.Submodules;

public sealed class SubmoduleSelectionTests
{
    private const string Relative = "deps/library";

    [Theory]
    [InlineData(SubmoduleAction.Initialize, "update --init --recursive")]
    [InlineData(SubmoduleAction.Update, "update --recursive")]
    [InlineData(SubmoduleAction.Synchronize, "sync --recursive")]
    [InlineData(SubmoduleAction.Deinitialize, "deinit")]
    public void GitReceivesOneLiteralTargetAndNoForceFlag(SubmoduleAction action, string operation)
    {
        const string path = "deps/lib [old]";
        var arguments = SubmoduleCommandService.BuildArguments(action, path);
        Assert.Equal(["--literal-pathspecs", "submodule", .. operation.Split(' '), "--", path], arguments);
    }

    [Theory]
    [InlineData(SubmoduleAction.Initialize, "missing source", "missing source")]
    [InlineData(SubmoduleAction.Update, "", "could not update")]
    [InlineData(SubmoduleAction.Synchronize, "offline", "may have changed")]
    public async Task FailedOrUnverifiableUpdatesKeepLocalFilesAndPermitRetry(
        SubmoduleAction action, string outcome, string message)
    {
        var root = SubmoduleRepositoryTemplate.CreateCopy("lovelygit-submodule-update-");
        try
        {
            var parent = Path.Combine(root.FullName, "parent");
            var file = Path.Combine(parent, Relative, "library.txt");
            File.WriteAllText(file, "local notes");
            var offline = false;
            var attempts = 0;
            ResolveSavedCheckout resolve = token => offline
                ? throw new InvalidOperationException("offline")
                : TestCheckout.At(parent)(token);
            var service = new SubmoduleCommandService(null!, (arguments, directory, _) =>
            {
                Assert.Equal(parent, directory);
                Assert.Equal(Relative, arguments[^1]);
                if (++attempts != 1) return Task.FromResult<string?>(null);
                offline = outcome == "offline";
                return Task.FromResult<string?>(offline ? null : outcome);
            });

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.ExecuteAsync(resolve, Relative, action, default));

            Assert.Contains(message, error.Message);
            Assert.Equal("local notes", File.ReadAllText(file));
            offline = false;
            await service.ExecuteAsync(resolve, Relative, action, default);
            Assert.Equal(2, attempts);
            Assert.Equal("local notes", File.ReadAllText(file));
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(root);
        }
    }

    [Theory]
    [InlineData("ambiguous", "Multiple submodules")]
    [InlineData("name", "Multiple submodules")]
    [InlineData("untracked", "index")]
    [InlineData("unlinked", ".git link")]
    [InlineData("replaced", "no longer points")]
    [InlineData("commit", "different commit")]
    [InlineData("missing index", "index")]
    public async Task InvalidOrUnverifiableSelectionNeverRunsGit(string damage, string reason)
    {
        var root = SubmoduleRepositoryTemplate.CreateCopy("lovelygit-submodule-guard-");
        try
        {
            var parent = Path.Combine(root.FullName, "parent");
            var definition = Path.Combine(parent, ".gitmodules");
            var child = Path.Combine(parent, Relative);
            var admin = (await TestCheckout.At(child)(default)).WorktreeGitDirectory;
            var pointer = Path.Combine(child, ".git");
            var review = await SubmoduleRepositoryTemplate.ReviewAsync(parent);
            switch (damage)
            {
                case "ambiguous":
                    File.AppendAllText(definition, "\n[submodule \"other\"]\npath = deps/library\nurl = ../other\n");
                    break;
                case "name":
                    File.AppendAllText(definition, "\n[submodule \"library\"]\npath = deps/other\nurl = ../other\n");
                    break;
                case "untracked":
                    File.Delete(Path.Combine(parent, ".git", "index"));
                    break;
                case "unlinked":
                    File.Delete(pointer);
                    break;
                case "replaced":
                    File.WriteAllText(pointer, $"gitdir: {Path.Combine(root.FullName, "child", ".git")}");
                    break;
                case "commit":
                    File.WriteAllText(Path.Combine(admin, "HEAD"), new string('1', 40));
                    break;
                case "missing index":
                    File.Delete(Path.Combine(admin, "index"));
                    break;
            }
            var config = File.ReadAllBytes(definition);
            var local = Path.Combine(child, "local");
            File.WriteAllText(local, "keep");
            var service = new SubmoduleCommandService(null!);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.ExecuteAsync(TestCheckout.At(parent), Relative, SubmoduleAction.Deinitialize, default, review));

            Assert.Contains(reason, error.Message);
            Assert.Equal(config, File.ReadAllBytes(definition));
            Assert.Equal("keep", File.ReadAllText(local));
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(root);
        }
    }

    [Theory]
    [InlineData(SubmoduleAction.Update, "definition")]
    [InlineData(SubmoduleAction.Synchronize, "child")]
    [InlineData(SubmoduleAction.Initialize, "cancel")]
    [InlineData(SubmoduleAction.Deinitialize, "child")]
    public async Task LateSelectionChangesDoNotTouchTheOriginalOrReplacement(SubmoduleAction action, string change)
    {
        var root = SubmoduleRepositoryTemplate.CreateCopy("lovelygit-submodule-recheck-");
        try
        {
            var parent = Path.Combine(root.FullName, "parent");
            var child = Path.Combine(parent, Relative);
            var away = Path.Combine(root.FullName, "offline");
            var file = Path.Combine(child, "library.txt");
            var original = File.ReadAllBytes(file);
            var config = Path.Combine(parent, ".git", "config");
            var before = File.ReadAllText(config);
            var review = await SubmoduleRepositoryTemplate.ReviewAsync(parent);
            var checks = 0;
            using var cancellation = new CancellationTokenSource();
            ResolveSavedCheckout resolve = token =>
            {
                if (++checks == 2)
                {
                    if (change == "child")
                    {
                        Directory.Move(child, away);
                        Directory.CreateDirectory(child);
                        File.WriteAllText(file, "replacement");
                    }
                    if (change == "definition")
                        File.AppendAllText(Path.Combine(parent, ".gitmodules"), "\nurl = ../other\n");
                    if (change == "cancel") cancellation.Cancel();
                }
                return TestCheckout.At(parent)(token);
            };
            var service = new SubmoduleCommandService(new GitCliService());
            var error = await Record.ExceptionAsync(() =>
                service.ExecuteAsync(resolve, Relative, action, cancellation.Token, review));

            if (change == "cancel") Assert.IsAssignableFrom<OperationCanceledException>(error);
            else Assert.Contains("changed", Assert.IsType<InvalidOperationException>(error).Message);
            if (change == "child") Assert.Equal("replacement", File.ReadAllText(file));
            Assert.Equal(original, File.ReadAllBytes(change == "child" ? Path.Combine(away, "library.txt") : file));
            Assert.Equal(before, File.ReadAllText(config));
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(root);
        }
    }
}
