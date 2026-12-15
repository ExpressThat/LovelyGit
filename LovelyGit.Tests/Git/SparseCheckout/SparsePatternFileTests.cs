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
    public async Task KeepsOrderDuplicatesAndEscapesAcrossLargeFiles(
        string format, string newline, bool finalNewline)
    {
        var directory = Directory.CreateTempSubdirectory("lovelygit-sparse-format-");
        try
        {
            var encoding = format switch
            {
                "utf16" => Encoding.Unicode,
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
