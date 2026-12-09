namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The options of block segmentation and column detection: how lines are joined into blocks and how blocks are
///     assigned to columns.
/// </summary>
/// <remarks>
///     <para>
///         Distances are ratios of the font size, so the same options work at any size. The defaults join the lines of
///         a paragraph set with ordinary or tight leading, keep headings of another size, paragraphs separated by half
///         a line or more of extra space, and indented paragraph starts apart, and never join lines across a column
///         gutter.
///     </para>
///     <para>
///         An immutable record; use a <c>with</c> expression to change a value. Values are checked when the options
///         are used: ratios must be finite and greater than 0, <see cref="MinHorizontalOverlap"/> at most 1,
///         <see cref="FontSizeTolerance"/> in [0, 1), and <see cref="MaxColumnBlocks"/> at least 1. Safe to share
///         between threads.
///     </para>
/// </remarks>
public sealed record PdfBlockOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfBlockOptions Default { get; } = new();

    /// <summary>
    ///     Gets the largest gap between the bottom of a line and the top of the next line of the same block, as a ratio
    ///     of the larger font size. Default 1.0: lines further apart than one em of empty space never join.
    /// </summary>
    public double MaxLineGap { get; init; } = 1.0;

    /// <summary>
    ///     Gets the smallest horizontal overlap of two consecutive lines of a block, as a ratio of the narrower line's
    ///     length. Default 0.3, which still joins a short last line; must be in (0, 1].
    /// </summary>
    public double MinHorizontalOverlap { get; init; } = 0.3;

    /// <summary>
    ///     Gets the largest difference of the font sizes of two consecutive lines of a block, as a ratio of the larger
    ///     size. Default 0.2, so a heading set at least a quarter larger than its body text starts its own block;
    ///     must be in [0, 1).
    /// </summary>
    public double FontSizeTolerance { get; init; } = 0.2;

    /// <summary>
    ///     Gets the smallest extra distance between two baselines, beyond the block's ordinary line distance and as a
    ///     ratio of the font size, that separates two paragraphs. Default 0.5.
    /// </summary>
    public double ParagraphSpacing { get; init; } = 0.5;

    /// <summary>
    ///     Gets a value indicating whether a line indented by at least <see cref="IndentRatio"/> after a line that ends
    ///     at least as far short of the right edge starts a new block (an indented paragraph start). Default true.
    /// </summary>
    public bool SplitAtIndent { get; init; } = true;

    /// <summary>
    ///     Gets the smallest indent of a paragraph's first line and the smallest shortfall of the previous paragraph's
    ///     last line, as a ratio of the font size. Default 1.0.
    /// </summary>
    public double IndentRatio { get; init; } = 1.0;

    /// <summary>
    ///     Gets the smallest gutter between two columns, as a ratio of the page's body font size; columns closer than
    ///     this are merged. Default 1.0.
    /// </summary>
    public double MinColumnGap { get; init; } = 1.0;

    /// <summary>
    ///     Gets the largest number of blocks of one page for which columns are detected; with more blocks (a hostile
    ///     or table-heavy page) no columns are detected, which bounds the quadratic work. Default 400.
    /// </summary>
    public int MaxColumnBlocks { get; init; } = 400;

    /// <summary>
    ///     Checks that every value is usable.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is out of its documented range.</exception>
    internal void Validate()
    {
        LayoutGeometry.RequirePositive(MaxLineGap, nameof(MaxLineGap));
        LayoutGeometry.RequirePositive(MinHorizontalOverlap, nameof(MinHorizontalOverlap));
        LayoutGeometry.RequireOption(MinHorizontalOverlap <= 1.0, MinHorizontalOverlap, nameof(MinHorizontalOverlap), "The horizontal overlap must be at most 1.");
        LayoutGeometry.RequireOption(double.IsFinite(FontSizeTolerance) && FontSizeTolerance >= 0.0 && FontSizeTolerance < 1.0, FontSizeTolerance, nameof(FontSizeTolerance), "The font size tolerance must be in [0, 1).");
        LayoutGeometry.RequirePositive(ParagraphSpacing, nameof(ParagraphSpacing));
        LayoutGeometry.RequirePositive(IndentRatio, nameof(IndentRatio));
        LayoutGeometry.RequirePositive(MinColumnGap, nameof(MinColumnGap));
        LayoutGeometry.RequireOption(MaxColumnBlocks >= 1, MaxColumnBlocks, nameof(MaxColumnBlocks), "The column block limit must be at least 1.");
    }
}
