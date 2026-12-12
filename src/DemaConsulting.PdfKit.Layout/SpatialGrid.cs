namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A uniform grid over a text frame that finds the items whose boxes intersect a query box, with a hard limit on
///     the work and the number of candidates per query.
/// </summary>
/// <remarks>
///     <para>
///         Neighbor searches (which line lies below this one, which item overlaps that one) would cost O(n²) on a page
///         with many items if every item were compared with every other. The grid puts each item into the cells its
///         box covers, so a query only looks at the items near the query box. A hostile page can still pile thousands
///         of items into one cell (every glyph drawn at one point), so a query stops after it has found
///         <c>maxCandidates</c> intersecting items or visited <see cref="ScanBudgetFactor"/> times that many cells and entries,
///         which keeps every query O(1) and the analysis near-linear on degenerate pages.
///     </para>
///     <para>
///         Results are deterministic: cells are visited in a fixed order (rows of cells top to bottom, each left to
///         right), entries within a cell in insertion order, and the found items are returned in insertion order. An
///         item whose box covers more than <see cref="MaxCellsPerItem"/> cells (a huge box) is kept in a separate list
///         that every query scans first, so one huge item cannot fill thousands of cells.
///     </para>
///     <para>
///         Not thread-safe while items are added; concurrent queries after the last addition are safe only if no
///         query runs while the cell order is first computed, so callers keep a grid on one thread.
///     </para>
/// </remarks>
/// <typeparam name="T">The item type.</typeparam>
internal sealed class SpatialGrid<T>
{
    /// <summary>
    ///     The default limit on the number of candidates a query returns.
    /// </summary>
    public const int DefaultMaxCandidates = 64;

    /// <summary>
    ///     The largest number of cells an item is entered into; an item covering more is kept in the oversize list.
    /// </summary>
    public const int MaxCellsPerItem = 64;

    /// <summary>
    ///     The largest cell index; coordinates beyond it saturate, far outside the range of a long.
    /// </summary>
    private const long CellMax = long.MaxValue / 2;

    /// <summary>
    ///     The smallest cell index; coordinates beyond it saturate, far outside the range of a long.
    /// </summary>
    private const long CellMin = long.MinValue / 2;

    /// <summary>
    ///     The number of cells and entries a query may visit per candidate it may return, bounding the work of one query.
    /// </summary>
    public const int ScanBudgetFactor = 16;

    /// <summary>
    ///     The width and height of a cell.
    /// </summary>
    private readonly double _cellSize;

    /// <summary>
    ///     The entry indexes of each occupied cell, in insertion order.
    /// </summary>
    private readonly Dictionary<(long X, long Y), List<int>> _cells = [];

    /// <summary>
    ///     The items with their boxes, in insertion order.
    /// </summary>
    private readonly List<Entry> _entries = [];

    /// <summary>
    ///     The indexes of the entries whose boxes cover too many cells to be entered into each, in insertion order.
    /// </summary>
    private readonly List<int> _oversize = [];

    /// <summary>
    ///     The occupied cells sorted by row and then column, computed on demand and reset when a cell is added.
    /// </summary>
    private (long X, long Y)[]? _sortedCells;

    /// <summary>
    ///     Initializes a new instance of the <see cref="SpatialGrid{T}"/> class.
    /// </summary>
    /// <param name="cellSize">The width and height of a cell, normally the median size of the items; must be finite and greater than 0.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="cellSize"/> is not finite and positive.</exception>
    public SpatialGrid(double cellSize)
    {
        // A cell size must define a grid
        if (!double.IsFinite(cellSize) || cellSize <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(cellSize), cellSize, "The cell size must be finite and greater than 0.");
        }

        _cellSize = cellSize;
    }

    /// <summary>
    ///     Gets the number of items added.
    /// </summary>
    public int Count => _entries.Count;

    /// <summary>
    ///     Adds an item with its box.
    /// </summary>
    /// <remarks>
    ///     The box corners may be given in any order; NaN coordinates are treated as 0.
    /// </remarks>
    /// <param name="item">The item.</param>
    /// <param name="u0">One edge of the box along the first axis.</param>
    /// <param name="v0">One edge of the box along the second axis.</param>
    /// <param name="u1">The other edge along the first axis.</param>
    /// <param name="v1">The other edge along the second axis.</param>
    public void Add(T item, double u0, double v0, double u1, double v1)
    {
        // Order the box and record the entry
        var entry = new Entry(item, Math.Min(Fix(u0), Fix(u1)), Math.Min(Fix(v0), Fix(v1)), Math.Max(Fix(u0), Fix(u1)), Math.Max(Fix(v0), Fix(v1)));
        var index = _entries.Count;
        _entries.Add(entry);

        // Keep a box that covers too many cells in the oversize list instead of filling the grid with it
        var (x0, y0, x1, y1) = CellRange(entry.U0, entry.V0, entry.U1, entry.V1);
        if ((((double)x1 - x0 + 1) * ((double)y1 - y0 + 1)) > MaxCellsPerItem)
        {
            _oversize.Add(index);
            return;
        }

        // Enter the item into every cell its box covers
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                if (!_cells.TryGetValue((x, y), out var list))
                {
                    list = [];
                    _cells.Add((x, y), list);
                    _sortedCells = null;
                }

                list.Add(index);
            }
        }
    }

    /// <summary>
    ///     Finds the items whose boxes intersect a query box (touching edges count), with bounded work.
    /// </summary>
    /// <param name="u0">One edge of the query box along the first axis.</param>
    /// <param name="v0">One edge of the query box along the second axis.</param>
    /// <param name="u1">The other edge along the first axis.</param>
    /// <param name="v1">The other edge along the second axis.</param>
    /// <param name="maxCandidates">The largest number of items to return; must be at least 1.</param>
    /// <returns>
    ///     At most <paramref name="maxCandidates"/> intersecting items, in insertion order; when the limit or the scan
    ///     budget cuts the search short, the items come from the oversize list and the cells visited first.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxCandidates"/> is less than 1.</exception>
    public IReadOnlyList<T> Query(double u0, double v0, double u1, double v1, int maxCandidates = DefaultMaxCandidates) =>
        Query(u0, v0, u1, v1, out _, maxCandidates);

    /// <summary>
    ///     Finds the items whose boxes intersect a query box (touching edges count), with bounded work, and reports
    ///     whether the bound may have hidden items.
    /// </summary>
    /// <param name="u0">One edge of the query box along the first axis.</param>
    /// <param name="v0">One edge of the query box along the second axis.</param>
    /// <param name="u1">The other edge along the first axis.</param>
    /// <param name="v1">The other edge along the second axis.</param>
    /// <param name="isTruncated">
    ///     <see langword="true"/> when the candidate limit or the scan budget ended the search, so intersecting items
    ///     may be missing from the result.
    /// </param>
    /// <param name="maxCandidates">The largest number of items to return; must be at least 1.</param>
    /// <returns>
    ///     At most <paramref name="maxCandidates"/> intersecting items, in insertion order; when the limit or the scan
    ///     budget cuts the search short, the items come from the oversize list and the cells visited first.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxCandidates"/> is less than 1.</exception>
    public IReadOnlyList<T> Query(double u0, double v0, double u1, double v1, out bool isTruncated, int maxCandidates = DefaultMaxCandidates)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCandidates, 1);

        // Order the query box and set the scan budget
        var query = new Entry(default!, Math.Min(Fix(u0), Fix(u1)), Math.Min(Fix(v0), Fix(v1)), Math.Max(Fix(u0), Fix(u1)), Math.Max(Fix(v0), Fix(v1)));
        var search = new Search(this, query, maxCandidates, (long)maxCandidates * ScanBudgetFactor);

        // Scan the oversize items first, then the cells the query box covers
        search.Scan(_oversize);
        var (x0, y0, x1, y1) = CellRange(query.U0, query.V0, query.U1, query.V1);
        var rangeCells = ((double)x1 - x0 + 1) * ((double)y1 - y0 + 1);
        if (rangeCells <= _cells.Count)
        {
            ScanQueryRange(search, x0, y0, x1, y1);
        }
        else
        {
            ScanOccupiedCells(search, x0, y0, x1, y1);
        }

        // Return the found items in insertion order; a finished-early search may have missed items
        isTruncated = search.IsDone;
        return search.Results();
    }

    /// <summary>
    ///     Visits every cell of a small query box row by row, so the work follows the size of the box.
    /// </summary>
    /// <param name="search">The search to advance.</param>
    /// <param name="x0">The first cell column.</param>
    /// <param name="y0">The first cell row.</param>
    /// <param name="x1">The last cell column.</param>
    /// <param name="y1">The last cell row.</param>
    private void ScanQueryRange(Search search, long x0, long y0, long x1, long y1)
    {
        for (var y = y0; y <= y1 && !search.IsDone; y++)
        {
            for (var x = x0; x <= x1 && !search.IsDone; x++)
            {
                search.Visit();
                if (_cells.TryGetValue((x, y), out var list))
                {
                    search.Scan(list);
                }
            }
        }
    }

    /// <summary>
    ///     Visits only the occupied cells inside a query box larger than the occupied area, in the same row-by-row
    ///     order as <see cref="ScanQueryRange"/>, so the work follows the number of occupied cells.
    /// </summary>
    /// <param name="search">The search to advance.</param>
    /// <param name="x0">The first cell column.</param>
    /// <param name="y0">The first cell row.</param>
    /// <param name="x1">The last cell column.</param>
    /// <param name="y1">The last cell row.</param>
    private void ScanOccupiedCells(Search search, long x0, long y0, long x1, long y1)
    {
        _sortedCells ??= [.. _cells.Keys.OrderBy(cell => cell.Y).ThenBy(cell => cell.X)];
        foreach (var cell in _sortedCells)
        {
            if (search.IsDone)
            {
                break;
            }

            // Cells outside the box are skipped without charging the scan budget, so they cannot hide items inside it;
            // the cells are sorted by row, so the scan ends at the first row past the box
            if (cell.Y > y1)
            {
                break;
            }

            if (cell.Y < y0 || cell.X < x0 || cell.X > x1)
            {
                continue;
            }

            search.Visit();
            search.Scan(_cells[cell]);
        }
    }

    /// <summary>
    ///     Maps NaN to 0 so boxes always order and compare.
    /// </summary>
    /// <param name="value">The coordinate.</param>
    /// <returns>The coordinate, or 0 for NaN.</returns>
    private static double Fix(double value) => double.IsNaN(value) ? 0.0 : value;

    /// <summary>
    ///     Returns the range of cells a box covers.
    /// </summary>
    /// <param name="u0">The low edge along the first axis.</param>
    /// <param name="v0">The low edge along the second axis.</param>
    /// <param name="u1">The high edge along the first axis.</param>
    /// <param name="v1">The high edge along the second axis.</param>
    /// <returns>The first and last cell column and row.</returns>
    private (long X0, long Y0, long X1, long Y1) CellRange(double u0, double v0, double u1, double v1) =>
        (Cell(u0), Cell(v0), Cell(u1), Cell(v1));

    /// <summary>
    ///     Returns the cell index of a coordinate, saturating far outside the range of a long.
    /// </summary>
    /// <param name="value">The coordinate.</param>
    /// <returns>The cell index.</returns>
    private long Cell(double value)
    {
        var cell = Math.Floor(value / _cellSize);
        return cell switch
        {
            >= CellMax => CellMax,
            <= CellMin => CellMin,
            _ => (long)cell,
        };
    }

    /// <summary>
    ///     An item with its ordered box.
    /// </summary>
    /// <param name="Item">The item.</param>
    /// <param name="U0">The low edge along the first axis.</param>
    /// <param name="V0">The low edge along the second axis.</param>
    /// <param name="U1">The high edge along the first axis.</param>
    /// <param name="V1">The high edge along the second axis.</param>
    private readonly record struct Entry(T Item, double U0, double V0, double U1, double V1)
    {
        /// <summary>
        ///     Decides whether this box intersects another, touching edges included.
        /// </summary>
        /// <param name="other">The other box.</param>
        /// <returns>True when the boxes intersect.</returns>
        public bool Intersects(Entry other) => U0 <= other.U1 && other.U0 <= U1 && V0 <= other.V1 && other.V0 <= V1;
    }

    /// <summary>
    ///     The state of one query: the hits found, the entries already seen, and the remaining budget.
    /// </summary>
    private sealed class Search
    {
        /// <summary>
        ///     The grid being searched.
        /// </summary>
        private readonly SpatialGrid<T> _grid;

        /// <summary>
        ///     The ordered query box.
        /// </summary>
        private readonly Entry _query;

        /// <summary>
        ///     The largest number of hits to find.
        /// </summary>
        private readonly int _maxCandidates;

        /// <summary>
        ///     The entries already tested, so an item in several cells is tested once.
        /// </summary>
        private readonly HashSet<int> _seen = [];

        /// <summary>
        ///     The indexes of the entries found to intersect the query box.
        /// </summary>
        private readonly List<int> _hits = [];

        /// <summary>
        ///     The number of entries that may still be scanned.
        /// </summary>
        private long _budget;

        /// <summary>
        ///     Initializes a new instance of the <see cref="Search"/> class.
        /// </summary>
        /// <param name="grid">The grid.</param>
        /// <param name="query">The ordered query box.</param>
        /// <param name="maxCandidates">The largest number of hits.</param>
        /// <param name="budget">The largest number of entries to scan.</param>
        public Search(SpatialGrid<T> grid, Entry query, int maxCandidates, long budget)
        {
            _grid = grid;
            _query = query;
            _maxCandidates = maxCandidates;
            _budget = budget;
        }

        /// <summary>
        ///     Gets a value indicating whether the search has found enough hits or spent its budget.
        /// </summary>
        public bool IsDone => _hits.Count >= _maxCandidates || _budget <= 0;

        /// <summary>
        ///     Spends one unit of the budget on visiting a cell, so empty or distant cells also bound the work.
        /// </summary>
        public void Visit() => _budget--;

        /// <summary>
        ///     Tests the entries of one cell or list in order until the search is done.
        /// </summary>
        /// <param name="indexes">The entry indexes, in insertion order.</param>
        public void Scan(List<int> indexes)
        {
            foreach (var index in indexes)
            {
                if (IsDone)
                {
                    return;
                }

                _budget--;
                if (_seen.Add(index) && _grid._entries[index].Intersects(_query))
                {
                    _hits.Add(index);
                }
            }
        }

        /// <summary>
        ///     Returns the items found, in insertion order.
        /// </summary>
        /// <returns>The items.</returns>
        public IReadOnlyList<T> Results()
        {
            _hits.Sort();
            return [.. _hits.Select(index => _grid._entries[index].Item)];
        }
    }
}
