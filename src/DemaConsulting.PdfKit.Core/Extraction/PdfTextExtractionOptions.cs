namespace DemaConsulting.PdfKit;

/// <summary>
///     The options of text extraction with <see cref="PdfTextExtractor"/>.
/// </summary>
/// <remarks>
///     An immutable record; <see cref="Default"/> holds the default values, and <see langword="with"/> changes a copy.
///     Thread-safe. Every property is validated when it is set: a value outside its documented range throws from the
///     <c>init</c> accessor (<see cref="ArgumentOutOfRangeException"/>, or <see cref="ArgumentNullException"/> for a null
///     <see cref="UnmappedCharacter"/>).
/// </remarks>
/// <example>
///     Mark the text a reader cannot see, with a stricter contrast and minimum size than the defaults, and list why each
///     hidden letter is hidden:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Open("report.pdf");
///     var options = new PdfTextExtractionOptions
///     {
///         HiddenText = PdfHiddenTextHandling.Mark,
///         MinimumContrast = 1.2,          // also flags 0.95 gray text on white (contrast ratio 1.12)
///         MinimumVisibleFontSize = 3.0,   // also flags text under 3 points high, or squeezed under 3 points wide (Tz)
///     };
///
///     var text = PdfTextExtractor.Extract(document.Pages[0], options);
///     foreach (var letter in text.Letters.Where(letter =&gt; letter.IsHidden))
///     {
///         // For example SameColorAsBackground, LowContrast, BelowMinimumSize, or GlyphDrawsNothing
///         Console.WriteLine($"'{letter.Text}' is hidden: {letter.HiddenReasons}");
///     }
///     </code>
/// </example>
public sealed record PdfTextExtractionOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfTextExtractionOptions Default { get; } = new();

    /// <summary>
    ///     The value of <see cref="UnmappedCharacter"/>.
    /// </summary>
    private string _unmappedCharacter = "\uFFFD";

    /// <summary>
    ///     The value of <see cref="MaxTextLength"/>.
    /// </summary>
    private int _maxTextLength = 16_000_000;

    /// <summary>
    ///     The value of <see cref="MaxIssues"/>.
    /// </summary>
    private int _maxIssues = 1_000;

    /// <summary>
    ///     The value of <see cref="HiddenText"/>.
    /// </summary>
    private PdfHiddenTextHandling _hiddenText = PdfHiddenTextHandling.Include;

    /// <summary>
    ///     The value of <see cref="MinimumVisibleFontSize"/>.
    /// </summary>
    private double _minimumVisibleFontSize = 1.0;

    /// <summary>
    ///     The value of <see cref="MinimumContrast"/>.
    /// </summary>
    private double _minimumContrast = 1.1;

    /// <summary>
    ///     The value of <see cref="AnnotationAppearances"/>.
    /// </summary>
    private PdfAnnotationAppearanceKinds _annotationAppearances = PdfAnnotationAppearanceKinds.None;

    /// <summary>
    ///     The value of <see cref="UnicodeNormalization"/>.
    /// </summary>
    private PdfUnicodeNormalization _unicodeNormalization = PdfUnicodeNormalization.None;

    /// <summary>
    ///     The value of <see cref="ContentKinds"/>.
    /// </summary>
    private PdfContentKinds _contentKinds = PdfContentKinds.All;

    /// <summary>
    ///     Gets a value indicating whether invisible text (rendering mode 3, such as the text layer of a scanned page)
    ///     is extracted; true by default. When false, invisible glyphs give no letters and no text.
    /// </summary>
    public bool IncludeInvisibleText { get; init; } = true;

    /// <summary>
    ///     Gets the text that <see cref="PdfPageText.Text"/> holds for a glyph whose Unicode text is unknown; U+FFFD
    ///     (the replacement character) by default. An empty string drops such glyphs from the text; their letters are
    ///     kept either way, with a null <see cref="PdfLetter.Text"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when set to null.</exception>
    public string UnmappedCharacter
    {
        get => _unmappedCharacter;
        init => _unmappedCharacter = value ?? throw new ArgumentNullException(nameof(value), "The unmapped character text must not be null.");
    }

    /// <summary>
    ///     Gets a value indicating whether <see cref="PdfPageText.Text"/> replaces the glyphs of a marked-content
    ///     sequence that has an <c>/ActualText</c> entry by that replacement text; true by default. Letters always
    ///     keep their own decoded text and report their span (<see cref="PdfLetter.ActualText"/>), whatever this
    ///     value.
    /// </summary>
    public bool ApplyActualText { get; init; } = true;

    /// <summary>
    ///     Gets the largest number of UTF-16 code units of text extracted from one page; 16,000,000 by default. Must
    ///     not be negative.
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
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set to a negative value.</exception>
    public int MaxTextLength
    {
        get => _maxTextLength;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _maxTextLength = value;
        }
    }

    /// <summary>
    ///     Gets the largest number of issues kept in <see cref="PdfPageText.Issues"/>; 1,000 by default. Must not be
    ///     negative.
    /// </summary>
    /// <remarks>
    ///     Hostile or badly damaged content can produce millions of defects; the limit bounds the memory of the list.
    ///     When it is spent, one issue of kind <see cref="PdfIssueKind.IssueLimitReached"/> is added and
    ///     later issues are dropped, except issues of kind <see cref="PdfIssueKind.LimitReached"/>, which
    ///     explain an incomplete result and are always kept. Spending the budget does not set
    ///     <see cref="PdfPageText.IsTruncated"/>: the text is not affected.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set to a negative value.</exception>
    public int MaxIssues
    {
        get => _maxIssues;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _maxIssues = value;
        }
    }

    /// <summary>
    ///     Gets what is done with hidden text: text with a definite reason (see <see cref="PdfHiddenReasons.Definite"/>);
    ///     <see cref="PdfHiddenTextHandling.Include"/>
    ///     by default, which extracts it like any other text.
    /// </summary>
    /// <remarks>
    ///     Text whose visibility is only undetermined (<see cref="PdfHiddenReasons.Undetermined"/>: a soft mask, a blend
    ///     mode that cannot be evaluated, white or black text over an unknown backdrop) is never excluded or reported as
    ///     an issue by this option: it is kept and flagged (<see cref="PdfLetter.IsVisibilityUndetermined"/>,
    ///     <see cref="PdfTextStatistics.UndeterminedGlyphCount"/>).
    ///     <see cref="PdfHiddenTextHandling.Mark"/> adds one <see cref="PdfIssueKind.HiddenText"/> warning
    ///     per page that has hidden glyphs; <see cref="PdfHiddenTextHandling.Exclude"/> also leaves the hidden letters
    ///     out of <see cref="PdfPageText.Letters"/> and <see cref="PdfPageText.Text"/>. The text length limit
    ///     (<see cref="MaxTextLength"/>) is not charged for text excluded for a reason known when the glyph is read;
    ///     <see cref="PdfHiddenReasons.Occluded"/> is known only after the later content ran, so text that a later
    ///     paint covers is charged while the page is read, and a covering paint that follows the stop at the limit is
    ///     never seen. Must be a defined value. Interplay with <see cref="IncludeInvisibleText"/>: glyphs it drops are never
    ///     seen by this option, so are neither counted nor reported.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set to a value that is not defined.</exception>
    public PdfHiddenTextHandling HiddenText
    {
        get => _hiddenText;
        init
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The hidden text handling is not a defined value.");
            }

            _hiddenText = value;
        }
    }

    /// <summary>
    ///     Gets the size on the page, in points, below which a glyph is hidden for the reason
    ///     <see cref="PdfHiddenReasons.BelowMinimumSize"/>; 1 by default. 0 turns the check off. Must be a number from 0
    ///     up.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The measure is the glyph as rendered, from its full text rendering matrix (the font size, the horizontal
    ///         scaling <c>Tz</c>, and the rise, the text matrix, and the current transformation matrix): the
    ///         <b>vertical em size</b> is <see cref="PdfLetter.PointSize"/>, the length of the matrix's vertical unit
    ///         vector (the height of the glyph's em square as the reader sees it, whatever the rotation), and the
    ///         <b>horizontal em size</b> is the length of its horizontal unit vector (the font size times <c>Tz</c> as a
    ///         fraction of 100, times the horizontal scale of the text matrix and the transformation). The reason
    ///         applies when the vertical size is above zero and the smaller of the two sizes is below this value, so
    ///         12-point text at <c>10 Tz</c> (1.2 points) or <c>20 Tz</c> (2.4 points) is flagged with a minimum of 3,
    ///         while the same text at <c>30 Tz</c> or <c>100 Tz</c> is not. The glyph's own advance width is not used,
    ///         so a condensed font at an ordinary size is not flagged. Character spacing (<c>Tc</c>) and word spacing
    ///         (<c>Tw</c>) move glyphs apart but do not change their size and do not count. A glyph of size zero is
    ///         <see cref="PdfHiddenReasons.ZeroSize"/>, not this reason. Ordinary text is 5 points or more, so the
    ///         default of 1 point catches only text no one can read. Setting the value only changes whether such
    ///         glyphs are flagged; no glyph is dropped by this option unless <see cref="HiddenText"/> excludes hidden
    ///         text.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set to NaN, an infinity, or a negative value.</exception>
    public double MinimumVisibleFontSize
    {
        get => _minimumVisibleFontSize;
        init
        {
            if (!double.IsFinite(value) || value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The minimum visible font size must be a finite number from 0 up.");
            }

            _minimumVisibleFontSize = value;
        }
    }

    /// <summary>
    ///     Gets the WCAG 2.x contrast ratio between the color of a glyph and the color behind it below which the glyph
    ///     is hidden for the reason <see cref="PdfHiddenReasons.LowContrast"/>; 1.1 by default. 1 turns the check off.
    ///     Must be a number from 1 to 21.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The ratio is <c>(L1 + 0.05) / (L2 + 0.05)</c> of the relative luminances of the two sRGB colors (the
    ///         lighter over the darker), 1 for equal colors and 21 for black on white. It is compared only when the
    ///         background is known and the colors can be converted, under the same rules as
    ///         <see cref="PdfHiddenReasons.SameColorAsBackground"/>, and it is not checked for a glyph that already
    ///         has that reason. A glyph over a backdrop that is not known is not checked (white or black text there is
    ///         reported as <see cref="PdfHiddenReasons.BackdropUnknown"/>). The default of 1.1 is deliberately close to 1: it flags a gray of 0.96 or lighter on
    ///         white (ratio up to about 1.09) but not light gray watermark-like text such as 0.85 gray (ratio about
    ///         1.4), which a reader can see, so ordinary documents are not touched; the WCAG minimum for readable
    ///         text, 3 or 4.5, would flag many legitimate pages. Raise it to catch fainter-but-visible text.
    ///     </para>
    ///     <para>
    ///         Reasons are only reported, no glyph is dropped by this option unless <see cref="HiddenText"/> excludes
    ///         hidden text.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set to NaN or a value outside 1 to 21.</exception>
    public double MinimumContrast
    {
        get => _minimumContrast;
        init
        {
            if (double.IsNaN(value) || value < 1 || value > 21)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The minimum contrast must be a number from 1 to 21.");
            }

            _minimumContrast = value;
        }
    }

    /// <summary>
    ///     Gets the context optional content is evaluated in by <see cref="PdfTextExtractor.Extract(PdfPage, PdfTextExtractionOptions, CancellationToken)"/>,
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
    ///     content; <see cref="PdfAnnotationAppearanceKinds.None"/> by default, which extracts the page's content only.
    ///     Must contain only defined flags.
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
    ///         Annotations that a viewer does not show are skipped: those with the <see cref="PdfAnnotationFlags.Hidden"/>
    ///         or <see cref="PdfAnnotationFlags.NoView"/> flag, and those in optional content that is off in
    ///         <see cref="OptionalContent"/>. Annotations without a usable appearance are skipped too, except a widget
    ///         whose form field has a text or choice value (not a password), whose value is then reported with
    ///         <see cref="PdfAnnotationTextSource.FormValue"/>; the same value replaces the appearance when the form
    ///         says its appearances are stale (<see cref="PdfForm.NeedAppearances"/>). One
    ///         <see cref="PdfIssueKind.AnnotationAppearance"/> issue of severity information counts what was
    ///         skipped. The text length and issue limits (<see cref="MaxTextLength"/>, <see cref="MaxIssues"/>) are
    ///         shared with the page, and at most 10,000 annotations of a page are examined.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set to a value with an undefined flag.</exception>
    public PdfAnnotationAppearanceKinds AnnotationAppearances
    {
        get => _annotationAppearances;
        init
        {
            if ((value & ~PdfAnnotationAppearanceKinds.All) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The annotation appearance kinds contain an undefined flag.");
            }

            _annotationAppearances = value;
        }
    }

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
    ///     defined value.
    /// </summary>
    /// <remarks>
    ///     The form is applied after <see cref="ExpandLigatures"/>, to the whole plain text (so a base letter and a
    ///     combining accent that follow each other compose, whichever glyphs drew them); letters, annotation texts, and
    ///     the length limit are not affected (see <see cref="ExpandLigatures"/>). A text that holds an unpaired
    ///     surrogate cannot be normalized and is kept as it is.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set to a value that is not defined.</exception>
    public PdfUnicodeNormalization UnicodeNormalization
    {
        get => _unicodeNormalization;
        init
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The Unicode normalization form is not a defined value.");
            }

            _unicodeNormalization = value;
        }
    }

    /// <summary>
    ///     Gets the kinds of content that are extracted: body text and the kinds of artifacts such as running headers,
    ///     footers, and watermarks (<see cref="PdfContentKinds"/>); <see cref="PdfContentKinds.All"/> by default, which
    ///     extracts all text of the page. Must be a non-empty combination of defined flags.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The kind of each glyph comes from the innermost <c>/Artifact</c> marked-content sequence that encloses it
    ///         (<see cref="PdfLetter.ContentKind"/>). A letter of a kind that is not chosen is dropped, as excluded hidden
    ///         text is (<see cref="HiddenText"/>): it is not in <see cref="PdfPageText.Letters"/> or
    ///         <see cref="PdfPageText.Text"/>, is not charged against <see cref="MaxTextLength"/>, is not counted in
    ///         <see cref="PdfPageText.Statistics"/>, and gives no issue; the replacement text of an <c>/ActualText</c>
    ///         sequence that is dropped with it is not applied. Choose <see cref="PdfContentKinds.Body"/> for the text
    ///         without headers, footers, and watermarks, for example as input for search or a language model.
    ///     </para>
    ///     <para>
    ///         A file that marks no artifacts (an untagged file) has only body letters: <see cref="PdfContentKinds.Body"/>
    ///         then gives the same result as the default, and choosing an artifact kind gives no text. To extract the
    ///         header or footer of such a file by position, use the region overloads of
    ///         <see cref="PdfPageText.GetTextIn(PdfDisplayRectangle, PdfOverlapRule)"/>, or the header and footer
    ///         detection of the PdfKitLayout package.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when set to <see cref="PdfContentKinds.None"/> or to a value with an undefined flag.
    /// </exception>
    public PdfContentKinds ContentKinds
    {
        get => _contentKinds;
        init
        {
            if (value == PdfContentKinds.None || (value & ~PdfContentKinds.All) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The content kinds must be a non-empty combination of defined flags.");
            }

            _contentKinds = value;
        }
    }
}
