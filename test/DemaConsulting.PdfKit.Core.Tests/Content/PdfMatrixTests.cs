namespace DemaConsulting.PdfKit.Core.Tests.Content;

/// <summary>
///     Unit tests for the <see cref="PdfMatrix"/> struct.
/// </summary>
public class PdfMatrixTests
{
    /// <summary>
    ///     Proves that the factory methods create the documented matrices.
    /// </summary>
    [Fact]
    public void PdfMatrix_Factories_CreateDocumentedMatrices()
    {
        // Act / Assert: identity, translation, and scaling
        Assert.Equal(new PdfMatrix(1, 0, 0, 1, 0, 0), PdfMatrix.Identity);
        Assert.Equal(new PdfMatrix(1, 0, 0, 1, 5, -7), PdfMatrix.Translation(5, -7));
        Assert.Equal(new PdfMatrix(2, 0, 0, 3, 0, 0), PdfMatrix.Scaling(2, 3));
    }

    /// <summary>
    ///     Proves that rotations by multiples of 90 degrees are exact and other angles use sine and cosine.
    /// </summary>
    [Fact]
    public void PdfMatrix_Rotation_Angles_ExactForQuarterTurns()
    {
        // Act / Assert: quarter turns, including negative and large angles, are exact
        Assert.Equal(new PdfMatrix(0, 1, -1, 0, 0, 0), PdfMatrix.Rotation(90));
        Assert.Equal(new PdfMatrix(-1, 0, 0, -1, 0, 0), PdfMatrix.Rotation(180));
        Assert.Equal(new PdfMatrix(0, -1, 1, 0, 0, 0), PdfMatrix.Rotation(-90));
        Assert.Equal(PdfMatrix.Identity, PdfMatrix.Rotation(720));

        // Act / Assert: 30 degrees uses cos 30° and sin 30°
        var rotation = PdfMatrix.Rotation(30);
        Assert.Equal(Math.Sqrt(3) / 2, rotation.A, 12);
        Assert.Equal(0.5, rotation.B, 12);
        Assert.Equal(-0.5, rotation.C, 12);
        Assert.Equal(Math.Sqrt(3) / 2, rotation.D, 12);
    }

    /// <summary>
    ///     Proves that the product applies this matrix first and the other second, and that points transform as
    ///     documented.
    /// </summary>
    [Fact]
    public void PdfMatrix_MultiplyAndTransform_Points_AppliedInOrder()
    {
        // Arrange: scale by 2, then move by (10, 20)
        var product = PdfMatrix.Scaling(2, 2).Multiply(PdfMatrix.Translation(10, 20));

        // Act: transform a point by the product and by a general matrix
        var point = product.Transform(3, 4);
        var general = new PdfMatrix(1, 2, 3, 4, 5, 6).Transform(1, 1);

        // Assert: (3, 4) → (6, 8) → (16, 28); the general matrix gives (1 + 3 + 5, 2 + 4 + 6)
        Assert.Equal(new PdfMatrix(2, 0, 0, 2, 10, 20), product);
        Assert.Equal(new PdfPoint(16.0, 28.0), point);
        Assert.Equal(new PdfPoint(9.0, 12.0), general);
    }

    /// <summary>
    ///     Proves that the inverse undoes the matrix, and that a matrix that flattens the plane or overflows has none.
    /// </summary>
    [Fact]
    public void PdfMatrix_TryInvert_InvertibleAndSingularMatrices()
    {
        // Arrange: a rotation by a quarter turn with a mirror and a move, as a rotated page's display transformation
        var matrix = new PdfMatrix(0, -1, -1, 0, 792, 612);

        // Act: invert it and apply both
        var inverted = matrix.TryInvert(out var inverse);
        var (x, y) = inverse.Transform(matrix.Transform(30, 40).X, matrix.Transform(30, 40).Y);

        // Assert: the round trip gives the point back; a flattening matrix and an overflowing one have no inverse
        Assert.True(inverted);
        Assert.Equal(30, x, 9);
        Assert.Equal(40, y, 9);
        Assert.False(new PdfMatrix(1, 2, 2, 4, 0, 0).TryInvert(out var singular));
        Assert.Equal(PdfMatrix.Identity, singular);
        Assert.False(new PdfMatrix(1e-200, 0, 0, 1e-200, 1, 1).TryInvert(out _));
    }

    /// <summary>
    ///     Proves that elements that are not finite are refused.
    /// </summary>
    /// <param name="value">The invalid element.</param>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void PdfMatrix_Constructor_NonFiniteElement_ThrowsArgumentOutOfRangeException(double value)
    {
        // Act / Assert: every element and the rotation angle are checked
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfMatrix(value, 0, 0, 1, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfMatrix(1, 0, 0, 1, 0, value));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfMatrix.Rotation(value));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfMatrix.Translation(value, 0));
    }

    /// <summary>
    ///     Proves that the text form lists the six elements in invariant culture.
    /// </summary>
    [Fact]
    public void PdfMatrix_ToString_Elements_InvariantText()
    {
        // Act / Assert: the elements in order
        Assert.Equal("[1 0 0 1 2.5 -3]", PdfMatrix.Translation(2.5, -3).ToString());
    }
}
