using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Content;

/// <summary>
///     Subsystem tests for the Content subsystem.
/// </summary>
/// <remarks>
///     Each test drives the subsystem through its interface, content builders over content targets and form
///     XObjects, with the real units (PdfContentBuilder, ContentWriter, ResourceRegistry, DocumentResourceCache,
///     PdfExtGState, PdfFormXObject, and PdfMatrix); nothing is mocked. <see cref="RecordingContentTarget"/> stands in
///     for the pages of one document (several targets share one resource cache), and the Fonts and Images
///     subsystems are documented dependencies used as they are.
/// </remarks>
public class ContentSubsystemTests
{
    /// <summary>
    ///     Proves that graphics state, colors, transformations, and shapes are written as content operators.
    /// </summary>
    [Fact]
    public void ContentSubsystem_GraphicsOperators_StateColorsAndShapes_Written()
    {
        // Arrange: a target
        var target = new RecordingContentTarget();

        // Act: draw a transformed, dashed, colored rectangle and a filled circle
        new PdfContentBuilder(target)
            .SaveState()
            .Transform(PdfMatrix.Translation(10, 10).Multiply(PdfMatrix.Scaling(2, 2)))
            .SetLineWidth(0.5).SetDashPattern([2, 1], 0).SetStrokeColor(PdfColor.FromRgb(0, 0, 1))
            .Rectangle(0, 0, 50, 25).Stroke()
            .RestoreState()
            .SetFillColor(PdfColor.FromCmyk(0, 0, 0, 1)).Circle(100, 100, 1).Fill(PdfFillRule.EvenOdd)
            .Finish();

        // Assert: the matrix product and every operator in order
        Assert.StartsWith(
            "q\n2 0 0 2 20 20 cm\n0.5 w\n[2 1] 0 d\n0 0 1 RG\n0 0 50 25 re\nS\nQ\n0 0 0 1 k\n101 100 m\n",
            target.Text,
            StringComparison.Ordinal);
        Assert.EndsWith("h\nf*\n", target.Text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that text in several standard fonts is encoded with each font, kerned on request, and the fonts
    ///     registered under unique names.
    /// </summary>
    [Fact]
    public void ContentSubsystem_TextOperators_StandardFontsKerned_EncodedAndRegistered()
    {
        // Arrange: a target
        var target = new RecordingContentTarget();

        // Act: show text in Times, Symbol, and ZapfDingbats, kerned in Times
        new PdfContentBuilder(target)
            .BeginText()
            .SetFont(PdfStandardFont.TimesRoman, 11).MoveText(72, 720).ShowText("AV", kerning: true)
            .SetFont(PdfStandardFont.Symbol, 11).ShowText("\u03C0")
            .SetFont(PdfStandardFont.ZapfDingbats, 11).ShowText("\u2713")
            .EndText()
            .Finish();

        // Assert: Times kerns A V by -135; π is Symbol code 0x70 (p); ✓ is ZapfDingbats code 0x33 (3)
        Assert.Equal(
            "BT\n/F1 11 Tf\n72 720 Td\n[(A) 135 (V)] TJ\n/F2 11 Tf\n(p) Tj\n/F3 11 Tf\n(3) Tj\nET\n",
            target.Text);
        Assert.Equal(3, target.Category("Font").Count);
    }

    /// <summary>
    ///     Proves that the same font, image, and graphics state used by two targets of one document are added once
    ///     and named in each target.
    /// </summary>
    [Fact]
    public void ContentSubsystem_Resources_SharedAcrossTargets_OneObjectPerResource()
    {
        // Arrange: two targets sharing one document cache, a font, an image, and a graphics state
        var first = new RecordingContentTarget();
        var second = new RecordingContentTarget(first.ResourceCache);
        var image = PdfImage.FromPixels([0, 0, 0, 255, 255, 255], 2, 1, PdfPixelFormat.Rgb24);
        var state = new PdfExtGState { FillAlpha = 0.5 };

        // Act: use all three on both targets
        foreach (var target in new[] { first, second })
        {
            new PdfContentBuilder(target)
                .SetGraphicsState(state).DrawImage(image, 0, 0, 10, 5)
                .BeginText().SetFont(PdfStandardFont.Courier, 10).ShowText("x").EndText()
                .Finish();
        }

        // Assert: three objects in the document; both targets name the same references
        Assert.Equal(3, first.Objects.Objects.Count);
        Assert.Empty(second.Objects.Objects);
        Assert.Equal(first.Category("Font")["F1"], second.Category("Font")["F1"]);
        Assert.Equal(first.Category("XObject")["Im1"], second.Category("XObject")["Im1"]);
        Assert.Equal(first.Category("ExtGState")["GS1"], second.Category("ExtGState")["GS1"]);
    }

    /// <summary>
    ///     Proves that text shown with an embedded font on two targets of one document is recorded in the one font
    ///     resource they share, and that completing the document's fonts writes text for the glyphs of both.
    /// </summary>
    [Fact]
    public void ContentSubsystem_FontCompletion_EmbeddedFontOnTwoTargets_CompletesSharedFont()
    {
        // Arrange: two targets sharing one document cache, and an embedded font
        var first = new RecordingContentTarget();
        var second = new RecordingContentTarget(first.ResourceCache);
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());

        // Act: show A on one target and V on the other, then complete the document's fonts
        new PdfContentBuilder(first).BeginText().SetFont(font, 10).ShowText("A").EndText().Finish();
        new PdfContentBuilder(second).BeginText().SetFont(font, 10).ShowText("V").EndText().Finish();
        first.ResourceCache.CompleteFonts((id, value) => first.Objects.Objects[id.Number - 1] = value);

        // Assert: one font for both targets, whose ToUnicode map has the glyphs shown on each
        Assert.Equal(first.Category("Font")["F1"], second.Category("Font")["F1"]);
        var type0 = Assert.IsType<PdfDictionary>(first.Objects.Objects[0]);
        var map = ToUnicodeTestParser.Parse(TestImageCollector.Inflate(first.Objects.GetStream(type0["ToUnicode"])));
        Assert.Equal(new Dictionary<int, string> { [0] = string.Empty, [SyntheticFontBuilder.AGlyph] = "A", [SyntheticFontBuilder.VGlyph] = "V" }, map);
        Assert.Equal("(\0\u0001) Tj", first.Text.Split('\n').Single(line => line.EndsWith("Tj", StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Proves that a shaped glyph run shown with an embedded font is positioned with TJ adjustments and the text
    ///     rise, and that completing the document's fonts maps each cluster back to its text.
    /// </summary>
    [Fact]
    public void ContentSubsystem_GlyphRuns_ShapedRunWithEmbeddedFont_PositionedAndMappedBack()
    {
        // Arrange: a target and the synthetic embedded font; "AV" shaped as the Z glyph (a ligature) kerned by -30,
        // then A with a combining dieresis placed over it and raised by 50
        var target = new RecordingContentTarget();
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        var run = new PdfGlyphRun(
            [SyntheticFontBuilder.ZGlyph, SyntheticFontBuilder.AGlyph, SyntheticFontBuilder.DieresisGlyph],
            "AVA\u0308",
            [0, 2, 2],
            [520, 600, 0],
            [default, default, new PdfPoint(-450, 50)]);

        // Act: show the run at 20 points, then complete the document's fonts
        new PdfContentBuilder(target).BeginText().SetFont(font, 20).MoveText(72, 700).ShowGlyphs(run).EndText().Finish();
        target.ResourceCache.CompleteFonts((id, value) => target.Objects.Objects[id.Number - 1] = value);

        // Assert: Z (width 550) advances 520, so A moves left by 30; the dieresis moves left by 450 at rise 1, and the
        // text position ends at the end of the advances (the dieresis is 300 wide but advances 0); the dieresis has no
        // text of its own, so the run is a span with the whole text as its replacement text
        Assert.Equal(
            "BT\n/F1 20 Tf\n72 700 Td\n/Span <</ActualText <FEFF0041005600410308>>> BDC\n" +
            "[(\0\u0007) 30 (\0\u0001)] TJ\n1 Ts\n[450 (\0\u0005) -150] TJ\n0 Ts\nEMC\nET\n",
            target.Text);

        // Assert: the ToUnicode map gives the ligature's two characters and the A with its combining mark, and no
        // text to the dieresis (the cluster's second glyph) and .notdef
        var type0 = Assert.IsType<PdfDictionary>(target.Objects.Objects[0]);
        var map = ToUnicodeTestParser.Parse(TestImageCollector.Inflate(target.Objects.GetStream(type0["ToUnicode"])));
        Assert.Equal(
            new Dictionary<int, string>
            {
                [0] = string.Empty,
                [SyntheticFontBuilder.ZGlyph] = "AV",
                [SyntheticFontBuilder.AGlyph] = "A\u0308",
                [SyntheticFontBuilder.DieresisGlyph] = string.Empty,
            },
            map);
    }

    /// <summary>
    ///     Proves that text shown with an embedded font whose ToUnicode map would not give it back (a no-break space
    ///     on the glyph a space was recorded for first) is written in a replacement-text span, while text that maps
    ///     back is written without one.
    /// </summary>
    [Fact]
    public void ContentSubsystem_TextOperators_EmbeddedFontTextNotMappedBack_WrittenInActualTextSpan()
    {
        // Arrange: a target and the synthetic embedded font, whose space and no-break space share one glyph
        var target = new RecordingContentTarget();
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());

        // Act: show "A B", then "A" no-break space "B", and complete the document's fonts
        new PdfContentBuilder(target).BeginText().SetFont(font, 10).ShowText("A B").ShowText("A\u00A0B").EndText().Finish();
        target.ResourceCache.CompleteFonts((id, value) => target.Objects.Objects[id.Number - 1] = value);

        // Assert: the map gives the shared glyph the space, the first text recorded for it
        var type0 = Assert.IsType<PdfDictionary>(target.Objects.Objects[0]);
        var map = ToUnicodeTestParser.Parse(TestImageCollector.Inflate(target.Objects.GetStream(type0["ToUnicode"])));
        Assert.Equal(
            new Dictionary<int, string>
            {
                [0] = string.Empty,
                [SyntheticFontBuilder.AGlyph] = "A",
                [SyntheticFontBuilder.BGlyph] = "B",
                [SyntheticFontBuilder.SpaceGlyph] = " ",
            },
            map);

        // Assert: the first text is shown bare; the second, which would extract a space, is in a span with its text
        Assert.Equal(
            "BT\n/F1 10 Tf\n(\0\u0001\0\b\0\u0002) Tj\n" +
            "/Span <</ActualText <FEFF004100A00042>>> BDC\n(\0\u0001\0\b\0\u0002) Tj\nEMC\nET\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that a target whose resources already use a name gets the next free name.
    /// </summary>
    [Fact]
    public void ContentSubsystem_Resources_ExistingNames_NotOverwritten()
    {
        // Arrange: a target whose resources already hold /F1 and /Im1
        var target = new RecordingContentTarget();
        target.Resources["Font"] = new PdfDictionary { ["F1"] = new PdfReference(900, 0) };
        target.Resources["XObject"] = new PdfDictionary { ["Im1"] = new PdfReference(901, 0) };

        // Act: use a new font and image
        new PdfContentBuilder(target)
            .DrawImage(PdfImage.FromPixels([7], 1, 1, PdfPixelFormat.Gray8))
            .SetFont(PdfStandardFont.Helvetica, 9)
            .Finish();

        // Assert: /Im2 and /F2, the existing entries unchanged
        Assert.Equal("/Im2 Do\n/F2 9 Tf\n", target.Text);
        Assert.Equal(new PdfReference(900, 0), target.Category("Font")["F1"]);
        Assert.Equal(new PdfReference(901, 0), target.Category("XObject")["Im1"]);
    }

    /// <summary>
    ///     Proves that a form XObject with a transparency group is built with the same builder and drawn on two
    ///     targets of its document.
    /// </summary>
    [Fact]
    public void ContentSubsystem_Forms_GroupedFormDrawnOnTwoTargets_SharedFormObject()
    {
        // Arrange: two targets of one document and a form with a group, an opacity, and text
        var first = new RecordingContentTarget();
        var second = new RecordingContentTarget(first.ResourceCache);
        var form = new PdfFormXObject(
            first.ResourceCache,
            new PdfRectangle(0, 0, 100, 50),
            PdfMatrix.Identity,
            new PdfTransparencyGroup { IsIsolated = true });
        form.BeginContent()
            .SetGraphicsState(new PdfExtGState { FillAlpha = 0.4 })
            .SetFillColor(PdfColor.FromRgb(1, 0, 0)).Rectangle(0, 0, 100, 50).Fill()
            .BeginText().SetFont(PdfStandardFont.HelveticaBold, 20).MoveText(5, 15).ShowText("DRAFT").EndText()
            .Finish();

        // Act: draw the form on both targets
        new PdfContentBuilder(first).DrawForm(form, 10, 10).Finish();
        new PdfContentBuilder(second).DrawForm(form).Finish();

        // Assert: one form stream, with its own resources and group, named /Fm1 on both targets
        var stream = first.Objects.GetStream(form.Reference!);
        var resources = Assert.IsType<PdfDictionary>(stream.Dictionary["Resources"]);
        Assert.True(resources.ContainsKey("Font"));
        Assert.True(resources.ContainsKey("ExtGState"));
        Assert.True(stream.Dictionary.ContainsKey("Group"));
        Assert.Equal(form.Reference, first.Category("XObject")["Fm1"]);
        Assert.Equal(form.Reference, second.Category("XObject")["Fm1"]);
    }

    /// <summary>
    ///     Proves that transparency is applied through graphics state parameter dictionaries with opacity and blend
    ///     mode.
    /// </summary>
    [Fact]
    public void ContentSubsystem_Transparency_OpacityAndBlendMode_WrittenAsExtGState()
    {
        // Arrange: a target
        var target = new RecordingContentTarget();

        // Act: apply a state with fill and stroke opacity and a blend mode, and draw
        new PdfContentBuilder(target)
            .SetGraphicsState(new PdfExtGState { FillAlpha = 0.3, StrokeAlpha = 0.6, BlendMode = PdfBlendMode.Screen })
            .Rectangle(0, 0, 1, 1).FillAndStroke()
            .Finish();

        // Assert: gs before the shape, and the parameter dictionary
        Assert.Equal("/GS1 gs\n0 0 1 1 re\nB\n", target.Text);
        var state = Assert.IsType<PdfDictionary>(target.Objects.Objects[0]);
        Assert.Equal(0.3, ((PdfReal)state["ca"]).Value);
        Assert.Equal(0.6, ((PdfReal)state["CA"]).Value);
        Assert.Equal(new PdfName("Screen"), state["BM"]);
    }

    /// <summary>
    ///     Proves that soft masks of every kind are written as graphics state parameters on two targets of one document:
    ///     one group form per mask for the whole document, group content with resources of its own (also a mask used
    ///     inside a mask group), and the clearing mask as /None.
    /// </summary>
    [Fact]
    public void ContentSubsystem_SoftMasks_AlphaLuminosityAndNone_WrittenAsExtGState()
    {
        // Arrange: two targets of one document; a luminosity mask that uses an alpha mask in its own group
        var first = new RecordingContentTarget();
        var second = new RecordingContentTarget(first.ResourceCache);
        var alpha = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 20, 20), group => group.Circle(10, 10, 8).Fill());
        var luminosity = PdfSoftMaskDefinition.Luminosity(
            PdfRectangle.FromSize(0, 0, 40, 40),
            group => group
                .SetGraphicsState(new PdfExtGState { SoftMask = alpha })
                .SetFillColor(PdfColor.FromGray(0.5)).Rectangle(0, 0, 40, 40).Fill());

        // Act: apply the luminosity mask on both targets and the alpha mask and the clearing mask on the first
        foreach (var target in new[] { first, second })
        {
            new PdfContentBuilder(target)
                .SaveState().SetGraphicsState(new PdfExtGState { SoftMask = luminosity }).Rectangle(0, 0, 40, 40).Fill().RestoreState()
                .Finish();
        }

        new PdfContentBuilder(first)
            .SetGraphicsState(new PdfExtGState { SoftMask = alpha })
            .SetGraphicsState(new PdfExtGState { SoftMask = PdfSoftMaskDefinition.None })
            .Finish();

        // Assert: two group forms for the document (the alpha mask's, then the luminosity mask's) and the states
        Assert.Equal(2, first.Objects.Objects.OfType<PdfStream>().Count());
        var luminosityForm = first.Objects.Objects.OfType<PdfStream>().Single(form => form.Dictionary.ContainsKey("Group") &&
            Assert.IsType<PdfDictionary>(form.Dictionary["Group"]).ContainsKey("CS"));
        var groupResources = Assert.IsType<PdfDictionary>(luminosityForm.Dictionary["Resources"]);
        Assert.Single(Assert.IsType<PdfDictionary>(groupResources["ExtGState"]));
        Assert.Equal(first.Category("ExtGState")["GS1"], second.Category("ExtGState")["GS1"]);
        Assert.Equal(3, first.Category("ExtGState").Count);
        Assert.Contains(first.Objects.Objects.OfType<PdfDictionary>(), state => state.Get("SMask") is PdfName { Value: "None" });
    }

    /// <summary>
    ///     Proves that axial and radial shadings used by two targets of one document are written once for the document:
    ///     the same shading is one object named in each target's resources, a fill shading with a matrix is a pattern
    ///     object of its own over the shared shading, and the page content refers to them by name.
    /// </summary>
    [Fact]
    public void ContentSubsystem_Shadings_AxialAndRadialOnTwoTargets_SharedShadingObject()
    {
        // Arrange: two targets of one document and two shadings
        var first = new RecordingContentTarget();
        var second = new RecordingContentTarget(first.ResourceCache);
        PdfGradientStop[] stops = [new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)), new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 1))];
        var axial = PdfShading.Axial((0, 0), (100, 0), stops);
        var radial = PdfShading.Radial((50, 50), 0, (50, 50), 50, stops);

        // Act
        new PdfContentBuilder(first).PaintShading(axial).PaintShading(radial).Finish();
        new PdfContentBuilder(second)
            .PaintShading(radial)
            .SetFillShading(axial, PdfMatrix.Translation(5, 5))
            .Rectangle(0, 0, 10, 10)
            .Fill()
            .Finish();

        // Assert: two shadings and one pattern in the document; each target names what it uses
        Assert.Equal(3, first.Objects.Objects.Count);
        Assert.Equal("/Sh1 sh\n/Sh2 sh\n", first.Text);
        Assert.Equal("/Sh1 sh\n/Pattern cs\n/P1 scn\n0 0 10 10 re\nf\n", second.Text);
        Assert.Equal(first.Category("Shading")["Sh2"], second.Category("Shading")["Sh1"]);
        var pattern = Assert.IsType<PdfDictionary>(first.Objects.Objects[2]);
        Assert.Equal(first.Category("Shading")["Sh1"], pattern["Shading"]);
        Assert.Equal(3, ((PdfInteger)Assert.IsType<PdfDictionary>(first.Objects.Objects[1])["ShadingType"]).Value);
    }

    /// <summary>
    ///     Proves that a shading with stop opacity is written as a graphics state with a luminosity soft mask whose group
    ///     form holds a DeviceGray shading with the same geometry, and that the mask is drawn once for the document even
    ///     when two targets paint the shading.
    /// </summary>
    [Fact]
    public void ContentSubsystem_Shadings_StopOpacity_MaskGroupGrayShadingAndExtGState()
    {
        // Arrange
        var first = new RecordingContentTarget();
        var second = new RecordingContentTarget(first.ResourceCache);
        var shading = PdfShading.Radial(
            (10, 10),
            0,
            (10, 10),
            10,
            [new PdfGradientStop(0, PdfColor.FromRgb(0, 0.5, 0)), new PdfGradientStop(1, PdfColor.FromRgb(0, 0.5, 0), 0)]);

        // Act
        new PdfContentBuilder(first).PaintShading(shading).Finish();
        new PdfContentBuilder(second).PaintShading(shading).Finish();

        // Assert: gray shading, mask group form, graphics state, color shading; both targets name the same objects
        Assert.Equal(4, first.Objects.Objects.Count);
        var form = Assert.Single(first.Objects.Objects.OfType<PdfStream>());
        Assert.Equal("/Sh1 sh\n", System.Text.Encoding.Latin1.GetString(form.EncodedData.ToArray()));
        Assert.Equal([-32767.0, -32767, 32767, 32767], Assert.IsType<PdfArray>(form.Dictionary["BBox"]).Select(item => ((PdfNumber)item).ToDouble()));
        Assert.Equal(first.Category("ExtGState")["GS1"], second.Category("ExtGState")["GS1"]);
        Assert.Equal(first.Category("Shading")["Sh1"], second.Category("Shading")["Sh1"]);
        Assert.Equal("q\n/GS1 gs\n/Sh1 sh\nQ\n", second.Text);
    }

    /// <summary>
    ///     Proves that a tiling pattern used by two targets of one document is drawn once for the document: the cell is
    ///     one pattern stream (one per matrix) that both targets name in their own /Pattern resources, the cell's
    ///     resources are its own, and the page content refers to the pattern by name for fill and stroke alike.
    /// </summary>
    [Fact]
    public void ContentSubsystem_TilingPatterns_UsedByFillAndStroke_SharedPatternAndResources()
    {
        // Arrange: two targets of one document and a pattern whose cell uses a font
        var first = new RecordingContentTarget();
        var second = new RecordingContentTarget(first.ResourceCache);
        var calls = 0;
        var pattern = PdfTilingPattern.Colored(
            PdfRectangle.FromSize(0, 0, 10, 10),
            cell =>
            {
                calls++;
                cell.BeginText().SetFont(PdfStandardFont.Helvetica, 8).ShowText("a").EndText();
            });

        // Act
        new PdfContentBuilder(first).SetFillPattern(pattern).SetStrokePattern(pattern).Rectangle(0, 0, 10, 10).FillAndStroke().Finish();
        new PdfContentBuilder(second).SetFillPattern(pattern).SetStrokePattern(pattern, PdfMatrix.Translation(1, 2)).Finish();

        // Assert: one call; the font and two pattern streams (identity, translation) exist
        Assert.Equal(1, calls);
        Assert.Equal("/Pattern cs\n/P1 scn\n/Pattern CS\n/P1 SCN\n0 0 10 10 re\nB\n", first.Text);
        Assert.Equal("/Pattern cs\n/P1 scn\n/Pattern CS\n/P2 SCN\n", second.Text);
        Assert.Equal(first.Category("Pattern")["P1"], second.Category("Pattern")["P1"]);
        Assert.NotEqual(second.Category("Pattern")["P1"], second.Category("Pattern")["P2"]);
        Assert.Equal(2, first.Objects.Objects.OfType<PdfStream>().Count());
        var stream = first.Objects.GetStream(first.Category("Pattern")["P1"]);
        var resources = Assert.IsType<PdfDictionary>(stream.Dictionary["Resources"]);
        Assert.Single(Assert.IsType<PdfDictionary>(resources["Font"]));
        Assert.False(first.Resources.ContainsKey("Font"));
    }

    /// <summary>
    ///     Proves that marked-content sequences are written around content, nested, with property lists and MCIDs.
    /// </summary>
    [Fact]
    public void ContentSubsystem_MarkedContent_NestedSequences_Written()
    {
        // Arrange: a target
        var target = new RecordingContentTarget();

        // Act: an artifact around a line, and a paragraph with an MCID inside a text object
        new PdfContentBuilder(target)
            .BeginMarkedContent(new PdfName("Artifact"))
            .MoveTo(0, 0).LineTo(100, 0).Stroke()
            .EndMarkedContent()
            .BeginText().SetFont(PdfStandardFont.Helvetica, 10)
            .BeginMarkedContent(new PdfName("P"), 0).ShowText("Hello").EndMarkedContent()
            .EndText()
            .Finish();

        // Assert: the sequences in order
        Assert.Equal(
            "/Artifact BMC\n0 0 m\n100 0 l\nS\nEMC\nBT\n/F1 10 Tf\n/P <</MCID 0>> BDC\n(Hello) Tj\nEMC\nET\n",
            target.Text);
    }

    /// <summary>
    ///     Proves that content of a page and of a form XObject is tagged as content of structure elements, with
    ///     marked-content identifiers numbered per page and form.
    /// </summary>
    [Fact]
    public void ContentSubsystem_Tagging_PageAndFormContent_TaggedAsElementContent()
    {
        // Arrange: a document with two elements, a page, and a form (the Document subsystem and the structure builder
        // are documented dependencies; the content targets here are real pages and forms)
        using var document = PdfDocument.Create();
        var heading = document.StructureBuilder.BeginElement(PdfStandardStructureType.H1);
        var figure = document.StructureBuilder.BeginElement(PdfStandardStructureType.Figure);
        var page = document.AddPage(PdfPageSize.A4);
        var form = document.CreateFormXObject(new PdfRectangle(0, 0, 10, 10));

        // Act: tag text and a rectangle on the page, and a rectangle in the form
        var content = page.BeginContent();
        using (content.Tag(heading))
        {
            content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).ShowText("Title").EndText();
        }

        using (content.Tag(figure))
        {
            content.Rectangle(0, 0, 5, 5).Fill();
        }

        content.Finish();
        var formContent = form.BeginContent();
        using (formContent.Tag(figure))
        {
            formContent.Rectangle(0, 0, 5, 5).Fill();
        }

        formContent.Finish();

        // Assert: the page's marked-content identifiers count from 0 and the elements' kids follow the calls: the
        // heading has one integer kid, the figure an integer kid on its page and a pending reference from the form
        var text = System.Text.Encoding.Latin1.GetString(page.GetContentData());
        Assert.Contains("/H1 <</MCID 0>> BDC", text, StringComparison.Ordinal);
        Assert.Contains("/Figure <</MCID 1>> BDC", text, StringComparison.Ordinal);
        Assert.Equal(0L, Assert.IsType<PdfInteger>(Assert.Single(Assert.IsType<PdfArray>(heading.Dictionary["K"]))).Value);
        var figureKids = Assert.IsType<PdfArray>(figure.Dictionary["K"]);
        Assert.Equal(2, figureKids.Count);
        Assert.Equal(1L, Assert.IsType<PdfInteger>(figureKids[0]).Value);
        var formKid = Assert.IsType<PdfDictionary>(figureKids[1]);
        Assert.Equal(0L, Assert.IsType<PdfInteger>(formKid["MCID"]).Value);
    }

    /// <summary>
    ///     Proves that artifacts are written with their type, subtype, bounding box, and attached edges, on a page and
    ///     in a form, and that artifact content needs no structure element.
    /// </summary>
    [Fact]
    public void ContentSubsystem_Artifacts_TypedArtifactsOnTargets_Written()
    {
        // Arrange: a target, and a form of a document
        var target = new RecordingContentTarget();
        using var document = PdfDocument.Create();
        var form = document.CreateFormXObject(new PdfRectangle(0, 0, 10, 10));

        // Act: a footer artifact on the target, and a background artifact in the form
        var builder = new PdfContentBuilder(target);
        using (builder.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Footer, new PdfRectangle(0, 0, 100, 20), PdfArtifactEdges.Bottom))
        {
            builder.Rectangle(0, 0, 100, 20).Fill();
        }

        builder.Finish();
        var formContent = form.BeginContent();
        using (formContent.Artifact(PdfArtifactType.Background))
        {
            formContent.Rectangle(0, 0, 10, 10).Fill();
        }

        formContent.Finish();

        // Assert: the page's property list and sequence, and the form stream's sequence
        Assert.Equal(
            "/Artifact <</Type /Pagination /Subtype /Footer /BBox [0 0 100 20] /Attached [/Bottom]>> BDC\n0 0 100 20 re\nf\nEMC\n",
            target.Text.Replace("\r\n", "\n", StringComparison.Ordinal));
        Assert.NotNull(form.Reference);
    }

    /// <summary>
    ///     Proves that the document's untagged-content handling applies to every kind of drawing outside a tag or
    ///     artifact: shown text, images, and forms are refused under the throwing handling, tagged and artifact
    ///     content is not, and a refused image registers nothing.
    /// </summary>
    [Fact]
    public void ContentSubsystem_UntaggedGuard_ThrowHandling_RefusesTextImagesAndForms()
    {
        // Arrange: a document that throws on untagged content, a finished form, an image, and a page
        using var document = PdfDocument.Create();
        var form = document.CreateFormXObject(new PdfRectangle(0, 0, 10, 10));
        form.BeginContent().Finish();
        document.StructureBuilder.UntaggedContent = PdfUntaggedContentHandling.Throw;
        var image = PdfImage.FromPixels([0, 255], 2, 1, PdfPixelFormat.Gray8);
        var page = document.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();

        // Act / Assert: images and forms are refused before they are registered
        Assert.Throws<InvalidOperationException>(() => content.DrawImage(image, 0, 0, 10, 10));
        Assert.Throws<InvalidOperationException>(() => content.DrawForm(form));
        Assert.False(page.Resources.ContainsKey("XObject"));

        // Act / Assert: inside an artifact the same drawing is allowed
        using (content.Artifact())
        {
            content.DrawImage(image, 0, 0, 10, 10).DrawForm(form);
        }

        // Act / Assert: shown text is refused outside, and allowed in a text object inside an artifact
        content.BeginText().SetFont(PdfStandardFont.Helvetica, 12);
        Assert.Throws<InvalidOperationException>(() => content.ShowText("x"));
        using (content.Artifact())
        {
            content.ShowText("x");
        }

        content.EndText().Finish();
        Assert.Equal(2, Assert.IsType<PdfDictionary>(page.Resources["XObject"]).Count);
    }

    /// <summary>
    ///     Proves that misuse is refused with the documented exceptions and incomplete content is not stored.
    /// </summary>
    [Fact]
    public void ContentSubsystem_Validation_MisuseAndIncompleteContent_Refused()
    {
        // Arrange: a builder with an open text object
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target).BeginText();

        // Act / Assert: wrong state, missing font, invalid operand, and incomplete content
        Assert.Throws<InvalidOperationException>(() => builder.Rectangle(0, 0, 1, 1));
        Assert.Throws<InvalidOperationException>(() => builder.ShowText("no font"));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.MoveText(double.NaN, 0));
        Assert.Throws<InvalidOperationException>(builder.Finish);
        Assert.Empty(target.Writes);

        // Act / Assert: completing the content allows one finish, then the builder is closed
        builder.EndText().Finish();
        Assert.Throws<InvalidOperationException>(() => builder.SaveState());
        Assert.Equal("BT\nET\n", target.Text);
    }

    /// <summary>
    ///     Proves that content written by the builder parses back into its operators and operands, and that writing
    ///     the parsed operations gives the builder's bytes back exactly, because building and editing share one
    ///     syntax.
    /// </summary>
    [Fact]
    public void ContentSubsystem_ParseOperations_BuilderOutput_SameOperatorsAndOperands()
    {
        // Arrange: builder content with graphics state, shapes, kerned text, marked content, and an image
        var target = new RecordingContentTarget();
        new PdfContentBuilder(target)
            .SaveState()
            .Transform(new PdfMatrix(1, 0, 0, 1, 3E+9, 0.25))
            .SetLineWidth(0.5).SetDashPattern([2, 1], 0).SetStrokeColor(PdfColor.FromRgb(0, 0, 1))
            .Rectangle(0, 0, 50, 25).Stroke()
            .RestoreState()
            .BeginMarkedContent(new PdfName("Artifact"))
            .SetFillColor(PdfColor.FromCmyk(0, 0, 0, 1)).Circle(100, 100, 1).Fill(PdfFillRule.EvenOdd)
            .EndMarkedContent()
            .BeginText().SetFont(PdfStandardFont.TimesRoman, 11).MoveText(72, 720)
            .BeginMarkedContent(new PdfName("P"), 0).ShowText("AV (x)", kerning: true).EndMarkedContent()
            .EndText()
            .DrawImage(PdfImage.FromPixels([0, 0, 0], 1, 1, PdfPixelFormat.Rgb24), 0, 0, 10, 10)
            .Finish();
        var built = Assert.Single(target.Writes);

        // Act: parse the content and write the operations again
        var (operations, issues) = PdfContentParser.ParseWithIssues(built);
        var written = PdfContentOperation.Serialize(operations);

        // Assert: the operators in order, typed operands, no issues, and the same bytes
        Assert.Equal(
            [
                "q", "cm", "w", "d", "RG", "re", "S", "Q", "BMC", "k", "m", "c", "c", "c", "c", "h", "f*", "EMC",
                "BT", "Tf", "Td", "BDC", "TJ", "EMC", "ET", "q", "cm", "Do", "Q",
            ],
            operations.Select(operation => operation.Operator));
        Assert.Equal(
            "cm int:1 int:0 int:0 int:1 real:3000000000.0000000000 real:0.2500000000",
            ContentOperationText.Describe(operations[1]));
        Assert.Equal("BDC name:50 <<name:4D434944 int:0>>", ContentOperationText.Describe(operations[21]));
        Assert.Empty(issues);
        Assert.Equal(built, written);
    }

    /// <summary>
    ///     Proves that the scan mode reads the content that the builder wrote as the mode that builds operations does,
    ///     operator for operator, and tells apart the operators of interest with the names they use: the flat colors, the
    ///     font, shown text, saved and restored states, and the drawn XObject.
    /// </summary>
    [Fact]
    public void ContentSubsystem_ScanOperations_BuilderOutput_ToldApartAsTheOperationsRead()
    {
        // Arrange: the content of the parse test
        var target = new RecordingContentTarget();
        new PdfContentBuilder(target)
            .SaveState()
            .Transform(new PdfMatrix(1, 0, 0, 1, 3E+9, 0.25))
            .SetLineWidth(0.5).SetDashPattern([2, 1], 0).SetStrokeColor(PdfColor.FromRgb(0, 0, 1))
            .Rectangle(0, 0, 50, 25).Stroke()
            .RestoreState()
            .BeginMarkedContent(new PdfName("Artifact"))
            .SetFillColor(PdfColor.FromCmyk(0, 0, 0, 1)).Circle(100, 100, 1).Fill(PdfFillRule.EvenOdd)
            .EndMarkedContent()
            .BeginText().SetFont(PdfStandardFont.TimesRoman, 11).MoveText(72, 720)
            .BeginMarkedContent(new PdfName("P"), 0).ShowText("AV (x)", kerning: true).EndMarkedContent()
            .EndText()
            .DrawImage(PdfImage.FromPixels([0, 0, 0], 1, 1, PdfPixelFormat.Rgb24), 0, 0, 10, 10)
            .Finish();
        var built = Assert.Single(target.Writes);

        // Act: read the operations in both modes
        var operations = PdfContentParser.Parse(built);
        var parser = new PdfContentParser(built);
        var scanned = new List<PdfContentParser.ScanOperation>();
        while (parser.TryReadScan(out var operation))
        {
            scanned.Add(operation);
        }

        // Assert: one operation per operator, the operators of interest told apart, and the names the font and the image have
        Assert.Equal(operations.Count, scanned.Count);
        Assert.Equal(
            [
                "Save", "Other", "Other", "Other", "FlatRgb", "Other", "Other", "Restore", "Other", "FlatCmyk", "Other", "Other",
                "Other", "Other", "Other", "Other", "Other", "Other", "Other", "SelectFont", "Other", "Other", "ShowText", "Other",
                "Other", "Save", "Other", "XObject", "Restore",
            ],
            scanned.Select(operation => operation.Operator.ToString()));
        Assert.Equal(((PdfName)operations[19].Operands[0]).Value, scanned[19].Name?.Value);
        Assert.Equal(((PdfName)operations[27].Operands[0]).Value, scanned[27].Name?.Value);
        Assert.Empty(parser.Issues);
    }

    /// <summary>
    ///     Proves that hand-written content with comments, irregular white space, every operand kind, unknown
    ///     operators, and inline images reads the same after it is written and read again.
    /// </summary>
    [Fact]
    public void ContentSubsystem_SerializeOperations_ParseSerializeParse_Equal()
    {
        // Arrange: content as other producers write it
        var content = System.Text.Encoding.Latin1.GetBytes(
            "%comment\r\nq 1 0 0 1 .5 -.25 cm/F1 12 Tf[(A)-120.123456789012<0102>]TJ\t" +
            "/Span<</ActualText<FEFF0041>/Nested<</A[1 2[3]]>>>>BDC EMC true false null xop " +
            "BI /W 4 /H 1 /CS /G /BPC 8 ID \u0000 EI\nEI Q\r" +
            "BI /W 1 /H 1 /F /AHx ID 4F>EI (\\(\\)\\\\\\n) Tj");

        // Act: parse, write, and parse again
        var (first, issues) = PdfContentParser.ParseWithIssues(content);
        var second = PdfContentParser.Parse(PdfContentOperation.Serialize(first));

        // Assert: the same operations, operand by operand, and no issues
        Assert.Equal(11, first.Count);
        Assert.Equal(ContentOperationText.Describe(first), ContentOperationText.Describe(second));
        Assert.Empty(issues);
    }

    /// <summary>
    ///     Proves that inline images with binary data holding <c>EI</c>, ASCII data, and JPEG data read back the same
    ///     after they are written, with their parameters kept as written and available expanded.
    /// </summary>
    [Fact]
    public void ContentSubsystem_InlineImages_BinaryAndAsciiData_RoundTrip()
    {
        // Arrange: three inline images created by the application
        var binary = PdfContentOperation.CreateInlineImage(
            new PdfDictionary { ["W"] = new PdfInteger(6), ["H"] = new PdfInteger(1), ["CS"] = new PdfName("G"), ["BPC"] = new PdfInteger(8) },
            "\nEI Q\n"u8.ToArray());
        var ascii = PdfContentOperation.CreateInlineImage(
            new PdfDictionary { ["W"] = new PdfInteger(1), ["H"] = new PdfInteger(1), ["F"] = new PdfName("A85") },
            "!!~>"u8.ToArray());
        var jpeg = PdfContentOperation.CreateInlineImage(
            new PdfDictionary { ["W"] = new PdfInteger(1), ["H"] = new PdfInteger(1), ["F"] = new PdfName("DCT") },
            new byte[] { 0xFF, 0xD8, 0x0A, 0x45, 0x49, 0x20, 0xFF, 0xD9 });

        // Act: write them between other operations and read them back
        var (operations, issues) = PdfContentParser.ParseWithIssues(
            PdfContentOperation.Serialize([new PdfContentOperation("q"), binary, ascii, jpeg, new PdfContentOperation("Q")]));

        // Assert: the same images, parameters as written, the expanded filter name, and no issues
        Assert.Equal(
            ContentOperationText.Describe([new PdfContentOperation("q"), binary, ascii, jpeg, new PdfContentOperation("Q")]),
            ContentOperationText.Describe(operations));
        Assert.Equal(new PdfName("ASCII85Decode"), operations[2].GetExpandedInlineImageParameters()["Filter"]);
        Assert.Empty(issues);
    }

    /// <summary>
    ///     Proves that malformed content never throws: every defect is reported and the valid operations around it
    ///     are read.
    /// </summary>
    [Fact]
    public void ContentSubsystem_MalformedContent_DefectsReportedAndSkipped()
    {
        // Arrange: content with a stray parenthesis, a stray bracket, a broken array, an over-long operator, an
        // inline image without an end, and the valid operations q, w, TJ, and BI around them
        var content = System.Text.Encoding.Latin1.GetBytes(
            "q 1 ) w ] [(a) Tj] TJ " + new string('z', 70) + " BI /W 1 /H 1 /F /Fl ID \u0001\u0002");

        // Act: parse it
        var (operations, issues) = PdfContentParser.ParseWithIssues(content);

        // Assert: the valid operations and one issue per defect
        Assert.Equal(["q", "w", "Tj", "TJ", "BI"], operations.Select(operation => operation.Operator));
        Assert.Equal(
            [
                PdfContentIssueKind.SyntaxError,
                PdfContentIssueKind.UnexpectedToken,
                PdfContentIssueKind.SyntaxError,
                PdfContentIssueKind.UnexpectedToken,
                PdfContentIssueKind.OperatorTooLong,
                PdfContentIssueKind.InlineImageEndNotFound,
            ],
            issues.Select(issue => issue.Kind));
    }

    /// <summary>
    ///     Draws a line of text.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="text">The text.</param>
    private static void Line(PdfContentBuilder content, string text) =>
        content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText(text).EndText();

    /// <summary>
    ///     Proves that content tagged as one element on two pages and in a form is numbered per page and form, that the
    ///     element's content is found on each, and that the reader of the saved document assigns each text to its element.
    /// </summary>
    [Fact]
    public void ContentSubsystem_Tagging_ElementOnTwoPagesAndForm_NumberedPerPageAndFound()
    {
        // Arrange: a paragraph tagged on two pages, and a note tagged in a form drawn on the first page
        using var built = PdfDocument.Create();
        built.Language = "en";
        var first = built.AddPage(PdfPageSize.A4);
        var second = built.AddPage(PdfPageSize.A4);
        var form = built.CreateFormXObject(new PdfRectangle(0, 0, 100, 20));
        using var document = built.StructureBuilder.BeginElement(PdfStandardStructureType.Document);
        using var paragraph = document.BeginChild(PdfStandardStructureType.P);
        using var note = document.BeginChild(PdfStandardStructureType.Note);

        // Act: tag the paragraph on both pages and the note in the form, then save and read back
        var formContent = form.BeginContent();
        using (formContent.Tag(note))
        {
            formContent.BeginText().SetFont(PdfStandardFont.Helvetica, 10).MoveText(2, 5).ShowText("Form note").EndText();
        }

        formContent.Finish();
        var firstContent = first.BeginContent();
        using (firstContent.Tag(paragraph))
        {
            Line(firstContent, "First");
        }

        firstContent.DrawForm(form, 72, 600);
        firstContent.Finish();
        var secondContent = second.BeginContent();
        using (secondContent.Tag(paragraph))
        {
            Line(secondContent, "Second");
        }

        secondContent.Finish();
        note.End();
        paragraph.End();
        document.End();
        using var reopened = PdfDocument.Open(built.ToArray());
        var tree = PdfStructureTree.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);
        var firstLinked = PdfStructureContent.Link(tree, reopened.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
        var secondLinked = PdfStructureContent.Link(tree, reopened.Pages[1], null, cancellationToken: TestContext.Current.CancellationToken);
        var paragraphElement = Assert.Single(tree.EnumerateElements(), element => element.StandardType?.Value == "P");
        var noteElement = Assert.Single(tree.EnumerateElements(), element => element.StandardType?.Value == "Note");

        // Assert: identifiers restart on each page, and each element's content is found, also on the second page
        Assert.Contains("/P <</MCID 0>> BDC", System.Text.Encoding.Latin1.GetString(built.Pages[0].GetContentData()), StringComparison.Ordinal);
        Assert.Contains("/P <</MCID 0>> BDC", System.Text.Encoding.Latin1.GetString(built.Pages[1].GetContentData()), StringComparison.Ordinal);
        Assert.Equal("First", firstLinked.GetText(paragraphElement).Trim());
        Assert.Equal("Second", secondLinked.GetText(paragraphElement).Trim());
        Assert.Equal("Form note", firstLinked.GetText(noteElement).Trim());
    }

    /// <summary>
    ///     Proves that content marked as an artifact, with a type, subtype, and bounding box, is written with its property list
    ///     and that the reader of the saved document leaves it out of the logical structure.
    /// </summary>
    [Fact]
    public void ContentSubsystem_Artifacts_PaginationHeader_WrittenAndLeftOutOfStructure()
    {
        // Arrange: a header artifact and a tagged paragraph on one page
        using var built = PdfDocument.Create();
        built.Language = "en";
        var page = built.AddPage(PdfPageSize.A4);
        var paragraph = built.StructureBuilder.BeginElement(PdfStandardStructureType.P);

        // Act
        var content = page.BeginContent();
        using (content.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Header, new PdfRectangle(0, 800, 600, 842)))
        {
            Line(content, "Running header");
        }

        using (content.Tag(paragraph))
        {
            Line(content, "Body");
        }

        content.Finish();
        paragraph.End();
        using var reopened = PdfDocument.Open(built.ToArray());
        var tree = PdfStructureTree.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);
        var linked = PdfStructureContent.Link(tree, reopened.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
        var element = Assert.Single(tree.EnumerateElements());

        // Assert: the property list is written, only the paragraph is in the structure
        Assert.Contains(
            "/Artifact <</Type /Pagination /Subtype /Header /BBox [0 800 600 842]>> BDC",
            System.Text.Encoding.Latin1.GetString(page.GetContentData()),
            StringComparison.Ordinal);
        Assert.Equal("Body", linked.GetText(element).Trim());
        Assert.Equal(1, tree.ContentReferenceCount);
    }

    /// <summary>
    ///     Proves that the document's handling of untagged content applies to the drawing of page content: allowed
    ///     silently, reported once per content builder, or refused, and that tagged content and artifacts are never
    ///     affected.
    /// </summary>
    [Fact]
    public void ContentSubsystem_UntaggedGuard_AllowReportThrow_AppliedToDrawing()
    {
        // Arrange
        using var document = PdfDocument.Create();
        var structure = document.StructureBuilder;
        var page = document.AddPage(PdfPageSize.A4);
        var element = structure.BeginElement(PdfStandardStructureType.P);

        // Act and assert: allow draws silently
        var allowed = page.BeginContent();
        Line(allowed, "Allowed");
        allowed.Finish();
        Assert.Empty(structure.UntaggedContentIssues);

        // Report records the drawing once for the content builder, with the page
        structure.UntaggedContent = PdfUntaggedContentHandling.Report;
        var reported = page.BeginContent();
        Line(reported, "Reported");
        Line(reported, "Again");
        reported.Finish();
        var issue = Assert.Single(structure.UntaggedContentIssues);
        Assert.Equal((PdfUaIssueKind.UntaggedContent, 0), (issue.Kind, issue.PageIndex));

        // Throw refuses drawing outside tags and artifacts, but not inside them
        structure.UntaggedContent = PdfUntaggedContentHandling.Throw;
        var refused = page.BeginContent();
        using (refused.Tag(element))
        {
            Line(refused, "Tagged");
        }

        using (refused.Artifact())
        {
            Line(refused, "Artifact");
        }

        refused.BeginText().SetFont(PdfStandardFont.Helvetica, 12);
        Assert.Throws<InvalidOperationException>(() => refused.ShowText("Untagged"));
    }
}
