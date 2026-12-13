using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A region found by geometry on a page, before the page's items are ordered: its blocks and the shape of its
///     rows or items, which become a <see cref="PdfLayoutRegion"/> once the blocks have reading indexes.
/// </summary>
/// <param name="Confidence">The confidence of the detection.</param>
internal abstract record RegionPlan(double Confidence)
{
    /// <summary>
    ///     Gets the blocks of the region in region order (row by row, item by item).
    /// </summary>
    public abstract IEnumerable<PdfLayoutBlock> Blocks { get; }
}

/// <summary>
///     A table found by geometry.
/// </summary>
/// <param name="Rows">The rows with content, top to bottom.</param>
/// <param name="ColumnCount">The number of columns of the grid.</param>
/// <param name="Confidence">The confidence of the detection.</param>
internal sealed record TablePlan(IReadOnlyList<RowPlan> Rows, int ColumnCount, double Confidence) : RegionPlan(Confidence)
{
    /// <inheritdoc/>
    public override IEnumerable<PdfLayoutBlock> Blocks => Rows.SelectMany(row => row.Cells).SelectMany(cell => cell.Blocks);
}

/// <summary>
///     A row of a <see cref="TablePlan"/>.
/// </summary>
/// <param name="Cells">The cells, left to right.</param>
internal sealed record RowPlan(IReadOnlyList<CellPlan> Cells);

/// <summary>
///     A cell of a <see cref="RowPlan"/>.
/// </summary>
/// <param name="Column">The grid column of the left edge.</param>
/// <param name="RowSpan">The number of rows the cell spans.</param>
/// <param name="ColSpan">The number of columns the cell spans.</param>
/// <param name="Blocks">The blocks of the cell; empty for an empty cell.</param>
internal sealed record CellPlan(int Column, int RowSpan, int ColSpan, IReadOnlyList<PdfLayoutBlock> Blocks);

/// <summary>
///     A list found by geometry.
/// </summary>
/// <param name="Numbering">The numbering of the list.</param>
/// <param name="Items">The items, top to bottom.</param>
/// <param name="Confidence">The confidence of the detection.</param>
internal sealed record ListPlan(PdfName Numbering, IReadOnlyList<ItemPlan> Items, double Confidence) : RegionPlan(Confidence)
{
    /// <inheritdoc/>
    public override IEnumerable<PdfLayoutBlock> Blocks => Items.SelectMany(item => item.Body is null ? new[] { item.Label } : new[] { item.Label, item.Body });
}

/// <summary>
///     An item of a <see cref="ListPlan"/>.
/// </summary>
/// <param name="Label">The block of the label.</param>
/// <param name="Body">The block of the body, or null.</param>
internal sealed record ItemPlan(PdfLayoutBlock Label, PdfLayoutBlock? Body);

/// <summary>
///     What a detection pass found: the regions and the lines it took, which the next pass and the block
///     segmentation must not use again.
/// </summary>
/// <param name="Plans">The regions.</param>
/// <param name="Consumed">The lines that belong to the regions.</param>
internal sealed record RegionScan(IReadOnlyList<RegionPlan> Plans, IReadOnlySet<PdfLayoutLine> Consumed);

/// <summary>
///     The lines of one row of text: the lines that share a baseline, left to right. Lines that the line grouping split
///     at a wide gap (table cells, a bullet and its text set apart) are the lines of one row.
/// </summary>
/// <remarks>
///     Only upright lines are put into rows; the detections of whitespace tables and lists need one frame in which
///     "left" and "below" mean something.
/// </remarks>
internal sealed class LineRow
{
    /// <summary>
    ///     The largest distance between the baselines of lines of one row, as a ratio of their size.
    /// </summary>
    internal const double BaselineRatio = 0.35;

    /// <summary>
    ///     Initializes a new instance of the <see cref="LineRow"/> class.
    /// </summary>
    /// <param name="lines">The lines of the row; must not be empty.</param>
    private LineRow(List<PdfLayoutLine> lines)
    {
        lines.Sort((first, second) => first.U0.CompareTo(second.U0));
        Lines = lines;
        Baseline = LayoutGeometry.Median(lines.Select(line => line.Baseline));
        Size = LayoutGeometry.Median(lines.Select(line => line.Size));
    }

    /// <summary>
    ///     Gets the lines of the row, left to right.
    /// </summary>
    public IReadOnlyList<PdfLayoutLine> Lines { get; }

    /// <summary>
    ///     Gets the median baseline of the row.
    /// </summary>
    public double Baseline { get; }

    /// <summary>
    ///     Gets the median size of the lines of the row.
    /// </summary>
    public double Size { get; }

    /// <summary>
    ///     Groups the upright lines of a page into rows, top to bottom.
    /// </summary>
    /// <param name="lines">The lines of the page.</param>
    /// <returns>The rows of the upright lines.</returns>
    public static List<LineRow> Build(IEnumerable<PdfLayoutLine> lines)
    {
        var sorted = lines
            .Where(line => line.Frame.Angle <= 0.0) // upright: angles are normalized into [0, 360), so 0 is exact
            .OrderBy(line => line.Baseline)
            .ThenBy(line => line.U0)
            .ToList();
        var rows = new List<LineRow>();
        var current = new List<PdfLayoutLine>();
        foreach (var line in sorted)
        {
            if (current.Count > 0 && line.Baseline - current[0].Baseline > BaselineRatio * Math.Max(line.Size, current[0].Size))
            {
                rows.Add(new LineRow(current));
                current = [];
            }

            current.Add(line);
        }

        if (current.Count > 0)
        {
            rows.Add(new LineRow(current));
        }

        return rows;
    }
}
