// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.IO.Compression;
using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     Target 3: the stream filters Flate, LZW, ASCII85, ASCIIHex, and RunLength with predictors, filter chains, and
///     the image-container filters, which must pass through without decoding.
/// </summary>
/// <remarks>
///     The input is an eight-byte specification followed by the encoded data: byte 0 chooses the filter or chain,
///     byte 1 the second filter or image filter, byte 2 the predictor, byte 3 the colors, byte 4 the bits per
///     component, bytes 5 and 6 the columns, and byte 7 the early-change flag.
/// </remarks>
internal sealed class FiltersTarget : FuzzTarget
{
    private const int SpecLength = 8;

    private static readonly string[] Decoders = ["FlateDecode", "LZWDecode", "ASCII85Decode", "ASCIIHexDecode", "RunLengthDecode"];
    private static readonly string[] ImageFilters = ["DCTDecode", "JPXDecode", "CCITTFaxDecode", "JBIG2Decode"];
    private static readonly int[] Predictors = [1, 2, 10, 11, 12, 13, 14, 15, 0, 3, 9, 16, -1];
    private static readonly int[] Counts = [1, 3, 4, 2, 0, -1, 8, 255, 32];
    private static readonly int[] BitDepths = [8, 1, 2, 4, 16, 0, 3, 32, -1];
    private static readonly int[] Widths = [1, 2, 3, 4, 8, 16, 100, 1000, 65535, 0, -1, int.MaxValue, 5, 7];

    /// <inheritdoc />
    public override string Name => "filters";

    /// <inheritdoc />
    public override string Description => "Flate, LZW, ASCII85, ASCIIHex, RunLength with predictors and chains; image filters pass through";

    /// <inheritdoc />
    public override IReadOnlyList<byte[]> Tokens { get; } = [[0], [0xFF], [0x7F], [0x80], [(byte)'~', (byte)'>'], [(byte)'>'], [0x78, 0x9C], [0x00, 0x00, 0xFF, 0xFF], [0x80, 0x00]];

    /// <inheritdoc />
    public override IEnumerable<byte[]> Seeds(SeedContext context)
    {
        var text = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("BT /F1 12 Tf 72 720 Td (Hello fuzzing) Tj ET\n", 12)));
        var noise = new byte[300];
        new Random(1).NextBytes(noise);
        var runs = text.Concat(Enumerable.Repeat((byte)0x41, 200)).Concat(noise).ToArray();
        foreach (var data in new[] { text, runs })
        {
            yield return Spec(0, 0, 1, 0, 0, 0, 0, Deflate(data));
            yield return Spec(1, 0, 1, 0, 0, 0, 1, FilterEncoders.Lzw(data, 1));
            yield return Spec(1, 0, 1, 0, 0, 0, 0, FilterEncoders.Lzw(data, 0));
            yield return Spec(2, 0, 1, 0, 0, 0, 0, FilterEncoders.Ascii85(data));
            yield return Spec(3, 0, 1, 0, 0, 0, 0, FilterEncoders.AsciiHex(data));
            yield return Spec(4, 0, 1, 0, 0, 0, 0, FilterEncoders.RunLength(data));
            yield return Spec(0, 0, 2, 0, 0, 4, 0, Deflate(data));
            yield return Spec(0, 0, 4, 0, 0, 4, 0, Deflate(data));
            yield return Spec(1, 0, 3, 1, 0, 4, 0, FilterEncoders.Lzw(data, 1));
            yield return Spec(5, 0x02, 1, 0, 0, 0, 0, FilterEncoders.Ascii85(Deflate(data)));
            yield return Spec(5, 0x43, 1, 0, 0, 0, 0, FilterEncoders.AsciiHex(FilterEncoders.RunLength(data)));
        }

        for (var kind = 0; kind < 4; kind++)
        {
            yield return Spec(6, kind, 1, 0, 0, 0, 0, runs);
            yield return Spec(6, kind | 0x10, 1, 0, 0, 0, 0, Deflate(runs));
        }

        yield return Spec(7, 0, 1, 0, 0, 0, 0, FilterEncoders.AsciiHex(Deflate(text)));
    }

    /// <inheritdoc />
    public override void Run(byte[] input)
    {
        if (input.Length < SpecLength)
        {
            return;
        }

        var payload = input.AsMemory(SpecLength);
        var dictionary = new PdfDictionary();
        var chain = new List<string>();
        var mode = input[0] % 8;
        switch (mode)
        {
            case < 5:
                chain.Add(Decoders[mode]);
                break;
            case 5:
                chain.Add(Decoders[(input[1] & 15) % Decoders.Length]);
                chain.Add(Decoders[(input[1] >> 4) % Decoders.Length]);
                break;
            case 6:
                if ((input[1] & 0x10) != 0)
                {
                    chain.Add("FlateDecode");
                }

                chain.Add(ImageFilters[input[1] & 3]);
                break;
            default:
                for (var i = 0; i < 1 + (input[1] % 8); i++)
                {
                    chain.Add(Decoders[(input[1] >> (i % 4)) % Decoders.Length]);
                }

                break;
        }

        var parameters = new PdfDictionary
        {
            { "Predictor", new PdfInteger(Predictors[input[2] % Predictors.Length]) },
            { "Colors", new PdfInteger(Counts[input[3] % Counts.Length]) },
            { "BitsPerComponent", new PdfInteger(BitDepths[input[4] % BitDepths.Length]) },
            { "Columns", new PdfInteger(Widths[(input[5] ^ input[6]) % Widths.Length]) },
            { "EarlyChange", new PdfInteger(input[7] & 1) },
        };
        if (chain.Count == 1)
        {
            dictionary.Add("Filter", PdfName.Of(chain[0]));
            dictionary.Add("DecodeParms", parameters);
        }
        else
        {
            dictionary.Add("Filter", new PdfArray(chain.Select(PdfName.Of)));
            dictionary.Add("DecodeParms", new PdfArray(chain.Select(_ => (PdfObject)parameters)));
        }

        var stream = new PdfStream(dictionary, payload);
        var hasImageFilter = chain.Any(c => ImageFilters.Contains(c, StringComparer.Ordinal));
        if (hasImageFilter)
        {
            CheckImageFilter(stream, chain);
            return;
        }

        Guard.Strict("GetDecodedData(limit)", () => stream.GetDecodedData(null, 1 << 20));
        Guard.Strict("GetDecodedData(1 byte)", () => stream.GetDecodedData(null, 1));

        // The default limits let each filter of a chain produce up to 512 MiB (see FilterPipeline.MaxFilters), which a
        // chain of 16 turns into gigabytes of transient memory by design, so only short chains run with them
        if (chain.Count <= 2)
        {
            Guard.Strict("Decode", () => stream.Decode().Data.Length);
            Guard.Strict("GetDecodedData(default)", () => stream.GetDecodedData());
        }
    }

    private static void CheckImageFilter(PdfStream stream, List<string> chain)
    {
        // The image-container filters are not decoded: Decode returns what is left, and GetDecodedData says so with
        // PdfUnsupportedFeatureException.
        var result = Guard.Strict("Decode(image)", () => stream.Decode());
        if (result != null)
        {
            var lastImage = chain.FindLastIndex(c => ImageFilters.Contains(c, StringComparer.Ordinal));
            Guard.Check(result.RemainingFilters.Count > 0 || lastImage < 0, "Decode(image)", "an image filter must remain undecoded");
        }

        try
        {
            stream.GetDecodedData();
        }
        catch (PdfUnsupportedFeatureException)
        {
            // The documented outcome.
        }
        catch (PdfException ex)
        {
            Guard.Check(!string.IsNullOrEmpty(ex.Code), "GetDecodedData(image)", "the exception has no code");
        }
        catch (Exception ex)
        {
            // Intentional catch-all: any other exception type escaping the decoder is a finding the fuzzer must report
            Guard.ReportUnhandled("GetDecodedData(image)", ex);
        }
    }

    private static byte[] Spec(int mode, int second, int predictor, int colors, int bits, int columns, int early, byte[] payload) =>
        [(byte)mode, (byte)second, (byte)Array.IndexOf(Predictors, predictor), (byte)colors, (byte)bits, (byte)columns, 0, (byte)early, .. payload];

    private static byte[] Deflate(byte[] data)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(data);
        }

        return output.ToArray();
    }
}

/// <summary>
///     Small encoders that produce the seeds of the filter target.
/// </summary>
internal static class FilterEncoders
{
    /// <summary>
    ///     Encodes data as hexadecimal text ending in the end-of-data marker.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <returns>The encoded data.</returns>
    public static byte[] AsciiHex(byte[] data) => Encoding.ASCII.GetBytes(Convert.ToHexString(data) + ">");

    /// <summary>
    ///     Encodes data with ASCII base-85.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <returns>The encoded data.</returns>
    public static byte[] Ascii85(byte[] data)
    {
        var output = new StringBuilder();
        for (var i = 0; i < data.Length; i += 4)
        {
            var count = Math.Min(4, data.Length - i);
            uint value = 0;
            for (var j = 0; j < 4; j++)
            {
                value = (value << 8) | (j < count ? data[i + j] : (byte)0);
            }

            if (count == 4 && value == 0)
            {
                output.Append('z');
                continue;
            }

            var chars = new char[5];
            for (var j = 4; j >= 0; j--)
            {
                chars[j] = (char)('!' + (value % 85));
                value /= 85;
            }

            output.Append(chars, 0, count + 1);
        }

        output.Append("~>");
        return Encoding.ASCII.GetBytes(output.ToString());
    }

    /// <summary>
    ///     Encodes data with run-length encoding, using repeat runs where the data repeats.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <returns>The encoded data.</returns>
    public static byte[] RunLength(byte[] data)
    {
        var output = new List<byte>();
        var i = 0;
        while (i < data.Length)
        {
            var run = 1;
            while (i + run < data.Length && run < 128 && data[i + run] == data[i])
            {
                run++;
            }

            if (run >= 3)
            {
                output.Add((byte)(257 - run));
                output.Add(data[i]);
                i += run;
                continue;
            }

            var literal = Math.Min(data.Length - i, 40);
            output.Add((byte)(literal - 1));
            output.AddRange(data.AsSpan(i, literal).ToArray());
            i += literal;
        }

        output.Add(128);
        return [.. output];
    }

    /// <summary>
    ///     Encodes data with the PDF flavor of LZW (variable code length from 9 to 12 bits).
    /// </summary>
    /// <param name="data">The data.</param>
    /// <param name="earlyChange">The early-change parameter, 0 or 1.</param>
    /// <returns>The encoded data.</returns>
    public static byte[] Lzw(byte[] data, int earlyChange)
    {
        var writer = new LzwBitWriter();
        var table = new Dictionary<string, int>(StringComparer.Ordinal);
        int next = 258, width = 9;
        writer.Write(256, width);
        var current = string.Empty;
        foreach (var b in data)
        {
            var extended = current + (char)b;
            if (extended.Length == 1 || table.ContainsKey(extended))
            {
                current = extended;
                continue;
            }

            writer.Write(current.Length == 1 ? current[0] : table[current], width);
            table[extended] = next++;
            if (next + earlyChange > (1 << width) && width < 12)
            {
                width++;
            }

            if (next >= 4094)
            {
                writer.Write(256, width);
                table.Clear();
                next = 258;
                width = 9;
            }

            current = ((char)b).ToString();
        }

        if (current.Length > 0)
        {
            writer.Write(current.Length == 1 ? current[0] : table[current], width);
        }

        writer.Write(257, width);
        return writer.Flush();
    }

    /// <summary>
    ///     Packs variable-width codes into bytes, most significant bit first.
    /// </summary>
    private sealed class LzwBitWriter
    {
        /// <summary>
        ///     The bytes that are complete.
        /// </summary>
        private readonly List<byte> _bytes = [];

        /// <summary>
        ///     The bits that do not fill a byte yet, in the low bits.
        /// </summary>
        private int _accumulator;

        /// <summary>
        ///     The number of bits in the accumulator.
        /// </summary>
        private int _accumulated;

        /// <summary>
        ///     Appends a code.
        /// </summary>
        /// <param name="code">The code.</param>
        /// <param name="width">The width of the code in bits.</param>
        public void Write(int code, int width)
        {
            _accumulator = (_accumulator << width) | code;
            _accumulated += width;
            while (_accumulated >= 8)
            {
                _bytes.Add((byte)(_accumulator >> (_accumulated - 8)));
                _accumulated -= 8;
                _accumulator &= (1 << _accumulated) - 1;
            }
        }

        /// <summary>
        ///     Pads the last byte with zero bits and returns all bytes.
        /// </summary>
        /// <returns>The packed bytes.</returns>
        public byte[] Flush()
        {
            if (_accumulated > 0)
            {
                _bytes.Add((byte)(_accumulator << (8 - _accumulated)));
            }

            return [.. _bytes];
        }
    }
}
