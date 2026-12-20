using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests of the blend mode arithmetic of the PdfTextExtractor unit (<see cref="BlendModes"/>): the formulas of
///     the sixteen modes of ISO 32000-2 §11.3.5 at known points, the helper functions of the non-separable modes, the
///     composite with a constant alpha, and the resolution of the value of a <c>/BM</c> entry.
/// </summary>
public class BlendModesTests
{
    /// <summary>
    ///     The precision, in decimal places, of the comparisons of channels.
    /// </summary>
    private const int Precision = 5;

    /// <summary>
    ///     Proves the formula of every separable mode for one channel at known points, including the edges of
    ///     ColorDodge and ColorBurn and both branches of HardLight, Overlay, and SoftLight.
    /// </summary>
    /// <param name="mode">The blend mode.</param>
    /// <param name="backdrop">The backdrop channel.</param>
    /// <param name="source">The source channel.</param>
    /// <param name="expected">The expected blended channel.</param>
    [Theory]
    [InlineData(PdfBlendMode.Normal, 0.5, 0.4, 0.4)]
    [InlineData(PdfBlendMode.Multiply, 0.5, 0.4, 0.2)]
    [InlineData(PdfBlendMode.Multiply, 1.0, 0.4, 0.4)]
    [InlineData(PdfBlendMode.Screen, 0.5, 0.4, 0.7)]
    [InlineData(PdfBlendMode.Screen, 0.0, 0.4, 0.4)]
    [InlineData(PdfBlendMode.Overlay, 0.25, 0.6, 0.3)]
    [InlineData(PdfBlendMode.Overlay, 0.75, 0.6, 0.8)]
    [InlineData(PdfBlendMode.Darken, 0.3, 0.6, 0.3)]
    [InlineData(PdfBlendMode.Lighten, 0.3, 0.6, 0.6)]
    [InlineData(PdfBlendMode.ColorDodge, 0.5, 0.25, 0.666667)]
    [InlineData(PdfBlendMode.ColorDodge, 0.0, 1.0, 0.0)]
    [InlineData(PdfBlendMode.ColorDodge, 0.5, 1.0, 1.0)]
    [InlineData(PdfBlendMode.ColorDodge, 0.8, 0.5, 1.0)]
    [InlineData(PdfBlendMode.ColorBurn, 0.5, 0.25, 0.0)]
    [InlineData(PdfBlendMode.ColorBurn, 0.75, 0.5, 0.5)]
    [InlineData(PdfBlendMode.ColorBurn, 1.0, 0.0, 1.0)]
    [InlineData(PdfBlendMode.ColorBurn, 0.5, 0.0, 0.0)]
    [InlineData(PdfBlendMode.HardLight, 0.5, 0.25, 0.25)]
    [InlineData(PdfBlendMode.HardLight, 0.5, 0.75, 0.75)]
    [InlineData(PdfBlendMode.SoftLight, 0.5, 0.25, 0.375)]
    [InlineData(PdfBlendMode.SoftLight, 0.16, 0.75, 0.279168)]
    [InlineData(PdfBlendMode.SoftLight, 0.64, 0.75, 0.72)]
    [InlineData(PdfBlendMode.Difference, 0.3, 0.8, 0.5)]
    [InlineData(PdfBlendMode.Difference, 0.8, 0.3, 0.5)]
    [InlineData(PdfBlendMode.Exclusion, 0.5, 0.4, 0.5)]
    [InlineData(PdfBlendMode.Exclusion, 0.2, 0.6, 0.56)]
    public void BlendModes_BlendChannel_SeparableModes_FollowTheStandard(PdfBlendMode mode, double backdrop, double source, double expected) =>
        Assert.Equal(expected, BlendModes.BlendChannel(mode, backdrop, source), Precision);

    /// <summary>
    ///     Proves the helper functions of the non-separable modes: luminosity, saturation, SetSat, SetLum, and ClipColor
    ///     for a color below the gamut, above it, and inside it.
    /// </summary>
    [Fact]
    public void BlendModes_NonSeparableHelpers_FollowTheStandard()
    {
        // Act: the helpers at known points
        var lum = BlendModes.Lum((1, 0, 0));
        var sat = BlendModes.Sat((0.2, 0.5, 0.8));
        var setSat = BlendModes.SetSat((0.2, 0.5, 0.8), 0.3);
        var setSatGray = BlendModes.SetSat((0.5, 0.5, 0.5), 0.3);
        var setLum = BlendModes.SetLum((0, 0.15, 0.3), 0.5);
        var below = BlendModes.ClipColor((-0.2, 0.5, 0.9));
        var above = BlendModes.ClipColor((0.5, 0.9, 1.3));
        var inside = BlendModes.ClipColor((0.2, 0.5, 0.8));

        // Assert: the values of the standard
        Assert.Equal(0.3, lum, Precision);
        Assert.Equal(0.6, sat, Precision);
        AssertColor((0, 0.15, 0.3), setSat);
        AssertColor((0, 0, 0), setSatGray);
        AssertColor((0.3785, 0.5285, 0.6785), setLum);
        AssertColor((0, 0.437827, 0.688014), below);
        AssertColor((0.704202, 0.852102, 1.0), above);
        AssertColor((0.2, 0.5, 0.8), inside);
    }

    /// <summary>
    ///     Proves the four non-separable modes on a known pair of colors: Hue, Saturation, Color, and Luminosity.
    /// </summary>
    [Fact]
    public void BlendModes_Blend_NonSeparableModes_FollowTheStandard()
    {
        // Arrange: a bluish backdrop (luminosity 0.443, saturation 0.6) and a red source (luminosity 0.3, saturation 1)
        (double Red, double Green, double Blue) backdrop = (0.2, 0.5, 0.8);
        (double Red, double Green, double Blue) source = (1, 0, 0);

        // Act / Assert: the values of the standard
        AssertColor((0.863, 0.263, 0.263), BlendModes.Blend(PdfBlendMode.Hue, backdrop, source));
        AssertColor((0.063866, 0.531933, 1.0), BlendModes.Blend(PdfBlendMode.Saturation, backdrop, source));
        AssertColor((1.0, 0.204286, 0.204286), BlendModes.Blend(PdfBlendMode.Color, backdrop, source));
        AssertColor((0.057, 0.357, 0.657), BlendModes.Blend(PdfBlendMode.Luminosity, backdrop, source));
    }

    /// <summary>
    ///     Proves that every mode is defined for the corners of the color cube (no division by zero, every channel from
    ///     0 to 1), and that Normal gives the source.
    /// </summary>
    [Fact]
    public void BlendModes_Blend_EveryModeAtTheCorners_StaysInGamut()
    {
        // Arrange: the eight corners of the color cube
        var corners = Enumerable.Range(0, 8).Select(index => ((double)(index & 1), (double)((index >> 1) & 1), (double)((index >> 2) & 1))).ToArray();

        // Act / Assert: every mode over every pair gives a color in the gamut
        foreach (var mode in Enum.GetValues<PdfBlendMode>())
        {
            foreach (var backdrop in corners)
            {
                foreach (var source in corners)
                {
                    var (red, green, blue) = BlendModes.Blend(mode, backdrop, source);
                    Assert.All([red, green, blue], channel => Assert.InRange(channel, -1e-9, 1 + 1e-9));
                }
            }
        }

        AssertColor((0.1, 0.2, 0.3), BlendModes.Blend(PdfBlendMode.Normal, (0.9, 0.8, 0.7), (0.1, 0.2, 0.3)));
    }

    /// <summary>
    ///     Proves the composite with a constant alpha: <c>(1 − α) × backdrop + α × B</c>, and that Normal gives the
    ///     same result as the ordinary alpha composite of a resolved color.
    /// </summary>
    [Fact]
    public void BlendModes_Composite_ConstantAlpha_MixesBackdropAndBlend()
    {
        // Arrange: a gray backdrop and a source, and the same as resolved colors
        (double Red, double Green, double Blue) backdrop = (0.8, 0.6, 0.4);
        (double Red, double Green, double Blue) source = (0.5, 0.5, 0.5);
        var background = new ResolvedColor(true, true, 0.8, 0.6, 0.4);
        var color = new ResolvedColor(true, true, 0.5, 0.5, 0.5);

        // Act: composite under Multiply at alpha 0.5 and alpha 1, and under Normal both ways
        var half = BlendModes.Composite(PdfBlendMode.Multiply, backdrop, source, 0.5);
        var full = BlendModes.Composite(PdfBlendMode.Multiply, backdrop, source, 1);
        var none = BlendModes.Composite(PdfBlendMode.Multiply, backdrop, source, 0);
        var normal = color.Over(background, 0.4);
        var normalMode = color.Over(background, 0.4, PdfBlendMode.Normal);
        var multiply = color.Over(background, 1, PdfBlendMode.Multiply);

        // Assert: half is the mean of the backdrop and the product; full is the product; zero is the backdrop
        AssertColor((0.5 * (0.8 + 0.4), 0.5 * (0.6 + 0.3), 0.5 * (0.4 + 0.2)), half);
        AssertColor((0.4, 0.3, 0.2), full);
        AssertColor(backdrop, none);
        Assert.Equal(normal, normalMode);
        Assert.Equal((0.4 * 0.5) + (0.6 * 0.8), normal.Red, Precision);
        Assert.Equal(0.4, multiply.Red, Precision);
        Assert.Equal(ResolvedColor.SolidUnknown, color.Over(default, 1, PdfBlendMode.Multiply));
    }

    /// <summary>
    ///     Proves that the value of a <c>/BM</c> entry is resolved: the sixteen names and Compatible, case-sensitively;
    ///     an array uses its first recognized name; and anything else is not recognized.
    /// </summary>
    [Fact]
    public void BlendModes_TryResolve_NamesArraysAndOthers_ResolvedOrNot()
    {
        // Act / Assert: every mode by its name
        foreach (var mode in Enum.GetValues<PdfBlendMode>())
        {
            Assert.True(BlendModes.TryResolve(new PdfName(mode.ToString()), out var resolved));
            Assert.Equal(mode, resolved);
        }

        // Assert: Compatible is Normal, names are case-sensitive, an unknown name is not recognized
        Assert.True(BlendModes.TryResolve(new PdfName("Compatible"), out var compatible));
        Assert.Equal(PdfBlendMode.Normal, compatible);
        Assert.False(BlendModes.TryResolve(new PdfName("multiply"), out _));
        Assert.False(BlendModes.TryResolve(new PdfName("Bogus"), out var bogus));
        Assert.Equal(PdfBlendMode.Normal, bogus);

        // Assert: an array uses its first recognized name, skipping items that are not names or not known
        Assert.True(BlendModes.TryResolve(new PdfArray([new PdfName("Foo"), new PdfInteger(7), new PdfName("Screen"), new PdfName("Multiply")]), out var first));
        Assert.Equal(PdfBlendMode.Screen, first);
        Assert.False(BlendModes.TryResolve(new PdfArray([new PdfName("Foo"), new PdfInteger(7)]), out _));
        Assert.False(BlendModes.TryResolve(new PdfArray(), out _));

        // Assert: null and other objects are not recognized
        Assert.False(BlendModes.TryResolve(null, out _));
        Assert.False(BlendModes.TryResolve(new PdfInteger(3), out _));
    }

    /// <summary>
    ///     Proves that an array resolves to its first recognized name (so <c>[/Foo /Normal /Multiply]</c> is Normal and
    ///     <c>[/Foo /Multiply]</c> is Multiply), and that the paint tracker's Normal test agrees with the resolver for
    ///     names, arrays, and values that are not recognized.
    /// </summary>
    [Fact]
    public void BlendModes_TryResolve_ArraysAgreeWithPaintTrackerNormalTest()
    {
        // Act / Assert: the first recognized name of an array decides
        Assert.True(BlendModes.TryResolve(new PdfArray([new PdfName("Foo"), new PdfName("Normal"), new PdfName("Multiply")]), out var normal));
        Assert.Equal(PdfBlendMode.Normal, normal);
        Assert.True(BlendModes.TryResolve(new PdfArray([new PdfName("Foo"), new PdfName("Multiply")]), out var multiply));
        Assert.Equal(PdfBlendMode.Multiply, multiply);

        // Assert: the tracker treats exactly the values that resolve to Normal as Normal
        static bool IsNormal(PdfObject value) => PaintTracker.IsNormalBlend(new PdfGraphicsState { RawBlendMode = value });
        Assert.True(IsNormal(new PdfName("Normal")));
        Assert.True(IsNormal(new PdfName("Compatible")));
        Assert.True(IsNormal(new PdfArray([new PdfName("Normal")])));
        Assert.True(IsNormal(new PdfArray([new PdfName("Foo"), new PdfName("Normal")])));
        Assert.True(IsNormal(new PdfArray([new PdfName("Foo"), new PdfName("Normal"), new PdfName("Multiply")])));
        Assert.False(IsNormal(new PdfName("Multiply")));
        Assert.False(IsNormal(new PdfArray([new PdfName("Foo"), new PdfName("Multiply")])));
        Assert.False(IsNormal(new PdfArray([new PdfName("Foo")])));
        Assert.False(IsNormal(new PdfName("Bogus")));
        Assert.True(PaintTracker.IsNormalBlend(PdfGraphicsState.Initial));
    }

    /// <summary>
    ///     Asserts that a color has the expected channels.
    /// </summary>
    /// <param name="expected">The expected channels.</param>
    /// <param name="actual">The actual channels.</param>
    private static void AssertColor((double Red, double Green, double Blue) expected, (double Red, double Green, double Blue) actual)
    {
        Assert.Equal(expected.Red, actual.Red, Precision);
        Assert.Equal(expected.Green, actual.Green, Precision);
        Assert.Equal(expected.Blue, actual.Blue, Precision);
    }
}
