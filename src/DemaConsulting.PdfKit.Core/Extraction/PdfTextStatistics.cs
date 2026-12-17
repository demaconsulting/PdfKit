namespace DemaConsulting.PdfKit;

/// <summary>
///     The counts of the glyphs that the text of a page, a logical page, a layout page, or a layout document does not
///     carry as plain readable text: glyphs without Unicode text, private use characters, and hidden glyphs.
/// </summary>
/// <remarks>
///     <para>
///         The same statistics describe a page at every level (<see cref="PdfPageText.Statistics"/>,
///         <see cref="PdfLogicalPage.Statistics"/>, <c>PdfLayoutPage.Statistics</c>) and, summed over its pages, a layout
///         document (<c>PdfLayoutDocument.Statistics</c>). Only letters that were recorded are counted: after a limit
///         truncated a page, glyphs that were not extracted are not.
///     </para>
///     <para>
///         <b>Thread safety: immutable.</b> The values are fixed when the statistics are created, and the reason counts
///         are a read-only dictionary. Instances of the page types are created by the library; a consumer may create its
///         own, for example to sum the statistics of several pages.
///     </para>
/// </remarks>
/// <example>
///     Extract a page with normalization, count the glyphs that are not plain readable text, and list the ones to check
///     (private use characters and hidden glyphs are kept and flagged here; <see cref="PdfHiddenTextHandling.Exclude"/>
///     would drop the hidden ones):
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Open("report.pdf");
///     var page = document.Pages[0];
///
///     // Normalization is applied to the plain text and to each letter; ligatures (such as "fi") are expanded to their letters
///     var text = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions
///     {
///         UnicodeNormalization = PdfUnicodeNormalization.NFKC,
///         ExpandLigatures = true,
///         HiddenText = PdfHiddenTextHandling.Mark, // keep the hidden letters, flagged; Exclude drops them from the text
///     });
///     Console.WriteLine(text.Text);
///
///     // How much of the text can be trusted: glyphs with no Unicode text (the text then holds a placeholder), private use
///     // characters (symbol fonts and icons), and hidden glyphs (invisible, clipped, off-page, or in layers that are off)
///     var statistics = text.Statistics;
///     Console.WriteLine($"{statistics.UnmappedGlyphCount} unmapped, {statistics.PrivateUseCount} private use, {statistics.HiddenGlyphCount} hidden");
///     foreach (var (reason, count) in statistics.HiddenGlyphReasonCounts)
///     {
///         Console.WriteLine($"  hidden because {reason}: {count}"); // a glyph hidden for two reasons is counted for each
///     }
///
///     foreach (var letter in text.Letters.Where(letter =&gt; letter.IsHidden || letter.IsPrivateUse || !letter.HasUnicode).Take(3))
///     {
///         Console.WriteLine($"U+{(letter.Text is { Length: &gt; 0 } ? char.ConvertToUtf32(letter.Text, 0) : 0):X4} in {letter.FontName}: hidden {letter.HiddenReasons}");
///     }
///
///     // Every finding has a kind and a stable code, and a warning means the text may be wrong
///     foreach (var issue in text.Issues.Where(issue =&gt; issue.Severity &gt;= PdfIssueSeverity.Warning))
///     {
///         Console.WriteLine($"{issue.Code}: {issue.Message}");
///     }
///     </code>
/// </example>
public sealed record PdfTextStatistics
{
    /// <summary>
    ///     The reason counts of statistics without hidden glyphs.
    /// </summary>
    private static readonly IReadOnlyDictionary<PdfHiddenReasons, int> NoReasons = new Dictionary<PdfHiddenReasons, int>();

    /// <summary>
    ///     The number of unmapped glyphs.
    /// </summary>
    private readonly int _unmappedGlyphCount;

    /// <summary>
    ///     The number of private use glyphs.
    /// </summary>
    private readonly int _privateUseCount;

    /// <summary>
    ///     The number of hidden glyphs.
    /// </summary>
    private readonly int _hiddenGlyphCount;

    /// <summary>
    ///     The number of hidden glyphs per reason.
    /// </summary>
    private readonly IReadOnlyDictionary<PdfHiddenReasons, int> _hiddenGlyphReasonCounts = NoReasons;

    /// <summary>
    ///     Gets statistics that count nothing.
    /// </summary>
    public static PdfTextStatistics Empty { get; } = new();

    /// <summary>
    ///     Gets the number of letters that have no Unicode text (<see cref="PdfLetter.HasUnicode"/> is false) and
    ///     whose text no applied replacement text supplies.
    /// </summary>
    /// <remarks>
    ///     A glyph inside a marked-content sequence with <c>/ActualText</c> is not counted when
    ///     <see cref="PdfTextExtractionOptions.ApplyActualText"/> is set, because the plain text then holds the
    ///     replacement instead of an <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> placeholder. A nonzero
    ///     count means the plain text holds placeholders for text that cannot be read from the file; the affected fonts
    ///     are named by issues of kind <see cref="PdfIssueKind.UnmappedGlyphs"/>.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value that is set is negative.</exception>
    public int UnmappedGlyphCount
    {
        get => _unmappedGlyphCount;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _unmappedGlyphCount = value;
        }
    }

    /// <summary>
    ///     Gets the number of letters whose text is a private use character (<see cref="PdfLetter.IsPrivateUse"/>) and
    ///     whose text no applied replacement text supplies.
    /// </summary>
    /// <remarks>
    ///     Private use code points (U+E000 to U+F8FF and the supplementary planes) have no standard meaning: the
    ///     plain text holds a character that a reader cannot interpret without the font, much as it holds
    ///     <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> for an unmapped glyph. Symbol fonts commonly map
    ///     bullets and icons to this range. The affected fonts are named by issues of kind
    ///     <see cref="PdfIssueKind.PrivateUseCharacters"/>. Like <see cref="UnmappedGlyphCount"/>, a glyph inside a
    ///     replacement-text span is not counted when <see cref="PdfTextExtractionOptions.ApplyActualText"/> is set.
    ///     Normalization (<see cref="PdfTextExtractionOptions.UnicodeNormalization"/>) does not change the count.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value that is set is negative.</exception>
    public int PrivateUseCount
    {
        get => _privateUseCount;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _privateUseCount = value;
        }
    }

    /// <summary>
    ///     Gets the number of hidden glyphs the extraction saw (see <see cref="PdfHiddenReasons"/>), whether the letters
    ///     were kept (<see cref="PdfHiddenTextHandling.Include"/> and <see cref="PdfHiddenTextHandling.Mark"/>) or dropped
    ///     (<see cref="PdfHiddenTextHandling.Exclude"/>).
    /// </summary>
    /// <remarks>
    ///     Glyphs that <see cref="PdfTextExtractionOptions.IncludeInvisibleText"/> set to false dropped before anything
    ///     was counted are not included. A glyph is counted once however many reasons apply. A zero count does not prove
    ///     that all text is visible: the <see cref="PdfHiddenReasons"/> remarks list what is not detected. Consumers that
    ///     pass the text to a program that must not be misled by hidden text (a language model) should treat a page with
    ///     a nonzero count as untrusted.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value that is set is negative.</exception>
    public int HiddenGlyphCount
    {
        get => _hiddenGlyphCount;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _hiddenGlyphCount = value;
        }
    }

    /// <summary>
    ///     Gets the number of hidden glyphs per reason: one entry for each single <see cref="PdfHiddenReasons"/> flag
    ///     that applied to at least one glyph (never <see cref="PdfHiddenReasons.None"/>). A glyph with several reasons
    ///     is counted once for each, so the counts can add up to more than <see cref="HiddenGlyphCount"/>. Empty when
    ///     no glyph is hidden; never null.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when a null value is set.</exception>
    public IReadOnlyDictionary<PdfHiddenReasons, int> HiddenGlyphReasonCounts
    {
        get => _hiddenGlyphReasonCounts;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _hiddenGlyphReasonCounts = value;
        }
    }
}
