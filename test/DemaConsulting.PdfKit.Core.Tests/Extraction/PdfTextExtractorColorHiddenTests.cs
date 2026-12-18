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
    ///     is the same color as the white page, because a stroke is never the background; and that text the stroke
    ///     crosses, and a stroke over the text, leave the background unknown.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_WhiteTextInsideStrokeOnlyShapes_SameColorAsPage()
    {
        // Arrange: the repro (a white hairline box with white text), white text inside a ruled cell (black rules, a
        // rectangle and two lines), white text that a rule crosses, white text inside a filled box with a white border
        // (rectangle fill and stroke), and a black rule over white text
        using var document = Open(
            "1 1 1 RG 0 w 50 50 200 50 re S BT 1 1 1 rg /F1 12 Tf 60 70 Td (PAYLOAD) Tj ET " +
            "0 G 0.5 w 300 50 100 50 re S BT 1 g 310 70 Td (cell) Tj ET " +
            "0 G 1 w 100 200 m 300 200 l S 100 260 m 300 260 l S 100 200 m 100 260 l S BT 1 g 110 220 Td (rule) Tj ET " +
            "0 G 1 w 100 300 m 300 300 l S BT 1 g 110 296 Td (cross) Tj ET " +
            "0.5 g 1 G 2 w 50 400 100 60 re B BT 1 g 60 420 Td (b) Tj ET " +
            "BT 1 g 60 500 Td (over) Tj ET 0 G 2 w 50 502 m 150 502 l S");

        // Act: extract with the default options
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: PAYLOAD, cell, and rule are the page's white; cross is crossed by the rule (unknown); b is white on the
        // gray fill (a different color); over is white on the white page, and the stroke painted after it neither
        // changes that nor covers it
        Assert.Equal("PAYLOAD" + "cell" + "rule" + "cross" + "b" + "over", text.Text);
        var reasons = text.Letters.Select(letter => letter.HiddenReasons).ToArray();
        Assert.All(reasons.Take(7), reason => Assert.Equal(PdfHiddenReasons.SameColorAsBackground, reason));
        Assert.All(reasons.Skip(7).Take(8), reason => Assert.Equal(PdfHiddenReasons.SameColorAsBackground, reason));
        Assert.All(reasons.Skip(15).Take(5), reason => Assert.Equal(PdfHiddenReasons.None, reason));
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
    ///     judged against the opaque fill behind the text, and that text over an unknown background is never flagged.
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

        // Assert: by default only b (ratio 1.09 over its fill) is low contrast; at 1.5 a (1.4) is too; off flags none; c is over
        // an oval, so its background is unknown
        Assert.Equal([PdfHiddenReasons.None, PdfHiddenReasons.LowContrast, PdfHiddenReasons.None], byDefault.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.Equal([PdfHiddenReasons.LowContrast, PdfHiddenReasons.LowContrast, PdfHiddenReasons.None], strict.Letters.Select(letter => letter.HiddenReasons).ToArray());
        Assert.All(off.Letters, letter => Assert.Equal(PdfHiddenReasons.None, letter.HiddenReasons));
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
        // Arrange: 12-point text at 1 Tz (the glyph is 0.06 points wide), 4 Tz (0.24), 5 Tz (0.3), and 100 Tz, and a
        // line with large character and word spacing at 100 Tz
        using var document = Open(
            "BT /F1 12 Tf 1 Tz 72 700 Td (a) Tj 4 Tz (b) Tj 5 Tz (c) Tj 100 Tz (d) Tj ET " +
            "BT /F1 12 Tf 72 600 Td 100 Tc 50 Tw (a b) Tj ET");

        // Act: extract with the default options and with the check off
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var off = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { MinimumVisibleFontSize = 0 }, TestContext.Current.CancellationToken);

        // Assert: a and b are slivers (below a quarter of 1 point); c is 0.3 points wide; d and the spaced text are normal
        Assert.Equal(
            [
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
