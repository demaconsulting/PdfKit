using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of painting with soft masks (and later shadings and patterns) through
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
