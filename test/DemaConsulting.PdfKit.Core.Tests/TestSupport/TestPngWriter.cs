using System.Text;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     A small, independent PNG writer that produces test images for the PNG reader, and extracts the image data the
///     reader is expected to embed.
/// </summary>
/// <remarks>
///     The image tests embed files produced here and compare the embedded data with the image data written, and the
///     system tests decode the embedded data again and compare it with the samples written, so this writer must not
///     share code with the production reader: the CRC-32 is computed bit by bit (the reader uses a table),
///     compression comes from the .NET library, and the row filters come from <see cref="TestEncoders.PngPredict"/>.
///     Interlaced files, whose Adam7 passes are extracted by reading each sample of the full image, are real fixtures
///     for the images that must be rejected. The writer can also build files with chosen chunks, so malformed files
///     can be made by changing one chunk. All members are stateless and thread-safe.
/// </remarks>
internal static class TestPngWriter
{
    /// <summary>
    ///     The eight bytes every PNG file starts with.
    /// </summary>
    public static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    ///     The Adam7 passes: first column, first row, column step, and row step.
    /// </summary>
    private static readonly (int X, int Y, int StepX, int StepY)[] Passes =
    [
        (0, 0, 8, 8), (4, 0, 8, 8), (0, 4, 4, 8), (2, 0, 4, 4), (0, 2, 2, 4), (1, 0, 2, 2), (0, 1, 1, 2),
    ];

    /// <summary>
    ///     Gets the number of samples per pixel of a PNG color type.
    /// </summary>
    /// <param name="colorType">The color type: 0, 2, 3, 4, or 6.</param>
    /// <returns>The number of samples per pixel.</returns>
    public static int GetChannels(int colorType) => colorType switch
    {
        2 => 3,
        4 => 2,
        6 => 4,
        _ => 1,
    };

    /// <summary>
    ///     Gets the number of bytes of one packed row.
    /// </summary>
    /// <param name="width">The number of pixels.</param>
    /// <param name="channels">The number of samples per pixel.</param>
    /// <param name="bitDepth">The sample size in bits.</param>
    /// <returns>The row size in bytes.</returns>
    public static int GetRowBytes(int width, int channels, int bitDepth) => ((width * channels * bitDepth) + 7) / 8;

    /// <summary>
    ///     Creates packed sample rows from a sample function, with zero padding bits at the end of each row.
    /// </summary>
    /// <param name="width">The number of pixels per row.</param>
    /// <param name="height">The number of rows.</param>
    /// <param name="channels">The number of samples per pixel.</param>
    /// <param name="bitDepth">The sample size in bits.</param>
    /// <param name="valueOf">The sample value for a column, row, and channel; masked to the bit depth.</param>
    /// <returns>The packed samples, rows top to bottom.</returns>
    public static byte[] CreateSamples(
        int width,
        int height,
        int channels,
        int bitDepth,
        Func<int, int, int, int> valueOf)
    {
        var rowBytes = GetRowBytes(width, channels, bitDepth);
        var samples = new byte[rowBytes * height];
        var mask = bitDepth == 16 ? 0xFFFF : (1 << bitDepth) - 1;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                for (var c = 0; c < channels; c++)
                {
                    WriteSample(samples.AsSpan(y * rowBytes, rowBytes), (x * channels) + c, bitDepth, valueOf(x, y, c) & mask);
                }
            }
        }

        return samples;
    }

    /// <summary>
    ///     Creates samples with a deterministic pattern that differs per pixel and channel.
    /// </summary>
    /// <param name="width">The number of pixels per row.</param>
    /// <param name="height">The number of rows.</param>
    /// <param name="channels">The number of samples per pixel.</param>
    /// <param name="bitDepth">The sample size in bits.</param>
    /// <returns>The packed samples.</returns>
    public static byte[] CreatePattern(int width, int height, int channels, int bitDepth) =>
        CreateSamples(width, height, channels, bitDepth, (x, y, c) => (x * 37) + (y * 101) + (c * 53) + (x * y * 7));

    /// <summary>
    ///     Writes a complete PNG file.
    /// </summary>
    /// <param name="width">The number of pixels per row.</param>
    /// <param name="height">The number of rows.</param>
    /// <param name="colorType">The color type.</param>
    /// <param name="bitDepth">The bit depth.</param>
    /// <param name="samples">The packed samples of the full image.</param>
    /// <param name="interlaced">Whether to write the image Adam7-interlaced.</param>
    /// <param name="palette">The <c>PLTE</c> data, or <see langword="null"/> for none.</param>
    /// <param name="transparency">The <c>tRNS</c> data, or <see langword="null"/> for none.</param>
    /// <param name="imageDataChunks">The number of <c>IDAT</c> chunks to split the image data into.</param>
    /// <returns>The PNG file.</returns>
    public static byte[] Write(
        int width,
        int height,
        int colorType,
        int bitDepth,
        byte[] samples,
        bool interlaced = false,
        byte[]? palette = null,
        byte[]? transparency = null,
        int imageDataChunks = 1)
    {
        // Header, optional palette and transparency, the image data in one or more chunks, and the end
        var chunks = new List<byte[]> { Chunk("IHDR", Header(width, height, colorType, bitDepth, interlaced ? 1 : 0)) };
        if (palette is not null)
        {
            chunks.Add(Chunk("PLTE", palette));
        }

        if (transparency is not null)
        {
            chunks.Add(Chunk("tRNS", transparency));
        }

        var compressed = TestEncoders.ZlibCompress(Filter(width, height, colorType, bitDepth, samples, interlaced));
        var part = (compressed.Length + imageDataChunks - 1) / imageDataChunks;
        for (var start = 0; start < compressed.Length; start += part)
        {
            chunks.Add(Chunk("IDAT", compressed[start..Math.Min(compressed.Length, start + part)]));
        }

        chunks.Add(Chunk("IEND", []));
        return Assemble([.. chunks]);
    }

    /// <summary>
    ///     Creates the filtered image data of an image (all five filter types, cycled over the rows), before
    ///     compression; for an interlaced image, the filtered passes one after the other.
    /// </summary>
    /// <param name="width">The number of pixels per row.</param>
    /// <param name="height">The number of rows.</param>
    /// <param name="colorType">The color type.</param>
    /// <param name="bitDepth">The bit depth.</param>
    /// <param name="samples">The packed samples of the full image.</param>
    /// <param name="interlaced">Whether to split the image into Adam7 passes.</param>
    /// <param name="tags">The row filter types to cycle through; all five by default.</param>
    /// <returns>The filtered data.</returns>
    public static byte[] Filter(
        int width,
        int height,
        int colorType,
        int bitDepth,
        byte[] samples,
        bool interlaced,
        byte[]? tags = null)
    {
        tags ??= [0, 1, 2, 3, 4];
        var channels = GetChannels(colorType);
        var bytesPerSample = Math.Max(1, channels * bitDepth / 8);
        if (!interlaced)
        {
            return TestEncoders.PngPredict(samples, GetRowBytes(width, channels, bitDepth), bytesPerSample, tags);
        }

        // Extract each pass as a small image of its own, sample by sample, and filter it separately
        var output = new List<byte>();
        foreach (var (passX, passY, stepX, stepY) in Passes)
        {
            var columns = width > passX ? ((width - passX - 1) / stepX) + 1 : 0;
            var rows = height > passY ? ((height - passY - 1) / stepY) + 1 : 0;
            if (columns == 0 || rows == 0)
            {
                continue;
            }

            var fullRowBytes = GetRowBytes(width, channels, bitDepth);
            var pass = CreateSamples(columns, rows, channels, bitDepth, (x, y, c) => ReadSample(
                samples.AsSpan((passY + (y * stepY)) * fullRowBytes, fullRowBytes),
                ((passX + (x * stepX)) * channels) + c,
                bitDepth));
            output.AddRange(TestEncoders.PngPredict(pass, GetRowBytes(columns, channels, bitDepth), bytesPerSample, tags));
        }

        return [.. output];
    }

    /// <summary>
    ///     Creates the data of an <c>IHDR</c> chunk.
    /// </summary>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="colorType">The color type.</param>
    /// <param name="bitDepth">The bit depth.</param>
    /// <param name="interlace">The interlace method.</param>
    /// <param name="compression">The compression method.</param>
    /// <returns>The 13 header bytes.</returns>
    public static byte[] Header(
        long width,
        long height,
        int colorType,
        int bitDepth,
        int interlace = 0,
        int compression = 0) =>
    [
        .. UInt32(width), .. UInt32(height), (byte)bitDepth, (byte)colorType, (byte)compression, 0, (byte)interlace,
    ];

    /// <summary>
    ///     Creates a chunk with a correct CRC.
    /// </summary>
    /// <param name="type">The four-letter chunk type.</param>
    /// <param name="data">The chunk data.</param>
    /// <returns>The length, type, data, and CRC.</returns>
    public static byte[] Chunk(string type, byte[] data)
    {
        byte[] typeAndData = [.. Encoding.ASCII.GetBytes(type), .. data];
        return [.. UInt32(data.Length), .. typeAndData, .. UInt32(Crc(typeAndData))];
    }

    /// <summary>
    ///     Joins the signature and chunks into a file.
    /// </summary>
    /// <param name="chunks">The chunks.</param>
    /// <returns>The file.</returns>
    public static byte[] Assemble(params byte[][] chunks) => [.. Signature, .. chunks.SelectMany(chunk => chunk)];

    /// <summary>
    ///     Compresses filtered image data into a single <c>IDAT</c> chunk.
    /// </summary>
    /// <param name="filtered">The filtered image data.</param>
    /// <returns>The chunk.</returns>
    public static byte[] ImageData(byte[] filtered) => Chunk("IDAT", TestEncoders.ZlibCompress(filtered));

    /// <summary>
    ///     Extracts the joined data of the <c>IDAT</c> chunks of a PNG file, the bytes the reader is expected to embed.
    /// </summary>
    /// <remarks>
    ///     An independent chunk walk: it follows the chunk lengths from the signature to <c>IEND</c> without checking
    ///     anything else, so it only suits files that are valid.
    /// </remarks>
    /// <param name="png">The PNG file.</param>
    /// <returns>The image data, in file order.</returns>
    public static byte[] ReadImageData(byte[] png)
    {
        var output = new List<byte>();
        var offset = Signature.Length;
        while (offset + 8 <= png.Length)
        {
            // Each chunk is a big-endian length, a four-letter type, the data, and a CRC
            var length = (png[offset] << 24) | (png[offset + 1] << 16) | (png[offset + 2] << 8) | png[offset + 3];
            var type = Encoding.ASCII.GetString(png, offset + 4, 4);
            if (type == "IDAT")
            {
                output.AddRange(png.AsSpan(offset + 8, length).ToArray());
            }
            else if (type == "IEND")
            {
                break;
            }

            offset += 12 + length;
        }

        return [.. output];
    }

    /// <summary>
    ///     Reads the chunks of a PNG file, checking the signature, the length of every chunk, and its CRC-32 with the
    ///     writer's own implementation.
    /// </summary>
    /// <param name="png">The PNG file.</param>
    /// <returns>The type and data of every chunk up to and including <c>IEND</c>, in file order.</returns>
    public static List<(string Type, byte[] Data)> ReadChunks(byte[] png)
    {
        Assert.Equal(Signature, png[..Signature.Length]);
        var chunks = new List<(string Type, byte[] Data)>();
        var offset = Signature.Length;
        while (offset + 12 <= png.Length)
        {
            var length = (png[offset] << 24) | (png[offset + 1] << 16) | (png[offset + 2] << 8) | png[offset + 3];
            var typeAndData = png[(offset + 4)..(offset + 8 + length)];
            var crc = ((uint)png[offset + 8 + length] << 24) | ((uint)png[offset + 9 + length] << 16) | ((uint)png[offset + 10 + length] << 8) | png[offset + 11 + length];
            Assert.Equal(Crc(typeAndData), crc);
            var type = Encoding.ASCII.GetString(typeAndData, 0, 4);
            chunks.Add((type, typeAndData[4..]));
            if (type == "IEND")
            {
                break;
            }

            offset += 12 + length;
        }

        return chunks;
    }

    /// <summary>
    ///     Computes the PNG CRC-32 bit by bit, independently of the reader's table.
    /// </summary>
    /// <param name="data">The chunk type and data.</param>
    /// <returns>The CRC-32.</returns>
    public static uint Crc(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc >> 1) ^ (0xEDB88320u & (0u - (crc & 1)));
            }
        }

        return ~crc;
    }

    /// <summary>
    ///     Reads one sample from a packed row.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="index">The sample index.</param>
    /// <param name="bitDepth">The sample size in bits.</param>
    /// <returns>The sample value.</returns>
    public static int ReadSample(ReadOnlySpan<byte> row, int index, int bitDepth)
    {
        if (bitDepth == 16)
        {
            return (row[index * 2] << 8) | row[(index * 2) + 1];
        }

        var bit = index * bitDepth;
        var shift = 8 - bitDepth - (bit % 8);
        return (row[bit / 8] >> shift) & ((1 << bitDepth) - 1);
    }

    /// <summary>
    ///     Writes one sample into a packed row.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="index">The sample index.</param>
    /// <param name="bitDepth">The sample size in bits.</param>
    /// <param name="value">The sample value.</param>
    private static void WriteSample(Span<byte> row, int index, int bitDepth, int value)
    {
        if (bitDepth == 16)
        {
            row[index * 2] = (byte)(value >> 8);
            row[(index * 2) + 1] = (byte)value;
            return;
        }

        var bit = index * bitDepth;
        var shift = 8 - bitDepth - (bit % 8);
        row[bit / 8] |= (byte)(value << shift);
    }

    /// <summary>
    ///     Writes a big-endian 32-bit number.
    /// </summary>
    /// <param name="value">The value, 0 to 2^32 − 1.</param>
    /// <returns>The four bytes.</returns>
    private static byte[] UInt32(long value) =>
        [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];
}
