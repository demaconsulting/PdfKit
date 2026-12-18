using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A color reduced to what the hidden-text heuristics need: whether it paints a solid color at all and, when it can
///     be converted, the approximate sRGB value.
/// </summary>
/// <param name="IsSolid">Whether the color paints one solid color (not a pattern, not unknown, not a colorant that paints nothing).</param>
/// <param name="HasRgb">Whether <paramref name="Red"/>, <paramref name="Green"/>, and <paramref name="Blue"/> are known.</param>
/// <param name="Red">The sRGB red channel, 0 to 1.</param>
/// <param name="Green">The sRGB green channel, 0 to 1.</param>
/// <param name="Blue">The sRGB blue channel, 0 to 1.</param>
/// <param name="PaintsNothing">Whether the color is the <c>None</c> colorant, which leaves what is behind it as it is.</param>
internal readonly record struct ResolvedColor(bool IsSolid, bool HasRgb, double Red, double Green, double Blue, bool PaintsNothing = false)
{
    /// <summary>
    ///     The slack added to a tolerance, so that a difference that is the tolerance up to the rounding of a
    ///     floating-point subtraction (1 − 0.97 is 0.030000000000000027) still matches.
    /// </summary>
    private const double Slack = 1e-9;

    /// <summary>
    ///     Gets the white of an unpainted page.
    /// </summary>
    internal static ResolvedColor White { get; } = new(true, true, 1, 1, 1);

    /// <summary>
    ///     Gets a solid color whose value is not known (a short operand list, a tint transform that cannot be
    ///     evaluated).
    /// </summary>
    internal static ResolvedColor SolidUnknown { get; } = new(true, false, 0, 0, 0);

    /// <summary>
    ///     Gets the color of the <c>None</c> colorant, which paints nothing.
    /// </summary>
    internal static ResolvedColor Nothing { get; } = new(false, false, 0, 0, 0, true);

    /// <summary>
    ///     Determines whether two colors are known and every channel differs by at most a tolerance.
    /// </summary>
    /// <param name="other">The other color.</param>
    /// <param name="tolerance">The largest accepted difference of one channel, 0 to 1.</param>
    /// <returns><see langword="true"/> when both colors are known and close.</returns>
    internal bool Matches(ResolvedColor other, double tolerance) =>
        HasRgb && other.HasRgb &&
        Math.Abs(Red - other.Red) <= tolerance + Slack &&
        Math.Abs(Green - other.Green) <= tolerance + Slack &&
        Math.Abs(Blue - other.Blue) <= tolerance + Slack;

    /// <summary>
    ///     Computes the WCAG 2.x contrast ratio of this color and another.
    /// </summary>
    /// <param name="other">The other color.</param>
    /// <returns>The ratio, 1 to 21; <see cref="double.PositiveInfinity"/> when either color is not known.</returns>
    internal double ContrastWith(ResolvedColor other) =>
        HasRgb && other.HasRgb
            ? ColorConversions.ContrastRatio(
                ColorConversions.RelativeLuminance(Red, Green, Blue),
                ColorConversions.RelativeLuminance(other.Red, other.Green, other.Blue))
            : double.PositiveInfinity;

    /// <summary>
    ///     Composites this color over a background with a constant alpha.
    /// </summary>
    /// <param name="background">The background.</param>
    /// <param name="alpha">The constant alpha, 0 to 1.</param>
    /// <returns>The blended color; unknown when either color is unknown.</returns>
    internal ResolvedColor Over(ResolvedColor background, double alpha) => Over(background, alpha, PdfBlendMode.Normal);

    /// <summary>
    ///     Composites this color over an opaque background with a constant alpha under a blend mode (ISO 32000-2
    ///     §11.3.6): <c>(1 − α) × background + α × B(background, this)</c>.
    /// </summary>
    /// <param name="background">The background.</param>
    /// <param name="alpha">The constant alpha, 0 to 1.</param>
    /// <param name="mode">The blend mode.</param>
    /// <returns>The blended color; unknown when either color is unknown.</returns>
    internal ResolvedColor Over(ResolvedColor background, double alpha, PdfBlendMode mode)
    {
        if (!HasRgb || !background.HasRgb)
        {
            return SolidUnknown;
        }

        var (red, green, blue) = BlendModes.Composite(mode, (background.Red, background.Green, background.Blue), (Red, Green, Blue), alpha);
        return new ResolvedColor(true, true, red, green, blue);
    }
}

/// <summary>
///     Reduces the colors of a content run to <see cref="ResolvedColor"/> values in a common space (sRGB), and caches
///     the color spaces it reads, for the hidden-text heuristics.
/// </summary>
/// <remarks>
///     <para>
///         <b>Conversions.</b> DeviceGray and DeviceRGB are sRGB as they are; DeviceCMYK uses
///         <c>(1 − c) × (1 − k)</c> per channel. CalGray, CalRGB, and Lab are converted through CIE XYZ with the
///         parameters of the color space (gamma, matrix, white point, and the range of <c>a</c> and <c>b</c>) and
///         adapted to the D65 white of sRGB (see <see cref="ColorConversions"/>); the black point is ignored. An ICC
///         based space is converted through its <c>/Alternate</c> space when it has one with <c>/N</c> components,
///         else by <c>/N</c> as gray, RGB, or CMYK (the profile is not evaluated); a profile with a <c>/Range</c>
///         other than 0 to 1 is unknown. An indexed space looks up its palette entry
///         (<see cref="PdfColorSpace.TryToAlternate"/>) and converts it by the base space. A separation or DeviceN
///         color goes through its tint transform to the alternate space
///         (<see cref="PdfColorSpace.TryToAlternate"/>) and then by that space; when the transform cannot be
///         evaluated, tints that are all 0 (no ink) are the paper color (white) and any other tints are unknown. A
///         colorant named <c>None</c> (a separation of it, or a DeviceN whose colorants are all <c>None</c>) paints
///         nothing (<see cref="ResolvedColor.PaintsNothing"/>). A pattern, a color space the resources do not define,
///         and a damaged color space are not solid. Spaces nest at most <see cref="MaxDepth"/> levels. Anything
///         that cannot be converted is a solid color of unknown value, which the heuristics never match.
///     </para>
///     <para>
///         The last color state is remembered, so glyph after glyph in one state costs a comparison; the color spaces
///         read are cached by identity, up to <see cref="MaxCachedSpaces"/>. Not thread-safe: one instance belongs to
///         one extractor.
///     </para>
/// </remarks>
internal sealed class ExtractionColors
{
    /// <summary>
    ///     The largest number of color spaces kept in the cache; the cache is cleared when it is full.
    /// </summary>
    internal const int MaxCachedSpaces = 64;

    /// <summary>
    ///     The deepest nesting of color spaces that is converted (an indexed space over a separation space over an ICC
    ///     based space is three levels).
    /// </summary>
    internal const int MaxDepth = 4;

    /// <summary>
    ///     The color space reader; reads resolved color space objects, so it needs no resources.
    /// </summary>
    private readonly ColorSpaceReader _reader;

    /// <summary>
    ///     The color spaces read so far, by identity of the object.
    /// </summary>
    private readonly Dictionary<PdfObject, PdfColorSpace> _spaces = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The color state resolved last.
    /// </summary>
    private PdfColorState? _lastState;

    /// <summary>
    ///     The result for <see cref="_lastState"/>.
    /// </summary>
    private ResolvedColor _lastColor;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ExtractionColors"/> class.
    /// </summary>
    /// <param name="resolver">The document that resolves references.</param>
    internal ExtractionColors(IPdfObjectResolver resolver) => _reader = new ColorSpaceReader(resolver, null);

    /// <summary>
    ///     Reduces a color state.
    /// </summary>
    /// <param name="state">The fill or stroke color of a graphics state.</param>
    /// <returns>The reduced color; not solid for a color that cannot be reduced.</returns>
    internal ResolvedColor Resolve(PdfColorState state)
    {
        if (ReferenceEquals(state, _lastState))
        {
            return _lastColor;
        }

        var color = state.RawColorSpace is { } space ? FromSpace(GetSpace(space), state.GetValues(), 0) : default;
        _lastState = state;
        _lastColor = color;
        return color;
    }

    /// <summary>
    ///     Reads a color space, once per object.
    /// </summary>
    /// <param name="space">The color space object.</param>
    /// <returns>The typed color space.</returns>
    private PdfColorSpace GetSpace(PdfObject space)
    {
        if (_spaces.TryGetValue(space, out var known))
        {
            return known;
        }

        if (_spaces.Count >= MaxCachedSpaces)
        {
            _spaces.Clear();
        }

        var info = _reader.Read(space) ?? new PdfColorSpace(PdfColorSpaceFamily.Unknown, null, space);
        _spaces[space] = info;
        return info;
    }

    /// <summary>
    ///     Reduces components of a color space.
    /// </summary>
    /// <param name="info">The color space.</param>
    /// <param name="values">The components.</param>
    /// <param name="depth">The nesting depth: the base of an indexed space or the alternate of another space is reduced one level deeper.</param>
    /// <returns>The reduced color.</returns>
    private static ResolvedColor FromSpace(PdfColorSpace info, double[] values, int depth)
    {
        if (depth >= MaxDepth)
        {
            return ResolvedColor.SolidUnknown;
        }

        return info.Family switch
        {
            PdfColorSpaceFamily.DeviceGray => FromComponents(1, values),
            PdfColorSpaceFamily.DeviceRgb => FromComponents(3, values),
            PdfColorSpaceFamily.DeviceCmyk => FromComponents(4, values),
            PdfColorSpaceFamily.CalGray or PdfColorSpaceFamily.CalRgb or PdfColorSpaceFamily.Lab when info is PdfCalibratedColorSpace calibrated => FromCalibrated(calibrated, values),
            PdfColorSpaceFamily.IccBased when info is PdfIccBasedColorSpace icc => FromIcc(icc, values, depth),
            PdfColorSpaceFamily.Indexed when info is PdfIndexedColorSpace indexed && depth == 0 => FromIndexed(indexed, values, depth),
            PdfColorSpaceFamily.Separation or PdfColorSpaceFamily.DeviceN when info is PdfSeparationColorSpace colorants => FromColorants(colorants, values, depth),
            PdfColorSpaceFamily.CalGray or PdfColorSpaceFamily.CalRgb or PdfColorSpaceFamily.Lab or PdfColorSpaceFamily.Indexed or PdfColorSpaceFamily.IccBased
                or PdfColorSpaceFamily.Separation or PdfColorSpaceFamily.DeviceN => ResolvedColor.SolidUnknown,
            _ => default,
        };
    }

    /// <summary>
    ///     Reduces the components of a gray, RGB, or CMYK color.
    /// </summary>
    /// <param name="count">The number of components: 1, 3, or 4; another count gives an unknown value.</param>
    /// <param name="values">The components.</param>
    /// <returns>The reduced color.</returns>
    private static ResolvedColor FromComponents(int count, double[] values)
    {
        if (values.Length < count || count is not (1 or 3 or 4))
        {
            return ResolvedColor.SolidUnknown;
        }

        switch (count)
        {
            case 1:
                var gray = Unit(values[0]);
                return new ResolvedColor(true, true, gray, gray, gray);
            case 3:
                return new ResolvedColor(true, true, Unit(values[0]), Unit(values[1]), Unit(values[2]));
            default:
                var black = 1 - Unit(values[3]);
                return new ResolvedColor(true, true, (1 - Unit(values[0])) * black, (1 - Unit(values[1])) * black, (1 - Unit(values[2])) * black);
        }
    }

    /// <summary>
    ///     Clips a component to 0 to 1; a number that is not finite is 0.
    /// </summary>
    /// <param name="value">The component.</param>
    /// <returns>The clipped value.</returns>
    private static double Unit(double value) => double.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0;

    /// <summary>
    ///     Reduces a CalGray, CalRGB, or Lab color through CIE XYZ.
    /// </summary>
    /// <param name="space">The color space.</param>
    /// <param name="values">The components.</param>
    /// <returns>The reduced color; solid with an unknown value when a parameter or component is unusable.</returns>
    private static ResolvedColor FromCalibrated(PdfCalibratedColorSpace space, double[] values)
    {
        var white = space.WhitePoint;
        if (values.Length < (space.ComponentCount ?? 0) || white.Count < 3)
        {
            return ResolvedColor.SolidUnknown;
        }

        switch (space.Family)
        {
            case PdfColorSpaceFamily.CalGray:
                var y = Math.Pow(Unit(values[0]), GetGamma(space, 0));
                return ColorConversions.XyzToSrgb(white[0] * y, white[1] * y, white[2] * y, white);
            case PdfColorSpaceFamily.CalRgb:
                return FromCalRgb(space, values);
            default:
                var range = space.Range is { Count: >= 4 } labRange ? labRange : [-100, 100, -100, 100];
                return ColorConversions.LabToSrgb(
                    values[0],
                    Math.Clamp(values[1], Math.Min(range[0], range[1]), Math.Max(range[0], range[1])),
                    Math.Clamp(values[2], Math.Min(range[2], range[3]), Math.Max(range[2], range[3])),
                    white);
        }
    }

    /// <summary>
    ///     Reduces a CalRGB color: the components are raised to the gamma and mixed by the matrix into XYZ.
    /// </summary>
    /// <param name="space">The CalRGB color space.</param>
    /// <param name="values">The three components.</param>
    /// <returns>The reduced color.</returns>
    private static ResolvedColor FromCalRgb(PdfCalibratedColorSpace space, double[] values)
    {
        var matrix = space.Matrix is { Count: >= 9 } given ? given : [1, 0, 0, 0, 1, 0, 0, 0, 1];
        var a = Math.Pow(Unit(values[0]), GetGamma(space, 0));
        var b = Math.Pow(Unit(values[1]), GetGamma(space, 1));
        var c = Math.Pow(Unit(values[2]), GetGamma(space, 2));
        return ColorConversions.XyzToSrgb(
            (matrix[0] * a) + (matrix[3] * b) + (matrix[6] * c),
            (matrix[1] * a) + (matrix[4] * b) + (matrix[7] * c),
            (matrix[2] * a) + (matrix[5] * b) + (matrix[8] * c),
            space.WhitePoint);
    }

    /// <summary>
    ///     Gets a gamma of a calibrated space.
    /// </summary>
    /// <param name="space">The color space.</param>
    /// <param name="index">The component's index.</param>
    /// <returns>The gamma; 1 when the space states none or an unusable one.</returns>
    private static double GetGamma(PdfCalibratedColorSpace space, int index) =>
        space.Gamma is { } gamma && index < gamma.Count && double.IsFinite(gamma[index]) && gamma[index] > 0 ? gamma[index] : 1;

    /// <summary>
    ///     Reduces an ICC based color: through its alternate space when it has one that fits, else by its number of
    ///     components.
    /// </summary>
    /// <param name="icc">The color space.</param>
    /// <param name="values">The components.</param>
    /// <param name="depth">The nesting depth.</param>
    /// <returns>The reduced color.</returns>
    private static ResolvedColor FromIcc(PdfIccBasedColorSpace icc, double[] values, int depth)
    {
        // Components outside 0 to 1 (a profile with a range of its own) are not read as a unit color
        if (icc.Range is { } range && range.Where((limit, index) => Math.Abs(limit - (index % 2)) > 1e-9).Any())
        {
            return ResolvedColor.SolidUnknown;
        }

        return icc.Alternate is { } alternate && alternate.ComponentCount == icc.N && alternate.Family != PdfColorSpaceFamily.Indexed
            ? FromSpace(alternate, values, depth + 1)
            : FromComponents(icc.N, values);
    }

    /// <summary>
    ///     Reduces an indexed color through its palette.
    /// </summary>
    /// <param name="indexed">The indexed color space.</param>
    /// <param name="values">The components: the index.</param>
    /// <param name="depth">The nesting depth.</param>
    /// <returns>The reduced color; solid with an unknown value when the palette cannot give the entry.</returns>
    private static ResolvedColor FromIndexed(PdfIndexedColorSpace indexed, double[] values, int depth)
    {
        if (values.Length < 1 || !double.IsFinite(values[0]) || indexed.Base.ComponentCount is not > 0)
        {
            return ResolvedColor.SolidUnknown;
        }

        var components = new double[indexed.Base.ComponentCount.Value];
        return indexed.TryToAlternate(values.AsSpan(0, 1), components)
            ? FromSpace(indexed.Base, components, depth + 1)
            : ResolvedColor.SolidUnknown;
    }

    /// <summary>
    ///     Reduces a separation or DeviceN color: its tints go through the tint transform to the alternate space.
    /// </summary>
    /// <param name="space">The color space.</param>
    /// <param name="values">The tints.</param>
    /// <param name="depth">The nesting depth.</param>
    /// <returns>
    ///     Nothing painted for the <c>None</c> colorant; the color of the alternate space the transform gives; else
    ///     white for tints that are all 0 (no ink), and an unknown solid color.
    /// </returns>
    private static ResolvedColor FromColorants(PdfSeparationColorSpace space, double[] values, int depth)
    {
        // The None colorant never produces a mark: a space of nothing else paints nothing
        if (space.Colorants.All(colorant => colorant.Value == "None"))
        {
            return ResolvedColor.Nothing;
        }

        var count = space.Colorants.Count;
        if (values.Length < count || space.Alternate.ComponentCount is not { } alternateCount)
        {
            return ResolvedColor.SolidUnknown;
        }

        var tints = new double[count];
        for (var index = 0; index < count; index++)
        {
            tints[index] = Unit(values[index]);
        }

        var alternate = new double[alternateCount];
        if (space.TryToAlternate(tints, alternate))
        {
            return FromSpace(space.Alternate, alternate, depth + 1);
        }

        // The transform cannot be evaluated: no ink at all leaves the paper
        return Array.TrueForAll(tints, tint => tint <= 0) ? ResolvedColor.White : ResolvedColor.SolidUnknown;
    }
}
