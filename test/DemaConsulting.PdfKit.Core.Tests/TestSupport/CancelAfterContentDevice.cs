namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     A <see cref="PdfContentDevice"/> test double that cancels a <see cref="CancellationTokenSource"/> after it has
///     been shown a given number of operations, so tests can cancel a run from inside the run deterministically.
/// </summary>
/// <remarks>
///     Canceling from the device (instead of from another thread or after a delay) makes cancellation tests
///     independent of timing: the run is cancelled at an exact operation, and the test asserts on the number of
///     operations delivered. Not thread-safe; each test creates its own instance.
/// </remarks>
/// <param name="source">The token source to cancel.</param>
/// <param name="cancelAfterOperations">The number of operations after which the source is cancelled.</param>
/// <param name="cancelAfterGlyphs">The number of glyphs after which the source is cancelled.</param>
internal sealed class CancelAfterContentDevice(CancellationTokenSource source, int cancelAfterOperations, int cancelAfterGlyphs = int.MaxValue) : PdfContentDevice
{
    /// <summary>
    ///     Gets the number of operations delivered so far.
    /// </summary>
    public int OperationCount { get; private set; }

    /// <summary>
    ///     Gets the number of glyphs delivered so far.
    /// </summary>
    public int GlyphCount { get; private set; }

    /// <summary>
    ///     Gets the number of content runs begun so far.
    /// </summary>
    public int ContentBegun { get; private set; }

    /// <summary>
    ///     Gets the number of content runs ended so far.
    /// </summary>
    public int ContentEnded { get; private set; }

    /// <inheritdoc />
    public override void BeginContent(in PdfContentScopeEvent e) => ContentBegun++;

    /// <inheritdoc />
    public override void BeforeOperation(in PdfOperationEvent e)
    {
        OperationCount++;
        if (OperationCount == cancelAfterOperations)
        {
            source.Cancel();
        }
    }

    /// <inheritdoc />
    public override void ShowGlyph(in PdfGlyphEvent e)
    {
        GlyphCount++;
        if (GlyphCount == cancelAfterGlyphs)
        {
            source.Cancel();
        }
    }

    /// <inheritdoc />
    public override void EndContent(in PdfContentScopeEvent e) => ContentEnded++;
}
