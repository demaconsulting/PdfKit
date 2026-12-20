namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Infers the heading levels of the blocks of pages laid out by geometry from their font statistics, the step of
///     the analysis that gives <see cref="PdfLayoutItem.HeadingLevel"/> a value where there are no heading tags.
/// </summary>
/// <remarks>
///     The rules and thresholds are those documented on <see cref="PdfLayoutOptions.InferHeadings"/>: a short, standalone
///     block that is clearly larger than the body text, or a bold line of body size that introduces regular text, is
///     a heading, and the heading styles of all analyzed pages are ranked by size, then weight, to the levels 1 to 6.
///     The pass is conservative (a missed heading is better than a false one), deterministic, and touches only blocks
///     of geometry pages; the tagged structure is never overridden.
/// </remarks>
internal static class HeadingInference
{
    /// <summary>
    ///     The smallest ratio of a heading's font size to the body font size for the larger rule.
    /// </summary>
    internal const double MinSizeRatio = 1.15;

    /// <summary>
    ///     The smallest ratio of a bold heading's font size to the body font size for the bold rule.
    /// </summary>
    internal const double MinBoldSizeRatio = 0.95;

    /// <summary>
    ///     The largest number of lines of a heading.
    /// </summary>
    internal const int MaxLines = 2;

    /// <summary>
    ///     The largest number of words of a heading.
    /// </summary>
    internal const int MaxWords = 20;

    /// <summary>
    ///     The largest number of words of a heading set in bold at body size.
    /// </summary>
    internal const int MaxBoldWords = 12;

    /// <summary>
    ///     The smallest fraction of bold letters of a heading set in bold at body size.
    /// </summary>
    internal const double MinBoldFraction = 0.9;

    /// <summary>
    ///     The fraction of bold body letters from which the body text counts as bold (and no bold rule applies).
    /// </summary>
    internal const double BodyBoldLimit = 0.5;

    /// <summary>
    ///     The share of the page height, at the top and at the bottom, where no heading is inferred.
    /// </summary>
    internal const double MarginRatio = 0.07;

    /// <summary>
    ///     The ratio to the largest size of a group from which a size belongs to that group.
    /// </summary>
    internal const double SizeGroupRatio = 0.97;

    /// <summary>
    ///     The smallest vertical overlap, as a fraction of the smaller height, of two blocks in one row.
    /// </summary>
    internal const double RowOverlapRatio = 0.5;

    /// <summary>
    ///     The deepest heading level.
    /// </summary>
    internal const int MaxLevel = 6;

    /// <summary>
    ///     The smallest number of letters of a heading.
    /// </summary>
    private const int MinLetters = 2;

    /// <summary>
    ///     The width of the tolerance around the horizontal, in degrees.
    /// </summary>
    private const double HorizontalTolerance = 1.0;

    /// <summary>
    ///     The characters a heading does not end with: those that end a sentence or announce more.
    /// </summary>
    private const string SentenceEnds = ".,;:";

    /// <summary>
    ///     The characters a heading does not start with: bullets and dashes of list items.
    /// </summary>
    private const string ListMarkers = "•◦▪▫■□●○◆◇‣⁃*-–—·";

    /// <summary>
    ///     Gives the heading blocks of the geometry pages their levels.
    /// </summary>
    /// <param name="pages">The analyzed pages, in the order they were requested; must not be null.</param>
    /// <param name="cancellationToken">The token that cancels the pass.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pages"/> is null.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    internal static void Apply(IReadOnlyList<PdfLayoutPage> pages, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pages);

        // The body text of all analyzed pages decides what is large
        var body = BodyOf(pages);
        if (body.Size <= 0.0)
        {
            return;
        }

        // The heading blocks of every geometry page
        var candidates = new List<Candidate>();
        foreach (var page in pages.Where(page => page.Source == PdfLayoutSource.Geometry))
        {
            cancellationToken.ThrowIfCancellationRequested();
            candidates.AddRange(Candidates(page, body));
        }

        Rank(candidates);
    }

    /// <summary>
    ///     Finds the body text of the pages: the size most visible letters have and the fraction of bold letters among
    ///     the letters of that size. Hidden letters and letters whose visibility is undetermined do not count; only
    ///     when no page has a certainly visible letter do the visible or undetermined letters count, and only when
    ///     there are none either, all letters (see <see cref="LayoutGeometry.StatisticsOf"/>).
    /// </summary>
    /// <param name="pages">The analyzed pages.</param>
    /// <returns>The body text size and bold fraction; the size is 0 without text.</returns>
    private static BodyText BodyOf(IReadOnlyList<PdfLayoutPage> pages)
    {
        // The statistics of the certainly visible letters, falling back as LayoutGeometry.StatisticsOf says
        var all = pages.SelectMany(page => page.Blocks).ToList();
        var fontOf = LayoutGeometry.StatisticsOf(all);
        var blocks = all.Where(block => fontOf(block).LetterCount > 0).ToList();
        var size = LayoutGeometry.WeightedMode(blocks.Select(block => (fontOf(block).FontSize, (double)fontOf(block).LetterCount)));
        if (size <= 0.0)
        {
            return new BodyText(0.0, 0.0);
        }

        // The bold fraction of the letters that are body-sized
        var sized = blocks.Where(block => Math.Abs(fontOf(block).FontSize - size) <= (1.0 - MinBoldSizeRatio) * size).ToList();
        var letters = sized.Sum(block => fontOf(block).LetterCount);
        return new BodyText(size, letters == 0 ? 0.0 : sized.Sum(block => fontOf(block).BoldRatio * fontOf(block).LetterCount) / letters);
    }

    /// <summary>
    ///     Finds the blocks of a page that are headings.
    /// </summary>
    /// <param name="page">The page, laid out by geometry.</param>
    /// <param name="body">The body text of the analyzed pages.</param>
    /// <returns>The heading blocks with their sizes and weights.</returns>
    private static IEnumerable<Candidate> Candidates(PdfLayoutPage page, BodyText body)
    {
        var captions = CaptionBlocks(page);
        for (var index = 0; index < page.Items.Count; index++)
        {
            if (page.Items[index] is PdfLayoutBlock block && IsHeading(page, index, block, captions, body))
            {
                yield return new Candidate(block, block.Font.FontSize, block.Font.IsBold);
            }
        }
    }

    /// <summary>
    ///     Lists the blocks that caption a figure or a table of a page.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The caption blocks.</returns>
    private static HashSet<PdfLayoutBlock> CaptionBlocks(PdfLayoutPage page)
    {
        var captions = new HashSet<PdfLayoutBlock>();
        foreach (var block in page.Figures.SelectMany(figure => figure.CaptionBlocks)
            .Concat(page.Regions.OfType<PdfLayoutTable>().SelectMany(table => table.CaptionBlocks)))
        {
            captions.Add(block);
        }

        return captions;
    }

    /// <summary>
    ///     Tells whether a block is a heading.
    /// </summary>
    /// <param name="page">The page of the block.</param>
    /// <param name="index">The index of the block among the items of the page.</param>
    /// <param name="block">The block.</param>
    /// <param name="captions">The caption blocks of the page.</param>
    /// <param name="body">The body text of the analyzed pages.</param>
    /// <returns><see langword="true"/> when the block is a heading.</returns>
    private static bool IsHeading(PdfLayoutPage page, int index, PdfLayoutBlock block, HashSet<PdfLayoutBlock> captions, BodyText body)
    {
        // The block must look like a short, standalone line of text
        if (!HasHeadingText(block) || !IsStandalone(page, block, captions))
        {
            return false;
        }

        // Clearly larger than the body: any weight
        var size = block.Font.FontSize;
        if (size >= MinSizeRatio * body.Size)
        {
            return true;
        }

        // Bold at body size: one line that introduces regular text
        return IsBoldLine(block, body, size) && IntroducesText(page, index);
    }

    /// <summary>
    ///     Tells whether the text of a block is short and has the form of a heading.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <returns><see langword="true"/> when the lines, words, and characters of the block fit a heading.</returns>
    private static bool HasHeadingText(PdfLayoutBlock block)
    {
        // At most two lines and twenty words
        if (block.Lines.Count > MaxLines || block.Lines.Sum(line => line.Words.Count) > MaxWords)
        {
            return false;
        }

        // Some letters, no sentence end, and no list marker
        var text = block.Text.Trim();
        return text.Count(char.IsLetter) >= MinLetters
            && !SentenceEnds.Contains(text[^1], StringComparison.Ordinal)
            && !ListMarkers.Contains(text[0], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Tells whether a block stands on its own: visible, horizontal, not a part of a paragraph, a table, a list, or
    ///     a caption, not in the margin of the page, and with no short block beside it.
    /// </summary>
    /// <param name="page">The page of the block.</param>
    /// <param name="block">The block.</param>
    /// <param name="captions">The caption blocks of the page.</param>
    /// <returns><see langword="true"/> when nothing says the block belongs to something else.</returns>
    private static bool IsStandalone(PdfLayoutPage page, PdfLayoutBlock block, HashSet<PdfLayoutBlock> captions)
    {
        // Text a reader sees, set horizontally, in one piece, not code
        if (block.IsHidden
            || block.ContinuesFromPrevious
            || block.ContinuesOnNext
            || block.Font.IsMonospace
            || Math.Abs(Math.IEEERemainder(block.Rotation, 360.0)) > HorizontalTolerance)
        {
            return false;
        }

        // Not an item of a region, not a caption, not in the margin
        if (page.GetRegionOf(block) is not null || captions.Contains(block) || IsInMargin(page, block))
        {
            return false;
        }

        return !HasRowMate(page, block);
    }

    /// <summary>
    ///     Tells whether the center of a block is in the top or bottom margin of the page.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="block">The block.</param>
    /// <returns><see langword="true"/> when the block is in the margin.</returns>
    private static bool IsInMargin(PdfLayoutPage page, PdfLayoutBlock block)
    {
        var bounds = block.DisplayBounds;
        var center = bounds.Y + (bounds.Height / 2.0);
        return center < MarginRatio * page.DisplayHeight || center > (1.0 - MarginRatio) * page.DisplayHeight;
    }

    /// <summary>
    ///     Tells whether another short block shares the row of a block, to the left or the right of it, as the cells
    ///     of a table row do.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="block">The block.</param>
    /// <returns><see langword="true"/> when a short block is beside the block.</returns>
    private static bool HasRowMate(PdfLayoutPage page, PdfLayoutBlock block)
    {
        var bounds = block.DisplayBounds;
        foreach (var other in page.Blocks)
        {
            if (ReferenceEquals(other, block) || other.Lines.Count > MaxLines)
            {
                continue;
            }

            var otherBounds = other.DisplayBounds;
            var overlap = LayoutGeometry.Overlap(bounds.Y, bounds.Bottom, otherBounds.Y, otherBounds.Bottom);
            var beside = LayoutGeometry.Overlap(bounds.X, bounds.Right, otherBounds.X, otherBounds.Right) <= 0.0;
            if (beside && overlap >= RowOverlapRatio * Math.Min(bounds.Height, otherBounds.Height))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Tells whether a block is one line of bold text at body size, on a page whose body text is regular.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <param name="body">The body text of the analyzed pages.</param>
    /// <param name="size">The font size of the block.</param>
    /// <returns><see langword="true"/> when the bold rule applies.</returns>
    private static bool IsBoldLine(PdfLayoutBlock block, BodyText body, double size) =>
        body.BoldFraction < BodyBoldLimit
        && size >= MinBoldSizeRatio * body.Size
        && block.Lines.Count == 1
        && block.Font.BoldRatio >= MinBoldFraction
        && block.Lines[0].Words.Count <= MaxBoldWords;

    /// <summary>
    ///     Tells whether the item after a block is regular text, which the block can introduce.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="index">The index of the block among the items of the page.</param>
    /// <returns><see langword="true"/> when a block of regular text follows.</returns>
    private static bool IntroducesText(PdfLayoutPage page, int index) =>
        index + 1 < page.Items.Count
        && page.Items[index + 1] is PdfLayoutBlock next
        && !next.IsHidden
        && !next.Font.IsBold
        && page.GetRegionOf(next) is null;

    /// <summary>
    ///     Ranks the heading styles of the candidates by size, then weight, and gives each block its level.
    /// </summary>
    /// <param name="candidates">The heading blocks of all analyzed pages.</param>
    private static void Rank(List<Candidate> candidates)
    {
        // Group the sizes: a size close to the largest of its group joins it
        var groupOf = new Dictionary<double, int>();
        var anchor = 0.0;
        var group = -1;
        foreach (var size in candidates.Select(candidate => candidate.Size).Distinct().OrderByDescending(size => size))
        {
            if (group < 0 || size < SizeGroupRatio * anchor)
            {
                anchor = size;
                group++;
            }

            groupOf[size] = group;
        }

        // The styles from the largest group down, bold before regular within a group
        var styles = candidates
            .Select(candidate => (Group: groupOf[candidate.Size], candidate.IsBold))
            .Distinct()
            .OrderBy(style => style.Group)
            .ThenByDescending(style => style.IsBold)
            .ToList();
        foreach (var candidate in candidates)
        {
            var rank = styles.IndexOf((groupOf[candidate.Size], candidate.IsBold));
            candidate.Block.InferHeading(Math.Min(rank + 1, MaxLevel));
        }
    }

    /// <summary>
    ///     The body text of the analyzed pages.
    /// </summary>
    /// <param name="Size">The size most letters have, in points; 0 without text.</param>
    /// <param name="BoldFraction">The fraction of bold letters among the letters of body size.</param>
    private readonly record struct BodyText(double Size, double BoldFraction);

    /// <summary>
    ///     A block that is a heading, with the style that ranks it.
    /// </summary>
    /// <param name="Block">The block.</param>
    /// <param name="Size">The dominant font size of the block.</param>
    /// <param name="IsBold">Whether most of the letters of the block are bold.</param>
    private readonly record struct Candidate(PdfLayoutBlock Block, double Size, bool IsBold);
}
