using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The event of an image being painted — an image XObject drawn by <c>Do</c> or an inline image — passed to
///     <see cref="PdfContentDevice.PaintImage"/>.
/// </summary>
/// <remarks>
///     The image data is passed as stored, still encoded: the interpreter never decodes pixels. An image fills the
///     unit square of user space, so <see cref="Placement"/> (the CTM) maps the unit square to page space. An
///     immutable value.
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
    public PdfQuadrilateral Quad { get; init; }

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
}
