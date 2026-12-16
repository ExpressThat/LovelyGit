using System.Runtime.InteropServices;
using System.Security.Cryptography;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Refs;

namespace ExpressThat.LovelyGit.Services.Git.Submodules;

internal static class SubmoduleReview
{
    // The folder and admin directory can be replaced without changing either the
    // path or the checked-out commit. Do not use timestamps as checkout identity.
    internal static string Create(
        GitSubmoduleDefinition definition,
        DirectoryIdentity folder,
        DirectoryIdentity admin,
        GitHeadState head)
    {
        Span<char> identities = stackalloc char[2 * DirectoryIdentity.Width];
        folder.Write(identities);
        admin.Write(identities[DirectoryIdentity.Width..]);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(MemoryMarshal.AsBytes(identities));
        Append(definition.Name);
        Append(definition.Path);
        Append(definition.Url);
        Append(definition.Branch ?? string.Empty);
        Append(head.ReviewReference);
        Append(head.Target?.Value ?? string.Empty);
        return Convert.ToHexString(hash.GetHashAndReset());

        void Append(string value)
        {
            Span<byte> length = stackalloc byte[sizeof(int)];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(length, value.Length);
            hash.AppendData(length);
            hash.AppendData(MemoryMarshal.AsBytes(value.AsSpan()));
        }
    }
}
