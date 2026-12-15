using System.Buffers.Binary;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal sealed partial class GitIndexStatusScanner
{
    private static (GitObjectId? Root, bool RequiresGit) ReadStatusExtensions(
        byte[] indexBytes,
        int offset,
        int hashLength,
        GitObjectFormat objectFormat)
    {
        GitObjectId? root = null;
        var checksumOffset = indexBytes.Length - hashLength;
        while (checksumOffset - offset >= 8)
        {
            var signature = indexBytes.AsSpan(offset, 4);
            var size = BinaryPrimitives.ReadUInt32BigEndian(indexBytes.AsSpan(offset + 4, 4));
            offset += 8;
            // Lowercase signatures such as link (split index) and sdir (sparse index)
            // change the meaning of the entries. A TREE extension can precede them.
            if (signature[0] is < (byte)'A' or > (byte)'Z' || size > checksumOffset - offset)
                return (null, true);

            if (signature.SequenceEqual("TREE"u8))
                root = TryReadCacheTreeRootId(indexBytes.AsSpan(offset, (int)size), hashLength, objectFormat);

            offset += (int)size;
        }

        return (root, false);
    }

    private static GitObjectId? TryReadCacheTreeRootId(
        ReadOnlySpan<byte> cacheTree,
        int hashLength,
        GitObjectFormat objectFormat)
    {
        var pathEnd = cacheTree.IndexOf((byte)0);
        if (pathEnd != 0)
        {
            return null;
        }

        var lineEnd = cacheTree[(pathEnd + 1)..].IndexOf((byte)'\n');
        if (lineEnd < 0)
        {
            return null;
        }

        var objectOffset = pathEnd + 1 + lineEnd + 1;
        if (objectOffset + hashLength > cacheTree.Length || cacheTree[pathEnd + 1] == (byte)'-')
        {
            return null;
        }

        return new GitObjectId(
            Convert.ToHexString(cacheTree.Slice(objectOffset, hashLength)).ToLowerInvariant(),
            objectFormat);
    }
}
