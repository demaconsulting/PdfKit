namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A cell of a ruled table: a rectangle of the grid, which may span several grid rows and columns.
/// </summary>
/// <param name="Row">The zero-based grid row of the top edge.</param>
/// <param name="Column">The zero-based grid column of the left edge.</param>
/// <param name="RowSpan">The number of grid rows the cell covers.</param>
/// <param name="ColSpan">The number of grid columns the cell covers.</param>
/// <param name="Words">The words whose centers lie in the cell; empty for an empty cell.</param>
internal sealed record RuledCell(int Row, int Column, int RowSpan, int ColSpan, IReadOnlyList<PdfLayoutWord> Words);

/// <summary>
///     A table found by its ruling lines.
/// </summary>
/// <param name="Cells">The cells in row-major order.</param>
/// <param name="RowCount">The number of grid rows.</param>
/// <param name="ColumnCount">The number of grid columns.</param>
/// <param name="Confidence">The confidence of the detection.</param>
/// <param name="Bounds">The bounds of the grid in display space.</param>
internal sealed record RuledTable(IReadOnlyList<RuledCell> Cells, int RowCount, int ColumnCount, double Confidence, PdfDisplayRectangle Bounds);

/// <summary>
///     What ruled table detection found on a page.
/// </summary>
/// <param name="Tables">The tables, top to bottom.</param>
/// <param name="Remaining">The words that no table took, in their original order.</param>
/// <param name="LimitName">The name of the limit that cut the detection short, or null when none did.</param>
internal sealed record RuledResult(IReadOnlyList<RuledTable> Tables, IReadOnlyList<PdfLayoutWord> Remaining, string? LimitName);

/// <summary>
///     Finds the tables a page draws with ruling lines (the lattice method of PDF table extraction).
/// </summary>
/// <remarks>
///     <para>
///         The horizontal and vertical rulings (see <see cref="RulingCollector"/>) are snapped: segments whose
///         coordinate differs by at most the tolerance (<see cref="PdfGeometricRegionOptions.RulingToleranceRatio"/>
///         times the body font size) are one line, and collinear segments that touch or overlap within the tolerance are
///         one segment. A horizontal and a vertical segment that cross (within the tolerance) are connected, and each
///         connected set of segments is a candidate grid whose grid lines are the distinct coordinates of its
///         segments. An edge between two neighboring grid cells is drawn when a segment of the grid line covers it.
///     </para>
///     <para>
///         A grid is a table when it has at least <see cref="PdfGeometricRegionOptions.MinRuledRows"/> rows and
///         <see cref="PdfGeometricRegionOptions.MinRuledColumns"/> columns, at least
///         <see cref="PdfGeometricRegionOptions.MinRuledFraction"/> of its edges are drawn, and at least two cells have
///         words. Words belong to the cell their center lies in; a word outside every grid is left to the caller. A cell
///         extends over its empty right and lower neighbors when the edge between them is not drawn (a header that spans
///         columns, a label that spans rows), but never over a cell with text, so a grid with column rulings and no
///         row rulings keeps its rows. Where grids are nested, the smaller grid takes the words, and the words of a
///         smaller grid that is not a table go to the next larger grid that holds them. A grid of at most
///         <see cref="MaxFrameCells"/> cells that spans at least <see cref="FrameFraction"/> of both the width and the
///         height of the page is a page border with a divider, not a table.
///     </para>
///     <para>
///         The work is bounded: at most <see cref="MaxIntersectionTests"/> segment pairs are tested for a crossing,
///         at most <see cref="MaxTables"/> grids are made (from the sets with the most segments first, and the limit is
///         reported when another one is left out), and a grid of more than
///         <see cref="PdfGeometricRegionOptions.MaxGridCells"/> cells is skipped. Stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static class RuledTableDetector
{
    /// <summary>
    ///     The largest number of horizontal-vertical segment pairs tested for a crossing on one page.
    /// </summary>
    internal const int MaxIntersectionTests = 2_000_000;

    /// <summary>
    ///     The largest number of candidate grids examined on one page.
    /// </summary>
    internal const int MaxTables = 64;

    /// <summary>
    ///     The name reported when more candidate grids are left out than <see cref="MaxTables"/> allows.
    /// </summary>
    internal const string TableLimitName = nameof(MaxTables);

    /// <summary>
    ///     The name reported when the crossing tests are cut off.
    /// </summary>
    internal const string IntersectionLimitName = "RulingIntersections";

    /// <summary>
    ///     How far, in tolerances, a ruling may end short of the edge it covers.
    /// </summary>
    private const double CoverSlack = 2.0;

    /// <summary>
    ///     The most confident a ruled table is reported to be.
    /// </summary>
    private const double MaxConfidence = 0.95;

    /// <summary>
    ///     The most cells of a grid that spans the page and is taken for a page border.
    /// </summary>
    private const int MaxFrameCells = 4;

    /// <summary>
    ///     The part of the page width and height a grid must span to be taken for a page border.
    /// </summary>
    private const double FrameFraction = 0.8;

    /// <summary>
    ///     Finds the ruled tables of a page.
    /// </summary>
    /// <param name="rulings">The rulings of the page.</param>
    /// <param name="words">The words of the page.</param>
    /// <param name="bodySize">The body font size of the page, in points.</param>
    /// <param name="options">The region options.</param>
    /// <param name="cancellationToken">The token that cancels the detection.</param>
    /// <returns>The tables, the words left over, and the limit that was reached, if any.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    public static RuledResult Detect(
        PageRulings rulings,
        IReadOnlyList<PdfLayoutWord> words,
        double bodySize,
        PdfGeometricRegionOptions options,
        CancellationToken cancellationToken)
    {
        var tolerance = options.RulingToleranceRatio * bodySize;
        var horizontal = Snap(rulings.Horizontal, options.MinRulingLengthRatio * bodySize, options.MaxRulingThicknessRatio * bodySize, tolerance);
        var vertical = Snap(rulings.Vertical, options.MinRulingLengthRatio * bodySize, options.MaxRulingThicknessRatio * bodySize, tolerance);
        var limit = rulings.IsTruncated ? nameof(PdfGeometricRegionOptions.MaxRulings) : null;
        if (horizontal.Count <= options.MinRuledRows || vertical.Count <= options.MinRuledColumns)
        {
            return new RuledResult([], words, limit);
        }

        // Group the segments into connected sets and make a grid of each
        var roots = Components(horizontal, vertical, tolerance, cancellationToken, out var isCutOff);
        limit ??= isCutOff ? IntersectionLimitName : null;
        // The sets with the most segments are made into grids first, and the work stops at the table limit; a page-sized
        // grid of four cells or fewer is a page border with a cross, not a table, and does not count
        var sets = roots
            .GroupBy(pair => pair.Root, pair => pair.Index)
            .Select(members => members.ToList())
            .OrderByDescending(members => members.Count).ThenBy(members => members[0]);
        var grids = new List<Grid>();
        foreach (var members in sets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var grid = Grid.TryCreate(members, horizontal, vertical, tolerance, options);
            if (grid is null)
            {
                if (members.Count > 1)
                {
                    limit ??= GridLimitReached(members, horizontal, vertical, tolerance, options);
                }
            }
            else if (!grid.IsPageFrame(rulings.PageWidth, rulings.PageHeight))
            {
                if (grids.Count >= MaxTables)
                {
                    limit ??= TableLimitName;
                    break;
                }

                grids.Add(grid);
            }
        }

        // Take the words, largest grid first, and keep the grids that are tables
        var ordered = grids.OrderByDescending(grid => grid.CellCount).ThenBy(grid => grid.Top).ThenBy(grid => grid.Left).ToList();
        var (tables, remaining) = TakeWords(ordered, words, options, cancellationToken);
        return new RuledResult(tables, remaining, limit);
    }

    /// <summary>
    ///     Decides whether a set of segments was skipped for being too large a grid, which is a limit worth reporting.
    /// </summary>
    /// <param name="members">The segment indexes of the set.</param>
    /// <param name="horizontal">The horizontal segments.</param>
    /// <param name="vertical">The vertical segments.</param>
    /// <param name="tolerance">The snapping tolerance.</param>
    /// <param name="options">The region options.</param>
    /// <returns>The limit name when the grid has too many cells, otherwise null.</returns>
    private static string? GridLimitReached(IEnumerable<int> members, List<Seg> horizontal, List<Seg> vertical, double tolerance, PdfGeometricRegionOptions options)
    {
        var indexes = members.ToList();
        var rows = Lines(indexes.Where(index => index < horizontal.Count).Select(index => horizontal[index].Pos), tolerance).Length - 1;
        var columns = Lines(indexes.Where(index => index >= horizontal.Count).Select(index => vertical[index - horizontal.Count].Pos), tolerance).Length - 1;
        return (long)Math.Max(rows, 0) * Math.Max(columns, 0) > options.MaxGridCells ? nameof(PdfGeometricRegionOptions.MaxGridCells) : null;
    }

    /// <summary>
    ///     Snaps rulings into line segments: rulings at one coordinate are one line, and touching segments of a line
    ///     are one segment.
    /// </summary>
    /// <param name="rulings">The rulings of one direction.</param>
    /// <param name="minLength">The shortest ruling that counts.</param>
    /// <param name="maxFilledThickness">The thickest filled rectangle that counts.</param>
    /// <param name="tolerance">The snapping tolerance.</param>
    /// <returns>The segments, ordered by position.</returns>
    private static List<Seg> Snap(IReadOnlyList<Ruling> rulings, double minLength, double maxFilledThickness, double tolerance)
    {
        var kept = rulings
            .Where(ruling => ruling.End - ruling.Start >= minLength && (!ruling.IsFilled || ruling.Thickness <= maxFilledThickness))
            .OrderBy(ruling => ruling.Position)
            .ToList();
        var segments = new List<Seg>();
        var first = 0;
        while (first < kept.Count)
        {
            // A cluster is a chain of rulings whose positions differ by at most the tolerance
            var end = first + 1;
            while (end < kept.Count && kept[end].Position - kept[end - 1].Position <= tolerance)
            {
                end++;
            }

            segments.AddRange(MergeCluster(kept.GetRange(first, end - first), tolerance));
            first = end;
        }

        return [.. segments.OrderBy(segment => segment.Pos).ThenBy(segment => segment.Start)];
    }

    /// <summary>
    ///     Merges the rulings of one line cluster that touch or overlap along the line.
    /// </summary>
    /// <param name="cluster">The rulings of the cluster.</param>
    /// <param name="tolerance">The largest gap that is bridged.</param>
    /// <returns>The merged segments.</returns>
    private static IEnumerable<Seg> MergeCluster(List<Ruling> cluster, double tolerance)
    {
        cluster.Sort((first, second) => first.Start.CompareTo(second.Start));
        var (start, end, sum, count) = (cluster[0].Start, cluster[0].End, cluster[0].Position, 1);
        for (var index = 1; index < cluster.Count; index++)
        {
            var ruling = cluster[index];
            if (ruling.Start <= end + tolerance)
            {
                end = Math.Max(end, ruling.End);
                sum += ruling.Position;
                count++;
                continue;
            }

            yield return new Seg(sum / count, start, end);
            (start, end, sum, count) = (ruling.Start, ruling.End, ruling.Position, 1);
        }

        yield return new Seg(sum / count, start, end);
    }

    /// <summary>
    ///     Connects the segments that cross and returns the connected set of each.
    /// </summary>
    /// <param name="horizontal">The horizontal segments, by position.</param>
    /// <param name="vertical">The vertical segments, by position.</param>
    /// <param name="tolerance">The crossing tolerance.</param>
    /// <param name="cancellationToken">The token that cancels the connecting.</param>
    /// <param name="isCutOff">Whether the crossing tests hit their limit.</param>
    /// <returns>For each segment (horizontal first, then vertical), the root of its set.</returns>
    private static List<(int Index, int Root)> Components(
        List<Seg> horizontal,
        List<Seg> vertical,
        double tolerance,
        CancellationToken cancellationToken,
        out bool isCutOff)
    {
        var parent = Enumerable.Range(0, horizontal.Count + vertical.Count).ToArray();
        var budget = MaxIntersectionTests;
        var verticalPositions = vertical.Select(segment => segment.Pos).ToArray();
        for (var index = 0; index < horizontal.Count && budget > 0; index++)
        {
            LayoutGeometry.Poll(index, cancellationToken);
            var line = horizontal[index];
            var other = LowerBound(verticalPositions, line.Start - tolerance);
            for (; other < vertical.Count && verticalPositions[other] <= line.End + tolerance && budget > 0; other++)
            {
                budget--;
                if (Crosses(line, vertical[other], tolerance))
                {
                    Union(parent, index, horizontal.Count + other);
                }
            }
        }

        isCutOff = budget <= 0;
        return [.. Enumerable.Range(0, parent.Length).Select(index => (index, Find(parent, index)))];
    }

    /// <summary>
    ///     Decides whether a horizontal and a vertical segment cross within a tolerance.
    /// </summary>
    /// <param name="line">The horizontal segment.</param>
    /// <param name="column">The vertical segment.</param>
    /// <param name="tolerance">The tolerance.</param>
    /// <returns>True when they cross or touch.</returns>
    private static bool Crosses(Seg line, Seg column, double tolerance) =>
        column.Pos >= line.Start - tolerance && column.Pos <= line.End + tolerance &&
        line.Pos >= column.Start - tolerance && line.Pos <= column.End + tolerance;

    /// <summary>
    ///     Finds the first index of a sorted array whose value is at least a bound.
    /// </summary>
    /// <param name="sorted">The ascending values.</param>
    /// <param name="bound">The bound.</param>
    /// <returns>The index, or the length when every value is smaller.</returns>
    private static int LowerBound(double[] sorted, double bound)
    {
        var (low, high) = (0, sorted.Length);
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (sorted[middle] < bound)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    /// <summary>
    ///     Finds the root of an element of a disjoint-set forest, compressing the path.
    /// </summary>
    /// <param name="parent">The parent links.</param>
    /// <param name="index">The element.</param>
    /// <returns>The root.</returns>
    private static int Find(int[] parent, int index)
    {
        var root = index;
        while (parent[root] != root)
        {
            root = parent[root];
        }

        while (parent[index] != root)
        {
            (index, parent[index]) = (parent[index], root);
        }

        return root;
    }

    /// <summary>
    ///     Joins the sets of two elements.
    /// </summary>
    /// <param name="parent">The parent links.</param>
    /// <param name="first">The first element.</param>
    /// <param name="second">The second element.</param>
    private static void Union(int[] parent, int first, int second)
    {
        var (a, b) = (Find(parent, first), Find(parent, second));
        if (a != b)
        {
            parent[Math.Max(a, b)] = Math.Min(a, b);
        }
    }

    /// <summary>
    ///     Clusters coordinates into grid lines: coordinates that differ by at most the tolerance from their neighbor
    ///     are one line, placed at their mean.
    /// </summary>
    /// <param name="positions">The coordinates.</param>
    /// <param name="tolerance">The tolerance.</param>
    /// <returns>The ascending grid line coordinates.</returns>
    private static double[] Lines(IEnumerable<double> positions, double tolerance)
    {
        var sorted = positions.Order().ToList();
        var lines = new List<double>();
        var first = 0;
        while (first < sorted.Count)
        {
            var end = first + 1;
            while (end < sorted.Count && sorted[end] - sorted[end - 1] <= tolerance)
            {
                end++;
            }

            lines.Add(sorted.GetRange(first, end - first).Average());
            first = end;
        }

        return [.. lines];
    }

    /// <summary>
    ///     Gives the words to the grids that contain their centers and keeps the grids that are tables.
    /// </summary>
    /// <param name="grids">The candidate grids.</param>
    /// <param name="words">The words of the page.</param>
    /// <param name="options">The region options.</param>
    /// <param name="cancellationToken">The token that cancels the work.</param>
    /// <returns>The tables and the words no table took, in their original order.</returns>
    private static (List<RuledTable> Tables, List<PdfLayoutWord> Remaining) TakeWords(
        List<Grid> grids,
        IReadOnlyList<PdfLayoutWord> words,
        PdfGeometricRegionOptions options,
        CancellationToken cancellationToken)
    {
        // The smaller grid takes a word that lies in two nested grids; a grid that is not a table gives its words to
        // the next larger grid that holds them, until every grid that is left is a table
        var bySize = grids.OrderBy(grid => grid.Area).ToList();
        var owner = new (Grid? Grid, int Cell)[words.Count];
        AssignOwners(owner, Enumerable.Range(0, words.Count), words, bySize, cancellationToken);
        var tables = new List<RuledTable>();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            tables.Clear();
            var rejected = BuildTables(grids.Where(grid => bySize.Contains(grid)), owner, words, options, tables);
            var moved = Enumerable.Range(0, words.Count).Where(index => owner[index].Grid is { } grid && rejected.Contains(grid)).ToList();
            if (rejected.Count == 0)
            {
                break;
            }

            bySize.RemoveAll(rejected.Contains);
            if (moved.Count == 0)
            {
                break;
            }

            AssignOwners(owner, moved, words, bySize, cancellationToken);
        }

        // The words of the grids that are not tables go back to the caller
        var accepted = new HashSet<Grid>(grids.Where(grid => bySize.Contains(grid)), ReferenceEqualityComparer.Instance);
        var remaining = Enumerable.Range(0, words.Count).Where(index => owner[index].Grid is null || !accepted.Contains(owner[index].Grid!)).Select(index => words[index]).ToList();
        tables.Sort((first, second) => first.Bounds.Y.CompareTo(second.Bounds.Y) is var byTop and not 0 ? byTop : first.Bounds.X.CompareTo(second.Bounds.X));
        return (tables, remaining);
    }

    /// <summary>
    ///     Builds the table of each grid from the words it owns, and finds the grids that are not tables.
    /// </summary>
    /// <param name="grids">The grids still in play.</param>
    /// <param name="owner">The grid and cell of each word of the page.</param>
    /// <param name="words">The words of the page.</param>
    /// <param name="options">The region options.</param>
    /// <param name="tables">Receives the tables.</param>
    /// <returns>The grids that are not tables.</returns>
    private static HashSet<Grid> BuildTables(
        IEnumerable<Grid> grids,
        (Grid? Grid, int Cell)[] owner,
        IReadOnlyList<PdfLayoutWord> words,
        PdfGeometricRegionOptions options,
        List<RuledTable> tables)
    {
        var rejected = new HashSet<Grid>(ReferenceEqualityComparer.Instance);
        foreach (var grid in grids)
        {
            var members = Enumerable.Range(0, words.Count).Where(index => ReferenceEquals(owner[index].Grid, grid)).ToList();
            var table = grid.ToTable(members.Select(index => (words[index], owner[index].Cell)), options);
            if (table is null)
            {
                rejected.Add(grid);
            }
            else
            {
                tables.Add(table);
            }
        }

        return rejected;
    }

    /// <summary>
    ///     Gives each of the words to the smallest grid that holds its center, or to none.
    /// </summary>
    /// <param name="owner">The grid and cell of each word of the page, updated for the words given.</param>
    /// <param name="indexes">The indexes of the words to assign.</param>
    /// <param name="words">The words of the page.</param>
    /// <param name="bySize">The candidate grids, smallest first.</param>
    /// <param name="cancellationToken">The token that cancels the work.</param>
    private static void AssignOwners(
        (Grid? Grid, int Cell)[] owner,
        IEnumerable<int> indexes,
        IReadOnlyList<PdfLayoutWord> words,
        List<Grid> bySize,
        CancellationToken cancellationToken)
    {
        foreach (var index in indexes)
        {
            LayoutGeometry.Poll(index, cancellationToken);
            owner[index] = (null, -1);
            var box = words[index].DisplayBounds;
            var (x, y) = (box.X + (box.Width / 2.0), box.Y + (box.Height / 2.0));
            foreach (var grid in bySize)
            {
                if (grid.TryLocate(x, y, out var cell))
                {
                    owner[index] = (grid, cell);
                    break;
                }
            }
        }
    }

    /// <summary>
    ///     A line segment: a position across the line and a range along it.
    /// </summary>
    /// <param name="Pos">The coordinate across the segment.</param>
    /// <param name="Start">The start along the segment.</param>
    /// <param name="End">The end along the segment.</param>
    private readonly record struct Seg(double Pos, double Start, double End);

    /// <summary>
    ///     A candidate grid: the grid lines of a connected set of segments and which edges between cells are drawn.
    /// </summary>
    private sealed class Grid
    {
        /// <summary>
        ///     The vertical grid lines' x coordinates.
        /// </summary>
        private readonly double[] _xs;

        /// <summary>
        ///     The horizontal grid lines' y coordinates.
        /// </summary>
        private readonly double[] _ys;

        /// <summary>
        ///     For each vertical grid line and grid row, whether the edge is drawn.
        /// </summary>
        private readonly bool[] _verticalDrawn;

        /// <summary>
        ///     For each horizontal grid line and grid column, whether the edge is drawn.
        /// </summary>
        private readonly bool[] _horizontalDrawn;

        /// <summary>
        ///     Initializes a new instance of the <see cref="Grid"/> class.
        /// </summary>
        /// <param name="xs">The x coordinates of the vertical grid lines.</param>
        /// <param name="ys">The y coordinates of the horizontal grid lines.</param>
        /// <param name="verticalDrawn">The drawn vertical edges.</param>
        /// <param name="horizontalDrawn">The drawn horizontal edges.</param>
        private Grid(double[] xs, double[] ys, bool[] verticalDrawn, bool[] horizontalDrawn)
        {
            _xs = xs;
            _ys = ys;
            _verticalDrawn = verticalDrawn;
            _horizontalDrawn = horizontalDrawn;
        }

        /// <summary>
        ///     Gets the number of grid columns.
        /// </summary>
        private int Columns => _xs.Length - 1;

        /// <summary>
        ///     Gets the number of grid rows.
        /// </summary>
        private int Rows => _ys.Length - 1;

        /// <summary>
        ///     Gets the number of cells of the grid.
        /// </summary>
        public long CellCount => (long)Columns * Rows;

        /// <summary>
        ///     Gets the top of the grid.
        /// </summary>
        public double Top => _ys[0];

        /// <summary>
        ///     Gets the left of the grid.
        /// </summary>
        public double Left => _xs[0];

        /// <summary>
        ///     Gets the area of the grid.
        /// </summary>
        public double Area => (_xs[^1] - _xs[0]) * (_ys[^1] - _ys[0]);

        /// <summary>
        ///     Decides whether the grid is a page border with a divider: at most <see cref="MaxFrameCells"/> cells that
        ///     together span at least <see cref="FrameFraction"/> of both the width and the height of the page.
        /// </summary>
        /// <param name="pageWidth">The width of the page, or 0 when unknown.</param>
        /// <param name="pageHeight">The height of the page, or 0 when unknown.</param>
        /// <returns>True for a page frame; false when the page size is unknown.</returns>
        public bool IsPageFrame(double pageWidth, double pageHeight) =>
            pageWidth > 0.0 && pageHeight > 0.0 && CellCount <= MaxFrameCells &&
            _xs[^1] - _xs[0] >= FrameFraction * pageWidth && _ys[^1] - _ys[0] >= FrameFraction * pageHeight;

        /// <summary>
        ///     Makes the grid of a connected set of segments.
        /// </summary>
        /// <param name="members">The segment indexes of the set: horizontal first, then vertical offset by the horizontal count.</param>
        /// <param name="horizontal">The horizontal segments.</param>
        /// <param name="vertical">The vertical segments.</param>
        /// <param name="tolerance">The snapping tolerance.</param>
        /// <param name="options">The region options.</param>
        /// <returns>The grid, or null when the set is too small or too large to be a table.</returns>
        public static Grid? TryCreate(List<int> members, List<Seg> horizontal, List<Seg> vertical, double tolerance, PdfGeometricRegionOptions options)
        {
            var rows = members.Where(index => index < horizontal.Count).Select(index => horizontal[index]).ToList();
            var columns = members.Where(index => index >= horizontal.Count).Select(index => vertical[index - horizontal.Count]).ToList();
            var xs = Lines(columns.Select(segment => segment.Pos), tolerance);
            var ys = Lines(rows.Select(segment => segment.Pos), tolerance);
            if (ys.Length - 1 < options.MinRuledRows || xs.Length - 1 < options.MinRuledColumns || (long)(xs.Length - 1) * (ys.Length - 1) > options.MaxGridCells)
            {
                return null;
            }

            return new Grid(xs, ys, MarkEdges(columns, xs, ys, tolerance), MarkEdges(rows, ys, xs, tolerance));
        }

        /// <summary>
        ///     Finds the grid cell that holds a point.
        /// </summary>
        /// <param name="x">The x coordinate.</param>
        /// <param name="y">The y coordinate.</param>
        /// <param name="cell">The index of the cell, row-major.</param>
        /// <returns>True when the point lies inside the grid.</returns>
        public bool TryLocate(double x, double y, out int cell)
        {
            cell = -1;
            if (x < _xs[0] || x > _xs[^1] || y < _ys[0] || y > _ys[^1])
            {
                return false;
            }

            cell = (Interval(_ys, y) * Columns) + Interval(_xs, x);
            return true;
        }

        /// <summary>
        ///     Builds the table of the grid from the words that lie in it, or rejects the grid.
        /// </summary>
        /// <param name="words">The words with the grid cell each lies in.</param>
        /// <param name="options">The region options.</param>
        /// <returns>The table, or null when the grid is not a table.</returns>
        public RuledTable? ToTable(IEnumerable<(PdfLayoutWord Word, int Cell)> words, PdfGeometricRegionOptions options)
        {
            var atomic = new List<PdfLayoutWord>?[CellCount];
            foreach (var (word, cell) in words)
            {
                (atomic[cell] ??= []).Add(word);
            }

            var cells = MergeCells(atomic);
            var filled = cells.Count(cell => cell.Words.Count > 0);
            var edges = _verticalDrawn.Length + _horizontalDrawn.Length;
            var completeness = (_verticalDrawn.Count(drawn => drawn) + _horizontalDrawn.Count(drawn => drawn)) / (double)edges;
            if (filled < 2 || completeness < options.MinRuledFraction)
            {
                return null;
            }

            var confidence = Math.Min(MaxConfidence, 0.5 + (0.3 * completeness) + (0.2 * filled / cells.Count));
            var bounds = new PdfDisplayRectangle(_xs[0], _ys[0], _xs[^1] - _xs[0], _ys[^1] - _ys[0]);
            return new RuledTable(cells, Rows, Columns, confidence, bounds);
        }

        /// <summary>
        ///     Finds the index of the interval of sorted grid lines that holds a coordinate.
        /// </summary>
        /// <param name="lines">The grid lines.</param>
        /// <param name="value">The coordinate, inside the grid.</param>
        /// <returns>The index of the interval, clamped to the last one.</returns>
        private static int Interval(double[] lines, double value)
        {
            var index = Array.BinarySearch(lines, value);
            index = index >= 0 ? index : ~index - 1;
            return Math.Clamp(index, 0, lines.Length - 2);
        }

        /// <summary>
        ///     Marks which edges between grid cells a set of segments draws.
        /// </summary>
        /// <param name="segments">The segments of one direction.</param>
        /// <param name="across">The grid lines the segments lie on.</param>
        /// <param name="along">The grid lines of the other direction, which bound the edges along a line.</param>
        /// <param name="tolerance">The snapping tolerance.</param>
        /// <returns>For each line across and each interval along it, whether the edge is drawn.</returns>
        private static bool[] MarkEdges(List<Seg> segments, double[] across, double[] along, double tolerance)
        {
            var intervals = along.Length - 1;
            var drawn = new bool[across.Length * intervals];
            var slack = CoverSlack * tolerance;
            foreach (var segment in segments)
            {
                var line = Interval(across, segment.Pos);
                if (line + 1 < across.Length && Math.Abs(across[line + 1] - segment.Pos) < Math.Abs(across[line] - segment.Pos))
                {
                    line++;
                }

                // Every interval the segment covers, give or take the slack
                for (var interval = FirstAtOrAfter(along, segment.Start - slack); interval < intervals && along[interval + 1] <= segment.End + slack; interval++)
                {
                    drawn[(line * intervals) + interval] = true;
                }
            }

            return drawn;
        }

        /// <summary>
        ///     Finds the first interval that starts at or after a bound.
        /// </summary>
        /// <param name="lines">The grid lines.</param>
        /// <param name="bound">The bound.</param>
        /// <returns>The index of the interval.</returns>
        private static int FirstAtOrAfter(double[] lines, double bound) => LowerBound(lines, bound);

        /// <summary>
        ///     Groups the grid cells into table cells: a cell extends over its empty right and lower neighbors while
        ///     the edge between them is not drawn.
        /// </summary>
        /// <param name="atomic">The words of each grid cell, null for none.</param>
        /// <returns>The cells in row-major order.</returns>
        private List<RuledCell> MergeCells(List<PdfLayoutWord>?[] atomic)
        {
            var owned = new bool[atomic.Length];
            var cells = new List<RuledCell>();
            for (var row = 0; row < Rows; row++)
            {
                for (var column = 0; column < Columns; column++)
                {
                    if (owned[(row * Columns) + column])
                    {
                        continue;
                    }

                    var colSpan = ColumnSpan(row, column, atomic, owned);
                    var rowSpan = RowSpan(row, column, colSpan, atomic, owned);
                    for (var r = row; r < row + rowSpan; r++)
                    {
                        Array.Fill(owned, true, (r * Columns) + column, colSpan);
                    }

                    cells.Add(new RuledCell(row, column, rowSpan, colSpan, atomic[(row * Columns) + column] ?? []));
                }
            }

            return cells;
        }

        /// <summary>
        ///     Counts the columns a cell extends over to the right.
        /// </summary>
        /// <param name="row">The row of the cell.</param>
        /// <param name="column">The column of the cell.</param>
        /// <param name="atomic">The words of each grid cell.</param>
        /// <param name="owned">Which grid cells already belong to a cell.</param>
        /// <returns>The column span.</returns>
        private int ColumnSpan(int row, int column, List<PdfLayoutWord>?[] atomic, bool[] owned)
        {
            var span = 1;
            while (column + span < Columns &&
                   !_verticalDrawn[((column + span) * Rows) + row] &&
                   atomic[(row * Columns) + column + span] is null &&
                   !owned[(row * Columns) + column + span])
            {
                span++;
            }

            return span;
        }

        /// <summary>
        ///     Counts the rows a cell extends over downward.
        /// </summary>
        /// <param name="row">The row of the cell.</param>
        /// <param name="column">The column of the cell.</param>
        /// <param name="colSpan">The column span of the cell.</param>
        /// <param name="atomic">The words of each grid cell.</param>
        /// <param name="owned">Which grid cells already belong to a cell.</param>
        /// <returns>The row span.</returns>
        private int RowSpan(int row, int column, int colSpan, List<PdfLayoutWord>?[] atomic, bool[] owned)
        {
            var span = 1;
            while (row + span < Rows && CanExtendInto(row + span, column, colSpan, atomic, owned))
            {
                span++;
            }

            return span;
        }

        /// <summary>
        ///     Decides whether a cell may take a whole row below it: no drawn edge above or inside it, and every grid
        ///     cell empty and unowned.
        /// </summary>
        /// <param name="row">The row to take.</param>
        /// <param name="column">The first column of the cell.</param>
        /// <param name="colSpan">The column span of the cell.</param>
        /// <param name="atomic">The words of each grid cell.</param>
        /// <param name="owned">Which grid cells already belong to a cell.</param>
        /// <returns>True when the row can be taken.</returns>
        private bool CanExtendInto(int row, int column, int colSpan, List<PdfLayoutWord>?[] atomic, bool[] owned)
        {
            for (var c = column; c < column + colSpan; c++)
            {
                var inside = c > column && _verticalDrawn[(c * Rows) + row];
                if (_horizontalDrawn[(row * Columns) + c] || inside || atomic[(row * Columns) + c] is not null || owned[(row * Columns) + c])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
