namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The options of word grouping: how letters are split into text directions, rows, and words.
/// </summary>
/// <remarks>
///     <para>
///         Every distance is a ratio of the font size of the letters compared (their effective point size), never an
///         absolute distance, so the same options work for 6-point footnotes and 72-point titles. The defaults suit
///         ordinary typeset text: a gap wider than a fifth of the font size separates words, unless the row's own gaps
///         show that its letters are spaced more loosely (see <see cref="AdaptiveMinGaps"/>).
///     </para>
///     <para>
///         An immutable record; use a <c>with</c> expression to change a value. Values are checked when the options
///         are used: every ratio must be finite and greater than 0, <see cref="MinWordGapRatio"/> must not exceed
///         <see cref="MaxWordGapRatio"/>, <see cref="DirectionTolerance"/> must be at most 45 degrees, and
///         <see cref="AdaptiveMinGaps"/> must be at least 2. Safe to share between threads.
///     </para>
/// </remarks>
public sealed record PdfWordOptions
{
    /// <summary>
    ///     The largest direction tolerance, in degrees; a wider bucket would merge perpendicular text.
    /// </summary>
    internal const double MaxDirectionTolerance = 45.0;

    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfWordOptions Default { get; } = new();

    /// <summary>
    ///     Gets the width of a text direction bucket in degrees: letters whose baseline directions round to the same
    ///     multiple of this value share words and lines; others never do. Default 1; must be in (0, 45].
    /// </summary>
    public double DirectionTolerance { get; init; } = 1.0;

    /// <summary>
    ///     Gets the largest difference between two letters' baselines, as a ratio of the smaller font size, for them to
    ///     share a row and so a word. Default 0.3, which keeps superscripts and subscripts out of the word they follow.
    /// </summary>
    public double BaselineTolerance { get; init; } = 0.3;

    /// <summary>
    ///     Gets the gap between two letters of a row, as a ratio of the smaller font size, above which they belong to
    ///     different words, when the row's own gaps do not give a threshold. Default 0.2 (a fifth of the font size).
    /// </summary>
    public double WordGapRatio { get; init; } = 0.2;

    /// <summary>
    ///     Gets the number of positive gaps a row must have for its threshold to be derived from its own gaps.
    /// </summary>
    /// <remarks>
    ///     The row's gaps (as ratios of the font size) are split into two clusters with the exact two-means split; when
    ///     the large-gap mean is at least twice the small-gap mean and at least <see cref="MinWordGapRatio"/>, the
    ///     threshold is the midpoint of the two means, lowered to the row's smallest gap across an explicit space when that
    ///     is smaller, and bounded to [<see cref="MinWordGapRatio"/>, <see cref="MaxWordGapRatio"/>]. This keeps loosely tracked words whole and splits tightly set words at
    ///     small gaps. Default 4; must be at least 2.
    /// </remarks>
    public int AdaptiveMinGaps { get; init; } = 4;

    /// <summary>
    ///     Gets the smallest threshold a row's own gaps may give, as a ratio of the font size. Default 0.1.
    /// </summary>
    public double MinWordGapRatio { get; init; } = 0.1;

    /// <summary>
    ///     Gets the largest threshold a row's own gaps may give, as a ratio of the font size. Default 0.6.
    /// </summary>
    public double MaxWordGapRatio { get; init; } = 0.6;

    /// <summary>
    ///     Gets a value indicating whether a letter drawn again with the same text at nearly the same position (a
    ///     simulated bold, or overprinting) contributes its text only once. Duplicates keep their letters in the word.
    ///     Default true.
    /// </summary>
    public bool RemoveDuplicates { get; init; } = true;

    /// <summary>
    ///     Gets the largest distance between a letter and an earlier letter with the same text, as a ratio of the larger
    ///     font size, for the letter to be a duplicate. Default 0.1.
    /// </summary>
    public double DuplicateTolerance { get; init; } = 0.1;

    /// <summary>
    ///     Gets the text written for a letter whose font maps it to no text. Default U+FFFD, the replacement
    ///     character; may be empty, must not be null.
    /// </summary>
    public string UnmappedCharacter { get; init; } = "\uFFFD";

    /// <summary>
    ///     Gets a value indicating whether the replacement text of an <c>/ActualText</c> span is written once, at the
    ///     span's first letter in content order, instead of the span's letters' own text. Default true.
    /// </summary>
    /// <remarks>
    ///     This is the switch of the layout's word text. It is also off when
    ///     <see cref="PdfTextExtractionOptions.ApplyActualText"/> of <see cref="PdfLayoutOptions.Text"/> is false, so a
    ///     caller who turns replacement text off for the extraction gets the letters' own text in the layout too. The
    ///     replacement is part of the word text, so lines, blocks (<see cref="PdfLayoutBlock.Text"/>), and page and
    ///     document text hold it as well.
    /// </remarks>
    public bool ApplyActualText { get; init; } = true;

    /// <summary>
    ///     Checks that every value is usable.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when <see cref="UnmappedCharacter"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is out of its documented range.</exception>
    internal void Validate()
    {
        // Each ratio must be a usable positive number
        LayoutGeometry.RequirePositive(DirectionTolerance, nameof(DirectionTolerance));
        LayoutGeometry.RequirePositive(BaselineTolerance, nameof(BaselineTolerance));
        LayoutGeometry.RequirePositive(WordGapRatio, nameof(WordGapRatio));
        LayoutGeometry.RequirePositive(MinWordGapRatio, nameof(MinWordGapRatio));
        LayoutGeometry.RequirePositive(MaxWordGapRatio, nameof(MaxWordGapRatio));
        LayoutGeometry.RequirePositive(DuplicateTolerance, nameof(DuplicateTolerance));

        // The ranges and counts must be consistent
        LayoutGeometry.RequireOption(
            DirectionTolerance <= MaxDirectionTolerance, DirectionTolerance, nameof(DirectionTolerance), "The direction tolerance must be at most 45 degrees.");
        LayoutGeometry.RequireOption(
            MinWordGapRatio <= MaxWordGapRatio, MinWordGapRatio, nameof(MinWordGapRatio), "The smallest word gap ratio must not exceed the largest.");
        LayoutGeometry.RequireOption(
            AdaptiveMinGaps >= 2, AdaptiveMinGaps, nameof(AdaptiveMinGaps), "At least two gaps are needed to split them into two clusters.");
        ArgumentNullException.ThrowIfNull(UnmappedCharacter);
    }
}
