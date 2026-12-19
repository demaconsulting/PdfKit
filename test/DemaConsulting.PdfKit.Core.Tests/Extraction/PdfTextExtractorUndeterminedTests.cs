using System.Numerics;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests of the two categories of hidden-text reasons of the PdfTextExtractor unit: definite reasons make a
///     glyph hidden, undetermined reasons (<see cref="PdfHiddenReasons.SoftMasked"/>,
///     <see cref="PdfHiddenReasons.BlendModeUnevaluated"/>, <see cref="PdfHiddenReasons.BackdropUnknown"/>) only flag
///     it: undetermined means PdfKit cannot decide from the content alone; render the page to check.
/// </summary>
/// <remarks>
///     Each test opens a hand-written one-page document (<see cref="OptionalContentTestFile"/>; 612 by 792 points, the
///     test font as <c>/F1</c>, a one-sample image <c>/Im0</c>, a soft mask <c>/Mask</c>, and a shading <c>/Sh0</c>).
///     The test font is 500 units wide per code with a descent and ascent of −200 and 800, so a 10-point glyph shown at
///     (72, 700) has the box from (72, 698) to (77, 708).
/// </remarks>
public class PdfTextExtractorUndeterminedTests
{
    /// <summary>
    ///     An opaque image that covers the glyph boxes at x 72 to 77 for y 650 to 750.
    /// </summary>
    private const string Image = "q 100 0 0 100 50 650 cm /Im0 Do Q";

    /// <summary>
    ///     The resources of the test documents: the standard ones, an image, a form, a shading, and graphics states.
    /// </summary>
    private const string Resources =
        OptionalContentTestFile.StandardResources +
        " /XObject << /Im0 12 0 R >>" +
        " /Shading << /Sh0 << /ShadingType 2 /ColorSpace /DeviceGray /Coords [50 0 150 0] /Function << /FunctionType 2 /Domain [0 1] /N 1 /C0 [0] /C1 [1] >> >> >>" +
        " /ExtGState << /Half << /ca 0.5 >> /Mask << /SMask << /Type /Mask /S /Alpha /G 14 0 R >> >> /None << /SMask /None >> /Mul << /BM /Multiply >>" +
        " /BmNormal << /BM [/Normal] >> /BmUnknownNormal << /BM [/Unknown /Normal] >> /BmUnknownNormalMultiply << /BM [/Foo /Normal /Multiply] >>" +
        " /BmUnknownMultiply << /BM [/Foo /Multiply] >> /BmUnknown << /BM [/Foo] >> >>";

    /// <summary>
    ///     Proves that black and white text drawn under Multiply over an image is undetermined, not hidden: the blend
    ///     mode cannot be evaluated over an image. The text is kept by excluding hidden text, is not reported as an
    ///     issue, and is counted only in the undetermined statistics.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_MultiplyOverImage_UndeterminedAndKeptByExclude()
    {
        // Arrange: an opaque image, then black and white text under Multiply over it
        using var document = Open(Image + " /Mul gs BT /F1 10 Tf 72 700 Td 0 g (b) Tj 1 g (w) Tj ET");
        var page = document.Pages[0];

        // Act: extract with the default handling, marking, and excluding
        var kept = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var marked = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark }, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);

        // Assert: both glyphs are undetermined and not hidden
        Assert.All(kept.Letters, letter =>
        {
            Assert.Equal(PdfHiddenReasons.BlendModeUnevaluated, letter.HiddenReasons);
            Assert.False(letter.IsHidden);
            Assert.True(letter.IsVisibilityUndetermined);
        });

        // Assert: the undetermined tallies count them, the hidden tallies do not, marking reports no issue, and excluding keeps the text
        Assert.Equal(2, kept.Statistics.UndeterminedGlyphCount);
        Assert.Equal(2, kept.Statistics.UndeterminedGlyphReasonCounts[PdfHiddenReasons.BlendModeUnevaluated]);
        Assert.Equal(0, kept.Statistics.HiddenGlyphCount);
        Assert.Empty(kept.Statistics.HiddenGlyphReasonCounts);
        Assert.Empty(marked.Issues);
        Assert.Equal("bw", excluded.Text);
        Assert.Equal(2, excluded.Letters.Count);
        Assert.Equal(2, excluded.Statistics.UndeterminedGlyphCount);
    }

    /// <summary>
    ///     Proves that a soft mask makes text undetermined (it was hidden in 0.1.0-beta.11): the glyph is kept by
    ///     excluding hidden text, is not reported as an issue, and is counted by the undetermined statistics.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_SoftMask_UndeterminedNotHidden()
    {
        // Arrange: black text under a soft mask on the white page, and plain text
        using var document = Open("q /Mask gs BT /F1 10 Tf 72 700 Td 0 g (s) Tj ET Q BT /F1 10 Tf 72 600 Td (p) Tj ET");
        var page = document.Pages[0];

        // Act: extract with the default handling, marking, and excluding
        var kept = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var marked = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark }, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);

        // Assert: s is only soft masked, so it is undetermined; p is clean
        Assert.Equal([PdfHiddenReasons.SoftMasked, PdfHiddenReasons.None], kept.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.False(kept.Letters[0].IsHidden);
        Assert.True(kept.Letters[0].IsVisibilityUndetermined);
        Assert.False(kept.Letters[1].IsVisibilityUndetermined);
        Assert.Equal(1, kept.Statistics.UndeterminedGlyphCount);
        Assert.Equal(1, kept.Statistics.UndeterminedGlyphReasonCounts[PdfHiddenReasons.SoftMasked]);
        Assert.Equal(0, kept.Statistics.HiddenGlyphCount);

        // Assert: nothing is reported or dropped
        Assert.Empty(marked.Issues);
        Assert.Equal("sp", excluded.Text);
    }

    /// <summary>
    ///     Proves that white text on the white page is still definitely hidden: it is hidden, not undetermined, is
    ///     dropped by excluding hidden text, and is counted in the hidden statistics.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_WhiteOnWhite_StillDefinitelyHidden()
    {
        // Arrange: white text on the white page and plain text
        using var document = Open("BT /F1 10 Tf 72 700 Td 1 g (w) Tj 0 g (p) Tj ET");
        var page = document.Pages[0];

        // Act: extract with the default handling and excluding
        var kept = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);

        // Assert: w is hidden for a definite reason and not undetermined
        Assert.Equal(PdfHiddenReasons.SameColorAsBackground, kept.Letters[0].HiddenReasons);
        Assert.True(kept.Letters[0].IsHidden);
        Assert.False(kept.Letters[0].IsVisibilityUndetermined);
        Assert.Equal(1, kept.Statistics.HiddenGlyphCount);
        Assert.Equal(0, kept.Statistics.UndeterminedGlyphCount);
        Assert.Equal("p", excluded.Text);
    }

    /// <summary>
    ///     Proves that a glyph with a definite and an undetermined reason is hidden with all flags kept, counted once in
    ///     the hidden tallies and not in the undetermined ones, and that the undetermined reasons of the background are
    ///     not added to a glyph that is already hidden.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_DefiniteAndUndetermined_HiddenWithBothFlagsCountedOnce()
    {
        // Arrange: white text under a soft mask on the white page, and tiny black text over an image
        using var document = Open(
            "q /Mask gs BT /F1 10 Tf 1 g 72 700 Td (a) Tj ET Q " + Image.Replace("650", "450", StringComparison.Ordinal) + " BT /F1 0.5 Tf 0 g 72 500 Td (t) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: a has both flags, is hidden, and is not undetermined; t is only below the minimum size (no backdrop flag)
        Assert.Equal(PdfHiddenReasons.SameColorAsBackground | PdfHiddenReasons.SoftMasked, text.Letters[0].HiddenReasons);
        Assert.True(text.Letters[0].IsHidden);
        Assert.False(text.Letters[0].IsVisibilityUndetermined);
        Assert.Equal(PdfHiddenReasons.BelowMinimumSize, text.Letters[1].HiddenReasons);
        Assert.True(text.Letters[1].IsHidden);

        // Assert: both are counted once, as hidden; the flags of a are all in the hidden reason counts
        Assert.Equal(2, text.Statistics.HiddenGlyphCount);
        Assert.Equal(0, text.Statistics.UndeterminedGlyphCount);
        Assert.Empty(text.Statistics.UndeterminedGlyphReasonCounts);
        Assert.Equal(1, text.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.SameColorAsBackground]);
        Assert.Equal(1, text.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.SoftMasked]);
        Assert.Equal(1, text.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.BelowMinimumSize]);
        Assert.False(text.Statistics.HiddenGlyphReasonCounts.ContainsKey(PdfHiddenReasons.BackdropUnknown));
    }

    /// <summary>
    ///     Proves that white and black text is <see cref="PdfHiddenReasons.BackdropUnknown"/> for each cause of an
    ///     unknown backdrop: an image, a curved fill, a shading, a half transparent fill, a stroke over most of the
    ///     glyph boxes, and a fill that covers half of them (a tie).
    /// </summary>
    /// <param name="backdrop">The content that paints the backdrop over x 50 to 150 and y 650 to 750 or so.</param>
    [Theory]
    [InlineData(Image)]
    [InlineData("0.5 g 50 650 m 50 750 150 750 150 650 c f")]
    [InlineData("q 50 650 100 100 re W n /Sh0 sh Q")]
    [InlineData("q /Half gs 0.5 g 50 650 100 100 re f Q")]
    [InlineData("0 G 40 w 50 700 m 150 700 l S")]
    [InlineData("0 g 72 650 2.5 100 re f")]
    public void PdfTextExtractor_Extract_BackdropUnknownCauses_ReportedForWhiteAndBlackText(string backdrop)
    {
        // Arrange: the backdrop, then white and black text over it (the boxes are x 72 to 77, at y 700 and y 680)
        using var document = Open(backdrop + " BT /F1 10 Tf 1 g 72 700 Td (w) Tj 0 g 0 -20 Td (b) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: both are undetermined for the unknown backdrop and not hidden
        Assert.Equal(2, text.Letters.Count);
        Assert.All(text.Letters, letter =>
        {
            Assert.Equal(PdfHiddenReasons.BackdropUnknown, letter.HiddenReasons);
            Assert.False(letter.IsHidden);
            Assert.True(letter.IsVisibilityUndetermined);
        });
        Assert.Equal(2, text.Statistics.UndeterminedGlyphReasonCounts[PdfHiddenReasons.BackdropUnknown]);
        Assert.Equal(0, text.Statistics.HiddenGlyphCount);
    }

    /// <summary>
    ///     Proves the color rule of <see cref="PdfHiddenReasons.BackdropUnknown"/>: only text whose every painted color
    ///     is near white (every channel at least 0.9) or near black (every channel at most 0.1) over an unknown backdrop
    ///     is reported; colored and mid-tone text, a pattern, and fill and stroke with one color that is not extreme are
    ///     not; the 10 percent guard and a known backdrop are unchanged.
    /// </summary>
    /// <param name="backdrop">The content that paints the backdrop.</param>
    /// <param name="operators">The operators that set the text colors and mode.</param>
    /// <param name="expected">The expected reasons of the glyph.</param>
    [Theory]
    [InlineData(Image, "1 g", PdfHiddenReasons.BackdropUnknown)]
    [InlineData(Image, "0.9 g", PdfHiddenReasons.BackdropUnknown)]
    [InlineData(Image, "0.89 g", PdfHiddenReasons.None)]
    [InlineData(Image, "0 g", PdfHiddenReasons.BackdropUnknown)]
    [InlineData(Image, "0.1 g", PdfHiddenReasons.BackdropUnknown)]
    [InlineData(Image, "0.11 g", PdfHiddenReasons.None)]
    [InlineData(Image, "0.5 g", PdfHiddenReasons.None)]
    [InlineData(Image, "1 0 0 rg", PdfHiddenReasons.None)]
    [InlineData(Image, "0 0 1 rg", PdfHiddenReasons.None)]
    [InlineData(Image, "0.9 0.9 0.9 rg", PdfHiddenReasons.BackdropUnknown)]
    [InlineData(Image, "0.9 0.9 0.89 rg", PdfHiddenReasons.None)]
    [InlineData(Image, "0 0 0 1 k", PdfHiddenReasons.BackdropUnknown)]
    [InlineData(Image, "0 0 0 0 k", PdfHiddenReasons.BackdropUnknown)]
    [InlineData(Image, "/Pattern cs", PdfHiddenReasons.None)]
    [InlineData(Image, "2 Tr 1 g 1 G", PdfHiddenReasons.BackdropUnknown)]
    [InlineData(Image, "2 Tr 0 g 0 G", PdfHiddenReasons.BackdropUnknown)]
    [InlineData(Image, "2 Tr 1 g 1 0 0 RG", PdfHiddenReasons.None)]
    [InlineData(Image, "1 Tr 1 G", PdfHiddenReasons.BackdropUnknown)]
    [InlineData(Image, "1 Tr 0.5 G", PdfHiddenReasons.None)]
    [InlineData("q 1 0 0 1 72 698 cm /Im0 Do Q", "1 g", PdfHiddenReasons.SameColorAsBackground)]
    [InlineData("0.5 g 50 650 100 100 re f", "0.5 g", PdfHiddenReasons.SameColorAsBackground)]
    [InlineData("0.5 g 50 650 100 100 re f", "1 g", PdfHiddenReasons.None)]
    public void PdfTextExtractor_Extract_BackdropUnknownColorRule_OnlyExtremeColorsReported(string backdrop, string operators, PdfHiddenReasons expected)
    {
        // Arrange: the backdrop, then one glyph with the colors
        using var document = Open($"{backdrop} BT /F1 10 Tf 72 700 Td {operators} (a) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the reasons
        var letter = Assert.Single(text.Letters);
        Assert.Equal(expected, letter.HiddenReasons);
        Assert.Equal(expected == PdfHiddenReasons.BackdropUnknown, letter.IsVisibilityUndetermined);
    }

    /// <summary>
    ///     Proves the boundaries of the extreme color test: 0.9 and 0.1 are extreme, values just inside are not, an
    ///     unresolved color is not, and the colorant that paints nothing is.
    /// </summary>
    [Fact]
    public void ExtractionVisibility_IsExtremeColor_BoundariesAndUnresolvedColors()
    {
        // Arrange / Act / Assert: near white, near black, and the values just outside the bands
        Assert.True(ExtractionVisibility.IsExtremeColor(new ResolvedColor(true, true, 0.9, 0.95, 1)));
        Assert.False(ExtractionVisibility.IsExtremeColor(new ResolvedColor(true, true, 0.89, 0.95, 1)));
        Assert.True(ExtractionVisibility.IsExtremeColor(new ResolvedColor(true, true, 0, 0.05, 0.1)));
        Assert.False(ExtractionVisibility.IsExtremeColor(new ResolvedColor(true, true, 0, 0.05, 0.11)));
        Assert.False(ExtractionVisibility.IsExtremeColor(new ResolvedColor(true, true, 1, 0, 1)));

        // Assert: a color that is not known is not a candidate; the colorant that paints nothing is
        Assert.False(ExtractionVisibility.IsExtremeColor(ResolvedColor.SolidUnknown));
        Assert.False(ExtractionVisibility.IsExtremeColor(new ResolvedColor(false, false, 0, 0, 0)));
        Assert.True(ExtractionVisibility.IsExtremeColor(ResolvedColor.Nothing));
    }

    /// <summary>
    ///     Proves that a page with more paints than the tracker records has an unknown backdrop everywhere, so white
    ///     and black text is <see cref="PdfHiddenReasons.BackdropUnknown"/> (the white-on-white check can no longer be
    ///     made), and colored text is not.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_OverflowedTracker_ExtremeTextBackdropUnknown()
    {
        // Arrange: more fills than the tracker records, far from the text, then white, black, and red text
        var content = new System.Text.StringBuilder();
        for (var index = 0; index < PaintTracker.MaxRecords + 100; index++)
        {
            content.Append(System.Globalization.CultureInfo.InvariantCulture, $"0.8 g {10 + ((index % 60) * 10)} {10 + ((index / 60) * 10)} 1 1 re f ");
        }

        content.Append("BT /F1 10 Tf 72 750 Td 1 g (w) Tj 0 g (b) Tj 1 0 0 rg (r) Tj ET");
        using var document = Open(content.ToString());

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: white and black text is undetermined, colored text is not
        Assert.Equal(
            [PdfHiddenReasons.BackdropUnknown, PdfHiddenReasons.BackdropUnknown, PdfHiddenReasons.None],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal(2, text.Statistics.UndeterminedGlyphCount);
    }

    /// <summary>
    ///     Proves that a later opaque rectangle turns undetermined text into hidden text: the letter is hidden with the
    ///     flags of both reasons, the tallies move from undetermined to hidden, excluding drops it, and a letter that
    ///     stays undetermined is still counted.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_LateOcclusion_UndeterminedBecomesHidden()
    {
        // Arrange: two soft-masked letters, a (covered by a later white rectangle) and b (not), and the same page without the cover
        const string Text = "q /Mask gs BT /F1 10 Tf 0 g 72 700 Td (a) Tj 100 0 Td (b) Tj ET Q";
        using var covered = Open(Text + " 1 g 60 690 30 30 re f");
        using var uncovered = Open(Text);

        // Act: extract the covered page with all handlings, and the page without the cover
        var kept = PdfTextExtractor.Extract(covered.Pages[0], null, TestContext.Current.CancellationToken);
        var marked = PdfTextExtractor.Extract(covered.Pages[0], new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark }, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(covered.Pages[0], new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);
        var before = PdfTextExtractor.Extract(uncovered.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: without the cover both are undetermined
        Assert.All(before.Letters, letter => Assert.True(letter.IsVisibilityUndetermined));
        Assert.Equal(2, before.Statistics.UndeterminedGlyphCount);
        Assert.Equal(0, before.Statistics.HiddenGlyphCount);

        // Assert: with it a is hidden with both flags and b stays undetermined; the tallies moved
        Assert.Equal(PdfHiddenReasons.SoftMasked | PdfHiddenReasons.Occluded, kept.Letters[0].HiddenReasons);
        Assert.True(kept.Letters[0].IsHidden);
        Assert.False(kept.Letters[0].IsVisibilityUndetermined);
        Assert.True(kept.Letters[1].IsVisibilityUndetermined);
        Assert.Equal(1, kept.Statistics.HiddenGlyphCount);
        Assert.Equal(1, kept.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.Occluded]);
        Assert.Equal(1, kept.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.SoftMasked]);
        Assert.Equal(1, kept.Statistics.UndeterminedGlyphCount);
        Assert.Equal(1, kept.Statistics.UndeterminedGlyphReasonCounts[PdfHiddenReasons.SoftMasked]);
        Assert.Equal(
            kept.Letters.Count,
            kept.Statistics.HiddenGlyphCount + kept.Statistics.UndeterminedGlyphCount + kept.Letters.Count(letter => letter.HiddenReasons == PdfHiddenReasons.None));

        // Assert: marking reports the hidden letter only; excluding drops it and keeps the undetermined one
        Assert.Contains("covered by later content: 1", Assert.Single(marked.Issues).Message, StringComparison.Ordinal);
        Assert.Equal("b", excluded.Text);
        Assert.Equal("b", string.Concat(excluded.Letters.Select(letter => letter.Text)));
        Assert.Equal(1, excluded.Statistics.HiddenGlyphCount);
        Assert.Equal(1, excluded.Statistics.UndeterminedGlyphCount);
    }

    /// <summary>
    ///     Proves that a later opaque rectangle turns white and black text over an image into hidden text with the
    ///     definite reason only: the text was <see cref="PdfHiddenReasons.BackdropUnknown"/> and does not keep that flag
    ///     next to <see cref="PdfHiddenReasons.Occluded"/>, and the letters are counted as hidden, not undetermined.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_LateOcclusion_BackdropUnknownDroppedWithDefiniteReason()
    {
        // Arrange: white and black text over an image, a rectangle over the first two letters later, and the page without it
        const string Text = Image + " BT /F1 10 Tf 72 700 Td 1 g (w) Tj 0 g (b) Tj 20 0 Td (c) Tj ET";
        using var covered = Open(Text + " 1 g 60 690 30 30 re f");
        using var uncovered = Open(Text);

        // Act: extract the covered page with each handling, and the page without the cover
        var kept = PdfTextExtractor.Extract(covered.Pages[0], null, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(covered.Pages[0], new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);
        var before = PdfTextExtractor.Extract(uncovered.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: without the cover all three are BackdropUnknown
        Assert.All(before.Letters, letter => Assert.Equal(PdfHiddenReasons.BackdropUnknown, letter.HiddenReasons));
        Assert.Equal(3, before.Statistics.UndeterminedGlyphCount);

        // Assert: with it the first two are only Occluded and hidden; the third stays BackdropUnknown
        Assert.Equal(
            [PdfHiddenReasons.Occluded, PdfHiddenReasons.Occluded, PdfHiddenReasons.BackdropUnknown],
            kept.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.True(kept.Letters[0].IsHidden && kept.Letters[1].IsHidden);
        Assert.False(kept.Letters[0].IsVisibilityUndetermined);
        Assert.True(kept.Letters[2].IsVisibilityUndetermined);

        // Assert: the tallies count them as hidden and not as undetermined, with no BackdropUnknown among the hidden reasons
        Assert.Equal(2, kept.Statistics.HiddenGlyphCount);
        Assert.Equal(2, kept.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.Occluded]);
        Assert.False(kept.Statistics.HiddenGlyphReasonCounts.ContainsKey(PdfHiddenReasons.BackdropUnknown));
        Assert.Equal(1, kept.Statistics.UndeterminedGlyphCount);
        Assert.Equal(1, kept.Statistics.UndeterminedGlyphReasonCounts[PdfHiddenReasons.BackdropUnknown]);

        // Assert: excluding drops the hidden letters and keeps the undetermined one
        Assert.Equal("c", excluded.Text);
        Assert.Equal(2, excluded.Statistics.HiddenGlyphCount);
        Assert.Equal(1, excluded.Statistics.UndeterminedGlyphCount);
    }

    /// <summary>
    ///     Proves that a later occlusion also drops <see cref="PdfHiddenReasons.BlendModeUnevaluated"/> but keeps
    ///     <see cref="PdfHiddenReasons.SoftMasked"/>, as a definite reason found at once does.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_LateOcclusion_BlendModeUnevaluatedDroppedSoftMaskedKept()
    {
        // Arrange: text under Multiply over an image, and soft-masked text, both covered later
        using var document = Open(
            Image + " q /Mul gs BT /F1 10 Tf 0 g 72 700 Td (m) Tj ET Q q /Mask gs BT /F1 10 Tf 0 g 100 600 Td (s) Tj ET Q 1 g 60 690 30 30 re f 90 590 30 30 re f");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: m is only occluded, s is soft masked and occluded; both are hidden, none undetermined
        Assert.Equal([PdfHiddenReasons.Occluded, PdfHiddenReasons.SoftMasked | PdfHiddenReasons.Occluded], text.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal(2, text.Statistics.HiddenGlyphCount);
        Assert.Equal(0, text.Statistics.UndeterminedGlyphCount);
        Assert.Empty(text.Statistics.UndeterminedGlyphReasonCounts);
        Assert.False(text.Statistics.HiddenGlyphReasonCounts.ContainsKey(PdfHiddenReasons.BlendModeUnevaluated));
    }

    /// <summary>
    ///     Proves that a paint dropped at the tracker's bound makes the backdrop unknown for every later glyph, even
    ///     where an earlier solid fill lies: the dropped paint may have covered it. Red text over a red fill is not
    ///     reported as the same color, and black text is undetermined.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_OverflowedTracker_EarlierFillIsNotTheBackdrop()
    {
        // Arrange: a red fill, more fills than the tracker records, a white rectangle over the red one (dropped), then red and black text
        var content = new System.Text.StringBuilder("1 0 0 rg 60 740 30 30 re f ");
        for (var index = 0; index < PaintTracker.MaxRecords + 100; index++)
        {
            content.Append(System.Globalization.CultureInfo.InvariantCulture, $"0.8 g {10 + ((index % 60) * 10)} {10 + ((index / 60) * 10)} 1 1 re f ");
        }

        content.Append("1 g 60 740 30 30 re f BT /F1 10 Tf 72 750 Td 1 0 0 rg (r) Tj 0 g (b) Tj ET");
        using var document = Open(content.ToString());

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the stale red backdrop is not used: red text is clean, black text is undetermined
        Assert.Equal([PdfHiddenReasons.None, PdfHiddenReasons.BackdropUnknown], text.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal(0, text.Statistics.HiddenGlyphCount);
        Assert.Equal(1, text.Statistics.UndeterminedGlyphCount);
    }

    /// <summary>
    ///     Proves that a <c>/BM</c> array is read like the blend mode resolver reads it (the first recognized name), so
    ///     an opaque fill painted under an array that resolves to Normal is a solid backdrop, and one that resolves to
    ///     another mode, or to none, is not: red text over a red fill is hidden only for the first kind.
    /// </summary>
    /// <param name="state">The name of the graphics state that the fill uses.</param>
    /// <param name="isNormal">Whether the array resolves to Normal.</param>
    [Theory]
    [InlineData("BmNormal", true)]
    [InlineData("BmUnknownNormal", true)]
    [InlineData("BmUnknownNormalMultiply", true)]
    [InlineData("BmUnknownMultiply", false)]
    [InlineData("BmUnknown", false)]
    [InlineData("Mul", false)]
    public void PdfTextExtractor_Extract_BlendModeArrayFill_SolidBackdropOnlyWhenNormal(string state, bool isNormal)
    {
        // Arrange: a red fill under the graphics state, then red text over it
        using var document = Open($"q /{state} gs 1 0 0 rg 60 690 30 30 re f Q BT /F1 10 Tf 72 700 Td 1 0 0 rg (r) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the text matches the fill only when the fill is an opaque solid cover
        Assert.Equal(isNormal ? PdfHiddenReasons.SameColorAsBackground : PdfHiddenReasons.None, text.Letters[0].HiddenReasons);
    }

    /// <summary>
    ///     Proves that an opaque rectangle or image painted under a <c>/BM</c> array that resolves to Normal covers text
    ///     painted earlier, and one under an array that resolves to another mode does not.
    /// </summary>
    /// <param name="state">The name of the graphics state that the cover uses.</param>
    /// <param name="isNormal">Whether the array resolves to Normal.</param>
    /// <param name="cover">The paint operators of the cover.</param>
    [Theory]
    [InlineData("BmNormal", true, "1 g 60 690 30 30 re f")]
    [InlineData("BmUnknownNormal", true, "1 g 60 690 30 30 re f")]
    [InlineData("BmUnknownMultiply", false, "1 g 60 690 30 30 re f")]
    [InlineData("BmNormal", true, "30 0 0 30 60 690 cm /Im0 Do")]
    [InlineData("BmUnknownNormal", true, "30 0 0 30 60 690 cm /Im0 Do")]
    [InlineData("BmUnknownMultiply", false, "30 0 0 30 60 690 cm /Im0 Do")]
    public void PdfTextExtractor_Extract_BlendModeArrayCover_OccludesOnlyWhenNormal(string state, bool isNormal, string cover)
    {
        // Arrange: black text, then the cover under the graphics state
        using var document = Open($"BT /F1 10 Tf 0 g 72 700 Td (a) Tj ET q /{state} gs {cover} Q");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the cover occludes the text only when it is opaque
        Assert.Equal(isNormal, text.Letters[0].HiddenReasons.HasFlag(PdfHiddenReasons.Occluded));
    }

    /// <summary>
    ///     Proves the page-level signal: a clean page has no undetermined glyphs and a page with white text over a
    ///     curved fill has, on the text of the page and on the logical page that passes the statistics through.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_TwoPages_UndeterminedSignalPerPage()
    {
        // Arrange: page 1 with visible tagged text, page 2 with tagged text and white text over a curved fill
        using var document = TaggedTestFile.Open(
            $"/StructTreeRoot << /K << /S /Document /K [<< /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >> << /S /P /Pg {TaggedTestFile.PageRef(1)} /K 0 >>] >> >>",
            [
                TaggedTestFile.Tagged("P", 0, "A"),
                TaggedTestFile.Tagged("P", 0, "B") + "0.5 g 50 450 m 50 600 150 600 150 450 c f BT /F1 10 Tf 1 g 100 500 Td (w) Tj ET\n",
            ]);

        // Act: extract both pages, and read the logical structure
        var first = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var second = PdfTextExtractor.Extract(document.Pages[1], null, TestContext.Current.CancellationToken);
        var structure = PdfLogicalStructure.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the signal is zero on page 1 and set, with its reason, on page 2
        Assert.Equal(0, first.Statistics.UndeterminedGlyphCount);
        Assert.Empty(first.Statistics.UndeterminedGlyphReasonCounts);
        Assert.Equal(1, second.Statistics.UndeterminedGlyphCount);
        Assert.Equal(1, second.Statistics.UndeterminedGlyphReasonCounts[PdfHiddenReasons.BackdropUnknown]);
        Assert.Equal(0, second.Statistics.HiddenGlyphCount);

        // Assert: the logical pages pass it through
        Assert.Equal(0, structure.Pages[0].Statistics.UndeterminedGlyphCount);
        Assert.Equal(1, structure.Pages[1].Statistics.UndeterminedGlyphCount);
        Assert.Equal(1, structure.Pages[1].Statistics.UndeterminedGlyphReasonCounts[PdfHiddenReasons.BackdropUnknown]);
    }

    /// <summary>
    ///     Proves that the two masks partition the reasons: every single reason is in exactly one of
    ///     <see cref="PdfHiddenReasons.Definite"/> and <see cref="PdfHiddenReasons.Undetermined"/>, the masks are
    ///     disjoint and together hold every single reason, and <see cref="PdfHiddenReasons.None"/> is in neither.
    /// </summary>
    [Fact]
    public void PdfHiddenReasons_Masks_PartitionEverySingleReason()
    {
        // Arrange: every member that is a single bit
        var singles = Enum.GetValues<PdfHiddenReasons>().Where(reason => BitOperations.PopCount((uint)reason) == 1).ToList();

        // Act / Assert: each is in exactly one mask
        Assert.NotEmpty(singles);
        foreach (var reason in singles)
        {
            var definite = (PdfHiddenReasons.Definite & reason) != 0;
            var undetermined = (PdfHiddenReasons.Undetermined & reason) != 0;
            Assert.True(definite ^ undetermined, $"{reason} must be in exactly one mask");
        }

        // Assert: the masks are disjoint, together hold every single reason and nothing else, and have the documented values
        Assert.Equal(PdfHiddenReasons.None, PdfHiddenReasons.Definite & PdfHiddenReasons.Undetermined);
        Assert.Equal(PdfHiddenReasons.Definite | PdfHiddenReasons.Undetermined, singles.Aggregate(PdfHiddenReasons.None, (all, reason) => all | reason));
        Assert.Equal(0, (int)(PdfHiddenReasons.None & (PdfHiddenReasons.Definite | PdfHiddenReasons.Undetermined)));
        Assert.Equal(3839, (int)PdfHiddenReasons.Definite);
        Assert.Equal(12544, (int)PdfHiddenReasons.Undetermined);
        Assert.Equal(8192, (int)PdfHiddenReasons.BackdropUnknown);
    }

    /// <summary>
    ///     Proves the truth table of <see cref="PdfLetter.IsHidden"/> and <see cref="PdfLetter.IsVisibilityUndetermined"/>
    ///     over every single reason and over a definite and an undetermined reason together.
    /// </summary>
    [Fact]
    public void PdfLetter_IsVisibilityUndetermined_TruthTable()
    {
        // Arrange: no reason, every single reason, and one reason of each category
        var singles = Enum.GetValues<PdfHiddenReasons>().Where(reason => BitOperations.PopCount((uint)reason) == 1).ToList();

        // Act / Assert: no reason is neither
        var none = new PdfLetter { HiddenReasons = PdfHiddenReasons.None };
        Assert.False(none.IsHidden);
        Assert.False(none.IsVisibilityUndetermined);

        // Assert: a single reason decides by its category, and never both
        foreach (var reason in singles)
        {
            var letter = new PdfLetter { HiddenReasons = reason };
            var isUndetermined = (PdfHiddenReasons.Undetermined & reason) != 0;
            Assert.Equal(!isUndetermined, letter.IsHidden);
            Assert.Equal(isUndetermined, letter.IsVisibilityUndetermined);
        }

        // Assert: a definite reason next to undetermined ones makes the letter hidden, not undetermined; undetermined reasons alone do not
        var both = new PdfLetter { HiddenReasons = PdfHiddenReasons.SameColorAsBackground | PdfHiddenReasons.SoftMasked };
        Assert.True(both.IsHidden);
        Assert.False(both.IsVisibilityUndetermined);
        var allUndetermined = new PdfLetter { HiddenReasons = PdfHiddenReasons.Undetermined };
        Assert.False(allUndetermined.IsHidden);
        Assert.True(allUndetermined.IsVisibilityUndetermined);
    }

    /// <summary>
    ///     Opens a one-page document with the test font, an image, a soft mask, a shading, and the graphics states.
    /// </summary>
    /// <param name="content">The page's content.</param>
    /// <returns>The opened document.</returns>
    private static PdfDocument Open(string content) =>
        OptionalContentTestFile.Open(content, resources: Resources, more: AddObjects);

    /// <summary>
    ///     Adds the objects of the test documents: the image 12 and the soft mask group 14.
    /// </summary>
    /// <param name="builder">The file builder.</param>
    private static void AddObjects(PdfTestFileBuilder builder) => builder
        .Stream(12, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8", [0])
        .Stream(14, "/Type /XObject /Subtype /Form /BBox [0 0 612 792] /Group << /S /Transparency >>", PdfTestFileBuilder.Latin1("1 g 0 0 612 792 re f"));
}
