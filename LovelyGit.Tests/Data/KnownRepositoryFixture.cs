using ExpressThat.LovelyGit.Services.Data;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using LovelyGit.Tests.Git;

namespace LovelyGit.Tests.Data;

internal sealed class KnownRepositoryFixture : IDisposable
{
    private readonly string _databasePath;
    private readonly DirectoryInfo _root;

    public KnownRepositoryFixture()
    {
        _root = Directory.CreateTempSubdirectory("lovelygit-path-index-");
        RepositoryPath = Directory.CreateDirectory(Path.Combine(_root.FullName, "Repository")).FullName;
        _databasePath = LovelyGitDataDirectory.GetFilePath("LovelyGit.blite", Path.Combine(_root.FullName, "data"));
        Context = OpenContext();
        Repositories = new KnownGitRepositorysRepository(
            Context,
            new KnownGitRepositoryOrderRepository(Context));
    }

    public AppDbContext Context { get; private set; }
    public string RepositoryPath { get; }
    public string RootPath => _root.FullName;
    public KnownGitRepositorysRepository Repositories { get; private set; }

    public void Reopen()
    {
        Context.Dispose();
        Context = OpenContext();
        Repositories = new KnownGitRepositorysRepository(Context, new KnownGitRepositoryOrderRepository(Context));
    }

    private AppDbContext OpenContext()
    {
        AppDbContext.RegisterBsonKeys(_databasePath);
        return new AppDbContext(_databasePath);
    }

    public void Dispose()
    {
        Context.Dispose();
        RepositoryTemplateLifetime.DeleteDirectory(_root);
    }
}
