namespace DemaConsulting.PdfKit.Layout;

/// <content>
///     Column detection: finds the columns of a page from the horizontal extents of its blocks.
/// </content>
internal static partial class BlockSegmenter
{
    /// <summary>
    ///     Detects the columns of a page and sets each block's <see cref="PdfLayoutBlock.Column"/>.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Columns are found in the page's dominant text direction (the direction of most letters); blocks of
    ///         other directions get no column. A block is <em>spanning</em> when it overlaps, along the baseline, two
    ///         blocks that do not overlap each other (a title over two columns, or a full-width paragraph between
    ///         them); spanning blocks get no column. The extents of the other blocks along the baseline are merged
    ///         where they overlap or lie closer than <see cref="PdfBlockOptions.MinColumnGap"/> times the body font
    ///         size; each merged extent is a column, numbered in the text direction, and each non-spanning block gets
    ///         the index of the column holding it.
    ///     </para>
    ///     <para>
    ///         The spanning test costs O(b²) for b blocks, so with more than
    ///         <see cref="PdfBlockOptions.MaxColumnBlocks"/> blocks no columns are detected. The result depends only on
    ///         the blocks and the options.
    ///     </para>
    /// </remarks>
    /// <param name="blocks">The blocks of one page (normally from <see cref="Segment"/>); must not be null or hold null.</param>
    /// <param name="options">The block options; must not be null and must be valid.</param>
    /// <param name="cancellationToken">The token that cancels the detection; polled before each block is tested.</param>
    /// <returns>The columns, numbered from 0 in the dominant text direction; empty when none were detected.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument or a block is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option is out of its documented range.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static IReadOnlyList<PdfLayoutColumn> DetectColumns(
        IReadOnlyList<PdfLayoutBlock> blocks,
        PdfBlockOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        if (blocks.Any(block => block is null))
        {
            throw new ArgumentNullException(nameof(blocks), "A block is null.");
        }

        // Start without columns; too many blocks get none
        foreach (var block in blocks)
        {
            block.Column = null;
        }

        if (blocks.Count == 0 || blocks.Count > options.MaxColumnBlocks)
        {
            return [];
        }

        // Work on the blocks of the dominant direction, ordered along the baseline
        var frame = DominantFrame(blocks);
        var members = blocks
            .Where(block => block.Frame.Equals(frame))
            .OrderBy(block => block.U0)
            .ThenBy(block => block.U1)
            .ThenBy(block => block.FirstContentIndex)
            .ToList();
        var bodySize = LayoutGeometry.WeightedMode(members.Select(block => (block.Font.FontSize, (double)block.Font.LetterCount)));
        if (bodySize <= 0.0)
        {
            bodySize = Math.Max(LayoutGeometry.Median(members.Select(block => block.Size)), LayoutGlyph.MinSize);
        }

        // Merge the extents of the blocks that do not span columns
        var minGap = options.MinColumnGap * bodySize;
        var extents = new List<(double Start, double End, List<PdfLayoutBlock> Blocks)>();
        foreach (var block in members.Where(block => !IsSpanning(block, members)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (extents.Count > 0 && block.U0 - extents[^1].End < minGap)
            {
                var last = extents[^1];
                last.Blocks.Add(block);
                extents[^1] = (last.Start, Math.Max(last.End, block.U1), last.Blocks);
                continue;
            }

            extents.Add((block.U0, block.U1, [block]));
        }

        // Number the columns and assign their blocks
        var columns = new List<PdfLayoutColumn>();
        for (var index = 0; index < extents.Count; index++)
        {
            foreach (var block in extents[index].Blocks)
            {
                block.Column = index;
            }

            columns.Add(new PdfLayoutColumn(index, LayoutGeometry.Union(extents[index].Blocks.Select(block => block.DisplayBounds))));
        }

        return columns;
    }

    /// <summary>
    ///     Returns the text direction most letters of a set of blocks run in.
    /// </summary>
    /// <remarks>
    ///     Ties go to the smaller angle, so the result does not depend on the order of the blocks.
    /// </remarks>
    /// <param name="blocks">The blocks; must not be empty.</param>
    /// <returns>The frame of the dominant direction.</returns>
    internal static TextFrame DominantFrame(IEnumerable<PdfLayoutBlock> blocks) =>
        blocks
            .GroupBy(block => block.Frame.Angle)
            .Select(group => (Frame: group.First().Frame, Letters: group.Sum(block => block.Font.LetterCount)))
            .OrderByDescending(entry => entry.Letters)
            .ThenBy(entry => entry.Frame.Angle)
            .First().Frame;

    /// <summary>
    ///     Decides whether a block spans columns: it overlaps, along the baseline, two blocks that do not overlap
    ///     each other.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <param name="members">The blocks of the same direction.</param>
    /// <returns>True when the block spans columns.</returns>
    private static bool IsSpanning(PdfLayoutBlock block, List<PdfLayoutBlock> members)
    {
        // Among the overlapping blocks, two are disjoint when the smallest end lies before the largest start
        var minEnd = double.PositiveInfinity;
        var maxStart = double.NegativeInfinity;
        foreach (var other in members.Where(other => !ReferenceEquals(other, block) && LayoutGeometry.Overlap(block.U0, block.U1, other.U0, other.U1) > 0.0))
        {
            minEnd = Math.Min(minEnd, other.U1);
            maxStart = Math.Max(maxStart, other.U0);
        }

        return minEnd < maxStart;
    }
}
