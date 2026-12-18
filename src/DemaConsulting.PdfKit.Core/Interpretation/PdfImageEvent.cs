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
///         space (origin at the upper left, after the page's crop box and rotation), pass <see cref="Quad"/> to
///         <see cref="PdfPage.ToDisplay(PdfQuadrilateral)"/> (<see cref="Bounds"/> also works, through the implicit
///         conversion of a <see cref="PdfRectangle"/> to a <see cref="PdfQuadrilateral"/>). An immutable value.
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
    /// <remarks>
    ///     For an image XObject this is the document's live stream dictionary; for an inline image it is a new
    ///     dictionary that is not part of the document.
    /// </remarks>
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

    /// <summary>
    ///     Gets the sharing source of image descriptions the interpreter gives its events, or null for an event that
    ///     was not made by an interpreter.
    /// </summary>
    internal ImageInfoSource? InfoSource { get; init; }

    /// <summary>
    ///     Gets the resources of the content that paints the image, which name the color spaces of an inline image.
    /// </summary>
    internal PdfDictionary? Resources { get; init; }

    /// <summary>
    ///     Gets the image as the typed model that <see cref="PdfImageExtractor"/> lists, read on demand.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The event itself carries only what the content gives (the dictionary, the stream or inline data, the
    ///         placement, and the graphics state). A renderer that needs the interpreted image parameters at paint
    ///         time asks here instead of matching the event to <see cref="PdfPageImage"/> values by
    ///         <see cref="ObjectId"/> or <see cref="ResourceName"/>: the returned <see cref="PdfPageImage"/> has the
    ///         <see cref="PdfPageImage.ColorSpace"/>, <see cref="PdfPageImage.SoftMaskImage"/>,
    ///         <see cref="PdfPageImage.StencilMaskImage"/>, <see cref="PdfPageImage.ColorKeyMask"/>, and the other
    ///         image parameters, read exactly as the extractor reads them (the <c>/Matte</c> color is that of the soft
    ///         mask: <see cref="PdfPageImage.SoftMaskImage"/> then <see cref="PdfPageImage.Matte"/>).
    ///     </para>
    ///     <para>
    ///         Nothing is read until this method is called, so an event that is never asked costs nothing beyond one
    ///         reference. The interpreter keeps one description per image dictionary (per dictionary and resources for an
    ///         inline image), so every call for an image, from every event that paints it, returns the same instance,
    ///         and the typed color space is read once. The returned image describes the image only: it is not drawn
    ///         (<see cref="PdfPageImage.IsDrawn"/> is false, and its placement, bounds, location, marked content, and
    ///         hidden reasons are not set), so use this event's own members for where and how it is painted, and
    ///         <see cref="GetVisibleFraction"/> for how much of it can be seen. Malformed image entries are tolerated
    ///         as the extractor tolerates them (the entry is ignored) but are not reported. An event that an
    ///         interpreter did not make resolves only the direct objects of its dictionary.
    ///     </para>
    ///     <para>
    ///         Needs the document to be open when a reference must be resolved. Safe to call from several threads.
    ///     </para>
    /// </remarks>
    /// <returns>The image description, shared by every event of the same image dictionary; never null.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and a reference must be resolved.</exception>
    public PdfPageImage GetImage() =>
        (InfoSource ?? new ImageInfoSource(PdfContentScope.NoReferences.Instance))
        .GetImage(new ImageOrigin(Dictionary, Stream, EncodedData, Resources, ResourceName, ObjectId));

    /// <summary>
    ///     Gets the fraction of the image's bounds that can be seen: the part inside the clip in effect and the crop
    ///     box, from 0 (none) to 1 (all).
    /// </summary>
    /// <remarks>
    ///     This is <see cref="PdfPageImage.VisibleFraction"/> for the image as painted by this event before later
    ///     paint is considered: the same calculation (the area of <see cref="Bounds"/> inside the intersection of the crop box and the bounds of the
    ///     clip, so a rotated or skewed image is judged by its bounding box and a non-rectangular clip by its bounds),
    ///     with the crop box given by the caller because the interpreter, which may run any content, does not know it
    ///     (for a page, <see cref="PdfPage.CropBox"/>). Bounds without area are 1 when they lie inside both regions and
    ///     0 otherwise. Optional content, occlusion (the part of the image that later opaque paint covers, which
    ///     <see cref="PdfPageImage.VisibleFraction"/> takes off, needs the later content), transparency, and soft masks
    ///     are not part of it. Pure and allocation free.
    /// </remarks>
    /// <param name="cropBox">The rectangle, in page space, that bounds what is visible.</param>
    /// <returns>The visible fraction, from 0 to 1.</returns>
    public double GetVisibleFraction(PdfRectangle cropBox) =>
        ExtractionVisibility.ComputeVisibleFraction(State, Bounds, cropBox);
}
