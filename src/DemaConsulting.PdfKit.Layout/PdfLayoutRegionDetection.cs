namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Which regions (tables and lists) a layout analysis reports in <see cref="PdfLayoutPage.Regions"/>
///     (<see cref="PdfLayoutOptions.RegionDetection"/>).
/// </summary>
/// <remarks>
///     Geometric detection runs on the pages laid out by geometry (<see cref="PdfLayoutSource.Geometry"/>): untagged
///     pages, pages whose structure is not usable, and every page with <see cref="PdfLayoutMode.Geometry"/>. A page
///     laid out from the tagged structure keeps its tagged regions and is never re-analyzed by geometry. The results
///     are heuristic; each geometric region carries a <see cref="PdfLayoutRegion.Confidence"/> below 1.
/// </remarks>
public enum PdfLayoutRegionDetection
{
    /// <summary>
    ///     Only the tables and lists of the tagged structure are reported. Geometric pages have
    ///     no regions and their items are exactly what they were without region detection.
    /// </summary>
    Tagged = 0,

    /// <summary>
    ///     Tagged regions are reported as with <see cref="Tagged"/>, and the pages laid out by geometry (which have no
    ///     tagged regions) are searched for geometric tables and lists.
    /// </summary>
    TaggedThenGeometric = 1,

    /// <summary>
    ///     Only geometric regions are reported: the pages laid out by geometry are searched for tables and lists, and
    ///     the tagged regions of structured pages are not reported (as with
    ///     <see cref="PdfLayoutOptions.StructuredRegions"/> off), so a tagged page with a tagged table or list has an
    ///     empty <see cref="PdfLayoutPage.Regions"/> although its blocks are read. Use
    ///     <see cref="TaggedThenGeometric"/> to get the tagged regions as well. Combine it with
    ///     <see cref="PdfLayoutMode.Geometry"/>
    ///     to detect regions by geometry on every page of a tagged document too.
    /// </summary>
    Geometric = 2,
}
