using System.Globalization;
using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the text-under-region helpers of <see cref="PdfLayoutPage"/> (<c>GetWordsIn</c> and
///     <c>GetTextIn</c>) and for <see cref="PdfLayoutAnnotationExtensions"/>.
/// </summary>
public class PdfLayoutPageTextTests
{
    /// <summary>
    ///     The content: a two-line paragraph of Helvetica text.
    /// </summary>
    private const string Content = "BT /F1 12 Tf 72 700 Td (Hello World) Tj 0 -14 Td (Next line) Tj ET";

    /// <summary>
    ///     Proves that words are chosen by the overlap rule applied to their letters: at least half for the center and
    ///     half-area rules, one for any, all for contained.
    /// </summary>
    [Fact]
    public void PdfLayoutPage_GetWordsIn_OverlapRules_ApplyToLettersOfWords()
    {
        // Arrange: the layout of the page, and the boxes of the letters of "Hello" (H, e, l, l, o)
        using var document = RawPdfFile.OpenText(Content);
        var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];
        var hello = page.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).First(word => word.Text == "Hello");
        var boxes = hello.Letters.Select(letter => letter.Bounds).ToList();
        PdfRectangle Upto(int count) => new(boxes[0].Left, boxes[0].Bottom, boxes[count - 1].Right, boxes[0].Top);

        // Act and Assert: two of five letters are less than half, three are more
        Assert.Empty(page.GetWordsIn(Upto(2)));
        Assert.Equal(["Hello"], page.GetWordsIn(Upto(3)).Select(word => word.Text));
        Assert.Equal(["Hello"], page.GetWordsIn(Upto(3), PdfOverlapRule.HalfArea).Select(word => word.Text));

        // Assert: one letter is enough for any, all letters are needed for contained
        Assert.Equal(["Hello"], page.GetWordsIn(Upto(1), PdfOverlapRule.Any).Select(word => word.Text));
        Assert.Empty(page.GetWordsIn(Upto(4), PdfOverlapRule.Contained));
        Assert.Equal(["Hello"], page.GetWordsIn(Upto(5), PdfOverlapRule.Contained).Select(word => word.Text));
        Assert.Empty(page.GetWordsIn(new PdfRectangle(0, 0, 10, 10), PdfOverlapRule.Any));
    }

    /// <summary>
    ///     Proves that regions in page space, display space, and as quadrilaterals give the same words and text, that
    ///     several regions give the words in reading order, and that the words of a block are joined with spaces.
    /// </summary>
    [Fact]
    public void PdfLayoutPage_GetWordsInAndGetTextIn_PageAndDisplayRegions_SameWordsInReadingOrder()
    {
        // Arrange: the layout of the page and the boxes of "World" and "Next"
        using var document = RawPdfFile.OpenText(Content);
        var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];
        var words = page.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).ToDictionary(word => word.Text);
        var world = words["World"];

        // Act and Assert: the display bounds of the word, its letters' union in page space, and the quadrilaterals of its letters
        Assert.Equal(["World"], page.GetWordsIn(world.DisplayBounds).Select(word => word.Text));
        Assert.Equal("World", page.GetTextIn(world.DisplayBounds));
        var union = new PdfRectangle(
            world.Letters.Min(letter => letter.Bounds.Left),
            world.Letters.Min(letter => letter.Bounds.Bottom),
            world.Letters.Max(letter => letter.Bounds.Right),
            world.Letters.Max(letter => letter.Bounds.Top));
        Assert.Equal("World", page.GetTextIn(union));
        Assert.Equal(["World"], page.GetWordsIn(union).Select(word => word.Text));
        Assert.Equal("World", page.GetTextIn(PdfQuadrilateral.FromRectangle(union, PdfMatrix.Identity)));
        Assert.Equal(["World"], page.GetWordsIn(PdfQuadrilateral.FromRectangle(union, PdfMatrix.Identity)).Select(word => word.Text));

        // Assert: two regions give their words in reading order whatever the order given, joined by spaces in one block
        var next = PdfQuadrilateral.FromRectangle(new PdfRectangle(0, 0, 612, 792), PdfMatrix.Identity);
        Assert.Equal(["Hello", "World", "Next", "line"], page.GetWordsIn(next).Select(word => word.Text));
        Assert.Equal("Hello World Next line", page.GetTextIn([next]));
        Assert.Equal("World Next", page.GetTextIn([PdfQuadrilateral.FromRectangle(Bounds(words["Next"]), PdfMatrix.Identity), PdfQuadrilateral.FromRectangle(union, PdfMatrix.Identity)]));
        Assert.Equal(string.Empty, page.GetTextIn(new PdfRectangle(0, 0, 10, 10)));
    }

    /// <summary>
    ///     Proves that a display region on a rotated page and a tilted quadrilateral region select the words by their
    ///     letters' own boxes.
    /// </summary>
    [Fact]
    public void PdfLayoutPage_GetWordsIn_RotatedPageAndTiltedQuadrilateral_Exact()
    {
        // Arrange: a page rotated by 90 degrees, and a page whose text is tilted by 45 degrees
        using var rotated = RawPdfFile.Open(Content, RawPdfFile.HelveticaResources, new Dictionary<int, string> { [5] = RawPdfFile.Helvetica }, pageEntries: "/Rotate 90");
        using var tilted = RawPdfFile.OpenText("BT /F1 12 Tf 0.70710678 0.70710678 -0.70710678 0.70710678 100 100 Tm (First) Tj 0 -40 Td (Other) Tj ET");
        var rotatedPage = PdfLayoutAnalyzer.Analyze(rotated, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];
        var tiltedPage = PdfLayoutAnalyzer.Analyze(tilted, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Act and Assert: on the rotated page the display bounds of a word find it
        var next = rotatedPage.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).First(word => word.Text == "Next");
        Assert.Equal(["Next"], rotatedPage.GetWordsIn(next.DisplayBounds).Select(word => word.Text));
        Assert.Equal("Next", rotatedPage.GetTextIn(next.DisplayBounds));

        // Assert: the quadrilateral of the first word's letters selects only that word, while the page's box selects both
        var first = tiltedPage.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).First(word => word.Text == "First");
        var quad = new PdfQuadrilateral(first.Letters[0].Quad.BottomLeft, first.Letters[^1].Quad.BottomRight, first.Letters[^1].Quad.TopRight, first.Letters[0].Quad.TopLeft);
        Assert.Equal(["First"], tiltedPage.GetWordsIn(quad, PdfOverlapRule.Contained).Select(word => word.Text));
        Assert.Equal(2, tiltedPage.GetWordsIn(new PdfRectangle(0, 0, 612, 792)).Count);
    }

    /// <summary>
    ///     Proves that words of the page's decorations are searched after those of the body, and that bad arguments are
    ///     refused.
    /// </summary>
    [Fact]
    public void PdfLayoutPage_GetWordsIn_DecorationsAndInvalidArguments()
    {
        // Arrange: body text and a footer artifact on a tagged-free page analyzed by letters with an artifact mark
        using var document = RawPdfFile.OpenText("/Artifact BMC BT /F1 9 Tf 72 30 Td (Footer text) Tj ET EMC BT /F1 12 Tf 72 700 Td (Body) Tj ET");
        var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];

        // Act and Assert: the footer is a decoration and is found by a region over it, after the body's words
        Assert.Equal(["Body"], page.Blocks.Select(block => block.Text));
        Assert.Equal(["Footer text"], page.Decorations.Select(decoration => decoration.Text));
        Assert.Equal("Body\nFooter text", page.GetTextIn(new PdfRectangle(0, 0, 612, 792)));
        Assert.Equal(["Body", "Footer", "text"], page.GetWordsIn(new PdfRectangle(0, 0, 612, 792)).Select(word => word.Text));

        // Assert: bad arguments
        Assert.Throws<ArgumentNullException>(() => page.GetWordsIn((IReadOnlyList<PdfQuadrilateral>)null!));
        Assert.Throws<ArgumentNullException>(() => page.GetTextIn((IReadOnlyList<PdfQuadrilateral>)null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => page.GetWordsIn(new PdfRectangle(0, 0, 1, 1), (PdfOverlapRule)5));
        Assert.Throws<ArgumentOutOfRangeException>(() => page.GetTextIn(new PdfRectangle(0, 0, 1, 1), (PdfOverlapRule)5));
    }

    /// <summary>
    ///     Proves that a highlight, a strikeout, and links give their words and text from the layout page: by their
    ///     quadrilaterals or else their rectangle, the label of a Markdown link, and a marked phrase over two lines.
    /// </summary>
    [Fact]
    public void PdfLayoutAnnotationExtensions_MarkedAndLinkText_FromLayoutPage()
    {
        // Arrange: measure the words of the page, then place annotations over them
        using var plain = RawPdfFile.OpenText(Content);
        var measured = PdfLayoutAnalyzer.Analyze(plain, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];
        var words = measured.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words).ToDictionary(word => word.Text);
        var hello = Bounds(words["Hello"]);
        var world = Bounds(words["World"]);
        var next = Bounds(words["Next"]);
        var line = Bounds(words["line"]);
        using var document = AnnotationTestFile.Open(
            new Dictionary<int, string>
            {
                [10] = $"<< /Type /Annot /Subtype /Highlight /Rect {Rect(world)} /QuadPoints {ZOrder(world)} >>",
                [11] = $"<< /Type /Annot /Subtype /StrikeOut /Rect {Rect(next)} >>",
                [12] = $"<< /Type /Annot /Subtype /Link /Rect {Rect(hello)} /A << /S /URI /URI (http://example.com) >> >>",
                [13] = $"<< /Type /Annot /Subtype /Underline /Rect [0 0 612 792] /QuadPoints [{ZOrderValues(world)} {ZOrderValues(next)}] >>",
                [14] = $"<< /Type /Annot /Subtype /Link /Rect {Rect(line)} /A << /S /URI /URI (http://example.com/l) >> >>",
            },
            null,
            Content);
        var page = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0];
        var annotations = document.Pages[0].GetAnnotations();
        var highlight = Assert.IsType<PdfTextMarkupAnnotation>(annotations[0]);
        var strikeOut = Assert.IsType<PdfTextMarkupAnnotation>(annotations[1]);
        var link = Assert.IsType<PdfLinkAnnotation>(annotations[2]);
        var phrase = Assert.IsType<PdfTextMarkupAnnotation>(annotations[3]);
        var lastLink = Assert.IsType<PdfLinkAnnotation>(annotations[4]);

        // Act and Assert: the highlight's words and text, the rectangle of a strikeout without quadrilaterals, and the links
        Assert.Equal("World", highlight.GetMarkedText(page));
        Assert.Equal(["World"], highlight.GetMarkedWords(page).Select(word => word.Text));
        Assert.Equal("Next", strikeOut.GetMarkedText(page, PdfOverlapRule.HalfArea));
        Assert.Equal("Hello", link.GetLinkText(page));
        Assert.Equal(["Hello"], link.GetLinkWords(page).Select(word => word.Text));
        Assert.Equal("line", lastLink.GetLinkText(page, PdfOverlapRule.Contained));

        // Assert: a phrase marked on two lines is quoted in reading order as one line of text
        Assert.Equal("World Next", phrase.GetMarkedText(page));

        // Assert: bad arguments
        Assert.Throws<ArgumentNullException>(() => highlight.GetMarkedText(null!));
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnnotationExtensions.GetMarkedText(null!, page));
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnnotationExtensions.GetMarkedWords(null!, page));
        Assert.Throws<ArgumentNullException>(() => link.GetLinkText(null!));
        Assert.Throws<ArgumentNullException>(() => link.GetLinkWords(null!));
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnnotationExtensions.GetLinkText(null!, page));
        Assert.Throws<ArgumentNullException>(() => PdfLayoutAnnotationExtensions.GetLinkWords(null!, page));
        Assert.Throws<ArgumentOutOfRangeException>(() => link.GetLinkText(page, (PdfOverlapRule)8));
    }

    /// <summary>
    ///     Gets the page-space box of a word's letters.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>The union of the letters' bounds.</returns>
    private static PdfRectangle Bounds(PdfLayoutWord word) => new(
        word.Letters.Min(letter => letter.Bounds.Left),
        word.Letters.Min(letter => letter.Bounds.Bottom),
        word.Letters.Max(letter => letter.Bounds.Right),
        word.Letters.Max(letter => letter.Bounds.Top));

    /// <summary>
    ///     Writes a rectangle as a PDF array.
    /// </summary>
    /// <param name="box">The rectangle.</param>
    /// <returns>The array text.</returns>
    private static string Rect(PdfRectangle box) => $"[{Numbers(box.Left, box.Bottom, box.Right, box.Top)}]";

    /// <summary>
    ///     Writes the quadrilateral of a rectangle as a <c>/QuadPoints</c> array in the "Z" order most producers use.
    /// </summary>
    /// <param name="box">The rectangle.</param>
    /// <returns>The array text.</returns>
    private static string ZOrder(PdfRectangle box) => $"[{ZOrderValues(box)}]";

    /// <summary>
    ///     Writes the eight numbers of a quadrilateral in "Z" order: upper left, upper right, lower left, lower right.
    /// </summary>
    /// <param name="box">The rectangle.</param>
    /// <returns>The numbers, separated by spaces.</returns>
    private static string ZOrderValues(PdfRectangle box) =>
        Numbers(box.Left, box.Top, box.Right, box.Top, box.Left, box.Bottom, box.Right, box.Bottom);

    /// <summary>
    ///     Writes numbers separated by spaces in invariant culture.
    /// </summary>
    /// <param name="values">The numbers.</param>
    /// <returns>The text.</returns>
    private static string Numbers(params double[] values) =>
        string.Join(' ', values.Select(value => value.ToString("0.####", CultureInfo.InvariantCulture)));
}
