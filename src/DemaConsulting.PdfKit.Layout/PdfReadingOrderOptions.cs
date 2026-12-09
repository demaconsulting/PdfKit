namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The options of reading order detection: the tolerance of the interval relations and the limit on the size of
///     the ordering graph.
/// </summary>
/// <remarks>
///     An immutable record; use a <c>with</c> expression to change a value. Values are checked when the options are
///     used: <see cref="Tolerance"/> must be finite and greater than 0 and <see cref="MaxGraphItems"/> at least 1. Safe
///     to share between threads.
/// </remarks>
public sealed record PdfReadingOrderOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfReadingOrderOptions Default { get; } = new();

    /// <summary>
    ///     Gets the tolerance of the interval relations, as a ratio of the page's body font size: item edges closer
    ///     than this coincide. Default 0.5, which is 5 points at a 10-point body size, the tolerance Klampfl et al.
    ///     (2014) use.
    /// </summary>
    public double Tolerance { get; init; } = 0.5;

    /// <summary>
    ///     Gets the largest number of items of one page ordered by the relation graph, whose construction costs up to
    ///     O(n³) interval tests. A page with more items is ordered approximately, by rows of the tolerance height and
    ///     then along the row, and is flagged as approximate. Default 400.
    /// </summary>
    public int MaxGraphItems { get; init; } = 400;

    /// <summary>
    ///     Checks that every value is usable.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is out of its documented range.</exception>
    internal void Validate()
    {
        LayoutGeometry.RequirePositive(Tolerance, nameof(Tolerance));
        LayoutGeometry.RequireOption(MaxGraphItems >= 1, MaxGraphItems, nameof(MaxGraphItems), "The graph item limit must be at least 1.");
    }
}
