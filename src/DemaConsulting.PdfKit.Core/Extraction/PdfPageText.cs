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
    /// <param name="hiddenGlyphCount">The number of hidden glyphs seen.</param>
    /// <param name="hiddenGlyphReasonCounts">The number of hidden glyphs per single reason; null for none.</param>
    /// <param name="annotationTexts">The text of the annotations, in <c>/Annots</c> order; null for none.</param>
    internal PdfPageText(
        IReadOnlyList<PdfLetter> letters,
        string text,
        bool isTruncated = false,
        IReadOnlyList<PdfExtractionIssue>? issues = null,
        int unmappedGlyphCount = 0,
        int hiddenGlyphCount = 0,
        IReadOnlyDictionary<PdfHiddenReason, int>? hiddenGlyphReasonCounts = null,
        IReadOnlyList<PdfAnnotationText>? annotationTexts = null)
    {
        Letters = letters is PdfLetter[] array ? Array.AsReadOnly(array) : letters;
        Text = text;
        IsTruncated = isTruncated;
        Issues = issues ?? [];
        UnmappedGlyphCount = unmappedGlyphCount;
        HiddenGlyphCount = hiddenGlyphCount;
        HiddenGlyphReasonCounts = hiddenGlyphReasonCounts ?? EmptyReasonCounts;
        AnnotationTexts = annotationTexts ?? [];
    }

    /// <summary>
    ///     The reason counts of a page without hidden glyphs.
    /// </summary>
    private static readonly IReadOnlyDictionary<PdfHiddenReason, int> EmptyReasonCounts =
        new System.Collections.ObjectModel.ReadOnlyDictionary<PdfHiddenReason, int>(new Dictionary<PdfHiddenReason, int>());

    /// <summary>
    ///     Gets the letters in content order.
    /// </summary>
    public IReadOnlyList<PdfLetter> Letters { get; }

    /// <summary>
    ///     Gets the plain text in content order: each letter's text (or
    ///     <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> when unknown), with each replacement-text span
    ///     written once in place of its letters when <see cref="PdfTextExtractionOptions.ApplyActualText"/> is set. When
    ///     <see cref="PdfTextExtractionOptions.AnnotationAppearances"/> selects annotations, the text of each annotation
    ///     that gave text follows the page's text on a line of its own (see <see cref="AnnotationTexts"/>).
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     Gets a value indicating whether the text is incomplete because a limit was reached: the text length limit
    ///     of extraction (<see cref="PdfTextExtractionOptions.MaxTextLength"/>), a limit of the interpreter that
    ///     stopped the run (an issue of kind <see cref="PdfContentIssueKind.OperationLimitReached"/>), or the number of
    ///     annotations examined for their text. The letters and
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
    ///     <see cref="PdfExtractionIssueKind.UnmappedGlyphs"/>) and the hidden-text summary (kind
    ///     <see cref="PdfExtractionIssueKind.HiddenText"/>, only when <see cref="PdfTextExtractionOptions.HiddenText"/>
    ///     is not <see cref="PdfHiddenTextHandling.Include"/>) follow the others, as does the summary of skipped
    ///     annotations (kind <see cref="PdfExtractionIssueKind.AnnotationAppearance"/>, only when
    ///     <see cref="PdfTextExtractionOptions.AnnotationAppearances"/> selects annotations and some were skipped). The
    ///     list is bounded by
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
    ///     Gets the number of hidden glyphs the extraction saw on the page (see <see cref="PdfHiddenReason"/>), whether
    ///     the letters were kept (<see cref="PdfHiddenTextHandling.Include"/> and <see cref="PdfHiddenTextHandling.Mark"/>)
    ///     or dropped (<see cref="PdfHiddenTextHandling.Exclude"/>).
    /// </summary>
    /// <remarks>
    ///     Glyphs that <see cref="PdfTextExtractionOptions.IncludeInvisibleText"/> set to false dropped before
    ///     anything was counted are not included, and neither are glyphs after a limit truncated the page. A glyph is
    ///     counted once however many reasons apply. A zero count does not prove that all text is visible: the
    ///     <see cref="PdfHiddenReason"/> remarks list what is not detected. Consumers that pass the text to a program
    ///     that must not be misled by hidden text (a language model) should treat a page with a nonzero count as
    ///     untrusted.
    /// </remarks>
    public int HiddenGlyphCount { get; }

    /// <summary>
    ///     Gets the number of hidden glyphs per reason: one entry for each single <see cref="PdfHiddenReason"/> flag
    ///     that applied to at least one glyph (never <see cref="PdfHiddenReason.None"/>). A glyph with several reasons
    ///     is counted once for each, so the counts can add up to more than <see cref="HiddenGlyphCount"/>. Empty when
    ///     no glyph is hidden; never null.
    /// </summary>
    public IReadOnlyDictionary<PdfHiddenReason, int> HiddenGlyphReasonCounts { get; }

    /// <summary>
    ///     Gets the text of the annotations whose appearance streams were extracted
    ///     (<see cref="PdfTextExtractionOptions.AnnotationAppearances"/>), one entry per annotation that gave text, in
    ///     the order of the page's <c>/Annots</c> array. Empty by default and when no annotation gave text; never null.
    /// </summary>
    /// <remarks>
    ///     The letters of an entry whose <see cref="PdfAnnotationText.Source"/> is
    ///     <see cref="PdfAnnotationTextSource.Appearance"/> are in <see cref="Letters"/> after the letters of the page,
    ///     tagged with <see cref="PdfLetter.SourceAnnotation"/>; each such entry's text is on a line of its own after the
    ///     page's text in <see cref="Text"/>. An entry of source <see cref="PdfAnnotationTextSource.FormValue"/> has
    ///     no letters.
    /// </remarks>
    public IReadOnlyList<PdfAnnotationText> AnnotationTexts { get; }

    /// <summary>
    ///     Returns the plain text.
    /// </summary>
    /// <returns><see cref="Text"/>.</returns>
    public override string ToString() => Text;
}
