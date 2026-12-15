namespace DemaConsulting.PdfKit;

/// <summary>
///     The event of the graphics state being saved or restored, passed to <see cref="PdfContentDevice.SaveState"/> and
///     <see cref="PdfContentDevice.RestoreState"/>.
/// </summary>
/// <remarks>
///     <para>
///         A renderer keeps state of its own that follows the graphics state stack (the clip, a layer, a canvas
///         state). Deriving the stack from the <c>q</c> and <c>Q</c> operations diverges from the interpreter's: the
///         interpreter stores at most <see cref="PdfInterpreterOptions.MaxStateDepth"/> states, ignores a <c>Q</c>
///         without a <c>q</c> in the same content, and restores the states a content stream left saved when it ends.
///         These events report what the interpreter actually did, so a device that mirrors them stays consistent with
///         <see cref="State"/> at every event.
///     </para>
///     <para>
///         <b>The mirroring rule.</b> Push the device's state when a save has <see cref="IsStored"/> set; pop it when a
///         restore has <see cref="IsApplied"/> set; do nothing for the other events (a save that was not stored, and a
///         restore that popped nothing). Forms and Type 3 glyph procedures are not state events: they begin and end
///         with <see cref="PdfContentDevice.BeginContent"/> and <see cref="PdfContentDevice.EndContent"/>, and the
///         states their content leaves saved are restored with events of cause <see cref="PdfStateEventCause.FrameEnd"/>
///         before the content run ends. An immutable value.
///     </para>
/// </remarks>
public readonly record struct PdfStateEvent
{
    /// <summary>
    ///     Gets the graphics state in effect after the event: for a save, the state that was saved (unchanged); for a
    ///     restore that popped a state, the state that was restored (for a <see cref="PdfStateEventCause.FrameEnd"/>
    ///     restore, the saved state that was popped, whatever the interpreter does with the state afterwards); for a
    ///     restore that popped nothing, the unchanged state.
    /// </summary>
    public required PdfGraphicsState State { get; init; }

    /// <summary>
    ///     Gets the number of states the interpreter holds saved after the event, counting the states of the content
    ///     that invoked the current form or glyph; saves that were not stored are not counted.
    /// </summary>
    public int Depth { get; init; }

    /// <summary>
    ///     Gets a value indicating whether a save pushed the state onto the stack: false for a save beyond
    ///     <see cref="PdfInterpreterOptions.MaxStateDepth"/>, which the interpreter counts but does not store, and
    ///     always false for a restore.
    /// </summary>
    public bool IsStored { get; init; }

    /// <summary>
    ///     Gets a value indicating whether a restore popped a stored state: false for a <c>Q</c> ignored as unbalanced
    ///     and for a <c>Q</c> that only cancelled a save that was not stored, and always false for a save.
    /// </summary>
    public bool IsApplied { get; init; }

    /// <summary>
    ///     Gets what caused the event.
    /// </summary>
    public PdfStateEventCause Cause { get; init; }

    /// <summary>
    ///     Gets where the event happened: the <c>q</c> or <c>Q</c> operation, or, for a
    ///     <see cref="PdfStateEventCause.FrameEnd"/> restore, the content stream that ends (operation index -1).
    /// </summary>
    public PdfContentLocation Location { get; init; }

    /// <summary>
    ///     Gets the innermost open marked-content sequence, or null.
    /// </summary>
    public PdfMarkedContent? MarkedContent { get; init; }
}
