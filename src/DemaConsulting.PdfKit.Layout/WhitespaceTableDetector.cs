using System.Text.RegularExpressions;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Finds the tables a page sets with whitespace alone (the stream method of PDF table extraction): consecutive rows
///     of short texts that line up in columns separated by vertical whitespace channels.
/// </summary>
/// <remarks>
///     <para>
///         A <em>row</em> is the lines that share a baseline (see <see cref="LineRow"/>); the line grouping has already
///         split a row at every gap wider than the font size, so each line of a row is a candidate cell. A run of
///         consecutive rows is a candidate when every row has at least two lines, no line has more than
///         <see cref="PdfGeometricRegionOptions.MaxCellWords"/> words, and the distance between the baselines of
///         neighbors is at most <see cref="PdfGeometricRegionOptions.MaxRowSpacingRatio"/> times the font size; the run is
///         cut where a row spacing is more than <see cref="PdfGeometricRegionOptions.MaxRowSpacingVariation"/> times
///         the median spacing (the rows of a table are evenly spaced).
///     </para>
///     <para>
///         The columns are the unions of the horizontal extents of all lines of the run; a vertical whitespace channel
///         is a gap of at least <see cref="MinChannelRatio"/> times the font size between two unions that no line of
///         any row crosses. A run is a table when it has at least
///         <see cref="PdfGeometricRegionOptions.WhitespaceMinRows"/> rows and
///         <see cref="PdfGeometricRegionOptions.WhitespaceMinColumns"/> columns, no row has two lines in one column,
///         every column has a cell in at least half of the rows, the cells have at most
///         <see cref="PdfGeometricRegionOptions.MaxMeanCellWords"/> words on average, and in every column at least
///         <see cref="PdfGeometricRegionOptions.MinAlignedFraction"/> of the cells share a left, right, or center edge
///         within <see cref="PdfGeometricRegionOptions.AlignmentToleranceRatio"/> times the font size. Multi-column body
///         text and justified paragraphs have long cells and are not tables; narrow columns of running text, whose
///         cells of two or more words start with a lowercase letter in at least <see cref="ProseFraction"/> of the
///         cases (the line continues a sentence), are not tables either; a table whose first or last row breaks the
///         pattern is tried again without that row.
///     </para>
///     <para>
///         The confidence is <c>0.3 + 0.25 × alignment + 0.15 × length + 0.1 × numeric + 0.1 × fill</c>, at most
///         <see cref="MaxConfidence"/>: <c>alignment</c> is the mean over the columns of the best aligned fraction,
///         <c>length</c> is the rows beyond the minimum divided by five (at most 1), <c>numeric</c> is the share of
///         columns whose cells are numbers and right aligned, and <c>fill</c> is the share of the grid that has a cell.
///         The work is linear in the lines of a run. Stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static partial class WhitespaceTableDetector
{
    /// <summary>
    ///     The smallest width of a whitespace channel between columns, as a ratio of the font size.
    /// </summary>
    internal const double MinChannelRatio = 0.75;

    /// <summary>
    ///     The most confident a whitespace table is reported to be.
    /// </summary>
    internal const double MaxConfidence = 0.8;

    /// <summary>
    ///     The smallest part of the rows a column must have a cell in.
    /// </summary>
    private const double MinColumnSupport = 0.5;

    /// <summary>
    ///     The smallest part of the cells of a column that must be numbers for the column to count as numeric.
    /// </summary>
    private const double NumericFraction = 0.75;

    /// <summary>
    ///     The part of the multi-word cells that start with a lowercase letter from which the cells are taken for
    ///     running text.
    /// </summary>
    private const double ProseFraction = 0.3;

    /// <summary>
    ///     Matches the text of a numeric cell: a number with an optional sign, currency symbol, unit sign, or brackets.
    /// </summary>
    [GeneratedRegex(
        @"^[-+\u2212(]?\p{Sc}?\s?\d[\d.,\s]*\s?(?:%|\u2030)?\)?$",
        RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex NumberPattern();

    /// <summary>
    ///     Finds the whitespace tables among the rows of a page.
    /// </summary>
    /// <param name="rows">The rows of the page, top to bottom.</param>
    /// <param name="options">The region options.</param>
    /// <param name="cancellationToken">The token that cancels the detection.</param>
    /// <returns>The tables and the lines they took.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    public static RegionScan Detect(IReadOnlyList<LineRow> rows, PdfGeometricRegionOptions options, CancellationToken cancellationToken)
    {
        var plans = new List<RegionPlan>();
        var consumed = new HashSet<PdfLayoutLine>(ReferenceEqualityComparer.Instance);
        var run = new List<LineRow>();
        for (var index = 0; index < rows.Count; index++)
        {
            LayoutGeometry.Poll(index, cancellationToken);
            var row = rows[index];
            var isCandidate = IsCandidate(row, options);
            if (isCandidate && (run.Count == 0 || row.Baseline - run[^1].Baseline <= options.MaxRowSpacingRatio * row.Size))
            {
                run.Add(row);
                continue;
            }

            Flush(run, options, plans, consumed);
            run = isCandidate ? [row] : [];
        }

        Flush(run, options, plans, consumed);
        return new RegionScan(plans, consumed);
    }

    /// <summary>
    ///     Decides whether a row may be a row of a table: two or more lines, each a short text.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="options">The region options.</param>
    /// <returns>True for a candidate row.</returns>
    private static bool IsCandidate(LineRow row, PdfGeometricRegionOptions options) =>
        row.Lines.Count >= 2 && row.Lines.All(line => IsShort(line, options));

    /// <summary>
    ///     Decides whether a line is a short text, with at least one and at most the allowed number of words.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="options">The region options.</param>
    /// <returns>True for a short text.</returns>
    private static bool IsShort(PdfLayoutLine line, PdfGeometricRegionOptions options)
    {
        var count = WordCount(line);
        return count >= 1 && count <= options.MaxCellWords;
    }

    /// <summary>
    ///     Counts the words of a line that have text.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The number of words that are not blank.</returns>
    private static int WordCount(PdfLayoutLine line) => line.Words.Count(word => !word.IsBlank);

    /// <summary>
    ///     Turns a run of candidate rows into the tables it holds.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="options">The region options.</param>
    /// <param name="plans">Receives the tables.</param>
    /// <param name="consumed">Receives the lines of the tables.</param>
    private static void Flush(List<LineRow> run, PdfGeometricRegionOptions options, List<RegionPlan> plans, HashSet<PdfLayoutLine> consumed)
    {
        if (run.Count < options.WhitespaceMinRows)
        {
            return;
        }

        foreach (var part in SplitEvenly(run, options))
        {
            if (TryBuild(part, options) is { } plan)
            {
                plans.Add(plan.Plan);
                consumed.UnionWith(plan.Lines);
            }
        }
    }

    /// <summary>
    ///     Cuts a run at the row spacings that are much larger than the median spacing.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="options">The region options.</param>
    /// <returns>The parts with at least the minimum number of rows.</returns>
    private static IEnumerable<List<LineRow>> SplitEvenly(List<LineRow> run, PdfGeometricRegionOptions options)
    {
        var gaps = Enumerable.Range(1, run.Count - 1).Select(index => run[index].Baseline - run[index - 1].Baseline).ToList();
        var limit = options.MaxRowSpacingVariation * LayoutGeometry.Median(gaps);
        var start = 0;
        for (var index = 1; index <= run.Count; index++)
        {
            if (index < run.Count && gaps[index - 1] <= limit)
            {
                continue;
            }

            if (index - start >= options.WhitespaceMinRows)
            {
                yield return run.GetRange(start, index - start);
            }

            start = index;
        }
    }

    /// <summary>
    ///     Builds the table of a part, trying it without its first row, its last row, or both when the whole does not
    ///     qualify.
    /// </summary>
    /// <param name="part">The rows of the part.</param>
    /// <param name="options">The region options.</param>
    /// <returns>The table and its lines, or null when no variant qualifies.</returns>
    private static (TablePlan Plan, List<PdfLayoutLine> Lines)? TryBuild(List<LineRow> part, PdfGeometricRegionOptions options)
    {
        foreach (var (skipFirst, skipLast) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var count = part.Count - skipFirst - skipLast;
            if (count >= options.WhitespaceMinRows && Build(part.GetRange(skipFirst, count), options) is { } built)
            {
                return built;
            }
        }

        return null;
    }

    /// <summary>
    ///     Builds a table from rows, or rejects them.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <param name="options">The region options.</param>
    /// <returns>The table and its lines, or null when the rows do not qualify.</returns>
    private static (TablePlan Plan, List<PdfLayoutLine> Lines)? Build(List<LineRow> rows, PdfGeometricRegionOptions options)
    {
        var size = LayoutGeometry.Median(rows.Select(row => row.Size));
        var columns = Columns(rows, MinChannelRatio * size);
        if (columns.Count < options.WhitespaceMinColumns)
        {
            return null;
        }

        // Put each line in its column; a row with two lines in one column is not a table row
        var grid = Place(rows, columns);
        if (grid is null)
        {
            return null;
        }

        var statistics = Measure(grid, size, options);
        if (statistics is null)
        {
            return null;
        }

        var tableRows = new List<RowPlan>();
        for (var row = 0; row < rows.Count; row++)
        {
            tableRows.Add(new RowPlan([.. Enumerable.Range(0, columns.Count)
                .Where(column => grid[row, column] is not null)
                .Select(column => new CellPlan(column, 1, 1, [new PdfLayoutBlock([grid[row, column]!])]))]));
        }

        var length = Math.Min(1.0, (rows.Count - options.WhitespaceMinRows) / 5.0);
        var confidence = Math.Min(MaxConfidence, 0.3 + (0.25 * statistics.Value.Alignment) + (0.15 * length) + (0.1 * statistics.Value.Numeric) + (0.1 * statistics.Value.Fill));
        return (new TablePlan(tableRows, columns.Count, confidence), [.. rows.SelectMany(row => row.Lines)]);
    }

    /// <summary>
    ///     Puts each line of the rows in the column that holds its center.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <param name="columns">The columns.</param>
    /// <returns>The lines by row and column, or null when a row has two lines in one column.</returns>
    private static PdfLayoutLine?[,]? Place(List<LineRow> rows, List<(double Start, double End)> columns)
    {
        var grid = new PdfLayoutLine?[rows.Count, columns.Count];
        for (var row = 0; row < rows.Count; row++)
        {
            foreach (var line in rows[row].Lines)
            {
                var column = columns.FindIndex(range => (line.U0 + line.U1) / 2.0 <= range.End);
                if (grid[row, column] is not null)
                {
                    return null;
                }

                grid[row, column] = line;
            }
        }

        return grid;
    }

    /// <summary>
    ///     Finds the columns of rows: the unions of the horizontal extents of their lines that no channel of at least a
    ///     minimum width separates.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <param name="minChannel">The smallest channel width.</param>
    /// <returns>The columns, left to right.</returns>
    private static List<(double Start, double End)> Columns(List<LineRow> rows, double minChannel)
    {
        var extents = rows.SelectMany(row => row.Lines).Select(line => (line.U0, line.U1)).OrderBy(extent => extent.U0).ToList();
        var columns = new List<(double Start, double End)>();
        var (start, end) = extents[0];
        foreach (var (u0, u1) in extents.Skip(1))
        {
            if (u0 - end >= minChannel)
            {
                columns.Add((start, end));
                start = u0;
                end = u1;
            }
            else
            {
                end = Math.Max(end, u1);
            }
        }

        columns.Add((start, end));
        return columns;
    }

    /// <summary>
    ///     Checks the cells of a grid against the thresholds and measures the statistics of the confidence.
    /// </summary>
    /// <param name="grid">The lines by row and column.</param>
    /// <param name="size">The font size of the rows.</param>
    /// <param name="options">The region options.</param>
    /// <returns>The statistics, or null when the grid is not a table.</returns>
    private static (double Alignment, double Numeric, double Fill)? Measure(PdfLayoutLine?[,] grid, double size, PdfGeometricRegionOptions options)
    {
        var (rows, columns) = (grid.GetLength(0), grid.GetLength(1));
        var cells = grid.Cast<PdfLayoutLine?>().OfType<PdfLayoutLine>().ToList();
        if (cells.Average(WordCount) > options.MaxMeanCellWords || LooksLikeProse(cells))
        {
            return null;
        }

        double alignment = 0.0, numeric = 0.0;
        for (var column = 0; column < columns; column++)
        {
            var lines = Enumerable.Range(0, rows).Select(row => grid[row, column]).OfType<PdfLayoutLine>().ToList();
            if (lines.Count < Math.Ceiling(MinColumnSupport * rows))
            {
                return null;
            }

            var (best, right) = BestAlignment(lines, options.AlignmentToleranceRatio * size);
            if (best < options.MinAlignedFraction)
            {
                return null;
            }

            alignment += best;
            numeric += IsNumeric(lines) && right >= options.MinAlignedFraction ? 1.0 : 0.0;
        }

        return (alignment / columns, numeric / columns, cells.Count / (double)(rows * columns));
    }

    /// <summary>
    ///     Decides whether the cells read as running text set in narrow columns: at least
    ///     <see cref="ProseFraction"/> of the cells of two or more words start with a lowercase letter, as the lines of
    ///     a sentence that continues from the line before do.
    /// </summary>
    /// <param name="cells">The cells of the grid.</param>
    /// <returns>True when the cells are taken for prose.</returns>
    private static bool LooksLikeProse(List<PdfLayoutLine> cells)
    {
        var multi = cells.Where(line => WordCount(line) >= 2).ToList();
        return multi.Count > 0 && multi.Count(line => line.Text.TrimStart() is { Length: > 0 } text && char.IsLower(text[0])) >= ProseFraction * multi.Count;
    }

    /// <summary>
    ///     Measures the best alignment of the lines of a column.
    /// </summary>
    /// <param name="lines">The lines of the column.</param>
    /// <param name="tolerance">The largest deviation from the common edge.</param>
    /// <returns>The largest part of the lines that share an edge, and the part that share the right edge.</returns>
    private static (double Best, double Right) BestAlignment(List<PdfLayoutLine> lines, double tolerance)
    {
        var left = Aligned(lines.Select(line => line.U0).ToList(), tolerance);
        var right = Aligned(lines.Select(line => line.U1).ToList(), tolerance);
        var center = Aligned(lines.Select(line => (line.U0 + line.U1) / 2.0).ToList(), tolerance);
        return (Math.Max(left, Math.Max(right, center)), right);
    }

    /// <summary>
    ///     Measures the part of some positions that lie within a tolerance of their median.
    /// </summary>
    /// <param name="positions">The positions.</param>
    /// <param name="tolerance">The tolerance.</param>
    /// <returns>The part, in [0, 1].</returns>
    private static double Aligned(List<double> positions, double tolerance)
    {
        var median = LayoutGeometry.Median(positions);
        return positions.Count(position => Math.Abs(position - median) <= tolerance) / (double)positions.Count;
    }

    /// <summary>
    ///     Decides whether most cells of a column are numbers.
    /// </summary>
    /// <param name="lines">The lines of the column.</param>
    /// <returns>True when at least <see cref="NumericFraction"/> of the cells read as a number.</returns>
    private static bool IsNumeric(List<PdfLayoutLine> lines) =>
        lines.Count(line => NumberPattern().IsMatch(line.Text.Trim())) >= NumericFraction * lines.Count;
}
