using System.Buffers;
using System.IO.Compression;

namespace DemaConsulting.PdfKit.Filters;

/// <summary>
///     Decodes data compressed with the <c>BrotliDecode</c> filter of the PDF Association's Brotli extension
///     (a Brotli stream as defined by RFC 7932, with no wrapper).
/// </summary>
/// <remarks>
///     <para>
///         The filter is decode-only: PdfKit reads Brotli streams and never writes them. The decoder is the
///         <see cref="BrotliDecoder"/> of the .NET base class library, so no new dependency is added. The decoder
///         has no switch for the large-window variant of Brotli (windows above 16 MiB), so a stream that needs a
///         large window is decoded as far as the decoder can go, like any other damaged data.
///     </para>
///     <para>
///         The decoder is tolerant of damage in the way of every expanding filter: when the input is corrupt or
///         ends early, the bytes decoded so far are returned and data after the end of the Brotli stream is
///         ignored. The output is bounded by a caller-supplied limit that is checked before the output is written,
///         through <see cref="DecodeOutput"/>, so a decompression bomb is reported with the same error as for
///         <c>FlateDecode</c>. The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class BrotliFilter
{
    /// <summary>
    ///     The most output requested from the decoder in one call, which is also the most
    ///     <see cref="DecodeOutput.GetSpan"/> reserves at once.
    /// </summary>
    private const int MaxStep = 65536;

    /// <summary>
    ///     Decodes a Brotli stream.
    /// </summary>
    /// <param name="data">The compressed data; may be empty.</param>
    /// <param name="maxOutputBytes">
    ///     The largest number of bytes the decoded output may have; must not be negative. Output of exactly
    ///     this size is accepted.
    /// </param>
    /// <returns>The decoded bytes; what could be decoded when the data is damaged or cut short.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxOutputBytes"/> is negative.</exception>
    /// <exception cref="PdfFormatException">Thrown when the output would exceed <paramref name="maxOutputBytes"/>.</exception>
    public static byte[] Decode(ReadOnlySpan<byte> data, long maxOutputBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxOutputBytes);

        // The output is collected in pooled chunks and never grows past the limit
        using var output = new DecodeOutput("BrotliDecode", maxOutputBytes, data.Length * 4L);
        if (data.IsEmpty)
        {
            return output.ToArray();
        }

        using var decoder = new BrotliDecoder();
        var scratch = new byte[1];
        var input = data;
        while (true)
        {
            var room = (int)Math.Min(MaxStep, maxOutputBytes - output.Count);
            OperationStatus status;
            int consumed;
            int written;
            if (room > 0)
            {
                // Decode straight into the output buffer, which refuses nothing here because room is what is left
                var span = output.GetSpan(room);
                status = decoder.Decompress(input, span, out consumed, out written);
                output.Advance(written);
            }
            else
            {
                // No room is left: the stream may still end here, or it needs more room, which the limit refuses
                status = decoder.Decompress(input, scratch, out consumed, out written);
                if (written > 0)
                {
                    output.GetSpan(1);
                }
            }

            input = input[consumed..];
            if (status == OperationStatus.Done)
            {
                break;
            }

            if (status != OperationStatus.DestinationTooSmall || (consumed == 0 && written == 0))
            {
                // Invalid data, data that ends early, or a decoder that makes no progress: keep what was decoded
                break;
            }
        }

        return output.ToArray();
    }
}
