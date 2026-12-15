using System.Buffers;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Images;

/// <summary>
///     The container values of a PNG file that an image XObject can embed without decoding any pixel: the header
///     values, the compressed image data, the palette, and the transparency as sample ranges.
/// </summary>
/// <remarks>
///     A plain result of <see cref="PngReader.Read"/>, independent of the PDF object model, so the reader stays free of
///     PDF concerns. It only describes PNG files that can be embedded as they are: gray, RGB, or palette images that
///     are not interlaced. The arrays are owned by the instance and must not be modified.
/// </remarks>
internal sealed record PngInfo
{
    /// <summary>
    ///     Gets the number of pixels per row, 1 to 2^31 − 1.
    /// </summary>
    public required int Width { get; init; }

    /// <summary>
    ///     Gets the number of rows, 1 to 2^31 − 1.
    /// </summary>
    public required int Height { get; init; }

    /// <summary>
    ///     Gets the PNG color type: 0 gray, 2 RGB, or 3 palette.
    /// </summary>
    public required int ColorType { get; init; }

    /// <summary>
    ///     Gets the number of bits per sample (per palette index for color type 3): 1, 2, 4, 8, or 16.
    /// </summary>
    public required int BitDepth { get; init; }

    /// <summary>
    ///     Gets the number of samples per pixel: 1 for gray and palette images, 3 for RGB images.
    /// </summary>
    public required int Colors { get; init; }

    /// <summary>
    ///     Gets the data of every <c>IDAT</c> chunk joined in file order, unchanged: a zlib stream whose inflated
    ///     content is the PNG-filtered rows, which a PDF reader decodes with <c>FlateDecode</c> and the PNG predictors.
    /// </summary>
    public required byte[] ImageData { get; init; }

    /// <summary>
    ///     Gets the palette of a palette image as RGB triples, extended with black entries to 2^<see cref="BitDepth"/>
    ///     entries so that every index a sample can hold has a defined color, or <see langword="null"/> for gray and
    ///     RGB images.
    /// </summary>
    public byte[]? Palette { get; init; }

    /// <summary>
    ///     Gets the fully transparent samples as a minimum and a maximum per sample component (sample values for gray
    ///     and RGB images, palette indices for palette images), or <see langword="null"/> when no sample is
    ///     transparent.
    /// </summary>
    public int[]? TransparentRanges { get; init; }
}

/// <summary>
///     Reads the chunk structure of PNG files so that their compressed image data can be embedded in an image XObject
///     as it is, without decoding any pixel.
/// </summary>
/// <remarks>
///     <para>
///         PdfKit embeds images; it does not decode pixels. A PNG file stores its rows PNG-filtered and zlib-compressed
///         in its <c>IDAT</c> chunks, and PDF's <c>FlateDecode</c> filter with the PNG predictors
///         (<c>/Predictor 15</c>) decodes exactly that data, so the joined <c>IDAT</c> data of a gray, RGB, or palette
///         image that is not interlaced becomes the image stream unchanged. Images that would need their pixels
///         decoded are rejected with <see cref="PdfUnsupportedFeatureException"/>: an alpha channel
///         (<see cref="PdfErrorCodes.ImagePngAlpha"/>), Adam7 interlacing
///         (<see cref="PdfErrorCodes.ImagePngInterlaced"/>), and palette transparency that is not one range of fully
///         transparent entries (<see cref="PdfErrorCodes.ImagePngPaletteTransparency"/>). The message names the variant
///         and tells the caller to decode the image with an imaging library and pass the raw pixels to
///         <c>PdfImage.FromPixels</c>, which supports alpha.
///     </para>
///     <para>
///         The reader checks the container (ISO/IEC 15948): the signature; every chunk's length, type, and CRC-32; the
///         order and content of <c>IHDR</c>, <c>PLTE</c>, <c>tRNS</c>, <c>IDAT</c>, and <c>IEND</c>; and the two-byte
///         zlib header of the image data (RFC 1950). The compressed data itself is not inflated, so damage inside it
///         is not detected here; readers show such an image damaged. Ancillary chunks are skipped and their effects
///         (gamma, color profiles, and so on) are not applied; an unknown critical chunk is unsupported, because the
///         image cannot be shown correctly without it.
///     </para>
///     <para>
///         Malformed data is rejected with <see cref="PdfFormatException"/>, whose offset is the position of the
///         offending chunk in the PNG data. An image whose header implies more than 512 MiB of filtered image data is
///         rejected the same way, so that every image written can also be decoded within the library's own limit. The
///         class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class PngReader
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
    private const int GrayAlpha = 4;

    /// <summary>
    ///     The color type of RGB images with alpha.
    /// </summary>
    private const int RgbAlpha = 6;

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
    ///     The largest chunk data length and image dimension PNG allows (2^31 − 1).
    /// </summary>
    private const uint MaxChunkLength = int.MaxValue;

    /// <summary>
    ///     The largest number of palette entries.
    /// </summary>
    private const int MaxPaletteEntries = 256;

    /// <summary>
    ///     The palette alpha of a fully transparent entry.
    /// </summary>
    private const byte Transparent = 0;

    /// <summary>
    ///     The palette alpha of a fully opaque entry.
    /// </summary>
    private const byte Opaque = 255;

    /// <summary>
    ///     The advice every rejection of a PNG that needs its pixels decoded ends with.
    /// </summary>
    private const string DecodeAdvice =
        "PdfKit embeds PNG data but does not decode pixels: decode the image with an imaging library and create it " +
        "with PdfImage.FromPixels, which supports alpha.";

    /// <summary>
    ///     The CRC-32 lookup table of the PNG polynomial (reversed 0xEDB88320), one entry per byte value.
    /// </summary>
    private static readonly uint[] CrcTable = CreateCrcTable();

    /// <summary>
    ///     Gets the eight bytes every PNG file starts with.
    /// </summary>
    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    ///     Reads a PNG file for embedding without decoding.
    /// </summary>
    /// <param name="data">The complete PNG data, starting with the signature; only read.</param>
    /// <returns>The header values, the joined image data, the extended palette, and the transparent ranges.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data is malformed: wrong signature; truncated chunk; CRC mismatch; invalid chunk type;
    ///     <c>IHDR</c> missing, not first, repeated, or invalid; <c>PLTE</c> or <c>tRNS</c> invalid, repeated,
    ///     misplaced, or not allowed for the color type; palette missing for color type 3; <c>IDAT</c> missing or not
    ///     consecutive; <c>IEND</c> missing or not empty; image data without a valid zlib header; or a header that
    ///     implies more than 512 MiB of filtered image data. <see cref="PdfFormatException.Offset"/> is the position in
    ///     the PNG data.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the image has an alpha channel (color type 4 or 6), is Adam7-interlaced, has palette entries
    ///     that are partially transparent or fully transparent entries that do not form one range of indices, or has
    ///     an unknown critical chunk.
    /// </exception>
    public static PngInfo Read(ReadOnlySpan<byte> data)
    {
        if (!data.StartsWith(Signature))
        {
            throw new PdfFormatException("The data does not start with the PNG signature.", 0) { Code = PdfErrorCodes.FormatImageInvalid };
        }

        // Read and check every chunk, collecting the header, palette, transparency, and image data
        var chunks = ReadChunks(data);
        var header = chunks.Header!;

        // The image data is embedded as it is, so only its zlib header is checked; nothing is inflated
        var imageData = chunks.ImageData.WrittenSpan.ToArray();
        CheckZlibHeader(imageData, chunks.ImageDataOffset);

        return new PngInfo
        {
            Width = header.Width,
            Height = header.Height,
            ColorType = header.ColorType,
            BitDepth = header.BitDepth,
            Colors = header.Colors,
            ImageData = imageData,
            Palette = chunks.PaletteData is { } palette ? ExtendPalette(palette, header.BitDepth) : null,
            TransparentRanges = chunks.TransparentRanges,
        };
    }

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
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown for an image that needs its pixels decoded or an unknown critical chunk.
    /// </exception>
    private static ChunkSet ReadChunks(ReadOnlySpan<byte> data)
    {
        var chunks = new ChunkSet();
        var offset = Signature.Length;
        while (true)
        {
            // The length, type, data, and CRC must all lie within the data
            if (data.Length - offset < ChunkOverhead)
            {
                throw new PdfFormatException("The PNG data ends before the IEND chunk.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
            }

            var length = ReadUInt32(data[offset..]);
            if (length > MaxChunkLength || data.Length - offset - ChunkOverhead < length)
            {
                throw new PdfFormatException($"The PNG chunk length {length} runs past the end of the data.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
            }

            var typeAndData = data.Slice(offset + 4, 4 + (int)length);
            if (ComputeCrc(typeAndData) != ReadUInt32(data[(offset + 8 + (int)length)..]))
            {
                throw new PdfFormatException("A PNG chunk fails its CRC check.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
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
    ///     Checks the two-byte zlib header (RFC 1950) at the start of the joined image data.
    /// </summary>
    /// <remarks>
    ///     PNG requires a zlib stream with deflate compression, a window of at most 32 KiB, and no preset dictionary
    ///     (ISO/IEC 15948 §10.1); the header check value makes the first two bytes a multiple of 31. These checks cost
    ///     nothing and make sure readers receive a real zlib stream; the deflate data and its Adler-32 checksum are
    ///     not verified, because that would mean inflating the image.
    /// </remarks>
    /// <param name="imageData">The joined image data.</param>
    /// <param name="offset">The position of the first <c>IDAT</c> chunk, for error reports.</param>
    /// <exception cref="PdfFormatException">Thrown when the image data does not start with a valid zlib header.</exception>
    private static void CheckZlibHeader(ReadOnlySpan<byte> imageData, int offset)
    {
        if (!HasZlibHeader(imageData))
        {
            throw new PdfFormatException("The PNG image data does not start with a valid zlib header.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
        }
    }

    /// <summary>
    ///     Determines whether data starts with a valid two-byte zlib header as PNG requires it.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <returns>
    ///     <see langword="true"/> when the data has at least 2 bytes, deflate compression, a window of at most 32 KiB,
    ///     a correct header check value, and no preset dictionary.
    /// </returns>
    internal static bool HasZlibHeader(ReadOnlySpan<byte> data) =>
        data.Length >= 2 &&
        (data[0] & 0x0F) == 8 &&
        data[0] >> 4 <= 7 &&
        ((data[0] << 8) | data[1]) % 31 == 0 &&
        (data[1] & 0x20) == 0;

    /// <summary>
    ///     Extends a palette with black entries to one entry per index value the bit depth can express.
    /// </summary>
    /// <remarks>
    ///     A palette image may use an index beyond its palette, which only decoding the pixels would reveal; with an
    ///     entry for every index, each such pixel has a defined color (black, as common decoders show it).
    /// </remarks>
    /// <param name="palette">The <c>PLTE</c> data, RGB triples.</param>
    /// <param name="bitDepth">The bit depth of the palette indices: 1, 2, 4, or 8.</param>
    /// <returns>The palette with 2^<paramref name="bitDepth"/> entries.</returns>
    private static byte[] ExtendPalette(byte[] palette, int bitDepth)
    {
        var extended = new byte[(1 << bitDepth) * 3];
        palette.CopyTo(extended, 0);
        return extended;
    }

    /// <summary>
    ///     The values of the <c>IHDR</c> chunk of an image that can be embedded as it is.
    /// </summary>
    /// <param name="Width">The number of pixels per row.</param>
    /// <param name="Height">The number of rows.</param>
    /// <param name="ColorType">The PNG color type: 0, 2, or 3.</param>
    /// <param name="BitDepth">The PNG bit depth.</param>
    /// <param name="Colors">The number of samples per pixel.</param>
    private sealed record PngHeader(int Width, int Height, int ColorType, int BitDepth, int Colors);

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
        ///     Gets the palette of a palette image as read, or <see langword="null"/>.
        /// </summary>
        public byte[]? PaletteData { get; private set; }

        /// <summary>
        ///     Gets the transparent sample ranges derived from the <c>tRNS</c> chunk, or <see langword="null"/>.
        /// </summary>
        public int[]? TransparentRanges { get; private set; }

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
        ///     Gets or sets a value indicating whether a <c>tRNS</c> chunk has been read (also one that hides nothing).
        /// </summary>
        private bool HasTransparencyChunk { get; set; }

        /// <summary>
        ///     Accepts one chunk.
        /// </summary>
        /// <param name="type">The chunk type as a big-endian number.</param>
        /// <param name="data">The chunk data.</param>
        /// <param name="offset">The position of the chunk, for error reports.</param>
        /// <returns><see langword="true"/> when the chunk is <c>IEND</c>, which ends the file.</returns>
        /// <exception cref="PdfFormatException">Thrown when the chunk breaks a rule.</exception>
        /// <exception cref="PdfUnsupportedFeatureException">
        ///     Thrown for an image that needs its pixels decoded or an unknown critical chunk.
        /// </exception>
        public bool Accept(uint type, ReadOnlySpan<byte> data, int offset)
        {
            // IHDR must come first and only once
            CheckType(type, offset);
            var isHeader = type == HeaderChunk;
            if (Header is null && !isHeader)
            {
                throw new PdfFormatException("The PNG data does not start with an IHDR chunk.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
            }

            if (Header is not null && isHeader)
            {
                throw new PdfFormatException("The PNG data has a second IHDR chunk.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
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
                    AcceptEnd(data, offset);
                    return true;
                default:
                    // Bit 5 of the first type byte clear marks a critical chunk, which cannot be skipped safely
                    if ((type & 0x20000000) == 0)
                    {
                        throw new PdfUnsupportedFeatureException(
                            $"The PNG critical chunk '{FormatType(type)}' is not supported.")
                        {
                            Code = PdfErrorCodes.ImageUnsupported,
                        };
                    }

                    return false;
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
                    throw new PdfFormatException("A PNG chunk type is not four ASCII letters.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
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
        ///     Reads and checks the <c>IHDR</c> chunk, rejecting at once the images that would need their pixels decoded.
        /// </summary>
        /// <param name="data">The chunk data.</param>
        /// <param name="offset">The position of the chunk, for error reports.</param>
        /// <returns>The header values of an image that can be embedded as it is.</returns>
        /// <exception cref="PdfFormatException">
        ///     Thrown when the chunk length is wrong, a dimension is zero or above 2^31 − 1, the color type and bit depth
        ///     are not a valid combination, or the compression, filter, or interlace method is not defined.
        /// </exception>
        /// <exception cref="PdfUnsupportedFeatureException">
        ///     Thrown when the image has an alpha channel or is Adam7-interlaced.
        /// </exception>
        private static PngHeader ReadHeader(ReadOnlySpan<byte> data, int offset)
        {
            if (data.Length != HeaderLength)
            {
                throw new PdfFormatException($"The PNG IHDR chunk has {data.Length} bytes instead of 13.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
            }

            var width = ReadUInt32(data);
            var height = ReadUInt32(data[4..]);
            if (width is 0 or > MaxChunkLength || height is 0 or > MaxChunkLength)
            {
                throw new PdfFormatException($"The PNG image size {width} × {height} is not valid.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
            }

            int bitDepth = data[8];
            int colorType = data[9];
            var channels = GetChannels(colorType, bitDepth);
            if (channels == 0)
            {
                throw new PdfFormatException(
                    $"The PNG color type {colorType} with bit depth {bitDepth} is not a valid combination.", offset)
                { Code = PdfErrorCodes.FormatImageInvalid };
            }

            if (data[10] != 0 || data[11] != 0 || data[12] > 1)
            {
                throw new PdfFormatException(
                    "The PNG compression, filter, or interlace method is not defined.", offset)
                { Code = PdfErrorCodes.FormatImageInvalid };
            }

            // A PDF image has no interleaved alpha and no interlacing, so these need the pixels rearranged
            if (colorType is GrayAlpha or RgbAlpha)
            {
                var kind = colorType == GrayAlpha ? "gray with alpha" : "RGB with alpha";
                throw new PdfUnsupportedFeatureException(
                    $"The PNG image has an alpha channel (color type {colorType}, {kind}), which PdfImage.FromPng " +
                    $"does not support. {DecodeAdvice}")
                {
                    Code = PdfErrorCodes.ImagePngAlpha,
                    Feature = "PNG alpha channel",
                };
            }

            if (data[12] == 1)
            {
                throw new PdfUnsupportedFeatureException(
                    $"The PNG image is Adam7-interlaced, which PdfImage.FromPng does not support. {DecodeAdvice}")
                {
                    Code = PdfErrorCodes.ImagePngInterlaced,
                    Feature = "PNG Adam7 interlacing",
                };
            }

            return new PngHeader((int)width, (int)height, colorType, bitDepth, channels);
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
        ///     Computes the size of the filtered image data the header implies: one filter byte plus the packed samples
        ///     of each row.
        /// </summary>
        /// <param name="header">The header values.</param>
        /// <returns>The size in bytes, in 128-bit arithmetic so that no header can overflow it.</returns>
        private static Int128 GetFilteredSize(PngHeader header) =>
            (Int128)header.Height * (1 + ((((Int128)header.Width * header.Colors * header.BitDepth) + 7) / 8));

        /// <summary>
        ///     Converts the transparent key color of a gray or RGB image into sample ranges.
        /// </summary>
        /// <param name="key">The <c>tRNS</c> data: one 16-bit value per sample component.</param>
        /// <param name="bitDepth">The bit depth of the samples.</param>
        /// <returns>
        ///     The key as minimum and maximum of each component, or <see langword="null"/> when a component lies
        ///     beyond the bit depth, so that the key matches no pixel.
        /// </returns>
        private static int[]? GetKeyRanges(ReadOnlySpan<byte> key, int bitDepth)
        {
            var maximum = (1 << bitDepth) - 1;
            var ranges = new int[key.Length];
            for (var i = 0; i < key.Length; i += 2)
            {
                var value = (key[i] << 8) | key[i + 1];
                if (value > maximum)
                {
                    return null;
                }

                ranges[i] = value;
                ranges[i + 1] = value;
            }

            return ranges;
        }

        /// <summary>
        ///     Converts the palette alpha of a palette image into one range of transparent indices.
        /// </summary>
        /// <remarks>
        ///     A color key mask on an indexed image compares the palette indices (ISO 32000-2 §8.9.6.4) and holds one
        ///     range, so palette alpha can be expressed without decoding pixels only when every entry is fully opaque
        ///     or fully transparent and the transparent entries are consecutive. Entries beyond the chunk are opaque.
        /// </remarks>
        /// <param name="alpha">The <c>tRNS</c> data: the alpha of each leading palette entry.</param>
        /// <returns>
        ///     The first and last transparent index, or <see langword="null"/> when no entry is transparent.
        /// </returns>
        /// <exception cref="PdfUnsupportedFeatureException">
        ///     Thrown when an entry is partially transparent or the transparent entries are not consecutive.
        /// </exception>
        private static int[]? GetPaletteRanges(ReadOnlySpan<byte> alpha)
        {
            if (alpha.IndexOfAnyExcept(Transparent, Opaque) >= 0)
            {
                throw new PdfUnsupportedFeatureException(
                    "The PNG palette has partially transparent entries (alpha 1 to 254), which PdfImage.FromPng " +
                    $"does not support: only fully transparent (0) and fully opaque (255) entries are supported. {DecodeAdvice}")
                {
                    Code = PdfErrorCodes.ImagePngPaletteTransparency,
                    Feature = "PNG palette transparency",
                };
            }

            var first = alpha.IndexOf(Transparent);
            if (first < 0)
            {
                return null;
            }

            var last = alpha.LastIndexOf(Transparent);
            if (alpha[first..last].Contains(Opaque))
            {
                throw new PdfUnsupportedFeatureException(
                    "The fully transparent PNG palette entries are not one consecutive range of indices, which " +
                    $"PdfImage.FromPng cannot express as a color key mask. {DecodeAdvice}")
                {
                    Code = PdfErrorCodes.ImagePngPaletteTransparency,
                    Feature = "PNG palette transparency",
                };
            }

            return [first, last];
        }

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
            if (HasPaletteChunk || HasImageData || HasTransparencyChunk)
            {
                throw new PdfFormatException("The PNG PLTE chunk is repeated or out of order.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
            }

            var header = Header!;
            if (header.ColorType == Gray)
            {
                throw new PdfFormatException("A gray PNG image has a PLTE chunk.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
            }

            var entries = data.Length / 3;
            if (data.Length == 0 || data.Length % 3 != 0 || entries > MaxPaletteEntries ||
                (header.ColorType == Palette && entries > 1 << header.BitDepth))
            {
                throw new PdfFormatException($"The PNG PLTE chunk length {data.Length} is not valid.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
            }

            // RGB images may carry a suggested palette, which is not needed for their samples
            HasPaletteChunk = true;
            if (header.ColorType == Palette)
            {
                PaletteData = data.ToArray();
            }
        }

        /// <summary>
        ///     Accepts a <c>tRNS</c> chunk and converts it into transparent sample ranges.
        /// </summary>
        /// <param name="data">The chunk data.</param>
        /// <param name="offset">The position of the chunk, for error reports.</param>
        /// <exception cref="PdfFormatException">
        ///     Thrown when the transparency follows the image data, is repeated, precedes the palette of a palette
        ///     image, or has the wrong length for its color type.
        /// </exception>
        /// <exception cref="PdfUnsupportedFeatureException">
        ///     Thrown when palette entries are partially transparent or the transparent entries are not consecutive.
        /// </exception>
        private void AcceptTransparency(ReadOnlySpan<byte> data, int offset)
        {
            if (HasTransparencyChunk || HasImageData)
            {
                throw new PdfFormatException("The PNG tRNS chunk is repeated or out of order.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
            }

            var header = Header!;
            var valid = header.ColorType switch
            {
                Gray => data.Length == 2,
                Rgb => data.Length == 6,
                _ => PaletteData is not null && data.Length <= PaletteData.Length / 3,
            };

            if (!valid)
            {
                throw new PdfFormatException(
                    $"The PNG tRNS chunk of {data.Length} bytes is not valid for color type {header.ColorType}.",
                    offset)
                {
                    Code = PdfErrorCodes.FormatImageInvalid,
                };
            }

            // The palette is known by now, so palette alpha that needs decoding is reported here
            HasTransparencyChunk = true;
            TransparentRanges = header.ColorType == Palette
                ? GetPaletteRanges(data)
                : GetKeyRanges(data, header.BitDepth);
        }

        /// <summary>
        ///     Accepts an <c>IDAT</c> chunk.
        /// </summary>
        /// <param name="data">The chunk data.</param>
        /// <param name="offset">The position of the chunk, for error reports.</param>
        /// <exception cref="PdfFormatException">
        ///     Thrown when the image data is not consecutive, the header implies more than the size limit, or a
        ///     palette image has no palette.
        /// </exception>
        private void AcceptImageData(ReadOnlySpan<byte> data, int offset)
        {
            if (ImageDataEnded)
            {
                throw new PdfFormatException("The PNG IDAT chunks are not consecutive.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
            }

            if (Header!.ColorType == Palette && PaletteData is null)
            {
                throw new PdfFormatException("A PNG palette image has no PLTE chunk before its image data.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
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
                        offset)
                    {
                        Code = PdfErrorCodes.LimitDecodedSize,
                    };
                }
            }

            HasImageData = true;
            ImageData.Write(data);
        }

        /// <summary>
        ///     Accepts the <c>IEND</c> chunk.
        /// </summary>
        /// <param name="data">The chunk data.</param>
        /// <param name="offset">The position of the chunk, for error reports.</param>
        /// <exception cref="PdfFormatException">
        ///     Thrown when no <c>IDAT</c> chunk came before or the chunk is not empty, as ISO/IEC 15948 requires.
        /// </exception>
        private void AcceptEnd(ReadOnlySpan<byte> data, int offset)
        {
            if (!HasImageData)
            {
                throw new PdfFormatException("The PNG data has no IDAT chunk.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
            }

            if (!data.IsEmpty)
            {
                throw new PdfFormatException("The PNG IEND chunk is not empty.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
            }
        }
    }
}
