using System.Globalization;

namespace DemaConsulting.PdfKit.Core.Tests.Foundation;

/// <summary>
///     Unit tests for <see cref="PdfPoint"/>.
/// </summary>
public class PdfPointTests
{
    /// <summary>
    ///     Proves that a point has value equality and deconstructs into its coordinates.
    /// </summary>
    [Fact]
    public void PdfPoint_Equality_SameCoordinates_EqualAndDeconstructs()
    {
        // Arrange
        var point = new PdfPoint(3.5, -4);

        // Act
        var (x, y) = point;

        // Assert: equal by value; the default value is the origin
        Assert.Equal(new PdfPoint(3.5, -4), point);
        Assert.NotEqual(new PdfPoint(3.5, 4), point);
        Assert.Equal(3.5, x);
        Assert.Equal(-4, y);
        Assert.Equal(new PdfPoint(0, 0), default);
    }

    /// <summary>
    ///     Proves that a point converts to and from the tuple of its coordinates, so that code that names the tuple keeps
    ///     compiling.
    /// </summary>
    [Fact]
    public void PdfPoint_TupleConversion_BothDirections_KeepsCoordinates()
    {
        // Arrange
        PdfPoint fromTuple = (1.25, 2.5);

        // Act
        (double X, double Y) toTuple = fromTuple;

        // Assert: implicit and named conversions agree
        Assert.Equal(new PdfPoint(1.25, 2.5), fromTuple);
        Assert.Equal(1.25, toTuple.X);
        Assert.Equal(2.5, toTuple.Y);
        Assert.Equal(fromTuple, PdfPoint.FromTuple((1.25, 2.5)));
        Assert.Equal((1.25, 2.5), fromTuple.ToTuple());
    }

    /// <summary>
    ///     Proves that the text of a point does not depend on the culture.
    /// </summary>
    [Fact]
    public void PdfPoint_ToString_AnyCulture_UsesInvariantFormat()
    {
        // Arrange: a culture with a decimal comma
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            // Act
            var text = new PdfPoint(1.5, -2.25).ToString();

            // Assert
            Assert.Equal("(1.5, -2.25)", text);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    /// <summary>
    ///     Proves that the points of the transformation of a matrix and of a quadrilateral are points, and that a
    ///     quadrilateral still accepts tuples for its corners.
    /// </summary>
    [Fact]
    public void PdfPoint_PublicMembers_ReturnAndAcceptPoints()
    {
        // Arrange: a quadrilateral built from tuples and from points
        var fromTuples = new PdfQuadrilateral((0.0, 0.0), (10.0, 0.0), (10.0, 5.0), (0.0, 5.0));
        var fromPoints = new PdfQuadrilateral(new PdfPoint(0, 0), new PdfPoint(10, 0), new PdfPoint(10, 5), new PdfPoint(0, 5));

        // Act
        var moved = new PdfMatrix(1, 0, 0, 1, 2, 3).Transform(1, 1);

        // Assert
        Assert.Equal(fromTuples, fromPoints);
        Assert.IsType<PdfPoint>(fromPoints.TopRight);
        Assert.Equal(new PdfPoint(3, 4), moved);
    }
}
