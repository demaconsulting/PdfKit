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
///         <see cref="PdfContentInterpreter.Run(PdfPage, PdfMatrix?, CancellationToken)"/>. A device that has all it needs, for example because it
///         reached a limit of its own, calls <see cref="RequestStop"/>: the run then stops before the next operation
///         or glyph, ending every open content run, without an issue. A run that a <see cref="CancellationToken"/>
///         cancels ends every open content run the same way, innermost first, before its
///         <see cref="OperationCanceledException"/> propagates, so <c>BeginContent</c> and <c>EndContent</c> stay
///         paired.
///     </para>
///     <para>
///         <strong>The events.</strong> Each method takes one readonly event struct <c>e</c>, passed with
///         <see langword="in"/>:
///     </para>
///     <list type="bullet">
///         <item>
///             <description>
///                 <c>BeginContent(PdfContentScopeEvent)</c> and <c>EndContent(PdfContentScopeEvent)</c>: a content run
///                 begins or ends: the page or operation list the run started with, a form XObject drawn by <c>Do</c>,
///                 or a Type 3 glyph procedure; they nest like the content does.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <c>BeforeOperation(PdfOperationEvent)</c>: every operation before it is executed, including operators
///                 the interpreter does not know, when <see cref="PdfInterpreterOptions.ReportOperations"/> is set (the
///                 default); <c>AfterOperation(PdfOperationEvent)</c>: the same operation after it, with the state
///                 it produced, when the device overrides it.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <c>ShowGlyph(PdfGlyphEvent)</c>: one glyph of a text-showing operator, with its code, Unicode text,
///                 font, quad, bounds, and origin in page space.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <c>PaintPath(PdfPathEvent)</c>: a path filled, stroked, or both, in page space;
///                 <c>Clip(PdfClipEvent)</c>: a clipping path applied.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <c>PaintImage(PdfImageEvent)</c>: an image XObject or inline image painted, with its placement,
///                 outline (<see cref="PdfImageEvent.Quad"/>), and bounds (<see cref="PdfImageEvent.Bounds"/>), and its
///                 still-encoded data; <c>PaintShading(PdfShadingEvent)</c>: a shading painted by <c>sh</c>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <c>BeginMarkedContent(PdfMarkedContentEvent)</c>, <c>EndMarkedContent(PdfMarkedContentEvent)</c>, and
///                 <c>MarkPoint(PdfMarkedContentEvent)</c>: marked-content sequences and points (tags, MCIDs, and
///                 property lists).
///             </description>
///         </item>
///         <item>
///             <description>
///                 <c>SaveState(PdfStateEvent)</c> and <c>RestoreState(PdfStateEvent)</c>: the graphics state saved or
///                 restored by <c>q</c> and <c>Q</c> and by the end of content that left states saved, as the
///                 interpreter did it (saves beyond the depth limit are not stored, unbalanced <c>Q</c> operators are
///                 ignored), so a device can mirror the stack without re-deriving those rules.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <see cref="ReportIssue(PdfContentIssue)"/>: a defect of the content that was tolerated.
///             </description>
///         </item>
///     </list>
/// </remarks>
/// <example>
///     Write a device that collects where images are placed and counts the paths a page paints, and run a page through it (the
///     interpreter descends into the form XObjects the page draws):
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Open("drawing.pdf");
///     var page = document.Pages[0];
///
///     var collector = new DrawingCollector();
///     new PdfContentInterpreter(collector).Run(page);
///
///     foreach (var image in collector.Images)
///     {
///         // Bounds is in page space (origin at the lower left); ToDisplay gives the space a viewer shows
///         var shown = page.ToDisplay(image.Bounds);
///         Console.WriteLine($"{image.Name}: {shown.Width:F0} x {shown.Height:F0} at ({shown.X:F0}, {shown.Y:F0}) from the top left");
///     }
///
///     Console.WriteLine($"Paths: {collector.Filled} filled, {collector.Stroked} stroked, {collector.Segments} segments");
///     foreach (var issue in collector.Issues)
///     {
///         Console.WriteLine($"Skipped or repaired: {issue.Message}");
///     }
///
///     // Override only the events you need; every method does nothing by default. Events are readonly structs passed by
///     // reference ('in'), so keep what you need rather than the event itself
///     sealed class DrawingCollector : PdfContentDevice
///     {
///         public List&lt;(string? Name, PdfRectangle Bounds)&gt; Images { get; } = [];
///
///         public List&lt;PdfContentIssue&gt; Issues { get; } = [];
///
///         public int Filled { get; private set; }
///
///         public int Stroked { get; private set; }
///
///         public int Segments { get; private set; }
///
///         public override void PaintImage(in PdfImageEvent e) =&gt; Images.Add((e.ResourceName?.Value, e.Bounds));
///
///         public override void PaintPath(in PdfPathEvent e)
///         {
///             Filled += e.IsFilled ? 1 : 0;
///             Stroked += e.IsStroked ? 1 : 0;
///             Segments += e.Path.Segments.Count;
///         }
///
///         public override void ReportIssue(PdfContentIssue issue) =&gt; Issues.Add(issue);
///     }
///     </code>
/// </example>
/// <example>
///     The skeleton of a renderer: a device that receives every kind of event with a note of what PdfKit has resolved
///     and what the renderer does itself (state, clips, groups, colors, glyphs, images, shadings, and tolerated damage),
///     run over a page with hidden layers skipped and the page mapped to display space:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Objects;
///
///     using var document = PdfDocument.Open("drawing.pdf");
///     var page = document.Pages[0];
///     var renderer = new SkeletonRenderer();
///
///     // Hidden layers are skipped; the initial matrix maps page space to the surface (here the display space of the page:
///     // points, origin at the top left, y down, with the crop box and rotation applied). Add a scale for device pixels
///     var options = new PdfInterpreterOptions { SkipHiddenOptionalContent = true };
///     new PdfContentInterpreter(renderer, options).Run(page, page.DisplayTransform);
///
///     Console.WriteLine(renderer.IsPartial ? "partial page: a budget was spent" : "complete page");
///
///     // PdfKit interprets the content; this device is where drawing happens. Everything below is an event the device may
///     // override, and a renderer implements the ones it needs
///     sealed class SkeletonRenderer : PdfContentDevice
///     {
///         public bool IsPartial { get; private set; }
///
///         // The graphics state (colors, line style, alpha, blend mode, soft mask, text state) arrives with every event; mirror
///         // the q/Q stack only for a native surface state of your own
///         public override void SaveState(in PdfStateEvent e)
///         {
///             if (e.IsStored) { /* surface.Save() */ }
///         }
///
///         public override void RestoreState(in PdfStateEvent e)
///         {
///             if (e.IsApplied) { /* surface.Restore() */ }
///         }
///
///         // Forms, Type 3 glyphs, and transparency groups: begin and end are always paired, also after a cancellation
///         public override void BeginContent(in PdfContentScopeEvent e)
///         {
///             if (e.Scope.IsTransparencyGroup)
///             {
///                 // Open an offscreen layer; the group color space is the raw object
///                 Console.WriteLine($"group: isolated {e.Scope.IsIsolated}, knockout {e.Scope.IsKnockout}, in {e.Scope.RawGroupColorSpace}");
///             }
///         }
///
///         public override void EndContent(in PdfContentScopeEvent e)
///         {
///         }
///
///         // A clip narrows what the next paints show; the exact path is here (page-space bounds are in State.ClipBounds)
///         public override void Clip(in PdfClipEvent e) =&gt;
///             Console.WriteLine($"clip: {e.Path.Segments.Count} segments, {e.FillRule}, bounds {e.State.ClipBounds}");
///
///         // Colors stay as the content gave them: FillColor.GetValues() are the components in the color space named by
///         // ColorSpaceName (DeviceGray, DeviceRGB, DeviceCMYK, or a resource name whose raw object is RawColorSpace)
///         public override void PaintPath(in PdfPathEvent e)
///         {
///             var state = e.State;
///             Console.WriteLine($"path: fill {e.IsFilled} {state.FillColor.ColorSpaceName} [{string.Join(", ", state.FillColor.GetValues())}], " +
///                 $"stroke {e.IsStroked} width {state.LineWidth}, alpha {state.FillAlpha}, blend {state.RawBlendMode}, {e.Path.Segments.Count} segments");
///         }
///
///         // One event per glyph: the code, its Unicode text, glyph id, and width, with the font (state.Font) whose Program gives
///         // the font file. PdfKit never extracts outlines: pass the font file and the glyph id to your font engine
///         public override void ShowGlyph(in PdfGlyphEvent e) =&gt;
///             Console.WriteLine($"glyph U+{(e.Unicode is { Length: &gt; 0 } text ? char.ConvertToUtf32(text, 0) : 0):X4} gid {e.GlyphId} at {e.Origin.X:F1},{e.Origin.Y:F1} in {e.Font.BaseFontName}");
///
///         // Images are not decoded: the typed description and the still-encoded bytes go to your decoder
///         public override void PaintImage(in PdfImageEvent e)
///         {
///             var image = e.GetImage();
///             Console.WriteLine($"image {image.Width} x {image.Height}, filters {string.Join(" ", image.Filters)}, {image.ColorSpace?.Family}, " +
///                 $"{image.EncodedData.Length} bytes, quad {e.Quad}");
///         }
///
///         // A shading is the raw dictionary (a stream for mesh types): read ShadingType, ColorSpace, Coords, and the functions
///         public override void PaintShading(in PdfShadingEvent e)
///         {
///             var functions = PdfFunction.LoadAll(e.Location.Scope.Resolver, (e.Shading as PdfDictionary)?.Get("Function"));
///             Console.WriteLine($"shading {e.ResourceName}: {functions.Count} function(s), clipped to {e.State.ClipBounds}");
///         }
///
///         // Tolerated damage is reported and rendering goes on; a limit.* code means a budget was spent, and the run has
///         // stopped with a partial page (see PdfErrorCodes for what each code means)
///         public override void ReportIssue(PdfContentIssue issue)
///         {
///             IsPartial |= issue.Code.StartsWith("limit.", StringComparison.Ordinal);
///             Console.WriteLine($"issue {issue.Code}: {issue.Message}");
///         }
///     }
///     </code>
/// </example>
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
    ///     reported. The request applies to the current run only: the next run starts afresh. A run cancelled by its
    ///     <see cref="CancellationToken"/> ends its open content runs in the same way before it throws.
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
    ///     box when it is drawn, or clipping text at <c>ET</c> (which also carries the glyphs).
    /// </summary>
    /// <param name="e">The event.</param>
    public virtual void Clip(in PdfClipEvent e)
    {
        // Ignored by default
    }

    /// <summary>
    ///     Called when the interpreter saves the graphics state: <c>q</c>, including a save beyond
    ///     <see cref="PdfInterpreterOptions.MaxStateDepth"/> that is counted but not stored
    ///     (<see cref="PdfStateEvent.IsStored"/> is false).
    /// </summary>
    /// <remarks>
    ///     A device that keeps state of its own that follows the graphics state stack pushes it when
    ///     <see cref="PdfStateEvent.IsStored"/> is set. Called after the state is saved. Nothing in the base class
    ///     depends on this method, and no override is needed by a device that does not mirror the stack.
    /// </remarks>
    /// <param name="e">The event.</param>
    public virtual void SaveState(in PdfStateEvent e)
    {
        // Ignored by default
    }

    /// <summary>
    ///     Called when the interpreter restores the graphics state: <c>Q</c> (including one that is ignored as
    ///     unbalanced, or only cancels a save that was not stored, with <see cref="PdfStateEvent.IsApplied"/> false) and
    ///     the restore of every state a content stream left saved when it ends
    ///     (<see cref="PdfStateEventCause.FrameEnd"/>).
    /// </summary>
    /// <remarks>
    ///     A device that keeps state of its own that follows the graphics state stack pops it when
    ///     <see cref="PdfStateEvent.IsApplied"/> is set. Called after the state is restored; the events of the states a
    ///     content stream left saved come before the <see cref="EndContent"/> of that stream.
    /// </remarks>
    /// <param name="e">The event.</param>
    public virtual void RestoreState(in PdfStateEvent e)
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
    ///     <see cref="PdfInterpreterOptions.ReportOperations"/> is set. <see cref="PdfOperationEvent.State"/> is the
    ///     state <em>before</em> the operation; override <see cref="AfterOperation"/> to see the state after it.
    /// </summary>
    /// <param name="e">The event.</param>
    public virtual void BeforeOperation(in PdfOperationEvent e)
    {
        // Ignored by default
    }

    /// <summary>
    ///     Called for every operation after it has been executed, when <see cref="PdfInterpreterOptions.ReportOperations"/>
    ///     is set, with the graphics state and marked content it produced.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Every operation that <see cref="BeforeOperation"/> reported is reported here too, in the same order, after
    ///         the events the operation caused (a glyph of <c>Tj</c>, a path painted, the issues found). An operation the
    ///         interpreter skipped, because the operator is unknown or its operands do not match, is reported with
    ///         <see cref="PdfOperationEvent.IsExecuted"/> false and the state unchanged. An operation that draws a form
    ///         XObject (<c>Do</c>) is reported after the form's whole content run, with its end event, so the state is the
    ///         invoking content's again, restored. An operation that ends in an exception (thrown by a device method
    ///         or by cancellation) is not reported; neither is one the operation limit stops before it runs.
    ///     </para>
    ///     <para>
    ///         The interpreter detects once whether a device overrides this method, so a device that does not override
    ///         it pays only a flag test per operation: no event is built.
    ///     </para>
    /// </remarks>
    /// <param name="e">The event; <see cref="PdfOperationEvent.State"/> is the state after the operation.</param>
    public virtual void AfterOperation(in PdfOperationEvent e)
    {
        // Ignored by default
    }

    /// <summary>
    ///     Gets a value indicating whether the device overrides <see cref="AfterOperation"/>, decided once per
    ///     device.
    /// </summary>
    internal bool ObservesExecutedOperations =>
        _observesExecutedOperations ??= GetType().GetMethod(nameof(AfterOperation), [typeof(PdfOperationEvent).MakeByRefType()])?.DeclaringType != typeof(PdfContentDevice);

    /// <summary>
    ///     The cached result of <see cref="ObservesExecutedOperations"/>, or null before it is first needed.
    /// </summary>
    private bool? _observesExecutedOperations;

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
