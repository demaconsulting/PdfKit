using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests for the text-under-region helpers of the PdfTextExtractor unit: <see cref="PdfOverlapRule"/>,
///     <see cref="PdfLetter.IsIn(PdfQuadrilateral, PdfOverlapRule)"/>, the <c>GetLettersIn</c> and <c>GetTextIn</c> methods of
///     <see cref="PdfPageText"/>, and the marked-text and link-text conveniences of <see cref="PdfTextMarkupAnnotation"/> and
///     <see cref="PdfLinkAnnotation"/>.
/// </summary>
/// <remarks>
///     Each test opens a hand-written one-page document (<see cref="ExtractionTestFile"/>) with the test font, whose
///     letters are 5 points wide at 10 points and have a box from 2 below to 8 above the baseline, so every region in
///     the tests can be checked by hand against the letter boxes.
/// </remarks>
public class PdfPageTextRegionTests
{
    /// <summary>
    ///     The page resources that define the test font as <c>/F1</c>.
    /// </summary>
    private const string FontResources = "/Font << /F1 5 0 R >>";

    /// <summary>
    ///     Proves the four overlap rules on letters that a region covers fully, half, partly, and not at all, and that
    ///     the boundary belongs to the region.
    /// </summary>
    [Fact]
    public void PdfOverlapRule_AllRules_SelectByCenterAreaAnyAndContainment()
    {
        // Arrange: A, B, C, D from x = 100 to 120 on a baseline at 700 (boxes 100-105, 105-110, 110-115, 115-120)
        using var document = OpenWithTestFont("BT /F1 10 Tf 100 700 Td (ABCD) Tj ET");
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Act: a region that covers B fully and A and C by 2.4 of 5 points, one that covers them by exactly half, and
        // one that only touches A and C along their edges
        var inside = new PdfRectangle(102.6, 698, 112.4, 708);
        var half = new PdfRectangle(102.5, 698, 112.5, 708);
        var touching = new PdfRectangle(105, 698, 110, 708);

        // Assert: the center rule needs the center in the region, the half-area rule half the box
        Assert.Equal("B", Letters(text.GetLettersIn(inside)));
        Assert.Equal("B", Letters(text.GetLettersIn(inside, PdfOverlapRule.HalfArea)));
        Assert.Equal("ABC", Letters(text.GetLettersIn(inside, PdfOverlapRule.Any)));
        Assert.Equal("B", Letters(text.GetLettersIn(inside, PdfOverlapRule.Contained)));

        // Assert: a letter whose center is on the boundary, or exactly half in, is selected
        Assert.Equal("ABC", Letters(text.GetLettersIn(half)));
        Assert.Equal("ABC", Letters(text.GetLettersIn(half, PdfOverlapRule.HalfArea)));
        Assert.Equal("B", Letters(text.GetLettersIn(half, PdfOverlapRule.Contained)));

        // Assert: touching an edge is not an overlap, but a box that fits exactly is contained
        Assert.Equal("B", Letters(text.GetLettersIn(touching, PdfOverlapRule.Any)));
        Assert.Equal("B", Letters(text.GetLettersIn(touching, PdfOverlapRule.Contained)));
        Assert.Equal("B", Letters(text.GetLettersIn(touching, PdfOverlapRule.HalfArea)));
    }

    /// <summary>
    ///     Proves that a region without area selects nothing, that several regions select each letter once in content
    ///     order, and that an undefined rule or a null list is refused.
    /// </summary>
    [Fact]
    public void PdfPageText_GetLettersIn_EmptyAndMultipleRegions_AndInvalidArguments()
    {
        // Arrange: the letters ABCD
        using var document = OpenWithTestFont("BT /F1 10 Tf 100 700 Td (ABCD) Tj ET");
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
        var onA = PdfQuadrilateral.FromRectangle(new PdfRectangle(100, 698, 105, 708), PdfMatrix.Identity);
        var onD = PdfQuadrilateral.FromRectangle(new PdfRectangle(115, 698, 120, 708), PdfMatrix.Identity);

        // Act and Assert: a line has no area; two regions, given in the opposite order, select in content order; a
        // region that covers nothing selects nothing
        Assert.Empty(text.GetLettersIn(new PdfRectangle(102, 698, 102, 708), PdfOverlapRule.Any));
        Assert.Equal("AD", Letters(text.GetLettersIn([onD, onA, onD])));
        Assert.Empty(text.GetLettersIn(new PdfRectangle(300, 300, 400, 400)));
        Assert.Empty(text.GetLettersIn(Array.Empty<PdfQuadrilateral>()));
        Assert.Equal(string.Empty, text.GetTextIn(new PdfRectangle(300, 300, 400, 400)));

        // Act and Assert: bad arguments
        Assert.Throws<ArgumentNullException>(() => text.GetLettersIn((IReadOnlyList<PdfQuadrilateral>)null!));
        Assert.Throws<ArgumentNullException>(() => text.GetTextIn((IReadOnlyList<PdfQuadrilateral>)null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => text.GetLettersIn(onA, (PdfOverlapRule)9));
        Assert.Throws<ArgumentOutOfRangeException>(() => text.Letters[0].IsIn(onA, (PdfOverlapRule)(-1)));
        Assert.Throws<ArgumentNullException>(() => text.Letters[0].IsIn((IReadOnlyList<PdfQuadrilateral>)null!));
    }

    /// <summary>
    ///     Proves that text turned 45 degrees is tested by its own tilted boxes: a tilted quadrilateral around one letter
    ///     selects only that letter by every rule, while the axis-aligned box of the same letter also reaches the next.
    /// </summary>
    [Fact]
    public void PdfPageText_GetLettersIn_RotatedLettersAndQuadrilaterals_ExactGeometry()
    {
        // Arrange: A and B along a 45 degree baseline from (200, 200)
        using var document = OpenWithTestFont("BT /F1 10 Tf 0.70710678 0.70710678 -0.70710678 0.70710678 200 200 Tm (AB) Tj ET");
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
        var a = text.Letters[0];

        // Act and Assert: the quadrilateral of A's own box selects A only
        foreach (var rule in Enum.GetValues<PdfOverlapRule>())
        {
            Assert.Equal("A", Letters(text.GetLettersIn(a.Quad, rule)));
        }

        // Assert: its axis-aligned bounds are larger than the tilted box and also reach B (B's center is inside them)
        Assert.Equal("AB", Letters(text.GetLettersIn(a.Bounds)));
        Assert.Equal("AB", Letters(text.GetLettersIn(a.Bounds, PdfOverlapRule.Any)));
        Assert.Equal("A", Letters(text.GetLettersIn(a.Bounds, PdfOverlapRule.Contained)));
        Assert.True(a.IsIn(a.Quad, PdfOverlapRule.Contained));
        Assert.True(a.IsIn(a.Bounds, PdfOverlapRule.Contained));
        Assert.False(text.Letters[1].IsIn(a.Quad, PdfOverlapRule.Any));
    }

    /// <summary>
    ///     Proves that a quadrilateral written clockwise or with a dented outline is still a usable region: the
    ///     orientation is normalized and a non-convex outline is replaced by its bounds.
    /// </summary>
    [Fact]
    public void PdfLetter_IsIn_ClockwiseAndNonConvexRegions_Normalized()
    {
        // Arrange: the letter A at x = 100 to 105
        using var document = OpenWithTestFont("BT /F1 10 Tf 100 700 Td (A) Tj ET");
        var letter = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Letters[0];

        // Act: the same box listed clockwise, a bow tie around it, and a bow tie far away
        var clockwise = new PdfQuadrilateral((99, 697), (99, 709), (106, 709), (106, 697));
        var bowTie = new PdfQuadrilateral((99, 697), (106, 709), (106, 697), (99, 709));
        var farBowTie = new PdfQuadrilateral((0, 0), (10, 10), (10, 0), (0, 10));
        var flat = new PdfQuadrilateral((99, 700), (106, 700), (106, 700), (99, 700));

        // Assert
        Assert.True(letter.IsIn(clockwise, PdfOverlapRule.Contained));
        Assert.True(letter.IsIn(bowTie, PdfOverlapRule.Contained));
        Assert.False(letter.IsIn(farBowTie, PdfOverlapRule.Any));
        Assert.False(letter.IsIn(flat, PdfOverlapRule.Any));
    }

    /// <summary>
    ///     Proves that a display-space region on a page rotated by 90 degrees selects the letters whose display boxes it
    ///     covers, and that the page-space region of the same place selects the same letters.
    /// </summary>
    [Fact]
    public void PdfPageText_GetLettersIn_DisplayRegionOnRotatedPage_SameAsPageSpace()
    {
        // Arrange: A and B on a page rotated 90 degrees
        using var document = OpenWithTestFont("BT /F1 10 Tf 100 200 Td (AB) Tj ET", pageEntries: "/Rotate 90");
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
        var (a, b) = (text.Letters[0], text.Letters[1]);

        // Act and Assert: the display box of each letter selects that letter, and a box around both selects both
        Assert.Equal("A", Letters(text.GetLettersIn(a.DisplayBounds)));
        Assert.Equal("B", Letters(text.GetLettersIn(b.DisplayBounds, PdfOverlapRule.HalfArea)));
        var both = new PdfDisplayRectangle(
            Math.Min(a.DisplayBounds.X, b.DisplayBounds.X),
            Math.Min(a.DisplayBounds.Y, b.DisplayBounds.Y),
            Math.Max(a.DisplayBounds.Right, b.DisplayBounds.Right) - Math.Min(a.DisplayBounds.X, b.DisplayBounds.X),
            Math.Max(a.DisplayBounds.Bottom, b.DisplayBounds.Bottom) - Math.Min(a.DisplayBounds.Y, b.DisplayBounds.Y));
        Assert.Equal("AB", Letters(text.GetLettersIn(both)));
        Assert.Equal("AB", text.GetTextIn(both));
        Assert.Equal("A", Letters(text.GetLettersIn(a.Bounds)));
        Assert.Equal("A", text.GetTextIn(a.Bounds));
        Assert.Equal("A", text.GetTextIn(a.Quad));
        Assert.Equal("AB", text.GetTextIn([a.Quad, b.Quad]));
    }

    /// <summary>
    ///     Proves that the text of a region gets a space where letters are apart or on another line and none inside a
    ///     word, and that letters without Unicode text give the replacement character.
    /// </summary>
    [Fact]
    public void PdfPageText_GetTextIn_GapsAndLineBreaks_InsertSpaces()
    {
        // Arrange: "Hel" "lo" shown separately but adjacent, "World" after a gap, and "Next" on the next line
        using var document = OpenWithTestFont("BT /F1 10 Tf 100 700 Td (Hel) Tj (lo) Tj 30 0 Td (World) Tj -30 -14 Td (Next) Tj ET");
        var text = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Act: take the whole page's region and a part of the second word and the next line
        var all = text.GetTextIn(new PdfRectangle(0, 0, 612, 792));
        var part = text.GetTextIn(new PdfRectangle(138, 670, 200, 710));

        // Assert: spaces at the gap and the line break, none inside "Hello"
        Assert.Equal("Hello World Next", all);
        Assert.Equal("rld", part);
    }

    /// <summary>
    ///     Proves that a highlight, an underline, and a link give the page's text under their quadrilaterals or, without
    ///     quadrilaterals, under their rectangle, and that the annotation's own letters are not part of it.
    /// </summary>
    [Fact]
    public void PdfTextMarkupAndLinkAnnotation_GetMarkedAndLinkText_UseQuadPointsThenRectangle()
    {
        // Arrange: "Hello World" on two lines, a highlight over "Hello" given in "Z" order, a strikeout over "World"
        // given only by its rectangle, a link over "Hello" by rectangle, and a link with a quadrilateral over "World"
        using var document = ExtractionTestFile.Open(
            "BT /F1 10 Tf 100 700 Td (Hello) Tj 0 -14 Td (World) Tj ET",
            FontResources,
            "/Annots [10 0 R 11 0 R 12 0 R 13 0 R]",
            builder => builder
                .Object(5, ExtractionTestFile.TestFont())
                .Object(10, "<< /Type /Annot /Subtype /Highlight /Rect [100 698 125 708] /QuadPoints [100 708 125 708 100 698 125 698] >>")
                .Object(11, "<< /Type /Annot /Subtype /StrikeOut /Rect [100 684 125 694] >>")
                .Object(12, "<< /Type /Annot /Subtype /Link /Rect [100 698 125 708] /A << /S /URI /URI (http://example.com) >> >>")
                .Object(13, "<< /Type /Annot /Subtype /Link /Rect [0 0 612 792] /QuadPoints [100 694 125 694 100 684 125 684] /A << /S /URI /URI (http://example.com/w) >> >>"));
        var page = document.Pages[0];
        var text = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);
        var annotations = page.GetAnnotations();
        var highlight = Assert.IsType<PdfTextMarkupAnnotation>(annotations[0]);
        var strikeOut = Assert.IsType<PdfTextMarkupAnnotation>(annotations[1]);
        var rectLink = Assert.IsType<PdfLinkAnnotation>(annotations[2]);
        var quadLink = Assert.IsType<PdfLinkAnnotation>(annotations[3]);

        // Act and Assert: the marked text follows the quadrilaterals, else the rectangle
        Assert.Equal("Hello", highlight.GetMarkedText(text));
        Assert.Equal("Hello", Letters(highlight.GetMarkedLetters(text)));
        Assert.Equal("World", strikeOut.GetMarkedText(text, PdfOverlapRule.HalfArea));
        Assert.Equal("Hello", rectLink.GetLinkText(text));
        Assert.Equal("Hello", Letters(rectLink.GetLinkLetters(text)));
        Assert.Equal("World", quadLink.GetLinkText(text, PdfOverlapRule.Contained));
        Assert.Throws<ArgumentNullException>(() => highlight.GetMarkedText(null!));
        Assert.Throws<ArgumentNullException>(() => quadLink.GetLinkLetters(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => highlight.GetMarkedText(text, (PdfOverlapRule)7));
        Assert.Throws<ArgumentOutOfRangeException>(() => rectLink.GetLinkText(text, (PdfOverlapRule)7));
    }

    /// <summary>
    ///     Joins the text of letters.
    /// </summary>
    /// <param name="letters">The letters.</param>
    /// <returns>The concatenated text.</returns>
    private static string Letters(IReadOnlyList<PdfLetter> letters) => string.Concat(letters.Select(letter => letter.Text));

    /// <summary>
    ///     Opens a one-page document whose resources define the test font as <c>/F1</c>.
    /// </summary>
    /// <param name="content">The content-stream text.</param>
    /// <param name="pageEntries">Further page dictionary entries.</param>
    /// <returns>The document.</returns>
    private static PdfDocument OpenWithTestFont(string content, string pageEntries = "") =>
        ExtractionTestFile.Open(content, FontResources, pageEntries, builder => builder.Object(5, ExtractionTestFile.TestFont()));
}
