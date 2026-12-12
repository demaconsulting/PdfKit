namespace DemaConsulting.PdfKit;

/// <summary>
///     The text of a page found by <see cref="PdfTextExtractor"/>: the positioned letters and the plain text in
///     content order.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="Text"/> is the simple concatenation of the letters' text in the order the content shows them,
///         forms included where they are drawn: no spaces, line breaks, or reordering are inserted, so text that the
///         content positions as separate words or lines without space characters runs together, and text the content
///         shows out of reading order stays out of order. Grouping letters into words and lines is left to the caller
///         (the positions of <see cref="Letters"/> support it).
///     </para>
///     <para>
///         Immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class PdfPageText
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfPageText"/> class.
    /// </summary>
    /// <param name="letters">The letters in content order.</param>
    /// <param name="text">The plain text in content order.</param>
    /// <param name="isTruncated">Whether the text is incomplete because a limit was reached.</param>
    /// <param name="issues">The problems found while extracting; null for none.</param>
    /// <param name="unmappedGlyphCount">The number of letters without Unicode text that no replacement text covers.</param>
    internal PdfPageText(
        IReadOnlyList<PdfLetter> letters,
        string text,
        bool isTruncated = false,
        IReadOnlyList<PdfExtractionIssue>? issues = null,
        int unmappedGlyphCount = 0)
    {
        Letters = letters is PdfLetter[] array ? Array.AsReadOnly(array) : letters;
        Text = text;
        IsTruncated = isTruncated;
        Issues = issues ?? [];
        UnmappedGlyphCount = unmappedGlyphCount;
    }

    /// <summary>
    ///     Gets the letters in content order.
    /// </summary>
    public IReadOnlyList<PdfLetter> Letters { get; }

    /// <summary>
    ///     Gets the plain text in content order: each letter's text (or
    ///     <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> when unknown), with each replacement-text span
    ///     written once in place of its letters when <see cref="PdfTextExtractionOptions.ApplyActualText"/> is set.
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     Gets a value indicating whether the text is incomplete because a limit was reached: the text length limit
    ///     of extraction (<see cref="PdfTextExtractionOptions.MaxTextLength"/>), or a limit of the interpreter that
    ///     stopped the run (an issue of kind <see cref="PdfContentIssueKind.OperationLimitReached"/>). The letters and
    ///     the text found before the limit are kept.
    /// </summary>
    /// <remarks>
    ///     Whenever this is true, <see cref="Issues"/> holds at least one issue of kind
    ///     <see cref="PdfExtractionIssueKind.LimitReached"/> that names the limit.
    /// </remarks>
    public bool IsTruncated { get; }

    /// <summary>
    ///     Gets the problems found while extracting the page: defects of the content, defects of the fonts, glyphs
    ///     without Unicode text, and limits that cut the extraction short. Empty for a page that extracted cleanly;
    ///     never null.
    /// </summary>
    /// <remarks>
    ///     Issues are in the order they were found, except that the summaries of unmapped glyphs (one per font, kind
    ///     <see cref="PdfExtractionIssueKind.UnmappedGlyphs"/>) follow the others. The list is bounded by
    ///     <see cref="PdfTextExtractionOptions.MaxIssues"/> (limit issues are always kept). Each issue has
    ///     <see cref="PdfExtractionIssue.PageIndex"/> set. Consumers must tolerate kinds they do not know.
    /// </remarks>
    public IReadOnlyList<PdfExtractionIssue> Issues { get; }

    /// <summary>
    ///     Gets the number of letters that have no Unicode text (<see cref="PdfLetter.HasUnicode"/> is false) and
    ///     whose text no applied replacement text supplies.
    /// </summary>
    /// <remarks>
    ///     A glyph inside a marked-content sequence with <c>/ActualText</c> is not counted when
    ///     <see cref="PdfTextExtractionOptions.ApplyActualText"/> is set, because the plain text then holds the
    ///     replacement instead of an <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> placeholder. Only letters
    ///     that were recorded are counted: after a limit truncated the page, glyphs that were not extracted are not.
    ///     A nonzero count means the plain text holds placeholders for text that cannot be read from the file; the
    ///     affected fonts are named by issues of kind <see cref="PdfExtractionIssueKind.UnmappedGlyphs"/>.
    /// </remarks>
    public int UnmappedGlyphCount { get; }

    /// <summary>
    ///     Returns the plain text.
    /// </summary>
    /// <returns><see cref="Text"/>.</returns>
    public override string ToString() => Text;
}
