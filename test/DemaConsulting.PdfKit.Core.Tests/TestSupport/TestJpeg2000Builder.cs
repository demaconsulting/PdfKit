using System.Buffers.Binary;
using System.Text;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds JPEG 2000 data (JP2 files and raw codestreams) for the tests, independently of PdfKit's reader.
/// </summary>
/// <remarks>
///     Only the structures the reader looks at are real: the signature, file type, and header boxes of the JP2 file and
///     the SIZ segment of the codestream; the rest of the codestream is a few bytes of filler. Stateless and
///     thread-safe.
/// </remarks>
internal static class TestJpeg2000Builder
{
    /// <summary>
    ///     Builds a raw codestream: the SOC marker, the SIZ segment, and filler that ends with the EOC marker.
    /// </summary>
    /// <param name="width">The width of the image area.</param>
    /// <param name="height">The height of the image area.</param>
    /// <param name="components">The number of components.</param>
    /// <param name="depth">The bit depth of every component.</param>
    /// <returns>The codestream.</returns>
    public static byte[] Codestream(int width, int height, int components, int depth = 8)
    {
        var segment = new byte[38 + (3 * components)];
        BinaryPrimitives.WriteUInt16BigEndian(segment, (ushort)segment.Length);
        BinaryPrimitives.WriteUInt32BigEndian(segment.AsSpan(4), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(segment.AsSpan(8), (uint)height);
        BinaryPrimitives.WriteUInt32BigEndian(segment.AsSpan(20), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(segment.AsSpan(24), (uint)height);
        BinaryPrimitives.WriteUInt16BigEndian(segment.AsSpan(36), (ushort)components);
        for (var i = 0; i < components; i++)
        {
            segment[38 + (3 * i)] = (byte)(depth - 1);
            segment[39 + (3 * i)] = 1;
            segment[40 + (3 * i)] = 1;
        }

        return [0xFF, 0x4F, 0xFF, 0x51, .. segment, 0xFF, 0x90, 0x00, 0x04, 0x12, 0x34, 0xFF, 0xD9];
    }

    /// <summary>
    ///     Builds a JP2 file.
    /// </summary>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="components">The number of components.</param>
    /// <param name="enumeratedColorSpace">The enumerated color space of the color specification box (16 sRGB, 17 gray, 18 sYCC, 12 CMYK), or null for no color specification box.</param>
    /// <param name="channels">The channel definitions as channel, type, and association, or null for no channel definition box.</param>
    /// <param name="paletteColumns">The number of palette columns, or null for no palette box.</param>
    /// <param name="depth">The bit depth.</param>
    /// <returns>The file.</returns>
    public static byte[] Jp2(
        int width,
        int height,
        int components,
        int? enumeratedColorSpace = 16,
        (int Channel, int Type, int Association)[]? channels = null,
        int? paletteColumns = null,
        int depth = 8)
    {
        var header = new List<byte[]> { Box("ihdr", ImageHeader(width, height, components, depth)) };
        if (enumeratedColorSpace is { } colorSpace)
        {
            var color = new byte[7];
            color[0] = 1;
            BinaryPrimitives.WriteUInt32BigEndian(color.AsSpan(3), (uint)colorSpace);
            header.Add(Box("colr", color));
        }

        if (paletteColumns is { } columns)
        {
            header.Add(Box("pclr", [0, 2, (byte)columns, .. Enumerable.Repeat((byte)7, columns), 1, 2, 3, 4, 5, 6]));
        }

        if (channels is not null)
        {
            var definition = new byte[2 + (6 * channels.Length)];
            BinaryPrimitives.WriteUInt16BigEndian(definition, (ushort)channels.Length);
            for (var i = 0; i < channels.Length; i++)
            {
                BinaryPrimitives.WriteUInt16BigEndian(definition.AsSpan(2 + (6 * i)), (ushort)channels[i].Channel);
                BinaryPrimitives.WriteUInt16BigEndian(definition.AsSpan(4 + (6 * i)), (ushort)channels[i].Type);
                BinaryPrimitives.WriteUInt16BigEndian(definition.AsSpan(6 + (6 * i)), (ushort)channels[i].Association);
            }

            header.Add(Box("cdef", definition));
        }

        return
        [
            .. Box("jP  ", [0x0D, 0x0A, 0x87, 0x0A]),
            .. Box("ftyp", [.. Encoding.ASCII.GetBytes("jp2 "), 0, 0, 0, 0, .. Encoding.ASCII.GetBytes("jp2 ")]),
            .. Box("jp2h", [.. header.SelectMany(box => box)]),
            .. Box("jp2c", Codestream(width, height, components, depth)),
        ];
    }

    /// <summary>
    ///     Builds a box with a 32-bit length.
    /// </summary>
    /// <param name="type">The four-character type.</param>
    /// <param name="content">The content.</param>
    /// <returns>The box.</returns>
    public static byte[] Box(string type, byte[] content)
    {
        var box = new byte[8 + content.Length];
        BinaryPrimitives.WriteUInt32BigEndian(box, (uint)box.Length);
        Encoding.ASCII.GetBytes(type).CopyTo(box, 4);
        content.CopyTo(box, 8);
        return box;
    }

    /// <summary>
    ///     Builds the content of an image header box.
    /// </summary>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="components">The component count.</param>
    /// <param name="depth">The bit depth.</param>
    /// <returns>The 14 bytes.</returns>
    public static byte[] ImageHeader(int width, int height, int components, int depth = 8)
    {
        var content = new byte[14];
        BinaryPrimitives.WriteUInt32BigEndian(content, (uint)height);
        BinaryPrimitives.WriteUInt32BigEndian(content.AsSpan(4), (uint)width);
        BinaryPrimitives.WriteUInt16BigEndian(content.AsSpan(8), (ushort)components);
        content[10] = (byte)(depth - 1);
        content[11] = 7;
        return content;
    }
}
