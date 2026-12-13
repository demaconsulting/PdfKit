namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Segments the lines of a page into text blocks (paragraphs, headings, captions) and detects the page's columns.
/// </summary>
/// <remarks>
///     <para>
///         Block segmentation is the third merge-and-split step of Klampfl et al. (2014), implemented as a chaining of
///         lines with a mutual unique neighbor rule that makes it column-aware, in O(n log n) time plus bounded
///         neighbor queries:
///     </para>
///     <list type="number">
///         <item><description>
///             Lines are partitioned by text direction; lines of different directions never share a block.
///         </description></item>
///         <item><description>
///             For each line, the lines below it that overlap it horizontally, up to
///             <see cref="PdfBlockOptions.MaxLineGap"/> plus three font sizes of empty space, are its neighbors
///             below; the nearest neighbor within <see cref="PdfBlockOptions.MaxLineGap"/> with a compatible
///             font size (<see cref="PdfBlockOptions.FontSizeTolerance"/>) and enough horizontal overlap
///             (<see cref="PdfBlockOptions.MinHorizontalOverlap"/>) is its candidate, but only when every other
///             neighbor also overlaps that candidate horizontally (they all lie in one column). Neighbors and
///             candidates above are found the same way.
///         </description></item>
///         <item><description>
///             Two lines are linked when each is the other's candidate. Every line has at most one link down and
///             one link up, so the links form chains. A line above two column starts has neighbors in two columns
///             and no candidate, and a full-width line below two columns has none either, so no chain crosses a
///             column boundary; a heading of another size never links to its body text.
///         </description></item>
///         <item><description>
///             Each chain is split (the Klampfl split step) where the baseline distance exceeds the chain's ordinary
///             line distance by <see cref="PdfBlockOptions.ParagraphSpacing"/>, and, with
///             <see cref="PdfBlockOptions.SplitAtIndent"/>, before an indented line that follows a short line
///             starting at the chain's left edge. The ordinary distance is the smallest distance of the chain, or the
///             median distance of all links of the page in that direction when smaller (so a two-line chain with a
///             paragraph gap is still split).
///         </description></item>
///     </list>
///     <para>
///         Every line lands in exactly one block. Every sort ends with the content index, so the result depends only on
///         the lines and the options, not on the order of the input list. Stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static partial class BlockSegmenter
{
    /// <summary>
    ///     The smallest baseline step from a line to a line below it, as a ratio of the smaller size, so lines on one
    ///     row are never neighbors across rows.
    /// </summary>
    private const double MinBaselineStepRatio = 0.5;

    /// <summary>
    ///     The largest distance of a line's start from the chain's median left edge, as a ratio of the size, for the
    ///     line to count as starting at the left edge.
    /// </summary>
    private const double AlignedRatio = 0.5;

    /// <summary>
    ///     How far beyond <see cref="PdfBlockOptions.MaxLineGap"/>, as a ratio of the font size, lines still count as
    ///     neighbors for the column check, so a column that ends a few lines higher than its neighbor still stops a
    ///     full-width line below both from joining the longer column.
    /// </summary>
    private const double ColumnLookAhead = 3.0;

    /// <summary>
    ///     Segments lines into blocks.
    /// </summary>
    /// <param name="lines">The lines of a page (normally from <see cref="LineGrouper.Group"/>); must not be null or hold null.</param>
    /// <param name="options">The block options; must not be null and must be valid.</param>
    /// <param name="cancellationToken">The token that cancels the segmentation; polled every 256 lines.</param>
    /// <returns>The blocks, ordered by direction, then top to bottom, then along the baseline, then by content index.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument or a line is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option is out of its documented range.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static IReadOnlyList<PdfLayoutBlock> Segment(
        IReadOnlyList<PdfLayoutLine> lines,
        PdfBlockOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        if (lines.Any(line => line is null))
        {
            throw new ArgumentNullException(nameof(lines), "A line is null.");
        }

        // Segment each direction separately
        var blocks = new List<PdfLayoutBlock>();
        foreach (var direction in lines.GroupBy(line => line.Frame.Angle).OrderBy(group => group.Key))
        {
            blocks.AddRange(SegmentDirection([.. direction], options, cancellationToken));
        }

        // Order the blocks by direction, then top to bottom and along the baseline in their frame
        blocks.Sort(CompareBlocks);
        return blocks;
    }

    /// <summary>
    ///     Segments the lines of one direction into blocks.
    /// </summary>
    /// <param name="lines">The lines of one direction.</param>
    /// <param name="options">The block options.</param>
    /// <param name="cancellationToken">The token that cancels the segmentation.</param>
    /// <returns>The blocks of the direction.</returns>
    private static List<PdfLayoutBlock> SegmentDirection(List<PdfLayoutLine> lines, PdfBlockOptions options, CancellationToken cancellationToken)
    {
        // Order the lines and index them in a grid for bounded neighbor queries
        lines.Sort(CompareLines);
        var grid = new SpatialGrid<int>(Math.Max(LayoutGeometry.Median(lines.Select(line => line.Size)), LayoutGlyph.MinSize));
        for (var index = 0; index < lines.Count; index++)
        {
            grid.Add(index, lines[index].U0, lines[index].V0, lines[index].U1, lines[index].V1);
        }

        // Link each line to its candidate below when that line's candidate above is the same line
        var next = new int[lines.Count];
        var hasPrevious = new bool[lines.Count];
        var ratios = new List<double>();
        for (var index = 0; index < lines.Count; index++)
        {
            if ((index & 0xFF) == 0xFF)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            next[index] = -1;
            var below = Candidate(lines, grid, index, downward: true, options);
            if (below >= 0 && Candidate(lines, grid, below, downward: false, options) == index)
            {
                next[index] = below;
                hasPrevious[below] = true;
                ratios.Add(DistanceRatio(lines[index], lines[below]));
            }
        }

        // Follow each chain from its first line and split it into blocks
        var pageRatio = LayoutGeometry.Median(ratios);
        var blocks = new List<PdfLayoutBlock>();
        for (var index = 0; index < lines.Count; index++)
        {
            if ((index & 0xFF) == 0xFF)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (hasPrevious[index])
            {
                continue;
            }

            var chain = new List<PdfLayoutLine>();
            for (var line = index; line >= 0; line = next[line])
            {
                chain.Add(lines[line]);
            }

            blocks.AddRange(Split(chain, pageRatio, options).Select(segment => new PdfLayoutBlock(segment)));
        }

        return blocks;
    }

    /// <summary>
    ///     Finds the candidate of a line in one vertical direction: its nearest compatible neighbor, provided every
    ///     neighbor in that direction lies in the candidate's column.
    /// </summary>
    /// <param name="lines">The lines of the direction, sorted.</param>
    /// <param name="grid">The grid of the lines.</param>
    /// <param name="index">The index of the line.</param>
    /// <param name="downward">True for the candidate below, false for the candidate above.</param>
    /// <param name="options">The block options.</param>
    /// <returns>The index of the candidate, or -1 when there is none or the neighborhood was too dense to search completely.</returns>
    private static int Candidate(List<PdfLayoutLine> lines, SpatialGrid<int> grid, int index, bool downward, PdfBlockOptions options)
    {
        // Search the reach below or above the line; a compatible neighbor is at most 1 / (1 - tolerance) times larger
        var line = lines[index];
        var reach = (options.MaxLineGap + ColumnLookAhead) * line.Size / (1.0 - options.FontSizeTolerance);
        var found = downward
            ? grid.Query(line.U0, line.Baseline, line.U1, line.V1 + reach, out var isTruncated)
            : grid.Query(line.U0, line.V0 - reach, line.U1, line.Baseline, out isTruncated);

        // A neighborhood too dense to examine completely (a hostile page) cannot confirm a link, so the line is not
        // joined: splitting is the safe direction, where a missed neighbor could silently merge columns
        if (isTruncated)
        {
            return -1;
        }

        // Keep the neighbors in the direction, and among them the nearest compatible one
        var neighbors = new List<int>();
        var best = -1;
        var bestStep = double.PositiveInfinity;
        foreach (var other in found)
        {
            var candidate = lines[other];
            var (upper, lower) = downward ? (line, candidate) : (candidate, line);
            var step = lower.Baseline - upper.Baseline;
            var largest = Math.Max(line.Size, candidate.Size);
            var overlap = LayoutGeometry.Overlap(line.U0, line.U1, candidate.U0, candidate.U1);
            if (other == index ||
                overlap <= 0.0 ||
                step < MinBaselineStepRatio * Math.Min(line.Size, candidate.Size) ||
                lower.V0 - upper.V1 > (options.MaxLineGap + ColumnLookAhead) * largest)
            {
                continue;
            }

            neighbors.Add(other);
            var compatible = lower.V0 - upper.V1 <= options.MaxLineGap * largest &&
                Math.Abs(line.Size - candidate.Size) <= options.FontSizeTolerance * largest &&
                overlap >= options.MinHorizontalOverlap * Math.Min(line.U1 - line.U0, candidate.U1 - candidate.U0);
            // The query returns lines in index order, so the first of equally near candidates wins
            if (compatible && step < bestStep)
            {
                best = other;
                bestStep = step;
            }
        }

        // The candidate stands only when every neighbor lies in its column
        if (best < 0)
        {
            return -1;
        }

        var chosen = lines[best];
        return neighbors.TrueForAll(other => other == best || LayoutGeometry.Overlap(chosen.U0, chosen.U1, lines[other].U0, lines[other].U1) > 0.0)
            ? best
            : -1;
    }

    /// <summary>
    ///     Splits a chain of linked lines into paragraphs at paragraph gaps and indented paragraph starts.
    /// </summary>
    /// <param name="chain">The lines of the chain, top to bottom.</param>
    /// <param name="pageRatio">The median baseline distance of all links in the direction, as a ratio of the size, or 0.</param>
    /// <param name="options">The block options.</param>
    /// <returns>The segments of the chain, top to bottom.</returns>
    private static IEnumerable<List<PdfLayoutLine>> Split(List<PdfLayoutLine> chain, double pageRatio, PdfBlockOptions options)
    {
        // The ordinary line distance is the smallest of the chain, or the page's median when smaller
        var ratios = Enumerable.Range(1, chain.Count - 1).Select(index => DistanceRatio(chain[index - 1], chain[index])).ToList();
        var reference = ratios.Count == 0 ? 0.0 : ratios.Min();
        if (pageRatio > 0.0)
        {
            reference = Math.Min(reference, pageRatio);
        }

        // The chain's edges locate indented paragraph starts
        var left = LayoutGeometry.Median(chain.Select(line => line.U0));
        var right = LayoutGeometry.Median(chain.Select(line => line.U1));

        // Start a new segment at a paragraph gap or an indented start after a short, left-aligned line
        var segment = new List<PdfLayoutLine> { chain[0] };
        for (var index = 1; index < chain.Count; index++)
        {
            var previous = chain[index - 1];
            var line = chain[index];
            var size = Math.Max(previous.Size, line.Size);
            var gap = ratios[index - 1] - reference >= options.ParagraphSpacing;
            var indent = options.SplitAtIndent &&
                line.U0 - left >= options.IndentRatio * size &&
                right - previous.U1 >= options.IndentRatio * size &&
                Math.Abs(previous.U0 - left) <= AlignedRatio * size;
            if (gap || indent)
            {
                yield return segment;
                segment = [];
            }

            segment.Add(line);
        }

        yield return segment;
    }

    /// <summary>
    ///     Returns the baseline distance of two consecutive lines as a ratio of the larger size.
    /// </summary>
    /// <param name="upper">The upper line.</param>
    /// <param name="lower">The lower line.</param>
    /// <returns>The distance ratio.</returns>
    private static double DistanceRatio(PdfLayoutLine upper, PdfLayoutLine lower) =>
        (lower.Baseline - upper.Baseline) / Math.Max(upper.Size, lower.Size);

    /// <summary>
    ///     Orders lines by baseline, position along the baseline, and content index.
    /// </summary>
    /// <param name="first">The first line.</param>
    /// <param name="second">The second line.</param>
    /// <returns>The comparison result.</returns>
    private static int CompareLines(PdfLayoutLine first, PdfLayoutLine second)
    {
        var result = first.Baseline.CompareTo(second.Baseline);
        if (result == 0)
        {
            result = first.U0.CompareTo(second.U0);
        }

        return result != 0 ? result : first.ContentIndex.CompareTo(second.ContentIndex);
    }

    /// <summary>
    ///     Orders blocks by direction, top, start along the baseline, and content index.
    /// </summary>
    /// <param name="first">The first block.</param>
    /// <param name="second">The second block.</param>
    /// <returns>The comparison result.</returns>
    private static int CompareBlocks(PdfLayoutBlock first, PdfLayoutBlock second)
    {
        var result = first.Rotation.CompareTo(second.Rotation);
        if (result == 0)
        {
            result = first.V0.CompareTo(second.V0);
        }

        if (result == 0)
        {
            result = first.U0.CompareTo(second.U0);
        }

        return result != 0 ? result : first.FirstContentIndex.CompareTo(second.FirstContentIndex);
    }

    /// <summary>
    ///     Orders blocks the way <see cref="Segment"/> returns them: by direction, top, start along the baseline, and
    ///     content index. Used when blocks made by other units (the cells of a table, the items of a list) are merged
    ///     with the segmented blocks of a page.
    /// </summary>
    /// <param name="blocks">The blocks.</param>
    /// <returns>The blocks in the order of <see cref="Segment"/>.</returns>
    internal static List<PdfLayoutBlock> Order(IEnumerable<PdfLayoutBlock> blocks)
    {
        var ordered = blocks.ToList();
        ordered.Sort(CompareBlocks);
        return ordered;
    }
}
