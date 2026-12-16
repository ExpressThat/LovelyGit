using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.Submodules;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.WorkingTree;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;
using LovelyGit.Tests.Data;

namespace LovelyGit.Tests.Git.Submodules;

[Collection(SavedCheckoutCollection.Name)]
public sealed class SubmoduleReviewTests
{
    [Theory]
    [InlineData("checkout")]
    [InlineData("administration")]
    [InlineData("branch")]
    [InlineData("url")]
    [InlineData("missing")]
    public async Task DeinitializeRequiresTheReviewedCheckoutEvenAtTheSamePathAndCommit(string change)
    {
        var root = SubmoduleRepositoryTemplate.CreateCopy("lovelygit-submodule-review-");
        try
        {
            using var fixture = new KnownRepositoryFixture();
            var parent = Path.Combine(root.FullName, "parent");
            var saved = await fixture.Repositories.RegisterAsync(parent);
            var reader = new NativeSubmoduleReader();
            var original = Assert.Single(await reader.ReadAsync(parent, default));
            var child = Path.Combine(parent, original.Path);
            var admin = (await TestCheckout.At(child)(default)).WorktreeGitDirectory;
            switch (change)
            {
                case "checkout":
                case "administration":
                    var folder = change == "checkout" ? child : admin;
                    var previous = Path.Combine(root.FullName, "previous");
                    Directory.Move(folder, previous);
                    Directory.CreateDirectory(folder);
                    foreach (var file in Directory.EnumerateFiles(previous))
                        File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
                    foreach (var directory in Directory.EnumerateDirectories(previous))
                        Directory.Move(directory, Path.Combine(folder, Path.GetFileName(directory)));
                    break;
                case "branch":
                    File.WriteAllText(Path.Combine(admin, "HEAD"), original.CurrentCommit + "\n");
                    break;
                case "url":
                    File.AppendAllText(Path.Combine(parent, ".gitmodules"), "\nurl = ../somewhere-else\n");
                    break;
            }

            var calls = 0;
            var handler = new ManageSubmoduleCommandResolver(fixture.Repositories,
                new SubmoduleCommandService(new GitCliService(), (_, _, _) =>
                {
                    calls++;
                    return Task.FromResult<string?>(null);
                }));
            var response = await handler.Resolve(new NativeCommand<ManageSubmoduleCommandArguments>
            {
                CommandType = NativeMessageType.ManageSubmodule,
                CommandUniqueId = "review",
                Arguments = new ManageSubmoduleCommandArguments
                {
                    RepositoryId = saved.Id,
                    Path = original.Path,
                    Action = SubmoduleAction.Deinitialize,
                    ExpectedReviewId = change == "missing" ? null : original.ReviewId,
                },
            });

            Assert.Equal(0, calls);
            Assert.False(response.IsSuccess);
            Assert.Equal("review", response.CommandUniqueId);
            Assert.Contains("review", response.ErrorMessage, StringComparison.OrdinalIgnoreCase);
            var next = Assert.Single(await reader.ReadAsync(parent, default));
            Assert.False(string.IsNullOrEmpty(next.ReviewId));
            Assert.Equal(original.CurrentCommit, next.CurrentCommit);
            if (change == "missing") Assert.Equal(original.ReviewId, next.ReviewId);
            else Assert.NotEqual(original.ReviewId, next.ReviewId);
            Assert.Equal("library\n", File.ReadAllText(Path.Combine(child, "library.txt")));
            Assert.True(File.Exists(Path.Combine(child, ".git")));
        }
        finally
        {
            RepositoryTemplateLifetime.DeleteDirectory(root);
        }
    }
}
