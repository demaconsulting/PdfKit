namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The result of header and footer detection for one page: the blocks left for the reading order and the
///     decorations found.
/// </summary>
/// <param name="Body">The blocks of the page that are not decorations, in their input order.</param>
/// <param name="Decorations">The decorations of the page, top to bottom and then left to right.</param>
internal sealed record HeaderFooterResult(IReadOnlyList<PdfLayoutBlock> Body, IReadOnlyList<PdfLayoutDecoration> Decorations);
