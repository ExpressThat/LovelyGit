using System.Text;
using ExpressThat.LovelyGit.Services.Git.SparseCheckout;

namespace LovelyGit.Tests.Git.SparseCheckout;

public sealed class SparsePatternFileTests
{
    [Theory]
    [InlineData("utf8", "\r\n", true)]
    [InlineData("ascii", "\n", false)]
    [InlineData("unicode", "\n", true)]
    [InlineData("utf16", "\r\n", false)]
    [InlineData("utf16be", "\n", false)]
    [InlineData("utf32", "\n", true)]
    [InlineData("utf32be", "\r\n", false)]
    public async Task KeepsOrderDuplicatesAndEscapesAcrossLargeFiles(
        string format, string newline, bool finalNewline)
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-sparse-format-");
        try
        {
            var encoding = format switch
            {
                "utf16" => Encoding.Unicode,
                "utf16be" => Encoding.BigEndianUnicode,
                "utf32" => Encoding.UTF32,
                "utf32be" => new UTF32Encoding(true, true),
                "ascii" => new UTF8Encoding(false),
                _ => Encoding.UTF8,
            };
            var name = format == "unicode" ? "/日本語/é/**" : "/src/libs/**";
            var padded = format == "unicode" ? $"\u3000{name}\u00a0" : $"\t{name} ";
            var longLine = "/" + new string('a', 70_000) + "/**";
            string[] source =
            [
                "# generated pattern file", "\t# comment", "", padded, "   ",
                longLine, "!/ignored/*", @"\#literal", "path with spaces", name
            ];
            var content = string.Join(newline, source) + (finalNewline ? newline : "");
            var state = await ReadAsync(directory, content, encoding);

            Assert.True(state.Enabled);
            Assert.False(state.ConeMode);
            Assert.Equal(6, state.PatternCount);
            Assert.Equal(string.Join('\n', name, longLine, "!/ignored/*", @"\#literal",
                "path with spaces", name), state.PatternText);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CleanPrefixCanSwitchToInPlaceCompactionMidFile(bool bom)
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-sparse-compact-");
        try
        {
            var prefix = string.Concat(Enumerable.Repeat("/utf8/日本語/**\n", 6000));
            var source = prefix + "  spaced  \n# comment\r\n\r\n!/skip/**\r\n/a/**\n\t# end\n\u3000末尾\u00a0";
            var state = await ReadAsync(directory, source, new UTF8Encoding(bom));

            Assert.Equal(6004, state.PatternCount);
            Assert.Equal(prefix + "spaced\n!/skip/**\n/a/**\n末尾", state.PatternText);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task AllCommentsProduceAnEmptyEnabledSpecification()
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-sparse-empty-");
        try
        {
            var comments = string.Concat(Enumerable.Repeat("   # ignored\r\n\n", 10_000));
            var state = await ReadAsync(directory, comments, Encoding.UTF8);

            Assert.True(state.Enabled);
            Assert.Empty(state.PatternText);
            Assert.Equal(0, state.PatternCount);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(65_535)]
    [InlineData(65_536)]
    [InlineData(65_537)]
    [InlineData(4 * 1024 * 1024)]
    [InlineData(4 * 1024 * 1024 + 1)]
    public async Task Utf8WhitespaceAndCommentsMatchStreamingAcrossSizeBoundaries(int size)
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-sparse-edges-");
        try
        {
            const string content =
                "\n\u3000 \t\u00a0# 省略\r\n" +
                "\u00a0\t\u3000漢 字/🦊\u2003 \u3000\n" +
                "\u2003\u00a0\n" +
                "é\u00a0é\r\n" +
                "🦊/\\#literal\t\u2009 ";
            var encoding = new UTF8Encoding(false);
            var input = "#" + new string('x', size - 1 - encoding.GetByteCount(content)) + content;
            var state = await ReadAsync(directory, input, encoding);

            Assert.Equal(3, state.PatternCount);
            Assert.Equal("漢 字/🦊\né\u00a0é\n🦊/\\#literal", state.PatternText);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static async Task<SparseCheckoutState> ReadAsync(
        DirectoryInfo directory, string text, Encoding encoding)
    {
        var git = directory.CreateSubdirectory(".git");
        await File.WriteAllTextAsync(Path.Combine(git.FullName, "config"),
            "[core]\n sparseCheckout = true\n sparseCheckoutCone = false\n");
        var info = git.CreateSubdirectory("info");
        await File.WriteAllTextAsync(Path.Combine(info.FullName, "sparse-checkout"), text, encoding);
        return await new NativeSparseCheckoutReader().ReadAsync(directory.FullName, CancellationToken.None);
    }
}
