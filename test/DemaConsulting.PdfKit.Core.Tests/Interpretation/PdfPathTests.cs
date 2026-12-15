using DemaConsulting.PdfKit.Interpretation;

namespace DemaConsulting.PdfKit.Core.Tests.Interpretation;

/// <summary>
///     Unit tests for the PdfPath unit (PdfPath, PdfPathSegment, PdfPathSegmentKind, and the internal PathBuilder).
/// </summary>
/// <remarks>
///     Paths are built with the builder under hand-chosen transformations, so every expected page-space point is
///     written out in the test. The matrix type is a documented dependency used as it is.
/// </remarks>
public class PdfPathTests
{
    /// <summary>
    ///     Proves that moves, lines, and the three curve forms are transformed to page space as they are added, with
    ///     the implied control points of <c>v</c> and <c>y</c> filled in.
    /// </summary>
    [Fact]
    public void PathBuilder_Segments_TransformedWithImpliedControlPoints()
    {
        // Arrange: a builder and a CTM that scales by 2 and moves by (100, 50)
        var builder = new PathBuilder();
        var transform = new PdfMatrix(2, 0, 0, 2, 100, 50);

        // Act: m, l, c, v, y, h
        builder.MoveTo(0, 0, transform);
        builder.LineTo(10, 0, transform);
        builder.CurveTo((11, 1), (12, 2), (13, 3), transform);
        builder.CurveTo(null, (14, 4), (15, 5), transform);
        builder.CurveTo((16, 6), (17, 7), (17, 7), transform);
        builder.ClosePath();
        var path = builder.Build(close: false);

        // Assert: every point doubled and moved; v starts at the current point, y ends at its control point
        Assert.Equal(
            [PdfPathSegmentKind.MoveTo, PdfPathSegmentKind.LineTo, PdfPathSegmentKind.CurveTo, PdfPathSegmentKind.CurveTo, PdfPathSegmentKind.CurveTo, PdfPathSegmentKind.ClosePath],
            path.Segments.Select(segment => segment.Kind));
        Assert.Equal(new PdfPoint(100.0, 50.0), path.Segments[0].Point1);
        Assert.Equal(new PdfPoint(120.0, 50.0), path.Segments[1].Point1);
        Assert.Equal((new PdfPoint(122.0, 52.0), new PdfPoint(124.0, 54.0), new PdfPoint(126.0, 56.0)), (path.Segments[2].Point1, path.Segments[2].Point2, path.Segments[2].Point3));
        Assert.Equal((new PdfPoint(126.0, 56.0), new PdfPoint(128.0, 58.0), new PdfPoint(130.0, 60.0)), (path.Segments[3].Point1, path.Segments[3].Point2, path.Segments[3].Point3));
        Assert.Equal((new PdfPoint(132.0, 62.0), new PdfPoint(134.0, 64.0), new PdfPoint(134.0, 64.0)), (path.Segments[4].Point1, path.Segments[4].Point2, path.Segments[4].Point3));
        Assert.Equal(0, path.Segments[5].PointCount);
        Assert.True(builder.HasCurrentPoint);
    }

    /// <summary>
    ///     Proves that a rectangle is one closed segment with its four corners in operand order and that its first
    ///     corner becomes the current point.
    /// </summary>
    [Fact]
    public void PathBuilder_Rectangle_FourCornersAndCurrentPoint()
    {
        // Arrange: a builder and a CTM that rotates by 90 degrees
        var builder = new PathBuilder();
        var transform = PdfMatrix.Rotation(90);

        // Act: a rectangle at (1, 2) of 3 by 4, then a line from its first corner
        builder.Rectangle(1, 2, 3, 4, transform);
        builder.LineTo(1, 0, PdfMatrix.Identity);
        var path = builder.Build(close: true);

        // Assert: corners (1,2) (4,2) (4,6) (1,6) rotated to (-2,1) (-2,4) (-6,4) (-6,1); the line follows; closing
        // after the line adds one close
        var rectangle = path.Segments[0];
        Assert.Equal(PdfPathSegmentKind.Rectangle, rectangle.Kind);
        Assert.Equal(4, rectangle.PointCount);
        Assert.Equal([(-2.0, 1.0), (-2.0, 4.0), (-6.0, 4.0), (-6.0, 1.0)], Enumerable.Range(0, 4).Select(rectangle.GetPoint));
        Assert.Equal(PdfPathSegmentKind.LineTo, path.Segments[1].Kind);
        Assert.Equal(PdfPathSegmentKind.ClosePath, path.Segments[2].Kind);
        Assert.Equal(3, path.Segments.Count);
    }

    /// <summary>
    ///     Proves that lines and curves need a current point, closing needs a subpath, points out of range are refused,
    ///     and clearing ends the path.
    /// </summary>
    [Fact]
    public void PathBuilder_InvalidSegments_Refused()
    {
        // Arrange: an empty builder
        var builder = new PathBuilder();

        // Act / Assert: no current point, no subpath
        Assert.False(builder.HasCurrentPoint);
        Assert.False(builder.LineTo(1, 1, PdfMatrix.Identity));
        Assert.False(builder.CurveTo((1, 1), (2, 2), (3, 3), PdfMatrix.Identity));
        Assert.False(builder.ClosePath());
        Assert.True(builder.IsEmpty);

        // Act / Assert: points that transform to infinity are refused
        var huge = new PdfMatrix(1e300, 0, 0, 1e300, 0, 0);
        Assert.False(builder.MoveTo(1e300, 0, huge));
        Assert.False(builder.Rectangle(0, 0, 1e300, 1e300, huge));
        Assert.True(builder.IsEmpty);

        // Act / Assert: closing an already closed rectangle adds nothing; clearing empties the builder
        builder.Rectangle(0, 0, 1, 1, PdfMatrix.Identity);
        Assert.Single(builder.Build(close: true).Segments);
        builder.Clear();
        Assert.True(builder.IsEmpty);
        Assert.False(builder.HasCurrentPoint);
    }

    /// <summary>
    ///     Proves that a path's bounds contain every point, control points included, and that an empty path has none.
    /// </summary>
    [Fact]
    public void PdfPath_GetBounds_AllPointsIncluded()
    {
        // Arrange: a curve whose control points stick out beyond its end points
        var path = new PdfPath(
        [
            new PdfPathSegment { Kind = PdfPathSegmentKind.MoveTo, Point1 = (0, 0) },
            new PdfPathSegment { Kind = PdfPathSegmentKind.CurveTo, Point1 = (5, 20), Point2 = (-3, 20), Point3 = (10, 0) },
            new PdfPathSegment { Kind = PdfPathSegmentKind.ClosePath },
        ]);

        // Act: the bounds
        var bounds = path.GetBounds();

        // Assert: from (-3, 0) to (10, 20); empty paths have none
        Assert.Equal(new PdfRectangle(-3, 0, 10, 20), bounds);
        Assert.Null(PdfPath.Empty.GetBounds());
        Assert.True(PdfPath.Empty.IsEmpty);
        Assert.False(path.IsEmpty);
        Assert.Equal("MoveTo (0, 0); CurveTo (5, 20) (-3, 20) (10, 0); ClosePath", path.ToString());
        Assert.Throws<ArgumentNullException>(() => new PdfPath(null!));
    }

    /// <summary>
    ///     Proves that a segment refuses indexes beyond the points its kind uses.
    /// </summary>
    [Fact]
    public void PdfPathSegment_GetPoint_OutOfRange_ThrowsArgumentOutOfRangeException()
    {
        // Arrange: a line segment, which uses one point
        var line = new PdfPathSegment { Kind = PdfPathSegmentKind.LineTo, Point1 = (1, 2) };

        // Act / Assert: index 0 is the point; -1 and 1 are refused
        Assert.Equal(new PdfPoint(1.0, 2.0), line.GetPoint(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => line.GetPoint(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => line.GetPoint(-1));
        Assert.Equal("LineTo (1, 2)", line.ToString());
    }
}
