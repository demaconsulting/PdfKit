namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The superscript and subscript classification of <see cref="LineGrouper"/>.
/// </summary>
/// <remarks>
///     <para>
///         After a line's words are fixed, each word is compared with the line's reference text. The reference size
///         <c>R</c> is the line's dominant glyph size (the size most visible glyphs have, rounded to 0.1 point, the
///         larger size when two are equally common, so a few small script glyphs do not shift it). The reference words are the words with visible text and a size of at least
///         0.9 <c>R</c>, and the reference baseline <c>B</c> is the median baseline of the reference words. A word
///         with visible text is then a script when both gates hold:
///     </para>
///     <list type="number">
///         <item><description>
///             its size is at most <see cref="PdfLineOptions.ScriptMaxSizeRatio"/> times <c>R</c> (default 0.85), and
///         </description></item>
///         <item><description>
///             its baseline is at least <see cref="PdfLineOptions.ScriptMinShiftRatio"/> times <c>R</c> (default 0.15)
///             away from <c>B</c>: a raised word (smaller position across the baseline) is a
///             <see cref="PdfBaselineShift.Superscript"/>, a lowered one a <see cref="PdfBaselineShift.Subscript"/>.
///         </description></item>
///     </list>
///     <para>
///         Every other word is <see cref="PdfBaselineShift.None"/>: same-size raised text, words of equal size, small
///         capitals, and a line of small text (it is its own reference). A line without a reference word classifies
///         nothing. Text rise and matrix offsets both move a letter's origin, so the baseline offset already holds the
///         text-rise signal and tagged and untagged pages are classified alike. A script shifted less than the word
///         grouping tolerance stays inside the word of its base text, which then is not a script.
///     </para>
/// </remarks>
internal static partial class LineGrouper
{
    /// <summary>
    ///     The smallest size of a reference word, as a ratio of the line's dominant size.
    /// </summary>
    private const double ReferenceSizeRatio = 0.9;

    /// <summary>
    ///     Classifies the words of a line as superscript, subscript, or neither, and builds the line.
    /// </summary>
    /// <param name="words">The words of the line, ordered along the baseline.</param>
    /// <param name="options">The line options.</param>
    /// <returns>The line.</returns>
    private static PdfLayoutLine BuildLine(List<PdfLayoutWord> words, PdfLineOptions options)
    {
        ClassifyScripts(words, options);
        return new PdfLayoutLine(words);
    }

    /// <summary>
    ///     Sets the <see cref="PdfLayoutWord.BaselineShift"/> of every word of a line.
    /// </summary>
    /// <param name="words">The words of the line.</param>
    /// <param name="options">The line options.</param>
    private static void ClassifyScripts(List<PdfLayoutWord> words, PdfLineOptions options)
    {
        // Reset first, so words grouped again with other options never keep an earlier classification
        foreach (var word in words)
        {
            word.BaselineShift = PdfBaselineShift.None;
        }

        if (!options.DetectBaselineShift || words.Count < 2)
        {
            return;
        }

        // Find the dominant size (ties go to the larger size, so a short base word is not outvoted by its script) and
        // the reference baseline of the words that have the dominant size
        var visible = words.Where(word => !word.IsBlank).ToList();
        var dominant = visible
            .SelectMany(word => word.Glyphs)
            .Where(glyph => !glyph.IsWhitespace)
            .GroupBy(glyph => Math.Round(glyph.Size, 1))
            .OrderByDescending(group => group.Count())
            .ThenByDescending(group => group.Key)
            .Select(group => group.Key)
            .FirstOrDefault();
        var reference = visible.Where(word => word.Size >= ReferenceSizeRatio * dominant).ToList();
        if (dominant <= 0.0 || reference.Count == 0)
        {
            return;
        }

        var baseline = LayoutGeometry.Median(reference.Select(word => word.Baseline));

        // A small word clearly off the reference baseline is a script; smaller position across the baseline is up
        var maxSize = options.ScriptMaxSizeRatio * dominant;
        var minShift = options.ScriptMinShiftRatio * dominant;
        foreach (var word in visible)
        {
            var shift = word.Baseline - baseline;
            if (word.Size <= maxSize && Math.Abs(shift) >= minShift)
            {
                word.BaselineShift = shift < 0.0 ? PdfBaselineShift.Superscript : PdfBaselineShift.Subscript;
            }
        }
    }
}
