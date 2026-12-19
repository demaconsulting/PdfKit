using DemaConsulting.PdfKit.Filters;

namespace DemaConsulting.PdfKit.Core.Tests.Filters;

/// <summary>
///     Unit tests for the <see cref="DecodeOutput"/> class.
/// </summary>
public class DecodeOutputTests
{
    /// <summary>
    ///     Proves that bytes written singly, as a span, and in place come back in order.
    /// </summary>
    [Fact]
    public void DecodeOutput_ToArray_WrittenBytesSpansAndReservedSpans_ReturnsAllInOrder()
    {
        // Arrange: an output that will receive a byte, a span, and a reserved span
        using var output = new DecodeOutput("TestDecode", 100, 0);

        // Act: write the three ways
        output.Write((byte)'a');
        output.Write("bcd"u8);
        var reserved = output.GetSpan(2);
        reserved[0] = (byte)'e';
        reserved[1] = (byte)'f';
        output.Advance(2);

        // Assert: the bytes in order, and the count
        Assert.Equal("abcdef", System.Text.Encoding.ASCII.GetString(output.ToArray()));
        Assert.Equal(6, output.Count);
    }

    /// <summary>
    ///     Proves that a back-reference copies earlier output, repeating the most recent bytes when it overlaps.
    /// </summary>
    [Fact]
    public void DecodeOutput_Copy_OverlappingAndNonOverlapping_RepeatsEarlierOutput()
    {
        // Arrange: bytes 1 and 2, then an overlapping copy of five bytes at distance 2, then a non-overlapping copy
        using var output = new DecodeOutput("TestDecode", 100, 0);
        output.Write([1, 2]);

        // Act: copy at distance 2 (overlapping), then the first four bytes again at distance 7
        output.Copy(2, 5);
        output.Copy(7, 4);

        // Assert: 1 2, then 1 2 1 2 1, then 1 2 1 2
        Assert.Equal([1, 2, 1, 2, 1, 2, 1, 1, 2, 1, 2], output.ToArray());
    }

    /// <summary>
    ///     Proves that output of exactly the limit is accepted and one byte more is refused before it is written,
    ///     naming the filter.
    /// </summary>
    [Fact]
    public void DecodeOutput_Write_AtAndBeyondLimit_AcceptsLimitAndRefusesMore()
    {
        // Arrange: an output limited to four bytes
        using var output = new DecodeOutput("TestDecode", 4, 0);

        // Act: fill it, then try to add one byte and to reserve one byte
        output.Write("abcd"u8);
        var write = Assert.Throws<PdfFormatException>(() => output.Write((byte)'e'));
        var reserve = Assert.Throws<PdfFormatException>(() => output.GetSpan(1));

        // Assert: the four bytes are kept, and the error names the filter and the limit
        Assert.Equal("abcd", System.Text.Encoding.ASCII.GetString(output.ToArray()));
        Assert.Contains("TestDecode", write.Message, StringComparison.Ordinal);
        Assert.Contains("4", reserve.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that output spanning several chunks, with back-references of the largest distance near the chunk
    ///     boundaries, matches a plain reference computation.
    /// </summary>
    [Fact]
    public void DecodeOutput_Copy_AcrossChunkBoundaries_MatchesReference()
    {
        // Arrange: about 2.6 MiB built from a counter pattern and 258-byte copies at the farthest distance,
        // mirrored in a plain list
        var reference = new List<byte>();
        using var output = new DecodeOutput("TestDecode", int.MaxValue, 0);
        var block = new byte[60_000];

        // Act: alternate a block of counter bytes with a long-distance copy, 45 times
        for (var round = 0; round < 45; round++)
        {
            for (var i = 0; i < block.Length; i++)
            {
                block[i] = (byte)(i + round);
            }

            output.Write(block);
            reference.AddRange(block);

            for (var copy = 0; copy < 20; copy++)
            {
                output.Copy(32768, 258);
                for (var i = 0; i < 258; i++)
                {
                    reference.Add(reference[^32768]);
                }
            }
        }

        // Assert: the same bytes, past two chunk boundaries
        Assert.True(reference.Count > 2 * DecodeOutput.ChunkBytes);
        Assert.Equal(reference.Count, output.Count);
        Assert.True(reference.ToArray().AsSpan().SequenceEqual(output.ToArray()));
    }

    /// <summary>
    ///     Proves that an output with a sink hands every byte to the sink in order, past several chunk boundaries and
    ///     with back-references that reach across them, without keeping the output, and refuses <c>ToArray</c>.
    /// </summary>
    [Fact]
    public void DecodeOutput_Flush_WithSink_DeliversAllBytesInOrderWithoutRetention()
    {
        // Arrange: the same mixture of blocks and farthest copies as the reference test, mirrored in a plain list
        var reference = new List<byte>();
        var sink = new CollectingSink();
        using var output = new DecodeOutput("TestDecode", int.MaxValue, 0, sink);
        var block = new byte[60_000];

        // Act
        for (var round = 0; round < 45; round++)
        {
            for (var i = 0; i < block.Length; i++)
            {
                block[i] = (byte)(i + round);
            }

            output.Write(block);
            reference.AddRange(block);
            for (var copy = 0; copy < 20; copy++)
            {
                output.Copy(32768, 258);
                for (var i = 0; i < 258; i++)
                {
                    reference.Add(reference[^32768]);
                }
            }
        }

        var deliveredBeforeFlush = sink.Bytes.Count;
        output.Flush();

        // Assert: complete and in order, delivered in pieces of at most one chunk before the last flush
        Assert.True(reference.Count > 2 * DecodeOutput.ChunkBytes);
        Assert.True(deliveredBeforeFlush >= DecodeOutput.ChunkBytes);
        Assert.True(sink.MaxPiece <= DecodeOutput.ChunkBytes);
        Assert.True(reference.ToArray().AsSpan().SequenceEqual(sink.Bytes.ToArray()));
        Assert.Throws<InvalidOperationException>(output.ToArray);
    }

    /// <summary>
    ///     Proves that flushing an output without a sink does nothing.
    /// </summary>
    [Fact]
    public void DecodeOutput_Flush_WithoutSink_KeepsOutput()
    {
        // Arrange
        using var output = new DecodeOutput("TestDecode", 100, 0);
        output.Write("abc"u8);

        // Act
        output.Flush();

        // Assert
        Assert.Equal("abc", System.Text.Encoding.ASCII.GetString(output.ToArray()));
    }

    /// <summary>
    ///     A sink that collects what it is given and the size of the largest piece.
    /// </summary>
    private sealed class CollectingSink : IDecodeSink
    {
        /// <summary>
        ///     Gets the bytes received so far.
        /// </summary>
        public List<byte> Bytes { get; } = [];

        /// <summary>
        ///     Gets the length of the largest piece received.
        /// </summary>
        public int MaxPiece { get; private set; }

        /// <inheritdoc />
        public void Consume(ReadOnlySpan<byte> bytes)
        {
            Bytes.AddRange(bytes.ToArray());
            MaxPiece = Math.Max(MaxPiece, bytes.Length);
        }
    }

    /// <summary>
    ///     Proves that disposing returns the buffers and may be repeated.
    /// </summary>
    [Fact]
    public void DecodeOutput_Dispose_CalledTwice_DoesNotThrow()
    {
        // Arrange: an output holding more than one chunk
        using var output = new DecodeOutput("TestDecode", int.MaxValue, 0);
        output.GetSpan(60_000).Clear();
        output.Advance(60_000);

        // Act: dispose twice
        output.Dispose();
        var second = Record.Exception(output.Dispose);

        // Assert: disposing again is harmless
        Assert.Null(second);
    }

    /// <summary>
    ///     Proves that an output filled exactly to its limit keeps every byte in order across chunks, and refuses the
    ///     next byte.
    /// </summary>
    [Fact]
    public void DecodeOutput_GetSpan_FillToLimit_KeepsAllBytesAndRefusesNext()
    {
        // Arrange: a limit of 8 MiB, filled in 4 KiB steps with a byte that depends on the step
        const int limit = 8 * 1024 * 1024;
        using var output = new DecodeOutput("TestDecode", limit, 0);

        // Act: fill the output, then try one more byte
        for (var i = 0; i < limit / 4096; i++)
        {
            output.GetSpan(4096).Fill((byte)i);
            output.Advance(4096);
        }

        var error = Assert.Throws<PdfFormatException>(() => output.Write((byte)0));

        // Assert: the limit is reported, and the result has every byte in order
        Assert.Equal(PdfErrorCodes.LimitDecodedSize, error.Code);
        Assert.Equal("limit.decoded-size", error.Code);
        Assert.Equal(limit, output.Count);
        var result = output.ToArray();
        Assert.Equal(limit, result.Length);
        for (var i = 0; i < limit / 4096; i++)
        {
            Assert.Equal((byte)i, result[i * 4096]);
            Assert.Equal((byte)i, result[((i + 1) * 4096) - 1]);
        }
    }

    /// <summary>
    ///     Proves that the pool keeps at most <see cref="DecodeOutput.MaxPooledPerBucket"/> of the chunks of a large
    ///     decode: the chunks are marked, the decode is disposed, and no more than that many marked chunks can be
    ///     rented again (an unbounded pool would return nearly all of them).
    /// </summary>
    [Fact]
    public void DecodeOutput_Dispose_LargeDecode_RetainsOnlyBoundedChunks()
    {
        // Arrange: a 64 MiB decode of marked bytes, far above what the pool may keep
        const byte marker = 0xAB;
        const int limit = 64 * 1024 * 1024;
        using (var output = new DecodeOutput("TestDecode", limit, 0))
        {
            for (var i = 0; i < limit / 65536; i++)
            {
                output.GetSpan(65536).Fill(marker);
                output.Advance(65536);
            }
        }

        // Act: rent more chunks than were decoded, and count those that still hold the marker (reused ones)
        var rented = new List<byte[]>();
        for (var i = 0; i < (limit / DecodeOutput.ChunkBytes) + 8; i++)
        {
            rented.Add(DecodeOutput.Pool.Rent(DecodeOutput.ChunkBytes));
        }

        var reused = rented.Count(chunk => chunk[0] == marker);
        foreach (var chunk in rented)
        {
            DecodeOutput.Pool.Return(chunk);
        }

        // Assert: only the pool's bounded share survived (other tests can only take some of it)
        Assert.True(reused <= DecodeOutput.MaxPooledPerBucket, $"{reused} marked chunks were retained.");
    }
}
