using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the body font size of the PdfLayoutAnalyzer unit: it counts certainly visible letters only
///     (neither hidden nor undetermined), so hidden or undetermined text cannot shift
///     <see cref="PdfLayoutPage.BodyFontSize"/>, <see cref="PdfLayoutDocument.BodyFontSize"/>, or the inferred
///     headings, and it falls back to the visible or undetermined letters, then to all letters, when nothing qualifies.
/// </summary>
/// <remarks>
///     The documents are raw one-page files (see <see cref="HiddenFillerPage"/>) whose hidden text is white text on the
///     unpainted page, analyzed with the default options, which keep the hidden letters and mark them.
/// </remarks>
public class VisibleBodySizeTests
{
    /// <summary>
    ///     Proves that the body font size of a page ignores hidden letters: a page of 12 point visible lines and 40 lines
    ///     of 4 point hidden filler has the body size 12, through the document analysis and through caller letters.
    /// </summary>
    [Fact]
    public void PdfLayoutPage_BodyFontSize_HiddenFiller_VisibleLettersOnly()
    {
        // Arrange: the page with the filler and the letters of the page
        using var document = HiddenFillerPage.Open();
        var letters = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken).Letters;

        // Act: analyze the page both ways
        var page = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);
        var fromLetters = PdfLayoutAnalyzer.AnalyzeLetters(document.Pages[0], letters, null, null, TestContext.Current.CancellationToken);

        // Assert: the filler is the majority of the letters, and the body size is that of the visible lines
        Assert.True(page.Blocks.Where(block => block.IsHidden).Sum(block => block.Font.LetterCount) > page.Blocks.Where(block => !block.IsHidden).Sum(block => block.Font.LetterCount));
        Assert.Equal(HiddenFillerPage.VisibleSize, page.BodyFontSize);
        Assert.Equal(HiddenFillerPage.VisibleSize, fromLetters.BodyFontSize);
    }

    /// <summary>
    ///     Proves that the body font size of a document ignores hidden letters of all its pages: with one page of
    ///     visible lines and hidden filler and one page of visible lines only, the body size is that of the visible
    ///     lines.
    /// </summary>
    [Fact]
    public void PdfLayoutDocument_BodyFontSize_HiddenFillerOnOnePage_VisibleLettersOnly()
    {
        // Arrange: the analyzed pages of the two documents
        using var filled = HiddenFillerPage.Open();
        using var plain = HiddenFillerPage.Open(hidden: false);
        var pages = new[]
        {
            Assert.Single(PdfLayoutAnalyzer.Analyze(filled, null, TestContext.Current.CancellationToken).Pages),
            Assert.Single(PdfLayoutAnalyzer.Analyze(plain, null, TestContext.Current.CancellationToken).Pages),
        };

        // Act: build the document of both pages, and of the filled page alone
        var both = new PdfLayoutDocument(pages);
        var alone = new PdfLayoutDocument([pages[0]]);

        // Assert: the hidden filler does not count
        Assert.Equal(HiddenFillerPage.VisibleSize, both.BodyFontSize);
        Assert.Equal(HiddenFillerPage.VisibleSize, alone.BodyFontSize);
    }

    /// <summary>
    ///     Proves the fallback: a page that has hidden letters only keeps the body size of all its letters, and a
    ///     document in which one page is visible takes the size of the visible letters of both pages.
    /// </summary>
    [Fact]
    public void PdfLayoutPage_BodyFontSize_OnlyHiddenLetters_FallsBackToAllLetters()
    {
        // Arrange: a page of hidden filler only and a page of visible lines only
        using var hiddenOnly = HiddenFillerPage.Open(visible: false);
        using var visibleOnly = HiddenFillerPage.Open(hidden: false);

        // Act: analyze both pages and join them
        var hiddenPage = Assert.Single(PdfLayoutAnalyzer.Analyze(hiddenOnly, null, TestContext.Current.CancellationToken).Pages);
        var visiblePage = Assert.Single(PdfLayoutAnalyzer.Analyze(visibleOnly, null, TestContext.Current.CancellationToken).Pages);
        var mixed = new PdfLayoutDocument([hiddenPage, visiblePage]);

        // Assert: the hidden-only page and document use all letters, and the mixed document the visible ones
        Assert.All(hiddenPage.Blocks, block => Assert.True(block.IsEntirelyHidden));
        Assert.Equal(HiddenFillerPage.HiddenSize, hiddenPage.BodyFontSize);
        Assert.Equal(HiddenFillerPage.HiddenSize, new PdfLayoutDocument([hiddenPage]).BodyFontSize);
        Assert.Equal(HiddenFillerPage.VisibleSize, visiblePage.BodyFontSize);
        Assert.Equal(HiddenFillerPage.VisibleSize, mixed.BodyFontSize);
    }

    /// <summary>
    ///     Proves that the body font size of the figure detection counts visible letters only, falls back to all
    ///     letters when nothing is visible, and gives the default size without text.
    /// </summary>
    [Fact]
    public void FigureDetector_BodySize_HiddenFiller_VisibleLettersOnly()
    {
        // Arrange: the blocks of a page with filler and of a page with the filler only
        using var filled = HiddenFillerPage.Open();
        using var hiddenOnly = HiddenFillerPage.Open(visible: false);
        var filledBlocks = Assert.Single(PdfLayoutAnalyzer.Analyze(filled, null, TestContext.Current.CancellationToken).Pages).Blocks;
        var hiddenBlocks = Assert.Single(PdfLayoutAnalyzer.Analyze(hiddenOnly, null, TestContext.Current.CancellationToken).Pages).Blocks;

        // Act / Assert: visible letters decide, then all letters, then the default
        Assert.Equal(HiddenFillerPage.VisibleSize, FigureDetector.BodySize(filledBlocks));
        Assert.Equal(HiddenFillerPage.HiddenSize, FigureDetector.BodySize(hiddenBlocks));
        Assert.Equal(ReadingOrderDetector.DefaultBodySize, FigureDetector.BodySize([]));
    }

    /// <summary>
    ///     Proves that the public font statistics of a block still count all its letters, hidden ones included, while
    ///     the visible statistics used for the body size count the visible letters only.
    /// </summary>
    [Fact]
    public void PdfLayoutBlock_Font_MixedBlock_AllLettersAndVisibleFontSeparate()
    {
        // Arrange: one baseline with 12 point visible text and a longer hidden white run of 11 point text, which share
        // a block when the hidden text is kept
        using var document = RawPdfFile.OpenText(
            "0 g BT /F1 12 Tf 72 700 Td (Visible) Tj 1 g /F1 11 Tf ( and a much longer hidden tail of white text) Tj ET");

        // Act: analyze the page
        var page = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);
        var block = Assert.Single(page.Blocks);

        // Assert: the block is mixed, the public statistics are those of all letters, the visible ones of the visible
        Assert.True(block.IsHidden);
        Assert.False(block.IsEntirelyHidden);
        Assert.Equal(11, block.Font.FontSize);
        Assert.Equal(12, block.VisibleFont.FontSize);
        Assert.True(block.VisibleFont.LetterCount < block.Font.LetterCount);
        Assert.Equal(12, page.BodyFontSize);
    }

    /// <summary>
    ///     Proves that letters whose visibility is undetermined do not count for the body font size and the heading
    ///     inference when a page has certainly visible letters: a page whose 12 point body text is all under an unknown
    ///     blend mode, with a certainly visible 24 point heading, has the body size 24 and infers no heading; the body
    ///     text decides (the fallback) when the page has nothing else.
    /// </summary>
    [Fact]
    public void PdfLayoutPage_BodyFontSize_UndeterminedBody_NotCountedUnlessNothingElse()
    {
        // Arrange: a heading, then four lines of body text under a blend mode that cannot be evaluated; and the same body alone
        const string Body = "BT /F1 12 Tf 72 650 Td 14 TL " +
            "(First body line of ordinary text here) Tj T* (Second body line of ordinary text here) Tj T* " +
            "(Third body line of ordinary text here) Tj T* (Fourth body line of ordinary text here) Tj ET";
        const string Resources = "/Font << /F1 5 0 R >> /ExtGState << /Bog << /BM /Bogus >> >>";
        var objects = new Dictionary<int, string> { [5] = RawPdfFile.Helvetica };
        using var document = RawPdfFile.Open("BT /F1 24 Tf 72 700 Td (Big Heading) Tj ET /Bog gs " + Body, Resources, objects);
        using var bodyOnly = RawPdfFile.Open("/Bog gs " + Body, Resources, objects);

        // Act: analyze both pages
        var page = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);
        var bodyPage = Assert.Single(PdfLayoutAnalyzer.Analyze(bodyOnly, null, TestContext.Current.CancellationToken).Pages);

        // Assert: the body is undetermined, not hidden, and kept; it does not decide the body size, so the heading is the body
        var body = Assert.Single(page.Blocks, block => block.Text.StartsWith("First", StringComparison.Ordinal));
        Assert.True(body.IsVisibilityUndetermined);
        Assert.False(body.IsHidden);
        Assert.Equal(24, page.BodyFontSize);
        Assert.Null(Assert.Single(page.Blocks, block => block.Text == "Big Heading").HeadingLevel);

        // Assert: with nothing certainly visible, the undetermined body decides
        Assert.Equal(12, bodyPage.BodyFontSize);
    }

    /// <summary>
    ///     Proves that a block with an undetermined letter is flagged by <c>IsVisibilityUndetermined</c> and not hidden,
    ///     that its hidden letter count and visible font statistics treat the letter as visible (but not its certain
    ///     font statistics), and that a block of hidden and undetermined letters is both hidden and undetermined.
    /// </summary>
    [Fact]
    public void PdfLayoutBlock_IsVisibilityUndetermined_UndeterminedLetter_FlaggedNotHidden()
    {
        // Arrange: undetermined text on one baseline, and below it a line of white text and undetermined text
        using var document = RawPdfFile.Open(
            "/Bog gs BT /F1 12 Tf 0 g 72 700 Td (Maybe visible) Tj ET /Nor gs " +
            "BT /F1 12 Tf 1 g 72 600 Td (white) Tj /Bog gs 0 g ( maybe) Tj ET",
            "/Font << /F1 5 0 R >> /ExtGState << /Bog << /BM /Bogus >> /Nor << /BM /Normal >> >>",
            new Dictionary<int, string> { [5] = RawPdfFile.Helvetica });

        // Act: analyze the page
        var page = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages);
        var undetermined = Assert.Single(page.Blocks, block => block.Text.StartsWith("Maybe", StringComparison.Ordinal));
        var mixed = Assert.Single(page.Blocks, block => block.Text.StartsWith("white", StringComparison.Ordinal));

        // Assert: the first block is undetermined and counts all its letters as visible
        Assert.True(undetermined.IsVisibilityUndetermined);
        Assert.False(undetermined.IsHidden);
        Assert.Equal(0, undetermined.HiddenLetterCount);
        Assert.Equal(undetermined.Font.LetterCount, undetermined.VisibleFont.LetterCount);
        Assert.Equal(0, undetermined.CertainFont.LetterCount);
        Assert.Equal(PdfHiddenReasons.BlendModeUnevaluated, undetermined.HiddenReasons);

        // Assert: the second block has hidden letters, and its words are told apart by their own flags
        Assert.True(mixed.IsHidden);
        Assert.True(mixed.IsVisibilityUndetermined);
        Assert.True(mixed.VisibleFont.LetterCount > 0);
    }
}
