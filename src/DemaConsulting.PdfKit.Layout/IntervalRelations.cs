namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Classifies two intervals into exactly one of Allen's thirteen relations, with a tolerance for the coincidence
///     of their ends.
/// </summary>
/// <remarks>
///     <para>
///         Layout boxes never line up exactly, so two ends closer than the tolerance count as coinciding (as in
///         Klampfl et al. 2014, who use a tolerance of 5 points). The tests are made in a fixed order, and the first
///         that holds gives the relation, so every pair of intervals gets exactly one relation:
///     </para>
///     <list type="number">
///         <item><description><see cref="IntervalRelation.EqualTo"/>: both starts and both ends coincide.</description></item>
///         <item><description><see cref="IntervalRelation.Precedes"/> / <see cref="IntervalRelation.PrecededBy"/>: one ends more than the tolerance before the other starts.</description></item>
///         <item><description>
///             <see cref="IntervalRelation.Meets"/> / <see cref="IntervalRelation.MetBy"/>: the end of one coincides with
///             the start of the other; when both hold (two short intervals), the one whose center comes first meets the
///             other.
///         </description></item>
///         <item><description><see cref="IntervalRelation.Starts"/> / <see cref="IntervalRelation.StartedBy"/>: the starts coincide; the shorter one starts the other.</description></item>
///         <item><description><see cref="IntervalRelation.Finishes"/> / <see cref="IntervalRelation.FinishedBy"/>: the ends coincide; the shorter one finishes the other.</description></item>
///         <item><description>
///             Otherwise, by the signs of the start and end differences: <see cref="IntervalRelation.During"/>,
///             <see cref="IntervalRelation.Contains"/>, <see cref="IntervalRelation.Overlaps"/>, or
///             <see cref="IntervalRelation.OverlappedBy"/>.
///         </description></item>
///     </list>
///     <para>
///         Each test and its inverse are made at the same step with mirrored conditions, so swapping the intervals
///         always gives the inverse relation. Stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static class IntervalRelations
{
    /// <summary>
    ///     Classifies the relation of a first interval to a second.
    /// </summary>
    /// <param name="start1">The start of the first interval.</param>
    /// <param name="end1">The end of the first interval; reordered with the start when smaller.</param>
    /// <param name="start2">The start of the second interval.</param>
    /// <param name="end2">The end of the second interval; reordered with the start when smaller.</param>
    /// <param name="tolerance">The largest distance of two ends that coincide; a negative or non-finite value is treated as 0.</param>
    /// <returns>The relation of the first interval to the second.</returns>
    public static IntervalRelation Of(double start1, double end1, double start2, double end2, double tolerance)
    {
        // Order and sanitize the intervals and the tolerance so every comparison is defined
        var (a0, a1) = Order(start1, end1);
        var (b0, b1) = Order(start2, end2);
        var t = double.IsFinite(tolerance) && tolerance > 0.0 ? tolerance : 0.0;

        // Both ends coincide
        var sameStart = Math.Abs(a0 - b0) <= t;
        var sameEnd = Math.Abs(a1 - b1) <= t;
        if (sameStart && sameEnd)
        {
            return IntervalRelation.EqualTo;
        }

        // One ends before the other starts
        if (a1 < b0 - t)
        {
            return IntervalRelation.Precedes;
        }

        if (b1 < a0 - t)
        {
            return IntervalRelation.PrecededBy;
        }

        // The intervals neither coincide nor lie apart, so they touch, share an end, or overlap
        return ClassifyOverlapping(a0, a1, b0, b1, t, sameStart, sameEnd);
    }

    /// <summary>
    ///     Classifies two ordered intervals that are neither equal nor apart by more than the tolerance.
    /// </summary>
    /// <remarks>
    ///     Split from <see cref="Of"/> so the early exits for equal and separated intervals stay apart from the finer
    ///     tests, which keeps the fixed order of tests that guarantees exactly one relation per pair.
    /// </remarks>
    /// <param name="a0">The start of the first interval.</param>
    /// <param name="a1">The end of the first interval.</param>
    /// <param name="b0">The start of the second interval.</param>
    /// <param name="b1">The end of the second interval.</param>
    /// <param name="t">The sanitized tolerance.</param>
    /// <param name="sameStart">Whether the starts coincide.</param>
    /// <param name="sameEnd">Whether the ends coincide.</param>
    /// <returns>The relation of the first interval to the second.</returns>
    private static IntervalRelation ClassifyOverlapping(double a0, double a1, double b0, double b1, double t, bool sameStart, bool sameEnd)
    {
        // The end of one coincides with the start of the other; the earlier center decides when both do
        var meets = Math.Abs(a1 - b0) <= t;
        var metBy = Math.Abs(b1 - a0) <= t;
        if (meets || metBy)
        {
            return meets && (!metBy || a0 + a1 < b0 + b1) ? IntervalRelation.Meets : IntervalRelation.MetBy;
        }

        // The starts or the ends coincide
        if (sameStart)
        {
            return a1 < b1 ? IntervalRelation.Starts : IntervalRelation.StartedBy;
        }

        if (sameEnd)
        {
            return a0 > b0 ? IntervalRelation.Finishes : IntervalRelation.FinishedBy;
        }

        // Neither end coincides: the signs of the differences decide
        return (a0 > b0, a1 < b1) switch
        {
            (true, true) => IntervalRelation.During,
            (false, false) => IntervalRelation.Contains,
            (false, true) => IntervalRelation.Overlaps,
            _ => IntervalRelation.OverlappedBy,
        };
    }

    /// <summary>
    ///     Returns the inverse of a relation: the relation of the second interval to the first.
    /// </summary>
    /// <param name="relation">The relation.</param>
    /// <returns>The inverse relation.</returns>
    public static IntervalRelation Inverse(IntervalRelation relation) =>
        (IntervalRelation)((int)IntervalRelation.PrecededBy - (int)relation);

    /// <summary>
    ///     Decides whether a relation places the first interval before the second along the axis: it precedes, meets,
    ///     or overlaps it.
    /// </summary>
    /// <param name="relation">The relation.</param>
    /// <returns>True when the first interval comes first.</returns>
    public static bool IsBefore(IntervalRelation relation) =>
        relation is IntervalRelation.Precedes or IntervalRelation.Meets or IntervalRelation.Overlaps;

    /// <summary>
    ///     Decides whether a relation leaves the two intervals apart: one precedes or meets the other.
    /// </summary>
    /// <param name="relation">The relation.</param>
    /// <returns>True when the intervals do not overlap beyond the tolerance.</returns>
    public static bool IsApart(IntervalRelation relation) =>
        relation is IntervalRelation.Precedes or IntervalRelation.Meets or IntervalRelation.MetBy or IntervalRelation.PrecededBy;

    /// <summary>
    ///     Orders the ends of an interval and maps NaN to 0.
    /// </summary>
    /// <param name="start">One end.</param>
    /// <param name="end">The other end.</param>
    /// <returns>The lower and upper end.</returns>
    private static (double Low, double High) Order(double start, double end)
    {
        var low = double.IsNaN(start) ? 0.0 : start;
        var high = double.IsNaN(end) ? 0.0 : end;
        return low <= high ? (low, high) : (high, low);
    }
}
