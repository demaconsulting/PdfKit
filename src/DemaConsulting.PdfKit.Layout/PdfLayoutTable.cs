namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A table of a page, from a tagged <c>/Table</c> element: its caption and its rows of cells on the page.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="Rows"/> are the table's <c>/TR</c> elements that have content on the page, in logical order,
///         whether they sit directly in the table or in a <c>/THead</c>, <c>/TBody</c>, or <c>/TFoot</c> (see
///         <see cref="PdfLayoutTableRow.Section"/>). A row with no content at all (every cell empty) has no page and
///         is not reported. <see cref="RowCount"/> and <see cref="PdfLayoutTableRow.Index"/> count the rows of the
///         whole table that have content on some page (an empty row is neither counted nor numbered), and
///         <see cref="PdfLayoutTableCell.Column"/> places each cell in the grid of the whole table
///         (cells that span rows of earlier rows push the next cells right), so the rows of a table that continues
///         on another page fit together. The standard places no limit on the number of columns; the grid is cut at 1,024
///         columns.
///     </para>
///     <para>
///         The structure comes from the producer: a table whose elements are in an unusual shape (cells outside rows,
///         rows inside wrappers other than <c>/THead</c>, <c>/TBody</c>, and <c>/TFoot</c>) reports what it can find,
///         and the items it cannot place are still in <see cref="PdfLayoutRegion.ContentItems"/>.
///     </para>
/// </remarks>
public sealed class PdfLayoutTable : PdfLayoutRegion
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutTable"/> class.
    /// </summary>
    /// <param name="element">The <c>/Table</c> element.</param>
    /// <param name="contentItems">The items of the table on the page.</param>
    /// <param name="firstPageIndex">The first page the table has content on.</param>
    /// <param name="lastPageIndex">The last page the table has content on.</param>
    /// <param name="captionBlocks">The blocks of the table's caption on the page.</param>
    /// <param name="rows">The rows of the table on the page.</param>
    /// <param name="rowCount">The number of rows of the whole table.</param>
    /// <param name="columnCount">The number of columns of the grid of the whole table.</param>
    internal PdfLayoutTable(
        PdfLogicalElement element,
        IReadOnlyList<PdfLayoutItem> contentItems,
        int firstPageIndex,
        int lastPageIndex,
        IReadOnlyList<PdfLayoutBlock> captionBlocks,
        IReadOnlyList<PdfLayoutTableRow> rows,
        int rowCount,
        int columnCount)
        : base(PdfLayoutRegionKind.Table, element, contentItems, firstPageIndex, lastPageIndex)
    {
        CaptionBlocks = captionBlocks;
        CaptionText = captionBlocks.Count > 0 ? string.Join('\n', captionBlocks.Select(block => block.Text)) : null;
        Rows = rows;
        RowCount = rowCount;
        ColumnCount = columnCount;
        Summary = element.Element.TableSummary;
    }

    /// <summary>
    ///     Gets the rows of the table that have content on this page, in logical order.
    /// </summary>
    public IReadOnlyList<PdfLayoutTableRow> Rows { get; }

    /// <summary>
    ///     Gets the number of rows of the whole table, on all pages (rows without any content excluded).
    /// </summary>
    public int RowCount { get; }

    /// <summary>
    ///     Gets the number of columns of the grid of the whole table: the right edge of the rightmost cell, spans
    ///     included.
    /// </summary>
    public int ColumnCount { get; }

    /// <summary>
    ///     Gets the blocks of the table's caption (the <c>/Caption</c> element in the table) that are on this page;
    ///     empty when the table has none here.
    /// </summary>
    public IReadOnlyList<PdfLayoutBlock> CaptionBlocks { get; }

    /// <summary>
    ///     Gets the text of the caption (the blocks' texts, separated by line feeds), or null when there is none on
    ///     this page.
    /// </summary>
    public string? CaptionText { get; }

    /// <summary>
    ///     Gets the summary of the table (<c>/Table /Summary</c>, PDF 2.0), or null.
    /// </summary>
    public string? Summary { get; }

    /// <summary>
    ///     Finds a cell of this page by its structure element identifier (<see cref="PdfLayoutTableCell.Id"/>), for
    ///     example a header cell that a data cell lists in <see cref="PdfLayoutTableCell.HeaderIds"/>.
    /// </summary>
    /// <remarks>
    ///     Only cells of the rows on this page are searched; a header on another page is not found. Costs the number
    ///     of cells.
    /// </remarks>
    /// <param name="id">The identifier; must not be null.</param>
    /// <returns>The first cell with that identifier, or null.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="id"/> is null.</exception>
    public PdfLayoutTableCell? FindCellById(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return Rows.SelectMany(row => row.Cells).FirstOrDefault(cell => string.Equals(cell.Id, id, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Describes the table, for diagnostics.
    /// </summary>
    /// <returns>For example <c>table 3 rows of 12 (4 columns)</c>.</returns>
    public override string ToString() =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"table {Rows.Count} rows of {RowCount} ({ColumnCount} columns)");
}
