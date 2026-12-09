using System.Globalization;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One segment of a <see cref="PdfPath"/>, with its points in page space.
/// </summary>
/// <remarks>
///     Which points a segment uses depends on its <see cref="Kind"/>: one for <see cref="PdfPathSegmentKind.MoveTo"/>
///     and <see cref="PdfPathSegmentKind.LineTo"/>, three for <see cref="PdfPathSegmentKind.CurveTo"/> (two control
///     points and the end point), four for <see cref="PdfPathSegmentKind.Rectangle"/>, none for
///     <see cref="PdfPathSegmentKind.ClosePath"/>; unused points are (0, 0). An immutable value.
/// </remarks>
public readonly record struct PdfPathSegment
{
    /// <summary>
    ///     Gets the kind of segment.
    /// </summary>
    public PdfPathSegmentKind Kind { get; init; }

    /// <summary>
    ///     Gets the first point: the point of a move or line, the first control point of a curve, or the first corner
    ///     of a rectangle.
    /// </summary>
    public (double X, double Y) Point1 { get; init; }

    /// <summary>
    ///     Gets the second point: the second control point of a curve, or the second corner of a rectangle.
    /// </summary>
    public (double X, double Y) Point2 { get; init; }

    /// <summary>
    ///     Gets the third point: the end point of a curve, or the third corner of a rectangle.
    /// </summary>
    public (double X, double Y) Point3 { get; init; }

    /// <summary>
    ///     Gets the fourth point: the fourth corner of a rectangle.
    /// </summary>
    public (double X, double Y) Point4 { get; init; }

    /// <summary>
    ///     Gets the number of points the segment's kind uses.
    /// </summary>
    public int PointCount => Kind switch
    {
        PdfPathSegmentKind.MoveTo or PdfPathSegmentKind.LineTo => 1,
        PdfPathSegmentKind.CurveTo => 3,
        PdfPathSegmentKind.Rectangle => 4,
        _ => 0,
    };

    /// <summary>
    ///     Gets one of the points the segment uses.
    /// </summary>
    /// <param name="index">The zero-based index, less than <see cref="PointCount"/>.</param>
    /// <returns>The point.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> is out of range.</exception>
    public (double X, double Y) GetPoint(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, PointCount);
        return index switch
        {
            0 => Point1,
            1 => Point2,
            2 => Point3,
            _ => Point4,
        };
    }

    /// <summary>
    ///     Describes the segment, for diagnostics.
    /// </summary>
    /// <returns>The kind and the points it uses, for example <c>LineTo (10, 20)</c>.</returns>
    public override string ToString()
    {
        var segment = this;
        var points = Enumerable.Range(0, PointCount)
            .Select(index => string.Create(CultureInfo.InvariantCulture, $"({segment.GetPoint(index).X}, {segment.GetPoint(index).Y})"));
        return $"{Kind} {string.Join(' ', points)}".TrimEnd();
    }
}
