namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The text one glyph contributes to its word, kept for the words that hold a hidden or an unmapped glyph so that
///     the text can be read again with other rules (see <see cref="WordTextRules"/>).
/// </summary>
/// <param name="Glyph">The glyph that writes the text.</param>
/// <param name="Text">The text as the analysis built it; an unmapped glyph holds the unmapped-character text.</param>
/// <param name="IsUnmapped">Whether the glyph has no Unicode text and <paramref name="Text"/> stands for it.</param>
internal readonly record struct WordTextPart(LayoutGlyph Glyph, string Text, bool IsUnmapped);
