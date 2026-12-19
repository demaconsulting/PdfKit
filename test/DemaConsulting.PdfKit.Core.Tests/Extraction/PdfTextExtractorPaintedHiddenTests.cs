using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests of the heuristic hidden text reasons of the PdfTextExtractor unit:
///     <see cref="PdfHiddenReasons.SameColorAsBackground"/>, <see cref="PdfHiddenReasons.Occluded"/>,
///     <see cref="PdfHiddenReasons.SoftMasked"/>, <see cref="PdfHiddenReasons.BelowMinimumSize"/>,
///     <see cref="PdfTextExtractionOptions.MinimumVisibleFontSize"/>, and <see cref="PdfLetter.VisibleFraction"/>.
/// </summary>
/// <remarks>
///     Each test opens a hand-written one-page document (<see cref="OptionalContentTestFile"/>; 612 by 792 points, the
///     test font as <c>/F1</c>, a one-sample image <c>/Im0</c> and an image with a soft mask <c>/ImM</c>). The test font
///     is 500 units wide per code with a descent and ascent of −200 and 800, so a 10-point glyph shown at (72, 700) has
///     the box from (72, 698) to (77, 708).
/// </remarks>
public class PdfTextExtractorPaintedHiddenTests
{
    /// <summary>
    ///     The text that shows one glyph, a, at (72, 700) in 10 points.
    /// </summary>
    private const string ShowA = "BT /F1 10 Tf 72 700 Td (a) Tj ET";

    /// <summary>
    ///     The resources of the test documents: the standard ones, two images, a soft mask group, and graphics states.
    /// </summary>
    private const string Resources =
        OptionalContentTestFile.StandardResources +
        " /XObject << /Im0 12 0 R /ImM 13 0 R /Fm 15 0 R /Tx 16 0 R >>" +
        " /ExtGState << /Half << /ca 0.5 >> /Mask << /SMask << /Type /Mask /S /Alpha /G 14 0 R >> >> /None << /SMask /None >> /Mul << /BM /Multiply >> >>" +
        " /ColorSpace << /Idx [/Indexed /DeviceRGB 1 <000000FFFFFF>] /Cal [/CalGray << /WhitePoint [0.95 1 1.09] >>] /Spot [/Separation /Gold /DeviceCMYK << /FunctionType 2 /Domain [0 1] /N 1 /C0 [0 0 0 0] /C1 [0 0.2 0.8 0] >>] >>";

    /// <summary>
    ///     Proves that text of the page's white is hidden when nothing is painted behind it (white on white), and that
    ///     text of another color or on a dark fill is not.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_WhiteOnWhitePage_FlaggedSameColor()
    {
        // Arrange: a white glyph on the unpainted page, a black one, and a white one on a black rectangle
        using var document = Open(
            "BT /F1 10 Tf 72 700 Td 1 g (a) Tj 0 g (b) Tj ET 0 g 0 600 200 50 re f BT 1 g 72 620 Td (c) Tj ET");

        // Act: extract with the default options
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: only the first glyph is hidden, for the reason SameColorAsBackground
        Assert.Equal([PdfHiddenReasons.SameColorAsBackground, PdfHiddenReasons.None, PdfHiddenReasons.None], text.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal(1, text.Statistics.HiddenGlyphCount);
        Assert.Equal(1, text.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.SameColorAsBackground]);
    }

    /// <summary>
    ///     Proves that text of the color of the opaque fill behind it is hidden, using the newest fill that covers the
    ///     glyph, and that a fill that only covers part of the glyph, a curved shape, a translucent fill, an image, and a
    ///     stroke leave the background unknown.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_OverFills_SameColorOnlyOverACoveringOpaqueRectangle()
    {
        // Arrange: black glyphs on a black rectangle (covers the glyph), a white one after a white rectangle painted over
        // the black one, and black glyphs on a rectangle that covers the left 40 percent of the glyph (the page's white is
        // the larger share), on an oval, on a half transparent fill, on an image, and under a stroked line (ignored)
        using var document = Open(
            "0 g 50 650 100 100 re f BT /F1 10 Tf 72 700 Td (a) Tj ET " +
            "1 g 60 690 40 40 re f BT 1 g 72 700 Td /F1 10 Tf (b) Tj ET " +
            "0 g 200 650 20 100 re f BT /F1 10 Tf 0 g 218 700 Td (c) Tj ET " +
            "0 g 300 650 m 300 750 400 750 400 650 c f BT /F1 10 Tf 330 700 Td (d) Tj ET " +
            "q /Half gs 0 g 100 400 100 100 re f Q BT /F1 10 Tf 0 g 120 450 Td (e) Tj ET " +
            "q 100 0 0 100 300 400 cm /Im0 Do Q BT /F1 10 Tf 330 450 Td (f) Tj ET " +
            "0 g 1 w 100 300 m 300 300 l S BT /F1 10 Tf 120 300 Td (g) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: a (black on black) and b (white on the white rectangle) are the same color as their backgrounds; the
        // rest have an unknown background or are not the background's color
        Assert.Equal("abcdefg", text.Text);
        Assert.Equal(
            [true, true, false, false, false, false, false],
            text.Letters.Select(letter => (letter.HiddenReasons & PdfHiddenReasons.SameColorAsBackground) != 0).ToArray());
    }

    /// <summary>
    ///     Proves that the color match has a tolerance of 0.03 per channel, composites a constant alpha over the
    ///     background, and reduces gray, RGB, CMYK, calibrated, indexed, and separation colors.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ColorSpaces_ReducedWithTolerance()
    {
        // Arrange: glyphs in near white (0.98 and 0.96), RGB white, CMYK white, CalGray white, an indexed white, a gold
        // spot color at tint 0, an almost transparent black, and a half transparent black, all on the white page
        using var document = Open(
            "BT /F1 10 Tf 72 700 Td 0.98 g (a) Tj 0.96 g (b) Tj 1 1 1 rg (c) Tj 0 0 0 0 k (d) Tj /Cal cs 1 sc (e) Tj " +
            "/Idx cs 1 sc (f) Tj /Spot cs 0 sc (g) Tj /Half gs 0 g (h) Tj /Idx cs 1 sc (i) Tj ET " +
            "BT /F1 10 Tf 72 600 Td /Half gs 0 g (j) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: a, c, d, e, f, i match white (a: 0.02 away); b is 0.04 away; the gold spot color at tint 0 (no ink) is
        // white through its tint transform; half transparent black over white is mid gray (h, j)
        Assert.Equal(
            [true, false, true, true, true, true, true, false, true, false],
            text.Letters.Select(letter => (letter.HiddenReasons & PdfHiddenReasons.SameColorAsBackground) != 0).ToArray());
    }

    /// <summary>
    ///     Proves that text that only strokes uses the stroke color, and that text that fills and strokes needs both
    ///     colors to match.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_StrokeModes_UsePaintedChannels()
    {
        // Arrange: white stroke only with a black fill set, white fill and stroke, white stroke over black fill, and the
        // reverse (black stroke only with a white fill set), all on the white page
        using var document = Open(
            "BT /F1 10 Tf 72 700 Td 0 g 1 G 1 Tr (a) Tj 1 g 2 Tr (b) Tj 0 g (c) Tj 1 Tr 0 G 1 g (d) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: a (stroke white) and b (fill and stroke white) match; c (black fill) and d (black stroke) do not
        Assert.Equal(
            [true, true, false, false],
            text.Letters.Select(letter => (letter.HiddenReasons & PdfHiddenReasons.SameColorAsBackground) != 0).ToArray());
    }

    /// <summary>
    ///     Proves that a later opaque rectangle that contains the glyph box occludes it, and that a rectangle that does
    ///     not cover the whole box, one painted before, and one that is not opaque do not.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_LaterRectangle_OccludesOnlyWhenOpaqueAndCovering()
    {
        // Arrange: a covered by a later rectangle; b by one that covers half of it; c is on a rectangle painted
        // before it; d is under a half transparent rectangle; e is under a Multiply blend rectangle; f is under a
        // rotated rectangle; g is under a rectangle with a soft mask
        using var document = Open(
            "BT /F1 10 Tf 72 700 Td (a) Tj ET 0.5 g 60 690 40 30 re f " +
            "0 g BT /F1 10 Tf 172 700 Td (b) Tj ET 0.5 g 170 690 4 30 re f " +
            "0.5 g 260 690 40 30 re f 0 g BT /F1 10 Tf 272 700 Td (c) Tj ET " +
            "BT /F1 10 Tf 72 600 Td (d) Tj ET q /Half gs 0.5 g 60 590 40 30 re f Q " +
            "BT /F1 10 Tf 172 600 Td (e) Tj ET q /Mul gs 0.5 g 160 590 40 30 re f Q " +
            "BT /F1 10 Tf 72 500 Td (f) Tj ET q 0.7 0.7 -0.7 0.7 100 450 cm 0.5 g 0 0 80 80 re f Q " +
            "BT /F1 10 Tf 272 500 Td (g) Tj ET q /Mask gs 0.5 g 260 490 40 30 re f Q");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: only a is occluded; the count and the reason breakdown include it
        Assert.Equal(
            [true, false, false, false, false, false, false],
            text.Letters.Select(letter => (letter.HiddenReasons & PdfHiddenReasons.Occluded) != 0).ToArray());
        Assert.Equal(1, text.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.Occluded]);
        Assert.Equal(1, text.Statistics.HiddenGlyphCount);
    }

    /// <summary>
    ///     Proves that the rectangle of a later fill counts only within rectangular clips: a rectangular clip that cuts
    ///     the fill short does not cover the glyph, and a curved clip makes the fill's region unknown.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_LaterRectangleInClip_RegionIsTheClipBounds()
    {
        // Arrange: a, covered by a rectangle inside a rectangular clip that contains the glyph; b, under a rectangle whose
        // clip cuts the glyph in half; c, under a rectangle clipped by an oval
        using var document = Open(
            "BT /F1 10 Tf 72 700 Td (a) Tj ET q 60 690 40 30 re W n 0.5 g 0 0 612 792 re f Q " +
            "BT /F1 10 Tf 172 700 Td (b) Tj ET q 175 690 40 30 re W n 0.5 g 0 0 612 792 re f Q " +
            "BT /F1 10 Tf 272 700 Td (c) Tj ET q 250 650 m 250 750 350 750 350 650 c h W n 0.5 g 0 0 612 792 re f Q " +
            "BT /F1 10 Tf 372 700 Td (d) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: only a is occluded (the clip is restored by Q, so d is untouched)
        Assert.Equal(
            [true, false, false, false],
            text.Letters.Select(letter => (letter.HiddenReasons & PdfHiddenReasons.Occluded) != 0).ToArray());
    }

    /// <summary>
    ///     Proves that a rectangle drawn as lines (three lines and a close, or four lines back to the start) occludes
    ///     like one drawn with <c>re</c>, and that a triangle, a trapezoid, and a path of two rectangles do not.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_LaterRectangleFromLines_OccludesOtherShapesDoNot()
    {
        // Arrange: glyphs a and b under rectangles drawn as lines; c under a triangle; d under a trapezoid; e under a path
        // of two rectangles whose union is not one rectangle
        using var document = Open(
            "BT /F1 10 Tf 72 700 Td (a) Tj ET 0.5 g 60 690 m 100 690 l 100 720 l 60 720 l h f " +
            "BT /F1 10 Tf 172 700 Td (b) Tj ET 0.5 g 160 690 m 200 690 l 200 720 l 160 720 l 160 690 l f " +
            "BT /F1 10 Tf 272 700 Td (c) Tj ET 0.5 g 260 690 m 300 690 l 260 730 l h f " +
            "BT /F1 10 Tf 372 700 Td (d) Tj ET 0.5 g 360 690 m 400 690 l 390 720 l 370 720 l h f " +
            "BT /F1 10 Tf 472 700 Td (e) Tj ET 0.5 g 460 690 20 30 re 500 690 10 30 re f");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: only a and b are occluded
        Assert.Equal(
            [true, true, false, false, false],
            text.Letters.Select(letter => (letter.HiddenReasons & PdfHiddenReasons.Occluded) != 0).ToArray());
    }

    /// <summary>
    ///     Proves that a later opaque image occludes the glyph under its bounds, and that an image with a soft mask or
    ///     a stencil does not.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_LaterImage_OccludesOnlyWhenOpaque()
    {
        // Arrange: a under an opaque image; b under an image with a soft mask
        using var document = Open(
            "BT /F1 10 Tf 72 700 Td (a) Tj ET q 100 0 0 100 50 650 cm /Im0 Do Q " +
            "BT /F1 10 Tf 272 700 Td (b) Tj ET q 100 0 0 100 250 650 cm /ImM Do Q");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: only a is occluded
        Assert.Equal([true, false], text.Letters.Select(letter => (letter.HiddenReasons & PdfHiddenReasons.Occluded) != 0).ToArray());
    }

    /// <summary>
    ///     Proves that Exclude takes the occluded letters out of the letters and the plain text, keeps the text of the
    ///     others, still counts them, and keeps the replacement text of a span that has a visible letter.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ExcludeWithOccludedText_LettersAndTextRebuilt()
    {
        // Arrange: visible text, text covered later, a span with replacement text whose letters are all covered, and one
        // whose letters are partly covered; the text after the rectangles is black on the white page
        using var document = Open(
            "BT /F1 10 Tf 72 700 Td (ab) Tj ET " +
            "BT /F1 10 Tf 72 600 Td /Span <</ActualText (xx)>> BDC (cd) Tj EMC ET " +
            "BT /F1 10 Tf 72 500 Td /Span <</ActualText (yy)>> BDC (ef) Tj EMC ET " +
            "1 g 60 590 40 30 re f 1 g 60 690 18 30 re f 1 g 70 490 8 30 re f 0 g BT /F1 10 Tf 72 400 Td (z) Tj ET");

        // Act: extract with all three handlings
        var included = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var marked = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark }, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);

        // Assert: a (covered up to x 78), c, d (covered by the second rectangle), and e (covered up to x 78) are
        // occluded; b and f stick out of their rectangles; included keeps everything
        Assert.Equal("a b x x y y z", string.Join(' ', included.Text.AsEnumerable()));
        Assert.Equal(7, included.Letters.Count);
        Assert.Equal(["a", "c", "d", "e"], included.Letters.Where(letter => (letter.HiddenReasons & PdfHiddenReasons.Occluded) != 0).Select(letter => letter.Text));
        Assert.Equal(included.Text, marked.Text);
        Assert.Equal(4, marked.Statistics.HiddenGlyphCount);

        // Assert: excluded drops those letters and the replacement of the span whose letters are all gone, but keeps the
        // replacement of the span that still has a letter
        Assert.Equal("b y y z", string.Join(' ', excluded.Text.AsEnumerable()));
        Assert.Equal("bfz", string.Concat(excluded.Letters.Select(letter => letter.Text)));
        Assert.Equal(4, excluded.Statistics.HiddenGlyphCount);
        Assert.Equal(4, excluded.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.Occluded]);
        var issue = Assert.Single(excluded.Issues);
        Assert.Equal(PdfIssueKind.HiddenText, issue.Kind);
        Assert.Equal("page 1 contains 4 hidden characters (covered by later content: 4); they were excluded", issue.Message);
    }

    /// <summary>
    ///     Proves that a result read before the later content ran does not report the glyph as occluded, and that
    ///     reading it again afterwards does.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_GetResult_BeforeAndAfterCoveringContent_SnapshotsDiffer()
    {
        // Arrange: a glyph and a later rectangle that covers it, run in two steps through the operation list API
        using var document = Open(ShowA + " 1 g 60 690 40 30 re f");
        var page = document.Pages[0];
        var extractor = new PdfTextExtractor(page);

        // Act: run the page and read the result twice, the first time as a snapshot of the empty extractor
        var before = extractor.GetResult();
        new PdfContentInterpreter(extractor).Run(page, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        var after = extractor.GetResult();
        var again = extractor.GetResult();

        // Assert: reading is repeatable and does not change the recorded letters
        Assert.Empty(before.Letters);
        Assert.Equal(PdfHiddenReasons.Occluded, Assert.Single(after.Letters).HiddenReasons);
        Assert.Equal(PdfHiddenReasons.Occluded, Assert.Single(again.Letters).HiddenReasons);
        Assert.Equal(1, after.Statistics.HiddenGlyphCount);
        Assert.Equal(1, again.Statistics.HiddenGlyphCount);
    }

    /// <summary>
    ///     Proves that fills inside a form drawn with a constant alpha below 1, a soft mask, or a blend mode are not
    ///     opaque, so that they neither occlude nor serve as a known background.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_FillInTranslucentGroup_NotOpaque()
    {
        // Arrange: a form that fills a black rectangle at (60, 690); a glyph a under it drawn with alpha 0.5; a glyph b under
        // the form drawn opaque and moved down; and a white glyph c over the half transparent one
        using var document = Open(
            "BT /F1 10 Tf 72 700 Td (a) Tj ET q /Half gs /Fm Do Q BT /F1 10 Tf 72 600 Td (b) Tj ET " +
            "q 1 0 0 1 0 -100 cm /Fm Do Q BT /F1 10 Tf 72 700 Td 1 g (c) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: a is under the translucent group (not occluded), b under the opaque form, and the white glyph over the
        // translucent group has an unknown background
        Assert.Equal(
            [false, true, false],
            text.Letters.Select(letter => (letter.HiddenReasons & PdfHiddenReasons.Occluded) != 0).ToArray());
        Assert.Equal(PdfHiddenReasons.None, text.Letters[2].HiddenReasons & PdfHiddenReasons.SameColorAsBackground);
    }

    /// <summary>
    ///     Proves that text painted with a soft mask in effect is flagged as undetermined (not hidden), and text drawn
    ///     after the mask is cleared is not.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_SoftMask_FlagsUndetermined()
    {
        // Arrange: glyphs without a mask, with a mask, in a saved state with a mask, and after it is restored
        using var document = Open(
            "q BT /F1 10 Tf 72 700 Td (a) Tj /Mask gs (b) Tj ET Q q /Mask gs BT /F1 10 Tf 72 600 Td (c) Tj ET Q BT /F1 10 Tf 72 500 Td (d) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: b and c are soft masked, a and d are not; the masked ones are undetermined, not hidden
        Assert.Equal(
            [false, true, true, false],
            text.Letters.Select(letter => (letter.HiddenReasons & PdfHiddenReasons.SoftMasked) != 0).ToArray());
        Assert.Equal(0, text.Statistics.HiddenGlyphCount);
        Assert.Equal(2, text.Statistics.UndeterminedGlyphCount);
        Assert.False(text.Letters[1].IsHidden);
        Assert.False(text.Letters[2].IsHidden);
    }

    /// <summary>
    ///     Proves that text drawn inside a transparency group form that was itself drawn with a soft mask is flagged as
    ///     soft masked, although the group starts without one.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_FormDrawnWithSoftMask_TextInsideIsSoftMasked()
    {
        // Arrange: a transparency group form with a glyph, drawn with the soft mask and without it
        using var document = Open("/Mask gs /Tx Do /None gs /Tx Do");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the first drawing is soft masked (undetermined, not hidden), the second is not
        Assert.Equal(
            [true, false],
            text.Letters.Select(letter => (letter.HiddenReasons & PdfHiddenReasons.SoftMasked) != 0).ToArray());
        Assert.False(text.Letters[0].IsHidden);
    }

    /// <summary>
    ///     Proves that glyphs smaller than the minimum visible font size are flagged below the minimum size, that a
    ///     zero size is a zero size rather than below the minimum, that the size on the page counts, and that the
    ///     option moves the threshold or turns it off.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_SmallText_BelowMinimumSizeByThreshold()
    {
        // Arrange: glyphs of 0.5 and 0.99 points, exactly 1 point, 0.5 points by a scaled text matrix, and zero size
        using var document = Open(
            "BT /F1 0.5 Tf 72 700 Td (a) Tj /F1 0.99 Tf (b) Tj /F1 1 Tf (c) Tj 0.5 0 0 0.5 72 600 Tm (d) Tj /F1 0 Tf (e) Tj ET");

        // Act: extract with the default threshold, a higher one, and none
        var byDefault = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var higher = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { MinimumVisibleFontSize = 1.5 }, TestContext.Current.CancellationToken);
        var off = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { MinimumVisibleFontSize = 0 }, TestContext.Current.CancellationToken);

        // Assert: the default flags a, b, and d (below 1 point); c is exactly 1; e is zero sized
        Assert.Equal(
            [PdfHiddenReasons.BelowMinimumSize, PdfHiddenReasons.BelowMinimumSize, PdfHiddenReasons.None, PdfHiddenReasons.BelowMinimumSize, PdfHiddenReasons.ZeroSize],
            byDefault.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal(4, higher.Letters.Count(letter => letter.HiddenReasons == PdfHiddenReasons.BelowMinimumSize));
        Assert.Equal([PdfHiddenReasons.None, PdfHiddenReasons.None, PdfHiddenReasons.None, PdfHiddenReasons.None, PdfHiddenReasons.ZeroSize], off.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that the extractor refuses a minimum visible font size that is negative, not a number, or infinite.
    /// </summary>
    /// <param name="size">The size.</param>
    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void PdfTextExtractor_Constructor_InvalidMinimumVisibleFontSize_ThrowsArgumentOutOfRangeException(double size)
    {
        // Act / Assert: refused when the invalid size is set
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTextExtractionOptions { MinimumVisibleFontSize = size });
    }

    /// <summary>
    ///     Proves that text partly outside the crop box or the clip reports the visible fraction of its box, with
    ///     fully visible text 1 and fully hidden text 0, and that partly visible text is not hidden.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_PartlyClippedText_ReportsVisibleFraction()
    {
        // Arrange: glyph boxes of 5 by 10 inside, straddling the right crop box edge (2 of 5 inside), straddling the clip
        // edge (the box runs from 94 to 104 and the clip ends at 100: 6 of 10 inside), and outside; the crop box is 200 wide
        using var document = Open(
            "BT /F1 10 Tf 50 50 Td (a) Tj 1 0 0 1 198 50 Tm (b) Tj 1 0 0 1 300 300 Tm (c) Tj ET " +
            "q 0 0 100 100 re W n BT /F1 10 Tf 50 96 Td (d) Tj 1 0 0 1 50 50 Tm (e) Tj 1 0 0 1 150 50 Tm (f) Tj ET Q",
            pageEntries: "/CropBox [0 0 200 200]");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: a and e are fully visible, b has 2 of 5 inside the crop box, d 6 of 10 inside the clip, and c and f
        // are outside, so only they are hidden
        Assert.Equal(1.0, text.Letters[0].VisibleFraction);
        Assert.Equal(0.4, text.Letters[1].VisibleFraction, 6);
        Assert.Equal(0.0, text.Letters[2].VisibleFraction);
        Assert.Equal(0.6, text.Letters[3].VisibleFraction, 6);
        Assert.Equal(1.0, text.Letters[4].VisibleFraction);
        Assert.Equal(0.0, text.Letters[5].VisibleFraction);
        Assert.Equal([false, false, true, false, false, true], text.Letters.Select(letter => letter.IsHidden).ToArray());
    }

    /// <summary>
    ///     Proves that ordinary text and a page with a few shapes are not touched by any heuristic reason, in every
    ///     handling.
    /// </summary>
    /// <param name="handling">The hidden text handling.</param>
    [Theory]
    [InlineData(PdfHiddenTextHandling.Include)]
    [InlineData(PdfHiddenTextHandling.Mark)]
    [InlineData(PdfHiddenTextHandling.Exclude)]
    public void PdfTextExtractor_Extract_OrdinaryPage_NoHeuristicReasons(PdfHiddenTextHandling handling)
    {
        // Arrange: a shaded box with dark text over it, a table rule, a white heading on a dark band, and body text
        using var document = Open(
            "0.9 g 50 640 200 40 re f BT /F1 10 Tf 0 g 60 660 Td (title ) Tj ET 0 G 0.5 w 50 600 m 250 600 l S " +
            "0 g 50 540 200 30 re f BT /F1 10 Tf 1 g 60 550 Td (band ) Tj ET BT /F1 10 Tf 0 g 60 500 Td (body) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { HiddenText = handling }, TestContext.Current.CancellationToken);

        // Assert: nothing is hidden and the text is whole
        Assert.Equal("title band body", text.Text);
        Assert.All(text.Letters, letter => Assert.Equal(PdfHiddenReasons.None, letter.HiddenReasons));
        Assert.Equal(0, text.Statistics.HiddenGlyphCount);
        Assert.Empty(text.Issues);
    }

    /// <summary>
    ///     Proves that the work of the heuristics is bounded for a page with many fills and many glyphs: the pages are
    ///     extracted whole and the tracker's probe counter stays within its constant bound per glyph.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ManyFillsAndGlyphs_WorkStaysBounded()
    {
        // Arrange: 3,000 small gray rectangles in a grid, then 6,000 glyphs in rows over them, then a covering rectangle
        var content = new System.Text.StringBuilder();
        for (var index = 0; index < 3_000; index++)
        {
            content.Append(System.Globalization.CultureInfo.InvariantCulture, $"0.8 g {10 + ((index % 50) * 11)} {10 + ((index / 50) * 11)} 10 10 re f ");
        }

        content.Append("BT /F1 4 Tf 0 g ");
        for (var row = 0; row < 60; row++)
        {
            content.Append(System.Globalization.CultureInfo.InvariantCulture, $"1 0 0 1 12 {12 + (row * 11)} Tm ({new string('x', 100)}) Tj ");
        }

        content.Append("ET 0.9 g 0 0 612 792 re f");
        using var document = Open(content.ToString());
        var page = document.Pages[0];
        var extractor = new PdfTextExtractor(page);

        // Act: run the page and read the result
        new PdfContentInterpreter(extractor).Run(page, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        var text = extractor.GetResult();

        // Assert: every glyph was seen; the final rectangle covers them all; the probes per glyph are bounded by the
        // constant of the tracker (two lookups per glyph: the backdrop and the cover)
        Assert.Equal(6_000, text.Letters.Count);
        Assert.All(text.Letters, letter => Assert.NotEqual(PdfHiddenReasons.None, letter.HiddenReasons & PdfHiddenReasons.Occluded));
        var bound = text.Letters.Count * 2L * (PaintTracker.MaxLargeRecords + (PaintTracker.MaxQueryCells * PaintTracker.MaxProbesPerList));
        Assert.True(extractor.PaintProbes <= bound, $"{extractor.PaintProbes} probes exceed {bound}");
    }

    /// <summary>
    ///     Proves that a cover painted after the tracker's 4,096 records is missed rather than guessed, and that an
    ///     occlusion found within the records stays.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_MoreThanTheTrackedPaints_LaterCoverMissed()
    {
        // Arrange: glyph a under a rectangle within the cap, glyph b, then 4,100 small fills (past the cap), then a
        // rectangle over b
        var content = new System.Text.StringBuilder();
        content.Append("BT /F1 10 Tf 72 700 Td (a) Tj ET 0.5 g 60 690 40 40 re f BT /F1 10 Tf 0 g 300 700 Td (b) Tj ET ");
        for (var index = 0; index < 4_100; index++)
        {
            content.Append(System.Globalization.CultureInfo.InvariantCulture, $"0.8 g {10 + ((index % 60) * 10)} {10 + ((index / 60) * 10)} 1 1 re f ");
        }

        content.Append("0.5 g 280 690 60 40 re f");
        using var document = Open(content.ToString());

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: only a is occluded; the cover of b was past the cap and is missed
        Assert.Equal("ab", text.Text);
        Assert.Equal([PdfHiddenReasons.Occluded, PdfHiddenReasons.None], text.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal(1, text.Statistics.HiddenGlyphCount);
    }

    /// <summary>
    ///     Proves the documented contract of text found occluded with a text limit: it is charged against the limit as
    ///     it is read, and a covering paint after the stop at the limit is never seen.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ExcludeWithTextLimit_OccludedTextChargedAndLaterCoverNotSeen()
    {
        // Arrange: five glyphs, then a rectangle that covers them all
        using var document = Open("BT /F1 10 Tf 72 700 Td (abcde) Tj ET 0.5 g 60 690 100 40 re f");

        // Act: extract with hidden text excluded and a limit of three
        var text = PdfTextExtractor.Extract(
            document.Pages[0],
            new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude, MaxTextLength = 3 },
            TestContext.Current.CancellationToken);

        // Assert: the text stopped at the limit before the cover was seen, so the letters read are kept
        Assert.True(text.IsTruncated);
        Assert.Equal("abc", text.Text);
        Assert.Equal(0, text.Statistics.HiddenGlyphCount);
    }

    /// <summary>
    ///     Opens a one-page document with the test font, the images, the graphics states, and the color spaces.
    /// </summary>
    /// <param name="content">The page's content.</param>
    /// <param name="pageEntries">Further page entries, such as a crop box.</param>
    /// <returns>The opened document.</returns>
    private static PdfDocument Open(string content, string pageEntries = "") =>
        OptionalContentTestFile.Open(content, resources: Resources, pageEntries: pageEntries, more: AddObjects);

    /// <summary>
    ///     Adds the objects of the test documents: the images 12 and 13 (the second with a soft mask 17), the soft mask
    ///     group 14, a form that fills a black rectangle 15, and a form that shows a glyph 16.
    /// </summary>
    /// <param name="builder">The file builder.</param>
    private static void AddObjects(PdfTestFileBuilder builder) => builder
        .Stream(12, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8", [0])
        .Stream(13, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8 /SMask 17 0 R", [0])
        .Stream(14, "/Type /XObject /Subtype /Form /BBox [0 0 612 792] /Group << /S /Transparency >>", PdfTestFileBuilder.Latin1("1 g 0 0 612 792 re f"))
        .Stream(15, "/Type /XObject /Subtype /Form /BBox [0 0 612 792] /Group << /S /Transparency >>", PdfTestFileBuilder.Latin1("0 g 60 690 40 30 re f"))
        .Stream(16, "/Type /XObject /Subtype /Form /BBox [0 0 612 792] /Group << /S /Transparency >> /Resources << /Font << /F1 5 0 R >> >>", PdfTestFileBuilder.Latin1("BT /F1 10 Tf 72 700 Td (a) Tj ET"))
        .Stream(17, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8", [255]);
}
