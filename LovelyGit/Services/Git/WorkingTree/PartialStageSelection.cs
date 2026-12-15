using System.Text;
using ExpressThat.LovelyGit.Services.Git.Diffing;
using ExpressThat.LovelyGit.Services.Git.WorkingTree.Models;

namespace ExpressThat.LovelyGit.Services.Git.WorkingTree;

// One replacement can arrive as one side-by-side row or two independent
// combined rows. Index each side separately so either half can be selected.
internal sealed class PartialStageSelection
{
    private readonly Dictionary<int, WorkingTreePatchLine> _old = [];
    private readonly Dictionary<int, WorkingTreePatchLine> _new = [];

    public PartialStageSelection(IReadOnlyList<WorkingTreePatchLine> lines)
    {
        foreach (var line in lines)
        {
            if (line.ChangeType is not ("Deleted" or "Inserted" or "Modified"))
                throw new InvalidOperationException("Only changed lines can be included in a hunk.");
            if (line.ChangeType != "Inserted") Include(_old, line.OldLineNumber, line);
            if (line.ChangeType != "Deleted") Include(_new, line.NewLineNumber, line);
        }
    }

    private static void Include(Dictionary<int, WorkingTreePatchLine> side, int? number, WorkingTreePatchLine line)
    {
        if (number is not > 0 || !side.TryAdd(number.Value, line))
            throw new InvalidOperationException("Each selected line needs a unique positive line number.");
    }

    internal static InvalidOperationException Stale() =>
        new("Cannot apply this selection. The file or index changed. Refresh the diff and select the lines again.");

    public string Apply(string before, string after, bool reverse, CancellationToken token)
    {
        if (before.Length == 0 || after.Length == 0)
            return ApplySingleSide(before.Length == 0 ? after : before, before.Length == 0, reverse, token);

        var oldSide = LineDiffEngine.Prepare(before);
        var newSide = LineDiffEngine.Prepare(after, oldSide);
        var model = LineDiffEngine.BuildUnaligned(oldSide, newSide);
        var result = TryApply(model, before, after, reverse, token);
        if (result != null) return result;

        // The viewer also offers an ignore-whitespace layout. Its alignment
        // may differ, but selected bytes and line endings must still be exact.
        token.ThrowIfCancellationRequested();
        model = LineDiffEngine.BuildUnaligned(oldSide, newSide, ignoreWhitespace: true);
        return TryApply(model, before, after, reverse, token) ?? throw Stale();
    }

    private string ApplySingleSide(string text, bool added, bool reverse, CancellationToken token)
    {
        var targets = added ? _new : _old;
        if (targets.Count != _old.Count + _new.Count) throw Stale();
        var keepSelected = added != reverse;
        var output = new StringBuilder(keepSelected ? 128 : text.Length);
        var number = 0;
        var matched = 0;
        var offset = 0;
        while (offset < text.Length)
        {
            token.ThrowIfCancellationRequested();
            var start = offset;
            var length = text.AsSpan(start).IndexOfAny('\r', '\n');
            if (length < 0) length = text.Length - start;
            var ending = ReadEnding(text, length, ref offset);
            var selected = targets.TryGetValue(++number, out var line);
            if (selected)
            {
                var expected = added ? line!.NewText : line!.OldText;
                var expectedEnding = added ? line.NewLineEnding : line.OldLineEnding;
                if (!text.AsSpan(start, length).SequenceEqual(expected) || ending != (expectedEnding ?? "\n"))
                    throw Stale();
                matched++;
            }
            if (selected == keepSelected) output.Append(text, start, offset - start);
            if (keepSelected && matched == targets.Count) break;
        }
        return matched == targets.Count ? output.ToString() : throw Stale();
    }

    private string? TryApply(LineDiffModel model, string before, string after, bool reverse, CancellationToken token)
    {
        var output = new StringBuilder(reverse ? after.Length : before.Length);
        var matched = 0;
        var oldOffset = 0;
        var newOffset = 0;
        foreach (var row in LineDiffEngine.EnumerateRows(model))
        {
            token.ThrowIfCancellationRequested();
            if (row.OldIndex is { } oldIndex)
            {
                var text = model.OldLines[oldIndex];
                var ending = ReadEnding(before, text.Length, ref oldOffset);
                var selected = _old.TryGetValue(oldIndex + 1, out var line);
                if (selected)
                {
                    if (!row.IsChanged || line!.OldText != text || ending != (line.OldLineEnding ?? "\n") ||
                        (line.ChangeType == "Modified" && row.NewIndex + 1 != line.NewLineNumber))
                        return null;
                    matched++;
                }
                if (selected == reverse) AppendLine(output, text, ending);
            }

            if (row.NewIndex is { } newIndex)
            {
                var text = model.NewLines[newIndex];
                var ending = ReadEnding(after, text.Length, ref newOffset);
                var selected = _new.TryGetValue(newIndex + 1, out var line);
                if (selected)
                {
                    if (!row.IsChanged || line!.NewText != text || ending != (line.NewLineEnding ?? "\n") ||
                        (line.ChangeType == "Modified" && row.OldIndex + 1 != line.OldLineNumber))
                        return null;
                    matched++;
                }
                if (selected != reverse) AppendLine(output, text, ending);
            }
        }
        return matched == _old.Count + _new.Count ? output.ToString() : null;
    }

    private static void AppendLine(StringBuilder output, string text, string ending)
    {
        if (output.Length != 0 && output[^1] is not ('\n' or '\r'))
            throw new InvalidOperationException("Select the final newline change with the adjacent line.");
        output.Append(text).Append(ending);
    }

    private static string ReadEnding(string source, int length, ref int offset)
    {
        offset += length;
        if (offset == source.Length) return "";
        if (source[offset++] == '\n') return "\n";
        if (offset == source.Length || source[offset] != '\n') return "\r";
        offset++;
        return "\r\n";
    }
}
