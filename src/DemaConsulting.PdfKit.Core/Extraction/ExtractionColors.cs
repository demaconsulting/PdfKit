using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A color reduced to what the hidden-text heuristics need: whether it paints a solid color at all and, when it can
///     be converted cheaply, the approximate sRGB value.
/// </summary>
/// <param name="IsSolid">Whether the color paints one solid color (not a pattern, not unknown, not a colorant that paints nothing).</param>
/// <param name="HasRgb">Whether <paramref name="Red"/>, <paramref name="Green"/>, and <paramref name="Blue"/> are known.</param>
/// <param name="Red">The red channel, 0 to 1.</param>
/// <param name="Green">The green channel, 0 to 1.</param>
/// <param name="Blue">The blue channel, 0 to 1.</param>
internal readonly record struct ResolvedColor(bool IsSolid, bool HasRgb, double Red, double Green, double Blue)
{
    /// <summary>
    ///     Gets the white of an unpainted page.
    /// </summary>
    internal static ResolvedColor White { get; } = new(true, true, 1, 1, 1);

    /// <summary>
    ///     Gets a solid color whose value is not known (a spot color, a Lab color, a short operand list).
    /// </summary>
    internal static ResolvedColor SolidUnknown { get; } = new(true, false, 0, 0, 0);

    /// <summary>
    ///     Determines whether two colors are known and every channel differs by at most a tolerance.
    /// </summary>
    /// <param name="other">The other color.</param>
    /// <param name="tolerance">The largest accepted difference of one channel, 0 to 1.</param>
    /// <returns><see langword="true"/> when both colors are known and close.</returns>
    internal bool Matches(ResolvedColor other, double tolerance) =>
        HasRgb && other.HasRgb &&
        Math.Abs(Red - other.Red) <= tolerance &&
        Math.Abs(Green - other.Green) <= tolerance &&
        Math.Abs(Blue - other.Blue) <= tolerance;

    /// <summary>
    ///     Composites this color over a background with a constant alpha.
    /// </summary>
    /// <param name="background">The background.</param>
    /// <param name="alpha">The constant alpha, 0 to 1.</param>
    /// <returns>The blended color; unknown when either color is unknown.</returns>
    internal ResolvedColor Over(ResolvedColor background, double alpha)
    {
        if (!HasRgb || !background.HasRgb)
        {
            return SolidUnknown;
        }

        var a = Math.Clamp(alpha, 0, 1);
        return new ResolvedColor(
            true,
            true,
            (a * Red) + ((1 - a) * background.Red),
            (a * Green) + ((1 - a) * background.Green),
            (a * Blue) + ((1 - a) * background.Blue));
    }
}

/// <summary>
///     Reduces the colors of a content run to <see cref="ResolvedColor"/> values, with the cheap conversions the
///     hidden-text heuristics use, and caches the color spaces it reads.
/// </summary>
/// <remarks>
///     <para>
///         <b>Conversions.</b> DeviceGray, CalGray, DeviceRGB, and CalRGB are taken as gray and RGB (the calibration
///         is ignored); DeviceCMYK uses <c>(1 − c) × (1 − k)</c> per channel; an ICC based space is converted by its
///         number of components (<c>/N</c> 1, 3, or 4) as gray, RGB, or CMYK, which is its alternate space (the
///         profile is not evaluated); an indexed space looks up its palette entry and converts it by the base space.
///         Lab, separation, and DeviceN colors paint a solid color of unknown value (a colorant named <c>None</c>
///         paints nothing); a pattern, a color space the resources do not define, and a damaged color space are not
///         solid. Nothing is evaluated: no tint transform, no profile, no calibration.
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
    ///     The color space reader; reads resolved color space objects, so it needs no resources.
    /// </summary>
    private readonly ColorSpaceReader _reader;

    /// <summary>
    ///     The color spaces read so far, by identity of the object.
    /// </summary>
    private readonly Dictionary<PdfObject, PdfColorSpaceInfo> _spaces = new(ReferenceEqualityComparer.Instance);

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

        var color = state.ColorSpace is { } space ? FromSpace(GetSpace(space), state.GetValues(), 0) : default;
        _lastState = state;
        _lastColor = color;
        return color;
    }

    /// <summary>
    ///     Reads a color space, once per object.
    /// </summary>
    /// <param name="space">The color space object.</param>
    /// <returns>The typed color space.</returns>
    private PdfColorSpaceInfo GetSpace(PdfObject space)
    {
        if (_spaces.TryGetValue(space, out var known))
        {
            return known;
        }

        if (_spaces.Count >= MaxCachedSpaces)
        {
            _spaces.Clear();
        }

        var info = _reader.Read(space) ?? new PdfColorSpaceInfo(PdfColorSpaceFamily.Unknown, null, space);
        _spaces[space] = info;
        return info;
    }

    /// <summary>
    ///     Reduces components of a color space.
    /// </summary>
    /// <param name="info">The color space.</param>
    /// <param name="values">The components.</param>
    /// <param name="depth">The nesting depth: an indexed space's base is reduced at depth 1.</param>
    /// <returns>The reduced color.</returns>
    private static ResolvedColor FromSpace(PdfColorSpaceInfo info, double[] values, int depth) => info.Family switch
    {
        PdfColorSpaceFamily.DeviceGray or PdfColorSpaceFamily.CalGray => FromComponents(1, values),
        PdfColorSpaceFamily.DeviceRgb or PdfColorSpaceFamily.CalRgb => FromComponents(3, values),
        PdfColorSpaceFamily.DeviceCmyk => FromComponents(4, values),
        PdfColorSpaceFamily.IccBased when info is PdfIccBasedColorSpace icc => FromComponents(icc.N, values),
        PdfColorSpaceFamily.Indexed when info is PdfIndexedColorSpace indexed && depth == 0 => FromIndexed(indexed, values),
        PdfColorSpaceFamily.Separation when info is PdfSeparationColorSpace separation => FromColorants(separation, any: false),
        PdfColorSpaceFamily.DeviceN when info is PdfSeparationColorSpace deviceN => FromColorants(deviceN, any: true),
        PdfColorSpaceFamily.Lab or PdfColorSpaceFamily.Indexed or PdfColorSpaceFamily.IccBased => ResolvedColor.SolidUnknown,
        _ => default,
    };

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

        static double Unit(double value) => double.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0;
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
    ///     Reduces an indexed color through its palette.
    /// </summary>
    /// <param name="indexed">The indexed color space.</param>
    /// <param name="values">The components: the index.</param>
    /// <returns>The reduced color; solid with an unknown value when the palette cannot give the entry.</returns>
    private static ResolvedColor FromIndexed(PdfIndexedColorSpace indexed, double[] values)
    {
        if (values.Length < 1 || !double.IsFinite(values[0]) || indexed.Base.ComponentCount is null or <= 0)
        {
            return ResolvedColor.SolidUnknown;
        }

        // The palette holds one byte per component of each entry
        var count = indexed.Base.ComponentCount.Value;
        var index = (int)Math.Clamp(Math.Round(values[0]), 0, indexed.HighValue);
        var offset = (long)index * count;
        var lookup = indexed.Lookup.Span;
        if (offset + count > lookup.Length)
        {
            return ResolvedColor.SolidUnknown;
        }

        var components = new double[count];
        for (var component = 0; component < count; component++)
        {
            components[component] = lookup[(int)offset + component] / 255.0;
        }

        return FromSpace(indexed.Base, components, 1);
    }

    /// <summary>
    ///     Reduces a separation or DeviceN color: it paints a solid color of unknown value unless its colorants are
    ///     <c>None</c>.
    /// </summary>
    /// <param name="space">The color space.</param>
    /// <param name="any">Whether one colorant that is not <c>None</c> suffices (DeviceN) or the only colorant must not be (separation).</param>
    /// <returns>A solid color of unknown value; not solid when the colorants paint nothing.</returns>
    private static ResolvedColor FromColorants(PdfSeparationColorSpace space, bool any)
    {
        var paints = any
            ? space.Colorants.Any(colorant => colorant.Value != "None")
            : space.Colorants.Count > 0 && space.Colorants[0].Value != "None";
        return paints ? ResolvedColor.SolidUnknown : default;
    }
}
