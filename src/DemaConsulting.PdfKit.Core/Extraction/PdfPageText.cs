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
    /// <param name="tallies">The counts of unmapped and hidden glyphs; the default for none.</param>
    /// <param name="annotationTexts">The text of the annotations, in <c>/Annots</c> order; null for none.</param>
    /// <param name="displayTransform">The page's display transformation, or null when unknown.</param>
    internal PdfPageText(
        IReadOnlyList<PdfLetter> letters,
        string text,
        bool isTruncated = false,
        IReadOnlyList<PdfExtractionIssue>? issues = null,
        GlyphTallies tallies = default,
        IReadOnlyList<PdfAnnotationText>? annotationTexts = null,
        PdfMatrix? displayTransform = null)
    {
        Letters = letters is PdfLetter[] array ? Array.AsReadOnly(array) : letters;
        Text = text;
        IsTruncated = isTruncated;
        Issues = issues ?? [];
        UnmappedGlyphCount = tallies.Unmapped;
        PrivateUseCount = tallies.PrivateUse;
        HiddenGlyphCount = tallies.Hidden;
        HiddenGlyphReasonCounts = tallies.HiddenReasons ?? EmptyReasonCounts;
        AnnotationTexts = annotationTexts ?? [];
        DisplayTransform = displayTransform;
    }

    /// <summary>
    ///     The counts of glyphs that the plain text does not carry as text.
    /// </summary>
    /// <param name="Unmapped">The number of letters without Unicode text that no replacement text covers.</param>
    /// <param name="Hidden">The number of hidden glyphs seen.</param>
    /// <param name="HiddenReasons">The number of hidden glyphs per single reason; null for none.</param>
    /// <param name="PrivateUse">The number of letters whose text is a private use character that no replacement text covers.</param>
    internal readonly record struct GlyphTallies(
        int Unmapped,
        int Hidden,
        IReadOnlyDictionary<PdfHiddenReason, int>? HiddenReasons,
        int PrivateUse = 0);

    /// <summary>
    ///     Gets the display transformation of the page the text comes from, or null when it is not known.
    /// </summary>
    internal PdfMatrix? DisplayTransform { get; }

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
    ///     that gave text follows the page's text on a line of its own (see <see cref="AnnotationTexts"/>). With
    ///     <see cref="PdfTextExtractionOptions.ExpandLigatures"/> or
    ///     <see cref="PdfTextExtractionOptions.UnicodeNormalization"/> set, the whole text is then rewritten as those
    ///     options say; the letters keep their own text.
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
    ///     Gets the number of letters whose text is a private use character (<see cref="PdfLetter.IsPrivateUse"/>) and
    ///     whose text no applied replacement text supplies.
    /// </summary>
    /// <remarks>
    ///     Private use code points (U+E000 to U+F8FF and the supplementary planes) have no standard meaning: the
    ///     plain text holds a character that a reader cannot interpret without the font, much as it holds
    ///     <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> for an unmapped glyph. Symbol fonts commonly map
    ///     bullets and icons to this range. The affected fonts are named by issues of kind
    ///     <see cref="PdfExtractionIssueKind.PrivateUseCharacters"/>. Like <see cref="UnmappedGlyphCount"/>, only
    ///     recorded letters are counted, and a glyph inside a replacement-text span is not counted when
    ///     <see cref="PdfTextExtractionOptions.ApplyActualText"/> is set. Normalization
    ///     (<see cref="PdfTextExtractionOptions.UnicodeNormalization"/>) does not change the count.
    /// </remarks>
    public int PrivateUseCount { get; }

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
    ///     Gets the letters that lie in a region of the page, in content order.
    /// </summary>
    /// <remarks>
    ///     The region is in page space (y upward, crop box and rotation not applied), the same space as
    ///     <see cref="PdfLetter.Quad"/> and the rectangles and <see cref="PdfTextMarkupAnnotation.QuadPoints"/> of
    ///     annotations. A letter is selected by <paramref name="rule"/> (see <see cref="PdfLetter.IsIn(PdfQuadrilateral, PdfOverlapRule)"/>
    ///     and <see cref="PdfOverlapRule"/>); the default selects the letters whose glyph box center is in the region.
    ///     All letters are considered, including those of annotation appearances (<see cref="PdfLetter.SourceAnnotation"/>)
    ///     and hidden ones (<see cref="PdfLetter.IsHidden"/>); filter the result for them when they are not wanted.
    ///     Costs the number of letters.
    /// </remarks>
    /// <param name="region">The region in page space; it may be rotated.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The selected letters; empty when none.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public IReadOnlyList<PdfLetter> GetLettersIn(PdfQuadrilateral region, PdfOverlapRule rule = PdfOverlapRule.Center) =>
        GetLettersIn([region], rule);

    /// <summary>
    ///     Gets the letters that lie in an axis-aligned region of the page, in content order.
    /// </summary>
    /// <param name="region">The region in page space (y upward), for example <see cref="PdfAnnotation.Rectangle"/>.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The selected letters; empty when none.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public IReadOnlyList<PdfLetter> GetLettersIn(PdfRectangle region, PdfOverlapRule rule = PdfOverlapRule.Center) =>
        GetLettersIn([PdfQuadrilateral.FromRectangle(region, PdfMatrix.Identity)], rule);

    /// <summary>
    ///     Gets the letters that lie in an axis-aligned region of the displayed page, in content order.
    /// </summary>
    /// <remarks>
    ///     The region is in display space (origin top-left, y downward, after the crop box and <c>/Rotate</c>, see
    ///     <see cref="PdfPage.DisplayTransform"/>). It is mapped to page space exactly (the display transformation only
    ///     swaps and mirrors axes), so a rotated letter is still tested by its own box.
    /// </remarks>
    /// <param name="region">The region in display space.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The selected letters; empty when none.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page's display transformation is not known.</exception>
    public IReadOnlyList<PdfLetter> GetLettersIn(PdfDisplayRectangle region, PdfOverlapRule rule = PdfOverlapRule.Center)
    {
        var transform = DisplayTransform ?? throw new InvalidOperationException("The page's display transformation is not known.");
        return PdfRegionGeometry.ToPageSpace(transform, region) is { } quadrilateral ? GetLettersIn([quadrilateral], rule) : [];
    }

    /// <summary>
    ///     Gets the letters that lie in at least one of several regions of the page, in content order, each once.
    /// </summary>
    /// <param name="regions">The regions in page space, for example the quadrilaterals of a highlight; must not be null.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The selected letters; empty when none.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="regions"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public IReadOnlyList<PdfLetter> GetLettersIn(IReadOnlyList<PdfQuadrilateral> regions, PdfOverlapRule rule = PdfOverlapRule.Center)
    {
        PdfRegionGeometry.RequireRule(rule);
        var prepared = PdfRegionGeometry.PrepareAll(regions);
        return [.. Letters.Where(letter => PdfRegionGeometry.MatchesAny(letter, prepared, rule))];
    }

    /// <summary>
    ///     Gets the text of the letters that lie in a region of the page.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The text of the letters of <see cref="GetLettersIn(PdfQuadrilateral, PdfOverlapRule)"/> in content order
    ///         (<see cref="PdfLetter.Text"/>, or U+FFFD for a letter without Unicode text), with one space inserted
    ///         where the glyph boxes show a gap wider than a fifth of a point size or a change of line and the text has
    ///         no space. Replacement text, hyphen removal, and reading order are not applied; use
    ///         <c>PdfLayoutPage.GetTextIn</c> of PdfKitLayout for text grouped into words and lines.
    ///     </para>
    /// </remarks>
    /// <param name="region">The region in page space; it may be rotated.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The text; empty when no letter is in the region.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public string GetTextIn(PdfQuadrilateral region, PdfOverlapRule rule = PdfOverlapRule.Center) =>
        PdfRegionGeometry.JoinLetters(GetLettersIn(region, rule), "\uFFFD");

    /// <summary>
    ///     Gets the text of the letters that lie in an axis-aligned region of the page (see
    ///     <see cref="GetTextIn(PdfQuadrilateral, PdfOverlapRule)"/>).
    /// </summary>
    /// <param name="region">The region in page space (y upward).</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The text; empty when no letter is in the region.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public string GetTextIn(PdfRectangle region, PdfOverlapRule rule = PdfOverlapRule.Center) =>
        PdfRegionGeometry.JoinLetters(GetLettersIn(region, rule), "\uFFFD");

    /// <summary>
    ///     Gets the text of the letters that lie in an axis-aligned region of the displayed page (see
    ///     <see cref="GetTextIn(PdfQuadrilateral, PdfOverlapRule)"/>).
    /// </summary>
    /// <param name="region">The region in display space (origin top-left, y downward).</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The text; empty when no letter is in the region.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page's display transformation is not known.</exception>
    public string GetTextIn(PdfDisplayRectangle region, PdfOverlapRule rule = PdfOverlapRule.Center) =>
        PdfRegionGeometry.JoinLetters(GetLettersIn(region, rule), "\uFFFD");

    /// <summary>
    ///     Gets the text of the letters that lie in at least one of several regions of the page (see
    ///     <see cref="GetTextIn(PdfQuadrilateral, PdfOverlapRule)"/>), in content order.
    /// </summary>
    /// <param name="regions">The regions in page space; must not be null.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The text; empty when no letter is in a region.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="regions"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public string GetTextIn(IReadOnlyList<PdfQuadrilateral> regions, PdfOverlapRule rule = PdfOverlapRule.Center) =>
        PdfRegionGeometry.JoinLetters(GetLettersIn(regions, rule), "\uFFFD");

    /// <summary>
    ///     Returns the plain text.
    /// </summary>
    /// <returns><see cref="Text"/>.</returns>
    public override string ToString() => Text;
}
