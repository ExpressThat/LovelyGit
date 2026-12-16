using ExpressThat.LovelyGit.Services.Git.CommitGraph;

namespace LovelyGit.Tests.Git.CommitGraph;

public sealed class CommitFileDiffSourceCacheTests
{
    private static CommitDiffSourceKey Key(string path) =>
        new(Guid.Empty, "checkout", "commit", null, 0, null, path);

    [Fact]
    public void Set_KeepsOnlyTheMostRecentSource()
    {
        var cache = new CommitFileDiffSourceCache();
        var first = Source("old", "new");
        var second = Source("before", "after");

        cache.Set(Key("first"), first);
        cache.Set(Key("second"), second);

        Assert.False(cache.TryGet(Key("first"), out _));
        Assert.True(cache.TryGet(Key("second"), out var cached));
        Assert.Same(second, cached);
    }

    [Fact]
    public void Set_OversizedTextReleasesThePreviousSource()
    {
        var cache = new CommitFileDiffSourceCache();
        cache.Set(Key("previous"), Source("old", "new"));

        cache.Set(Key("large"), Source(new string('a', 2_000_001), string.Empty));

        Assert.False(cache.TryGet(Key("previous"), out _));
        Assert.False(cache.TryGet(Key("large"), out _));
    }

    [Fact]
    public void Clear_ReleasesTheRetainedSource()
    {
        var cache = new CommitFileDiffSourceCache();
        cache.Set(Key("key"), Source("old", "new"));

        cache.Clear();

        Assert.False(cache.TryGet(Key("key"), out _));
    }

    [Fact]
    public void CompressedBundle_SurvivesAnOversizedSourceForTheSameDiff()
    {
        var cache = new CommitFileDiffSourceCache();
        cache.SetCompressedSourceBundle(Key("large"), "compressed");

        cache.Set(Key("large"), Source(new string('a', 2_000_001), string.Empty));

        Assert.True(cache.TryGetCompressedSourceBundle(Key("large"), out var bundle));
        Assert.Equal("compressed", bundle);
        Assert.False(cache.TryGet(Key("large"), out _));
    }

    [Fact]
    public void DifferentSource_ReleasesThePreviousCompressedBundle()
    {
        var cache = new CommitFileDiffSourceCache();
        cache.SetCompressedSourceBundle(Key("first"), "compressed");

        cache.Set(Key("second"), Source("before", "after"));

        Assert.False(cache.TryGetCompressedSourceBundle(Key("first"), out _));
    }

    [Fact]
    public void CompressedBundle_RejectsAnOversizedPayloadAndClearsExplicitly()
    {
        var cache = new CommitFileDiffSourceCache();
        cache.SetCompressedSourceBundle(Key("large"), new string('a', 2_000_001));
        Assert.False(cache.TryGetCompressedSourceBundle(Key("large"), out _));

        cache.SetCompressedSourceBundle(Key("small"), "compressed");
        cache.Clear();
        Assert.False(cache.TryGetCompressedSourceBundle(Key("small"), out _));
    }

    private static CommitFileDiffService.CommitFileDiffSource Source(string oldText, string newText) => new()
    {
        OldText = oldText,
        NewText = newText,
    };
}
