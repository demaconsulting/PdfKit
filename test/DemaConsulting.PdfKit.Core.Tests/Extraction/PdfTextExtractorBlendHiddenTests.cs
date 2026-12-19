using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests of the blend modes in the color heuristics of the PdfTextExtractor unit: the color a glyph shows
///     over its background under each of the sixteen blend modes (<see cref="PdfHiddenReasons.SameColorAsBackground"/>
///     and <see cref="PdfHiddenReasons.LowContrast"/> are judged on the composite), the constant alpha, the first
///     recognized name of an array, and <see cref="PdfHiddenReasons.BlendModeUnevaluated"/> for a mode or a
///     background that cannot be evaluated.
/// </summary>
/// <remarks>
///     Each test opens a hand-written one-page document (<see cref="OptionalContentTestFile"/>; 612 by 792 points, the
///     test font as <c>/F1</c>) whose graphics state parameters <c>/M{Name}</c> set the blend mode of that name.
/// </remarks>
public class PdfTextExtractorBlendHiddenTests
{
    /// <summary>
    ///     The resources of the test documents: one graphics state per blend mode (<c>/MMultiply</c> and so on), and the
    ///     ones for the special cases.
    /// </summary>
    private static readonly string Resources =
        OptionalContentTestFile.StandardResources +
        " /ExtGState << " +
        string.Concat(Enum.GetNames<PdfBlendMode>().Select(name => $"/M{name} << /BM /{name} >> ")) +
        "/MCompatible << /BM /Compatible >> /MBogus << /BM /Bogus >> /MArrayScreen << /BM [/Foo 7 /Screen /Multiply] >> " +
        "/MArrayNone << /BM [/Foo /Bar] >> /MDimFill << /BM /Multiply /ca 0.01 >> /MDimStroke << /BM /Multiply /CA 0.01 >> " +
        "/MHalfDifference << /BM /Difference /ca 0.5 >> /MHalfMultiply << /BM /Multiply /ca 0.5 >> >>";

    /// <summary>
    ///     Proves the repros of issue 73 and every other mode on the white page: with the text color and the mode, the
    ///     composite of the text over the white page is the color of the page (white text under Multiply; black text
    ///     under Lighten, Screen, Difference, Exclusion, and ColorDodge) or it is not.
    /// </summary>
    /// <param name="mode">The blend mode.</param>
    /// <param name="color">The operator that sets the fill color.</param>
    /// <param name="hidden">Whether the text is the same color as the page.</param>
    [Theory]
    [InlineData(PdfBlendMode.Normal, "0 g", false)]
    [InlineData(PdfBlendMode.Normal, "1 g", true)]
    [InlineData(PdfBlendMode.Multiply, "1 g", true)]
    [InlineData(PdfBlendMode.Multiply, "0 g", false)]
    [InlineData(PdfBlendMode.Screen, "0 g", true)]
    [InlineData(PdfBlendMode.Screen, "1 g", true)]
    [InlineData(PdfBlendMode.Overlay, "0 g", true)]
    [InlineData(PdfBlendMode.Overlay, "1 g", true)]
    [InlineData(PdfBlendMode.Darken, "0 g", false)]
    [InlineData(PdfBlendMode.Darken, "1 g", true)]
    [InlineData(PdfBlendMode.Lighten, "0 g", true)]
    [InlineData(PdfBlendMode.Lighten, "1 g", true)]
    [InlineData(PdfBlendMode.ColorDodge, "0 g", true)]
    [InlineData(PdfBlendMode.ColorDodge, "1 g", true)]
    [InlineData(PdfBlendMode.ColorBurn, "0 g", true)]
    [InlineData(PdfBlendMode.ColorBurn, "1 g", true)]
    [InlineData(PdfBlendMode.HardLight, "0 g", false)]
    [InlineData(PdfBlendMode.HardLight, "1 g", true)]
    [InlineData(PdfBlendMode.SoftLight, "0 g", true)]
    [InlineData(PdfBlendMode.SoftLight, "1 g", true)]
    [InlineData(PdfBlendMode.Difference, "0 g", true)]
    [InlineData(PdfBlendMode.Difference, "1 g", false)]
    [InlineData(PdfBlendMode.Exclusion, "0 g", true)]
    [InlineData(PdfBlendMode.Exclusion, "1 g", false)]
    [InlineData(PdfBlendMode.Hue, "0 g", true)]
    [InlineData(PdfBlendMode.Hue, "1 g", true)]
    [InlineData(PdfBlendMode.Saturation, "0 g", true)]
    [InlineData(PdfBlendMode.Saturation, "1 g", true)]
    [InlineData(PdfBlendMode.Color, "0 g", true)]
    [InlineData(PdfBlendMode.Color, "1 g", true)]
    [InlineData(PdfBlendMode.Luminosity, "0 g", false)]
    [InlineData(PdfBlendMode.Luminosity, "1 g", true)]
    public void PdfTextExtractor_Extract_BlendModeOnWhitePage_CompositeComparedWithPage(PdfBlendMode mode, string color, bool hidden)
    {
        // Arrange: text in the color under the mode on the white page
        using var document = Open($"/M{mode} gs BT {color} /F1 12 Tf 72 700 Td (a) Tj ET");

        // Act: extract with the default options
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the same color as the page exactly when the composite is white
        var letter = Assert.Single(text.Letters);
        Assert.Equal(hidden ? PdfHiddenReasons.SameColorAsBackground : PdfHiddenReasons.None, letter.HiddenReasons);
        Assert.Equal(hidden, letter.IsHidden);
    }

    /// <summary>
    ///     Proves the composite on a black rectangle (the backdrop is a solid fill, not the page) for every mode with
    ///     known results: the text is hidden when the composite is black.
    /// </summary>
    /// <param name="mode">The blend mode.</param>
    /// <param name="color">The operator that sets the fill color.</param>
    /// <param name="hidden">Whether the text is the same color as the black fill.</param>
    [Theory]
    [InlineData(PdfBlendMode.Multiply, "1 g", true)]
    [InlineData(PdfBlendMode.Screen, "1 g", false)]
    [InlineData(PdfBlendMode.Screen, "0 g", true)]
    [InlineData(PdfBlendMode.Overlay, "1 g", true)]
    [InlineData(PdfBlendMode.Darken, "1 g", true)]
    [InlineData(PdfBlendMode.Lighten, "1 g", false)]
    [InlineData(PdfBlendMode.ColorDodge, "1 g", true)]
    [InlineData(PdfBlendMode.ColorBurn, "1 g", true)]
    [InlineData(PdfBlendMode.HardLight, "1 g", false)]
    [InlineData(PdfBlendMode.HardLight, "0 g", true)]
    [InlineData(PdfBlendMode.SoftLight, "1 g", true)]
    [InlineData(PdfBlendMode.Difference, "0 g", true)]
    [InlineData(PdfBlendMode.Difference, "1 g", false)]
    [InlineData(PdfBlendMode.Exclusion, "0 g", true)]
    [InlineData(PdfBlendMode.Exclusion, "1 g", false)]
    [InlineData(PdfBlendMode.Hue, "1 g", true)]
    [InlineData(PdfBlendMode.Saturation, "1 g", true)]
    [InlineData(PdfBlendMode.Color, "1 g", true)]
    [InlineData(PdfBlendMode.Luminosity, "1 g", false)]
    [InlineData(PdfBlendMode.Normal, "0 g", true)]
    [InlineData(PdfBlendMode.Normal, "1 g", false)]
    public void PdfTextExtractor_Extract_BlendModeOnBlackFill_CompositeComparedWithFill(PdfBlendMode mode, string color, bool hidden)
    {
        // Arrange: a black rectangle, then text in the color under the mode on it
        using var document = Open($"0 g 50 650 200 100 re f /M{mode} gs BT {color} /F1 12 Tf 72 700 Td (a) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the same color as the fill exactly when the composite is black
        var letter = Assert.Single(text.Letters);
        Assert.Equal(hidden ? PdfHiddenReasons.SameColorAsBackground : PdfHiddenReasons.None, letter.HiddenReasons);
    }

    /// <summary>
    ///     Proves that colored text under Multiply on white is visible (the composite is the text color), and that the
    ///     Compatible name behaves as Normal.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ColoredTextUnderMultiply_Visible()
    {
        // Arrange: red text and dark gray text under Multiply, and white text and black text under Compatible
        using var document = Open(
            "/MMultiply gs BT 1 0 0 rg /F1 12 Tf 72 700 Td (r) Tj 0.3 g (g) Tj ET " +
            "/MCompatible gs BT 1 g /F1 12 Tf 72 600 Td (w) Tj 0 g (k) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: only the white text under Compatible is hidden
        Assert.Equal(
            [PdfHiddenReasons.None, PdfHiddenReasons.None, PdfHiddenReasons.SameColorAsBackground, PdfHiddenReasons.None],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that the constant alpha is composited before the comparison: black text under Multiply with a fill
    ///     alpha of 0.01 shows 0.99 on white (the same color), under Difference with an alpha of 0.5 it shows white, and
    ///     with an alpha of 1 it is visible.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ConstantAlphaWithBlendMode_CompositedBeforeComparing()
    {
        // Arrange: black text under Multiply at alpha 0.01 and 0.5, under Multiply at alpha 1, and under Difference at
        // alpha 0.5 (shows 0.5 × 1 + 0.5 × 1 = 1)
        using var document = Open(
            "/MDimFill gs BT 0 g /F1 12 Tf 72 700 Td (a) Tj ET /MHalfMultiply gs BT 0 g /F1 12 Tf 72 600 Td (b) Tj ET " +
            "/MMultiply gs BT 0 g /F1 12 Tf 72 500 Td (c) Tj ET /MHalfDifference gs BT 0 g /F1 12 Tf 72 400 Td (d) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: a and d match the page; b shows 0.5 gray, c shows black
        Assert.Equal(
            [PdfHiddenReasons.SameColorAsBackground, PdfHiddenReasons.None, PdfHiddenReasons.None, PdfHiddenReasons.SameColorAsBackground],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that the stroke alpha applies to text that strokes and the fill alpha to text that fills, and that
    ///     text that fills and strokes needs both channels to match.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ConstantAlphaByRenderMode_FillStrokeOrBoth()
    {
        // Arrange: black text under Multiply with a stroke alpha of 0.01 and a fill alpha of 1: stroked only (1 Tr), filled
        // only (0 Tr), filled and stroked (2 Tr)
        using var document = Open(
            "/MDimStroke gs 0 G 0 g BT /F1 12 Tf 1 Tr 72 700 Td (s) Tj 0 Tr (f) Tj 2 Tr (b) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: s shows 0.99 (the page's color), f is black, b has a visible fill channel
        Assert.Equal(
            [PdfHiddenReasons.SameColorAsBackground, PdfHiddenReasons.None, PdfHiddenReasons.None],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that low contrast is judged on the composite: a dark gray under Difference shows a light gray on
    ///     white, which is too close to the page; and that a gray that is the same color after the blend is not also
    ///     low contrast.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_BlendModeLightComposite_LowContrast()
    {
        // Arrange: gray 0.04 under Difference (shows 0.96, contrast 1.09), gray 0.01 under Difference (shows 0.99), and
        // gray 0.2 under Difference (shows 0.8)
        using var document = Open("/MDifference gs BT 0.04 g /F1 12 Tf 72 700 Td (a) Tj 0.01 g (b) Tj 0.2 g (c) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: a is low contrast, b is the same color, c is not hidden
        Assert.Equal(
            [PdfHiddenReasons.LowContrast, PdfHiddenReasons.SameColorAsBackground, PdfHiddenReasons.None],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that an array of blend modes uses its first recognized name (names that are unknown or not names are
    ///     skipped), and that an array without a recognized name cannot be evaluated.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_BlendModeArray_FirstRecognizedNameWins()
    {
        // Arrange: black text under [/Foo 7 /Screen /Multiply] (Screen: hidden on white), and under [/Foo /Bar]
        using var document = Open(
            "/MArrayScreen gs BT 0 g /F1 12 Tf 72 700 Td (a) Tj ET /MArrayNone gs BT 0 g /F1 12 Tf 72 600 Td (b) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: a is the page's color under Screen; b cannot be evaluated
        Assert.Equal(
            [PdfHiddenReasons.SameColorAsBackground, PdfHiddenReasons.BlendModeUnevaluated],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that a blend mode name that is not one of the sixteen gives <see cref="PdfHiddenReasons.BlendModeUnevaluated"/>,
    ///     which is undetermined: the glyph is not hidden, is tallied as undetermined, is kept by excluding hidden text,
    ///     and is not reported by marking.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_UnknownBlendModeName_BlendModeUnevaluatedIsUndetermined()
    {
        // Arrange: text under /Bogus, and normal text
        using var document = Open("BT 0 g /F1 12 Tf 72 700 Td (v) Tj ET /MBogus gs BT 0 g /F1 12 Tf 72 600 Td (u) Tj ET");
        var page = document.Pages[0];

        // Act: extract keeping, marking, and excluding hidden text
        var kept = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var marked = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark }, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);

        // Assert: u may be hidden, v is not; the undetermined tally counts it and the hidden one does not; marking reports
        // no issue; excluding keeps it
        Assert.Equal([PdfHiddenReasons.None, PdfHiddenReasons.BlendModeUnevaluated], kept.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.False(kept.Letters[1].IsHidden);
        Assert.True(kept.Letters[1].IsVisibilityUndetermined);
        Assert.Equal(1, kept.Statistics.UndeterminedGlyphReasonCounts[PdfHiddenReasons.BlendModeUnevaluated]);
        Assert.Equal(1, kept.Statistics.UndeterminedGlyphCount);
        Assert.Equal(0, kept.Statistics.HiddenGlyphCount);
        Assert.Empty(marked.Issues);
        Assert.Equal("vu", excluded.Text);
    }

    /// <summary>
    ///     Proves that a mode other than Normal over a background that is not known (a curved fill) cannot be evaluated,
    ///     while Normal black text over the same background is undetermined for its backdrop, and that a glyph that is
    ///     hidden for a certain reason is not also reported as unevaluated or unknown.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_BlendModeOverUnknownBackdrop_BlendModeUnevaluated()
    {
        // Arrange: a curved gray fill with black text over it under Multiply and under Normal, and invisible text
        // (render mode 3) under Multiply on the same fill
        using var document = Open(
            "0.5 g 60 600 m 60 720 200 720 200 600 c f /MMultiply gs BT 0 g /F1 12 Tf 100 650 Td (m) Tj ET " +
            "/MNormal gs BT 0 g /F1 12 Tf 100 630 Td (n) Tj 3 Tr (i) Tj ET " +
            "/MMultiply gs BT 0 g /F1 12 Tf 3 Tr 100 610 Td (j) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: m is unevaluated; n has an unknown backdrop; the invisible glyphs only have the certain reason
        Assert.Equal(
            [PdfHiddenReasons.BlendModeUnevaluated, PdfHiddenReasons.BackdropUnknown, PdfHiddenReasons.InvisibleRenderMode, PdfHiddenReasons.InvisibleRenderMode],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.True(text.Letters[0].IsVisibilityUndetermined);
        Assert.True(text.Letters[1].IsVisibilityUndetermined);
        Assert.True(text.Letters[2].IsHidden);
        Assert.False(text.Letters[2].IsVisibilityUndetermined);
    }

    /// <summary>
    ///     Proves that a glyph with a color that cannot be reduced (a pattern) and a known mode on a known background gives
    ///     no reason, as it does under Normal.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_PatternColorUnderBlendMode_NoReason()
    {
        // Arrange: text in a pattern color space under Multiply on the white page
        using var document = Open("/MMultiply gs BT /Pattern cs /F1 12 Tf 72 700 Td (p) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: nothing is flagged
        Assert.Equal(PdfHiddenReasons.None, Assert.Single(text.Letters).HiddenReasons);
    }

    /// <summary>
    ///     Opens a one-page document with the test font and the blend mode graphics states.
    /// </summary>
    /// <param name="content">The page's content.</param>
    /// <returns>The opened document.</returns>
    private static PdfDocument Open(string content) =>
        OptionalContentTestFile.Open(content, resources: Resources);
}
