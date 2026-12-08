namespace DemaConsulting.PdfKit;

/// <summary>
///     The displacement of one glyph of a <see cref="PdfGlyphRun"/> from the position its pen would give it, in
///     glyph space units (1/1000 em).
/// </summary>
/// <remarks>
///     <para>
///         Shaping engines report such offsets to place combining marks over their base glyphs, to kern pairs that
///         the font's <c>GPOS</c> table positions, and to raise or lower glyphs in scripts with vertical positioning.
///         Offsets move only the glyph they belong to: the pen, and therefore every later glyph, still advances by
///         the glyph's advance. A positive <see cref="X"/> moves the glyph right and a positive <see cref="Y"/>
///         moves it up, in the direction of the text.
///     </para>
///     <para>
///         Values are in thousandths of the font size, like <see cref="PdfFontMetrics"/> and <see cref="PdfTextItem"/>
///         adjustments; convert from font units by multiplying by 1000 / <see cref="PdfEmbeddedFont.UnitsPerEm"/>.
///         Nothing is checked here; <see cref="PdfGlyphRun"/> refuses values that are not finite. An immutable value,
///         thread-safe; the default value is no displacement.
///     </para>
/// </remarks>
/// <param name="X">The horizontal displacement in glyph space units; positive to the right.</param>
/// <param name="Y">The vertical displacement in glyph space units; positive upwards.</param>
public readonly record struct PdfGlyphOffset(double X, double Y);
