using System.Text;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A line: words of one text direction that share a band across the baseline and follow each other without a
///     column gap, ordered along the baseline.
/// </summary>
/// <remarks>
///     <para>
///         Lines are the second level of layout analysis; blocks are made of lines. A line's <see cref="Words"/> are
///         ordered in the writing direction of its frame (left to right for upright text, bottom to top for text
///         rotated a quarter turn counterclockwise). No bidirectional reordering is applied: right-to-left scripts
///         are ordered by position like any other text.
///     </para>
///     <para>
///         <see cref="Text"/> joins the words' texts with one space, skipping words without text; a word that touches
///         the previous one along the baseline (no explicit space between them and a gap of at most
///         0.05 times the font size, as for a superscript or subscript set on its own
///         baseline) is joined without a space. Instances are immutable and safe to share between threads.
///     </para>
/// </remarks>
public sealed class PdfLayoutLine
{
    /// <summary>
    ///     The largest gap along the baseline, as a ratio of the larger font size, between two words joined without a
    ///     space. Half the default smallest word gap threshold, so words the default options split at a gap are always
    ///     joined with a space.
    /// </summary>
    internal const double TouchingGapRatio = 0.05;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutLine"/> class.
    /// </summary>
    /// <param name="words">The words of the line, ordered along the baseline; must not be empty.</param>
    internal PdfLayoutLine(IReadOnlyList<PdfLayoutWord> words)
    {
        Words = words;
        Frame = words[0].Frame;
        Text = JoinText(words, WordTextRules.Default);
        Letters = [.. words.SelectMany(word => word.Letters)];
        Glyphs = [.. words.SelectMany(word => word.Glyphs)];
        ContentIndex = words.Min(word => word.ContentIndex);

        // Measure the words with visible text; a line of blank words only is measured by them
        var measured = words.Where(word => !word.IsBlank).ToList();
        if (measured.Count == 0)
        {
            measured = [.. words];
        }

        U0 = measured.Min(word => word.U0);
        U1 = measured.Max(word => word.U1);
        V0 = measured.Min(word => word.V0);
        V1 = measured.Max(word => word.V1);
        Baseline = LayoutGeometry.Median(measured.Select(word => word.Baseline));
        Size = Math.Max(LayoutGeometry.Median(measured.Select(word => word.Size)), LayoutGlyph.MinSize);
        DisplayBounds = LayoutGeometry.Union(measured.Select(word => word.DisplayBounds));
        Font = PdfFontStatistics.From(Glyphs);
    }

    /// <summary>
    ///     Gets the words of the line, ordered along the baseline.
    /// </summary>
    public IReadOnlyList<PdfLayoutWord> Words { get; }

    /// <summary>
    ///     Gets the letters of the line: the letters of its words, word by word.
    /// </summary>
    public IReadOnlyList<PdfLetter> Letters { get; }

    /// <summary>
    ///     Gets the text of the line: the words' texts joined with one space, touching words without one (see the
    ///     class remarks).
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     Gets the bounds of the line's words in display space.
    /// </summary>
    public PdfDisplayRectangle DisplayBounds { get; }

    /// <summary>
    ///     Gets the direction of the line's baseline in display degrees clockwise, in [0, 360).
    /// </summary>
    public double Rotation => Frame.Angle;

    /// <summary>
    ///     Gets the font statistics of the line's letters.
    /// </summary>
    public PdfFontStatistics Font { get; }

    /// <summary>
    ///     Gets the content-order position of the line's first letter.
    /// </summary>
    internal int ContentIndex { get; }

    /// <summary>
    ///     Gets the glyphs of the line, word by word.
    /// </summary>
    internal IReadOnlyList<LayoutGlyph> Glyphs { get; }

    /// <summary>
    ///     Gets the frame of the line's text direction.
    /// </summary>
    internal TextFrame Frame { get; }

    /// <summary>
    ///     Gets the start of the line along the baseline, in frame coordinates.
    /// </summary>
    internal double U0 { get; }

    /// <summary>
    ///     Gets the end of the line along the baseline, in frame coordinates.
    /// </summary>
    internal double U1 { get; }

    /// <summary>
    ///     Gets the top of the line across the baseline, in frame coordinates.
    /// </summary>
    internal double V0 { get; }

    /// <summary>
    ///     Gets the bottom of the line across the baseline, in frame coordinates.
    /// </summary>
    internal double V1 { get; }

    /// <summary>
    ///     Gets the median baseline of the line's words, in frame coordinates.
    /// </summary>
    internal double Baseline { get; }

    /// <summary>
    ///     Gets the median word size of the line, the unit of the line's distance thresholds.
    /// </summary>
    internal double Size { get; }

    /// <summary>
    ///     Returns the text of the line with the words read by other rules (see <see cref="PdfLayoutWord.ReadText"/>).
    /// </summary>
    /// <param name="rules">The rules.</param>
    /// <returns>The text; the words that give no text are skipped, and the line is empty when none gives any.</returns>
    internal string GetText(WordTextRules rules) => rules.IsDefault ? Text : JoinText(Words, rules);

    /// <summary>
    ///     Returns the text of the line.
    /// </summary>
    /// <returns>The text.</returns>
    public override string ToString() => Text;

    /// <summary>
    ///     Joins the texts of a line's words.
    /// </summary>
    /// <param name="words">The words, ordered along the baseline.</param>
    /// <param name="rules">The rules that decide the text of each word.</param>
    /// <returns>The texts joined with one space, touching words without one, words without text skipped.</returns>
    private static string JoinText(IReadOnlyList<PdfLayoutWord> words, WordTextRules rules)
    {
        var builder = new StringBuilder();
        PdfLayoutWord? previous = null;
        foreach (var word in words)
        {
            var text = word.ReadText(rules);
            if (text.Length == 0)
            {
                continue;
            }

            // Separate from the previous word unless it touches it with no explicit space of the previous word
            // between them (a trailing space drawn after a raised or lowered word lies beyond it, not between)
            if (previous is not null)
            {
                var start = word.U0;
                var spaced = previous.Glyphs.Any(glyph => glyph.IsWhitespace && glyph.U0 >= previous.U0 && glyph.U0 < start);
                var touches = !spaced && start - previous.U1 <= TouchingGapRatio * Math.Max(word.Size, previous.Size);
                if (!touches)
                {
                    builder.Append(' ');
                }
            }

            builder.Append(text);
            previous = word;
        }

        return builder.ToString();
    }
}
