using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     An axial or radial gradient (a PDF shading): colors blended along a line or between two circles, with optional
///     opacity per color stop.
/// </summary>
/// <remarks>
///     <para>
///         <strong>Use case.</strong> The SVG <c>linearGradient</c> and <c>radialGradient</c> elements, kept as
///         vector content. Create the shading with <see cref="Axial"/> or <see cref="Radial"/> and paint it with
///         <see cref="PdfContentBuilder.PaintShading(PdfShading)"/> (the gradient fills the current clipping path) or
///         use it as a fill or stroke color with <see cref="PdfContentBuilder.SetFillShading(PdfShading, PdfMatrix?)"/>
///         and <see cref="PdfContentBuilder.SetStrokeShading(PdfShading, PdfMatrix?)"/>. The coordinates are in the
///         coordinate system in effect when the shading is painted (<c>PaintShading</c>) or in the default coordinate
///         system of the page or form (the shading color, unless a matrix says otherwise).
///     </para>
///     <para>
///         <strong>Stops.</strong> Offsets run from 0 to 1 and must not decrease; before the first stop and after the
///         last the gradient continues with the color of that stop when the <see cref="PdfShadingOptions"/> extend
///         that end, and paints nothing otherwise. Two stops at one offset make a hard edge. All stops must be in the
///         same device color space (<see cref="ColorSpace"/>). The colors are blended linearly in that space, with
///         the color function written as an exponential function for two stops at 0 and 1 and as a stitching of
///         exponential functions otherwise. When stops share the offset 0 or the offset 1, the part of the gradient
///         that is beyond that end uses the color of the stop nearest to the inside.
///     </para>
///     <para>
///         <strong>Opacity.</strong> A stop opacity below 1 makes <see cref="HasTransparency"/> true. Such a shading
///         is painted with <see cref="PdfContentBuilder.PaintShading(PdfShading)"/> through a luminosity soft mask
///         that PdfKit derives from the opacities, and cannot be a fill or stroke color. Transparency needs PDF 1.4 and
///         is forbidden in PDF/A-1.
///     </para>
///     <para>
///         <strong>Not supported</strong> (callers expand them themselves, or fall back to pixels): the SVG spread
///         methods <c>reflect</c> and <c>repeat</c> (emulate them with more stops over a longer axis), a focal point
///         outside the end circle (SVG 1.1 clamps it; clamp it before the call), mesh shadings, a shading bounding box
///         or background, and transfer functions.
///     </para>
///     <para>
///         Thread safety: immutable and thread-safe. A shading is a document-independent value: it is added to each
///         document that paints it, once per document, and a shading object used again in one document is shared.
///     </para>
/// </remarks>
/// <example>
///     Fill a rectangle with a horizontal red-to-blue gradient, and a circle with a radial one that fades
///     out at the edge:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Create();
///     var content = document.AddPage(PdfPageSize.Letter).BeginContent();
///
///     var linear = PdfShading.Axial(
///         (72, 0),
///         (272, 0),
///         [new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)), new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 1))]);
///
///     // The gradient fills the clipping path, so clip to the shape first
///     content.SaveState()
///         .Rectangle(72, 600, 200, 100)
///         .Clip()
///         .EndPath()
///         .PaintShading(linear)
///         .RestoreState();
///
///     var radial = PdfShading.Radial(
///         (400, 650),
///         0,
///         (400, 650),
///         50,
///         [
///             new PdfGradientStop(0, PdfColor.FromRgb(1, 1, 0)),
///             new PdfGradientStop(1, PdfColor.FromRgb(1, 1, 0), opacity: 0),
///         ]);
///     content.SaveState()
///         .Rectangle(350, 600, 100, 100)
///         .Clip()
///         .EndPath()
///         .PaintShading(radial)
///         .RestoreState();
///     content.Finish();
///     </code>
/// </example>
public sealed class PdfShading
{
    /// <summary>
    ///     The distance of the largest coordinate that the mask group of stop opacities covers; the largest real
    ///     number that PDF/A permits.
    /// </summary>
    private const double MaskExtent = 32767;

    /// <summary>
    ///     The <c>/ShadingType</c> key.
    /// </summary>
    private static readonly PdfName ShadingTypeKey = new("ShadingType");

    /// <summary>
    ///     The <c>/ColorSpace</c> key.
    /// </summary>
    private static readonly PdfName ColorSpaceKey = new("ColorSpace");

    /// <summary>
    ///     The <c>/Coords</c> key.
    /// </summary>
    private static readonly PdfName CoordsKey = new("Coords");

    /// <summary>
    ///     The <c>/Function</c> key.
    /// </summary>
    private static readonly PdfName FunctionKey = new("Function");

    /// <summary>
    ///     The <c>/Extend</c> key.
    /// </summary>
    private static readonly PdfName ExtendKey = new("Extend");

    /// <summary>
    ///     The <c>/FunctionType</c> key.
    /// </summary>
    private static readonly PdfName FunctionTypeKey = new("FunctionType");

    /// <summary>
    ///     The <c>/Domain</c> key.
    /// </summary>
    private static readonly PdfName DomainKey = new("Domain");

    /// <summary>
    ///     The <c>/C0</c> key of an exponential function.
    /// </summary>
    private static readonly PdfName C0Key = new("C0");

    /// <summary>
    ///     The <c>/C1</c> key of an exponential function.
    /// </summary>
    private static readonly PdfName C1Key = new("C1");

    /// <summary>
    ///     The <c>/Functions</c> key of a stitching function.
    /// </summary>
    private static readonly PdfName FunctionsKey = new("Functions");

    /// <summary>
    ///     The <c>/Bounds</c> key of a stitching function.
    /// </summary>
    private static readonly PdfName BoundsKey = new("Bounds");

    /// <summary>
    ///     The <c>/Encode</c> key of a stitching function.
    /// </summary>
    private static readonly PdfName EncodeKey = new("Encode");

    /// <summary>
    ///     The stops, a private copy.
    /// </summary>
    private readonly PdfGradientStop[] _stops;

    /// <summary>
    ///     The soft mask derived from the stop opacities, created on first use.
    /// </summary>
    private readonly Lazy<PdfSoftMaskDefinition?> _alphaMask;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfShading"/> class from validated values.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="start">The start point or start circle center.</param>
    /// <param name="startRadius">The start radius.</param>
    /// <param name="end">The end point or end circle center.</param>
    /// <param name="endRadius">The end radius.</param>
    /// <param name="stops">The validated stops.</param>
    /// <param name="options">The options.</param>
    private PdfShading(
        PdfShadingKind kind,
        PdfPoint start,
        double startRadius,
        PdfPoint end,
        double endRadius,
        PdfGradientStop[] stops,
        PdfShadingOptions options)
    {
        Kind = kind;
        Start = start;
        StartRadius = startRadius;
        End = end;
        EndRadius = endRadius;
        _stops = stops;
        Options = options;
        ColorSpace = stops[0].Color.Space;
        HasTransparency = stops.Any(stop => stop.Opacity < 1);
        _alphaMask = new Lazy<PdfSoftMaskDefinition?>(CreateAlphaMask);
    }

    /// <summary>
    ///     Gets the kind of the shading.
    /// </summary>
    public PdfShadingKind Kind { get; }

    /// <summary>
    ///     Gets the start of the gradient: the start point of an axial shading, the center of the start circle of a
    ///     radial one.
    /// </summary>
    public PdfPoint Start { get; }

    /// <summary>
    ///     Gets the end of the gradient: the end point of an axial shading, the center of the end circle of a radial
    ///     one.
    /// </summary>
    public PdfPoint End { get; }

    /// <summary>
    ///     Gets the radius of the start circle; 0 for an axial shading.
    /// </summary>
    public double StartRadius { get; }

    /// <summary>
    ///     Gets the radius of the end circle; 0 for an axial shading.
    /// </summary>
    public double EndRadius { get; }

    /// <summary>
    ///     Gets the color stops, in offset order.
    /// </summary>
    public IReadOnlyList<PdfGradientStop> Stops => Array.AsReadOnly(_stops);

    /// <summary>
    ///     Gets the device color space that all stops share, and that the shading is written in.
    /// </summary>
    public PdfDeviceColorSpace ColorSpace { get; }

    /// <summary>
    ///     Gets the options of the shading.
    /// </summary>
    public PdfShadingOptions Options { get; }

    /// <summary>
    ///     Gets a value indicating whether a stop has an opacity below 1, so the shading must be painted with
    ///     <see cref="PdfContentBuilder.PaintShading(PdfShading)"/> and cannot be a fill or stroke color.
    /// </summary>
    public bool HasTransparency { get; }

    /// <summary>
    ///     Gets the luminosity soft mask that carries the stop opacities, or <see langword="null"/> when no stop is
    ///     transparent.
    /// </summary>
    /// <remarks>
    ///     The mask group paints a DeviceGray shading with the geometry, extension, and offsets of this shading and
    ///     the opacities as gray levels, over a black backdrop. One mask is created per shading and shared by every
    ///     document and page that paints it.
    /// </remarks>
    internal PdfSoftMaskDefinition? AlphaMask => _alphaMask.Value;

    /// <summary>
    ///     Creates an axial (linear) shading along the line between two points (ShadingType 2).
    /// </summary>
    /// <remarks>
    ///     The color is constant along every line at a right angle to the axis. This is the SVG
    ///     <c>linearGradient</c> with the points <c>(x1, y1)</c> and <c>(x2, y2)</c>.
    /// </remarks>
    /// <param name="start">The point where the first stop applies; must be finite.</param>
    /// <param name="end">The point where the last stop applies; must be finite and not equal to <paramref name="start"/>.</param>
    /// <param name="stops">The color stops, at least two, with non-decreasing offsets and one color space; must not be null.</param>
    /// <param name="options">The options; <see langword="null"/> extends the gradient beyond both ends.</param>
    /// <returns>The shading.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stops"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a coordinate is not finite.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the points are equal, there are fewer than two stops, a stop is null, offsets decrease, or the
    ///     stops are in different color spaces.
    /// </exception>
    public static PdfShading Axial(
        PdfPoint start,
        PdfPoint end,
        IEnumerable<PdfGradientStop> stops,
        PdfShadingOptions? options = null)
    {
        RequireFinite(start.X, nameof(start));
        RequireFinite(start.Y, nameof(start));
        RequireFinite(end.X, nameof(end));
        RequireFinite(end.Y, nameof(end));
        var checkedStops = CheckStops(stops);
        if (start == end)
        {
            throw new ArgumentException("The start and end points of an axial shading must differ.", nameof(end));
        }

        return new PdfShading(PdfShadingKind.Axial, start, 0, end, 0, checkedStops, options ?? PdfShadingOptions.Default);
    }

    /// <summary>
    ///     Creates a radial shading between two circles (ShadingType 3).
    /// </summary>
    /// <remarks>
    ///     The color at offset <c>t</c> is painted on the circle whose center and radius are interpolated between the
    ///     two circles. This is the SVG <c>radialGradient</c> with center <c>(cx, cy)</c> and radius <c>r</c> as the
    ///     end circle and the focal point <c>(fx, fy)</c> and radius <c>fr</c> as the start circle; the circles may
    ///     have different centers (a focal point) and a start radius of 0.
    /// </remarks>
    /// <param name="startCenter">The center of the circle where the first stop applies; must be finite.</param>
    /// <param name="startRadius">The radius of that circle; finite and not negative.</param>
    /// <param name="endCenter">The center of the circle where the last stop applies; must be finite.</param>
    /// <param name="endRadius">The radius of that circle; finite and not negative.</param>
    /// <param name="stops">The color stops, at least two, with non-decreasing offsets and one color space; must not be null.</param>
    /// <param name="options">The options; <see langword="null"/> extends the gradient beyond both ends.</param>
    /// <returns>The shading.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stops"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when a coordinate is not finite or a radius is negative or not finite.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when both circles are the same or both radii are 0 (nothing would be painted), there are fewer than
    ///     two stops, a stop is null, offsets decrease, or the stops are in different color spaces.
    /// </exception>
    public static PdfShading Radial(
        PdfPoint startCenter,
        double startRadius,
        PdfPoint endCenter,
        double endRadius,
        IEnumerable<PdfGradientStop> stops,
        PdfShadingOptions? options = null)
    {
        RequireFinite(startCenter.X, nameof(startCenter));
        RequireFinite(startCenter.Y, nameof(startCenter));
        RequireFinite(endCenter.X, nameof(endCenter));
        RequireFinite(endCenter.Y, nameof(endCenter));
        RequireRadius(startRadius, nameof(startRadius));
        RequireRadius(endRadius, nameof(endRadius));
        var checkedStops = CheckStops(stops);
        if (startRadius == 0 && endRadius == 0)
        {
            throw new ArgumentException("The radii of a radial shading must not both be 0.", nameof(endRadius));
        }

        if (startCenter == endCenter && startRadius.CompareTo(endRadius) == 0)
        {
            throw new ArgumentException("The start and end circles of a radial shading must differ.", nameof(endRadius));
        }

        return new PdfShading(
            PdfShadingKind.Radial,
            startCenter,
            startRadius,
            endCenter,
            endRadius,
            checkedStops,
            options ?? PdfShadingOptions.Default);
    }

    /// <summary>
    ///     Builds the shading dictionary that a document stores for this shading.
    /// </summary>
    /// <remarks>
    ///     Called once per document by the resource cache, which adds the dictionary as an indirect object. The
    ///     color function is a direct dictionary inside it.
    /// </remarks>
    /// <returns>
    ///     <c>&lt;&lt;/ShadingType 2|3 /ColorSpace … /Coords [...] /Function … /Extend [...]&gt;&gt;</c>.
    /// </returns>
    internal PdfDictionary ToDictionary()
    {
        var coords = Kind == PdfShadingKind.Axial
            ? new PdfArray([Real(Start.X), Real(Start.Y), Real(End.X), Real(End.Y)])
            : new PdfArray([Real(Start.X), Real(Start.Y), Real(StartRadius), Real(End.X), Real(End.Y), Real(EndRadius)]);
        return new PdfDictionary
        {
            [ShadingTypeKey] = new PdfInteger(Kind == PdfShadingKind.Axial ? 2 : 3),
            [ColorSpaceKey] = ContentWriterName(ColorSpace),
            [CoordsKey] = coords,
            [FunctionKey] = CreateFunction(),
            [ExtendKey] = new PdfArray([PdfBoolean.FromValue(Options.ExtendStart), PdfBoolean.FromValue(Options.ExtendEnd)]),
        };
    }

    /// <summary>
    ///     Builds the color function of the shading from its stops.
    /// </summary>
    /// <remarks>
    ///     The input 0 to 1 is split into pieces: a constant piece before the first stop when it is after 0, a linear
    ///     piece (an exponential function with exponent 1) between each two stops, skipping the zero-length pieces of
    ///     hard edges, and a constant piece after the last stop when it is before 1. One piece is written as that
    ///     function itself, several as a stitching function with strictly increasing bounds.
    /// </remarks>
    /// <returns>The function dictionary.</returns>
    internal PdfDictionary CreateFunction()
    {
        var pieces = new List<(double Low, double High, PdfColor From, PdfColor To)>();
        var first = _stops[0];
        if (first.Offset > 0)
        {
            pieces.Add((0, first.Offset, first.Color, first.Color));
        }

        for (var i = 0; i < _stops.Length - 1; i++)
        {
            if (_stops[i + 1].Offset > _stops[i].Offset)
            {
                pieces.Add((_stops[i].Offset, _stops[i + 1].Offset, _stops[i].Color, _stops[i + 1].Color));
            }
        }

        var last = _stops[^1];
        if (last.Offset < 1)
        {
            pieces.Add((last.Offset, 1, last.Color, last.Color));
        }

        // Stops that all lie at one offset leave a constant piece on each side or only one; never none
        if (pieces.Count == 1)
        {
            return Exponential(pieces[0].From, pieces[0].To);
        }

        var functions = new PdfArray();
        var bounds = new PdfArray();
        var encode = new PdfArray();
        for (var i = 0; i < pieces.Count; i++)
        {
            functions.Add(Exponential(pieces[i].From, pieces[i].To));
            if (i < pieces.Count - 1)
            {
                bounds.Add(Real(pieces[i].High));
            }

            encode.Add(new PdfInteger(0));
            encode.Add(new PdfInteger(1));
        }

        return new PdfDictionary
        {
            [FunctionTypeKey] = new PdfInteger(3),
            [DomainKey] = UnitDomain(),
            [FunctionsKey] = functions,
            [BoundsKey] = bounds,
            [EncodeKey] = encode,
        };
    }

    /// <summary>
    ///     Creates the soft mask for the stop opacities.
    /// </summary>
    /// <returns>The mask, or <see langword="null"/> when the shading is opaque.</returns>
    private PdfSoftMaskDefinition? CreateAlphaMask()
    {
        if (!HasTransparency)
        {
            return null;
        }

        // The opacities become gray levels of a shading with the same geometry, extension, and offsets
        var gray = new PdfShading(
            Kind,
            Start,
            StartRadius,
            End,
            EndRadius,
            [.. _stops.Select(stop => new PdfGradientStop(stop.Offset, PdfColor.FromGray(stop.Opacity)))],
            Options);

        // The mask is in the coordinate system of the painting, whose extent is not known here, so it covers the
        // largest area PDF/A allows; readers intersect it with the clipping path
        return PdfSoftMaskDefinition.Luminosity(
            new PdfRectangle(-MaskExtent, -MaskExtent, MaskExtent, MaskExtent),
            group => group.PaintShading(gray));
    }

    /// <summary>
    ///     Validates the stops and copies them.
    /// </summary>
    /// <param name="stops">The stops.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stops"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the stops are not a valid gradient.</exception>
    private static PdfGradientStop[] CheckStops(IEnumerable<PdfGradientStop> stops)
    {
        ArgumentNullException.ThrowIfNull(stops);
        var copy = stops.ToArray();
        if (copy.Length < 2)
        {
            throw new ArgumentException("A gradient needs at least two stops.", nameof(stops));
        }

        if (copy.Any(stop => stop is null))
        {
            throw new ArgumentException("A stop must not be null.", nameof(stops));
        }

        for (var i = 1; i < copy.Length; i++)
        {
            if (copy[i].Offset < copy[i - 1].Offset)
            {
                throw new ArgumentException("The stop offsets must not decrease.", nameof(stops));
            }

            if (copy[i].Color.Space != copy[0].Color.Space)
            {
                throw new ArgumentException(
                    $"The stops must share one color space, but {copy[0].Color.Space} and {copy[i].Color.Space} are mixed.",
                    nameof(stops));
            }
        }

        return copy;
    }

    /// <summary>
    ///     Throws when a coordinate is not finite.
    /// </summary>
    /// <param name="value">The coordinate.</param>
    /// <param name="name">The parameter name reported for an invalid coordinate.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is NaN or infinite.</exception>
    private static void RequireFinite(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(name, value, "A coordinate must be a finite number.");
        }
    }

    /// <summary>
    ///     Throws when a radius is not a finite, non-negative number.
    /// </summary>
    /// <param name="value">The radius.</param>
    /// <param name="name">The parameter name reported for an invalid radius.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the radius is negative, NaN, or infinite.</exception>
    private static void RequireRadius(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0)
        {
            throw new ArgumentOutOfRangeException(name, value, "A radius must be a finite number that is not negative.");
        }
    }

    /// <summary>
    ///     Creates an exponential function with exponent 1 between two colors (a linear blend).
    /// </summary>
    /// <param name="from">The color at the start of the domain.</param>
    /// <param name="to">The color at the end of the domain.</param>
    /// <returns>The function dictionary.</returns>
    private static PdfDictionary Exponential(PdfColor from, PdfColor to) => new()
    {
        [FunctionTypeKey] = new PdfInteger(2),
        [DomainKey] = UnitDomain(),
        [C0Key] = new PdfArray(from.Components.Select(Real)),
        [C1Key] = new PdfArray(to.Components.Select(Real)),
        [PdfNames.N] = new PdfInteger(1),
    };

    /// <summary>
    ///     Creates the domain <c>[0 1]</c>.
    /// </summary>
    /// <returns>The array.</returns>
    private static PdfArray UnitDomain() => new([new PdfInteger(0), new PdfInteger(1)]);

    /// <summary>
    ///     Creates a real number object.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The object.</returns>
    private static PdfObject Real(double value) => new PdfReal(value);

    /// <summary>
    ///     Gets the name of a device color space.
    /// </summary>
    /// <param name="space">The color space.</param>
    /// <returns>The name.</returns>
    private static PdfName ContentWriterName(PdfDeviceColorSpace space) => ContentWriter.GetColorSpaceName(space);
}
