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
            device.Operation(in operationEvent);
            device.ReportIssue(new PdfContentIssue(PdfContentIssueKind.UnknownOperator, "test", -1, 0));
            device.EndContent(in scopeEvent);
        });

        // Assert: nothing happened
        Assert.Null(exception);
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
            Code = 0x41,
            RenderingMode = state.TextRenderingMode,
            Location = location,
            State = state,
            MarkedContent = marked,
        };
        var path1 = new PdfPathEvent { Path = PdfPath.Empty, Fill = true, Location = location, State = state };
        var path2 = new PdfPathEvent { Path = PdfPath.Empty, Fill = true, Location = location, State = state };

        // Assert: the payload is carried; values compare by content
        Assert.Equal(2, glyph.CodeLength);
        Assert.True(glyph.IsInvisible);
        Assert.Same(marked, glyph.MarkedContent);
        Assert.Equal(4, glyph.Location.OperationIndex);
        Assert.Same(state, glyph.State);
        Assert.Equal(path1, path2);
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
