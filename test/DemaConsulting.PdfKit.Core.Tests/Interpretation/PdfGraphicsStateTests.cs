using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Interpretation;

/// <summary>
///     Unit tests for the PdfGraphicsState unit (PdfGraphicsState, PdfColorState, and PdfDashPattern).
/// </summary>
/// <remarks>
///     The records are created and changed directly; the expected initial values are those of ISO 32000-2 Tables 51
///     and 52. The object model is a documented dependency used as it is.
/// </remarks>
public class PdfGraphicsStateTests
{
    /// <summary>
    ///     Proves that the initial state has the values of ISO 32000-2 Tables 51 and 52.
    /// </summary>
    [Fact]
    public void PdfGraphicsState_Initial_StandardInitialValues()
    {
        // Arrange / Act: the initial state
        var state = PdfGraphicsState.Initial;

        // Assert: transformation, line style, color, text state, and transparency defaults
        Assert.Equal(PdfMatrix.Identity, state.Transform);
        Assert.Equal(1.0, state.LineWidth);
        Assert.Equal(PdfLineCap.Butt, state.LineCap);
        Assert.Equal(PdfLineJoin.Miter, state.LineJoin);
        Assert.Equal(10.0, state.MiterLimit);
        Assert.True(state.Dash.IsSolid);
        Assert.Equal("RelativeColorimetric", state.RenderingIntent.Value);
        Assert.Equal(1.0, state.Flatness);
        Assert.Equal("/DeviceGray 0", state.FillColor.ToString());
        Assert.Same(PdfColorState.Initial, state.StrokeColor);
        Assert.Equal(0.0, state.CharacterSpacing);
        Assert.Equal(0.0, state.WordSpacing);
        Assert.Equal(100.0, state.HorizontalScaling);
        Assert.Equal(0.0, state.Leading);
        Assert.Null(state.Font);
        Assert.Equal(0.0, state.FontSize);
        Assert.Null(state.FontResourceName);
        Assert.Equal(PdfTextRenderingMode.Fill, state.TextRenderingMode);
        Assert.Equal(0.0, state.TextRise);
        Assert.Equal(1.0, state.StrokeAlpha);
        Assert.Equal(1.0, state.FillAlpha);
        Assert.Equal(new PdfName("Normal"), state.BlendMode);
        Assert.Null(state.SoftMask);
        Assert.Null(state.SoftMaskInfo);
        Assert.False(state.AlphaIsShape);
        Assert.True(state.TextKnockout);
        Assert.False(state.StrokeAdjustment);
        Assert.False(state.StrokeOverprint);
        Assert.False(state.FillOverprint);
        Assert.Equal(0, state.OverprintMode);
        Assert.Null(state.LastExtGState);
        Assert.False(state.IsTextInvisible);
    }

    /// <summary>
    ///     Proves that changing a state creates a new instance, leaves the original unchanged, and shares the values
    ///     that did not change.
    /// </summary>
    [Fact]
    public void PdfGraphicsState_With_CopyOnWrite_OriginalUnchanged()
    {
        // Arrange: a state with a line width
        var original = PdfGraphicsState.Initial with { LineWidth = 2 };

        // Act: change the rendering mode and the transformation
        var changed = original with { TextRenderingMode = PdfTextRenderingMode.Invisible, Transform = PdfMatrix.Translation(5, 5) };

        // Assert: a new instance; the original keeps its values; unchanged colors are shared
        Assert.NotSame(original, changed);
        Assert.Equal(PdfTextRenderingMode.Fill, original.TextRenderingMode);
        Assert.Equal(PdfMatrix.Identity, original.Transform);
        Assert.True(changed.IsTextInvisible);
        Assert.Equal(2.0, changed.LineWidth);
        Assert.Same(original.FillColor, changed.FillColor);
    }

    /// <summary>
    ///     Proves that the state holds the graphics state parameter entries it tracks and the dictionary they came from.
    /// </summary>
    [Fact]
    public void PdfGraphicsState_ExtGStateFields_HeldAsGiven()
    {
        // Arrange: a parameter dictionary and a soft mask
        var parameters = new PdfDictionary { ["CA"] = new PdfReal(0.5) };
        var softMask = new PdfDictionary { ["S"] = new PdfName("Luminosity") };

        // Act: a state with every tracked transparency and overprint parameter set
        var state = PdfGraphicsState.Initial with
        {
            StrokeAlpha = 0.5,
            FillAlpha = 0.25,
            BlendMode = new PdfName("Multiply"),
            SoftMask = softMask,
            AlphaIsShape = true,
            TextKnockout = false,
            StrokeAdjustment = true,
            StrokeOverprint = true,
            FillOverprint = true,
            OverprintMode = 1,
            LastExtGState = parameters,
        };

        // Assert: every value is held as given, the dictionaries by identity
        Assert.Equal(0.5, state.StrokeAlpha);
        Assert.Equal(0.25, state.FillAlpha);
        Assert.Equal(new PdfName("Multiply"), state.BlendMode);
        Assert.Same(softMask, state.SoftMask);
        Assert.True(state.AlphaIsShape);
        Assert.False(state.TextKnockout);
        Assert.True(state.StrokeAdjustment);
        Assert.True(state.StrokeOverprint);
        Assert.True(state.FillOverprint);
        Assert.Equal(1, state.OverprintMode);
        Assert.Same(parameters, state.LastExtGState);
    }

    /// <summary>
    ///     Proves that a color state reports its pattern name and numeric values, and describes itself.
    /// </summary>
    [Fact]
    public void PdfColorState_Components_PatternNameAndValues()
    {
        // Arrange: a pattern color with underlying components, and a plain RGB color
        var pattern = new PdfColorState
        {
            ColorSpaceName = new PdfName("CS1"),
            ColorSpace = new PdfArray([new PdfName("Pattern"), new PdfName("DeviceRGB")]),
            Components = [new PdfReal(0.5), new PdfInteger(1), new PdfInteger(0), new PdfName("P1")],
        };
        var rgb = new PdfColorState
        {
            ColorSpaceName = new PdfName("DeviceRGB"),
            ColorSpace = new PdfName("DeviceRGB"),
            Components = [new PdfInteger(1), new PdfInteger(0), new PdfInteger(0)],
        };

        // Act / Assert: the trailing name is the pattern; the numbers are the values
        Assert.Equal("P1", pattern.PatternName?.Value);
        Assert.Equal([0.5, 1.0, 0.0], pattern.GetValues());
        Assert.Null(rgb.PatternName);
        Assert.Equal([1.0, 0.0, 0.0], rgb.GetValues());
        Assert.Equal("/DeviceRGB 1 0 0", rgb.ToString());
        Assert.Equal([0.0], PdfColorState.Initial.GetValues());
    }

    /// <summary>
    ///     Proves that a color state holds the resolved pattern object it is given, has none by default, and keeps it
    ///     out of the numeric values.
    /// </summary>
    [Fact]
    public void PdfColorState_Pattern_HeldAsGivenNullByDefault()
    {
        // Arrange: the resolved shading pattern, and the colors with and without it
        var shading = new PdfDictionary { ["PatternType"] = new PdfInteger(2) };
        var color = new PdfColorState
        {
            ColorSpaceName = new PdfName("Pattern"),
            ColorSpace = new PdfName("Pattern"),
            Components = [new PdfName("P1")],
            Pattern = shading,
        };
        var plain = PdfColorState.Initial;

        // Act: copy the color with other components
        var copy = color with { Components = [new PdfInteger(1), new PdfName("P2")] };

        // Assert: the pattern is held as given, absent by default, and carried by a copy until replaced
        Assert.Same(shading, color.Pattern);
        Assert.Equal("P1", color.PatternName?.Value);
        Assert.Null(plain.Pattern);
        Assert.Same(shading, copy.Pattern);
        Assert.Equal([1.0], copy.GetValues());
        Assert.Null((copy with { Pattern = null }).Pattern);
    }

    /// <summary>
    ///     Proves that a graphics state holds the typed soft mask it is given next to the raw one, has none by default,
    ///     and that the typed mask keeps its entries and transformation.
    /// </summary>
    [Fact]
    public void PdfGraphicsState_SoftMaskInfo_HeldAsGiven()
    {
        // Arrange: a soft-mask dictionary, its typed value with entries, and a transformation
        var dictionary = new PdfDictionary { ["S"] = new PdfName("Alpha") };
        var group = new PdfStream(new PdfDictionary(), Array.Empty<byte>());
        var transform = new PdfMatrix(0.5, 0, 0, 0.5, 10, 10);
        var mask = new PdfSoftMask(dictionary, transform)
        {
            Subtype = PdfSoftMaskSubtype.Alpha,
            Group = group,
            Backdrop = [1.0],
            TransferFunction = new PdfName("Identity"),
        };

        // Act: set both views, and copy the state with other values
        var state = PdfGraphicsState.Initial with { SoftMask = dictionary, SoftMaskInfo = mask };
        var copy = state with { LineWidth = 3 };

        // Assert: the state holds both as given, none by default, and the typed value its entries
        Assert.Same(dictionary, state.SoftMask);
        Assert.Same(mask, state.SoftMaskInfo);
        Assert.Same(dictionary, state.SoftMaskInfo.Dictionary);
        Assert.Null(PdfGraphicsState.Initial.SoftMaskInfo);
        Assert.Same(mask, copy.SoftMaskInfo);
        Assert.Equal(transform, mask.Transform);
        Assert.Equal((PdfSoftMaskSubtype.Alpha, 1), (mask.Subtype, mask.Backdrop.Count));
        Assert.Same(group, mask.Group);
        Assert.Equal(PdfSoftMaskSubtype.Unknown, new PdfSoftMask(dictionary, transform).Subtype);
    }

    /// <summary>
    ///     Proves that the shared initial color cannot be changed through its component list.
    /// </summary>
    [Fact]
    public void PdfColorState_Initial_Components_CannotBeMutated()
    {
        // Arrange: the shared initial color's component list, seen as a mutable list
        var list = Assert.IsType<IList<PdfObject>>(PdfColorState.Initial.Components, exactMatch: false);

        // Act / Assert: a write through the list is refused, so the initial color is unchanged
        Assert.Throws<NotSupportedException>(() => list[0] = new PdfInteger(1));
        Assert.Equal([0.0], PdfColorState.Initial.GetValues());
    }

    /// <summary>
    ///     Proves that dash patterns copy their lengths, compare by value, and describe themselves.
    /// </summary>
    [Fact]
    public void PdfDashPattern_Values_CopiedAndComparedByValue()
    {
        // Arrange: a pattern made from a list that changes afterwards
        var lengths = new List<double> { 3, 2 };
        var pattern = new PdfDashPattern(lengths, 1);
        lengths.Add(9);

        // Act / Assert: the lengths were copied; equal values are equal; solid is empty
        Assert.Equal([3.0, 2.0], pattern.Lengths);
        Assert.Equal(new PdfDashPattern([3, 2], 1), pattern);
        Assert.Equal(new PdfDashPattern([3, 2], 1).GetHashCode(), pattern.GetHashCode());
        Assert.NotEqual(new PdfDashPattern([3, 2], 0), pattern);
        Assert.False(pattern.IsSolid);
        Assert.True(PdfDashPattern.Solid.IsSolid);
        Assert.Equal("[3 2] 1", pattern.ToString());
        Assert.Throws<ArgumentNullException>(() => new PdfDashPattern(null!, 0));
    }

    /// <summary>
    ///     Proves that the initial state has no clip, that a box outside the clip bounds is reported outside, and that a
    ///     box that overlaps or only touches the bounds is not.
    /// </summary>
    [Fact]
    public void PdfGraphicsState_IsOutsideClip_BoundsOverlap_ConservativeAtEdges()
    {
        // Arrange: the unclipped state, and a state clipped to [0 0 100 100]
        var unclipped = PdfGraphicsState.Initial;
        var clipped = unclipped with { ClipBounds = new PdfRectangle(0, 0, 100, 100) };

        // Act / Assert: nothing is outside without a clip
        Assert.Null(unclipped.ClipBounds);
        Assert.False(unclipped.IsClipEmpty);
        Assert.False(unclipped.IsOutsideClip(new PdfRectangle(1000, 1000, 1001, 1001)));

        // Assert: inside, partly inside, touching each edge, and outside on each side
        Assert.False(clipped.IsOutsideClip(new PdfRectangle(10, 10, 20, 20)));
        Assert.False(clipped.IsOutsideClip(new PdfRectangle(90, 90, 110, 110)));
        Assert.False(clipped.IsOutsideClip(new PdfRectangle(100, 0, 110, 10)));
        Assert.False(clipped.IsOutsideClip(new PdfRectangle(-10, -10, 0, 0)));
        Assert.True(clipped.IsOutsideClip(new PdfRectangle(100.5, 0, 110, 10)));
        Assert.True(clipped.IsOutsideClip(new PdfRectangle(-10, 0, -0.5, 10)));
        Assert.True(clipped.IsOutsideClip(new PdfRectangle(0, 100.5, 10, 110)));
        Assert.True(clipped.IsOutsideClip(new PdfRectangle(0, -10, 10, -0.5)));
    }

    /// <summary>
    ///     Proves that an empty clip puts everything outside, whatever the bounds say.
    /// </summary>
    [Fact]
    public void PdfGraphicsState_IsOutsideClip_EmptyClip_EverythingOutside()
    {
        // Arrange: a state whose clip is empty
        var empty = PdfGraphicsState.Initial with { IsClipEmpty = true };

        // Act / Assert: even a box at the origin is outside
        Assert.True(empty.IsOutsideClip(new PdfRectangle(0, 0, 1, 1)));
    }
}
