using BLite.Core;
using BLite.Core.Collections;
using ExpressThat.LovelyGit.Services.Data.Models;

namespace ExpressThat.LovelyGit.Services.Data;

public partial class AppDbContext : DocumentDbContext
{
    public DocumentCollection<Guid, KnownGitRepository> KnownGitRepositorys { get; set; } = null!;

    public DocumentCollection<string, KnownGitRepositoryPath> KnownGitRepositoryPaths { get; set; } = null!;

    public DocumentCollection<string, KnownGitRepositoryOrder> KnownGitRepositoryOrders { get; set; } = null!;

    public DocumentCollection<string, SettingModel> Settings { get; set; } = null!;

    public AppDbContext() : this(GetBasePath())
    {
    }

    internal AppDbContext(string databasePath) : base(databasePath)
    {
        InitializeCollections();
    }

    public static void RegisterBsonKeys() => RegisterBsonKeys(GetBasePath());

    internal static void RegisterBsonKeys(string databasePath)
    {
        using var engine = new BLiteEngine(databasePath);
        engine.RegisterKeys(AppBsonKeys);
    }

    public static string GetBasePath()
    {
        return LovelyGitDataDirectory.GetFilePath("LovelyGit.blite");
    }
}
