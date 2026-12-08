namespace DemaConsulting.PdfKit;

/// <summary>
///     The shape at the open ends of stroked paths (ISO 32000-2 §8.4.3.3), the operand of the <c>J</c> operator.
/// </summary>
public enum PdfLineCap
{
    /// <summary>
    ///     The stroke is squared off at the endpoint (operand 0, the default).
    /// </summary>
    Butt = 0,

    /// <summary>
    ///     A semicircle with the line width as diameter is drawn around the endpoint (operand 1).
    /// </summary>
    Round = 1,

    /// <summary>
    ///     The stroke continues half the line width beyond the endpoint and is squared off (operand 2).
    /// </summary>
    ProjectingSquare = 2,
}

/// <summary>
///     The shape at the corners of stroked paths (ISO 32000-2 §8.4.3.4), the operand of the <c>j</c> operator.
/// </summary>
public enum PdfLineJoin
{
    /// <summary>
    ///     The outer edges are extended until they meet, within the miter limit (operand 0, the default).
    /// </summary>
    Miter = 0,

    /// <summary>
    ///     A circular arc is drawn around the corner (operand 1).
    /// </summary>
    Round = 1,

    /// <summary>
    ///     The corner is cut off with a straight line (operand 2).
    /// </summary>
    Bevel = 2,
}

/// <summary>
///     The rule that decides which points are inside a path when it is filled or used as a clipping path
///     (ISO 32000-2 §8.5.3.3).
/// </summary>
public enum PdfFillRule
{
    /// <summary>
    ///     The nonzero winding number rule: <c>f</c>, <c>B</c>, <c>b</c>, and <c>W</c>.
    /// </summary>
    NonZeroWinding,

    /// <summary>
    ///     The even-odd rule: <c>f*</c>, <c>B*</c>, <c>b*</c>, and <c>W*</c>.
    /// </summary>
    EvenOdd,
}

/// <summary>
///     Whether shown text is filled, stroked, added to the clipping path, or invisible (ISO 32000-2 §9.3.6), the
///     operand of the <c>Tr</c> operator.
/// </summary>
public enum PdfTextRenderingMode
{
    /// <summary>
    ///     Fill the glyphs (operand 0, the default).
    /// </summary>
    Fill = 0,

    /// <summary>
    ///     Stroke the glyph outlines (operand 1).
    /// </summary>
    Stroke = 1,

    /// <summary>
    ///     Fill, then stroke the glyphs (operand 2).
    /// </summary>
    FillStroke = 2,

    /// <summary>
    ///     Neither fill nor stroke: the text is invisible but still selectable and searchable (operand 3).
    /// </summary>
    Invisible = 3,

    /// <summary>
    ///     Fill the glyphs and add them to the clipping path (operand 4).
    /// </summary>
    FillClip = 4,

    /// <summary>
    ///     Stroke the glyphs and add them to the clipping path (operand 5).
    /// </summary>
    StrokeClip = 5,

    /// <summary>
    ///     Fill and stroke the glyphs and add them to the clipping path (operand 6).
    /// </summary>
    FillStrokeClip = 6,

    /// <summary>
    ///     Add the glyphs to the clipping path only (operand 7).
    /// </summary>
    Clip = 7,
}
