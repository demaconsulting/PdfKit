using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Evaluates the blend modes of ISO 32000-2 §11.3.5 on two known colors, for the hidden-text heuristics: it computes
///     the color that a glyph shows over its background.
/// </summary>
/// <remarks>
///     <para>
///         The formulas are those of the standard: the twelve separable modes combine each channel of the backdrop
///         <c>cb</c> and the source <c>cs</c> on its own; the four non-separable modes (Hue, Saturation, Color,
///         Luminosity) combine hue, saturation, and luminosity through the <c>Lum</c>, <c>Sat</c>, <c>ClipColor</c>,
///         <c>SetLum</c>, and <c>SetSat</c> functions. Channels are sRGB values from 0 to 1, with no gamma conversion,
///         and the backdrop is opaque, so the result of painting with constant alpha α is
///         <c>(1 − α) × cb + α × B(cb, cs)</c> (§11.3.6). No pixel is decoded or rendered: only the colors of one
///         glyph and one background are combined.
///     </para>
///     <para>
///         Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class BlendModes
{
    /// <summary>
    ///     The weight of the red channel in the luminosity of a color (<c>Lum</c>).
    /// </summary>
    private const double LumRed = 0.3;

    /// <summary>
    ///     The weight of the green channel in the luminosity of a color.
    /// </summary>
    private const double LumGreen = 0.59;

    /// <summary>
    ///     The weight of the blue channel in the luminosity of a color.
    /// </summary>
    private const double LumBlue = 0.11;

    /// <summary>
    ///     Resolves the value of the <c>/BM</c> entry of a graphics state to a blend mode.
    /// </summary>
    /// <remarks>
    ///     A name is matched case-sensitively against the sixteen mode names; <c>Compatible</c> is Normal. An array
    ///     (the standard allows a list of modes in order of preference) resolves to its first recognized name; items
    ///     that are not names or not recognized are skipped.
    /// </remarks>
    /// <param name="raw">The raw value; may be null.</param>
    /// <param name="mode">The blend mode, when the value is recognized.</param>
    /// <returns><see langword="true"/> when a mode was recognized.</returns>
    internal static bool TryResolve(PdfObject? raw, out PdfBlendMode mode)
    {
        mode = PdfBlendMode.Normal;
        if (raw is PdfName name)
        {
            return TryResolveName(name.Value, out mode);
        }

        if (raw is PdfArray array)
        {
            foreach (var item in array)
            {
                if (item is PdfName itemName && TryResolveName(itemName.Value, out mode))
                {
                    return true;
                }
            }
        }

        mode = PdfBlendMode.Normal;
        return false;
    }

    /// <summary>
    ///     Computes the color a source color shows over an opaque backdrop under a blend mode with a constant alpha.
    /// </summary>
    /// <param name="mode">The blend mode.</param>
    /// <param name="backdrop">The backdrop color.</param>
    /// <param name="source">The source color.</param>
    /// <param name="alpha">The constant alpha of the source, 0 to 1.</param>
    /// <returns>The resulting color: <c>(1 − α) × backdrop + α × B(backdrop, source)</c>.</returns>
    internal static (double Red, double Green, double Blue) Composite(
        PdfBlendMode mode,
        (double Red, double Green, double Blue) backdrop,
        (double Red, double Green, double Blue) source,
        double alpha)
    {
        var a = Math.Clamp(alpha, 0, 1);
        var blended = Blend(mode, backdrop, source);
        return (
            ((1 - a) * backdrop.Red) + (a * blended.Red),
            ((1 - a) * backdrop.Green) + (a * blended.Green),
            ((1 - a) * backdrop.Blue) + (a * blended.Blue));
    }

    /// <summary>
    ///     Computes the blend function <c>B(cb, cs)</c> of a mode for a backdrop color and a source color.
    /// </summary>
    /// <param name="mode">The blend mode.</param>
    /// <param name="backdrop">The backdrop color <c>Cb</c>.</param>
    /// <param name="source">The source color <c>Cs</c>.</param>
    /// <returns>The blended color.</returns>
    internal static (double Red, double Green, double Blue) Blend(
        PdfBlendMode mode,
        (double Red, double Green, double Blue) backdrop,
        (double Red, double Green, double Blue) source) => mode switch
        {
            PdfBlendMode.Hue => SetLum(SetSat(source, Sat(backdrop)), Lum(backdrop)),
            PdfBlendMode.Saturation => SetLum(SetSat(backdrop, Sat(source)), Lum(backdrop)),
            PdfBlendMode.Color => SetLum(source, Lum(backdrop)),
            PdfBlendMode.Luminosity => SetLum(backdrop, Lum(source)),
            _ => (
                BlendChannel(mode, backdrop.Red, source.Red),
                BlendChannel(mode, backdrop.Green, source.Green),
                BlendChannel(mode, backdrop.Blue, source.Blue)),
        };

    /// <summary>
    ///     Computes the blend function of a separable mode for one channel.
    /// </summary>
    /// <param name="mode">The blend mode; Normal and the non-separable modes give the source.</param>
    /// <param name="cb">The backdrop channel.</param>
    /// <param name="cs">The source channel.</param>
    /// <returns>The blended channel.</returns>
    internal static double BlendChannel(PdfBlendMode mode, double cb, double cs) => mode switch
    {
        PdfBlendMode.Multiply => cb * cs,
        PdfBlendMode.Screen => cb + cs - (cb * cs),
        PdfBlendMode.Overlay => Overlay(cb, cs),
        PdfBlendMode.Darken => Math.Min(cb, cs),
        PdfBlendMode.Lighten => Math.Max(cb, cs),
        PdfBlendMode.ColorDodge => ColorDodge(cb, cs),
        PdfBlendMode.ColorBurn => ColorBurn(cb, cs),
        PdfBlendMode.HardLight => HardLight(cb, cs),
        PdfBlendMode.SoftLight => SoftLight(cb, cs),
        PdfBlendMode.Difference => Math.Abs(cb - cs),
        PdfBlendMode.Exclusion => cb + cs - (2 * cb * cs),
        _ => cs,
    };

    /// <summary>
    ///     Computes the luminosity of a color: <c>0.3 R + 0.59 G + 0.11 B</c>.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <returns>The luminosity.</returns>
    internal static double Lum((double Red, double Green, double Blue) color) =>
        (LumRed * color.Red) + (LumGreen * color.Green) + (LumBlue * color.Blue);

    /// <summary>
    ///     Computes the saturation of a color: the largest channel less the smallest.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <returns>The saturation.</returns>
    internal static double Sat((double Red, double Green, double Blue) color) =>
        Math.Max(color.Red, Math.Max(color.Green, color.Blue)) - Math.Min(color.Red, Math.Min(color.Green, color.Blue));

    /// <summary>
    ///     Moves a color to a luminosity and brings it back into the gamut (<c>SetLum</c>).
    /// </summary>
    /// <param name="color">The color.</param>
    /// <param name="lum">The luminosity.</param>
    /// <returns>The color with the luminosity.</returns>
    internal static (double Red, double Green, double Blue) SetLum((double Red, double Green, double Blue) color, double lum)
    {
        var delta = lum - Lum(color);
        return ClipColor((color.Red + delta, color.Green + delta, color.Blue + delta));
    }

    /// <summary>
    ///     Scales the channels of a color into the gamut, keeping its luminosity (<c>ClipColor</c>).
    /// </summary>
    /// <param name="color">The color.</param>
    /// <returns>The color with every channel from 0 to 1.</returns>
    internal static (double Red, double Green, double Blue) ClipColor((double Red, double Green, double Blue) color)
    {
        var lum = Lum(color);
        var min = Math.Min(color.Red, Math.Min(color.Green, color.Blue));
        var max = Math.Max(color.Red, Math.Max(color.Green, color.Blue));
        var (red, green, blue) = color;
        if (min < 0)
        {
            red = lum + ((red - lum) * lum / (lum - min));
            green = lum + ((green - lum) * lum / (lum - min));
            blue = lum + ((blue - lum) * lum / (lum - min));
        }

        if (max > 1)
        {
            red = lum + ((red - lum) * (1 - lum) / (max - lum));
            green = lum + ((green - lum) * (1 - lum) / (max - lum));
            blue = lum + ((blue - lum) * (1 - lum) / (max - lum));
        }

        return (red, green, blue);
    }

    /// <summary>
    ///     Gives a color a saturation, keeping the order of its channels (<c>SetSat</c>).
    /// </summary>
    /// <param name="color">The color.</param>
    /// <param name="sat">The saturation.</param>
    /// <returns>The color with the saturation: the smallest channel becomes 0, the largest <paramref name="sat"/>.</returns>
    internal static (double Red, double Green, double Blue) SetSat((double Red, double Green, double Blue) color, double sat)
    {
        var max = Math.Max(color.Red, Math.Max(color.Green, color.Blue));
        var min = Math.Min(color.Red, Math.Min(color.Green, color.Blue));
        if (max <= min)
        {
            return (0, 0, 0);
        }

        var scale = sat / (max - min);
        return ((color.Red - min) * scale, (color.Green - min) * scale, (color.Blue - min) * scale);
    }

    /// <summary>
    ///     Matches the name of a blend mode.
    /// </summary>
    /// <param name="name">The name's value, without the slash.</param>
    /// <param name="mode">The mode.</param>
    /// <returns><see langword="true"/> for one of the sixteen names or <c>Compatible</c>.</returns>
    private static bool TryResolveName(string name, out PdfBlendMode mode)
    {
        PdfBlendMode? found = name switch
        {
            "Normal" or "Compatible" => PdfBlendMode.Normal,
            "Multiply" => PdfBlendMode.Multiply,
            "Screen" => PdfBlendMode.Screen,
            "Overlay" => PdfBlendMode.Overlay,
            "Darken" => PdfBlendMode.Darken,
            "Lighten" => PdfBlendMode.Lighten,
            "ColorDodge" => PdfBlendMode.ColorDodge,
            "ColorBurn" => PdfBlendMode.ColorBurn,
            "HardLight" => PdfBlendMode.HardLight,
            "SoftLight" => PdfBlendMode.SoftLight,
            "Difference" => PdfBlendMode.Difference,
            "Exclusion" => PdfBlendMode.Exclusion,
            "Hue" => PdfBlendMode.Hue,
            "Saturation" => PdfBlendMode.Saturation,
            "Color" => PdfBlendMode.Color,
            "Luminosity" => PdfBlendMode.Luminosity,
            _ => null,
        };

        mode = found ?? PdfBlendMode.Normal;
        return found.HasValue;
    }

    /// <summary>
    ///     Computes ColorDodge for one channel: the backdrop brightened by the source.
    /// </summary>
    /// <param name="cb">The backdrop channel.</param>
    /// <param name="cs">The source channel.</param>
    /// <returns>0 for a black backdrop, 1 for a white source, else <c>min(1, cb / (1 − cs))</c>.</returns>
    private static double ColorDodge(double cb, double cs)
    {
        if (cb <= 0)
        {
            return 0;
        }

        return cs >= 1 ? 1 : Math.Min(1, cb / (1 - cs));
    }

    /// <summary>
    ///     Computes ColorBurn for one channel: the backdrop darkened by the source.
    /// </summary>
    /// <param name="cb">The backdrop channel.</param>
    /// <param name="cs">The source channel.</param>
    /// <returns>1 for a white backdrop, 0 for a black source, else <c>1 − min(1, (1 − cb) / cs)</c>.</returns>
    private static double ColorBurn(double cb, double cs)
    {
        if (cb >= 1)
        {
            return 1;
        }

        return cs <= 0 ? 0 : 1 - Math.Min(1, (1 - cb) / cs);
    }

    /// <summary>
    ///     Computes Overlay for one channel: HardLight with the backdrop and the source swapped.
    /// </summary>
    /// <param name="cb">The backdrop channel.</param>
    /// <param name="cs">The source channel.</param>
    /// <returns>The blended channel.</returns>
    private static double Overlay(double cb, double cs) =>
        cb <= 0.5 ? cs * 2 * cb : cs + ((2 * cb) - 1) - (cs * ((2 * cb) - 1));

    /// <summary>
    ///     Computes HardLight for one channel: Multiply for a dark source, Screen for a light one.
    /// </summary>
    /// <param name="cb">The backdrop channel.</param>
    /// <param name="cs">The source channel.</param>
    /// <returns>The blended channel.</returns>
    private static double HardLight(double cb, double cs) =>
        cs <= 0.5 ? cb * 2 * cs : cb + ((2 * cs) - 1) - (cb * ((2 * cs) - 1));

    /// <summary>
    ///     Computes SoftLight for one channel: a softer HardLight.
    /// </summary>
    /// <param name="cb">The backdrop channel.</param>
    /// <param name="cs">The source channel.</param>
    /// <returns>The blended channel.</returns>
    private static double SoftLight(double cb, double cs)
    {
        if (cs <= 0.5)
        {
            return cb - ((1 - (2 * cs)) * cb * (1 - cb));
        }

        var d = cb <= 0.25 ? ((((16 * cb) - 12) * cb) + 4) * cb : Math.Sqrt(cb);
        return cb + (((2 * cs) - 1) * (d - cb));
    }
}
