using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests of the color heuristics of the PdfTextExtractor unit: strokes that are never a background
///     (<see cref="PdfHiddenReasons.SameColorAsBackground"/> inside hairline boxes and ruled cells), the conversion of
///     every color space to sRGB before comparing, <see cref="PdfHiddenReasons.LowContrast"/> with
///     <see cref="PdfTextExtractionOptions.MinimumContrast"/>, and the rendered size of
///     <see cref="PdfHiddenReasons.BelowMinimumSize"/>.
/// </summary>
/// <remarks>
///     Each test opens a hand-written one-page document (<see cref="OptionalContentTestFile"/>; 612 by 792 points, the
///     test font as <c>/F1</c>, which is 500 units wide per code with a descent and ascent of −200 and 800: a 12-point
///     glyph is 6 points wide and 12 points high).
/// </remarks>
public class PdfTextExtractorColorHiddenTests
{
    /// <summary>
    ///     The color spaces of the test documents: Lab, separations (a gold spot color, and the <c>None</c> colorant),
    ///     DeviceN, ICC based, indexed over Lab, and calibrated RGB.
    /// </summary>
    private const string Resources =
        OptionalContentTestFile.StandardResources +
        " /ExtGState << /Half << /ca 0.5 >> >>" +
        " /ColorSpace <<" +
        " /Lab [/Lab << /WhitePoint [0.9642 1 0.8249] /Range [-128 127 -128 127] >>]" +
        " /Spot [/Separation /Gold /DeviceCMYK << /FunctionType 2 /Domain [0 1] /N 1 /C0 [0 0 0 0] /C1 [0 0.2 0.8 0] >>]" +
        " /Nil [/Separation /None /DeviceGray << /FunctionType 2 /Domain [0 1] /N 1 /C0 [1] /C1 [0] >>]" +
        " /DN [/DeviceN [/Cyan /Magenta] /DeviceCMYK 20 0 R]" +
        " /Icc [/ICCBased 21 0 R]" +
        " /Idx [/Indexed [/Lab << /WhitePoint [0.9642 1 0.8249] /Range [-128 127 -128 127] >>] 1 <FF8080 008080>]" +
        " /Cal [/CalRGB << /WhitePoint [0.9505 1 1.089] /Gamma [2.2 2.2 2.2] /Matrix [0.4124 0.2126 0.0193 0.3576 0.7152 0.1192 0.1805 0.0722 0.9505] >>]" +
        " >>";

    /// <summary>
    ///     Proves the repro of the issue: white text inside a white hairline box, and inside the cells of a ruled table,
    ///     is the same color as the white page, because a stroke is never the background; that text a thin rule
    ///     crosses is still the page's white (a hairline does not change the background); and that a stroke painted
    ///     over the text neither changes that nor covers it.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_WhiteTextInsideStrokeOnlyShapes_SameColorAsPage()
    {
        // Arrange: the repro (a white hairline box with white text), white text inside a ruled cell (black rules, a
        // rectangle and two lines), white text that a 1-point rule crosses, white text inside a filled box with a white
        // border (rectangle fill and stroke), and a black rule over white text
        using var document = Open(
            "1 1 1 RG 0 w 50 50 200 50 re S BT 1 1 1 rg /F1 12 Tf 60 70 Td (PAYLOAD) Tj ET " +
            "0 G 0.5 w 300 50 100 50 re S BT 1 g 310 70 Td (cell) Tj ET " +
            "0 G 1 w 100 200 m 300 200 l S 100 260 m 300 260 l S 100 200 m 100 260 l S BT 1 g 110 220 Td (rule) Tj ET " +
            "0 G 1 w 100 300 m 300 300 l S BT 1 g 110 296 Td (cross) Tj ET " +
            "0.5 g 1 G 2 w 50 400 100 60 re B BT 1 g 60 420 Td (b) Tj ET " +
            "BT 1 g 60 500 Td (over) Tj ET 0 G 2 w 50 502 m 150 502 l S");

        // Act: extract with the default options
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: PAYLOAD, cell, rule, and cross are the page's white (the rule through cross is 1 point of its 12-point
        // box); b is white on the gray fill (a different color); over is white on the white page, and the stroke painted
        // after it neither changes that nor covers it
        Assert.Equal("PAYLOAD" + "cell" + "rule" + "cross" + "b" + "over", text.Text);
        var reasons = text.Letters.Select(letter => letter.HiddenReasons).ToArray();
        Assert.All(reasons.Take(20), reason => Assert.Equal(PdfHiddenReasons.SameColorAsBackground, reason));
        Assert.Equal(PdfHiddenReasons.None, reasons[20]);
        Assert.All(reasons.Skip(21), reason => Assert.Equal(PdfHiddenReasons.SameColorAsBackground, reason));
    }

    /// <summary>
    ///     Proves that text of the same color as a filled box with a border of another color is the box's color: the
    ///     fill is the background and the stroke around it is not.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_FilledBoxWithBorder_FillIsTheBackground()
    {
        // Arrange: a gray filled box with a black border, gray text and black text inside it
        using var document = Open("0.5 g 0 G 2 w 50 400 100 60 re B BT /F1 12 Tf 0.5 g 60 420 Td (g) Tj 0 g (k) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: only the gray text is the color of the fill
        Assert.Equal([PdfHiddenReasons.SameColorAsBackground, PdfHiddenReasons.None], text.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that the color of each color space is converted to sRGB before the comparison: white in Lab, a
    ///     separation at tint 0 (no ink), a DeviceN with all tints 0, an ICC based space, an indexed space over Lab,
    ///     calibrated RGB, and CMYK matches the white page; the same spaces with a dark color do not.
    /// </summary>
    /// <param name="color">The operators that set the fill color.</param>
    /// <param name="expected">Whether the text is the same color as the white page.</param>
    [Theory]
    [InlineData("/Lab cs 100 0 0 sc", true)]
    [InlineData("/Lab cs 50 0 0 sc", false)]
    [InlineData("/Lab cs 100 60 -60 sc", false)]
    [InlineData("/Spot cs 0 sc", true)]
    [InlineData("/Spot cs 1 sc", false)]
    [InlineData("/Nil cs 1 sc", true)]
    [InlineData("/DN cs 0 0 sc", true)]
    [InlineData("/DN cs 1 0 sc", false)]
    [InlineData("/Icc cs 1 1 1 sc", true)]
    [InlineData("/Icc cs 0 0 0 sc", false)]
    [InlineData("/Idx cs 0 sc", true)]
    [InlineData("/Idx cs 1 sc", false)]
    [InlineData("/Cal cs 1 1 1 sc", true)]
    [InlineData("/Cal cs 0.2 0.2 0.2 sc", false)]
    [InlineData("0 0 0 0 k", true)]
    [InlineData("0 0 0 1 k", false)]
    public void PdfTextExtractor_Extract_ColorSpaces_ConvertedToSrgbBeforeComparing(string color, bool expected)
    {
        // Arrange: one glyph on the white page in the color
        using var document = Open($"BT /F1 12 Tf 72 700 Td {color} (a) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the same color only when the color is white
        var letter = Assert.Single(text.Letters);
        Assert.Equal(expected, (letter.HiddenReasons & PdfHiddenReasons.SameColorAsBackground) != 0);
    }

    /// <summary>
    ///     Proves that the <c>None</c> colorant paints nothing, so text in it is the color of any background, and that
    ///     a spot color whose tint transform cannot be evaluated is the paper's white at tint 0 (no ink) and unknown
    ///     (never flagged) at any other tint.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_NoneColorantAndUnusableTransform_PaintsNothingOrNoInk()
    {
        // Arrange: text in the None colorant over a black fill, and a separation with a tint transform that is not a
        // function, at tint 0 and at tint 1, on the white page
        using var document = OptionalContentTestFile.Open(
            "0 g 0 600 200 100 re f BT /F1 12 Tf 10 650 Td /Nil cs 1 sc (a) Tj ET BT /F1 12 Tf 10 100 Td /Bad cs 0 sc (b) Tj 1 sc (c) Tj ET",
            resources: OptionalContentTestFile.StandardResources +
                " /ColorSpace << /Nil [/Separation /None /DeviceGray << /FunctionType 2 /Domain [0 1] /N 1 /C0 [1] /C1 [0] >>]" +
                " /Bad [/Separation /Gold /DeviceCMYK << /FunctionType 99 >>] >>");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: a (None) is the color of the black fill; b (no ink, transform unusable) is the white of the page; c is
        // unknown
        Assert.Equal(
            [PdfHiddenReasons.SameColorAsBackground, PdfHiddenReasons.SameColorAsBackground, PdfHiddenReasons.None],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that a fill in the <c>None</c> colorant leaves the background as it was: white text over such a fill on
    ///     the white page is still the color of the page, and gray text over it on a gray fill is still the color of that
    ///     fill, rather than the background becoming unknown.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_NoneColorantFill_LeavesTheBackgroundAsItWas()
    {
        // Arrange: white text over a None fill on the white page; gray text over a None fill on a gray fill; and white
        // text that a None stroke crosses on the white page
        using var document = Open(
            "/Nil cs 1 sc 50 600 200 100 re f BT /F1 12 Tf 1 g 60 620 Td (a) Tj ET " +
            "0.5 g 50 400 100 60 re f /Nil cs 1 sc 50 400 100 60 re f BT /F1 12 Tf 0.5 g 60 420 Td (b) Tj ET " +
            "/Nil CS 1 SC 4 w 50 200 100 60 re S BT /F1 12 Tf 1 g 47 220 Td (c) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: every glyph is the color of what is behind the None paint
        Assert.Equal(
            [PdfHiddenReasons.SameColorAsBackground, PdfHiddenReasons.SameColorAsBackground, PdfHiddenReasons.SameColorAsBackground],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves <see cref="PdfHiddenReasons.LowContrast"/> with the default minimum of 1.1: a light gray whose
    ///     contrast with white is below it is flagged, a color that matches within the tolerance is the same color
    ///     instead (never both), and light gray text such as 0.85 is not touched.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_DefaultMinimumContrast_FlagsOnlyAlmostInvisibleText()
    {
        // Arrange: grays 0.99 and 0.97 (the same color), 0.96 (contrast 1.09), 0.95 (1.12), 0.85 (1.42), and black on the
        // white page
        using var document = Open("BT /F1 12 Tf 72 700 Td 0.99 g (a) Tj 0.97 g (b) Tj 0.96 g (c) Tj 0.95 g (d) Tj 0.85 g (e) Tj 0 g (f) Tj ET");

        // Act: extract with the default options
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: a and b are the same color, c has low contrast, the others are not hidden
        Assert.Equal(
            [
                PdfHiddenReasons.SameColorAsBackground,
                PdfHiddenReasons.SameColorAsBackground,
                PdfHiddenReasons.LowContrast,
                PdfHiddenReasons.None,
                PdfHiddenReasons.None,
                PdfHiddenReasons.None,
            ],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal(1, text.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.LowContrast]);
        Assert.Equal(3, text.Statistics.HiddenGlyphCount);
    }

    /// <summary>
    ///     Proves that the minimum contrast moves the threshold, that 1 turns the check off, that low contrast is
    ///     judged against the opaque fill behind the text, and that near-white text over an unknown background is
    ///     undetermined, not low contrast.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_MinimumContrastOption_MovesTheThreshold()
    {
        // Arrange: gray 0.85 text on the page, gray 0.865 text on a 0.9 gray fill (contrast 1.09), and gray 0.96 text over an oval
        using var document = Open(
            "BT /F1 12 Tf 72 700 Td 0.85 g (a) Tj ET 0.9 g 50 600 100 50 re f BT /F1 12 Tf 60 620 Td 0.865 g (b) Tj ET " +
            "0.5 g 300 600 m 300 700 400 700 400 600 c f BT /F1 12 Tf 330 640 Td 0.96 g (c) Tj ET");

        // Act: extract with the default, with 1.5, and with 1 (off)
        var byDefault = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var strict = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { MinimumContrast = 1.5 }, TestContext.Current.CancellationToken);
        var off = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { MinimumContrast = 1 }, TestContext.Current.CancellationToken);

        // Assert: by default only b (ratio 1.09 over its fill) is low contrast; at 1.5 a (1.4) is too; off flags none of those; c is
        // over an oval, so its background is unknown and its near-white color makes its visibility undetermined at every setting
        Assert.Equal([PdfHiddenReasons.None, PdfHiddenReasons.LowContrast, PdfHiddenReasons.BackdropUnknown], byDefault.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal([PdfHiddenReasons.LowContrast, PdfHiddenReasons.LowContrast, PdfHiddenReasons.BackdropUnknown], strict.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal([PdfHiddenReasons.None, PdfHiddenReasons.None, PdfHiddenReasons.BackdropUnknown], off.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that low contrast needs every painted channel to be low: text that fills in a light gray but strokes in
    ///     black is not flagged, and that excluded handling drops low contrast text.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_LowContrastFillAndStroke_NeedsBothChannels()
    {
        // Arrange: light gray fill with a black stroke (fill and stroke mode), and light gray fill and stroke
        using var document = Open("BT /F1 12 Tf 72 700 Td 2 Tr 0.96 g 0 G (a) Tj 0.96 G (b) Tj ET");

        // Act: extract, keeping and excluding hidden text
        var kept = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var excluded = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude }, TestContext.Current.CancellationToken);

        // Assert: only b is low contrast, and excluding drops it
        Assert.Equal([PdfHiddenReasons.None, PdfHiddenReasons.LowContrast], kept.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal("a", excluded.Text);
    }

    /// <summary>
    ///     Proves that the minimum contrast is validated: 1 to 21 inclusive, 1.1 by default.
    /// </summary>
    /// <param name="value">The value.</param>
    [Theory]
    [InlineData(0.99)]
    [InlineData(21.5)]
    [InlineData(double.NaN)]
    [InlineData(double.NegativeInfinity)]
    public void PdfTextExtractionOptions_MinimumContrast_OutOfRange_ThrowsArgumentOutOfRangeException(double value)
    {
        // Act / Assert: refused when set
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTextExtractionOptions { MinimumContrast = value });
        Assert.Equal(1.1, PdfTextExtractionOptions.Default.MinimumContrast);
        Assert.Equal(21, new PdfTextExtractionOptions { MinimumContrast = 21 }.MinimumContrast);
    }

    /// <summary>
    ///     Proves that the size measure is the rendered glyph: a horizontal scaling that squeezes text to a sliver is
    ///     below the minimum size, normal scaling is not, and character and word spacing do not change the size.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_HorizontalScaling_SliverIsBelowMinimumSize()
    {
        // Arrange: 12-point text at 1 Tz (the horizontal em size is 0.12 points), 4 Tz (0.48), 5 Tz (0.6), 8 Tz (0.96), 9 Tz
        // (1.08), and 100 Tz, and a line with large character and word spacing at 100 Tz
        using var document = Open(
            "BT /F1 12 Tf 1 Tz 72 700 Td (a) Tj 4 Tz (b) Tj 5 Tz (c) Tj 8 Tz (d) Tj 9 Tz (e) Tj 100 Tz (f) Tj ET " +
            "BT /F1 12 Tf 72 600 Td 100 Tc 50 Tw (a b) Tj ET");

        // Act: extract with the default options and with the check off
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var off = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { MinimumVisibleFontSize = 0 }, TestContext.Current.CancellationToken);

        // Assert: a to d are squeezed under the 1-point minimum; e (1.08 points), f, and the spaced text are not
        Assert.Equal(
            [
                PdfHiddenReasons.BelowMinimumSize,
                PdfHiddenReasons.BelowMinimumSize,
                PdfHiddenReasons.BelowMinimumSize,
                PdfHiddenReasons.BelowMinimumSize,
                PdfHiddenReasons.None,
                PdfHiddenReasons.None,
                PdfHiddenReasons.None,
                PdfHiddenReasons.None,
                PdfHiddenReasons.None,
            ],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.All(off.Letters, letter => Assert.Equal(PdfHiddenReasons.None, letter.HiddenReasons));
        Assert.Equal(12, text.Letters[0].PointSize, 9);
    }

    /// <summary>
    ///     Proves the repro of issue 72: text squeezed with <c>10 Tz</c> or <c>20 Tz</c> at 12 points is below a
    ///     minimum of 3 points, while 25 Tz (exactly 3 points), 30 Tz, 80 Tz, and 100 Tz are not.
    /// </summary>
    /// <param name="scaling">The horizontal scaling in percent.</param>
    /// <param name="expected">Whether the text is below the minimum size.</param>
    [Theory]
    [InlineData(10, true)]
    [InlineData(20, true)]
    [InlineData(24, true)]
    [InlineData(25, false)]
    [InlineData(30, false)]
    [InlineData(80, false)]
    [InlineData(100, false)]
    public void PdfTextExtractor_Extract_TzSqueezedText_BelowMinimumSizeWithThreePointMinimum(int scaling, bool expected)
    {
        // Arrange: the repro text at the horizontal scaling, and a 3-point minimum
        using var document = Open(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"BT /F1 12 Tf {scaling} Tz 72 700 Td (PAYLOAD TEXT) Tj ET"));
        var options = new PdfTextExtractionOptions { MinimumVisibleFontSize = 3.0 };

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], options, TestContext.Current.CancellationToken);

        // Assert: every letter has the reason, or none does
        Assert.Equal("PAYLOAD TEXT", text.Text);
        Assert.All(text.Letters, letter => Assert.Equal(expected, (letter.HiddenReasons & PdfHiddenReasons.BelowMinimumSize) != 0));
    }

    /// <summary>
    ///     Proves that the measure is the em size from the full matrix and not the advance width: text in a text matrix
    ///     or a current transformation matrix that condenses x but keeps both em sizes above the minimum is not
    ///     flagged, while one that scales an axis below the minimum is.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_FullMatrix_CondensedAndSheared_NotFlaggedUnlessSmall()
    {
        // Arrange: 12-point text in a text matrix that squeezes x to 0.5 (6 points), text in a current transformation
        // matrix that scales x by 0.2 (2.4 points; above the default minimum of 1), and text squeezed to 0.05 by the
        // text matrix (0.6 points)
        using var document = Open(
            "BT /F1 12 Tf 0.5 0 0 1 72 700 Tm (a) Tj ET " +
            "q 0.2 0 0 1 0 0 cm BT /F1 12 Tf 1 0 0 1 360 600 Tm (b) Tj ET Q " +
            "BT /F1 12 Tf 0.05 0 0 1 72 500 Tm (c) Tj ET");

        // Act: extract with the default minimum and with a minimum of 3
        var byDefault = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var three = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { MinimumVisibleFontSize = 3.0 }, TestContext.Current.CancellationToken);

        // Assert: by default only c (0.6 points wide) is flagged; at 3 points b (2.4) is too, a (6) never
        Assert.Equal([PdfHiddenReasons.None, PdfHiddenReasons.None, PdfHiddenReasons.BelowMinimumSize], byDefault.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal([PdfHiddenReasons.None, PdfHiddenReasons.BelowMinimumSize, PdfHiddenReasons.BelowMinimumSize], three.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that a horizontal scaling of zero has a horizontal em size of zero, which is below the minimum, and
    ///     that a minimum of zero turns the check off.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ZeroTz_FlaggedBelowMinimumSize()
    {
        // Arrange: 12-point text at 0 Tz
        using var document = Open("BT /F1 12 Tf 0 Tz 72 700 Td (ab) Tj ET");

        // Act: extract with the default options and with the check off
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var off = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { MinimumVisibleFontSize = 0 }, TestContext.Current.CancellationToken);

        // Assert: flagged by default, not when the check is off
        Assert.Equal("ab", text.Text);
        Assert.All(text.Letters, letter => Assert.NotEqual(PdfHiddenReasons.None, letter.HiddenReasons & PdfHiddenReasons.BelowMinimumSize));
        Assert.All(off.Letters, letter => Assert.Equal(0, (int)(letter.HiddenReasons & PdfHiddenReasons.BelowMinimumSize)));
    }

    /// <summary>
    ///     Proves that the size is measured along the rotated axes of the glyph: rotated normal text is not small,
    ///     rotated tiny text is, and rotated text squeezed by the horizontal scaling is a sliver.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_RotatedText_MeasuredAlongItsAxes()
    {
        // Arrange: 12-point text rotated 90 degrees and 45 degrees, half-point text rotated 90 degrees, 12-point text
        // rotated 90 degrees at 1 Tz, and 12-point text in a matrix scaled 0.03 in x and 1 in y (0.18 points wide)
        using var document = Open(
            "BT /F1 12 Tf 0 1 -1 0 72 700 Tm (a) Tj 0.7071 0.7071 -0.7071 0.7071 172 700 Tm (b) Tj " +
            "/F1 0.5 Tf 0 1 -1 0 272 700 Tm (c) Tj /F1 12 Tf 1 Tz 0 1 -1 0 372 700 Tm (d) Tj 100 Tz 0.03 0 0 1 472 700 Tm (e) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: only c (0.5 points high), d (a sliver), and e (0.18 points wide) are below the minimum size
        Assert.Equal(
            [PdfHiddenReasons.None, PdfHiddenReasons.None, PdfHiddenReasons.BelowMinimumSize, PdfHiddenReasons.BelowMinimumSize, PdfHiddenReasons.BelowMinimumSize],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves the repro of issue 72, item 2: white text that a black hairline crosses on the white page is still
    ///     the color of the page, because a thin stroke does not change the background.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_HairlineCrossingWhiteText_SameColorAsPage()
    {
        // Arrange: the repro, a white page, a black 0.5-point line, then white text 12 points high that the line crosses
        using var document = Open("0 0 0 RG 0.5 w 50 75 m 300 75 l S BT 1 1 1 rg /F1 12 Tf 60 70 Td (PAYLOAD) Tj ET");

        // Act: extract with the default options
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: every letter is the color of the page
        Assert.Equal("PAYLOAD", text.Text);
        Assert.All(text.Letters, letter => Assert.Equal(PdfHiddenReasons.SameColorAsBackground, letter.HiddenReasons));
        Assert.Equal(7, text.Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.SameColorAsBackground]);
    }

    /// <summary>
    ///     Proves that a stroke is the background only in that it is not ignored once it covers more than half of the
    ///     glyph box: a line through the middle of a 12-point glyph box that is 5 points wide or less is ignored, and
    ///     one 7 points wide or more makes the background unknown (undetermined for white text).
    /// </summary>
    /// <param name="width">The line width in points.</param>
    /// <param name="expected">Whether the white text is still the color of the page.</param>
    [Theory]
    [InlineData("0.5", true)]
    [InlineData("1", true)]
    [InlineData("5", true)]
    [InlineData("7", false)]
    [InlineData("12", false)]
    [InlineData("30", false)]
    public void PdfTextExtractor_Extract_StraightStroke_BackgroundUnknownOnlyAboveHalfTheBox(string width, bool expected)
    {
        // Arrange: a black line of the width through the middle of the glyph box (y 67.6 to 79.6), then white text
        using var document = Open($"0 G {width} w 50 73.6 m 300 73.6 l S BT 1 g /F1 12 Tf 60 70 Td (a) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the page's white is the background for a thin line, and unknown for a line over half the box (white text over
        // an unknown background is undetermined)
        var letter = Assert.Single(text.Letters);
        Assert.Equal(expected ? PdfHiddenReasons.SameColorAsBackground : PdfHiddenReasons.BackdropUnknown, letter.HiddenReasons);
    }

    /// <summary>
    ///     Proves that several hairlines are summed: four 1-point rules cover a third of the 12-point glyph box and are
    ///     ignored, seven cover more than half and make the background unknown.
    /// </summary>
    /// <param name="count">The number of rules.</param>
    /// <param name="expected">Whether the white text is still the color of the page.</param>
    [Theory]
    [InlineData(4, true)]
    [InlineData(6, true)]
    [InlineData(7, false)]
    public void PdfTextExtractor_Extract_SeveralHairlines_SummedAgainstHalfTheBox(int count, bool expected)
    {
        // Arrange: rules 1 point thick, 1.5 points apart, across the glyph box, then white text
        var content = new System.Text.StringBuilder("0 G 0.5 w ");
        for (var rule = 0; rule < count; rule++)
        {
            content.Append(System.Globalization.CultureInfo.InvariantCulture, $"50 {68.5 + (rule * 1.5)} m 300 {68.5 + (rule * 1.5)} l S ");
        }

        content.Append("BT 1 g /F1 12 Tf 60 70 Td (a) Tj ET");
        using var document = Open(content.ToString());

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: ignored up to half of the box, unknown (undetermined for white text) above it
        var letter = Assert.Single(text.Letters);
        Assert.Equal(expected ? PdfHiddenReasons.SameColorAsBackground : PdfHiddenReasons.BackdropUnknown, letter.HiddenReasons);
    }

    /// <summary>
    ///     Proves that diagonal and curved strokes use the estimate: a hairline is ignored, and a stroke 14 points wide
    ///     through the middle of the glyph box makes the background unknown.
    /// </summary>
    /// <param name="path">The path operators.</param>
    /// <param name="width">The line width in points.</param>
    /// <param name="expected">Whether the white text is still the color of the page.</param>
    [Theory]
    [InlineData("50 40 m 80 100 l", "0.5", true)]
    [InlineData("40 50.6 m 86 96.6 l", "0.5", true)]
    [InlineData("40 50.6 m 86 96.6 l", "14", false)]
    [InlineData("50 60 m 55 90 70 60 75 90 c", "0.5", true)]
    [InlineData("50 60 m 55 90 70 60 75 90 c", "14", false)]
    public void PdfTextExtractor_Extract_DiagonalAndCurvedStroke_EstimatedAgainstHalfTheBox(string path, string width, bool expected)
    {
        // Arrange: the stroked path, then white text
        using var document = Open($"0 G {width} w {path} S BT 1 g /F1 12 Tf 60 70 Td (a) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: a thin stroke is ignored, a thick one makes the background unknown (undetermined for white text)
        var letter = Assert.Single(text.Letters);
        Assert.Equal(expected ? PdfHiddenReasons.SameColorAsBackground : PdfHiddenReasons.BackdropUnknown, letter.HiddenReasons);
    }

    /// <summary>
    ///     Proves that the background is the paint that covers the largest share of the glyph box: white text with a
    ///     third of its box on a black rectangle is on the white page, with three quarters on it is on black, and with
    ///     half on it (a tie) is unknown (undetermined); black text is judged by the same shares.
    /// </summary>
    /// <param name="fill">The black rectangle, from x 60 (the glyph box is x 60 to 66).</param>
    /// <param name="textColor">The operator that sets the text color.</param>
    /// <param name="expected">The expected reasons.</param>
    [Theory]
    [InlineData("60 60 2 40 re", "1 g", PdfHiddenReasons.SameColorAsBackground)]
    [InlineData("60 60 4.5 40 re", "1 g", PdfHiddenReasons.None)]
    [InlineData("60 60 3 40 re", "1 g", PdfHiddenReasons.BackdropUnknown)]
    [InlineData("60 60 4.5 40 re", "0 g", PdfHiddenReasons.SameColorAsBackground)]
    [InlineData("60 60 2 40 re", "0 g", PdfHiddenReasons.None)]
    public void PdfTextExtractor_Extract_PartialFill_BackgroundIsTheLargestShare(string fill, string textColor, PdfHiddenReasons expected)
    {
        // Arrange: a black rectangle over part of the glyph box, then text
        using var document = Open($"0 g {fill} f BT {textColor} /F1 12 Tf 60 70 Td (a) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the share decides
        var letter = Assert.Single(text.Letters);
        Assert.Equal(expected, letter.HiddenReasons);
    }

    /// <summary>
    ///     Proves that paint of an unknown color is ignored below a tenth of the glyph box and makes the background
    ///     unknown above it: white text over a curved fill that covers 80 percent of its box is not reported, over one
    ///     that covers under 2 percent is the color of the page.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_CurvedFillOverGlyph_UnknownOnlyAboveATenth()
    {
        // Arrange: a curved gray fill over most of the glyph box and white text, and one over a sliver of another
        using var document = Open(
            "0.5 g 60 70 m 60 80 66 80 66 70 c f BT 1 g /F1 12 Tf 60 70 Td (a) Tj ET " +
            "0.5 g 160 79 m 160 80 162 80 162 79 c f BT 1 g /F1 12 Tf 160 70 Td (b) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: a is over unknown paint (white text there is undetermined), b has a sliver of it that is ignored
        Assert.Equal([PdfHiddenReasons.BackdropUnknown, PdfHiddenReasons.SameColorAsBackground], text.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that a stroke older than an opaque fill that covers the whole glyph box lies beneath it and does not
    ///     count: white text on a white fill that covers a thick black line is the color of the fill.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ThickStrokeUnderOpaqueFill_DoesNotCount()
    {
        // Arrange: a thick black line, a white rectangle over it, white text on the rectangle
        using var document = Open("0 G 30 w 50 73.6 m 300 73.6 l S 1 g 40 40 100 100 re f BT /F1 12 Tf 60 70 Td (a) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the text is the color of the fill
        Assert.Equal(PdfHiddenReasons.SameColorAsBackground, Assert.Single(text.Letters).HiddenReasons);
    }

    /// <summary>
    ///     Proves that the probes of the backdrop query stay bounded for a glyph under hundreds of hairlines: every
    ///     query examines at most the constant bound of records, whatever the number of overlapping strokes.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_GlyphUnderManyHairlines_ProbesStayBounded()
    {
        // Arrange: 500 hairlines through the same glyph box (each a thin strip), then 50 white glyphs there
        var content = new System.Text.StringBuilder("0 G 0.5 w ");
        for (var rule = 0; rule < 500; rule++)
        {
            content.Append(System.Globalization.CultureInfo.InvariantCulture, $"60 {68 + ((rule % 100) * 0.1)} m 66 {68 + ((rule % 100) * 0.1)} l S ");
        }

        content.Append("BT 1 g /F1 12 Tf 60 70 Td ");
        for (var glyph = 0; glyph < 50; glyph++)
        {
            content.Append("1 0 0 1 60 70 Tm (a) Tj ");
        }

        content.Append("ET");
        using var document = Open(content.ToString());
        var page = document.Pages[0];
        var extractor = new PdfTextExtractor(page);

        // Act: run the page and read the result
        new PdfContentInterpreter(extractor).Run(page, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        var text = extractor.GetResult();

        // Assert: all glyphs were read, within the constant bound of probes per glyph
        Assert.Equal(50, text.Letters.Count);
        var bound = text.Letters.Count * 2L * (PaintTracker.MaxLargeRecords + (PaintTracker.MaxQueryCells * PaintTracker.MaxProbesPerList));
        Assert.True(extractor.PaintProbes <= bound, $"{extractor.PaintProbes} probes exceed {bound}");
    }

    /// <summary>
    ///     Proves that the work for stroked shapes is bounded: thousands of ruled cells (one record each) and white text in
    ///     the cells are extracted whole, the text is the color of the page in every cell, and the probes of the tracker
    ///     stay within their constant bound per glyph.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ThousandsOfStrokedCells_WorkStaysBounded()
    {
        // Arrange: a grid of 3,000 cells of 9 by 9 points ruled with hairline rectangles, then white text (4 points) in the
        // first 600 cells
        var content = new System.Text.StringBuilder();
        for (var cell = 0; cell < 3_000; cell++)
        {
            content.Append(System.Globalization.CultureInfo.InvariantCulture, $"0 G 0.5 w {5 + ((cell % 60) * 10)} {5 + ((cell / 60) * 10)} 9 9 re S ");
        }

        content.Append("BT /F1 4 Tf 1 g ");
        for (var cell = 0; cell < 600; cell++)
        {
            content.Append(System.Globalization.CultureInfo.InvariantCulture, $"1 0 0 1 {7 + ((cell % 60) * 10)} {7 + ((cell / 60) * 10)} Tm (a) Tj ");
        }

        content.Append("ET");
        using var document = Open(content.ToString());
        var page = document.Pages[0];
        var extractor = new PdfTextExtractor(page);

        // Act: run the page and read the result
        new PdfContentInterpreter(extractor).Run(page, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        var text = extractor.GetResult();

        // Assert: every glyph is white on the white page of its cell, within the constant bound of probes per glyph
        Assert.Equal(600, text.Letters.Count);
        Assert.All(text.Letters, letter => Assert.Equal(PdfHiddenReasons.SameColorAsBackground, letter.HiddenReasons));
        var bound = text.Letters.Count * 2L * (PaintTracker.MaxLargeRecords + (PaintTracker.MaxQueryCells * PaintTracker.MaxProbesPerList));
        Assert.True(extractor.PaintProbes <= bound, $"{extractor.PaintProbes} probes exceed {bound}");
    }

    /// <summary>
    ///     Opens a one-page document with the test font, the graphics state, and the color spaces.
    /// </summary>
    /// <param name="content">The page's content.</param>
    /// <returns>The opened document.</returns>
    private static PdfDocument Open(string content) =>
        OptionalContentTestFile.Open(content, resources: Resources, more: AddObjects);

    /// <summary>
    ///     Adds the objects of the test documents: the tint transform 20 of the DeviceN space (a PostScript function that
    ///     gives cyan and magenta from its two tints) and the ICC profile stream 21 (three components; the profile
    ///     data is not read).
    /// </summary>
    /// <param name="builder">The file builder.</param>
    private static void AddObjects(PdfTestFileBuilder builder) => builder
        .Stream(20, "/FunctionType 4 /Domain [0 1 0 1] /Range [0 1 0 1 0 1 0 1]", PdfTestFileBuilder.Latin1("{ 0 0 }"))
        .Stream(21, "/N 3 /Alternate /DeviceRGB", [0, 1, 2, 3]);
}
