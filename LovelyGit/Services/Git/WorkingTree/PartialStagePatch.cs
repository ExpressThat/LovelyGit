using System.Text;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

// Include every indexed line in one anchored hunk. Git can check the preimage
// under its index lock. Git patch boundaries use LF even for CR-only sources.
internal static class PartialStagePatch
{
    private static ReadOnlySpan<byte> NoNewline => "\n\\ No newline at end of file\n"u8;

    public static byte[] Build(string path, string indexed, string result, string? createMode, string? deleteMode)
    {
        var oldCount = CountGitLines(indexed);
        var newCount = CountGitLines(result);
        var mode = createMode != null ? $"new file mode {createMode}\n"
            : deleteMode != null ? $"deleted file mode {deleteMode}\n" : "";
        var from = createMode != null ? "/dev/null" : $"a/{path}";
        var to = deleteMode != null ? "/dev/null" : $"b/{path}";
        var header = $"diff --git a/{path} b/{path}\n{mode}--- {from}\n+++ {to}\n" +
            $"@@ -{(oldCount == 0 ? 0 : 1)},{oldCount} +{(newCount == 0 ? 0 : 1)},{newCount} @@\n";

        var prefix = indexed.AsSpan().CommonPrefixLength(result);
        prefix = indexed.AsSpan(0, prefix).LastIndexOf('\n') + 1;
        var common = indexed.AsSpan(0, prefix);
        var oldPart = indexed.AsSpan(prefix);
        var newPart = result.AsSpan(prefix);
        var suffix = SharedTail(oldPart, newPart);
        var tail = oldPart[^suffix..];
        oldPart = oldPart[..^suffix];
        newPart = newPart[..^suffix];

        var size = checked(Encoding.UTF8.GetByteCount(header) + Size(common) + Size(oldPart) +
            Size(newPart) + Size(tail));
        var bytes = GC.AllocateUninitializedArray<byte>(size);
        var destination = bytes.AsSpan(Encoding.UTF8.GetBytes(header, bytes));
        Write(ref destination, (byte)' ', common);
        Write(ref destination, (byte)'-', oldPart);
        Write(ref destination, (byte)'+', newPart);
        Write(ref destination, (byte)' ', tail);
        if (!destination.IsEmpty) throw new InvalidDataException("Patch length mismatch.");
        return bytes;
    }

    private static int SharedTail(ReadOnlySpan<char> before, ReadOnlySpan<char> after)
    {
        var limit = Math.Min(before.Length, after.Length);
        var count = 0;
        while (count < limit && before[^(count + 1)] == after[^(count + 1)]) count++;
        if ((count == before.Length || before[^(count + 1)] == '\n') &&
            (count == after.Length || after[^(count + 1)] == '\n')) return count;
        var separator = before[^count..].IndexOf('\n');
        return separator < 0 ? 0 : count - separator - 1;
    }

    private static int CountGitLines(ReadOnlySpan<char> text) =>
        text.Count('\n') + (!text.IsEmpty && text[^1] != '\n' ? 1 : 0);

    private static int Size(ReadOnlySpan<char> text) => checked(
        Encoding.UTF8.GetByteCount(text) + CountGitLines(text) +
        (!text.IsEmpty && text[^1] != '\n' ? NoNewline.Length : 0));

    private static void Write(ref Span<byte> destination, byte prefix, ReadOnlySpan<char> remaining)
    {
        while (!remaining.IsEmpty)
        {
            var end = remaining.IndexOf('\n');
            var line = end < 0 ? remaining : remaining[..(end + 1)];
            destination[0] = prefix;
            var written = Encoding.UTF8.GetBytes(line, destination[1..]);
            destination = destination[(written + 1)..];
            if (end < 0)
            {
                NoNewline.CopyTo(destination);
                destination = destination[NoNewline.Length..];
                return;
            }
            remaining = remaining[(end + 1)..];
        }
    }
}
