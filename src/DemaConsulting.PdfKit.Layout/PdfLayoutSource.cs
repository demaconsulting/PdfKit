namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Where the layout of a page, or a region, comes from: the tagged structure or the page geometry. Read it from
///     <see cref="PdfLayoutPage.Source"/>, <see cref="PdfLayoutRegion.Source"/>, and the caption sources of figures and
///     tables.
/// </summary>
/// <remarks>
///     <para>
///         For a page it tells which path analyzed the page and what its items carry, not what is body and what is
///         decoration: both sources split a page into <see cref="PdfLayoutPage.Items"/> (the body) and
///         <see cref="PdfLayoutPage.Decorations"/>, but only geometry pages are compared with their neighbors to find
///         unmarked headers and footers.
///     </para>
///     <para>
///         For a region it says how much to trust it: a <see cref="Structure"/> region is what the producer declared
///         (confidence 1), a <see cref="Geometry"/> region is a heuristic reading of ruling lines, whitespace, and label
///         glyphs, with a confidence below 1 (see <see cref="PdfLayoutRegion.Confidence"/>).
///     </para>
/// </remarks>
public enum PdfLayoutSource
{
    /// <summary>
    ///     The page was laid out from the tagged structure: its items follow the logical order and carry structure
    ///     types (<see cref="PdfLayoutItem.StructureType"/>, <see cref="PdfLayoutItem.HeadingLevel"/>, and
    ///     <see cref="PdfLayoutItem.StructureElement"/>). Its decorations are the content marked as artifacts.
    /// </summary>
    Structure,

    /// <summary>
    ///     The page was laid out by geometry: words, lines, blocks, columns, figures, and reading order were inferred
    ///     from the positions of the letters and images, and its items have no structure type. Its decorations are the
    ///     artifacts plus the blocks found repeating across the analyzed pages.
    /// </summary>
    Geometry,
}
