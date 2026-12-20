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
    ///     The analysis result the block belongs to, set once when the result is built; null for a block that is not
    ///     part of a result.
    /// </summary>
    private LayoutTextContext? _context;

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
        IsVisibilityUndetermined = Glyphs.Any(glyph => glyph.IsVisibilityUndetermined);
        HiddenReasons = Glyphs.Aggregate(PdfHiddenReasons.None, (reasons, glyph) => reasons | glyph.HiddenReasons);
        var measured = Glyphs.Where(glyph => !glyph.IsWhitespace).ToList();
        IsEntirelyHidden = HiddenLetterCount > 0 && (measured.Count == 0 || measured.All(glyph => glyph.IsHidden));

        // The statistics of the visible letters alone: the block's own when nothing is hidden, empty when nothing is visible
        VisibleFont = HiddenLetterCount == 0
            ? Font
            : PdfFontStatistics.From(Glyphs.Where(glyph => !glyph.IsHidden && !glyph.IsWhitespace));

        // The statistics of the letters that are certainly visible alone: no reason, hidden or undetermined
        CertainFont = HiddenLetterCount == 0 && !IsVisibilityUndetermined
            ? Font
            : PdfFontStatistics.From(Glyphs.Where(glyph => glyph.HiddenReasons == PdfHiddenReasons.None && !glyph.IsWhitespace));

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
    ///     <see cref="GetText"/> with the default options, so ligatures are expanded and the text is normalized when
    ///     <see cref="PdfLayoutOptions.Text"/> says so.
    /// </summary>
    public string Text { get; private set; }

    /// <summary>
    ///     Gets the number of the block's letters that a reader cannot see for a definite reason (see
    ///     <see cref="PdfLetter.IsHidden"/>), explicit spaces included. Letters whose visibility is only undetermined
    ///     are not counted. They stay in the text, but the body font size is not computed from them unless nothing
    ///     else is left (see <see cref="PdfLayoutPage.BodyFontSize"/>).
    /// </summary>
    public int HiddenLetterCount { get; }

    /// <summary>
    ///     Gets the union of the reasons the block's letters are hidden or may be (see
    ///     <see cref="PdfLetter.HiddenReasons"/>), definite and undetermined ones together;
    ///     <see cref="PdfHiddenReasons.None"/> when no letter is flagged.
    /// </summary>
    public PdfHiddenReasons HiddenReasons { get; }

    /// <summary>
    ///     Gets a value indicating whether the block has at least one letter that is hidden (a definite reason; see
    ///     <see cref="PdfLetter.IsHidden"/>).
    /// </summary>
    public bool IsHidden => HiddenLetterCount > 0;

    /// <summary>
    ///     Gets a value indicating whether the block has at least one letter whose visibility is undetermined (see
    ///     <see cref="PdfLetter.IsVisibilityUndetermined"/>): undetermined means PdfKit cannot decide from the content
    ///     alone; render the page to check. Independent of <see cref="IsHidden"/>: a block can have both kinds of
    ///     letter.
    /// </summary>
    public bool IsVisibilityUndetermined { get; }

    /// <summary>
    ///     Gets a value indicating whether the block has hidden letters and no visible letter (explicit spaces are
    ///     ignored): a reader sees nothing of it.
    /// </summary>
    /// <remarks>
    ///     With <see cref="PdfTextExtractionOptions.HiddenText"/> set to <see cref="PdfHiddenTextHandling.Mark"/>, hidden and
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
    ///     Gets the font statistics of the block's visible letters alone (hidden letters and explicit spaces left
    ///     out; letters whose visibility is undetermined stay in): <see cref="Font"/> when no letter is hidden, and
    ///     <see cref="PdfFontStatistics.Empty"/> when no visible letter is left. The body size and the heading
    ///     inference fall back to it when no block has a certainly visible letter (see <see cref="CertainFont"/>).
    /// </summary>
    internal PdfFontStatistics VisibleFont { get; }

    /// <summary>
    ///     Gets the font statistics of the block's certainly visible letters alone: letters with neither a hidden
    ///     reason nor an undetermined one (explicit spaces left out). <see cref="Font"/> when no letter has a reason,
    ///     and <see cref="PdfFontStatistics.Empty"/> when no such letter is left. The body size and the heading
    ///     inference use it first, so neither hidden text nor text whose visibility is undetermined can shift them.
    /// </summary>
    internal PdfFontStatistics CertainFont { get; }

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
    ///             A line ending in a hyphen or a dash (U+002D, U+2010, U+2011, U+2012, or U+2013) after a letter or a
    ///             digit, followed by a line starting with a letter or a digit, is joined without a space: ranges,
    ///             codes, and identifiers ("10-" and "20", "ISO-" and "9001", "REQ-" and "042", "10–" and "20" with an
    ///             en dash) stay one token, and so does a word with a hyphen. The minus sign (U+2212) and the em dash
    ///             (U+2014) are not joined, because they are an operator and a punctuation mark that stand apart.
    ///         </description></item>
    ///         <item><description>
    ///             With <see cref="PdfBlockTextOptions.Dehyphenate"/>, the hyphen (not a dash) between a letter and a
    ///             lowercase letter is removed when it is the break of a word, not the hyphen of a compound ("under-"
    ///             and "standing" give "understanding", "well-" and "known" stay "well-known"; see
    ///             <see cref="PdfBlockTextOptions.Dehyphenate"/> for how it is decided). A hyphen next to a digit is
    ///             never removed, and a hyphen before an uppercase letter is kept ("well-" and "Known" give "well-Known").
    ///         </description></item>
    ///         <item><description>Any other line end is joined with one space.</description></item>
    ///     </list>
    ///     <para>Lines without text are skipped.</para>
    ///     <para>
    ///         With <see cref="PdfBlockTextOptions.ExcludeHiddenText"/> the text of hidden letters is left out, and
    ///         <see cref="PdfBlockTextOptions.UnmappedCharacter"/> changes the text of unmapped glyphs, before the lines
    ///         are joined. Then, as <see cref="PdfBlockTextOptions.ExpandLigatures"/> and
    ///         <see cref="PdfBlockTextOptions.UnicodeNormalization"/> say, the ligature characters are expanded and the
    ///         whole text is normalized. A value those options leave null is taken from
    ///         <see cref="PdfLayoutOptions.Text"/> of the analysis that produced the block (and is the built-in default,
    ///         off, for a block that is not part of a result). The text of an <c>/ActualText</c> span is in the lines as
    ///         <see cref="PdfTextExtractionOptions.ApplyActualText"/>
    ///         decide, before this method sees it.
    ///     </para>
    /// </remarks>
    /// <param name="options">The text options, or null for <see cref="PdfBlockTextOptions.Default"/>.</param>
    /// <returns>The text of the block.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <see cref="PdfBlockTextOptions.UnicodeNormalization"/> is not a defined value.</exception>
    public string GetText(PdfBlockTextOptions? options)
    {
        var effective = options ?? PdfBlockTextOptions.Default;
        return LayoutTextContext.Clean(Join(effective), effective, _context);
    }

    /// <summary>
    ///     Joins the line texts of the block as the options say.
    /// </summary>
    /// <param name="effective">The text options.</param>
    /// <returns>The joined text, before ligatures are expanded and the text is normalized.</returns>
    private string Join(PdfBlockTextOptions effective)
    {
        // The line text as built, unless the options leave out hidden letters or change the text of unmapped glyphs
        var rules = WordTextRules.From(effective);
        var texts = Lines.Select(line => line.GetText(rules)).Where(text => text.Length > 0);

        // With line breaks, each line keeps its text as drawn
        if (effective.LineBreaks)
        {
            return string.Join('\n', texts);
        }

        // Without line breaks, join the lines into one paragraph at each line end; the words of the result decide
        // the hyphen of a word that may be a compound
        var builder = new StringBuilder();
        foreach (var text in texts)
        {
            if (builder.Length > 0)
            {
                HyphenatedBreak.AppendSeparator(builder, text, effective, _context);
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
    ///     Attaches the analysis result the block belongs to: its text defaults and its words, and refreshes
    ///     <see cref="Text"/> when the layout options clean the text.
    /// </summary>
    /// <param name="context">The context of the result.</param>
    internal void Attach(LayoutTextContext context)
    {
        _context = context;
        foreach (var word in Lines.SelectMany(line => line.Words))
        {
            word.Attach(context);
        }

        if (context.HasCleanUp)
        {
            Text = GetText(null);
        }
    }
}
