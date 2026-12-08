namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     One glyph of a font as a content stream shows it: the character code that selects it, its advance width, and
///     the text it shows.
/// </summary>
/// <remarks>
///     <para>
///         The code is what a text-showing operator writes; its length is fixed per font kind: one byte for the
///         simple fonts (the standard 14 fonts) and two bytes for the composite fonts of embedded fonts, whose code is
///         the glyph ID (Identity-H encoding). The width is in glyph space units (1/1000 of the font size), so callers
///         scale it by the font size.
///     </para>
///     <para>
///         <see cref="Text"/> is the Unicode text the glyph shows, which an embedded font records for its ToUnicode
///         map so that the saved text can be extracted, searched, and copied. It is not a positional parameter, so
///         the fonts that need no text construct glyphs unchanged. The value is immutable and thread-safe.
///     </para>
/// </remarks>
/// <param name="Code">The character code; less than 256 for one-byte codes, less than 65536 for two-byte codes.</param>
/// <param name="CodeLength">The number of bytes the code occupies in a content stream: 1 or 2.</param>
/// <param name="Width">The advance width in 1/1000 of the font size.</param>
internal readonly record struct PdfGlyph(uint Code, int CodeLength, double Width)
{
    /// <summary>
    ///     Gets the Unicode text the glyph shows, for the ToUnicode map of an embedded font.
    /// </summary>
    /// <remarks>
    ///     Set by embedded fonts to the character a glyph was mapped from; <see langword="null"/> for the standard
    ///     fonts (which need no ToUnicode map), for the substitute glyph of a character the font lacks, and for
    ///     glyphs that carry no text of their own.
    /// </remarks>
    public string? Text { get; init; }
}
