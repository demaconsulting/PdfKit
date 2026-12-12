namespace DemaConsulting.PdfKit;

/// <summary>
///     The rule that decides whether a letter (or a word made of letters) lies "in" a region such as the quadrilaterals
///     of a highlight or the rectangle of a link.
/// </summary>
/// <remarks>
///     <para>
///         The rule compares the glyph box of a letter (<see cref="PdfLetter.Quad"/>, a quadrilateral that follows the
///         letter's own rotation) with the region, which is a convex quadrilateral (see
///         <see cref="PdfLetter.IsIn(PdfQuadrilateral, PdfOverlapRule)"/>). The boundary of the region belongs to it, and
///         comparisons tolerate a rounding error of about a billionth, so a letter that exactly touches an edge or
///         covers exactly half of the region counts as written in the rule.
///     </para>
///     <para>
///         <b>Choosing.</b> <see cref="Center"/> is the default: it is cheap, it needs no area computation, and a letter
///         can only be in one of two regions that share an edge, so adjacent highlights (one per line) never quote a
///         letter twice. Use <see cref="HalfArea"/> when the regions are small compared with the letters, and
///         <see cref="Any"/> or <see cref="Contained"/> to widen or narrow the selection.
///     </para>
/// </remarks>
public enum PdfOverlapRule
{
    /// <summary>
    ///     The center of the letter's glyph box (the average of its four corners) lies in the region. The default.
    /// </summary>
    Center = 0,

    /// <summary>
    ///     At least half of the area of the letter's glyph box lies in the region. A letter whose box has no area
    ///     (a zero-width glyph) falls back to <see cref="Center"/>.
    /// </summary>
    HalfArea = 1,

    /// <summary>
    ///     The letter's glyph box and the region share some area; touching along an edge or at a corner does not count.
    ///     A letter whose box has no area falls back to <see cref="Center"/>.
    /// </summary>
    Any = 2,

    /// <summary>
    ///     The whole glyph box lies in the region. A letter whose box has no area falls back to <see cref="Center"/>.
    /// </summary>
    Contained = 3,
}
