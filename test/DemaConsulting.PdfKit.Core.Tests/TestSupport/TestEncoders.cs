using System.IO.Compression;
using System.Text;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Independent encoders that produce filter-encoded test data.
/// </summary>
/// <remarks>
///     The filter tests decode data produced here and compare the result with the original, so these encoders
///     must not share code with the production decoders. Flate data comes from the .NET compression library,
///     an independent implementation; Brotli data comes from the .NET encoder, which shares its native library
///     with the .NET decoder the production filter uses; the LZW, ASCII base-85, and PNG predictor encoders are small, separate
///     implementations of the encoding side of each algorithm. All members are stateless and thread-safe.
/// </remarks>
internal static class TestEncoders
{
    /// <summary>
    ///     Compresses data into a zlib stream (header, deflate data, and Adler-32 checksum).
    /// </summary>
    /// <param name="data">The data to compress.</param>
    /// <param name="level">The compression level, which selects stored, fixed, or dynamic deflate blocks.</param>
    /// <returns>The zlib stream.</returns>
    public static byte[] ZlibCompress(byte[] data, CompressionLevel level = CompressionLevel.Optimal)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, level, leaveOpen: true))
        {
            zlib.Write(data, 0, data.Length);
        }

        return output.ToArray();
    }

    /// <summary>
    ///     Compresses data into raw deflate data with no zlib header or checksum.
    /// </summary>
    /// <param name="data">The data to compress.</param>
    /// <returns>The deflate data.</returns>
    public static byte[] DeflateCompress(byte[] data)
    {
        using var output = new MemoryStream();
        using (var deflate = new DeflateStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            deflate.Write(data, 0, data.Length);
        }

        return output.ToArray();
    }

    /// <summary>
    ///     Compresses data into a Brotli stream (RFC 7932) with the .NET compression library (the encoding side of
    ///     the library whose decoder the production filter uses).
    /// </summary>
    /// <param name="data">The data to compress.</param>
    /// <returns>The Brotli stream.</returns>
    public static byte[] BrotliCompress(byte[] data)
    {
        using var output = new MemoryStream();
        using (var brotli = new BrotliStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            brotli.Write(data, 0, data.Length);
        }

        return output.ToArray();
    }

    /// <summary>
    ///     Creates deterministic, moderately compressible test data.
    /// </summary>
    /// <param name="length">The number of bytes.</param>
    /// <returns>The data.</returns>
    public static byte[] CreateSampleData(int length)
    {
        // Text-like repetition with a slowly varying component, so every deflate feature is exercised
        var data = new byte[length];
        for (var i = 0; i < length; i++)
        {
            data[i] = (byte)("BT /F1 12 Tf (Hello, PDF) Tj ET\n"[i % 32] + (i / 997 % 3));
        }

        return data;
    }

    /// <summary>
    ///     Encodes data with the classic MSB-first LZW of the PDF <c>LZWDecode</c> filter.
    /// </summary>
    /// <remarks>
    ///     The encoder widens its codes one table entry later than the decoder's own check would suggest,
    ///     because the encoder adds a table entry for every code it writes while the decoder adds none for the
    ///     first code after a clear; <paramref name="earlyChange"/> shifts both by one. Ported from the
    ///     CanvasNet test suite (same owner, MIT).
    /// </remarks>
    /// <param name="data">The data to encode.</param>
    /// <param name="earlyChange"><see langword="true"/> for <c>/EarlyChange 1</c> timing (the default).</param>
    /// <returns>The encoded data: a clear code, the codes, and the end-of-data code.</returns>
    public static byte[] LzwEncode(byte[] data, bool earlyChange = true)
    {
        var earlyChangeAmount = earlyChange ? 1 : 0;
        var bits = new List<int>();

        // Appends a code to the bit list, most significant bit first
        void Emit(int code, int width)
        {
            for (var i = width - 1; i >= 0; i--)
            {
                bits.Add((code >> i) & 1);
            }
        }

        var table = new Dictionary<(int Prefix, byte Suffix), int>();
        var codeWidth = 9;
        var nextCode = 258;
        var widenAt = (1 << codeWidth) + 1 - earlyChangeAmount;

        Emit(256, codeWidth);
        if (data.Length > 0)
        {
            var currentCode = (int)data[0];
            for (var i = 1; i < data.Length; i++)
            {
                var next = data[i];
                if (table.TryGetValue((currentCode, next), out var extended))
                {
                    currentCode = extended;
                    continue;
                }

                Emit(currentCode, codeWidth);
                if (nextCode < 4096)
                {
                    table[(currentCode, next)] = nextCode++;
                    if (nextCode >= widenAt && codeWidth < 12)
                    {
                        codeWidth++;
                        widenAt = (1 << codeWidth) + 1 - earlyChangeAmount;
                    }
                }

                currentCode = next;
            }

            Emit(currentCode, codeWidth);
        }

        Emit(257, codeWidth);
        return PackBits(bits);
    }

    /// <summary>
    ///     Encodes data with ASCII base-85, including the <c>~&gt;</c> end-of-data marker.
    /// </summary>
    /// <param name="data">The data to encode.</param>
    /// <returns>The encoded text as ASCII bytes.</returns>
    public static byte[] Ascii85Encode(byte[] data)
    {
        var text = new StringBuilder();
        for (var i = 0; i < data.Length; i += 4)
        {
            // Read up to four bytes big-endian, padding a final partial group with zeros
            var count = Math.Min(4, data.Length - i);
            uint value = 0;
            for (var j = 0; j < 4; j++)
            {
                value = (value << 8) | (j < count ? data[i + j] : (byte)0);
            }

            // A full zero group is abbreviated; otherwise write five digits, or count + 1 for a final group
            if (value == 0 && count == 4)
            {
                text.Append('z');
                continue;
            }

            var digits = new char[5];
            for (var j = 4; j >= 0; j--)
            {
                digits[j] = (char)('!' + (value % 85));
                value /= 85;
            }

            text.Append(digits, 0, count + 1);
        }

        text.Append("~>");
        return Encoding.ASCII.GetBytes(text.ToString());
    }

    /// <summary>
    ///     Applies a PNG predictor to rows of data, prefixing each row with its tag byte.
    /// </summary>
    /// <param name="data">The original data; its length must be a multiple of <paramref name="rowBytes"/>.</param>
    /// <param name="rowBytes">The row size in bytes.</param>
    /// <param name="bytesPerSample">The distance to the left neighbor in bytes.</param>
    /// <param name="tags">The PNG filter of each row (0 None, 1 Sub, 2 Up, 3 Average, 4 Paeth), cycled.</param>
    /// <returns>The predicted data.</returns>
    public static byte[] PngPredict(byte[] data, int rowBytes, int bytesPerSample, params byte[] tags)
    {
        var rows = data.Length / rowBytes;
        var output = new List<byte>();
        for (var row = 0; row < rows; row++)
        {
            var tag = tags[row % tags.Length];
            output.Add(tag);
            for (var i = 0; i < rowBytes; i++)
            {
                // The neighbors come from the original data, as a PNG encoder sees it
                var index = (row * rowBytes) + i;
                var left = i >= bytesPerSample ? data[index - bytesPerSample] : 0;
                var up = row > 0 ? data[index - rowBytes] : 0;
                var upperLeft = row > 0 && i >= bytesPerSample ? data[index - rowBytes - bytesPerSample] : 0;
                var prediction = tag switch
                {
                    1 => left,
                    2 => up,
                    3 => (left + up) / 2,
                    4 => PaethForEncoding(left, up, upperLeft),
                    _ => 0,
                };

                output.Add((byte)(data[index] - prediction));
            }
        }

        return [.. output];
    }

    /// <summary>
    ///     Computes the PNG Paeth prediction, independently of the production decoder.
    /// </summary>
    /// <param name="a">The left byte.</param>
    /// <param name="b">The upper byte.</param>
    /// <param name="c">The upper-left byte.</param>
    /// <returns>The neighbor closest to <c>a + b - c</c>, ties broken in the order a, b, c.</returns>
    private static int PaethForEncoding(int a, int b, int c)
    {
        var p = a + b - c;
        var distances = new[] { Math.Abs(p - a), Math.Abs(p - b), Math.Abs(p - c) };
        var best = Array.IndexOf(distances, distances.Min());
        return best switch
        {
            0 => a,
            1 => b,
            _ => c,
        };
    }

    /// <summary>
    ///     Packs a list of bits into bytes, most significant bit first, padding the last byte with zeros.
    /// </summary>
    /// <param name="bits">The bits, each 0 or 1.</param>
    /// <returns>The packed bytes.</returns>
    private static byte[] PackBits(List<int> bits)
    {
        var output = new byte[(bits.Count + 7) / 8];
        for (var i = 0; i < bits.Count; i++)
        {
            output[i / 8] |= (byte)(bits[i] << (7 - (i % 8)));
        }

        return output;
    }
}
