using System.IO.Compression;
using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Filters;

namespace DemaConsulting.PdfKit.Core.Tests.Filters;

/// <summary>
///     Unit tests for the FlateFilter unit.
/// </summary>
public class FlateFilterTests
{
    /// <summary>
    ///     A limit large enough for every test that does not test the limit itself.
    /// </summary>
    private const long Limit = 16 * 1024 * 1024;

    /// <summary>
    ///     Proves that zlib data written by an independent compressor decodes to the original data for every
    ///     block type (stored, fixed, and dynamic Huffman) and for data spanning several blocks.
    /// </summary>
    /// <param name="level">The compression level, which selects the block types.</param>
    /// <param name="length">The original data length.</param>
    [Theory]
    [InlineData(CompressionLevel.NoCompression, 100)]
    [InlineData(CompressionLevel.NoCompression, 150_000)]
    [InlineData(CompressionLevel.Fastest, 10)]
    [InlineData(CompressionLevel.Fastest, 150_000)]
    [InlineData(CompressionLevel.Optimal, 1)]
    [InlineData(CompressionLevel.Optimal, 300_000)]
    [InlineData(CompressionLevel.SmallestSize, 300_000)]
    public void FlateFilter_Decode_ZlibData_ReturnsOriginal(CompressionLevel level, int length)
    {
        // Arrange: compress sample data with the .NET compressor
        var original = TestEncoders.CreateSampleData(length);
        var compressed = TestEncoders.ZlibCompress(original, level);

        // Act: decode it
        var decoded = FlateFilter.Decode(compressed, Limit);

        // Assert: the original data is restored
        Assert.Equal(original, decoded);
    }

    /// <summary>
    ///     Proves that the published zlib encodings of short strings decode correctly (fixed-Huffman blocks).
    /// </summary>
    [Fact]
    public void FlateFilter_Decode_KnownZlibVectors_ReturnsText()
    {
        // Arrange: the zlib encodings of "a" and "hello" produced by the zlib reference library
        byte[] encodedA = [0x78, 0x9C, 0x4B, 0x04, 0x00, 0x00, 0x62, 0x00, 0x62];
        byte[] encodedHello = [0x78, 0x9C, 0xCB, 0x48, 0xCD, 0xC9, 0xC9, 0x07, 0x00, 0x06, 0x2C, 0x02, 0x15];

        // Act: decode both
        var a = FlateFilter.Decode(encodedA, Limit);
        var hello = FlateFilter.Decode(encodedHello, Limit);

        // Assert: the text is restored
        Assert.Equal("a", Encoding.ASCII.GetString(a));
        Assert.Equal("hello", Encoding.ASCII.GetString(hello));
    }

    /// <summary>
    ///     Proves that deflate data without the zlib header is decoded as raw deflate data.
    /// </summary>
    [Fact]
    public void FlateFilter_Decode_RawDeflateWithoutHeader_ReturnsOriginal()
    {
        // Arrange: raw deflate data, as written by producers that omit the zlib header
        var original = TestEncoders.CreateSampleData(5000);
        var compressed = TestEncoders.DeflateCompress(original);

        // Act: decode it
        var decoded = FlateFilter.Decode(compressed, Limit);

        // Assert: the original data is restored
        Assert.Equal(original, decoded);
    }

    /// <summary>
    ///     Proves that a wrong Adler-32 checksum does not prevent decoding.
    /// </summary>
    [Fact]
    public void FlateFilter_Decode_WrongChecksum_ReturnsOriginal()
    {
        // Arrange: zlib data whose checksum bytes are corrupted
        var original = TestEncoders.CreateSampleData(2000);
        var compressed = TestEncoders.ZlibCompress(original);
        for (var i = compressed.Length - 4; i < compressed.Length; i++)
        {
            compressed[i] ^= 0xFF;
        }

        // Act: decode it
        var decoded = FlateFilter.Decode(compressed, Limit);

        // Assert: the original data is restored
        Assert.Equal(original, decoded);
    }

    /// <summary>
    ///     Proves that zlib data whose checksum is missing entirely is decoded completely.
    /// </summary>
    [Fact]
    public void FlateFilter_Decode_MissingChecksum_ReturnsOriginal()
    {
        // Arrange: zlib data with the four checksum bytes removed
        var original = TestEncoders.CreateSampleData(2000);
        var compressed = TestEncoders.ZlibCompress(original)[..^4];

        // Act: decode it
        var decoded = FlateFilter.Decode(compressed, Limit);

        // Assert: the original data is restored
        Assert.Equal(original, decoded);
    }

    /// <summary>
    ///     Proves that truncated data yields the data decoded before the end of the input.
    /// </summary>
    [Fact]
    public void FlateFilter_Decode_TruncatedData_ReturnsDecodedPrefix()
    {
        // Arrange: compressed data cut in half
        var original = TestEncoders.CreateSampleData(100_000);
        var compressed = TestEncoders.ZlibCompress(original);
        var truncated = compressed[..(compressed.Length / 2)];

        // Act: decode it
        var decoded = FlateFilter.Decode(truncated, Limit);

        // Assert: a substantial prefix of the original is returned, and nothing else
        Assert.InRange(decoded.Length, 1, original.Length - 1);
        Assert.Equal(original[..decoded.Length], decoded);
    }

    /// <summary>
    ///     Proves that corrupt data yields exactly the data decoded before the corruption.
    /// </summary>
    [Fact]
    public void FlateFilter_Decode_CorruptBlock_ReturnsDataBeforeCorruption()
    {
        // Arrange: a zlib header, a complete stored block of 20 bytes, then a block with the invalid type 3
        var payload = "Hello, stored block!"u8.ToArray();
        var data = new List<byte> { 0x78, 0x9C, 0x00, (byte)payload.Length, 0x00, (byte)~payload.Length, 0xFF };
        data.AddRange(payload);
        data.Add(0x07);
        data.AddRange(new byte[8]);

        // Act: decode it
        var decoded = FlateFilter.Decode([.. data], Limit);

        // Assert: the stored block is returned in full
        Assert.Equal(payload, decoded);
    }

    /// <summary>
    ///     Proves that a back-reference reaching before the start of the output stops decoding.
    /// </summary>
    [Fact]
    public void FlateFilter_Decode_DistanceBeforeStart_ReturnsDataBeforeCorruption()
    {
        // Arrange: a final fixed-Huffman block holding the literal 'A' (code 01110001), then the length
        // symbol 257 (code 0000001) and distance symbol 3 (code 00011, a distance of 4) although only one
        // byte has been written. Bits are packed least significant first; Huffman codes most significant first
        var bits = "1" + "10" + "01110001" + "0000001" + "00011";
        var bytes = new byte[(bits.Length + 7) / 8];
        for (var i = 0; i < bits.Length; i++)
        {
            bytes[i / 8] |= (byte)((bits[i] - '0') << (i % 8));
        }

        // Act: decode it as raw deflate data
        var decoded = FlateFilter.Decode(bytes, Limit);

        // Assert: only the literal is returned
        Assert.Equal("A"u8.ToArray(), decoded);
    }

    /// <summary>
    ///     Proves that empty data decodes to nothing.
    /// </summary>
    [Fact]
    public void FlateFilter_Decode_EmptyData_ReturnsEmpty()
    {
        // Arrange / Act: decode no data
        var decoded = FlateFilter.Decode([], Limit);

        // Assert: the output is empty
        Assert.Empty(decoded);
    }

    /// <summary>
    ///     Proves that output of exactly the limit is accepted.
    /// </summary>
    [Fact]
    public void FlateFilter_Decode_OutputAtLimit_ReturnsData()
    {
        // Arrange: 10,000 zero bytes, compressed
        var compressed = TestEncoders.ZlibCompress(new byte[10_000]);

        // Act: decode with a limit of exactly 10,000 bytes
        var decoded = FlateFilter.Decode(compressed, 10_000);

        // Assert: the data is returned
        Assert.Equal(10_000, decoded.Length);
    }

    /// <summary>
    ///     Proves that data expanding beyond the limit (a decompression bomb) is refused.
    /// </summary>
    [Fact]
    public void FlateFilter_Decode_OutputBeyondLimit_ThrowsPdfFormatException()
    {
        // Arrange: one megabyte of zeros compresses to about a kilobyte
        var compressed = TestEncoders.ZlibCompress(new byte[1024 * 1024]);

        // Act / Assert: a limit one byte too small is reported as malformed input
        Assert.Throws<PdfFormatException>(() => FlateFilter.Decode(compressed, (1024 * 1024) - 1));
    }

    /// <summary>
    ///     Proves that a small hostile stream that would inflate to hundreds of megabytes is refused at the limit.
    /// </summary>
    [Fact]
    public void FlateFilter_Decode_HostileStream_StopsAtLimitWithoutFullOutput()
    {
        // Arrange: 64 MiB of zeros compresses to about 64 KiB
        var compressed = TestEncoders.ZlibCompress(new byte[64 * 1024 * 1024]);

        // Act / Assert: decoding with a limit of one megabyte is refused as malformed input
        Assert.Throws<PdfFormatException>(() => FlateFilter.Decode(compressed, 1024 * 1024));
    }

    /// <summary>
    ///     Proves that refusing a decompression bomb allocates about the limit once, not a multiple of it.
    /// </summary>
    [Fact]
    public void FlateFilter_Decode_BombBeyondLimit_AllocatesNearLimit()
    {
        // Arrange: 32 MiB of zeros compresses to a few kilobytes; the limit is 8 MiB
        const int limit = 8 * 1024 * 1024;
        var compressed = TestEncoders.ZlibCompress(new byte[32 * 1024 * 1024]);

        // Act: refuse the bomb, measuring the bytes this thread allocates
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Throws<PdfFormatException>(() => FlateFilter.Decode(compressed, limit));
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // Assert: well under the two times the limit that a doubling buffer allocates
        Assert.True(allocated < (limit * 3L / 2) + (256 * 1024), $"Allocated {allocated} bytes for a limit of {limit}.");
    }

    /// <summary>
    ///     Proves that output spanning several buffer chunks, with back-references near the chunk boundaries,
    ///     decodes to the original data.
    /// </summary>
    [Fact]
    public void FlateFilter_Decode_OutputSpanningChunks_RoundTrips()
    {
        // Arrange: about 3.5 MiB of words from a small vocabulary, so matches of every distance occur
        var random = new Random(33);
        var words = Enumerable.Range(0, 64)
            .Select(_ => new string(Enumerable.Range(0, random.Next(3, 12)).Select(_ => (char)('a' + random.Next(26))).ToArray()))
            .ToArray();
        var text = new StringBuilder();
        while (text.Length < 3_500_000)
        {
            text.Append(words[random.Next(words.Length)]).Append(' ');
        }

        var data = Encoding.ASCII.GetBytes(text.ToString());
        var compressed = TestEncoders.ZlibCompress(data);

        // Act: decode with room to spare
        var decoded = FlateFilter.Decode(compressed, data.Length + 1000L);

        // Assert: identical to the original
        Assert.True(data.AsSpan().SequenceEqual(decoded));
    }

    /// <summary>
    ///     Proves that a negative limit is rejected.
    /// </summary>
    [Fact]
    public void FlateFilter_Decode_NegativeLimit_ThrowsArgumentOutOfRangeException()
    {
        // Arrange / Act / Assert: the limit cannot be negative
        Assert.Throws<ArgumentOutOfRangeException>(() => FlateFilter.Decode([], -1));
    }

    /// <summary>
    ///     Proves that encoded data of various sizes and kinds decodes back to the original.
    /// </summary>
    /// <param name="kind">The kind of sample data: empty, one byte, random, or highly compressible.</param>
    [Theory]
    [InlineData("empty")]
    [InlineData("one")]
    [InlineData("random")]
    [InlineData("compressible")]
    public void FlateFilter_Encode_VariousData_RoundTripsThroughDecode(string kind)
    {
        // Arrange: the sample data (random data is seeded so the test is repeatable)
        var data = kind switch
        {
            "empty" => [],
            "one" => [0x42],
            "random" => CreateRandomData(100 * 1024),
            _ => Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("0 0 m 100 100 l S\n", 5000))),
        };

        // Act: encode, then decode with the production decoder
        var encoded = FlateFilter.Encode(data);
        var decoded = FlateFilter.Decode(encoded, Limit);

        // Assert: the round trip restores the data exactly
        Assert.Equal(data, decoded);
    }

    /// <summary>
    ///     Proves that the encoder writes a complete zlib stream that the platform decompressor also accepts,
    ///     and that compressible data becomes smaller.
    /// </summary>
    [Fact]
    public void FlateFilter_Encode_CompressibleData_WritesSmallerZlibStream()
    {
        // Arrange: highly repetitive content
        var data = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("BT /F1 12 Tf (Hello) Tj ET\n", 1000)));

        // Act: encode, then decompress independently with the platform zlib reader
        var encoded = FlateFilter.Encode(data);
        using var input = new MemoryStream(encoded);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        zlib.CopyTo(output);

        // Assert: the stream is valid zlib, restores the data, and is much smaller than the data
        Assert.Equal(data, output.ToArray());
        Assert.True(encoded.Length < data.Length / 10);
    }

    /// <summary>
    ///     Proves that Inspect reports a complete stream with its stored checksum and the inflated length, and feeds
    ///     the inflated bytes to the sink, for stored, fixed, and dynamic blocks.
    /// </summary>
    /// <param name="level">The compression level, which selects the block types.</param>
    [Theory]
    [InlineData(CompressionLevel.NoCompression)]
    [InlineData(CompressionLevel.SmallestSize)]
    [InlineData(CompressionLevel.Optimal)]
    public void FlateFilter_Inspect_CompleteStream_ReportsChecksumAndLength(CompressionLevel level)
    {
        // Arrange
        var original = TestEncoders.CreateSampleData(100_000);
        var compressed = TestEncoders.ZlibCompress(original, level);
        var sink = new CollectingSink();

        // Act
        var result = FlateFilter.Inspect(compressed, Array.MaxLength, sink);

        // Assert: complete, the big-endian Adler-32 of the data, nothing after it
        Assert.True(result.HasHeader);
        Assert.True(result.IsComplete);
        Assert.True(result.HasChecksum);
        Assert.Equal(0, result.TrailingBytes);
        Assert.Equal(original.Length, result.Length);
        Assert.Equal(original, sink.Bytes.ToArray());
        Assert.Equal(Adler32(original), result.Checksum);
    }

    /// <summary>
    ///     Proves that Inspect distinguishes a missing header, truncated data, a missing checksum, bytes after the
    ///     checksum, and a preset dictionary, without throwing for damage.
    /// </summary>
    [Fact]
    public void FlateFilter_Inspect_DamagedStreams_ReportEachFraming()
    {
        // Arrange
        var compressed = TestEncoders.ZlibCompress(TestEncoders.CreateSampleData(5_000));

        // Act
        var raw = FlateFilter.Inspect(TestEncoders.DeflateCompress(TestEncoders.CreateSampleData(100)), 1000, new CollectingSink());
        var presetDictionary = FlateFilter.Inspect([0x78, 0xBB, 0, 0, 0, 1, 3, 0], 1000, new CollectingSink());
        var truncated = FlateFilter.Inspect(compressed.AsSpan(..(compressed.Length / 2)), Array.MaxLength, new CollectingSink());
        var noChecksum = FlateFilter.Inspect(compressed.AsSpan(..^2), Array.MaxLength, new CollectingSink());
        var trailing = FlateFilter.Inspect([.. compressed, 1, 2], Array.MaxLength, new CollectingSink());
        var empty = FlateFilter.Inspect([], Array.MaxLength, new CollectingSink());

        // Assert
        Assert.False(raw.HasHeader);
        Assert.False(presetDictionary.HasHeader);
        Assert.True(truncated.HasHeader);
        Assert.False(truncated.IsComplete);
        Assert.True(noChecksum.IsComplete);
        Assert.False(noChecksum.HasChecksum);
        Assert.True(trailing.HasChecksum);
        Assert.Equal(2, trailing.TrailingBytes);
        Assert.False(empty.HasHeader);
    }

    /// <summary>
    ///     Proves that Inspect enforces the output limit, like the tolerant decoder.
    /// </summary>
    [Fact]
    public void FlateFilter_Inspect_OutputBeyondLimit_ThrowsPdfFormatException()
    {
        // Arrange
        var compressed = TestEncoders.ZlibCompress(new byte[10_000]);

        // Act and assert: the limit is exact
        var error = Assert.Throws<PdfFormatException>(() => FlateFilter.Inspect(compressed, 9_999, new CollectingSink()));
        Assert.Equal(PdfErrorCodes.LimitDecodedSize, error.Code);
        Assert.Equal(10_000, FlateFilter.Inspect(compressed, 10_000, new CollectingSink()).Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => FlateFilter.Inspect(compressed, -1, new CollectingSink()));
    }

    /// <summary>
    ///     Computes the Adler-32 checksum of data (RFC 1950) with the textbook loop.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <returns>The checksum.</returns>
    private static uint Adler32(byte[] data)
    {
        uint a = 1;
        uint b = 0;
        foreach (var value in data)
        {
            a = (a + value) % 65521;
            b = (b + a) % 65521;
        }

        return (b << 16) | a;
    }

    /// <summary>
    ///     A sink that collects the bytes it is given.
    /// </summary>
    private sealed class CollectingSink : IDecodeSink
    {
        /// <summary>
        ///     Gets the bytes received so far.
        /// </summary>
        public List<byte> Bytes { get; } = [];

        /// <inheritdoc />
        public void Consume(ReadOnlySpan<byte> bytes) => Bytes.AddRange(bytes.ToArray());
    }

    /// <summary>
    ///     Creates repeatable pseudo-random data that does not compress.
    /// </summary>
    /// <param name="length">The number of bytes.</param>
    /// <returns>The data.</returns>
    private static byte[] CreateRandomData(int length)
    {
        // A fixed seed keeps the data the same on every run; the data only feeds a round-trip test
        var data = new byte[length];
#pragma warning disable CA5394 // Random is used for repeatable test data, not for security
        new Random(1234).NextBytes(data);
#pragma warning restore CA5394
        return data;
    }
}
