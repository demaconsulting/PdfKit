namespace DemaConsulting.PdfKit;

/// <summary>
///     The counts of the glyphs that the text of a page, a logical page, a layout page, or a layout document does not
///     carry as plain readable text: glyphs without Unicode text, private use characters, hidden glyphs, and glyphs
///     whose visibility is undetermined.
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
///     // Glyphs PdfKit cannot judge from the content alone (a soft mask, an unknown backdrop): render the page to check
///     if (statistics.UndeterminedGlyphCount &gt; 0)
///     {
///         Console.WriteLine($"{statistics.UndeterminedGlyphCount} undetermined: render the page to check");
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
/// <example>
///     Produce a nonzero <see cref="PrivateUseCount"/>: a font whose ToUnicode map sends the code <c>B</c> to the private
///     use character U+E000, as symbol and icon fonts do. One <c>B</c> is drawn plainly and one inside an
///     <c>/ActualText</c> span; the replacement text is applied by default, so only the plain one counts, and the count
///     is 2 when <see cref="PdfTextExtractionOptions.ApplyActualText"/> is false:
///     <code language="csharp">
///     using System.Text;
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Objects;
///
///     using var document = PdfDocument.Create();
///     var page = document.AddPage(PdfPageSize.Letter);
///
///     // Helvetica with a ToUnicode map that gives the code B the private use character U+E000
///     const string Map = "/CIDInit /ProcSet findresource begin 12 dict begin begincmap " +
///         "1 begincodespacerange &lt;00&gt; &lt;FF&gt; endcodespacerange " +
///         "1 beginbfrange &lt;61&gt; &lt;7A&gt; &lt;0061&gt; endbfrange " +
///         "2 beginbfchar &lt;20&gt; &lt;0020&gt; &lt;42&gt; &lt;E000&gt; endbfchar endcmap end end";
///     var toUnicode = new PdfStream(new PdfDictionary(), Encoding.ASCII.GetBytes(Map));
///     var font = new PdfDictionary();
///     font.Add("Type", PdfName.Of("Font"));
///     font.Add("Subtype", PdfName.Of("Type1"));
///     font.Add("BaseFont", PdfName.Of("Helvetica"));
///     font.Add("ToUnicode", document.AddObject(toUnicode));
///     var fonts = new PdfDictionary();
///     fonts.Add("Symbols", document.AddObject(font));
///     page.Resources.Add("Font", fonts);
///
///     // The first B is drawn plainly; the second is inside a marked-content sequence whose /ActualText stands for it
///     page.AppendContent(Encoding.ASCII.GetBytes(
///         "BT /Symbols 12 Tf 72 700 Td (B item) Tj ET\n" +
///         "/Span &lt;&lt; /ActualText (*) &gt;&gt; BDC BT /Symbols 12 Tf 72 680 Td (B) Tj ET EMC\n"));
///
///     var applied = PdfTextExtractor.Extract(document.Pages[0]);
///     var raw = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { ApplyActualText = false });
///     Console.WriteLine($"applied: {applied.Statistics.PrivateUseCount} private use");
///     Console.WriteLine($"not applied: {raw.Statistics.PrivateUseCount} private use");
///     foreach (var letter in applied.Letters.Where(letter =&gt; letter.IsPrivateUse))
///     {
///         Console.WriteLine($"U+{(int)letter.Text![0]:X4} in {letter.FontName}");
///     }
///
///     // Prints:
///     //   applied: 1 private use
///     //   not applied: 2 private use
///     //   U+E000 in Helvetica
///     //   U+E000 in Helvetica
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
    ///     The number of glyphs with undetermined visibility.
    /// </summary>
    private readonly int _undeterminedGlyphCount;

    /// <summary>
    ///     The number of glyphs with undetermined visibility per reason.
    /// </summary>
    private readonly IReadOnlyDictionary<PdfHiddenReasons, int> _undeterminedGlyphReasonCounts = NoReasons;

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
    ///     replacement-text span is not counted when <see cref="PdfTextExtractionOptions.ApplyActualText"/> is set (the
    ///     default): the text then holds the replacement, which is not private use, and the glyph's own character is
    ///     not in the text. With <see cref="PdfTextExtractionOptions.ApplyActualText"/> false the span's letters keep their
    ///     own text and are counted. A letter counts when its text is a private use character, however the font gives it
    ///     (a ToUnicode map, or the encoding of the font). Standard fonts drawn by
    ///     <c>PdfContentBuilder.ShowText</c> map only to ordinary characters, so a document written only with them
    ///     has a count of zero (see the second example of <see cref="PdfTextStatistics"/> for one that has not).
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
    ///     Gets the number of hidden glyphs the extraction saw: glyphs with a definite reason (see
    ///     <see cref="PdfHiddenReasons.Definite"/>), whether the letters
    ///     were kept (<see cref="PdfHiddenTextHandling.Include"/> and <see cref="PdfHiddenTextHandling.Mark"/>) or dropped
    ///     (<see cref="PdfHiddenTextHandling.Exclude"/>).
    /// </summary>
    /// <remarks>
    ///     Glyphs that <see cref="PdfTextExtractionOptions.IncludeInvisibleText"/> set to false dropped before anything
    ///     was counted are not included. A glyph is counted once however many reasons apply, and a glyph with a
    ///     definite and an undetermined reason is counted here only, not in <see cref="UndeterminedGlyphCount"/>. A
    ///     zero count does not prove that all text is visible: check <see cref="UndeterminedGlyphCount"/> too, and the
    ///     <see cref="PdfHiddenReasons"/> remarks list what is not detected. Consumers that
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
    ///     that applied to at least one hidden glyph (never <see cref="PdfHiddenReasons.None"/>). The flags of a hidden
    ///     glyph include its undetermined ones, if it has any. A glyph with several reasons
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

    /// <summary>
    ///     Gets the number of glyphs whose visibility is undetermined: no definite reason applies and at least one
    ///     undetermined reason does (see <see cref="PdfHiddenReasons.Undetermined"/>). This is the page-level signal
    ///     for a consumer that can render: undetermined means PdfKit cannot decide from the content alone; render the
    ///     page to check.
    /// </summary>
    /// <remarks>
    ///     The glyphs are kept in the text whatever <see cref="PdfTextExtractionOptions.HiddenText"/> says. A glyph is
    ///     counted in <see cref="HiddenGlyphCount"/> or here, never in both. A zero count means the content gave no
    ///     reason to doubt the visibility of the text it checks, not that every glyph is visible.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value that is set is negative.</exception>
    public int UndeterminedGlyphCount
    {
        get => _undeterminedGlyphCount;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _undeterminedGlyphCount = value;
        }
    }

    /// <summary>
    ///     Gets the number of glyphs with undetermined visibility per reason: one entry for each single undetermined
    ///     <see cref="PdfHiddenReasons"/> flag (<see cref="PdfHiddenReasons.SoftMasked"/>,
    ///     <see cref="PdfHiddenReasons.BlendModeUnevaluated"/>, <see cref="PdfHiddenReasons.BackdropUnknown"/>) that
    ///     applied to at least one of the glyphs counted in <see cref="UndeterminedGlyphCount"/>. A glyph with several
    ///     reasons is counted once for each. Empty when no glyph is undetermined; never null.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when a null value is set.</exception>
    public IReadOnlyDictionary<PdfHiddenReasons, int> UndeterminedGlyphReasonCounts
    {
        get => _undeterminedGlyphReasonCounts;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _undeterminedGlyphReasonCounts = value;
        }
    }
}
