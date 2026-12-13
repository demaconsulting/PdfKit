using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the block continuation of the PdfLayoutAnalyzer unit: <see cref="BlockContinuation"/> and the
///     <see cref="PdfLayoutBlock.PreviousPart"/>, <see cref="PdfLayoutBlock.NextPart"/>,
///     <see cref="PdfLayoutBlock.ContinuesFromPrevious"/>, and <see cref="PdfLayoutBlock.ContinuesOnNext"/>
///     properties, across column breaks and page breaks, on geometric and on tagged pages.
/// </summary>
/// <remarks>
///     The documents are synthetic, built with the PdfKitCore content builder, and analyzed through
///     <see cref="PdfLayoutAnalyzer"/>, so the links are decided on the blocks of the real pipeline.
/// </remarks>
public class BlockContinuationTests
{
    /// <summary>
    ///     The font size of the body text of the test pages.
    /// </summary>
    private const double Size = 10.0;

    /// <summary>
    ///     The distance between baselines of the body text of the test pages.
    /// </summary>
    private const double Leading = 12.0;

    /// <summary>
    ///     The first part of a paragraph that is cut by a break: it ends without terminal punctuation.
    /// </summary>
    private const string OpenEnd = "The committee reviewed the long list of proposals and decided that the";

    /// <summary>
    ///     The rest of the paragraph: it starts with a lowercase letter.
    /// </summary>
    private const string Rest = "remaining items would be handled in the next meeting.";

    /// <summary>
    ///     Proves that a paragraph cut by a page break is linked both ways when the pages are analyzed together, with the
    ///     partner's page index, and that the links are absent when a page is analyzed alone.
    /// </summary>
    [Fact]
    public void BlockContinuation_Link_ParagraphAcrossPageBreak_PartsLinked()
    {
        // Arrange: a paragraph that ends without punctuation, and its rest on the next page
        using var document = TwoPages(OpenEnd, Rest);

        // Act: analyze both pages together, and a page alone
        var layout = Analyze(document, null);
        var alone = PdfLayoutAnalyzer.AnalyzePage(document, 0, null, TestContext.Current.CancellationToken);

        // Assert: the two blocks are the parts of one paragraph
        var (first, second) = (layout.Pages[0].Blocks[^1], layout.Pages[1].Blocks[0]);
        Assert.Same(second, first.NextPart);
        Assert.Same(first, second.PreviousPart);
        Assert.True(first.ContinuesOnNext);
        Assert.False(first.ContinuesFromPrevious);
        Assert.True(second.ContinuesFromPrevious);
        Assert.False(second.ContinuesOnNext);
        Assert.Equal((0, 1), (first.PageIndex, second.PageIndex));
        Assert.Equal(first.NextPart!.PageIndex, layout.Pages[1].PageIndex);
        Assert.False(alone.Blocks[^1].ContinuesOnNext);
    }

    /// <summary>
    ///     Proves that pages are linked by their indexes: pages requested in reverse order are still joined, and pages
    ///     that are not neighbors are not.
    /// </summary>
    [Fact]
    public void BlockContinuation_Link_PageIndexes_NeighborsOnly()
    {
        // Arrange: three pages, the first two a broken paragraph
        using var document = LayoutTestDocuments.BuildPages(3, (content, index) => content.Paragraph(
            PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, index == 0 ? OpenEnd : Rest));

        // Act: analyze pages 1 and 0 (reversed), and pages 0 and 2
        var reversed = Analyze(document, [1, 0]);
        var apart = Analyze(document, [0, 2]);

        // Assert: the neighbors are linked in either order, and pages 0 and 2 are not
        Assert.True(reversed.Pages[1].Blocks[0].ContinuesOnNext);
        Assert.True(reversed.Pages[0].Blocks[0].ContinuesFromPrevious);
        Assert.False(apart.Pages[0].Blocks[0].ContinuesOnNext);
        Assert.False(apart.Pages[1].Blocks[0].ContinuesFromPrevious);
    }

    /// <summary>
    ///     Proves that a part that ends with a hyphen after a letter continues even when the next part starts with a
    ///     capital letter, and that a part that ends a sentence does not continue.
    /// </summary>
    [Fact]
    public void BlockContinuation_Link_HyphenAndTerminalPunctuation_EndingDecides()
    {
        // Arrange: a hyphenated end with a capital start, and a closed end with a lowercase start
        using var hyphenated = TwoPages("A word that is broken at the line end under-", "Standing the rest of it.");
        using var closed = TwoPages("A sentence that has ended here.", Rest);
        using var quoted = TwoPages("He said that it was " + "\u201C" + "the end." + "\u201D", Rest);

        // Act: analyze each
        var hyphen = Analyze(hyphenated, null);
        var ended = Analyze(closed, null);
        var quote = Analyze(quoted, null);

        // Assert: only the hyphenated end continues; a closing quote after the full stop does not hide it
        Assert.True(hyphen.Pages[0].Blocks[0].ContinuesOnNext);
        Assert.False(ended.Pages[0].Blocks[0].ContinuesOnNext);
        Assert.False(quote.Pages[0].Blocks[0].ContinuesOnNext);
    }

    /// <summary>
    ///     Proves that a next part that starts with a capital letter after an open end, and parts with different
    ///     sizes, are not linked.
    /// </summary>
    [Fact]
    public void BlockContinuation_Link_CapitalStartOrDifferentStyle_NotLinked()
    {
        // Arrange: an open end followed by a capital, and an open end followed by text set larger
        using var capital = TwoPages(OpenEnd, "Remaining items would be handled in the next meeting.");
        using var larger = LayoutTestDocuments.BuildPages(2, (content, index) => content.Paragraph(
            PdfStandardFont.Helvetica, index == 0 ? Size : 14.0, 72, 700, 400, index == 0 ? Leading : 17.0, index == 0 ? OpenEnd : Rest));

        // Act: analyze both
        var first = Analyze(capital, null);
        var second = Analyze(larger, null);

        // Assert: neither pair is linked
        Assert.False(first.Pages[0].Blocks[0].ContinuesOnNext);
        Assert.False(second.Pages[0].Blocks[0].ContinuesOnNext);
        Assert.False(second.Pages[1].Blocks[0].ContinuesFromPrevious);
    }

    /// <summary>
    ///     Proves that a paragraph cut by a column break is linked from the last block of the first column to the first
    ///     block of the next, and that a text that ends a sentence is not.
    /// </summary>
    [Fact]
    public void BlockContinuation_Link_ColumnBreak_PartsLinkedByColumns()
    {
        // Arrange: two columns, the first ending in the middle of a sentence; and the same with a closed end
        using var open = TwoColumns(LayoutTestDocuments.Filler(11, 80) + " and the", "rest of the sentence goes on here. " + LayoutTestDocuments.Filler(12, 20));
        using var closed = TwoColumns(LayoutTestDocuments.Filler(11, 80) + " and the end.", "rest of the sentence goes on here. " + LayoutTestDocuments.Filler(12, 20));

        // Act: analyze both
        var joined = Analyze(open, null).Pages[0];
        var separate = Analyze(closed, null).Pages[0];

        // Assert: the open end continues in the second column
        Assert.Equal((0, 1), (joined.Blocks[0].Column, joined.Blocks[1].Column));
        Assert.Same(joined.Blocks[1], joined.Blocks[0].NextPart);
        Assert.Same(joined.Blocks[0], joined.Blocks[1].PreviousPart);
        Assert.False(separate.Blocks[0].ContinuesOnNext);
    }

    /// <summary>
    ///     Proves that a structure element with content on two pages is authoritative: its parts are linked whatever
    ///     the text, and two different elements are not linked even when the text reads on.
    /// </summary>
    [Fact]
    public void BlockContinuation_Link_TaggedParagraph_StructureDecides()
    {
        // Arrange: one P with content on both pages (a closed end, a capital start), and two Ps that read on
        using var spanning = BuildTagged(spanOnePage: true);
        using var separate = BuildTagged(spanOnePage: false);

        // Act: analyze both
        var one = Analyze(spanning, null);
        var two = Analyze(separate, null);

        // Assert: the element's two blocks are linked, the two elements' blocks are not
        Assert.All(one.Pages, page => Assert.Equal(PdfLayoutSource.Structure, page.Source));
        Assert.Same(one.Pages[1].Blocks[0], one.Pages[0].Blocks[0].NextPart);
        Assert.Same(one.Pages[0].Blocks[0], one.Pages[1].Blocks[0].PreviousPart);
        Assert.False(two.Pages[0].Blocks[0].ContinuesOnNext);
        Assert.False(two.Pages[1].Blocks[0].ContinuesFromPrevious);
    }

    /// <summary>
    ///     Analyzes a document, honoring the test's cancellation token.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="pageIndexes">The page indexes to analyze, or null for all.</param>
    /// <returns>The layout.</returns>
    private static PdfLayoutDocument Analyze(PdfDocument document, int[]? pageIndexes) =>
        PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { PageIndexes = pageIndexes }, TestContext.Current.CancellationToken);

    /// <summary>
    ///     Builds a document of two pages, each with one paragraph.
    /// </summary>
    /// <param name="first">The text of the first page.</param>
    /// <param name="second">The text of the second page.</param>
    /// <returns>The reopened document; the caller disposes it.</returns>
    private static PdfDocument TwoPages(string first, string second) =>
        LayoutTestDocuments.BuildPages(2, (content, index) => content.Paragraph(
            PdfStandardFont.Helvetica, Size, 72, 700, 400, Leading, index == 0 ? first : second));

    /// <summary>
    ///     Builds a one-page document with a long paragraph in the left column and one in the right column.
    /// </summary>
    /// <param name="left">The text of the left column.</param>
    /// <param name="right">The text of the right column.</param>
    /// <returns>The reopened document; the caller disposes it.</returns>
    private static PdfDocument TwoColumns(string left, string right) =>
        LayoutTestDocuments.Build(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, left)
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 700, 220, Leading, right));

    /// <summary>
    ///     Builds a tagged document of two pages with a paragraph on each.
    /// </summary>
    /// <param name="spanOnePage">Whether both paragraphs are one structure element (otherwise two elements).</param>
    /// <returns>The reopened document; the caller disposes it.</returns>
    private static PdfDocument BuildTagged(bool spanOnePage) =>
        LayoutTestDocuments.BuildTagged(2, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, spanOnePage ? "A sentence that has ended." : OpenEnd))
                .Finish();
            pages[1].BeginContent()
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, spanOnePage ? "Another sentence begins." : Rest))
                .Finish();
            var root = structure.Element(null, "Sect");
            var first = structure.Element(root, "P");
            structure.Mcr(first, 0, pages[0]);
            structure.Mcr(spanOnePage ? first : structure.Element(root, "P"), 0, pages[1]);
        });
}
