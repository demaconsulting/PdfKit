namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     A <see cref="PdfContentDevice"/> test double that records every event of content interpretation.
/// </summary>
/// <remarks>
///     Tests of the interpreter, the Interpretation subsystem, and the system run content into this device and assert
///     on the recorded events: each kind in its own list, and every event in <see cref="Log"/> as a short line in the
///     order received, so tests can check the order of events across kinds. Not thread-safe; each test creates its
///     own instance.
/// </remarks>
internal sealed class RecordingContentDevice : PdfContentDevice
{
    /// <summary>
    ///     Gets every event in order, as short descriptions such as <c>glyph 72</c> or <c>path f</c>.
    /// </summary>
    public List<string> Log { get; } = [];

    /// <summary>
    ///     Gets the content runs begun.
    /// </summary>
    public List<PdfContentScopeEvent> ContentBegun { get; } = [];

    /// <summary>
    ///     Gets the content runs ended.
    /// </summary>
    public List<PdfContentScopeEvent> ContentEnded { get; } = [];

    /// <summary>
    ///     Gets the glyphs shown.
    /// </summary>
    public List<PdfGlyphEvent> Glyphs { get; } = [];

    /// <summary>
    ///     Gets the paths painted.
    /// </summary>
    public List<PdfPathEvent> Paths { get; } = [];

    /// <summary>
    ///     Gets the clips applied.
    /// </summary>
    public List<PdfClipEvent> Clips { get; } = [];

    /// <summary>
    ///     Gets the images painted.
    /// </summary>
    public List<PdfImageEvent> Images { get; } = [];

    /// <summary>
    ///     Gets the shadings painted.
    /// </summary>
    public List<PdfShadingEvent> Shadings { get; } = [];

    /// <summary>
    ///     Gets the marked-content sequences begun.
    /// </summary>
    public List<PdfMarkedContentEvent> MarkedContentBegun { get; } = [];

    /// <summary>
    ///     Gets the marked-content sequences ended.
    /// </summary>
    public List<PdfMarkedContentEvent> MarkedContentEnded { get; } = [];

    /// <summary>
    ///     Gets the marked-content points.
    /// </summary>
    public List<PdfMarkedContentEvent> MarkedPoints { get; } = [];

    /// <summary>
    ///     Gets the raw operations.
    /// </summary>
    public List<PdfOperationEvent> Operations { get; } = [];

    /// <summary>
    ///     Gets the issues reported.
    /// </summary>
    public List<PdfContentIssue> Issues { get; } = [];

    /// <summary>
    ///     Gets the text of the glyphs shown, in order, with <c>?</c> for glyphs without Unicode text.
    /// </summary>
    public string Text => string.Concat(Glyphs.Select(glyph => glyph.Unicode ?? "?"));

    /// <summary>
    ///     Gets the kinds of the issues reported, in order.
    /// </summary>
    public IEnumerable<PdfContentIssueKind> IssueKinds => Issues.Select(issue => issue.Kind);

    /// <inheritdoc />
    public override void BeginContent(in PdfContentScopeEvent e)
    {
        ContentBegun.Add(e);
        Log.Add($"begin {e.Scope.Kind}");
    }

    /// <inheritdoc />
    public override void EndContent(in PdfContentScopeEvent e)
    {
        ContentEnded.Add(e);
        Log.Add($"end {e.Scope.Kind}");
    }

    /// <inheritdoc />
    public override void ShowGlyph(in PdfGlyphEvent e)
    {
        Glyphs.Add(e);
        Log.Add($"glyph {e.CharacterCode}");
    }

    /// <inheritdoc />
    public override void PaintPath(in PdfPathEvent e)
    {
        Paths.Add(e);
        Log.Add($"path {(e.IsFilled ? "f" : string.Empty)}{(e.IsStroked ? "s" : string.Empty)}");
    }

    /// <inheritdoc />
    public override void Clip(in PdfClipEvent e)
    {
        Clips.Add(e);
        Log.Add($"clip {e.Kind}");
    }

    /// <inheritdoc />
    public override void PaintImage(in PdfImageEvent e)
    {
        Images.Add(e);
        Log.Add($"image {e.ResourceName?.Value ?? "inline"}");
    }

    /// <inheritdoc />
    public override void PaintShading(in PdfShadingEvent e)
    {
        Shadings.Add(e);
        Log.Add($"shading {e.ResourceName.Value}");
    }

    /// <inheritdoc />
    public override void BeginMarkedContent(in PdfMarkedContentEvent e)
    {
        MarkedContentBegun.Add(e);
        Log.Add($"bmc {e.Tag.Value}");
    }

    /// <inheritdoc />
    public override void EndMarkedContent(in PdfMarkedContentEvent e)
    {
        MarkedContentEnded.Add(e);
        Log.Add($"emc {e.Tag.Value}");
    }

    /// <inheritdoc />
    public override void MarkPoint(in PdfMarkedContentEvent e)
    {
        MarkedPoints.Add(e);
        Log.Add($"mp {e.Tag.Value}");
    }

    /// <inheritdoc />
    public override void BeforeOperation(in PdfOperationEvent e)
    {
        Operations.Add(e);
    }

    /// <inheritdoc />
    public override void ReportIssue(PdfContentIssue issue)
    {
        Issues.Add(issue);
        Log.Add($"issue {issue.Kind}");
    }
}
