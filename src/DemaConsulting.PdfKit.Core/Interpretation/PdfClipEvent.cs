namespace DemaConsulting.PdfKit;

/// <summary>
///     The event of a clipping path being intersected with the current clip, passed to
///     <see cref="PdfContentDevice.Clip"/>.
/// </summary>
/// <remarks>
///     The interpreter does not track the clipping region as a path; a renderer intersects each reported path with its
///     own clip and restores the clip when the graphics state is restored (<c>q</c> and <c>Q</c>, the end of a form).
///     The bounds of the clip are tracked in <see cref="PdfGraphicsState.ClipBounds"/>: the
///     <see cref="State"/> of this event already includes this clip. An immutable value.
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

    /// <summary>
    ///     Gets the glyphs of a text clip, or null for the other kinds.
    /// </summary>
    /// <remarks>
    ///     For <see cref="PdfClipKind.Text"/> (text shown in rendering mode 4 to 7, reported when the text object
    ///     ends), the glyph events of the text object in the order they were shown, the very events given to
    ///     <see cref="PdfContentDevice.ShowGlyph"/>: a renderer that has the glyph outlines clips with those, placed
    ///     by each glyph's <see cref="PdfGlyphEvent.TextRenderingMatrix"/>. <see cref="Path"/> still holds one
    ///     estimated rectangle per glyph (its <see cref="PdfGlyphEvent.Quad"/>), for a consumer that has no outlines.
    ///     Memory is bounded by <see cref="PdfInterpreterOptions.MaxGlyphs"/>. Equality of events compares this list by
    ///     reference.
    /// </remarks>
    public IReadOnlyList<PdfGlyphEvent>? Glyphs { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the clip is applied inside optional content that is off. The clip is
    ///     delivered and applied to the state either way (a clip in hidden content still clips what follows); this only
    ///     says where it came from.
    /// </summary>
    public bool IsOptionalContentHidden { get; init; }
}
