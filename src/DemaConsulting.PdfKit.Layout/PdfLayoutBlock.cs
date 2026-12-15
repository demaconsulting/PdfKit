using System.Text;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A text block: lines of one text direction that belong together, such as a paragraph, a heading, or a caption,
///     with its text, bounds, font statistics, line spacing, and column.
/// </summary>
/// <remarks>
///     <para>
///         Blocks are the third level of layout analysis, made of lines (see <see cref="PdfLayoutLine"/>), and the
///         text items of a page's reading order. <see cref="Lines"/> are ordered top to bottom in the block's text
///         direction. <see cref="Text"/> joins the line texts with line feeds; <see cref="GetText"/> can instead join
///         them into one paragraph, removing a soft hyphen (U+00AD) at a line end and, on request, the hyphen of a
///         word broken across lines (see <see cref="PdfBlockTextOptions"/>).
///     </para>
///     <para>
///         <see cref="Column"/> is set by column detection; it is null for a block that spans several columns or when
///         no columns were detected. Instances are immutable once returned by the analysis and safe to share between
///         threads.
///     </para>
/// </remarks>
public sealed class PdfLayoutBlock : PdfLayoutItem
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutBlock"/> class.
    /// </summary>
    /// <param name="lines">The lines of the block, ordered top to bottom; must not be empty.</param>
    internal PdfLayoutBlock(IReadOnlyList<PdfLayoutLine> lines)
        : base(
            PdfLayoutItemKind.Block,
            LayoutGeometry.Union(lines.Select(line => line.DisplayBounds)),
            LayoutContentKey.ForText(lines.Min(line => line.ContentIndex)))
    {
        Lines = lines;
        Frame = lines[0].Frame;
        Letters = [.. lines.SelectMany(line => line.Letters)];
        Glyphs = [.. lines.SelectMany(line => line.Glyphs)];
        FirstContentIndex = ContentKey.Slot;
        U0 = lines.Min(line => line.U0);
        U1 = lines.Max(line => line.U1);
        V0 = lines.Min(line => line.V0);
        V1 = lines.Max(line => line.V1);
        Size = Math.Max(LayoutGeometry.Median(lines.Select(line => line.Size)), LayoutGlyph.MinSize);
        Font = PdfFontStatistics.From(Glyphs);
        Text = GetText(PdfBlockTextOptions.Default);

        // Hidden letters: all letters are counted, the explicit spaces do not decide whether the block is visible
        HiddenLetterCount = Glyphs.Count(glyph => glyph.IsHidden);
        HiddenReasons = Glyphs.Aggregate(PdfHiddenReason.None, (reasons, glyph) => reasons | glyph.HiddenReasons);
        var measured = Glyphs.Where(glyph => !glyph.IsWhitespace).ToList();
        IsEntirelyHidden = HiddenLetterCount > 0 && (measured.Count == 0 || measured.All(glyph => glyph.IsHidden));

        // The line spacing is the median distance between the baselines of consecutive lines
        LineSpacing = lines.Count < 2
            ? null
            : LayoutGeometry.Median(Enumerable.Range(1, lines.Count - 1).Select(index => lines[index].Baseline - lines[index - 1].Baseline));
    }

    /// <summary>
    ///     Gets the lines of the block, ordered top to bottom in its text direction.
    /// </summary>
    public IReadOnlyList<PdfLayoutLine> Lines { get; }

    /// <summary>
    ///     Gets the letters of the block: the letters of its lines, line by line.
    /// </summary>
    public IReadOnlyList<PdfLetter> Letters { get; }

    /// <summary>
    ///     Gets the text of the block: the line texts joined with line feeds (U+000A), as given by
    ///     <see cref="GetText"/> with the default options.
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     Gets the number of the block's letters that a reader cannot see (see <see cref="PdfLetter.IsHidden"/>),
    ///     explicit spaces included.
    /// </summary>
    public int HiddenLetterCount { get; }

    /// <summary>
    ///     Gets the union of the reasons the block's letters are hidden (see <see cref="PdfLetter.HiddenReasons"/>);
    ///     <see cref="PdfHiddenReason.None"/> when every letter is visible.
    /// </summary>
    public PdfHiddenReason HiddenReasons { get; }

    /// <summary>
    ///     Gets a value indicating whether the block has at least one letter that a reader cannot see.
    /// </summary>
    public bool IsHidden => HiddenLetterCount > 0;

    /// <summary>
    ///     Gets a value indicating whether the block has hidden letters and no visible letter (explicit spaces are
    ///     ignored): a reader sees nothing of it.
    /// </summary>
    /// <remarks>
    ///     With <see cref="PdfLayoutOptions.HiddenText"/> set to <see cref="PdfHiddenTextHandling.Mark"/>, hidden and
    ///     visible words on one baseline can still share a block; compare <see cref="IsHidden"/> and this value, or
    ///     look at <see cref="PdfLayoutWord.IsHidden"/> of the block's words.
    /// </remarks>
    public bool IsEntirelyHidden { get; }

    /// <summary>
    ///     Gets the font statistics of the block's letters (dominant font name, size, and style).
    /// </summary>
    public PdfFontStatistics Font { get; }

    /// <summary>
    ///     Gets the median distance between the baselines of consecutive lines, in points, or null for a block of one
    ///     line.
    /// </summary>
    public double? LineSpacing { get; }

    /// <summary>
    ///     Gets the direction of the block's baselines in display degrees clockwise, in [0, 360).
    /// </summary>
    public double Rotation => Frame.Angle;

    /// <summary>
    ///     Gets the index of the column the block lies in (see <see cref="PdfLayoutColumn.Index"/>), or null when the
    ///     block spans several columns, runs in another direction than the page's columns, or no columns were detected.
    /// </summary>
    public int? Column { get; internal set; }

    /// <summary>
    ///     Gets the block this block continues, when a paragraph is broken by a column or page break and this block is
    ///     its later part; null when the block does not continue an earlier block.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The two parts of a broken paragraph are two blocks (the text of a block is the text of one column or page
    ///         part). Layout links them, in reading order, when
    ///         <see cref="PdfLayoutAnalyzer.Analyze(PdfDocument, PdfLayoutOptions, CancellationToken)"/> or the other analysis methods find
    ///         them: <see cref="PreviousPart"/> and <see cref="NextPart"/> reach the partner (its page is
    ///         <see cref="PdfLayoutItem.PageIndex"/>), and <see cref="ContinuesFromPrevious"/> and
    ///         <see cref="ContinuesOnNext"/> say whether there is one. A paragraph that is broken twice is three
    ///         blocks in a chain. The text of the blocks is not changed: join the parts yourself (a part that ends in a
    ///         hyphen joins the next one without a space, see <see cref="PdfBlockTextOptions.Dehyphenate"/>).
    ///     </para>
    ///     <para>
    ///         <b>Tagged.</b> When both blocks come from the tagged structure, the structure is authoritative: a
    ///         <c>P</c>, <c>BlockQuote</c>, <c>Note</c>, or <c>FENote</c> element that has content on two consecutive
    ///         analyzed pages continues across them (the last block of the element on the first page and its first
    ///         block on the second), and two different elements are never linked. This needs the pages to be analyzed
    ///         together, with consecutive indexes.
    ///     </para>
    ///     <para>
    ///         <b>Heuristic.</b> Otherwise (geometry pages, content the structure misses) two body blocks are linked
    ///         when the first is the last body block of its column or page in reading order, with the decorations
    ///         removed, and the second is the next body block in reading order that lies in the next column of the same
    ///         page (both blocks have a <see cref="Column"/>, and the columns differ) or is the first body block of the
    ///         page with the next index, and
    ///         <list type="number">
    ///             <item><description>
    ///                 the first block's text, ignoring trailing spaces and closing quotes and brackets, does not end
    ///                 in terminal punctuation (<c>. ! ? … : ;</c> and their CJK forms), or it ends in a hyphen after
    ///                 a letter or in a soft hyphen;
    ///             </description></item>
    ///             <item><description>
    ///                 the second block starts with a lowercase letter, or, after a hyphen, with any letter (text
    ///                 without letter case, such as Chinese, is not linked);
    ///             </description></item>
    ///             <item><description>
    ///                 both are body paragraphs: neither is entirely hidden, and the dominant font size of each is
    ///                 between 80 % and 125 % of the body font size of its page (<see cref="PdfLayoutPage.BodyFontSize"/>);
    ///             </description></item>
    ///             <item><description>
    ///                 the dominant font sizes differ by at most 10 %, both are bold or both are not, both italic or both
    ///                 not, both monospace or both not, and the directions differ by at most one degree.
    ///             </description></item>
    ///         </list>
    ///         The rule is conservative: a paragraph that starts with a capital after a break is missed.
    ///     </para>
    /// </remarks>
    public PdfLayoutBlock? PreviousPart { get; internal set; }

    /// <summary>
    ///     Gets the block that continues this block, when a column or page break ends this block in the middle of a
    ///     paragraph; null when the block is not continued (see <see cref="PreviousPart"/>).
    /// </summary>
    public PdfLayoutBlock? NextPart { get; internal set; }

    /// <summary>
    ///     Gets a value indicating whether the block is the later part of a paragraph broken by a column or page break
    ///     (<see cref="PreviousPart"/> is not null).
    /// </summary>
    public bool ContinuesFromPrevious => PreviousPart is not null;

    /// <summary>
    ///     Gets a value indicating whether the block is the earlier part of a paragraph broken by a column or page
    ///     break (<see cref="NextPart"/> is not null).
    /// </summary>
    public bool ContinuesOnNext => NextPart is not null;

    /// <summary>
    ///     Gets the glyphs of the block, line by line.
    /// </summary>
    internal IReadOnlyList<LayoutGlyph> Glyphs { get; }

    /// <summary>
    ///     Gets the frame of the block's text direction.
    /// </summary>
    internal TextFrame Frame { get; }

    /// <summary>
    ///     Gets the content index of the block's first letter in content order.
    /// </summary>
    internal int FirstContentIndex { get; }

    /// <summary>
    ///     Gets the start of the block along the baseline, in frame coordinates.
    /// </summary>
    internal double U0 { get; }

    /// <summary>
    ///     Gets the end of the block along the baseline, in frame coordinates.
    /// </summary>
    internal double U1 { get; }

    /// <summary>
    ///     Gets the top of the block across the baseline, in frame coordinates.
    /// </summary>
    internal double V0 { get; }

    /// <summary>
    ///     Gets the bottom of the block across the baseline, in frame coordinates.
    /// </summary>
    internal double V1 { get; }

    /// <summary>
    ///     Gets the median line size of the block, the unit of its distance thresholds.
    /// </summary>
    internal double Size { get; }

    /// <summary>
    ///     Returns the text of the block, joined as the options say.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         With <see cref="PdfBlockTextOptions.LineBreaks"/> (the default) the line texts are joined with line
    ///         feeds, each line as drawn. Otherwise the lines are joined into one paragraph by these rules, applied at
    ///         each line end:
    ///     </para>
    ///     <list type="number">
    ///         <item><description>
    ///             A line ending in a soft hyphen (U+00AD) is joined to the next line without the soft hyphen and
    ///             without a space: by its Unicode definition the soft hyphen only marks where a word was broken.
    ///         </description></item>
    ///         <item><description>
    ///             A line ending in a hyphen (U+002D or U+2010) after a letter, followed by a line starting with a
    ///             letter, is joined without a space. With <see cref="PdfBlockTextOptions.Dehyphenate"/>, when the next
    ///             line starts with a lowercase letter, the hyphen is also removed ("under-" and "stand" give
    ///             "understand"); otherwise it is kept ("well-" and "Known" give "well-Known").
    ///         </description></item>
    ///         <item><description>Any other line end is joined with one space.</description></item>
    ///     </list>
    ///     <para>Lines without text are skipped.</para>
    ///     <para>
    ///         Then, as <see cref="PdfBlockTextOptions.ExpandLigatures"/> and
    ///         <see cref="PdfBlockTextOptions.UnicodeNormalization"/> say (both off by default), the ligature characters
    ///         are expanded and the whole text is normalized. The text of an <c>/ActualText</c> span is in the lines as
    ///         <see cref="PdfWordOptions.ApplyActualText"/> (and <see cref="PdfTextExtractionOptions.ApplyActualText"/>)
    ///         decide, before this method sees it.
    ///     </para>
    /// </remarks>
    /// <param name="options">The text options, or null for <see cref="PdfBlockTextOptions.Default"/>.</param>
    /// <returns>The text of the block.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <see cref="PdfBlockTextOptions.UnicodeNormalization"/> is not a defined value.</exception>
    public string GetText(PdfBlockTextOptions? options)
    {
        var effective = options ?? PdfBlockTextOptions.Default;
        var joined = Join(effective);

        // Ligature expansion and normalization come last, on the joined text, so that a hyphen or a space that was
        // removed or added first does not change what is normalized
        return effective.ExpandLigatures || effective.UnicodeNormalization != PdfUnicodeNormalization.None
            ? PdfTextNormalizer.Normalize(joined, effective.ExpandLigatures, effective.UnicodeNormalization)
            : joined;
    }

    /// <summary>
    ///     Joins the line texts of the block as the options say.
    /// </summary>
    /// <param name="effective">The text options.</param>
    /// <returns>The joined text, before ligatures are expanded and the text is normalized.</returns>
    private string Join(PdfBlockTextOptions effective)
    {
        var texts = Lines.Select(line => line.Text).Where(text => text.Length > 0);

        // With line breaks, each line keeps its text as drawn
        if (effective.LineBreaks)
        {
            return string.Join('\n', texts);
        }

        // Without line breaks, join the lines into one paragraph at each line end
        var builder = new StringBuilder();
        foreach (var text in texts)
        {
            if (builder.Length > 0)
            {
                AppendSeparator(builder, text, effective.Dehyphenate);
            }

            builder.Append(text);
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Returns the text of the block.
    /// </summary>
    /// <returns>The text, lines joined with line feeds.</returns>
    public override string ToString() => Text;

    /// <summary>
    ///     Decides whether a character is a hyphen a word may be broken at: the hyphen-minus (U+002D) or the hyphen
    ///     (U+2010).
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns>True for a hyphen.</returns>
    internal static bool IsHyphen(char character) => character is '-' or '\u2010';

    /// <summary>
    ///     Joins the text built so far with the next line: drops a trailing soft hyphen, keeps or drops a trailing
    ///     hyphen, or adds a space.
    /// </summary>
    /// <param name="builder">The text built so far; not empty.</param>
    /// <param name="next">The text of the next line; not empty.</param>
    /// <param name="dehyphenate">Whether a hyphen before a lowercase continuation is removed.</param>
    private static void AppendSeparator(StringBuilder builder, string next, bool dehyphenate)
    {
        var last = builder[^1];

        // A soft hyphen only marks a break: remove it and join the word
        if (last == '\u00AD')
        {
            builder.Length--;
            return;
        }

        // A hyphen after a letter followed by a letter breaks a word: join without a space, removing the hyphen of
        // a lowercase continuation when asked
        if (IsHyphen(last) && builder.Length >= 2 && char.IsLetter(builder[^2]) && char.IsLetter(next[0]))
        {
            if (dehyphenate && char.IsLower(next[0]))
            {
                builder.Length--;
            }

            return;
        }

        builder.Append(' ');
    }
}
