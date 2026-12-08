namespace DemaConsulting.PdfKit;

/// <summary>
///     The kind of glyph outlines an embedded font has, which decides how it is embedded in a document.
/// </summary>
/// <remarks>
///     TrueType outlines are embedded as a <c>CIDFontType2</c> font with a <c>/FontFile2</c> program, subset to the
///     glyphs the document shows unless the font's license forbids subsetting. CFF outlines (OpenType fonts whose
///     file starts with <c>OTTO</c>) are embedded whole as a <c>CIDFontType0</c> font with a <c>/FontFile3</c>
///     program of subtype <c>OpenType</c>.
/// </remarks>
public enum PdfFontOutlineFormat
{
    /// <summary>
    ///     Quadratic TrueType outlines in the <c>glyf</c> and <c>loca</c> tables.
    /// </summary>
    TrueType,

    /// <summary>
    ///     Cubic Compact Font Format outlines in the <c>CFF </c> table.
    /// </summary>
    Cff,
}
