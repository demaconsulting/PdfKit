namespace DemaConsulting.PdfKit;

/// <summary>
///     The options of text extraction with <see cref="PdfTextExtractor"/>.
/// </summary>
/// <remarks>
///     An immutable record; <see cref="Default"/> holds the default values, and <see langword="with"/> changes a copy.
///     Thread-safe.
/// </remarks>
public sealed record PdfTextExtractionOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfTextExtractionOptions Default { get; } = new();

    /// <summary>
    ///     Gets a value indicating whether invisible text (rendering mode 3, such as the text layer of a scanned page)
    ///     is extracted; true by default. When false, invisible glyphs give no letters and no text.
    /// </summary>
    public bool IncludeInvisibleText { get; init; } = true;

    /// <summary>
    ///     Gets the text that <see cref="PdfPageText.Text"/> holds for a glyph whose Unicode text is unknown; U+FFFD
    ///     (the replacement character) by default. An empty string drops such glyphs from the text; their letters are
    ///     kept either way, with a null <see cref="PdfLetter.Text"/>. Must not be null (the extractor's constructor
    ///     refuses null).
    /// </summary>
    public string UnmappedCharacter { get; init; } = "\uFFFD";

    /// <summary>
    ///     Gets a value indicating whether <see cref="PdfPageText.Text"/> replaces the glyphs of a marked-content
    ///     sequence that has an <c>/ActualText</c> entry by that replacement text; true by default. Letters always
    ///     keep their own decoded text and report their span (<see cref="PdfLetter.ActualText"/>), whatever this
    ///     value.
    /// </summary>
    public bool ApplyActualText { get; init; } = true;

    /// <summary>
    ///     Gets the largest number of UTF-16 code units of text extracted from one page; 16,000,000 by default. Must
    ///     not be negative (the extractor's constructor refuses a negative value).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Every letter's text (or <see cref="UnmappedCharacter"/> when it has none) and every replacement text
    ///         read from an <c>/ActualText</c> entry counts, whether it ends up in <see cref="PdfPageText.Text"/> or
    ///         only in the letters, so the limit bounds the memory of both. When the next letter or replacement text
    ///         would exceed it, extraction keeps what it has, records no further letters and text, and sets
    ///         <see cref="PdfPageText.IsTruncated"/>.
    ///     </para>
    ///     <para>
    ///         The limit protects against hostile content that repeats long text through a fan-out of forms. The default
    ///         keeps at most about 64 MB of text per page (the letters' text and the plain text), far above real pages,
    ///         which hold some thousands of characters.
    ///     </para>
    /// </remarks>
    public int MaxTextLength { get; init; } = 16_000_000;

    /// <summary>
    ///     Gets the largest number of issues kept in <see cref="PdfPageText.Issues"/>; 1,000 by default. Must not be
    ///     negative (the extractor's constructor refuses a negative value).
    /// </summary>
    /// <remarks>
    ///     Hostile or badly damaged content can produce millions of defects; the limit bounds the memory of the list.
    ///     When it is spent, one issue of kind <see cref="PdfExtractionIssueKind.IssueLimitReached"/> is added and
    ///     later issues are dropped, except issues of kind <see cref="PdfExtractionIssueKind.LimitReached"/>, which
    ///     explain an incomplete result and are always kept. Spending the budget does not set
    ///     <see cref="PdfPageText.IsTruncated"/>: the text is not affected.
    /// </remarks>
    public int MaxIssues { get; init; } = 1_000;

    /// <summary>
    ///     Gets what is done with hidden text (see <see cref="PdfHiddenReason"/>); <see cref="PdfHiddenTextHandling.Include"/>
    ///     by default, which extracts it like any other text, as <c>0.1.0-beta.1</c> did.
    /// </summary>
    /// <remarks>
    ///     <see cref="PdfHiddenTextHandling.Mark"/> adds one <see cref="PdfExtractionIssueKind.HiddenText"/> warning
    ///     per page that has hidden glyphs; <see cref="PdfHiddenTextHandling.Exclude"/> also leaves the hidden letters
    ///     out of <see cref="PdfPageText.Letters"/> and <see cref="PdfPageText.Text"/>. The text length limit
    ///     (<see cref="MaxTextLength"/>) is not charged for text excluded for a reason known when the glyph is read;
    ///     <see cref="PdfHiddenReason.Occluded"/> is known only after the later content ran, so text that a later
    ///     paint covers is charged while the page is read, and a covering paint that follows the stop at the limit is
    ///     never seen. Must be a defined value (the extractor's
    ///     constructor refuses another). Interplay with <see cref="IncludeInvisibleText"/>: glyphs it drops are never
    ///     seen by this option, so are neither counted nor reported.
    /// </remarks>
    public PdfHiddenTextHandling HiddenText { get; init; } = PdfHiddenTextHandling.Include;

    /// <summary>
    ///     Gets the size on the page, in points, below which a glyph is hidden for the reason
    ///     <see cref="PdfHiddenReason.BelowMinimumSize"/>; 1 by default. 0 turns the check off. Must be a number from 0
    ///     up (the extractor's constructor refuses a negative or NaN value).
    /// </summary>
    /// <remarks>
    ///     The size compared is <see cref="PdfLetter.PointSize"/>: the font size scaled by the text and graphics
    ///     transformations, the height of the glyph's em square as the reader sees it. A glyph of size zero is
    ///     <see cref="PdfHiddenReason.ZeroSize"/>, not this reason. Ordinary text is 5 points or more, so the default
    ///     of 1 point catches only text no one can read. Setting the value only changes whether such glyphs are
    ///     flagged; no glyph is dropped by this option
    ///     unless <see cref="HiddenText"/> excludes hidden text.
    /// </remarks>
    public double MinimumVisibleFontSize { get; init; } = 1.0;

    /// <summary>
    ///     Gets the context optional content is evaluated in by <see cref="PdfTextExtractor.Extract(PdfPage, PdfTextExtractionOptions)"/>,
    ///     or null for <see cref="PdfOptionalContentContext.Default"/>. Use <see cref="PdfOptionalContentContext.ForPrint"/>
    ///     to extract the text of the printed page.
    /// </summary>
    /// <remarks>
    ///     Used when the static <c>Extract</c> methods create the interpreter. A caller that runs the page with its own
    ///     interpreter sets <see cref="PdfInterpreterOptions.OptionalContent"/> there instead.
    /// </remarks>
    public PdfOptionalContentContext? OptionalContent { get; init; }

    /// <summary>
    ///     Gets which kinds of annotations have the text of their appearance streams extracted after the page's own
    ///     content; <see cref="PdfAnnotationAppearanceKinds.None"/> by default, which extracts the page's content only,
    ///     as <c>0.1.0-beta.1</c> did. Must contain only defined flags (the extractor's constructor refuses other
    ///     bits).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The text of a filled-in form field, a free text note, or a stamp is drawn by the annotation's appearance
    ///         stream, not by the page's content. With a kind selected, the extractor runs the normal appearance
    ///         (<see cref="PdfAnnotation.GetAppearance(PdfAppearanceKind)"/>) of each annotation of that kind, in the
    ///         order of the page's <c>/Annots</c> array, placed in the annotation's rectangle. The letters are tagged with
    ///         <see cref="PdfLetter.SourceAnnotation"/>, <see cref="PdfLetter.SourceAnnotationIndex"/>, and
    ///         <see cref="PdfLetter.SourceFieldName"/>; each annotation that gave text has an entry in
    ///         <see cref="PdfPageText.AnnotationTexts"/>, and <see cref="PdfPageText.Text"/> holds its text on a line of
    ///         its own after the text of the page.
    ///     </para>
    ///     <para>
    ///         Annotations that a viewer does not show are skipped: those with the <see cref="PdfAnnotationFlag.Hidden"/>
    ///         or <see cref="PdfAnnotationFlag.NoView"/> flag, and those in optional content that is off in
    ///         <see cref="OptionalContent"/>. Annotations without a usable appearance are skipped too, except a widget
    ///         whose form field has a text or choice value (not a password), whose value is then reported with
    ///         <see cref="PdfAnnotationTextSource.FormValue"/>; the same value replaces the appearance when the form
    ///         says its appearances are stale (<see cref="PdfForm.NeedAppearances"/>). One
    ///         <see cref="PdfExtractionIssueKind.AnnotationAppearance"/> issue of severity information counts what was
    ///         skipped. The text length and issue limits (<see cref="MaxTextLength"/>, <see cref="MaxIssues"/>) are
    ///         shared with the page, and at most 10,000 annotations of a page are examined.
    ///     </para>
    /// </remarks>
    public PdfAnnotationAppearanceKinds AnnotationAppearances { get; init; } = PdfAnnotationAppearanceKinds.None;

    /// <summary>
    ///     Gets a value indicating whether <see cref="PdfPageText.Text"/> expands the ligature characters U+FB00 to
    ///     U+FB06 and the Armenian ligatures U+FB13 to U+FB17 into their letters (U+FB01 becomes "fi"); false by default,
    ///     which keeps whatever the fonts map their ligature glyphs to.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Applies to the plain text of the page, replacement texts of <c>/ActualText</c> and the text of annotation
    ///         appearances that follows the page's text included, as <see cref="PdfTextNormalizer.ExpandLigatures"/>
    ///         does. <see cref="PdfPageText.Letters"/> keep the text of their glyphs as the fonts map it (a ligature glyph
    ///         is one letter whose <see cref="PdfLetter.Text"/> may have one character or several), and so do
    ///         <see cref="PdfPageText.AnnotationTexts"/>. The text length limit (<see cref="MaxTextLength"/>) counts the
    ///         text as extracted, before this option is applied. With <see cref="UnicodeNormalization"/> set to
    ///         <see cref="PdfUnicodeNormalization.NFKC"/> the ligatures are expanded whatever this value, together with
    ///         the other compatibility characters.
    ///     </para>
    /// </remarks>
    public bool ExpandLigatures { get; init; }

    /// <summary>
    ///     Gets the Unicode normalization form applied to <see cref="PdfPageText.Text"/>;
    ///     <see cref="PdfUnicodeNormalization.None"/> by default, which keeps the text exactly as extracted. Must be a
    ///     defined value (the extractor's constructor refuses another).
    /// </summary>
    /// <remarks>
    ///     The form is applied after <see cref="ExpandLigatures"/>, to the whole plain text (so a base letter and a
    ///     combining accent that follow each other compose, whichever glyphs drew them); letters, annotation texts, and
    ///     the length limit are not affected (see <see cref="ExpandLigatures"/>). A text that holds an unpaired
    ///     surrogate cannot be normalized and is kept as it is.
    /// </remarks>
    public PdfUnicodeNormalization UnicodeNormalization { get; init; } = PdfUnicodeNormalization.None;
}
