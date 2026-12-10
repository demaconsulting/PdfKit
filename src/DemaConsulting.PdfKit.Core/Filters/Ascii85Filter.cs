namespace DemaConsulting.PdfKit.Filters;

/// <summary>
///     Decodes and encodes data for the PDF <c>ASCII85Decode</c> filter (ISO 32000-2 §7.4.3).
/// </summary>
/// <remarks>
///     <para>
///         Each group of five base-85 digits (<c>!</c> to <c>u</c>) is four bytes, <c>z</c> at a group boundary
///         stands for four zero bytes, white space is ignored, and <c>~&gt;</c> marks the end of the data. A
///         final partial group of <c>n</c> digits (2 to 4) is padded with <c>u</c> and yields <c>n - 1</c> bytes.
///     </para>
///     <para>
///         The decoder is tolerant of how the data ends: the end-of-data marker is optional (data that simply
///         ends is decoded completely), a <c>~</c> ends the data even if its <c>&gt;</c> is missing, a leading
///         PostScript-style <c>&lt;~</c> is skipped, and a final group of a single digit, which cannot encode
///         a byte, is ignored. A character outside the alphabet, a <c>z</c> inside a group, or a group whose
///         value exceeds 2^32 - 1 means the data is not ASCII base-85 at all and is reported as malformed.
///     </para>
///     <para>
///         Because <c>z</c> expands one character to four bytes, the output is bounded by a caller-supplied
///         limit checked before the bytes are written. Ported from CanvasNet (same owner, MIT). The class is
///         stateless and thread-safe.
///     </para>
///     <para>
///         Encoding writes each four-byte group as five digits, abbreviates a whole group of zero bytes as
///         <c>z</c>, writes a final partial group of <c>n</c> bytes as <c>n + 1</c> digits, breaks the output
///         into lines of <see cref="LineLength"/> characters, and always ends with <c>~&gt;</c>.
///     </para>
/// </remarks>
internal static class Ascii85Filter
{
    /// <summary>
    ///     The lowest base-85 digit character (<c>!</c>, value 0).
    /// </summary>
    private const byte FirstDigit = (byte)'!';

    /// <summary>
    ///     The highest base-85 digit character (<c>u</c>, value 84).
    /// </summary>
    private const byte LastDigit = (byte)'u';

    /// <summary>
    ///     The character that abbreviates a group of four zero bytes.
    /// </summary>
    private const byte ZeroGroup = (byte)'z';

    /// <summary>
    ///     The first character of the end-of-data marker <c>~&gt;</c>.
    /// </summary>
    private const byte EndOfData = (byte)'~';

    /// <summary>
    ///     The number of digits in a full group.
    /// </summary>
    private const int GroupDigits = 5;

    /// <summary>
    ///     The number of bytes in a full group.
    /// </summary>
    private const int GroupBytes = 4;

    /// <summary>
    ///     The number of characters written per line when encoding, well under the 255-character line length
    ///     that ISO 32000-2 §7.2.3 recommends.
    /// </summary>
    private const int LineLength = 75;

    /// <summary>
    ///     Encodes data as base-85 digits terminated by the end-of-data marker <c>~&gt;</c>.
    /// </summary>
    /// <remarks>
    ///     Writers use it to make binary stream data printable with less overhead than hexadecimal. A line feed
    ///     is written before a character that would make a line longer than <see cref="LineLength"/>, never
    ///     after the last character; the marker follows the last character directly. The method has no side
    ///     effects and is thread-safe.
    /// </remarks>
    /// <param name="data">The data to encode; may be empty (the result is then just <c>~&gt;</c>).</param>
    /// <returns>A new array holding the encoded text as ASCII bytes.</returns>
    public static byte[] Encode(ReadOnlySpan<byte> data)
    {
        // At most five characters per four bytes, plus line feeds and the marker
        var output = new List<byte>((data.Length / GroupBytes * 6) + 16);
        var line = 0;
        Span<byte> digits = stackalloc byte[GroupDigits];

        for (var offset = 0; offset < data.Length; offset += GroupBytes)
        {
            // Read the group big-endian, zero-padding a final partial group
            var length = Math.Min(GroupBytes, data.Length - offset);
            var value = 0U;
            for (var i = 0; i < GroupBytes; i++)
            {
                value = (value << 8) | (i < length ? data[offset + i] : 0U);
            }

            // A full group of zero bytes is abbreviated; a partial one never is
            if (value == 0 && length == GroupBytes)
            {
                WriteCharacter(output, ref line, ZeroGroup);
                continue;
            }

            // Split the value into five base-85 digits, most significant first
            for (var i = GroupDigits - 1; i >= 0; i--)
            {
                digits[i] = (byte)((value % 85) + FirstDigit);
                value /= 85;
            }

            // A partial group of n bytes keeps only its first n + 1 digits
            foreach (var digit in digits[..(length + 1)])
            {
                WriteCharacter(output, ref line, digit);
            }
        }

        output.Add(EndOfData);
        output.Add((byte)'>');
        return [.. output];
    }

    /// <summary>
    ///     Writes one encoded character, starting a new line first when the current line is full.
    /// </summary>
    /// <param name="output">The output being built.</param>
    /// <param name="line">The number of characters on the current line; updated by this method.</param>
    /// <param name="character">The character to write.</param>
    private static void WriteCharacter(List<byte> output, ref int line, byte character)
    {
        // Break before a character, not after, so the output never ends with a line feed
        if (line == LineLength)
        {
            output.Add((byte)'\n');
            line = 0;
        }

        output.Add(character);
        line++;
    }

    /// <summary>
    ///     Decodes base-85 data up to its end-of-data marker or the end of the input.
    /// </summary>
    /// <param name="data">The encoded data; may be empty.</param>
    /// <param name="maxOutputBytes">
    ///     The largest number of bytes the decoded output may have; must not be negative. Output of exactly
    ///     this size is accepted.
    /// </param>
    /// <returns>The decoded bytes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxOutputBytes"/> is negative.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data contains a character outside the base-85 alphabet, a <c>z</c> inside a group, or a
    ///     group whose value exceeds 2^32 - 1 (<see cref="PdfFormatException.Offset"/> is the position in
    ///     <paramref name="data"/>), or when the output would exceed <paramref name="maxOutputBytes"/>.
    /// </exception>
    public static byte[] Decode(ReadOnlySpan<byte> data, long maxOutputBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxOutputBytes);

        // Five digits make four bytes, so the input length is a good first capacity; 'z' groups may need more
        var output = new byte[(int)Math.Min(Math.Min(maxOutputBytes, Array.MaxLength), data.Length)];
        var count = 0;
        Span<byte> group = stackalloc byte[GroupDigits];
        var digits = 0;

        // Skip the PostScript start marker that some producers copy into PDF files
        var i = data.StartsWith("<~"u8) ? 2 : 0;
        for (; i < data.Length; i++)
        {
            var b = data[i];

            // The marker ends the data (a missing '>' is tolerated); white space is ignored
            if (b == EndOfData)
            {
                break;
            }

            if (IsWhiteSpace(b))
            {
                continue;
            }

            if (b == ZeroGroup)
            {
                count = WriteZeroGroup(ref output, count, digits, i, maxOutputBytes);
                continue;
            }

            if (b is < FirstDigit or > LastDigit)
            {
                throw new PdfFormatException($"The ASCII85Decode data contains the invalid character 0x{b:X2}.", i);
            }

            // Collect digits; each full group is four bytes
            group[digits++] = (byte)(b - FirstDigit);
            if (digits == GroupDigits)
            {
                EnsureRoom(ref output, count, 4, maxOutputBytes);
                count += WriteGroup(group, 4, output.AsSpan(count), i);
                digits = 0;
            }
        }

        // A final partial group of 2-4 digits is padded with the highest digit and yields one byte fewer than
        // its digits; a single digit cannot encode a byte and is ignored
        if (digits >= 2)
        {
            group[digits..].Fill(LastDigit - FirstDigit);
            EnsureRoom(ref output, count, digits - 1, maxOutputBytes);
            count += WriteGroup(group, digits - 1, output.AsSpan(count), data.Length);
        }

        return output.AsSpan(0, count).ToArray();
    }

    /// <summary>
    ///     Writes the four zero bytes that a <c>z</c> character abbreviates.
    /// </summary>
    /// <param name="output">The output buffer; replaced by a larger copy when it is too small.</param>
    /// <param name="count">The number of bytes already written.</param>
    /// <param name="digits">The number of digits collected for the current group; must be 0.</param>
    /// <param name="offset">The input position of the <c>z</c>, to report when it is invalid.</param>
    /// <param name="maxOutputBytes">The output limit.</param>
    /// <returns>The number of bytes written once the zero group is added.</returns>
    /// <exception cref="PdfFormatException">Thrown when the <c>z</c> is inside a group or the output limit is exceeded.</exception>
    private static int WriteZeroGroup(ref byte[] output, int count, int digits, int offset, long maxOutputBytes)
    {
        // 'z' abbreviates a whole zero group, so it may only stand between groups
        if (digits != 0)
        {
            throw new PdfFormatException("The ASCII85Decode data has 'z' inside a group.", offset);
        }

        EnsureRoom(ref output, count, 4, maxOutputBytes);
        output.AsSpan(count, 4).Clear();
        return count + 4;
    }

    /// <summary>
    ///     Enforces the output limit before bytes are written, growing the output buffer when needed.
    /// </summary>
    /// <param name="output">The output buffer; replaced by a larger copy when it is too small.</param>
    /// <param name="count">The number of bytes already written.</param>
    /// <param name="length">The number of bytes about to be written.</param>
    /// <param name="maxOutputBytes">The output limit.</param>
    /// <exception cref="PdfFormatException">Thrown when the bytes would exceed the limit.</exception>
    private static void EnsureRoom(ref byte[] output, int count, int length, long maxOutputBytes)
    {
        // Refuse before writing so that a run of 'z' characters never grows the buffer past the limit
        if (length > maxOutputBytes - count)
        {
            throw new PdfFormatException(
                $"The ASCII85Decode data expands beyond the limit of {maxOutputBytes} bytes.");
        }

        // Grow by doubling, capped at the limit
        if (count + length > output.Length)
        {
            var limit = Math.Min(maxOutputBytes, Array.MaxLength);
            var capacity = Math.Min(limit, Math.Max(count + (long)length, output.Length * 2L));
            Array.Resize(ref output, (int)capacity);
        }
    }

    /// <summary>
    ///     Converts a group of five base-85 digits to bytes.
    /// </summary>
    /// <param name="group">The five digit values, each 0-84.</param>
    /// <param name="byteCount">The number of leading bytes to write (4, or fewer for a padded final group).</param>
    /// <param name="destination">Receives the bytes.</param>
    /// <param name="offset">The input position to report when the group is invalid.</param>
    /// <returns><paramref name="byteCount"/>.</returns>
    /// <exception cref="PdfFormatException">Thrown when the group's value exceeds 2^32 - 1.</exception>
    private static int WriteGroup(ReadOnlySpan<byte> group, int byteCount, Span<byte> destination, int offset)
    {
        // Evaluate the base-85 number most significant digit first
        var value = 0UL;
        foreach (var digit in group)
        {
            value = (value * 85) + digit;
        }

        if (value > uint.MaxValue)
        {
            throw new PdfFormatException("The ASCII85Decode data has a group whose value exceeds 2^32 - 1.", offset);
        }

        // Write the four bytes big-endian, keeping only the leading ones
        for (var i = 0; i < byteCount; i++)
        {
            destination[i] = (byte)(value >> (24 - (8 * i)));
        }

        return byteCount;
    }

    /// <summary>
    ///     Determines whether a byte is one of the six PDF white-space characters (ISO 32000-2 Table 1).
    /// </summary>
    /// <param name="b">The byte to test.</param>
    /// <returns><see langword="true"/> for NUL, tab, line feed, form feed, carriage return, or space.</returns>
    private static bool IsWhiteSpace(byte b) => b is 0x00 or 0x09 or 0x0A or 0x0C or 0x0D or 0x20;
}
