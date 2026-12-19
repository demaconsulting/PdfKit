using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of painting with soft masks, shadings, and tiling patterns through
///     <see cref="PdfContentBuilder"/>: the documents are created, saved, reopened, and read back with
///     <see cref="PdfContentInterpreter"/> and <see cref="PdfAChecker"/>, using only the public API.
/// </summary>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves that an alpha mask, a luminosity mask with a backdrop, the clearing mask, and the end of a mask by
    ///     <c>Q</c> are what the interpreter reports for a saved and reopened document: the subtype, the group form
    ///     (which the interpreter can run and which holds the content the callback drew), the backdrop, the
    ///     coordinate system of the mask, and null where no mask is in effect.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawSoftMasks_AlphaLuminosityAndNone_RoundTripReportsSoftMasks()
    {
        // Arrange: an alpha mask that paints a circle and a luminosity mask in DeviceRGB over a white backdrop
        using var document = PdfDocument.Create();
        var box = PdfRectangle.FromSize(0, 0, 100, 100);
        var alpha = PdfSoftMaskDefinition.Alpha(box, group => group.Circle(50, 50, 40).Fill());
        var luminosity = PdfSoftMaskDefinition.Luminosity(
            box,
            group => group.SetFillColor(PdfColor.FromRgb(0.2, 0.4, 0.6)).Rectangle(10, 10, 80, 80).Fill(),
            new PdfSoftMaskOptions { ColorSpace = PdfDeviceColorSpace.DeviceRgb, Backdrop = PdfColor.FromRgb(1, 1, 1) });
        var red = PdfColor.FromRgb(1, 0, 0);

        // Act: fill under the alpha mask, under the luminosity mask moved by a transformation, after clearing it, and
        // after the end of the state that set it
        document.AddPage(PdfPageSize.Letter).BeginContent()
            .SaveState()
            .SetGraphicsState(new PdfExtGState { SoftMask = alpha })
            .SetFillColor(red).Rectangle(0, 0, 100, 100).Fill()
            .RestoreState()
            .SaveState()
            .Transform(PdfMatrix.Translation(200, 300))
            .SetGraphicsState(new PdfExtGState { SoftMask = luminosity })
            .Rectangle(0, 0, 100, 100).Fill()
            .SetGraphicsState(new PdfExtGState { SoftMask = PdfSoftMaskDefinition.None })
            .Rectangle(0, 0, 10, 10).Fill()
            .RestoreState()
            .Rectangle(0, 0, 5, 5).Fill()
            .Finish();
        using var reopened = PdfDocument.Open(document.ToArray());
        var page = RunPage(reopened, 0);

        // Assert: four fills, the masks of the first two, none for the others
        Assert.Equal(4, page.Paths.Count);
        var alphaMask = Assert.IsType<PdfSoftMask>(page.Paths[0].State.SoftMask);
        Assert.Equal(PdfSoftMaskSubtype.Alpha, alphaMask.Subtype);
        Assert.Equal(PdfMatrix.Identity, alphaMask.Transform);
        Assert.Null(alphaMask.Backdrop);
        var lumMask = Assert.IsType<PdfSoftMask>(page.Paths[1].State.SoftMask);
        Assert.Equal(PdfSoftMaskSubtype.Luminosity, lumMask.Subtype);
        Assert.Equal(PdfMatrix.Translation(200, 300), lumMask.Transform);
        Assert.Equal([1.0, 1.0, 1.0], lumMask.Backdrop);
        Assert.Null(page.Paths[2].State.SoftMask);
        Assert.Null(page.Paths[3].State.SoftMask);
        Assert.Empty(page.Issues);

        // Assert: the groups are transparency groups, isolated, with the color space of a luminosity mask only
        var alphaGroup = Assert.IsType<PdfStream>(alphaMask.Group);
        var alphaAttributes = Assert.IsType<PdfDictionary>(alphaGroup.Dictionary["Group"]);
        Assert.Equal(new PdfName("Transparency"), alphaAttributes["S"]);
        Assert.Equal(PdfBoolean.True, alphaAttributes["I"]);
        Assert.False(alphaAttributes.ContainsKey("CS"));
        var lumGroup = Assert.IsType<PdfStream>(lumMask.Group);
        Assert.Equal(new PdfName("DeviceRGB"), Assert.IsType<PdfDictionary>(lumGroup.Dictionary["Group"])["CS"]);

        // Assert: running the groups reports the content the callbacks drew
        var alphaRun = RunForm(reopened, alphaGroup);
        var circle = Assert.Single(alphaRun.Paths).Path.GetBounds()!.Value;
        Assert.Equal(10, circle.Left, 3);
        Assert.Equal(90, circle.Top, 3);
        var lumRun = RunForm(reopened, lumGroup);
        var square = Assert.Single(lumRun.Paths);
        Assert.Equal(new PdfRectangle(10, 10, 90, 90), square.Path.GetBounds());
        Assert.Equal("/DeviceRGB 0.2 0.4 0.6", square.State.FillColor.ToString());
    }

    /// <summary>
    ///     Proves that a mask used on two pages of one document is written once: both pages refer to the same group form,
    ///     and a document that is saved again keeps it.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawSoftMasks_MaskOnTwoPages_OneGroupFormPerDocument()
    {
        // Arrange: one mask and two pages that apply it
        using var document = PdfDocument.Create();
        var calls = 0;
        var mask = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 100, 100), group =>
        {
            calls++;
            group.Rectangle(0, 0, 50, 50).Fill();
        });
        for (var index = 0; index < 2; index++)
        {
            document.AddPage(PdfPageSize.Letter).BeginContent()
                .SetGraphicsState(new PdfExtGState { SoftMask = mask })
                .Rectangle(0, 0, 100, 100).Fill()
                .Finish();
        }

        // Act: save, reopen, and read the mask of each page
        using var reopened = PdfDocument.Open(document.ToArray());
        var first = Assert.IsType<PdfSoftMask>(RunPage(reopened, 0).Paths[0].State.SoftMask);
        var second = Assert.IsType<PdfSoftMask>(RunPage(reopened, 1).Paths[0].State.SoftMask);

        // Assert: the callback ran once and both pages' masks refer to the same group form object
        Assert.Equal(1, calls);
        Assert.IsType<PdfReference>(first.Dictionary.Get("G"));
        Assert.Equal(first.Dictionary.Get("G"), second.Dictionary.Get("G"));
    }

    /// <summary>
    ///     Proves that builder-written soft masks take part in the PDF/A check: they are allowed in PDF/A-2 and PDF/A-3,
    ///     PDF/A-1 reports the graphics state soft mask and the transparency group of the mask, and the clearing mask
    ///     (<c>/SMask /None</c>) passes PDF/A-1.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawSoftMasks_PdfA_SoftMaskAllowedInPart2And3AndFlaggedInPart1()
    {
        // Arrange: documents of each part with soft masks, and a PDF/A-1 document that only clears the mask
        using var part1 = PdfATestDocuments.Claiming(1, "B", configure: built => DrawSoftMaskPaint(built, true));
        using var part2 = PdfATestDocuments.Claiming(2, "B", configure: built => DrawSoftMaskPaint(built, true));
        using var part3 = PdfATestDocuments.Claiming(3, "B", configure: built => DrawSoftMaskPaint(built, true));
        using var cleared = PdfATestDocuments.Claiming(1, "B", configure: built => DrawSoftMaskPaint(built, false));

        // Act
        var issues1 = PdfAChecker.Check(part1);

        // Assert: PDF/A-2 and PDF/A-3 allow the masks; PDF/A-1 reports each kind once; /None passes
        Assert.Empty(PdfAChecker.Check(part2));
        Assert.Empty(PdfAChecker.Check(part3));
        Assert.Empty(PdfAChecker.Check(cleared));
        Assert.Equal([PdfAIssueKind.ForbiddenFeature, PdfAIssueKind.ForbiddenFeature], issues1.Select(issue => issue.Kind));
        Assert.Contains(issues1, issue => issue.Message.Contains("graphics state soft mask", StringComparison.Ordinal));
        Assert.Contains(issues1, issue => issue.Message.Contains("transparency group", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the content of a mask group is not content of the page for the untagged guard of a PDF/UA
    ///     document: with untagged drawing refused, the callback can fill shapes, the page still refuses to fill a shape
    ///     outside an artifact, and applying the mask inside an artifact works.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawSoftMasks_UntaggedDrawingRefused_MaskGroupNotGuarded()
    {
        // Arrange: a document that refuses untagged drawing, and a mask that fills a shape in its group
        using var document = PdfDocument.Create();
        document.StructureBuilder.UntaggedContent = PdfUntaggedContentHandling.Throw;
        var mask = PdfSoftMaskDefinition.Luminosity(PdfRectangle.FromSize(0, 0, 100, 100), group => group.Rectangle(0, 0, 50, 50).Fill());
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();

        // Act and assert: the page's own untagged fill is refused, also under a mask
        content.SetGraphicsState(new PdfExtGState { SoftMask = mask });
        Assert.Throws<InvalidOperationException>(() => content.Rectangle(0, 0, 10, 10).Fill());
        content.EndPath();
        using (content.Artifact())
        {
            content.Rectangle(0, 0, 10, 10).Fill();
        }

        content.Finish();
        Assert.DoesNotContain(PdfUaChecker.Check(document), issue => issue.Kind == PdfUaIssueKind.UntaggedContent);
    }

    /// <summary>
    ///     Proves that misuse of a soft mask is refused and leaves the page unchanged: a null state, a state in a path, and
    ///     a callback that fails each throw, and the content written afterwards is the content of the calls that worked.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawSoftMasks_MisuseRefused_PageUnchanged()
    {
        // Arrange: a builder on a page and a mask whose callback fails
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.Letter);
        var content = page.BeginContent();
        var failing = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 10, 10), _ => throw new FormatException("callback"));

        // Act and assert: each refused call writes nothing
        Assert.Throws<ArgumentNullException>(() => content.SetGraphicsState(null!));
        Assert.Throws<FormatException>(() => content.SetGraphicsState(new PdfExtGState { SoftMask = failing }));
        Assert.Throws<InvalidOperationException>(() => content.MoveTo(0, 0).SetGraphicsState(new PdfExtGState { SoftMask = PdfSoftMaskDefinition.None }));
        content.LineTo(5, 5).Stroke().Finish();
        using var reopened = PdfDocument.Open(document.ToArray());
        var run = RunPage(reopened, 0);

        // Assert: one stroked line, no soft mask, and no group form in the document's page resources
        Assert.Single(run.Paths);
        Assert.Null(run.Paths[0].State.SoftMask);
        var states = reopened.Pages[0].Resources.Get("ExtGState");
        Assert.Null(states);
    }

    /// <summary>
    ///     Proves that axial and radial shadings written by the builder are what the interpreter reports for a saved
    ///     and reopened document: one shading event per sh operator with the shading type, the coordinates, the extension,
    ///     and a color function that computes the stop colors, and that the clip decides where it paints.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawGradients_AxialAndRadial_RoundTripReportsShadingEvents()
    {
        // Arrange: a three-stop axial gradient that does not extend at the start, and a gray radial gradient
        using var document = PdfDocument.Create();
        var axial = PdfShading.Axial(
            (72, 0),
            (272, 0),
            [
                new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)),
                new PdfGradientStop(0.5, PdfColor.FromRgb(0, 1, 0)),
                new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 1)),
            ],
            new PdfShadingOptions { ExtendStart = false });
        var radial = PdfShading.Radial(
            (150, 500),
            0,
            (160, 500),
            40,
            [new PdfGradientStop(0, PdfColor.White), new PdfGradientStop(1, PdfColor.Black)]);

        // Act: paint each clipped to a rectangle
        document.AddPage(PdfPageSize.Letter).BeginContent()
            .SaveState().Rectangle(72, 600, 200, 100).Clip().EndPath().PaintShading(axial).RestoreState()
            .SaveState().Rectangle(110, 460, 80, 80).Clip().EndPath().PaintShading(radial).RestoreState()
            .Finish();
        using var reopened = PdfDocument.Open(document.ToArray());
        var page = RunPage(reopened, 0);

        // Assert: two shading events, no issues, and the first clip is the rectangle of the first shading
        Assert.Equal(2, page.Shadings.Count);
        Assert.Empty(page.Issues);
        Assert.Equal(new[] { "Sh1", "Sh2" }, page.Shadings.Select(shading => shading.ResourceName.Value));
        var first = Assert.IsType<PdfDictionary>(page.Shadings[0].Shading);
        Assert.Equal(2, ((PdfInteger)first["ShadingType"]).Value);
        Assert.Equal(new PdfName("DeviceRGB"), first["ColorSpace"]);
        Assert.Equal([72.0, 0, 272, 0], ((PdfArray)first["Coords"]).Select(item => ((PdfNumber)item).ToDouble()));
        Assert.Equal([false, true], ((PdfArray)first["Extend"]).Select(item => ((PdfBoolean)item).Value));
        var second = Assert.IsType<PdfDictionary>(page.Shadings[1].Shading);
        Assert.Equal(3, ((PdfInteger)second["ShadingType"]).Value);
        Assert.Equal([150.0, 500, 0, 160, 500, 40], ((PdfArray)second["Coords"]).Select(item => ((PdfNumber)item).ToDouble()));
        Assert.Equal(new PdfName("DeviceGray"), second["ColorSpace"]);

        // Assert: the written functions compute the stop colors
        var function = PdfFunction.Load(reopened, first["Function"]);
        Assert.Equal([1.0, 0, 0], Evaluate(function, 0));
        Assert.Equal([0.0, 1, 0], Evaluate(function, 0.5));
        Assert.Equal([0.5, 0.5, 0], Evaluate(function, 0.25));
        Assert.Equal([0.0, 0, 1], Evaluate(function, 1));
        var gray = PdfFunction.Load(reopened, second["Function"]);
        Assert.Equal([0.5], Evaluate(gray, 0.5));
    }

    /// <summary>
    ///     Proves that a shading used as a fill and a stroke color is what the interpreter reports for a saved and
    ///     reopened document: the pattern color space, the pattern dictionary of type 2 with the shading and the matrix,
    ///     and the same pattern for equal use.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawGradients_FillAndStrokeShading_RoundTripReportsPatternColorSpaceAndShadingPattern()
    {
        // Arrange
        using var document = PdfDocument.Create();
        var shading = PdfShading.Axial((0, 0), (1, 0), [new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)), new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 1))]);
        var matrix = new PdfMatrix(200, 0, 0, 100, 72, 600);

        // Act: fill and stroke a rectangle with the gradient placed over it, then fill another with the plain color
        document.AddPage(PdfPageSize.Letter).BeginContent()
            .SetFillShading(shading, matrix)
            .SetStrokeShading(shading, matrix)
            .SetLineWidth(4)
            .Rectangle(72, 600, 200, 100).FillAndStroke()
            .SetFillColor(PdfColor.FromRgb(0, 0, 0))
            .Rectangle(0, 0, 10, 10).Fill()
            .Finish();
        using var reopened = PdfDocument.Open(document.ToArray());
        var page = RunPage(reopened, 0);

        // Assert: the pattern color space and the pattern of both colors
        Assert.Equal(2, page.Paths.Count);
        var state = page.Paths[0].State;
        Assert.Equal(new PdfName("Pattern"), state.FillColor.ColorSpaceName);
        Assert.Equal(new PdfName("Pattern"), state.StrokeColor.ColorSpaceName);
        Assert.Equal("P1", state.FillColor.PatternName!.Value);
        Assert.Equal(state.FillColor.Pattern, state.StrokeColor.Pattern);
        var pattern = Assert.IsType<PdfDictionary>(state.FillColor.Pattern);
        Assert.Equal(2, ((PdfInteger)pattern["PatternType"]).Value);
        Assert.Equal([200.0, 0, 0, 100, 72, 600], ((PdfArray)pattern["Matrix"]).Select(item => ((PdfNumber)item).ToDouble()));
        var shadingDictionary = Assert.IsType<PdfDictionary>(reopened.Resolve(pattern["Shading"]));
        Assert.Equal(2, ((PdfInteger)shadingDictionary["ShadingType"]).Value);
        Assert.Equal(new PdfName("DeviceRGB"), page.Paths[1].State.FillColor.ColorSpaceName);
        Assert.Empty(page.Issues);
    }

    /// <summary>
    ///     Proves that a gradient with stop opacity is what the interpreter reports for a saved and reopened document: a
    ///     luminosity soft mask while the shading paints, whose group form paints a DeviceGray shading of the opacities,
    ///     and no mask after the painting.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawGradients_StopOpacity_RoundTripReportsLuminositySoftMaskWithGrayShadingGroup()
    {
        // Arrange: opaque red to fully transparent red
        using var document = PdfDocument.Create();
        var shading = PdfShading.Axial(
            (72, 0),
            (272, 0),
            [new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)), new PdfGradientStop(1, PdfColor.FromRgb(1, 0, 0), 0)]);

        // Act: paint it clipped, then fill a rectangle afterwards
        document.AddPage(PdfPageSize.Letter).BeginContent()
            .SaveState().Rectangle(72, 600, 200, 100).Clip().EndPath().PaintShading(shading).RestoreState()
            .Rectangle(0, 0, 10, 10).Fill()
            .Finish();
        using var reopened = PdfDocument.Open(document.ToArray());
        var page = RunPage(reopened, 0);

        // Assert: the shading painted under a luminosity mask, the later path under none
        var painted = Assert.Single(page.Shadings);
        var mask = Assert.IsType<PdfSoftMask>(painted.State.SoftMask);
        Assert.Equal(PdfSoftMaskSubtype.Luminosity, mask.Subtype);
        Assert.Null(Assert.Single(page.Paths).State.SoftMask);
        Assert.Equal(new PdfName("DeviceRGB"), Assert.IsType<PdfDictionary>(painted.Shading)["ColorSpace"]);

        // Assert: the group paints a gray shading with the same axis whose function is the opacity
        var group = Assert.IsType<PdfStream>(mask.Group);
        Assert.Equal(new PdfName("DeviceGray"), Assert.IsType<PdfDictionary>(group.Dictionary["Group"])["CS"]);
        var groupRun = RunForm(reopened, group);
        var grayShading = Assert.IsType<PdfDictionary>(Assert.Single(groupRun.Shadings).Shading);
        Assert.Equal(new PdfName("DeviceGray"), grayShading["ColorSpace"]);
        Assert.Equal([72.0, 0, 272, 0], ((PdfArray)grayShading["Coords"]).Select(item => ((PdfNumber)item).ToDouble()));
        var opacity = PdfFunction.Load(reopened, grayShading["Function"]);
        Assert.Equal([1.0], Evaluate(opacity, 0));
        Assert.Equal([0.25], Evaluate(opacity, 0.75));
        Assert.Equal([0.0], Evaluate(opacity, 1));
    }

    /// <summary>
    ///     Proves that shadings written by the builder take part in the PDF/A check: gradients with and without stop
    ///     opacity are accepted in PDF/A-2 and PDF/A-3, opaque gradients (also as pattern colors) are accepted in PDF/A-1,
    ///     and PDF/A-1 reports the soft mask and the transparency group of a gradient with stop opacity.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawGradients_PdfA_StopOpacityAllowedInPart2And3AndFlaggedInPart1()
    {
        // Arrange: documents of each part with gradients; PDF/A-1 once with and once without stop opacity
        using var part1 = PdfATestDocuments.Claiming(1, "B", configure: built => DrawGradientPaint(built, true));
        using var part2 = PdfATestDocuments.Claiming(2, "B", configure: built => DrawGradientPaint(built, true));
        using var part3 = PdfATestDocuments.Claiming(3, "B", configure: built => DrawGradientPaint(built, true));
        using var opaque1 = PdfATestDocuments.Claiming(1, "B", configure: built => DrawGradientPaint(built, false));

        // Act
        var issues1 = PdfAChecker.Check(part1);

        // Assert
        Assert.Empty(PdfAChecker.Check(part2));
        Assert.Empty(PdfAChecker.Check(part3));
        Assert.Empty(PdfAChecker.Check(opaque1));
        Assert.Equal([PdfAIssueKind.ForbiddenFeature, PdfAIssueKind.ForbiddenFeature], issues1.Select(issue => issue.Kind));
        Assert.Contains(issues1, issue => issue.Message.Contains("graphics state soft mask", StringComparison.Ordinal));
        Assert.Contains(issues1, issue => issue.Message.Contains("transparency group", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that gradients painted in an artifact and in a tagged element of a document that refuses untagged
    ///     drawing are reported inside the marked content that covers them (an artifact, or a marked-content identifier
    ///     of the element), and that the PDF/UA checker finds no untagged content.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawGradients_PdfUa_ArtifactAndTaggedScopes_NoUntaggedIssues()
    {
        // Arrange: a document that refuses untagged drawing, a figure element, and two gradients
        using var document = PdfDocument.Create();
        document.StructureBuilder.UntaggedContent = PdfUntaggedContentHandling.Throw;
        var figure = document.StructureBuilder.BeginElement(PdfStandardStructureType.Figure);
        PdfGradientStop[] stops = [new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)), new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 1))];
        var linear = PdfShading.Axial((72, 0), (272, 0), stops);
        var faded = PdfShading.Radial((100, 500), 0, (100, 500), 50, [stops[0], new PdfGradientStop(1, stops[1].Color, 0.2)]);
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();

        // Act: a banner in an artifact, a figure with a shading fill and a faded shading in a tag
        using (content.Artifact(PdfArtifactType.Layout))
        {
            content.SaveState().Rectangle(0, 700, 612, 40).Clip().EndPath().PaintShading(linear).RestoreState();
        }

        using (content.Tag(figure))
        {
            content.SetFillShading(linear).Rectangle(72, 600, 200, 60).Fill();
            content.SaveState().Rectangle(50, 450, 100, 100).Clip().EndPath().PaintShading(faded).RestoreState();
        }

        content.Finish();
        figure.End();
        using var reopened = PdfDocument.Open(document.ToArray());
        var page = RunPage(reopened, 0);

        // Assert: every shading and path is inside marked content, and the checker finds nothing untagged
        Assert.Equal(2, page.Shadings.Count);
        Assert.Equal(new PdfName("Artifact"), page.Shadings[0].MarkedContent!.Tag);
        Assert.Equal(new PdfName("Figure"), page.Shadings[1].MarkedContent!.Tag);
        Assert.NotNull(page.Shadings[1].MarkedContent!.Mcid);
        Assert.Equal(new PdfName("Figure"), page.Paths[0].MarkedContent!.Tag);
        Assert.DoesNotContain(PdfUaChecker.Check(document), issue => issue.Kind == PdfUaIssueKind.UntaggedContent);
    }

    /// <summary>
    ///     Proves that a document with gradients can be saved twice and the reopened copy parses to the same shading
    ///     events, so no state is lost by saving.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawGradients_SavedTwice_ReopenedDocumentParsesPaintContent()
    {
        // Arrange: a page with an opaque and a transparent gradient
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.Letter);
        DrawGradientPaint(document, true);

        // Act
        var first = document.ToArray();
        var second = document.ToArray();
        using var reopenedFirst = PdfDocument.Open(first);
        using var reopenedSecond = PdfDocument.Open(second);

        // Assert
        var events = RunPage(reopenedFirst, 0).Shadings;
        Assert.Equal(first.Length, second.Length);
        Assert.Equal(events.Count, RunPage(reopenedSecond, 0).Shadings.Count);
        Assert.NotEmpty(events);
    }

    /// <summary>
    ///     Proves that misuse of the shading members is refused and leaves the page unchanged: null shadings, painting in a
    ///     path, and a shading with stop opacity as a color each throw, and the content afterwards is that of the calls
    ///     that worked.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawGradients_MisuseRefused_PageUnchanged()
    {
        // Arrange
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.Letter);
        var content = page.BeginContent();
        var faded = PdfShading.Axial((0, 0), (1, 0), [new PdfGradientStop(0, PdfColor.Black), new PdfGradientStop(1, PdfColor.White, 0.5)]);

        // Act and assert: each refused call writes nothing
        Assert.Throws<ArgumentNullException>(() => content.PaintShading(null!));
        Assert.Throws<ArgumentNullException>(() => content.SetFillShading(null!));
        Assert.Throws<ArgumentException>(() => content.SetStrokeShading(faded));
        Assert.Throws<InvalidOperationException>(() => content.MoveTo(0, 0).PaintShading(faded));
        content.LineTo(5, 5).Stroke().Finish();
        using var reopened = PdfDocument.Open(document.ToArray());
        var run = RunPage(reopened, 0);

        // Assert: one stroked line, no shading, no color change, and no shading resources
        Assert.Single(run.Paths);
        Assert.Empty(run.Shadings);
        Assert.Equal(new PdfName("DeviceGray"), run.Paths[0].State.StrokeColor.ColorSpaceName);
        Assert.Null(reopened.Pages[0].Resources.Get("Shading"));
        Assert.Null(reopened.Pages[0].Resources.Get("Pattern"));
    }

    /// <summary>
    ///     Proves that a tiling pattern used as a fill and a stroke color is what the interpreter reports for a saved and
    ///     reopened document: the pattern color space, one pattern stream of type 1 (colored, constant spacing) with the
    ///     bounding box, the steps, the matrix, and the resources, and the cell content, which the interpreter can run.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawPatterns_TilingFill_RoundTripReportsTilingPatternStream()
    {
        // Arrange: a 10 by 20 cell with a red rectangle, steps of 12 and 24, and a pattern transform
        using var document = PdfDocument.Create();
        var pattern = PdfTilingPattern.Colored(
            PdfRectangle.FromSize(0, 0, 10, 20),
            cell => cell.SetFillColor(PdfColor.FromRgb(1, 0, 0)).Rectangle(1, 2, 5, 6).Fill(),
            new PdfTilingPatternOptions { XStep = 12, YStep = 24, Matrix = PdfMatrix.Scaling(2, 2) });

        // Act: fill and stroke with the pattern placed by a translation, then fill with a plain color
        document.AddPage(PdfPageSize.Letter).BeginContent()
            .SetFillPattern(pattern, PdfMatrix.Translation(72, 600))
            .SetStrokePattern(pattern, PdfMatrix.Translation(72, 600))
            .SetLineWidth(8)
            .Rectangle(72, 600, 200, 100).FillAndStroke()
            .SetFillColor(PdfColor.FromRgb(0, 0, 0))
            .Rectangle(0, 0, 10, 10).Fill()
            .Finish();
        using var reopened = PdfDocument.Open(document.ToArray());
        var page = RunPage(reopened, 0);

        // Assert: the pattern color space and the same pattern stream for fill and stroke
        Assert.Equal(2, page.Paths.Count);
        var state = page.Paths[0].State;
        Assert.Equal(new PdfName("Pattern"), state.FillColor.ColorSpaceName);
        Assert.Equal(new PdfName("Pattern"), state.StrokeColor.ColorSpaceName);
        Assert.Equal("P1", state.FillColor.PatternName!.Value);
        var stream = Assert.IsType<PdfStream>(state.FillColor.Pattern);
        Assert.Same(stream, state.StrokeColor.Pattern);
        Assert.Equal(new PdfName("DeviceRGB"), page.Paths[1].State.FillColor.ColorSpaceName);
        Assert.Empty(page.Issues);

        // Assert: the pattern attributes (pattern matrix first, then the translation)
        var dictionary = stream.Dictionary;
        Assert.Equal(1, ((PdfInteger)dictionary["PatternType"]).Value);
        Assert.Equal(1, ((PdfInteger)dictionary["PaintType"]).Value);
        Assert.Equal(1, ((PdfInteger)dictionary["TilingType"]).Value);
        Assert.Equal([0.0, 0, 10, 20], ((PdfArray)dictionary["BBox"]).Select(item => ((PdfNumber)item).ToDouble()));
        Assert.Equal(12, ((PdfNumber)dictionary["XStep"]).ToDouble());
        Assert.Equal(24, ((PdfNumber)dictionary["YStep"]).ToDouble());
        Assert.Equal([2.0, 0, 0, 2, 72, 600], ((PdfArray)dictionary["Matrix"]).Select(item => ((PdfNumber)item).ToDouble()));
        Assert.IsType<PdfDictionary>(reopened.Resolve(dictionary["Resources"]));

        // Assert: the cell content is readable and paints the red rectangle (the run applies the pattern matrix)
        var cell = Assert.Single(RunForm(reopened, stream).Paths);
        Assert.Equal(new PdfRectangle(74, 604, 84, 616), cell.Path.GetBounds());
        Assert.Equal("/DeviceRGB 1 0 0", cell.State.FillColor.ToString());
    }

    /// <summary>
    ///     Proves that a cell can use a gradient, a soft mask, and another pattern: the pattern stream has the resources
    ///     of all three, which the reopened document resolves, and running the cell reports a shading event, a soft mask,
    ///     and the nested pattern color.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawPatterns_CellWithGradientMaskAndNestedPattern_RoundTripResolvesResources()
    {
        // Arrange: a cell that clips a gradient, fills under an alpha mask, and fills with a small hatch
        using var document = PdfDocument.Create();
        var gradient = PdfShading.Axial((0, 0), (20, 0), [new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)), new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 1), 0.5)]);
        var mask = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 20, 20), group => group.Circle(10, 10, 8).Fill());
        var hatch = PdfTilingPattern.Colored(
            PdfRectangle.FromSize(0, 0, 4, 4),
            cell => cell.MoveTo(0, 0).LineTo(4, 4).Stroke());
        var pattern = PdfTilingPattern.Colored(
            PdfRectangle.FromSize(0, 0, 20, 20),
            cell => cell
                .SaveState().Rectangle(0, 0, 20, 10).Clip().EndPath().PaintShading(gradient).RestoreState()
                .SaveState().SetGraphicsState(new PdfExtGState { SoftMask = mask }).Rectangle(0, 10, 20, 10).Fill().RestoreState()
                .SetFillPattern(hatch).Rectangle(0, 0, 4, 4).Fill());

        // Act
        document.AddPage(PdfPageSize.Letter).BeginContent().SetFillPattern(pattern).Rectangle(0, 0, 100, 100).Fill().Finish();
        using var reopened = PdfDocument.Open(document.ToArray());
        var stream = Assert.IsType<PdfStream>(Assert.Single(RunPage(reopened, 0).Paths).State.FillColor.Pattern);
        var cellRun = RunForm(reopened, stream);

        // Assert: the cell's own resources hold the shading, the graphics state, and the nested pattern
        var resources = Assert.IsType<PdfDictionary>(reopened.Resolve(stream.Dictionary["Resources"]));
        Assert.NotNull(resources.Get("Shading"));
        Assert.NotNull(resources.Get("ExtGState"));
        Assert.NotNull(resources.Get("Pattern"));
        Assert.Null(reopened.Pages[0].Resources.Get("Shading"));
        Assert.Single(cellRun.Shadings);
        Assert.Equal(2, cellRun.Paths.Count);
        Assert.Equal(PdfSoftMaskSubtype.Alpha, Assert.IsType<PdfSoftMask>(cellRun.Paths[0].State.SoftMask).Subtype);
        Assert.Equal(1, ((PdfInteger)Assert.IsType<PdfStream>(cellRun.Paths[1].State.FillColor.Pattern).Dictionary["PatternType"]).Value);
        Assert.Empty(cellRun.Issues);
    }

    /// <summary>
    ///     Proves that tiling patterns are accepted by the PDF/A check in every part, also with a gradient in the
    ///     cell, because patterns are allowed in PDF/A-1 and later.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawPatterns_PdfA_AllowedInEveryPart()
    {
        // Arrange: a document of each part with the pattern paint
        using var part1 = PdfATestDocuments.Claiming(1, "B", configure: DrawPatternPaint);
        using var part2 = PdfATestDocuments.Claiming(2, "B", configure: DrawPatternPaint);
        using var part3 = PdfATestDocuments.Claiming(3, "B", configure: DrawPatternPaint);

        // Act / Assert
        Assert.Empty(PdfAChecker.Check(part1));
        Assert.Empty(PdfAChecker.Check(part2));
        Assert.Empty(PdfAChecker.Check(part3));
    }

    /// <summary>
    ///     Proves that a shape filled with a tiling pattern is reported inside the marked content that covers it (an
    ///     artifact, or the marked-content identifier of a figure) in a document that refuses untagged drawing, that the
    ///     cell needs no tag, and that the PDF/UA checker finds no untagged content.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawPatterns_PdfUa_ArtifactAndTaggedScopes_NoUntaggedIssues()
    {
        // Arrange: a document that refuses untagged drawing, a figure element, and a pattern
        using var document = PdfDocument.Create();
        document.StructureBuilder.UntaggedContent = PdfUntaggedContentHandling.Throw;
        var figure = document.StructureBuilder.BeginElement(PdfStandardStructureType.Figure);
        var pattern = PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 6, 6), cell => cell.Rectangle(0, 0, 3, 3).Fill());
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();

        // Act: choosing the pattern is not drawing; painting with it outside any tag is refused
        content.SetFillPattern(pattern);
        Assert.Throws<InvalidOperationException>(() => content.Rectangle(0, 0, 5, 5).Fill());
        content.EndPath();
        using (content.Artifact(PdfArtifactType.Layout))
        {
            content.Rectangle(72, 700, 100, 40).Fill();
        }

        using (content.Tag(figure))
        {
            content.Rectangle(72, 600, 100, 60).Fill();
        }

        content.Finish();
        figure.End();
        using var reopened = PdfDocument.Open(document.ToArray());
        var page = RunPage(reopened, 0);

        // Assert
        Assert.Equal(2, page.Paths.Count);
        Assert.Equal(new PdfName("Artifact"), page.Paths[0].MarkedContent!.Tag);
        Assert.Equal(new PdfName("Figure"), page.Paths[1].MarkedContent!.Tag);
        Assert.DoesNotContain(PdfUaChecker.Check(document), issue => issue.Kind == PdfUaIssueKind.UntaggedContent);
    }

    /// <summary>
    ///     Proves that misuse of the pattern members is refused and leaves the page unchanged: a null pattern, setting a
    ///     pattern in a path, and a cell that uses its own pattern each throw, and the content afterwards is that of the
    ///     calls that worked.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawPatterns_MisuseRefused_PageUnchanged()
    {
        // Arrange: a pattern whose cell uses the pattern itself
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();
        PdfTilingPattern? self = null;
        self = PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 5, 5), cell => cell.SetFillPattern(self!));
        var fine = PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 5, 5), cell => cell.Rectangle(0, 0, 1, 1).Fill());

        // Act and assert: each refused call writes nothing
        Assert.Throws<ArgumentNullException>(() => content.SetFillPattern(null!));
        Assert.Throws<ArgumentNullException>(() => content.SetStrokePattern(null!));
        Assert.Throws<InvalidOperationException>(() => content.SetFillPattern(self));
        Assert.Throws<InvalidOperationException>(() => content.MoveTo(0, 0).SetStrokePattern(fine));
        content.LineTo(5, 5).Stroke().Finish();
        using var reopened = PdfDocument.Open(document.ToArray());
        var run = RunPage(reopened, 0);

        // Assert: one stroked line with the default color, and no pattern resources
        Assert.Single(run.Paths);
        Assert.Equal(new PdfName("DeviceGray"), run.Paths[0].State.StrokeColor.ColorSpaceName);
        Assert.Null(reopened.Pages[0].Resources.Get("Pattern"));
    }

    /// <summary>
    ///     Proves that a pattern cell whose callback draws an image and a shading and then fails leaves nothing behind in
    ///     the document: an incremental save of the document opened from bytes writes neither the image nor the shading
    ///     (it writes the same objects as a control document that never saw the failed call), a retry with a callback that
    ///     works succeeds and is written, and a full save of the result opens again with the pattern resolved, although
    ///     the failed attempt used object numbers that nothing refers to.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawPatterns_FailedCellCallback_LeavesNothingInIncrementalOrFullSave()
    {
        // Arrange: a saved one-page document opened twice, a pattern whose cell fails after it drew, and one that works
        using var source = PdfDocument.Create();
        source.AddPage(PdfPageSize.Letter);
        var bytes = source.ToArray();
        using var document = PdfDocument.Open(bytes);
        using var control = PdfDocument.Open(bytes);
        var image = PdfImage.FromPixels([255, 0, 0], 1, 1, PdfPixelFormat.Rgb24);
        var shading = PdfShading.Axial((0, 0), (10, 0), [new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)), new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 1))]);
        var failing = PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 8, 8), cell =>
        {
            cell.DrawImage(image, 0, 0, 4, 4);
            cell.SetFillShading(shading);
            cell.Rectangle(0, 0, 4, 4).Fill();
            throw new FormatException("callback");
        });
        var working = PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 8, 8), cell => cell.DrawImage(image, 0, 0, 4, 4));
        var incremental = new PdfSaveOptions { Mode = PdfSaveMode.Incremental };

        // Act: the failed call, and an incremental save of the document and of the control
        var content = document.Pages[0].BeginContent();
        Assert.Throws<FormatException>(() => content.SetFillPattern(failing));
        var afterFailure = document.ToArray(incremental);
        var controlSave = control.ToArray(incremental);

        // Assert: the incremental save holds no image and no shading, and is as long as the control's
        var text = System.Text.Encoding.Latin1.GetString(afterFailure);
        Assert.DoesNotContain("/Image", text);
        Assert.DoesNotContain("/ShadingType", text);
        Assert.Equal(controlSave.Length, afterFailure.Length);

        // Act: the retry with a cell that works, then a full save that is read again
        content.SetFillPattern(working).Rectangle(0, 0, 100, 100).Fill().Finish();
        var retried = System.Text.Encoding.Latin1.GetString(document.ToArray(incremental));
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert: the working cell is written, and the full save has the page and the pattern in its resources
        Assert.Contains("/Image", retried);
        Assert.DoesNotContain("/ShadingType", retried);
        Assert.Single(reopened.Pages);
        var patterns = Assert.IsType<PdfDictionary>(reopened.Resolve(reopened.Pages[0].Resources.Get("Pattern")));
        Assert.Single(patterns);
    }

    /// <summary>
    ///     Proves the same for a soft mask whose group callback draws an image and a shading and then fails: an incremental
    ///     save writes neither, and a retry with a mask that works succeeds.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawSoftMasks_FailedGroupCallback_LeavesNothingInIncrementalSave()
    {
        // Arrange: a saved one-page document, a mask whose group fails after it drew, and one that works
        using var source = PdfDocument.Create();
        source.AddPage(PdfPageSize.Letter);
        var bytes = source.ToArray();
        using var document = PdfDocument.Open(bytes);
        using var control = PdfDocument.Open(bytes);
        var image = PdfImage.FromPixels([255, 0, 0], 1, 1, PdfPixelFormat.Rgb24);
        var shading = PdfShading.Axial((0, 0), (10, 0), [new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)), new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 1))]);
        var failing = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 8, 8), group =>
        {
            group.DrawImage(image, 0, 0, 4, 4);
            group.SetFillShading(shading);
            throw new FormatException("callback");
        });
        var working = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 8, 8), group => group.DrawImage(image, 0, 0, 4, 4));
        var incremental = new PdfSaveOptions { Mode = PdfSaveMode.Incremental };

        // Act: the failed call, and an incremental save of the document and of the control
        var content = document.Pages[0].BeginContent();
        Assert.Throws<FormatException>(() => content.SetGraphicsState(new PdfExtGState { SoftMask = failing }));
        var afterFailure = document.ToArray(incremental);
        var controlSave = control.ToArray(incremental);

        // Assert
        var text = System.Text.Encoding.Latin1.GetString(afterFailure);
        Assert.DoesNotContain("/Image", text);
        Assert.DoesNotContain("/ShadingType", text);
        Assert.Equal(controlSave.Length, afterFailure.Length);

        // Act: the retry, saved in full and read again
        content.SetGraphicsState(new PdfExtGState { SoftMask = working }).Rectangle(0, 0, 100, 100).Fill().Finish();
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert
        Assert.Single(reopened.Pages);
        Assert.IsType<PdfDictionary>(reopened.Resolve(reopened.Pages[0].Resources.Get("ExtGState")));
    }

    /// <summary>
    ///     Draws the paint of the generated paint samples on the first page of a created document: the soft masks, the
    ///     gradients, and the tiling patterns (the soft masks and the stop opacity only when asked for).
    /// </summary>
    /// <param name="document">The created document.</param>
    /// <param name="softMasks">Whether the document gets soft masks (PDF/A-1 forbids them).</param>
    private static void DrawPaintSample(PdfDocument document, bool softMasks)
    {
        DrawSoftMaskPaint(document, softMasks);
        DrawGradientPaint(document, softMasks);
        DrawPatternPaint(document);
    }

    /// <summary>
    ///     Draws the CMYK gradients of the negative control sample for device colors on the first page of a created
    ///     document: the same drawing as the sample generator.
    /// </summary>
    /// <param name="document">The created document.</param>
    private static void DrawCmykShadingSample(PdfDocument document)
    {
        var content = document.Pages[0].BeginContent();
        var axial = PdfShading.Axial((72, 0), (272, 0), [new PdfGradientStop(0, PdfColor.FromCmyk(1, 0.1, 0, 0.05)), new PdfGradientStop(1, PdfColor.FromCmyk(0.05, 0.9, 0.1, 0))]);
        content.SaveState().Rectangle(72, 440, 200, 80).Clip().EndPath().PaintShading(axial).RestoreState();
        content.SaveState().SetFillShading(axial).Rectangle(72, 340, 200, 80).Fill().RestoreState();
        content.Finish();
    }

    /// <summary>
    ///     Proves through the public API that <see cref="PdfAChecker"/> reports a DeviceCMYK shading that the builder wrote
    ///     (<c>PaintShading</c> inside a clip and <c>SetFillShading</c>) in a PDF/A-3b document with the sRGB output
    ///     intent as <see cref="PdfAIssueKind.DeviceColorSpace"/>, that the same drawing in RGB is clean, that the builder
    ///     itself writes the CMYK document without a complaint (it has no PDF/A color policy), and that the saved file
    ///     gives the same verdict as the created document.
    /// </summary>
    [Fact]
    public void PdfKitCore_PdfAChecker_DeviceColors_BuilderShadingInCmyk_ReportedAndRgbIsNot()
    {
        // Arrange: the same two paints with CMYK and with RGB stops in PDF/A-3b documents
        static byte[] Build(PdfColor start, PdfColor end)
        {
            using var document = PdfDocument.Create();
            document.AddPage(PdfPageSize.A4);
            document.Info.Title = "Device colors";
            document.EnablePdfA(PdfAConformance.A3b);
            var axial = PdfShading.Axial((72, 0), (272, 0), [new PdfGradientStop(0, start), new PdfGradientStop(1, end)]);
            var content = document.Pages[0].BeginContent();
            content.SaveState().Rectangle(72, 440, 200, 80).Clip().EndPath().PaintShading(axial).RestoreState();
            content.SaveState().SetFillShading(axial).Rectangle(72, 340, 200, 80).Fill().RestoreState();
            content.Finish();
            return document.ToArray();
        }

        // Act: check the saved files
        using var cmyk = PdfDocument.Open(Build(PdfColor.FromCmyk(1, 0.1, 0, 0.05), PdfColor.FromCmyk(0.05, 0.9, 0.1, 0)));
        using var rgb = PdfDocument.Open(Build(PdfColor.FromRgb(1, 0, 0), PdfColor.FromRgb(0, 0, 1)));
        var cmykIssues = PdfAChecker.Check(cmyk);
        var rgbIssues = PdfAChecker.Check(rgb);

        // Assert: one issue for DeviceCMYK that names both uses, and nothing for RGB
        var issue = Assert.Single(cmykIssues, found => found.Kind == PdfAIssueKind.DeviceColorSpace);
        Assert.Contains("DeviceCMYK", issue.Message);
        Assert.Contains("a shading in the page content (page 1)", issue.Message);
        Assert.Contains("a shading pattern in the page content (page 1)", issue.Message);
        Assert.DoesNotContain(rgbIssues, found => found.Kind == PdfAIssueKind.DeviceColorSpace);
    }

    /// <summary>
    ///     Draws the paint of the pattern samples on the first page of a created document: a hatch as fill and stroke
    ///     color, and dots with a gradient in the cell.
    /// </summary>
    /// <param name="document">The created document.</param>
    private static void DrawPatternPaint(PdfDocument document)
    {
        var content = document.Pages[0].BeginContent();
        var hatch = PdfTilingPattern.Colored(
            PdfRectangle.FromSize(0, 0, 8, 8),
            cell => cell.SetStrokeColor(PdfColor.FromRgb(0.1, 0.3, 0.6)).MoveTo(0, 0).LineTo(8, 8).Stroke());
        var sphere = PdfShading.Radial((4, 8), 0, (5, 7), 5, [new PdfGradientStop(0, PdfColor.White), new PdfGradientStop(1, PdfColor.Black)]);
        var dots = PdfTilingPattern.Colored(
            PdfRectangle.FromSize(0, 0, 12, 12),
            cell => cell.SaveState().Circle(6, 6, 5).Clip().EndPath().PaintShading(sphere).RestoreState(),
            new PdfTilingPatternOptions { XStep = 14, YStep = 14, Matrix = PdfMatrix.Rotation(15) });
        content.SaveState().SetFillPattern(hatch).SetStrokePattern(hatch).SetLineWidth(6).Rectangle(72, 600, 100, 60).FillAndStroke().RestoreState();
        content.SaveState().SetFillPattern(dots, PdfMatrix.Translation(40, 0)).Rectangle(220, 600, 150, 70).Fill().RestoreState();
        content.Finish();
    }

    /// <summary>
    ///     Draws the paint of the gradient samples on the first page of a created document: an axial and a radial
    ///     gradient, a shading as fill and stroke color, and, when asked for, a gradient with stop opacity.
    /// </summary>
    /// <param name="document">The created document.</param>
    /// <param name="stopOpacity">Whether the document gets a gradient with stop opacity.</param>
    private static void DrawGradientPaint(PdfDocument document, bool stopOpacity)
    {
        var content = document.Pages[0].BeginContent();
        var red = PdfColor.FromRgb(1, 0, 0);
        var blue = PdfColor.FromRgb(0, 0, 1);
        var linear = PdfShading.Axial((72, 0), (272, 0), [new PdfGradientStop(0, red), new PdfGradientStop(0.5, PdfColor.FromRgb(0, 1, 0)), new PdfGradientStop(1, blue)]);
        var radial = PdfShading.Radial((400, 600), 0, (400, 600), 50, [new PdfGradientStop(0, PdfColor.White), new PdfGradientStop(1, PdfColor.Black)]);
        content.SaveState().Rectangle(72, 600, 200, 100).Clip().EndPath().PaintShading(linear).RestoreState();
        content.SaveState().Rectangle(350, 550, 100, 100).Clip().EndPath().PaintShading(radial).RestoreState();
        content.SaveState()
            .SetFillShading(linear)
            .SetStrokeShading(radial, PdfMatrix.Translation(10, 0))
            .SetLineWidth(6)
            .Rectangle(72, 450, 200, 80).FillAndStroke()
            .RestoreState();
        if (stopOpacity)
        {
            var faded = PdfShading.Axial((300, 0), (500, 0), [new PdfGradientStop(0, red), new PdfGradientStop(1, red, 0)]);
            content.SaveState().Rectangle(300, 450, 200, 80).Clip().EndPath().PaintShading(faded).RestoreState();
        }

        content.Finish();
    }

    /// <summary>
    ///     Draws the paint of the soft mask samples on the first page of a created document: a luminosity mask, an
    ///     alpha mask, a luminosity mask in DeviceRGB over a white backdrop, and a cleared mask.
    /// </summary>
    /// <param name="document">The created document.</param>
    /// <param name="softMasks">Whether the document gets the masks (false: only the cleared mask).</param>
    private static void DrawSoftMaskPaint(PdfDocument document, bool softMasks)
    {
        var content = document.Pages[0].BeginContent();
        if (softMasks)
        {
            var fade = PdfSoftMaskDefinition.Luminosity(
                PdfRectangle.FromSize(72, 440, 200, 80),
                group => group.SetFillColor(PdfColor.FromGray(0.5)).Rectangle(72, 440, 100, 80).Fill());
            var circle = PdfSoftMaskDefinition.Alpha(
                PdfRectangle.FromSize(300, 440, 200, 80),
                group => group.SetFillColor(PdfColor.FromRgb(0, 0, 0)).Circle(400, 480, 38).Fill());
            var hole = PdfSoftMaskDefinition.Luminosity(
                PdfRectangle.FromSize(72, 340, 200, 80),
                group => group.SetFillColor(PdfColor.FromRgb(0, 0, 0)).Rectangle(122, 360, 100, 40).Fill(),
                new PdfSoftMaskOptions { ColorSpace = PdfDeviceColorSpace.DeviceRgb, Backdrop = PdfColor.FromRgb(1, 1, 1) });
            foreach (var mask in new[] { fade, circle, hole })
            {
                content.SaveState()
                    .SetGraphicsState(new PdfExtGState { SoftMask = mask })
                    .SetFillColor(PdfColor.FromRgb(0, 0.3, 0.7)).Rectangle(72, 340, 430, 180).Fill()
                    .RestoreState();
            }
        }

        content.SaveState()
            .SetGraphicsState(new PdfExtGState { SoftMask = PdfSoftMaskDefinition.None })
            .SetFillColor(PdfColor.FromRgb(0.1, 0.1, 0.1)).Rectangle(300, 340, 200, 80).Fill()
            .RestoreState();
        content.Finish();
    }

    /// <summary>
    ///     Evaluates a loaded color function at one input.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="input">The input, 0 to 1.</param>
    /// <returns>The outputs, rounded to ten decimals to hide floating-point noise.</returns>
    private static double[] Evaluate(PdfFunction function, double input)
    {
        var output = new double[function.OutputCount];
        Assert.True(function.Evaluate([input], output));
        return [.. output.Select(value => Math.Round(value, 10))];
    }

    /// <summary>
    ///     Runs a page of a document through the interpreter into a recording device.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="index">The zero-based page index.</param>
    /// <returns>The device with the events of the page.</returns>
    private static RecordingContentDevice RunPage(PdfDocument document, int index)
    {
        var device = new RecordingContentDevice();
        new PdfContentInterpreter(device).Run(document.Pages[index], cancellationToken: TestContext.Current.CancellationToken);
        return device;
    }

    /// <summary>
    ///     Runs a form XObject (such as the group form of a soft mask) of a document through the interpreter into a
    ///     recording device.
    /// </summary>
    /// <param name="document">The document the form belongs to.</param>
    /// <param name="form">The form stream.</param>
    /// <returns>The device with the events of the form.</returns>
    private static RecordingContentDevice RunForm(PdfDocument document, PdfStream form)
    {
        var device = new RecordingContentDevice();
        new PdfContentInterpreter(device).RunForm(form, document, cancellationToken: TestContext.Current.CancellationToken);
        return device;
    }
}
