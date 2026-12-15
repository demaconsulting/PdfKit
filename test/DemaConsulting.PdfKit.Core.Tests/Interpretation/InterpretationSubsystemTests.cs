using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Interpretation;

/// <summary>
///     Subsystem tests for the Interpretation subsystem: the interpreter, device, graphics state, path, and text
///     positioning units working together on whole pages.
/// </summary>
/// <remarks>
///     Pages are built with PdfKit's content builder (Content subsystem), saved, and reopened (Document subsystem), or
///     written by the independent <see cref="PdfTestFileBuilder"/>; the Interpretation subsystem's public interface
///     runs them into a <see cref="RecordingContentDevice"/>. Fonts are decoded by the Fonts subsystem. These are the
///     subsystem's documented dependencies.
/// </remarks>
public class InterpretationSubsystemTests
{
    /// <summary>
    ///     The precision, in decimal places, of position comparisons that involve font metrics.
    /// </summary>
    private const int Precision = 6;

    /// <summary>
    ///     Saves a document and opens the saved bytes.
    /// </summary>
    /// <param name="document">The document to save.</param>
    /// <returns>The reopened document.</returns>
    private static PdfDocument SaveAndOpen(PdfDocument document) => PdfDocument.Open(document.ToArray());

    /// <summary>
    ///     Proves that the Interpretation subsystem tracks the clip while it evaluates optional content: a page with
    ///     hidden and visible layers, a form in a hidden layer, and a clip set inside a hidden layer reports every
    ///     event with its hidden and clipped-out flags, and the same page run with hidden content skipped delivers
    ///     only the visible content while the state events and the clip still apply.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_OptionalContentAndClips_FlaggedSkippedAndTracked()
    {
        // Arrange: a glyph in the off layer, a clip to [0 0 300 300] inside the off layer, then a glyph inside the
        // clip and one outside it in the on layer, and a form of the off layer that draws a glyph
        using var document = OptionalContentTestFile.Open(
            "/OC /Off BDC BT /F1 10 Tf 50 50 Td (a) Tj ET 0 0 300 300 re W n EMC " +
            "/OC /On BDC BT /F1 10 Tf 100 100 Td (b) Tj 1 0 0 1 400 400 Tm (c) Tj ET EMC /FmOff Do",
            OptionalContentTestFile.StandardProperties,
            OptionalContentTestFile.StandardObjects,
            OptionalContentTestFile.StandardResources + " /XObject << /FmOff 12 0 R >>",
            more: builder => builder.Stream(
                12,
                "/Type /XObject /Subtype /Form /BBox [0 0 1000 1000] /OC 11 0 R /Resources << /Font << /F1 5 0 R >> >>",
                PdfTestFileBuilder.Latin1("BT /F1 10 Tf 10 10 Td (f) Tj ET")));

        // Act: run the page by default and with hidden content skipped
        var all = new RecordingContentDevice();
        new PdfContentInterpreter(all).Run(document.Pages[0], PdfMatrix.Identity, TestContext.Current.CancellationToken);
        var skipped = new RecordingContentDevice();
        new PdfContentInterpreter(skipped, new PdfInterpreterOptions { SkipHiddenOptionalContent = true })
            .Run(document.Pages[0], PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: by default every glyph arrives with its flags: hidden (a and the form's f), clipped out (c: the clip
        // that the hidden layer set applies to what follows it; a was shown before the clip, and f lies inside it)
        Assert.Equal(["a", "b", "c", "f"], all.Glyphs.Select(glyph => glyph.Unicode).ToArray());
        Assert.Equal([true, false, false, true], all.Glyphs.Select(glyph => glyph.IsOptionalContentHidden).ToArray());
        Assert.Equal([false, false, true, false], all.Glyphs.Select(glyph => glyph.IsClippedOut).ToArray());

        // Assert: skipping leaves the visible glyphs, the clip event, and not the hidden form
        Assert.Equal("bc", skipped.Text);
        Assert.Single(skipped.Clips);
        Assert.True(skipped.Glyphs[1].IsClippedOut);
        Assert.Single(skipped.ContentBegun);
        Assert.Equal(2, all.ContentBegun.Count);
        Assert.True(all.ContentBegun[1].Scope.IsOptionalContentHidden);
    }

    /// <summary>
    ///     Runs a page into a new recording device.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The device.</returns>
    private static RecordingContentDevice Run(PdfPage page)
    {
        var device = new RecordingContentDevice();
        new PdfContentInterpreter(device).Run(page);
        return device;
    }

    /// <summary>
    ///     Proves that a device finds the resources active at every event without tracking them: the scope of an event
    ///     resolves the pattern a color names to the same object the color state carries, in the page and in a form
    ///     with its own resources.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_ScopeResources_DeviceFindsActiveResourcesAndPatterns()
    {
        // Arrange: a page and a form that each fill with a pattern named /P1, defined differently in their own resources
        using var document = ExtractionTestFile.Open(
            "/Pattern cs /P1 scn 0 0 10 10 re f /Fm1 Do",
            "/Pattern << /P1 5 0 R >> /XObject << /Fm1 6 0 R >>",
            objects: builder => builder
                .Object(5, "<< /PatternType 2 /Shading << /ShadingType 2 /ColorSpace /DeviceRGB /Coords [0 0 1 0] >> >>")
                .Stream(6, "/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Resources << /Pattern << /P1 7 0 R >> >>", PdfTestFileBuilder.Latin1("/Pattern cs /P1 scn 0 0 10 10 re f"))
                .Object(7, "<< /PatternType 2 /Shading << /ShadingType 3 /ColorSpace /DeviceRGB /Coords [0 0 0 1 1 5] >> >>"));

        // Act: run the page
        var device = Run(document.Pages[0]);

        // Assert: two fills, one on the page and one in the form, with different patterns
        Assert.Equal(2, device.Paths.Count);
        Assert.Equal([PdfContentScopeKind.Page, PdfContentScopeKind.Form], device.Paths.Select(path => path.Location.Scope.Kind));
        Assert.NotNull(device.Paths[0].State.FillColor.Pattern);
        Assert.NotSame(device.Paths[0].State.FillColor.Pattern, device.Paths[1].State.FillColor.Pattern);

        // Assert: the scope of each event finds the very pattern the color carries
        foreach (var path in device.Paths)
        {
            Assert.Same(path.State.FillColor.Pattern, path.Location.Scope.GetResource("Pattern", path.State.FillColor.PatternName!));
        }

        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that a renderer-style device reads a transparency group and a soft mask from a whole page without
    ///     tracking anything: the page group is reported, the group form starts reset with its invoking state in the
    ///     scope event, and the soft mask keeps the matrix of its <c>gs</c> operator while the content moves on.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_Transparency_DeviceSeesGroupsAndMasksWithoutTracking()
    {
        // Arrange: a page with its own group that sets a soft mask and alpha under a scaling, then draws a group form
        using var document = ExtractionTestFile.Open(
            "0.5 0 0 0.5 10 10 cm /GS gs 2 0 0 2 0 0 cm 0 0 1 1 re f /Fm1 Do",
            "/ExtGState << /GS 5 0 R >> /XObject << /Fm1 7 0 R >>",
            pageEntries: "/Group << /S /Transparency /I true /CS /DeviceRGB >>",
            objects: builder => builder
                .Object(5, "<< /ca 0.5 /BM /Multiply /SMask << /S /Luminosity /G 6 0 R /BC [0] >> >>")
                .Stream(6, "/Type /XObject /Subtype /Form /BBox [0 0 1 1] /Group << /S /Transparency /CS /DeviceGray >>", PdfTestFileBuilder.Latin1("1 g 0 0 1 1 re f"))
                .Stream(7, "/Type /XObject /Subtype /Form /BBox [0 0 1 1] /Group << /S /Transparency /K true >>", PdfTestFileBuilder.Latin1("0 0 1 1 re f")));

        // Act: run the page
        var device = Run(document.Pages[0]);

        // Assert: the page is an isolated group scope with no invoking state
        var page = device.ContentBegun[0];
        Assert.True(page.Scope.IsTransparencyGroup && page.Scope.IsIsolated);
        Assert.Null(page.InvokingState);
        Assert.Equal("DeviceRGB", Assert.IsType<PdfName>(page.Scope.RawGroupColorSpace).Value);

        // Assert: the soft mask has the matrix of the gs operator although the CTM changed afterwards
        var mask = device.Paths[0].State.SoftMask!;
        Assert.Equal(new PdfMatrix(0.5, 0, 0, 0.5, 10, 10), mask.Transform);
        Assert.Equal(new PdfMatrix(1, 0, 0, 1, 10, 10), device.Paths[0].State.Transform);
        Assert.Equal(PdfSoftMaskSubtype.Luminosity, mask.Subtype);
        Assert.Equal([0.0], mask.Backdrop);
        var maskGroup = Assert.IsType<PdfDictionary>(mask.Group!.Dictionary["Group"]);
        Assert.Equal("DeviceGray", Assert.IsType<PdfName>(maskGroup["CS"]).Value);

        // Assert: the group form starts reset, and its scope event holds the values the page had
        var form = device.ContentBegun[1];
        Assert.True(form.Scope.IsTransparencyGroup && form.Scope.IsKnockout);
        Assert.Equal((1.0, new PdfName("Normal")), (device.Paths[1].State.FillAlpha, (PdfName)device.Paths[1].State.RawBlendMode));
        Assert.Null(device.Paths[1].State.SoftMask);
        Assert.Equal(0.5, form.InvokingState!.FillAlpha);
        Assert.Same(mask, form.InvokingState.SoftMask);
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     A device that counts the saved states from the state events only, and starts a second run of the page with a
    ///     shared cache from the paint at page level.
    /// </summary>
    /// <param name="page">The page the nested run interprets.</param>
    /// <param name="cache">The cache the nested interpreter shares.</param>
    private sealed class StackMirroringDevice(PdfPage page, PdfInterpreterCache cache) : PdfContentDevice
    {
        /// <summary>
        ///     The number of saved states the device holds.
        /// </summary>
        private int _depth;

        /// <summary>
        ///     Gets the saved states held at each paint.
        /// </summary>
        public List<int> PaintDepths { get; } = [];

        /// <summary>
        ///     Gets the glyphs shown.
        /// </summary>
        public List<PdfGlyphEvent> Glyphs { get; } = [];

        /// <summary>
        ///     Gets the number of saved states the device holds.
        /// </summary>
        public int Depth => _depth;

        /// <summary>
        ///     Gets the device of the nested run, or null before it ran.
        /// </summary>
        public RecordingContentDevice? Nested { get; private set; }

        /// <inheritdoc />
        public override void SaveState(in PdfStateEvent e) => _depth += e.IsStored ? 1 : 0;

        /// <inheritdoc />
        public override void RestoreState(in PdfStateEvent e) => _depth -= e.IsApplied ? 1 : 0;

        /// <inheritdoc />
        public override void ShowGlyph(in PdfGlyphEvent e) => Glyphs.Add(e);

        /// <inheritdoc />
        public override void PaintPath(in PdfPathEvent e)
        {
            PaintDepths.Add(_depth);
            if (e.Location.Scope.Kind == PdfContentScopeKind.Page && Nested is null)
            {
                Nested = new RecordingContentDevice();
                new PdfContentInterpreter(Nested, null, cache).Run(page);
            }
        }
    }

    /// <summary>
    ///     Proves that a device mirrors the saved states of a whole page from the state events alone, including the
    ///     states a form leaves saved, and starts a second run of the page from inside a callback that reuses the
    ///     fonts of the first through a shared cache.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_StateEventsAndSharedCache_DeviceMirrorsStackAndNestedRunSharesFonts()
    {
        // Arrange: a page that saves around a form whose content leaves two states saved, shows text, and paints
        using var document = ExtractionTestFile.Open(
            "q /Fm Do Q BT /F1 12 Tf (A) Tj ET 0 0 1 1 re f",
            "/Font << /F1 5 0 R >> /XObject << /Fm 6 0 R >>",
            objects: builder => builder
                .Object(5, ExtractionTestFile.TestFont())
                .Stream(6, "/Type /XObject /Subtype /Form /BBox [0 0 10 10]", PdfTestFileBuilder.Latin1("q q 0 0 1 1 re f")));
        var cache = new PdfInterpreterCache();
        var device = new StackMirroringDevice(document.Pages[0], cache);

        // Act: run the page; its page-level paint runs the page again with the shared cache
        new PdfContentInterpreter(device, null, cache).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the form's paint sees the page's save and its own two (3), the page's paint none, and the unwinding
        // of the form's two states leaves the mirror empty at the end
        Assert.Equal([3, 0], device.PaintDepths);
        Assert.Equal(0, device.Depth);

        // Assert: the nested run drew everything again and found the font the first run loaded
        Assert.Equal(2, device.Nested!.Paths.Count);
        Assert.Same(device.Glyphs[0].Font, device.Nested.Glyphs[0].Font);
        Assert.Empty(device.Nested.Issues);
    }

    /// <summary>
    ///     Proves that canceling a token from the device inside forms that draw forms ends the run within the polling
    ///     interval, ends every open content run before the exception leaves, and leaves the interpreter ready to run
    ///     the same page to the end.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_Cancellation_AcrossForms()
    {
        // Arrange: a page that draws form 1 ten times, each drawing form 2 ten times, whose content is a line (three
        // operations): 10 + 100 + 300 = 410 operations in all; a device that cancels after 50 of them
        const string Draw = "/Fm1 Do /Fm1 Do /Fm1 Do /Fm1 Do /Fm1 Do /Fm1 Do /Fm1 Do /Fm1 Do /Fm1 Do /Fm1 Do";
        var drawInner = Draw.Replace("Fm1", "Fm2", StringComparison.Ordinal);
        using var document = ExtractionTestFile.Open(
            Draw,
            "/XObject << /Fm1 5 0 R >>",
            objects: builder => builder
                .Stream(5, "/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Resources << /XObject << /Fm2 6 0 R >> >>", PdfTestFileBuilder.Latin1(drawInner))
                .Stream(6, "/Type /XObject /Subtype /Form /BBox [0 0 10 10]", PdfTestFileBuilder.Latin1("0 0 m 1 1 l S")));
        var page = document.Pages[0];
        using var source = new CancellationTokenSource();
        var device = new CancelAfterContentDevice(source, 50);
        var interpreter = new PdfContentInterpreter(device);

        // Act: run the page with the token
        Assert.Throws<OperationCanceledException>(() => interpreter.Run(page, PdfMatrix.Identity, source.Token));

        // Assert: the run ended soon after the cancellation, with the page and the forms that were open all ended
        Assert.InRange(device.OperationCount, 50, 50 + PdfContentInterpreter.CancellationCheckInterval);
        Assert.True(device.ContentBegun >= 3);
        Assert.Equal(device.ContentBegun, device.ContentEnded);

        // Act: run the page again without cancellation
        var before = device.OperationCount;
        interpreter.Run(page, PdfMatrix.Identity, CancellationToken.None);

        // Assert: the interpreter ran every one of the 410 operations
        Assert.Equal(410, device.OperationCount - before);
    }

    /// <summary>
    ///     Proves that the issues of a run carry their context for devices: the issue of a font with defects carries the
    ///     font and its resource name, and the issue that stops a run at a limit carries the limit's name and value.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_IssueContext_LimitAndFontReported()
    {
        // Arrange: a page showing three glyphs of a font whose /Widths holds names, and a glyph limit of 2
        using var document = ExtractionTestFile.Open(
            "BT /F1 10 Tf (abc) Tj ET",
            "/Font << /F1 5 0 R >>",
            objects: builder => builder.Object(
                5,
                "<< /Type /Font /Subtype /Type1 /BaseFont /Broken /Encoding /WinAnsiEncoding /FirstChar 0 /LastChar 1 /Widths [/a /b] >>"));
        var device = new RecordingContentDevice();

        // Act: interpret the page with the glyph limit
        new PdfContentInterpreter(device, new PdfInterpreterOptions { MaxGlyphs = 2 })
            .Run(document.Pages[0], PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: the font issue carries the font the glyphs are shown in and its resource name
        var fontIssue = Assert.Single(device.Issues, issue => issue.Font is not null);
        Assert.Same(device.Glyphs[0].Font, fontIssue.Font);
        Assert.Equal(new PdfName("F1"), fontIssue.FontResourceName);

        // Assert: the limit issue names the limit and its value
        var limitIssue = Assert.Single(device.Issues, issue => issue.Kind == PdfContentIssueKind.OperationLimitReached);
        Assert.Equal(("MaxGlyphs", 2L), (limitIssue.LimitName, limitIssue.LimitValue));
    }

    /// <summary>
    ///     Proves that text in a standard font is decoded and positioned with the font's AFM widths and metrics.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_StandardFontPage_GlyphsDecodedAndPositioned()
    {
        // Arrange: a saved page showing "Hi" in 12 point Helvetica at (72, 700)
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Hi").EndText()
            .Finish();
        using var document = SaveAndOpen(built);
        var page = document.Pages[0];

        // Act: interpret the page
        var device = Run(page);

        // Assert: the text, H's AFM width of 722, and a box from Helvetica's descender (-207) to ascender (718)
        Assert.Equal("Hi", device.Text);
        var first = device.Glyphs[0];
        Assert.Equal(PdfStandardFontName.Helvetica, first.Font.StandardFont);
        Assert.Equal(new PdfPoint(72.0, 700.0), first.Origin);
        Assert.Equal(72 + (0.722 * 12), device.Glyphs[1].Origin.X, Precision);
        Assert.Equal(700 - (0.207 * 12), first.Bounds.Bottom, Precision);
        Assert.Equal(700 + (0.718 * 12), first.Bounds.Top, Precision);

        // Assert: the location addresses the Tj of the page's operations
        Assert.Equal(PdfContentScopeKind.Page, first.Location.Scope.Kind);
        Assert.Equal("Tj", page.GetContentOperations()[first.Location.OperationIndex].Operator);
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that text in an embedded font decodes through its ToUnicode map with CIDs and glyph IDs, and that a
    ///     shaped glyph run's replacement text is reported as the marked content around its glyphs.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_EmbeddedFontPage_UnicodeGlyphIdsAndActualText()
    {
        // Arrange: a saved page with Open Sans text and a shaped glyph run whose glyphs do not map back to its text
        const string Shaped = "AVA\u0308\U0001F600";
        var openSans = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        var shapedFont = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        var run = new PdfGlyphRun(
            [SyntheticFontBuilder.ZGlyph, SyntheticFontBuilder.AGlyph, SyntheticFontBuilder.DieresisGlyph, SyntheticFontBuilder.SmileGlyph],
            Shaped,
            [0, 2, 2, 4],
            [550, 600, 0, 900],
            [default, default, new PdfPoint(-450, 80), default]);
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4).BeginContent()
            .BeginText().SetFont(openSans, 12).MoveText(72, 700).ShowText("Hi")
            .SetFont(shapedFont, 12).MoveText(0, -20).ShowGlyphs(run).EndText()
            .Finish();
        using var document = SaveAndOpen(built);

        // Act: interpret the page
        var device = Run(document.Pages[0]);

        // Assert: the embedded font's glyphs decode to text, with CIDs and glyph IDs
        Assert.Equal(["H", "i"], device.Glyphs.Take(2).Select(glyph => glyph.Unicode));
        Assert.All(device.Glyphs.Take(2), glyph => Assert.True(glyph.Cid is not null && glyph.GlyphId is > 0 && glyph.CodeLength == 2));

        // Assert: the glyphs of the run are inside marked content that carries the replacement text
        var spans = device.MarkedContentBegun.Where(begun => begun.Properties?.ContainsKey("ActualText") == true).ToList();
        Assert.NotEmpty(spans);
        Assert.Contains(device.Glyphs.Skip(2), glyph => glyph.MarkedContent?.Properties?.ContainsKey("ActualText") == true);
        Assert.Equal(device.MarkedContentBegun.Count, device.MarkedContentEnded.Count);
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves vertical writing end to end: a saved page whose Identity-V font shows two glyphs has them move down
    ///     with their boxes hanging from the vertical origin, while a horizontal font on the same page moves right.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_VerticalWritingPage_GlyphsMoveDownAndHorizontalMoveRight()
    {
        // Arrange: a file with an Identity-V Type 0 font (default widths of 1000) and an Identity-H one
        const string Cid = "/CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >>";
        using var document = PdfDocument.Open(new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /Font << /V 5 0 R /H 6 0 R >> >> >>")
            .Stream(4, string.Empty, "BT /V 10 Tf 100 200 Td <00010002> Tj /H 10 Tf 0 -50 Td <00010002> Tj ET"u8.ToArray())
            .Object(5, $"<< /Type /Font /Subtype /Type0 /BaseFont /Test /Encoding /Identity-V /DescendantFonts [<< /Type /Font /Subtype /CIDFontType2 /BaseFont /Test {Cid} >>] >>")
            .Object(6, $"<< /Type /Font /Subtype /Type0 /BaseFont /Test /Encoding /Identity-H /DescendantFonts [<< /Type /Font /Subtype /CIDFontType2 /BaseFont /Test /DW 1000 {Cid} >>] >>")
            .ClassicXref("/Root 1 0 R")
            .Build());

        // Act: interpret the page
        var device = Run(document.Pages[0]);

        // Assert: the vertical glyphs are 10 apart downwards from the origin, the horizontal ones 10 apart to the right
        Assert.Equal(4, device.Glyphs.Count);
        Assert.All(device.Glyphs.Take(2), glyph => Assert.True(glyph.IsVertical));
        Assert.Equal([(100.0, 200.0), (100.0, 190.0)], device.Glyphs.Take(2).Select(glyph => glyph.Origin));
        Assert.Equal(new PdfPoint(0.0, -10.0), device.Glyphs[0].Advance);
        Assert.Equal(189.2, device.Glyphs[0].Bounds.Bottom, Precision);
        Assert.All(device.Glyphs.Skip(2), glyph => Assert.False(glyph.IsVertical));
        Assert.Equal([(100.0, 150.0), (110.0, 150.0)], device.Glyphs.Skip(2).Select(glyph => glyph.Origin));
    }

    /// <summary>
    ///     Proves that forms, images, colors, transparency, and marked content of a built page are reported in page
    ///     space with the graphics state in effect.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_FormsImagesAndState_ReportedInPageSpace()
    {
        // Arrange: a page that fills a form twice in half-transparent red, draws an image, and marks a rectangle
        using var built = PdfDocument.Create();
        var form = built.CreateFormXObject(new PdfRectangle(0, 0, 10, 10));
        form.BeginContent().Rectangle(0, 0, 10, 10).Fill().Finish();
        var image = PdfImage.FromPixels([0, 85, 170, 255], 2, 2, PdfPixelFormat.Gray8);
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .SetGraphicsState(new PdfExtGState { FillAlpha = 0.5 })
            .SetFillColor(PdfColor.FromRgb(1, 0, 0))
            .DrawForm(form, 100, 100)
            .DrawForm(form, 200, 100)
            .DrawImage(image, 50, 50, 20, 10)
            .BeginMarkedContent(new PdfName("P"), 7).Rectangle(0, 0, 1, 1).Fill().EndMarkedContent()
            .Finish();
        using var document = SaveAndOpen(built);

        // Act: interpret the page
        var device = Run(document.Pages[0]);

        // Assert: the form ran twice, clipped and filled at each placement, with the page's color and alpha
        var forms = device.ContentBegun.Where(begun => begun.Scope.Kind == PdfContentScopeKind.Form).ToList();
        Assert.Equal(2, forms.Count);
        Assert.Equal([(100.0, 100.0), (200.0, 100.0)], forms.Select(begun => (begun.State.Transform.E, begun.State.Transform.F)));
        Assert.Equal(new PdfRectangle(100, 100, 110, 110), device.Paths[0].Path.GetBounds());
        Assert.Equal(new PdfRectangle(200, 100, 210, 110), device.Clips[1].Path.GetBounds());
        Assert.All(device.Paths, path => Assert.Equal(0.5, path.State.FillAlpha));
        Assert.Equal("/DeviceRGB 1 0 0", device.Paths[0].State.FillColor.ToString());

        // Assert: the image's outline and dictionary, and the marked rectangle's MCID
        var painted = Assert.Single(device.Images);
        Assert.Equal(new PdfRectangle(50, 50, 70, 60), painted.Quad.GetBounds());
        Assert.Equal(2, painted.Dictionary.Get<PdfInteger>("Width")?.Value);
        Assert.Equal(7, device.Paths[^1].MarkedContent?.Mcid);
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that hostile and damaged content is interpreted around its defects without throwing, with each defect
    ///     reported.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_HostileContent_ReportedNeverThrows()
    {
        // Arrange: a file whose content saves 1,000 states, draws a self-drawing form, uses a missing font, has a
        // short re, a stray bracket, an unknown operator, an EMC too many, and one Q too many
        var content = string.Concat(Enumerable.Repeat("q ", 1000)) +
                      "/Fm Do BT /F9 12 Tf (x) Tj ET 1 2 3 re ] xyz EMC " +
                      string.Concat(Enumerable.Repeat("Q ", 1001));
        using var document = PdfDocument.Open(new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /XObject << /Fm 5 0 R >> >> >>")
            .Stream(4, string.Empty, Encoding.Latin1.GetBytes(content))
            .Stream(5, "/Type /XObject /Subtype /Form /BBox [0 0 10 10]", "/Fm Do 0 0 m 5 5 l S"u8.ToArray())
            .ClassicXref("/Root 1 0 R")
            .Build());

        // Act: interpret the page
        var device = new RecordingContentDevice();
        var exception = Record.Exception(() => new PdfContentInterpreter(device).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken));

        // Assert: no exception; the unknown operator was passed through; the form ran once; the text used the
        // fallback font; every defect reported
        Assert.Null(exception);
        Assert.Contains(device.Operations, operation => operation.Operation.Operator == "xyz" && !operation.IsKnown);
        Assert.Single(device.Paths);
        Assert.Equal("x", device.Text);
        Assert.Equal(
            [
                PdfContentIssueKind.UnexpectedToken,
                PdfContentIssueKind.StateDepthExceeded,
                PdfContentIssueKind.RecursiveForm,
                PdfContentIssueKind.MissingResource,
                PdfContentIssueKind.OperandMismatch,
                PdfContentIssueKind.UnknownOperator,
                PdfContentIssueKind.UnbalancedMarkedContent,
                PdfContentIssueKind.UnbalancedRestore,
            ],
            device.IssueKinds);
    }

    /// <summary>
    ///     Proves that the default glyph limit stops a fan-out of forms that multiplies one long string into more
    ///     glyphs than the limit, from only a few thousand operations, reporting the limit once.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_GlyphFanOut_DefaultLimitStopsRun()
    {
        // Arrange: a page drawing form A ten times, A drawing B ten times, B drawing the leaf ten times, and the leaf
        // showing 3,000 glyphs: 3,000,000 glyphs from about 5,000 operations
        var drawTen = (string name) => Encoding.Latin1.GetBytes(string.Concat(Enumerable.Repeat($"/{name} Do ", 10)));
        const string Form = "/Type /XObject /Subtype /Form /BBox [0 0 10 10]";
        using var document = PdfDocument.Open(new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /XObject << /A 5 0 R /B 6 0 R /L 7 0 R >> " +
                       "/Font << /F 8 0 R >> >> >>")
            .Stream(4, string.Empty, drawTen("A"))
            .Stream(5, Form, drawTen("B"))
            .Stream(6, Form, drawTen("L"))
            .Stream(7, Form, Encoding.Latin1.GetBytes($"BT /F 1 Tf ({new string('A', 3000)}) Tj ET"))
            .Object(8, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>")
            .ClassicXref("/Root 1 0 R")
            .Build());
        var device = new CountingDevice();

        // Act: interpret the page with the default options
        var exception = Record.Exception(() => new PdfContentInterpreter(device).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken));

        // Assert: no exception; exactly the default number of glyphs shown; the limit reported once
        Assert.Null(exception);
        Assert.Equal(PdfInterpreterOptions.Default.MaxGlyphs, device.GlyphCount);
        Assert.Equal([PdfContentIssueKind.OperationLimitReached], device.IssueKinds);
        Assert.True(device.OperationCount < 5_000);
    }

    /// <summary>
    ///     Proves that the default image, shading, and issue limits stop or bound fan-outs of forms that paint an image,
    ///     paint a shading, or hold defects in a leaf drawn 1,000 times, each from a file of a few kilobytes, and that
    ///     the parser's issues in the leaf are reported once.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_PaintAndIssueFanOut_DefaultLimitsBound()
    {
        // Arrange: three pages whose forms draw a leaf 1,000 times; the leaves paint an image 101 times, paint a
        // shading 101 times, and hold a stray parenthesis and 11 unknown operators
        using var images = OpenFanOut(string.Concat(Enumerable.Repeat("/Im Do ", 101)));
        using var shadings = OpenFanOut(string.Concat(Enumerable.Repeat("/Sh sh ", 101)));
        using var issues = OpenFanOut(") " + string.Concat(Enumerable.Repeat("foo ", 11)));
        var (imageDevice, shadingDevice, issueDevice) = (new CountingDevice(), new CountingDevice(), new CountingDevice());

        // Act: interpret each page with the default options
        new PdfContentInterpreter(imageDevice).Run(images.Pages[0], cancellationToken: TestContext.Current.CancellationToken);
        new PdfContentInterpreter(shadingDevice).Run(shadings.Pages[0], cancellationToken: TestContext.Current.CancellationToken);
        new PdfContentInterpreter(issueDevice).Run(issues.Pages[0], cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the image and shading fan-outs stopped at their default limits, each reported once
        Assert.Equal(PdfInterpreterOptions.Default.MaxImages, imageDevice.ImageCount);
        Assert.Equal([PdfContentIssueKind.OperationLimitReached], imageDevice.IssueKinds);
        Assert.Equal(PdfInterpreterOptions.Default.MaxShadings, shadingDevice.ShadingCount);
        Assert.Equal([PdfContentIssueKind.OperationLimitReached], shadingDevice.IssueKinds);

        // Assert: of 11,001 defects, the parser's once and then unknown operators up to the default issue limit, then
        // the limit once; the run went on to the end
        Assert.Equal(PdfInterpreterOptions.Default.MaxIssues + 1, issueDevice.IssueKinds.Count);
        Assert.Equal(1, issueDevice.IssueKinds.Count(kind => kind == PdfContentIssueKind.SyntaxError));
        Assert.Equal(PdfContentIssueKind.IssueLimitReached, issueDevice.IssueKinds[^1]);
        Assert.Equal(1_000 + 110 + 11_000, issueDevice.OperationCount);
    }

    /// <summary>
    ///     Proves that work proportional to an operand — the parameters of an inline image and a dash array — is done
    ///     once per operation in a run however often a fan-out of forms executes it, and that a dash array beyond its
    ///     limit is skipped, so a leaf drawn 1,000 times runs within the default limits.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_OperandFanOut_ReadOnceDefaultLimitsBound()
    {
        // Arrange: a leaf, drawn 1,000 times, that paints an inline image of 1,003 parameters, sets a dash array of
        // 1,024 elements, and sets one of 2,000 elements
        var entries = string.Concat(Enumerable.Range(0, 1000).Select(index => $"/K{index} {index} "));
        using var document = OpenFanOut(
            $"BI /W 1 /H 1 /IM true {entries}ID \u0080 EI [{string.Concat(Enumerable.Repeat("1 ", 1024))}] 0 d " +
            $"[{string.Concat(Enumerable.Repeat("1 ", 2000))}] 0 d");
        var device = new CountingDevice();
        var limited = new CountingDevice();

        // Act: interpret with the default options, and with an operation limit just below the work
        new PdfContentInterpreter(device).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);
        new PdfContentInterpreter(limited, new PdfInterpreterOptions { MaxOperations = 4110 + 1003 + 1024 - 1 }).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);

        // Assert: every inline image painted, the long dash array skipped on each of the 1,000 runs, and no limit
        // reached: the 4,110 operations plus the parameters and dash elements, each read once
        Assert.Equal(1000, device.ImageCount);
        Assert.Equal(4110, device.OperationCount);
        Assert.Equal(1000, device.IssueKinds.Count);
        Assert.All(device.IssueKinds, kind => Assert.Equal(PdfContentIssueKind.OperandMismatch, kind));
        Assert.Equal(PdfContentIssueKind.OperationLimitReached, limited.IssueKinds[^1]);
    }

    /// <summary>
    ///     Proves that the content of every stream a run decodes — the page's and every form's — is charged to the run's
    ///     decoded and parsed content limits, so nested compressed forms beyond them and a page content bomb are skipped
    ///     as unreadable while the content within them runs.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_CompressedContent_ContentLimitsBound()
    {
        // Arrange: a page drawing Flate form F1, which draws F2, which draws F3, each holding 1,000 moves (about 4,000
        // value units each); and a page whose Flate content decodes to 100,000 spaces
        var moves = string.Concat(Enumerable.Repeat("0 0 m ", 1000));
        const string Form = "/Type /XObject /Subtype /Form /Filter /FlateDecode /Resources 9 0 R";
        using var document = PdfDocument.Open(new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 10 0 R] /Count 2 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources 9 0 R >>")
            .Stream(4, string.Empty, "/F1 Do"u8.ToArray())
            .Stream(5, Form, TestEncoders.ZlibCompress(Encoding.Latin1.GetBytes("/F2 Do " + moves)))
            .Stream(6, Form, TestEncoders.ZlibCompress(Encoding.Latin1.GetBytes("/F3 Do " + moves)))
            .Stream(7, Form, TestEncoders.ZlibCompress(Encoding.Latin1.GetBytes(moves)))
            .Object(9, "<< /XObject << /F1 5 0 R /F2 6 0 R /F3 7 0 R >> >>")
            .Object(10, "<< /Type /Page /Parent 2 0 R /Contents 11 0 R >>")
            .Stream(11, "/Filter /FlateDecode", TestEncoders.ZlibCompress(new byte[100_000].Select(_ => (byte)' ').ToArray()))
            .ClassicXref("/Root 1 0 R")
            .Build());
        var nested = new CountingDevice();
        var bomb = new CountingDevice();
        var defaults = new CountingDevice();

        // Act: interpret the first page with a parsed content limit of 10,000 units, the second with a decoded content
        // limit of 50,000 bytes, and the first with the defaults
        new PdfContentInterpreter(nested, new PdfInterpreterOptions { MaxContentValues = 10_000 }).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);
        new PdfContentInterpreter(bomb, new PdfInterpreterOptions { MaxContentBytes = 50_000 }).Run(document.Pages[1], cancellationToken: TestContext.Current.CancellationToken);
        new PdfContentInterpreter(defaults).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);

        // Assert: F1 and F2 ran, F3 did not fit and was skipped; the page content bomb was skipped; by default all ran
        Assert.Equal(1 + 1001 + 1001, nested.OperationCount);
        Assert.Equal([PdfContentIssueKind.UnreadableContent], nested.IssueKinds);
        Assert.Equal(0, bomb.OperationCount);
        Assert.Equal([PdfContentIssueKind.UnreadableContent], bomb.IssueKinds);
        Assert.Equal(1 + 1001 + 1001 + 1000, defaults.OperationCount);
        Assert.Empty(defaults.IssueKinds);
    }

    /// <summary>
    ///     Proves that the font streams of a page's fonts are charged to the run's font limit: 50 fonts sharing one
    ///     compressed ToUnicode CMap decode it once, while fonts with copies of their own beyond the limit are reported
    ///     naming it and show their text through their encoding.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_SharedFontStreams_FontLimitBound()
    {
        // Arrange: fonts S0 to S49 sharing a Flate ToUnicode CMap that maps A to X and decodes to 1,000,000 bytes,
        // and fonts C0 to C2 each with a copy of its own
        var cmap = Encoding.Latin1.GetBytes(
            "/CIDInit /ProcSet findresource begin 12 dict begin begincmap 1 begincodespacerange <00> <FF> " +
            "endcodespacerange 1 beginbfchar <41> <0058> endbfchar endcmap end end".PadRight(1_000_000));
        var compressed = TestEncoders.ZlibCompress(cmap);
        var fonts = string.Concat(Enumerable.Range(0, 50).Select(index => $"/S{index} {100 + index} 0 R ")) +
                    string.Concat(Enumerable.Range(0, 3).Select(index => $"/C{index} {20 + index} 0 R "));
        var content = string.Concat(Enumerable.Range(0, 50).Select(index => $"/S{index} 1 Tf (A) Tj ")) +
                      string.Concat(Enumerable.Range(0, 3).Select(index => $"/C{index} 1 Tf (A) Tj "));
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 200] >>")
            .Object(3, $"<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /Font << {fonts}>> >> >>")
            .Stream(4, string.Empty, Encoding.Latin1.GetBytes($"BT {content}ET"))
            .Stream(11, "/Filter /FlateDecode", compressed);
        for (var index = 0; index < 3; index++)
        {
            builder.Object(20 + index, $"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /ToUnicode {30 + index} 0 R >>")
                .Stream(30 + index, "/Filter /FlateDecode", compressed);
        }

        for (var index = 0; index < 50; index++)
        {
            builder.Object(100 + index, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /ToUnicode 11 0 R >>");
        }

        using var document = PdfDocument.Open(builder.ClassicXref("/Root 1 0 R").Build());
        var limited = new RecordingContentDevice();
        var defaults = new RecordingContentDevice();

        // Act: interpret the page with a font limit of 2,500,000 bytes, and with the defaults
        new PdfContentInterpreter(limited, new PdfInterpreterOptions { MaxFontBytes = 2_500_000 }).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);
        new PdfContentInterpreter(defaults).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the 50 sharing fonts and the first copy fit the limit; the other two copies are reported, naming the
        // limit, and show A through their encoding; by default everything fits
        Assert.Equal(new string('X', 51) + "AA", limited.Text);
        Assert.Equal(2, limited.Issues.Count(issue => issue.Message.Contains("MaxFontBytes", StringComparison.Ordinal)));
        Assert.Equal(new string('X', 53), defaults.Text);
        Assert.Empty(defaults.Issues);
    }

    /// <summary>
    ///     Proves that the location of a reported glyph addresses the operation that showed it, so the operation can be
    ///     removed from the page's operations and the edited page interpreted again.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_Location_AddressesEditableOperation()
    {
        // Arrange: a page that shows "A" and "B" with two operations
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("A").ShowText("B").EndText()
            .Finish();
        using var document = SaveAndOpen(built);
        var page = document.Pages[0];
        var before = Run(page);

        // Act: remove the operation that showed B, store the edited operations, and interpret again
        var operations = page.GetContentOperations().ToList();
        operations.RemoveAt(before.Glyphs.Single(glyph => glyph.Unicode == "B").Location.OperationIndex);
        page.SetContent(operations);
        var after = Run(page);

        // Assert: only A remains, at the same position
        Assert.Equal("AB", before.Text);
        Assert.Equal("A", after.Text);
        Assert.Equal(before.Glyphs[0].Origin, after.Glyphs[0].Origin);
    }

    /// <summary>
    ///     Proves that content from another producer with a shading, an inline image, and a Type 3 glyph is reported:
    ///     the shading as defined, the image with expanded parameters, and the glyph's procedure in page space.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_ForeignContent_ShadingInlineImageAndType3()
    {
        // Arrange: a file whose page paints a shading, an inline image, and a Type 3 glyph whose procedure fills a square
        const string Content = "/Sh1 sh 10 0 0 10 50 50 cm BI /W 1 /H 1 /CS /G /BPC 8 ID \u0080\nEI BT /T3 5 Tf (a) Tj ET";
        using var document = PdfDocument.Open(new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /Font << /T3 5 0 R >> " +
                       "/Shading << /Sh1 << /ShadingType 2 /ColorSpace /DeviceRGB /Coords [0 0 1 0] >> >> >> >>")
            .Stream(4, string.Empty, Encoding.Latin1.GetBytes(Content))
            .Object(5, "<< /Type /Font /Subtype /Type3 /FontBBox [0 0 1 1] /FontMatrix [1 0 0 1 0 0] /CharProcs << /a 6 0 R >> " +
                       "/Encoding << /Type /Encoding /Differences [97 /a] >> /FirstChar 97 /LastChar 97 /Widths [1] >>")
            .Stream(6, string.Empty, "1 0 d0 0 0 1 1 re f"u8.ToArray())
            .ClassicXref("/Root 1 0 R")
            .Build());

        // Act: interpret the page
        var device = Run(document.Pages[0]);

        // Assert: the shading, the image in its 10 by 10 box, and the glyph's square scaled by the CTM and font size
        Assert.Equal("Sh1", Assert.Single(device.Shadings).ResourceName.Value);
        var image = Assert.Single(device.Images);
        Assert.Equal(new PdfName("DeviceGray"), image.Dictionary["ColorSpace"]);
        Assert.Equal(new PdfRectangle(50, 50, 60, 60), image.Quad.GetBounds());
        Assert.True(device.Glyphs[0].IsType3);
        Assert.Equal(new PdfRectangle(50, 50, 100, 100), device.Paths[0].Path.GetBounds());
        Assert.Equal(["begin Page", "shading Sh1", "image inline", "glyph 97", "begin Type3Glyph", "path f", "end Type3Glyph", "end Page"], device.Log);
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that the invisible text layer of a page (rendering mode 3) is reported flagged, or skipped when the
    ///     options ask for it.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_InvisibleTextLayer_FlaggedOrSkipped()
    {
        // Arrange: a saved page with visible text and an invisible text layer
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Seen")
            .SetTextRenderingMode(PdfTextRenderingMode.Invisible).ShowText("Hidden").EndText()
            .Finish();
        using var document = SaveAndOpen(built);
        var flagged = new RecordingContentDevice();
        var skipped = new RecordingContentDevice();

        // Act: interpret with the default options and with invisible text skipped
        new PdfContentInterpreter(flagged).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);
        new PdfContentInterpreter(skipped, new PdfInterpreterOptions { SkipInvisibleText = true }).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);

        // Assert: all text with the invisible glyphs flagged, or only the visible text
        Assert.Equal("SeenHidden", flagged.Text);
        Assert.Equal(6, flagged.Glyphs.Count(glyph => glyph.IsInvisible));
        Assert.Equal("Seen", skipped.Text);
    }

    /// <summary>
    ///     A device that overrides only the glyph event.
    /// </summary>
    private sealed class GlyphCountingDevice : PdfContentDevice
    {
        /// <summary>
        ///     Gets the number of glyphs received.
        /// </summary>
        public int Glyphs { get; private set; }

        /// <inheritdoc />
        public override void ShowGlyph(in PdfGlyphEvent e) => Glyphs++;
    }

    /// <summary>
    ///     Proves that a device overriding only the events it needs receives them, while every other event is ignored
    ///     by the base class.
    /// </summary>
    [Fact]
    public void InterpretationSubsystem_CustomDevice_OnlyOverriddenEventsReceived()
    {
        // Arrange: a saved page with text, paths, an image, and marked content
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .BeginMarkedContent(new PdfName("P"), 0)
            .BeginText().SetFont(PdfStandardFont.Courier, 10).MoveText(10, 10).ShowText("abc").EndText()
            .EndMarkedContent()
            .Rectangle(0, 0, 5, 5).Clip().EndPath()
            .DrawImage(PdfImage.FromPixels([0], 1, 1, PdfPixelFormat.Gray8), 0, 0, 1, 1)
            .Finish();
        using var document = SaveAndOpen(built);
        var device = new GlyphCountingDevice();

        // Act: interpret the page
        var exception = Record.Exception(() => new PdfContentInterpreter(device).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken));

        // Assert: the three glyphs arrived; the other events were ignored without error
        Assert.Null(exception);
        Assert.Equal(3, device.Glyphs);
    }

    /// <summary>
    ///     Opens a one-page document whose page draws form A ten times, A draws B ten times, and B draws the leaf ten
    ///     times, with an image XObject <c>/Im</c> and a shading <c>/Sh</c> in the resources of all of them.
    /// </summary>
    /// <param name="leaf">The leaf form's content.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    private static PdfDocument OpenFanOut(string leaf)
    {
        var drawTen = (string name) => Encoding.Latin1.GetBytes(string.Concat(Enumerable.Repeat($"/{name} Do ", 10)));
        const string Form = "/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Resources 9 0 R";
        return PdfDocument.Open(new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources 9 0 R >>")
            .Stream(4, string.Empty, drawTen("A"))
            .Stream(5, Form, drawTen("B"))
            .Stream(6, Form, drawTen("L"))
            .Stream(7, Form, Encoding.Latin1.GetBytes(leaf))
            .Stream(8, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ImageMask true", [0x80])
            .Object(9, "<< /XObject << /A 5 0 R /B 6 0 R /L 7 0 R /Im 8 0 R >> " +
                       "/Shading << /Sh << /ShadingType 2 /ColorSpace /DeviceGray /Coords [0 0 1 0] >> >> >>")
            .ClassicXref("/Root 1 0 R")
            .Build());
    }

    /// <summary>
    ///     A device that counts glyphs, images, shadings, and operations and keeps only the issues, so that millions of
    ///     events cost no memory.
    /// </summary>
    private sealed class CountingDevice : PdfContentDevice
    {
        /// <summary>
        ///     Gets the number of glyphs received.
        /// </summary>
        public long GlyphCount { get; private set; }

        /// <summary>
        ///     Gets the number of images received.
        /// </summary>
        public long ImageCount { get; private set; }

        /// <summary>
        ///     Gets the number of shadings received.
        /// </summary>
        public long ShadingCount { get; private set; }

        /// <summary>
        ///     Gets the number of operations received.
        /// </summary>
        public long OperationCount { get; private set; }

        /// <summary>
        ///     Gets the kinds of the issues received, in order.
        /// </summary>
        public List<PdfContentIssueKind> IssueKinds { get; } = [];

        /// <inheritdoc/>
        public override void ShowGlyph(in PdfGlyphEvent e) => GlyphCount++;

        /// <inheritdoc/>
        public override void PaintImage(in PdfImageEvent e) => ImageCount++;

        /// <inheritdoc/>
        public override void PaintShading(in PdfShadingEvent e) => ShadingCount++;

        /// <inheritdoc/>
        public override void BeforeOperation(in PdfOperationEvent e) => OperationCount++;

        /// <inheritdoc/>
        public override void ReportIssue(PdfContentIssue issue) => IssueKinds.Add(issue.Kind);
    }
}
