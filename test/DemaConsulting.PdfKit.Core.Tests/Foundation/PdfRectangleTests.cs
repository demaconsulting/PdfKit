namespace DemaConsulting.PdfKit.Core.Tests.Foundation;

/// <summary>
///     Unit tests for the construction of <see cref="PdfRectangle"/> from a corner and a size.
/// </summary>
public class PdfRectangleTests
{
    /// <summary>
    ///     Proves that a rectangle from a corner and a size has the same edges as the one built from its four edges, and
    ///     that a negative size extends the rectangle the other way.
    /// </summary>
    [Fact]
    public void PdfRectangle_FromSize_CornerAndSize_MatchesEdges()
    {
        // Arrange / Act: the same region from a size, and one with a negative size
        var fromSize = PdfRectangle.FromSize(10, 20, 100, 50);
        var negative = PdfRectangle.FromSize(110, 70, -100, -50);

        // Assert: edges, size, and equality with the constructor
        Assert.Equal(new PdfRectangle(10, 20, 110, 70), fromSize);
        Assert.Equal(100, fromSize.Width);
        Assert.Equal(50, fromSize.Height);
        Assert.Equal(fromSize, negative);
    }

    /// <summary>
    ///     Proves that a value that is not finite is refused, with the name of the parameter.
    /// </summary>
    [Fact]
    public void PdfRectangle_FromSize_NotFinite_ThrowsArgumentOutOfRange()
    {
        // Arrange / Act / Assert: each parameter is checked and named
        Assert.Equal("x", Assert.Throws<ArgumentOutOfRangeException>(() => PdfRectangle.FromSize(double.NaN, 0, 1, 1)).ParamName);
        Assert.Equal("y", Assert.Throws<ArgumentOutOfRangeException>(() => PdfRectangle.FromSize(0, double.PositiveInfinity, 1, 1)).ParamName);
        Assert.Equal("width", Assert.Throws<ArgumentOutOfRangeException>(() => PdfRectangle.FromSize(0, 0, double.NaN, 1)).ParamName);
        Assert.Equal("height", Assert.Throws<ArgumentOutOfRangeException>(() => PdfRectangle.FromSize(0, 0, 1, double.NegativeInfinity)).ParamName);
    }
}
