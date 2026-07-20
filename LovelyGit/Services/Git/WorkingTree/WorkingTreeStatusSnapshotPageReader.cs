using System.Buffers;
using System.Text;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

internal static class WorkingTreeStatusSnapshotPageReader
{
    public static List<WorkingTreeChangedFile> ReadPage(
        WorkingTreeStatusSnapshot snapshot,
        WorkingTreePageGroup group,
        int offset,
        int limit)
    {
        var targets = group == WorkingTreePageGroup.Staged
            ? ReadOffsets(snapshot.StagedIndexPath, offset, limit, WorkingTreeChangeGroup.Staged)
            : ReadWorkingOffsets(snapshot, offset, limit);
        using var raw = new FileStream(snapshot.RawPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var files = new List<WorkingTreeChangedFile>(targets.Count);
        foreach (var target in targets)
        {
            raw.Position = target.Offset;
            files.Add(ReadFile(raw, target.Group));
        }

        return files;
    }

    private static List<OffsetTarget> ReadWorkingOffsets(
        WorkingTreeStatusSnapshot snapshot,
        int offset,
        int limit)
    {
        var targets = new List<OffsetTarget>(limit);
        AppendSegment(
            targets,
            snapshot.UnstagedIndexPath,
            snapshot.UnstagedCount,
            WorkingTreeChangeGroup.Unstaged,
            ref offset,
            limit);
        AppendSegment(
            targets,
            snapshot.UntrackedIndexPath,
            snapshot.UntrackedCount,
            WorkingTreeChangeGroup.Untracked,
            ref offset,
            limit);
        AppendSegment(
            targets,
            snapshot.UnmergedIndexPath,
            snapshot.UnmergedCount,
            WorkingTreeChangeGroup.Unmerged,
            ref offset,
            limit);
        return targets;
    }

    private static void AppendSegment(
        List<OffsetTarget> targets,
        string indexPath,
        int count,
        WorkingTreeChangeGroup group,
        ref int offset,
        int limit)
    {
        if (targets.Count == limit) return;
        if (offset >= count)
        {
            offset -= count;
            return;
        }

        var take = Math.Min(limit - targets.Count, count - offset);
        targets.AddRange(ReadOffsets(indexPath, offset, take, group));
        offset = 0;
    }

    private static List<OffsetTarget> ReadOffsets(
        string indexPath,
        int offset,
        int limit,
        WorkingTreeChangeGroup group)
    {
        using var stream = new FileStream(indexPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        stream.Position = checked((long)offset * sizeof(long));
        using var reader = new BinaryReader(stream);
        var available = checked((int)((stream.Length - stream.Position) / sizeof(long)));
        var count = Math.Min(limit, available);
        var targets = new List<OffsetTarget>(count);
        for (var index = 0; index < count; index++)
            targets.Add(new OffsetTarget(reader.ReadInt64(), group));
        return targets;
    }

    private static WorkingTreeChangedFile ReadFile(
        FileStream stream,
        WorkingTreeChangeGroup group)
    {
        var x = ReadRequiredByte(stream);
        var y = ReadRequiredByte(stream);
        _ = ReadRequiredByte(stream);
        var path = ReadNulTerminatedUtf8(stream);
        var oldPath = x is (byte)'R' or (byte)'C' || y is (byte)'R' or (byte)'C'
            ? ReadNulTerminatedUtf8(stream)
            : null;
        var status = group switch
        {
            WorkingTreeChangeGroup.Untracked => "Added",
            WorkingTreeChangeGroup.Unmerged => "Unmerged",
            WorkingTreeChangeGroup.Staged => ToStatus(x),
            _ => ToStatus(y),
        };
        return new WorkingTreeChangedFile
        {
            Group = group,
            OldPath = oldPath,
            Path = path,
            Status = status,
        };
    }

    private static string ReadNulTerminatedUtf8(FileStream stream)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(256);
        var length = 0;
        try
        {
            while (true)
            {
                var value = ReadRequiredByte(stream);
                if (value == 0) return Encoding.UTF8.GetString(buffer.AsSpan(0, length));
                if (length == buffer.Length)
                {
                    var expanded = ArrayPool<byte>.Shared.Rent(buffer.Length * 2);
                    buffer.AsSpan(0, length).CopyTo(expanded);
                    ArrayPool<byte>.Shared.Return(buffer);
                    buffer = expanded;
                }

                buffer[length++] = value;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static byte ReadRequiredByte(FileStream stream)
    {
        var value = stream.ReadByte();
        return value < 0 ? throw new EndOfStreamException() : (byte)value;
    }

    private static string ToStatus(byte value) => value switch
    {
        (byte)'A' => "Added",
        (byte)'D' => "Deleted",
        (byte)'R' => "Renamed",
        (byte)'C' => "Copied",
        _ => "Modified",
    };

    private readonly record struct OffsetTarget(long Offset, WorkingTreeChangeGroup Group);
}
