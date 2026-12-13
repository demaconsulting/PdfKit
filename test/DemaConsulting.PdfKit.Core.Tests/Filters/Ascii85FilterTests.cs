using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Filters;

namespace DemaConsulting.PdfKit.Core.Tests.Filters;

/// <summary>
///     Unit tests for the Ascii85Filter unit.
/// </summary>
public class Ascii85FilterTests
{
    /// <summary>
    ///     A limit large enough for every test that does not test the limit itself.
    /// </summary>
    private const long Limit = 1024 * 1024;

    /// <summary>
    ///     Proves that full groups decode to their four bytes, using published vectors.
    /// </summary>
    [Fact]
    public void Ascii85Filter_Decode_FullGroups_ReturnsBytes()
    {
        // Arrange: "Man " encodes to "9jqo^", and the bytes 00 01 02 03 to "!!*-'"
        var encodedText = "9jqo^~>"u8.ToArray();
        var encodedBytes = "!!*-'~>"u8.ToArray();

        // Act: decode both
        var text = Ascii85Filter.Decode(encodedText, Limit);
        var bytes = Ascii85Filter.Decode(encodedBytes, Limit);

        // Assert: both groups are restored
        Assert.Equal("Man ", Encoding.ASCII.GetString(text));
        Assert.Equal(new byte[] { 0, 1, 2, 3 }, bytes);
    }

    /// <summary>
    ///     Proves that data of every final-group size decodes back to the original.
    /// </summary>
    /// <param name="length">The original data length.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(255)]
    public void Ascii85Filter_Decode_EncodedData_ReturnsOriginal(int length)
    {
        // Arrange: sample data encoded independently (final groups of 1-4 bytes are padded)
        var original = TestEncoders.CreateSampleData(length);
        var encoded = TestEncoders.Ascii85Encode(original);

        // Act: decode it
        var decoded = Ascii85Filter.Decode(encoded, Limit);

        // Assert: the original data is restored
        Assert.Equal(original, decoded);
    }

    /// <summary>
    ///     Proves that 'z' stands for four zero bytes.
    /// </summary>
    [Fact]
    public void Ascii85Filter_Decode_ZeroGroup_ReturnsFourZeros()
    {
        // Arrange / Act: decode a 'z' between two groups
        var decoded = Ascii85Filter.Decode("!!*-'z!!*-'~>"u8, Limit);

        // Assert: four zero bytes sit between the two groups
        Assert.Equal(new byte[] { 0, 1, 2, 3, 0, 0, 0, 0, 0, 1, 2, 3 }, decoded);
    }

    /// <summary>
    ///     Proves that white space anywhere in the data is ignored.
    /// </summary>
    [Fact]
    public void Ascii85Filter_Decode_WhiteSpace_Ignored()
    {
        // Arrange / Act: decode a group split by white space
        var decoded = Ascii85Filter.Decode("9j\r\nq o\t^ ~>"u8, Limit);

        // Assert: the group is restored
        Assert.Equal("Man ", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that the end of the data may be marked loosely: without the marker, with '~' alone, or after a
    ///     PostScript start marker.
    /// </summary>
    /// <param name="encoded">The encoded text.</param>
    [Theory]
    [InlineData("9jqo^")]
    [InlineData("9jqo^~")]
    [InlineData("9jqo^~x")]
    [InlineData("<~9jqo^~>")]
    public void Ascii85Filter_Decode_LooseEndOfData_DecodesAllData(string encoded)
    {
        // Arrange / Act: decode the text
        var decoded = Ascii85Filter.Decode(Encoding.ASCII.GetBytes(encoded), Limit);

        // Assert: the group is restored
        Assert.Equal("Man ", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that a final group of a single digit, which cannot encode a byte, is ignored.
    /// </summary>
    [Fact]
    public void Ascii85Filter_Decode_SingleFinalDigit_Ignored()
    {
        // Arrange / Act: decode a full group followed by one digit
        var decoded = Ascii85Filter.Decode("9jqo^B~>"u8, Limit);

        // Assert: only the full group is returned
        Assert.Equal("Man ", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that a character outside the base-85 alphabet is reported with its position.
    /// </summary>
    [Fact]
    public void Ascii85Filter_Decode_InvalidCharacter_ThrowsPdfFormatException()
    {
        // Arrange / Act: 'v' (one past 'u') at position 3
        var exception = Assert.Throws<PdfFormatException>(() => Ascii85Filter.Decode("9jqv^~>"u8.ToArray(), Limit));

        // Assert: the position is reported
        Assert.Equal(3, exception.Offset);
    }

    /// <summary>
    ///     Proves that 'z' inside a group is reported as malformed.
    /// </summary>
    [Fact]
    public void Ascii85Filter_Decode_ZeroInsideGroup_ThrowsPdfFormatException()
    {
        // Arrange / Act / Assert: 'z' after two digits
        Assert.Throws<PdfFormatException>(() => Ascii85Filter.Decode("!!z~>"u8.ToArray(), Limit));
    }

    /// <summary>
    ///     Proves that a group whose value exceeds 2^32 - 1 is reported as malformed.
    /// </summary>
    [Fact]
    public void Ascii85Filter_Decode_GroupValueTooLarge_ThrowsPdfFormatException()
    {
        // Arrange / Act / Assert: "uuuuu" is 85^5 - 1, beyond 32 bits
        Assert.Throws<PdfFormatException>(() => Ascii85Filter.Decode("uuuuu~>"u8.ToArray(), Limit));
    }

    /// <summary>
    ///     Proves that data expanding beyond the limit is refused.
    /// </summary>
    [Fact]
    public void Ascii85Filter_Decode_OutputBeyondLimit_ThrowsPdfFormatException()
    {
        // Arrange / Act / Assert: three 'z' make twelve bytes, one more than the limit
        Assert.Throws<PdfFormatException>(() => Ascii85Filter.Decode("zzz~>"u8.ToArray(), 11));
    }

    /// <summary>
    ///     Proves that refusing a <c>z</c> bomb allocates about the limit once, not a multiple of it.
    /// </summary>
    [Fact]
    public void Ascii85Filter_Decode_BombBeyondLimit_AllocatesNearLimit()
    {
        // Arrange: three million 'z' characters expand to twelve million bytes; the limit is 4 MiB
        const int limit = 4 * 1024 * 1024;
        var encoded = new byte[3_000_000];
        Array.Fill(encoded, (byte)'z');

        // Act: refuse the bomb, measuring the bytes this thread allocates
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Throws<PdfFormatException>(() => Ascii85Filter.Decode(encoded, limit));
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // Assert: well under the two times the limit that a doubling buffer allocates
        Assert.True(allocated < (limit * 3L / 2) + (256 * 1024), $"Allocated {allocated} bytes for a limit of {limit}.");
    }

    /// <summary>
    ///     Proves that output of exactly the limit is accepted.
    /// </summary>
    [Fact]
    public void Ascii85Filter_Decode_OutputAtLimit_ReturnsData()
    {
        // Arrange / Act: three 'z' with a limit of twelve bytes
        var decoded = Ascii85Filter.Decode("zzz~>"u8, 12);

        // Assert: twelve zero bytes are returned
        Assert.Equal(new byte[12], decoded);
    }

    /// <summary>
    ///     Proves that published vectors encode to their expected digits, with <c>z</c> for a zero group.
    /// </summary>
    [Fact]
    public void Ascii85Filter_Encode_KnownVectors_ReturnsDigits()
    {
        // Arrange: "Man ", the bytes 00 01 02 03, a zero group, a partial zero group, and empty data
        var man = "Man "u8.ToArray();
        byte[] counting = [0, 1, 2, 3];
        byte[] zeros = [0, 0, 0, 0];
        byte[] partialZeros = [0, 0];

        // Act: encode each
        var manText = Encoding.ASCII.GetString(Ascii85Filter.Encode(man));
        var countingText = Encoding.ASCII.GetString(Ascii85Filter.Encode(counting));
        var zerosText = Encoding.ASCII.GetString(Ascii85Filter.Encode(zeros));
        var partialText = Encoding.ASCII.GetString(Ascii85Filter.Encode(partialZeros));
        var emptyText = Encoding.ASCII.GetString(Ascii85Filter.Encode([]));

        // Assert: full groups are five digits, a zero group is 'z' only when complete, and the marker ends
        Assert.Equal("9jqo^~>", manText);
        Assert.Equal("!!*-'~>", countingText);
        Assert.Equal("z~>", zerosText);
        Assert.Equal("!!!~>", partialText);
        Assert.Equal("~>", emptyText);
    }

    /// <summary>
    ///     Proves that data of every final-group size encodes to text the decoder turns back into the data.
    /// </summary>
    /// <param name="length">The data length in bytes.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(255)]
    public void Ascii85Filter_Encode_AnyLength_RoundTripsThroughDecode(int length)
    {
        // Arrange: sample data including zero groups
        var data = TestEncoders.CreateSampleData(length);
        if (length >= 8)
        {
            data.AsSpan(4, 4).Clear();
        }

        // Act: encode, then decode with the production decoder
        var decoded = Ascii85Filter.Decode(Ascii85Filter.Encode(data), Limit);

        // Assert: the round trip restores the data exactly
        Assert.Equal(data, decoded);
    }

    /// <summary>
    ///     Proves that long data is broken into lines of at most 75 characters.
    /// </summary>
    [Fact]
    public void Ascii85Filter_Encode_LongData_BreaksLines()
    {
        // Arrange: 400 bytes of non-zero data (500 digits)
        var data = Enumerable.Range(0, 400).Select(i => (byte)((i % 250) + 1)).ToArray();

        // Act: encode and split into lines
        var lines = Encoding.ASCII.GetString(Ascii85Filter.Encode(data)).Split('\n');

        // Assert: every line but the last is exactly 75 characters, and the last ends with the marker
        Assert.All(lines[..^1], line => Assert.Equal(75, line.Length));
        Assert.EndsWith("~>", lines[^1]);
        Assert.Equal(7, lines.Length);
    }
}
