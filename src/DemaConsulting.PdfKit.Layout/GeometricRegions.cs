namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The blocks of a page whose words were first searched for tables and lists, with the regions that were found.
/// </summary>
/// <param name="Blocks">Every body block of the page, the blocks of the regions included, in segmentation order.</param>
/// <param name="Plans">The regions found, whose blocks are among <paramref name="Blocks"/>.</param>
/// <param name="LimitName">The name of the limit that cut the detection short, or null when none did.</param>
internal sealed record GeometricLayout(IReadOnlyList<PdfLayoutBlock> Blocks, IReadOnlyList<RegionPlan> Plans, string? LimitName);

/// <summary>
///     Groups the words of an untagged page into blocks and, on the way, finds its tables and lists: it runs the three
///     detections in order of how sure they are and lets each take the text the earlier ones left.
/// </summary>
/// <remarks>
///     <para>
///         <b>Order.</b> Ruled tables take the words inside their grid (<see cref="RuledTableDetector"/>); the lines of
///         the remaining words are searched for whitespace tables (<see cref="WhitespaceTableDetector"/>); the lines
///         that remain are searched for lists (<see cref="ListDetector"/>); the lines that no region took are
///         segmented into blocks as without region detection. A table's cells are grouped on their own (the words of a
///         ruled cell, the line of a whitespace cell), and a list item's label and body are blocks of their own, so the
///         blocks of a region are what the tagged structure would give: a block per cell, a label block and a body
///         block per item.
///     </para>
///     <para>
///         The detection reads the words, lines, and options only, never pixels or glyph outlines, and is bounded as its
///         units describe. Stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static class GeometricRegions
{
    /// <summary>
    ///     Groups the words of a page into blocks and finds its regions.
    /// </summary>
    /// <param name="words">The body words of the page.</param>
    /// <param name="readRulings">Reads the rulings of the page for the body font size, or null when none are to be read.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <param name="cancellationToken">The token that cancels the detection.</param>
    /// <returns>The blocks and the regions.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    public static GeometricLayout Detect(
        IReadOnlyList<PdfLayoutWord> words,
        Func<double, PageRulings>? readRulings,
        LayoutSettings settings,
        CancellationToken cancellationToken)
    {
        var options = settings.GeometricRegions;
        var bodySize = LayoutGeometry.WeightedMode(words.Select(word => (word.Font.FontSize, (double)word.Font.LetterCount)));
        var plans = new List<RegionPlan>();
        string? limit = null;
        var remaining = words;

        // Ruled tables take the words inside their grids; the page's rulings are read for the body size found here
        if (options.DetectRuledTables && readRulings is not null && bodySize > 0.0)
        {
            var rulings = readRulings(bodySize);
            var ruled = RuledTableDetector.Detect(rulings, words, bodySize, options, cancellationToken);
            limit = ruled.LimitName;
            remaining = ruled.Remaining;
            plans.AddRange(ruled.Tables.Select(table => RuledPlan(table, settings, cancellationToken)));
        }

        // Whitespace tables and lists take the lines of the remaining words
        var lines = LineGrouper.Group(remaining, settings.Lines, cancellationToken);
        var consumed = new HashSet<PdfLayoutLine>(ReferenceEqualityComparer.Instance);
        if (options.DetectWhitespaceTables || options.DetectLists)
        {
            Scan(lines, settings, plans, consumed, cancellationToken);
        }

        var rest = lines.Where(line => !consumed.Contains(line)).ToList();
        var blocks = BlockSegmenter.Order([.. BlockSegmenter.Segment(rest, settings.Blocks, cancellationToken), .. plans.SelectMany(plan => plan.Blocks)]);
        return new GeometricLayout(blocks, plans, limit);
    }

    /// <summary>
    ///     Runs the whitespace table and list detections over the rows of the lines.
    /// </summary>
    /// <param name="lines">The lines of the words no ruled table took.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <param name="plans">Receives the regions found.</param>
    /// <param name="consumed">Receives the lines the regions took.</param>
    /// <param name="cancellationToken">The token that cancels the detection.</param>
    private static void Scan(
        IReadOnlyList<PdfLayoutLine> lines,
        LayoutSettings settings,
        List<RegionPlan> plans,
        HashSet<PdfLayoutLine> consumed,
        CancellationToken cancellationToken)
    {
        var options = settings.GeometricRegions;
        var rows = LineRow.Build(lines);
        if (options.DetectWhitespaceTables)
        {
            var tables = WhitespaceTableDetector.Detect(rows, options, cancellationToken);
            plans.AddRange(tables.Plans);
            consumed.UnionWith(tables.Consumed);
        }

        if (options.DetectLists)
        {
            var free = rows.Where(row => !consumed.Contains(row.Lines[0])).ToList();
            var lists = ListDetector.Detect(free, settings.Lines, options, cancellationToken);
            plans.AddRange(lists.Plans);
            consumed.UnionWith(lists.Consumed);
        }
    }

    /// <summary>
    ///     Turns a ruled table into a plan: the words of each cell become the blocks of the cell.
    /// </summary>
    /// <param name="table">The ruled table.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <param name="cancellationToken">The token that cancels the grouping.</param>
    /// <returns>The plan; rows without any content are left out.</returns>
    private static TablePlan RuledPlan(RuledTable table, LayoutSettings settings, CancellationToken cancellationToken)
    {
        var rows = new List<RowPlan>();
        foreach (var row in table.Cells.GroupBy(cell => cell.Row).OrderBy(group => group.Key))
        {
            if (row.All(cell => cell.Words.Count == 0))
            {
                continue;
            }

            rows.Add(new RowPlan([.. row.OrderBy(cell => cell.Column).Select(cell => new CellPlan(
                cell.Column,
                cell.RowSpan,
                cell.ColSpan,
                cell.Words.Count == 0 ? [] : BlockSegmenter.Segment(LineGrouper.Group(cell.Words, settings.Lines, cancellationToken), settings.Blocks, cancellationToken)))]));
        }

        return new TablePlan(rows, table.ColumnCount, table.Confidence);
    }
}
