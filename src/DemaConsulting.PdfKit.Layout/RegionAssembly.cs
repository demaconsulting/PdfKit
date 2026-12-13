namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Puts the regions found by geometry into the reading order of a page and builds the public region objects, and
///     joins the tables that continue across pages.
/// </summary>
/// <remarks>
///     <para>
///         <b>Items.</b> The blocks of a region were made by the detection, so the reading order places them with the
///         rest of the page. The assembly then makes each region's blocks consecutive: the region is read where its
///         first block was read, row by row (cell by cell) or item by item (label, then body), and the page's items are
///         numbered again. A block that header and footer detection took out of the body is left out of its region; a
///         region left with no block is dropped, and a list item whose label was taken out is dropped (its body stays an
///         ordinary block).
///     </para>
///     <para>
///         <b>Tables across pages.</b> The last region of a page that is a geometric table and ends the page's items, and
///         the first region of the next analyzed page that is a geometric table and starts its items, are parts of one
///         table when their column counts are equal and at least two columns have an edge (left, right, or center) in
///         common within <see cref="PdfGeometricRegionOptions.AlignmentToleranceRatio"/> times the body font size. The
///         parts then report the same path, page range, row count, and column count, and number their rows in the whole
///         table. A header row repeated on the later page is a row of its own; a heading or caption between the table
///         and the page edge keeps the parts apart. The work is linear in the regions. Stateless and safe for concurrent
///         use.
///     </para>
/// </remarks>
internal static class RegionAssembly
{
    /// <summary>
    ///     The body font size assumed for a page without text, in points.
    /// </summary>
    private const double DefaultBodySize = 10.0;

    /// <summary>
    ///     Makes the blocks of the regions consecutive in reading order and builds the regions.
    /// </summary>
    /// <param name="plans">The regions found for the page.</param>
    /// <param name="ordered">The items of the page in reading order, numbered.</param>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <returns>The items in their final reading order, numbered, and the regions in reading order.</returns>
    public static (IReadOnlyList<PdfLayoutItem> Items, IReadOnlyList<PdfLayoutRegion> Regions) Apply(
        IReadOnlyList<RegionPlan> plans,
        IReadOnlyList<PdfLayoutItem> ordered,
        int pageIndex)
    {
        // Keep the blocks that are still in the body, and drop what is left empty
        var present = new HashSet<PdfLayoutItem>(ordered, ReferenceEqualityComparer.Instance);
        var live = plans.Select(plan => Prune(plan, present)).OfType<RegionPlan>().ToList();
        if (live.Count == 0)
        {
            return (ordered, []);
        }

        // Each region is read where its first block is read
        var planOf = new Dictionary<PdfLayoutItem, RegionPlan>(ReferenceEqualityComparer.Instance);
        foreach (var plan in live)
        {
            foreach (var block in plan.Blocks)
            {
                planOf[block] = plan;
            }
        }

        var items = new List<PdfLayoutItem>(ordered.Count);
        var sequence = new List<RegionPlan>();
        var seen = new HashSet<RegionPlan>(ReferenceEqualityComparer.Instance);
        foreach (var item in ordered)
        {
            if (!planOf.TryGetValue(item, out var plan))
            {
                items.Add(item);
            }
            else if (seen.Add(plan))
            {
                sequence.Add(plan);
                items.AddRange(plan.Blocks);
            }
        }

        PdfLayoutItem.Number(items);
        return (items, [.. sequence.Select((plan, ordinal) => Build(plan, pageIndex, ordinal))]);
    }

    /// <summary>
    ///     Joins the geometric tables that continue on the next analyzed page.
    /// </summary>
    /// <param name="pages">The analyzed pages, in any order.</param>
    /// <param name="options">The region options.</param>
    /// <param name="cancellationToken">The token that cancels the joining.</param>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    public static void JoinTables(IReadOnlyList<PdfLayoutPage> pages, PdfGeometricRegionOptions options, CancellationToken cancellationToken)
    {
        List<PdfLayoutTable>? chain = null;
        var last = -2;
        foreach (var page in pages.OrderBy(page => page.PageIndex))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var head = Table(page.Regions.Count > 0 ? page.Regions[0] : null, region => region.FirstItemIndex == 0);
            var tail = Table(page.Regions.Count > 0 ? page.Regions[^1] : null, region => region.ContentItems[^1].ReadingIndex == page.Items.Count - 1);
            var tolerance = options.AlignmentToleranceRatio * (page.BodyFontSize > 0.0 ? page.BodyFontSize : DefaultBodySize);
            var isJoined = chain is not null && head is not null && page.PageIndex == last + 1 && ShareColumns(chain[^1], head, tolerance);
            if (isJoined)
            {
                chain!.Add(head!);
            }

            if (!isJoined || !ReferenceEquals(head, tail))
            {
                Finish(chain);
                chain = tail is null ? null : [tail];
            }

            last = page.PageIndex;
        }

        Finish(chain);
    }

    /// <summary>
    ///     Joins a chain of table parts when it has more than one.
    /// </summary>
    /// <param name="chain">The parts, or null.</param>
    private static void Finish(List<PdfLayoutTable>? chain)
    {
        if (chain is { Count: > 1 })
        {
            PdfLayoutTable.Join(chain);
        }
    }

    /// <summary>
    ///     Returns a region as a geometric table when it is one and meets a condition.
    /// </summary>
    /// <param name="region">The region, or null.</param>
    /// <param name="condition">The condition.</param>
    /// <returns>The table, or null.</returns>
    private static PdfLayoutTable? Table(PdfLayoutRegion? region, Func<PdfLayoutRegion, bool> condition) =>
        region is PdfLayoutTable { Source: PdfLayoutRegionSource.Geometric } table && condition(table) ? table : null;

    /// <summary>
    ///     Decides whether two table parts have the same columns: the same number, and at least two columns whose
    ///     horizontal extent has a common left, right, or center edge.
    /// </summary>
    /// <param name="first">The earlier part.</param>
    /// <param name="second">The later part.</param>
    /// <param name="tolerance">The largest difference between edges.</param>
    /// <returns>True when the parts look like one table.</returns>
    private static bool ShareColumns(PdfLayoutTable first, PdfLayoutTable second, double tolerance)
    {
        if (first.ColumnCount != second.ColumnCount)
        {
            return false;
        }

        var (before, after) = (Extents(first), Extents(second));
        var common = before.Keys.Intersect(after.Keys).ToList();
        return common.Count >= 2 && common.All(column => SharesEdge(before[column], after[column], tolerance));
    }

    /// <summary>
    ///     Measures the horizontal extent of the content of each column of a table.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <returns>For each column with single-column cells that have content, the left and right edge of the content.</returns>
    private static Dictionary<int, (double Left, double Right)> Extents(PdfLayoutTable table)
    {
        var extents = new Dictionary<int, (double Left, double Right)>();
        foreach (var cell in table.Rows.SelectMany(row => row.Cells).Where(cell => cell.ColSpan == 1 && cell.DisplayBounds is not null))
        {
            var bounds = cell.DisplayBounds!.Value;
            extents[cell.Column] = extents.TryGetValue(cell.Column, out var known)
                ? (Math.Min(known.Left, bounds.X), Math.Max(known.Right, bounds.Right))
                : (bounds.X, bounds.Right);
        }

        return extents;
    }

    /// <summary>
    ///     Decides whether two extents have a left, right, or center edge in common.
    /// </summary>
    /// <param name="first">The first extent.</param>
    /// <param name="second">The second extent.</param>
    /// <param name="tolerance">The largest difference between edges.</param>
    /// <returns>True when an edge matches.</returns>
    private static bool SharesEdge((double Left, double Right) first, (double Left, double Right) second, double tolerance) =>
        Math.Abs(first.Left - second.Left) <= tolerance ||
        Math.Abs(first.Right - second.Right) <= tolerance ||
        Math.Abs(((first.Left + first.Right) / 2.0) - ((second.Left + second.Right) / 2.0)) <= tolerance;

    /// <summary>
    ///     Keeps the blocks of a plan that are still among the page's items.
    /// </summary>
    /// <param name="plan">The plan.</param>
    /// <param name="present">The items of the page.</param>
    /// <returns>The plan with only present blocks, or null when nothing is left.</returns>
    private static RegionPlan? Prune(RegionPlan plan, HashSet<PdfLayoutItem> present)
    {
        if (plan is TablePlan table)
        {
            var rows = table.Rows
                .Select(row => new RowPlan([.. row.Cells.Select(cell => cell with { Blocks = [.. cell.Blocks.Where(present.Contains)] })]))
                .Where(row => row.Cells.Any(cell => cell.Blocks.Count > 0))
                .ToList();
            return rows.Count == 0 ? null : table with { Rows = rows };
        }

        var list = (ListPlan)plan;
        var items = list.Items
            .Where(item => present.Contains(item.Label))
            .Select(item => item.Body is not null && !present.Contains(item.Body) ? item with { Body = null } : item)
            .ToList();
        return items.Count == 0 ? null : list with { Items = items };
    }

    /// <summary>
    ///     Builds the public region of a plan.
    /// </summary>
    /// <param name="plan">The plan, whose blocks are numbered.</param>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <param name="ordinal">The position of the region among the geometric regions of the page.</param>
    /// <returns>The region.</returns>
    private static PdfLayoutRegion Build(RegionPlan plan, int pageIndex, int ordinal)
    {
        var path = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"geometric/{pageIndex}/{ordinal}");
        var content = new List<PdfLayoutItem>(plan.Blocks);
        if (plan is TablePlan table)
        {
            return new PdfLayoutTable(content, pageIndex, table.Confidence, path, BuildRows(table), table.ColumnCount);
        }

        var list = (ListPlan)plan;
        var items = list.Items.Select((item, index) => new PdfLayoutListItem(index, item.Label, item.Body)).ToList();
        return new PdfLayoutList(content, pageIndex, list.Confidence, path, list.Numbering, items);
    }

    /// <summary>
    ///     Builds the rows of a table, marking a bold first row above rows that are not bold as the header.
    /// </summary>
    /// <param name="table">The plan of the table.</param>
    /// <returns>The rows.</returns>
    private static List<PdfLayoutTableRow> BuildRows(TablePlan table)
    {
        var hasHeader = table.Rows.Count > 1 && IsBold(table.Rows[0]) && !IsBold(table.Rows[1]);
        return [.. table.Rows.Select((row, index) =>
        {
            var isHeader = hasHeader && index == 0;
            var cells = row.Cells.Select(cell => new PdfLayoutTableCell(cell.Column, cell.RowSpan, cell.ColSpan, isHeader, cell.Blocks)).ToList();
            return new PdfLayoutTableRow(index, isHeader, cells);
        })];
    }

    /// <summary>
    ///     Decides whether every block of a row is bold.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <returns>True when the row has text and all of it is bold.</returns>
    private static bool IsBold(RowPlan row)
    {
        var blocks = row.Cells.SelectMany(cell => cell.Blocks).ToList();
        return blocks.Count > 0 && blocks.All(block => block.Font.IsBold);
    }
}
