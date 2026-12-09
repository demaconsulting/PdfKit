namespace DemaConsulting.PdfKit;

/// <summary>
///     The kinds of segment of a <see cref="PdfPath"/>, one per path construction operator (ISO 32000-2 §8.5.2).
/// </summary>
public enum PdfPathSegmentKind
{
    /// <summary>
    ///     Begins a subpath at <see cref="PdfPathSegment.Point1"/> (<c>m</c>).
    /// </summary>
    MoveTo,

    /// <summary>
    ///     A straight line to <see cref="PdfPathSegment.Point1"/> (<c>l</c>).
    /// </summary>
    LineTo,

    /// <summary>
    ///     A cubic Bézier curve with control points <see cref="PdfPathSegment.Point1"/> and
    ///     <see cref="PdfPathSegment.Point2"/> to <see cref="PdfPathSegment.Point3"/> (<c>c</c>, <c>v</c>, and
    ///     <c>y</c>, whose implied control point is filled in).
    /// </summary>
    CurveTo,

    /// <summary>
    ///     Closes the current subpath with a line back to its start (<c>h</c>, and the closing painting operators).
    /// </summary>
    ClosePath,

    /// <summary>
    ///     A rectangle as a closed subpath of its own: corners <see cref="PdfPathSegment.Point1"/> to
    ///     <see cref="PdfPathSegment.Point4"/>, in the order (x, y), (x + w, y), (x + w, y + h), (x, y + h) of the
    ///     <c>re</c> operands.
    /// </summary>
    Rectangle,
}
