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

using System.Buffers.Binary;
using System.IO.Compression;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     Target 5: the image container readers (JPEG, JPEG 2000, TIFF, PNG), their use in a document, and the export of
///     the images of a page (<c>TryExportFile</c>).
/// </summary>
/// <remarks>
///     The first input byte chooses the use: 0 JPEG, 1 JPEG 2000, 2 TIFF, 3 PNG through the <c>PdfImage.From*</c>
///     methods, and 4 to 7 as the data of an image XObject on a page (DCT, JPX, Flate pixels or PNG predictor, and
///     CCITT or JBIG2) that is extracted and exported. For 4 to 7 bytes 1 to 4 state the width, height, bits per
///     component, and color space.
/// </remarks>
internal sealed class ImagesTarget : FuzzTarget
{
    private static readonly int[] Sizes = [1, 2, 3, 4, 7, 8, 16, 32, 100, 0, -1, 65535, 1_000_000, 100_000_000, int.MaxValue];
    private static readonly int[] Depths = [8, 1, 2, 4, 16, 0, 3, 12, -1];
    private static readonly string[] ColorSpaces = ["DeviceRGB", "DeviceGray", "DeviceCMYK", "CalRGB", "Indexed", "Lab", "ICCBased", "Separation"];

    /// <inheritdoc />
    public override string Name => "images";

    /// <inheritdoc />
    public override string Description => "JPEG, JPEG 2000, TIFF, PNG readers; image XObject extraction and TryExportFile";

    /// <inheritdoc />
    public override IReadOnlyList<byte[]> Tokens { get; } = [[0xFF, 0xD8], [0xFF, 0xC0], [0xFF, 0xC2], [0xFF, 0xDA], [0xFF, 0xD9], [0xFF, 0x4F, 0xFF, 0x51], [0xFF, 0x52], [0xFF, 0x90], [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], [0x49, 0x44, 0x41, 0x54], [0x49, 0x48, 0x44, 0x52], [0x50, 0x4C, 0x54, 0x45], [0x74, 0x52, 0x4E, 0x53], [0x49, 0x49, 0x2A, 0x00], [0x4D, 0x4D, 0x00, 0x2A], [0x6A, 0x70, 0x32, 0x63], [0x69, 0x68, 0x64, 0x72], [0x63, 0x6F, 0x6C, 0x72], [0x63, 0x64, 0x65, 0x66], [0x70, 0x63, 0x6C, 0x72]];

    /// <inheritdoc />
    public override IEnumerable<byte[]> Seeds(SeedContext context)
    {
        var jpegs = context.SampleAssets("*.jpg").ToList();
        var pngFiles = context.SampleAssets("*.png").ToList();
        foreach (var jpeg in jpegs)
        {
            yield return Prefix(0, jpeg);
            yield return Export(4, 8, 8, 8, 0, jpeg);
        }

        foreach (var png in pngFiles)
        {
            yield return Prefix(3, png);
        }

        yield return Prefix(3, MiniPng());
        foreach (var j2k in new[] { Jp2(true), Jp2(false), Codestream(1) })
        {
            yield return Prefix(1, j2k);
            yield return Export(5, 8, 8, 8, 0, j2k);
        }

        foreach (var compression in new[] { 4, 3 })
        {
            var tiff = Tiff(compression, littleEndian: true);
            yield return Prefix(2, tiff);
            yield return Prefix(2, Tiff(compression, littleEndian: false));
            yield return Export(7, 16, 16, 0, 1, tiff);
        }

        var pixels = Enumerable.Range(0, 8 * 8 * 3).Select(i => (byte)(i * 3)).ToArray();
        yield return Export(6, 8, 8, 0, 0, Deflate(pixels));
        yield return Export(6, 8, 8, 0, 1, Deflate(pixels.Take(64).ToArray()));
        yield return Export(6, 8, 8, 0, 4, Deflate(pixels));
        yield return Export(6, 8, 8, 0, 7, Deflate(pixels));
        yield return Export(6, 8, 8, 1, 1, Deflate(pixels.Take(8).ToArray()));
        yield return Export(6, 4, 4, 0, 0, MiniPngIdat());
    }

    /// <inheritdoc />
    public override void Run(byte[] input)
    {
        if (input.Length < 2)
        {
            return;
        }

        var data = input.AsSpan(1).ToArray();
        switch (input[0] % 8)
        {
            case 0:
                Image("FromJpeg", () => PdfImage.FromJpeg(data));
                break;
            case 1:
                Image("FromJpeg2000", () => PdfImage.FromJpeg2000(data));
                break;
            case 2:
                Image("FromTiff", () => PdfImage.FromTiff(data));
                break;
            case 3:
                Image("FromPng", () => PdfImage.FromPng(data));
                break;
            default:
                ExportPage(input);
                break;
        }
    }

    private static void Image(string site, Func<PdfImage> read)
    {
        var image = Guard.Strict(site, read);
        if (image == null)
        {
            return;
        }

        Touch.All(image, site, allowPdf: true, budget: 100);
        Guard.Strict(site + ":draw", () =>
        {
            using var document = PdfDocument.Create();
            var content = document.AddPage(PdfPageSize.A4).BeginContent();
            content.DrawImage(image, 10, 10, 100, 100);
            content.Finish();
            return document.ToArray();
        });
    }

    private static void ExportPage(byte[] input)
    {
        if (input.Length < 6)
        {
            return;
        }

        var mode = input[0] % 8;
        var dictionary = new PdfDictionary
        {
            { "Type", PdfName.Of("XObject") },
            { "Subtype", PdfName.Of("Image") },
            { "Width", new PdfInteger(Sizes[input[1] % Sizes.Length]) },
            { "Height", new PdfInteger(Sizes[input[2] % Sizes.Length]) },
            { "BitsPerComponent", new PdfInteger(Depths[input[3] % Depths.Length]) },
            { "ColorSpace", PdfName.Of(ColorSpaces[input[4] % ColorSpaces.Length]) },
        };
        var payload = input.AsMemory(5);
        switch (mode)
        {
            case 4:
                dictionary.Add("Filter", PdfName.Of("DCTDecode"));
                break;
            case 5:
                dictionary.Add("Filter", PdfName.Of("JPXDecode"));
                break;
            case 6:
                dictionary.Add("Filter", PdfName.Of("FlateDecode"));
                if ((input[4] & 8) != 0)
                {
                    dictionary.Add("DecodeParms", new PdfDictionary { { "Predictor", new PdfInteger(15) }, { "Colors", new PdfInteger(3) }, { "Columns", dictionary.Get("Width")! }, { "BitsPerComponent", new PdfInteger(8) } });
                }

                break;
            default:
                dictionary.Add("Filter", PdfName.Of(input[4] % 2 == 0 ? "CCITTFaxDecode" : "JBIG2Decode"));
                dictionary.Add("DecodeParms", new PdfDictionary { { "K", new PdfInteger(-1) }, { "Columns", dictionary.Get("Width")! }, { "Rows", dictionary.Get("Height")! } });
                dictionary.Add("ImageMask", PdfBoolean.True);
                break;
        }

        var result = Guard.Strict("build", () =>
        {
            using var document = PdfDocument.Create();
            var page = document.AddPage(PdfPageSize.A4);
            var reference = document.AddObject(new PdfStream(dictionary, payload));
            page.Resources.Add("XObject", new PdfDictionary { { "Im1", reference } });
            page.SetContent("q 200 0 0 200 10 10 cm /Im1 Do Q"u8);
            return document.ToArray();
        });
        if (result == null)
        {
            return;
        }

        Guard.Strict("export", () =>
        {
            using var document = PdfDocument.Open(result);
            foreach (var page in document.Pages.Take(1))
            {
                var images = Guard.Tolerant("PdfImageExtractor.Extract", () => PdfImageExtractor.Extract(page));
                foreach (var image in (images ?? []).Take(4))
                {
                    var item = image;
                    Touch.All(item, "page-image", allowPdf: false, budget: 150);
                    Guard.Tolerant("TryExportFile", () => item.TryExportFile(out _, out _));
                    Guard.Strict("PageImage.Decode", () => item.Decode().Data.Length);
                }
            }
        });
    }

    private static byte[] Export(int mode, int width, int height, int depth, int colorSpace, byte[] data) =>
        [(byte)mode, (byte)Array.IndexOf(Sizes, width), (byte)Array.IndexOf(Sizes, height), (byte)Math.Max(0, Array.IndexOf(Depths, depth)), (byte)colorSpace, .. data];

    private static byte[] Prefix(int mode, byte[] data) => [(byte)mode, .. data];

    private static byte[] Deflate(byte[] data)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(data);
        }

        return output.ToArray();
    }

    // ---- hand-built containers ------------------------------------------------------------------------------

    private static byte[] Chunk(string type, byte[] data)
    {
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        var buffer = new byte[12 + data.Length];
        BinaryPrimitives.WriteInt32BigEndian(buffer, data.Length);
        typeBytes.CopyTo(buffer, 4);
        data.CopyTo(buffer, 8);
        BinaryPrimitives.WriteUInt32BigEndian(buffer.AsSpan(8 + data.Length), Crc32(buffer.AsSpan(4, 4 + data.Length)));
        return buffer;
    }

    private static uint Crc32(ReadOnlySpan<byte> bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }

    private static byte[] MiniPngIdat()
    {
        var rows = new List<byte>();
        for (var y = 0; y < 4; y++)
        {
            rows.Add(0);
            rows.AddRange(Enumerable.Range(0, 12).Select(i => (byte)(i * 20)));
        }

        return Deflate([.. rows]);
    }

    private static byte[] MiniPng()
    {
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, 4);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), 4);
        header[8] = 8;
        header[9] = 2;
        return [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. Chunk("IHDR", header), .. Chunk("IDAT", MiniPngIdat()), .. Chunk("IEND", [])];
    }

    private static byte[] Codestream(int components)
    {
        var siz = new List<byte>();
        void U16(int v) => siz.AddRange([(byte)(v >> 8), (byte)v]);
        void U32(int v) => siz.AddRange([(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v]);
        U16(38 + (3 * components));
        U16(0);
        U32(64);
        U32(48);
        U32(0);
        U32(0);
        U32(64);
        U32(48);
        U32(0);
        U32(0);
        U16(components);
        for (var i = 0; i < components; i++)
        {
            siz.AddRange([7, 1, 1]);
        }

        return [0xFF, 0x4F, 0xFF, 0x51, .. siz, 0xFF, 0x52, 0x00, 0x0C, 0x00, 0x00, 0x00, 0x01, 0x00, 0x05, 0x04, 0x04, 0x00, 0x01, 0xFF, 0x5C, 0x00, 0x04, 0x40, 0x40, 0xFF, 0x90, 0x00, 0x0A, 0x00, 0x00, 0x00, 0x00, 0x00, 0x0E, 0x00, 0x01, 0xFF, 0x93, 0x01, 0x02, 0x03, 0xFF, 0xD9];
    }

    private static byte[] Box(string type, byte[] content)
    {
        var buffer = new byte[8 + content.Length];
        BinaryPrimitives.WriteInt32BigEndian(buffer, buffer.Length);
        System.Text.Encoding.ASCII.GetBytes(type).CopyTo(buffer, 4);
        content.CopyTo(buffer, 8);
        return buffer;
    }

    private static byte[] Jp2(bool withAlpha)
    {
        var ihdr = new byte[14];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, 48);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), 64);
        BinaryPrimitives.WriteInt16BigEndian(ihdr.AsSpan(8), (short)(withAlpha ? 4 : 3));
        ihdr[10] = 7;
        ihdr[11] = 7;
        byte[] colr = [1, 0, 0, 0, 0, 0, 16];
        byte[] cdef = [0, 4, 0, 0, 0, 0, 0, 1, 0, 1, 0, 0, 0, 2, 0, 2, 0, 0, 0, 3, 0, 3, 0, 1, 0, 0];
        var header = Box("jp2h", [.. Box("ihdr", ihdr), .. Box("colr", colr), .. (withAlpha ? Box("cdef", cdef) : [])]);
        return [.. Box("jP  ", [0x0D, 0x0A, 0x87, 0x0A]), .. Box("ftyp", [(byte)'j', (byte)'p', (byte)'2', (byte)' ', 0, 0, 0, 0, (byte)'j', (byte)'p', (byte)'2', (byte)' ']), .. header, .. Box("jp2c", Codestream(withAlpha ? 4 : 3))];
    }

    private static byte[] Tiff(int compression, bool littleEndian)
    {
        const int count = 10;
        var data = Enumerable.Range(0, 64).Select(i => (byte)(i * 11)).ToArray();
        var entries = new List<(int Tag, int Type, int Value)>
        {
            (256, 3, 32), (257, 3, 16), (258, 3, 1), (259, 3, compression), (262, 3, 0), (273, 4, 8 + 2 + (count * 12) + 4),
            (277, 3, 1), (278, 3, 16), (279, 4, data.Length), (292, 4, 0),
        };
        var buffer = new List<byte>();
        void U16(int v) => buffer.AddRange(littleEndian ? [(byte)v, (byte)(v >> 8)] : [(byte)(v >> 8), (byte)v]);
        void U32(int v) => buffer.AddRange(littleEndian ? [(byte)v, (byte)(v >> 8), (byte)(v >> 16), (byte)(v >> 24)] : [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v]);
        buffer.AddRange(littleEndian ? [(byte)'I', (byte)'I'] : [(byte)'M', (byte)'M']);
        U16(42);
        U32(8);
        U16(count);
        foreach (var (tag, type, value) in entries)
        {
            U16(tag);
            U16(type);
            U32(1);
            if (type == 3)
            {
                U16(value);
                U16(0);
            }
            else
            {
                U32(value);
            }
        }

        U32(0);
        buffer.AddRange(data);
        return [.. buffer];
    }
}
