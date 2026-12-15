using CliWrap.Builders;

namespace ExpressThat.LovelyGit.Services.Git.Cli;

// A hook or shell may have selected a completely different repository.
// Leave user identity, credential helpers and normal global configuration intact.
internal static class GitRepositoryEnvironment
{
    private static readonly string[] RepositoryVariables =
    [
        "GIT_DIR",
        "GIT_COMMON_DIR",
        "GIT_WORK_TREE",
        "GIT_IMPLICIT_WORK_TREE",
        "GIT_INDEX_FILE",
        "GIT_OBJECT_DIRECTORY",
        "GIT_ALTERNATE_OBJECT_DIRECTORIES",
        "GIT_QUARANTINE_PATH",
        "GIT_NAMESPACE",
        "GIT_PREFIX",
        "GIT_SHALLOW_FILE",
        "GIT_GRAFT_FILE",
        "GIT_CONFIG",
        "GIT_LITERAL_PATHSPECS",
        "GIT_GLOB_PATHSPECS",
        "GIT_NOGLOB_PATHSPECS",
        "GIT_ICASE_PATHSPECS",
    ];

    public static void ClearInheritedPaths(EnvironmentVariablesBuilder environment)
    {
        // CliWrap overlays its environment on the parent process. A missing
        // key would inherit the original value, so explicitly unset each one.
        foreach (var key in RepositoryVariables)
        {
            environment.Set(key, null);
        }
    }

    public static void ClearInheritedPaths(IDictionary<string, string?> environment)
    {
        foreach (var key in RepositoryVariables)
        {
            environment.Remove(key);
        }
    }
}
