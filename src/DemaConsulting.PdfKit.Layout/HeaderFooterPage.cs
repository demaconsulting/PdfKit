namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     One page given to header and footer detection: its display height and its body blocks.
/// </summary>
/// <param name="Height">The display height of the page, which tells headers from footers.</param>
/// <param name="Blocks">The text blocks of the page analyzed by geometry.</param>
internal sealed record HeaderFooterPage(double Height, IReadOnlyList<PdfLayoutBlock> Blocks);
