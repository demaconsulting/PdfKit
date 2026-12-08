namespace DemaConsulting.PdfKit.Filters;

/// <summary>
///     Decodes data encoded with the PDF <c>ASCIIHexDecode</c> filter (ISO 32000-2 §7.4.2).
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
/// </remarks>
internal static class AsciiHexFilter
{
    /// <summary>
    ///     The end-of-data marker character.
    /// </summary>
    private const byte EndOfData = (byte)'>';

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
                throw new PdfFormatException($"The ASCIIHexDecode data contains the invalid character 0x{b:X2}.", i);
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
                $"The ASCIIHexDecode data expands beyond the limit of {maxOutputBytes} bytes.");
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
