namespace DemaConsulting.PdfKit.Filters;

/// <summary>
///     Decodes data encoded with the PDF <c>RunLengthDecode</c> filter (ISO 32000-2 §7.4.5).
/// </summary>
/// <remarks>
///     <para>
///         The data is a sequence of runs, each starting with a length byte: 0 to 127 copies the next
///         <c>length + 1</c> bytes literally, 129 to 255 repeats the next byte <c>257 - length</c> times, and 128
///         marks the end of the data.
///     </para>
///     <para>
///         The decoder is tolerant of how the data ends: the end-of-data byte is optional, and a final run cut
///         short by the end of the input yields the bytes that are present (a literal run copies what remains;
///         a repeat run with no byte to repeat yields nothing). Because one repeat run turns two bytes into up
///         to 128, the output is bounded by a caller-supplied limit checked before the run is written. Ported
///         from CanvasNet (same owner, MIT). The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class RunLengthFilter
{
    /// <summary>
    ///     The length byte that marks the end of the data.
    /// </summary>
    private const byte EndOfData = 128;

    /// <summary>
    ///     Decodes run-length data up to its end-of-data byte or the end of the input.
    /// </summary>
    /// <param name="data">The encoded data; may be empty.</param>
    /// <param name="maxOutputBytes">
    ///     The largest number of bytes the decoded output may have; must not be negative. Output of exactly
    ///     this size is accepted.
    /// </param>
    /// <returns>The decoded bytes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxOutputBytes"/> is negative.</exception>
    /// <exception cref="PdfFormatException">Thrown when the output would exceed <paramref name="maxOutputBytes"/>.</exception>
    public static byte[] Decode(ReadOnlySpan<byte> data, long maxOutputBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxOutputBytes);

        // Start with room for the input; repeat runs grow the buffer on demand
        var output = new byte[(int)Math.Min(Math.Min(maxOutputBytes, Array.MaxLength), data.Length)];
        var count = 0;

        var i = 0;
        while (i < data.Length)
        {
            var length = data[i++];
            if (length == EndOfData)
            {
                break;
            }

            if (length < EndOfData)
            {
                // A literal run; copy whatever part of it is present
                var runLength = Math.Min(length + 1, data.Length - i);
                EnsureRoom(ref output, count, runLength, maxOutputBytes);
                data.Slice(i, runLength).CopyTo(output.AsSpan(count));
                count += runLength;
                i += runLength;
            }
            else if (i < data.Length)
            {
                // A repeat run of the next byte
                var runLength = 257 - length;
                EnsureRoom(ref output, count, runLength, maxOutputBytes);
                output.AsSpan(count, runLength).Fill(data[i++]);
                count += runLength;
            }
        }

        return output.AsSpan(0, count).ToArray();
    }

    /// <summary>
    ///     Enforces the output limit before a run is written, growing the output buffer when needed.
    /// </summary>
    /// <param name="output">The output buffer; replaced by a larger copy when it is too small.</param>
    /// <param name="count">The number of bytes already written.</param>
    /// <param name="length">The number of bytes about to be written.</param>
    /// <param name="maxOutputBytes">The output limit.</param>
    /// <exception cref="PdfFormatException">Thrown when the run would exceed the limit.</exception>
    private static void EnsureRoom(ref byte[] output, int count, int length, long maxOutputBytes)
    {
        // Refuse before writing so that a sequence of repeat runs never grows the buffer past the limit
        if (length > maxOutputBytes - count)
        {
            throw new PdfFormatException(
                $"The RunLengthDecode data expands beyond the limit of {maxOutputBytes} bytes.");
        }

        // Grow by doubling, capped at the limit
        if (count + length > output.Length)
        {
            var limit = Math.Min(maxOutputBytes, Array.MaxLength);
            var capacity = Math.Min(limit, Math.Max(count + (long)length, output.Length * 2L));
            Array.Resize(ref output, (int)capacity);
        }
    }
}
