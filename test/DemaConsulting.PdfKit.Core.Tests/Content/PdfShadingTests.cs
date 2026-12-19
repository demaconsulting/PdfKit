using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Content;

/// <summary>
///     Unit tests for the <see cref="PdfShading"/>, <see cref="PdfGradientStop"/>, and <see cref="PdfShadingOptions"/>
///     classes.
/// </summary>
/// <remarks>
///     The shading dictionary is inspected through the internal <c>ToDictionary</c> member, and the written color
///     functions are loaded and evaluated with <see cref="PdfFunction"/>, the reader of the same library, which is a
///     documented test-only dependency: it proves that what is written computes the colors the stops describe.
/// </remarks>
public class PdfShadingTests
{
    /// <summary>
    ///     Red, DeviceRGB.
    /// </summary>
    private static readonly PdfColor Red = PdfColor.FromRgb(1, 0, 0);

    /// <summary>
    ///     Blue, DeviceRGB.
    /// </summary>
    private static readonly PdfColor Blue = PdfColor.FromRgb(0, 0, 1);

    /// <summary>
    ///     Green, DeviceRGB.
    /// </summary>
    private static readonly PdfColor Green = PdfColor.FromRgb(0, 1, 0);

    /// <summary>
    ///     Proves that a two-stop axial shading is a ShadingType 2 dictionary with the four coordinates, the device color
    ///     space, the extension, and an exponential function with exponent 1 from the first to the second color.
    /// </summary>
    [Fact]
    public void PdfShading_Axial_TwoStops_WritesType2ShadingWithExponentialFunction()
    {
        // Arrange and act
        var shading = PdfShading.Axial((72, 10), (272, 20), [new PdfGradientStop(0, Red), new PdfGradientStop(1, Blue)]);
        var dictionary = shading.ToDictionary();

        // Assert
        Assert.Equal(2, ((PdfInteger)dictionary["ShadingType"]).Value);
        Assert.Equal(new PdfName("DeviceRGB"), dictionary["ColorSpace"]);
        Assert.Equal([72.0, 10.0, 272.0, 20.0], Numbers(dictionary["Coords"]));
        var function = Assert.IsType<PdfDictionary>(dictionary["Function"]);
        Assert.Equal(2, ((PdfInteger)function["FunctionType"]).Value);
        Assert.Equal(1, ((PdfInteger)function["N"]).Value);
        Assert.Equal([1.0, 0.0, 0.0], Numbers(function["C0"]));
        Assert.Equal([0.0, 0.0, 1.0], Numbers(function["C1"]));
        Assert.Equal([0.0, 1.0], Numbers(function["Domain"]));
        Assert.Equal(PdfShadingKind.Axial, shading.Kind);
        Assert.Equal(new PdfPoint(72, 10), shading.Start);
        Assert.Equal(new PdfPoint(272, 20), shading.End);
        Assert.Equal(0, shading.StartRadius);
        Assert.Equal(0, shading.EndRadius);
    }

    /// <summary>
    ///     Proves that a radial shading is a ShadingType 3 dictionary with the six coordinates (start circle first).
    /// </summary>
    [Fact]
    public void PdfShading_Radial_TwoStops_WritesType3ShadingWithSixCoords()
    {
        // Arrange and act: a focal point (start circle) inside the end circle
        var shading = PdfShading.Radial((90, 100), 0, (100, 100), 50, [new PdfGradientStop(0, Red), new PdfGradientStop(1, Blue)]);
        var dictionary = shading.ToDictionary();

        // Assert
        Assert.Equal(3, ((PdfInteger)dictionary["ShadingType"]).Value);
        Assert.Equal([90.0, 100.0, 0.0, 100.0, 100.0, 50.0], Numbers(dictionary["Coords"]));
        Assert.Equal(PdfShadingKind.Radial, shading.Kind);
        Assert.Equal(0, shading.StartRadius);
        Assert.Equal(50, shading.EndRadius);
        Assert.IsType<PdfDictionary>(dictionary["Function"]);
    }

    /// <summary>
    ///     Proves that more than two stops are written as a stitching function of exponential functions, with the
    ///     interior offsets as bounds and the identity encoding of each piece.
    /// </summary>
    [Fact]
    public void PdfShading_Axial_ThreeStops_WritesStitchingFunctionWithBoundsAndEncode()
    {
        // Arrange and act
        var shading = PdfShading.Axial(
            (0, 0),
            (10, 0),
            [new PdfGradientStop(0, Red), new PdfGradientStop(0.25, Green), new PdfGradientStop(1, Blue)]);
        var function = Assert.IsType<PdfDictionary>(shading.ToDictionary()["Function"]);

        // Assert: two pieces with the boundary at the middle stop
        Assert.Equal(3, ((PdfInteger)function["FunctionType"]).Value);
        Assert.Equal([0.0, 1.0], Numbers(function["Domain"]));
        var functions = Assert.IsType<PdfArray>(function["Functions"]);
        Assert.Equal(2, functions.Count);
        Assert.Equal([1.0, 0.0, 0.0], Numbers(Assert.IsType<PdfDictionary>(functions[0])["C0"]));
        Assert.Equal([0.0, 1.0, 0.0], Numbers(Assert.IsType<PdfDictionary>(functions[0])["C1"]));
        Assert.Equal([0.0, 1.0, 0.0], Numbers(Assert.IsType<PdfDictionary>(functions[1])["C0"]));
        Assert.Equal([0.0, 0.0, 1.0], Numbers(Assert.IsType<PdfDictionary>(functions[1])["C1"]));
        Assert.Equal([0.25], Numbers(function["Bounds"]));
        Assert.Equal([0.0, 1.0, 0.0, 1.0], Numbers(function["Encode"]));
    }

    /// <summary>
    ///     Proves that a first stop after 0 and a last stop before 1 are padded with constant pieces, so the colors
    ///     outside the stops are those of the end stops.
    /// </summary>
    [Fact]
    public void PdfShading_Axial_FirstStopAfterZeroAndLastBeforeOne_PadsWithConstantPieces()
    {
        // Arrange and act
        var shading = PdfShading.Axial((0, 0), (10, 0), [new PdfGradientStop(0.2, Red), new PdfGradientStop(0.8, Blue)]);
        var function = Assert.IsType<PdfDictionary>(shading.ToDictionary()["Function"]);

        // Assert: three pieces, bounds at the two stops, the outer ones constant
        Assert.Equal(3, Assert.IsType<PdfArray>(function["Functions"]).Count);
        Assert.Equal([0.2, 0.8], Numbers(function["Bounds"]));
        Assert.Equal([1.0, 0.0, 0.0], Evaluate(shading, 0));
        Assert.Equal([1.0, 0.0, 0.0], Evaluate(shading, 0.2));
        Assert.Equal([0.5, 0.0, 0.5], Evaluate(shading, 0.5));
        Assert.Equal([0.0, 0.0, 1.0], Evaluate(shading, 0.8));
        Assert.Equal([0.0, 0.0, 1.0], Evaluate(shading, 1));
    }

    /// <summary>
    ///     Proves that two stops at the same offset (a hard edge) write no piece of zero length, so the bounds are
    ///     strictly increasing, and that the colors switch at the edge.
    /// </summary>
    [Fact]
    public void PdfShading_Axial_HardStop_WritesNoZeroLengthPiece()
    {
        // Arrange and act: red to the middle, then blue
        var shading = PdfShading.Axial(
            (0, 0),
            (10, 0),
            [new PdfGradientStop(0, Red), new PdfGradientStop(0.5, Red), new PdfGradientStop(0.5, Blue), new PdfGradientStop(1, Blue)]);
        var function = Assert.IsType<PdfDictionary>(shading.ToDictionary()["Function"]);

        // Assert: two pieces and one bound; the edge belongs to the second piece
        Assert.Equal(2, Assert.IsType<PdfArray>(function["Functions"]).Count);
        Assert.Equal([0.5], Numbers(function["Bounds"]));
        Assert.Equal([1.0, 0.0, 0.0], Evaluate(shading, 0.49));
        Assert.Equal([0.0, 0.0, 1.0], Evaluate(shading, 0.5));
    }

    /// <summary>
    ///     Proves that stops that all lie at one offset make a step, and at the ends of the domain a constant function.
    /// </summary>
    [Fact]
    public void PdfShading_Axial_AllStopsSameOffset_WritesStep()
    {
        // Arrange and act
        var step = PdfShading.Axial((0, 0), (10, 0), [new PdfGradientStop(0.5, Red), new PdfGradientStop(0.5, Blue)]);
        var atStart = PdfShading.Axial((0, 0), (10, 0), [new PdfGradientStop(0, Red), new PdfGradientStop(0, Blue)]);
        var atEnd = PdfShading.Axial((0, 0), (10, 0), [new PdfGradientStop(1, Red), new PdfGradientStop(1, Blue)]);

        // Assert: a step at the middle; at 0 the inner stop (the last) continues, at 1 the first
        Assert.Equal([1.0, 0.0, 0.0], Evaluate(step, 0.25));
        Assert.Equal([0.0, 0.0, 1.0], Evaluate(step, 0.75));
        Assert.Equal(2, ((PdfInteger)Assert.IsType<PdfDictionary>(atStart.ToDictionary()["Function"])["FunctionType"]).Value);
        Assert.Equal([0.0, 0.0, 1.0], Evaluate(atStart, 0.5));
        Assert.Equal([1.0, 0.0, 0.0], Evaluate(atEnd, 0.5));
    }

    /// <summary>
    ///     Proves that the written functions evaluate to the interpolated colors of the stops for DeviceRGB, DeviceGray,
    ///     and DeviceCMYK, with one output per component.
    /// </summary>
    [Fact]
    public void PdfShading_Functions_EvaluatedAtOffsets_InterpolateColors()
    {
        // Arrange: a three-stop gradient in each device color space
        var rgb = PdfShading.Axial((0, 0), (1, 0), [new PdfGradientStop(0, Red), new PdfGradientStop(0.5, Green), new PdfGradientStop(1, Blue)]);
        var gray = PdfShading.Axial((0, 0), (1, 0), [new PdfGradientStop(0, PdfColor.FromGray(0)), new PdfGradientStop(1, PdfColor.FromGray(1))]);
        var cmyk = PdfShading.Axial(
            (0, 0),
            (1, 0),
            [new PdfGradientStop(0, PdfColor.FromCmyk(0, 0, 0, 0)), new PdfGradientStop(1, PdfColor.FromCmyk(1, 0.5, 0, 1))]);

        // Act and assert
        Assert.Equal([0.5, 0.5, 0.0], Evaluate(rgb, 0.25));
        Assert.Equal([0.0, 0.5, 0.5], Evaluate(rgb, 0.75));
        Assert.Equal([0.25], Evaluate(gray, 0.25));
        Assert.Equal([0.5, 0.25, 0.0, 0.5], Evaluate(cmyk, 0.5));
    }

    /// <summary>
    ///     Proves that the extension flags are written as booleans (both true by default), and that the options record
    ///     has value equality.
    /// </summary>
    [Fact]
    public void PdfShading_Options_ExtendFlags_WrittenAsBooleans()
    {
        // Arrange
        PdfGradientStop[] stops = [new PdfGradientStop(0, Red), new PdfGradientStop(1, Blue)];

        // Act
        var padded = PdfShading.Axial((0, 0), (1, 0), stops);
        var open = PdfShading.Axial((0, 0), (1, 0), stops, new PdfShadingOptions { ExtendStart = false, ExtendEnd = true });
        var closed = PdfShading.Radial((0, 0), 1, (0, 0), 5, stops, new PdfShadingOptions { ExtendStart = true, ExtendEnd = false });

        // Assert
        Assert.Equal([true, true], Booleans(padded.ToDictionary()["Extend"]));
        Assert.Equal([false, true], Booleans(open.ToDictionary()["Extend"]));
        Assert.Equal([true, false], Booleans(closed.ToDictionary()["Extend"]));
        Assert.Same(PdfShadingOptions.Default, padded.Options);
        Assert.Equal(new PdfShadingOptions(), PdfShadingOptions.Default);
        Assert.False(open.Options.ExtendStart);
    }

    /// <summary>
    ///     Proves that the color space of the shading is the common space of its stops, written as the device name.
    /// </summary>
    [Fact]
    public void PdfShading_ColorSpace_FromStops_WrittenAsDeviceName()
    {
        // Arrange and act
        var gray = PdfShading.Axial((0, 0), (1, 0), [new PdfGradientStop(0, PdfColor.Black), new PdfGradientStop(1, PdfColor.White)]);
        var rgb = PdfShading.Axial((0, 0), (1, 0), [new PdfGradientStop(0, Red), new PdfGradientStop(1, Blue)]);
        var cmyk = PdfShading.Axial(
            (0, 0),
            (1, 0),
            [new PdfGradientStop(0, PdfColor.FromCmyk(0, 0, 0, 0)), new PdfGradientStop(1, PdfColor.FromCmyk(1, 1, 1, 1))]);

        // Assert
        Assert.Equal([PdfDeviceColorSpace.DeviceGray, PdfDeviceColorSpace.DeviceRgb, PdfDeviceColorSpace.DeviceCmyk], [gray.ColorSpace, rgb.ColorSpace, cmyk.ColorSpace]);
        Assert.Equal(new PdfName("DeviceGray"), gray.ToDictionary()["ColorSpace"]);
        Assert.Equal(new PdfName("DeviceRGB"), rgb.ToDictionary()["ColorSpace"]);
        Assert.Equal(new PdfName("DeviceCMYK"), cmyk.ToDictionary()["ColorSpace"]);
    }

    /// <summary>
    ///     Proves that stops in different color spaces are refused.
    /// </summary>
    [Fact]
    public void PdfShading_Axial_MixedColorSpaces_ThrowsArgumentException()
    {
        // Arrange
        PdfGradientStop[] stops = [new PdfGradientStop(0, Red), new PdfGradientStop(1, PdfColor.FromGray(0.5))];

        // Act and assert
        Assert.Throws<ArgumentException>(() => PdfShading.Axial((0, 0), (1, 0), stops));
        Assert.Throws<ArgumentException>(() => PdfShading.Radial((0, 0), 0, (0, 0), 1, stops));
    }

    /// <summary>
    ///     Proves that invalid input to the factories is refused with the documented exception.
    /// </summary>
    /// <param name="scenario">The scenario to build.</param>
    [Theory]
    [InlineData("null-stops-axial")]
    [InlineData("null-stops-radial")]
    [InlineData("one-stop")]
    [InlineData("no-stops")]
    [InlineData("null-stop")]
    [InlineData("decreasing")]
    [InlineData("same-points")]
    [InlineData("nan-point")]
    [InlineData("infinite-center")]
    [InlineData("negative-radius")]
    [InlineData("nan-radius")]
    [InlineData("both-radii-zero")]
    [InlineData("same-circle")]
    public void PdfShading_Factories_InvalidInput_Throw(string scenario)
    {
        // Arrange
        PdfGradientStop[] two = [new PdfGradientStop(0, Red), new PdfGradientStop(1, Blue)];

        // Act and assert: the exception type depends on the kind of problem
        switch (scenario)
        {
            case "null-stops-axial":
                Assert.Throws<ArgumentNullException>(() => PdfShading.Axial((0, 0), (1, 0), null!));
                break;
            case "null-stops-radial":
                Assert.Throws<ArgumentNullException>(() => PdfShading.Radial((0, 0), 1, (0, 0), 2, null!));
                break;
            case "one-stop":
                Assert.Throws<ArgumentException>(() => PdfShading.Axial((0, 0), (1, 0), [new PdfGradientStop(0, Red)]));
                break;
            case "no-stops":
                Assert.Throws<ArgumentException>(() => PdfShading.Axial((0, 0), (1, 0), []));
                break;
            case "null-stop":
                Assert.Throws<ArgumentException>(() => PdfShading.Axial((0, 0), (1, 0), [two[0], null!]));
                break;
            case "decreasing":
                Assert.Throws<ArgumentException>(() => PdfShading.Axial((0, 0), (1, 0), [new PdfGradientStop(0.6, Red), new PdfGradientStop(0.4, Blue)]));
                break;
            case "same-points":
                Assert.Throws<ArgumentException>(() => PdfShading.Axial((5, 5), (5, 5), two));
                break;
            case "nan-point":
                Assert.Throws<ArgumentOutOfRangeException>(() => PdfShading.Axial((double.NaN, 0), (1, 0), two));
                break;
            case "infinite-center":
                Assert.Throws<ArgumentOutOfRangeException>(() => PdfShading.Radial((0, 0), 1, (double.PositiveInfinity, 0), 2, two));
                break;
            case "negative-radius":
                Assert.Throws<ArgumentOutOfRangeException>(() => PdfShading.Radial((0, 0), -1, (0, 0), 2, two));
                break;
            case "nan-radius":
                Assert.Throws<ArgumentOutOfRangeException>(() => PdfShading.Radial((0, 0), 1, (0, 0), double.NaN, two));
                break;
            case "both-radii-zero":
                Assert.Throws<ArgumentException>(() => PdfShading.Radial((0, 0), 0, (5, 0), 0, two));
                break;
            default:
                Assert.Throws<ArgumentException>(() => PdfShading.Radial((1, 2), 3, (1, 2), 3, two));
                break;
        }
    }

    /// <summary>
    ///     Proves that a stop opacity below 1 makes the shading transparent, and that opaque stops do not (and have no
    ///     soft mask).
    /// </summary>
    [Fact]
    public void PdfShading_HasTransparency_StopOpacityBelowOne_IsTrue()
    {
        // Arrange and act
        var opaque = PdfShading.Axial((0, 0), (1, 0), [new PdfGradientStop(0, Red), new PdfGradientStop(1, Blue)]);
        var faded = PdfShading.Axial((0, 0), (1, 0), [new PdfGradientStop(0, Red), new PdfGradientStop(1, Blue, 0.999)]);

        // Assert
        Assert.False(opaque.HasTransparency);
        Assert.Null(opaque.AlphaMask);
        Assert.True(faded.HasTransparency);
        Assert.NotNull(faded.AlphaMask);
        Assert.Same(faded.AlphaMask, faded.AlphaMask);
    }

    /// <summary>
    ///     Proves that the soft mask of a transparent shading is a luminosity mask whose group paints a DeviceGray
    ///     shading with the same geometry, extension, and offsets and the opacities as gray levels, over the largest
    ///     area PDF/A allows.
    /// </summary>
    [Fact]
    public void PdfShading_AlphaMask_Stops_GrayShadingOfOpacitiesWithSameGeometry()
    {
        // Arrange: a radial shading that fades out with an open start
        var shading = PdfShading.Radial(
            (50, 60),
            2,
            (55, 60),
            40,
            [new PdfGradientStop(0, Red), new PdfGradientStop(0.5, Green, 0.5), new PdfGradientStop(1, Blue, 0)],
            new PdfShadingOptions { ExtendStart = false });
        var target = new RecordingContentTarget();

        // Act: apply the mask through a graphics state, which draws the group
        new PdfContentBuilder(target)
            .SetGraphicsState(new PdfExtGState { SoftMask = shading.AlphaMask })
            .Finish();

        // Assert: a luminosity mask whose group is the form with the gray shading
        var mask = shading.AlphaMask!;
        Assert.Equal(PdfSoftMaskSubtype.Luminosity, mask.Subtype);
        Assert.Equal(new PdfRectangle(-32767, -32767, 32767, 32767), mask.BoundingBox);
        var form = Assert.Single(target.Objects.Objects.OfType<PdfStream>());
        Assert.Equal("/Sh1 sh\n", System.Text.Encoding.Latin1.GetString(form.EncodedData.ToArray()));
        var group = Assert.IsType<PdfDictionary>(form.Dictionary["Group"]);
        Assert.Equal(new PdfName("DeviceGray"), group["CS"]);
        var resources = Assert.IsType<PdfDictionary>(form.Dictionary["Resources"]);
        var grayShading = Assert.IsType<PdfDictionary>(target.Objects.Objects[Assert.IsType<PdfReference>(Assert.IsType<PdfDictionary>(resources["Shading"])["Sh1"]).Id.Number - 1]);
        Assert.Equal(new PdfName("DeviceGray"), grayShading["ColorSpace"]);
        Assert.Equal(3, ((PdfInteger)grayShading["ShadingType"]).Value);
        Assert.Equal([50.0, 60.0, 2.0, 55.0, 60.0, 40.0], Numbers(grayShading["Coords"]));
        Assert.Equal([false, true], Booleans(grayShading["Extend"]));
        var function = PdfFunction.Load(new TestObjectResolver(), grayShading["Function"]);
        Assert.Equal(new[] { 0.5 }, function.Breakpoints);
        Assert.Equal([1.0], Run(function, 0));
        Assert.Equal([0.5], Run(function, 0.5));
        Assert.Equal([0.25], Run(function, 0.75));
        Assert.Equal([0.0], Run(function, 1));
    }

    /// <summary>
    ///     Proves that the stops of a shading are a private copy, in order, so later changes of the source do not
    ///     change the shading.
    /// </summary>
    [Fact]
    public void PdfShading_Stops_SourceArrayChangedAfterwards_ShadingUnchanged()
    {
        // Arrange
        var stops = new[] { new PdfGradientStop(0, Red), new PdfGradientStop(1, Blue) };
        var shading = PdfShading.Axial((0, 0), (1, 0), stops);

        // Act
        stops[0] = new PdfGradientStop(0, Green);

        // Assert
        Assert.Equal(2, shading.Stops.Count);
        Assert.Equal(Red, shading.Stops[0].Color);
        Assert.Equal(Blue, shading.Stops[1].Color);
    }

    /// <summary>
    ///     Proves that invalid offsets and opacities are refused with the parameter name, that valid values are kept, and
    ///     that stops have value equality.
    /// </summary>
    [Fact]
    public void PdfGradientStop_Constructor_InvalidValues_ThrowArgumentOutOfRangeException()
    {
        // Act and assert: offset and opacity outside 0 to 1 or not a number
        Assert.Equal("offset", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGradientStop(-0.1, Red)).ParamName);
        Assert.Equal("offset", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGradientStop(1.1, Red)).ParamName);
        Assert.Equal("offset", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGradientStop(double.NaN, Red)).ParamName);
        Assert.Equal("opacity", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGradientStop(0, Red, -1)).ParamName);
        Assert.Equal("opacity", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGradientStop(0, Red, 2)).ParamName);
        Assert.Equal("opacity", Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGradientStop(0, Red, double.NaN)).ParamName);

        // Assert: the defaults and the limits are valid
        var stop = new PdfGradientStop(1, Blue);
        Assert.Equal(1, stop.Offset);
        Assert.Equal(Blue, stop.Color);
        Assert.Equal(1, stop.Opacity);
        Assert.Equal(0, new PdfGradientStop(0, Blue, 0).Opacity);
    }

    /// <summary>
    ///     Proves that stops with equal values are equal.
    /// </summary>
    [Fact]
    public void PdfGradientStop_Equality_EqualValues_AreEqual()
    {
        // Arrange and act
        var first = new PdfGradientStop(0.5, Red, 0.25);
        var same = new PdfGradientStop(0.5, Red, 0.25);
        var other = new PdfGradientStop(0.5, Red, 0.75);

        // Assert
        Assert.Equal(first, same);
        Assert.Equal(first.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(first, other);
    }

    /// <summary>
    ///     Loads the written color function of a shading and evaluates it.
    /// </summary>
    /// <param name="shading">The shading.</param>
    /// <param name="offset">The offset 0 to 1.</param>
    /// <returns>The color components.</returns>
    private static double[] Evaluate(PdfShading shading, double offset) =>
        Run(PdfFunction.Load(new TestObjectResolver(), shading.ToDictionary()["Function"]), offset);

    /// <summary>
    ///     Evaluates a function at one input.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="input">The input.</param>
    /// <returns>The outputs, rounded to ten decimals to hide floating-point noise.</returns>
    private static double[] Run(PdfFunction function, double input)
    {
        var output = new double[function.OutputCount];
        Assert.True(function.Evaluate([input], output));
        return [.. output.Select(value => Math.Round(value, 10))];
    }

    /// <summary>
    ///     Reads the numbers of an array object.
    /// </summary>
    /// <param name="array">The array.</param>
    /// <returns>The values.</returns>
    private static double[] Numbers(PdfObject array) =>
        [.. Assert.IsType<PdfArray>(array).Select(item => Assert.IsType<PdfNumber>(item, exactMatch: false).ToDouble())];

    /// <summary>
    ///     Reads the booleans of an array object.
    /// </summary>
    /// <param name="array">The array.</param>
    /// <returns>The values.</returns>
    private static bool[] Booleans(PdfObject array) =>
        [.. Assert.IsType<PdfArray>(array).Select(item => Assert.IsType<PdfBoolean>(item).Value)];
}
