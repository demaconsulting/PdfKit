using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Interpretation;

/// <summary>
///     Unit tests of the optional content and clip tracking behavior of the PdfContentInterpreter unit:
///     <see cref="PdfContentInterpreter"/> with <see cref="PdfInterpreterOptions.OptionalContent"/>,
///     <see cref="PdfInterpreterOptions.SkipHiddenOptionalContent"/>, <see cref="PdfMarkedContent.IsOptionalContentHidden"/>,
///     <see cref="PdfContentScope.IsOptionalContentHidden"/>, and the clip bounds of <see cref="PdfGraphicsState"/>.
/// </summary>
/// <remarks>
///     Optional content is evaluated against the document the run's resolver is, so these tests run pages of
///     hand-written documents (<see cref="OptionalContentTestFile"/>): object 10 is a group that is on and object 11 a
///     group that is off, named <c>/On</c> and <c>/Off</c> in the page's properties. Clip tests need no document and
///     run operations in a <see cref="ContentTestWorld"/>. The test font is 500 units wide per code.
/// </remarks>
public class PdfContentInterpreterOptionalContentTests
{
    /// <summary>
    ///     The resources of the rich document: the test font, the standard groups and a membership dictionary over the
    ///     off group as properties, a shading, an image, and forms with and without optional content.
    /// </summary>
    private const string RichResources =
        "/Font << /F1 5 0 R >> /Properties << /On 10 0 R /Off 11 0 R /Mem 17 0 R >> " +
        "/Shading << /Sh1 12 0 R >> /XObject << /Im1 13 0 R /Fm1 14 0 R /FmOff 15 0 R /ImOff 16 0 R >>";

    /// <summary>
    ///     Proves that glyphs, paths, images, and shadings in a <c>BDC /OC</c> sequence whose group is off carry the
    ///     hidden flag, that visible content does not, and that everything is still delivered by default.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_OptionalContent_HiddenSequence_FlagsEveryEventKind()
    {
        // Arrange: a glyph, a path, a shading, and an image in the off group, and a glyph and a path in the on group
        using var document = OpenRich(
            "/OC /Off BDC BT /F1 10 Tf 100 700 Td (a) Tj ET 0 0 5 5 re f /Sh1 sh /Im1 Do EMC " +
            "/OC /On BDC BT /F1 10 Tf 200 700 Td (b) Tj ET 0 0 5 5 re f /Im1 Do EMC");

        // Act: run with the default options
        var device = Run(document);

        // Assert: everything is delivered, flagged for the off group only
        Assert.Equal("ab", device.Text);
        Assert.Equal([true, false], device.Glyphs.Select(glyph => glyph.IsOptionalContentHidden).ToArray());
        Assert.Equal([true, false], device.Paths.Select(path => path.IsOptionalContentHidden).ToArray());
        Assert.True(Assert.Single(device.Shadings).IsOptionalContentHidden);
        Assert.Equal([true, false], device.Images.Select(image => image.IsOptionalContentHidden).ToArray());
        Assert.True(device.Glyphs[0].MarkedContent!.IsOptionalContentHidden);
        Assert.False(device.Glyphs[1].MarkedContent!.IsOptionalContentHidden);
        Assert.Equal(["OC", "OC"], device.MarkedContentBegun.Select(begun => begun.Tag.Value).ToArray());
    }

    /// <summary>
    ///     Proves that hidden optional content nests: a visible sequence inside a hidden one stays hidden, a hidden
    ///     sequence inside a visible one is hidden, and content after both is visible.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_OptionalContent_NestedSequences_HiddenInheritedByInnerSequences()
    {
        // Arrange: off ⊃ on, on ⊃ off, and then content outside both
        using var document = OpenRich(
            "BT /F1 10 Tf 10 700 Td /OC /Off BDC /OC /On BDC (a) Tj EMC (b) Tj EMC " +
            "/OC /On BDC /OC /Off BDC (c) Tj EMC (d) Tj EMC (e) Tj ET");

        // Act: run
        var device = Run(document);

        // Assert: a (off ⊃ on) and b and c (on ⊃ off) are hidden; d (back in on) and e are visible
        Assert.Equal("abcde", device.Text);
        Assert.Equal([true, true, true, false, false], device.Glyphs.Select(glyph => glyph.IsOptionalContentHidden).ToArray());
        Assert.True(device.MarkedContentBegun[1].MarkedContent!.IsOptionalContentHidden);
        Assert.False(device.MarkedContentBegun[2].MarkedContent!.IsOptionalContentHidden);
        Assert.True(device.MarkedContentBegun[3].MarkedContent!.IsOptionalContentHidden);
    }

    /// <summary>
    ///     Proves that only <c>/OC</c> sequences are optional content: other tags with the same property list, an
    ///     inline group the document does not list, and a missing property list are not hidden, and a membership
    ///     dictionary over the off group is evaluated.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_OptionalContent_OtherTagsAndUnknownGroups_NotHidden()
    {
        // Arrange: /Span with the off group's property list; /OC with an unlisted inline group; /OC with a missing
        // name; and /OC with a named membership dictionary over the off group
        using var document = OpenRich(
            "BT /F1 10 Tf 10 700 Td /Span /Off BDC (a) Tj EMC /OC << /Type /OCG /Name (x) >> BDC (b) Tj EMC /OC /Missing BDC (c) Tj EMC " +
            "/OC /Mem BDC (d) Tj EMC /Span BMC (e) Tj EMC ET");

        // Act: run
        var device = Run(document);

        // Assert: only the glyph in the membership dictionary over the off group is hidden
        Assert.Equal("abcde", device.Text);
        Assert.Equal([false, false, false, true, false], device.Glyphs.Select(glyph => glyph.IsOptionalContentHidden).ToArray());
    }

    /// <summary>
    ///     Proves that a form XObject whose <c>/OC</c> is off is flagged hidden on its scope and on everything it draws,
    ///     and that a visible form is not.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_OptionalContent_FormWithOffGroup_ScopeAndContentHidden()
    {
        // Arrange: a visible form and a form in the off group, each drawing a glyph and a path
        using var document = OpenRich("/Fm1 Do /FmOff Do");

        // Act: run
        var device = Run(document);

        // Assert: the form scopes (after the page scope) and their content are flagged for the off form only
        Assert.Equal([false, false, true], device.ContentBegun.Select(begun => begun.Scope.IsOptionalContentHidden).ToArray());
        Assert.Equal([false, true], device.Glyphs.Select(glyph => glyph.IsOptionalContentHidden).ToArray());
        Assert.Equal([false, true], device.Paths.Select(path => path.IsOptionalContentHidden).ToArray());
    }

    /// <summary>
    ///     Proves that a form drawn inside hidden marked content is hidden with it, and that the form scope says so.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_OptionalContent_FormInsideHiddenSequence_Hidden()
    {
        // Arrange: a visible form drawn inside the off group
        using var document = OpenRich("/OC /Off BDC /Fm1 Do EMC");

        // Act: run
        var device = Run(document);

        // Assert: the form scope and its glyph are hidden
        Assert.True(device.ContentBegun[1].Scope.IsOptionalContentHidden);
        Assert.True(Assert.Single(device.Glyphs).IsOptionalContentHidden);
    }

    /// <summary>
    ///     Proves that an image XObject whose own <c>/OC</c> is off is flagged hidden, and that an inline image inside
    ///     a hidden sequence is.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_OptionalContent_ImageXObjectAndInlineImage_Hidden()
    {
        // Arrange: an image in the off group, one without, and an inline image in a hidden sequence and one outside
        using var document = OpenRich(
            "/ImOff Do /Im1 Do /OC /Off BDC BI /W 1 /H 1 /CS /G /BPC 8 ID x\nEI EMC BI /W 1 /H 1 /CS /G /BPC 8 ID x\nEI");

        // Act: run
        var device = Run(document);

        // Assert: images in order: the XObject with /OC, the plain one, the hidden inline image, the visible inline image
        Assert.Equal([true, false, true, false], device.Images.Select(image => image.IsOptionalContentHidden).ToArray());
    }

    /// <summary>
    ///     Proves that skipping hidden optional content drops the paint events of hidden content and of hidden forms
    ///     but still delivers operations, marked content, clips, and the text advance, and that a clip set inside hidden
    ///     content still applies after the sequence ends.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_SkipHiddenOptionalContent_DropsPaintsKeepsStateEvents()
    {
        // Arrange: in the off group, a path, a shading, an image, and a clip to a small box; then, inside one text
        // object, a glyph in the off group followed by a visible glyph
        const string content =
            "/OC /Off BDC 0 0 5 5 re f /Sh1 sh /Im1 Do 0 0 10 10 re W n EMC " +
            "BT /F1 10 Tf 100 700 Td /OC /Off BDC (a) Tj EMC (b) Tj ET";
        using var document = OpenRich(content);

        // Act: run by default and with hidden content skipped
        var all = Run(document);
        var skipped = Run(document, new PdfInterpreterOptions { SkipHiddenOptionalContent = true });

        // Assert: by default everything arrives; skipping leaves the visible glyph only, at its advanced position
        Assert.Equal("ab", all.Text);
        Assert.Equal("b", skipped.Text);
        Assert.Equal(105.0, skipped.Glyphs[0].Origin.X);
        Assert.Single(all.Paths);
        Assert.Empty(skipped.Paths);
        Assert.Empty(skipped.Shadings);
        Assert.Empty(skipped.Images);

        // Assert: the sequences, the clip, and every operation are still delivered, and the clip applies to what follows
        Assert.Equal(all.MarkedContentBegun.Count, skipped.MarkedContentBegun.Count);
        Assert.Equal(all.Operations.Count, skipped.Operations.Count);
        var clip = Assert.Single(skipped.Clips);
        Assert.True(clip.IsOptionalContentHidden);
        Assert.Equal(new PdfRectangle(0, 0, 10, 10), skipped.Glyphs[0].State.ClipBounds);
        Assert.True(skipped.Glyphs[0].IsClippedOut);
    }

    /// <summary>
    ///     Proves that a hidden form drawn with the skip option is not run at all, and that a form run directly whose
    ///     own <c>/OC</c> is off is not run either.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_SkipHiddenOptionalContent_HiddenForm_NotRun()
    {
        // Arrange: a document with a hidden form drawn by the page
        using var document = OpenRich("/FmOff Do");
        var form = Assert.IsType<PdfStream>(document.Resolve(new PdfReference(15, 0)));
        var options = new PdfInterpreterOptions { SkipHiddenOptionalContent = true };

        // Act: run the page and the form directly, with and without skipping
        var page = Run(document, options);
        var direct = new RecordingContentDevice();
        new PdfContentInterpreter(direct, options).RunForm(form, document, PdfMatrix.Identity, cancellationToken: TestContext.Current.CancellationToken);
        var flagged = new RecordingContentDevice();
        new PdfContentInterpreter(flagged).RunForm(form, document, PdfMatrix.Identity, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: only the page scope for the page; nothing for the skipped form; the flagged form runs when not skipping
        Assert.Single(page.ContentBegun);
        Assert.Empty(direct.ContentBegun);
        Assert.Empty(direct.Glyphs);
        Assert.True(flagged.ContentBegun[0].Scope.IsOptionalContentHidden);
        Assert.True(Assert.Single(flagged.Glyphs).IsOptionalContentHidden);
    }

    /// <summary>
    ///     Proves that the print context evaluates the automatic states of the configuration, so content in a group
    ///     that prints is hidden when viewing and visible when printing.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_OptionalContent_PrintContext_UsesAutoStates()
    {
        // Arrange: group 11 is off by default but prints
        using var document = OptionalContentTestFile.Open(
            "BT /F1 10 Tf 10 700 Td /OC /Off BDC (a) Tj EMC ET",
            "<< /OCGs [10 0 R 11 0 R] /D << /OFF [11 0 R] /AS [<< /Event /Print /Category [/Print] /OCGs [11 0 R] >>] >> >>",
            ["<< /Type /OCG /Name (On) >>", "<< /Type /OCG /Name (Off) /Usage << /Print << /PrintState /ON >> >> >>"]);

        // Act: run for viewing and for printing
        var viewing = Run(document);
        var printing = Run(document, new PdfInterpreterOptions { OptionalContent = PdfOptionalContentContext.ForPrint });

        // Assert: hidden when viewing, visible when printing
        Assert.True(Assert.Single(viewing.Glyphs).IsOptionalContentHidden);
        Assert.False(Assert.Single(printing.Glyphs).IsOptionalContentHidden);
    }

    /// <summary>
    ///     Proves that a document without optional content hides nothing, whatever the content names.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_OptionalContent_DocumentWithoutLayers_NothingHidden()
    {
        // Arrange: content that names a group in a document that defines none
        using var document = OptionalContentTestFile.Open(
            "BT /F1 10 Tf 10 700 Td /OC /Off BDC (a) Tj EMC ET",
            ocProperties: null);

        // Act: run, skipping hidden content
        var device = Run(document, new PdfInterpreterOptions { SkipHiddenOptionalContent = true });

        // Assert: the glyph is delivered and not hidden
        Assert.False(Assert.Single(device.Glyphs).IsOptionalContentHidden);
    }

    /// <summary>
    ///     Proves that a run whose resolver is not a document has no optional content: nothing is hidden.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_OptionalContent_ResolverIsNotADocument_NothingHidden()
    {
        // Arrange: a group named in the resources of an in-memory world, and text inside it
        var world = new ContentTestWorld();
        world.AddResource("Font", "F1", ContentTestWorld.TestFont());
        world.AddResource("Properties", "Off", ContentTestWorld.Dictionary("<< /Type /OCG /Name (Off) >>"));

        // Act: run, skipping hidden content
        var device = world.Run(
            "BT /F1 10 Tf 10 700 Td /OC /Off BDC (a) Tj EMC ET",
            new PdfInterpreterOptions { SkipHiddenOptionalContent = true });

        // Assert: delivered, not hidden
        Assert.False(Assert.Single(device.Glyphs).IsOptionalContentHidden);
    }

    /// <summary>
    ///     Proves that a clipping rectangle gives the state its bounds, that glyphs report whether they lie entirely
    ///     outside it, and that a glyph touching the clip's edge is not outside.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_ClipTracking_RectangleClip_GlyphsOutsideReported()
    {
        // Arrange: clip to [0 0 100 100]; glyphs inside, partly inside, touching the edge, and far outside (5 wide, 10 high)
        var world = NewWorld();

        // Act: run
        var device = world.Run(
            "0 0 100 100 re W n BT /F1 10 Tf 50 50 Td (a) Tj 1 0 0 1 98 50 Tm (b) Tj 1 0 0 1 100 50 Tm (c) Tj 1 0 0 1 200 50 Tm (d) Tj ET");

        // Assert: the clip event carries the intersected state, and only the last glyph is entirely outside
        var clip = Assert.Single(device.Clips);
        Assert.Equal(new PdfRectangle(0, 0, 100, 100), clip.State.ClipBounds);
        Assert.False(clip.State.IsClipEmpty);
        Assert.Equal([false, false, false, true], device.Glyphs.Select(glyph => glyph.IsClippedOut).ToArray());
    }

    /// <summary>
    ///     Proves that clips intersect, that <c>q</c> and <c>Q</c> restore the clip, and that a state without a clip
    ///     has no bounds.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_ClipTracking_NestedAndSaved_IntersectedAndRestored()
    {
        // Arrange: two overlapping clips, and a clip inside q … Q
        var world = NewWorld();

        // Act: paint before any clip, after the first, after the second, inside a saved clip, and after restoring it
        var device = world.Run(
            "0 0 1 1 re f 0 0 100 100 re W n 0 0 1 1 re f 50 50 100 100 re W n 0 0 1 1 re f " +
            "q 60 60 10 10 re W n 0 0 1 1 re f Q 0 0 1 1 re f");

        // Assert: none, the first clip, the intersection, the saved clip's intersection, and the intersection again
        Assert.Equal(
            [null, new PdfRectangle(0, 0, 100, 100), new PdfRectangle(50, 50, 100, 100), new PdfRectangle(60, 60, 70, 70), new PdfRectangle(50, 50, 100, 100)],
            device.Paths.Select(path => path.State.ClipBounds).ToArray());
    }

    /// <summary>
    ///     Proves that a clip with no area, or that does not overlap the current clip, makes the clip empty, so that
    ///     everything is outside, and that an empty path does not clip.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_ClipTracking_EmptyClip_EverythingOutside()
    {
        // Arrange: a zero-area clip; a clip disjoint from the one before; and an empty path that is marked as a clip
        var world = NewWorld();

        // Act: run
        var device = world.Run("0 0 0 0 re W n 5 5 1 1 re f");
        var disjoint = world.Run("0 0 10 10 re W n 20 20 10 10 re W n 5 5 1 1 re f");
        var emptyPath = world.Run("W n 5 5 1 1 re f");

        // Assert: both are empty and everything is outside; an empty path leaves the state unclipped
        var path = Assert.Single(device.Paths);
        Assert.True(path.State.IsClipEmpty);
        Assert.True(path.State.IsOutsideClip(new PdfRectangle(5, 5, 6, 6)));
        Assert.True(Assert.Single(disjoint.Paths).State.IsClipEmpty);
        Assert.False(Assert.Single(emptyPath.Paths).State.IsClipEmpty);
        Assert.Null(emptyPath.Paths[0].State.ClipBounds);
    }

    /// <summary>
    ///     Proves that a form's bounding box clips what the form draws and that the clip is restored when the form
    ///     ends.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_ClipTracking_FormBoundingBox_ClipsFormAndIsRestored()
    {
        // Arrange: a form with a 10 by 10 bounding box at the origin, drawn between two paths
        var world = NewWorld();
        world.AddResource("XObject", "Fm", ContentTestWorld.Stream("<< /Type /XObject /Subtype /Form /BBox [0 0 10 10] >>", "0 0 1 1 re f"));

        // Act: run
        var device = world.Run("0 0 1 1 re f /Fm Do 0 0 1 1 re f");

        // Assert: the form's path is inside its box; the paths around the form are not clipped
        Assert.Equal([null, new PdfRectangle(0, 0, 10, 10), null], device.Paths.Select(path => path.State.ClipBounds).ToArray());
        Assert.Equal(PdfClipKind.FormBoundingBox, Assert.Single(device.Clips).Kind);
    }

    /// <summary>
    ///     Proves that text shown in a clipping rendering mode clips to the union of its glyph boxes from the end of
    ///     the text object on.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_ClipTracking_TextClip_UnionOfGlyphBoxes()
    {
        // Arrange: two glyphs in rendering mode 7, then a path inside and a path outside the clip
        var world = NewWorld();

        // Act: run
        var device = world.Run("BT /F1 10 Tf 7 Tr 100 700 Td (ab) Tj ET 100 700 1 1 re f 0 0 1 1 re f");

        // Assert: the glyph boxes (5 wide, from −2 to +8 around the baseline) give the clip bounds
        Assert.Equal(new PdfRectangle(100, 698, 110, 708), device.Paths[0].State.ClipBounds);
        Assert.False(device.Paths[0].State.IsOutsideClip(new PdfRectangle(100, 700, 101, 701)));
        Assert.True(device.Paths[1].State.IsOutsideClip(new PdfRectangle(0, 0, 1, 1)));
    }

    /// <summary>
    ///     Opens the rich document used by the optional content tests: the standard groups, a shading, an image, and
    ///     forms with and without optional content.
    /// </summary>
    /// <param name="content">The page's content.</param>
    /// <returns>The opened document.</returns>
    private static PdfDocument OpenRich(string content) =>
        OptionalContentTestFile.Open(
            content,
            OptionalContentTestFile.StandardProperties,
            [
                .. OptionalContentTestFile.StandardObjects,
                "<< /ShadingType 2 /ColorSpace /DeviceGray /Coords [0 0 1 0] /Function << /FunctionType 2 /Domain [0 1] /N 1 >> >>",
            ],
            RichResources,
            more: builder =>
            {
                const string formEntries = "/Type /XObject /Subtype /Form /BBox [0 0 1000 1000] /Resources << /Font << /F1 5 0 R >> >>";
                const string formContent = "BT /F1 10 Tf 10 10 Td (f) Tj ET 0 0 5 5 re f";
                const string imageEntries = "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8";
                builder.Stream(13, imageEntries, [0]);
                builder.Stream(14, formEntries, PdfTestFileBuilder.Latin1(formContent));
                builder.Stream(15, formEntries + " /OC 11 0 R", PdfTestFileBuilder.Latin1(formContent));
                builder.Stream(16, imageEntries + " /OC 11 0 R", [0]);
                builder.Object(17, "<< /Type /OCMD /OCGs [11 0 R] >>");
            });

    /// <summary>
    ///     Runs the first page of a document into a recording device.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="options">The interpreter options, or null for the defaults.</param>
    /// <returns>The device with the recorded events.</returns>
    private static RecordingContentDevice Run(PdfDocument document, PdfInterpreterOptions? options = null)
    {
        var device = new RecordingContentDevice();
        new PdfContentInterpreter(device, options).Run(document.Pages[0], PdfMatrix.Identity, TestContext.Current.CancellationToken);
        return device;
    }

    /// <summary>
    ///     Creates an in-memory world with the test font as <c>/F1</c>.
    /// </summary>
    /// <returns>The world.</returns>
    private static ContentTestWorld NewWorld()
    {
        var world = new ContentTestWorld();
        world.AddResource("Font", "F1", ContentTestWorld.TestFont());
        return world;
    }
}
