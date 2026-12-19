using System.Text;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A word: letters of one text direction and row with no word gap between them, with its text, bounds, and font.
/// </summary>
/// <remarks>
///     <para>
///         Words are the first level of layout analysis; lines are made of words and blocks of lines. A word's
///         <see cref="Letters"/> hold every letter attributed to it, including the explicit spaces that follow it,
///         combining marks drawn over its letters, and duplicate letters of a simulated bold, so every analyzed letter
///         is in exactly one word. Its <see cref="Text"/> holds only the visible text: spaces and duplicates add
///         nothing, an unmapped letter adds the unmapped-character text, a ligature adds all its characters, and an
///         <c>/ActualText</c> span adds its replacement once (see <see cref="PdfWordOptions"/>). A word whose letters
///         add no text (only spaces, or the later letters of a replacement span) has an empty text.
///     </para>
///     <para>
///         Bounds and font values are computed from the visible letters, so a trailing space does not widen the word.
///         Instances are immutable to callers and safe to share between threads; only layout analysis sets
///         <see cref="BaselineShift"/>, once, while it builds the lines of a page.
///     </para>
/// </remarks>
public sealed class PdfLayoutWord
{
    /// <summary>
    ///     The text of each glyph, for a word that holds a hidden or an unmapped glyph; null for any other word, whose
    ///     text no word text rule can change.
    /// </summary>
    private readonly IReadOnlyList<WordTextPart>? _parts;

    /// <summary>
    ///     The analysis result the word belongs to, set once when the result is built; null for a word that is not part
    ///     of a result.
    /// </summary>
    private LayoutTextContext? _context;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutWord"/> class.
    /// </summary>
    /// <param name="glyphs">The glyphs of the word in the order their text is written, spaces included; must not be empty.</param>
    /// <param name="text">The text of the word.</param>
    /// <param name="parts">The text of each glyph when the word holds a hidden or an unmapped glyph, so that its text can be read with other rules; null otherwise.</param>
    internal PdfLayoutWord(IReadOnlyList<LayoutGlyph> glyphs, string text, IReadOnlyList<WordTextPart>? parts = null)
    {
        Glyphs = glyphs;
        Text = text;
        _parts = parts;
        Frame = glyphs[0].Frame;
        Letters = [.. glyphs.Where(glyph => glyph.Letter is not null).Select(glyph => glyph.Letter!)];
        ContentIndex = glyphs.Min(glyph => glyph.ContentIndex);

        // Measure the visible glyphs; a word of spaces only is measured by its spaces
        var visible = glyphs.Where(glyph => !glyph.IsWhitespace).ToList();
        IsBlank = visible.Count == 0;
        var measured = IsBlank ? glyphs : visible;
        U0 = measured.Min(glyph => glyph.U0);
        U1 = measured.Max(glyph => glyph.U1);
        V0 = measured.Min(glyph => glyph.V0);
        V1 = measured.Max(glyph => glyph.V1);
        Baseline = LayoutGeometry.Median(measured.Select(glyph => glyph.Baseline));
        DisplayBounds = LayoutGeometry.Union(measured.Select(glyph => glyph.DisplayBounds));

        // The word is hidden when any measured letter is (has a definite reason); its visibility is undetermined when
        // any measured letter's is, whether or not another letter is hidden (a union of the reasons could not tell a
        // hidden letter and an undetermined one from one letter with both). With PdfLayoutOptions.HiddenText Mark the
        // letters of a word are all hidden or all visible
        HiddenReasons = measured.Aggregate(PdfHiddenReasons.None, (reasons, glyph) => reasons | glyph.HiddenReasons);
        IsHidden = measured.Any(glyph => glyph.IsHidden);
        IsVisibilityUndetermined = measured.Any(glyph => glyph.IsVisibilityUndetermined);

        // The font of the word is the dominant font of its visible glyphs
        Font = PdfFontStatistics.From(glyphs);
        Size = Math.Max(Font.FontSize, LayoutGlyph.MinSize);
    }

    /// <summary>
    ///     Gets the letters of the word in the order their text is written along the baseline: each letter followed by
    ///     its combining marks and duplicates, and the explicit spaces after the word last (spaces at the start of a
    ///     row come first in its first word).
    /// </summary>
    public IReadOnlyList<PdfLetter> Letters { get; }

    /// <summary>
    ///     Gets the text of the word, without spaces; may be empty (see the class remarks). It is the text of the
    ///     glyphs as the fonts map them; <see cref="GetText"/> gives it cleaned (hidden letters left out, ligatures
    ///     expanded, normalized).
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     Gets the bounds of the word's visible letters in display space.
    /// </summary>
    public PdfDisplayRectangle DisplayBounds { get; }

    /// <summary>
    ///     Gets the direction of the word's baseline in display degrees clockwise, in [0, 360): 0 for upright text,
    ///     270 for text running up the page, 90 for text running down.
    /// </summary>
    public double Rotation => Frame.Angle;

    /// <summary>
    ///     Gets the most common font name of the word's visible letters, without subset tag.
    /// </summary>
    public string FontName => Font.FontName;

    /// <summary>
    ///     Gets the most common effective point size of the word's visible letters, rounded to 0.1 point.
    /// </summary>
    public double FontSize => Font.FontSize;

    /// <summary>
    ///     Gets a value indicating whether most of the word's visible letters are bold.
    /// </summary>
    public bool IsBold => Font.IsBold;

    /// <summary>
    ///     Gets a value indicating whether most of the word's visible letters are italic.
    /// </summary>
    public bool IsItalic => Font.IsItalic;

    /// <summary>
    ///     Gets a value indicating whether most of the word's visible letters (more than half) are in a monospace font
    ///     (see <see cref="PdfFontStatistics.MonospaceRatio"/> for how a font is recognized as monospace).
    /// </summary>
    public bool IsMonospace => Font.IsMonospace;

    /// <summary>
    ///     Gets whether the word is a superscript or subscript of its line: smaller than the line's dominant size and
    ///     raised or lowered from its baseline (see <see cref="PdfLineOptions.ScriptMaxSizeRatio"/> and
    ///     <see cref="PdfLineOptions.ScriptMinShiftRatio"/>).
    /// </summary>
    /// <remarks>
    ///     Set when the word is placed in a line, so it is <see cref="PdfBaselineShift.None"/> for a word that is not in
    ///     a line yet and when <see cref="PdfLineOptions.DetectBaselineShift"/> is off. The text of the word and of
    ///     its line are not changed by the classification.
    /// </remarks>
    public PdfBaselineShift BaselineShift { get; internal set; }

    /// <summary>
    ///     Gets the content-order position of the word's first letter (the smallest letter index), which orders words
    ///     the way the page content draws them.
    /// </summary>
    public int ContentIndex { get; }

    /// <summary>
    ///     Gets a value indicating whether the word has a letter that is hidden: one a reader cannot see for a definite
    ///     reason (explicit spaces do not count; see <see cref="HiddenReasons"/> and
    ///     <see cref="PdfLetter.IsHidden"/>).
    /// </summary>
    /// <remarks>
    ///     With <see cref="PdfTextExtractionOptions.HiddenText"/> set to <see cref="PdfHiddenTextHandling.Mark"/>, a word never
    ///     mixes hidden and visible letters, so this value describes the whole word. With the default
    ///     <see cref="PdfHiddenTextHandling.Include"/>, a word can hold both, and this value only says that it holds a
    ///     hidden letter.
    /// </remarks>
    public bool IsHidden { get; }

    /// <summary>
    ///     Gets a value indicating whether the word has a letter whose visibility is undetermined (see
    ///     <see cref="PdfLetter.IsVisibilityUndetermined"/>): undetermined means PdfKit cannot decide from the content
    ///     alone; render the page to check.
    /// </summary>
    /// <remarks>
    ///     Independent of <see cref="IsHidden"/>: a word can hold undetermined letters next to hidden or visible ones,
    ///     because the word grouper splits words only at changes of the definite state. A letter that is hidden is
    ///     not undetermined, even if it also has an undetermined flag.
    /// </remarks>
    public bool IsVisibilityUndetermined { get; }

    /// <summary>
    ///     Gets the union of the reasons the word's letters are hidden or may be (see
    ///     <see cref="PdfLetter.HiddenReasons"/>), definite and undetermined ones together;
    ///     <see cref="PdfHiddenReasons.None"/> when no letter is flagged.
    /// </summary>
    public PdfHiddenReasons HiddenReasons { get; }

    /// <summary>
    ///     Gets the glyphs of the word in the order their text is written, spaces included.
    /// </summary>
    internal IReadOnlyList<LayoutGlyph> Glyphs { get; }

    /// <summary>
    ///     Gets the frame of the word's text direction.
    /// </summary>
    internal TextFrame Frame { get; }

    /// <summary>
    ///     Gets the start of the word along the baseline, in frame coordinates.
    /// </summary>
    internal double U0 { get; }

    /// <summary>
    ///     Gets the end of the word along the baseline, in frame coordinates.
    /// </summary>
    internal double U1 { get; }

    /// <summary>
    ///     Gets the top of the word across the baseline, in frame coordinates.
    /// </summary>
    internal double V0 { get; }

    /// <summary>
    ///     Gets the bottom of the word across the baseline, in frame coordinates.
    /// </summary>
    internal double V1 { get; }

    /// <summary>
    ///     Gets the median baseline position of the word's measured glyphs, in frame coordinates.
    /// </summary>
    internal double Baseline { get; }

    /// <summary>
    ///     Gets the size distance thresholds use for the word: its dominant font size, at least
    ///     <see cref="LayoutGlyph.MinSize"/>.
    /// </summary>
    internal double Size { get; }

    /// <summary>
    ///     Gets the font statistics of the word.
    /// </summary>
    internal PdfFontStatistics Font { get; }

    /// <summary>
    ///     Gets a value indicating whether the word holds only explicit spaces.
    /// </summary>
    internal bool IsBlank { get; }

    /// <summary>
    ///     Returns the text of the word, read with block text options: hidden letters left out, the text of unmapped
    ///     glyphs changed, ligatures expanded, and the text normalized, as the options say.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <see cref="Text"/> is the text of the word's glyphs as the fonts map them, with an unmapped glyph written
    ///         as <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> of <see cref="PdfLayoutOptions.Text"/>. This
    ///         method gives the cleaned text a consumer of single words needs, with the same options and the same
    ///         precedence as <see cref="PdfLayoutBlock.GetText"/>: a clean-up value the options leave null is taken from
    ///         <see cref="PdfLayoutOptions.Text"/> of the analysis that produced the word, so with
    ///         <see cref="PdfBlockTextOptions.Default"/> a layout that normalizes to NFKC gives normalized words. Options
    ///         that join lines (<see cref="PdfBlockTextOptions.LineBreaks"/>, <see cref="PdfBlockTextOptions.Dehyphenate"/>)
    ///         do not apply to a word.
    ///     </para>
    ///     <para>
    ///         <see cref="PdfBlockTextOptions.ExcludeHiddenText"/> drops each hidden letter's text, so a word whose
    ///         letters are all hidden gives an empty string and a word with hidden and visible letters gives its visible
    ///         letters.
    ///     </para>
    /// </remarks>
    /// <example>
    ///     Read the words of a page without hidden letters and with the ligatures expanded.
    ///     <code>
    ///     var options = new PdfBlockTextOptions { ExcludeHiddenText = true, ExpandLigatures = true };
    ///     foreach (var word in layoutPage.Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words))
    ///     {
    ///         var text = word.GetText(options);
    ///         if (text.Length > 0)
    ///         {
    ///             Console.WriteLine(text);
    ///         }
    ///     }
    ///     </code>
    /// </example>
    /// <param name="options">The text options, or null for <see cref="PdfBlockTextOptions.Default"/>.</param>
    /// <returns>The text; empty when the word has none or all of it is left out.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <see cref="PdfBlockTextOptions.UnicodeNormalization"/> is not a defined value.</exception>
    public string GetText(PdfBlockTextOptions? options = null)
    {
        var effective = options ?? PdfBlockTextOptions.Default;
        return LayoutTextContext.Clean(ReadText(WordTextRules.From(effective)), effective, _context);
    }

    /// <summary>
    ///     Returns the text of the word, as the analysis built it or with its hidden letters and unmapped glyphs read
    ///     by other rules.
    /// </summary>
    /// <param name="rules">The rules.</param>
    /// <returns>The text of the word, before ligatures are expanded and the text is normalized.</returns>
    internal string ReadText(WordTextRules rules)
    {
        if (_parts is null || rules.IsDefault)
        {
            return Text;
        }

        var builder = new StringBuilder();
        foreach (var part in _parts.Where(part => !rules.ExcludeHidden || !part.Glyph.IsHidden))
        {
            builder.Append(part.IsUnmapped && rules.Unmapped is not null ? rules.Unmapped : part.Text);
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Attaches the analysis result the word belongs to.
    /// </summary>
    /// <param name="context">The context of the result.</param>
    internal void Attach(LayoutTextContext context) => _context = context;

    /// <summary>
    ///     Returns the text of the word.
    /// </summary>
    /// <returns>The text.</returns>
    public override string ToString() => Text;
}
