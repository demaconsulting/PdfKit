namespace DemaConsulting.PdfKit;

/// <summary>
///     The font-wide metrics of a font, in glyph space units (1/1000 of the font size).
/// </summary>
/// <remarks>
///     <para>
///         Layout code uses these values to place lines and decorations: the ascent and descent bound a line of
///         text, the cap height and x-height align text with graphics, and the underline values position an
///         underline. Multiply a value by the font size and divide by 1000 to get points; for example Helvetica's
///         ascent of 718 is 8.616 points at 12 points.
///     </para>
///     <para>
///         The values come from the font's own metrics (the Adobe font metrics files for the standard 14 fonts).
///         When the metrics do not state a value, the font documents how it is derived; for example Symbol and
///         ZapfDingbats state no ascent or descent, so the top and bottom of their bounding box are used. The record
///         is immutable and thread-safe.
///     </para>
/// </remarks>
public sealed record PdfFontMetrics
{
    /// <summary>
    ///     Gets the maximum height above the baseline reached by the font's glyphs; positive.
    /// </summary>
    public required double Ascent { get; init; }

    /// <summary>
    ///     Gets the maximum depth below the baseline reached by the font's glyphs; zero or negative.
    /// </summary>
    public required double Descent { get; init; }

    /// <summary>
    ///     Gets the height of flat capital letters above the baseline.
    /// </summary>
    public required double CapHeight { get; init; }

    /// <summary>
    ///     Gets the height of flat lowercase letters (such as x) above the baseline; zero when the font has none.
    /// </summary>
    public required double XHeight { get; init; }

    /// <summary>
    ///     Gets the smallest rectangle enclosing every glyph of the font when all glyphs are drawn at the origin.
    /// </summary>
    public required PdfRectangle BoundingBox { get; init; }

    /// <summary>
    ///     Gets the angle, in degrees counterclockwise from the vertical, of the dominant vertical strokes; negative
    ///     for fonts that slope to the right, such as italics.
    /// </summary>
    public required double ItalicAngle { get; init; }

    /// <summary>
    ///     Gets a value indicating whether every glyph of the font has the same width.
    /// </summary>
    public required bool IsFixedPitch { get; init; }

    /// <summary>
    ///     Gets the distance from the baseline to the center of an underline; negative below the baseline.
    /// </summary>
    public required double UnderlinePosition { get; init; }

    /// <summary>
    ///     Gets the thickness of an underline.
    /// </summary>
    public required double UnderlineThickness { get; init; }
}
