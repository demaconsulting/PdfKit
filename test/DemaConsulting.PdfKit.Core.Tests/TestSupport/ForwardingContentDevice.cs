namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     A <see cref="PdfContentDevice"/> test double that forwards the events a <see cref="PdfTextExtractor"/> needs to
///     the extractor that is currently its target, so one interpreter (and its font cache) can run several pages into
///     one extractor each, and that can cancel a token source after a number of operations.
/// </summary>
/// <remarks>
///     A <see cref="PdfContentInterpreter"/> is bound to one device for life, and its font cache lives with it. The
///     extraction of a document page by page needs a new extractor per page but one shared interpreter; this device
///     is that bridge in tests. Canceling from the device (instead of from another thread or after a delay) makes the
///     cancellation of a real extraction deterministic. Not thread-safe; each test creates its own instance.
/// </remarks>
/// <param name="source">The token source to cancel, or null for none.</param>
/// <param name="cancelAfterOperations">The number of operations after which the source is cancelled.</param>
internal sealed class ForwardingContentDevice(CancellationTokenSource? source = null, int cancelAfterOperations = int.MaxValue) : PdfContentDevice
{
    /// <summary>
    ///     Gets or sets the extractor that receives the events.
    /// </summary>
    public PdfTextExtractor? Target { get; set; }

    /// <summary>
    ///     Gets the number of operations delivered so far.
    /// </summary>
    public int OperationCount { get; private set; }

    /// <inheritdoc />
    public override void BeforeOperation(in PdfOperationEvent e)
    {
        OperationCount++;
        if (OperationCount == cancelAfterOperations)
        {
            source?.Cancel();
        }
    }

    /// <inheritdoc />
    public override void ReportIssue(PdfContentIssue issue) => Target?.ReportIssue(issue);

    /// <inheritdoc />
    public override void ShowGlyph(in PdfGlyphEvent e) => Target?.ShowGlyph(in e);

    /// <inheritdoc />
    public override void BeginMarkedContent(in PdfMarkedContentEvent e) => Target?.BeginMarkedContent(in e);

    /// <inheritdoc />
    public override void EndMarkedContent(in PdfMarkedContentEvent e) => Target?.EndMarkedContent(in e);
}
