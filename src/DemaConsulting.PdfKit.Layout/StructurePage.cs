namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The layout of one page taken from the tagged structure: its items in reading order, its decorations, and its
///     limit flags.
/// </summary>
/// <param name="Items">
///     The blocks and figures of the page, numbered: the structured items in logical order, followed by the content
///     the structure misses in geometric reading order.
/// </param>
/// <param name="Decorations">The decorations of the page, from its artifacts, in artifact order.</param>
/// <param name="IsTruncated">Whether the page's text extraction or the letter limit cut the page's letters short.</param>
/// <param name="IsReadingOrderApproximate">Whether the content the structure misses was ordered approximately.</param>
/// <param name="IsLetterLimitReached">Whether the page had more letters than the letter limit, so the rest were not analyzed.</param>
/// <param name="Regions">The tables and lists of the page, outermost only, in reading order; empty when regions are off.</param>
/// <param name="RetainedLetters">The letters that were analyzed when the letter limit was reached, otherwise null.</param>
internal sealed record StructurePage(
    IReadOnlyList<PdfLayoutItem> Items,
    IReadOnlyList<PdfLayoutDecoration> Decorations,
    bool IsTruncated,
    bool IsReadingOrderApproximate,
    bool IsLetterLimitReached = false,
    IReadOnlyList<PdfLayoutRegion>? Regions = null,
    IReadOnlyList<PdfLetter>? RetainedLetters = null);
