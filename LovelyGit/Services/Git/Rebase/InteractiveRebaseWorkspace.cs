using ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.Rebase;

namespace ExpressThat.LovelyGit.Services.Git.Rebase;

// An interactive rebase may be continued after restarting LovelyGit. Record the
// files we own so that cleanup never has to delete an entire directory tree.
internal static class InteractiveRebaseWorkspace
{
    private const string Owner = ".lovelygit-plan";

    public static string Create(string git, IReadOnlyList<InteractiveRebasePlanItem> plan)
    {
        var root = GetRoot(git);
        var id = Guid.NewGuid().ToString("N");
        var directory = Directory.CreateDirectory(Path.Combine(root, id));
        var messages = plan.Select((item, index) => (item.Action, index))
            .Where(entry => entry.Action == InteractiveRebaseAction.Reword)
            .Select(entry => entry.index.ToString(System.Globalization.CultureInfo.InvariantCulture));
        File.WriteAllLines(Path.Combine(directory.FullName, Owner), messages.Prepend(id));
        return directory.FullName;
    }

    public static void Cleanup(string git, string? current)
    {
        var root = GetRoot(git);
        if (!Directory.Exists(root)) return;
        if (current != null)
        {
            RemovePlan(new DirectoryInfo(current));
        }
        else
        {
            foreach (var plan in new DirectoryInfo(root).EnumerateDirectories())
                RemovePlan(plan);
        }
        if (!Directory.EnumerateFileSystemEntries(root).Any()) Directory.Delete(root);
    }

    private static string GetRoot(string git)
    {
        var app = Path.Combine(git, "lovelygit");
        var root = Path.Combine(app, "rebase");
        if (IsLink(new DirectoryInfo(app)) || IsLink(new DirectoryInfo(root)))
            throw new IOException("The interactive rebase plan folder is a link. Check the Git directory.");
        return root;
    }

    private static bool IsLink(FileSystemInfo file) =>
        file.Exists && (file.Attributes & FileAttributes.ReparsePoint) != 0;

    private static void RemovePlan(DirectoryInfo directory)
    {
        if (!Guid.TryParseExact(directory.Name, "N", out _) || IsLink(directory)) return;
        var owner = new FileInfo(Path.Combine(directory.FullName, Owner));
        if (!owner.Exists || IsLink(owner) || owner.Length > 1024) return;
        var items = File.ReadAllLines(owner.FullName);
        if (items.Length == 0 || items[0] != directory.Name) return;

        foreach (var item in items.AsSpan(1))
        {
            if (int.TryParse(item, out var index) && index is >= 0 and < NativeInteractiveRebasePlanReader.MaximumCommitCount)
                File.Delete(Path.Combine(directory.FullName, $"message-{index}.txt"));
        }
        File.Delete(Path.Combine(directory.FullName, "todo"));
        owner.Delete();
        if (!directory.EnumerateFileSystemInfos().Any()) directory.Delete();
    }
}
