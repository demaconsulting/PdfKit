namespace DemaConsulting.PdfKit;

/// <summary>
///     The receiver of the events of content interpretation: what a <see cref="PdfContentInterpreter"/> finds in a
///     page, a form XObject, or an operation list, resolved into glyphs, paths, clips, images, shadings, marked
///     content, and raw operations.
/// </summary>
/// <remarks>
///     <para>
///         A text extractor, an image lister, a renderer, or an analysis tool derives from this class and overrides
///         the methods for the events it needs; every method does nothing by default, so new events can be added in
///         later versions without breaking existing devices. Events are readonly structs passed by reference
///         (<see langword="in"/>), so reporting a glyph allocates nothing for the event itself; each carries its
///         <see cref="PdfContentLocation"/>, the <see cref="PdfGraphicsState"/> in effect, and the innermost open
///         <see cref="PdfMarkedContent"/>.
///     </para>
///     <para>
///         The interpreter calls the device on the thread that runs it, in content order. An exception thrown by a
///         device method stops the run and propagates to the caller of
///         <see cref="PdfContentInterpreter.Run(PdfPage)"/>. A device that has all it needs, for example because it
///         reached a limit of its own, calls <see cref="RequestStop"/>: the run then stops before the next operation
///         or glyph, ending every open content run, without an issue.
///     </para>
/// </remarks>
public abstract class PdfContentDevice
{
    /// <summary>
    ///     Gets a value indicating whether the device asked the current run to stop.
    /// </summary>
    internal bool IsStopRequested { get; private set; }

    /// <summary>
    ///     Asks the interpreter to stop the current run before its next operation or glyph.
    /// </summary>
    /// <remarks>
    ///     The run then ends every open content run (with their end events) and returns normally; no issue is
    ///     reported. The request applies to the current run only: the next run starts afresh.
    /// </remarks>
    protected void RequestStop() => IsStopRequested = true;

    /// <summary>
    ///     Clears a stop request when a run begins.
    /// </summary>
    internal void ClearStopRequest() => IsStopRequested = false;

    /// <summary>
    ///     Called when a content run begins: the page or operation list a run starts with, a form XObject drawn by
    ///     <c>Do</c>, or a Type 3 glyph procedure.
    /// </summary>
    /// <param name="e">The event.</param>
    public virtual void BeginContent(in PdfContentScopeEvent e)
    {
        // Ignored by default
    }

    /// <summary>
    ///     Called when a content run ends, after the graphics state it changed has been restored.
    /// </summary>
    /// <param name="e">The event.</param>
    public virtual void EndContent(in PdfContentScopeEvent e)
    {
        // Ignored by default
    }

    /// <summary>
    ///     Called for every glyph a text-showing operator shows (<c>Tj</c>, <c>TJ</c>, <c>'</c>, <c>"</c>).
    /// </summary>
    /// <param name="e">The event.</param>
    public virtual void ShowGlyph(in PdfGlyphEvent e)
    {
        // Ignored by default
    }

    /// <summary>
    ///     Called when a path is filled, stroked, or both.
    /// </summary>
    /// <param name="e">The event.</param>
    public virtual void PaintPath(in PdfPathEvent e)
    {
        // Ignored by default
    }

    /// <summary>
    ///     Called when a clipping path is applied: <c>W</c>/<c>W*</c> at the next painting operator, a form's bounding
    ///     box when it is drawn, or clipping text at <c>ET</c>.
    /// </summary>
    /// <param name="e">The event.</param>
    public virtual void Clip(in PdfClipEvent e)
    {
        // Ignored by default
    }

    /// <summary>
    ///     Called when an image XObject or an inline image is painted; the data is not decoded.
    /// </summary>
    /// <param name="e">The event.</param>
    public virtual void PaintImage(in PdfImageEvent e)
    {
        // Ignored by default
    }

    /// <summary>
    ///     Called when a shading fills the current clip (<c>sh</c>).
    /// </summary>
    /// <param name="e">The event.</param>
    public virtual void PaintShading(in PdfShadingEvent e)
    {
        // Ignored by default
    }

    /// <summary>
    ///     Called when a marked-content sequence begins (<c>BMC</c>, <c>BDC</c>).
    /// </summary>
    /// <param name="e">The event.</param>
    public virtual void BeginMarkedContent(in PdfMarkedContentEvent e)
    {
        // Ignored by default
    }

    /// <summary>
    ///     Called when a marked-content sequence ends (<c>EMC</c>, or the end of the content that left it open).
    /// </summary>
    /// <param name="e">The event.</param>
    public virtual void EndMarkedContent(in PdfMarkedContentEvent e)
    {
        // Ignored by default
    }

    /// <summary>
    ///     Called for a marked-content point (<c>MP</c>, <c>DP</c>).
    /// </summary>
    /// <param name="e">The event.</param>
    public virtual void MarkPoint(in PdfMarkedContentEvent e)
    {
        // Ignored by default
    }

    /// <summary>
    ///     Called for every operation before it is executed, including operators the interpreter does not know, when
    ///     <see cref="PdfInterpreterOptions.ReportOperations"/> is set.
    /// </summary>
    /// <param name="e">The event.</param>
    public virtual void Operation(in PdfOperationEvent e)
    {
        // Ignored by default
    }

    /// <summary>
    ///     Called for every defect found while reading or executing the content: the parser's issues and the
    ///     interpreter's (operand mismatches, missing resources, unbalanced operators, limits). Each issue's
    ///     <see cref="PdfContentIssue.Location"/> is set. At most <see cref="PdfInterpreterOptions.MaxIssues"/> issues
    ///     are reported per run, then one of kind <see cref="PdfContentIssueKind.IssueLimitReached"/>; the issue that
    ///     reports a run stopped by a limit is always reported.
    /// </summary>
    /// <param name="issue">The issue.</param>
    public virtual void ReportIssue(PdfContentIssue issue)
    {
        // Ignored by default
    }
}
