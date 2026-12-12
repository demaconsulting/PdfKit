using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     System tests for the diagnostics and the cancellation of the layout analysis: the issues and the unmapped glyph
///     count of pages and documents, and the cancellation of the analyzer's methods.
/// </summary>
public partial class PdfKitLayoutTests
{
    /// <summary>
    ///     Proves that a page with defects the analysis tolerates reports them: malformed content, a font without
    ///     Unicode mapping, and a limit that truncated it, each as an issue of the layout page and of the document, with
    ///     the unmapped glyphs counted, while the readable text is still laid out.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Diagnostics_Page_IssuesAndUnmappedReported()
    {
        // Arrange: a page with text, an unknown operator, and three glyphs of a CID font without ToUnicode
        using var document = RawPdfFile.OpenText(
            "BT /F1 10 Tf 72 700 Td (Readable text) Tj /F2 10 Tf <000700080009> Tj ET foo",
            withCidFont: true);

        // Act: analyze the document, and again with a letter limit that cuts the page
        var layout = PdfLayoutAnalyzer.Analyze(document, cancellationToken: TestContext.Current.CancellationToken);
        var limited = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { MaxLettersPerPage = 4 }, TestContext.Current.CancellationToken);

        // Assert: the readable text is laid out, three glyphs are unmapped, and nothing is truncated
        var page = Assert.Single(layout.Pages);
        Assert.StartsWith("Readable text", page.GetText(), StringComparison.Ordinal);
        Assert.Equal((3, 3, false), (page.UnmappedGlyphCount, layout.UnmappedGlyphCount, layout.IsTruncated));

        // Assert: the defect and the unmapped font are issues of the page, and the document lists the same issues
        Assert.Contains(page.Issues, issue => issue.Kind == PdfExtractionIssueKind.ContentOperation && issue.Severity == PdfExtractionIssueSeverity.Warning);
        var unmapped = Assert.Single(page.Issues, issue => issue.Kind == PdfExtractionIssueKind.UnmappedGlyphs);
        Assert.Equal((3, "CidFont", 0), (unmapped.Count, unmapped.FontName, unmapped.PageIndex));
        Assert.Equal(page.Issues, layout.Issues);

        // Assert: the truncated analysis explains itself by a limit issue
        Assert.True(limited.IsTruncated);
        Assert.Contains(limited.Issues, issue => issue.Kind == PdfExtractionIssueKind.LimitReached && issue.LimitName == "MaxLetters" && issue.LimitValue == 4);
    }

    /// <summary>
    ///     Proves that a cancelled token is honored by the analysis: a token that is already cancelled stops every
    ///     analyzer method with an <see cref="OperationCanceledException"/> and no result, a token cancelled while the
    ///     analysis reads its input stops it as well, and the document is analyzed normally afterwards.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Cancellation_Analyze_Honored()
    {
        // Arrange: a three-page document, a cancelled token, and a page list that cancels a source when it is read
        using var document = LayoutTestDocuments.BuildPages(3, (content, index) => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, $"Page {index + 1} text"));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        using var source = new CancellationTokenSource();
        var cancelOnRead = new CancelOnReadList<int>([0, 1, 2], source, 2);

        // Act / Assert: the cancelled token stops the analysis of the document and of a page
        Assert.ThrowsAny<OperationCanceledException>(() => PdfLayoutAnalyzer.Analyze(document, cancelled.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => PdfLayoutAnalyzer.AnalyzePage(document, 1, cancelled.Token));

        // Act / Assert: the token cancelled while the analysis reads its page list stops it too
        Assert.ThrowsAny<OperationCanceledException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { PageIndexes = cancelOnRead }, source.Token));

        // Assert: the cancellation left no state behind; a token that is not cancelled analyzes all three pages
        var layout = PdfLayoutAnalyzer.Analyze(document, TestContext.Current.CancellationToken);
        Assert.Equal(["Page 1 text", "Page 2 text", "Page 3 text"], layout.Pages.Select(page => page.GetText()));
        Assert.Empty(layout.Issues);
    }
}
