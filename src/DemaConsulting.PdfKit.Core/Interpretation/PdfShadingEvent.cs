using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The event of a shading filling the current clip (<c>sh</c>), passed to
///     <see cref="PdfContentDevice.PaintShading"/>.
/// </summary>
/// <remarks>
///     The shading is passed through as the resources define it; the interpreter does not evaluate its functions. An
///     immutable value.
/// </remarks>
public readonly record struct PdfShadingEvent
{
    /// <summary>
    ///     Gets the shading dictionary or stream, with its top-level reference resolved.
    /// </summary>
    public required PdfObject Shading { get; init; }

    /// <summary>
    ///     Gets the shading resource name <c>sh</c> used.
    /// </summary>
    public required PdfName ResourceName { get; init; }

    /// <summary>
    ///     Gets where the <c>sh</c> operation is.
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
    ///     Gets a value indicating whether the shading is inside optional content that is off; false unless the
    ///     document has optional content.
    /// </summary>
    public bool IsOptionalContentHidden { get; init; }
}
