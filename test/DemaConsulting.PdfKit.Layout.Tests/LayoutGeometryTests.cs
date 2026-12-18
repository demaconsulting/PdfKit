using DemaConsulting.PdfKit.Layout.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the LayoutGeometry unit: <see cref="TextFrame"/>, <see cref="LayoutGlyph"/>,
///     <see cref="SpatialGrid{T}"/>, <see cref="LayoutGeometry"/>, and <see cref="PdfFontStatistics"/>.
/// </summary>
/// <remarks>
///     Letter projection is tested on real letters extracted from synthetic pages built with the PdfKitCore content
///     builder (a documented dependency of the unit); the statistics, grid, and sanitizing rules are tested with values
///     stated directly.
/// </remarks>
public class LayoutGeometryTests
{
    /// <summary>
    ///     Proves that converting a display point into a frame and back returns the point, for upright, quarter-turned,
    ///     and arbitrary angles.
    /// </summary>
    [Fact]
    public void TextFrame_ToFrame_AnyAngle_RoundTripsToDisplay()
    {
        // Arrange: frames of several angles and a display point
        double[] angles = [0, 30, 90, 180, 270, 333.3];

        foreach (var frame in angles.Select(TextFrame.FromAngle))
        {
            // Act: convert into the frame and back
            var (u, v) = frame.ToFrame(100, 50);
            var (x, y) = frame.ToDisplay(u, v);

            // Assert: the original point, to within rounding
            Assert.Equal(100, x, 9);
            Assert.Equal(50, y, 9);
        }
    }

    /// <summary>
    ///     Proves that a quarter-turned frame uses exact axes: text running up the page (270 degrees) has its baseline
    ///     axis along negative display y and its cross axis along display x.
    /// </summary>
    [Fact]
    public void TextFrame_ToFrame_QuarterTurn_ExactAxes()
    {
        // Arrange: the frame of text running up the page
        var frame = TextFrame.FromAngle(-90);

        // Act: convert a display point
        var (u, v) = frame.ToFrame(10, 20);

        // Assert: exact values with no rounding error, and the angle normalized into [0, 360)
        Assert.Equal(270, frame.Angle);
        Assert.Equal(-20, u);
        Assert.Equal(10, v);
    }

    /// <summary>
    ///     Proves that directions within the tolerance share a frame, that 360 wraps to 0, that a non-finite direction
    ///     is treated as upright, and that an unusable tolerance is rejected.
    /// </summary>
    [Fact]
    public void TextFrame_FromDirection_WithinTolerance_SharesFrame()
    {
        // Act / Assert: directions round to the nearest multiple of the tolerance
        Assert.Equal(0, TextFrame.FromDirection(0.3, 1).Angle);
        Assert.Equal(0, TextFrame.FromDirection(359.7, 1).Angle);
        Assert.Equal(90, TextFrame.FromDirection(89.6, 1).Angle);
        Assert.Equal(2, TextFrame.FromDirection(1.6, 1).Angle);
        Assert.Equal(10, TextFrame.FromDirection(8, 5).Angle);
        Assert.Equal(0, TextFrame.FromDirection(double.NaN, 1).Angle);
        Assert.Throws<ArgumentOutOfRangeException>(() => TextFrame.FromDirection(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => TextFrame.FromDirection(0, double.PositiveInfinity));
    }

    /// <summary>
    ///     Proves that an upright letter projects into the frame equal to display space: its box and baseline are its
    ///     display coordinates, its size is its point size, and its display bounds are the letter's own.
    /// </summary>
    [Fact]
    public void LayoutGlyph_From_UprightText_FrameEqualsDisplay()
    {
        // Arrange: "Hi" in 10-point Helvetica with the baseline at y = 700 on a Letter page (display y = 92)
        using var document = LayoutTestDocuments.Build(content => content.TextLines(PdfStandardFont.Helvetica, 10, 72, 700, 12, "Hi"));
        var letters = PdfTextExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken).Letters;

        // Act: project the letters
        var glyphs = LayoutGlyph.Project(document.Pages[0], letters, 1.0, TestContext.Current.CancellationToken);

        // Assert: upright frame, display coordinates, point size, font, content order, and the letters' own bounds
        Assert.Equal(2, glyphs.Count);
        var first = glyphs[0];
        Assert.Equal(0, first.Frame.Angle);
        Assert.Equal(0, first.Direction);
        Assert.Equal(72, first.U0, 6);
        Assert.Equal(92, first.Baseline, 6);
        Assert.True(first.V0 < first.Baseline && first.Baseline < first.V1);
        Assert.Equal(10, first.Size, 6);
        Assert.Equal("Helvetica", first.FontName);
        Assert.Equal("H", first.Text);
        Assert.Same(letters[0], first.Letter);
        Assert.Equal(letters[0].DisplayBounds, first.DisplayBounds);
        Assert.Equal([0, 1], glyphs.Select(glyph => glyph.ContentIndex));
        Assert.Equal(first.U1, glyphs[1].U0, 6);
    }

    /// <summary>
    ///     Proves that the direction of a letter is the direction of its advance on the displayed page, so text
    ///     rotated by any angle projects into a frame where its letters advance along the first axis on one baseline.
    /// </summary>
    [Fact]
    public void LayoutGlyph_From_RotatedText_DirectionFromAdvance()
    {
        // Arrange: the same word drawn upright, up the page, down the page, upside down, and rotated 30 degrees
        var cos30 = Math.Cos(Math.PI / 6);
        var sin30 = Math.Sin(Math.PI / 6);
        var matrices = new (PdfMatrix Matrix, double Expected)[]
        {
            (new PdfMatrix(1, 0, 0, 1, 100, 100), 0),
            (new PdfMatrix(0, 1, -1, 0, 300, 200), 270),
            (new PdfMatrix(0, -1, 1, 0, 400, 600), 90),
            (new PdfMatrix(-1, 0, 0, -1, 500, 500), 180),
            (new PdfMatrix(cos30, sin30, -sin30, cos30, 200, 400), 330),
        };

        foreach (var (matrix, expected) in matrices)
        {
            var glyphs = LayoutTestDocuments.Glyphs(content => content
                .BeginText().SetFont(PdfStandardFont.Helvetica, 12).SetTextMatrix(matrix).ShowText("Turn").EndText());

            // Act / Assert: every letter has the expected direction, advances along the frame, and shares a baseline
            Assert.All(glyphs, glyph => Assert.Equal(expected, glyph.Frame.Angle, 6));
            for (var index = 1; index < glyphs.Count; index++)
            {
                Assert.Equal(glyphs[index - 1].U1, glyphs[index].U0, 6);
                Assert.Equal(glyphs[0].Baseline, glyphs[index].Baseline, 6);
            }
        }
    }

    /// <summary>
    ///     Proves that a letter with no usable advance takes its direction from its rotation, while a usable advance
    ///     always decides.
    /// </summary>
    [Fact]
    public void LayoutGlyph_ResolveDirection_ZeroAdvance_UsesRotation()
    {
        // Act / Assert: the advance decides when it is usable; the rotation only for a zero advance
        Assert.Equal(90, LayoutGlyph.ResolveDirection(0, 0, 10, 90));
        Assert.Equal(0, LayoutGlyph.ResolveDirection(1, 0, 10, 90));
        Assert.Equal(270, LayoutGlyph.ResolveDirection(0, -5, 10, 0));
        Assert.Equal(90, LayoutGlyph.ResolveDirection(0, 5, 10, 0));
        Assert.Equal(180, LayoutGlyph.ResolveDirection(1e-9, 0, 10, 180));
    }

    /// <summary>
    ///     Proves that bold and italic are read from the font descriptor's weight, flags, and italic angle, and from the
    ///     font name when the descriptor does not say so.
    /// </summary>
    [Fact]
    public void LayoutGlyph_IsBoldFont_DescriptorAndName_DecidesStyle()
    {
        // Arrange: descriptors with a bold weight, a ForceBold flag, an italic flag, an italic angle, and none of these
        static PdfFontDescriptor Descriptor(int flags = 0, double italicAngle = 0, double? weight = null) =>
            new("F", null, flags, null, italicAngle, 800, -200, 700, 500, 80, 0, weight, []);

        // Act / Assert: bold from weight, ForceBold, or name
        Assert.True(LayoutGlyph.IsBoldFont(Descriptor(weight: 700), "Custom"));
        Assert.True(LayoutGlyph.IsBoldFont(Descriptor(flags: 1 << 18), "Custom"));
        Assert.True(LayoutGlyph.IsBoldFont(null, "Arial-BoldMT"));
        Assert.True(LayoutGlyph.IsBoldFont(null, "Futura-Demi"));
        Assert.False(LayoutGlyph.IsBoldFont(Descriptor(weight: 400), "Helvetica"));
        Assert.False(LayoutGlyph.IsBoldFont(null, null));

        // Act / Assert: italic from the flag, the angle, or the name
        Assert.True(LayoutGlyph.IsItalicFont(Descriptor(flags: 1 << 6), "Custom"));
        Assert.True(LayoutGlyph.IsItalicFont(Descriptor(italicAngle: -12), "Custom"));
        Assert.True(LayoutGlyph.IsItalicFont(null, "Times-Italic"));
        Assert.True(LayoutGlyph.IsItalicFont(null, "Helvetica-Oblique"));
        Assert.False(LayoutGlyph.IsItalicFont(Descriptor(), "Helvetica"));
    }

    /// <summary>
    ///     Proves that letters of the standard bold and italic fonts are projected with their style and their font name.
    /// </summary>
    [Fact]
    public void LayoutGlyph_From_StandardFontStyles_StyleFromName()
    {
        // Arrange: one letter each in Helvetica-Bold, Times-Italic, and Helvetica
        var glyphs = LayoutTestDocuments.Glyphs(content => content
            .TextLines(PdfStandardFont.HelveticaBold, 10, 72, 700, 12, "B")
            .TextLines(PdfStandardFont.TimesItalic, 10, 72, 650, 12, "I")
            .TextLines(PdfStandardFont.Helvetica, 10, 72, 600, 12, "R"));

        // Act / Assert: style and name per letter
        Assert.Equal(("Helvetica-Bold", true, false), (glyphs[0].FontName, glyphs[0].IsBold, glyphs[0].IsItalic));
        Assert.Equal(("Times-Italic", false, true), (glyphs[1].FontName, glyphs[1].IsBold, glyphs[1].IsItalic));
        Assert.Equal(("Helvetica", false, false), (glyphs[2].FontName, glyphs[2].IsBold, glyphs[2].IsItalic));
    }

    /// <summary>
    ///     Proves that a subset tag (six uppercase letters and a plus sign) is removed from a font name and that other
    ///     names are kept.
    /// </summary>
    [Fact]
    public void LayoutGlyph_StripSubsetTag_TaggedName_RemovesTag()
    {
        // Act / Assert: only a well-formed tag is removed
        Assert.Equal("Arial", LayoutGlyph.StripSubsetTag("ABCDEF+Arial"));
        Assert.Equal("abcdef+Arial", LayoutGlyph.StripSubsetTag("abcdef+Arial"));
        Assert.Equal("ABCDE+Arial", LayoutGlyph.StripSubsetTag("ABCDE+Arial"));
        Assert.Equal("Arial", LayoutGlyph.StripSubsetTag("Arial"));
        Assert.Equal(string.Empty, LayoutGlyph.StripSubsetTag(null));
    }

    /// <summary>
    ///     Proves that letters inside artifact marked content are numbered by their outermost artifact sequence in
    ///     content order, with the sequence's subtype, and that other letters are not artifacts.
    /// </summary>
    [Fact]
    public void LayoutGlyph_Project_ArtifactLetters_SequenceAndSubtype()
    {
        // Arrange: body text, a footer artifact holding a nested artifact, and an artifact without a subtype
        var footer = new PdfDictionary { ["Type"] = new PdfName("Pagination"), ["Subtype"] = new PdfName("Footer") };
        var glyphs = LayoutTestDocuments.Glyphs(content => content
            .TextLines(PdfStandardFont.Helvetica, 10, 72, 700, 12, "A")
            .BeginMarkedContent(new PdfName("Artifact"), footer)
            .BeginMarkedContent(new PdfName("Artifact"))
            .TextLines(PdfStandardFont.Helvetica, 9, 300, 30, 12, "3")
            .EndMarkedContent()
            .TextLines(PdfStandardFont.Helvetica, 9, 320, 30, 12, "4")
            .EndMarkedContent()
            .BeginMarkedContent(new PdfName("Artifact"))
            .TextLines(PdfStandardFont.Helvetica, 9, 300, 760, 12, "x")
            .EndMarkedContent());

        // Act / Assert: the body letter is no artifact; the footer letters share sequence 0 and its subtype
        Assert.False(glyphs[0].IsArtifact);
        Assert.Equal((0, "Footer"), (glyphs[1].ArtifactSequence, glyphs[1].ArtifactSubtype));
        Assert.Equal((0, "Footer"), (glyphs[2].ArtifactSequence, glyphs[2].ArtifactSubtype));
        Assert.Equal((1, null), (glyphs[3].ArtifactSequence, glyphs[3].ArtifactSubtype));
        Assert.True(glyphs[3].IsArtifact);
    }

    /// <summary>
    ///     Proves that hostile values are sanitized: NaN coordinates become 0, infinite and huge coordinates are bounded,
    ///     a reversed box is reordered, and an unusable or huge size falls back to the box height or is bounded.
    /// </summary>
    [Fact]
    public void LayoutGlyph_Create_HostileValues_Sanitized()
    {
        // Act: glyphs with NaN, infinite, reversed, and huge values
        var nan = LayoutGlyph.Create("x", TextFrame.Horizontal, double.NaN, 20, double.PositiveInfinity, 10, double.NaN, double.NaN, 0);
        var huge = LayoutGlyph.Create("x", TextFrame.Horizontal, -1e12, 0, 1e12, 0, 0, 1e9, 1);
        var tiny = LayoutGlyph.Create("x", TextFrame.Horizontal, 5, 5, 5, 5, 5, 0, 2);

        // Assert: bounded, ordered, and finite values
        Assert.Equal((0.0, LayoutGlyph.MaxCoordinate, 10.0, 20.0), (nan.U0, nan.U1, nan.V0, nan.V1));
        Assert.Equal(0, nan.Baseline);
        Assert.Equal(10, nan.Size);
        Assert.Equal((-LayoutGlyph.MaxCoordinate, LayoutGlyph.MaxCoordinate), (huge.U0, huge.U1));
        Assert.Equal(LayoutGlyph.MaxSize, huge.Size);
        Assert.Equal(LayoutGlyph.MinSize, tiny.Size);
        Assert.Equal(LayoutGlyph.MaxCoordinate, nan.DisplayBounds.Width);
    }

    /// <summary>
    ///     Proves that display bounds given for a glyph, such as those of a hostile letter, are bounded like every other
    ///     coordinate, so enormous finite values cannot overflow later geometry.
    /// </summary>
    [Fact]
    public void LayoutGlyph_Create_HostileDisplayBounds_Bounded()
    {
        // Act: glyphs given display bounds that are huge, offset, and ordinary
        var huge = LayoutGlyph.Create("x", TextFrame.Horizontal, 0, 0, 5, 10, 8, 10, 0, displayBounds: new PdfDisplayRectangle(-1e300, 1e300, 1e300, 1e300));
        var ordinary = LayoutGlyph.Create("x", TextFrame.Horizontal, 0, 0, 5, 10, 8, 10, 1, displayBounds: new PdfDisplayRectangle(1, 2, 3, 4));

        // Assert: every edge is within the coordinate bound and the area stays finite; ordinary bounds are kept
        var bounds = huge.DisplayBounds;
        Assert.All([bounds.X, bounds.Y, bounds.Right, bounds.Bottom], edge => Assert.InRange(edge, -LayoutGlyph.MaxCoordinate, LayoutGlyph.MaxCoordinate));
        Assert.True(double.IsFinite(bounds.Width * bounds.Height));
        Assert.Equal(new PdfDisplayRectangle(1, 2, 3, 4), ordinary.DisplayBounds);
    }

    /// <summary>
    ///     Proves that a query reports when its candidate limit or scan budget may have hidden items, and not when the
    ///     search was complete.
    /// </summary>
    [Fact]
    public void SpatialGrid_Query_LimitReached_ReportsTruncation()
    {
        // Arrange: 200 items at one point and one item far away
        var grid = new SpatialGrid<int>(1);
        for (var index = 0; index < 200; index++)
        {
            grid.Add(index, 5, 5, 5.5, 5.5);
        }

        grid.Add(999, 500, 500, 501, 501);

        // Act: query the crowded point with the default limit and with a limit above the count, and the far item
        var crowded = grid.Query(5, 5, 6, 6, out var isCrowdedTruncated);
        var complete = grid.Query(5, 5, 6, 6, out var isCompleteTruncated, 201);
        var far = grid.Query(500, 500, 501, 501, out var isFarTruncated);

        // Assert: only the capped search is flagged, and the complete one found every item
        Assert.Equal(SpatialGrid<int>.DefaultMaxCandidates, crowded.Count);
        Assert.True(isCrowdedTruncated);
        Assert.Equal(200, complete.Count);
        Assert.False(isCompleteTruncated);
        Assert.Equal([999], far);
        Assert.False(isFarTruncated);
    }

    /// <summary>
    ///     Proves that a glyph's own text classifies it as an explicit space or a combining mark, and that ligatures,
    ///     empty text, and unmapped glyphs are neither.
    /// </summary>
    [Fact]
    public void LayoutGlyph_Create_TextClasses_SpacesAndMarks()
    {
        // Act / Assert: classification by the glyph's own text
        Assert.True(TestGlyphs.At(" ", 0, 0, 0).IsWhitespace);
        Assert.True(TestGlyphs.At("\u00A0", 0, 0, 0).IsWhitespace);
        Assert.True(TestGlyphs.At("\u0301", 0, 0, 0).IsCombiningMark);
        Assert.False(TestGlyphs.At("fi", 0, 0, 0).IsWhitespace);
        Assert.False(TestGlyphs.At("fi", 0, 0, 0).IsCombiningMark);
        Assert.False(TestGlyphs.At(string.Empty, 0, 0, 0).IsWhitespace);
        Assert.False(TestGlyphs.At(null, 0, 0, 0).IsCombiningMark);
    }

    /// <summary>
    ///     Proves that a grid query returns the items whose boxes intersect the query box, touching edges included,
    ///     in insertion order.
    /// </summary>
    [Fact]
    public void SpatialGrid_Query_OverlappingBoxes_InsertionOrder()
    {
        // Arrange: four boxes, the third touching the query box and the last outside it
        var grid = new SpatialGrid<string>(10);
        grid.Add("b", 20, 0, 30, 10);
        grid.Add("a", 0, 0, 10, 10);
        grid.Add("touch", 40, 0, 50, 10);
        grid.Add("far", 100, 100, 110, 110);

        // Act: query a box over the first three
        var found = grid.Query(5, 5, 40, 8);

        // Assert: the intersecting items in insertion order
        Assert.Equal(["b", "a", "touch"], found);
        Assert.Equal(4, grid.Count);
    }

    /// <summary>
    ///     Proves that a query on a degenerate page with every item at one point returns at most the candidate limit,
    ///     the first items inserted, so neighbor searches stay bounded.
    /// </summary>
    [Fact]
    public void SpatialGrid_Query_AllAtOnePoint_CappedCandidates()
    {
        // Arrange: 10 000 items at the same point
        var grid = new SpatialGrid<int>(1);
        for (var index = 0; index < 10_000; index++)
        {
            grid.Add(index, 5, 5, 5.5, 5.5);
        }

        // Act: query the point with the default limit and with a limit of 3
        var found = grid.Query(5, 5, 6, 6);
        var few = grid.Query(5, 5, 6, 6, 3);

        // Assert: exactly the first items up to each limit
        Assert.Equal(Enumerable.Range(0, SpatialGrid<int>.DefaultMaxCandidates), found);
        Assert.Equal([0, 1, 2], few);
    }

    /// <summary>
    ///     Proves that an item whose box covers too many cells is still found by a query anywhere on it, and that a
    ///     query box larger than the occupied area finds sparse items.
    /// </summary>
    [Fact]
    public void SpatialGrid_Query_HugeBoxes_FoundWithBoundedCells()
    {
        // Arrange: one huge item and two small items far apart
        var grid = new SpatialGrid<string>(1);
        grid.Add("small1", 0, 0, 1, 1);
        grid.Add("huge", -1e6, -1e6, 1e6, 1e6);
        grid.Add("small2", 5000, 5000, 5001, 5001);

        // Act: a small query in the huge item, and a huge query over everything
        var small = grid.Query(300, 300, 301, 301);
        var everything = grid.Query(-1e7, -1e7, 1e7, 1e7);

        // Assert: the huge item alone, then every item in insertion order
        Assert.Equal(["huge"], small);
        Assert.Equal(["small1", "huge", "small2"], everything);
    }

    /// <summary>
    ///     Proves that when a query box is larger than the occupied area, occupied cells outside the box do not use up
    ///     the scan budget, so items inside the box are all found and the result is not reported as truncated.
    /// </summary>
    [Fact]
    public void SpatialGrid_Query_ManyOccupiedCellsOutsideBox_InRangeItemsFoundWithoutTruncation()
    {
        // Arrange: more occupied cells outside the query box than the scan budget allows, which come first in the
        // grid's row-by-row order, and three items inside it
        var grid = new SpatialGrid<string>(1);
        var outside = SpatialGrid<string>.DefaultMaxCandidates * SpatialGrid<string>.ScanBudgetFactor * 2;
        for (var index = 0; index < outside; index++)
        {
            grid.Add($"outside{index}", index, -5000, index + 0.5, -4999.5);
        }

        grid.Add("inside0", 0, 0, 0.5, 0.5);
        grid.Add("inside1", 1, 0, 1.5, 0.5);
        grid.Add("inside2", 2, 0, 2.5, 0.5);

        // Act: a query box that is larger than the occupied area, so only occupied cells are visited
        var found = grid.Query(-1000, -1000, 10, 10, out var isTruncated);

        // Assert: every item inside the box, in insertion order, and no truncation
        Assert.Equal(["inside0", "inside1", "inside2"], found);
        Assert.False(isTruncated);
    }

    /// <summary>
    ///     Proves that the grid rejects an unusable cell size and candidate limit.
    /// </summary>
    [Fact]
    public void SpatialGrid_Constructor_InvalidArguments_Throws()
    {
        // Act / Assert: zero, negative, and non-finite cell sizes, and a zero candidate limit
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpatialGrid<int>(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpatialGrid<int>(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpatialGrid<int>(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpatialGrid<int>(1).Query(0, 0, 1, 1, 0));
    }

    /// <summary>
    ///     Proves that the median of odd and even counts is the middle value or the mean of the two middle values,
    ///     that non-finite values are ignored, and that no value gives 0.
    /// </summary>
    [Fact]
    public void LayoutGeometry_Median_OddEvenAndEmpty_MiddleValue()
    {
        // Act / Assert: odd, even, with a NaN, and empty
        Assert.Equal(2, LayoutGeometry.Median([3, 1, 2]));
        Assert.Equal(2.5, LayoutGeometry.Median([4, 1, 3, 2]));
        Assert.Equal(2, LayoutGeometry.Median([3, double.NaN, 1, 2]));
        Assert.Equal(0, LayoutGeometry.Median([]));
    }

    /// <summary>
    ///     Proves that the weighted mode rounds values to 0.1, sums their weights, prefers the smaller value on a tie,
    ///     and ignores unusable samples.
    /// </summary>
    [Fact]
    public void LayoutGeometry_WeightedMode_RoundedValues_HeaviestOrSmallest()
    {
        // Act / Assert: rounding merges 10.04 and 9.96; equal weights pick the smaller value
        Assert.Equal(10, LayoutGeometry.WeightedMode([(10.04, 1), (9.96, 1), (12, 1.5)]));
        Assert.Equal(10, LayoutGeometry.WeightedMode([(12, 1), (10, 1)]));
        Assert.Equal(12, LayoutGeometry.WeightedMode([(12, 1), (10, 0), (double.NaN, 5), (8, double.NaN)]));
        Assert.Equal(0, LayoutGeometry.WeightedMode([]));
    }

    /// <summary>
    ///     Proves that the body size of a set of blocks is the letter-weighted mode of the visible letters: hidden
    ///     filler of another size does not count, in any block order and for a lazy sequence.
    /// </summary>
    [Fact]
    public void LayoutGeometry_BodySize_HiddenFiller_VisibleLettersDecide()
    {
        // Arrange: the blocks of a page with 12 point visible lines and 4 point hidden filler
        using var document = HiddenFillerPage.Open();
        var blocks = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages).Blocks;

        // Act / Assert: the mode ignores the filler, whatever the order, and takes a sequence that is not a list
        Assert.Equal(12, LayoutGeometry.BodySize(blocks));
        Assert.Equal(12, LayoutGeometry.BodySize(blocks.Reverse()));
        Assert.Equal(12, LayoutGeometry.BodySize(blocks.Where(_ => true)));
        Assert.Equal(12, LayoutGeometry.BodySize(blocks.Where(block => !block.IsHidden)));
    }

    /// <summary>
    ///     Proves the fallback of the body size: only hidden letters give the mode of all letters, no block gives 0,
    ///     and a null sequence is refused.
    /// </summary>
    [Fact]
    public void LayoutGeometry_BodySize_NothingVisible_AllLettersOrZero()
    {
        // Arrange: the hidden blocks of a page with filler only
        using var document = HiddenFillerPage.Open(visible: false);
        var blocks = Assert.Single(PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken).Pages).Blocks;

        // Act / Assert: all letters when none is visible, 0 without blocks, an exception for null
        Assert.Equal(4, LayoutGeometry.BodySize(blocks));
        Assert.Equal(0, LayoutGeometry.BodySize([]));
        Assert.Throws<ArgumentNullException>(() => LayoutGeometry.BodySize(null!));
    }

    /// <summary>
    ///     Proves that the two-means split separates two clusters exactly and that fewer than two values give the single
    ///     value (or 0) for both means.
    /// </summary>
    [Fact]
    public void LayoutGeometry_TwoMeans_TwoClusters_ClusterMeans()
    {
        // Act: split small and large gaps, one value, and none
        var (low, high) = LayoutGeometry.TwoMeans([0.1, 0.62, 0.12, 0.08, 0.6]);
        var single = LayoutGeometry.TwoMeans([0.3]);
        var none = LayoutGeometry.TwoMeans([]);

        // Assert: the means of each cluster
        Assert.Equal(0.1, low, 9);
        Assert.Equal(0.61, high, 9);
        Assert.Equal((0.3, 0.3), single);
        Assert.Equal((0.0, 0.0), none);
    }

    /// <summary>
    ///     Proves the interval overlap, the union of display rectangles, and the option checks.
    /// </summary>
    [Fact]
    public void LayoutGeometry_OverlapAndUnion_IntervalsAndRectangles()
    {
        // Act / Assert: overlapping, touching, and disjoint intervals
        Assert.Equal(5, LayoutGeometry.Overlap(0, 10, 5, 20));
        Assert.Equal(0, LayoutGeometry.Overlap(0, 10, 10, 20));
        Assert.Equal(0, LayoutGeometry.Overlap(0, 10, 15, 20));

        // Act / Assert: the union of two rectangles, and of none
        var union = LayoutGeometry.Union([new PdfDisplayRectangle(10, 20, 5, 5), new PdfDisplayRectangle(0, 30, 2, 10)]);
        Assert.Equal(new PdfDisplayRectangle(0, 20, 15, 20), union);
        Assert.Equal(new PdfDisplayRectangle(0, 0, 0, 0), LayoutGeometry.Union([]));

        // Act / Assert: option checks report the option name
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => LayoutGeometry.RequirePositive(0, "Ratio"));
        Assert.Equal("Ratio", error.ParamName);
        LayoutGeometry.RequirePositive(0.5, "Ratio");
    }

    /// <summary>
    ///     Proves that font statistics give the dominant font name and size, the mean size, and the bold and italic
    ///     ratios of the visible glyphs, counting spaces only when there is nothing else.
    /// </summary>
    [Fact]
    public void PdfFontStatistics_From_MixedGlyphs_DominantValues()
    {
        // Arrange: three Helvetica 10-point glyphs (one bold), one italic Times 14-point glyph, and a Courier space
        LayoutGlyph[] glyphs =
        [
            TestGlyphs.At("a", 0, 0, 0, 10, fontName: "Helvetica"),
            TestGlyphs.At("b", 5, 0, 1, 10, fontName: "Helvetica", isBold: true),
            TestGlyphs.At("c", 10, 0, 2, 10, fontName: "Helvetica"),
            TestGlyphs.At("d", 15, 0, 3, 14, fontName: "Times", isItalic: true),
            TestGlyphs.At(" ", 20, 0, 4, 20, fontName: "Courier"),
        ];

        // Act: compute the statistics, of spaces only, and of nothing
        var statistics = PdfFontStatistics.From(glyphs);
        var spaces = PdfFontStatistics.From([glyphs[4]]);
        var empty = PdfFontStatistics.From([]);

        // Assert: the dominant values and ratios
        Assert.Equal(new PdfFontStatistics("Helvetica", 10, 11, 0.25, 0.25, 4), statistics);
        Assert.False(statistics.IsBold);
        Assert.False(statistics.IsItalic);
        Assert.Equal(("Courier", 20.0, 1), (spaces.FontName, spaces.FontSize, spaces.LetterCount));
        Assert.Same(PdfFontStatistics.Empty, empty);
    }

    /// <summary>
    ///     Proves that the monospace ratio of font statistics is the fraction of counted glyphs in a monospace font,
    ///     that more than half makes the group monospace, and that statistics built without the ratio have none.
    /// </summary>
    [Fact]
    public void PdfFontStatistics_From_MonospaceGlyphs_RatioAndFlag()
    {
        // Arrange: three monospace glyphs and one proportional glyph, and a monospace space that is not counted
        var mono = (string text, double u0, int index) => LayoutGlyph.Create(text, TextFrame.Horizontal, u0, -8, u0 + 5, 2, 0, 10, index, fontName: "Courier", isMonospace: true);
        LayoutGlyph[] glyphs =
        [
            mono("a", 0, 0),
            mono("b", 5, 1),
            mono("c", 10, 2),
            TestGlyphs.At("d", 15, 0, 3, 10),
            mono(" ", 20, 4),
        ];

        // Act: compute the statistics of the group, of the proportional glyph, and of a positional record without the ratio
        var statistics = PdfFontStatistics.From(glyphs);
        var proportional = PdfFontStatistics.From([glyphs[3]]);
        var positional = new PdfFontStatistics("Helvetica", 10, 10, 0, 0, 4);

        // Assert: three of four counted glyphs are monospace
        Assert.Equal(0.75, statistics.MonospaceRatio);
        Assert.True(statistics.IsMonospace);
        Assert.Equal(0.0, proportional.MonospaceRatio);
        Assert.False(proportional.IsMonospace);
        Assert.Equal((0.0, false), (positional.MonospaceRatio, positional.IsMonospace));
        Assert.Equal(positional with { MonospaceRatio = 0.0 }, positional);
        Assert.NotEqual(positional with { MonospaceRatio = 1.0 }, positional);
    }

    /// <summary>
    ///     Proves that a font is monospace when its descriptor has the fixed-pitch flag, when it is a Courier standard
    ///     font, or when its name has a monospace mark (without subset tag and spaces, and not for a Monotype name),
    ///     and that Helvetica and a plain unflagged name are not.
    /// </summary>
    [Fact]
    public void LayoutGlyph_IsMonospaceFont_DescriptorStandardAndName_DecidesMonospace()
    {
        // Arrange: a font with a fixed-pitch descriptor under a plain name, and the same descriptor without the flag
        var flagged = RawFontGlyphs(PlainFont, "code", (6, Descriptor(33)));
        var unflagged = RawFontGlyphs(PlainFont, "code", (6, Descriptor(32)));

        // Act / Assert: the fixed-pitch flag decides
        Assert.True(flagged[0].IsMonospace);
        Assert.False(unflagged[0].IsMonospace);

        // Act / Assert: the Courier standard fonts and the name marks decide, a subset tag does not matter, Monotype does not count as Mono
        Assert.True(RawFontGlyphs(NamedFont("Courier-BoldOblique"), "code")[0].IsMonospace);
        Assert.True(RawFontGlyphs(NamedFont("ABCDEF+Consolas-Bold"), "code")[0].IsMonospace);
        Assert.True(RawFontGlyphs(NamedFont("Lucida Console"), "code")[0].IsMonospace);
        Assert.True(RawFontGlyphs(NamedFont("DejaVuSansMono"), "code")[0].IsMonospace);
        Assert.False(RawFontGlyphs(NamedFont("MonotypeSorts"), "code")[0].IsMonospace);
        Assert.False(RawFontGlyphs(NamedFont("Helvetica"), "code")[0].IsMonospace);
        Assert.False(RawFontGlyphs(NamedFont("Plain"), "code")[0].IsMonospace);
        Assert.Throws<ArgumentNullException>(() => LayoutGlyph.IsMonospaceFont(null!));
    }

    /// <summary>
    ///     Proves that the width test promotes a font that nothing else marks as monospace only when its letters on
    ///     the page number at least 16, have at least 5 distinct characters, include narrow and wide characters, and
    ///     all advance by the same width within 2 percent.
    /// </summary>
    [Fact]
    public void LayoutGlyph_Project_UniformWidthFont_PromotedOnlyWithEvidence()
    {
        // Arrange: a font with 600-unit advances for every character, and one whose "m" is 8 percent wider
        var uniform = UniformFont(null);
        var uneven = UniformFont(650);
        const string Evidence = "Hello, I will mix wide items here";

        // Act: project the evidence text and the texts that lack one piece of the evidence
        var promoted = RawFontGlyphs(uniform, Evidence);
        var proportional = RawFontGlyphs(NamedFont("Helvetica"), Evidence);
        var unevenWidths = RawFontGlyphs(uneven, Evidence);
        var tooFewLetters = RawFontGlyphs(uniform, "Hi, mix");
        var noNarrow = RawFontGlyphs(uniform, "mow wow mom now ewe wom");
        var noWide = RawFontGlyphs(uniform, "illicit tilt lift lint");

        // Assert: only the uniform font with the evidence is monospace, its letters all and its spaces too
        Assert.All(promoted, glyph => Assert.True(glyph.IsMonospace));
        Assert.All(proportional, glyph => Assert.False(glyph.IsMonospace));
        Assert.All(unevenWidths, glyph => Assert.False(glyph.IsMonospace));
        Assert.All(tooFewLetters, glyph => Assert.False(glyph.IsMonospace));
        Assert.All(noNarrow, glyph => Assert.False(glyph.IsMonospace));
        Assert.All(noWide, glyph => Assert.False(glyph.IsMonospace));
    }

    /// <summary>
    ///     The font object of a font with an unknown name (<c>/Plain</c>) that refers to a font descriptor (object 6).
    /// </summary>
    private const string PlainFont =
        "<< /Type /Font /Subtype /Type1 /BaseFont /Plain /Encoding /WinAnsiEncoding /FontDescriptor 6 0 R >>";

    /// <summary>
    ///     Builds the font descriptor object of the plain font with the given flags.
    /// </summary>
    /// <param name="flags">The descriptor flags (32 is a nonsymbolic font, 33 adds the fixed-pitch bit).</param>
    /// <returns>The descriptor object.</returns>
    private static string Descriptor(int flags) =>
        $"<< /Type /FontDescriptor /FontName /Plain /Flags {flags} /FontBBox [0 -200 600 800] /ItalicAngle 0 /Ascent 800 /Descent -200 /CapHeight 700 /StemV 80 >>";

    /// <summary>
    ///     Builds a Type 1 font object with a name and no descriptor.
    /// </summary>
    /// <param name="name">The base font name.</param>
    /// <returns>The font object.</returns>
    private static string NamedFont(string name) =>
        $"<< /Type /Font /Subtype /Type1 /BaseFont /{name.Replace(" ", "#20", StringComparison.Ordinal)} /Encoding /WinAnsiEncoding >>";

    /// <summary>
    ///     Builds a Type 1 font object whose characters 32 to 126 advance 600 units, except the letter <c>m</c>
    ///     when a width is given.
    /// </summary>
    /// <param name="widthOfM">The width of <c>m</c> in units, or null for 600.</param>
    /// <returns>The font object.</returns>
    private static string UniformFont(int? widthOfM) =>
        "<< /Type /Font /Subtype /Type1 /BaseFont /UniformFace /Encoding /WinAnsiEncoding /FirstChar 32 /LastChar 126 /Widths [" +
        string.Join(' ', Enumerable.Range(32, 95).Select(code => code == 'm' ? (widthOfM ?? 600) : 600)) + "] >>";

    /// <summary>
    ///     Builds a one-line page with a font as <c>/F1</c> and returns its glyphs.
    /// </summary>
    /// <param name="font">The font object (object 5).</param>
    /// <param name="text">The text to show; plain characters only.</param>
    /// <param name="extra">Further objects by number.</param>
    /// <returns>The glyphs in content order.</returns>
    private static IReadOnlyList<LayoutGlyph> RawFontGlyphs(string font, string text, params (int Number, string Body)[] extra)
    {
        var objects = new Dictionary<int, string> { [5] = font };
        foreach (var (number, body) in extra)
        {
            objects[number] = body;
        }

        using var document = RawPdfFile.Open($"BT /F1 10 Tf 72 700 Td ({text}) Tj ET", RawPdfFile.HelveticaResources, objects);
        return LayoutTestDocuments.Glyphs(document);
    }

    /// <summary>
    ///     Proves that a cancelled token stops the projection of letters: a token that is already cancelled throws
    ///     before any work, a token cancelled while the letters are read throws at the next check (every 1,024
    ///     letters) long before the last letter is read, and a token that is not cancelled projects every letter.
    /// </summary>
    [Fact]
    public void LayoutGlyph_Project_CancelledToken_ThrowsOperationCanceled()
    {
        // Arrange: 3,000 letters (60 lines of 50), a cancelled token, and a list that cancels at its 1,500th letter
        var line = string.Concat(Enumerable.Repeat("abcdefghij", 5));
        using var document = LayoutTestDocuments.Build(content => content
            .TextLines(PdfStandardFont.Helvetica, 8, 40, 780, 11, [.. Enumerable.Repeat(line, 60)]));
        var page = document.Pages[0];
        var letters = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Letters;
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        using var source = new CancellationTokenSource();
        var cancelOnRead = new CancelOnReadList<PdfLetter>(letters, source, 1_500);

        // Act / Assert: the cancelled token throws, and the token cancelled mid-loop throws at the next check
        Assert.Equal(3_000, letters.Count);
        Assert.ThrowsAny<OperationCanceledException>(() => LayoutGlyph.Project(page, letters, 1.0, cancelled.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => LayoutGlyph.Project(page, cancelOnRead, 1.0, source.Token));

        // Assert: the loop stopped at the first check after the cancellation (letter 2,048), not at the end
        Assert.InRange(cancelOnRead.Reads, 1_500, 2_048);

        // Assert: a token that is not cancelled projects every letter
        Assert.Equal(3_000, LayoutGlyph.Project(page, letters, 1.0, TestContext.Current.CancellationToken).Count);
    }

    /// <summary>
    ///     Proves that the polling sort sorts like a plain sort, polls the token during the sort and throws the
    ///     cancellation itself rather than the exception the list wraps it in, and that the loop poll checks the
    ///     token only at every 256th step.
    /// </summary>
    [Fact]
    public void LayoutGeometry_SortPolling_CancelledWhileSorting_ThrowsOperationCanceled()
    {
        // Arrange: 5,000 numbers in descending order, and a token cancelled by the 100th comparison
        var descending = Enumerable.Range(0, 5_000).Reverse().ToList();
        using var source = new CancellationTokenSource();
        var comparisons = 0;

        // Act / Assert: the sort throws the cancellation soon after the token is cancelled
        Assert.Throws<OperationCanceledException>(() => LayoutGeometry.SortPolling(
            descending,
            (first, second) =>
            {
                if (++comparisons == 100)
                {
                    source.Cancel();
                }

                return first.CompareTo(second);
            },
            source.Token));
        Assert.InRange(comparisons, 100, 1_100);

        // Act: sort with a token that is not cancelled
        LayoutGeometry.SortPolling(descending, (first, second) => first.CompareTo(second), TestContext.Current.CancellationToken);

        // Assert: the list is in ascending order
        Assert.Equal(Enumerable.Range(0, 5_000), descending);

        // Assert: the loop poll checks at step 0 and every 256th step only
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Assert.Throws<OperationCanceledException>(() => LayoutGeometry.Poll(0, cancelled.Token));
        Assert.Throws<OperationCanceledException>(() => LayoutGeometry.Poll(256, cancelled.Token));
        LayoutGeometry.Poll(1, cancelled.Token);
    }
}
