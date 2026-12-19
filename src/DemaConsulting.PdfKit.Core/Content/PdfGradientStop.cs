namespace DemaConsulting.PdfKit;

/// <summary>
///     One color stop of a gradient: the position along the gradient, the color there, and the opacity there.
/// </summary>
/// <remarks>
///     <para>
///         <strong>Use case.</strong> The <c>stop</c> element of an SVG <c>linearGradient</c> or <c>radialGradient</c>
///         (<c>offset</c>, <c>stop-color</c>, <c>stop-opacity</c>). A <see cref="PdfShading"/> blends linearly between
///         neighboring stops; two stops at the same offset make a hard edge.
///     </para>
///     <para>
///         An immutable record with value equality, thread-safe. The values are checked when the stop is created, so
///         a stop that exists is valid; the stops of one shading must also share one color space, which
///         <see cref="PdfShading"/> checks.
///     </para>
/// </remarks>
/// <example>
///     The stops of a gradient that fades from opaque red to transparent blue:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     PdfGradientStop[] stops =
///     [
///         new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)),
///         new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 1), opacity: 0),
///     ];
///     </code>
/// </example>
public sealed record PdfGradientStop
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfGradientStop"/> class.
    /// </summary>
    /// <param name="offset">The position along the gradient, 0 (the start) to 1 (the end).</param>
    /// <param name="color">The color at the position; any device color space.</param>
    /// <param name="opacity">The opacity at the position, 0 (transparent) to 1 (opaque, the default).</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="offset"/> or <paramref name="opacity"/> is not a number between 0 and 1.
    /// </exception>
    public PdfGradientStop(double offset, PdfColor color, double opacity = 1.0)
    {
        Offset = CheckUnit(offset, nameof(offset));
        Color = color;
        Opacity = CheckUnit(opacity, nameof(opacity));
    }

    /// <summary>
    ///     Gets the position along the gradient, from 0 (the start) to 1 (the end).
    /// </summary>
    public double Offset { get; }

    /// <summary>
    ///     Gets the color at the position.
    /// </summary>
    public PdfColor Color { get; }

    /// <summary>
    ///     Gets the opacity at the position, from 0 (transparent) to 1 (opaque).
    /// </summary>
    public double Opacity { get; }

    /// <summary>
    ///     Returns a value after checking that it lies between 0 and 1.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="name">The parameter name reported for an invalid value.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is outside 0 to 1 or not a number.</exception>
    private static double CheckUnit(double value, string name) =>
        value is >= 0 and <= 1
            ? value
            : throw new ArgumentOutOfRangeException(name, value, "The value must be a number between 0 and 1.");
}
