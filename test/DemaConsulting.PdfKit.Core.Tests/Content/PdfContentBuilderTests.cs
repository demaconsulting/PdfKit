using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Content;

/// <summary>
///     Unit tests for the <see cref="PdfContentBuilder"/> class.
/// </summary>
/// <remarks>
///     Each test drives a builder that writes to a <see cref="RecordingContentTarget"/>, a test double standing in
///     for a page, and compares the exact content-stream text. The resource registry, the resource cache, the
///     standard fonts, and images are documented dependencies used as they are.
/// </remarks>
public class PdfContentBuilderTests
{
    /// <summary>
    ///     Proves that the special and general graphics state operators are written with their operands.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_GraphicsState_AllOperators_WrittenInOrder()
    {
        // Arrange: a builder
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);

        // Act: save, transform in every way, set every line parameter, restore, and finish
        builder.SaveState()
            .Transform(new PdfMatrix(1, 0, 0, 1, 10, 20))
            .Translate(72, -36.5)
            .Scale(2, 0.5)
            .Rotate(90)
            .SetLineWidth(1.25)
            .SetLineCap(PdfLineCap.Round)
            .SetLineJoin(PdfLineJoin.Bevel)
            .SetMiterLimit(4)
            .SetDashPattern([3, 1.5], 2)
            .SetDashPattern([], 0)
            .RestoreState()
            .Finish();

        // Assert: one operator per line, whole numbers as integers
        Assert.Equal(
            "q\n1 0 0 1 10 20 cm\n1 0 0 1 72 -36.5 cm\n2 0 0 0.5 0 0 cm\n0 1 -1 0 0 0 cm\n1.25 w\n1 J\n2 j\n4 M\n" +
            "[3 1.5] 2 d\n[] 0 d\nQ\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that fill and stroke colors use the operators of their color space.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_Colors_EachSpace_WritesFillAndStrokeOperators()
    {
        // Arrange: a builder
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);

        // Act: set a gray, RGB, and CMYK fill and stroke color
        builder.SetFillColor(PdfColor.FromGray(0.5))
            .SetStrokeColor(PdfColor.Black)
            .SetFillColor(PdfColor.FromRgb(1, 0, 0.25))
            .SetStrokeColor(PdfColor.FromRgbBytes(255, 0, 0))
            .SetFillColor(PdfColor.FromCmyk(0, 1, 0.5, 0))
            .SetStrokeColor(PdfColor.FromCmyk(0.1, 0.2, 0.3, 0.4))
            .Finish();

        // Assert: g/G, rg/RG, k/K
        Assert.Equal(
            "0.5 g\n0 G\n1 0 0.25 rg\n1 0 0 RG\n0 1 0.5 0 k\n0.1 0.2 0.3 0.4 K\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that every path construction, painting, and clipping operator is written.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_Paths_ConstructionPaintingAndClipping_WritesOperators()
    {
        // Arrange: a builder
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);

        // Act: construct and paint paths with every operator and fill rule
        builder.MoveTo(0, 0).LineTo(10, 0).CurveTo(1, 2, 3, 4, 5, 6).CurveToFromCurrent(7, 8, 9, 10)
            .CurveToEnd(11, 12, 13, 14).ClosePath().Stroke()
            .Rectangle(1, 2, 3, 4).CloseAndStroke()
            .Rectangle(0, 0, 1, 1).Fill()
            .Rectangle(0, 0, 1, 1).Fill(PdfFillRule.EvenOdd)
            .Rectangle(0, 0, 1, 1).FillAndStroke()
            .Rectangle(0, 0, 1, 1).FillAndStroke(PdfFillRule.EvenOdd)
            .Rectangle(0, 0, 1, 1).CloseFillAndStroke()
            .Rectangle(0, 0, 1, 1).CloseFillAndStroke(PdfFillRule.EvenOdd)
            .SaveState().Rectangle(0, 0, 5, 5).Clip().EndPath()
            .Rectangle(1, 1, 2, 2).Clip(PdfFillRule.EvenOdd).Fill().RestoreState()
            .Finish();

        // Assert: the operators in order
        Assert.Equal(
            "0 0 m\n10 0 l\n1 2 3 4 5 6 c\n7 8 9 10 v\n11 12 13 14 y\nh\nS\n1 2 3 4 re\ns\n0 0 1 1 re\nf\n" +
            "0 0 1 1 re\nf*\n0 0 1 1 re\nB\n0 0 1 1 re\nB*\n0 0 1 1 re\nb\n0 0 1 1 re\nb*\n" +
            "q\n0 0 5 5 re\nW\nn\n1 1 2 2 re\nW*\nf\nQ\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that a circle and an ellipse are written as four Bézier curves with control points at κ times the
    ///     radius, starting at the rightmost point.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_Ellipse_CircleAndEllipse_WritesFourBezierCurves()
    {
        // Arrange: a builder
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);

        // Act: a circle of radius 10 at the origin and an ellipse of radii 20 and 10 at (100, 50)
        builder.Circle(0, 0, 10).Fill().Ellipse(100, 50, 20, 10).Stroke().Finish();

        // Assert: κ = 0.5522847498, so the control points are 5.522847498 (and 11.045694996) from the axes
        Assert.Equal(
            "10 0 m\n10 5.522847498 5.522847498 10 0 10 c\n-5.522847498 10 -10 5.522847498 -10 0 c\n" +
            "-10 -5.522847498 -5.522847498 -10 0 -10 c\n5.522847498 -10 10 -5.522847498 10 0 c\nh\nf\n" +
            "120 50 m\n120 55.522847498 111.045694996 60 100 60 c\n88.954305004 60 80 55.522847498 80 50 c\n" +
            "80 44.477152502 88.954305004 40 100 40 c\n111.045694996 40 120 44.477152502 120 50 c\nh\nS\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that a rounded rectangle is written as four edges and four quarter arcs, that its radius is limited
    ///     to half the smaller side, and that a zero radius writes a plain rectangle.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_RoundedRectangle_RadiusCases_WritesArcsOrRectangle()
    {
        // Arrange: a builder
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);

        // Act: radius 10 on a 100 × 40 rectangle given from its top-right corner, a too-large radius on a 20 × 10
        // rectangle and on a 10 × 10 square, and radius 0
        builder.RoundedRectangle(100, 40, -100, -40, 10).Fill()
            .RoundedRectangle(0, 0, 20, 10, 50).Fill()
            .RoundedRectangle(0, 0, 10, 10, 50).Fill()
            .RoundedRectangle(0, 0, 20, 10, 0).Fill()
            .Finish();

        // Assert: normalized corners, arcs with control points κ·r from the corners, the radius limited to 5 with
        // the vertical edges of the pill and every edge of the circle left out (no zero-length lines)
        Assert.Equal(
            "10 0 m\n90 0 l\n95.522847498 0 100 4.477152502 100 10 c\n100 30 l\n" +
            "100 35.522847498 95.522847498 40 90 40 c\n10 40 l\n4.477152502 40 0 35.522847498 0 30 c\n0 10 l\n" +
            "0 4.477152502 4.477152502 0 10 0 c\nh\nf\n" +
            "5 0 m\n15 0 l\n17.761423749 0 20 2.238576251 20 5 c\n20 7.761423749 17.761423749 10 15 10 c\n" +
            "5 10 l\n2.238576251 10 0 7.761423749 0 5 c\n0 2.238576251 2.238576251 0 5 0 c\nh\nf\n" +
            "5 0 m\n7.761423749 0 10 2.238576251 10 5 c\n10 7.761423749 7.761423749 10 5 10 c\n" +
            "2.238576251 10 0 7.761423749 0 5 c\n0 2.238576251 2.238576251 0 5 0 c\nh\nf\n" +
            "0 0 20 10 re\nf\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that the text object, text state, positioning, and showing operators are written, with the text
    ///     encoded in the font and the font registered under a resource name.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_Text_AllOperators_WrittenWithEncodedText()
    {
        // Arrange: a builder
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);

        // Act: a text object using every text operator
        builder.BeginText()
            .SetFont(PdfStandardFont.Helvetica, 12)
            .SetCharacterSpacing(0.5)
            .SetWordSpacing(1)
            .SetHorizontalScaling(90)
            .SetTextLeading(14)
            .SetTextRenderingMode(PdfTextRenderingMode.FillStroke)
            .SetTextRise(-2)
            .MoveText(72, 700)
            .MoveTextAndSetLeading(0, -14)
            .SetTextMatrix(new PdfMatrix(1, 0, 0, 1, 72, 600))
            .NextLine()
            .ShowText("Caf\u00E9 (1) \\ \u20AC")
            .NextLineShowText("next")
            .NextLineShowText(2, 0.25, "spaced")
            .EndText()
            .Finish();

        // Assert: WinAnsi codes (é = 0xE9, € = 0x80) with escaped delimiters, and the font named /F1
        Assert.Equal(
            "BT\n/F1 12 Tf\n0.5 Tc\n1 Tw\n90 Tz\n14 TL\n2 Tr\n-2 Ts\n72 700 Td\n0 -14 TD\n1 0 0 1 72 600 Tm\nT*\n" +
            "(Caf\u00E9 \\(1\\) \\\\ \u0080) Tj\n(next) '\n2 0.25 (spaced) \"\nET\n",
            target.Text);
        Assert.IsType<PdfReference>(target.Category("Font")["F1"]);
    }

    /// <summary>
    ///     Proves that kerned text is written as a TJ array with the negated kerning values of the font, and that
    ///     text without kerned pairs is written with Tj.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_ShowText_Kerning_WritesAdjustmentsFromFont()
    {
        // Arrange: a builder with Helvetica, whose AFM kerns A V by -70 and V A by -80
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target).BeginText().SetFont(PdfStandardFont.Helvetica, 10);

        // Act: show texts with and without kerning
        builder.ShowText("AVA", kerning: true).ShowText("Hi", kerning: true).ShowText("AV").EndText().Finish();

        // Assert: adjustments only where the font kerns, and plain Tj otherwise
        Assert.Equal("BT\n/F1 10 Tf\n[(A) 70 (V) 80 (A)] TJ\n(Hi) Tj\n(AV) Tj\nET\n", target.Text);
    }

    /// <summary>
    ///     Proves that the adjustments of a kerned <c>TJ</c> are the negated pair adjustments the font reports by
    ///     character, in thousandths of the font size, whatever the font size.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_ShowText_Kerning_AdjustmentsEqualNegatedGetKerning()
    {
        // Arrange: a builder with Times Roman at 8 points
        const double size = 8;
        var font = PdfStandardFont.TimesRoman;
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target).BeginText().SetFont(font, size);

        // Act: show a kerned text and compute the pair adjustments from the public lookup
        builder.ShowText("AVA", kerning: true).EndText().Finish();
        var first = -font.GetKerning('A', 'V', size) * 1000.0 / size;
        var second = -font.GetKerning('V', 'A', size) * 1000.0 / size;

        // Assert: the adjustments are the AFM pair values (A V and V A are both kerned by -135 in Times Roman) and
        // the TJ array holds exactly those adjustments
        Assert.Equal(135.0, first, 9);
        Assert.Equal(135.0, second, 9);
        Assert.Equal("BT\n/F1 8 Tf\n[(A) 135 (V) 135 (A)] TJ\nET\n", target.Text);
    }

    /// <summary>
    ///     Proves that text kerned by a GPOS table is written as a TJ array with the negated GPOS adjustments, so the
    ///     drawn width matches the measured width, and that the font's kern table is not applied on top.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_ShowText_GposKerning_WritesAdjustmentsFromGpos()
    {
        // Arrange: a builder with a synthetic font whose GPOS kerns A V (-90, format 1) and V B (-40, format 2), and
        // whose kern table kerns A V and V A differently
        var gpos = SyntheticFontBuilder.GposKern(
            SyntheticFontBuilder.PairPosFormat1([(SyntheticFontBuilder.AGlyph, [(SyntheticFontBuilder.VGlyph, -90)])]),
            SyntheticFontBuilder.PairPosFormat2(
                [SyntheticFontBuilder.VGlyph],
                [(SyntheticFontBuilder.VGlyph, 1)],
                [(SyntheticFontBuilder.BGlyph, 1)],
                [[0, 0], [0, -40]]));
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().AddTable("GPOS", gpos).Build());
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target).BeginText().SetFont(font, 10);

        // Act: show kerned text, text whose only pair the kern table kerns, and text without kerning
        builder.ShowText("AVB", kerning: true).ShowText("VA", kerning: true).ShowText("AVB").EndText().Finish();

        // Assert: TJ adjustments from GPOS only, Tj where there is no GPOS pair or kerning is off
        Assert.Equal(
            "BT\n/F1 10 Tf\n[(\0\u0001) 90 (\0\u0003) 40 (\0\u0002)] TJ\n(\0\u0003\0\u0001) Tj\n(\0\u0001\0\u0003\0\u0002) Tj\nET\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that explicit TJ items are encoded and written with their adjustments.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_ShowText_Items_WritesTextArray()
    {
        // Arrange: a builder with a font set
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target).BeginText().SetFont(PdfStandardFont.Courier, 9);

        // Act: show texts and adjustments, using both conversions and the named factories
        builder.ShowText("W", -250, "o", PdfTextItem.FromDouble(33.5), PdfTextItem.FromString("rd")).EndText().Finish();

        // Assert: the array in order
        Assert.Equal("BT\n/F1 9 Tf\n[(W) -250 (o) 33.5 (rd)] TJ\nET\n", target.Text);
    }

    /// <summary>
    ///     Proves that TJ items are all checked before any glyph is recorded as used by the font, so refused items
    ///     record nothing and accepted items record their glyphs once.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_ShowText_ItemsWithInvalidLaterItem_RecordsNoGlyphs()
    {
        // Arrange: a builder that rejects unmappable characters, in a text object with a font that records its use
        var target = new RecordingContentTarget();
        var font = new RecordingFont();
        var builder = new PdfContentBuilder(target) { UnmappableCharacters = PdfUnmappableCharacterHandling.Throw };
        var text = builder.BeginText().SetFont(font, 10);

        // Act: items whose last item is a null text, has an unmappable character, or is not finite; then valid items
        Assert.Throws<ArgumentException>(() => text.ShowText("A", PdfTextItem.FromString(null!)));
        Assert.Throws<ArgumentException>(() => text.ShowText("A", -50, "AxB"));
        Assert.Throws<ArgumentOutOfRangeException>(() => text.ShowText("B", double.NaN));
        var recordedByRefusedCalls = font.Resource!.Uses.Count;
        text.ShowText("A", -50, "BA").EndText().Finish();

        // Assert: nothing recorded by the refused calls, each text of the accepted call recorded, and only the
        // accepted call written
        Assert.Equal(0, recordedByRefusedCalls);
        Assert.Equal(["A", "BA"], font.Resource.Uses);
        Assert.Equal("BT\n/F1 10 Tf\n[(A) -50 (BA)] TJ\nET\n", target.Text);
    }

    /// <summary>
    ///     Proves that characters a font cannot encode are substituted by default and rejected when the builder is
    ///     set to throw, and that the symbolic fonts use their built-in encodings.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_ShowText_UnmappableAndSymbolic_SubstitutesOrThrows()
    {
        // Arrange: a builder showing Symbol and Helvetica text
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target).BeginText().SetFont(PdfStandardFont.Symbol, 10).ShowText("\u03B1\u03B2");
        builder.SetFont(PdfStandardFont.Helvetica, 10).ShowText("a\u4E2D");

        // Act: switch to throwing and show an unmappable character
        builder.UnmappableCharacters = PdfUnmappableCharacterHandling.Throw;
        var error = Assert.Throws<ArgumentException>(() => builder.ShowText("\u4E2D"));
        builder.EndText().Finish();

        // Assert: Symbol codes for α and β, a question mark for the CJK character, and nothing for the refused text
        Assert.Contains("U+4E2D", error.Message, StringComparison.Ordinal);
        Assert.Equal("BT\n/F1 10 Tf\n(ab) Tj\n/F2 10 Tf\n(a?) Tj\nET\n", target.Text);
    }

    /// <summary>
    ///     Proves that text shown with an embedded font by every text operator is wrapped in a span whose replacement
    ///     text is the shown text when a glyph is shared with a character recorded first (the no-break space on the
    ///     space glyph), and that text whose glyphs map back is written without the span.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_ShowText_EmbeddedFontSharedGlyph_WritesActualTextSpan()
    {
        // Arrange: a builder with the synthetic embedded font, whose space and no-break space share one glyph
        var target = new RecordingContentTarget();
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        var builder = new PdfContentBuilder(target).BeginText().SetFont(font, 12);

        // Act: show "A B", which records the shared glyph as a space; then the no-break space with each operator:
        // Tj, kerned TJ (only A V is kerned), TJ items, ', and "
        builder.ShowText("A B")
            .ShowText("A\u00A0B")
            .ShowText("AV\u00A0", kerning: true)
            .ShowText("A", -50, "\u00A0")
            .NextLineShowText("\u00A0")
            .NextLineShowText(1, 0, "\u00A0")
            .EndText()
            .Finish();

        // Assert: the shared glyph keeps the first text recorded for it
        var resource = Assert.IsType<EmbeddedFontResource>(target.ResourceCache.GetFont(font));
        Assert.True(resource.TryGetText(SyntheticFontBuilder.SpaceGlyph, out var spaceText));
        Assert.Equal(" ", spaceText);

        // Assert: "A B" maps back and has no span; every text with the no-break space would extract a space, so each
        // operator is wrapped whole in a span with the shown text (UTF-16BE, since U+00A0 is not in PDFDocEncoding)
        Assert.Equal(
            "BT\n/F1 12 Tf\n(\0\u0001\0\b\0\u0002) Tj\n" +
            "/Span <</ActualText <FEFF004100A00042>>> BDC\n(\0\u0001\0\b\0\u0002) Tj\nEMC\n" +
            "/Span <</ActualText <FEFF0041005600A0>>> BDC\n[(\0\u0001) 80 (\0\u0003\0\b)] TJ\nEMC\n" +
            "/Span <</ActualText <FEFF004100A0>>> BDC\n[(\0\u0001) -50 (\0\b)] TJ\nEMC\n" +
            "/Span <</ActualText <FEFF00A0>>> BDC\n(\0\b) '\nEMC\n" +
            "/Span <</ActualText <FEFF00A0>>> BDC\n1 0 (\0\b) \"\nEMC\nET\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that text shown with an embedded font is wrapped in a span when a glyph run mapped one of its
    ///     glyphs first to another text, and that text whose glyphs map back, a character beyond the Basic
    ///     Multilingual Plane (one glyph for a surrogate pair), and an empty text are written without the span.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_ShowText_EmbeddedFontGlyphMappedByGlyphRun_WritesActualTextSpan()
    {
        // Arrange: a builder with the synthetic embedded font
        var target = new RecordingContentTarget();
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        var builder = new PdfContentBuilder(target).BeginText().SetFont(font, 12);

        // Act: a glyph run whose cluster maps the A glyph to "A" with a combining dieresis; then plain texts
        builder.ShowGlyphs(new PdfGlyphRun(
            [SyntheticFontBuilder.ZGlyph, SyntheticFontBuilder.AGlyph, SyntheticFontBuilder.DieresisGlyph],
            "AVA\u0308",
            [0, 2, 2]));
        builder.ShowText("A").ShowText("V").ShowText("\U0001F600").ShowText(string.Empty).EndText().Finish();
        target.ResourceCache.CompleteFonts((id, value) => target.Objects.Objects[id.Number - 1] = value);

        // Assert: the A glyph keeps the text of the glyph run in the map
        var type0 = Assert.IsType<PdfDictionary>(target.Objects.Objects[0]);
        var map = ToUnicodeTestParser.Parse(TestImageCollector.Inflate(target.Objects.GetStream(type0["ToUnicode"])));
        Assert.Equal(
            new Dictionary<int, string>
            {
                [0] = string.Empty,
                [SyntheticFontBuilder.AGlyph] = "A\u0308",
                [SyntheticFontBuilder.VGlyph] = "V",
                [SyntheticFontBuilder.DieresisGlyph] = string.Empty,
                [SyntheticFontBuilder.SmileGlyph] = "\U0001F600",
                [SyntheticFontBuilder.ZGlyph] = "AV",
            },
            map);

        // Assert: "A" would extract the run's text, so it is a span with "A"; V, the emoji, and the empty text are not
        Assert.Equal(
            "BT\n/F1 12 Tf\n/Span <</ActualText <FEFF0041005600410308>>> BDC\n(\0\u0007\0\u0001\0\u0005) Tj\nEMC\n" +
            "/Span <</ActualText (A)>> BDC\n(\0\u0001) Tj\nEMC\n(\0\u0003) Tj\n(\0\u0006) Tj\n() Tj\nET\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that text with characters an embedded font lacks, substituted by .notdef (which has no text), is
    ///     wrapped in a span whose replacement text is the original text, with a lone surrogate as U+FFFD, and that
    ///     a text refused under <see cref="PdfUnmappableCharacterHandling.Throw"/> writes nothing.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_ShowText_EmbeddedFontUnmappable_WritesOriginalTextAsActualText()
    {
        // Arrange: a builder with the synthetic embedded font, which has no CJK characters
        var target = new RecordingContentTarget();
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        var builder = new PdfContentBuilder(target).BeginText().SetFont(font, 12);

        // Act: show a CJK character and a lone surrogate, both substituted; then refuse a CJK character
        builder.ShowText("A\u4E2D").ShowText("A\uD800");
        builder.UnmappableCharacters = PdfUnmappableCharacterHandling.Throw;
        Assert.Throws<ArgumentException>(() => builder.ShowText("\u4E2D"));
        builder.EndText().Finish();
        target.ResourceCache.CompleteFonts((id, value) => target.Objects.Objects[id.Number - 1] = value);

        // Assert: .notdef has no text in the map
        var type0 = Assert.IsType<PdfDictionary>(target.Objects.Objects[0]);
        var map = ToUnicodeTestParser.Parse(TestImageCollector.Inflate(target.Objects.GetStream(type0["ToUnicode"])));
        Assert.Equal(new Dictionary<int, string> { [0] = string.Empty, [SyntheticFontBuilder.AGlyph] = "A" }, map);

        // Assert: each substituted text is a span with the original text (the lone surrogate as U+FFFD), and the
        // refused text writes nothing
        Assert.Equal(
            "BT\n/F1 12 Tf\n/Span <</ActualText <FEFF00414E2D>>> BDC\n(\0\u0001\0\0) Tj\nEMC\n" +
            "/Span <</ActualText <FEFF0041FFFD>>> BDC\n(\0\u0001\0\0) Tj\nEMC\nET\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that the font in effect is restored by Q, so text after Q needs a font set before the matching q.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_SetFont_RestoredByRestoreState_TracksFontInEffect()
    {
        // Arrange: a font set inside q … Q, and another before it
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);
        builder.SaveState().BeginText().SetFont(PdfStandardFont.TimesRoman, 10).EndText().RestoreState();

        // Act / Assert: after Q no font is in effect, so showing text is refused; a page-level font then works
        builder.BeginText();
        Assert.Throws<InvalidOperationException>(() => builder.ShowText("x"));
        builder.EndText().SetFont(PdfStandardFont.Courier, 8).BeginText().ShowText("x").EndText().Finish();
        Assert.Equal("q\nBT\n/F1 10 Tf\nET\nQ\nBT\nET\n/F2 8 Tf\nBT\n(x) Tj\nET\n", target.Text);
    }

    /// <summary>
    ///     Proves that a glyph run is written as its glyph IDs, with TJ adjustments for custom advances and
    ///     horizontal offsets, Ts for vertical offsets scaled by the font size, and the rise in effect restored.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_ShowGlyphs_AdvancesAndOffsets_WritesTjAndRestoresRise()
    {
        // Arrange: a builder with the synthetic embedded font at 10 points and a rise of 2
        var target = new RecordingContentTarget();
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        var builder = new PdfContentBuilder(target).BeginText().SetFont(font, 10).SetTextRise(2);

        // Arrange: A, a zero-advance dieresis moved back by 450 and up by 120, and V; then a lowered emoji
        var marked = new PdfGlyphRun(
            [SyntheticFontBuilder.AGlyph, SyntheticFontBuilder.DieresisGlyph, SyntheticFontBuilder.VGlyph],
            advances: [600, 0, 580],
            offsets: [default, new PdfPoint(-450, 120), default]);
        var lowered = new PdfGlyphRun([SyntheticFontBuilder.SmileGlyph], offsets: [new PdfPoint(0, -200)]);

        // Act: show both runs and a plain one
        builder.ShowGlyphs(marked).ShowGlyphs(lowered).ShowGlyphs(new PdfGlyphRun([1, 2])).EndText().Finish();

        // Assert: A on the baseline with Tj; the mark at rise 2 + 1.2 moved left by 450; V back at rise 2 moved right
        // by 150; the emoji at rise 2 - 2 and the rise restored to 2 afterwards; the plain run with one Tj
        Assert.Equal(
            "BT\n/F1 10 Tf\n2 Ts\n(\0\u0001) Tj\n3.2 Ts\n[450 (\0\u0005)] TJ\n2 Ts\n[-150 (\0\u0003)] TJ\n" +
            "0 Ts\n(\0\u0006) Tj\n2 Ts\n(\0\u0001\0\u0002) Tj\nET\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that a glyph run records its glyphs with the font, with each cluster's text on the first glyph of
    ///     the cluster, so the completed font's ToUnicode map gives the run's text back, and that a run with a glyph
    ///     without text of its own is wrapped in a span whose replacement text is the run's text.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_ShowGlyphs_Clusters_RecordsGlyphsAndClusterText()
    {
        // Arrange: a builder with the synthetic embedded font
        var target = new RecordingContentTarget();
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        var builder = new PdfContentBuilder(target).BeginText().SetFont(font, 12);

        // Act: show "AV" as the Z glyph (a ligature) and "A" + combining dieresis as A and the dieresis glyph; then
        // the ligature alone, whose only glyph carries the whole text
        builder.ShowGlyphs(new PdfGlyphRun(
            [SyntheticFontBuilder.ZGlyph, SyntheticFontBuilder.AGlyph, SyntheticFontBuilder.DieresisGlyph],
            "AVA\u0308",
            [0, 2, 2]));
        builder.ShowGlyphs(new PdfGlyphRun([SyntheticFontBuilder.ZGlyph], "AV", [0])).EndText().Finish();
        target.ResourceCache.CompleteFonts((id, value) => target.Objects.Objects[id.Number - 1] = value);

        // Assert: the glyphs are used, and the map holds each cluster's text once, on its first glyph, and no text for
        // the dieresis and .notdef
        var resource = Assert.IsType<EmbeddedFontResource>(target.ResourceCache.GetFont(font));
        Assert.Equal([0, 1, 5, 7], resource.UsedGlyphs);
        var type0 = Assert.IsType<PdfDictionary>(target.Objects.Objects[0]);
        var map = ToUnicodeTestParser.Parse(TestImageCollector.Inflate(target.Objects.GetStream(type0["ToUnicode"])));
        Assert.Equal(new Dictionary<int, string> { [0] = string.Empty, [7] = "AV", [1] = "A\u0308", [5] = string.Empty }, map);

        // Assert: the first run, whose dieresis has no text, is a span with the run's text (UTF-16BE); the second is not
        Assert.Equal(
            "BT\n/F1 12 Tf\n/Span <</ActualText <FEFF0041005600410308>>> BDC\n(\0\u0007\0\u0001\0\u0005) Tj\nEMC\n" +
            "(\0\u0007) Tj\nET\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that a right-to-left run in visual order, whose every glyph carries text, is wrapped in a span with
    ///     the run's text, because the ToUnicode texts in the order shown spell the text backwards.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_ShowGlyphs_RightToLeftVisualOrder_WritesActualTextSpan()
    {
        // Arrange: a builder with the synthetic embedded font
        var target = new RecordingContentTarget();
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        var builder = new PdfContentBuilder(target).BeginText().SetFont(font, 12);

        // Act: show "ABV" in visual order, V B A, with decreasing clusters, so each glyph gets one letter
        builder.ShowGlyphs(new PdfGlyphRun(
            [SyntheticFontBuilder.VGlyph, SyntheticFontBuilder.BGlyph, SyntheticFontBuilder.AGlyph],
            "ABV",
            [2, 1, 0])).EndText().Finish();
        target.ResourceCache.CompleteFonts((id, value) => target.Objects.Objects[id.Number - 1] = value);

        // Assert: the map gives each glyph its own letter
        var type0 = Assert.IsType<PdfDictionary>(target.Objects.Objects[0]);
        var map = ToUnicodeTestParser.Parse(TestImageCollector.Inflate(target.Objects.GetStream(type0["ToUnicode"])));
        Assert.Equal(new Dictionary<int, string> { [0] = string.Empty, [1] = "A", [2] = "B", [3] = "V" }, map);

        // Assert: the map would give "VBA", so the run is a span with its logical text "ABV"
        Assert.Equal(
            "BT\n/F1 12 Tf\n/Span <</ActualText (ABV)>> BDC\n(\0\u0003\0\u0002\0\u0001) Tj\nEMC\nET\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that a run whose glyph was mapped earlier in the document to another text is wrapped in a span with
    ///     the run's text, and that the glyph keeps the first text recorded for it.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_ShowGlyphs_GlyphMappedToOtherText_WritesActualTextSpan()
    {
        // Arrange: a builder with the synthetic embedded font
        var target = new RecordingContentTarget();
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        var builder = new PdfContentBuilder(target).BeginText().SetFont(font, 12);

        // Act: show the Z glyph for "AV", then the same glyph for "VA"
        builder.ShowGlyphs(new PdfGlyphRun([SyntheticFontBuilder.ZGlyph], "AV", [0]));
        builder.ShowGlyphs(new PdfGlyphRun([SyntheticFontBuilder.ZGlyph], "VA", [0])).EndText().Finish();
        target.ResourceCache.CompleteFonts((id, value) => target.Objects.Objects[id.Number - 1] = value);

        // Assert: the glyph keeps its first text, in the resource and in the map
        var resource = Assert.IsType<EmbeddedFontResource>(target.ResourceCache.GetFont(font));
        Assert.True(resource.TryGetText(SyntheticFontBuilder.ZGlyph, out var text));
        Assert.Equal("AV", text);
        var type0 = Assert.IsType<PdfDictionary>(target.Objects.Objects[0]);
        var map = ToUnicodeTestParser.Parse(TestImageCollector.Inflate(target.Objects.GetStream(type0["ToUnicode"])));
        Assert.Equal(new Dictionary<int, string> { [0] = string.Empty, [7] = "AV" }, map);

        // Assert: the first run maps back and has no span; the second would extract "AV", so it is a span with "VA"
        Assert.Equal(
            "BT\n/F1 12 Tf\n(\0\u0007) Tj\n/Span <</ActualText (VA)>> BDC\n(\0\u0007) Tj\nEMC\nET\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that runs whose recorded texts, in the order shown, give back the run's text are written without a
    ///     span, including a run with decreasing clusters whose texts still spell its text.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_ShowGlyphs_RecordedTextsGiveRunText_WritesNoSpan()
    {
        // Arrange: a builder with the synthetic embedded font
        var target = new RecordingContentTarget();
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        var builder = new PdfContentBuilder(target).BeginText().SetFont(font, 12);

        // Act: show "A" and "V", then V A for "VA", and A A for "AA" with decreasing clusters
        builder.ShowGlyphs(new PdfGlyphRun([SyntheticFontBuilder.AGlyph], "A", [0]))
            .ShowGlyphs(new PdfGlyphRun([SyntheticFontBuilder.VGlyph], "V", [0]))
            .ShowGlyphs(new PdfGlyphRun([SyntheticFontBuilder.VGlyph, SyntheticFontBuilder.AGlyph], "VA", [0, 1]))
            .ShowGlyphs(new PdfGlyphRun([SyntheticFontBuilder.AGlyph, SyntheticFontBuilder.AGlyph], "AA", [1, 0]))
            .EndText()
            .Finish();

        // Assert: every run is shown with Tj and no span, since the map gives each run's text back
        Assert.Equal(
            "BT\n/F1 12 Tf\n(\0\u0001) Tj\n(\0\u0003) Tj\n(\0\u0003\0\u0001) Tj\n(\0\u0001\0\u0001) Tj\nET\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that glyph runs are refused with a standard font in effect, with a glyph ID the font lacks, and
    ///     outside a text object, before anything is recorded or written.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_ShowGlyphs_StandardFontOrUnknownGlyph_ThrowsAndRecordsNothing()
    {
        // Arrange: a builder in a text object with Helvetica, and the synthetic embedded font of 9 glyphs
        var target = new RecordingContentTarget();
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        var builder = new PdfContentBuilder(target);

        // Act / Assert: outside a text object, and with a standard font, the run is an invalid operation
        Assert.Throws<InvalidOperationException>(() => builder.ShowGlyphs(new PdfGlyphRun([1])));
        builder.BeginText().SetFont(PdfStandardFont.Helvetica, 10);
        Assert.Throws<InvalidOperationException>(() => builder.ShowGlyphs(new PdfGlyphRun([1])));

        // Act / Assert: with the embedded font, a null run and a run whose last glyph ID is not in the font
        builder.SetFont(font, 10);
        Assert.Throws<ArgumentNullException>(() => builder.ShowGlyphs(null!));
        var error = Assert.Throws<ArgumentException>(() => builder.ShowGlyphs(new PdfGlyphRun([1, 2, 9], "ABC")));
        builder.EndText().Finish();

        // Assert: the message names the glyph; nothing but .notdef recorded and no glyphs written
        Assert.Contains("9", error.Message, StringComparison.Ordinal);
        Assert.Equal([0], Assert.IsType<EmbeddedFontResource>(target.ResourceCache.GetFont(font)).UsedGlyphs);
        Assert.Equal("BT\n/F1 10 Tf\n/F2 10 Tf\nET\n", target.Text);
    }

    /// <summary>
    ///     Proves that the text rise is part of the tracked graphics state: Q restores the rise in effect at the
    ///     matching q, and glyph runs raise their glyphs from it and return to it.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_SetTextRise_RestoredByRestoreState_TracksRiseInEffect()
    {
        // Arrange: a rise of 1, then a rise of 5 inside q … Q
        var target = new RecordingContentTarget();
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        var builder = new PdfContentBuilder(target).BeginText().SetFont(font, 10).SetTextRise(1).EndText();
        builder.SaveState().BeginText().SetTextRise(5).EndText().RestoreState();

        // Act: after Q, show a glyph raised by 100 units (1 point at 10 points)
        builder.BeginText().ShowGlyphs(new PdfGlyphRun([1], offsets: [new PdfPoint(0, 100)])).EndText().Finish();

        // Assert: the glyph is shown at 1 + 1 and the rise returns to 1, the rise in effect after Q
        Assert.Equal(
            "BT\n/F1 10 Tf\n1 Ts\nET\nq\nBT\n5 Ts\nET\nQ\nBT\n2 Ts\n(\0\u0001) Tj\n1 Ts\nET\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that images are registered as /ImN XObjects, drawn in the unit square or placed in a rectangle, and
    ///     that the same image keeps one name.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_DrawImage_UnitSquareAndPlaced_WritesDo()
    {
        // Arrange: a builder and two images
        var target = new RecordingContentTarget();
        var gray = PdfImage.FromPixels([0, 255], 2, 1, PdfPixelFormat.Gray8);
        var rgb = PdfImage.FromPixels([1, 2, 3], 1, 1, PdfPixelFormat.Rgb24);

        // Act: draw the first image twice and the second once
        new PdfContentBuilder(target).DrawImage(gray).DrawImage(rgb, 10, 20, 200, 100).DrawImage(gray, 0, 0, 1.5, 2).Finish();

        // Assert: one object per image and stable names
        Assert.Equal(
            "/Im1 Do\nq\n200 0 0 100 10 20 cm\n/Im2 Do\nQ\nq\n1.5 0 0 2 0 0 cm\n/Im1 Do\nQ\n",
            target.Text);
        Assert.Equal(2, target.Objects.Objects.Count);
        Assert.Equal(2, target.Category("XObject").Count);
    }

    /// <summary>
    ///     Proves that a graphics state is registered as an /ExtGState resource and that equal states share one name.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_SetGraphicsState_EqualStates_ShareOneResource()
    {
        // Arrange: a builder and two equal states and a different one
        var target = new RecordingContentTarget();
        var half = new PdfExtGState { FillAlpha = 0.5 };

        // Act: apply the states
        new PdfContentBuilder(target)
            .SetGraphicsState(half)
            .SetGraphicsState(new PdfExtGState { FillAlpha = 0.5 })
            .SetGraphicsState(new PdfExtGState { BlendMode = PdfBlendMode.Multiply })
            .Finish();

        // Assert: two dictionaries, two names
        Assert.Equal("/GS1 gs\n/GS1 gs\n/GS2 gs\n", target.Text);
        Assert.Equal(2, target.Objects.Objects.Count);
    }

    /// <summary>
    ///     Proves that a graphics state with a soft mask is registered as an /ExtGState resource whose /SMask refers to
    ///     the mask group, that the group is added once for states that share the mask, and that the clearing mask is
    ///     written as /None.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_SetGraphicsState_SoftMask_WritesGsAndExtGStateResource()
    {
        // Arrange: a mask, a state with it, another state with it and an opacity, and the clearing state
        var target = new RecordingContentTarget();
        var mask = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 10, 10), group => group.Rectangle(0, 0, 5, 5).Fill());

        // Act
        new PdfContentBuilder(target)
            .SaveState()
            .SetGraphicsState(new PdfExtGState { SoftMask = mask })
            .SetGraphicsState(new PdfExtGState { SoftMask = mask })
            .SetGraphicsState(new PdfExtGState { SoftMask = mask, FillAlpha = 0.5 })
            .SetGraphicsState(new PdfExtGState { SoftMask = PdfSoftMaskDefinition.None })
            .RestoreState()
            .Finish();

        // Assert: three states named /GS1 to /GS3 (equal states share a name), one group form (object 1), /None as a name
        Assert.Equal("q\n/GS1 gs\n/GS1 gs\n/GS2 gs\n/GS3 gs\nQ\n", target.Text);
        Assert.Equal(4, target.Objects.Objects.Count);
        Assert.Single(target.Objects.Objects.OfType<PdfStream>());
        var first = Assert.IsType<PdfDictionary>(Assert.IsType<PdfDictionary>(target.Objects.Objects[1])["SMask"]);
        var second = Assert.IsType<PdfDictionary>(Assert.IsType<PdfDictionary>(target.Objects.Objects[2])["SMask"]);
        Assert.Equal(new PdfReference(1, 0), first["G"]);
        Assert.Equal(first["G"], second["G"]);
        Assert.Equal(new PdfName("None"), Assert.IsType<PdfDictionary>(target.Objects.Objects[3])["SMask"]);
        Assert.Equal(3, target.Category("ExtGState").Count);
    }

    /// <summary>
    ///     Proves that a state with a soft mask is refused in a path before the mask's callback runs, and after the
    ///     builder is finished.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_SetGraphicsState_SoftMaskInPathOrAfterFinish_ThrowsBeforeDrawingMask()
    {
        // Arrange: a counting mask and a builder inside a path
        var calls = 0;
        var mask = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 10, 10), _ => calls++);
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target).MoveTo(0, 0);

        // Act / Assert: refused in the path without drawing the mask, and after Finish
        Assert.Throws<InvalidOperationException>(() => builder.SetGraphicsState(new PdfExtGState { SoftMask = mask }));
        Assert.Equal(0, calls);
        builder.Rectangle(0, 0, 1, 1).Fill();
        builder.Finish();
        Assert.Throws<InvalidOperationException>(() => builder.SetGraphicsState(new PdfExtGState { SoftMask = mask }));
        Assert.Equal(0, calls);
    }

    /// <summary>
    ///     Proves that a soft mask whose callback fails leaves the target untouched: the exception propagates, nothing is
    ///     written, and the target's resources were not even requested (a page would otherwise start owning an empty
    ///     resource dictionary).
    /// </summary>
    [Fact]
    public void PdfContentBuilder_SetGraphicsState_FailingMaskCallback_LeavesResourcesUntouched()
    {
        // Arrange: a mask whose callback fails
        var target = new RecordingContentTarget();
        var mask = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 10, 10), _ => throw new FormatException("callback"));
        var builder = new PdfContentBuilder(target);

        // Act
        Assert.Throws<FormatException>(() => builder.SetGraphicsState(new PdfExtGState { SoftMask = mask }));
        builder.Finish();

        // Assert
        Assert.Equal(0, target.ResourceRequests);
        Assert.Equal(string.Empty, target.Text);
        Assert.Empty(target.Resources);
    }

    /// <summary>
    ///     Proves that applying a state with a soft mask on a page of a disposed document is refused.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_SetGraphicsState_SoftMaskDisposedDocument_ThrowsObjectDisposedException()
    {
        // Arrange: a page builder whose document is then disposed
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();
        var mask = PdfSoftMaskDefinition.Luminosity(PdfRectangle.FromSize(0, 0, 10, 10), group => group.Rectangle(0, 0, 5, 5).Fill());
        document.Dispose();

        // Act / Assert
        Assert.Throws<ObjectDisposedException>(() => content.SetGraphicsState(new PdfExtGState { SoftMask = mask }));
    }

    /// <summary>
    ///     Proves that marked-content sequences are written with a tag, an inline property list, or an MCID, at page
    ///     level and inside a text object.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_MarkedContent_AllForms_WritesBmcBdcEmc()
    {
        // Arrange: a builder and a property list
        var target = new RecordingContentTarget();
        var properties = new PdfDictionary { ["Type"] = new PdfName("Pagination") };

        // Act: nest the three forms, one inside a text object
        new PdfContentBuilder(target)
            .BeginMarkedContent(new PdfName("Artifact"), properties)
            .BeginMarkedContent(new PdfName("Span"))
            .EndMarkedContent()
            .EndMarkedContent()
            .BeginText()
            .BeginMarkedContent(new PdfName("P"), 3)
            .EndMarkedContent()
            .EndText()
            .Finish();

        // Assert: BDC with the serialized property lists, BMC, and EMC
        Assert.Equal(
            "/Artifact <</Type /Pagination>> BDC\n/Span BMC\nEMC\nEMC\nBT\n/P <</MCID 3>> BDC\nEMC\nET\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that operators are refused outside the graphics objects that allow them, before anything is
    ///     written.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_Validation_OperatorsOutOfPlace_ThrowInvalidOperationException()
    {
        // Arrange: builders at page level, in a path, after a clip, and in a text object
        var page = new PdfContentBuilder(new RecordingContentTarget());
        var path = new PdfContentBuilder(new RecordingContentTarget()).MoveTo(0, 0);
        var clip = new PdfContentBuilder(new RecordingContentTarget()).Rectangle(0, 0, 1, 1).Clip();
        var text = new PdfContentBuilder(new RecordingContentTarget()).BeginText();

        // Act / Assert: page level has no current point, no path to paint, and no text object
        Assert.Throws<InvalidOperationException>(() => page.LineTo(1, 1));
        Assert.Throws<InvalidOperationException>(() => page.ClosePath());
        Assert.Throws<InvalidOperationException>(() => page.Stroke());
        Assert.Throws<InvalidOperationException>(() => page.Clip());
        Assert.Throws<InvalidOperationException>(() => page.EndText());
        Assert.Throws<InvalidOperationException>(() => page.MoveText(0, 0));
        Assert.Throws<InvalidOperationException>(() => page.ShowText("x"));
        Assert.Throws<InvalidOperationException>(() => page.RestoreState());
        Assert.Throws<InvalidOperationException>(() => page.EndMarkedContent());

        // Act / Assert: a path refuses state, text, XObjects, and q
        Assert.Throws<InvalidOperationException>(() => path.SetLineWidth(1));
        Assert.Throws<InvalidOperationException>(() => path.SetFillColor(PdfColor.Black));
        Assert.Throws<InvalidOperationException>(() => path.SaveState());
        Assert.Throws<InvalidOperationException>(() => path.BeginText());
        Assert.Throws<InvalidOperationException>(() => path.Transform(PdfMatrix.Identity));
        Assert.Throws<InvalidOperationException>(() => path.BeginMarkedContent(new PdfName("X")));

        // Act / Assert: a pending clip accepts only painting
        Assert.Throws<InvalidOperationException>(() => clip.LineTo(1, 1));
        Assert.Throws<InvalidOperationException>(() => clip.Rectangle(0, 0, 1, 1));
        Assert.Throws<InvalidOperationException>(() => clip.Clip());

        // Act / Assert: a text object refuses nesting, paths, q, cm, Do, and text without a font
        Assert.Throws<InvalidOperationException>(() => text.BeginText());
        Assert.Throws<InvalidOperationException>(() => text.MoveTo(0, 0));
        Assert.Throws<InvalidOperationException>(() => text.Rectangle(0, 0, 1, 1));
        Assert.Throws<InvalidOperationException>(() => text.SaveState());
        Assert.Throws<InvalidOperationException>(() => text.Translate(1, 1));
        Assert.Throws<InvalidOperationException>(() => text.DrawImage(PdfImage.FromPixels([0], 1, 1, PdfPixelFormat.Gray8)));
        Assert.Throws<InvalidOperationException>(() => text.ShowText("x"));
        Assert.Throws<InvalidOperationException>(() => text.ShowText("x", 1.0));
        Assert.Throws<InvalidOperationException>(() => text.NextLineShowText("x"));
        Assert.Throws<InvalidOperationException>(() => text.NextLineShowText(1, 1, "x"));
        Assert.Throws<InvalidOperationException>(() => text.Finish());
    }

    /// <summary>
    ///     Proves that marked content must close in the text object it was opened in, and that ET is refused while
    ///     such a sequence is open.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_Validation_MarkedContentAcrossTextObject_ThrowsInvalidOperationException()
    {
        // Arrange: a sequence opened at page level, and one opened inside a text object
        var outer = new PdfContentBuilder(new RecordingContentTarget()).BeginMarkedContent(new PdfName("A")).BeginText();
        var inner = new PdfContentBuilder(new RecordingContentTarget()).BeginText().BeginMarkedContent(new PdfName("B"));

        // Act / Assert: the outer sequence cannot end inside the text object, the inner one blocks ET
        Assert.Throws<InvalidOperationException>(() => outer.EndMarkedContent());
        Assert.Throws<InvalidOperationException>(() => inner.EndText());
    }

    /// <summary>
    ///     Proves that Finish refuses incomplete content (an open path, a pending clip, an open text object, an
    ///     unbalanced q, open marked content) without storing it, and that the builder can then be completed.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_Finish_IncompleteContent_ThrowsAndStoresNothing()
    {
        // Arrange: incomplete builders, each with its own target
        var cases = new (RecordingContentTarget Target, PdfContentBuilder Builder, Action<PdfContentBuilder> Complete)[]
        {
            Create(b => b.MoveTo(0, 0), b => b.EndPath()),
            Create(b => b.Rectangle(0, 0, 1, 1).Clip(), b => b.EndPath()),
            Create(b => b.BeginText(), b => b.EndText()),
            Create(b => b.SaveState().SaveState(), b => b.RestoreState().RestoreState()),
            Create(b => b.BeginMarkedContent(new PdfName("X")), b => b.EndMarkedContent()),
        };

        foreach (var (target, builder, complete) in cases)
        {
            // Act / Assert: finishing is refused and nothing is stored
            Assert.Throws<InvalidOperationException>(builder.Finish);
            Assert.Empty(target.Writes);
            Assert.False(builder.IsFinished);

            // Act / Assert: once completed, the content is stored once
            complete(builder);
            builder.Finish();
            Assert.Single(target.Writes);
            Assert.True(builder.IsFinished);
        }

        // Creates a builder in a given incomplete state
        static (RecordingContentTarget, PdfContentBuilder, Action<PdfContentBuilder>) Create(
            Action<PdfContentBuilder> start,
            Action<PdfContentBuilder> complete)
        {
            var target = new RecordingContentTarget();
            var builder = new PdfContentBuilder(target);
            start(builder);
            return (target, builder, complete);
        }
    }

    /// <summary>
    ///     Proves that every method is refused after Finish and that the content is stored once.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_Finish_Twice_ThrowsAndLaterCallsRefused()
    {
        // Arrange: a finished builder
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target).Rectangle(0, 0, 1, 1).Fill();
        builder.Finish();

        // Act / Assert: finishing again and drawing are refused
        Assert.Throws<InvalidOperationException>(builder.Finish);
        Assert.Throws<InvalidOperationException>(() => builder.SaveState());
        Assert.Throws<InvalidOperationException>(() => builder.MoveTo(0, 0));
        Assert.Throws<InvalidOperationException>(() => builder.SetFillColor(PdfColor.White));
        Assert.Throws<InvalidOperationException>(() => builder.BeginText());
        Assert.Single(target.Writes);
    }

    /// <summary>
    ///     Proves that invalid operands are refused with argument exceptions before anything is written.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_Validation_InvalidOperands_ThrowArgumentExceptions()
    {
        // Arrange: a builder at page level and one in a text object with a font
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);
        var text = new PdfContentBuilder(new RecordingContentTarget()).BeginText().SetFont(PdfStandardFont.Helvetica, 10);

        // Act / Assert: numbers that are not finite, and values outside their range
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.MoveTo(double.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Rectangle(0, 0, double.PositiveInfinity, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Translate(double.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.SetLineWidth(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.SetMiterLimit(0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.SetDashPattern([1, -1], 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.SetDashPattern([1], -1));
        Assert.Throws<ArgumentException>(() => builder.SetDashPattern([0, 0], 0));
        Assert.Throws<ArgumentNullException>(() => builder.SetDashPattern(null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.SetLineCap((PdfLineCap)7));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.SetLineJoin((PdfLineJoin)(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.SetTextRenderingMode((PdfTextRenderingMode)8));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Fill((PdfFillRule)5));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Circle(0, 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.RoundedRectangle(0, 0, 1, 1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.BeginMarkedContent(new PdfName("P"), -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.UnmappableCharacters = (PdfUnmappableCharacterHandling)9);
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.SetFont(PdfStandardFont.Helvetica, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => text.ShowText("a", double.NaN));

        // Act / Assert: null arguments and inline property lists with indirect content
        Assert.Throws<ArgumentNullException>(() => builder.SetFont(null!, 10));
        Assert.Throws<ArgumentNullException>(() => builder.DrawImage(null!));
        Assert.Throws<ArgumentNullException>(() => builder.DrawForm(null!));
        Assert.Throws<ArgumentNullException>(() => builder.SetGraphicsState(null!));
        Assert.Throws<ArgumentNullException>(() => builder.BeginMarkedContent(null!));
        Assert.Throws<ArgumentNullException>(() => text.ShowText((string)null!));
        Assert.Throws<ArgumentException>(() => text.ShowText("a", PdfTextItem.FromString(null!)));
        Assert.Throws<ArgumentException>(() => builder.BeginMarkedContent(
            new PdfName("Span"),
            new PdfDictionary { ["Ref"] = new PdfReference(1, 0) }));
        Assert.Throws<ArgumentException>(() => builder.BeginMarkedContent(
            new PdfName("Span"),
            new PdfDictionary { ["Nested"] = new PdfArray([PdfStream.Create("x"u8)]) }));

        // Assert: nothing was written by the refused calls
        builder.Finish();
        Assert.Equal(string.Empty, target.Text);
    }

    /// <summary>
    ///     Proves that the diagnostics properties report the state depth and the text object, and that content
    ///     without resources does not touch the target's resources.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_Properties_StateDepthAndTextObject_Reported()
    {
        // Arrange: a builder
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);

        // Act: open two states and a text object
        builder.SaveState().SaveState().BeginText();

        // Assert: depth 2, in a text object, substitution by default, no resources requested
        Assert.Equal(2, builder.StateDepth);
        Assert.True(builder.InTextObject);
        Assert.Equal(PdfUnmappableCharacterHandling.Substitute, builder.UnmappableCharacters);
        Assert.Equal(0, target.ResourceRequests);
    }

    /// <summary>
    ///     Proves that colors report their space and components, compare by value, default to black, and refuse
    ///     components outside 0 to 1.
    /// </summary>
    [Fact]
    public void PdfColor_Factories_ValuesAndValidation()
    {
        // Act: create colors in every space
        var gray = PdfColor.FromGray(0.25);
        var rgb = PdfColor.FromRgbBytes(51, 102, 255);
        var cmyk = PdfColor.FromCmyk(0.1, 0.2, 0.3, 0.4);

        // Assert: spaces, components, equality, the default value, and the text form
        Assert.Equal(PdfDeviceColorSpace.DeviceGray, gray.Space);
        Assert.Equal([0.25], gray.Components);
        Assert.Equal([0.2, 0.4, 1.0], rgb.Components);
        Assert.Equal(PdfDeviceColorSpace.DeviceCmyk, cmyk.Space);
        Assert.Equal([0.1, 0.2, 0.3, 0.4], cmyk.Components);
        Assert.Equal(PdfColor.FromRgb(0.2, 0.4, 1.0), rgb);
        Assert.Equal(PdfColor.Black, default);
        Assert.Equal([1.0], PdfColor.White.Components);
        Assert.Equal("DeviceRgb(1 0 0)", PdfColor.FromRgb(1, 0, 0).ToString());

        // Assert: invalid components are refused
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfColor.FromGray(1.01));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfColor.FromRgb(0, double.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfColor.FromCmyk(0, 0, 0, -0.5));
    }

    /// <summary>
    ///     Proves that text items convert from strings and numbers and report their kind.
    /// </summary>
    [Fact]
    public void PdfTextItem_Conversions_ReportTextOrAdjustment()
    {
        // Act: convert a string and a number, and take the default value
        PdfTextItem text = "abc";
        PdfTextItem adjustment = -120.5;
        var empty = default(PdfTextItem);

        // Assert: the kind and value of each
        Assert.True(text.IsText);
        Assert.Equal("abc", text.Text);
        Assert.False(adjustment.IsText);
        Assert.Equal(-120.5, adjustment.Adjustment);
        Assert.False(empty.IsText);
        Assert.Equal(0, empty.Adjustment);
    }

    /// <summary>
    ///     Proves that drawing an unfinished form or a form of another document is refused.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_DrawForm_UnfinishedOrForeign_Throws()
    {
        // Arrange: an unfinished form of the target's document and a finished form of another document
        var target = new RecordingContentTarget();
        var unfinished = new PdfFormXObject(target.ResourceCache, new PdfRectangle(0, 0, 10, 10), PdfMatrix.Identity, null);
        var other = new RecordingContentTarget();
        var foreign = new PdfFormXObject(other.ResourceCache, new PdfRectangle(0, 0, 10, 10), PdfMatrix.Identity, null);
        foreign.BeginContent().Finish();
        var builder = new PdfContentBuilder(target);

        // Act / Assert: an unfinished form is an invalid operation; a foreign form an invalid argument
        Assert.Throws<InvalidOperationException>(() => builder.DrawForm(unfinished));
        Assert.Throws<ArgumentException>(() => builder.DrawForm(foreign, 0, 0));
    }

    /// <summary>
    ///     Proves that a finished form is drawn with Do in place, and placed with q, a translation, Do, and Q, under
    ///     one resource name.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_DrawForm_InPlaceAndPlaced_WritesDo()
    {
        // Arrange: a finished form of the target's document
        var target = new RecordingContentTarget();
        var form = new PdfFormXObject(target.ResourceCache, new PdfRectangle(0, 0, 10, 10), PdfMatrix.Identity, null);
        form.BeginContent().Rectangle(0, 0, 10, 10).Fill().Finish();

        // Act: draw it in place and moved
        new PdfContentBuilder(target).DrawForm(form).DrawForm(form, 30, 40).Finish();

        // Assert: one name, the placed drawing isolated in q … Q
        Assert.Equal("/Fm1 Do\nq\n1 0 0 1 30 40 cm\n/Fm1 Do\nQ\n", target.Text);
        Assert.Equal(form.Reference, target.Category("XObject")["Fm1"]);
    }

    /// <summary>
    ///     A font of two glyphs, A and B, whose resource records the glyphs that content shows, as a font that embeds
    ///     a subset would.
    /// </summary>
    private sealed class RecordingFont : PdfFont
    {
        /// <summary>
        ///     Gets the resource created for the test's document, or <see langword="null"/> before the font is used.
        /// </summary>
        public RecordingFontResource? Resource { get; private set; }

        /// <inheritdoc/>
        public override string BaseFontName => "Recording-Font";

        /// <inheritdoc/>
        public override PdfFontMetrics Metrics { get; } = new()
        {
            Ascent = 800,
            Descent = -200,
            CapHeight = 700,
            XHeight = 500,
            BoundingBox = new PdfRectangle(0, -200, 1000, 800),
            ItalicAngle = 0,
            IsFixedPitch = false,
            UnderlinePosition = -100,
            UnderlineThickness = 50,
        };

        /// <inheritdoc/>
        internal override PdfGlyph SubstituteGlyph => new(0x41, 1, 500);

        /// <inheritdoc/>
        internal override bool TryMapCodePoint(int codePoint, out PdfGlyph glyph)
        {
            glyph = codePoint is 'A' or 'B' ? new PdfGlyph((uint)codePoint, 1, 500) : default;
            return glyph.CodeLength > 0;
        }

        /// <inheritdoc/>
        internal override double GetKerning(PdfGlyph left, PdfGlyph right) => 0;

        /// <inheritdoc/>
        internal override PdfFontResource CreateResource(Func<PdfObject, PdfReference> addObject)
        {
            Resource = new RecordingFontResource(addObject(new PdfDictionary()));
            return Resource;
        }
    }

    /// <summary>
    ///     A font resource that keeps every recorded use as the text of its codes.
    /// </summary>
    /// <param name="reference">The reference to the font dictionary.</param>
    private sealed class RecordingFontResource(PdfReference reference) : PdfFontResource(reference)
    {
        /// <summary>
        ///     Gets the recorded uses, in order, each as the characters of its single-byte codes.
        /// </summary>
        public List<string> Uses { get; } = [];

        /// <inheritdoc/>
        public override void RecordUse(ReadOnlySpan<PdfGlyph> glyphs)
        {
            var text = new System.Text.StringBuilder();
            foreach (var glyph in glyphs)
            {
                text.Append((char)glyph.Code);
            }

            Uses.Add(text.ToString());
        }
    }
}
