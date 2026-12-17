using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A cell of a table row, from a tagged <c>/TH</c> or <c>/TD</c> element or detected from the page geometry, with
///     its position in the grid, spans, header flags, and content.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="RowSpan"/>, <see cref="ColSpan"/>, <see cref="Scope"/>, and <see cref="HeaderIds"/> come from the
///         element's table attributes (<c>/A</c> with owner <c>/Table</c>, or the attribute classes named by
///         <c>/C</c>, with the precedence PdfKitCore's <see cref="PdfStructureElement.GetAttribute"/> gives them); the
///         defaults are a span of 1 and no scope or headers.
///     </para>
///     <para>
///         <see cref="Items"/> are the layout items of the cell's own content on the page in reading order; the items
///         of a table or list inside the cell are not among them but in <see cref="Regions"/> (and in the outer
///         region's <see cref="PdfLayoutRegion.ContentItems"/>). A cell with no content on this page has no items and
///         no bounds. Immutable and safe to share between threads.
///     </para>
/// </remarks>
public sealed class PdfLayoutTableCell
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutTableCell"/> class.
    /// </summary>
    /// <param name="element">The <c>/TH</c> or <c>/TD</c> element.</param>
    /// <param name="column">The grid column of the cell's left edge.</param>
    /// <param name="isInHead">Whether the cell is in a <c>/THead</c> row.</param>
    /// <param name="items">The cell's own items on the page, in reading order.</param>
    /// <param name="regions">The tables and lists inside the cell.</param>
    /// <param name="bounds">The bounds of the cell's content, or null.</param>
    internal PdfLayoutTableCell(
        PdfLogicalElement element,
        int column,
        bool isInHead,
        IReadOnlyList<PdfLayoutItem> items,
        IReadOnlyList<PdfLayoutRegion> regions,
        PdfDisplayRectangle? bounds)
    {
        var source = element.Element;
        StructureElement = element;
        Column = column;
        IsHeaderCell = element.StandardType?.Value == "TH";
        IsInHead = isInHead;
        RowSpan = source.RowSpan;
        ColSpan = source.ColSpan;
        Scope = source.TableScope;
        Id = source.Id?.ToText();
        HeaderIds = [.. source.TableHeaders.Select(header => header.ToText())];
        Items = items;
        Blocks = [.. items.OfType<PdfLayoutBlock>()];
        Regions = regions;
        DisplayBounds = bounds;
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutTableCell"/> class for a cell detected by geometry.
    /// </summary>
    /// <param name="column">The grid column of the cell's left edge.</param>
    /// <param name="rowSpan">The number of rows the cell spans.</param>
    /// <param name="colSpan">The number of columns the cell spans.</param>
    /// <param name="isHeader">Whether the cell is a header cell.</param>
    /// <param name="blocks">The blocks of the cell, in reading order.</param>
    internal PdfLayoutTableCell(int column, int rowSpan, int colSpan, bool isHeader, IReadOnlyList<PdfLayoutBlock> blocks)
    {
        Column = column;
        IsHeaderCell = isHeader;
        RowSpan = rowSpan;
        ColSpan = colSpan;
        HeaderIds = [];
        Items = blocks;
        Blocks = blocks;
        Regions = [];
        DisplayBounds = blocks.Count > 0 ? LayoutGeometry.Union(blocks.Select(block => block.DisplayBounds)) : null;
    }

    /// <summary>
    ///     Gets the structure element of the cell, or null for a cell detected by geometry.
    /// </summary>
    public PdfLogicalElement? StructureElement { get; }

    /// <summary>
    ///     Gets the zero-based grid column of the cell's left edge, counting the columns that cells of earlier rows
    ///     occupy through their row spans.
    /// </summary>
    public int Column { get; }

    /// <summary>
    ///     Gets the number of rows the cell spans (<c>/RowSpan</c>), at least 1.
    /// </summary>
    public int RowSpan { get; }

    /// <summary>
    ///     Gets the number of columns the cell spans (<c>/ColSpan</c>), at least 1.
    /// </summary>
    public int ColSpan { get; }

    /// <summary>
    ///     Gets a value indicating whether the cell is a header cell by its own type (<c>/TH</c>).
    /// </summary>
    public bool IsHeaderCell { get; }

    /// <summary>
    ///     Gets a value indicating whether the cell is in the table head (its row is in a <c>/THead</c>).
    /// </summary>
    public bool IsInHead { get; }

    /// <summary>
    ///     Gets a value indicating whether the cell is a header: a <c>/TH</c> cell or a cell in the table head.
    /// </summary>
    public bool IsHeader => IsHeaderCell || IsInHead;

    /// <summary>
    ///     Gets the scope of a header cell (<c>/Scope</c>: <c>/Row</c>, <c>/Column</c>, or <c>/Both</c>), or null.
    /// </summary>
    public PdfName? Scope { get; }

    /// <summary>
    ///     Gets the identifier of the cell (<c>/ID</c>) that data cells name in their <see cref="HeaderIds"/>, or null.
    /// </summary>
    public string? Id { get; }

    /// <summary>
    ///     Gets the identifiers of the header cells that apply to this cell (<c>/Headers</c>); empty when absent. Use
    ///     <see cref="PdfLayoutTable.FindCellById"/> to find the cells on the page.
    /// </summary>
    public IReadOnlyList<string> HeaderIds { get; }

    /// <summary>
    ///     Gets the layout items (blocks and figures) of the cell's own content on this page, in reading order; empty
    ///     for a cell with no content here.
    /// </summary>
    public IReadOnlyList<PdfLayoutItem> Items { get; }

    /// <summary>
    ///     Gets the blocks among <see cref="Items"/>.
    /// </summary>
    public IReadOnlyList<PdfLayoutBlock> Blocks { get; }

    /// <summary>
    ///     Gets the text of the cell: the texts of its blocks (<see cref="PdfLayoutBlock.Text"/>, with the clean-up of
    ///     <see cref="PdfLayoutOptions.Text"/> applied), separated by line feeds; empty for an empty cell. It is joined
    ///     from the blocks when read, so it always equals their cleaned text.
    /// </summary>
    public string Text => string.Join('\n', Blocks.Select(block => block.Text));

    /// <summary>
    ///     Gets the tables and lists inside the cell, in reading order; empty when it has none on this page.
    /// </summary>
    public IReadOnlyList<PdfLayoutRegion> Regions { get; }

    /// <summary>
    ///     Gets the bounds of the cell's content (its items and its regions) on this page in display space, or null
    ///     when it has none here.
    /// </summary>
    public PdfDisplayRectangle? DisplayBounds { get; }

    /// <summary>
    ///     Returns the text of the cell.
    /// </summary>
    /// <returns><see cref="Text"/>.</returns>
    public override string ToString() => Text;
}
