// Copyright (c) DEMA Consulting
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace DemaConsulting.PdfKit;

/// <summary>
///     The limits of a whole render, shared by every interpreter that is configured with it, so that nested
///     interpreters (tiling pattern cells, soft-mask groups, Type 3 glyph procedures) cannot multiply the limits of
///     <see cref="PdfInterpreterOptions"/>.
/// </summary>
/// <remarks>
///     <para>
///         Set <see cref="PdfInterpreterOptions.SharedBudget"/> on the options of every interpreter of the render.
///         Each interpreter then charges what it decodes, parses, executes, and reports to the budget as well as to
///         its own run limits, and the effective limit of a run is the smaller of what is left of the budget and the
///         run's own limit. A spent budget behaves as a spent run limit: the same issues and exceptions, with the same
///         codes and <c>LimitName</c> (<c>MaxOperations</c> and the like), and <c>LimitValue</c> the total of the
///         budget. A font is charged once, when it is loaded into a <see cref="PdfInterpreterCache"/>, so
///         interpreters that share the budget must also share the cache for a font to count once; a font whose streams
///         the budget refused is loaded again by a later run.
///     </para>
///     <para>
///         The budget is thread-safe: interpreters on different threads may share one. Every counter is reserved
///         atomically (with <see cref="System.Threading.Interlocked"/> compare-and-swap), so what is consumed never
///         exceeds the total, however the runs interleave; a decode that another thread's charge leaves without room
///         fails as an exceeded limit. The reads (<see cref="Consumed"/>, <see cref="Remaining"/>) are consistent for
///         each counter but not across counters while runs are in progress; read them when the runs are finished for
///         exact totals.
///     </para>
///     <para>
///         A budget is spent for good; create a new one for the next render. An interpreter that is not configured
///         with a budget is unaffected.
///     </para>
/// </remarks>
public sealed class PdfInterpreterBudget
{
    /// <summary>
    ///     The counters, in the order of <see cref="PdfRunStatistics"/>.
    /// </summary>
    private readonly Counter[] _counters;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfInterpreterBudget"/> class with the limits of the options
    ///     as its totals.
    /// </summary>
    /// <param name="limits">The options whose content, font, operation, glyph, image, shading, and path segment limits are the totals.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="limits"/> is null.</exception>
    public PdfInterpreterBudget(PdfInterpreterOptions limits)
        : this(
            (limits ?? throw new ArgumentNullException(nameof(limits))).MaxContentBytes,
            limits.MaxContentValues,
            limits.MaxFontBytes,
            limits.MaxOperations,
            limits.MaxGlyphs,
            limits.MaxImages,
            limits.MaxShadings,
            limits.MaxPathSegments)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfInterpreterBudget"/> class with explicit totals; a total that
    ///     is not given is not limited.
    /// </summary>
    /// <param name="maxContentBytes">The bytes that may be decoded from content streams; not negative.</param>
    /// <param name="maxContentValues">The value units of parsed content; not negative.</param>
    /// <param name="maxFontBytes">The bytes that may be decoded from font streams; not negative.</param>
    /// <param name="maxOperations">The operations that may be executed; not negative.</param>
    /// <param name="maxGlyphs">The glyphs that may be shown; not negative.</param>
    /// <param name="maxImages">The images that may be painted; not negative.</param>
    /// <param name="maxShadings">The shadings that may be painted; not negative.</param>
    /// <param name="maxPathSegments">The path segments that may be reported; not negative.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a total is negative.</exception>
    public PdfInterpreterBudget(
        long maxContentBytes = long.MaxValue,
        long maxContentValues = long.MaxValue,
        long maxFontBytes = long.MaxValue,
        long maxOperations = long.MaxValue,
        long maxGlyphs = long.MaxValue,
        long maxImages = long.MaxValue,
        long maxShadings = long.MaxValue,
        long maxPathSegments = long.MaxValue)
    {
        _counters =
        [
            new Counter(maxContentBytes),
            new Counter(maxContentValues),
            new Counter(maxFontBytes),
            new Counter(maxOperations),
            new Counter(maxGlyphs),
            new Counter(maxImages),
            new Counter(maxShadings),
            new Counter(maxPathSegments),
        ];
    }

    /// <summary>
    ///     Gets the totals of the budget.
    /// </summary>
    public PdfRunStatistics Limits => Read(static counter => counter.Total);

    /// <summary>
    ///     Gets what the interpreters that share the budget have consumed so far.
    /// </summary>
    public PdfRunStatistics Consumed => Read(static counter => counter.Consumed);

    /// <summary>
    ///     Gets what is left of the budget.
    /// </summary>
    public PdfRunStatistics Remaining => Read(static counter => counter.Remaining);

    /// <summary>
    ///     Gets the counter of the content bytes.
    /// </summary>
    internal Counter ContentBytes => _counters[0];

    /// <summary>
    ///     Gets the counter of the parsed content value units.
    /// </summary>
    internal Counter ContentValues => _counters[1];

    /// <summary>
    ///     Gets the counter of the font bytes.
    /// </summary>
    internal Counter FontBytes => _counters[2];

    /// <summary>
    ///     Gets the counter of the operations.
    /// </summary>
    internal Counter Operations => _counters[3];

    /// <summary>
    ///     Gets the counter of the glyphs.
    /// </summary>
    internal Counter Glyphs => _counters[4];

    /// <summary>
    ///     Gets the counter of the images.
    /// </summary>
    internal Counter Images => _counters[5];

    /// <summary>
    ///     Gets the counter of the shadings.
    /// </summary>
    internal Counter Shadings => _counters[6];

    /// <summary>
    ///     Gets the counter of the path segments.
    /// </summary>
    internal Counter PathSegments => _counters[7];

    /// <summary>
    ///     Reads one value of every counter into a statistics value.
    /// </summary>
    /// <param name="selector">Selects the value of a counter.</param>
    /// <returns>The values.</returns>
    private PdfRunStatistics Read(Func<Counter, long> selector) =>
        new(
            selector(_counters[0]),
            selector(_counters[1]),
            selector(_counters[2]),
            selector(_counters[3]),
            selector(_counters[4]),
            selector(_counters[5]),
            selector(_counters[6]),
            selector(_counters[7]));

    /// <summary>
    ///     One limit of the budget: a total that is taken from atomically.
    /// </summary>
    internal sealed class Counter
    {
        /// <summary>
        ///     What is left of the total.
        /// </summary>
        private long _remaining;

        /// <summary>
        ///     Initializes a new instance of the <see cref="Counter"/> class.
        /// </summary>
        /// <param name="total">The total; not negative.</param>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="total"/> is negative.</exception>
        public Counter(long total)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(total);
            Total = total;
            _remaining = total;
        }

        /// <summary>
        ///     Gets the total.
        /// </summary>
        public long Total { get; }

        /// <summary>
        ///     Gets what is left.
        /// </summary>
        public long Remaining => Volatile.Read(ref _remaining);

        /// <summary>
        ///     Gets what has been taken.
        /// </summary>
        public long Consumed => Total - Remaining;

        /// <summary>
        ///     Takes an amount if all of it is left.
        /// </summary>
        /// <param name="amount">The amount; not negative.</param>
        /// <returns><see langword="true"/> when the amount was taken; <see langword="false"/> when too little is left, and nothing is taken.</returns>
        public bool TryTake(long amount)
        {
            while (true)
            {
                var current = Volatile.Read(ref _remaining);
                if (amount > current)
                {
                    return false;
                }

                if (Interlocked.CompareExchange(ref _remaining, current - amount, current) == current)
                {
                    return true;
                }
            }
        }

        /// <summary>
        ///     Takes an amount, or what is left when that is less.
        /// </summary>
        /// <param name="amount">The amount; not negative.</param>
        /// <returns>The amount taken.</returns>
        public long TakeUpTo(long amount)
        {
            while (true)
            {
                var current = Volatile.Read(ref _remaining);
                var taken = Math.Min(amount, current);
                if (Interlocked.CompareExchange(ref _remaining, current - taken, current) == current)
                {
                    return taken;
                }
            }
        }
    }
}
