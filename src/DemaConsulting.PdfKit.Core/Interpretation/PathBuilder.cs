namespace DemaConsulting.PdfKit.Interpretation;

/// <summary>
///     Builds the current path of content interpretation from the path construction operators, transforming every
///     point to page space as it is added.
/// </summary>
/// <remarks>
///     <para>
///         The builder keeps the current point and the start of the current subpath in user space, because <c>v</c>,
///         <c>y</c>, and <c>h</c> refer to them, and stores segments in page space through the transformation given
///         with each operator (content cannot change the transformation inside a path object, so one matrix applies
///         to the whole path in valid content). A point whose transformation is not a finite number is refused, so a
///         <see cref="PdfPath"/> never holds infinities.
///     </para>
///     <para>
///         Not thread-safe; one builder belongs to one running content stream.
///     </para>
/// </remarks>
internal sealed class PathBuilder
{
    /// <summary>
    ///     The segments of the path so far, in page space.
    /// </summary>
    private readonly List<PdfPathSegment> _segments = [];

    /// <summary>
    ///     The current point in user space, or null when there is none.
    /// </summary>
    private (double X, double Y)? _currentPoint;

    /// <summary>
    ///     The start of the current subpath in user space, or null when there is none.
    /// </summary>
    private (double X, double Y)? _subpathStart;

    /// <summary>
    ///     Gets a value indicating whether the path has a current point, which lines and curves need.
    /// </summary>
    public bool HasCurrentPoint => _currentPoint is not null;

    /// <summary>
    ///     Gets a value indicating whether the path has no segments.
    /// </summary>
    public bool IsEmpty => _segments.Count == 0;

    /// <summary>
    ///     Begins a new subpath (<c>m</c>).
    /// </summary>
    /// <param name="x">The x coordinate in user space.</param>
    /// <param name="y">The y coordinate in user space.</param>
    /// <param name="transform">The current transformation matrix.</param>
    /// <returns><see langword="true"/> when the point was added; false when it is out of range.</returns>
    public bool MoveTo(double x, double y, PdfMatrix transform)
    {
        if (!TryTransform(transform, x, y, out var point))
        {
            return false;
        }

        _segments.Add(new PdfPathSegment { Kind = PdfPathSegmentKind.MoveTo, Point1 = point });
        _currentPoint = (x, y);
        _subpathStart = (x, y);
        return true;
    }

    /// <summary>
    ///     Adds a straight line from the current point (<c>l</c>).
    /// </summary>
    /// <remarks>Callers check <see cref="HasCurrentPoint"/> first.</remarks>
    /// <param name="x">The x coordinate of the end point in user space.</param>
    /// <param name="y">The y coordinate of the end point in user space.</param>
    /// <param name="transform">The current transformation matrix.</param>
    /// <returns><see langword="true"/> when the line was added; false when there is no current point or the point is out of range.</returns>
    public bool LineTo(double x, double y, PdfMatrix transform)
    {
        if (_currentPoint is null || !TryTransform(transform, x, y, out var point))
        {
            return false;
        }

        _segments.Add(new PdfPathSegment { Kind = PdfPathSegmentKind.LineTo, Point1 = point });
        _currentPoint = (x, y);
        return true;
    }

    /// <summary>
    ///     Adds a cubic Bézier curve from the current point (<c>c</c>; <c>v</c> passes the current point as the first
    ///     control point and <c>y</c> the end point as the second).
    /// </summary>
    /// <param name="control1">The first control point in user space, or null for the current point (<c>v</c>).</param>
    /// <param name="control2">The second control point in user space.</param>
    /// <param name="end">The end point in user space.</param>
    /// <param name="transform">The current transformation matrix.</param>
    /// <returns><see langword="true"/> when the curve was added; false when there is no current point or a point is out of range.</returns>
    public bool CurveTo((double X, double Y)? control1, (double X, double Y) control2, (double X, double Y) end, PdfMatrix transform)
    {
        if (_currentPoint is not { } current)
        {
            return false;
        }

        var first = control1 ?? current;
        if (!TryTransform(transform, first.X, first.Y, out var point1) ||
            !TryTransform(transform, control2.X, control2.Y, out var point2) ||
            !TryTransform(transform, end.X, end.Y, out var point3))
        {
            return false;
        }

        _segments.Add(new PdfPathSegment { Kind = PdfPathSegmentKind.CurveTo, Point1 = point1, Point2 = point2, Point3 = point3 });
        _currentPoint = end;
        return true;
    }

    /// <summary>
    ///     Closes the current subpath (<c>h</c>): the current point returns to the subpath's start.
    /// </summary>
    /// <returns><see langword="true"/> when a subpath was closed; false when there is none.</returns>
    public bool ClosePath()
    {
        if (_subpathStart is null)
        {
            return false;
        }

        _segments.Add(new PdfPathSegment { Kind = PdfPathSegmentKind.ClosePath });
        _currentPoint = _subpathStart;
        return true;
    }

    /// <summary>
    ///     Adds a rectangle as a closed subpath of its own (<c>re</c>); the current point becomes its first corner.
    /// </summary>
    /// <param name="x">The x coordinate of the first corner in user space.</param>
    /// <param name="y">The y coordinate of the first corner in user space.</param>
    /// <param name="width">The width in user space; may be negative.</param>
    /// <param name="height">The height in user space; may be negative.</param>
    /// <param name="transform">The current transformation matrix.</param>
    /// <returns><see langword="true"/> when the rectangle was added; false when a corner is out of range.</returns>
    public bool Rectangle(double x, double y, double width, double height, PdfMatrix transform)
    {
        if (!TryTransform(transform, x, y, out var corner1) ||
            !TryTransform(transform, x + width, y, out var corner2) ||
            !TryTransform(transform, x + width, y + height, out var corner3) ||
            !TryTransform(transform, x, y + height, out var corner4))
        {
            return false;
        }

        _segments.Add(new PdfPathSegment
        {
            Kind = PdfPathSegmentKind.Rectangle,
            Point1 = corner1,
            Point2 = corner2,
            Point3 = corner3,
            Point4 = corner4,
        });
        _currentPoint = (x, y);
        _subpathStart = (x, y);
        return true;
    }

    /// <summary>
    ///     Returns the path built so far, without clearing it.
    /// </summary>
    /// <param name="close">Whether to close the last subpath first (the closing painting operators <c>s</c>, <c>b</c>, <c>b*</c>).</param>
    /// <returns>A new immutable path.</returns>
    public PdfPath Build(bool close)
    {
        if (close && _subpathStart is not null && (_segments.Count == 0 || _segments[^1].Kind is not (PdfPathSegmentKind.ClosePath or PdfPathSegmentKind.Rectangle)))
        {
            _segments.Add(new PdfPathSegment { Kind = PdfPathSegmentKind.ClosePath });
        }

        return new PdfPath(_segments);
    }

    /// <summary>
    ///     Ends the path: removes all segments and the current point, as painting operators do.
    /// </summary>
    public void Clear()
    {
        _segments.Clear();
        _currentPoint = null;
        _subpathStart = null;
    }

    /// <summary>
    ///     Transforms a point, refusing results that are not finite.
    /// </summary>
    /// <param name="transform">The matrix.</param>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <param name="point">The transformed point.</param>
    /// <returns><see langword="true"/> when both coordinates are finite.</returns>
    internal static bool TryTransform(PdfMatrix transform, double x, double y, out (double X, double Y) point)
    {
        point = transform.Transform(x, y);
        return double.IsFinite(point.X) && double.IsFinite(point.Y);
    }
}
