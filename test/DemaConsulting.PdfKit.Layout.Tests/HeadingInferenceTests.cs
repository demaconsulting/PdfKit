using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the heading inference of the PdfLayoutAnalyzer unit: <see cref="HeadingInference"/>, the
///     <see cref="PdfLayoutItem.HeadingLevel"/> and <see cref="PdfLayoutItem.HeadingSource"/> of the blocks of pages
///     laid out by geometry, and <see cref="PdfLayoutOptions.InferHeadings"/>.
/// </summary>
/// <remarks>
///     The documents are synthetic, built with the PdfKitCore content builder, saved, reopened, and analyzed through
///     <see cref="PdfLayoutAnalyzer"/>, so the levels are decided on the blocks of the real pipeline.
/// </remarks>
public class HeadingInferenceTests
{
    /// <summary>
    ///     The font size of the body text of the test pages.
    /// </summary>
    private const double Body = 11.0;

    /// <summary>
    ///     The distance between baselines of the body text.
    /// </summary>
    private const double Leading = 14.0;

    /// <summary>
    ///     The width of the text column of the test pages.
    /// </summary>
    private const double Width = 468.0;

    /// <summary>
    ///     Proves that a title, a section heading, and a bold body-sized heading of an untagged page get the levels 1, 2,
    ///     and 3 from the font statistics, and that the paragraphs get none.
    /// </summary>
    [Fact]
    public void HeadingInference_Apply_TitleSectionAndBoldHeading_RankedBySize()
    {
        // Arrange: a 24 point title, a 16 point heading, a bold 11 point heading, and paragraphs of 11 point text
        using var document = LayoutTestDocuments.Build(Article);

        // Act: analyze the page
        var page = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);

        // Assert: the three headings have levels from their sizes, with the font statistics as their source
        Assert.Equal(PdfLayoutSource.Geometry, page.Source);
        Assert.Equal([1, 2, 3], Headings(page).Select(block => block.HeadingLevel));
        Assert.Equal(["Annual Report", "Background", "Scope of the Study"], Headings(page).Select(block => block.Text));
        Assert.All(Headings(page), block => Assert.Equal(PdfLayoutHeadingSource.FontStatistics, block.HeadingSource));
        Assert.All(page.Blocks.Where(block => block.HeadingLevel is null), block => Assert.Equal(PdfLayoutHeadingSource.None, block.HeadingSource));
        Assert.Equal(3, page.Blocks.Count(block => block.Font.FontSize is > 10.9 and < 11.1 && block.Lines.Count > 2));
    }

    /// <summary>
    ///     Proves that a large page number, a large footer, and a short large table cell are not headings, with the
    ///     default options (where the cell is found by its row) and with geometric region detection (where it is an item
    ///     of a table).
    /// </summary>
    [Fact]
    public void HeadingInference_Apply_PageNumberFooterAndTableCell_NotHeadings()
    {
        // Arrange: a ruled table whose first cell is set in 18 point, a large footer, and a large page number
        using var document = LayoutTestDocuments.Build(Furniture);

        // Act: analyze the page with and without geometric regions
        var plain = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);
        var regions = Assert.Single(PdfLayoutAnalyzer.Analyze(document, RegionTestPages.Geometric, TestContext.Current.CancellationToken).Pages);

        // Assert: the table cell and the page furniture are no headings, and the page has the table and the text
        Assert.Contains(plain.Blocks, block => block.Text == "Total");
        Assert.Contains(regions.Blocks, block => block.Text == "Total");
        Assert.NotEmpty(regions.Regions);
        Assert.All(plain.Blocks, block => Assert.Null(block.HeadingLevel));
        Assert.All(regions.Blocks, block => Assert.Null(block.HeadingLevel));
        Assert.Contains(plain.Blocks.Concat(plain.Decorations.Select(decoration => decoration.Block)), block => block.Text == "3");
    }

    /// <summary>
    ///     Proves that the levels come from the sizes of all analyzed pages, so the same style has the same level on
    ///     every page, and that a page analyzed alone ranks its own sizes.
    /// </summary>
    [Fact]
    public void HeadingInference_Apply_SeveralPages_SameLevelsOnEveryPage()
    {
        // Arrange: a title page with every heading style, and a second page with only the 16 point and bold headings
        using var document = LayoutTestDocuments.BuildPages(2, (content, index) =>
        {
            if (index == 0)
            {
                Article(content);
                return;
            }

            content
                .TextLines(PdfStandardFont.Helvetica, 16, 72, 700, 20, "Results")
                .Paragraph(PdfStandardFont.Helvetica, Body, 72, 668, Width, Leading, Filler(2))
                .TextLines(PdfStandardFont.HelveticaBold, Body, 72, 540, Leading, "Open Issues")
                .Paragraph(PdfStandardFont.Helvetica, Body, 72, 518, Width, Leading, Filler(3));
        });

        // Act: analyze both pages together, and the second page alone
        var layout = PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken);
        var alone = PdfLayoutAnalyzer.AnalyzePage(document, 1, null, TestContext.Current.CancellationToken);

        // Assert: the second page uses the levels of the whole analysis; alone, it ranks the sizes it has
        Assert.Equal([("Results", 2), ("Open Issues", 3)], Headings(layout.Pages[1]).Select(block => (block.Text, block.HeadingLevel!.Value)));
        Assert.Equal([("Results", 1), ("Open Issues", 2)], Headings(alone).Select(block => (block.Text, block.HeadingLevel!.Value)));
    }

    /// <summary>
    ///     Proves that the tagged structure always wins: a heading element keeps its level and source whatever its
    ///     size, and a large paragraph element gets no inferred level.
    /// </summary>
    [Fact]
    public void HeadingInference_Apply_TaggedPage_StructureLevelsKept()
    {
        // Arrange: a small H2 heading and a paragraph set in 24 point bold
        using var document = LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("H2", 0, content => content.TextLines(PdfStandardFont.Helvetica, Body, 72, 700, Leading, "Small heading"))
                .Tagged("P", 1, content => content.TextLines(PdfStandardFont.HelveticaBold, 24, 72, 600, 28, "Big paragraph"))
                .Tagged("P", 2, content => content.Paragraph(PdfStandardFont.Helvetica, Body, 72, 500, Width, Leading, Filler(4)))
                .Finish();
            var root = structure.Element(null, "Document", pages[0]);
            structure.Mcid(structure.Element(root, "H2"), 0);
            structure.Mcid(structure.Element(root, "P"), 1);
            structure.Mcid(structure.Element(root, "P"), 2);
        });

        // Act: analyze the document
        var page = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);

        // Assert: the structure's level and source, and nothing inferred
        Assert.Equal(PdfLayoutSource.Structure, page.Source);
        Assert.Equal([2, null, null], page.Items.Select(item => item.HeadingLevel));
        Assert.Equal([PdfLayoutHeadingSource.Structure, PdfLayoutHeadingSource.None, PdfLayoutHeadingSource.None], page.Items.Select(item => item.HeadingSource));
    }

    /// <summary>
    ///     Proves that the inference is on by default and that switching it off leaves every block without a level.
    /// </summary>
    [Fact]
    public void HeadingInference_Options_InferHeadings_DefaultOnAndOff()
    {
        // Arrange: the article page
        using var document = LayoutTestDocuments.Build(Article);

        // Act: analyze with the default and with the inference off
        var on = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);
        var off = Assert.Single(PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { InferHeadings = false }, TestContext.Current.CancellationToken).Pages);

        // Assert: on by default, and no level and no source when off
        Assert.True(PdfLayoutOptions.Default.InferHeadings);
        Assert.NotEmpty(Headings(on));
        Assert.All(off.Blocks, block => Assert.Equal((null, PdfLayoutHeadingSource.None), (block.HeadingLevel, block.HeadingSource)));
        Assert.Equal(on.Blocks.Select(block => block.Text), off.Blocks.Select(block => block.Text));
    }

    /// <summary>
    ///     Proves that text that only looks like a heading is not one: a large paragraph, a large line that ends a
    ///     sentence, a bullet, a bold start of a paragraph, a line of the body size, and a large line with another short
    ///     block beside it.
    /// </summary>
    [Fact]
    public void HeadingInference_Apply_LookalikeText_NotHeadings()
    {
        // Arrange: each lookalike on its own, with body text around them
        using var document = LayoutTestDocuments.Build(content => content
            .Paragraph(PdfStandardFont.Helvetica, 16, 72, 720, Width, 20, LayoutTestDocuments.Filler(5, 25))
            .TextLines(PdfStandardFont.Helvetica, 16, 72, 620, 20, "A large sentence ends here.")
            .TextLines(PdfStandardFont.Helvetica, 16, 72, 580, 20, "\u2022 A large list item")
            .TextLines(PdfStandardFont.Helvetica, 16, 72, 540, 20, "12")
            .TextLines(PdfStandardFont.Helvetica, 16, 72, 500, 20, "Left cell")
            .TextLines(PdfStandardFont.Helvetica, 16, 400, 500, 20, "Right cell")
            .TextLines(PdfStandardFont.Helvetica, Body, 72, 460, Leading, "Plain line of body text")
            .BeginText().SetFont(PdfStandardFont.HelveticaBold, Body).MoveText(72, 420).ShowText("Note: ")
            .SetFont(PdfStandardFont.Helvetica, Body).ShowText("the rest of this paragraph is regular text").EndText()
            .Paragraph(PdfStandardFont.Helvetica, Body, 72, 380, Width, Leading, Filler(6, 100)));

        // Act: analyze the page
        var page = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);

        // Assert: none of them is a heading
        Assert.Contains(page.Blocks, block => block.Text.Contains("Note:", StringComparison.Ordinal));
        Assert.Empty(Headings(page));
    }

    /// <summary>
    ///     Proves the thresholds: a size of 1.15 times the body is a heading and a smaller size is not, a heading wraps
    ///     over two lines but not three, a bold line is a heading only at body size or more, and a bold start of a
    ///     paragraph, a bold line with no text after it, and bold text in a bold document are not.
    /// </summary>
    [Fact]
    public void HeadingInference_Apply_Thresholds_BoundariesHonored()
    {
        // Arrange: lines of 12.5 and 12.7 point, a two-line and a three-line large heading, a bold line of 10 point, a
        // bold line with a regular tail, and paragraphs of 11 point text
        using var document = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.Helvetica, 12.5, 72, 720, 16, "Twelve and a half")
            .Paragraph(PdfStandardFont.Helvetica, Body, 72, 690, Width, Leading, Filler(7))
            .TextLines(PdfStandardFont.Helvetica, 12.7, 72, 590, 16, "Twelve point seven")
            .Paragraph(PdfStandardFont.Helvetica, Body, 72, 560, Width, Leading, Filler(8))
            .TextLines(PdfStandardFont.Helvetica, 18, 72, 460, 22, "A heading set over", "two lines")
            .Paragraph(PdfStandardFont.Helvetica, Body, 72, 410, Width, Leading, Filler(9))
            .TextLines(PdfStandardFont.Helvetica, 18, 72, 310, 22, "A heading set over", "three lines of", "large text")
            .Paragraph(PdfStandardFont.Helvetica, Body, 72, 230, Width, Leading, Filler(10))
            .TextLines(PdfStandardFont.HelveticaBold, 10, 72, 130, Leading, "Small bold line")
            .Paragraph(PdfStandardFont.Helvetica, Body, 72, 110, Width, Leading, Filler(11, 8)));

        // Act: analyze the page
        var page = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);

        // Assert: only the 12.7 point line and the two-line heading are headings
        Assert.Equal(["Twelve point seven", "A heading set over\ntwo lines"], Headings(page).Select(block => block.Text));
        Assert.Equal([2, 1], Headings(page).Select(block => block.HeadingLevel));
    }

    /// <summary>
    ///     Proves that a document whose body text is bold has no bold headings, and that a bold line at the end of a
    ///     page, with no text after it, is not a heading.
    /// </summary>
    [Fact]
    public void HeadingInference_Apply_BoldBodyOrNothingAfter_NoBoldHeading()
    {
        // Arrange: a page whose paragraphs are bold, and a page with a bold line below a regular paragraph
        using var bold = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.HelveticaBold, Body, 72, 700, Leading, "A bold line")
            .Paragraph(PdfStandardFont.HelveticaBold, Body, 72, 678, Width, Leading, Filler(12)));
        using var last = LayoutTestDocuments.Build(content => content
            .Paragraph(PdfStandardFont.Helvetica, Body, 72, 700, Width, Leading, Filler(13))
            .TextLines(PdfStandardFont.HelveticaBold, Body, 72, 600, Leading, "A bold line at the end"));

        // Act: analyze both pages
        var boldPage = Assert.Single(PdfLayoutAnalyzer.Analyze(bold, null, TestContext.Current.CancellationToken).Pages);
        var lastPage = Assert.Single(PdfLayoutAnalyzer.Analyze(last, null, TestContext.Current.CancellationToken).Pages);

        // Assert: no heading on either page
        Assert.Empty(Headings(boldPage));
        Assert.Empty(Headings(lastPage));
    }

    /// <summary>
    ///     Proves that letters analyzed with <see cref="PdfLayoutAnalyzer.AnalyzeLetters"/> get heading levels as the
    ///     page of a document does.
    /// </summary>
    [Fact]
    public void HeadingInference_AnalyzeLetters_CallerLetters_LevelsInferred()
    {
        // Arrange: the article page and its letters, extracted by the caller
        using var document = LayoutTestDocuments.Build(Article);
        var pdfPage = document.Pages[0];
        var letters = PdfTextExtractor.Extract(pdfPage, null, TestContext.Current.CancellationToken).Letters;

        // Act: analyze the letters with and without the inference
        var layout = PdfLayoutAnalyzer.AnalyzeLetters(pdfPage, letters, null, null, TestContext.Current.CancellationToken);
        var off = PdfLayoutAnalyzer.AnalyzeLetters(pdfPage, letters, null, new PdfLayoutOptions { InferHeadings = false }, TestContext.Current.CancellationToken);

        // Assert: the levels of the document's page, and none when off
        Assert.Equal([1, 2, 3], Headings(layout).Select(block => block.HeadingLevel));
        Assert.Empty(Headings(off));
    }

    /// <summary>
    ///     Proves that a cancelled token stops the inference like the rest of the analysis.
    /// </summary>
    [Fact]
    public void HeadingInference_Apply_CancelledToken_Throws()
    {
        // Arrange: an analyzed page and a token that is already cancelled
        using var document = LayoutTestDocuments.Build(Article);
        var page = Assert.Single(PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { InferHeadings = false }, TestContext.Current.CancellationToken).Pages);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        // Act and assert: the pass throws, and a null list is refused
        Assert.Throws<OperationCanceledException>(() => HeadingInference.Apply([page], cancellation.Token));
        Assert.Throws<ArgumentNullException>(() => HeadingInference.Apply(null!, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that hidden filler does not turn short visible lines of body size into headings: 40 lines of white 4
    ///     point text pulled the inferred body size down to 4 points, so 12 point lines looked three times larger than
    ///     the body; now the body size is that of the visible letters, and the lines stay paragraphs, as they do without
    ///     the filler, on the pages of a document and on caller letters.
    /// </summary>
    [Fact]
    public void HeadingInference_Apply_HiddenFillerAndShortVisibleLines_NotHeadings()
    {
        // Arrange: the visible lines with and without the hidden filler, and the letters of the page with the filler
        using var withFiller = HiddenFillerPage.Open();
        using var withoutFiller = HiddenFillerPage.Open(hidden: false);

        // Act: analyze both documents and the letters of the first one
        var filled = Assert.Single(PdfLayoutAnalyzer.Analyze(withFiller, null, TestContext.Current.CancellationToken).Pages);
        var plain = Assert.Single(PdfLayoutAnalyzer.Analyze(withoutFiller, null, TestContext.Current.CancellationToken).Pages);
        var letters = PdfTextExtractor.Extract(withFiller.Pages[0], null, TestContext.Current.CancellationToken).Letters;
        var fromLetters = PdfLayoutAnalyzer.AnalyzeLetters(withFiller.Pages[0], letters, null, null, TestContext.Current.CancellationToken);

        // Assert: the filler is there, hidden, and much larger in letters than the visible text
        Assert.Contains(filled.Blocks, block => block.IsEntirelyHidden && block.Font.FontSize is > 3.9 and < 4.1);
        Assert.True(filled.Blocks.Where(block => block.IsHidden).Sum(block => block.Font.LetterCount) > 10 * plain.Blocks.Sum(block => block.Font.LetterCount));

        // Assert: no block is a heading with or without the filler, and the visible lines are the same blocks
        Assert.Empty(Headings(filled));
        Assert.Empty(Headings(plain));
        Assert.Empty(Headings(fromLetters));
        Assert.Equal(HiddenFillerPage.VisibleLines, filled.Blocks.Where(block => !block.IsHidden).Select(block => block.Text));
        Assert.Equal(HiddenFillerPage.VisibleLines, plain.Blocks.Select(block => block.Text));
        Assert.All(filled.Blocks, block => Assert.Equal(PdfLayoutHeadingSource.None, block.HeadingSource));
    }

    /// <summary>
    ///     Proves that a visible title is still a heading when hidden filler is on the page, and that the filler itself
    ///     is never a heading: the body size is that of the visible paragraph.
    /// </summary>
    [Fact]
    public void HeadingInference_Apply_HiddenFillerAndVisibleTitle_TitleStaysHeading()
    {
        // Arrange: a visible 24 point title and a 12 point paragraph, and the hidden 4 point filler
        using var document = RawPdfFile.OpenText(
            HiddenFillerPage.Content(visible: false, hidden: true) +
            "0 g BT /F1 24 Tf 72 700 Td (Annual Report) Tj ET " +
            "BT /F1 12 Tf 14 TL 72 650 Td (The paragraph of visible body text runs over several lines and ends here.) Tj " +
            "T* (A second line of the same paragraph keeps the body size at twelve points.) Tj " +
            "T* (A third line makes the paragraph larger than the title in letters.) Tj ET");

        // Act: analyze the page
        var page = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);

        // Assert: only the title is a heading, with the first level and the font statistics as its source
        var heading = Assert.Single(Headings(page));
        Assert.Equal("Annual Report", heading.Text);
        Assert.Equal((1, PdfLayoutHeadingSource.FontStatistics), (heading.HeadingLevel, heading.HeadingSource));
        Assert.Equal(12, page.BodyFontSize);
    }

    /// <summary>
    ///     Proves that the heading inference keeps the old behavior on a page that has no visible letters: the body
    ///     size falls back to all the letters, so hidden text of one size gives no heading.
    /// </summary>
    [Fact]
    public void HeadingInference_Apply_OnlyHiddenText_NoHeadingsAndFallbackBodySize()
    {
        // Arrange: a page with the hidden filler only
        using var document = HiddenFillerPage.Open(visible: false);

        // Act: analyze the page
        var layout = PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken);
        var page = Assert.Single(layout.Pages);

        // Assert: nothing is visible, nothing is a heading, and the body size is that of the hidden letters
        Assert.All(page.Blocks, block => Assert.True(block.IsEntirelyHidden));
        Assert.Empty(Headings(page));
        Assert.Equal(HiddenFillerPage.HiddenSize, page.BodyFontSize);
        Assert.Equal(HiddenFillerPage.HiddenSize, layout.BodyFontSize);
    }

    /// <summary>
    ///     Proves the repro of issue 82: 40 lines of 4 point text under a soft mask (visibility undetermined) do not pull
    ///     the inferred body size down, so the short visible 12 point lines are not headings; the soft-masked text stays
    ///     in the layout, marked as undetermined.
    /// </summary>
    [Fact]
    public void HeadingInference_Apply_SoftMaskedFillerAndShortVisibleLines_NotHeadings()
    {
        // Arrange: the visible lines with soft-masked filler, and without
        using var withFiller = HiddenFillerPage.OpenSoftMasked();
        using var withoutFiller = HiddenFillerPage.Open(hidden: false);

        // Act: analyze both, and the letters of the first
        var filled = Assert.Single(PdfLayoutAnalyzer.Analyze(withFiller, null, TestContext.Current.CancellationToken).Pages);
        var plain = Assert.Single(PdfLayoutAnalyzer.Analyze(withoutFiller, null, TestContext.Current.CancellationToken).Pages);
        var letters = PdfTextExtractor.Extract(withFiller.Pages[0], null, TestContext.Current.CancellationToken).Letters;
        var fromLetters = PdfLayoutAnalyzer.AnalyzeLetters(withFiller.Pages[0], letters, null, null, TestContext.Current.CancellationToken);

        // Assert: the filler is there, undetermined, not hidden, and far larger in letters than the visible text
        var filler = filled.Blocks.Where(block => block.IsVisibilityUndetermined).ToList();
        Assert.NotEmpty(filler);
        Assert.All(filler, block => Assert.False(block.IsHidden));
        Assert.True(filler.Sum(block => block.Font.LetterCount) > 10 * plain.Blocks.Sum(block => block.Font.LetterCount));

        // Assert: the body size is that of the visible lines, and none is a heading, with or without the filler
        Assert.Equal(HiddenFillerPage.VisibleSize, filled.BodyFontSize);
        Assert.Equal(HiddenFillerPage.VisibleSize, fromLetters.BodyFontSize);
        Assert.Empty(Headings(filled));
        Assert.Empty(Headings(plain));
        Assert.Empty(Headings(fromLetters));
        Assert.Equal(HiddenFillerPage.VisibleLines, filled.Blocks.Where(block => !block.IsVisibilityUndetermined).Select(block => block.Text));
    }

    /// <summary>
    ///     Proves that the body size of a document ignores undetermined letters too (the document's body size is that of
    ///     the certainly visible letters of all its pages).
    /// </summary>
    [Fact]
    public void HeadingInference_Apply_SoftMaskedFiller_DocumentBodySizeIsVisibleSize()
    {
        // Arrange: the page with soft-masked filler
        using var document = HiddenFillerPage.OpenSoftMasked();

        // Act: analyze the document
        var layout = PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken);

        // Assert: the document's body size is the visible size
        Assert.Equal(HiddenFillerPage.VisibleSize, layout.BodyFontSize);
    }

    /// <summary>
    ///     Proves the fallback order of the statistics: with no certainly visible letter, the letters that are visible
    ///     or undetermined decide (not the hidden ones), and with only hidden letters, all letters do.
    /// </summary>
    [Fact]
    public void HeadingInference_Apply_NoCertainlyVisibleLetters_FallsBackToUndeterminedThenAll()
    {
        // Arrange: a page with white 8 point text (hidden) and soft-masked 4 point text, and one with soft-masked text only
        using var mixed = HiddenFillerPage.OpenWithSoftMask(
            "1 g BT /F1 8 Tf 72 700 Td (hidden white text on the white page, certainly not visible) Tj ET " +
            "q /SM gs 0 g BT /F1 4 Tf 72 600 Td (soft masked text whose visibility is undetermined) Tj ET Q");
        using var masked = HiddenFillerPage.OpenSoftMasked(visible: false);

        // Act: analyze both
        var mixedPage = Assert.Single(PdfLayoutAnalyzer.Analyze(mixed, null, TestContext.Current.CancellationToken).Pages);
        var maskedPage = Assert.Single(PdfLayoutAnalyzer.Analyze(masked, null, TestContext.Current.CancellationToken).Pages);

        // Assert: the undetermined letters decide over the hidden ones; undetermined letters alone still give the size
        Assert.Equal(HiddenFillerPage.HiddenSize, mixedPage.BodyFontSize);
        Assert.Equal(HiddenFillerPage.HiddenSize, maskedPage.BodyFontSize);
        Assert.Empty(Headings(mixedPage));
        Assert.Empty(Headings(maskedPage));
    }

    /// <summary>
    ///     Lists the blocks of a page that have a heading level.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The heading blocks in reading order.</returns>
    private static List<PdfLayoutBlock> Headings(PdfLayoutPage page) =>
        [.. page.Blocks.Where(block => block.HeadingLevel is not null)];

    /// <summary>
    ///     Returns a paragraph of filler words that ends in a period.
    /// </summary>
    /// <param name="seed">The seed of the words.</param>
    /// <param name="wordCount">The number of words.</param>
    /// <returns>The text.</returns>
    private static string Filler(int seed, int wordCount = 60) => LayoutTestDocuments.Filler(seed, wordCount) + ".";

    /// <summary>
    ///     Draws a page with a title, a section heading, a bold heading of the body size, and paragraphs.
    /// </summary>
    /// <param name="content">The content builder.</param>
    private static void Article(PdfContentBuilder content) => content
        .TextLines(PdfStandardFont.HelveticaBold, 24, 72, 700, 28, "Annual Report")
        .Paragraph(PdfStandardFont.Helvetica, Body, 72, 660, Width, Leading, Filler(1))
        .TextLines(PdfStandardFont.Helvetica, 16, 72, 560, 20, "Background")
        .Paragraph(PdfStandardFont.Helvetica, Body, 72, 530, Width, Leading, Filler(2))
        .TextLines(PdfStandardFont.HelveticaBold, Body, 72, 430, Leading, "Scope of the Study")
        .Paragraph(PdfStandardFont.Helvetica, Body, 72, 408, Width, Leading, Filler(3));

    /// <summary>
    ///     Draws a page of body text with a ruled table whose first cell is large, a large footer, and a large page
    ///     number.
    /// </summary>
    /// <param name="content">The content builder.</param>
    private static void Furniture(PdfContentBuilder content)
    {
        double[] columns = [100, 100, 100];
        double[] rows = [30, 30];
        content
            .Paragraph(PdfStandardFont.Helvetica, Body, 72, 700, Width, Leading, Filler(14))
            .Lines(72, 520, columns, rows)
            .TextLines(PdfStandardFont.Helvetica, 18, 80, 495, 20, "Total")
            .TextLines(PdfStandardFont.Helvetica, Body, 180, 495, Leading, "forty two")
            .TextLines(PdfStandardFont.Helvetica, Body, 280, 495, Leading, "seven")
            .TextLines(PdfStandardFont.Helvetica, Body, 80, 465, Leading, "Net")
            .TextLines(PdfStandardFont.Helvetica, Body, 180, 465, Leading, "forty")
            .TextLines(PdfStandardFont.Helvetica, Body, 280, 465, Leading, "five")
            .Paragraph(PdfStandardFont.Helvetica, Body, 72, 380, Width, Leading, Filler(15))
            .TextLines(PdfStandardFont.Helvetica, 18, 72, 36, 20, "Confidential Draft")
            .TextLines(PdfStandardFont.Helvetica, 20, 500, 36, 22, "3");
    }
}
