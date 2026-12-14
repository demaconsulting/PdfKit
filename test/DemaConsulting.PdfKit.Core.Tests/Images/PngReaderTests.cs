using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Images;

namespace DemaConsulting.PdfKit.Core.Tests.Images;

/// <summary>
///     Unit tests for the <see cref="PngReader"/> class.
/// </summary>
/// <remarks>
///     The inputs are PNG files from the independent <see cref="TestPngWriter"/>, whose image data is extracted with
///     the writer's own chunk walk, so the data the reader returns is compared byte for byte with the data written.
///     Malformed files are built chunk by chunk. The reader has no dependencies to mock; it decodes nothing.
/// </remarks>
public class PngReaderTests
{
    /// <summary>
    ///     Every color type and bit depth that can be embedded without decoding: gray at 1, 2, 4, 8, and 16 bits, RGB
    ///     at 8 and 16 bits, and palette at 1, 2, 4, and 8 bits.
    /// </summary>
    public static TheoryData<int, int> EmbeddableColorTypesAndDepths =>
        new()
        {
            { 0, 1 }, { 0, 2 }, { 0, 4 }, { 0, 8 }, { 0, 16 }, { 2, 8 }, { 2, 16 }, { 3, 1 }, { 3, 2 }, { 3, 4 }, { 3, 8 },
        };

    /// <summary>
    ///     Proves that every embeddable color type and bit depth returns its header values, its sample count per
    ///     pixel, and the image data exactly as written.
    /// </summary>
    /// <param name="colorType">The PNG color type.</param>
    /// <param name="bitDepth">The PNG bit depth.</param>
    [Theory]
    [MemberData(nameof(EmbeddableColorTypesAndDepths))]
    public void PngReader_Read_EmbeddableColorTypeAndDepth_ReturnsHeaderAndImageData(int colorType, int bitDepth)
    {
        // Arrange: a 13 × 11 image (odd sizes leave row padding) with a full palette for type 3
        var channels = TestPngWriter.GetChannels(colorType);
        var palette = colorType == 3 ? CreatePalette(1 << bitDepth) : null;
        var data = TestPngWriter.Write(
            13, 11, colorType, bitDepth, TestPngWriter.CreatePattern(13, 11, channels, bitDepth), palette: palette);

        // Act: read the file
        var info = PngReader.Read(data);

        // Assert: the header values, the unchanged image data, and the palette of type 3 only
        Assert.Equal(13, info.Width);
        Assert.Equal(11, info.Height);
        Assert.Equal(colorType, info.ColorType);
        Assert.Equal(bitDepth, info.BitDepth);
        Assert.Equal(channels, info.Colors);
        Assert.Equal(TestPngWriter.ReadImageData(data), info.ImageData);
        Assert.Equal(palette, info.Palette);
        Assert.Null(info.TransparentRanges);
    }

    /// <summary>
    ///     Proves that image data split over several IDAT chunks is joined in file order, unchanged.
    /// </summary>
    [Fact]
    public void PngReader_Read_SeveralImageDataChunks_JoinsThemUnchanged()
    {
        // Arrange: an RGB image with its data in three chunks
        var data = TestPngWriter.Write(20, 20, 2, 8, TestPngWriter.CreatePattern(20, 20, 3, 8), imageDataChunks: 3);
        var compressed = TestEncoders.ZlibCompress(
            TestPngWriter.Filter(20, 20, 2, 8, TestPngWriter.CreatePattern(20, 20, 3, 8), false));

        // Act: read the file
        var info = PngReader.Read(data);

        // Assert: the joined data is the zlib stream that was split
        Assert.Equal(compressed, info.ImageData);
    }

    /// <summary>
    ///     Proves that PNGs whose pixels would have to be decoded are rejected as unsupported with the code of their
    ///     variant, a message that names the variant and points to <c>PdfImage.FromPixels</c>, and no consumer's name.
    /// </summary>
    /// <param name="name">The name of the case.</param>
    /// <param name="code">The expected error code.</param>
    /// <param name="variant">The text naming the variant that the message must contain.</param>
    [Theory]
    [InlineData("gray with alpha, 8 bits", "image.png-alpha", "color type 4")]
    [InlineData("gray with alpha, 16 bits", "image.png-alpha", "gray with alpha")]
    [InlineData("RGB with alpha, 8 bits", "image.png-alpha", "color type 6")]
    [InlineData("RGB with alpha, 16 bits", "image.png-alpha", "RGB with alpha")]
    [InlineData("interlaced gray", "image.png-interlaced", "Adam7-interlaced")]
    [InlineData("interlaced RGB", "image.png-interlaced", "Adam7-interlaced")]
    [InlineData("interlaced palette", "image.png-interlaced", "Adam7-interlaced")]
    [InlineData("partially transparent palette entry", "image.png-palette-transparency", "partially transparent")]
    [InlineData("transparent palette entries in two ranges", "image.png-palette-transparency", "consecutive range")]
    public void PngReader_Read_PixelDecodingRequired_ThrowsPdfUnsupportedFeatureException(string name, string code, string variant)
    {
        // Arrange: the PNG of the case
        var data = name switch
        {
            "gray with alpha, 8 bits" => TestPngWriter.Write(3, 2, 4, 8, TestPngWriter.CreatePattern(3, 2, 2, 8)),
            "gray with alpha, 16 bits" => TestPngWriter.Write(3, 2, 4, 16, TestPngWriter.CreatePattern(3, 2, 2, 16)),
            "RGB with alpha, 8 bits" => TestPngWriter.Write(3, 2, 6, 8, TestPngWriter.CreatePattern(3, 2, 4, 8)),
            "RGB with alpha, 16 bits" => TestPngWriter.Write(3, 2, 6, 16, TestPngWriter.CreatePattern(3, 2, 4, 16)),
            "interlaced gray" => TestPngWriter.Write(9, 9, 0, 4, TestPngWriter.CreatePattern(9, 9, 1, 4), interlaced: true),
            "interlaced RGB" => TestPngWriter.Write(9, 9, 2, 8, TestPngWriter.CreatePattern(9, 9, 3, 8), interlaced: true),
            "interlaced palette" => TestPngWriter.Write(
                9, 9, 3, 2, TestPngWriter.CreatePattern(9, 9, 1, 2), interlaced: true, palette: CreatePalette(4)),
            "partially transparent palette entry" => TestPngWriter.Write(
                3, 2, 3, 8, new byte[6], palette: CreatePalette(3), transparency: [0, 128]),
            _ => TestPngWriter.Write(3, 2, 3, 8, new byte[6], palette: CreatePalette(4), transparency: [0, 255, 0]),
        };

        // Act / Assert: unsupported with the variant's code, naming the variant and the remedy
        var exception = Assert.Throws<PdfUnsupportedFeatureException>(() => PngReader.Read(data));
        Assert.Equal(code, exception.Code);
        Assert.Contains(variant, exception.Message, StringComparison.Ordinal);
        Assert.Contains("FromPixels", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("CanvasNet", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the transparent key color of gray and RGB images, up to 16 bits, becomes one range per
    ///     component.
    /// </summary>
    /// <param name="colorType">The color type: 0 gray or 2 RGB.</param>
    /// <param name="bitDepth">The bit depth.</param>
    /// <param name="key">The tRNS data.</param>
    /// <param name="ranges">The expected ranges.</param>
    [Theory]
    [InlineData(0, 1, new byte[] { 0, 1 }, new[] { 1, 1 })]
    [InlineData(0, 16, new byte[] { 0xFF, 0xFE }, new[] { 65534, 65534 })]
    [InlineData(2, 8, new byte[] { 0, 1, 0, 2, 0, 3 }, new[] { 1, 1, 2, 2, 3, 3 })]
    [InlineData(2, 16, new byte[] { 1, 0, 2, 0, 3, 0 }, new[] { 256, 256, 512, 512, 768, 768 })]
    public void PngReader_Read_KeyColor_ReturnsKeyRanges(int colorType, int bitDepth, byte[] key, int[] ranges)
    {
        // Arrange: an image with a key color
        var channels = TestPngWriter.GetChannels(colorType);
        var data = TestPngWriter.Write(
            4, 4, colorType, bitDepth, TestPngWriter.CreatePattern(4, 4, channels, bitDepth), transparency: key);

        // Act: read the file
        var info = PngReader.Read(data);

        // Assert: the key as minimum and maximum of each component
        Assert.Equal(ranges, info.TransparentRanges);
    }

    /// <summary>
    ///     Proves that a key color beyond the bit depth, which matches no pixel, gives no ranges.
    /// </summary>
    [Fact]
    public void PngReader_Read_KeyBeyondBitDepth_ReturnsNoRanges()
    {
        // Arrange: a 4-bit gray image whose key is 16
        var data = TestPngWriter.Write(3, 3, 0, 4, TestPngWriter.CreatePattern(3, 3, 1, 4), transparency: [0, 16]);

        // Act: read the file
        var info = PngReader.Read(data);

        // Assert: nothing is transparent
        Assert.Null(info.TransparentRanges);
    }

    /// <summary>
    ///     Proves that fully transparent palette entries forming one range of indices become that index range.
    /// </summary>
    [Fact]
    public void PngReader_Read_TransparentPaletteRange_ReturnsIndexRange()
    {
        // Arrange: a 4-bit palette image whose entries 1 to 3 are transparent and 0 and 4 opaque
        var data = TestPngWriter.Write(
            4, 2, 3, 4, TestPngWriter.CreateSamples(4, 2, 1, 4, (x, _, _) => x),
            palette: CreatePalette(6), transparency: [255, 0, 0, 0, 255]);

        // Act: read the file
        var info = PngReader.Read(data);

        // Assert: the index range 1 to 3
        int[] expectedRanges = [1, 3];
        Assert.Equal(expectedRanges, info.TransparentRanges);
    }

    /// <summary>
    ///     Proves that palette transparency in which every entry is fully opaque gives no ranges.
    /// </summary>
    [Fact]
    public void PngReader_Read_OpaquePaletteTransparency_ReturnsNoRanges()
    {
        // Arrange: a palette image whose transparency chunk makes both entries opaque
        var data = TestPngWriter.Write(
            2, 2, 3, 8, [0, 1, 1, 0], palette: CreatePalette(2), transparency: [255, 255]);

        // Act: read the file
        var info = PngReader.Read(data);

        // Assert: nothing is transparent
        Assert.Null(info.TransparentRanges);
    }

    /// <summary>
    ///     Proves that a palette shorter than the bit depth can index is extended with black entries.
    /// </summary>
    [Fact]
    public void PngReader_Read_ShortPalette_ExtendedWithBlack()
    {
        // Arrange: a 4-bit palette image with three entries
        var palette = CreatePalette(3);
        var data = TestPngWriter.Write(
            3, 1, 3, 4, TestPngWriter.CreateSamples(3, 1, 1, 4, (x, _, _) => x), palette: palette);

        // Act: read the file
        var info = PngReader.Read(data);

        // Assert: sixteen entries, the first three as written and the rest black
        byte[] expected = [.. palette, .. new byte[13 * 3]];
        Assert.Equal(expected, info.Palette);
    }

    /// <summary>
    ///     Proves that ancillary chunks, a suggested palette of an RGB image, and data after IEND are ignored.
    /// </summary>
    [Fact]
    public void PngReader_Read_AncillaryChunksAndSuggestedPalette_Ignored()
    {
        // Arrange: gAMA and tEXt chunks, a suggested palette, and trailing bytes after IEND
        var imageData = TestPngWriter.ImageData(TestPngWriter.Filter(3, 3, 2, 8, TestPngWriter.CreatePattern(3, 3, 3, 8), false));
        var data = TestPngWriter.Assemble(
            TestPngWriter.Chunk("IHDR", TestPngWriter.Header(3, 3, 2, 8)),
            TestPngWriter.Chunk("gAMA", [0, 0, 0xB1, 0x8F]),
            TestPngWriter.Chunk("PLTE", CreatePalette(2)),
            imageData,
            TestPngWriter.Chunk("tEXt", "Comment\0x"u8.ToArray()),
            TestPngWriter.Chunk("IEND", []),
            [1, 2, 3]);

        // Act: read the file
        var info = PngReader.Read(data);

        // Assert: the image data is returned and no palette is reported for the RGB image
        Assert.Equal(imageData[8..^4], info.ImageData);
        Assert.Null(info.Palette);
    }

    /// <summary>
    ///     Proves that an unknown critical chunk is reported as unsupported.
    /// </summary>
    [Fact]
    public void PngReader_Read_UnknownCriticalChunk_ThrowsPdfUnsupportedFeatureException()
    {
        // Arrange: a file with a critical chunk the reader does not know
        var data = TestPngWriter.Assemble(
            TestPngWriter.Chunk("IHDR", TestPngWriter.Header(2, 2, 0, 8)),
            TestPngWriter.Chunk("ZZZZ", [1]),
            TestPngWriter.ImageData(TestPngWriter.Filter(2, 2, 0, 8, TestPngWriter.CreatePattern(2, 2, 1, 8), false)),
            TestPngWriter.Chunk("IEND", []));

        // Act / Assert: the chunk is named as unsupported, with the general unsupported-image code
        var exception = Assert.Throws<PdfUnsupportedFeatureException>(() => PngReader.Read(data));
        Assert.Contains("ZZZZ", exception.Message, StringComparison.Ordinal);
        Assert.Equal(PdfErrorCodes.ImageUnsupported, exception.Code);
    }

    /// <summary>
    ///     Proves that a chunk whose CRC does not match is reported at the chunk's position.
    /// </summary>
    [Fact]
    public void PngReader_Read_CorruptCrc_ThrowsPdfFormatExceptionAtChunk()
    {
        // Arrange: flip one bit of the image data, inside the IDAT chunk that follows the 25-byte IHDR chunk
        var data = TestPngWriter.Write(4, 4, 0, 8, TestPngWriter.CreatePattern(4, 4, 1, 8));
        data[8 + 25 + 9] ^= 0x01;

        // Act / Assert: the CRC failure is reported at the IDAT chunk
        var exception = Assert.Throws<PdfFormatException>(() => PngReader.Read(data));
        Assert.Equal(8 + 25, exception.Offset);
        Assert.Contains("CRC", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that image data without a valid zlib header is rejected at the first IDAT chunk.
    /// </summary>
    /// <param name="name">The name of the defect.</param>
    [Theory]
    [InlineData("compression method 9")]
    [InlineData("window above 32 KiB")]
    [InlineData("wrong check value")]
    [InlineData("preset dictionary")]
    [InlineData("one byte")]
    public void PngReader_Read_InvalidZlibHeader_ThrowsPdfFormatException(string name)
    {
        // Arrange: a gray image whose image data starts with the damaged header
        byte[] imageData = name switch
        {
            "compression method 9" => [.. ZlibHeader(0x79, 0), 1, 2, 3],
            "window above 32 KiB" => [.. ZlibHeader(0x88, 0), 1, 2, 3],
            "wrong check value" => [0x78, 0x9D, 1, 2, 3],
            "preset dictionary" => [.. ZlibHeader(0x78, 0x20), 0, 0, 0, 1, 2, 3],
            _ => [0x78],
        };
        var data = TestPngWriter.Assemble(
            TestPngWriter.Chunk("IHDR", TestPngWriter.Header(2, 2, 0, 8)),
            TestPngWriter.Chunk("IDAT", imageData),
            TestPngWriter.Chunk("IEND", []));

        // Act / Assert: the header is rejected at the IDAT chunk
        var exception = Assert.Throws<PdfFormatException>(() => PngReader.Read(data));
        Assert.Equal(8 + 25, exception.Offset);
        Assert.Contains("zlib", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an image whose header implies more than the supported size of image data is rejected.
    /// </summary>
    [Fact]
    public void PngReader_Read_OversizedImage_ThrowsPdfFormatException()
    {
        // Arrange: a 100000 × 100000 16-bit RGB header (60 GB of filtered data) with a tiny image data chunk
        var data = TestPngWriter.Assemble(
            TestPngWriter.Chunk("IHDR", TestPngWriter.Header(100_000, 100_000, 2, 16)),
            TestPngWriter.ImageData([0, 0, 0]),
            TestPngWriter.Chunk("IEND", []));

        // Act / Assert: the size limit is reported
        var exception = Assert.Throws<PdfFormatException>(() => PngReader.Read(data));
        Assert.Contains("exceeds", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that malformed PNG data is reported as <see cref="PdfFormatException"/>.
    /// </summary>
    /// <param name="name">The name of the defect.</param>
    [Theory]
    [InlineData("bad signature")]
    [InlineData("truncated chunk")]
    [InlineData("chunk length past end")]
    [InlineData("no IEND")]
    [InlineData("IHDR not first")]
    [InlineData("second IHDR")]
    [InlineData("IHDR length")]
    [InlineData("zero width")]
    [InlineData("width above 2^31")]
    [InlineData("invalid color type and depth")]
    [InlineData("undefined compression")]
    [InlineData("undefined interlace")]
    [InlineData("chunk type not letters")]
    [InlineData("PLTE in gray image")]
    [InlineData("PLTE length")]
    [InlineData("PLTE too long for depth")]
    [InlineData("PLTE repeated")]
    [InlineData("PLTE after IDAT")]
    [InlineData("palette image without PLTE")]
    [InlineData("tRNS length")]
    [InlineData("tRNS longer than palette")]
    [InlineData("tRNS repeated")]
    [InlineData("tRNS before PLTE")]
    [InlineData("tRNS after IDAT")]
    [InlineData("IDAT not consecutive")]
    [InlineData("no IDAT")]
    [InlineData("IEND not empty")]
    public void PngReader_Read_MalformedData_ThrowsPdfFormatException(string name)
    {
        // Arrange: the damaged data, and the position of the chunk at fault
        var (data, offset) = CreateMalformed(name);

        // Act / Assert: the defect is reported at the offending chunk
        var exception = Assert.Throws<PdfFormatException>(() => PngReader.Read(data));
        Assert.Equal(offset, exception.Offset);
    }

    /// <summary>
    ///     Proves that the CRC-32 matches the PNG value of the empty IEND chunk.
    /// </summary>
    [Fact]
    public void PngReader_ComputeCrc_EndChunk_MatchesKnownValue()
    {
        // Act: compute the CRC of the type of the IEND chunk
        var crc = PngReader.ComputeCrc("IEND"u8);

        // Assert: the value every PNG file ends with
        Assert.Equal(0xAE426082u, crc);
    }

    /// <summary>
    ///     Creates a palette of distinct RGB entries.
    /// </summary>
    /// <param name="entries">The number of entries.</param>
    /// <returns>The palette data.</returns>
    private static byte[] CreatePalette(int entries) =>
        [.. Enumerable.Range(0, entries).SelectMany(i => new[] { (byte)(i + 1), (byte)(255 - i), (byte)(i * 3) })];

    /// <summary>
    ///     Creates a two-byte zlib header with a correct check value.
    /// </summary>
    /// <param name="cmf">The compression method and window byte.</param>
    /// <param name="flags">The flag bits other than the check value (0x20 sets the preset dictionary flag).</param>
    /// <returns>The two header bytes.</returns>
    private static byte[] ZlibHeader(int cmf, int flags)
    {
        var remainder = ((cmf << 8) | flags) % 31;
        return [(byte)cmf, (byte)(flags + (remainder == 0 ? 0 : 31 - remainder))];
    }

    /// <summary>
    ///     Creates PNG data with one named defect.
    /// </summary>
    /// <param name="name">The name of the defect.</param>
    /// <returns>The damaged data and the position of the chunk the reader must report.</returns>
    private static (byte[] Data, long Offset) CreateMalformed(string name)
    {
        // A valid 4 × 2 8-bit gray image and the chunks it is made of
        var filtered = TestPngWriter.Filter(4, 2, 0, 8, TestPngWriter.CreatePattern(4, 2, 1, 8), false);
        var header = TestPngWriter.Chunk("IHDR", TestPngWriter.Header(4, 2, 0, 8));
        var imageData = TestPngWriter.ImageData(filtered);
        var end = TestPngWriter.Chunk("IEND", []);
        var valid = TestPngWriter.Assemble(header, imageData, end);

        // A valid 2-bit palette image with a three-entry palette
        var paletteHeader = TestPngWriter.Chunk("IHDR", TestPngWriter.Header(4, 2, 3, 2));
        var palette = TestPngWriter.Chunk("PLTE", CreatePalette(3));
        var paletteData = TestPngWriter.ImageData(
            TestPngWriter.Filter(4, 2, 3, 2, TestPngWriter.CreateSamples(4, 2, 1, 2, (x, _, _) => x % 3), false));
        var transparency = TestPngWriter.Chunk("tRNS", [0]);

        // The position of a chunk: after the 8-byte signature and the chunks before it
        static long After(params byte[][] chunks) => 8 + chunks.Sum(chunk => (long)chunk.Length);

        return name switch
        {
            "bad signature" => ([0x89, (byte)'P', (byte)'N', (byte)'X', .. valid[4..]], 0),
            "truncated chunk" => (valid[..(valid.Length - 20)], After(header)),
            "chunk length past end" => ([.. valid[..8], 0x7F, 0, 0, 0, .. valid[12..]], 8),
            "no IEND" => (TestPngWriter.Assemble(header, imageData), After(header, imageData)),
            "IHDR not first" => (TestPngWriter.Assemble(TestPngWriter.Chunk("gAMA", [0, 0, 0, 1]), header, imageData, end), 8),
            "second IHDR" => (TestPngWriter.Assemble(header, header, imageData, end), After(header)),
            "IHDR length" => (TestPngWriter.Assemble(TestPngWriter.Chunk("IHDR", [.. TestPngWriter.Header(4, 2, 0, 8), 0]), imageData, end), 8),
            "zero width" => (TestPngWriter.Assemble(TestPngWriter.Chunk("IHDR", TestPngWriter.Header(0, 2, 0, 8)), imageData, end), 8),
            "width above 2^31" => (TestPngWriter.Assemble(TestPngWriter.Chunk("IHDR", TestPngWriter.Header(0x80000000L, 2, 0, 8)), imageData, end), 8),
            "invalid color type and depth" => (TestPngWriter.Assemble(TestPngWriter.Chunk("IHDR", TestPngWriter.Header(4, 2, 2, 4)), imageData, end), 8),
            "undefined compression" => (TestPngWriter.Assemble(TestPngWriter.Chunk("IHDR", TestPngWriter.Header(4, 2, 0, 8, compression: 1)), imageData, end), 8),
            "undefined interlace" => (TestPngWriter.Assemble(TestPngWriter.Chunk("IHDR", TestPngWriter.Header(4, 2, 0, 8, 2)), imageData, end), 8),
            "chunk type not letters" => (TestPngWriter.Assemble(header, TestPngWriter.Chunk("a1b2", []), imageData, end), After(header)),
            "PLTE in gray image" => (TestPngWriter.Assemble(header, TestPngWriter.Chunk("PLTE", CreatePalette(2)), imageData, end), After(header)),
            "PLTE length" => (TestPngWriter.Assemble(paletteHeader, TestPngWriter.Chunk("PLTE", [1, 2, 3, 4]), paletteData, end), After(paletteHeader)),
            "PLTE too long for depth" => (TestPngWriter.Assemble(paletteHeader, TestPngWriter.Chunk("PLTE", CreatePalette(5)), paletteData, end), After(paletteHeader)),
            "PLTE repeated" => (TestPngWriter.Assemble(paletteHeader, palette, palette, paletteData, end), After(paletteHeader, palette)),
            "PLTE after IDAT" => (TestPngWriter.Assemble(paletteHeader, palette, paletteData, palette, end), After(paletteHeader, palette, paletteData)),
            "palette image without PLTE" => (TestPngWriter.Assemble(paletteHeader, paletteData, end), After(paletteHeader)),
            "tRNS length" => (TestPngWriter.Assemble(header, TestPngWriter.Chunk("tRNS", [0, 0, 0]), imageData, end), After(header)),
            "tRNS longer than palette" => (TestPngWriter.Assemble(paletteHeader, palette, TestPngWriter.Chunk("tRNS", [0, 255, 255, 255]), paletteData, end), After(paletteHeader, palette)),
            "tRNS repeated" => (TestPngWriter.Assemble(paletteHeader, palette, transparency, transparency, paletteData, end), After(paletteHeader, palette, transparency)),
            "tRNS before PLTE" => (TestPngWriter.Assemble(paletteHeader, transparency, palette, paletteData, end), After(paletteHeader)),
            "tRNS after IDAT" => (TestPngWriter.Assemble(header, imageData, TestPngWriter.Chunk("tRNS", [0, 0]), end), After(header, imageData)),
            "IDAT not consecutive" => (TestPngWriter.Assemble(header, imageData, TestPngWriter.Chunk("tEXt", [0x41]), imageData, end), After(header, imageData, TestPngWriter.Chunk("tEXt", [0x41]))),
            "IEND not empty" => (TestPngWriter.Assemble(header, imageData, TestPngWriter.Chunk("IEND", [0])), After(header, imageData)),
            _ => (TestPngWriter.Assemble(header, end), After(header)),
        };
    }
}
