namespace DemaConsulting.PdfKit;

/// <summary>
///     The event of a path being painted, passed to <see cref="PdfContentDevice.PaintPath"/>.
/// </summary>
/// <remarks>
///     One event per painting operator that fills or strokes (<c>S</c>, <c>s</c>, <c>f</c>, <c>F</c>, <c>f*</c>,
///     <c>B</c>, <c>B*</c>, <c>b</c>, <c>b*</c>); <c>n</c> paints nothing and is not reported here. Colors, line
///     width, and dash pattern are in <see cref="State"/>. An immutable value.
/// </remarks>
public readonly record struct PdfPathEvent
{
    /// <summary>
    ///     Gets the path in page space; a closing operator's implied close is included.
    /// </summary>
    public required PdfPath Path { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the path is filled with <see cref="PdfGraphicsState.FillColor"/>.
    /// </summary>
    public bool IsFilled { get; init; }

    /// <summary>
    ///     Gets the fill rule: even-odd for the starred operators, nonzero winding otherwise.
    /// </summary>
    public PdfFillRule FillRule { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the path is stroked with <see cref="PdfGraphicsState.StrokeColor"/>.
    /// </summary>
    public bool IsStroked { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the operator closed the last subpath before painting (<c>s</c>, <c>b</c>,
    ///     <c>b*</c>).
    /// </summary>
    public bool IsClosed { get; init; }

    /// <summary>
    ///     Gets where the painting operator is.
    /// </summary>
    public PdfContentLocation Location { get; init; }

    /// <summary>
    ///     Gets the graphics state in effect.
    /// </summary>
    public required PdfGraphicsState State { get; init; }

    /// <summary>
    ///     Gets the innermost open marked-content sequence, or null.
    /// </summary>
    public PdfMarkedContent? MarkedContent { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the painted path is inside optional content that is off; false unless the
    ///     document has optional content.
    /// </summary>
    public bool IsOptionalContentHidden { get; init; }
}
