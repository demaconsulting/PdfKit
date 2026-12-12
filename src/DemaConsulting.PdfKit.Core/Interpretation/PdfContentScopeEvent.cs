using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The event of a content run beginning or ending — a page, a form XObject, a Type 3 glyph procedure, or an
///     operation list — passed to <see cref="PdfContentDevice.BeginContent"/> and
///     <see cref="PdfContentDevice.EndContent"/>.
/// </summary>
/// <remarks>
///     A renderer uses the pair to open and close a transparency group (<see cref="Group"/>) or to cache a form; a text
///     extractor can ignore it. Clipping to a form's bounding box is reported separately as a
///     <see cref="PdfClipEvent"/> of kind <see cref="PdfClipKind.FormBoundingBox"/>. An immutable value.
/// </remarks>
public readonly record struct PdfContentScopeEvent
{
    /// <summary>
    ///     Gets the content being run.
    /// </summary>
    public required PdfContentScope Scope { get; init; }

    /// <summary>
    ///     Gets the matrix the content adds: the form's <c>/Matrix</c>, the Type 3 glyph's matrix (font matrix ×
    ///     text rendering matrix without the CTM), or the initial transformation of the run; already included in
    ///     <see cref="PdfGraphicsState.Transform"/> of <see cref="State"/>.
    /// </summary>
    public PdfMatrix Matrix { get; init; }

    /// <summary>
    ///     Gets the bounding box in the content's own space: the form's <c>/BBox</c>, the Type 3 font's
    ///     <c>/FontBBox</c>, or the page's crop box; null when not known.
    /// </summary>
    public PdfRectangle? BoundingBox { get; init; }

    /// <summary>
    ///     Gets the transparency group dictionary (<c>/Group</c>) of a form or page, or null.
    /// </summary>
    public PdfDictionary? Group { get; init; }

    /// <summary>
    ///     Gets the location: the scope with operation index -1.
    /// </summary>
    public PdfContentLocation Location { get; init; }

    /// <summary>
    ///     Gets the graphics state the content starts with (at the beginning) or ends with (at the end).
    /// </summary>
    public required PdfGraphicsState State { get; init; }

    /// <summary>
    ///     Gets the graphics state at the invoking operator (the <c>Do</c> of a form, the text-showing operation of a
    ///     Type 3 glyph): the CTM before the form or glyph matrix, and the transparency parameters before a
    ///     transparency group resets them (see <see cref="PdfInterpreterOptions.ResetGroupTransparency"/>); null for
    ///     the scope a run starts with (a page, an operation list, or a form run directly).
    /// </summary>
    /// <remarks>
    ///     A renderer composites a transparency group with the fill alpha, blend mode, and soft mask of this state
    ///     (<see cref="PdfGraphicsState.FillAlpha"/>, <see cref="PdfGraphicsState.BlendMode"/>,
    ///     <see cref="PdfGraphicsState.SoftMaskInfo"/>), while the content inside starts from <see cref="State"/>. The
    ///     end event carries the same value as the begin event.
    /// </remarks>
    public PdfGraphicsState? InvokingState { get; init; }

    /// <summary>
    ///     Gets the innermost open marked-content sequence of the invoking content, or null.
    /// </summary>
    public PdfMarkedContent? MarkedContent { get; init; }
}
