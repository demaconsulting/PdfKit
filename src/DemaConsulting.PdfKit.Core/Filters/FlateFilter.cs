using System.IO.Compression;

namespace DemaConsulting.PdfKit.Filters;

/// <summary>
///     Decodes and encodes data compressed with the PDF <c>FlateDecode</c> filter (zlib/deflate, ISO 32000-2
///     §7.4.4).
/// </summary>
/// <remarks>
///     <para>
///         PDF producers and damaged downloads often leave Flate data that a strict zlib decoder rejects: a
///         wrong or missing Adler-32 checksum, a missing or invalid two-byte zlib header, or compressed data
///         that ends early or becomes invalid part-way. Mainstream PDF readers still show such content, so
///         this decoder is deliberately tolerant. It skips a valid zlib header and otherwise decodes the data
///         as raw deflate, never reads the checksum, and on truncation or corruption returns every byte it
///         decoded before that point.
///     </para>
///     <para>
///         The inflate algorithm (RFC 1951: stored, fixed-Huffman, and dynamic-Huffman blocks) is
///         implemented here rather than delegated to <c>System.IO.Compression.DeflateStream</c>, because the
///         platform decoder discards the output of a read call that hits corrupt data and its behavior on
///         damaged input differs between target frameworks. A local decoder gives exact, framework-independent
///         partial output. Huffman codes are decoded canonically, one bit at a time, which keeps the code
///         small and easy to review at an acceptable speed for PDF stream sizes.
///     </para>
///     <para>
///         The output is hard-bounded by a caller-supplied limit to defeat decompression bombs: the limit is
///         checked before any byte beyond it is written. The class is stateless and thread-safe.
///     </para>
///     <para>
///         Encoding has none of these concerns, so it uses the platform compressor
///         (<c>System.IO.Compression.ZLibStream</c>), which writes a complete zlib stream with header and
///         checksum. Its exact output may differ between .NET versions, but any of them decodes to the same
///         data.
///     </para>
/// </remarks>
internal static class FlateFilter
{
    /// <summary>
    ///     The compression method value (CM) of a zlib header that announces deflate data.
    /// </summary>
    private const int ZlibDeflateMethod = 8;

    /// <summary>
    ///     The largest window-size exponent (CINFO) a valid zlib header can carry (a 32 KiB window).
    /// </summary>
    private const int ZlibMaxWindowInfo = 7;

    /// <summary>
    ///     The FDICT bit of the zlib FLG byte, set when a four-byte preset-dictionary identifier follows the
    ///     header.
    /// </summary>
    private const int ZlibPresetDictionaryFlag = 0x20;

    /// <summary>
    ///     The length of the preset-dictionary identifier that follows a header with FDICT set.
    /// </summary>
    private const int ZlibPresetDictionaryIdLength = 4;

    /// <summary>
    ///     Decodes Flate-compressed data, tolerating a missing header, a bad checksum, truncation, and
    ///     corruption.
    /// </summary>
    /// <param name="data">The compressed data; may be empty.</param>
    /// <param name="maxOutputBytes">
    ///     The largest number of bytes the decoded output may have; must be between zero and the maximum
    ///     array length. Output of exactly this size is accepted.
    /// </param>
    /// <returns>
    ///     The decoded bytes. When the data ends early or becomes invalid, the bytes decoded before that point
    ///     (possibly none).
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="maxOutputBytes"/> is negative or larger than the maximum array length.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the decoded output would exceed <paramref name="maxOutputBytes"/>.
    /// </exception>
    public static byte[] Decode(ReadOnlySpan<byte> data, long maxOutputBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxOutputBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxOutputBytes, Array.MaxLength);

        // Skip a valid zlib header (and a preset-dictionary identifier, which PDF never uses); anything
        // else is decoded as raw deflate data, which is what producers that omit the header write
        var start = GetDeflateStart(data);
        var output = new OutputBuffer(maxOutputBytes, data.Length);
        var inflater = new Inflater(data[start..], output);
        inflater.Run();
        return output.ToArray();
    }

    /// <summary>
    ///     Compresses data into a zlib stream for the <c>FlateDecode</c> filter.
    /// </summary>
    /// <remarks>
    ///     Writers compress stream data to keep files small; the optimal compression level trades a little speed
    ///     for size, which suits documents written once and read many times. No predictor is applied. The
    ///     method has no side effects and is thread-safe.
    /// </remarks>
    /// <param name="data">The data to compress; may be empty.</param>
    /// <returns>A new array holding the zlib stream (header, deflate data, and Adler-32 checksum).</returns>
    public static byte[] Encode(ReadOnlySpan<byte> data)
    {
        // Compress into memory; disposing the compressor flushes the final block and the checksum
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(data);
        }

        return output.ToArray();
    }

    /// <summary>
    ///     Determines where the deflate data starts: after a valid zlib header, or at the first byte.
    /// </summary>
    /// <param name="data">The compressed data.</param>
    /// <returns>The offset of the first deflate byte.</returns>
    private static int GetDeflateStart(ReadOnlySpan<byte> data)
    {
        // A zlib header is two bytes whose big-endian value is a multiple of 31, with deflate as the method
        if (data.Length < 2)
        {
            return 0;
        }

        var cmf = data[0];
        var flg = data[1];
        var isHeader = (cmf & 0x0F) == ZlibDeflateMethod &&
                       cmf >> 4 <= ZlibMaxWindowInfo &&
                       ((cmf << 8) | flg) % 31 == 0;
        if (!isHeader)
        {
            return 0;
        }

        // A preset-dictionary identifier follows the header when FDICT is set
        var start = (flg & ZlibPresetDictionaryFlag) != 0 ? 2 + ZlibPresetDictionaryIdLength : 2;
        return Math.Min(start, data.Length);
    }

    /// <summary>
    ///     A growable output buffer that enforces the decoded-size limit.
    /// </summary>
    /// <remarks>
    ///     The buffer starts small and doubles on demand, so memory grows in proportion to the bytes really
    ///     produced, never to the limit. Not thread-safe; owned by one decode call.
    /// </remarks>
    private sealed class OutputBuffer
    {
        /// <summary>
        ///     The smallest initial capacity, in bytes.
        /// </summary>
        private const int MinimumCapacity = 4096;

        /// <summary>
        ///     The largest number of bytes the buffer may hold.
        /// </summary>
        private readonly long _maxBytes;

        /// <summary>
        ///     The storage; only the first <see cref="Count"/> bytes are meaningful.
        /// </summary>
        private byte[] _buffer;

        /// <summary>
        ///     Initializes a new instance of the <see cref="OutputBuffer"/> class.
        /// </summary>
        /// <param name="maxBytes">The output limit, already validated by the caller.</param>
        /// <param name="inputLength">The compressed length, used to size the initial buffer.</param>
        public OutputBuffer(long maxBytes, int inputLength)
        {
            _maxBytes = maxBytes;
            _buffer = new byte[(int)Math.Min(maxBytes, Math.Max(MinimumCapacity, inputLength * 4L))];
        }

        /// <summary>
        ///     Gets the number of bytes written so far.
        /// </summary>
        public int Count { get; private set; }

        /// <summary>
        ///     Appends one literal byte.
        /// </summary>
        /// <param name="value">The byte to append.</param>
        /// <exception cref="PdfFormatException">Thrown when the byte would exceed the output limit.</exception>
        public void Write(byte value)
        {
            EnsureRoom(1);
            _buffer[Count++] = value;
        }

        /// <summary>
        ///     Appends a run of bytes.
        /// </summary>
        /// <param name="values">The bytes to append.</param>
        /// <exception cref="PdfFormatException">Thrown when the bytes would exceed the output limit.</exception>
        public void Write(ReadOnlySpan<byte> values)
        {
            EnsureRoom(values.Length);
            values.CopyTo(_buffer.AsSpan(Count));
            Count += values.Length;
        }

        /// <summary>
        ///     Appends a copy of earlier output (an LZ77 back-reference).
        /// </summary>
        /// <remarks>
        ///     The copy is made byte by byte because the source and destination may overlap: a distance
        ///     shorter than the length repeats the most recent bytes.
        /// </remarks>
        /// <param name="distance">How far back the copy starts; between 1 and <see cref="Count"/>.</param>
        /// <param name="length">The number of bytes to copy.</param>
        /// <exception cref="PdfFormatException">Thrown when the bytes would exceed the output limit.</exception>
        public void Copy(int distance, int length)
        {
            EnsureRoom(length);
            var source = Count - distance;
            for (var i = 0; i < length; i++)
            {
                _buffer[Count++] = _buffer[source + i];
            }
        }

        /// <summary>
        ///     Returns the bytes written so far.
        /// </summary>
        /// <returns>A new array holding exactly <see cref="Count"/> bytes.</returns>
        public byte[] ToArray() => _buffer.AsSpan(0, Count).ToArray();

        /// <summary>
        ///     Makes room for more bytes, enforcing the output limit before anything is written.
        /// </summary>
        /// <param name="length">The number of bytes about to be written.</param>
        /// <exception cref="PdfFormatException">Thrown when the bytes would exceed the output limit.</exception>
        private void EnsureRoom(int length)
        {
            // Refuse before writing so that a decompression bomb never grows the buffer past the limit
            if (length > _maxBytes - Count)
            {
                throw new PdfFormatException(
                    $"The FlateDecode data expands beyond the limit of {_maxBytes} bytes.");
            }

            // Grow by doubling, capped at the limit
            if (Count + length > _buffer.Length)
            {
                var capacity = Math.Min(_maxBytes, Math.Max(Count + (long)length, _buffer.Length * 2L));
                Array.Resize(ref _buffer, (int)capacity);
            }
        }
    }

    /// <summary>
    ///     A canonical Huffman code, stored as the number of codes of each length and the symbols in code
    ///     order (the representation of RFC 1951 §3.2.2).
    /// </summary>
    /// <remarks>Immutable after construction and therefore thread-safe.</remarks>
    private sealed class HuffmanCode
    {
        /// <summary>
        ///     The longest code length deflate allows.
        /// </summary>
        public const int MaxBits = 15;

        /// <summary>
        ///     The number of codes of each length; index 0 counts unused symbols.
        /// </summary>
        private readonly short[] _counts = new short[MaxBits + 1];

        /// <summary>
        ///     The symbols ordered by code length, then by symbol value (canonical order).
        /// </summary>
        private readonly short[] _symbols;

        /// <summary>
        ///     Initializes a new instance of the <see cref="HuffmanCode"/> class from code lengths.
        /// </summary>
        /// <param name="lengths">The code length of each symbol (0 for unused symbols), each 0 to 15.</param>
        public HuffmanCode(ReadOnlySpan<byte> lengths)
        {
            _symbols = new short[lengths.Length];

            // Count the codes of each length
            foreach (var length in lengths)
            {
                _counts[length]++;
            }

            // A code is over-subscribed when more codes of some length exist than the shorter codes leave
            // room for; such a code cannot be decoded unambiguously. Incomplete codes are tolerated: a bit
            // pattern outside the code is detected during decoding instead
            var left = 1;
            var overSubscribed = false;
            for (var length = 1; length <= MaxBits; length++)
            {
                left = (left << 1) - _counts[length];
                overSubscribed |= left < 0;
            }

            IsOverSubscribed = overSubscribed;

            // Compute where each length's symbols start, then place the symbols in canonical order
            Span<int> offsets = stackalloc int[MaxBits + 1];
            for (var length = 1; length < MaxBits; length++)
            {
                offsets[length + 1] = offsets[length] + _counts[length];
            }

            for (var symbol = 0; symbol < lengths.Length; symbol++)
            {
                var length = lengths[symbol];
                if (length != 0)
                {
                    _symbols[offsets[length]] = (short)symbol;
                    offsets[length]++;
                }
            }
        }

        /// <summary>
        ///     Gets a value indicating whether the code lengths describe an over-subscribed (invalid) code.
        /// </summary>
        public bool IsOverSubscribed { get; }

        /// <summary>
        ///     Gets the number of codes of a length.
        /// </summary>
        /// <param name="length">The code length, 1 to 15.</param>
        /// <returns>The number of codes of that length.</returns>
        public int CountOf(int length) => _counts[length];

        /// <summary>
        ///     Gets the symbol at a canonical position.
        /// </summary>
        /// <param name="index">The canonical position.</param>
        /// <returns>The symbol.</returns>
        public int SymbolAt(int index) => _symbols[index];
    }

    /// <summary>
    ///     The inflate state machine for one decode call: a bit reader over the input and the block decoders.
    /// </summary>
    /// <remarks>
    ///     Every reading method reports running out of input with a negative result instead of an exception,
    ///     and every block decoder returns <see langword="false"/> when the input ends early or is invalid, so
    ///     decoding simply stops and the output written so far is kept. Not thread-safe; owned by one decode
    ///     call.
    /// </remarks>
    private ref struct Inflater
    {
        /// <summary>
        ///     The largest number of literal/length symbols a dynamic block may declare.
        /// </summary>
        private const int MaxLiteralLengthCodes = 286;

        /// <summary>
        ///     The largest number of distance symbols a dynamic block may declare.
        /// </summary>
        private const int MaxDistanceCodes = 30;

        /// <summary>
        ///     The literal/length symbol that ends a block.
        /// </summary>
        private const int EndOfBlock = 256;

        /// <summary>
        ///     The base match length of each length symbol (257 to 285), RFC 1951 §3.2.5.
        /// </summary>
        private static readonly short[] LengthBase =
        [
            3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31,
            35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258,
        ];

        /// <summary>
        ///     The number of extra bits that follow each length symbol.
        /// </summary>
        private static readonly byte[] LengthExtra =
        [
            0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2,
            3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0,
        ];

        /// <summary>
        ///     The base distance of each distance symbol (0 to 29), RFC 1951 §3.2.5.
        /// </summary>
        private static readonly ushort[] DistanceBase =
        [
            1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193,
            257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193, 12289, 16385, 24577,
        ];

        /// <summary>
        ///     The number of extra bits that follow each distance symbol.
        /// </summary>
        private static readonly byte[] DistanceExtra =
        [
            0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6,
            7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13,
        ];

        /// <summary>
        ///     The order in which a dynamic block lists the code lengths of the code-length alphabet.
        /// </summary>
        private static readonly byte[] CodeLengthOrder =
        [
            16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15,
        ];

        /// <summary>
        ///     The fixed literal/length code of RFC 1951 §3.2.6.
        /// </summary>
        private static readonly HuffmanCode FixedLiteralLengthCode = CreateFixedLiteralLengthCode();

        /// <summary>
        ///     The fixed distance code of RFC 1951 §3.2.6 (thirty 5-bit codes).
        /// </summary>
        private static readonly HuffmanCode FixedDistanceCode = CreateFixedDistanceCode();

        /// <summary>
        ///     The deflate data.
        /// </summary>
        private readonly ReadOnlySpan<byte> _input;

        /// <summary>
        ///     The output buffer.
        /// </summary>
        private readonly OutputBuffer _output;

        /// <summary>
        ///     The position of the next unread input byte.
        /// </summary>
        private int _position;

        /// <summary>
        ///     Input bits read but not yet consumed, least significant first.
        /// </summary>
        private uint _bitBuffer;

        /// <summary>
        ///     The number of valid bits in <see cref="_bitBuffer"/>.
        /// </summary>
        private int _bitCount;

        /// <summary>
        ///     Initializes a new instance of the <see cref="Inflater"/> struct.
        /// </summary>
        /// <param name="input">The deflate data.</param>
        /// <param name="output">The output buffer.</param>
        public Inflater(ReadOnlySpan<byte> input, OutputBuffer output)
        {
            _input = input;
            _output = output;
            _position = 0;
            _bitBuffer = 0;
            _bitCount = 0;
        }

        /// <summary>
        ///     Decodes blocks until the final block ends, the input runs out, or invalid data is found.
        /// </summary>
        /// <exception cref="PdfFormatException">Thrown when the output limit would be exceeded.</exception>
        public void Run()
        {
            while (true)
            {
                // Each block starts with a final-block flag and a two-bit block type
                var isFinal = ReadBits(1);
                var type = ReadBits(2);
                if (isFinal < 0 || type < 0)
                {
                    return;
                }

                var completed = type switch
                {
                    0 => DecodeStoredBlock(),
                    1 => DecodeHuffmanBlock(FixedLiteralLengthCode, FixedDistanceCode),
                    2 => DecodeDynamicBlock(),
                    _ => false,
                };

                // Stop after the final block (ignoring any trailing checksum) or at truncation or corruption
                if (!completed || isFinal == 1)
                {
                    return;
                }
            }
        }

        /// <summary>
        ///     Builds the fixed literal/length code.
        /// </summary>
        /// <returns>The fixed code.</returns>
        private static HuffmanCode CreateFixedLiteralLengthCode()
        {
            // RFC 1951 §3.2.6: 0-143 use 8 bits, 144-255 use 9, 256-279 use 7, and 280-287 use 8
            var lengths = new byte[288];
            lengths.AsSpan(0, 144).Fill(8);
            lengths.AsSpan(144, 112).Fill(9);
            lengths.AsSpan(256, 24).Fill(7);
            lengths.AsSpan(280, 8).Fill(8);
            return new HuffmanCode(lengths);
        }

        /// <summary>
        ///     Builds the fixed distance code.
        /// </summary>
        /// <returns>The fixed code.</returns>
        private static HuffmanCode CreateFixedDistanceCode()
        {
            var lengths = new byte[MaxDistanceCodes];
            lengths.AsSpan().Fill(5);
            return new HuffmanCode(lengths);
        }

        /// <summary>
        ///     Reads bits from the input, least significant bit first.
        /// </summary>
        /// <param name="count">The number of bits to read, 0 to 16.</param>
        /// <returns>The bits as an unsigned value, or -1 when the input runs out.</returns>
        private int ReadBits(int count)
        {
            // Refill the bit buffer one byte at a time until it holds enough bits
            while (_bitCount < count)
            {
                if (_position >= _input.Length)
                {
                    return -1;
                }

                _bitBuffer |= (uint)_input[_position++] << _bitCount;
                _bitCount += 8;
            }

            var value = (int)(_bitBuffer & ((1u << count) - 1));
            _bitBuffer >>= count;
            _bitCount -= count;
            return value;
        }

        /// <summary>
        ///     Decodes one symbol of a Huffman code.
        /// </summary>
        /// <remarks>
        ///     Walks the canonical code one bit at a time (as in the zlib reference decoder "puff"): at each
        ///     length the codes of that length form a contiguous range, so the bits read so far either fall in
        ///     that range, identifying the symbol, or the walk continues with the next length.
        /// </remarks>
        /// <param name="code">The Huffman code.</param>
        /// <returns>The symbol, or -1 when the input runs out or the bits match no code.</returns>
        private int DecodeSymbol(HuffmanCode code)
        {
            var bits = 0;
            var first = 0;
            var index = 0;
            for (var length = 1; length <= HuffmanCode.MaxBits; length++)
            {
                var bit = ReadBits(1);
                if (bit < 0)
                {
                    return -1;
                }

                bits |= bit;
                var count = code.CountOf(length);
                if (bits - first < count)
                {
                    return code.SymbolAt(index + bits - first);
                }

                index += count;
                first = (first + count) << 1;
                bits <<= 1;
            }

            return -1;
        }

        /// <summary>
        ///     Decodes a stored (uncompressed) block.
        /// </summary>
        /// <returns><see langword="true"/> when the block was complete and valid.</returns>
        /// <exception cref="PdfFormatException">Thrown when the output limit would be exceeded.</exception>
        private bool DecodeStoredBlock()
        {
            // A stored block starts at a byte boundary with LEN and its one's complement NLEN
            _bitBuffer = 0;
            _bitCount = 0;
            if (_position + 4 > _input.Length)
            {
                return false;
            }

            var length = _input[_position] | (_input[_position + 1] << 8);
            var complement = _input[_position + 2] | (_input[_position + 3] << 8);
            _position += 4;
            if (length != (~complement & 0xFFFF))
            {
                return false;
            }

            // Copy what is present; a truncated block still yields its available bytes
            var available = Math.Min(length, _input.Length - _position);
            _output.Write(_input.Slice(_position, available));
            _position += available;
            return available == length;
        }

        /// <summary>
        ///     Decodes the code definitions of a dynamic-Huffman block, then the block itself.
        /// </summary>
        /// <returns><see langword="true"/> when the block was complete and valid.</returns>
        /// <exception cref="PdfFormatException">Thrown when the output limit would be exceeded.</exception>
        private bool DecodeDynamicBlock()
        {
            // Read the symbol counts of the three codes
            var literalLengthBits = ReadBits(5);
            var distanceBits = ReadBits(5);
            var codeLengthBits = ReadBits(4);
            if (literalLengthBits < 0 || distanceBits < 0 || codeLengthBits < 0)
            {
                return false;
            }

            var literalLengthCount = literalLengthBits + 257;
            var distanceCount = distanceBits + 1;
            var codeLengthCount = codeLengthBits + 4;
            if (literalLengthCount > MaxLiteralLengthCodes || distanceCount > MaxDistanceCodes)
            {
                return false;
            }

            // Read the code-length code, whose lengths are listed in a fixed permuted order
            Span<byte> codeLengthLengths = stackalloc byte[CodeLengthOrder.Length];
            for (var i = 0; i < codeLengthCount; i++)
            {
                var length = ReadBits(3);
                if (length < 0)
                {
                    return false;
                }

                codeLengthLengths[CodeLengthOrder[i]] = (byte)length;
            }

            var codeLengthCode = new HuffmanCode(codeLengthLengths);
            if (codeLengthCode.IsOverSubscribed)
            {
                return false;
            }

            // Read the literal/length and distance code lengths, which share one run-length-coded sequence;
            // a code without the end-of-block symbol could never end its block
            var lengths = new byte[literalLengthCount + distanceCount];
            if (!ReadCodeLengths(codeLengthCode, lengths) || lengths[EndOfBlock] == 0)
            {
                return false;
            }

            var literalLengthCode = new HuffmanCode(lengths.AsSpan(0, literalLengthCount));
            var distanceCode = new HuffmanCode(lengths.AsSpan(literalLengthCount));
            if (literalLengthCode.IsOverSubscribed || distanceCode.IsOverSubscribed)
            {
                return false;
            }

            return DecodeHuffmanBlock(literalLengthCode, distanceCode);
        }

        /// <summary>
        ///     Reads the run-length-coded code lengths of a dynamic block.
        /// </summary>
        /// <param name="codeLengthCode">The code-length code.</param>
        /// <param name="lengths">Receives the code lengths; its length is the number to read.</param>
        /// <returns><see langword="true"/> when every length was read and valid.</returns>
        private bool ReadCodeLengths(HuffmanCode codeLengthCode, Span<byte> lengths)
        {
            var index = 0;
            while (index < lengths.Length)
            {
                var symbol = DecodeSymbol(codeLengthCode);
                if (symbol < 0)
                {
                    return false;
                }

                // Symbols 0-15 are lengths themselves
                if (symbol < 16)
                {
                    lengths[index++] = (byte)symbol;
                    continue;
                }

                // Symbol 16 repeats the previous length 3-6 times; 17 and 18 repeat zero 3-10 and 11-138 times
                var (repeatValue, extraBits, minimum) = symbol switch
                {
                    16 => (index > 0 ? lengths[index - 1] : -1, 2, 3),
                    17 => (0, 3, 3),
                    _ => (0, 7, 11),
                };

                var extra = ReadBits(extraBits);
                var repeatCount = extra + minimum;
                if (repeatValue < 0 || extra < 0 || index + repeatCount > lengths.Length)
                {
                    return false;
                }

                lengths.Slice(index, repeatCount).Fill((byte)repeatValue);
                index += repeatCount;
            }

            return true;
        }

        /// <summary>
        ///     Decodes the literals and back-references of a Huffman-coded block.
        /// </summary>
        /// <param name="literalLengthCode">The literal/length code.</param>
        /// <param name="distanceCode">The distance code.</param>
        /// <returns><see langword="true"/> when the block ended with its end-of-block symbol.</returns>
        /// <exception cref="PdfFormatException">Thrown when the output limit would be exceeded.</exception>
        private bool DecodeHuffmanBlock(HuffmanCode literalLengthCode, HuffmanCode distanceCode)
        {
            while (true)
            {
                var symbol = DecodeSymbol(literalLengthCode);
                if (symbol < 0)
                {
                    return false;
                }

                // A literal byte, the end of the block, or the length of a back-reference
                if (symbol < EndOfBlock)
                {
                    _output.Write((byte)symbol);
                }
                else if (symbol == EndOfBlock)
                {
                    return true;
                }
                else if (!CopyMatch(symbol - EndOfBlock - 1, distanceCode))
                {
                    return false;
                }
            }
        }

        /// <summary>
        ///     Decodes the rest of a back-reference and copies the matched bytes.
        /// </summary>
        /// <param name="lengthIndex">The length symbol minus 257.</param>
        /// <param name="distanceCode">The distance code.</param>
        /// <returns><see langword="true"/> when the back-reference was complete and valid.</returns>
        /// <exception cref="PdfFormatException">Thrown when the output limit would be exceeded.</exception>
        private bool CopyMatch(int lengthIndex, HuffmanCode distanceCode)
        {
            // Symbols 286 and 287 exist in the fixed code but are not valid lengths
            if (lengthIndex >= LengthBase.Length)
            {
                return false;
            }

            var lengthExtra = ReadBits(LengthExtra[lengthIndex]);
            var distanceSymbol = DecodeSymbol(distanceCode);
            if (lengthExtra < 0 || distanceSymbol < 0 || distanceSymbol >= DistanceBase.Length)
            {
                return false;
            }

            var distanceExtra = ReadBits(DistanceExtra[distanceSymbol]);
            if (distanceExtra < 0)
            {
                return false;
            }

            // A distance reaching back before the start of the output is corrupt data
            var length = LengthBase[lengthIndex] + lengthExtra;
            var distance = DistanceBase[distanceSymbol] + distanceExtra;
            if (distance > _output.Count)
            {
                return false;
            }

            _output.Copy(distance, length);
            return true;
        }
    }
}
