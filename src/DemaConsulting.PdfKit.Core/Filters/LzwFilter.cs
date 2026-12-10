namespace DemaConsulting.PdfKit.Filters;

/// <summary>
///     Decodes data compressed with the PDF <c>LZWDecode</c> filter (ISO 32000-2 §7.4.4).
/// </summary>
/// <remarks>
///     <para>
///         The stream layout is the classic variable-width LZW of TIFF: an initial table of 258 entries (codes
///         0-255 are literal bytes, 256 clears the table, 257 ends the data, 258 is the first assigned code),
///         codes packed most-significant bit first, and a code width that starts at 9 bits and grows to at
///         most 12. The <c>/EarlyChange</c> parameter selects when the width grows: one code early (the
///         default, as TIFF does) or exactly when the table fills the current width.
///     </para>
///     <para>
///         The decoder is tolerant in the same way as <see cref="FlateFilter"/>: data that ends without the
///         end-of-data code, or that contains a code not yet in the table (corruption, or the wrong
///         <c>/EarlyChange</c>), stops decoding and returns the bytes decoded before that point. The output is
///         hard-bounded by a caller-supplied limit, checked before any byte beyond it is written, so a tiny
///         stream whose table entries chain into an enormous expansion cannot exhaust memory. Ported from the
///         CanvasNet LZW decoder (same owner, MIT). The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class LzwFilter
{
    /// <summary>
    ///     The code that clears the table.
    /// </summary>
    private const int ClearCode = 256;

    /// <summary>
    ///     The code that ends the data.
    /// </summary>
    private const int EndCode = 257;

    /// <summary>
    ///     The first dynamically assigned table code.
    /// </summary>
    private const int FirstCode = 258;

    /// <summary>
    ///     The maximum number of table entries (12-bit codes).
    /// </summary>
    private const int MaxTableSize = 4096;

    /// <summary>
    ///     The code width at the start of the data and after each clear code, in bits.
    /// </summary>
    private const int InitialCodeWidth = 9;

    /// <summary>
    ///     The maximum code width, in bits.
    /// </summary>
    private const int MaxCodeWidth = 12;

    /// <summary>
    ///     The smallest initial output-buffer size, in bytes.
    /// </summary>
    private const int InitialBufferBytes = 4096;

    /// <summary>
    ///     Decodes LZW-compressed data up to its end-of-data code, tolerating truncation and invalid codes.
    /// </summary>
    /// <param name="data">The compressed data; may be empty.</param>
    /// <param name="earlyChange">
    ///     <see langword="true"/> to grow the code width one code early (the PDF default,
    ///     <c>/EarlyChange 1</c>); <see langword="false"/> for <c>/EarlyChange 0</c>.
    /// </param>
    /// <param name="maxOutputBytes">
    ///     The largest number of bytes the decoded output may have; must be between zero and the maximum
    ///     array length. Output of exactly this size is accepted.
    /// </param>
    /// <returns>
    ///     The decoded bytes. When the data ends early or holds an invalid code, the bytes decoded before that
    ///     point (possibly none).
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="maxOutputBytes"/> is negative or larger than the maximum array length.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the decoded output would exceed <paramref name="maxOutputBytes"/>.
    /// </exception>
    public static byte[] Decode(ReadOnlySpan<byte> data, bool earlyChange, long maxOutputBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxOutputBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxOutputBytes, Array.MaxLength);

        var table = new CodeTable(earlyChange);

        // The output grows on demand, in proportion to the bytes actually produced
        var output = new byte[(int)Math.Min(maxOutputBytes, Math.Max(InitialBufferBytes, data.Length * 4L))];
        var count = 0;
        var oldCode = -1;
        var reader = new BitReader(data);

        // Running out of data, the end code, or an invalid code ends decoding
        while (reader.TryRead(table.CodeWidth, out var code))
        {
            if (code == EndCode)
            {
                break;
            }

            if (code == ClearCode)
            {
                table.Reset();
                oldCode = -1;
                continue;
            }

            // Work out the length of the sequence the code stands for; an invalid code ends decoding
            var sequenceLength = table.GetSequenceLength(code, oldCode);
            if (sequenceLength < 0)
            {
                break;
            }

            EnsureRoom(ref output, count, sequenceLength, maxOutputBytes);
            table.WriteSequence(code, oldCode, output, count, sequenceLength);

            // Add the previous sequence plus this sequence's first byte to the table, widening the codes
            table.AddEntry(oldCode, output[count]);
            count += sequenceLength;
            oldCode = code;
        }

        return Trim(output, count);
    }

    /// <summary>
    ///     Enforces the output limit before a sequence is written, growing the output buffer when needed.
    /// </summary>
    /// <param name="output">The output buffer; replaced by a larger copy when it is too small.</param>
    /// <param name="count">The number of bytes already written.</param>
    /// <param name="sequenceLength">The number of bytes about to be written.</param>
    /// <param name="maxOutputBytes">The output limit.</param>
    /// <exception cref="PdfFormatException">Thrown when the sequence would exceed the limit.</exception>
    private static void EnsureRoom(ref byte[] output, int count, int sequenceLength, long maxOutputBytes)
    {
        // Refuse before writing so that a decompression bomb never grows the output past the limit
        if (sequenceLength > maxOutputBytes - count)
        {
            throw new PdfFormatException(
                $"The LZWDecode data expands beyond the limit of {maxOutputBytes} bytes.");
        }

        if (count + sequenceLength > output.Length)
        {
            var capacity = Math.Min(maxOutputBytes, Math.Max(count + (long)sequenceLength, output.Length * 2L));
            Array.Resize(ref output, (int)capacity);
        }
    }

    /// <summary>
    ///     Returns the meaningful part of the output buffer.
    /// </summary>
    /// <param name="output">The output buffer.</param>
    /// <param name="count">The number of bytes written.</param>
    /// <returns>The output itself when it is exactly full; otherwise a copy of the first bytes.</returns>
    private static byte[] Trim(byte[] output, int count) =>
        count == output.Length ? output : output.AsSpan(0, count).ToArray();

    /// <summary>
    ///     Reads codes of a given width from a byte sequence, most significant bit first.
    /// </summary>
    private ref struct BitReader
    {
        /// <summary>
        ///     The compressed data.
        /// </summary>
        private readonly ReadOnlySpan<byte> _data;

        /// <summary>
        ///     The position of the next byte to load into the bit buffer.
        /// </summary>
        private int _bytePosition;

        /// <summary>
        ///     The bits loaded but not yet consumed, in its low <see cref="_bitCount"/> bits.
        /// </summary>
        private ulong _bitBuffer;

        /// <summary>
        ///     The number of unconsumed bits in the bit buffer.
        /// </summary>
        private int _bitCount;

        /// <summary>
        ///     Initializes a new instance of the <see cref="BitReader"/> struct.
        /// </summary>
        /// <param name="data">The compressed data.</param>
        public BitReader(ReadOnlySpan<byte> data)
        {
            _data = data;
            _bytePosition = 0;
            _bitBuffer = 0;
            _bitCount = 0;
        }

        /// <summary>
        ///     Reads the next code.
        /// </summary>
        /// <param name="codeWidth">The width of the code, in bits.</param>
        /// <param name="code">Receives the code; 0 when the data has ended.</param>
        /// <returns><see langword="false"/> when the data ends before a whole code is available.</returns>
        public bool TryRead(int codeWidth, out int code)
        {
            while (_bitCount < codeWidth)
            {
                if (_bytePosition >= _data.Length)
                {
                    code = 0;
                    return false;
                }

                _bitBuffer = (_bitBuffer << 8) | _data[_bytePosition++];
                _bitCount += 8;
            }

            _bitCount -= codeWidth;
            code = (int)((_bitBuffer >> _bitCount) & ((1UL << codeWidth) - 1));
            _bitBuffer &= (1UL << _bitCount) - 1;
            return true;
        }
    }

    /// <summary>
    ///     The string table of the decoder: each entry is an earlier entry followed by one byte.
    /// </summary>
    /// <remarks>
    ///     Entry n (from <see cref="FirstCode"/>) is entry <c>_prefixOf[n]</c> followed by <c>_suffixOf[n]</c>;
    ///     <c>_lengthOf[n]</c> is its total length. Entries 0-255 are the single literal bytes.
    /// </remarks>
    private sealed class CodeTable
    {
        /// <summary>
        ///     The prefix link of each table entry.
        /// </summary>
        private readonly int[] _prefixOf = new int[MaxTableSize];

        /// <summary>
        ///     The suffix byte of each table entry.
        /// </summary>
        private readonly byte[] _suffixOf = new byte[MaxTableSize];

        /// <summary>
        ///     The sequence length of each table entry.
        /// </summary>
        private readonly int[] _lengthOf = new int[MaxTableSize];

        /// <summary>
        ///     How many codes early the code width grows: 1 for <c>/EarlyChange 1</c>, otherwise 0.
        /// </summary>
        private readonly int _earlyChangeAmount;

        /// <summary>
        ///     The largest next code that still fits the current code width.
        /// </summary>
        private int _maxCode;

        /// <summary>
        ///     Initializes a new instance of the <see cref="CodeTable"/> class holding only the literal bytes.
        /// </summary>
        /// <param name="earlyChange">Whether the code width grows one code early.</param>
        public CodeTable(bool earlyChange)
        {
            _earlyChangeAmount = earlyChange ? 1 : 0;
            for (var literal = 0; literal < 256; literal++)
            {
                _suffixOf[literal] = (byte)literal;
                _lengthOf[literal] = 1;
            }

            Reset();
        }

        /// <summary>
        ///     Gets the current code width, in bits.
        /// </summary>
        public int CodeWidth { get; private set; }

        /// <summary>
        ///     Gets the next table code to be assigned.
        /// </summary>
        public int NextCode { get; private set; }

        /// <summary>
        ///     Forgets the assigned entries and returns to the initial code width, as a clear code requires.
        /// </summary>
        public void Reset()
        {
            CodeWidth = InitialCodeWidth;
            _maxCode = (1 << CodeWidth) - 1 - _earlyChangeAmount;
            NextCode = FirstCode;
        }

        /// <summary>
        ///     Determines the length of the byte sequence a code stands for, validating the code.
        /// </summary>
        /// <param name="code">The code just read (not the clear or end code).</param>
        /// <param name="oldCode">The previous code, or -1 directly after a clear code or at the start.</param>
        /// <returns>The sequence length, or -1 when the code is not valid in the current table state.</returns>
        public int GetSequenceLength(int code, int oldCode)
        {
            // Directly after a clear code only a literal byte is valid
            if (oldCode < 0)
            {
                return code < ClearCode ? 1 : -1;
            }

            // An existing entry, or the entry being defined right now
            if (code < NextCode)
            {
                return _lengthOf[code];
            }

            return code == NextCode ? _lengthOf[oldCode] + 1 : -1;
        }

        /// <summary>
        ///     Writes the byte sequence a code stands for into the output.
        /// </summary>
        /// <param name="code">The code (not the clear or end code), already validated by <see cref="GetSequenceLength"/>.</param>
        /// <param name="oldCode">The previous code, or -1 directly after a clear code or at the start.</param>
        /// <param name="output">The output buffer, already large enough.</param>
        /// <param name="start">The index of the sequence's first byte.</param>
        /// <param name="length">The sequence's length.</param>
        public void WriteSequence(int code, int oldCode, byte[] output, int start, int length)
        {
            // The code being defined right now is the previous sequence plus its own first byte (the classic
            // "KwKwK" case)
            if (oldCode >= 0 && code == NextCode)
            {
                WriteEntry(oldCode, output, start, length - 1);
                output[start + length - 1] = output[start];
            }
            else
            {
                WriteEntry(code, output, start, length);
            }
        }

        /// <summary>
        ///     Adds the previous sequence plus the first byte of the current one to the table, widening the codes
        ///     when the table fills the current width.
        /// </summary>
        /// <param name="oldCode">The previous code, or -1 directly after a clear code, when nothing is added.</param>
        /// <param name="firstByte">The first byte of the current sequence.</param>
        public void AddEntry(int oldCode, byte firstByte)
        {
            if (oldCode < 0 || NextCode >= MaxTableSize)
            {
                return;
            }

            _prefixOf[NextCode] = oldCode;
            _suffixOf[NextCode] = firstByte;
            _lengthOf[NextCode] = _lengthOf[oldCode] + 1;
            NextCode++;

            if (NextCode > _maxCode && CodeWidth < MaxCodeWidth)
            {
                CodeWidth++;
                _maxCode = (1 << CodeWidth) - 1 - _earlyChangeAmount;
            }
        }

        /// <summary>
        ///     Writes the full byte sequence of a table code into the output, back to front.
        /// </summary>
        /// <param name="code">The table code (a literal below 256, or an entry from 258).</param>
        /// <param name="output">The output buffer, already large enough.</param>
        /// <param name="start">The index of the sequence's first byte.</param>
        /// <param name="length">The sequence's length.</param>
        private void WriteEntry(int code, byte[] output, int start, int length)
        {
            var position = start + length - 1;
            var current = code;
            while (current >= FirstCode)
            {
                output[position--] = _suffixOf[current];
                current = _prefixOf[current];
            }

            output[position] = (byte)current;
        }
    }
}
