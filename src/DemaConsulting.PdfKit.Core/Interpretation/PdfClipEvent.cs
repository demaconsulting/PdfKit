namespace DemaConsulting.PdfKit;

/// <summary>
///     The event of a clipping path being intersected with the current clip, passed to
///     <see cref="PdfContentDevice.Clip"/>.
/// </summary>
/// <remarks>
///     The interpreter does not track the clipping region; a renderer intersects each reported path with its own clip
///     and restores the clip when the graphics state is restored (<c>Q</c>, the end of a form). An immutable value.
/// </remarks>
public readonly record struct PdfClipEvent
{
    /// <summary>
    ///     Gets the clipping path in page space.
    /// </summary>
    public required PdfPath Path { get; init; }

    /// <summary>
    ///     Gets the rule that decides which points are inside the path: from <c>W</c> or <c>W*</c>; nonzero winding
    ///     for bounding boxes and text.
    /// </summary>
    public PdfFillRule FillRule { get; init; }

    /// <summary>
    ///     Gets the source of the clip.
    /// </summary>
    public PdfClipKind Kind { get; init; }

    /// <summary>
    ///     Gets where the clip is applied: the painting operator, the <c>Do</c> of the form, or the <c>ET</c>.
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
}
