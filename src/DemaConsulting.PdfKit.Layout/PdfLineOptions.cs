namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The options of line grouping: how words are joined into lines.
/// </summary>
/// <remarks>
///     <para>
///         Distances are ratios of the font size, so the same options work at any size. The defaults join the words of
///         one typeset line, keep superscripts and subscripts in their line, and split a row of words at a gap wider
///         than the font size, which separates columns and table cells that happen to share a baseline.
///     </para>
///     <para>
///         An immutable record; use a <c>with</c> expression to change a value. Values are checked when the options
///         are used: <see cref="VerticalOverlap"/> must be in (0, 1] and <see cref="MaxWordGap"/> finite and greater
///         than 0. Safe to share between threads.
///     </para>
/// </remarks>
public sealed record PdfLineOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfLineOptions Default { get; } = new();

    /// <summary>
    ///     Gets the smallest overlap across the baseline between a word and the line's main band, as a ratio of the
    ///     smaller of the two heights, for the word to join the line. Default 0.5, which keeps a raised or lowered
    ///     smaller word (a superscript or subscript) in its line but not a word of the next line; must be in (0, 1].
    /// </summary>
    public double VerticalOverlap { get; init; } = 0.5;

    /// <summary>
    ///     Gets the largest gap between consecutive words of a line, as a ratio of the line's median word size; a
    ///     wider gap (a column gutter or a gap between table cells) starts a new line. Default 1.0.
    /// </summary>
    public double MaxWordGap { get; init; } = 1.0;

    /// <summary>
    ///     Checks that every value is usable.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is out of its documented range.</exception>
    internal void Validate()
    {
        LayoutGeometry.RequirePositive(VerticalOverlap, nameof(VerticalOverlap));
        LayoutGeometry.RequirePositive(MaxWordGap, nameof(MaxWordGap));
        LayoutGeometry.RequireOption(VerticalOverlap <= 1.0, VerticalOverlap, nameof(VerticalOverlap), "The vertical overlap must be at most 1.");
    }
}
