namespace ExpressThat.LovelyGit.Services.Git.Cli;

internal sealed class RepositoryDestination
{
    private const int CleanupAttempts = 6;
    private const int PublishAttempts = 5;
    private const string AlreadyExists = "The repository destination already exists.";
    private readonly string _destination;

    public string Parent { get; }
    public string FolderName => Path.GetFileName(_destination);

    public RepositoryDestination(string parentPath, string directoryName)
    {
        var candidate = parentPath.Trim();
        if (candidate.Length == 0)
        {
            throw new ArgumentException("Destination folder is required.", nameof(parentPath));
        }
        if (!Path.IsPathFullyQualified(candidate))
        {
            throw new ArgumentException("Choose an absolute path for the destination folder.", nameof(parentPath));
        }

        Parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidate));
        EnsureParentExists();

        var name = directoryName.Trim();
        if (name.Length is 0 or > 255 ||
            name.EndsWith('.') ||
            name.Equals(".git", StringComparison.OrdinalIgnoreCase) ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            name.Contains('/') || name.Contains('\\'))
        {
            throw new ArgumentException("Repository folder name is not valid.", nameof(directoryName));
        }

        _destination = Path.GetFullPath(Path.Combine(Parent, name));
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (!string.Equals(Path.GetDirectoryName(_destination), Parent, comparison))
        {
            throw new ArgumentException("Repository destination must be inside the selected folder.");
        }
        if (Path.Exists(_destination))
        {
            throw new InvalidOperationException(AlreadyExists);
        }
    }

    private void EnsureParentExists()
    {
        if (!Directory.Exists(Parent))
        {
            throw new DirectoryNotFoundException("The destination folder does not exist.");
        }
    }

    public async Task<string> CreateAsync(
        Func<string, Task> populate,
        CancellationToken cancellationToken,
        Action<string, string>? move = null)
    {
        // A sibling lets us publish by rename. The requested name can be taken
        // by another process at any point and must never be a rollback target.
        cancellationToken.ThrowIfCancellationRequested();
        EnsureParentExists();
        var staging = Path.Combine(Parent, $".lovelygit-{Guid.NewGuid():N}");
        Directory.CreateDirectory(staging);
        try
        {
            await populate(staging).ConfigureAwait(false);
            await PublishAsync(staging, move ?? Directory.Move, cancellationToken).ConfigureAwait(false);
            return _destination;
        }
        catch (Exception failure)
        {
            await DeleteStagingAsync(staging, failure).ConfigureAwait(false);
            throw;
        }
    }

    private async Task PublishAsync(
        string staging, Action<string, string> move, CancellationToken cancellationToken)
    {
        // Windows can deny a directory rename while a newly written file
        // is briefly open. Retry only the final move, never the clone or init.
        for (var attempt = 1; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Path.Exists(_destination)) throw new InvalidOperationException(AlreadyExists);
            if (!Directory.Exists(Path.Combine(staging, ".git")))
            {
                throw new InvalidDataException("Git completed without creating a repository.");
            }

            try
            {
                move(staging, _destination);
                return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                if (Path.Exists(_destination)) throw new InvalidOperationException(AlreadyExists, error);
                if (attempt >= PublishAttempts || !MayBeBusy(error)) throw;
                await Task.Delay(25 << (attempt - 1), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    // Directory.Move can report either a Win32 code or HRESULT_FROM_WIN32.
    private static bool MayBeBusy(Exception error) => (uint)error.HResult is
        5 or 32 or 33 or 0x80070005 or 0x80070020 or 0x80070021;

    private static async Task DeleteStagingAsync(string staging, Exception failure)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Delete(staging, recursive: true);
                return;
            }
            catch (DirectoryNotFoundException)
            {
                // Git may have already removed the failed clone.
                return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                if (attempt == CleanupAttempts)
                {
                    throw new InvalidOperationException(
                        $"The temporary repository folder could not be removed: {staging}",
                        new AggregateException(failure, error));
                }
                if (OperatingSystem.IsWindows() && error is UnauthorizedAccessException)
                {
                    WindowsStagingCleanup.TryUnlinkReadOnlyFiles(staging);
                }
                await Task.Delay(TimeSpan.FromMilliseconds(50 * attempt)).ConfigureAwait(false);
            }
        }
    }
}
