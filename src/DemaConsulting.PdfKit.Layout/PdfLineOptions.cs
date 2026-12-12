namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The options of line grouping: how words are joined into lines.
/// </summary>
/// <remarks>
///     <para>
///         Distances are ratios of the font size, so the same options work at any size. The defaults join the words of
///         one typeset line, keep superscripts and subscripts in their line, and split a row of words at a gap wider
///         than the font size, which separates columns and table cells that happen to share a baseline. Superscript
///         and subscript words are classified too (<see cref="DetectBaselineShift"/>).
///     </para>
///     <para>
///         An immutable record; use a <c>with</c> expression to change a value. Values are checked when the options
///         are used: <see cref="VerticalOverlap"/> must be in (0, 1], <see cref="MaxWordGap"/> finite and greater
///         than 0, and <see cref="ScriptMaxSizeRatio"/> and <see cref="ScriptMinShiftRatio"/> finite and in (0, 1).
///         Safe to share between threads.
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
    ///     Gets a value indicating whether lines classify their superscript and subscript words (see
    ///     <see cref="PdfLayoutWord.BaselineShift"/>). Default true; when false every word reports
    ///     <see cref="PdfBaselineShift.None"/>.
    /// </summary>
    public bool DetectBaselineShift { get; init; } = true;

    /// <summary>
    ///     Gets the largest size of a superscript or subscript word, as a ratio of the line's dominant font size.
    ///     Default 0.85, which admits the usual script sizes (about 58 to 75 percent of the base size) and excludes
    ///     words that are only slightly smaller; must be in (0, 1).
    /// </summary>
    public double ScriptMaxSizeRatio { get; init; } = 0.85;

    /// <summary>
    ///     Gets the smallest distance of a superscript or subscript word's baseline from the line's reference
    ///     baseline, as a ratio of the line's dominant font size. Default 0.15; must be in (0, 1).
    /// </summary>
    public double ScriptMinShiftRatio { get; init; } = 0.15;

    /// <summary>
    ///     Checks that every value is usable.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is out of its documented range.</exception>
    internal void Validate()
    {
        LayoutGeometry.RequirePositive(VerticalOverlap, nameof(VerticalOverlap));
        LayoutGeometry.RequirePositive(MaxWordGap, nameof(MaxWordGap));
        LayoutGeometry.RequireOption(VerticalOverlap <= 1.0, VerticalOverlap, nameof(VerticalOverlap), "The vertical overlap must be at most 1.");
        LayoutGeometry.RequireOption(
            double.IsFinite(ScriptMaxSizeRatio) && ScriptMaxSizeRatio is > 0.0 and < 1.0,
            ScriptMaxSizeRatio,
            nameof(ScriptMaxSizeRatio),
            "The script size ratio must be finite and in (0, 1).");
        LayoutGeometry.RequireOption(
            double.IsFinite(ScriptMinShiftRatio) && ScriptMinShiftRatio is > 0.0 and < 1.0,
            ScriptMinShiftRatio,
            nameof(ScriptMinShiftRatio),
            "The script shift ratio must be finite and in (0, 1).");
    }
}
