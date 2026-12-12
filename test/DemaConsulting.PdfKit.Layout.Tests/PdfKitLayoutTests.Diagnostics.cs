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
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);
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
        Assert.ThrowsAny<OperationCanceledException>(() => PdfLayoutAnalyzer.Analyze(document, null, cancelled.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => PdfLayoutAnalyzer.AnalyzePage(document, 1, null, cancelled.Token));

        // Act / Assert: the token cancelled while the analysis reads its page list stops it too
        Assert.ThrowsAny<OperationCanceledException>(() => PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { PageIndexes = cancelOnRead }, source.Token));

        // Assert: the cancellation left no state behind; a token that is not cancelled analyzes all three pages
        var layout = PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken);
        Assert.Equal(["Page 1 text", "Page 2 text", "Page 3 text"], layout.Pages.Select(page => page.GetText()));
        Assert.Empty(layout.Issues);
    }

    /// <summary>
    ///     Proves that the cancellation overloads did not break any call that compiled against 0.1.0-beta.1: each
    ///     analyzer method still binds a <c>default</c> or <c>null</c> argument to its trailing optional parameter,
    ///     which would fail to compile if a token overload made the call ambiguous.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Cancellation_Beta1Calls_StillBind()
    {
        // Arrange: a one-page document and the letters of its page
        using var document = LayoutTestDocuments.BuildPages(1, (content, _) => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Hello world"));
        var page = document.Pages[0];
        var letters = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken).Letters;

        // Act: bind every beta.1 signature with default and null for the trailing optional parameters. The analyzer
        // that asks for a cancellation token is switched off because passing none is exactly what is being proven.
#pragma warning disable xUnit1051 // Calls without a token are the point: they are the 0.1.0-beta.1 call shapes
        var calls = new Func<PdfLayoutPage>[]
        {
            () => PdfLayoutAnalyzer.Analyze(document).Pages[0],
            () => PdfLayoutAnalyzer.Analyze(document, null).Pages[0],
            () => PdfLayoutAnalyzer.Analyze(document, default).Pages[0],
            () => PdfLayoutAnalyzer.AnalyzePage(document, 0),
            () => PdfLayoutAnalyzer.AnalyzePage(document, 0, null),
            () => PdfLayoutAnalyzer.AnalyzePage(document, 0, default),
            () => PdfLayoutAnalyzer.AnalyzeLetters(page, letters),
            () => PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null),
            () => PdfLayoutAnalyzer.AnalyzeLetters(page, letters, default),
            () => PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, null),
            () => PdfLayoutAnalyzer.AnalyzeLetters(page, letters, default, default),
        };
#pragma warning restore xUnit1051

        // Assert: every call gives the page's text
        foreach (var call in calls)
        {
            Assert.Equal("Hello world", call().GetText());
        }
    }

    /// <summary>
    ///     Proves that when the text limit stops the text pass early, a defect the image pass finds later in the
    ///     content is still an issue of the page, once, next to the limit that truncated the page, and that the layout
    ///     combines the issues of the two passes without repeating a defect both found.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Diagnostics_TextLimitStopsEarly_LaterContentIssueKept()
    {
        // Arrange: a page whose text passes the limit, followed by an unknown operator the text pass never reaches
        using var document = RawPdfFile.OpenText("BT /F1 10 Tf 72 700 Td (Hello world) Tj ET foo");
        var options = new PdfLayoutOptions { Text = new PdfTextExtractionOptions { MaxTextLength = 3 } };

        // Act: analyze the page
        var page = PdfLayoutAnalyzer.AnalyzePage(document, 0, options, TestContext.Current.CancellationToken);

        // Assert: the page is truncated by the text limit, and the unknown operator is reported once
        Assert.True(page.IsTruncated);
        Assert.Single(page.Issues, issue => issue.Kind == PdfExtractionIssueKind.LimitReached && issue.LimitName == "MaxTextLength");
        Assert.Single(page.Issues, issue => issue.Kind == PdfExtractionIssueKind.ContentOperation);

        // Act: combine issues the way the layout does, with a repeated defect and one only the image pass found
        var syntax = new PdfExtractionIssue(PdfExtractionIssueKind.ContentSyntax, PdfExtractionIssueSeverity.Warning, "defect");
        var later = syntax with { Message = "defect after the text pass stopped" };
        var combined = LayoutIssues.CombineImageIssues([syntax], [syntax, later]);

        // Assert: the repeated defect is kept once, and the later one is added
        Assert.Equal([syntax, later], combined);
    }

    /// <summary>
    ///     Proves that the issues of a document follow the page index, however the pages were requested, while the
    ///     pages stay in the requested order.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Diagnostics_RequestedPageOrder_IssuesInPageIndexOrder()
    {
        // Arrange: three pages with more letters than the limit, requested as 2, 0, 1
        using var document = LayoutTestDocuments.BuildPages(3, (content, index) => content
            .TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, $"Page {index + 1} text"));
        var options = new PdfLayoutOptions { PageIndexes = [2, 0, 1], MaxLettersPerPage = 5 };

        // Act: analyze the document
        var layout = PdfLayoutAnalyzer.Analyze(document, options, TestContext.Current.CancellationToken);

        // Assert: the pages are in the requested order, the issues in page index order
        Assert.Equal([2, 0, 1], layout.Pages.Select(page => page.PageIndex));
        Assert.Equal([0, 1, 2], layout.Issues.Where(issue => issue.LimitName == "MaxLetters").Select(issue => issue.PageIndex!.Value));
    }
}
