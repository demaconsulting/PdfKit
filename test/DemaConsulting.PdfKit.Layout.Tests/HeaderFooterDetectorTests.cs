using DemaConsulting.PdfKit.Layout.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the HeaderFooterDetector unit: <see cref="HeaderFooterDetector"/>,
///     <see cref="PdfLayoutDecoration"/>, <see cref="PdfLayoutDecorationKind"/>, <see cref="PdfHeaderFooterOptions"/>,
///     <see cref="HeaderFooterPage"/>, and <see cref="HeaderFooterResult"/>.
/// </summary>
/// <remarks>
///     Decorations are tested on blocks segmented by the BlockSegmenter unit from multi-page synthetic documents built
///     with the PdfKitCore content builder, and on artifact glyphs grouped by the WordGrouper and LineGrouper units,
///     all documented dependencies; similarity, page-number patterns, and limits are also tested directly.
/// </remarks>
public class HeaderFooterDetectorTests
{
    /// <summary>
    ///     Proves that a running header, a running footer, and page numbers on every page are found and kept out of
    ///     the body.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_Detect_RepeatingHeaderFooterAndPageNumbers_Detected()
    {
        // Arrange: five pages with a header, a footer, a page number, and different body paragraphs
        using var document = LayoutTestDocuments.BuildPages(5, (content, index) => content
            .TextLines(PdfStandardFont.Helvetica, 9, 72, 760, 11, "Annual Report on Layout Analysis")
            .Paragraph(PdfStandardFont.Helvetica, 10, 72, 700, 468, 12, LayoutTestDocuments.Filler(100 + index, 60))
            .Paragraph(PdfStandardFont.Helvetica, 10, 72, 560, 468, 12, LayoutTestDocuments.Filler(200 + index, 40))
            .TextLines(PdfStandardFont.Helvetica, 9, 72, 40, 11, "Confidential draft")
            .TextLines(PdfStandardFont.Helvetica, 9, 500, 40, 11, $"Page {index + 1}"));

        // Act: detect the decorations
        var results = HeaderFooterDetector.Detect(Pages(document), PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken);

        // Assert: every page has the three decorations and keeps its two paragraphs
        Assert.Equal(5, results.Count);
        for (var index = 0; index < 5; index++)
        {
            var decorations = results[index].Decorations;
            Assert.Equal(
                [PdfLayoutDecorationKind.Header, PdfLayoutDecorationKind.Footer, PdfLayoutDecorationKind.PageNumber],
                decorations.Select(decoration => decoration.Kind));
            Assert.Equal("Annual Report on Layout Analysis", decorations[0].Text);
            Assert.Equal($"Page {index + 1}", decorations[2].Text);
            Assert.All(decorations, decoration => Assert.True(!decoration.IsArtifact && decoration.Score > 0.5 && decoration.Score <= 1.0));
            Assert.Equal(2, results[index].Body.Count);
        }

        Assert.Equal("Header: Annual Report on Layout Analysis", results[0].Decorations[0].ToString());
    }

    /// <summary>
    ///     Proves that headers alternating between odd and even pages are found by comparing pages of the same
    ///     parity, and not found without it.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_Detect_AlternatingOddEvenHeaders_DetectedWithParity()
    {
        // Arrange: six pages, the book title on the left of even pages and the chapter on the right of odd pages
        using var document = LayoutTestDocuments.BuildPages(6, (content, index) => content
            .TextLines(PdfStandardFont.Helvetica, 9, index % 2 == 0 ? 72 : 420, 760, 11, index % 2 == 0 ? "Book Title Here" : "Chapter One Name")
            .Paragraph(PdfStandardFont.Helvetica, 10, 72, 700, 468, 12, LayoutTestDocuments.Filler(300 + index, 60)));
        var pages = Pages(document);

        // Act: detect with and without parity
        var withParity = HeaderFooterDetector.Detect(pages, PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken);
        var withoutParity = HeaderFooterDetector.Detect(pages, PdfHeaderFooterOptions.Default with { UseParity = false }, TestContext.Current.CancellationToken);

        // Assert: the alternating headers are found only with parity
        Assert.All(withParity, result => Assert.Equal(PdfLayoutDecorationKind.Header, Assert.Single(result.Decorations).Kind));
        Assert.All(withoutParity, result => Assert.Empty(result.Decorations));
    }

    /// <summary>
    ///     Proves that body paragraphs starting at the same place on every page, with different text, are not taken
    ///     for decorations.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_Detect_AlignedBodyParagraphs_NotDecorations()
    {
        // Arrange: four pages, each with two paragraphs at the same places and different text
        using var document = LayoutTestDocuments.BuildPages(4, (content, index) => content
            .Paragraph(PdfStandardFont.Helvetica, 10, 72, 700, 468, 12, LayoutTestDocuments.Filler(400 + index, 50))
            .Paragraph(PdfStandardFont.Helvetica, 10, 72, 560, 468, 12, LayoutTestDocuments.Filler(500 + index, 50)));

        // Act: detect the decorations
        var results = HeaderFooterDetector.Detect(Pages(document), PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken);

        // Assert: no decoration, every block kept
        Assert.All(results, result => Assert.Empty(result.Decorations));
        Assert.All(results, result => Assert.Equal(2, result.Body.Count));
    }

    /// <summary>
    ///     Proves that repeating text running up the left margin is reported as margin text.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_Detect_RotatedMarginStamp_MarginKind()
    {
        // Arrange: four pages with an identifier running up the left margin beside the body
        using var document = LayoutTestDocuments.BuildPages(4, (content, index) => content
            .Paragraph(PdfStandardFont.Helvetica, 10, 72, 700, 468, 12, LayoutTestDocuments.Filler(600 + index, 60))
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12)
            .SetTextMatrix(new PdfMatrix(0, 1, -1, 0, 40, 250))
            .ShowText($"arXiv:2401.0123{index}v1 [cs.CL] 3 Jan 2024")
            .EndText());

        // Act: detect the decorations
        var results = HeaderFooterDetector.Detect(Pages(document), PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken);

        // Assert: one margin decoration per page
        Assert.All(results, result => Assert.Equal(PdfLayoutDecorationKind.Margin, Assert.Single(result.Decorations).Kind));
    }

    /// <summary>
    ///     Proves that a two-page document whose pages hold the same single line keeps it as body: repetition on two
    ///     pages is ambiguous, and a page whose every block repeats keeps its blocks.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_Detect_TwoPagesSameSingleLine_StaysBody()
    {
        // Arrange: two pages with the same one line near the top
        using var document = LayoutTestDocuments.BuildPages(2, (content, _) => content
            .TextLines(PdfStandardFont.Helvetica, 10, 72, 760, 12, "Terms and conditions apply"));
        var pages = Pages(document);

        // Act: detect the decorations
        var results = HeaderFooterDetector.Detect(pages, PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken);

        // Assert: nothing is a decoration and the line is the body of both pages
        Assert.All(results, result => Assert.Empty(result.Decorations));
        Assert.All(results, result => Assert.Equal("Terms and conditions apply", Assert.Single(result.Body).Text));
    }

    /// <summary>
    ///     Proves that on two pages a page number in the footer band is still found, while a repeated running head is
    ///     not, because two pages are too few to tell the head from repeating body content.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_Detect_TwoPagesPageNumbers_OnlyPageNumbersFound()
    {
        // Arrange: two pages with a repeated head, a body paragraph, and "Page n" at the foot
        using var document = LayoutTestDocuments.BuildPages(2, (content, index) => content
            .TextLines(PdfStandardFont.Helvetica, 9, 72, 760, 11, "Annual Report on Layout Analysis")
            .Paragraph(PdfStandardFont.Helvetica, 10, 72, 600, 468, 12, LayoutTestDocuments.Filler(900 + index, 60))
            .TextLines(PdfStandardFont.Helvetica, 9, 500, 40, 11, $"Page {index + 1}"));

        // Act: detect the decorations
        var results = HeaderFooterDetector.Detect(Pages(document), PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken);

        // Assert: one page number per page; the head stays in the body with the paragraph
        Assert.All(results, result => Assert.Equal(PdfLayoutDecorationKind.PageNumber, Assert.Single(result.Decorations).Kind));
        Assert.All(results, result => Assert.Equal(2, result.Body.Count));
    }

    /// <summary>
    ///     Proves that a line repeated at the same place in the middle of every page, between body paragraphs, is not
    ///     in a margin band and stays body.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_Detect_RepeatedMidPageLine_StaysBody()
    {
        // Arrange: four pages with the same line in the middle, between two different paragraphs
        using var document = LayoutTestDocuments.BuildPages(4, (content, index) => content
            .Paragraph(PdfStandardFont.Helvetica, 10, 72, 700, 468, 12, LayoutTestDocuments.Filler(1000 + index, 40))
            .TextLines(PdfStandardFont.Helvetica, 10, 72, 400, 12, "Note: see the appendix for details")
            .Paragraph(PdfStandardFont.Helvetica, 10, 72, 200, 468, 12, LayoutTestDocuments.Filler(1100 + index, 40)));

        // Act: detect the decorations
        var results = HeaderFooterDetector.Detect(Pages(document), PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken);

        // Assert: no decoration, all three blocks kept
        Assert.All(results, result => Assert.Empty(result.Decorations));
        Assert.All(results, result => Assert.Equal(3, result.Body.Count));
    }

    /// <summary>
    ///     Proves that a repeated line in the top band is body when other body content starts above it: it is not
    ///     outside the body's extent.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_Detect_RepeatedLineBelowBodyStart_StaysBody()
    {
        // Arrange: four pages whose first line differs and whose second line, still in the top band, repeats
        using var document = LayoutTestDocuments.BuildPages(4, (content, index) => content
            .TextLines(PdfStandardFont.Helvetica, 10, 72, 770, 12, LayoutTestDocuments.Filler(1200 + index, 3))
            .TextLines(PdfStandardFont.Helvetica, 10, 72, 700, 12, "Repeated lead-in sentence")
            .Paragraph(PdfStandardFont.Helvetica, 10, 72, 500, 468, 12, LayoutTestDocuments.Filler(1300 + index, 40)));

        // Act: detect the decorations
        var results = HeaderFooterDetector.Detect(Pages(document), PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken);

        // Assert: nothing is a decoration
        Assert.All(results, result => Assert.Empty(result.Decorations));
    }

    /// <summary>
    ///     Proves that a page whose only content is a repeated line keeps it as body, while the other pages still
    ///     have their running head.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_Detect_PageOnlyRepeatedLine_KeepsItAsBody()
    {
        // Arrange: four pages with a running head and a body paragraph, except page three, which has the head only
        using var document = LayoutTestDocuments.BuildPages(4, (content, index) =>
        {
            content.TextLines(PdfStandardFont.Helvetica, 9, 72, 760, 11, "Annual Report on Layout Analysis");
            if (index != 2)
            {
                content.Paragraph(PdfStandardFont.Helvetica, 10, 72, 600, 468, 12, LayoutTestDocuments.Filler(1400 + index, 60));
            }
        });

        // Act: detect the decorations
        var results = HeaderFooterDetector.Detect(Pages(document), PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken);

        // Assert: page three keeps its only line as body; the others have the head as a header
        Assert.Empty(results[2].Decorations);
        Assert.Equal("Annual Report on Layout Analysis", Assert.Single(results[2].Body).Text);
        foreach (var index in new[] { 0, 1, 3 })
        {
            Assert.Equal(PdfLayoutDecorationKind.Header, Assert.Single(results[index].Decorations).Kind);
            Assert.Single(results[index].Body);
        }
    }

    /// <summary>
    ///     Proves that a single page has no repeating decorations.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_Detect_SinglePage_NoDecorations()
    {
        // Arrange: one page with a header and a body
        using var document = LayoutTestDocuments.BuildPages(1, (content, _) => content
            .TextLines(PdfStandardFont.Helvetica, 9, 72, 760, 11, "Annual Report")
            .Paragraph(PdfStandardFont.Helvetica, 10, 72, 700, 468, 12, LayoutTestDocuments.Filler(700, 40)));
        var pages = Pages(document);

        // Act: detect the decorations
        var result = Assert.Single(HeaderFooterDetector.Detect(pages, PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken));

        // Assert: nothing repeats; every block stays in the body
        Assert.Empty(result.Decorations);
        Assert.Equal(pages[0].Blocks, result.Body);
    }

    /// <summary>
    ///     Proves that the same pages with their blocks in another order give the same decorations.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_Detect_ShuffledBlocks_SameResult()
    {
        // Arrange: three pages with headers and footers, and the same pages with their blocks reversed
        using var document = LayoutTestDocuments.BuildPages(3, (content, index) => content
            .TextLines(PdfStandardFont.Helvetica, 9, 72, 760, 11, "Running head")
            .Paragraph(PdfStandardFont.Helvetica, 10, 72, 700, 468, 12, LayoutTestDocuments.Filler(800 + index, 40))
            .TextLines(PdfStandardFont.Helvetica, 9, 300, 40, 11, $"{index + 7}"));
        var pages = Pages(document);
        var reversed = pages.Select(page => page with { Blocks = [.. page.Blocks.Reverse()] }).ToList();

        // Act: detect on both
        var first = HeaderFooterDetector.Detect(pages, PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken);
        var second = HeaderFooterDetector.Detect(reversed, PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken);

        // Assert: the same decorations with the same scores
        for (var index = 0; index < pages.Count; index++)
        {
            Assert.Equal(
                first[index].Decorations.Select(decoration => (decoration.Kind, decoration.Text, decoration.Score)),
                second[index].Decorations.Select(decoration => (decoration.Kind, decoration.Text, decoration.Score)));
            Assert.Equal(2, first[index].Decorations.Count);
        }
    }

    /// <summary>
    ///     Proves that many blocks with very long texts are compared with bounded work and give a result per page.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_Detect_ManyLongBlocks_Bounded()
    {
        // Arrange: three pages of 100 one-line blocks of 300 characters each, the same on every page
        var pages = new List<HeaderFooterPage>();
        for (var page = 0; page < 3; page++)
        {
            var glyphs = new List<LayoutGlyph>();
            for (var row = 0; row < 100; row++)
            {
                glyphs.AddRange(TestGlyphs.Run(new string((char)('a' + (row % 26)), 300), 0, 40.0 * row, row * 300));
            }

            pages.Add(new HeaderFooterPage(4000, LayoutTestDocuments.BlocksOf(glyphs)));
        }

        // Act: detect the decorations
        var results = HeaderFooterDetector.Detect(pages, PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken);

        // Assert: a result per page; only edge candidates can be decorations
        Assert.Equal(3, results.Count);
        Assert.All(results, result => Assert.InRange(result.Decorations.Count, 1, 4 * PdfHeaderFooterOptions.Default.CandidatesPerEdge));
        Assert.All(results, result => Assert.Equal(100, result.Decorations.Count + result.Body.Count));
    }

    /// <summary>
    ///     Proves that artifact marked content becomes decorations: header and footer by subtype, a page number by
    ///     its text, anything else as an artifact.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_Artifacts_SubtypesAndPageNumbers_Classified()
    {
        // Arrange: four artifacts and one body line
        using var document = LayoutTestDocuments.Build(content => content
            .BeginMarkedContent(new PdfName("Artifact"), new PdfDictionary { ["Type"] = new PdfName("Pagination"), ["Subtype"] = new PdfName("Header") })
            .TextLines(PdfStandardFont.Helvetica, 9, 72, 760, 11, "Running header")
            .EndMarkedContent()
            .TextLines(PdfStandardFont.Helvetica, 10, 72, 700, 12, "Body text")
            .BeginMarkedContent(new PdfName("Artifact"), new PdfDictionary { ["Type"] = new PdfName("Pagination"), ["Subtype"] = new PdfName("Footer") })
            .TextLines(PdfStandardFont.Helvetica, 9, 72, 40, 11, "Running footer")
            .EndMarkedContent()
            .BeginMarkedContent(new PdfName("Artifact"), new PdfDictionary { ["Type"] = new PdfName("Pagination") })
            .TextLines(PdfStandardFont.Helvetica, 9, 300, 40, 11, "12")
            .EndMarkedContent()
            .BeginMarkedContent(new PdfName("Artifact"))
            .TextLines(PdfStandardFont.Helvetica, 40, 100, 400, 44, "DRAFT")
            .EndMarkedContent());
        var glyphs = LayoutTestDocuments.Glyphs(document);

        // Act: turn the artifacts into decorations
        var decorations = HeaderFooterDetector.Artifacts(glyphs, PdfWordOptions.Default, PdfLineOptions.Default, TestContext.Current.CancellationToken);

        // Assert: four decorations in content order, the body line not among them
        Assert.Equal(
            [PdfLayoutDecorationKind.Header, PdfLayoutDecorationKind.Footer, PdfLayoutDecorationKind.PageNumber, PdfLayoutDecorationKind.Artifact],
            decorations.Select(decoration => decoration.Kind));
        Assert.Equal(["Running header", "Running footer", "12", "DRAFT"], decorations.Select(decoration => decoration.Text));
        Assert.All(decorations, decoration => Assert.True(decoration.IsArtifact && Math.Abs(decoration.Score - 1.0) < 1e-12));
        Assert.Equal(glyphs.Count(glyph => glyph.IsArtifact), decorations.Sum(decoration => decoration.Block.Letters.Count));
    }

    /// <summary>
    ///     Proves which texts count as page numbers.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_IsPageNumber_Patterns()
    {
        // Arrange / Act / Assert: page numbers in their usual forms are recognized, other texts are not
        Assert.All(
            ["3", "iv", "XII", "Page 3", "page 3 of 10", "3 / 10", "- 3 -", "(12)", "[7]", "\u2013 5 \u2013", " 42 "],
            text => Assert.True(HeaderFooterDetector.IsPageNumber(text), text));
        Assert.All(
            ["", "Chapter 3", "Introduction", "3.2 Methods", "abc", "Page", new string('1', 65)],
            text => Assert.False(HeaderFooterDetector.IsPageNumber(text), text));
    }

    /// <summary>
    ///     Proves the text normalization, the edit distance, and the block similarity: digits count as equal,
    ///     geometry gates the text comparison, and the compare length bounds the text.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_Similarity_DigitsNormalizedAndGeometryGated()
    {
        // Arrange: "Page 3", "Page 4", and "Page 3" elsewhere, on one page
        var blocks = LayoutTestDocuments.BlocksOf([
            .. TestGlyphs.Run("Page 3", 0, 10, 0),
            .. TestGlyphs.Run("Page 4", 0, 110, 10),
            .. TestGlyphs.Run("Page 3", 300, 300, 20)]);

        // Act / Assert: normalization and edit distance
        Assert.Equal("Page @@ of @@", HeaderFooterDetector.Normalize("  Page  12\n of 30 ", 64));
        Assert.Equal("Page", HeaderFooterDetector.Normalize("Page 12", 4));
        Assert.Equal(3, HeaderFooterDetector.Levenshtein("kitten", "sitting"));
        Assert.Equal(0, HeaderFooterDetector.Levenshtein(string.Empty, string.Empty));

        // Act / Assert: equal after normalization at the same place, zero apart
        var page4Here = Assert.Single(LayoutTestDocuments.BlocksOf(TestGlyphs.Run("Page 4", 0, 10, 0)));
        Assert.Equal(1.0, HeaderFooterDetector.Similarity(blocks[0], page4Here, 64), 9);
        Assert.Equal(0.0, HeaderFooterDetector.Similarity(blocks[0], blocks[1], 64));
        Assert.Equal(0.0, HeaderFooterDetector.Similarity(blocks[0], blocks[2], 64));
    }

    /// <summary>
    ///     Proves that invalid options and arguments are rejected, naming the option.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_Detect_InvalidOptions_Throws()
    {
        // Arrange: no pages
        IReadOnlyList<HeaderFooterPage> none = [];

        // Act / Assert: each invalid value names its option; null arguments throw; no pages give no results
        Assert.Equal("CandidatesPerEdge", Assert.Throws<ArgumentOutOfRangeException>(() => HeaderFooterDetector.Detect(none, new PdfHeaderFooterOptions { CandidatesPerEdge = 0 }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("Threshold", Assert.Throws<ArgumentOutOfRangeException>(() => HeaderFooterDetector.Detect(none, new PdfHeaderFooterOptions { Threshold = 1.0 }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("MaxCompareLength", Assert.Throws<ArgumentOutOfRangeException>(() => HeaderFooterDetector.Detect(none, new PdfHeaderFooterOptions { MaxCompareLength = 0 }, TestContext.Current.CancellationToken)).ParamName);
        Assert.Throws<ArgumentNullException>(() => HeaderFooterDetector.Detect(null!, PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => HeaderFooterDetector.Detect(none, null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => HeaderFooterDetector.Detect([null!], PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => HeaderFooterDetector.Artifacts(null!, PdfWordOptions.Default, PdfLineOptions.Default, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => HeaderFooterDetector.Artifacts([], null!, PdfLineOptions.Default, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => HeaderFooterDetector.Artifacts([], PdfWordOptions.Default, null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => HeaderFooterDetector.Artifacts([null!], PdfWordOptions.Default, PdfLineOptions.Default, TestContext.Current.CancellationToken));
        Assert.Empty(HeaderFooterDetector.Detect(none, PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Builds the header and footer input of every page of a document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The pages with their heights and body blocks.</returns>
    private static List<HeaderFooterPage> Pages(PdfDocument document) =>
        [.. Enumerable.Range(0, document.PageCount).Select(index =>
            new HeaderFooterPage(document.Pages[index].DisplayHeight, LayoutTestDocuments.PageBlocks(document, index)))];

    /// <summary>
    ///     Proves that a cancelled token stops the detection and the artifact grouping: a token that is already
    ///     cancelled throws before any work, a token cancelled while the input is read throws instead of completing,
    ///     work, a token that is not cancelled completes.
    /// </summary>
    [Fact]
    public void HeaderFooterDetector_Detect_CancelledToken_ThrowsOperationCanceled()
    {
        // Arrange: three pages with a repeating header, the glyphs of an artifact, and lists that cancel while read
        using var document = LayoutTestDocuments.BuildPages(3, (content, index) => content
            .TextLines(PdfStandardFont.Helvetica, 9, 72, 760, 11, "Annual Report")
            .TextLines(PdfStandardFont.Helvetica, 10, 72, 600, 12, $"Body of page {index}"));
        var pages = Pages(document);
        var glyphs = LayoutTestDocuments.Glyphs(content => content
            .BeginMarkedContent(new PdfName("Artifact"))
            .TextLines(PdfStandardFont.Helvetica, 9, 72, 40, 11, "Footer")
            .EndMarkedContent());
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        using var pagesSource = new CancellationTokenSource();
        var cancelPagesOnRead = new CancelOnReadList<HeaderFooterPage>(pages, pagesSource, 2);
        using var glyphsSource = new CancellationTokenSource();
        var cancelGlyphsOnRead = new CancelOnReadList<LayoutGlyph>(glyphs, glyphsSource, 2);

        // Act / Assert: the cancelled token throws for both methods
        Assert.ThrowsAny<OperationCanceledException>(() => HeaderFooterDetector.Detect(pages, PdfHeaderFooterOptions.Default, cancelled.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => HeaderFooterDetector.Artifacts(glyphs, PdfWordOptions.Default, PdfLineOptions.Default, cancelled.Token));

        // Act / Assert: the tokens cancelled while the pages and the glyphs are read throw instead of completing
        Assert.ThrowsAny<OperationCanceledException>(() => HeaderFooterDetector.Detect(cancelPagesOnRead, PdfHeaderFooterOptions.Default, pagesSource.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => HeaderFooterDetector.Artifacts(cancelGlyphsOnRead, PdfWordOptions.Default, PdfLineOptions.Default, glyphsSource.Token));

        // Assert: tokens that are not cancelled complete
        Assert.Equal(3, HeaderFooterDetector.Detect(pages, PdfHeaderFooterOptions.Default, TestContext.Current.CancellationToken).Count);
        Assert.Single(HeaderFooterDetector.Artifacts(glyphs, PdfWordOptions.Default, PdfLineOptions.Default, TestContext.Current.CancellationToken));
    }
}
