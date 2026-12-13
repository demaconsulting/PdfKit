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

        // The output is collected in pooled chunks; repeat runs grow it on demand, never past the limit
        using var output = new DecodeOutput("RunLengthDecode", maxOutputBytes, data.Length);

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
                output.Write(data.Slice(i, runLength));
                i += runLength;
            }
            else if (i < data.Length)
            {
                // A repeat run of the next byte
                var runLength = 257 - length;
                output.GetSpan(runLength).Fill(data[i++]);
                output.Advance(runLength);
            }
        }

        return output.ToArray();
    }
}
