namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Where a region comes from (<see cref="PdfLayoutRegion.Source"/>): the tagged structure or the geometry of the
///     page.
/// </summary>
/// <remarks>
///     The source says how much to trust a region: a <see cref="Tagged"/> region is what the producer declared
///     (confidence 1), a <see cref="Geometric"/> region is a heuristic reading of ruling lines, whitespace, and label
///     glyphs, with a confidence below 1 (see <see cref="PdfLayoutRegion.Confidence"/>).
/// </remarks>
public enum PdfLayoutRegionSource
{
    /// <summary>
    ///     The region comes from a tagged <c>/Table</c> or <c>/L</c> structure element.
    /// </summary>
    Tagged = 0,

    /// <summary>
    ///     The region was detected from the geometry of an untagged page (see
    ///     <see cref="PdfLayoutOptions.RegionDetection"/>): a table from ruling lines or from aligned whitespace
    ///     columns, or a list from bullets or enumerators with a hanging indent.
    /// </summary>
    Geometric = 1,
}
