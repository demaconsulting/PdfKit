namespace DemaConsulting.PdfKit.Content;

/// <summary>
///     One element of a <see cref="GlyphRunSegment"/>: a glyph of the run or a <c>TJ</c> position adjustment.
/// </summary>
/// <remarks>
///     The layout of a glyph run is a pure computation, kept apart from the writing of operators so that it can be
///     verified on its own. An immutable value.
/// </remarks>
/// <param name="GlyphIndex">The index of the glyph in the run; −1 for an adjustment.</param>
/// <param name="Adjustment">
///     The <c>TJ</c> adjustment in glyph space units (subtracted from the position, so positive moves left); 0 for a
///     glyph.
/// </param>
internal readonly record struct GlyphRunElement(int GlyphIndex, double Adjustment)
{
    /// <summary>
    ///     Gets a value indicating whether the element is a glyph rather than an adjustment.
    /// </summary>
    public bool IsGlyph => GlyphIndex >= 0;

    /// <summary>
    ///     Creates the element of a glyph.
    /// </summary>
    /// <param name="index">The index of the glyph in the run; not negative.</param>
    /// <returns>The element.</returns>
    public static GlyphRunElement Glyph(int index) => new(index, 0);

    /// <summary>
    ///     Creates an adjustment element.
    /// </summary>
    /// <param name="adjustment">The <c>TJ</c> adjustment in glyph space units; positive moves the next glyph left.</param>
    /// <returns>The element.</returns>
    public static GlyphRunElement Adjust(double adjustment) => new(-1, adjustment);
}

/// <summary>
///     A part of a laid-out glyph run whose glyphs share one vertical offset, shown with one <c>TJ</c> operator at
///     that text rise.
/// </summary>
/// <remarks>
///     <see cref="PdfGlyphRun.Layout"/> starts a new segment wherever the vertical offset changes, because the text
///     rise (<c>Ts</c>) applies to a whole text-showing operator. An immutable value once the layout has returned.
/// </remarks>
/// <param name="Y">The vertical offset of the segment's glyphs in glyph space units; positive upwards.</param>
/// <param name="Elements">The glyphs and adjustments of the segment, in drawing order.</param>
internal sealed record GlyphRunSegment(double Y, IReadOnlyList<GlyphRunElement> Elements);
