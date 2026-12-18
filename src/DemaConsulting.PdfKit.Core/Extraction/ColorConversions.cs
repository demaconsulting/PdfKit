namespace DemaConsulting.PdfKit;

/// <summary>
///     The conversions of the hidden-text color heuristics: CIE based colors to sRGB, and the WCAG relative luminance
///     of an sRGB color. Nothing is rendered and no ICC profile is read; the conversions are approximations good enough
///     to tell a color from its background.
/// </summary>
/// <remarks>
///     <para>
///         <b>Common space.</b> Every color the heuristics compare is first reduced to sRGB (see
///         <see cref="ExtractionColors"/>). A CIE XYZ color of a calibrated space (CalGray, CalRGB, Lab) is adapted
///         from the space's white point to the D65 white of sRGB by scaling each of X, Y, and Z by the ratio of the
///         two white points (a simple scaling of each axis), then converted with the sRGB matrix and the sRGB transfer
///         function and clamped to 0 to 1. A color at the white point of its space (CalGray 1, CalRGB 1 1 1 with the
///         usual matrix, Lab with L = 100 and a = b = 0) is therefore white.
///     </para>
///     <para>
///         Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class ColorConversions
{
    /// <summary>
    ///     The X of the D65 white point of sRGB.
    /// </summary>
    private const double D65X = 0.95047;

    /// <summary>
    ///     The Z of the D65 white point of sRGB (its Y is 1).
    /// </summary>
    private const double D65Z = 1.08883;

    /// <summary>
    ///     The value below which the CIE Lab function is linear (6/29 cubed's root).
    /// </summary>
    private const double LabKnee = 6.0 / 29.0;

    /// <summary>
    ///     Converts CIE XYZ values relative to a white point to a solid sRGB color.
    /// </summary>
    /// <param name="x">The X value.</param>
    /// <param name="y">The Y value.</param>
    /// <param name="z">The Z value.</param>
    /// <param name="white">The white point of the color's space (X, Y, Z); each value must be positive.</param>
    /// <returns>The color; solid with an unknown value when a number is not finite or the white point is unusable.</returns>
    internal static ResolvedColor XyzToSrgb(double x, double y, double z, IReadOnlyList<double> white)
    {
        if (white.Count < 3 || white[0] <= 0 || white[1] <= 0 || white[2] <= 0 ||
            !double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z) ||
            !double.IsFinite(white[0]) || !double.IsFinite(white[1]) || !double.IsFinite(white[2]))
        {
            return ResolvedColor.SolidUnknown;
        }

        // Adapt to D65 by scaling X, Y, and Z by the ratio of the white points, then convert to linear sRGB
        var xs = x * D65X / white[0];
        var ys = y / white[1];
        var zs = z * D65Z / white[2];
        var red = (3.2404542 * xs) - (1.5371385 * ys) - (0.4985314 * zs);
        var green = (-0.9692660 * xs) + (1.8760108 * ys) + (0.0415560 * zs);
        var blue = (0.0556434 * xs) - (0.2040259 * ys) + (1.0572252 * zs);
        return new ResolvedColor(true, true, Encode(red), Encode(green), Encode(blue));
    }

    /// <summary>
    ///     Converts a CIE L*a*b* color to a solid sRGB color.
    /// </summary>
    /// <param name="lightness">L*, clipped to 0 to 100.</param>
    /// <param name="a">a*.</param>
    /// <param name="b">b*.</param>
    /// <param name="white">The white point of the Lab space.</param>
    /// <returns>The color; solid with an unknown value when a number is not finite or the white point is unusable.</returns>
    internal static ResolvedColor LabToSrgb(double lightness, double a, double b, IReadOnlyList<double> white)
    {
        if (!double.IsFinite(lightness) || !double.IsFinite(a) || !double.IsFinite(b) || white.Count < 3)
        {
            return ResolvedColor.SolidUnknown;
        }

        var m = (Math.Clamp(lightness, 0, 100) + 16) / 116;
        var l = m + (a / 500);
        var n = m - (b / 200);
        return XyzToSrgb(white[0] * Inverse(l), white[1] * Inverse(m), white[2] * Inverse(n), white);
    }

    /// <summary>
    ///     Computes the WCAG 2.x relative luminance of an sRGB color.
    /// </summary>
    /// <param name="red">The red channel, 0 to 1.</param>
    /// <param name="green">The green channel, 0 to 1.</param>
    /// <param name="blue">The blue channel, 0 to 1.</param>
    /// <returns>The relative luminance, 0 (black) to 1 (white).</returns>
    internal static double RelativeLuminance(double red, double green, double blue) =>
        (0.2126 * Linearize(red)) + (0.7152 * Linearize(green)) + (0.0722 * Linearize(blue));

    /// <summary>
    ///     Computes the WCAG 2.x contrast ratio of two relative luminances.
    /// </summary>
    /// <param name="first">The first relative luminance.</param>
    /// <param name="second">The second relative luminance.</param>
    /// <returns>(lighter + 0.05) / (darker + 0.05): 1 for equal luminances, 21 for black and white.</returns>
    internal static double ContrastRatio(double first, double second) =>
        (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);

    /// <summary>
    ///     Applies the sRGB transfer function to a linear value and clamps the result to 0 to 1.
    /// </summary>
    /// <param name="linear">The linear value.</param>
    /// <returns>The encoded value.</returns>
    internal static double Encode(double linear)
    {
        var value = Math.Clamp(linear, 0, 1);
        return value <= 0.0031308 ? 12.92 * value : (1.055 * Math.Pow(value, 1 / 2.4)) - 0.055;
    }

    /// <summary>
    ///     Inverts the sRGB transfer function.
    /// </summary>
    /// <param name="encoded">The encoded value, clamped to 0 to 1.</param>
    /// <returns>The linear value.</returns>
    private static double Linearize(double encoded)
    {
        var value = Math.Clamp(encoded, 0, 1);
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    /// <summary>
    ///     The inverse of the nonlinear function of CIE Lab.
    /// </summary>
    /// <param name="value">The encoded value.</param>
    /// <returns>The relative XYZ component.</returns>
    private static double Inverse(double value) =>
        value >= LabKnee ? value * value * value : 108.0 / 841.0 * (value - (4.0 / 29.0));
}
