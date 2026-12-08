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

        var earlyChangeAmount = earlyChange ? 1 : 0;

        // Entry n (from FirstCode) is entry prefixOf[n] followed by suffixOf[n]; lengthOf[n] is its total
        // length. Entries 0-255 are the single literal bytes
        var prefixOf = new int[MaxTableSize];
        var suffixOf = new byte[MaxTableSize];
        var lengthOf = new int[MaxTableSize];
        for (var literal = 0; literal < 256; literal++)
        {
            suffixOf[literal] = (byte)literal;
            lengthOf[literal] = 1;
        }

        // The output grows on demand, in proportion to the bytes actually produced
        var output = new byte[(int)Math.Min(maxOutputBytes, Math.Max(InitialBufferBytes, data.Length * 4L))];
        var count = 0;

        var codeWidth = InitialCodeWidth;
        var maxCode = (1 << codeWidth) - 1 - earlyChangeAmount;
        var nextCode = FirstCode;
        var oldCode = -1;

        var bytePosition = 0;
        ulong bitBuffer = 0;
        var bitCount = 0;

        while (true)
        {
            // Read the next code, most significant bit first; running out of data ends decoding
            while (bitCount < codeWidth)
            {
                if (bytePosition >= data.Length)
                {
                    return Trim(output, count);
                }

                bitBuffer = (bitBuffer << 8) | data[bytePosition++];
                bitCount += 8;
            }

            bitCount -= codeWidth;
            var code = (int)((bitBuffer >> bitCount) & ((1UL << codeWidth) - 1));
            bitBuffer &= (1UL << bitCount) - 1;

            if (code == EndCode)
            {
                return Trim(output, count);
            }

            if (code == ClearCode)
            {
                codeWidth = InitialCodeWidth;
                maxCode = (1 << codeWidth) - 1 - earlyChangeAmount;
                nextCode = FirstCode;
                oldCode = -1;
                continue;
            }

            // Work out the length of the sequence the code stands for; an invalid code ends decoding
            var sequenceLength = GetSequenceLength(code, oldCode, nextCode, lengthOf);
            if (sequenceLength < 0)
            {
                return Trim(output, count);
            }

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

            // Write the sequence; the code being defined right now is the previous sequence plus its own first
            // byte (the classic "KwKwK" case)
            if (oldCode >= 0 && code == nextCode)
            {
                WriteSequence(oldCode, output, count, sequenceLength - 1, prefixOf, suffixOf);
                output[count + sequenceLength - 1] = output[count];
            }
            else
            {
                WriteSequence(code, output, count, sequenceLength, prefixOf, suffixOf);
            }

            // Add the previous sequence plus this sequence's first byte to the table, widening the codes
            if (oldCode >= 0 && nextCode < MaxTableSize)
            {
                prefixOf[nextCode] = oldCode;
                suffixOf[nextCode] = output[count];
                lengthOf[nextCode] = lengthOf[oldCode] + 1;
                nextCode++;

                if (nextCode > maxCode && codeWidth < MaxCodeWidth)
                {
                    codeWidth++;
                    maxCode = (1 << codeWidth) - 1 - earlyChangeAmount;
                }
            }

            count += sequenceLength;
            oldCode = code;
        }
    }

    /// <summary>
    ///     Determines the length of the byte sequence a code stands for, validating the code.
    /// </summary>
    /// <param name="code">The code just read (not the clear or end code).</param>
    /// <param name="oldCode">The previous code, or -1 directly after a clear code or at the start.</param>
    /// <param name="nextCode">The next table code to be assigned.</param>
    /// <param name="lengthOf">The sequence length of each table entry.</param>
    /// <returns>The sequence length, or -1 when the code is not valid in the current table state.</returns>
    private static int GetSequenceLength(int code, int oldCode, int nextCode, int[] lengthOf)
    {
        // Directly after a clear code only a literal byte is valid
        if (oldCode < 0)
        {
            return code < ClearCode ? 1 : -1;
        }

        // An existing entry, or the entry being defined right now
        if (code < nextCode)
        {
            return lengthOf[code];
        }

        return code == nextCode ? lengthOf[oldCode] + 1 : -1;
    }

    /// <summary>
    ///     Writes the full byte sequence of a table code into the output, back to front.
    /// </summary>
    /// <param name="code">The table code (a literal below 256, or an entry from 258).</param>
    /// <param name="output">The output buffer, already large enough.</param>
    /// <param name="start">The index of the sequence's first byte.</param>
    /// <param name="length">The sequence's length.</param>
    /// <param name="prefixOf">The table's prefix links.</param>
    /// <param name="suffixOf">The table's suffix bytes.</param>
    private static void WriteSequence(int code, byte[] output, int start, int length, int[] prefixOf, byte[] suffixOf)
    {
        var position = start + length - 1;
        var current = code;
        while (current >= FirstCode)
        {
            output[position--] = suffixOf[current];
            current = prefixOf[current];
        }

        output[position] = (byte)current;
    }

    /// <summary>
    ///     Returns the meaningful part of the output buffer.
    /// </summary>
    /// <param name="output">The output buffer.</param>
    /// <param name="count">The number of bytes written.</param>
    /// <returns>The output itself when it is exactly full; otherwise a copy of the first bytes.</returns>
    private static byte[] Trim(byte[] output, int count) =>
        count == output.Length ? output : output.AsSpan(0, count).ToArray();
}
