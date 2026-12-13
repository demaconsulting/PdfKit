using System.Text.RegularExpressions;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Ties the caption blocks of a page to its figures and to its tables detected by geometry: the <c>/Caption</c>
///     children of tagged figures, and for the other figures and the geometric tables the block directly below or above
///     that looks like a caption.
/// </summary>
/// <remarks>
///     <para>
///         The tagged caption is authoritative: a figure whose structure element has <c>/Caption</c> children takes
///         those blocks and is never given a geometric caption, and a tagged table is never touched (its caption
///         comes from its structure). For every other figure the rule of
///         <see cref="PdfLayoutFigure.CaptionBlocks"/> applies, and a table detected by geometry follows the same rule
///         with a table label (<see cref="PdfLayoutTable.CaptionBlocks"/>): a candidate block is upright, not entirely
///         hidden, not part of a table or list region, and not the caption of another figure or table; it lies
///         directly below the figure or table or directly above it (the gap is at most <see cref="MaxGapRatio"/> times
///         the block's line size, and an overlap with the figure or table at most <see cref="MaxOverlapRatio"/> times
///         it), shares at least <see cref="MinHorizontalOverlap"/> of the narrower width with it, and either starts
///         with a figure label (for a table, a table label) and a number (at most <see cref="MaxLabeledLines"/> lines)
///         or, below only, is in a distinct caption style (at most <see cref="MaxStyledLines"/> lines, a dominant size
///         of at most <see cref="StyleSizeRatio"/> of the page's body size, bold or italic). Candidates compete for
///         figures and tables together by label first, then by gap, each block and each figure or table being used
///         once, so a block is never the caption of both a figure and a table.
///     </para>
///     <para>
///         Nothing is taken out of the reading order: the caption blocks stay among the items. The work is bounded:
///         the candidate blocks are sorted once and each figure examines only the blocks whose edge lies in the
///         window beside it. Stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static partial class FigureCaptions
{
    /// <summary>
    ///     The largest gap between a figure and its caption, as a ratio of the caption block's line size.
    /// </summary>
    internal const double MaxGapRatio = 1.5;

    /// <summary>
    ///     The largest overlap of a caption block with the figure, as a ratio of the block's line size.
    /// </summary>
    internal const double MaxOverlapRatio = 0.5;

    /// <summary>
    ///     The smallest horizontal overlap of a caption with its figure, as a ratio of the narrower of the two.
    /// </summary>
    internal const double MinHorizontalOverlap = 0.5;

    /// <summary>
    ///     The most lines a caption that starts with a figure label may have.
    /// </summary>
    internal const int MaxLabeledLines = 4;

    /// <summary>
    ///     The most lines a caption that is only recognized by its style may have.
    /// </summary>
    internal const int MaxStyledLines = 3;

    /// <summary>
    ///     The largest dominant font size of a caption recognized by its style, as a ratio of the body font size.
    /// </summary>
    internal const double StyleSizeRatio = 0.92;

    /// <summary>
    ///     The largest deviation of a block's direction from upright, in degrees.
    /// </summary>
    private const double UprightTolerance = 1.0;

    /// <summary>
    ///     The structure type of a caption element.
    /// </summary>
    private const string CaptionType = "Caption";

    /// <summary>
    ///     Matches the start of a caption: a figure label and a number.
    /// </summary>
    [GeneratedRegex(
        @"^\s*(?:(?:figure|fig|figura|figur|figuur|abbildung|abb|illustration)\.?|[图圖図])\s*[A-Za-z]?[-.]?\d",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex LabelPattern();

    /// <summary>
    ///     Matches the start of a table caption: a table label and a number.
    /// </summary>
    [GeneratedRegex(
        @"^\s*(?:(?:table|tab|tabelle|tabla|tableau|tabela|tabella|tabell|tabel|tabulka)\.?|表)\s*[A-Za-z]?[-.]?\d",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex TableLabelPattern();

    /// <summary>
    ///     Gives each figure and each geometric table of a page its caption blocks.
    /// </summary>
    /// <param name="items">The items of the page in reading order.</param>
    /// <param name="regions">
    ///     The regions of the page, whose items are not caption candidates; the tables among them that were detected
    ///     by geometry and have no caption are given one.
    /// </param>
    public static void Assign(IReadOnlyList<PdfLayoutItem> items, IReadOnlyList<PdfLayoutRegion> regions)
    {
        var figures = items.OfType<PdfLayoutFigure>().ToList();
        var tables = regions.OfType<PdfLayoutTable>()
            .Where(table => table.Source == PdfLayoutRegionSource.Geometric && table.CaptionBlocks.Count == 0)
            .ToList();
        if (figures.Count == 0 && tables.Count == 0)
        {
            return;
        }

        var blocks = items.OfType<PdfLayoutBlock>().ToList();
        LinkTagged(blocks, figures);
        var open = figures.Where(figure => figure.CaptionBlocks.Count == 0).Select(Target.For).Concat(tables.Select(Target.For)).ToList();
        if (open.Count == 0 || blocks.Count == 0)
        {
            return;
        }

        // The blocks that may still be a caption, sorted by their top and by their bottom edge
        var taken = new HashSet<PdfLayoutItem>(figures.SelectMany(figure => figure.CaptionBlocks), ReferenceEqualityComparer.Instance);
        var inRegions = new HashSet<PdfLayoutItem>(regions.SelectMany(region => region.ContentItems), ReferenceEqualityComparer.Instance);
        var candidates = blocks.Where(block => IsCandidate(block) && !taken.Contains(block) && !inRegions.Contains(block)).ToList();
        if (candidates.Count == 0)
        {
            return;
        }

        var window = candidates.Max(block => block.Size) * MaxGapRatio;
        var byTop = candidates.OrderBy(block => block.DisplayBounds.Y).ToList();
        var byBottom = candidates.OrderBy(block => block.DisplayBounds.Bottom).ToList();
        var bodySize = FigureDetector.BodySize(blocks);
        var pairs = new List<Pair>();
        foreach (var target in open)
        {
            var box = target.Box;
            pairs.AddRange(Within(byTop, block => block.DisplayBounds.Y, box.Bottom - window, box.Bottom + window)
                .Select(block => Evaluate(target, block, below: true, bodySize)).OfType<Pair>());
            pairs.AddRange(Within(byBottom, block => block.DisplayBounds.Bottom, box.Y - window, box.Y + window)
                .Select(block => Evaluate(target, block, below: false, bodySize)).OfType<Pair>());
        }

        Resolve(pairs);
    }

    /// <summary>
    ///     Gives each tagged figure the blocks of its <c>/Caption</c> children.
    /// </summary>
    /// <param name="blocks">The blocks of the page in reading order.</param>
    /// <param name="figures">The figures of the page.</param>
    private static void LinkTagged(List<PdfLayoutBlock> blocks, List<PdfLayoutFigure> figures)
    {
        // The caption blocks of each parent element
        var byParent = new Dictionary<PdfStructureElement, List<PdfLayoutBlock>>(ReferenceEqualityComparer.Instance);
        foreach (var (block, parent) in blocks.Select(block => (Block: block, Parent: CaptionParent(block))).Where(pair => pair.Parent is not null))
        {
            if (!byParent.TryGetValue(parent!, out var list))
            {
                list = [];
                byParent[parent!] = list;
            }

            list.Add(block);
        }

        foreach (var figure in figures.Where(figure => figure.StructureElement is { } owner && byParent.ContainsKey(owner.Element)))
        {
            figure.CaptionBlocks = byParent[figure.StructureElement!.Element];
            figure.CaptionSource = PdfLayoutSource.Structure;
        }
    }

    /// <summary>
    ///     Gives the parent element of a block that comes from a <c>/Caption</c> element.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <returns>The parent of the caption element, or null when the block is not a caption or has no parent.</returns>
    private static PdfStructureElement? CaptionParent(PdfLayoutBlock block) =>
        block.StructureElement is { } element && element.StandardType?.Value == CaptionType ? element.Element.Parent : null;

    /// <summary>
    ///     Decides whether a block may be the caption of a figure on its own account.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <returns>True for an upright block with visible text.</returns>
    private static bool IsCandidate(PdfLayoutBlock block)
    {
        var angle = block.Rotation % 360.0;
        var isUpright = Math.Min(Math.Abs(angle), 360.0 - Math.Abs(angle)) <= UprightTolerance;
        return isUpright && !block.IsEntirelyHidden && block.Text.AsSpan().Trim().Length > 0;
    }

    /// <summary>
    ///     Lists the blocks whose key lies in a range, from blocks sorted by that key.
    /// </summary>
    /// <param name="sorted">The blocks, ascending by the key.</param>
    /// <param name="key">The key of a block.</param>
    /// <param name="low">The lowest key.</param>
    /// <param name="high">The highest key.</param>
    /// <returns>The blocks in the range.</returns>
    private static IEnumerable<PdfLayoutBlock> Within(List<PdfLayoutBlock> sorted, Func<PdfLayoutBlock, double> key, double low, double high)
    {
        // Binary search for the first block at or above the lower bound
        var start = 0;
        var end = sorted.Count;
        while (start < end)
        {
            var middle = start + ((end - start) / 2);
            if (key(sorted[middle]) < low)
            {
                start = middle + 1;
            }
            else
            {
                end = middle;
            }
        }

        for (var index = start; index < sorted.Count && key(sorted[index]) <= high; index++)
        {
            yield return sorted[index];
        }
    }

    /// <summary>
    ///     Judges a block as the caption of a figure or table on one side.
    /// </summary>
    /// <param name="target">The figure or table.</param>
    /// <param name="block">The block.</param>
    /// <param name="below">Whether the block is looked for below the target (otherwise above it).</param>
    /// <param name="bodySize">The body font size of the page.</param>
    /// <returns>The pair, or null when the block is not a caption of the target on that side.</returns>
    private static Pair? Evaluate(Target target, PdfLayoutBlock block, bool below, double bodySize)
    {
        var box = target.Box;
        var bounds = block.DisplayBounds;
        var gap = below ? bounds.Y - box.Bottom : box.Y - bounds.Bottom;
        if (gap < -MaxOverlapRatio * block.Size || gap > MaxGapRatio * block.Size)
        {
            return null;
        }

        var overlap = Math.Min(box.Right, bounds.Right) - Math.Max(box.X, bounds.X);
        if (overlap <= 0.0 || overlap < MinHorizontalOverlap * Math.Min(box.Width, bounds.Width))
        {
            return null;
        }

        var label = target.IsTable ? TableLabelPattern() : LabelPattern();
        var isLabeled = block.Lines.Count <= MaxLabeledLines && label.IsMatch(block.Text);
        if (!isLabeled && !(below && IsCaptionStyle(block, bodySize)))
        {
            return null;
        }

        return new Pair(target, block, isLabeled, Math.Max(gap, 0.0));
    }

    /// <summary>
    ///     Decides whether a block is in a distinct caption style: short, smaller than the body text, bold or italic.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <param name="bodySize">The body font size of the page.</param>
    /// <returns>True for the caption style.</returns>
    private static bool IsCaptionStyle(PdfLayoutBlock block, double bodySize) =>
        block.Lines.Count <= MaxStyledLines &&
        block.Font.FontSize > 0.0 &&
        block.Font.FontSize <= StyleSizeRatio * bodySize &&
        (block.Font.IsBold || block.Font.IsItalic);

    /// <summary>
    ///     Assigns the pairs, the best first, so that each figure, each table, and each block is used once: a block is
    ///     never the caption of both a figure and a table.
    /// </summary>
    /// <param name="pairs">The pairs.</param>
    private static void Resolve(List<Pair> pairs)
    {
        pairs.Sort((first, second) =>
        {
            var result = second.IsLabeled.CompareTo(first.IsLabeled);
            result = result != 0 ? result : first.Gap.CompareTo(second.Gap);
            result = result != 0 ? result : first.Target.ReadingIndex.CompareTo(second.Target.ReadingIndex);
            return result != 0 ? result : first.Block.ReadingIndex.CompareTo(second.Block.ReadingIndex);
        });
        var targets = new HashSet<Target>(ReferenceEqualityComparer.Instance);
        var blocks = new HashSet<PdfLayoutBlock>(ReferenceEqualityComparer.Instance);
        foreach (var pair in pairs.Where(pair => !targets.Contains(pair.Target) && !blocks.Contains(pair.Block)))
        {
            targets.Add(pair.Target);
            blocks.Add(pair.Block);
            pair.Target.Claim(pair.Block);
        }
    }

    /// <summary>
    ///     A figure or a geometric table that may be given a caption.
    /// </summary>
    /// <param name="Box">The display bounds of the figure or table.</param>
    /// <param name="ReadingIndex">The reading index of the figure, or of the first item of the table.</param>
    /// <param name="IsTable">Whether the target is a table (it looks for a table label), otherwise a figure.</param>
    /// <param name="Claim">Gives the target its caption block and marks the caption as found by geometry.</param>
    private sealed record Target(PdfDisplayRectangle Box, int ReadingIndex, bool IsTable, Action<PdfLayoutBlock> Claim)
    {
        /// <summary>
        ///     Makes the target of a figure.
        /// </summary>
        /// <param name="figure">The figure.</param>
        /// <returns>The target.</returns>
        public static Target For(PdfLayoutFigure figure) =>
            new(figure.DisplayBounds, figure.ReadingIndex, false, block =>
            {
                figure.CaptionBlocks = [block];
                figure.CaptionSource = PdfLayoutSource.Geometry;
            });

        /// <summary>
        ///     Makes the target of a geometric table.
        /// </summary>
        /// <param name="table">The table.</param>
        /// <returns>The target.</returns>
        public static Target For(PdfLayoutTable table) =>
            new(table.DisplayBounds, table.FirstItemIndex, true, block =>
            {
                table.CaptionBlocks = [block];
                table.CaptionSource = PdfLayoutSource.Geometry;
            });
    }

    /// <summary>
    ///     A block that qualifies as the caption of a figure or table.
    /// </summary>
    /// <param name="Target">The figure or table.</param>
    /// <param name="Block">The block.</param>
    /// <param name="IsLabeled">Whether the block starts with a figure or table label and a number.</param>
    /// <param name="Gap">The distance between the target and the block, in points; not negative.</param>
    private sealed record Pair(Target Target, PdfLayoutBlock Block, bool IsLabeled, double Gap);
}
