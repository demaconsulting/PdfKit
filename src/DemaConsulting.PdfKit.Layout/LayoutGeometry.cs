using System.Runtime.ExceptionServices;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Robust statistics, interval helpers, and option checks shared by the layout analysis units.
/// </summary>
/// <remarks>
///     <para>
///         Layout thresholds are ratios of typical sizes and gaps on a page, and a page may hold outliers (a drop
///         capital, a stray huge glyph, a footnote marker), so the analysis uses order statistics (median, mode) rather
///         than means, and an exact one-dimensional two-means split to tell letter gaps from word gaps.
///     </para>
///     <para>
///         Every method is a pure function: it copies what it sorts, never changes its input, skips non-finite
///         values, and breaks ties in a fixed way so the same input always gives the same result. All methods are
///         safe for concurrent use.
///     </para>
/// </remarks>
internal static class LayoutGeometry
{
    /// <summary>
    ///     The number of decimal digits sizes are rounded to before their mode is taken, so that sizes differing by
    ///     floating-point noise or by less than 0.05 point count as one size.
    /// </summary>
    internal const int ModeDigits = 1;

    /// <summary>
    ///     Throws when the token is cancelled, checking only every 256th step of a loop so the check stays cheap.
    /// </summary>
    /// <param name="step">The zero-based step of the loop.</param>
    /// <param name="cancellationToken">The token to check.</param>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled at a checked step.</exception>
    internal static void Poll(int step, CancellationToken cancellationToken)
    {
        if ((step & 0xFF) == 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    /// <summary>
    ///     Sorts a list in place by a comparison that must be a total order, polling the token while it sorts.
    /// </summary>
    /// <remarks>
    ///     <see cref="List{T}.Sort(Comparison{T})"/> wraps an exception its comparison throws in an
    ///     <see cref="InvalidOperationException"/>, so the cancellation is unwrapped and thrown as it was.
    /// </remarks>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="list">The list to sort.</param>
    /// <param name="comparison">The comparison of two elements.</param>
    /// <param name="cancellationToken">The token polled every 1,024 comparisons.</param>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    internal static void SortPolling<T>(List<T> list, Comparison<T> comparison, CancellationToken cancellationToken)
    {
        var comparisons = 0;
        try
        {
            list.Sort((first, second) =>
            {
                if ((++comparisons & 0x3FF) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                return comparison(first, second);
            });
        }
        catch (InvalidOperationException ex) when (ex.InnerException is OperationCanceledException cancelled)
        {
            ExceptionDispatchInfo.Capture(cancelled).Throw();
        }
    }

    /// <summary>
    ///     Returns the median of a set of values.
    /// </summary>
    /// <param name="values">The values; non-finite values are ignored. Must not be null.</param>
    /// <returns>The middle value, the mean of the two middle values for an even count, or 0 when there is no finite value.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="values"/> is null.</exception>
    public static double Median(IEnumerable<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        // Sort a copy of the finite values
        var sorted = values.Where(double.IsFinite).ToArray();
        if (sorted.Length == 0)
        {
            return 0.0;
        }

        Array.Sort(sorted);

        // Take the middle value, or the mean of the two middle values
        var middle = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2.0;
    }

    /// <summary>
    ///     Returns the most heavily weighted value of a set of weighted samples, after rounding the values to
    ///     <see cref="ModeDigits"/> decimal digits.
    /// </summary>
    /// <remarks>
    ///     Used to find the dominant font size of a word, line, block, or page: the size most letters have, which
    ///     a few large or small letters cannot shift. When two values have the same total weight, the smaller value
    ///     wins, so the result never depends on the order of the samples.
    /// </remarks>
    /// <param name="samples">The values with their weights; samples with a non-finite value or a weight that is not finite and positive are ignored. Must not be null.</param>
    /// <returns>The rounded value with the largest total weight, or 0 when there is no usable sample.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="samples"/> is null.</exception>
    public static double WeightedMode(IEnumerable<(double Value, double Weight)> samples)
    {
        ArgumentNullException.ThrowIfNull(samples);

        // Sum the weights per rounded value; the sorted dictionary visits values in ascending order
        var totals = new SortedDictionary<double, double>();
        foreach (var (value, weight) in samples)
        {
            if (!double.IsFinite(value) || !double.IsFinite(weight) || weight <= 0.0)
            {
                continue;
            }

            var key = Math.Round(value, ModeDigits, MidpointRounding.AwayFromZero);
            totals[key] = totals.GetValueOrDefault(key) + weight;
        }

        // Pick the heaviest value; strict comparison keeps the smallest value among equal weights
        var best = 0.0;
        var bestWeight = 0.0;
        foreach (var (value, weight) in totals)
        {
            if (weight > bestWeight)
            {
                best = value;
                bestWeight = weight;
            }
        }

        return best;
    }

    /// <summary>
    ///     Returns the body font size of a set of blocks: the letter-weighted mode of the dominant font sizes of their
    ///     certainly visible letters.
    /// </summary>
    /// <remarks>
    ///     Only letters with no hidden reason and no undetermined one count (see <see cref="StatisticsOf"/>), so text a
    ///     reader cannot see (white, tiny, clipped, or covered) and text whose visibility PdfKit cannot decide
    ///     (soft-masked, or under a blend mode or over a backdrop that cannot be evaluated) cannot shift the body size
    ///     or the heading inference built on it. When no block has such a letter, the letters that are visible or
    ///     undetermined decide, and only when there are none either, for example a page that holds nothing but hidden
    ///     text, all letters, hidden ones included.
    /// </remarks>
    /// <param name="blocks">The blocks; must not be null.</param>
    /// <returns>The body font size in points, or 0 when the blocks have no letters.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="blocks"/> is null.</exception>
    internal static double BodySize(IEnumerable<PdfLayoutBlock> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);

        var list = blocks as IReadOnlyCollection<PdfLayoutBlock> ?? [.. blocks];
        var fontOf = StatisticsOf(list);
        return WeightedMode(list.Select(block => (fontOf(block).FontSize, (double)fontOf(block).LetterCount)));
    }

    /// <summary>
    ///     Chooses which letters of a set of blocks the body size and the heading statistics are computed from: the
    ///     first of three tiers that has a letter in any block.
    /// </summary>
    /// <remarks>
    ///     The tiers, in order: the certainly visible letters (no hidden reason and no undetermined one,
    ///     <see cref="PdfLayoutBlock.CertainFont"/>); the visible or undetermined letters (no definite hidden reason,
    ///     <see cref="PdfLayoutBlock.VisibleFont"/>); all letters (<see cref="PdfLayoutBlock.Font"/>). The choice is
    ///     made once for the whole set, so a page's statistics never mix tiers.
    /// </remarks>
    /// <param name="blocks">The blocks; must not be null.</param>
    /// <returns>The function that gives the statistics of a block in the chosen tier.</returns>
    internal static Func<PdfLayoutBlock, PdfFontStatistics> StatisticsOf(IReadOnlyCollection<PdfLayoutBlock> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        if (blocks.Any(block => block.CertainFont.LetterCount > 0))
        {
            return block => block.CertainFont;
        }

        return blocks.Any(block => block.VisibleFont.LetterCount > 0)
            ? block => block.VisibleFont
            : block => block.Font;
    }

    /// <summary>
    ///     Splits a set of values into a low and a high cluster with the exact one-dimensional two-means (k = 2)
    ///     clustering, and returns the two cluster means.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Used to tell the gaps between letters from the gaps between words on a text row whose letters are
    ///         spaced loosely: in one dimension the optimal two-means split is a cut point in the sorted values, so
    ///         trying every cut with prefix sums finds the split with the smallest total squared error exactly in
    ///         O(n log n) time for the sort and O(n) for the scan.
    ///     </para>
    ///     <para>
    ///         When several cuts give the same error, the first (lowest) cut wins. With fewer than two finite
    ///         values, both means are the single value (or 0 when there is none).
    ///     </para>
    /// </remarks>
    /// <param name="values">The values; non-finite values are ignored. Must not be null.</param>
    /// <returns>The mean of the low cluster and the mean of the high cluster; <c>Low</c> ≤ <c>High</c>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="values"/> is null.</exception>
    public static (double Low, double High) TwoMeans(IEnumerable<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        // Sort a copy of the finite values; fewer than two values cannot be split
        var sorted = values.Where(double.IsFinite).ToArray();
        if (sorted.Length < 2)
        {
            var single = sorted.Length == 1 ? sorted[0] : 0.0;
            return (single, single);
        }

        Array.Sort(sorted);

        // Build prefix sums of the values and of their squares so each cut's error costs O(1)
        var count = sorted.Length;
        var sums = new double[count + 1];
        var squares = new double[count + 1];
        for (var index = 0; index < count; index++)
        {
            sums[index + 1] = sums[index] + sorted[index];
            squares[index + 1] = squares[index] + (sorted[index] * sorted[index]);
        }

        // Try every cut between the first k values and the rest; keep the first cut with the smallest error
        var bestCut = 1;
        var bestError = double.PositiveInfinity;
        for (var cut = 1; cut < count; cut++)
        {
            var leftSum = sums[cut];
            var rightSum = sums[count] - leftSum;
            var leftError = squares[cut] - (leftSum * leftSum / cut);
            var rightError = squares[count] - squares[cut] - (rightSum * rightSum / (count - cut));
            var error = leftError + rightError;
            if (error < bestError)
            {
                bestError = error;
                bestCut = cut;
            }
        }

        // Return the mean of each side of the best cut
        return (sums[bestCut] / bestCut, (sums[count] - sums[bestCut]) / (count - bestCut));
    }

    /// <summary>
    ///     Checks that an option ratio is a finite number greater than 0.
    /// </summary>
    /// <remarks>
    ///     Shared by every layout options record so that all ratio options are validated the same way and report
    ///     the option's name.
    /// </remarks>
    /// <param name="value">The option value.</param>
    /// <param name="name">The option name reported when the value is invalid.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="value"/> is NaN, infinite, or not greater than 0.</exception>
    public static void RequirePositive(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            throw new ArgumentOutOfRangeException(name, value, "The option must be a finite number greater than 0.");
        }
    }

    /// <summary>
    ///     Checks a condition an option value must meet.
    /// </summary>
    /// <param name="condition">True when the value is valid.</param>
    /// <param name="value">The option value, reported when it is invalid.</param>
    /// <param name="name">The option name reported when the value is invalid.</param>
    /// <param name="message">The description of the valid range.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="condition"/> is false.</exception>
    public static void RequireOption(bool condition, object value, string name, string message)
    {
        if (!condition)
        {
            throw new ArgumentOutOfRangeException(name, value, message);
        }
    }

    /// <summary>
    ///     Returns the length of the overlap of two intervals.
    /// </summary>
    /// <param name="start1">The start of the first interval.</param>
    /// <param name="end1">The end of the first interval; at least <paramref name="start1"/>.</param>
    /// <param name="start2">The start of the second interval.</param>
    /// <param name="end2">The end of the second interval; at least <paramref name="start2"/>.</param>
    /// <returns>The overlap length, or 0 when the intervals do not overlap.</returns>
    public static double Overlap(double start1, double end1, double start2, double end2) =>
        Math.Max(0.0, Math.Min(end1, end2) - Math.Max(start1, start2));

    /// <summary>
    ///     Returns the smallest display rectangle holding a set of rectangles.
    /// </summary>
    /// <param name="rectangles">The rectangles; must not be null.</param>
    /// <returns>The union, or an empty rectangle at the origin when there is none.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="rectangles"/> is null.</exception>
    public static PdfDisplayRectangle Union(IEnumerable<PdfDisplayRectangle> rectangles)
    {
        ArgumentNullException.ThrowIfNull(rectangles);

        // Grow the extremes over all rectangles
        var left = double.PositiveInfinity;
        var top = double.PositiveInfinity;
        var right = double.NegativeInfinity;
        var bottom = double.NegativeInfinity;
        foreach (var rectangle in rectangles)
        {
            left = Math.Min(left, rectangle.X);
            top = Math.Min(top, rectangle.Y);
            right = Math.Max(right, rectangle.Right);
            bottom = Math.Max(bottom, rectangle.Bottom);
        }

        // An empty set has no extent
        return double.IsPositiveInfinity(left)
            ? new PdfDisplayRectangle(0, 0, 0, 0)
            : new PdfDisplayRectangle(left, top, right - left, bottom - top);
    }
}
