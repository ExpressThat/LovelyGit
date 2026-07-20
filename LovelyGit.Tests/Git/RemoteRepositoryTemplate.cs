namespace LovelyGit.Tests.Git;

internal static class RemoteRepositoryTemplate
{
    public static void RetargetConfig(string repositoryPath, string oldRoot, string newRoot)
    {
        var configPath = Path.Combine(repositoryPath, ".git", "config");
        var config = File.ReadAllText(configPath);
        File.WriteAllText(
            configPath,
            config.Replace(Escape(oldRoot), Escape(newRoot), StringComparison.Ordinal));
    }

    public static void WriteRef(string gitDirectory, string refName, string hash)
    {
        var path = Path.Combine(gitDirectory, refName.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, hash + "\n");
    }

    private static string Escape(string path) =>
        path.Replace("\\", "\\\\", StringComparison.Ordinal);
}
