namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A page decoration: a block of text that repeats across pages (a running header, footer, page number, or margin
///     text) or that the page marks as an artifact, reported apart from the page's reading order.
/// </summary>
/// <remarks>
///     Decorations are found by comparing the blocks near the page edges with those of the neighboring pages, or
///     taken from <c>/Artifact</c> marked content (<see cref="IsArtifact"/>). Their letters never appear in the page's
///     body blocks: a decoration is in <see cref="PdfLayoutPage.Decorations"/> instead of
///     <see cref="PdfLayoutPage.Items"/>, never in both, and its <see cref="Block"/> has no reading index
///     (<see cref="PdfLayoutItem.ReadingIndex"/> is -1). <see cref="Kind"/> tells a header, footer, page number, margin
///     text, or other artifact apart, and <see cref="Block"/> has the same bounds and text members as a body block, in
///     the same display space. Instances are immutable and safe to share between threads.
/// </remarks>
public sealed class PdfLayoutDecoration
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutDecoration"/> class.
    /// </summary>
    /// <param name="kind">The kind of decoration.</param>
    /// <param name="block">The text block of the decoration.</param>
    /// <param name="isArtifact">Whether the decoration comes from artifact marked content.</param>
    /// <param name="score">The repetition score, or 1 for an artifact.</param>
    internal PdfLayoutDecoration(PdfLayoutDecorationKind kind, PdfLayoutBlock block, bool isArtifact, double score)
    {
        Kind = kind;
        Block = block;
        IsArtifact = isArtifact;
        Score = score;
    }

    /// <summary>
    ///     Gets the kind of decoration.
    /// </summary>
    public PdfLayoutDecorationKind Kind { get; }

    /// <summary>
    ///     Gets the text block of the decoration, with its lines, letters, text, bounds, and font.
    /// </summary>
    public PdfLayoutBlock Block { get; }

    /// <summary>
    ///     Gets a value indicating whether the decoration comes from content the page marks as an <c>/Artifact</c>,
    ///     rather than from repetition across pages.
    /// </summary>
    public bool IsArtifact { get; }

    /// <summary>
    ///     Gets how strongly the block repeats on the neighboring pages, in [0, 1] (the similarity of position and
    ///     text, averaged over the previous and next comparison page); 1 for an artifact.
    /// </summary>
    public double Score { get; }

    /// <summary>
    ///     Gets the text of the decoration, its lines joined with line feeds.
    /// </summary>
    public string Text => Block.Text;

    /// <summary>
    ///     Describes the decoration, for diagnostics.
    /// </summary>
    /// <returns>The kind and the text.</returns>
    public override string ToString() => $"{Kind}: {Text}";
}
