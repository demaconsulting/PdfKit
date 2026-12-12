namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Orders the items of a page (text blocks and image figures) for reading.
/// </summary>
/// <remarks>
///     <para>
///         The order follows the column-wise reading rule of Aiello et al. (2002), built on Allen's interval
///         relations, with the separator constraint of Breuel (2003) and the topological sort of Klampfl et al. (2014),
///         where the content order is the tie-breaker:
///     </para>
///     <list type="number">
///         <item><description>
///             The items are measured in the page's reading frame: display space turned by the dominant text direction
///             of the blocks, rounded to a quarter turn, so x runs along the lines and y towards the next line. Each
///             pair of items gets the Allen relation of their x extents and of their y extents
///             (<see cref="IntervalRelations.Of"/>) with a tolerance of <see cref="PdfReadingOrderOptions.Tolerance"/>
///             times the body font size.
///         </description></item>
///         <item><description>
///             Rule 1 (same column band): A comes before B when A's y extent precedes, meets, or overlaps B's and
///             their x extents overlap.
///         </description></item>
///         <item><description>
///             Rule 2 (columns left to right): A comes before B when A's x extent precedes or meets B's, unless a
///             third item overlapping both in x lies between them in y (a title or a full-width paragraph that
///             separates two bands of columns), which stops an edge from the bottom of a left column to the top of a
///             right column above that separator.
///         </description></item>
///         <item><description>
///             The edges are sorted topologically (Kahn's algorithm). Among the items ready to be read, the one whose
///             first content is drawn first wins (then the topmost, then the leftmost), so the producer's drawing
///             order breaks ties but never overrides the geometry. When a cycle leaves no item ready, the remaining
///             item with the fewest unread predecessors is read next (then the topmost, leftmost, and first drawn), so
///             the order always completes.
///         </description></item>
///     </list>
///     <para>
///         <b>Images.</b> As an extension of the published methods, which order text blocks only, image figures take
///         part in the relations exactly like blocks, so an image is placed among the text by its position (between
///         the paragraphs above and below it, in its column, or between two bands of columns when it spans them)
///         rather than appended. Text and images share one content-order key
///         (<see cref="LayoutContentKey"/>), so the tie-breaker interleaves them as the content draws them. An item
///         lying inside another in both axes (a label on an image) is related to it by no rule, so overlapping items
///         never create an edge in both directions.
///     </para>
///     <para>
///         The relations of one pair can only give an edge in one direction, so a cycle needs at least three items;
///         cycles are broken as described. Building the graph costs O(n²) relations and O(n³) separator tests for n
///         items, so a page with more than <see cref="PdfReadingOrderOptions.MaxGraphItems"/> items is ordered
///         approximately: by rows of the tolerance height, then along the row, then by content order, and flagged.
///         The result depends only on the items and the options. Stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static class ReadingOrderDetector
{
    /// <summary>
    ///     The body font size assumed for a page without text blocks, in points.
    /// </summary>
    internal const double DefaultBodySize = 10.0;

    /// <summary>
    ///     The angle of a quarter turn, in degrees.
    /// </summary>
    private const double QuarterTurn = 90.0;

    /// <summary>
    ///     Orders the items of one page for reading and numbers them.
    /// </summary>
    /// <remarks>
    ///     Sets each item's <see cref="PdfLayoutItem.ReadingIndex"/> and <see cref="PdfLayoutItem.ContentIndex"/>.
    /// </remarks>
    /// <param name="items">The items of the page: blocks and figures; must not be null or hold null.</param>
    /// <param name="options">The reading order options; must not be null and must be valid.</param>
    /// <param name="cancellationToken">The token that cancels the ordering; polled while the graph is built and sorted.</param>
    /// <returns>The items in reading order, and whether the order is approximate because of the item limit.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument or an item is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option is out of its documented range.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static (IReadOnlyList<PdfLayoutItem> Items, bool IsApproximate) Order(
        IReadOnlyList<PdfLayoutItem> items,
        PdfReadingOrderOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        RequireNoNullItems(items, cancellationToken);

        // Measure the items in the reading frame with the tolerance of the body size
        var blocks = items.OfType<PdfLayoutBlock>().ToList();
        var frame = ReadingFrame(blocks);
        var bodySize = LayoutGeometry.WeightedMode(blocks.Select(block => (block.Font.FontSize, (double)block.Font.LetterCount)));
        var tolerance = options.Tolerance * (bodySize > 0.0 ? bodySize : DefaultBodySize);
        cancellationToken.ThrowIfCancellationRequested();
        var boxes = new Box[items.Count];
        for (var index = 0; index < boxes.Length; index++)
        {
            LayoutGeometry.Poll(index, cancellationToken);
            boxes[index] = FrameBox(frame, items[index].DisplayBounds);
        }

        // Order a page beyond the item limit approximately, by rows and then along the row
        if (items.Count > options.MaxGraphItems)
        {
            return (OrderApproximately(items, boxes, tolerance, cancellationToken), true);
        }

        // Build the relation graph and sort it topologically
        var successors = Graph(boxes, tolerance, cancellationToken);
        var ordered = Sort(items, boxes, successors, cancellationToken).Select(index => items[index]).ToList();
        PdfLayoutItem.Number(ordered);
        return (ordered, false);
    }

    /// <summary>
    ///     Checks that no item is null, polling the token.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <param name="cancellationToken">The token that cancels the check.</param>
    /// <exception cref="ArgumentNullException">Thrown when an item is null.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    private static void RequireNoNullItems(IReadOnlyList<PdfLayoutItem> items, CancellationToken cancellationToken)
    {
        for (var index = 0; index < items.Count; index++)
        {
            LayoutGeometry.Poll(index, cancellationToken);
            if (items[index] is null)
            {
                throw new ArgumentNullException(nameof(items), "An item is null.");
            }
        }
    }

    /// <summary>
    ///     Orders the items of a page beyond the item limit approximately, by rows and then along the row, and
    ///     numbers them.
    /// </summary>
    /// <remarks>
    ///     The token is polled while the rows are measured and the items sorted.
    /// </remarks>
    /// <param name="items">The items.</param>
    /// <param name="boxes">The frame boxes of the items.</param>
    /// <param name="tolerance">The row height.</param>
    /// <param name="cancellationToken">The token that cancels the ordering.</param>
    /// <returns>The items in approximate reading order.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    private static List<PdfLayoutItem> OrderApproximately(IReadOnlyList<PdfLayoutItem> items, Box[] boxes, double tolerance, CancellationToken cancellationToken)
    {
        var rows = new double[items.Count];
        for (var index = 0; index < rows.Length; index++)
        {
            LayoutGeometry.Poll(index, cancellationToken);
            rows[index] = Math.Floor(boxes[index].V0 / tolerance);
        }

        var approximate = new List<PdfLayoutItem>(items.Count);
        foreach (var index in SortIndexes(
            items.Count,
            (first, second) =>
            {
                var byRow = rows[first].CompareTo(rows[second]);
                if (byRow != 0)
                {
                    return byRow;
                }

                var byLeft = boxes[first].U0.CompareTo(boxes[second].U0);
                if (byLeft != 0)
                {
                    return byLeft;
                }

                var byContent = Comparer<LayoutContentKey>.Default.Compare(items[first].ContentKey, items[second].ContentKey);
                return byContent != 0 ? byContent : first.CompareTo(second);
            },
            cancellationToken))
        {
            approximate.Add(items[index]);
        }

        PdfLayoutItem.Number(approximate);
        return approximate;
    }

    /// <summary>
    ///     Sorts the indexes 0 to count - 1 by a comparison that must be a total order, polling the token while it
    ///     sorts.
    /// </summary>
    /// <param name="count">The number of indexes.</param>
    /// <param name="comparison">The comparison of two indexes.</param>
    /// <param name="cancellationToken">The token that cancels the sort.</param>
    /// <returns>The indexes in order.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    private static List<int> SortIndexes(int count, Comparison<int> comparison, CancellationToken cancellationToken)
    {
        var indexes = new List<int>(count);
        for (var index = 0; index < count; index++)
        {
            LayoutGeometry.Poll(index, cancellationToken);
            indexes.Add(index);
        }

        LayoutGeometry.SortPolling(indexes, comparison, cancellationToken);
        return indexes;
    }

    /// <summary>
    ///     Returns the reading frame of a page: the dominant text direction of its blocks rounded to a quarter turn, or
    ///     the upright frame when there is no block.
    /// </summary>
    /// <param name="blocks">The blocks of the page.</param>
    /// <returns>The reading frame.</returns>
    internal static TextFrame ReadingFrame(IReadOnlyList<PdfLayoutBlock> blocks) =>
        blocks.Count == 0
            ? TextFrame.Horizontal
            : TextFrame.FromAngle(Math.Round(BlockSegmenter.DominantFrame(blocks).Angle / QuarterTurn, MidpointRounding.AwayFromZero) * QuarterTurn);

    /// <summary>
    ///     Builds the edges of the reading order graph from the interval relations of every pair of items.
    /// </summary>
    /// <param name="boxes">The frame boxes of the items.</param>
    /// <param name="tolerance">The relation tolerance.</param>
    /// <param name="cancellationToken">The token that cancels the build; polled once per item and pass.</param>
    /// <returns>The successors of each item, in ascending order.</returns>
    private static List<int>[] Graph(Box[] boxes, double tolerance, CancellationToken cancellationToken)
    {
        // Classify the x and y relations of every ordered pair once
        var count = boxes.Length;
        var x = new IntervalRelation[count, count];
        var y = new IntervalRelation[count, count];
        for (var first = 0; first < count; first++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var second = first + 1; second < count; second++)
            {
                x[first, second] = IntervalRelations.Of(boxes[first].U0, boxes[first].U1, boxes[second].U0, boxes[second].U1, tolerance);
                y[first, second] = IntervalRelations.Of(boxes[first].V0, boxes[first].V1, boxes[second].V0, boxes[second].V1, tolerance);
                x[second, first] = IntervalRelations.Inverse(x[first, second]);
                y[second, first] = IntervalRelations.Inverse(y[first, second]);
            }
        }

        // Add the edge each pair's relations give, in the one direction they allow
        var successors = new List<int>[count];
        for (var index = 0; index < count; index++)
        {
            successors[index] = [];
        }

        for (var first = 0; first < count; first++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var second = first + 1; second < count; second++)
            {
                if (IsBefore(first, second, x, y))
                {
                    successors[first].Add(second);
                }
                else if (IsBefore(second, first, x, y))
                {
                    successors[second].Add(first);
                }
            }
        }

        foreach (var list in successors)
        {
            list.Sort();
        }

        return successors;
    }

    /// <summary>
    ///     Decides whether one item comes before another by rule 1 or rule 2.
    /// </summary>
    /// <param name="a">The first item.</param>
    /// <param name="b">The second item.</param>
    /// <param name="x">The x relations of all pairs.</param>
    /// <param name="y">The y relations of all pairs.</param>
    /// <returns>True when <paramref name="a"/> comes before <paramref name="b"/>.</returns>
    private static bool IsBefore(int a, int b, IntervalRelation[,] x, IntervalRelation[,] y)
    {
        // Rule 1: above in the same column band
        if (IntervalRelations.IsBefore(y[a, b]) && !IntervalRelations.IsApart(x[a, b]))
        {
            return true;
        }

        // Rule 2: left of, unless a separator lies between them
        return (x[a, b] is IntervalRelation.Precedes or IntervalRelation.Meets) && !IsSeparated(a, b, x, y);
    }

    /// <summary>
    ///     Decides whether a third item separates two items: it overlaps both in x and lies between them in y.
    /// </summary>
    /// <param name="a">The first item.</param>
    /// <param name="b">The second item.</param>
    /// <param name="x">The x relations of all pairs.</param>
    /// <param name="y">The y relations of all pairs.</param>
    /// <returns>True when a separator lies between the items.</returns>
    private static bool IsSeparated(int a, int b, IntervalRelation[,] x, IntervalRelation[,] y)
    {
        // Only items one above the other in y can have something between them
        int upper;
        int lower;
        if (IntervalRelations.IsBefore(y[a, b]))
        {
            (upper, lower) = (a, b);
        }
        else if (IntervalRelations.IsBefore(y[b, a]))
        {
            (upper, lower) = (b, a);
        }
        else
        {
            return false;
        }

        // Look for an item overlapping both in x, below the upper and above the lower
        var count = x.GetLength(0);
        for (var c = 0; c < count; c++)
        {
            if (c != a && c != b &&
                !IntervalRelations.IsApart(x[c, a]) && !IntervalRelations.IsApart(x[c, b]) &&
                IntervalRelations.IsBefore(y[upper, c]) && IntervalRelations.IsBefore(y[c, lower]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Sorts the graph topologically with the content order as tie-breaker, breaking cycles deterministically.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <param name="boxes">The frame boxes of the items.</param>
    /// <param name="successors">The successors of each item.</param>
    /// <param name="cancellationToken">The token that cancels the sort; polled every 256 items read.</param>
    /// <returns>The item indexes in reading order.</returns>
    private static List<int> Sort(IReadOnlyList<PdfLayoutItem> items, Box[] boxes, List<int>[] successors, CancellationToken cancellationToken)
    {
        var count = items.Count;
        var rank = RankByTieBreak(items, boxes, cancellationToken);

        // Count the predecessors of each item
        var incoming = new int[count];
        foreach (var list in successors)
        {
            foreach (var successor in list)
            {
                incoming[successor]++;
            }
        }

        // Read the ready item first in content order; when none is ready, break the cycle
        var queued = new bool[count];
        var ready = new PriorityQueue<int, int>();
        for (var index = 0; index < count; index++)
        {
            if (incoming[index] == 0)
            {
                queued[index] = true;
                ready.Enqueue(index, rank[index]);
            }
        }

        var order = new List<int>(count);
        while (order.Count < count)
        {
            if ((order.Count & 0xFF) == 0xFF)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (ready.Count == 0)
            {
                var forced = CycleBreaker(items, boxes, incoming, queued);
                queued[forced] = true;
                ready.Enqueue(forced, rank[forced]);
            }

            var next = ready.Dequeue();
            order.Add(next);
            ReleaseSuccessors(successors[next], incoming, queued, ready, rank);
        }

        return order;
    }

    /// <summary>
    ///     Ranks the items by the tie-breaker: content order, then top, then left.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <param name="boxes">The frame boxes of the items.</param>
    /// <param name="cancellationToken">The token that cancels the ranking.</param>
    /// <returns>The rank of each item.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    private static int[] RankByTieBreak(IReadOnlyList<PdfLayoutItem> items, Box[] boxes, CancellationToken cancellationToken)
    {
        var count = items.Count;
        var rank = new int[count];
        var byTieBreak = SortIndexes(
            count,
            (first, second) =>
            {
                var byContent = Comparer<LayoutContentKey>.Default.Compare(items[first].ContentKey, items[second].ContentKey);
                if (byContent != 0)
                {
                    return byContent;
                }

                var byTop = boxes[first].V0.CompareTo(boxes[second].V0);
                if (byTop != 0)
                {
                    return byTop;
                }

                var byLeft = boxes[first].U0.CompareTo(boxes[second].U0);
                return byLeft != 0 ? byLeft : first.CompareTo(second);
            },
            cancellationToken);
        for (var position = 0; position < count; position++)
        {
            rank[byTieBreak[position]] = position;
        }

        return rank;
    }

    /// <summary>
    ///     Counts an item as read for each of its successors and queues the successors that no longer wait for any
    ///     other item, so the next item to read is always one whose predecessors are all read.
    /// </summary>
    /// <param name="successors">The successors of the item just read.</param>
    /// <param name="incoming">The number of unread predecessors of each item; decremented for the successors.</param>
    /// <param name="queued">Which items were already queued; updated for the newly queued items.</param>
    /// <param name="ready">The queue of items ready to read, ordered by rank.</param>
    /// <param name="rank">The tie-breaking rank of each item.</param>
    private static void ReleaseSuccessors(List<int> successors, int[] incoming, bool[] queued, PriorityQueue<int, int> ready, int[] rank)
    {
        foreach (var successor in successors)
        {
            incoming[successor]--;
            if (incoming[successor] == 0 && !queued[successor])
            {
                queued[successor] = true;
                ready.Enqueue(successor, rank[successor]);
            }
        }
    }

    /// <summary>
    ///     Chooses the item to read next when a cycle leaves none ready: the one with the fewest unread predecessors,
    ///     then the topmost, the leftmost, and the first drawn.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <param name="boxes">The frame boxes of the items.</param>
    /// <param name="incoming">The number of unread predecessors of each item.</param>
    /// <param name="queued">Which items were already queued.</param>
    /// <returns>The index of the chosen item.</returns>
    private static int CycleBreaker(IReadOnlyList<PdfLayoutItem> items, Box[] boxes, int[] incoming, bool[] queued) =>
        Enumerable.Range(0, items.Count)
            .Where(index => !queued[index])
            .OrderBy(index => incoming[index])
            .ThenBy(index => boxes[index].V0)
            .ThenBy(index => boxes[index].U0)
            .ThenBy(index => items[index].ContentKey)
            .ThenBy(index => index)
            .First();

    /// <summary>
    ///     Returns the box of a display rectangle in a frame.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <param name="bounds">The display rectangle.</param>
    /// <returns>The frame box holding the rectangle's corners.</returns>
    private static Box FrameBox(TextFrame frame, PdfDisplayRectangle bounds)
    {
        var a = frame.ToFrame(bounds.X, bounds.Y);
        var b = frame.ToFrame(bounds.Right, bounds.Y);
        var c = frame.ToFrame(bounds.Right, bounds.Bottom);
        var d = frame.ToFrame(bounds.X, bounds.Bottom);
        return new Box(
            Math.Min(Math.Min(a.U, b.U), Math.Min(c.U, d.U)),
            Math.Min(Math.Min(a.V, b.V), Math.Min(c.V, d.V)),
            Math.Max(Math.Max(a.U, b.U), Math.Max(c.U, d.U)),
            Math.Max(Math.Max(a.V, b.V), Math.Max(c.V, d.V)));
    }

    /// <summary>
    ///     The box of an item in the reading frame.
    /// </summary>
    /// <param name="U0">The left edge along the lines.</param>
    /// <param name="V0">The top edge across the lines.</param>
    /// <param name="U1">The right edge along the lines.</param>
    /// <param name="V1">The bottom edge across the lines.</param>
    private readonly record struct Box(double U0, double V0, double U1, double V1);
}
