using System.Text;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Groups the glyphs of a page into words.
/// </summary>
/// <remarks>
///     <para>
///         Word grouping follows the merge-and-split idea of Klampfl et al. (2014): letters are merged into rows by
///         their baselines and then split into words at gaps that are large compared with the row's letter gaps. It is
///         implemented as a sweep rather than a clustering so it runs in O(n log n) time on any page:
///     </para>
///     <list type="number">
///         <item><description>
///             Glyphs are partitioned by text direction (their frame, see <see cref="TextFrame"/>); glyphs of
///             different directions never share a word.
///         </description></item>
///         <item><description>
///             Within a direction, glyphs are sorted by baseline, then along the baseline, then by content index, and
///             consecutive glyphs whose baselines differ by at most <see cref="PdfWordOptions.BaselineTolerance"/>
///             times the smaller size form a row.
///         </description></item>
///         <item><description>
///             Within a row, sorted along the baseline: duplicates of an earlier glyph are attached to it, combining
///             marks are attached to the glyph they are drawn over, and the row is split into words at every explicit
///             space and at every gap larger than the row's threshold (see <see cref="PdfWordOptions.WordGapRatio"/>
///             and <see cref="PdfWordOptions.AdaptiveMinGaps"/>).
///         </description></item>
///     </list>
///     <para>
///         Every glyph lands in exactly one word. Every sort ends with the content index, so the result depends only on
///         the glyphs and the options, not on the order of the input list. Stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static class WordGrouper
{
    /// <summary>
    ///     The smallest gap, as a ratio of the font size, counted as a positive gap when the row's own threshold is
    ///     derived; smaller gaps are kerning noise.
    /// </summary>
    private const double PositiveGapRatio = 0.01;

    /// <summary>
    ///     The number of earlier glyphs of a row checked for a duplicate, which bounds the duplicate search on rows
    ///     with many glyphs at one position.
    /// </summary>
    private const int DuplicateLookBack = 8;

    /// <summary>
    ///     The largest distance, as a ratio of the font size, from a combining mark's center to the glyph it is
    ///     attached to.
    /// </summary>
    private const double MarkReachRatio = 0.25;

    /// <summary>
    ///     Groups glyphs into words; hidden and visible glyphs are grouped alike.
    /// </summary>
    /// <param name="glyphs">The glyphs of a page (normally from <see cref="LayoutGlyph.Project"/>); must not be null or hold null.</param>
    /// <param name="options">The word options; must not be null and must be valid.</param>
    /// <param name="cancellationToken">The token that cancels the grouping; polled before each row of glyphs.</param>
    /// <returns>The words, ordered by content index (then by direction, baseline, and position along the baseline).</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument or a glyph is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option is out of its documented range.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static IReadOnlyList<PdfLayoutWord> Group(
        IReadOnlyList<LayoutGlyph> glyphs,
        PdfWordOptions options,
        CancellationToken cancellationToken = default) =>
        Group(glyphs, options, false, cancellationToken);

    /// <summary>
    ///     Groups glyphs into words, optionally splitting words where the hidden state of the glyphs changes.
    /// </summary>
    /// <param name="glyphs">The glyphs of a page (normally from <see cref="LayoutGlyph.Project"/>); must not be null or hold null.</param>
    /// <param name="options">The word options; must not be null and must be valid.</param>
    /// <param name="splitHidden">
    ///     Whether a word ends where the hidden state of the glyphs changes (a hidden glyph never joins a visible word,
    ///     and a hidden duplicate or combining mark is not attached to a visible glyph), so that every word is hidden or
    ///     visible as a whole; false groups hidden and visible glyphs alike.
    /// </param>
    /// <param name="cancellationToken">The token that cancels the grouping; polled before each row of glyphs.</param>
    /// <returns>The words, ordered by content index (then by direction, baseline, and position along the baseline).</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument or a glyph is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option is out of its documented range.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static IReadOnlyList<PdfLayoutWord> Group(
        IReadOnlyList<LayoutGlyph> glyphs,
        PdfWordOptions options,
        bool splitHidden,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(glyphs);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        if (glyphs.Any(glyph => glyph is null))
        {
            throw new ArgumentNullException(nameof(glyphs), "A glyph is null.");
        }

        // Find the glyph that writes each replacement span: the span's first glyph in content order
        var context = new RowContext(options, FindSpanStarts(glyphs, options), splitHidden);

        // Group each direction separately, row by row
        var words = new List<PdfLayoutWord>();
        foreach (var direction in glyphs.GroupBy(glyph => glyph.Frame.Angle).OrderBy(group => group.Key))
        {
            foreach (var row in Rows(direction, options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                words.AddRange(SplitRow(row, context));
            }
        }

        // Order the words the way the content draws them
        words.Sort(CompareWords);
        return words;
    }

    /// <summary>
    ///     Finds, for each replacement-text span, the content index of its first glyph.
    /// </summary>
    /// <param name="glyphs">The glyphs.</param>
    /// <param name="options">The word options.</param>
    /// <returns>The first content index of each span number; empty when replacement text is not applied.</returns>
    private static Dictionary<int, int> FindSpanStarts(IReadOnlyList<LayoutGlyph> glyphs, PdfWordOptions options)
    {
        var starts = new Dictionary<int, int>();
        if (!options.ApplyActualText)
        {
            return starts;
        }

        foreach (var glyph in glyphs.Where(glyph => glyph.ActualTextSpan is not null))
        {
            var span = glyph.ActualTextSpan!.Value;
            starts[span] = starts.TryGetValue(span, out var start) ? Math.Min(start, glyph.ContentIndex) : glyph.ContentIndex;
        }

        return starts;
    }

    /// <summary>
    ///     Splits the glyphs of one direction into rows of glyphs that share a baseline.
    /// </summary>
    /// <param name="glyphs">The glyphs of one direction.</param>
    /// <param name="options">The word options.</param>
    /// <returns>The rows, top to bottom in the frame.</returns>
    private static List<List<LayoutGlyph>> Rows(IEnumerable<LayoutGlyph> glyphs, PdfWordOptions options)
    {
        // Sort by baseline, then along the baseline, then by content index
        var sorted = glyphs.OrderBy(glyph => glyph.Baseline).ThenBy(glyph => glyph.U0).ThenBy(glyph => glyph.ContentIndex).ToList();

        // A glyph joins the row when its baseline is close to the row's first baseline, measured against the smaller
        // size so that a large glyph (a drop capital) cannot widen the row over the next lines
        var rows = new List<List<LayoutGlyph>>();
        List<LayoutGlyph>? row = null;
        var rowBaseline = 0.0;
        var rowSize = 0.0;
        foreach (var glyph in sorted)
        {
            if (row is not null && Math.Abs(glyph.Baseline - rowBaseline) <= options.BaselineTolerance * Math.Min(glyph.Size, rowSize))
            {
                row.Add(glyph);
                continue;
            }

            row = [glyph];
            rows.Add(row);
            rowBaseline = glyph.Baseline;
            rowSize = glyph.Size;
        }

        return rows;
    }

    /// <summary>
    ///     Splits one row into words.
    /// </summary>
    /// <param name="row">The glyphs of the row.</param>
    /// <param name="context">The options and replacement spans.</param>
    /// <returns>The words of the row.</returns>
    private static IEnumerable<PdfLayoutWord> SplitRow(List<LayoutGlyph> row, RowContext context)
    {
        // Order the row along the baseline and set combining marks aside
        row.Sort(CompareAlongBaseline);
        var marks = row.Where(context.IsMark).ToList();
        var attachments = new Dictionary<LayoutGlyph, List<LayoutGlyph>>(ReferenceEqualityComparer.Instance);
        var duplicates = new HashSet<LayoutGlyph>(ReferenceEqualityComparer.Instance);

        // Attach each duplicate to the glyph it repeats, keeping the others in order
        var kept = KeepOriginals(row, context, attachments, duplicates);

        // Attach each combining mark to the glyph it is drawn over
        AttachMarks(kept, marks, attachments, context);

        // Split the kept glyphs into groups at explicit spaces and large gaps
        var groups = SplitAtGaps(kept, Threshold(kept, context), context);

        // Write each group's glyphs with their attachments and build the words, reusing one builder and one list of
        // glyph texts because each word's text is copied out before the next group is written
        var text = new StringBuilder();
        var parts = new List<WordTextPart>();
        foreach (var group in groups)
        {
            yield return BuildWord(group, attachments, duplicates, context, text, parts);
        }
    }

    /// <summary>
    ///     Keeps the row's glyphs that are not combining marks, attaching each duplicate to the glyph it repeats
    ///     instead of keeping it.
    /// </summary>
    /// <param name="row">The glyphs of the row, ordered along the baseline.</param>
    /// <param name="context">The options and replacement spans.</param>
    /// <param name="attachments">The glyphs attached to each kept glyph; receives the duplicates.</param>
    /// <param name="duplicates">The attached glyphs that repeat another glyph; receives the duplicates.</param>
    /// <returns>The kept glyphs, ordered along the baseline.</returns>
    private static List<LayoutGlyph> KeepOriginals(
        List<LayoutGlyph> row,
        RowContext context,
        Dictionary<LayoutGlyph, List<LayoutGlyph>> attachments,
        HashSet<LayoutGlyph> duplicates)
    {
        var kept = new List<LayoutGlyph>();
        foreach (var glyph in row.Where(glyph => !context.IsMark(glyph)))
        {
            if (context.Options.RemoveDuplicates && FindOriginal(kept, glyph, context) is { } original)
            {
                Attach(attachments, original, glyph);
                duplicates.Add(glyph);
                continue;
            }

            kept.Add(glyph);
        }

        return kept;
    }

    /// <summary>
    ///     Attaches each combining mark to the glyph it is drawn over; a mark over nothing becomes a kept glyph of
    ///     its own.
    /// </summary>
    /// <remarks>
    ///     Unmatched marks are added only after every mark is matched, so the search always runs over the sorted kept
    ///     glyphs.
    /// </remarks>
    /// <param name="kept">The kept glyphs, ordered along the baseline; receives the unmatched marks.</param>
    /// <param name="marks">The combining marks of the row.</param>
    /// <param name="attachments">The glyphs attached to each kept glyph; receives the matched marks.</param>
    /// <param name="context">The options and replacement spans.</param>
    private static void AttachMarks(
        List<LayoutGlyph> kept,
        List<LayoutGlyph> marks,
        Dictionary<LayoutGlyph, List<LayoutGlyph>> attachments,
        RowContext context)
    {
        var unmatched = new List<LayoutGlyph>();
        foreach (var mark in marks)
        {
            if (FindBase(kept, mark, context) is { } baseGlyph)
            {
                Attach(attachments, baseGlyph, mark);
                continue;
            }

            unmatched.Add(mark);
        }

        if (unmatched.Count > 0)
        {
            kept.AddRange(unmatched);
            kept.Sort(CompareAlongBaseline);
        }
    }

    /// <summary>
    ///     Builds a word from a group of glyphs and the glyphs attached to them.
    /// </summary>
    /// <remarks>
    ///     A duplicate stays in the word's glyphs but adds no text, so the text reads once.
    /// </remarks>
    /// <param name="group">The glyphs of the word.</param>
    /// <param name="attachments">The glyphs attached to each kept glyph.</param>
    /// <param name="duplicates">The attached glyphs that repeat another glyph.</param>
    /// <param name="context">The options and replacement spans.</param>
    /// <param name="text">The builder to write the text with; cleared first, so one builder serves every word.</param>
    /// <param name="parts">The list to write the glyph texts with; cleared first, so one list serves every word.</param>
    /// <returns>The word.</returns>
    private static PdfLayoutWord BuildWord(
        List<LayoutGlyph> group,
        Dictionary<LayoutGlyph, List<LayoutGlyph>> attachments,
        HashSet<LayoutGlyph> duplicates,
        RowContext context,
        StringBuilder text,
        List<WordTextPart> parts)
    {
        text.Clear();
        parts.Clear();
        var ordered = new List<LayoutGlyph>();
        var readsDifferently = false;
        foreach (var glyph in group)
        {
            ordered.Add(glyph);
            readsDifferently |= Write(glyph, context.TextOf(glyph), context, text, parts);
            if (!attachments.TryGetValue(glyph, out var attached))
            {
                continue;
            }

            foreach (var extra in attached)
            {
                ordered.Add(extra);
                readsDifferently |= Write(extra, duplicates.Contains(extra) ? string.Empty : context.TextOf(extra), context, text, parts);
            }
        }

        // Only a word with a hidden or an unmapped glyph can read differently, so only it keeps the text of its glyphs
        return new PdfLayoutWord(ordered, text.ToString(), readsDifferently ? [.. parts] : null);
    }

    /// <summary>
    ///     Writes the text of one glyph to the text of a word and to the list of glyph texts.
    /// </summary>
    /// <param name="glyph">The glyph.</param>
    /// <param name="piece">The text the glyph contributes.</param>
    /// <param name="context">The options and replacement spans.</param>
    /// <param name="text">The text of the word.</param>
    /// <param name="parts">The glyph texts of the word.</param>
    /// <returns>True when the glyph is hidden and gives text or is unmapped, so the word can be read in other ways.</returns>
    private static bool Write(LayoutGlyph glyph, string piece, RowContext context, StringBuilder text, List<WordTextPart> parts)
    {
        text.Append(piece);
        var unmapped = context.IsUnmapped(glyph);
        if (piece.Length == 0 && !unmapped)
        {
            return false;
        }

        parts.Add(new WordTextPart(glyph, piece, unmapped));
        return unmapped || glyph.IsHidden;
    }

    /// <summary>
    ///     Splits the kept glyphs of a row into word groups.
    /// </summary>
    /// <remarks>
    ///     An explicit space ends the current word and is kept as its trailing glyph; spaces before the first word of
    ///     the row lead that word; a row of spaces only becomes one blank group. A visible glyph starts a new word
    ///     after a space or when its gap to the current word's end exceeds the threshold times the smaller size, so a large
    ///     glyph (a drop capital) does not reach the word next to it.
    /// </remarks>
    /// <param name="kept">The kept glyphs, ordered along the baseline.</param>
    /// <param name="thresholdRatio">The word gap threshold as a ratio of the font size.</param>
    /// <param name="context">The options and replacement spans.</param>
    /// <returns>The groups in order along the baseline.</returns>
    private static List<List<LayoutGlyph>> SplitAtGaps(List<LayoutGlyph> kept, double thresholdRatio, RowContext context)
    {
        var groups = new List<List<LayoutGlyph>>();
        var leading = new List<LayoutGlyph>();
        List<LayoutGlyph>? current = null;
        var currentHidden = false;
        var currentEnd = 0.0;
        var lastSize = 0.0;
        var afterSpace = false;
        foreach (var glyph in kept)
        {
            // An explicit space ends the word it follows, or waits for the row's first word
            if (context.IsSpace(glyph))
            {
                (current ?? leading).Add(glyph);
                afterSpace = current is not null;
                continue;
            }

            // A visible glyph continues the word when no space came between and its gap is small
            var continues = current is not null && !afterSpace &&
                (!context.SplitHidden || glyph.IsHidden == currentHidden) &&
                glyph.U0 - currentEnd <= thresholdRatio * Math.Min(glyph.Size, lastSize);
            if (!continues)
            {
                current = [.. leading];
                leading.Clear();
                groups.Add(current);
                currentHidden = glyph.IsHidden;
                currentEnd = glyph.U1;
            }

            current!.Add(glyph);
            currentEnd = Math.Max(currentEnd, glyph.U1);
            lastSize = glyph.Size;
            afterSpace = false;
        }

        // A row of spaces only is one blank word
        if (leading.Count > 0)
        {
            groups.Add(leading);
        }

        return groups;
    }

    /// <summary>
    ///     Chooses the word gap threshold of a row, as a ratio of the font size.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The positive gaps between consecutive visible glyphs (as ratios of the smaller size), including the gaps
    ///         across explicit spaces, are split into two clusters with the exact two-means split; when there are
    ///         enough gaps and the clusters are clearly apart, the threshold is the midpoint of their means. Otherwise
    ///         it is <see cref="PdfWordOptions.WordGapRatio"/>.
    ///     </para>
    ///     <para>
    ///         A gap at least as wide as a gap the row fills with an explicit space is a word gap, so the midpoint is
    ///         lowered to the smallest gap across a space when that is smaller (a gap the clusters would otherwise
    ///         take for a letter gap, as next to a raised word on another row). The result is bounded to
    ///         [<see cref="PdfWordOptions.MinWordGapRatio"/>, <see cref="PdfWordOptions.MaxWordGapRatio"/>].
    ///     </para>
    /// </remarks>
    /// <param name="kept">The kept glyphs, ordered along the baseline.</param>
    /// <param name="context">The options and replacement spans.</param>
    /// <returns>The threshold ratio.</returns>
    private static double Threshold(List<LayoutGlyph> kept, RowContext context)
    {
        var options = context.Options;

        // Measure the gaps between consecutive visible glyphs, ignoring kerning noise and overlaps, and note the
        // smallest gap that holds an explicit space
        var (gaps, smallestSpaced) = MeasureGaps(kept, context);

        // Too few gaps, or gaps that do not form two clear clusters, give the default threshold
        if (gaps.Count < options.AdaptiveMinGaps)
        {
            return options.WordGapRatio;
        }

        var (low, high) = LayoutGeometry.TwoMeans(gaps);
        if (high < 2.0 * low || high < options.MinWordGapRatio)
        {
            return options.WordGapRatio;
        }

        // The midpoint, never above a gap known to be a word gap, within the allowed range
        return Math.Clamp(Math.Min((low + high) / 2.0, smallestSpaced), options.MinWordGapRatio, options.MaxWordGapRatio);
    }

    /// <summary>
    ///     Measures the positive gaps between consecutive visible glyphs of a row.
    /// </summary>
    /// <remarks>
    ///     Gaps are ratios of the smaller glyph size; kerning noise and overlaps (gaps not above
    ///     <see cref="PositiveGapRatio"/>) are ignored, and the glyph end only grows so a glyph inside an earlier one
    ///     leaves the end alone.
    /// </remarks>
    /// <param name="kept">The kept glyphs, ordered along the baseline.</param>
    /// <param name="context">The options and replacement spans.</param>
    /// <returns>The gap ratios and the smallest gap that holds an explicit space (infinity when none does).</returns>
    private static (List<double> Gaps, double SmallestSpaced) MeasureGaps(List<LayoutGlyph> kept, RowContext context)
    {
        var gaps = new List<double>();
        var smallestSpaced = double.PositiveInfinity;
        LayoutGlyph? previous = null;
        var end = 0.0;
        var spaced = false;
        foreach (var glyph in kept)
        {
            if (context.IsSpace(glyph))
            {
                spaced = previous is not null;
                continue;
            }

            if (previous is not null)
            {
                var ratio = (glyph.U0 - end) / Math.Min(glyph.Size, previous.Size);
                if (ratio > PositiveGapRatio)
                {
                    gaps.Add(ratio);
                    smallestSpaced = spaced ? Math.Min(smallestSpaced, ratio) : smallestSpaced;
                }
            }

            end = previous is null ? glyph.U1 : Math.Max(end, glyph.U1);
            previous = glyph;
            spaced = false;
        }

        return (gaps, smallestSpaced);
    }

    /// <summary>
    ///     Finds the earlier glyph of the row that a glyph repeats (same text, nearly the same position).
    /// </summary>
    /// <param name="kept">The glyphs kept so far, ordered along the baseline.</param>
    /// <param name="glyph">The glyph to check.</param>
    /// <param name="context">The options and replacement spans.</param>
    /// <returns>The original glyph, or null when the glyph is not a duplicate.</returns>
    private static LayoutGlyph? FindOriginal(List<LayoutGlyph> kept, LayoutGlyph glyph, RowContext context)
    {
        // Spaces, unmapped glyphs, and glyphs whose text is replaced are never duplicates
        if (context.IsSpace(glyph) || glyph.Text is null || context.IsReplaced(glyph))
        {
            return null;
        }

        // Look back over the nearest kept glyphs only, stopping once they are too far along the baseline
        var reach = context.Options.DuplicateTolerance;
        for (var index = kept.Count - 1; index >= 0 && index >= kept.Count - DuplicateLookBack; index--)
        {
            var candidate = kept[index];
            var tolerance = reach * Math.Max(candidate.Size, glyph.Size);
            if (glyph.U0 - candidate.U0 > tolerance)
            {
                break;
            }

            if (!context.IsSpace(candidate) && !context.IsReplaced(candidate) &&
                (!context.SplitHidden || candidate.IsHidden == glyph.IsHidden) &&
                string.Equals(candidate.Text, glyph.Text, StringComparison.Ordinal) &&
                Math.Abs(candidate.U0 - glyph.U0) <= tolerance &&
                Math.Abs(candidate.Baseline - glyph.Baseline) <= tolerance)
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    ///     Finds the visible glyph a combining mark is drawn over.
    /// </summary>
    /// <param name="kept">The kept glyphs, ordered along the baseline.</param>
    /// <param name="mark">The combining mark.</param>
    /// <param name="context">The options and replacement spans.</param>
    /// <returns>The nearest glyph whose extent holds (or nearly holds) the mark's center, or null when there is none.</returns>
    private static LayoutGlyph? FindBase(List<LayoutGlyph> kept, LayoutGlyph mark, RowContext context)
    {
        // Find the last glyph starting at or before the mark's center
        var center = (mark.U0 + mark.U1) / 2.0;
        var low = 0;
        var high = kept.Count - 1;
        var last = -1;
        while (low <= high)
        {
            var middle = low + ((high - low) / 2);
            if (kept[middle].U0 <= center)
            {
                last = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        // Check that glyph and its neighbors; the nearest within reach wins, the earlier on a tie
        LayoutGlyph? best = null;
        var bestDistance = double.PositiveInfinity;
        for (var index = Math.Max(0, last - 1); index <= Math.Min(kept.Count - 1, last + 1); index++)
        {
            var candidate = kept[index];
            if (context.IsSpace(candidate) || (context.SplitHidden && candidate.IsHidden != mark.IsHidden))
            {
                continue;
            }

            var distance = center < candidate.U0 ? candidate.U0 - center : Math.Max(0.0, center - candidate.U1);
            if (distance <= MarkReachRatio * Math.Max(mark.Size, candidate.Size) && distance < bestDistance)
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        return best;
    }

    /// <summary>
    ///     Records a glyph as an attachment of another, keeping attachments ordered along the baseline.
    /// </summary>
    /// <param name="attachments">The attachments by glyph.</param>
    /// <param name="owner">The glyph that receives the attachment.</param>
    /// <param name="glyph">The attached glyph.</param>
    private static void Attach(Dictionary<LayoutGlyph, List<LayoutGlyph>> attachments, LayoutGlyph owner, LayoutGlyph glyph)
    {
        if (!attachments.TryGetValue(owner, out var list))
        {
            list = [];
            attachments.Add(owner, list);
        }

        list.Add(glyph);
    }

    /// <summary>
    ///     Orders glyphs along the baseline, then by content index, then by baseline.
    /// </summary>
    /// <param name="first">The first glyph.</param>
    /// <param name="second">The second glyph.</param>
    /// <returns>The comparison result.</returns>
    private static int CompareAlongBaseline(LayoutGlyph first, LayoutGlyph second)
    {
        var result = first.U0.CompareTo(second.U0);
        if (result == 0)
        {
            result = first.ContentIndex.CompareTo(second.ContentIndex);
        }

        return result != 0 ? result : first.Baseline.CompareTo(second.Baseline);
    }

    /// <summary>
    ///     Orders words by content index, then by direction, baseline, and position along the baseline.
    /// </summary>
    /// <param name="first">The first word.</param>
    /// <param name="second">The second word.</param>
    /// <returns>The comparison result.</returns>
    private static int CompareWords(PdfLayoutWord first, PdfLayoutWord second)
    {
        var result = first.ContentIndex.CompareTo(second.ContentIndex);
        if (result == 0)
        {
            result = first.Rotation.CompareTo(second.Rotation);
        }

        if (result == 0)
        {
            result = first.Baseline.CompareTo(second.Baseline);
        }

        return result != 0 ? result : first.U0.CompareTo(second.U0);
    }

    /// <summary>
    ///     The options and replacement spans shared by the rows of one grouping run, with the per-glyph decisions
    ///     that depend on them.
    /// </summary>
    /// <param name="Options">The word options.</param>
    /// <param name="SpanStarts">The first content index of each replacement span.</param>
    /// <param name="SplitHidden">Whether words are split where the hidden state of the glyphs changes.</param>
    private sealed record RowContext(PdfWordOptions Options, Dictionary<int, int> SpanStarts, bool SplitHidden)
    {
        /// <summary>
        ///     Decides whether a glyph's text is replaced by a replacement-text span.
        /// </summary>
        /// <param name="glyph">The glyph.</param>
        /// <returns>True when replacement text is applied and the glyph lies in a span.</returns>
        public bool IsReplaced(LayoutGlyph glyph) => Options.ApplyActualText && glyph.ActualTextSpan is not null;

        /// <summary>
        ///     Decides whether a glyph is an explicit space that separates words.
        /// </summary>
        /// <param name="glyph">The glyph.</param>
        /// <returns>True for a whitespace glyph whose text is not replaced.</returns>
        public bool IsSpace(LayoutGlyph glyph) => glyph.IsWhitespace && !IsReplaced(glyph);

        /// <summary>
        ///     Decides whether a glyph has no Unicode text of its own and stands for the unmapped-character text.
        /// </summary>
        /// <param name="glyph">The glyph.</param>
        /// <returns>True for a glyph that is not a space, is not replaced by a span, and has no text.</returns>
        public bool IsUnmapped(LayoutGlyph glyph) => glyph.Text is null && !IsSpace(glyph) && !IsReplaced(glyph);

        /// <summary>
        ///     Decides whether a glyph is a combining mark that attaches to the glyph it is drawn over.
        /// </summary>
        /// <param name="glyph">The glyph.</param>
        /// <returns>True for a combining-mark glyph whose text is not replaced.</returns>
        public bool IsMark(LayoutGlyph glyph) => glyph.IsCombiningMark && !IsReplaced(glyph);

        /// <summary>
        ///     Returns the text a glyph contributes to its word.
        /// </summary>
        /// <param name="glyph">The glyph.</param>
        /// <returns>
        ///     Nothing for a space; the span's replacement at the span's first glyph and nothing at its other glyphs;
        ///     otherwise the glyph's own text, or the unmapped-character text when it has none.
        /// </returns>
        public string TextOf(LayoutGlyph glyph)
        {
            if (IsSpace(glyph))
            {
                return string.Empty;
            }

            if (IsReplaced(glyph))
            {
                return SpanStarts[glyph.ActualTextSpan!.Value] == glyph.ContentIndex ? glyph.ActualText ?? string.Empty : string.Empty;
            }

            return glyph.Text ?? Options.UnmappedCharacter;
        }
    }
}
