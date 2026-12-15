namespace DemaConsulting.PdfKit;

/// <summary>
///     One limit of a shared budget: a total that is taken from atomically, by any number of threads.
/// </summary>
/// <remarks>
///     The counter is shared by the decoding of streams (the filter pipeline) and by the content interpreter, which both
///     charge their work to the budget of a render (<see cref="PdfInterpreterBudget"/>), so it is a foundation type that
///     neither of them owns. Thread-safe.
/// </remarks>
internal sealed class BudgetCounter
{
    /// <summary>
    ///     What is left of the total.
    /// </summary>
    private long _remaining;

    /// <summary>
    ///     Initializes a new instance of the <see cref="BudgetCounter"/> class.
    /// </summary>
    /// <param name="total">The total; not negative.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="total"/> is negative.</exception>
    public BudgetCounter(long total)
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
