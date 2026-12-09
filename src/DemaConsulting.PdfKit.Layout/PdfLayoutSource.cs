namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Where the layout of a page comes from.
/// </summary>
public enum PdfLayoutSource
{
    /// <summary>
    ///     The page was laid out from the tagged structure: its items follow the logical order and carry structure
    ///     types.
    /// </summary>
    Structure,

    /// <summary>
    ///     The page was laid out by geometry: words, lines, blocks, columns, figures, and reading order were inferred
    ///     from the positions of the letters and images.
    /// </summary>
    Geometry,
}
