using System.Collections.Frozen;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The options of block text: how the lines of a <see cref="PdfLayoutBlock"/> are joined and cleaned.
/// </summary>
/// <remarks>
///     <para>
///         An immutable record; use a <c>with</c> expression to change a value. Safe to share between threads.
///     </para>
///     <para>
///         <b>Precedence.</b> The clean-up values <see cref="ExpandLigatures"/>, <see cref="UnicodeNormalization"/>, and
///         <see cref="UnmappedCharacter"/> are null by default, which means "as the layout says": the value of the same name in
///         <see cref="PdfLayoutOptions.Text"/> (<see cref="PdfTextExtractionOptions.ExpandLigatures"/>,
///         <see cref="PdfTextExtractionOptions.UnicodeNormalization"/>, and
///         <see cref="PdfTextExtractionOptions.UnmappedCharacter"/>) of the analysis that produced the block. A value set here
///         wins over the layout's, per property. A block that is not part of an analysis result has no layout and uses the
///         built-in defaults (no ligature expansion, no normalization, U+FFFD for an unmapped glyph).
///     </para>
/// </remarks>
/// <example>
///     Read the paragraphs of a document as flowing, searchable text: de-hyphenated without damaging compounds, visible text
///     only, and without the replacement character of unmapped glyphs.
///     <code>
///     using var document = PdfDocument.Open("report.pdf");
///     var layout = PdfLayoutAnalyzer.Analyze(document);
///     var options = new PdfBlockTextOptions
///     {
///         LineBreaks = false,
///         Dehyphenate = true,
///         ExcludeHiddenText = true,
///         UnmappedCharacter = string.Empty,
///         CompoundPrefixes = [.. PdfBlockTextOptions.Default.CompoundPrefixes, "ex"],
///     };
///     Console.WriteLine(layout.GetText(options));
///     </code>
/// </example>
public sealed record PdfBlockTextOptions
{
    /// <summary>
    ///     The words that form a compound with a hyphen by default: a hyphen after one of them at a line end is kept
    ///     when the document gives no other evidence (see <see cref="Dehyphenate"/>).
    /// </summary>
    private static readonly string[] DefaultCompoundPrefixes =
    [
        "self", "well", "non", "all", "half", "cross", "multi", "semi", "anti", "quasi", "pseudo", "vice",
    ];

    /// <summary>
    ///     The default compound prefixes as a set.
    /// </summary>
    private static readonly FrozenSet<string> DefaultCompoundPrefixSet = DefaultCompoundPrefixes.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     The value of <see cref="CompoundPrefixes"/>.
    /// </summary>
    private IReadOnlyList<string> _compoundPrefixes = Array.AsReadOnly(DefaultCompoundPrefixes);

    /// <summary>
    ///     The words of <see cref="CompoundPrefixes"/>, for a case-insensitive lookup.
    /// </summary>
    private FrozenSet<string> _compoundPrefixSet = DefaultCompoundPrefixSet;

    /// <summary>
    ///     Gets the default options: line breaks kept, no de-hyphenation, and the clean-up of the layout.
    /// </summary>
    public static PdfBlockTextOptions Default { get; } = new();

    /// <summary>
    ///     Gets a value indicating whether the lines are joined with line feeds (U+000A), each line as drawn. Default
    ///     true. When false the lines are joined into one paragraph: with one space, or without one across a soft
    ///     hyphen or a hyphenated word break (see <see cref="PdfLayoutBlock.GetText"/>).
    /// </summary>
    public bool LineBreaks { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether, when the lines are joined into one paragraph, the hyphen of a word that the
    ///     typesetter broke at a line end is removed; the hyphen of a compound word is kept. Default false. Has no effect
    ///     while <see cref="LineBreaks"/> is true.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Only a hyphen (U+002D, U+2010, or U+2011) after a letter, followed by a line that starts with a lowercase
    ///         letter, is a candidate; a hyphen next to a digit is a range, code, or identifier and is never removed. For
    ///         a candidate the decision is made in this order, without knowing the language:
    ///     </para>
    ///     <list type="number">
    ///         <item><description>
    ///             <b>The document's own words.</b> When the analysis result holds the joined form ("understanding")
    ///             or the hyphenated form ("well-known") of the broken word unbroken elsewhere in its pages (compared
    ///             by letters, ignoring case), the more frequent form wins and a tie keeps the hyphen. A block that is
    ///             not part of an analysis result has no such evidence.
    ///         </description></item>
    ///         <item><description>
    ///             <b>Compound shape.</b> Without evidence the hyphen is kept when the line end already has a hyphen of
    ///             its own ("state-of-the-" and "art"), when the next line goes on with a hyphenated segment ("state-"
    ///             and "of-the-art"), or when the word before the hyphen is one of <see cref="CompoundPrefixes"/>.
    ///         </description></item>
    ///         <item><description>Otherwise the hyphen is removed ("under-" and "standing" give "understanding").</description></item>
    ///     </list>
    ///     <para>
    ///         The heuristic cannot know every compound: a word that is not in <see cref="CompoundPrefixes"/> and does
    ///         not occur elsewhere in the document is joined, and a typesetter break after a compound prefix
    ///         ("non-" and "sense") keeps its hyphen.
    ///     </para>
    /// </remarks>
    public bool Dehyphenate { get; init; }

    /// <summary>
    ///     Gets the words that are taken for the first part of a compound when a line ends with one of them and a hyphen
    ///     and the document gives no evidence (see <see cref="Dehyphenate"/>). The default is "self", "well", "non",
    ///     "all", "half", "cross", "multi", "semi", "anti", "quasi", "pseudo", and "vice"; an empty list switches the
    ///     rule off.
    /// </summary>
    /// <remarks>
    ///     The words are compared with the letters before the hyphen, ignoring case, without a hyphen of their own. The
    ///     default holds only words that rarely start an ordinary word split by a typesetter: a prefix such as "pre",
    ///     "co", "ex", "re", "over", "under", or "inter" is left out because it is also the first syllable of many words
    ///     ("pre-" and "sent" break "present"), so the hyphen after it is removed unless the document shows the compound.
    ///     Add such words when your documents spell them with a hyphen. Costs one lookup per line end; the list is
    ///     copied when it is set.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when set to null or to a list that holds null.</exception>
    public IReadOnlyList<string> CompoundPrefixes
    {
        get => _compoundPrefixes;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            string[] copy = [.. value];
            if (copy.Any(prefix => prefix is null))
            {
                throw new ArgumentNullException(nameof(value), "A compound prefix is null.");
            }

            _compoundPrefixes = Array.AsReadOnly(copy);
            _compoundPrefixSet = copy.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    ///     Gets a value indicating whether the text of the letters a reader cannot see for a definite reason (see
    ///     <see cref="PdfLetter.IsHidden"/>, for example white text on a white page) is left out, whatever
    ///     <see cref="PdfTextExtractionOptions.HiddenText"/> the analysis used. Default false.
    /// </summary>
    /// <remarks>
    ///     Letters whose visibility is only undetermined (<see cref="PdfLetter.IsVisibilityUndetermined"/>) are kept:
    ///     undetermined means PdfKit cannot decide from the content alone; render the page to check.
    ///     A word whose letters are all hidden gives no text; a hidden letter inside a word that also has visible
    ///     letters is dropped and the visible letters are kept. A line that has no visible text is skipped. With
    ///     <see cref="PdfHiddenTextHandling.Exclude"/> the hidden letters are not in the layout at all, so this value
    ///     changes nothing. The replacement text of an <c>/ActualText</c> span is dropped when the letter that writes it
    ///     (the first of the span) is hidden.
    /// </remarks>
    public bool ExcludeHiddenText { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the ligature characters U+FB00 to U+FB06 and U+FB13 to U+FB17 in the text are
    ///     expanded into their letters ("fi", "ffl", ...), as <see cref="PdfTextNormalizer.ExpandLigatures"/> does; null
    ///     (the default) follows <see cref="PdfTextExtractionOptions.ExpandLigatures"/> of <see cref="PdfLayoutOptions.Text"/>,
    ///     which is false unless set, and keeps the text exactly as the fonts map the glyphs.
    /// </summary>
    /// <remarks>
    ///     Applied by <see cref="PdfLayoutBlock.GetText"/> (and so by the page and document text) to the joined text of
    ///     the block, after the lines are joined and hyphens are removed, and by <see cref="PdfLayoutWord.GetText"/> to
    ///     the text of a word. <see cref="PdfLayoutWord.Text"/>, <see cref="PdfLayoutLine.Text"/>, and the letters keep the
    ///     text of their glyphs.
    /// </remarks>
    public bool? ExpandLigatures { get; init; }

    /// <summary>
    ///     Gets the Unicode normalization form applied to the joined text of a block (after
    ///     <see cref="ExpandLigatures"/>); null (the default) follows <see cref="PdfTextExtractionOptions.UnicodeNormalization"/>
    ///     of <see cref="PdfLayoutOptions.Text"/>, which is <see cref="PdfUnicodeNormalization.None"/> unless set. Must be a
    ///     defined value.
    /// </summary>
    /// <remarks>
    ///     <see cref="PdfUnicodeNormalization.NFKC"/> also expands the ligatures and turns the other compatibility
    ///     characters (full-width and presentation forms, superscripts, fractions) into ordinary ones; use it for search
    ///     and for text a language model reads. Using an undefined value makes <see cref="PdfLayoutBlock.GetText"/> throw
    ///     <see cref="ArgumentOutOfRangeException"/>.
    /// </remarks>
    public PdfUnicodeNormalization? UnicodeNormalization { get; init; }

    /// <summary>
    ///     Gets the text that stands for a glyph whose Unicode text is unknown (see
    ///     <see cref="PdfLetter.HasUnicode"/>): an empty string drops it, any other string replaces it; null (the
    ///     default) keeps what the layout analysis put there, <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> of
    ///     <see cref="PdfLayoutOptions.Text"/>, which is U+FFFD (the replacement character) unless set.
    /// </summary>
    /// <remarks>
    ///     The same concept as <see cref="PdfTextExtractionOptions.UnmappedCharacter"/>, which fixes the text when the
    ///     layout is built; setting it here changes it when the text is read, for one block, page, or word, with no new
    ///     analysis. The letters of the glyphs are kept either way.
    /// </remarks>
    public string? UnmappedCharacter { get; init; }

    /// <summary>
    ///     Decides whether a word is one of the <see cref="CompoundPrefixes"/>.
    /// </summary>
    /// <param name="word">The letters before a hyphen.</param>
    /// <returns>True when the word is in the list, ignoring case.</returns>
    internal bool IsCompoundPrefix(string word) => _compoundPrefixSet.Contains(word);
}
