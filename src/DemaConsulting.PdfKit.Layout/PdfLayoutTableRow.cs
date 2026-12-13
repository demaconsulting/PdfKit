using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A row of a table of a page, from a tagged <c>/TR</c> element or detected from the page geometry.
/// </summary>
/// <remarks>
///     Immutable and safe to share between threads; created by the layout analysis only.
/// </remarks>
public sealed class PdfLayoutTableRow
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutTableRow"/> class.
    /// </summary>
    /// <param name="element">The <c>/TR</c> element.</param>
    /// <param name="index">The index of the row among the rows of the whole table.</param>
    /// <param name="section">The section element type (<c>THead</c>, <c>TBody</c>, <c>TFoot</c>), or null.</param>
    /// <param name="cells">The cells of the row, in logical order.</param>
    internal PdfLayoutTableRow(PdfLogicalElement element, int index, PdfName? section, IReadOnlyList<PdfLayoutTableCell> cells)
    {
        StructureElement = element;
        Index = index;
        Section = section;
        Cells = cells;
        IsHeader = section?.Value == "THead" || (cells.Count > 0 && cells.All(cell => cell.IsHeaderCell));
        DisplayBounds = BoundsOf(cells);
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutTableRow"/> class for a row detected by geometry.
    /// </summary>
    /// <param name="index">The index of the row among the rows of the table.</param>
    /// <param name="isHeader">Whether the row is a header row.</param>
    /// <param name="cells">The cells of the row, left to right.</param>
    internal PdfLayoutTableRow(int index, bool isHeader, IReadOnlyList<PdfLayoutTableCell> cells)
    {
        Index = index;
        Cells = cells;
        IsHeader = isHeader;
        DisplayBounds = BoundsOf(cells);
    }

    /// <summary>
    ///     Gets the structure element of the row, or null for a row detected by geometry.
    /// </summary>
    public PdfLogicalElement? StructureElement { get; }

    /// <summary>
    ///     Gets the zero-based index of the row among the rows of the whole table (on all pages) that have content,
    ///     which is where it belongs when the parts of a table on several pages are joined; a row without any content
    ///     is not numbered.
    /// </summary>
    public int Index { get; internal set; }

    /// <summary>
    ///     Gets the type of the section the row is in: <c>/THead</c>, <c>/TBody</c>, or <c>/TFoot</c>; null when the
    ///     row is directly in the table.
    /// </summary>
    public PdfName? Section { get; }

    /// <summary>
    ///     Gets a value indicating whether the row is a header row: it is in a <c>/THead</c>, or all its cells are
    ///     <c>/TH</c> cells.
    /// </summary>
    public bool IsHeader { get; }

    /// <summary>
    ///     Gets the cells of the row (its <c>/TH</c> and <c>/TD</c> elements) in logical order, including cells with no
    ///     content on this page.
    /// </summary>
    public IReadOnlyList<PdfLayoutTableCell> Cells { get; }

    /// <summary>
    ///     Gets the bounds of the row's content on this page in display space, or null when no cell has content here.
    /// </summary>
    public PdfDisplayRectangle? DisplayBounds { get; }

    /// <summary>
    ///     Describes the row, for diagnostics.
    /// </summary>
    /// <returns>For example <c>row 2 (4 cells)</c>.</returns>
    public override string ToString() =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"row {Index} ({Cells.Count} cells)");

    /// <summary>
    ///     Computes the bounds of the content of cells.
    /// </summary>
    /// <param name="cells">The cells.</param>
    /// <returns>The union of the cells' bounds, or null when no cell has content.</returns>
    private static PdfDisplayRectangle? BoundsOf(IReadOnlyList<PdfLayoutTableCell> cells)
    {
        var bounds = cells.Where(cell => cell.DisplayBounds is not null).Select(cell => cell.DisplayBounds!.Value).ToList();
        return bounds.Count > 0 ? LayoutGeometry.Union(bounds) : null;
    }
}
