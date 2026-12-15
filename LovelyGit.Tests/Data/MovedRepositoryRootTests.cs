using ExpressThat.LovelyGit.Services.Dialogs;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.NativeMessaging;
using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.KnownRepository;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace LovelyGit.Tests.Data;

public sealed class MovedRepositoryRootTests
{
    [Theory]
    [InlineData("ref: refs/heads/main", true)]
    [InlineData("ref: refs/heads/feature/日本語\r\n", true)]
    [InlineData("ref: refs/heads/../foo", false)]
    [InlineData("ref: refs/heads/foo.lock", false)]
    [InlineData("ref: refs/heads/", false)]
    [InlineData("ref: /tmp/anything", false)]
    [InlineData("ref: refs/heads/main\nref: refs/heads/other", false)]
    [InlineData("", false)]
    [InlineData("oversize", false)]
    [InlineData("sha1", true)]
    [InlineData("sha256", true)]
    [InlineData("wrong-length", false)]
    public async Task ReconnectingChecksSymbolicAndDetachedHeads(string input, bool valid)
    {
        var folder = Directory.CreateTempSubdirectory("lovelygit-reconnect-head-");
        try
        {
            var git = folder.CreateSubdirectory(".git");
            git.CreateSubdirectory("objects");
            if (input == "sha256")
            {
                File.WriteAllText(Path.Combine(git.FullName, "config"), "[extensions]\n objectFormat = sha256\n");
            }
            var value = input switch
            {
                "sha1" => new string('a', 40),
                "sha256" or "wrong-length" => new string('b', 64),
                "oversize" => "ref: refs/heads/" + new string('c', 4096),
                _ => input,
            };
            var head = Path.Combine(git.FullName, "HEAD");
            File.WriteAllText(head, value);

            var error = await RepositoryRootCheck.GetErrorAsync(folder.FullName, validateHead: true);

            if (valid) Assert.Null(error);
            else Assert.Contains("invalid HEAD", error);
            Assert.Equal(value, File.ReadAllText(head));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChoosingAFolderOnlyReturnsAPathOrCancellation(bool cancel)
    {
        var folder = Directory.CreateTempSubdirectory("lovelygit-choose-moved-");
        try
        {
            var picker = new Picker(cancel ? null : folder.FullName + Path.DirectorySeparatorChar);
            var resolver = new ChooseCloneDestinationCommandResolver(picker);
            var result = await resolver.Resolve(new NativeCommand<EmptyCommandArguments>
            {
                CommandType = NativeMessageType.ChooseMovedRepository,
                CommandUniqueId = "browse",
            });

            Assert.True(result.IsSuccess);
            Assert.Equal("browse", result.CommandUniqueId);
            Assert.Equal("Locate moved Git repository", picker.Title);
            var selected = Assert.IsType<CommandResponse<CloneDestinationResponse?>>(result).Result;
            if (cancel) Assert.Null(selected);
            else Assert.Equal(folder.FullName, selected?.ParentPath);
            Assert.Empty(folder.EnumerateFileSystemInfos());
        }
        finally
        {
            folder.Delete();
        }
    }

    private sealed class Picker(string? path) : IFolderPicker
    {
        public string? Title { get; private set; }
        public Task<string?> PickFolderAsync(CancellationToken cancellationToken, string title)
        {
            Title = title;
            return Task.FromResult(path);
        }
    }
}
