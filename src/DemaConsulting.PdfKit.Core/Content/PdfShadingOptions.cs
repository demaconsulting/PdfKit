namespace DemaConsulting.PdfKit;

/// <summary>
///     The optional parameters of a <see cref="PdfShading"/>: whether the gradient extends beyond its start and end.
/// </summary>
/// <remarks>
///     <para>
///         The gradient is defined between its start and its end (the two points of an axial shading, the two circles
///         of a radial one). With an extension, the color of the first or last stop continues beyond that end, as the
///         SVG spread method <c>pad</c> does; without it, nothing is painted there (ISO 32000-2 §8.7.4.5.3, the
///         <c>/Extend</c> entry). The SVG spread methods <c>reflect</c> and <c>repeat</c> are not supported.
///     </para>
///     <para>
///         An immutable record with value equality, thread-safe to read; use <see langword="with"/> to change a copy.
///     </para>
/// </remarks>
/// <example>
///     A gradient that paints only between its start and end:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     var shading = PdfShading.Axial(
///         (72, 0),
///         (272, 0),
///         [new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)), new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 1))],
///         new PdfShadingOptions { ExtendStart = false, ExtendEnd = false });
///     </code>
/// </example>
public sealed record PdfShadingOptions
{
    /// <summary>
    ///     Gets the default options: the gradient extends beyond both ends (SVG <c>spreadMethod="pad"</c>).
    /// </summary>
    public static PdfShadingOptions Default { get; } = new();

    /// <summary>
    ///     Gets a value indicating whether the color of the first stop continues beyond the start, written as the
    ///     first value of <c>/Extend</c>; <see langword="true"/> by default.
    /// </summary>
    public bool ExtendStart { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether the color of the last stop continues beyond the end, written as the
    ///     second value of <c>/Extend</c>; <see langword="true"/> by default.
    /// </summary>
    public bool ExtendEnd { get; init; } = true;
}
