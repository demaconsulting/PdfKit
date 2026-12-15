using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A soft mask set by the <c>/SMask</c> entry of a graphics state parameter dictionary (ISO 32000-2 §11.6.5.2),
///     with the transformation in effect when <c>gs</c> set it.
/// </summary>
/// <remarks>
///     <para>
///         A soft mask is evaluated in the coordinate system that was current when the mask was set, not the one in
///         effect when the masked object is painted: <c>cm</c> operators after <c>gs</c> change
///         <see cref="PdfGraphicsState.Transform"/>, which a device can no longer map back to the mask. <see cref="Transform"/>
///         keeps that matrix. To evaluate the mask, run <see cref="Group"/> with
///         <see cref="PdfContentInterpreter.RunForm(PdfStream, IPdfObjectResolver, PdfMatrix?, PdfDictionary?, CancellationToken)"/> and
///         <see cref="Transform"/> as the initial transformation (the form's own <c>/Matrix</c> is applied after it,
///         as for any form), composite or convert it according to <see cref="Subtype"/>, <see cref="Backdrop"/>, and
///         <see cref="TransferFunction"/>, and use the result as the mask of the objects painted while this value is
///         in <see cref="PdfGraphicsState.SoftMask"/>.
///     </para>
///     <para>
///         The dictionary is the same instance <see cref="PdfGraphicsState.RawSoftMask"/> holds, and every typed entry is
///         read from it once per interpreter run; the properties never throw. An immutable value.
///     </para>
/// </remarks>
/// <param name="Dictionary">The soft-mask dictionary, as the graphics state parameter dictionary gives it.</param>
/// <param name="Transform">The current transformation matrix when <c>gs</c> set the mask.</param>
public sealed record PdfSoftMask(PdfDictionary Dictionary, PdfMatrix Transform)
{
    /// <summary>
    ///     Gets the kind of mask (<c>/S</c>); <see cref="PdfSoftMaskSubtype.Unknown"/> when the entry is absent or
    ///     names neither subtype.
    /// </summary>
    public PdfSoftMaskSubtype Subtype { get; init; }

    /// <summary>
    ///     Gets the transparency group form XObject that defines the mask (<c>/G</c>), resolved; null when the entry
    ///     is absent or does not refer to a stream (the interpreter then reports an issue of kind
    ///     <see cref="PdfContentIssueKind.MissingResource"/> when it reads the mask).
    /// </summary>
    public PdfStream? Group { get; init; }

    /// <summary>
    ///     Gets the backdrop color (<c>/BC</c>) of a luminosity mask: the color components in the color space of the
    ///     group's <c>/Group</c> dictionary; null when the entry is absent, malformed, or has more than 32 elements
    ///     (the default is then the group color space's initial color).
    /// </summary>
    public IReadOnlyList<double>? Backdrop { get; init; }

    /// <summary>
    ///     Gets the transfer function (<c>/TR</c>), resolved but not interpreted: a function dictionary or stream, or
    ///     the name <c>/Identity</c> as written; null when the entry is absent.
    /// </summary>
    public PdfObject? TransferFunction { get; init; }
}
