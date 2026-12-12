using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The event of an image being painted — an image XObject drawn by <c>Do</c> or an inline image — passed to
///     <see cref="PdfContentDevice.PaintImage"/>.
/// </summary>
/// <remarks>
///     <para>
///         The image data is passed as stored, still encoded: the interpreter never decodes pixels. An image fills the
///         unit square of user space, so <see cref="Placement"/> (the CTM) maps the unit square to page space.
///     </para>
///     <para>
///         <strong>Where the image is on the page.</strong> There is no separate rectangle, because an image can be
///         rotated, skewed, or mirrored: <see cref="Quad"/> is the exact outline (the four corners the unit square's
///         corners are mapped to; the image's first sample row is along the unit square's top edge, so
///         <see cref="PdfQuadrilateral.TopLeft"/> is where the image's upper-left corner is drawn), and
///         <see cref="Bounds"/> is the smallest axis-aligned rectangle that contains it, in page space (default user
///         space, origin at the lower left of the unrotated page). For an upright image that is not mirrored drawn with
///         <c>w 0 0 h x y cm</c>, <see cref="Bounds"/> is the rectangle from (x, y) to (x + w, y + h). To get display
///         space (origin at the upper left, after the page's crop box and rotation), pass the quadrilateral or the
///         rectangle to <see cref="PdfPage.ToDisplay(PdfRectangle)"/>. An immutable value.
///     </para>
/// </remarks>
public readonly record struct PdfImageEvent
{
    /// <summary>
    ///     Gets the image XObject stream, or null for an inline image.
    /// </summary>
    public PdfStream? Stream { get; init; }

    /// <summary>
    ///     Gets the inline image operation, or null for an image XObject.
    /// </summary>
    public PdfContentOperation? Operation { get; init; }

    /// <summary>
    ///     Gets the image dictionary: the XObject's stream dictionary, or the inline image's parameters with every
    ///     abbreviation expanded (<see cref="PdfContentOperation.GetExpandedInlineImageParameters"/>).
    /// </summary>
    public required PdfDictionary Dictionary { get; init; }

    /// <summary>
    ///     Gets the XObject resource name <c>Do</c> used, or null for an inline image.
    /// </summary>
    public PdfName? ResourceName { get; init; }

    /// <summary>
    ///     Gets the identifier of the image XObject, or null for an inline image or a direct stream.
    /// </summary>
    public PdfObjectId? ObjectId { get; init; }

    /// <summary>
    ///     Gets the image data as stored, with its filters still applied.
    /// </summary>
    public ReadOnlyMemory<byte> EncodedData { get; init; }

    /// <summary>
    ///     Gets the matrix that maps the unit square (the image) to page space: the CTM when the image is painted.
    /// </summary>
    public PdfMatrix Placement { get; init; }

    /// <summary>
    ///     Gets the unit square in page space: the outline of the image on the page.
    /// </summary>
    /// <remarks>
    ///     The corners are the images of the unit square's corners under <see cref="Placement"/>, so a rotated, skewed,
    ///     or mirrored image gives a rotated, skewed, or mirrored quadrilateral. Use <see cref="Bounds"/> for the
    ///     enclosing rectangle.
    /// </remarks>
    public PdfQuadrilateral Quad { get; init; }

    /// <summary>
    ///     Gets the smallest axis-aligned rectangle in page space that contains the image: the bounds of
    ///     <see cref="Quad"/>.
    /// </summary>
    /// <remarks>
    ///     This is the rectangle most callers want for hit testing, cropping, or listing where an image is; it equals
    ///     the image's area when the image is upright and not mirrored, and encloses it otherwise. The display-space
    ///     counterpart, for a page, is <see cref="PdfPageImage.DisplayBounds"/>.
    /// </remarks>
    public PdfRectangle Bounds => Quad.GetBounds();

    /// <summary>
    ///     Gets a value indicating whether the image is a stencil mask (<c>/ImageMask true</c>) painted with the fill
    ///     color.
    /// </summary>
    public bool IsImageMask { get; init; }

    /// <summary>
    ///     Gets where the <c>Do</c> or inline image operation is.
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
    ///     Gets a value indicating whether the image is inside optional content that is off: its own <c>/OC</c> entry,
    ///     a marked-content sequence, or a form that is hidden. False unless the document has optional content.
    /// </summary>
    public bool IsOptionalContentHidden { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the image lies entirely outside the clip in effect (see
    ///     <see cref="PdfGraphicsState.IsOutsideClip"/>).
    /// </summary>
    public bool IsClippedOut => State.IsOutsideClip(Bounds);
}
