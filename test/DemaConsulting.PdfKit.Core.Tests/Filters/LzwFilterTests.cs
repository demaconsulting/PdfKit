using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Filters;

namespace DemaConsulting.PdfKit.Core.Tests.Filters;

/// <summary>
///     Unit tests for the LzwFilter unit.
/// </summary>
public class LzwFilterTests
{
    /// <summary>
    ///     A limit large enough for every test that does not test the limit itself.
    /// </summary>
    private const long Limit = 16 * 1024 * 1024;

    /// <summary>
    ///     Proves that the worked example of ISO 32000-2 §7.4.4.2 decodes to its documented text.
    /// </summary>
    [Fact]
    public void LzwFilter_Decode_StandardExample_ReturnsExpectedText()
    {
        // Arrange: the encoded bytes of "-----A---B" given by the standard
        byte[] encoded = [0x80, 0x0B, 0x60, 0x50, 0x22, 0x0C, 0x0C, 0x85, 0x01];

        // Act: decode them
        var decoded = LzwFilter.Decode(encoded, earlyChange: true, Limit);

        // Assert: the text is restored
        Assert.Equal("-----A---B", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that data long enough to widen the codes to 12 bits and fill the table decodes correctly.
    /// </summary>
    [Fact]
    public void LzwFilter_Decode_EncodedData_ReturnsOriginal()
    {
        // Arrange: varied data that fills the 4096-entry table, encoded independently
        var original = new byte[40_000];
        for (var i = 0; i < original.Length; i++)
        {
            original[i] = (byte)((i * 37) + (i / 251));
        }

        var encoded = TestEncoders.LzwEncode(original);

        // Act: decode it
        var decoded = LzwFilter.Decode(encoded, earlyChange: true, Limit);

        // Assert: the original data is restored
        Assert.Equal(original, decoded);
    }

    /// <summary>
    ///     Proves that data encoded with late code widening decodes correctly with the matching setting.
    /// </summary>
    [Fact]
    public void LzwFilter_Decode_EarlyChangeZero_ReturnsOriginal()
    {
        // Arrange: data long enough to cross the 9-to-10-bit boundary, encoded with late widening
        var original = CreateGrowthData();
        var encoded = TestEncoders.LzwEncode(original, earlyChange: false);

        // Act: decode with the matching setting
        var decoded = LzwFilter.Decode(encoded, earlyChange: false, Limit);

        // Assert: the original data is restored
        Assert.Equal(original, decoded);
    }

    /// <summary>
    ///     Proves that the two code-widening settings really differ: the wrong setting does not restore the data.
    /// </summary>
    [Fact]
    public void LzwFilter_Decode_EarlyChangeMismatch_DoesNotReturnOriginal()
    {
        // Arrange: data encoded with the default early widening
        var original = CreateGrowthData();
        var encoded = TestEncoders.LzwEncode(original, earlyChange: true);

        // Act: decode with late widening
        var decoded = LzwFilter.Decode(encoded, earlyChange: false, Limit);

        // Assert: the result differs from the original
        Assert.NotEqual(original, decoded);
    }

    /// <summary>
    ///     Proves that a clear code in the middle of the data resets the table.
    /// </summary>
    [Fact]
    public void LzwFilter_Decode_ClearCodeMidStream_ResetsTable()
    {
        // Arrange: Clear, 'A', 'A', 'A' (defining 258 "AA" and 259 "AA"), Clear, 'B', 258; after the reset 258
        // means nothing until defined again, so a decoder that kept the old table would write "AA"
        var encoded = PackCodes(256, 65, 65, 65, 256, 66, 258, 257);

        // Act: decode it
        var decoded = LzwFilter.Decode(encoded, earlyChange: true, Limit);

        // Assert: 258 after the reset is the new entry "B" + "B" (the KwKwK case), not the stale "AA"
        Assert.Equal(new byte[] { 0x41, 0x41, 0x41, 0x42, 0x42, 0x42 }, decoded);
    }

    /// <summary>
    ///     Proves that data without an initial clear code decodes.
    /// </summary>
    [Fact]
    public void LzwFilter_Decode_NoInitialClearCode_ReturnsData()
    {
        // Arrange: 'A', 'B', end of data
        var encoded = PackCodes(65, 66, 257);

        // Act: decode it
        var decoded = LzwFilter.Decode(encoded, earlyChange: true, Limit);

        // Assert: both bytes are returned
        Assert.Equal("AB", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that data ending without the end-of-data code yields everything decoded.
    /// </summary>
    [Fact]
    public void LzwFilter_Decode_MissingEndCode_ReturnsDecodedData()
    {
        // Arrange: Clear, 'A', 'B' and no end-of-data code
        var encoded = PackCodes(256, 65, 66);

        // Act: decode it
        var decoded = LzwFilter.Decode(encoded, earlyChange: true, Limit);

        // Assert: both bytes are returned
        Assert.Equal("AB", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that a code not yet in the table stops decoding, keeping the data decoded before it.
    /// </summary>
    [Fact]
    public void LzwFilter_Decode_InvalidCode_ReturnsDataBeforeIt()
    {
        // Arrange: Clear, 'A', the undefined code 300, 'B', end of data
        var encoded = PackCodes(256, 65, 300, 66, 257);

        // Act: decode it
        var decoded = LzwFilter.Decode(encoded, earlyChange: true, Limit);

        // Assert: only the byte before the invalid code is returned
        Assert.Equal("A", Encoding.ASCII.GetString(decoded));
    }

    /// <summary>
    ///     Proves that data expanding beyond the limit (a decompression bomb) is refused.
    /// </summary>
    [Fact]
    public void LzwFilter_Decode_OutputBeyondLimit_ThrowsPdfFormatException()
    {
        // Arrange: 100,000 identical bytes encode to a few hundred bytes
        var original = new byte[100_000];
        Array.Fill(original, (byte)'A');
        var encoded = TestEncoders.LzwEncode(original);

        // Act / Assert: a limit one byte too small is reported as malformed input
        Assert.Throws<PdfFormatException>(() => LzwFilter.Decode(encoded, earlyChange: true, 99_999));
    }

    /// <summary>
    ///     Proves that output of exactly the limit is accepted.
    /// </summary>
    [Fact]
    public void LzwFilter_Decode_OutputAtLimit_ReturnsData()
    {
        // Arrange: 100,000 identical bytes, encoded
        var original = new byte[100_000];
        Array.Fill(original, (byte)'A');
        var encoded = TestEncoders.LzwEncode(original);

        // Act: decode with a limit of exactly 100,000 bytes
        var decoded = LzwFilter.Decode(encoded, earlyChange: true, 100_000);

        // Assert: the data is returned
        Assert.Equal(original, decoded);
    }

    /// <summary>
    ///     Creates data long enough for the table to cross code 511, where the two widening settings diverge.
    /// </summary>
    /// <returns>320 bytes of deterministic data.</returns>
    private static byte[] CreateGrowthData()
    {
        var data = new byte[320];
        for (var i = 0; i < data.Length; i++)
        {
            data[i] = (byte)(((i * 37) + 11) % 199);
        }

        return data;
    }

    /// <summary>
    ///     Packs 9-bit codes most significant bit first, padding the last byte with zeros.
    /// </summary>
    /// <param name="codes">The codes, each below 512.</param>
    /// <returns>The packed bytes.</returns>
    private static byte[] PackCodes(params int[] codes)
    {
        var output = new byte[((codes.Length * 9) + 7) / 8];
        for (var i = 0; i < codes.Length; i++)
        {
            for (var bit = 0; bit < 9; bit++)
            {
                var position = (i * 9) + bit;
                output[position / 8] |= (byte)(((codes[i] >> (8 - bit)) & 1) << (7 - (position % 8)));
            }
        }

        return output;
    }
}
