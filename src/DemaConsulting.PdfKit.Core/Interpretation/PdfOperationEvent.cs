namespace DemaConsulting.PdfKit;

/// <summary>
///     The event of one operation about to be executed, passed to <see cref="PdfContentDevice.Operation"/>.
/// </summary>
/// <remarks>
///     Every operation of the content is reported before it is executed — known operators, operators PdfKit does not
///     know (passed through so a device can handle extensions), and operations whose operands do not match — so a
///     device can see everything the content does, including what no other event describes (<c>d0</c>, <c>d1</c>,
///     <c>ri</c>, compatibility sections). An immutable value.
/// </remarks>
public readonly record struct PdfOperationEvent
{
    /// <summary>
    ///     Gets the operation as parsed.
    /// </summary>
    public required PdfContentOperation Operation { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the operator is one ISO 32000-2 defines (and the interpreter executes).
    /// </summary>
    public bool IsKnown { get; init; }

    /// <summary>
    ///     Gets where the operation is.
    /// </summary>
    public PdfContentLocation Location { get; init; }

    /// <summary>
    ///     Gets the graphics state before the operation is executed.
    /// </summary>
    public required PdfGraphicsState State { get; init; }

    /// <summary>
    ///     Gets the innermost open marked-content sequence before the operation, or null.
    /// </summary>
    public PdfMarkedContent? MarkedContent { get; init; }
}
