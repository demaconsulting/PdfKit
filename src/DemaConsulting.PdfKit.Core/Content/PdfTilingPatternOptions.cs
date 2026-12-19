namespace DemaConsulting.PdfKit;

/// <summary>
///     The optional parameters of a <see cref="PdfTilingPattern"/>: the distance between cells and the matrix of the
///     pattern.
/// </summary>
/// <remarks>
///     <para>
///         A tiling pattern repeats its cell by <see cref="XStep"/> horizontally and <see cref="YStep"/> vertically
///         in pattern space (ISO 32000-2 §8.7.3.2). Without values the steps are the width and height of the cell, so
///         the cells touch; larger steps leave gaps and smaller steps overlap the cells. <see cref="Matrix"/> places
///         the pattern space in the coordinate system the pattern is used in, like the SVG attribute
///         <c>patternTransform</c>: it is applied before the matrix that
///         <see cref="PdfContentBuilder.SetFillPattern(PdfTilingPattern, PdfMatrix?)"/> takes.
///     </para>
///     <para>
///         An immutable record with value equality, thread-safe to read; use <see langword="with"/> to change a copy.
///     </para>
/// </remarks>
/// <example>
///     A pattern that repeats every 12 by 12 units although its cell is 10 by 10, rotated by 30 degrees:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     var options = new PdfTilingPatternOptions
///     {
///         XStep = 12,
///         YStep = 12,
///         Matrix = PdfMatrix.Rotation(30),
///     };
///     var pattern = PdfTilingPattern.Colored(
///         PdfRectangle.FromSize(0, 0, 10, 10),
///         cell => cell.SetFillColor(PdfColor.FromRgb(0.8, 0.2, 0.2)).Rectangle(0, 0, 10, 10).Fill(),
///         options);
///     </code>
/// </example>
public sealed record PdfTilingPatternOptions
{
    /// <summary>
    ///     The horizontal distance between cells, or <see langword="null"/> for the width of the cell.
    /// </summary>
    private readonly double? _xStep;

    /// <summary>
    ///     The vertical distance between cells, or <see langword="null"/> for the height of the cell.
    /// </summary>
    private readonly double? _yStep;

    /// <summary>
    ///     Gets the default options: the steps are the size of the cell and the matrix is the identity.
    /// </summary>
    public static PdfTilingPatternOptions Default { get; } = new();

    /// <summary>
    ///     Gets the horizontal distance between the origins of neighboring cells in pattern space, written as
    ///     <c>/XStep</c>; <see langword="null"/> (the default) for the width of the cell.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown on init when the value is not a finite number greater than zero.
    /// </exception>
    public double? XStep
    {
        get => _xStep;
        init => _xStep = CheckStep(value, nameof(value));
    }

    /// <summary>
    ///     Gets the vertical distance between the origins of neighboring cells in pattern space, written as
    ///     <c>/YStep</c>; <see langword="null"/> (the default) for the height of the cell.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown on init when the value is not a finite number greater than zero.
    /// </exception>
    public double? YStep
    {
        get => _yStep;
        init => _yStep = CheckStep(value, nameof(value));
    }

    /// <summary>
    ///     Gets the matrix from pattern space to the coordinate system the pattern is used in (for SVG, the
    ///     <c>patternTransform</c>); <see cref="PdfMatrix.Identity"/> by default.
    /// </summary>
    public PdfMatrix Matrix { get; init; } = PdfMatrix.Identity;

    /// <summary>
    ///     Returns a step after checking that it is positive and finite.
    /// </summary>
    /// <param name="value">The step, or <see langword="null"/>.</param>
    /// <param name="name">The parameter name reported for an invalid value.</param>
    /// <returns>The step.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the step is not a finite number greater than zero.</exception>
    private static double? CheckStep(double? value, string name) =>
        value is null || (double.IsFinite(value.Value) && value.Value > 0)
            ? value
            : throw new ArgumentOutOfRangeException(name, value, "The step must be a finite number greater than zero.");
}
