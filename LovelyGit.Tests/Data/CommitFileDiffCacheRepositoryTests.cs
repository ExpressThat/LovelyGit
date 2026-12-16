using ExpressThat.LovelyGit.Services.Data.Models.Git.CommitGraph;
using ExpressThat.LovelyGit.Services.Data.Repositorys;
using ExpressThat.LovelyGit.Services.Git.CommitGraph.Models;

namespace LovelyGit.Tests.Data;

public sealed class CommitFileDiffCacheRepositoryTests
{
    [Fact]
    public void RestoredRowsKeepSyntaxAndChangeSpansInTheirOriginalColumns()
    {
        var saved = new CommitFileDiffLineCacheEntry
        {
            Line = new CommitFileDiffLineCache
            {
                OldSyntaxSpans = [new() { Scope = "comment", Length = 4 }],
                NewSyntaxSpans = [new() { Scope = "keyword", Length = 3 }],
                SyntaxSpans = [new() { Scope = "string", Length = 2 }],
                OldChangeSpans = [new() { ChangeType = "Deleted", Length = 1 }],
                NewChangeSpans = [new() { ChangeType = "Inserted", Length = 2 }],
                ChangeSpans = [new() { ChangeType = "Modified", Length = 3 }],
            },
        };
        var response = CommitFileDiffCacheRepository.ToResponse(new CommitFileDiffCacheEntry(), [saved]);
        var line = Assert.Single(response.Lines);
        Assert.Equal("comment", Assert.Single(line.OldSyntaxSpans).Scope);
        Assert.Equal("keyword", Assert.Single(line.NewSyntaxSpans).Scope);
        Assert.Equal("string", Assert.Single(line.SyntaxSpans).Scope);
        Assert.Equal("Deleted", Assert.Single(line.OldChangeSpans).ChangeType);
        Assert.Equal("Inserted", Assert.Single(line.NewChangeSpans).ChangeType);
        Assert.Equal("Modified", Assert.Single(line.ChangeSpans).ChangeType);
    }

    [Fact]
    public void ToResponse_PreservesCompactColoredPayload()
    {
        var cached = CommitFileDiffCacheRepository.CreateCacheEntry(
            "id",
            Guid.NewGuid(),
            "commit",
            "large.cc",
            new CommitFileDiffResponse
            {
                Status = "Modified",
                ViewMode = CommitDiffViewMode.SideBySide,
                HasDifferences = true,
                CompactLineSchema = "tuple-v2:gzip-base64:utf-8",
                CompactLinesGzipBase64 = "colored-payload",
                CompactLineCount = 1_248,
            },
            ignoreWhitespace: false);
        var response = CommitFileDiffCacheRepository.ToResponse(
            cached,
            []);

        Assert.Equal("tuple-v2:gzip-base64:utf-8", response.CompactLineSchema);
        Assert.Equal("colored-payload", response.CompactLinesGzipBase64);
        Assert.Equal(1_248, response.CompactLineCount);
        Assert.Empty(response.Lines);
    }

    [Fact]
    public void ToResponse_PreservesVirtualAndTruncationMetadata()
    {
        var response = CommitFileDiffCacheRepository.ToResponse(
            new CommitFileDiffCacheEntry
            {
                IsTruncated = true,
                TruncationMessage = "too large",
                VirtualTextGzipBase64 = "virtual-payload",
                VirtualTextEncoding = "gzip-base64:utf-8",
                VirtualChangeType = "Added",
                VirtualLineCount = 5_000,
            },
            []);

        Assert.True(response.IsTruncated);
        Assert.Equal("too large", response.TruncationMessage);
        Assert.Equal("virtual-payload", response.VirtualTextGzipBase64);
        Assert.Equal("gzip-base64:utf-8", response.VirtualTextEncoding);
        Assert.Equal("Added", response.VirtualChangeType);
        Assert.Equal(5_000, response.VirtualLineCount);
    }

    [Fact]
    public void ToResponse_PreservesFinalNewlineMetadata()
    {
        var cached = CommitFileDiffCacheRepository.CreateCacheEntry(
            "id",
            Guid.NewGuid(),
            "commit",
            "sample.txt",
            new CommitFileDiffResponse
            {
                ViewMode = CommitDiffViewMode.Combined,
                OldMissingFinalNewline = true,
                NewMissingFinalNewline = false,
            },
            ignoreWhitespace: false);

        var response = CommitFileDiffCacheRepository.ToResponse(cached, []);

        Assert.True(response.OldMissingFinalNewline);
        Assert.False(response.NewMissingFinalNewline);
    }
}
