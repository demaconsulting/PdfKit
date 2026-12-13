namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Groups the words of a page into lines.
/// </summary>
/// <remarks>
///     <para>
///         Line grouping is the second merge-and-split step of Klampfl et al. (2014): words are merged into rows by
///         their overlap across the baseline, and each row is split into lines at gaps wider than the font size (the
///         gutters between columns and the gaps between table cells). It is implemented as a sweep in O(n log n)
///         time:
///     </para>
///     <list type="number">
///         <item><description>
///             Words are partitioned by text direction; words of different directions never share a line.
///         </description></item>
///         <item><description>
///             Within a direction, words are sorted by the center of their band across the baseline, and a word joins
///             the current row when its band overlaps the row's main band (the band of the row's tallest word that is not more
///             than twice the median height) by at
///             least <see cref="PdfLineOptions.VerticalOverlap"/> times the smaller of the two heights, so a smaller
///             raised or lowered word (a superscript or subscript) stays in its line.
///         </description></item>
///         <item><description>
///             Each row is sorted along the baseline and split into lines where the gap between consecutive words
///             exceeds <see cref="PdfLineOptions.MaxWordGap"/> times the row's median word size.
///         </description></item>
///     </list>
///     <para>
///         Each line also classifies its superscript and subscript words (see <c>LineGrouper.Scripts.cs</c> and
///         <see cref="PdfLayoutWord.BaselineShift"/>).
///     </para>
///     <para>
///         Every word lands in exactly one line. Every sort ends with the content index, so the result depends only on
///         the words and the options, not on the order of the input list. Stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static partial class LineGrouper
{
    /// <summary>
    ///     The smallest band height of a word, as a ratio of its size, so a word with a degenerate (zero-height) box
    ///     still has a band to overlap.
    /// </summary>
    private const double MinBandRatio = 0.5;

    /// <summary>
    ///     The band height, as a ratio of the median band height of a direction, above which a word is tall (a drop
    ///     capital or a large initial) and does not define the main band of its row.
    /// </summary>
    private const double TallBandRatio = 2.0;

    /// <summary>
    ///     Groups words into lines.
    /// </summary>
    /// <param name="words">The words of a page (normally from <see cref="WordGrouper.Group(IReadOnlyList{LayoutGlyph}, PdfWordOptions, CancellationToken)"/>); must not be null or hold null.</param>
    /// <param name="options">The line options; must not be null and must be valid.</param>
    /// <param name="cancellationToken">The token that cancels the grouping; polled before each row of words.</param>
    /// <returns>The lines, ordered by direction, then by baseline, then along the baseline, then by content index.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument or a word is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option is out of its documented range.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static IReadOnlyList<PdfLayoutLine> Group(
        IReadOnlyList<PdfLayoutWord> words,
        PdfLineOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        if (words.Any(word => word is null))
        {
            throw new ArgumentNullException(nameof(words), "A word is null.");
        }

        // Group each direction separately, row by row
        var lines = new List<PdfLayoutLine>();
        foreach (var direction in words.GroupBy(word => word.Frame.Angle).OrderBy(group => group.Key))
        {
            foreach (var row in Rows(direction, options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                lines.AddRange(SplitRow(row, options));
            }
        }

        // Order the lines by direction and then top to bottom and along the baseline in their frame
        lines.Sort(CompareLines);
        return lines;
    }

    /// <summary>
    ///     Builds a line from words that already belong together, as the grouping does for the words of a row.
    /// </summary>
    /// <param name="words">The words of the line, ordered along the baseline; must not be empty.</param>
    /// <param name="options">The line options.</param>
    /// <returns>The line, with the baseline shift of its words classified.</returns>
    internal static PdfLayoutLine Build(IEnumerable<PdfLayoutWord> words, PdfLineOptions options) => BuildLine([.. words], options);

    /// <summary>
    ///     Splits the words of one direction into rows that share a band across the baseline.
    /// </summary>
    /// <remarks>
    ///     The main band of a row is the band of its tallest word that is not tall (at most
    ///     <see cref="TallBandRatio"/> times the direction's median band height), or of its tallest word when all its
    ///     words are tall. A tall word such as a drop capital spanning several lines can join a row but never becomes
    ///     its main band, so it cannot pull the next lines into the row.
    /// </remarks>
    /// <param name="words">The words of one direction.</param>
    /// <param name="options">The line options.</param>
    /// <returns>The rows.</returns>
    private static List<List<PdfLayoutWord>> Rows(IEnumerable<PdfLayoutWord> words, PdfLineOptions options)
    {
        // Sort by band center, then along the baseline, then by content index
        var sorted = words
            .Select(word => (Word: word, Band: Band(word)))
            .OrderBy(entry => (entry.Band.Top + entry.Band.Bottom) / 2.0)
            .ThenBy(entry => entry.Word.U0)
            .ThenBy(entry => entry.Word.ContentIndex)
            .ToList();
        var tallHeight = TallBandRatio * LayoutGeometry.Median(sorted.Select(entry => entry.Band.Bottom - entry.Band.Top));

        // A word joins the row when it overlaps the row's main band enough
        var rows = new List<List<PdfLayoutWord>>();
        List<PdfLayoutWord>? row = null;
        var core = (Top: 0.0, Bottom: 0.0);
        var coreIsTall = false;
        foreach (var (word, band) in sorted)
        {
            var height = band.Bottom - band.Top;
            var coreHeight = core.Bottom - core.Top;
            var isTall = height > tallHeight;
            if (row is not null &&
                LayoutGeometry.Overlap(band.Top, band.Bottom, core.Top, core.Bottom) >= options.VerticalOverlap * Math.Min(height, coreHeight))
            {
                row.Add(word);

                // The tallest word that is not tall defines the main band; a tall word only while there is no other
                if (IsBetterCore(isTall, coreIsTall, height, coreHeight))
                {
                    core = band;
                    coreIsTall = isTall;
                }

                continue;
            }

            row = [word];
            rows.Add(row);
            core = band;
            coreIsTall = isTall;
        }

        return rows;
    }

    /// <summary>
    ///     Decides whether a word replaces the main band of a row: the tallest word that is not tall defines the band,
    ///     and a tall word only while no other word does.
    /// </summary>
    /// <param name="isTall">Whether the word is tall.</param>
    /// <param name="coreIsTall">Whether the current main band comes from a tall word.</param>
    /// <param name="height">The height of the word's band.</param>
    /// <param name="coreHeight">The height of the current main band.</param>
    /// <returns><see langword="true"/> when the word's band becomes the main band.</returns>
    private static bool IsBetterCore(bool isTall, bool coreIsTall, double height, double coreHeight) =>
        isTall ? coreIsTall && height > coreHeight : coreIsTall || height > coreHeight;

    /// <summary>
    ///     Splits one row into lines at gaps wider than the maximum word gap.
    /// </summary>
    /// <param name="row">The words of the row.</param>
    /// <param name="options">The line options.</param>
    /// <returns>The lines of the row, in order along the baseline.</returns>
    private static IEnumerable<PdfLayoutLine> SplitRow(List<PdfLayoutWord> row, PdfLineOptions options)
    {
        // Order the row along the baseline and find the largest allowed gap
        row.Sort(CompareAlongBaseline);
        var maxGap = options.MaxWordGap * Math.Max(LayoutGeometry.Median(row.Select(word => word.Size)), LayoutGlyph.MinSize);

        // Start a new line at each gap wider than the allowed gap
        var line = new List<PdfLayoutWord>();
        var end = 0.0;
        foreach (var word in row)
        {
            if (line.Count > 0 && word.U0 - end > maxGap)
            {
                yield return BuildLine(line, options);
                line = [];
            }

            end = line.Count == 0 ? word.U1 : Math.Max(end, word.U1);
            line.Add(word);
        }

        if (line.Count > 0)
        {
            yield return BuildLine(line, options);
        }
    }

    /// <summary>
    ///     Returns the band of a word across the baseline, at least <see cref="MinBandRatio"/> times its size high.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>The top and bottom of the band, in frame coordinates.</returns>
    private static (double Top, double Bottom) Band(PdfLayoutWord word)
    {
        var height = Math.Max(word.V1 - word.V0, MinBandRatio * word.Size);
        var center = (word.V0 + word.V1) / 2.0;
        return (center - (height / 2.0), center + (height / 2.0));
    }

    /// <summary>
    ///     Orders words along the baseline, then by content index.
    /// </summary>
    /// <param name="first">The first word.</param>
    /// <param name="second">The second word.</param>
    /// <returns>The comparison result.</returns>
    private static int CompareAlongBaseline(PdfLayoutWord first, PdfLayoutWord second)
    {
        var result = first.U0.CompareTo(second.U0);
        return result != 0 ? result : first.ContentIndex.CompareTo(second.ContentIndex);
    }

    /// <summary>
    ///     Orders lines by direction, baseline, position along the baseline, and content index.
    /// </summary>
    /// <param name="first">The first line.</param>
    /// <param name="second">The second line.</param>
    /// <returns>The comparison result.</returns>
    private static int CompareLines(PdfLayoutLine first, PdfLayoutLine second)
    {
        var result = first.Rotation.CompareTo(second.Rotation);
        if (result == 0)
        {
            result = first.Baseline.CompareTo(second.Baseline);
        }

        if (result == 0)
        {
            result = first.U0.CompareTo(second.U0);
        }

        return result != 0 ? result : first.ContentIndex.CompareTo(second.ContentIndex);
    }
}
