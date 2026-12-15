namespace DemaConsulting.PdfKit;

/// <summary>
///     The event of one operation, passed to <see cref="PdfContentDevice.BeforeOperation"/> before the operation is
///     executed and to <see cref="PdfContentDevice.AfterOperation"/> after it.
/// </summary>
/// <remarks>
///     <para>
///         Every operation of the content is reported before it is executed — known operators, operators PdfKit does not
///         know (passed through so a device can handle extensions), and operations whose operands do not match — so a
///         device can see everything the content does, including what no other event describes (<c>d0</c>, <c>d1</c>,
///         <c>ri</c>, compatibility sections). An immutable value.
///     </para>
///     <para>
///         <strong>Before and after.</strong> In <see cref="PdfContentDevice.BeforeOperation"/>, <see cref="State"/> and
///         <see cref="MarkedContent"/> are those <em>before</em> the operation: a color operator has not yet set its
///         color. A device that needs the state an operation produced overrides
///         <see cref="PdfContentDevice.AfterOperation"/>, which receives the same operation with the state
///         <em>after</em> it and <see cref="IsExecuted"/> telling whether it ran.
///     </para>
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
    ///     Gets a value indicating whether the operation was executed: always <see langword="false"/> in
    ///     <see cref="PdfContentDevice.BeforeOperation"/> (nothing has run yet); in
    ///     <see cref="PdfContentDevice.AfterOperation"/> <see langword="true"/> when the interpreter ran the
    ///     operation, and <see langword="false"/> when it skipped it with an issue (an unknown operator, operands that do
    ///     not match the signature, or a name operand that is too long), in which case <see cref="State"/> is unchanged.
    /// </summary>
    /// <remarks>
    ///     An operation the interpreter runs but that has no effect by rule (a color operator in uncolored content, or
    ///     <c>d0</c>) is executed.
    /// </remarks>
    public bool IsExecuted { get; init; }

    /// <summary>
    ///     Gets where the operation is.
    /// </summary>
    public PdfContentLocation Location { get; init; }

    /// <summary>
    ///     Gets the graphics state before the operation is executed (<see cref="PdfContentDevice.BeforeOperation"/>), or after
    ///     it (<see cref="PdfContentDevice.AfterOperation"/>).
    /// </summary>
    public required PdfGraphicsState State { get; init; }

    /// <summary>
    ///     Gets the innermost open marked-content sequence before the operation (<see cref="PdfContentDevice.BeforeOperation"/>),
    ///     or after it (<see cref="PdfContentDevice.AfterOperation"/>), or null.
    /// </summary>
    public PdfMarkedContent? MarkedContent { get; init; }
}
