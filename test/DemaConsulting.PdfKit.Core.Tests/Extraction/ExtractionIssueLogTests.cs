namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests for the issue log that read-only snapshots (embedded files, page labels, XMP) share with the
///     extraction issue model.
/// </summary>
public class ExtractionIssueLogTests
{
    /// <summary>
    ///     Proves that a message is kept once, in the order found, and that a limit sets the truncated flag.
    /// </summary>
    [Fact]
    public void ExtractionIssueLog_Add_DuplicateMessages_KeptOnceInOrder()
    {
        // Arrange: a log of embedded file defects
        var log = new ExtractionIssueLog(ExtractionIssueMapper.CreateEmbeddedFileDefect, "embedded file");

        // Act: add two defects, one of them twice, and a limit
        log.AddDefect("first");
        log.AddDefect("second");
        log.AddDefect("first");
        var before = log.IsTruncated;
        log.AddLimit("limit message", "SomeLimit", 5);
        log.AddLimit("limit message", "SomeLimit", 5);

        // Assert: three issues in order, with the defect kind, and the flag set only by the limit
        var issues = log.Snapshot();
        Assert.Equal(["first", "second", "limit message"], issues.Select(issue => issue.Message).ToArray());
        Assert.Equal(PdfExtractionIssueKind.EmbeddedFileDefect, issues[0].Kind);
        Assert.Equal((PdfExtractionIssueKind.LimitReached, "SomeLimit", 5L), (issues[2].Kind, issues[2].LimitName, issues[2].LimitValue));
        Assert.False(before);
        Assert.True(log.IsTruncated);
    }

    /// <summary>
    ///     Proves that no more than 100 defects are kept, followed by one that says so, and that a limit reported after
    ///     that is still kept.
    /// </summary>
    [Fact]
    public void ExtractionIssueLog_Add_MoreThanMaxIssues_CappedWithLimitKept()
    {
        // Arrange: a log of metadata defects
        var log = new ExtractionIssueLog(ExtractionIssueMapper.CreateMetadataDefect, "metadata");

        // Act: add 150 distinct defects, then a limit
        for (var index = 0; index < 150; index++)
        {
            log.AddDefect($"defect {index}");
        }

        log.AddLimit("limit", "L", 1);
        var issues = log.Snapshot();

        // Assert: 100 defects, the "more than" defect, and the limit
        Assert.Equal(ExtractionIssueLog.MaxIssues + 2, issues.Count);
        Assert.Contains("More than 100 metadata issues", issues[ExtractionIssueLog.MaxIssues].Message, StringComparison.Ordinal);
        Assert.All(issues.Take(ExtractionIssueLog.MaxIssues + 1), issue => Assert.Equal(PdfExtractionIssueKind.MetadataDefect, issue.Kind));
        Assert.Equal(PdfExtractionIssueKind.LimitReached, issues[^1].Kind);
    }

    /// <summary>
    ///     Proves that the snapshot is a copy, so later additions do not change it, and that the factories of the new
    ///     issue kinds create warnings of their kind.
    /// </summary>
    [Fact]
    public void ExtractionIssueLog_Snapshot_IsCopy_AndFactoriesCreateKinds()
    {
        // Arrange: a log of image defects with one defect
        var log = new ExtractionIssueLog(ExtractionIssueMapper.CreateImageDefect, "image");
        log.AddDefect("one");
        var snapshot = log.Snapshot();

        // Act: add another
        log.AddDefect("two");

        // Assert: the snapshot still has one; the factories use their kinds
        Assert.Single(snapshot);
        Assert.Equal(2, log.Snapshot().Count);
        Assert.Equal(
            (PdfExtractionIssueKind.EmbeddedFileDefect, PdfExtractionIssueKind.MetadataDefect, PdfExtractionIssueKind.ImageDefect),
            (ExtractionIssueMapper.CreateEmbeddedFileDefect("a").Kind, ExtractionIssueMapper.CreateMetadataDefect("b").Kind, ExtractionIssueMapper.CreateImageDefect("c").Kind));
        Assert.Equal(PdfExtractionIssueSeverity.Warning, ExtractionIssueMapper.CreateImageDefect("c").Severity);
        Assert.Equal(20, (int)PdfExtractionIssueKind.EmbeddedFileDefect);
        Assert.Equal(21, (int)PdfExtractionIssueKind.MetadataDefect);
        Assert.Equal(22, (int)PdfExtractionIssueKind.ImageDefect);
    }
}
