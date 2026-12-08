namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     The metrics read from an Adobe Font Metrics (AFM) file: the font-wide values, the character metrics, and the
///     kerning pairs.
/// </summary>
/// <remarks>
///     The record keeps the values as the file states them, in glyph space units (1/1000 of the font size), with
///     the optional global values left null when absent, so that the font that uses it decides how to derive missing
///     values. It is immutable and thread-safe.
/// </remarks>
internal sealed record AfmFontMetrics
{
    /// <summary>
    ///     Gets the PostScript name of the font (<c>FontName</c>).
    /// </summary>
    public required string FontName { get; init; }

    /// <summary>
    ///     Gets the font bounding box (<c>FontBBox</c>).
    /// </summary>
    public required AfmBoundingBox FontBoundingBox { get; init; }

    /// <summary>
    ///     Gets the italic angle in degrees (<c>ItalicAngle</c>); 0 when absent.
    /// </summary>
    public required double ItalicAngle { get; init; }

    /// <summary>
    ///     Gets a value indicating whether all glyphs have the same width (<c>IsFixedPitch</c>); false when absent.
    /// </summary>
    public required bool IsFixedPitch { get; init; }

    /// <summary>
    ///     Gets the underline position (<c>UnderlinePosition</c>); 0 when absent.
    /// </summary>
    public required double UnderlinePosition { get; init; }

    /// <summary>
    ///     Gets the underline thickness (<c>UnderlineThickness</c>); 0 when absent.
    /// </summary>
    public required double UnderlineThickness { get; init; }

    /// <summary>
    ///     Gets the cap height (<c>CapHeight</c>), or null when the file does not state it.
    /// </summary>
    public required double? CapHeight { get; init; }

    /// <summary>
    ///     Gets the x-height (<c>XHeight</c>), or null when the file does not state it.
    /// </summary>
    public required double? XHeight { get; init; }

    /// <summary>
    ///     Gets the ascender (<c>Ascender</c>), or null when the file does not state it.
    /// </summary>
    public required double? Ascender { get; init; }

    /// <summary>
    ///     Gets the descender (<c>Descender</c>), or null when the file does not state it.
    /// </summary>
    public required double? Descender { get; init; }

    /// <summary>
    ///     Gets the character metrics in file order, including the unencoded characters (code −1).
    /// </summary>
    public required IReadOnlyList<AfmCharacterMetric> Characters { get; init; }

    /// <summary>
    ///     Gets the kerning pairs in file order; empty when the file has none.
    /// </summary>
    public required IReadOnlyList<AfmKernPair> KernPairs { get; init; }
}

/// <summary>
///     A bounding box as an AFM file states it: lower-left and upper-right corners in glyph space units.
/// </summary>
/// <param name="Left">The lower-left x coordinate.</param>
/// <param name="Bottom">The lower-left y coordinate.</param>
/// <param name="Right">The upper-right x coordinate.</param>
/// <param name="Top">The upper-right y coordinate.</param>
internal readonly record struct AfmBoundingBox(double Left, double Bottom, double Right, double Top);

/// <summary>
///     The metrics of one character of an AFM file.
/// </summary>
/// <param name="Code">The code in the font's built-in encoding (<c>C</c>), or −1 when the glyph is unencoded.</param>
/// <param name="Name">The glyph name (<c>N</c>).</param>
/// <param name="Width">The horizontal advance (<c>WX</c>) in glyph space units.</param>
internal readonly record struct AfmCharacterMetric(int Code, string Name, double Width);

/// <summary>
///     One kerning pair of an AFM file (<c>KPX</c>).
/// </summary>
/// <param name="Left">The glyph name of the first glyph.</param>
/// <param name="Right">The glyph name of the second glyph.</param>
/// <param name="Adjustment">
///     The adjustment added to the advance of the first glyph, in glyph space units; negative to move closer.
/// </param>
internal readonly record struct AfmKernPair(string Left, string Right, double Adjustment);
