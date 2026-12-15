using ExpressThat.LovelyGit.Services.Data;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using LovelyGit.Tests.Git;

namespace LovelyGit.Tests.Data;

internal sealed class KnownRepositoryFixture : IDisposable
{
    private readonly string? _previousDataDirectory;
    private readonly DirectoryInfo _root;

    public KnownRepositoryFixture()
    {
        _root = Directory.CreateTempSubdirectory("lovelygit-path-index-");
        RepositoryPath = Directory.CreateDirectory(Path.Combine(_root.FullName, "Repository")).FullName;
        _previousDataDirectory = Environment.GetEnvironmentVariable(
            LovelyGitDataDirectory.OverrideEnvironmentVariable);
        Environment.SetEnvironmentVariable(
            LovelyGitDataDirectory.OverrideEnvironmentVariable,
            Path.Combine(_root.FullName, "data"));
        AppDbContext.RegisterBsonKeys();
        Context = new AppDbContext();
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
        AppDbContext.RegisterBsonKeys();
        Context = new AppDbContext();
        Repositories = new KnownGitRepositorysRepository(Context, new KnownGitRepositoryOrderRepository(Context));
    }

    public void Dispose()
    {
        Context.Dispose();
        Environment.SetEnvironmentVariable(
            LovelyGitDataDirectory.OverrideEnvironmentVariable,
            _previousDataDirectory);
        RepositoryTemplateLifetime.DeleteDirectory(_root);
    }
}
