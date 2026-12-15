using System.Buffers;
using System.Buffers.Binary;
using System.Text;

namespace DemaConsulting.PdfKit.Images;

/// <summary>
///     The parts of a PNG file that an exported PDF image needs: the header values, the palette, the transparency, the
///     color profile, and the compressed image data.
/// </summary>
/// <remarks>
///     A plain description, independent of the PDF object model. The image data is the zlib stream of the PDF image
///     stream and is written unchanged as the <c>IDAT</c> chunks.
/// </remarks>
internal sealed record PngFile
{
    /// <summary>
    ///     Gets the number of pixels per row.
    /// </summary>
    public required int Width { get; init; }

    /// <summary>
    ///     Gets the number of rows.
    /// </summary>
    public required int Height { get; init; }

    /// <summary>
    ///     Gets the PNG color type: 0 gray, 2 RGB, or 3 palette.
    /// </summary>
    public required int ColorType { get; init; }

    /// <summary>
    ///     Gets the number of bits per sample (per palette index for color type 3).
    /// </summary>
    public required int BitDepth { get; init; }

    /// <summary>
    ///     Gets the PNG-filtered, zlib-compressed rows, written unchanged as the <c>IDAT</c> chunks.
    /// </summary>
    public required ReadOnlyMemory<byte> ImageData { get; init; }

    /// <summary>
    ///     Gets the palette as RGB triples, or <see langword="null"/> for gray and RGB images; at most 2^bit depth
    ///     entries are written.
    /// </summary>
    public byte[]? Palette { get; init; }

    /// <summary>
    ///     Gets the data of the <c>tRNS</c> chunk, or <see langword="null"/> for none.
    /// </summary>
    public byte[]? Transparency { get; init; }

    /// <summary>
    ///     Gets the ICC profile, already zlib-compressed, for the <c>iCCP</c> chunk, or <see langword="null"/> for
    ///     none.
    /// </summary>
    public byte[]? CompressedProfile { get; init; }
}

/// <summary>
///     Writes the container of a PNG file around compressed image data that is not touched.
/// </summary>
/// <remarks>
///     <para>
///         A PDF image whose <c>FlateDecode</c> filter has PNG predictor parameters already holds the <c>IDAT</c>
///         payload of a PNG (ISO/IEC 15948): zlib data whose rows each start with a filter-type byte. The writer adds
///         the signature, <c>IHDR</c>, the optional <c>iCCP</c>, <c>PLTE</c>, and <c>tRNS</c> chunks, the data in
///         chunks of 64 KiB, and <c>IEND</c>, with correct CRC-32 values. It never inflates, filters, or compresses
///         the image data (the color profile of an <c>iCCP</c> chunk arrives compressed).
///     </para>
///     <para>
///         The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class PngWriter
{
    /// <summary>
    ///     The largest number of data bytes of one <c>IDAT</c> chunk the writer produces.
    /// </summary>
    private const int ImageDataChunkSize = 65536;

    /// <summary>
    ///     The name of the profile in the <c>iCCP</c> chunk; PNG requires a name of 1 to 79 Latin-1 characters.
    /// </summary>
    private const string ProfileName = "ICC";

    /// <summary>
    ///     The length of the <c>IHDR</c> data.
    /// </summary>
    private const int HeaderLength = 13;

    /// <summary>
    ///     The PNG signature.
    /// </summary>
    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    ///     Writes a PNG file.
    /// </summary>
    /// <param name="file">The parts of the file.</param>
    /// <returns>The PNG file.</returns>
    public static byte[] Write(PngFile file)
    {
        var output = new ArrayBufferWriter<byte>(file.ImageData.Length + 1024);
        output.Write(Signature);

        // IHDR: size, depth, color type, and the three zero methods (deflate, adaptive filtering, no interlacing)
        var header = new byte[HeaderLength];
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)file.Width);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)file.Height);
        header[8] = (byte)file.BitDepth;
        header[9] = (byte)file.ColorType;
        WriteChunk(output, "IHDR"u8, header);

        // The profile and palette come before the data; the palette holds only entries an index can address
        if (file.CompressedProfile is not null)
        {
            WriteChunk(output, "iCCP"u8, [.. Encoding.Latin1.GetBytes(ProfileName), 0, 0, .. file.CompressedProfile]);
        }

        if (file.Palette is not null)
        {
            var entries = Math.Min(file.Palette.Length / 3, 1 << file.BitDepth);
            WriteChunk(output, "PLTE"u8, file.Palette.AsSpan(0, entries * 3));
        }

        if (file.Transparency is not null)
        {
            WriteChunk(output, "tRNS"u8, file.Transparency);
        }

        // The image data goes out unchanged, in chunks of a moderate size
        var data = file.ImageData.Span;
        for (var offset = 0; offset < data.Length; offset += ImageDataChunkSize)
        {
            WriteChunk(output, "IDAT"u8, data.Slice(offset, Math.Min(ImageDataChunkSize, data.Length - offset)));
        }

        WriteChunk(output, "IEND"u8, []);
        return output.WrittenSpan.ToArray();
    }

    /// <summary>
    ///     Writes one chunk: its length, type, data, and the CRC-32 of the type and data.
    /// </summary>
    /// <param name="output">The output.</param>
    /// <param name="type">The four-byte chunk type.</param>
    /// <param name="data">The chunk data.</param>
    private static void WriteChunk(ArrayBufferWriter<byte> output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        var length = output.GetSpan(4);
        BinaryPrimitives.WriteUInt32BigEndian(length, (uint)data.Length);
        output.Advance(4);

        // The CRC covers the type and the data, which are written in sequence
        var typeAndData = new byte[4 + data.Length];
        type.CopyTo(typeAndData);
        data.CopyTo(typeAndData.AsSpan(4));
        output.Write(typeAndData);
        var crc = output.GetSpan(4);
        BinaryPrimitives.WriteUInt32BigEndian(crc, PngReader.ComputeCrc(typeAndData));
        output.Advance(4);
    }
}
