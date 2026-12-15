using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The appearance stream an annotation shows, with the transformation that places it inside the annotation's
///     rectangle on the page (ISO 32000-2 §12.5.5, Algorithm 8.1).
/// </summary>
/// <remarks>
///     <para>
///         An appearance is a form XObject. Its coordinates are its own: a viewer maps them to the annotation by
///         transforming the corners of the form's <c>/BBox</c> with the form's <c>/Matrix</c>, taking the smallest
///         upright rectangle that contains the result (<see cref="TransformedBox"/> bounds), and fitting that
///         rectangle to the annotation's <c>/Rect</c> with <see cref="FitMatrix"/> (a translation and a scaling,
///         never a rotation). The form's own <c>/Matrix</c> is then applied first and <see cref="FitMatrix"/> second;
///         that product is <see cref="FormToPageMatrix"/>, the full map from form space to page space.
///     </para>
///     <para>
///         To draw or extract the appearance, run <see cref="Stream"/> with
///         <see cref="PdfContentInterpreter.RunForm(PdfStream, IPdfObjectResolver, PdfMatrix?, PdfDictionary?, CancellationToken)"/> and
///         <see cref="FitMatrix"/> as the initial transformation: the interpreter applies the form's
///         <c>/Matrix</c> itself, so the glyphs land in <see cref="Rectangle"/> on the page. The annotation flags
///         <see cref="PdfAnnotationFlags.NoRotate"/> and <see cref="PdfAnnotationFlags.NoZoom"/> are not applied: they
///         describe where a viewer anchors the annotation, which a static page space does not have.
///     </para>
///     <para>
///         Instances are created only by <see cref="PdfAnnotation.GetAppearance(PdfAppearanceKind)"/>. An instance is
///         an immutable snapshot; <see cref="Stream"/> is the document's own stream and is thread-safe only as far as
///         the document is.
///     </para>
/// </remarks>
public sealed class PdfAppearance
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfAppearance"/> class.
    /// </summary>
    /// <param name="stream">The form XObject stream.</param>
    /// <param name="streamId">The identifier of the stream object, or null when it is direct.</param>
    /// <param name="kind">The kind the appearance belongs to.</param>
    /// <param name="isFallback">Whether the appearance is the normal one standing in for the requested kind.</param>
    /// <param name="state">The appearance state the stream was selected by, or null.</param>
    /// <param name="geometry">The form's box and matrix, the annotation rectangle, and the matrices that fit one to the other.</param>
    internal PdfAppearance(
        PdfStream stream,
        PdfObjectId? streamId,
        PdfAppearanceKind kind,
        bool isFallback,
        string? state,
        FitGeometry geometry)
    {
        Stream = stream;
        StreamId = streamId;
        Kind = kind;
        IsFallback = isFallback;
        State = state;
        BBox = geometry.Box;
        Matrix = geometry.Matrix;
        Rectangle = geometry.Rectangle;
        FitMatrix = geometry.FitMatrix;
        FormToPageMatrix = geometry.FormToPageMatrix;
        TransformedBox = geometry.TransformedBox;
    }

    /// <summary>
    ///     The geometry of an appearance: where the form's box lies after its matrix and how it is fitted to the
    ///     annotation rectangle.
    /// </summary>
    /// <param name="Box">The form's bounding box.</param>
    /// <param name="Matrix">The form's matrix.</param>
    /// <param name="Rectangle">The annotation rectangle.</param>
    /// <param name="FitMatrix">The matrix that fits the transformed box to the rectangle.</param>
    /// <param name="FormToPageMatrix">The product of the form's matrix and <paramref name="FitMatrix"/>.</param>
    /// <param name="TransformedBox">The bounding box after the form's matrix.</param>
    internal readonly record struct FitGeometry(
        PdfRectangle Box,
        PdfMatrix Matrix,
        PdfRectangle Rectangle,
        PdfMatrix FitMatrix,
        PdfMatrix FormToPageMatrix,
        PdfQuadrilateral TransformedBox);

    /// <summary>
    ///     Gets the appearance stream: a form XObject, as stored in the document.
    /// </summary>
    public PdfStream Stream { get; }

    /// <summary>
    ///     Gets the identifier of the stream object, or null when the stream is written directly.
    /// </summary>
    public PdfObjectId? StreamId { get; }

    /// <summary>
    ///     Gets the kind of appearance the stream was taken from. It differs from the requested kind (and
    ///     <see cref="IsFallback"/> is true) when the annotation has no such appearance and shows its normal one.
    /// </summary>
    public PdfAppearanceKind Kind { get; }

    /// <summary>
    ///     Gets a value indicating whether this is the normal appearance, returned because the requested rollover or
    ///     down appearance is missing.
    /// </summary>
    public bool IsFallback { get; }

    /// <summary>
    ///     Gets the name of the appearance state the stream was selected by (<c>/AS</c>, or the state the form field's
    ///     value names, or <c>Off</c>), for example <c>Yes</c> or <c>Off</c>; null when the appearance entry is a single
    ///     stream and no state applies.
    /// </summary>
    public string? State { get; }

    /// <summary>
    ///     Gets the form's bounding box (<c>/BBox</c>) in form space, normalized; it has a positive width and height.
    /// </summary>
    public PdfRectangle BBox { get; }

    /// <summary>
    ///     Gets the form's matrix (<c>/Matrix</c>); the identity when it is missing or not six numbers.
    /// </summary>
    public PdfMatrix Matrix { get; }

    /// <summary>
    ///     Gets the annotation rectangle (<c>/Rect</c>) in page space the appearance is fitted to; it has a positive
    ///     width and height.
    /// </summary>
    public PdfRectangle Rectangle { get; }

    /// <summary>
    ///     Gets the matrix <c>A</c> of the standard's algorithm: it translates the smallest upright box that contains
    ///     the transformed bounding box (<see cref="TransformedBox"/>) to the origin, scales it to the size of
    ///     <see cref="Rectangle"/>, and translates it to the rectangle. Pass it as the initial transformation to
    ///     <see cref="PdfContentInterpreter.RunForm(PdfStream, IPdfObjectResolver, PdfMatrix?, PdfDictionary?, CancellationToken)"/>, which applies the
    ///     form's own matrix before it.
    /// </summary>
    public PdfMatrix FitMatrix { get; }

    /// <summary>
    ///     Gets the full transformation from form space to page space: <see cref="Matrix"/> first, then
    ///     <see cref="FitMatrix"/>.
    /// </summary>
    public PdfMatrix FormToPageMatrix { get; }

    /// <summary>
    ///     Gets the corners of <see cref="BBox"/> after the form's <see cref="Matrix"/>, before the fit. For a matrix
    ///     that rotates by anything but a multiple of 90 degrees it is a tilted quadrilateral, and
    ///     <see cref="PdfQuadrilateral.GetBounds"/> is the box that is fitted to <see cref="Rectangle"/>.
    /// </summary>
    public PdfQuadrilateral TransformedBox { get; }

    /// <summary>
    ///     Describes the appearance, for diagnostics.
    /// </summary>
    /// <returns>The kind, the state, and the rectangle.</returns>
    public override string ToString() => $"{Kind} appearance{(State is null ? string.Empty : $" '{State}'")} in {Rectangle}";
}
