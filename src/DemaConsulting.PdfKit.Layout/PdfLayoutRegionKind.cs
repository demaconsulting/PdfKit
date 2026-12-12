namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The kind of a structured region of a page (<see cref="PdfLayoutRegion.Kind"/>).
/// </summary>
public enum PdfLayoutRegionKind
{
    /// <summary>
    ///     A table, a <see cref="PdfLayoutTable"/>, from a <c>/Table</c> structure element.
    /// </summary>
    Table = 0,

    /// <summary>
    ///     A list, a <see cref="PdfLayoutList"/>, from an <c>/L</c> structure element.
    /// </summary>
    List = 1,
}
