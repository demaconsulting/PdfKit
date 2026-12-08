using System.Text;
using DemaConsulting.PdfKit.Filters;

namespace DemaConsulting.PdfKit.Core.Tests.Filters;

/// <summary>
///     Unit tests for the AsciiHexFilter unit.
/// </summary>
public class AsciiHexFilterTests
{
    /// <summary>
    ///     A limit large enough for every test that does not test the limit itself.
    /// </summary>
    private const long Limit = 1024 * 1024;

    /// <summary>
    ///     Proves that pairs of hexadecimal digits in either case decode to bytes.
    /// </summary>
    [Fact]
    public void AsciiHexFilter_Decode_HexPairs_ReturnsBytes()
    {
        // Arrange: "Hello" in mixed-case hexadecimal, with the end-of-data marker
        var encoded = "48656c6C6F>"u8.ToArray();

        // Act: decode it
        var decoded = AsciiHexFilter.Decode(encoded, Limit);

        // Assert: the text is restored
        Assert.Equal("Hello", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that white space anywhere in the data is ignored, even between the digits of one byte.
    /// </summary>
    [Fact]
    public void AsciiHexFilter_Decode_WhiteSpace_Ignored()
    {
        // Arrange: digits separated by every PDF white-space character
        var encoded = "4\0 1\t4\n2\f4\r3 >"u8.ToArray();

        // Act: decode it
        var decoded = AsciiHexFilter.Decode(encoded, Limit);

        // Assert: the bytes are restored
        Assert.Equal("ABC", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that an odd final digit is completed with a zero low nibble.
    /// </summary>
    [Fact]
    public void AsciiHexFilter_Decode_OddFinalDigit_PadsWithZero()
    {
        // Arrange: three digits
        var encoded = "ABC>"u8.ToArray();

        // Act: decode them
        var decoded = AsciiHexFilter.Decode(encoded, Limit);

        // Assert: the final digit becomes the high nibble of a last byte
        Assert.Equal(new byte[] { 0xAB, 0xC0 }, decoded);
    }

    /// <summary>
    ///     Proves that data without the end-of-data marker is decoded completely.
    /// </summary>
    [Fact]
    public void AsciiHexFilter_Decode_MissingEndMarker_DecodesAllData()
    {
        // Arrange: digits with no marker
        var encoded = "414243"u8.ToArray();

        // Act: decode them
        var decoded = AsciiHexFilter.Decode(encoded, Limit);

        // Assert: every byte is returned
        Assert.Equal("ABC", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that the end-of-data marker ends decoding, ignoring anything after it.
    /// </summary>
    [Fact]
    public void AsciiHexFilter_Decode_DataAfterEndMarker_Ignored()
    {
        // Arrange: a byte, the marker, then text that is not hexadecimal
        var encoded = "41>zz"u8.ToArray();

        // Act: decode it
        var decoded = AsciiHexFilter.Decode(encoded, Limit);

        // Assert: only the byte before the marker is returned
        Assert.Equal("A", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that empty data decodes to nothing.
    /// </summary>
    [Fact]
    public void AsciiHexFilter_Decode_EmptyData_ReturnsEmpty()
    {
        // Arrange / Act: decode no data
        var decoded = AsciiHexFilter.Decode([], Limit);

        // Assert: the output is empty
        Assert.Empty(decoded);
    }

    /// <summary>
    ///     Proves that a character that is not a hexadecimal digit is reported with its position.
    /// </summary>
    [Fact]
    public void AsciiHexFilter_Decode_InvalidCharacter_ThrowsPdfFormatException()
    {
        // Arrange: 'G' at position 2
        var encoded = "41G2>"u8.ToArray();

        // Act: decode it
        var exception = Assert.Throws<PdfFormatException>(() => AsciiHexFilter.Decode(encoded, Limit));

        // Assert: the position of the invalid character is reported
        Assert.Equal(2, exception.Offset);
    }

    /// <summary>
    ///     Proves that output of exactly the limit is accepted.
    /// </summary>
    [Fact]
    public void AsciiHexFilter_Decode_OutputAtLimit_ReturnsData()
    {
        // Arrange: twenty digits make ten bytes, exactly the limit
        var encoded = "0102030405060708090A>"u8.ToArray();

        // Act: decode them with a limit of ten bytes
        var decoded = AsciiHexFilter.Decode(encoded, 10);

        // Assert: all ten bytes are returned
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }, decoded);
    }

    /// <summary>
    ///     Proves that data decoding to more bytes than the limit is refused, whether the extra byte is a
    ///     full digit pair or an odd final digit.
    /// </summary>
    /// <param name="encoded">Hexadecimal data that decodes to eleven bytes.</param>
    [Theory]
    [InlineData("0102030405060708090A0B")]
    [InlineData("0102030405060708090A0")]
    public void AsciiHexFilter_Decode_OutputBeyondLimit_ThrowsPdfFormatException(string encoded)
    {
        // Arrange: data whose eleventh byte exceeds a limit of ten bytes
        var data = Encoding.ASCII.GetBytes(encoded);

        // Act / Assert: decoding is refused
        Assert.Throws<PdfFormatException>(() => AsciiHexFilter.Decode(data, 10));
    }

    /// <summary>
    ///     Proves that a negative limit is rejected as an argument error.
    /// </summary>
    [Fact]
    public void AsciiHexFilter_Decode_NegativeLimit_ThrowsArgumentOutOfRangeException()
    {
        // Arrange: valid data
        var encoded = "41>"u8.ToArray();

        // Act / Assert: a negative limit is refused before decoding
        Assert.Throws<ArgumentOutOfRangeException>(() => AsciiHexFilter.Decode(encoded, -1));
    }
}
