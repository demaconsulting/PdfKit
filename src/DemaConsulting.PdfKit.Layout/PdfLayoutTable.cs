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
///     <para>
///         A table detected by geometry (<see cref="PdfLayoutRegion.Source"/> is
///         <see cref="PdfLayoutRegionSource.Geometric"/>) has the same shape with no structure elements: its rows and
///         cells have no <c>StructureElement</c> and <see cref="Summary"/> is null, <see cref="CaptionBlocks"/> comes
///         from the position and text of the blocks around the table (see there), and
///         a first row whose texts are all bold above rows that are not is reported as a header row. A cell that
///         spans rows or columns (a ruled grid where a ruling is missing) reports its spans, and the rows count what
///         has content. Geometric regions are flat: a list inside a table cell is not detected as a list, and its
///         lines are part of the cell's blocks.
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
        CaptionSource = captionBlocks.Count > 0 ? PdfLayoutSource.Structure : null;
        Rows = rows;
        RowCount = rowCount;
        ColumnCount = columnCount;
        Summary = element.Element.TableSummary;
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutTable"/> class for a table detected by geometry.
    /// </summary>
    /// <param name="contentItems">The items of the table on the page, row by row.</param>
    /// <param name="pageIndex">The page of the table.</param>
    /// <param name="confidence">The confidence of the detection.</param>
    /// <param name="path">The synthetic path that identifies the table.</param>
    /// <param name="rows">The rows of the table on the page.</param>
    /// <param name="columnCount">The number of columns of the grid.</param>
    internal PdfLayoutTable(
        IReadOnlyList<PdfLayoutItem> contentItems,
        int pageIndex,
        double confidence,
        string path,
        IReadOnlyList<PdfLayoutTableRow> rows,
        int columnCount)
        : base(PdfLayoutRegionKind.Table, contentItems, pageIndex, confidence, path)
    {
        CaptionBlocks = [];
        Rows = rows;
        RowCount = rows.Count;
        ColumnCount = columnCount;
    }

    /// <summary>
    ///     Gets the rows of the table that have content on this page, in logical order.
    /// </summary>
    public IReadOnlyList<PdfLayoutTableRow> Rows { get; }

    /// <summary>
    ///     Gets the number of rows of the whole table, on all pages (rows without any content excluded).
    /// </summary>
    public int RowCount { get; internal set; }

    /// <summary>
    ///     Gets the number of columns of the grid of the whole table: the right edge of the rightmost cell, spans
    ///     included.
    /// </summary>
    public int ColumnCount { get; internal set; }

    /// <summary>
    ///     Gets the blocks of the table's caption that are on this page, in reading order; empty when the table has
    ///     none here. Never null.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The caption blocks are items of <see cref="PdfLayoutPage.Items"/> too (nothing is taken out of the
    ///         reading order), as the caption of a <see cref="PdfLayoutFigure"/> is; this property only says which
    ///         blocks they are. <see cref="CaptionSource"/> says how they were found.
    ///     </para>
    ///     <para>
    ///         <b>Tagged.</b> For a table from the structure, the <c>/Caption</c> element in the table
    ///         (<see cref="PdfLayoutSource.Structure"/>); the structure is authoritative and no geometric caption is
    ///         looked for.
    ///     </para>
    ///     <para>
    ///         <b>Geometric.</b> A table detected by geometry gets the body block that lies directly below it, or else
    ///         directly above it (<see cref="PdfLayoutSource.Geometry"/>), by the rule of
    ///         <see cref="PdfLayoutFigure.CaptionBlocks"/> with a table label in place of the figure label: the block
    ///         is upright, outside the tables and lists of the page, overlaps the table's horizontal extent by at least
    ///         half of the narrower of the two, is at most 1.5 times its line size from the table, and starts with a
    ///         table label and a number (<c>Table 3</c>, <c>Tab. 3</c>, <c>Table A-1</c>, <c>Tabelle 3</c>,
    ///         <c>Tabla</c>, <c>Tableau</c>, <c>Tabela</c>, <c>Tabella</c>, <c>Tabell</c>, <c>Tabel</c>,
    ///         <c>Tabulka</c>, and the Chinese and Japanese <c>表</c> followed by a number; case ignored) with at most
    ///         four lines, or, below the table only, is in the distinct caption style (at most three lines, a dominant
    ///         font size of at most 92 % of the page's body font size, bold or italic). A block is the caption of at
    ///         most one figure or table, and a block with a label wins over one with only the style. The rule is a
    ///         heuristic: a paragraph that begins with "Table 3 shows" right below a table is taken for its caption.
    ///         A geometric table that continues on the next page is captioned on the page where the caption is.
    ///     </para>
    /// </remarks>
    public IReadOnlyList<PdfLayoutBlock> CaptionBlocks { get; internal set; }

    /// <summary>
    ///     Gets the text of the caption (the blocks' texts, separated by line feeds), or null when the table has no
    ///     caption on this page.
    /// </summary>
    public string? CaptionText =>
        CaptionBlocks.Count > 0 ? string.Join('\n', CaptionBlocks.Select(block => block.Text)) : null;

    /// <summary>
    ///     Gets how the caption was found: <see cref="PdfLayoutSource.Structure"/> for the <c>/Caption</c> element of a
    ///     tagged table, <see cref="PdfLayoutSource.Geometry"/> for a block found by its position and text; null when
    ///     the table has no caption on this page.
    /// </summary>
    public PdfLayoutSource? CaptionSource { get; internal set; }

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
    ///     Joins the parts of a geometric table that continues over several pages into the whole table: the rows of
    ///     each part are numbered after the rows of the parts before it.
    /// </summary>
    /// <param name="parts">The parts on consecutive pages, in page order; at least one.</param>
    internal static void Join(IReadOnlyList<PdfLayoutTable> parts)
    {
        // Number the rows of each part after the rows of the earlier parts
        var total = 0;
        foreach (var rows in parts.Select(part => part.Rows))
        {
            foreach (var row in rows)
            {
                row.Index += total;
            }

            total += rows.Count;
        }

        var columns = parts.Max(part => part.ColumnCount);
        foreach (var part in parts)
        {
            part.RowCount = total;
            part.ColumnCount = columns;
            part.FirstPageIndex = parts[0].FirstPageIndex;
            part.LastPageIndex = parts[^1].LastPageIndex;
            part.StructurePath = parts[0].StructurePath;
        }
    }

    /// <summary>
    ///     Describes the table, for diagnostics.
    /// </summary>
    /// <returns>For example <c>table 3 rows of 12 (4 columns)</c>.</returns>
    public override string ToString() =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"table {Rows.Count} rows of {RowCount} ({ColumnCount} columns)");
}
