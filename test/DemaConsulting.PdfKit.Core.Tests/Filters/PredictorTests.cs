using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Filters;

namespace DemaConsulting.PdfKit.Core.Tests.Filters;

/// <summary>
///     Unit tests for the Predictor unit.
/// </summary>
public class PredictorTests
{
    /// <summary>
    ///     Proves that predictor 1 (no prediction) returns the data unchanged.
    /// </summary>
    [Fact]
    public void Predictor_Decode_PredictorOne_ReturnsDataUnchanged()
    {
        // Arrange: arbitrary data
        byte[] data = [1, 2, 3];

        // Act: reverse "no prediction"
        var decoded = Predictor.Decode(data, 1, 1, 8, 1);

        // Assert: the very same data is returned
        Assert.Same(data, decoded);
    }

    /// <summary>
    ///     Proves that every PNG filter type is reversed, for several sample layouts.
    /// </summary>
    /// <param name="tag">The PNG filter type used for every row.</param>
    /// <param name="colors">The number of components per sample.</param>
    /// <param name="bitsPerComponent">The component size in bits.</param>
    [Theory]
    [InlineData(0, 3, 8)]
    [InlineData(1, 3, 8)]
    [InlineData(2, 3, 8)]
    [InlineData(3, 3, 8)]
    [InlineData(4, 3, 8)]
    [InlineData(4, 2, 16)]
    [InlineData(1, 1, 1)]
    [InlineData(4, 1, 4)]
    [InlineData(1, 3, 4)]
    [InlineData(2, 3, 4)]
    [InlineData(3, 3, 4)]
    [InlineData(4, 3, 4)]
    [InlineData(4, 5, 4)]
    public void Predictor_Decode_PngFilterTypes_ReturnsOriginal(byte tag, int colors, int bitsPerComponent)
    {
        // Arrange: six rows of eight samples, predicted by an independent encoder
        const int columns = 8;
        var rowBytes = ((colors * bitsPerComponent * columns) + 7) / 8;
        var bytesPerSample = Math.Max(1, ((colors * bitsPerComponent) + 7) / 8);
        var original = TestEncoders.CreateSampleData(rowBytes * 6);
        var predicted = TestEncoders.PngPredict(original, rowBytes, bytesPerSample, tag);

        // Act: reverse the predictor
        var decoded = Predictor.Decode(predicted, 15, colors, bitsPerComponent, columns);

        // Assert: the original data is restored
        Assert.Equal(original, decoded);
    }

    /// <summary>
    ///     Proves that any PNG predictor value from 10 to 15 uses each row's own tag byte.
    /// </summary>
    /// <param name="predictor">The predictor value.</param>
    [Theory]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(14)]
    [InlineData(15)]
    public void Predictor_Decode_AnyPngPredictorValue_UsesRowTags(int predictor)
    {
        // Arrange: rows predicted with a different PNG filter each
        var original = TestEncoders.CreateSampleData(4 * 10);
        var predicted = TestEncoders.PngPredict(original, 4, 1, 0, 1, 2, 3, 4);

        // Act: reverse with the given predictor value
        var decoded = Predictor.Decode(predicted, predictor, 1, 8, 4);

        // Assert: the original data is restored regardless of the value
        Assert.Equal(original, decoded);
    }

    /// <summary>
    ///     Proves that a final PNG row cut short keeps the bytes it has.
    /// </summary>
    [Fact]
    public void Predictor_Decode_PngPartialFinalRow_ReturnsAvailableBytes()
    {
        // Arrange: three rows predicted with Up, then the last two bytes removed
        var original = TestEncoders.CreateSampleData(4 * 3);
        var predicted = TestEncoders.PngPredict(original, 4, 1, 2)[..^2];

        // Act: reverse the predictor
        var decoded = Predictor.Decode(predicted, 12, 1, 8, 4);

        // Assert: two full rows and the first two bytes of the third are restored
        Assert.Equal(original[..10], decoded);
    }

    /// <summary>
    ///     Proves that a PNG row tag other than 0 to 4 is reported with its position.
    /// </summary>
    [Fact]
    public void Predictor_Decode_PngUnknownTag_ThrowsPdfFormatException()
    {
        // Arrange: a valid row, then a row tagged 5
        byte[] data = [0, 1, 2, 5, 3, 4];

        // Act: reverse the predictor
        var exception = Assert.Throws<PdfFormatException>(() => Predictor.Decode(data, 12, 1, 8, 2));

        // Assert: the position of the bad tag is reported
        Assert.Equal(3, exception.Offset);
    }

    /// <summary>
    ///     Proves that the TIFF predictor is reversed for 8-bit components, including wrap-around.
    /// </summary>
    [Fact]
    public void Predictor_Decode_TiffEightBit_ReturnsOriginal()
    {
        // Arrange: two rows of two RGB samples, the second sample stored as differences; 250 + 10 wraps to 4
        byte[] data = [1, 2, 3, 1, 1, 1, 250, 0, 0, 10, 1, 2];

        // Act: reverse the predictor
        var decoded = Predictor.Decode(data, 2, 3, 8, 2);

        // Assert: each component is restored from its left neighbor, row by row
        Assert.Equal(new byte[] { 1, 2, 3, 2, 3, 4, 250, 0, 0, 4, 1, 2 }, decoded);
    }

    /// <summary>
    ///     Proves that the TIFF predictor is reversed for 16-bit components, modulo 2^16.
    /// </summary>
    [Fact]
    public void Predictor_Decode_TiffSixteenBit_ReturnsOriginal()
    {
        // Arrange: samples 0x0100, then differences 0x0001 and 0xFFFF (that is, -1)
        byte[] data = [0x01, 0x00, 0x00, 0x01, 0xFF, 0xFF];

        // Act: reverse the predictor
        var decoded = Predictor.Decode(data, 2, 1, 16, 3);

        // Assert: the samples are 0x0100, 0x0101, and 0x0100
        Assert.Equal(new byte[] { 0x01, 0x00, 0x01, 0x01, 0x01, 0x00 }, decoded);
    }

    /// <summary>
    ///     Proves that the TIFF predictor is reversed for 4-bit components, modulo 16.
    /// </summary>
    [Fact]
    public void Predictor_Decode_TiffFourBit_ReturnsOriginal()
    {
        // Arrange: the sample 1 followed by the differences 2, 3, and 15
        byte[] data = [0x12, 0x3F];

        // Act: reverse the predictor
        var decoded = Predictor.Decode(data, 2, 1, 4, 4);

        // Assert: the samples are 1, 3, 6, and 5 (21 modulo 16)
        Assert.Equal(new byte[] { 0x13, 0x65 }, decoded);
    }

    /// <summary>
    ///     Proves that the TIFF predictor is reversed for 2-bit components, modulo 4.
    /// </summary>
    [Fact]
    public void Predictor_Decode_TiffTwoBit_ReturnsOriginal()
    {
        // Arrange: the sample 1 followed by three differences of 1
        byte[] data = [0b01_01_01_01];

        // Act: reverse the predictor
        var decoded = Predictor.Decode(data, 2, 1, 2, 4);

        // Assert: the samples are 1, 2, 3, and 0 (4 modulo 4)
        Assert.Equal(new byte[] { 0b01_10_11_00 }, decoded);
    }

    /// <summary>
    ///     Proves that the TIFF predictor is reversed for 1-bit components and leaves row padding alone.
    /// </summary>
    [Fact]
    public void Predictor_Decode_TiffOneBit_ReturnsOriginalAndKeepsPadding()
    {
        // Arrange: three 1-bit samples (1, then differences 0 and 1) and five padding bits 00101
        byte[] data = [0b101_00101];

        // Act: reverse the predictor
        var decoded = Predictor.Decode(data, 2, 1, 1, 3);

        // Assert: the samples are 1, 1, and 0; the padding bits are unchanged
        Assert.Equal(new byte[] { 0b110_00101 }, decoded);
    }

    /// <summary>
    ///     Proves that a final TIFF row cut short is restored as far as it goes.
    /// </summary>
    [Fact]
    public void Predictor_Decode_TiffPartialFinalRow_ReturnsAvailableBytes()
    {
        // Arrange: one row of three samples, then two samples of the next row
        byte[] data = [1, 1, 1, 2, 2];

        // Act: reverse the predictor
        var decoded = Predictor.Decode(data, 2, 1, 8, 3);

        // Assert: both rows are restored as far as they go
        Assert.Equal(new byte[] { 1, 2, 3, 2, 4 }, decoded);
    }

    /// <summary>
    ///     Proves that parameters outside their valid values are reported as malformed.
    /// </summary>
    /// <param name="predictor">The predictor value.</param>
    /// <param name="colors">The number of components per sample.</param>
    /// <param name="bitsPerComponent">The component size in bits.</param>
    /// <param name="columns">The number of samples per row.</param>
    [Theory]
    [InlineData(5, 1, 8, 1)]
    [InlineData(16, 1, 8, 1)]
    [InlineData(2, 0, 8, 1)]
    [InlineData(2, 1, 3, 1)]
    [InlineData(12, 1, 8, 0)]
    [InlineData(12, int.MaxValue, 16, int.MaxValue)]
    public void Predictor_Decode_InvalidParameters_ThrowsPdfFormatException(
        int predictor,
        int colors,
        int bitsPerComponent,
        int columns)
    {
        // Arrange: some data
        byte[] data = [0, 1, 2, 3];

        // Act / Assert: the parameters are rejected
        Assert.Throws<PdfFormatException>(() => Predictor.Decode(data, predictor, colors, bitsPerComponent, columns));
    }

    /// <summary>
    ///     Proves that a row size beyond the supported maximum is a malformed parameter with its own code, not a spent
    ///     budget, so that no <c>limit.*</c> code means anything but an exhausted budget (GitHub issue 45, item 2b).
    /// </summary>
    [Fact]
    public void Predictor_Decode_RowSizeBeyondMaximum_ThrowsFormatPredictorRowSizeNotALimit()
    {
        // Arrange: a row of int.MaxValue 16-bit components
        byte[] data = [0, 1, 2, 3];

        // Act
        var error = Assert.Throws<PdfFormatException>(() => Predictor.Decode(data, 12, int.MaxValue, 16, int.MaxValue));

        // Assert: the dedicated code, outside the limit family
        Assert.Equal(PdfErrorCodes.FormatPredictorRowSize, error.Code);
        Assert.DoesNotContain("limit.", error.Code, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a very large declared row does not prevent decoding the little data present.
    /// </summary>
    [Fact]
    public void Predictor_Decode_RowLargerThanData_DecodesAvailableBytes()
    {
        // Arrange: a PNG Sub row declared one million samples wide, but only four bytes present
        byte[] data = [1, 5, 1, 1, 1];

        // Act: reverse the predictor
        var decoded = Predictor.Decode(data, 15, 1, 8, 1_000_000);

        // Assert: the bytes present are restored
        Assert.Equal(new byte[] { 5, 6, 7, 8 }, decoded);
    }
}
