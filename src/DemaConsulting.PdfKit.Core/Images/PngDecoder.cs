using System.Buffers;
using DemaConsulting.PdfKit.Filters;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Images;

/// <summary>
///     The decoded content of a PNG file: its header values, its samples, and its palette and transparency chunks.
/// </summary>
/// <remarks>
///     A plain result of <see cref="PngDecoder.Decode"/>, independent of the PDF object model, so the decoder stays
///     free of PDF concerns. The arrays are owned by the instance and must not be modified.
/// </remarks>
internal sealed record PngImage
{
    /// <summary>
    ///     Gets the number of pixels per row, at least 1.
    /// </summary>
    public required int Width { get; init; }

    /// <summary>
    ///     Gets the number of rows, at least 1.
    /// </summary>
    public required int Height { get; init; }

    /// <summary>
    ///     Gets the PNG color type: 0 gray, 2 RGB, 3 palette, 4 gray with alpha, or 6 RGB with alpha.
    /// </summary>
    public required int ColorType { get; init; }

    /// <summary>
    ///     Gets the number of bits per sample (per palette index for color type 3): 1, 2, 4, 8, or 16.
    /// </summary>
    public required int BitDepth { get; init; }

    /// <summary>
    ///     Gets the number of samples per pixel: 1, 3, 1, 2, or 4 for the color types 0, 2, 3, 4, and 6.
    /// </summary>
    public required int Channels { get; init; }

    /// <summary>
    ///     Gets the samples of the whole image, de-interlaced and unfiltered: rows top to bottom, each starting on a
    ///     byte boundary and holding <see cref="Width"/> × <see cref="Channels"/> samples of <see cref="BitDepth"/>
    ///     bits, most significant bit first (16-bit samples most significant byte first). This is the sample layout
    ///     of a PDF image.
    /// </summary>
    public required byte[] Samples { get; init; }

    /// <summary>
    ///     Gets the palette as RGB triples (color type 3 only), or <see langword="null"/>.
    /// </summary>
    public byte[]? Palette { get; init; }

    /// <summary>
    ///     Gets the raw <c>tRNS</c> chunk data, checked against the color type, or <see langword="null"/> when the
    ///     image has none: one 16-bit gray key (type 0), one 16-bit RGB key (type 2), or one alpha byte per leading
    ///     palette entry (type 3).
    /// </summary>
    public byte[]? Transparency { get; init; }
}

/// <summary>
///     Decodes PNG files into their samples, at their own bit depth, for an image XObject.
/// </summary>
/// <remarks>
///     <para>
///         The decoder implements the PNG specification (ISO/IEC 15948) as far as an image XObject needs it: the
///         signature; chunks with their CRC-32 checked; the <c>IHDR</c> header with every valid combination of color
///         type (0, 2, 3, 4, 6) and bit depth (1, 2, 4, 8, 16); the <c>PLTE</c> palette and the <c>tRNS</c>
///         transparency; the consecutive <c>IDAT</c> chunks; and <c>IEND</c>. The image data is inflated with the
///         library's Flate decoder, capped at exactly the size the header implies, and unfiltered with the library's
///         PNG predictor code, one pass at a time for Adam7-interlaced images, whose passes are then scattered into
///         the full image (bit by bit below 8 bits per pixel).
///     </para>
///     <para>
///         Samples keep their bit depth, because PDF images support 1, 2, 4, 8, and 16 bits per component directly.
///         Ancillary chunks (gamma, color profiles, text, and so on) are skipped and their effects are not applied;
///         an unknown critical chunk is unsupported, because the image cannot be shown correctly without it.
///     </para>
///     <para>
///         Malformed data (bad signature, CRC, chunk order, header values, palette, transparency, image data size,
///         or palette index) is rejected with <see cref="PdfFormatException"/>, whose offset is the position of the
///         offending chunk in the PNG data. Images whose image data would exceed 512 MiB are rejected the same way,
///         which bounds memory use on hostile input. The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static partial class PngDecoder
{
    /// <summary>
    ///     The color type of gray images.
    /// </summary>
    public const int Gray = 0;

    /// <summary>
    ///     The color type of RGB images.
    /// </summary>
    public const int Rgb = 2;

    /// <summary>
    ///     The color type of palette images.
    /// </summary>
    public const int Palette = 3;

    /// <summary>
    ///     The color type of gray images with alpha.
    /// </summary>
    public const int GrayAlpha = 4;

    /// <summary>
    ///     The color type of RGB images with alpha.
    /// </summary>
    public const int RgbAlpha = 6;

    /// <summary>
    ///     The eight bytes every PNG file starts with.
    /// </summary>
    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    ///     The chunk type <c>IHDR</c> as a big-endian number.
    /// </summary>
    private const uint HeaderChunk = 0x49484452;

    /// <summary>
    ///     The chunk type <c>PLTE</c> as a big-endian number.
    /// </summary>
    private const uint PaletteChunk = 0x504C5445;

    /// <summary>
    ///     The chunk type <c>tRNS</c> as a big-endian number.
    /// </summary>
    private const uint TransparencyChunk = 0x74524E53;

    /// <summary>
    ///     The chunk type <c>IDAT</c> as a big-endian number.
    /// </summary>
    private const uint ImageDataChunk = 0x49444154;

    /// <summary>
    ///     The chunk type <c>IEND</c> as a big-endian number.
    /// </summary>
    private const uint EndChunk = 0x49454E44;

    /// <summary>
    ///     The length of the <c>IHDR</c> chunk data.
    /// </summary>
    private const int HeaderLength = 13;

    /// <summary>
    ///     The bytes a chunk adds around its data: the length, the type, and the CRC.
    /// </summary>
    private const int ChunkOverhead = 12;

    /// <summary>
    ///     The largest chunk data length PNG allows (2^31 − 1).
    /// </summary>
    private const uint MaxChunkLength = int.MaxValue;

    /// <summary>
    ///     The largest number of palette entries.
    /// </summary>
    private const int MaxPaletteEntries = 256;

    /// <summary>
    ///     The predictor value that selects the PNG row filters in the library's predictor code.
    /// </summary>
    private const int PngPredictor = 15;

    /// <summary>
    ///     The CRC-32 lookup table of the PNG polynomial (reversed 0xEDB88320), one entry per byte value.
    /// </summary>
    private static readonly uint[] CrcTable = CreateCrcTable();

    /// <summary>
    ///     Decodes a PNG file.
    /// </summary>
    /// <param name="data">The complete PNG data, starting with the signature.</param>
    /// <returns>The header values, the de-interlaced and unfiltered samples, and the palette and transparency.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data is malformed: wrong signature; truncated chunk; CRC mismatch; invalid chunk type;
    ///     <c>IHDR</c> missing, not first, repeated, or invalid; <c>PLTE</c> or <c>tRNS</c> invalid, repeated,
    ///     misplaced, or not allowed for the color type; palette missing for color type 3; <c>IDAT</c> missing or not
    ///     consecutive; <c>IEND</c> missing; image data that inflates to a size other than the header implies or
    ///     has an unknown row filter; a palette index beyond the palette; or image data over 512 MiB.
    ///     <see cref="PdfFormatException.Offset"/> is the position in the PNG data.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the file has an unknown critical chunk.</exception>
    public static PngImage Decode(ReadOnlySpan<byte> data)
    {
        if (!data.StartsWith(Signature))
        {
            throw new PdfFormatException("The data does not start with the PNG signature.", 0);
        }

        // Read and check every chunk, collecting the header, palette, transparency, and image data
        var chunks = ReadChunks(data);
        var header = chunks.Header!;

        // Inflate exactly the expected amount and reverse its row filters, pass by pass for interlaced images
        var expected = (long)GetFilteredSize(header);
        var filtered = FlateFilter.Decode(chunks.ImageData.WrittenSpan, expected);
        if (filtered.Length != expected)
        {
            throw new PdfFormatException(
                $"The PNG image data inflates to {filtered.Length} bytes, but the header implies {expected}.",
                chunks.ImageDataOffset);
        }

        var samples = header.Interlaced ? DecodeInterlacedRows(header, filtered) : DecodeRows(header, filtered);
        var image = new PngImage
        {
            Width = header.Width,
            Height = header.Height,
            ColorType = header.ColorType,
            BitDepth = header.BitDepth,
            Channels = header.Channels,
            Samples = samples,
            Palette = chunks.PaletteData,
            Transparency = chunks.Transparency,
        };

        if (header.ColorType == Palette)
        {
            CheckPaletteIndices(image, chunks.ImageDataOffset);
        }

        return image;
    }

    /// <summary>
    ///     Reads one sample from a row of packed samples.
    /// </summary>
    /// <param name="row">The row, starting on a byte boundary.</param>
    /// <param name="index">The zero-based index of the sample in the row.</param>
    /// <param name="bitDepth">The sample size in bits: 1, 2, 4, 8, or 16.</param>
    /// <returns>The sample value, 0 to 2^bitDepth − 1.</returns>
    public static int ReadSample(ReadOnlySpan<byte> row, int index, int bitDepth) => bitDepth switch
    {
        16 => (row[index * 2] << 8) | row[(index * 2) + 1],
        8 => row[index],
        _ => (row[index * bitDepth / 8] >> (8 - bitDepth - (index * bitDepth % 8))) & ((1 << bitDepth) - 1),
    };

    /// <summary>
    ///     Gets the number of bytes of one row of packed samples.
    /// </summary>
    /// <param name="width">The number of pixels in the row.</param>
    /// <param name="channels">The number of samples per pixel.</param>
    /// <param name="bitDepth">The sample size in bits.</param>
    /// <returns>The row size, rounded up to whole bytes.</returns>
    public static long GetRowBytes(long width, int channels, int bitDepth) =>
        ((width * channels * bitDepth) + 7) / 8;

    /// <summary>
    ///     Computes the CRC-32 that PNG stores after each chunk.
    /// </summary>
    /// <param name="data">The chunk type and data.</param>
    /// <returns>The CRC-32 of <paramref name="data"/>.</returns>
    internal static uint ComputeCrc(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in data)
        {
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        return crc ^ 0xFFFFFFFFu;
    }

    /// <summary>
    ///     Builds the CRC-32 lookup table.
    /// </summary>
    /// <returns>The 256 table entries.</returns>
    private static uint[] CreateCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < table.Length; n++)
        {
            // Shift the byte through the reversed polynomial, one bit at a time
            var c = n;
            for (var k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }

            table[n] = c;
        }

        return table;
    }

    /// <summary>
    ///     Reads every chunk from the signature to <c>IEND</c>, checking lengths and CRCs.
    /// </summary>
    /// <param name="data">The PNG data.</param>
    /// <returns>The collected chunks.</returns>
    /// <exception cref="PdfFormatException">Thrown for any malformed chunk or chunk order.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown for an unknown critical chunk.</exception>
    private static ChunkSet ReadChunks(ReadOnlySpan<byte> data)
    {
        var chunks = new ChunkSet();
        var offset = Signature.Length;
        while (true)
        {
            // The length, type, data, and CRC must all lie within the data
            if (data.Length - offset < ChunkOverhead)
            {
                throw new PdfFormatException("The PNG data ends before the IEND chunk.", offset);
            }

            var length = ReadUInt32(data[offset..]);
            if (length > MaxChunkLength || data.Length - offset - ChunkOverhead < length)
            {
                throw new PdfFormatException($"The PNG chunk length {length} runs past the end of the data.", offset);
            }

            var typeAndData = data.Slice(offset + 4, 4 + (int)length);
            if (ComputeCrc(typeAndData) != ReadUInt32(data[(offset + 8 + (int)length)..]))
            {
                throw new PdfFormatException("A PNG chunk fails its CRC check.", offset);
            }

            // Dispatch the chunk; IEND completes the file and anything after it is ignored
            var type = ReadUInt32(typeAndData);
            if (chunks.Accept(type, typeAndData[4..], offset))
            {
                return chunks;
            }

            offset += ChunkOverhead + (int)length;
        }
    }

    /// <summary>
    ///     Reads a big-endian 32-bit unsigned number.
    /// </summary>
    /// <param name="data">The data starting with the number.</param>
    /// <returns>The number.</returns>
    private static uint ReadUInt32(ReadOnlySpan<byte> data) =>
        ((uint)data[0] << 24) | ((uint)data[1] << 16) | ((uint)data[2] << 8) | data[3];

    /// <summary>
    ///     Reads and checks the <c>IHDR</c> chunk.
    /// </summary>
    /// <param name="data">The chunk data.</param>
    /// <param name="offset">The position of the chunk, for error reports.</param>
    /// <returns>The header values.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the chunk length is wrong, a dimension is zero or above 2^31 − 1, the color type and bit depth
    ///     are not a valid combination, or the compression, filter, or interlace method is not defined.
    /// </exception>
    private static PngHeader ReadHeader(ReadOnlySpan<byte> data, int offset)
    {
        if (data.Length != HeaderLength)
        {
            throw new PdfFormatException($"The PNG IHDR chunk has {data.Length} bytes instead of 13.", offset);
        }

        var width = ReadUInt32(data);
        var height = ReadUInt32(data[4..]);
        if (width is 0 or > MaxChunkLength || height is 0 or > MaxChunkLength)
        {
            throw new PdfFormatException($"The PNG image size {width} × {height} is not valid.", offset);
        }

        int bitDepth = data[8];
        int colorType = data[9];
        var channels = GetChannels(colorType, bitDepth);
        if (channels == 0)
        {
            throw new PdfFormatException(
                $"The PNG color type {colorType} with bit depth {bitDepth} is not a valid combination.", offset);
        }

        if (data[10] != 0 || data[11] != 0 || data[12] > 1)
        {
            throw new PdfFormatException(
                "The PNG compression, filter, or interlace method is not defined.", offset);
        }

        return new PngHeader((int)width, (int)height, colorType, bitDepth, channels, data[12] == 1);
    }

    /// <summary>
    ///     Gets the number of samples per pixel of a valid color type and bit depth combination.
    /// </summary>
    /// <param name="colorType">The PNG color type.</param>
    /// <param name="bitDepth">The PNG bit depth.</param>
    /// <returns>The number of samples per pixel, or 0 when the combination is not valid.</returns>
    private static int GetChannels(int colorType, int bitDepth) => (colorType, bitDepth) switch
    {
        (Gray, 1 or 2 or 4 or 8 or 16) => 1,
        (Rgb, 8 or 16) => 3,
        (Palette, 1 or 2 or 4 or 8) => 1,
        (GrayAlpha, 8 or 16) => 2,
        (RgbAlpha, 8 or 16) => 4,
        _ => 0,
    };

    /// <summary>
    ///     Reverses the row filters of the image data of a non-interlaced image.
    /// </summary>
    /// <param name="header">The header values.</param>
    /// <param name="filtered">The inflated image data, exactly the expected size.</param>
    /// <returns>The samples, rows without their filter bytes.</returns>
    /// <exception cref="PdfFormatException">Thrown when a row has an unknown filter type.</exception>
    private static byte[] DecodeRows(PngHeader header, byte[] filtered) =>
        Predictor.Decode(filtered, PngPredictor, header.Channels, header.BitDepth, header.Width);

    /// <summary>
    ///     Checks that every palette index of a palette image refers to a palette entry.
    /// </summary>
    /// <param name="image">The decoded palette image.</param>
    /// <param name="offset">The position of the image data, for error reports.</param>
    /// <exception cref="PdfFormatException">Thrown when an index is beyond the last palette entry.</exception>
    private static void CheckPaletteIndices(PngImage image, int offset)
    {
        // Every index fits when the palette has an entry for every value the bit depth can express
        var entries = image.Palette!.Length / 3;
        if (entries >= 1 << image.BitDepth)
        {
            return;
        }

        var rowBytes = (int)GetRowBytes(image.Width, 1, image.BitDepth);
        for (var y = 0; y < image.Height; y++)
        {
            var row = image.Samples.AsSpan(y * rowBytes, rowBytes);
            for (var x = 0; x < image.Width; x++)
            {
                if (ReadSample(row, x, image.BitDepth) >= entries)
                {
                    throw new PdfFormatException(
                        $"The PNG palette index at pixel ({x}, {y}) is beyond the {entries}-entry palette.", offset);
                }
            }
        }
    }

    /// <summary>
    ///     The values of the <c>IHDR</c> chunk.
    /// </summary>
    /// <param name="Width">The number of pixels per row.</param>
    /// <param name="Height">The number of rows.</param>
    /// <param name="ColorType">The PNG color type.</param>
    /// <param name="BitDepth">The PNG bit depth.</param>
    /// <param name="Channels">The number of samples per pixel.</param>
    /// <param name="Interlaced">Whether the image is Adam7-interlaced.</param>
    private sealed record PngHeader(
        int Width,
        int Height,
        int ColorType,
        int BitDepth,
        int Channels,
        bool Interlaced);

    /// <summary>
    ///     Collects the chunks of a PNG file and enforces their order and content rules while they are read.
    /// </summary>
    private sealed class ChunkSet
    {
        /// <summary>
        ///     Gets the header, or <see langword="null"/> before <c>IHDR</c> is read.
        /// </summary>
        public PngHeader? Header { get; private set; }

        /// <summary>
        ///     Gets the palette of a palette image, or <see langword="null"/>.
        /// </summary>
        public byte[]? PaletteData { get; private set; }

        /// <summary>
        ///     Gets the transparency chunk data, or <see langword="null"/>.
        /// </summary>
        public byte[]? Transparency { get; private set; }

        /// <summary>
        ///     Gets the concatenated data of the <c>IDAT</c> chunks.
        /// </summary>
        public ArrayBufferWriter<byte> ImageData { get; } = new();

        /// <summary>
        ///     Gets the position of the first <c>IDAT</c> chunk, for error reports about the image data.
        /// </summary>
        public int ImageDataOffset { get; private set; }

        /// <summary>
        ///     Gets or sets a value indicating whether an <c>IDAT</c> chunk has been read.
        /// </summary>
        private bool HasImageData { get; set; }

        /// <summary>
        ///     Gets or sets a value indicating whether a chunk other than <c>IDAT</c> followed the image data, so
        ///     another <c>IDAT</c> would not be consecutive.
        /// </summary>
        private bool ImageDataEnded { get; set; }

        /// <summary>
        ///     Gets or sets a value indicating whether a <c>PLTE</c> chunk has been read (also one that is ignored).
        /// </summary>
        private bool HasPaletteChunk { get; set; }

        /// <summary>
        ///     Accepts one chunk.
        /// </summary>
        /// <param name="type">The chunk type as a big-endian number.</param>
        /// <param name="data">The chunk data.</param>
        /// <param name="offset">The position of the chunk, for error reports.</param>
        /// <returns><see langword="true"/> when the chunk is <c>IEND</c>, which ends the file.</returns>
        /// <exception cref="PdfFormatException">Thrown when the chunk breaks a rule.</exception>
        /// <exception cref="PdfUnsupportedFeatureException">Thrown for an unknown critical chunk.</exception>
        public bool Accept(uint type, ReadOnlySpan<byte> data, int offset)
        {
            // IHDR must come first and only once
            CheckType(type, offset);
            var isHeader = type == HeaderChunk;
            if (Header is null && !isHeader)
            {
                throw new PdfFormatException("The PNG data does not start with an IHDR chunk.", offset);
            }

            if (Header is not null && isHeader)
            {
                throw new PdfFormatException("The PNG data has a second IHDR chunk.", offset);
            }

            // Any chunk other than IDAT after the image data ends it
            ImageDataEnded |= HasImageData && type != ImageDataChunk;
            switch (type)
            {
                case HeaderChunk:
                    Header = ReadHeader(data, offset);
                    return false;
                case PaletteChunk:
                    AcceptPalette(data, offset);
                    return false;
                case TransparencyChunk:
                    AcceptTransparency(data, offset);
                    return false;
                case ImageDataChunk:
                    AcceptImageData(data, offset);
                    return false;
                case EndChunk:
                    return HasImageData
                        ? true
                        : throw new PdfFormatException("The PNG data has no IDAT chunk.", offset);
                default:
                    // Bit 5 of the first type byte clear marks a critical chunk, which cannot be skipped safely
                    return (type & 0x20000000) == 0
                        ? throw new PdfUnsupportedFeatureException(
                            $"The PNG critical chunk '{FormatType(type)}' is not supported.")
                        : false;
            }
        }

        /// <summary>
        ///     Checks that a chunk type consists of four ASCII letters.
        /// </summary>
        /// <param name="type">The chunk type as a big-endian number.</param>
        /// <param name="offset">The position of the chunk, for error reports.</param>
        /// <exception cref="PdfFormatException">Thrown when a type byte is not a letter.</exception>
        private static void CheckType(uint type, int offset)
        {
            for (var shift = 0; shift < 32; shift += 8)
            {
                if (!char.IsAsciiLetter((char)((type >> shift) & 0xFF)))
                {
                    throw new PdfFormatException("A PNG chunk type is not four ASCII letters.", offset);
                }
            }
        }

        /// <summary>
        ///     Formats a chunk type for an error message.
        /// </summary>
        /// <param name="type">The chunk type as a big-endian number.</param>
        /// <returns>The four letters.</returns>
        private static string FormatType(uint type) =>
            string.Concat((char)(type >> 24), (char)((type >> 16) & 0xFF), (char)((type >> 8) & 0xFF), (char)(type & 0xFF));

        /// <summary>
        ///     Accepts a <c>PLTE</c> chunk.
        /// </summary>
        /// <param name="data">The chunk data.</param>
        /// <param name="offset">The position of the chunk, for error reports.</param>
        /// <exception cref="PdfFormatException">
        ///     Thrown when the palette follows the image data or the transparency, is repeated, appears in a gray
        ///     image, or has a length that is zero, not a multiple of 3, or more entries than 256 or than the bit
        ///     depth can index.
        /// </exception>
        private void AcceptPalette(ReadOnlySpan<byte> data, int offset)
        {
            if (HasPaletteChunk || HasImageData || Transparency is not null)
            {
                throw new PdfFormatException("The PNG PLTE chunk is repeated or out of order.", offset);
            }

            var header = Header!;
            if (header.ColorType is Gray or GrayAlpha)
            {
                throw new PdfFormatException("A gray PNG image has a PLTE chunk.", offset);
            }

            var entries = data.Length / 3;
            if (data.Length == 0 || data.Length % 3 != 0 || entries > MaxPaletteEntries ||
                (header.ColorType == Palette && entries > 1 << header.BitDepth))
            {
                throw new PdfFormatException($"The PNG PLTE chunk length {data.Length} is not valid.", offset);
            }

            // RGB images may carry a suggested palette, which is not needed for their samples
            HasPaletteChunk = true;
            if (header.ColorType == Palette)
            {
                PaletteData = data.ToArray();
            }
        }

        /// <summary>
        ///     Accepts a <c>tRNS</c> chunk.
        /// </summary>
        /// <param name="data">The chunk data.</param>
        /// <param name="offset">The position of the chunk, for error reports.</param>
        /// <exception cref="PdfFormatException">
        ///     Thrown when the transparency follows the image data, is repeated, precedes the palette of a palette
        ///     image, appears in an image with an alpha channel, or has the wrong length for its color type.
        /// </exception>
        private void AcceptTransparency(ReadOnlySpan<byte> data, int offset)
        {
            if (Transparency is not null || HasImageData)
            {
                throw new PdfFormatException("The PNG tRNS chunk is repeated or out of order.", offset);
            }

            var valid = Header!.ColorType switch
            {
                Gray => data.Length == 2,
                Rgb => data.Length == 6,
                Palette => PaletteData is not null && data.Length <= PaletteData.Length / 3,
                _ => false,
            };

            if (!valid)
            {
                throw new PdfFormatException(
                    $"The PNG tRNS chunk of {data.Length} bytes is not valid for color type {Header.ColorType}.",
                    offset);
            }

            Transparency = data.ToArray();
        }

        /// <summary>
        ///     Accepts an <c>IDAT</c> chunk.
        /// </summary>
        /// <param name="data">The chunk data.</param>
        /// <param name="offset">The position of the chunk, for error reports.</param>
        /// <exception cref="PdfFormatException">
        ///     Thrown when the image data is not consecutive, would exceed the size limit, or a palette image has no
        ///     palette.
        /// </exception>
        private void AcceptImageData(ReadOnlySpan<byte> data, int offset)
        {
            if (ImageDataEnded)
            {
                throw new PdfFormatException("The PNG IDAT chunks are not consecutive.", offset);
            }

            if (Header!.ColorType == Palette && PaletteData is null)
            {
                throw new PdfFormatException("A PNG palette image has no PLTE chunk before its image data.", offset);
            }

            // Check the size the header implies once, before collecting any image data
            if (!HasImageData)
            {
                ImageDataOffset = offset;
                if (GetFilteredSize(Header) > PdfStream.MaxDecodedBytes)
                {
                    throw new PdfFormatException(
                        $"The PNG image of {Header.Width} × {Header.Height} pixels exceeds the supported size of " +
                        $"{PdfStream.MaxDecodedBytes} bytes of image data.",
                        offset);
                }
            }

            HasImageData = true;
            ImageData.Write(data);
        }
    }
}
