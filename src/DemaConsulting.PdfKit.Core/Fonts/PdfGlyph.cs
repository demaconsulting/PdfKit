namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     One glyph of a font as a content stream shows it: the character code that selects it and its advance width.
/// </summary>
/// <remarks>
///     The code is what a text-showing operator writes; its length is fixed per font kind: one byte for the simple
///     fonts (the standard 14 fonts) and two bytes for the composite fonts that the TrueType support will add. The
///     width is in glyph space units (1/1000 of the font size), so callers scale it by the font size. The value is
///     immutable and thread-safe.
/// </remarks>
/// <param name="Code">The character code; less than 256 for one-byte codes, less than 65536 for two-byte codes.</param>
/// <param name="CodeLength">The number of bytes the code occupies in a content stream: 1 or 2.</param>
/// <param name="Width">The advance width in 1/1000 of the font size.</param>
internal readonly record struct PdfGlyph(uint Code, int CodeLength, double Width);
