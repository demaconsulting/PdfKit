using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The event of a marked-content sequence beginning or ending (<c>BMC</c>, <c>BDC</c>, <c>EMC</c>) or of a marked
///     point (<c>MP</c>, <c>DP</c>), passed to <see cref="PdfContentDevice.BeginMarkedContent"/>,
///     <see cref="PdfContentDevice.EndMarkedContent"/>, and <see cref="PdfContentDevice.MarkPoint"/>.
/// </summary>
/// <remarks>
///     A property list given by name is resolved through the resources' <c>/Properties</c> dictionary. An immutable
///     value.
/// </remarks>
public readonly record struct PdfMarkedContentEvent
{
    /// <summary>
    ///     Gets the tag, such as <c>/Span</c>.
    /// </summary>
    public required PdfName Tag { get; init; }

    /// <summary>
    ///     Gets the property list (inline or resolved by name), or null.
    /// </summary>
    public PdfDictionary? Properties { get; init; }

    /// <summary>
    ///     Gets the resource name of the property list when the operator names it, or null.
    /// </summary>
    public PdfName? PropertiesName { get; init; }

    /// <summary>
    ///     Gets the marked-content identifier (<c>/MCID</c>) of the property list, or null.
    /// </summary>
    public int? Mcid { get; init; }

    /// <summary>
    ///     Gets where the operator is; for a sequence that the end of its content closes implicitly, the location has
    ///     operation index -1.
    /// </summary>
    public PdfContentLocation Location { get; init; }

    /// <summary>
    ///     Gets the graphics state in effect.
    /// </summary>
    public required PdfGraphicsState State { get; init; }

    /// <summary>
    ///     Gets the sequence itself for <c>BMC</c>, <c>BDC</c>, and <c>EMC</c> (the node that begins or ends), or the
    ///     innermost open sequence (or null) for a marked point.
    /// </summary>
    public PdfMarkedContent? MarkedContent { get; init; }
}
