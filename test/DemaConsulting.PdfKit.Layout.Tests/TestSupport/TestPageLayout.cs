namespace DemaConsulting.PdfKit.Layout.Tests.TestSupport;

/// <summary>
///     The layout of one test page: its blocks, columns, figures, and the reading order of blocks and figures.
/// </summary>
/// <param name="Blocks">The text blocks.</param>
/// <param name="Columns">The detected columns.</param>
/// <param name="Figures">The figures found among the drawn images.</param>
/// <param name="Items">The blocks and figures in reading order.</param>
/// <param name="IsApproximate">Whether the reading order is approximate.</param>
internal sealed record TestPageLayout(
    IReadOnlyList<PdfLayoutBlock> Blocks,
    IReadOnlyList<PdfLayoutColumn> Columns,
    IReadOnlyList<PdfLayoutFigure> Figures,
    IReadOnlyList<PdfLayoutItem> Items,
    bool IsApproximate)
{
    /// <summary>
    ///     Gets a short label per item in reading order: the first word of a block's text, or "[figure]".
    /// </summary>
    public IReadOnlyList<string> Labels =>
        [.. Items.Select(item => item is PdfLayoutBlock block ? block.Text.Replace('\n', ' ').Split(' ')[0] : "[figure]")];
}
