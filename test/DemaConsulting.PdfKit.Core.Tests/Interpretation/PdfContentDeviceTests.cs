using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Interpretation;

/// <summary>
///     Unit tests for the PdfContentDevice unit: the device base class, the event values, and the scope, location, and
///     marked-content types the events carry.
/// </summary>
/// <remarks>
///     The base class is exercised through a subclass that overrides nothing; scopes and marked-content nodes are
///     created through their internal constructors so their chains can be checked without running content.
/// </remarks>
public class PdfContentDeviceTests
{
    /// <summary>
    ///     A device that overrides nothing, to exercise the default methods.
    /// </summary>
    private sealed class DefaultDevice : PdfContentDevice;

    /// <summary>
    ///     A device that exposes the protected stop request.
    /// </summary>
    private sealed class StoppableDevice : PdfContentDevice
    {
        /// <summary>
        ///     Asks the interpreter to stop the current run.
        /// </summary>
        public void Stop() => RequestStop();
    }

    /// <summary>
    ///     Proves that a device can request a stop, that the request is noted until the interpreter clears it when the
    ///     next run begins, and that a new device has none.
    /// </summary>
    [Fact]
    public void PdfContentDevice_RequestStop_NotedUntilCleared()
    {
        // Arrange: a device that has not asked to stop
        var device = new StoppableDevice();
        Assert.False(device.IsStopRequested);

        // Act: ask to stop, twice
        device.Stop();
        device.Stop();

        // Assert: the request is noted once, and the interpreter's clearing at the start of a run removes it
        Assert.True(device.IsStopRequested);
        device.ClearStopRequest();
        Assert.False(device.IsStopRequested);
    }

    /// <summary>
    ///     A device that keeps the image events it receives.
    /// </summary>
    private sealed class ImageCollector : PdfContentDevice
    {
        /// <summary>
        ///     Gets the image events, in painting order.
        /// </summary>
        public List<PdfImageEvent> Images { get; } = [];

        /// <summary>
        ///     Keeps the event.
        /// </summary>
        /// <param name="e">The event.</param>
        public override void PaintImage(in PdfImageEvent e) => Images.Add(e);
    }

    /// <summary>
    ///     Proves that an image event gives the typed model of the image it paints (color space, soft mask with its
    ///     matte, stencil mask, color-key mask, inline image through the content's color space resources), the same as
    ///     the extractor lists, and that every event of one image shares one description.
    /// </summary>
    [Fact]
    public void PdfContentDevice_ImageEvent_GetImage_TypedInfoOfPaintedImage()
    {
        // Arrange: an RGB image with a soft mask that has a matte, drawn twice; an indexed image with a stencil mask; an
        // image with a color-key mask; and an inline image naming a color space of the page resources
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im0 Do /Im1 Do /Im2 Do BI /W 1 /H 1 /BPC 8 /CS /Cs1 ID \0 EI",
            "/XObject << /Im0 5 0 R /Im1 7 0 R /Im2 9 0 R >> /ColorSpace << /Cs1 [/Indexed /DeviceRGB 1 <000000FFFFFF>] >>",
            objects: builder => builder
                .Stream(5, "/Type /XObject /Subtype /Image /Width 4 /Height 4 /ColorSpace /DeviceRGB /BitsPerComponent 8 /SMask 6 0 R", new byte[48])
                .Stream(6, "/Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceGray /BitsPerComponent 8 /Matte [0.5 0.25 0]", new byte[4])
                .Stream(7, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace [/Indexed /DeviceRGB 1 <000000FFFFFF>] /BitsPerComponent 8 /Mask 8 0 R", [0])
                .Stream(8, "/Type /XObject /Subtype /Image /Width 8 /Height 8 /ImageMask true", new byte[8])
                .Stream(9, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Mask [250 255 0 5 0 5]", [0, 0, 0]));
        var collector = new ImageCollector();

        // Act: run the page into the collector, and list the same images with the extractor
        new PdfContentInterpreter(collector).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);
        var listed = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var first = collector.Images[0].GetImage();

        // Assert: the typed members of the first image and its soft mask
        Assert.Equal(5, collector.Images.Count);
        Assert.Equal(PdfColorSpaceFamily.DeviceRgb, first.ColorSpace!.Family);
        Assert.Equal((4, 4, 8), (first.Width, first.Height, first.BitsPerComponent));
        Assert.Equal([0.5, 0.25, 0], first.SoftMaskImage!.Matte);
        Assert.Null(first.StencilMaskImage);
        Assert.Null(first.ColorKeyMask);
        Assert.False(first.IsDrawn);

        // Assert: the stencil mask, the color-key mask, and the inline image's color space from the page resources
        Assert.True(collector.Images[2].GetImage().StencilMaskImage!.IsImageMask);
        Assert.Equal(PdfColorSpaceFamily.Indexed, collector.Images[2].GetImage().ColorSpace!.Family);
        Assert.Equal([250, 255, 0, 5, 0, 5], collector.Images[3].GetImage().ColorKeyMask);
        Assert.Equal(PdfColorSpaceFamily.Indexed, collector.Images[4].GetImage().ColorSpace!.Family);

        // Assert: one description for every event of the same image, and the same values as the extractor lists
        Assert.Same(first, collector.Images[1].GetImage());
        for (var index = 0; index < collector.Images.Count; index++)
        {
            var image = collector.Images[index].GetImage();
            Assert.Equal(listed[index].ColorSpace?.Family, image.ColorSpace?.Family);
            Assert.Equal(listed[index].SoftMaskImage?.Matte, image.SoftMaskImage?.Matte);
            Assert.Equal(listed[index].StencilMaskImage?.Width, image.StencilMaskImage?.Width);
            Assert.Equal(listed[index].ColorKeyMask, image.ColorKeyMask);
        }
    }

    /// <summary>
    ///     Proves that an image event that no interpreter made still describes the direct entries of its dictionary,
    ///     and that its visible fraction follows the clip and the crop box it is given.
    /// </summary>
    [Fact]
    public void PdfContentDevice_ImageEvent_DetachedEvent_DescribesDirectEntriesAndVisibleFraction()
    {
        // Arrange: an event with a direct dictionary, bounds of 10 by 10, and a clip over its left half
        var dictionary = new PdfDictionary
        {
            ["Width"] = new PdfInteger(2),
            ["Height"] = new PdfInteger(3),
            ["ColorSpace"] = new PdfName("DeviceGray"),
            ["BitsPerComponent"] = new PdfInteger(8),
        };
        var state = PdfGraphicsState.Initial with { ClipBounds = new PdfRectangle(0, 0, 5, 10) };
        var image = new PdfImageEvent
        {
            Dictionary = dictionary,
            State = state,
            Quad = PdfQuadrilateral.FromRectangle(new PdfRectangle(0, 0, 10, 10), PdfMatrix.Identity),
        };

        // Act: describe it, and ask for the visible fraction with two crop boxes
        var described = image.GetImage();
        var half = image.GetVisibleFraction(new PdfRectangle(0, 0, 612, 792));
        var quarter = image.GetVisibleFraction(new PdfRectangle(0, 0, 612, 5));

        // Assert: the direct entries are read, and the fraction is the visible area over the area
        Assert.Equal((2, 3, 8), (described.Width, described.Height, described.BitsPerComponent));
        Assert.Equal(PdfColorSpaceFamily.DeviceGray, described.ColorSpace!.Family);
        Assert.Same(dictionary, described.Dictionary);
        Assert.Equal(0.5, half, 9);
        Assert.Equal(0.25, quarter, 9);
    }

    /// <summary>
    ///     Proves that every method of the base class does nothing by default, so a device overrides only what it needs.
    /// </summary>
    [Fact]
    public void PdfContentDevice_DefaultMethods_DoNothing()
    {
        // Arrange: a device without overrides and one event of each kind
        PdfContentDevice device = new DefaultDevice();
        var scope = new PdfContentScope(PdfContentScopeKind.Operations, null, -1, null, null, null);
        var state = PdfGraphicsState.Initial;
        var location = new PdfContentLocation(scope, 0);
        var scopeEvent = new PdfContentScopeEvent { Scope = scope, State = state, Location = location };
        var glyphEvent = new PdfGlyphEvent { Font = PdfDocumentFont.Fallback, State = state, Location = location };
        var pathEvent = new PdfPathEvent { Path = PdfPath.Empty, State = state };
        var clipEvent = new PdfClipEvent { Path = PdfPath.Empty, State = state };
        var imageEvent = new PdfImageEvent { Dictionary = [], State = state };
        var shadingEvent = new PdfShadingEvent { Shading = new PdfDictionary(), ResourceName = new PdfName("Sh1"), State = state };
        var markedEvent = new PdfMarkedContentEvent { Tag = new PdfName("P"), State = state };
        var operationEvent = new PdfOperationEvent { Operation = new PdfContentOperation("q"), State = state };

        // Act: call every method
        var exception = Record.Exception(() =>
        {
            device.BeginContent(in scopeEvent);
            device.ShowGlyph(in glyphEvent);
            device.PaintPath(in pathEvent);
            device.Clip(in clipEvent);
            device.PaintImage(in imageEvent);
            device.PaintShading(in shadingEvent);
            device.BeginMarkedContent(in markedEvent);
            device.MarkPoint(in markedEvent);
            device.EndMarkedContent(in markedEvent);
            device.BeforeOperation(in operationEvent);
            device.AfterOperation(in operationEvent);
            device.ReportIssue(new PdfContentIssue(PdfContentIssueKind.UnknownOperator, "test", -1, 0));
            device.EndContent(in scopeEvent);
        });

        // Assert: nothing happened
        Assert.Null(exception);
    }

    /// <summary>
    ///     Proves that the state events do nothing by default and carry what they are given: no store or apply, the
    ///     operator as the cause, and the location, state, and marked content.
    /// </summary>
    [Fact]
    public void PdfContentDevice_DefaultStateEvents_DoNothing()
    {
        // Arrange: a device without overrides and state events
        PdfContentDevice device = new DefaultDevice();
        var scope = new PdfContentScope(PdfContentScopeKind.Operations, null, -1, null, null, null);
        var location = new PdfContentLocation(scope, 3);
        var state = PdfGraphicsState.Initial with { LineWidth = 2 };
        var marked = new PdfMarkedContent(new PdfName("Span"), null, null, null, location);
        var plain = new PdfStateEvent { State = state };
        var full = new PdfStateEvent
        {
            State = state,
            Depth = 5,
            IsStored = true,
            IsApplied = true,
            Cause = PdfStateEventCause.FrameEnd,
            Location = location,
            MarkedContent = marked,
        };

        // Act: call both methods
        var exception = Record.Exception(() =>
        {
            device.SaveState(in plain);
            device.RestoreState(in full);
        });

        // Assert: nothing happened; the event is not stored or applied by default and holds what it was given
        Assert.Null(exception);
        Assert.False(plain.IsStored || plain.IsApplied);
        Assert.Equal((0, PdfStateEventCause.Operator), (plain.Depth, plain.Cause));
        Assert.Equal((5, true, true, PdfStateEventCause.FrameEnd, 3), (full.Depth, full.IsStored, full.IsApplied, full.Cause, full.Location.OperationIndex));
        Assert.Same(state, full.State);
        Assert.Same(marked, full.MarkedContent);
        Assert.Equal(0, (int)PdfStateEventCause.Operator);
        Assert.Equal(1, (int)PdfStateEventCause.FrameEnd);
    }

    /// <summary>
    ///     Proves that a clip event has no glyphs unless it is given them, and then holds that very list.
    /// </summary>
    [Fact]
    public void PdfContentDevice_ClipEventGlyphs_NullByDefaultHeldAsGiven()
    {
        // Arrange: a glyph list
        var glyphs = new[] { new PdfGlyphEvent { Font = PdfDocumentFont.Fallback, State = PdfGraphicsState.Initial, CharacterCode = 65 } };

        // Act: create a clip event without and with glyphs
        var without = new PdfClipEvent { Path = PdfPath.Empty, State = PdfGraphicsState.Initial };
        var with = new PdfClipEvent { Path = PdfPath.Empty, State = PdfGraphicsState.Initial, Kind = PdfClipKind.Text, Glyphs = glyphs };

        // Assert: none by default; the given list otherwise
        Assert.Null(without.Glyphs);
        Assert.Same(glyphs, with.Glyphs);
    }

    /// <summary>
    ///     Proves that the optional content flag of every event is false unless set, and that the clipped-out members
    ///     of the glyph and image events follow the clip of their state.
    /// </summary>
    [Fact]
    public void PdfContentDevice_Events_OptionalContentAndClipFlags_DefaultsAndClippedOut()
    {
        // Arrange: events in the unclipped state, and a glyph and image outside a clipped state
        var state = PdfGraphicsState.Initial;
        var clipped = state with { ClipBounds = new PdfRectangle(0, 0, 10, 10) };
        var outside = new PdfRectangle(100, 100, 105, 110);

        // Act: create the events
        var glyph = new PdfGlyphEvent { Font = PdfDocumentFont.Fallback, State = state, Bounds = outside };
        var clippedGlyph = glyph with { State = clipped, IsOptionalContentHidden = true };
        var image = new PdfImageEvent { Dictionary = [], State = state, Quad = PdfQuadrilateral.FromRectangle(outside, PdfMatrix.Identity) };
        var clippedImage = image with { State = clipped };

        // Assert: nothing is hidden or clipped by default, and the flags follow what was set
        Assert.False(glyph.IsOptionalContentHidden);
        Assert.False(glyph.IsClippedOut);
        Assert.True(clippedGlyph.IsOptionalContentHidden);
        Assert.True(clippedGlyph.IsClippedOut);
        Assert.False(image.IsOptionalContentHidden);
        Assert.False(image.IsClippedOut);
        Assert.True(clippedImage.IsClippedOut);
        Assert.False(new PdfPathEvent { Path = PdfPath.Empty, State = state }.IsOptionalContentHidden);
        Assert.False(new PdfShadingEvent { Shading = new PdfDictionary(), ResourceName = new PdfName("Sh1"), State = state }.IsOptionalContentHidden);
        Assert.False(new PdfClipEvent { Path = PdfPath.Empty, State = state }.IsOptionalContentHidden);
    }

    /// <summary>
    ///     Proves that events are values with value equality that carry their payload, location, state, and marked
    ///     content, and that the glyph event derives its code length and visibility.
    /// </summary>
    [Fact]
    public void PdfContentDevice_Events_CarryPayloadLocationStateAndMarkedContent()
    {
        // Arrange: a location, a state, and a marked-content node
        var scope = new PdfContentScope(PdfContentScopeKind.Operations, null, -1, null, null, null);
        var location = new PdfContentLocation(scope, 4);
        var state = PdfGraphicsState.Initial with { TextRenderingMode = PdfTextRenderingMode.Invisible };
        var marked = new PdfMarkedContent(new PdfName("Span"), null, null, null, location);

        // Act: a glyph event with a two-byte code, and two equal path events
        var glyph = new PdfGlyphEvent
        {
            Font = PdfDocumentFont.Fallback,
            Bytes = new byte[] { 0x00, 0x41 },
            CharacterCode = 0x41,
            RenderingMode = state.TextRenderingMode,
            Location = location,
            State = state,
            MarkedContent = marked,
        };
        var path1 = new PdfPathEvent { Path = PdfPath.Empty, IsFilled = true, Location = location, State = state };
        var path2 = new PdfPathEvent { Path = PdfPath.Empty, IsFilled = true, Location = location, State = state };

        // Assert: the payload is carried; values compare by content
        Assert.Equal(2, glyph.CodeLength);
        Assert.True(glyph.IsInvisible);
        Assert.Same(marked, glyph.MarkedContent);
        Assert.Equal(4, glyph.Location.OperationIndex);
        Assert.Same(state, glyph.State);
        Assert.Equal(path1, path2);
    }

    /// <summary>
    ///     Creates a Type 3 font with one glyph, <c>a</c> (code 97), which draws nothing.
    /// </summary>
    /// <param name="world">The world that stores the glyph procedure.</param>
    /// <param name="resources">The font's own <c>/Resources</c>, or null for none.</param>
    /// <returns>The font dictionary.</returns>
    private static PdfDictionary Type3Font(ContentTestWorld world, PdfDictionary? resources)
    {
        var procedure = world.Add(ContentTestWorld.Stream("<< >>", "500 0 d0"));
        var font = ContentTestWorld.Dictionary(
            "<< /Type /Font /Subtype /Type3 /FontMatrix [0.001 0 0 0.001 0 0] /FontBBox [0 0 500 500] " +
            $"/CharProcs << /a {procedure.Id.Number} 0 R >> /Encoding << /Type /Encoding /Differences [97 /a] >> " +
            "/FirstChar 97 /LastChar 97 /Widths [500] >>");
        if (resources is not null)
        {
            font[PdfNames.Resources] = resources;
        }

        return font;
    }

    /// <summary>
    ///     Proves that the scope of every piece of content holds its effective resources: the resources argument for an
    ///     operation list, a form's own resources else the invoking content's, and a Type 3 font's resources else the
    ///     invoking content's.
    /// </summary>
    [Fact]
    public void PdfContentScope_Resources_PageFormType3Operations_EffectiveWithInheritance()
    {
        // Arrange: forms with and without their own resources, and Type 3 fonts with and without their own resources
        var world = new ContentTestWorld();
        var formResources = new PdfDictionary();
        world.AddResource(formResources, "ColorSpace", "CS1", new PdfName("DeviceRGB"));
        var fontResources = new PdfDictionary();
        world.AddResource(fontResources, "ColorSpace", "CS2", new PdfName("DeviceCMYK"));
        var own = ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", string.Empty);
        own.Dictionary[PdfNames.Resources] = formResources;
        world.AddResource("XObject", "Own", own);
        world.AddResource("XObject", "Inherit", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", string.Empty));
        world.AddResource("Font", "T3Own", Type3Font(world, fontResources));
        world.AddResource("Font", "T3Inherit", Type3Font(world, null));

        // Act: draw both forms and show a glyph of both fonts
        var device = world.Run("/Own Do /Inherit Do BT /T3Own 10 Tf (a) Tj /T3Inherit 10 Tf (a) Tj ET");

        // Assert: five scopes: the operation list, the two forms, and the two glyph procedures
        var scopes = device.ContentBegun.Select(begun => begun.Scope).ToList();
        Assert.Equal(
            [PdfContentScopeKind.Operations, PdfContentScopeKind.Form, PdfContentScopeKind.Form, PdfContentScopeKind.Type3Glyph, PdfContentScopeKind.Type3Glyph],
            scopes.Select(scope => scope.Kind));

        // Assert: the root has the resources argument; every scope resolves through the document
        Assert.Same(world.Resources, scopes[0].Resources);
        Assert.All(scopes, scope => Assert.Same(world.Resolver, scope.Resolver));

        // Assert: a form's own resources win, else the invoking content's; likewise for Type 3 fonts
        Assert.Same(formResources, scopes[1].Resources);
        Assert.Same(world.Resources, scopes[2].Resources);
        Assert.Same(fontResources, scopes[3].Resources);
        Assert.Same(world.Resources, scopes[4].Resources);
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that a page scope holds the page's resources and its document as the resolver, and that a form run on
    ///     its own holds its own resources, or none when it has none.
    /// </summary>
    [Fact]
    public void PdfContentScope_Resources_PageAndRunFormRoots_PageOrFormResources()
    {
        // Arrange: a page, a form with resources, and a form without
        using var document = PdfDocument.Create();
        var page = document.AddPage(new PdfRectangle(0, 0, 100, 100));
        var world = new ContentTestWorld();
        var formResources = new PdfDictionary();
        world.AddResource(formResources, "ColorSpace", "CS1", new PdfName("DeviceRGB"));
        var withResources = ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", string.Empty);
        withResources.Dictionary[PdfNames.Resources] = formResources;
        var without = ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", string.Empty);
        var pageDevice = new RecordingContentDevice();
        var formDevice = new RecordingContentDevice();
        var bareDevice = new RecordingContentDevice();

        // Act: run the page, then each form on its own
        new PdfContentInterpreter(pageDevice).Run(page, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        new PdfContentInterpreter(formDevice).RunForm(withResources, world.Resolver, PdfMatrix.Identity, cancellationToken: TestContext.Current.CancellationToken);
        new PdfContentInterpreter(bareDevice).RunForm(without, world.Resolver, PdfMatrix.Identity, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the page's resources and document; the form's own resources; none for the bare form
        var pageScope = pageDevice.ContentBegun[0].Scope;
        Assert.Same(page.Resources, pageScope.Resources);
        Assert.Same(page.Resolver, pageScope.Resolver);
        var formScope = formDevice.ContentBegun[0].Scope;
        Assert.Same(formResources, formScope.Resources);
        Assert.Same(world.Resolver, formScope.Resolver);
        Assert.Equal(new PdfName("DeviceRGB"), formScope.GetResource("ColorSpace", new PdfName("CS1")));
        Assert.Null(bareDevice.ContentBegun[0].Scope.Resources);
    }

    /// <summary>
    ///     Proves that a form run on its own without resources uses the inherited resources it is given, that the form's
    ///     own resources win over them, and that a resource named by the form's content is found through them.
    /// </summary>
    [Fact]
    public void PdfContentScope_Resources_RunFormInheritedResources_UsedOnlyWhenFormHasNone()
    {
        // Arrange: the invoking content's resources with a color space, a form that uses it, and a form with its own
        var world = new ContentTestWorld();
        var inherited = new PdfDictionary();
        world.AddResource(inherited, "ColorSpace", "CS1", new PdfName("DeviceRGB"));
        var ownResources = new PdfDictionary();
        world.AddResource(ownResources, "ColorSpace", "CS1", new PdfName("DeviceGray"));
        var bare = ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", "/CS1 cs");
        var withOwn = ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", string.Empty);
        withOwn.Dictionary[PdfNames.Resources] = ownResources;
        var bareDevice = new RecordingContentDevice();
        var ownDevice = new RecordingContentDevice();
        var noneDevice = new RecordingContentDevice();

        // Act: run each form with the inherited resources, and the bare form without
        new PdfContentInterpreter(bareDevice).RunForm(bare, world.Resolver, inheritedResources: inherited, cancellationToken: TestContext.Current.CancellationToken);
        new PdfContentInterpreter(ownDevice).RunForm(withOwn, world.Resolver, inheritedResources: inherited, cancellationToken: TestContext.Current.CancellationToken);
        new PdfContentInterpreter(noneDevice).RunForm(bare, world.Resolver, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the bare form takes the inherited resources and finds the color space; the other form keeps its own;
        // without inherited resources the name is not found
        var bareScope = bareDevice.ContentBegun[0].Scope;
        Assert.Same(inherited, bareScope.Resources);
        Assert.Equal(new PdfName("DeviceRGB"), bareScope.GetResource("ColorSpace", new PdfName("CS1")));
        Assert.Same(ownResources, ownDevice.ContentBegun[0].Scope.Resources);
        Assert.Null(noneDevice.ContentBegun[0].Scope.Resources);
        Assert.Empty(bareDevice.Issues);
        Assert.NotEmpty(noneDevice.Issues);
    }

    /// <summary>
    ///     Proves that <see cref="PdfContentScope.GetResource"/> returns the resolved resource, and null — without an
    ///     issue or an exception — for a missing category, a missing name, an unreadable entry, and a scope without
    ///     resources.
    /// </summary>
    [Fact]
    public void PdfContentScope_GetResource_FoundMissingUnreadable_ReturnsObjectOrNull()
    {
        // Arrange: a pattern resource, and a font entry that is a reference to itself (unreadable)
        var world = new ContentTestWorld();
        var pattern = ContentTestWorld.Dictionary("<< /PatternType 2 >>");
        world.AddResource("Pattern", "P1", pattern);
        var loop = new PdfObjectId(900, 0);
        world.Resolver.Add(900, new PdfReference(loop));
        world.Resources["Font"] = new PdfDictionary { ["Loop"] = new PdfReference(loop) };
        var device = world.Run("0 0 m");
        var scope = device.ContentBegun[0].Scope;
        var noResources = new PdfContentScope(PdfContentScopeKind.Operations, null, -1, null, null, null);

        // Act / Assert: the resolved resource
        Assert.Same(pattern, scope.GetResource("Pattern", new PdfName("P1")));

        // Assert: missing name, missing category, and an unreadable entry are null, without an exception or an issue
        Assert.Null(scope.GetResource("Pattern", new PdfName("P9")));
        Assert.Null(scope.GetResource("Shading", new PdfName("P1")));
        Assert.Null(scope.GetResource("Font", new PdfName("Loop")));
        Assert.Empty(device.Issues);

        // Assert: a scope without resources or a document finds nothing
        Assert.Null(noResources.Resources);
        Assert.NotNull(noResources.Resolver);
        Assert.Null(noResources.GetResource("Pattern", new PdfName("P1")));
    }

    /// <summary>
    ///     Proves that <see cref="PdfContentScope.GetResource"/> rejects null arguments.
    /// </summary>
    [Fact]
    public void PdfContentScope_GetResource_NullArguments_ThrowsArgumentNullException()
    {
        // Arrange: a scope
        var scope = new PdfContentScope(PdfContentScopeKind.Operations, null, -1, null, null, null);

        // Act / Assert: each null argument is rejected
        Assert.Throws<ArgumentNullException>(() => scope.GetResource(null!, new PdfName("P1")));
        Assert.Throws<ArgumentNullException>(() => scope.GetResource("Pattern", null!));
    }

    /// <summary>
    ///     Proves that a scope is not a transparency group unless it is made one, with no flags and no group color
    ///     space, and that a scope event has no invoking state unless it is given one.
    /// </summary>
    [Fact]
    public void PdfContentScope_GroupProperties_NotAGroupByDefaultInvokingStateHeld()
    {
        // Arrange: a plain scope, one made a group, and the events of both
        var plain = new PdfContentScope(PdfContentScopeKind.Form, null, -1, null, null, null);
        var colorSpace = new PdfName("DeviceRGB");
        var group = new PdfContentScope(PdfContentScopeKind.Form, null, -1, null, null, null)
        {
            IsTransparencyGroup = true,
            IsIsolated = true,
            IsKnockout = true,
            RawGroupColorSpace = colorSpace,
        };
        var invoking = PdfGraphicsState.Initial with { FillAlpha = 0.5 };

        // Act: create the events
        var withoutInvoking = new PdfContentScopeEvent { Scope = plain, State = PdfGraphicsState.Initial };
        var withInvoking = new PdfContentScopeEvent { Scope = group, State = PdfGraphicsState.Initial, InvokingState = invoking };

        // Assert: a plain scope is not a group and has no group entries; a group scope holds what it was given
        Assert.False(plain.IsTransparencyGroup || plain.IsIsolated || plain.IsKnockout);
        Assert.Null(plain.RawGroupColorSpace);
        Assert.True(group.IsTransparencyGroup && group.IsIsolated && group.IsKnockout);
        Assert.Same(colorSpace, group.RawGroupColorSpace);

        // Assert: the invoking state is absent by default and held as given
        Assert.Null(withoutInvoking.InvokingState);
        Assert.Same(invoking, withInvoking.InvokingState);
    }

    /// <summary>
    ///     Proves that a scope chain gives the invoking operation indexes from the root, its depth, and a description,
    ///     and that a location appends its operation index.
    /// </summary>
    [Fact]
    public void PdfContentScope_GetPath_InvokingIndexesFromRoot()
    {
        // Arrange: a page, a form drawn by its operation 12, and a form drawn by the first form's operation 3
        var form1Stream = new PdfStream([], ReadOnlyMemory<byte>.Empty);
        var form2Stream = new PdfStream([], ReadOnlyMemory<byte>.Empty);
        var page = new PdfContentScope(PdfContentScopeKind.Page, null, 7, null, new PdfObjectId(3, 0), null);
        var form1 = new PdfContentScope(PdfContentScopeKind.Form, page, 12, new PdfName("Fm1"), new PdfObjectId(9, 0), form1Stream);
        var form2 = new PdfContentScope(PdfContentScopeKind.Form, form1, 3, new PdfName("Fm2"), null, form2Stream);

        // Act: the paths and locations
        var location = new PdfContentLocation(form2, 5);
        var scopeLocation = new PdfContentLocation(form2, -1);

        // Assert: the root ignores its invoking index; each level adds one index
        Assert.Equal(-1, page.InvokingOperationIndex);
        Assert.Empty(page.GetPath());
        Assert.Equal([12], form1.GetPath());
        Assert.Equal([12, 3], form2.GetPath());
        Assert.Equal(2, form2.Depth);
        Assert.Same(form1, form2.Parent);
        Assert.Equal([12, 3, 5], location.GetPath());
        Assert.Equal([12, 3], scopeLocation.GetPath());
        Assert.Equal([0], default(PdfContentLocation).GetPath());
        Assert.Equal("Page > Form /Fm1 @12 > Form /Fm2 @3", form2.ToString());
        Assert.Equal("Page > Form /Fm1 @12 > Form /Fm2 @3 #5", location.ToString());

        // Assert: the chain knows which streams are running, by identity or object identifier, and counts kinds
        Assert.True(form2.IsRunning(form1Stream, null));
        Assert.True(form2.IsRunning(new PdfStream([], ReadOnlyMemory<byte>.Empty), new PdfObjectId(9, 0)));
        Assert.False(form1.IsRunning(form2Stream, null));
        Assert.Equal(2, form2.Count(PdfContentScopeKind.Form));
        Assert.Equal(0, form2.Count(PdfContentScopeKind.Type3Glyph));
    }

    /// <summary>
    ///     Proves that marked-content nodes read their MCID, find the nearest enclosing MCID, and count their depth.
    /// </summary>
    [Fact]
    public void PdfMarkedContent_Nesting_NearestMcidAndDepth()
    {
        // Arrange: /P with MCID 3, inside it /Span without MCID, inside that /Artifact with an MCID that is not an integer
        var scope = new PdfContentScope(PdfContentScopeKind.Operations, null, -1, null, null, null);
        var paragraph = new PdfMarkedContent(
            new PdfName("P"),
            new PdfDictionary { ["MCID"] = new PdfInteger(3) },
            null,
            null,
            new PdfContentLocation(scope, 0));
        var span = new PdfMarkedContent(new PdfName("Span"), null, new PdfName("MC0"), paragraph, new PdfContentLocation(scope, 1));
        var artifact = new PdfMarkedContent(
            new PdfName("Artifact"),
            new PdfDictionary { ["MCID"] = new PdfName("x") },
            null,
            span,
            new PdfContentLocation(scope, 2));

        // Act / Assert: own MCIDs, nearest MCIDs, depths, and the description
        Assert.Equal(3, paragraph.Mcid);
        Assert.Null(span.Mcid);
        Assert.Equal(3, span.NearestMcid);
        Assert.Null(artifact.Mcid);
        Assert.Equal(3, artifact.NearestMcid);
        Assert.Equal(3, artifact.Depth);
        Assert.Equal("MC0", span.PropertiesName?.Value);
        Assert.Equal(1, span.Location.OperationIndex);
        Assert.Equal("/P /Span /Artifact", artifact.ToString());
    }
}
