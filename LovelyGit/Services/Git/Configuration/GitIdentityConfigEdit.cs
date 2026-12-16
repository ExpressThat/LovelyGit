using System.Buffers;
using System.Security.Cryptography;
using ExpressThat.LovelyGit.Services.Git.Cli;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.Configuration;

// Git edits a private sibling so relative includes keep their meaning. Only
// the reviewed pair enters Git's config.lock protocol, in one replacement.
internal sealed class GitIdentityConfigEdit(GitRepositoryPaths paths, ResolveSavedCheckout resolve) : IAsyncDisposable
{
    private readonly string _config = Path.Combine(paths.GitDirectory, "config");
    private const string LockedMessage = "Git config.lock already exists. Wait for the other operation to finish.";
    private Snapshot? _original;
    private Snapshot? _prepared;
    private DirectoryIdentity? _owned;
    private string? _temporary;

    public string Candidate { get; } = Path.Combine(paths.GitDirectory, $".lovelygit-identity-{Guid.NewGuid():N}");

    public async Task PrepareAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (File.Exists(_config + ".lock") || Directory.Exists(_config + ".lock"))
            throw new IOException(LockedMessage);
        var input = Open(_config, allowMissing: true);
        await using var original = input;
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            Share = FileShare.Read,
            Options = FileOptions.Asynchronous,
        };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        await using var output = new FileStream(Candidate, options);
        _temporary = Candidate;
        _owned = Identify(Candidate);
        if (input != null)
        {
            _original = await CaptureAsync(_config, input, output, token).ConfigureAwait(false);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Candidate, File.GetUnixFileMode(_config));
        }
    }

    public async Task SetAsync(EditIdentityField edit, string key, string? value, CancellationToken token)
    {
        await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
        if (Identify(Candidate) != _owned) throw Changed();
        if (_prepared != null)
        {
            await using var prior = Open(Candidate)!;
            if (!await MatchesAsync(Candidate, prior, _prepared, token).ConfigureAwait(false)) throw Changed();
        }
        await edit(paths, Candidate, key, value, token).ConfigureAwait(false);
        // Git replaces the private file by rename. Capture the result before
        // yielding to another checkout check or starting the next field.
        Snapshot edited;
        await using (var input = Open(Candidate)!)
            edited = await CaptureAsync(Candidate, input, null, CancellationToken.None).ConfigureAwait(false);
        await resolve.RecheckAsync(paths, CancellationToken.None).ConfigureAwait(false);
        _prepared = edited;
        _owned = edited.Identity;
        token.ThrowIfCancellationRequested();
    }

    public async Task PublishAsync(CancellationToken token)
    {
        await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
        if (_prepared == null || Identify(Candidate) != _owned) throw Changed();
        var locked = _config + ".lock";
        try
        {
            File.Move(Candidate, locked);
        }
        catch (IOException error) when (File.Exists(locked) || Directory.Exists(locked))
        {
            throw new IOException(LockedMessage, error);
        }
        _temporary = locked;
        await using var candidate = Open(locked)!;
        if (!await MatchesAsync(locked, candidate, _prepared, token).ConfigureAwait(false)) throw Changed();
        await using var original = Open(_config, allowMissing: true);
        if (original == null ? _original != null :
            _original == null || !await MatchesAsync(_config, original, _original, token).ConfigureAwait(false))
            throw Changed();

        await resolve.RecheckAsync(paths, token).ConfigureAwait(false);
        if (Identify(locked) != _owned || (original != null && Identify(_config) != _original!.Identity))
            throw Changed();
        token.ThrowIfCancellationRequested();
        if (original == null) File.Move(locked, _config);
        else
        {
            // Windows must reopen the candidate for writing to merge file metadata.
            candidate.Dispose();
            File.Replace(locked, _config, null);
        }
        _temporary = null;
    }

    public async ValueTask DisposeAsync()
    {
        if (_temporary == null || _owned == null) return;
        await resolve.RecheckAsync(paths, CancellationToken.None).ConfigureAwait(false);
        if (File.Exists(_temporary) && Identify(_temporary) == _owned) File.Delete(_temporary);
    }

    private static FileStream? Open(string path, bool allowMissing = false)
    {
        try
        {
            _ = Identify(path);
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
                4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
        }
        catch (FileNotFoundException) when (allowMissing) { return null; }
    }

    private static DirectoryIdentity Identify(string path)
    {
        if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.ReadOnly)) != 0)
            throw new IOException("The repository configuration must be a regular writable file. Check for links and permissions.");
        return DirectoryIdentity.Read(path) ?? throw Changed();
    }

    private static async Task<bool> MatchesAsync(string path, Stream stream, Snapshot expected, CancellationToken token)
    {
        var actual = await CaptureAsync(path, stream, null, token).ConfigureAwait(false);
        return actual.Identity == expected.Identity && actual.Hash.AsSpan().SequenceEqual(expected.Hash);
    }

    private static async Task<Snapshot> CaptureAsync(
        string path, Stream source, Stream? copy, CancellationToken token)
    {
        var identity = Identify(path);
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        try
        {
            int count;
            while ((count = await source.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
            {
                digest.AppendData(buffer, 0, count);
                if (copy != null) await copy.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
            }
            return new Snapshot(identity, digest.GetHashAndReset());
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private static IOException Changed() =>
        new("The Git configuration changed while editing the identity. Refresh and review it before retrying.");

    private sealed record Snapshot(DirectoryIdentity Identity, byte[] Hash);
}
