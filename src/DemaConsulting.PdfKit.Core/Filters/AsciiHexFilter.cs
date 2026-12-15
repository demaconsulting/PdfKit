namespace DemaConsulting.PdfKit.Filters;

/// <summary>
///     Decodes and encodes data for the PDF <c>ASCIIHexDecode</c> filter (ISO 32000-2 §7.4.2).
/// </summary>
/// <remarks>
///     <para>
///         Each pair of hexadecimal digits (either case) is one byte, white space is ignored, and <c>&gt;</c>
///         marks the end of the data. A final odd digit is completed with a zero low nibble, as the standard
///         requires.
///     </para>
///     <para>
///         The end-of-data marker is optional here: data that simply ends is decoded completely, because
///         producers and truncated files often omit it and nothing is lost by accepting that. A character
///         that is neither a digit, white space, nor the marker means the data is not hexadecimal at all, and
///         is reported as malformed.
///     </para>
///     <para>
///         The output is at most half the input, but a caller that bounds the decoded size (for example the
///         remaining room of a page's content budget) must not see a larger buffer allocated first, so the
///         output is bounded by a caller-supplied limit: the buffer is never larger than the limit, and the
///         limit is checked before each byte is written. Ported from CanvasNet (same owner, MIT). The class is
///         stateless and thread-safe.
///     </para>
///     <para>
///         Encoding writes uppercase digit pairs, breaks the output into lines of <see cref="LineLength"/>
///         digits so files stay readable in text tools, and always ends with the end-of-data marker.
///     </para>
/// </remarks>
internal static class AsciiHexFilter
{
    /// <summary>
    ///     The end-of-data marker character.
    /// </summary>
    private const byte EndOfData = (byte)'>';

    /// <summary>
    ///     The number of digits written per line when encoding, well under the 255-character line length that
    ///     ISO 32000-2 §7.2.3 recommends.
    /// </summary>
    private const int LineLength = 64;

    /// <summary>
    ///     The uppercase hexadecimal digits, indexed by nibble value.
    /// </summary>
    private static ReadOnlySpan<byte> Digits => "0123456789ABCDEF"u8;

    /// <summary>
    ///     Encodes data as hexadecimal digit pairs terminated by the end-of-data marker.
    /// </summary>
    /// <remarks>
    ///     Writers use it to make binary stream data printable. Each byte becomes two uppercase digits; a line
    ///     feed follows every <see cref="LineLength"/> digits (never after the last digit), and <c>&gt;</c> ends
    ///     the data. The method has no side effects and is thread-safe.
    /// </remarks>
    /// <param name="data">The data to encode; may be empty (the result is then just <c>&gt;</c>).</param>
    /// <returns>A new array holding the encoded text as ASCII bytes.</returns>
    public static byte[] Encode(ReadOnlySpan<byte> data)
    {
        // Two digits per byte, one line feed per full line except after the last digit, and the marker
        var digitCount = data.Length * 2L;
        var lineBreaks = digitCount == 0 ? 0 : (digitCount - 1) / LineLength;
        var output = new byte[digitCount + lineBreaks + 1];
        var count = 0;
        var line = 0;

        foreach (var b in data)
        {
            WriteDigit(output, ref count, ref line, Digits[b >> 4]);
            WriteDigit(output, ref count, ref line, Digits[b & 0x0F]);
        }

        output[count] = EndOfData;
        return output;
    }

    /// <summary>
    ///     Decodes hexadecimal data up to its end-of-data marker or the end of the input.
    /// </summary>
    /// <param name="data">The encoded data; may be empty.</param>
    /// <param name="maxOutputBytes">
    ///     The largest number of bytes the decoded output may have; must not be negative. Output of exactly
    ///     this size is accepted.
    /// </param>
    /// <returns>The decoded bytes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxOutputBytes"/> is negative.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a character other than a hexadecimal digit, white space, or <c>&gt;</c> occurs before
    ///     the end of the data (<see cref="PdfFormatException.Offset"/> is its position in
    ///     <paramref name="data"/>), or when the output would exceed <paramref name="maxOutputBytes"/>.
    /// </exception>
    public static byte[] Decode(ReadOnlySpan<byte> data, long maxOutputBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxOutputBytes);

        // Two digits make one byte, so half the input (rounded up) is enough; never allocate beyond the limit
        var output = new byte[(int)Math.Min((data.Length + 1) / 2, Math.Min(maxOutputBytes, Array.MaxLength))];
        var count = 0;
        var highNibble = -1;

        for (var i = 0; i < data.Length; i++)
        {
            var b = data[i];

            // The marker ends the data; white space is ignored wherever it occurs
            if (b == EndOfData)
            {
                break;
            }

            if (IsWhiteSpace(b))
            {
                continue;
            }

            var value = HexDigitValue(b);
            if (value < 0)
            {
                throw new PdfFormatException($"The ASCIIHexDecode data contains the invalid character 0x{b:X2}.", i) { Code = PdfErrorCodes.FormatStreamInvalid };
            }

            // Combine pairs of digits into bytes
            if (highNibble < 0)
            {
                highNibble = value;
            }
            else
            {
                EnsureRoom(output, count, maxOutputBytes);
                output[count++] = (byte)((highNibble << 4) | value);
                highNibble = -1;
            }
        }

        // An odd final digit is the high nibble of a last byte whose low nibble is zero
        if (highNibble >= 0)
        {
            EnsureRoom(output, count, maxOutputBytes);
            output[count++] = (byte)(highNibble << 4);
        }

        return output.AsSpan(0, count).ToArray();
    }

    /// <summary>
    ///     Writes one digit, starting a new line first when the current line is full.
    /// </summary>
    /// <param name="output">The output buffer, sized for every digit, line feed, and the marker.</param>
    /// <param name="count">The number of bytes written so far; advanced by this method.</param>
    /// <param name="line">The number of digits on the current line; updated by this method.</param>
    /// <param name="digit">The digit character to write.</param>
    private static void WriteDigit(byte[] output, ref int count, ref int line, byte digit)
    {
        // Break before a digit, not after, so the output never ends with a line feed
        if (line == LineLength)
        {
            output[count++] = (byte)'\n';
            line = 0;
        }

        output[count++] = digit;
        line++;
    }

    /// <summary>
    ///     Enforces the output limit before one more byte is written.
    /// </summary>
    /// <remarks>
    ///     The buffer is sized to the smaller of half the input and the limit, so a full buffer means either
    ///     the limit is reached or no more digit pairs can follow; only the former can happen here.
    /// </remarks>
    /// <param name="output">The output buffer.</param>
    /// <param name="count">The number of bytes already written.</param>
    /// <param name="maxOutputBytes">The output limit.</param>
    /// <exception cref="PdfFormatException">Thrown when one more byte would exceed the limit.</exception>
    private static void EnsureRoom(byte[] output, int count, long maxOutputBytes)
    {
        if (count >= output.Length)
        {
            throw new PdfFormatException(
                $"The ASCIIHexDecode data expands beyond the limit of {maxOutputBytes} bytes.")
            {
                Code = PdfErrorCodes.LimitDecodedSize,
            };
        }
    }

    /// <summary>
    ///     Determines whether a byte is one of the six PDF white-space characters (ISO 32000-2 Table 1).
    /// </summary>
    /// <param name="b">The byte to test.</param>
    /// <returns><see langword="true"/> for NUL, tab, line feed, form feed, carriage return, or space.</returns>
    private static bool IsWhiteSpace(byte b) => b is 0x00 or 0x09 or 0x0A or 0x0C or 0x0D or 0x20;

    /// <summary>
    ///     Gets the value of a hexadecimal digit character.
    /// </summary>
    /// <param name="b">The character.</param>
    /// <returns>The digit value 0-15, or -1 when the character is not a hexadecimal digit.</returns>
    private static int HexDigitValue(byte b) => b switch
    {
        >= (byte)'0' and <= (byte)'9' => b - '0',
        >= (byte)'A' and <= (byte)'F' => b - 'A' + 10,
        >= (byte)'a' and <= (byte)'f' => b - 'a' + 10,
        _ => -1,
    };
}
