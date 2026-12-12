namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The font statistics of a group of letters (a line or a block): the dominant font and size and how much of the
///     text is bold or italic.
/// </summary>
/// <remarks>
///     <para>
///         Consumers use these statistics to tell headings from body text (a larger dominant size or a bold block),
///         and layout analysis uses them to keep text of different sizes in separate blocks; <see cref="MonospaceRatio"/>
///         tells code and preformatted text from prose. Dominant values resist
///         outliers: <see cref="FontSize"/> is the size most letters have (sizes rounded to 0.1 point), not the mean,
///         so a drop capital or a footnote marker does not shift it; the mean is reported separately as
///         <see cref="AverageFontSize"/>.
///     </para>
///     <para>
///         Only letters with visible text (not explicit spaces) are counted, unless the group has nothing else.
///         Sizes are effective point sizes (the font size scaled by the text and current transformation matrices).
///         An immutable record with value equality, safe to share between threads.
///     </para>
/// </remarks>
/// <param name="FontName">The most common font name (subset tag removed), the first in ordinal order among equally common ones; empty when unknown or when no letter is counted.</param>
/// <param name="FontSize">The most common effective point size, rounded to 0.1 point, the smaller among equally common sizes; 0 when no letter is counted.</param>
/// <param name="AverageFontSize">The mean effective point size; 0 when no letter is counted.</param>
/// <param name="BoldRatio">The fraction of counted letters in a bold font, in [0, 1].</param>
/// <param name="ItalicRatio">The fraction of counted letters in an italic or oblique font, in [0, 1].</param>
/// <param name="LetterCount">The number of letters counted.</param>
public sealed record PdfFontStatistics(
    string FontName,
    double FontSize,
    double AverageFontSize,
    double BoldRatio,
    double ItalicRatio,
    int LetterCount)
{
    /// <summary>
    ///     Gets the statistics of a group with no letters.
    /// </summary>
    public static PdfFontStatistics Empty { get; } = new(string.Empty, 0.0, 0.0, 0.0, 0.0, 0);

    /// <summary>
    ///     Gets the fraction of counted letters in a monospace (fixed-pitch) font, in [0, 1]; 0 by default.
    /// </summary>
    /// <remarks>
    ///     A font is monospace when its font descriptor sets the fixed-pitch flag, when it is one of the Courier
    ///     standard fonts, when its name marks it (<c>Courier</c>, <c>Mono</c>, <c>Consolas</c>, and similar), or, as a
    ///     fallback for a font with none of these, when its letters on the page all advance by the same width (at
    ///     least 16 letters of at least 5 distinct characters, within 2 percent, including narrow and wide
    ///     characters). A line or block that is code or preformatted text therefore has a ratio near 1.
    /// </remarks>
    public double MonospaceRatio { get; init; }

    /// <summary>
    ///     Gets a value indicating whether most counted letters (more than half) are in a monospace font.
    /// </summary>
    public bool IsMonospace => MonospaceRatio > 0.5;

    /// <summary>
    ///     Gets a value indicating whether most counted letters (more than half) are bold.
    /// </summary>
    public bool IsBold => BoldRatio > 0.5;

    /// <summary>
    ///     Gets a value indicating whether most counted letters (more than half) are italic.
    /// </summary>
    public bool IsItalic => ItalicRatio > 0.5;

    /// <summary>
    ///     Computes the statistics of a group of glyphs.
    /// </summary>
    /// <remarks>
    ///     Whitespace glyphs are counted only when the group has no other glyph, so the spaces between words do not
    ///     dilute the statistics.
    /// </remarks>
    /// <param name="glyphs">The glyphs; must not be null.</param>
    /// <returns>The statistics, or <see cref="Empty"/> for no glyph.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="glyphs"/> is null.</exception>
    internal static PdfFontStatistics From(IEnumerable<LayoutGlyph> glyphs)
    {
        ArgumentNullException.ThrowIfNull(glyphs);

        // Count the visible glyphs, or the whitespace glyphs when there is nothing else
        var all = glyphs.ToList();
        var counted = all.Where(glyph => !glyph.IsWhitespace).ToList();
        if (counted.Count == 0)
        {
            counted = all;
        }

        if (counted.Count == 0)
        {
            return Empty;
        }

        // The dominant font name by count, ties to the first name in ordinal order
        var fontName = counted
            .GroupBy(glyph => glyph.FontName, StringComparer.Ordinal)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.Ordinal)
            .First().Key;

        // The dominant and mean sizes and the style ratios
        var count = counted.Count;
        return new PdfFontStatistics(
            fontName,
            LayoutGeometry.WeightedMode(counted.Select(glyph => (glyph.Size, 1.0))),
            counted.Sum(glyph => glyph.Size) / count,
            (double)counted.Count(glyph => glyph.IsBold) / count,
            (double)counted.Count(glyph => glyph.IsItalic) / count,
            count)
        {
            MonospaceRatio = (double)counted.Count(glyph => glyph.IsMonospace) / count,
        };
    }
}
