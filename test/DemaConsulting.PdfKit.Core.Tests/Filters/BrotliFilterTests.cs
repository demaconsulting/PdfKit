using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Filters;

namespace DemaConsulting.PdfKit.Core.Tests.Filters;

/// <summary>
///     Unit tests for the BrotliFilter unit.
/// </summary>
public class BrotliFilterTests
{
    /// <summary>
    ///     A limit large enough for every test that does not test the limit itself.
    /// </summary>
    private const long Limit = 16 * 1024 * 1024;

    /// <summary>
    ///     Proves that Brotli data produced by an independent encoder decodes to the original bytes, for sizes below,
    ///     at, and above the step the decoder writes in.
    /// </summary>
    /// <param name="length">The number of bytes to compress.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(600)]
    [InlineData(65536)]
    [InlineData(65537)]
    [InlineData(300_000)]
    public void BrotliFilter_Decode_RoundTrip_ReturnsOriginal(int length)
    {
        // Arrange: compressible data, Brotli-compressed
        var original = TestEncoders.CreateSampleData(length);
        var encoded = TestEncoders.BrotliCompress(original);

        // Act: decode it
        var decoded = BrotliFilter.Decode(encoded, Limit);

        // Assert: the original bytes are restored
        Assert.Equal(original, decoded);
    }

    /// <summary>
    ///     Proves that empty input decodes to nothing.
    /// </summary>
    [Fact]
    public void BrotliFilter_Decode_EmptyInput_ReturnsEmpty()
    {
        // Arrange / Act: decode no data
        var decoded = BrotliFilter.Decode([], Limit);

        // Assert: nothing is produced
        Assert.Empty(decoded);
    }

    /// <summary>
    ///     Proves that bytes after the end of the Brotli stream are ignored.
    /// </summary>
    [Fact]
    public void BrotliFilter_Decode_TrailingBytes_AreIgnored()
    {
        // Arrange: a Brotli stream followed by junk
        var original = TestEncoders.CreateSampleData(600);
        byte[] encoded = [.. TestEncoders.BrotliCompress(original), 0x0D, 0x0A, 1, 2, 3];

        // Act: decode it
        var decoded = BrotliFilter.Decode(encoded, Limit);

        // Assert: only the stream's data is returned
        Assert.Equal(original, decoded);
    }

    /// <summary>
    ///     Proves that output of exactly the limit is accepted and one byte more is refused with the decoded-size code.
    /// </summary>
    [Fact]
    public void BrotliFilter_Decode_OutputAtAndBeyondLimit_AcceptsAndRefuses()
    {
        // Arrange: 100,000 bytes compressed
        var original = TestEncoders.CreateSampleData(100_000);
        var encoded = TestEncoders.BrotliCompress(original);

        // Act: decode with a limit equal to the size
        var decoded = BrotliFilter.Decode(encoded, original.Length);

        // Assert: the data is accepted
        Assert.Equal(original, decoded);

        // Act / Assert: one byte less is refused with the limit code
        var exception = Assert.Throws<PdfFormatException>(() => BrotliFilter.Decode(encoded, original.Length - 1));
        Assert.Equal(PdfErrorCodes.LimitDecodedSize, exception.Code);
        Assert.Contains("BrotliDecode", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a decompression bomb is refused by the limit instead of being expanded.
    /// </summary>
    [Fact]
    public void BrotliFilter_Decode_Bomb_IsRefusedByLimit()
    {
        // Arrange: 8 MiB of zero bytes compress to a few bytes
        var encoded = TestEncoders.BrotliCompress(new byte[8 * 1024 * 1024]);

        // Act / Assert: a 1 MiB limit refuses the output
        var exception = Assert.Throws<PdfFormatException>(() => BrotliFilter.Decode(encoded, 1024 * 1024));
        Assert.Equal(PdfErrorCodes.LimitDecodedSize, exception.Code);
        Assert.Throws<PdfFormatException>(() => BrotliFilter.Decode(encoded, 0));
    }

    /// <summary>
    ///     Proves that a negative limit is rejected.
    /// </summary>
    [Fact]
    public void BrotliFilter_Decode_NegativeLimit_ThrowsArgumentOutOfRangeException()
    {
        // Arrange / Act / Assert: the caller error is reported
        Assert.Throws<ArgumentOutOfRangeException>(() => BrotliFilter.Decode([], -1));
    }

    /// <summary>
    ///     Proves that a cut-short stream yields the bytes decoded before the cut.
    /// </summary>
    [Fact]
    public void BrotliFilter_Decode_TruncatedData_ReturnsPrefix()
    {
        // Arrange: incompressible data (so the encoded form is long), cut in half
        var original = new byte[40_000];
        new Random(1).NextBytes(original);
        var encoded = TestEncoders.BrotliCompress(original);
        var truncated = encoded[..(encoded.Length / 2)];

        // Act: decode it
        var decoded = BrotliFilter.Decode(truncated, Limit);

        // Assert: a non-empty prefix of the original is returned, without an exception
        Assert.NotEmpty(decoded);
        Assert.True(decoded.Length < original.Length);
        Assert.Equal(original[..decoded.Length], decoded);
    }

    /// <summary>
    ///     Proves that data that is not Brotli is tolerated and yields no exception.
    /// </summary>
    [Fact]
    public void BrotliFilter_Decode_InvalidData_DoesNotThrow()
    {
        // Arrange: bytes that are not a Brotli stream
        var junk = new byte[500];
        new Random(2).NextBytes(junk);

        // Act: decode them
        var decoded = BrotliFilter.Decode(junk, Limit);

        // Assert: whatever was decoded is returned, no more than the limit allows
        Assert.True(decoded.Length <= Limit);
    }
}
