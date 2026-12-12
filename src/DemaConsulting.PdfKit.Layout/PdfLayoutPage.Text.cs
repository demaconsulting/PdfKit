namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The text-under-region helpers of <see cref="PdfLayoutPage"/>.
/// </summary>
public sealed partial class PdfLayoutPage
{
    /// <summary>
    ///     Gets the words of the page that lie in a region of the page, in reading order.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The region is in page space (y upward, crop box and rotation not applied), the space of
    ///         <see cref="PdfLetter.Quad"/> and of annotation rectangles and
    ///         <see cref="PdfTextMarkupAnnotation.QuadPoints"/>. It may be rotated: the letters of each word are tested
    ///         by their own glyph boxes with <see cref="PdfLetter.IsIn(PdfQuadrilateral, PdfOverlapRule)"/>.
    ///     </para>
    ///     <para>
    ///         <b>Overlap rule for words.</b> A word is chosen by the rule applied to its visible letters (explicit
    ///         spaces do not count): with <see cref="PdfOverlapRule.Center"/> (the default) and
    ///         <see cref="PdfOverlapRule.HalfArea"/> it is selected when at least half of its letters are selected by the
    ///         rule, so a word that a highlight covers mostly or fully is quoted whole and one it only grazes is not; with
    ///         <see cref="PdfOverlapRule.Any"/> when one letter is selected; with <see cref="PdfOverlapRule.Contained"/>
    ///         when all are. A word without visible letters is never selected.
    ///     </para>
    ///     <para>
    ///         The words are those of the body (<see cref="Items"/>, in reading order) followed by those of the
    ///         decorations (<see cref="Decorations"/>, in their order), because links and highlights also lie on running
    ///         headers and footers. Hidden words are included (see <see cref="PdfLayoutWord.IsHidden"/>); the text of
    ///         annotations (<see cref="AnnotationTexts"/>) is not searched. Costs the number of letters times the number
    ///         of regions.
    ///     </para>
    /// </remarks>
    /// <param name="regions">The regions in page space, for example the quadrilaterals of a highlight; must not be null.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The selected words; empty when none.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="regions"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public IReadOnlyList<PdfLayoutWord> GetWordsIn(IReadOnlyList<PdfQuadrilateral> regions, PdfOverlapRule rule = PdfOverlapRule.Center)
    {
        ArgumentNullException.ThrowIfNull(regions);
        RequireRule(rule);
        return [.. EnumerateBlocks().SelectMany(block => block.Lines).SelectMany(line => line.Words).Where(word => IsWordIn(word, regions, rule))];
    }

    /// <summary>
    ///     Gets the words of the page that lie in a region of the page, in reading order (see
    ///     <see cref="GetWordsIn(IReadOnlyList{PdfQuadrilateral}, PdfOverlapRule)"/>).
    /// </summary>
    /// <param name="region">The region in page space; it may be rotated.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The selected words; empty when none.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public IReadOnlyList<PdfLayoutWord> GetWordsIn(PdfQuadrilateral region, PdfOverlapRule rule = PdfOverlapRule.Center) =>
        GetWordsIn([region], rule);

    /// <summary>
    ///     Gets the words of the page that lie in an axis-aligned region of the page, in reading order (see
    ///     <see cref="GetWordsIn(IReadOnlyList{PdfQuadrilateral}, PdfOverlapRule)"/>).
    /// </summary>
    /// <param name="region">The region in page space (y upward), for example <see cref="PdfAnnotation.Rectangle"/>.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The selected words; empty when none.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public IReadOnlyList<PdfLayoutWord> GetWordsIn(PdfRectangle region, PdfOverlapRule rule = PdfOverlapRule.Center) =>
        GetWordsIn([PdfQuadrilateral.FromRectangle(region, PdfMatrix.Identity)], rule);

    /// <summary>
    ///     Gets the words of the page that lie in a region of the displayed page, in reading order (see
    ///     <see cref="GetWordsIn(IReadOnlyList{PdfQuadrilateral}, PdfOverlapRule)"/>).
    /// </summary>
    /// <remarks>
    ///     The region is in display space, the space of <see cref="PdfLayoutItem.DisplayBounds"/> (origin top-left,
    ///     y downward, after the crop box and <c>/Rotate</c>). It is mapped to page space exactly, so rotated letters
    ///     are still tested by their own boxes.
    /// </remarks>
    /// <param name="region">The region in display space.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The selected words; empty when none.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page's display transformation is not known.</exception>
    public IReadOnlyList<PdfLayoutWord> GetWordsIn(PdfDisplayRectangle region, PdfOverlapRule rule = PdfOverlapRule.Center) =>
        GetWordsIn(ToPageSpace(region), rule);

    /// <summary>
    ///     Gets the text of the words of the page that lie in regions of the page.
    /// </summary>
    /// <remarks>
    ///     The words of <see cref="GetWordsIn(IReadOnlyList{PdfQuadrilateral}, PdfOverlapRule)"/> in reading order, with
    ///     a space between the words of a block (a line break inside a block is a space too) and a line feed between
    ///     blocks; hyphens at line ends are kept. The text of a highlight that spans two lines of a paragraph is
    ///     therefore one line.
    /// </remarks>
    /// <param name="regions">The regions in page space; must not be null.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The text; empty when no word is selected.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="regions"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public string GetTextIn(IReadOnlyList<PdfQuadrilateral> regions, PdfOverlapRule rule = PdfOverlapRule.Center)
    {
        ArgumentNullException.ThrowIfNull(regions);
        RequireRule(rule);

        // Words of one block are joined with spaces, blocks with line feeds
        var blocks = new List<string>();
        foreach (var block in EnumerateBlocks())
        {
            var words = block.Lines.SelectMany(line => line.Words).Where(word => word.Text.Length > 0 && IsWordIn(word, regions, rule)).Select(word => word.Text).ToList();
            if (words.Count > 0)
            {
                blocks.Add(string.Join(' ', words));
            }
        }

        return string.Join('\n', blocks);
    }

    /// <summary>
    ///     Gets the text of the words of the page that lie in a region of the page (see
    ///     <see cref="GetTextIn(IReadOnlyList{PdfQuadrilateral}, PdfOverlapRule)"/>).
    /// </summary>
    /// <param name="region">The region in page space; it may be rotated.</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The text; empty when no word is selected.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public string GetTextIn(PdfQuadrilateral region, PdfOverlapRule rule = PdfOverlapRule.Center) =>
        GetTextIn([region], rule);

    /// <summary>
    ///     Gets the text of the words of the page that lie in an axis-aligned region of the page (see
    ///     <see cref="GetTextIn(IReadOnlyList{PdfQuadrilateral}, PdfOverlapRule)"/>).
    /// </summary>
    /// <param name="region">The region in page space (y upward).</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The text; empty when no word is selected.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    public string GetTextIn(PdfRectangle region, PdfOverlapRule rule = PdfOverlapRule.Center) =>
        GetTextIn([PdfQuadrilateral.FromRectangle(region, PdfMatrix.Identity)], rule);

    /// <summary>
    ///     Gets the text of the words of the page that lie in a region of the displayed page (see
    ///     <see cref="GetWordsIn(PdfDisplayRectangle, PdfOverlapRule)"/>).
    /// </summary>
    /// <param name="region">The region in display space (origin top-left, y downward).</param>
    /// <param name="rule">The overlap rule; <see cref="PdfOverlapRule.Center"/> by default.</param>
    /// <returns>The text; empty when no word is selected.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rule"/> is not a defined value.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page's display transformation is not known.</exception>
    public string GetTextIn(PdfDisplayRectangle region, PdfOverlapRule rule = PdfOverlapRule.Center) =>
        GetTextIn(ToPageSpace(region), rule);

    /// <summary>
    ///     Checks that an overlap rule is a defined value.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the rule is not defined.</exception>
    private static void RequireRule(PdfOverlapRule rule)
    {
        if (!Enum.IsDefined(rule))
        {
            throw new ArgumentOutOfRangeException(nameof(rule), rule, "The overlap rule is not defined.");
        }
    }

    /// <summary>
    ///     Lists the blocks of the page that hold words: the body blocks in reading order, then the decorations.
    /// </summary>
    /// <returns>The blocks.</returns>
    private IEnumerable<PdfLayoutBlock> EnumerateBlocks() => Blocks.Concat(Decorations.Select(decoration => decoration.Block));

    /// <summary>
    ///     Decides whether a word is in the regions by the overlap rule applied to its visible letters.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <param name="regions">The regions in page space.</param>
    /// <param name="rule">The overlap rule.</param>
    /// <returns>True when enough of the word's letters are selected (see <see cref="GetWordsIn(IReadOnlyList{PdfQuadrilateral}, PdfOverlapRule)"/>).</returns>
    private static bool IsWordIn(PdfLayoutWord word, IReadOnlyList<PdfQuadrilateral> regions, PdfOverlapRule rule)
    {
        var letters = word.Glyphs.Where(glyph => !glyph.IsWhitespace && glyph.Letter is not null).Select(glyph => glyph.Letter!).ToList();
        if (letters.Count == 0)
        {
            return false;
        }

        var selected = letters.Count(letter => letter.IsIn(regions, rule));
        return rule switch
        {
            PdfOverlapRule.Any => selected >= 1,
            PdfOverlapRule.Contained => selected == letters.Count,
            _ => selected * 2 >= letters.Count,
        };
    }

    /// <summary>
    ///     Maps a display-space rectangle to the page-space quadrilateral it shows.
    /// </summary>
    /// <param name="region">The region in display space.</param>
    /// <returns>The page-space region.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the page's display transformation is not known or cannot be inverted.</exception>
    private PdfQuadrilateral ToPageSpace(PdfDisplayRectangle region)
    {
        if (DisplayTransform is not { } transform || !transform.TryInvert(out var inverse))
        {
            throw new InvalidOperationException("The page's display transformation is not known.");
        }

        var corners = new[]
        {
            inverse.Transform(region.X, region.Bottom),
            inverse.Transform(region.Right, region.Bottom),
            inverse.Transform(region.Right, region.Y),
            inverse.Transform(region.X, region.Y),
        };
        return new PdfQuadrilateral(corners[0], corners[1], corners[2], corners[3]);
    }
}
