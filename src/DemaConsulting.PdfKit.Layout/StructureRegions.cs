namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Builds the structured regions (tables and lists) of one page from the tagged structure and the items already
///     laid out and numbered.
/// </summary>
/// <remarks>
///     <para>
///         The items of the page know the structure element they come from, so a region is made by grouping them under
///         the elements of the region: a table by its <c>/TR</c>, <c>/TH</c>, and <c>/TD</c> elements, a list by its
///         <c>/LI</c>, <c>/Lbl</c>, and <c>/LBody</c> elements. An element is only used when its subtree has content
///         on the page (the page ranges the structure layout computed), so the work for one page is bounded by the
///         elements that reach it. Every walk uses an explicit stack; the only recursion is the nesting of regions
///         (a list inside a table cell inside a list item and so on), which is cut at
///         <see cref="MaxNesting"/> levels, below which a table or list is read as plain content of the region above it.
///         A grid is cut at <see cref="MaxColumns"/> columns. The token is polled every 256 elements.
///     </para>
///     <para>
///         An instance serves one page and is not shared between threads.
///     </para>
/// </remarks>
internal sealed class StructureRegions
{
    /// <summary>
    ///     The deepest level of nested regions that is reported; deeper tables and lists are plain content.
    /// </summary>
    internal const int MaxNesting = 8;

    /// <summary>
    ///     The largest number of grid columns of a table; wider spans are cut.
    /// </summary>
    internal const int MaxColumns = 1024;

    /// <summary>
    ///     The page ranges of the elements' subtrees (see <see cref="StructureLayout"/>).
    /// </summary>
    private readonly Dictionary<PdfLogicalElement, (int First, int Last)> _ranges;

    /// <summary>
    ///     The page.
    /// </summary>
    private readonly int _pageIndex;

    /// <summary>
    ///     The items of the page by the element they come from, each list in reading order.
    /// </summary>
    private readonly Dictionary<PdfLogicalElement, List<PdfLayoutItem>> _itemsOf = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The token that cancels the building.
    /// </summary>
    private readonly CancellationToken _cancellationToken;

    /// <summary>
    ///     The number of elements visited, for polling.
    /// </summary>
    private int _steps;

    /// <summary>
    ///     Initializes a new instance of the <see cref="StructureRegions"/> class.
    /// </summary>
    /// <param name="ranges">The page ranges of the elements' subtrees.</param>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <param name="items">The numbered items of the page, in reading order.</param>
    /// <param name="cancellationToken">The token that cancels the building.</param>
    public StructureRegions(
        Dictionary<PdfLogicalElement, (int First, int Last)> ranges,
        int pageIndex,
        IReadOnlyList<PdfLayoutItem> items,
        CancellationToken cancellationToken)
    {
        _ranges = ranges;
        _pageIndex = pageIndex;
        _cancellationToken = cancellationToken;
        foreach (var item in items.Where(item => item.StructureElement is not null))
        {
            var element = item.StructureElement!;
            if (!_itemsOf.TryGetValue(element, out var list))
            {
                list = [];
                _itemsOf[element] = list;
            }

            list.Add(item);
        }
    }

    /// <summary>
    ///     Builds the outermost regions of the page.
    /// </summary>
    /// <param name="roots">The root elements of the logical structure.</param>
    /// <returns>The regions in reading order (by their first item).</returns>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    public List<PdfLayoutRegion> Build(IReadOnlyList<PdfLogicalElement> roots) =>
        [.. FindRegions(roots, 0).OrderBy(region => region.FirstItemIndex)];

    /// <summary>
    ///     Decides whether an element is the root of a region.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>True for a <c>/Table</c> or <c>/L</c> element.</returns>
    private static bool IsRegionRoot(PdfLogicalElement element) => element.StandardType?.Value is "Table" or "L";

    /// <summary>
    ///     Gets the standard type name of an element, or an empty string.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>The standard type name.</returns>
    private static string TypeName(PdfLogicalElement element) => element.StandardType?.Value ?? string.Empty;

    /// <summary>
    ///     Decides whether an element's subtree has content on the page.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>True when the page is in the subtree's page range.</returns>
    private bool Covers(PdfLogicalElement element) =>
        _ranges.TryGetValue(element, out var range) && range.First <= _pageIndex && _pageIndex <= range.Last;

    /// <summary>
    ///     Polls the token every 256 elements.
    /// </summary>
    private void Poll() => LayoutGeometry.Poll(_steps++, _cancellationToken);

    /// <summary>
    ///     Finds and builds the nearest regions at or below some elements, in logical order, without descending into
    ///     a region that was built.
    /// </summary>
    /// <param name="starts">The elements to start from, in logical order.</param>
    /// <param name="level">The nesting level of the regions found.</param>
    /// <returns>The regions in logical order.</returns>
    private List<PdfLayoutRegion> FindRegions(IEnumerable<PdfLogicalElement> starts, int level)
    {
        var regions = new List<PdfLayoutRegion>();
        var stack = new Stack<PdfLogicalElement>(starts.Reverse());
        while (stack.TryPop(out var element))
        {
            Poll();
            if (!Covers(element))
            {
                continue;
            }

            // A region is built whole; anything else is looked through
            if (level < MaxNesting && IsRegionRoot(element))
            {
                PdfLayoutRegion? region = TypeName(element) == "Table" ? BuildTable(element, level) : BuildList(element, level);
                if (region is not null)
                {
                    regions.Add(region);
                }

                continue;
            }

            for (var index = element.Children.Count - 1; index >= 0; index--)
            {
                stack.Push(element.Children[index]);
            }
        }

        return regions;
    }

    /// <summary>
    ///     Collects the items of the page under an element in reading order, leaving out the subtrees of nested
    ///     regions that are reported (when asked) and of elements a caller skips.
    /// </summary>
    /// <param name="root">The element.</param>
    /// <param name="level">The nesting level of the region the element is in.</param>
    /// <param name="excludeNested">Whether the items of nested regions are left out.</param>
    /// <param name="skip">A test for child elements to leave out with their subtrees, or null.</param>
    /// <returns>The items sorted by reading index.</returns>
    private List<PdfLayoutItem> Collect(PdfLogicalElement root, int level, bool excludeNested, Func<PdfLogicalElement, bool>? skip = null)
    {
        var items = new List<PdfLayoutItem>();
        var stack = new Stack<PdfLogicalElement>();
        stack.Push(root);
        while (stack.TryPop(out var element))
        {
            Poll();
            if (!Covers(element))
            {
                continue;
            }

            if (!ReferenceEquals(element, root) && ((excludeNested && level + 1 < MaxNesting && IsRegionRoot(element)) || skip?.Invoke(element) == true))
            {
                continue;
            }

            if (_itemsOf.TryGetValue(element, out var own))
            {
                items.AddRange(own);
            }

            for (var index = element.Children.Count - 1; index >= 0; index--)
            {
                stack.Push(element.Children[index]);
            }
        }

        items.Sort((first, second) => first.ReadingIndex.CompareTo(second.ReadingIndex));
        return items;
    }

    /// <summary>
    ///     Computes the bounds of items and regions.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <param name="regions">The regions.</param>
    /// <returns>The union of their bounds, or null when there are none.</returns>
    private static PdfDisplayRectangle? BoundsOf(IEnumerable<PdfLayoutItem> items, IEnumerable<PdfLayoutRegion> regions)
    {
        var all = items.Select(item => item.DisplayBounds).Concat(regions.Select(region => region.DisplayBounds)).ToList();
        return all.Count > 0 ? LayoutGeometry.Union(all) : null;
    }

    /// <summary>
    ///     Builds the table of a <c>/Table</c> element.
    /// </summary>
    /// <param name="table">The element.</param>
    /// <param name="level">The nesting level of the table.</param>
    /// <returns>The table, or null when it has no item on the page.</returns>
    private PdfLayoutTable? BuildTable(PdfLogicalElement table, int level)
    {
        var contentItems = Collect(table, level, excludeNested: false);
        if (contentItems.Count == 0)
        {
            return null;
        }

        // The rows of the whole table in logical order, with their sections, and the caption
        var (rows, captions) = CollectTableParts(table);

        // Place every cell in the grid of the whole table, so rows on other pages are accounted for, and build the
        // rows that have content on the page; rows without any content are not counted or numbered
        var occupied = new int[MaxColumns];
        var columnCount = 0;
        var contentRowCount = 0;
        var built = new List<PdfLayoutTableRow>();
        foreach (var (row, section) in rows)
        {
            var isOnPage = Covers(row);
            var cells = PlaceRowCells(row, section, isOnPage, level, occupied, ref columnCount);

            // A row with content on some page counts and is numbered among the rows of the whole table; one with
            // content on this page is built
            if (_ranges.TryGetValue(row, out var range) && range.First <= range.Last)
            {
                if (isOnPage)
                {
                    built.Add(new PdfLayoutTableRow(row, contentRowCount, section?.StandardType, cells));
                }

                contentRowCount++;
            }
        }

        var captionBlocks = captions.SelectMany(caption => Collect(caption, level, excludeNested: true)).OfType<PdfLayoutBlock>().ToList();
        var (first, last) = _ranges[table];
        return new PdfLayoutTable(table, contentItems, first, last, captionBlocks, built, contentRowCount, columnCount);
    }

    /// <summary>
    ///     Finds the rows and the captions of a <c>/Table</c> element.
    /// </summary>
    /// <param name="table">The element.</param>
    /// <returns>The rows in logical order, each with its section (<c>/THead</c>, <c>/TBody</c>, or <c>/TFoot</c>) or null, and the captions.</returns>
    private (List<(PdfLogicalElement Row, PdfLogicalElement? Section)> Rows, List<PdfLogicalElement> Captions) CollectTableParts(PdfLogicalElement table)
    {
        var rows = new List<(PdfLogicalElement Row, PdfLogicalElement? Section)>();
        var captions = new List<PdfLogicalElement>();
        foreach (var child in table.Children)
        {
            Poll();
            switch (TypeName(child))
            {
                case "TR":
                    rows.Add((child, null));
                    break;
                case "THead" or "TBody" or "TFoot":
                    foreach (var row in child.Children)
                    {
                        Poll();
                        if (TypeName(row) == "TR")
                        {
                            rows.Add((row, child));
                        }
                    }

                    break;
                case "Caption":
                    captions.Add(child);
                    break;
                default:
                    // Elements the table model does not know stay in the content items only
                    break;
            }
        }

        return (rows, captions);
    }

    /// <summary>
    ///     Places the cells of a row in the grid of the table and builds those of a row on the page.
    /// </summary>
    /// <param name="row">The <c>/TR</c> element.</param>
    /// <param name="section">The section the row is in, or null.</param>
    /// <param name="isOnPage">Whether the row has content on the page, so its cells are built.</param>
    /// <param name="level">The nesting level of the table.</param>
    /// <param name="occupied">For each column, the number of rows the cell above it still spans; updated.</param>
    /// <param name="columnCount">The number of columns of the table so far; updated.</param>
    /// <returns>The cells of the row; empty when the row is not on the page.</returns>
    private List<PdfLayoutTableCell> PlaceRowCells(
        PdfLogicalElement row,
        PdfLogicalElement? section,
        bool isOnPage,
        int level,
        int[] occupied,
        ref int columnCount)
    {
        var cells = new List<PdfLayoutTableCell>();
        var column = 0;
        foreach (var cell in row.Children)
        {
            Poll();
            if (TypeName(cell) is not ("TH" or "TD"))
            {
                continue;
            }

            while (column < MaxColumns && occupied[column] > 0)
            {
                column++;
            }

            if (column >= MaxColumns)
            {
                break;
            }

            var source = cell.Element;
            var span = Math.Min(source.ColSpan, MaxColumns - column);
            for (var covered = column; covered < column + span; covered++)
            {
                occupied[covered] = source.RowSpan;
            }

            columnCount = Math.Max(columnCount, column + span);
            if (isOnPage)
            {
                cells.Add(BuildCell(cell, column, section is not null && TypeName(section) == "THead", level));
            }

            column += span;
        }

        // A row ends: every span has one row less to go
        for (var index = 0; index < columnCount; index++)
        {
            if (occupied[index] > 0)
            {
                occupied[index]--;
            }
        }

        return cells;
    }

    /// <summary>
    ///     Builds a cell of a table row.
    /// </summary>
    /// <param name="cell">The <c>/TH</c> or <c>/TD</c> element.</param>
    /// <param name="column">The grid column of the cell.</param>
    /// <param name="isInHead">Whether the cell's row is in a <c>/THead</c>.</param>
    /// <param name="level">The nesting level of the table.</param>
    /// <returns>The cell.</returns>
    private PdfLayoutTableCell BuildCell(PdfLogicalElement cell, int column, bool isInHead, int level)
    {
        var items = Collect(cell, level, excludeNested: true);
        var regions = FindRegions(cell.Children, level + 1);
        return new PdfLayoutTableCell(cell, column, isInHead, items, regions, BoundsOf(items, regions));
    }

    /// <summary>
    ///     Builds the list of an <c>/L</c> element.
    /// </summary>
    /// <param name="list">The element.</param>
    /// <param name="level">The nesting level of the list.</param>
    /// <returns>The list, or null when it has no item on the page.</returns>
    private PdfLayoutList? BuildList(PdfLogicalElement list, int level)
    {
        var contentItems = Collect(list, level, excludeNested: false);
        if (contentItems.Count == 0)
        {
            return null;
        }

        // The items of the whole list: each /LI, and a nested /L written directly in the list as an item of its own
        var entries = new List<PdfLogicalElement>();
        foreach (var child in list.Children)
        {
            Poll();
            if (TypeName(child) is "LI" or "L")
            {
                entries.Add(child);
            }
        }

        var built = new List<PdfLayoutListItem>();
        for (var index = 0; index < entries.Count; index++)
        {
            Poll();
            if (Covers(entries[index]) && BuildListItem(entries[index], index, level) is { } item)
            {
                built.Add(item);
            }
        }

        var (first, last) = _ranges[list];
        return new PdfLayoutList(list, contentItems, first, last, built, entries.Count);
    }

    /// <summary>
    ///     Builds an item of a list.
    /// </summary>
    /// <param name="entry">The <c>/LI</c> element, or a nested <c>/L</c> element.</param>
    /// <param name="index">The index of the item among the items of the whole list.</param>
    /// <param name="level">The nesting level of the list.</param>
    /// <returns>The item, or null when it has nothing on the page.</returns>
    private PdfLayoutListItem? BuildListItem(PdfLogicalElement entry, int index, int level)
    {
        // A nested list directly in the list is an item with no label and no body
        var isList = TypeName(entry) == "L";
        var regions = FindRegions(isList ? [entry] : entry.Children, level + 1);
        var labelBlocks = isList
            ? []
            : entry.Children.Where(child => TypeName(child) == "Lbl").SelectMany(label => Collect(label, level, excludeNested: true)).OfType<PdfLayoutBlock>().ToList();
        var bodyItems = isList ? [] : Collect(entry, level, excludeNested: true, element => TypeName(element) == "Lbl" && ReferenceEquals(element.Parent, entry));
        if (labelBlocks.Count + bodyItems.Count + regions.Count == 0)
        {
            return null;
        }

        var bounds = BoundsOf(labelBlocks.Cast<PdfLayoutItem>().Concat(bodyItems), regions)!.Value;
        return new PdfLayoutListItem(entry, index, labelBlocks, bodyItems, regions, bounds);
    }
}
