using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Images;

namespace DemaConsulting.PdfKit.Core.Tests.Images;

/// <summary>
///     Unit tests for the <see cref="PngDecoder"/> class.
/// </summary>
/// <remarks>
///     The inputs are PNG files from the independent <see cref="TestPngWriter"/>, whose samples are known, so the
///     decoded samples are compared byte for byte. The decoder's dependencies on the Flate decoder and the PNG
///     predictor code are documented and used as they are; nothing is mocked.
/// </remarks>
public class PngDecoderTests
{
    /// <summary>
    ///     Every valid combination of color type and bit depth, each interlaced and not.
    /// </summary>
    public static TheoryData<int, int, bool> ColorTypesAndDepths
    {
        get
        {
            var data = new TheoryData<int, int, bool>();
            foreach (var (colorType, depths) in new (int, int[])[]
                     {
                         (0, [1, 2, 4, 8, 16]), (2, [8, 16]), (3, [1, 2, 4, 8]), (4, [8, 16]), (6, [8, 16]),
                     })
            {
                foreach (var depth in depths)
                {
                    data.Add(colorType, depth, false);
                    data.Add(colorType, depth, true);
                }
            }

            return data;
        }
    }

    /// <summary>
    ///     Proves that every color type and bit depth, interlaced or not, decodes to the samples that were written.
    /// </summary>
    /// <param name="colorType">The PNG color type.</param>
    /// <param name="bitDepth">The PNG bit depth.</param>
    /// <param name="interlaced">Whether the file is Adam7-interlaced.</param>
    [Theory]
    [MemberData(nameof(ColorTypesAndDepths))]
    public void PngDecoder_Decode_EveryColorTypeAndDepth_ReturnsWrittenSamples(int colorType, int bitDepth, bool interlaced)
    {
        // Arrange: a 13 × 11 image (odd sizes leave partial passes and row padding) with a full palette for type 3
        var channels = TestPngWriter.GetChannels(colorType);
        var samples = TestPngWriter.CreatePattern(13, 11, channels, bitDepth);
        var palette = colorType == 3 ? CreatePalette(1 << bitDepth) : null;
        var data = TestPngWriter.Write(13, 11, colorType, bitDepth, samples, interlaced, palette);

        // Act: decode the file
        var image = PngDecoder.Decode(data);

        // Assert: the header values and the exact samples
        Assert.Equal(13, image.Width);
        Assert.Equal(11, image.Height);
        Assert.Equal(colorType, image.ColorType);
        Assert.Equal(bitDepth, image.BitDepth);
        Assert.Equal(channels, image.Channels);
        Assert.Equal(samples, image.Samples);
        Assert.Equal(palette, image.Palette);
        Assert.Null(image.Transparency);
    }

    /// <summary>
    ///     Proves that each of the five row filter types alone is reversed.
    /// </summary>
    /// <param name="filterType">The PNG filter type.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void PngDecoder_Decode_EachFilterType_ReturnsWrittenSamples(byte filterType)
    {
        // Arrange: an RGB image whose rows all use the filter type
        var samples = TestPngWriter.CreatePattern(9, 7, 3, 8);
        var filtered = TestPngWriter.Filter(9, 7, 2, 8, samples, false, [filterType]);
        var data = TestPngWriter.Assemble(
            TestPngWriter.Chunk("IHDR", TestPngWriter.Header(9, 7, 2, 8)),
            TestPngWriter.ImageData(filtered),
            TestPngWriter.Chunk("IEND", []));

        // Act: decode the file
        var image = PngDecoder.Decode(data);

        // Assert: the samples are restored
        Assert.Equal(samples, image.Samples);
    }

    /// <summary>
    ///     Proves that interlaced images smaller than the 8 × 8 Adam7 block, whose later passes are empty, decode.
    /// </summary>
    /// <param name="width">The image width.</param>
    /// <param name="height">The image height.</param>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 1)]
    [InlineData(1, 5)]
    [InlineData(5, 3)]
    public void PngDecoder_Decode_TinyInterlacedImage_ReturnsWrittenSamples(int width, int height)
    {
        // Arrange: a small interlaced 2-bit gray image
        var samples = TestPngWriter.CreatePattern(width, height, 1, 2);
        var data = TestPngWriter.Write(width, height, 0, 2, samples, interlaced: true);

        // Act: decode the file
        var image = PngDecoder.Decode(data);

        // Assert: the samples are restored
        Assert.Equal(samples, image.Samples);
    }

    /// <summary>
    ///     Proves that a palette image returns its palette and its palette transparency.
    /// </summary>
    [Fact]
    public void PngDecoder_Decode_PaletteWithTransparency_ReturnsPaletteAndAlpha()
    {
        // Arrange: a 4-bit palette image using 5 entries, with alpha for the first 3 entries
        var samples = TestPngWriter.CreateSamples(6, 4, 1, 4, (x, y, _) => (x + y) % 5);
        var palette = CreatePalette(5);
        byte[] alpha = [0, 128, 255];
        var data = TestPngWriter.Write(6, 4, 3, 4, samples, palette: palette, transparency: alpha);

        // Act: decode the file
        var image = PngDecoder.Decode(data);

        // Assert: samples, palette, and transparency
        Assert.Equal(samples, image.Samples);
        Assert.Equal(palette, image.Palette);
        Assert.Equal(alpha, image.Transparency);
    }

    /// <summary>
    ///     Proves that the transparent key colors of gray and RGB images are returned.
    /// </summary>
    /// <param name="colorType">The color type: 0 gray or 2 RGB.</param>
    /// <param name="keyLength">The length of the key.</param>
    [Theory]
    [InlineData(0, 2)]
    [InlineData(2, 6)]
    public void PngDecoder_Decode_KeyColor_ReturnsTransparency(int colorType, int keyLength)
    {
        // Arrange: an 8-bit image with a key color chunk
        var key = Enumerable.Range(0, keyLength).Select(i => (byte)(i % 2 == 0 ? 0 : 7 + i)).ToArray();
        var samples = TestPngWriter.CreatePattern(4, 4, TestPngWriter.GetChannels(colorType), 8);
        var data = TestPngWriter.Write(4, 4, colorType, 8, samples, transparency: key);

        // Act: decode the file
        var image = PngDecoder.Decode(data);

        // Assert: the key is returned as written
        Assert.Equal(key, image.Transparency);
    }

    /// <summary>
    ///     Proves that image data split over several IDAT chunks is joined.
    /// </summary>
    [Fact]
    public void PngDecoder_Decode_SeveralImageDataChunks_JoinsThem()
    {
        // Arrange: an RGBA image with its data in five chunks
        var samples = TestPngWriter.CreatePattern(20, 20, 4, 8);
        var data = TestPngWriter.Write(20, 20, 6, 8, samples, imageDataChunks: 5);

        // Act: decode the file
        var image = PngDecoder.Decode(data);

        // Assert: the samples are restored
        Assert.Equal(samples, image.Samples);
    }

    /// <summary>
    ///     Proves that ancillary chunks, a suggested palette of an RGB image, and data after IEND are ignored.
    /// </summary>
    [Fact]
    public void PngDecoder_Decode_AncillaryChunksAndSuggestedPalette_Ignored()
    {
        // Arrange: gAMA and tEXt chunks, a suggested palette, and trailing bytes after IEND
        var samples = TestPngWriter.CreatePattern(3, 3, 3, 8);
        var data = TestPngWriter.Assemble(
            TestPngWriter.Chunk("IHDR", TestPngWriter.Header(3, 3, 2, 8)),
            TestPngWriter.Chunk("gAMA", [0, 0, 0xB1, 0x8F]),
            TestPngWriter.Chunk("PLTE", CreatePalette(2)),
            TestPngWriter.ImageData(TestPngWriter.Filter(3, 3, 2, 8, samples, false)),
            TestPngWriter.Chunk("tEXt", "Comment\0x"u8.ToArray()),
            TestPngWriter.Chunk("IEND", []),
            [1, 2, 3]);

        // Act: decode the file
        var image = PngDecoder.Decode(data);

        // Assert: the samples are restored and no palette is reported for the RGB image
        Assert.Equal(samples, image.Samples);
        Assert.Null(image.Palette);
    }

    /// <summary>
    ///     Proves that an unknown critical chunk is reported as unsupported.
    /// </summary>
    [Fact]
    public void PngDecoder_Decode_UnknownCriticalChunk_ThrowsPdfUnsupportedFeatureException()
    {
        // Arrange: a file with a critical chunk the decoder does not know
        var samples = TestPngWriter.CreatePattern(2, 2, 1, 8);
        var data = TestPngWriter.Assemble(
            TestPngWriter.Chunk("IHDR", TestPngWriter.Header(2, 2, 0, 8)),
            TestPngWriter.Chunk("ZZZZ", [1]),
            TestPngWriter.ImageData(TestPngWriter.Filter(2, 2, 0, 8, samples, false)),
            TestPngWriter.Chunk("IEND", []));

        // Act / Assert: the chunk is named as unsupported
        var exception = Assert.Throws<PdfUnsupportedFeatureException>(() => PngDecoder.Decode(data));
        Assert.Contains("ZZZZ", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a chunk whose CRC does not match is reported at the chunk's position.
    /// </summary>
    [Fact]
    public void PngDecoder_Decode_CorruptCrc_ThrowsPdfFormatExceptionAtChunk()
    {
        // Arrange: flip one bit of the image data, inside the IDAT chunk that follows the 25-byte IHDR chunk
        var data = TestPngWriter.Write(4, 4, 0, 8, TestPngWriter.CreatePattern(4, 4, 1, 8));
        data[8 + 25 + 9] ^= 0x01;

        // Act / Assert: the CRC failure is reported at the IDAT chunk
        var exception = Assert.Throws<PdfFormatException>(() => PngDecoder.Decode(data));
        Assert.Equal(8 + 25, exception.Offset);
        Assert.Contains("CRC", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that image data beyond the supported size is rejected before it is inflated.
    /// </summary>
    [Fact]
    public void PngDecoder_Decode_OversizedImage_ThrowsPdfFormatException()
    {
        // Arrange: a 100000 × 100000 16-bit RGBA header (80 GB of samples) with a tiny image data chunk
        var data = TestPngWriter.Assemble(
            TestPngWriter.Chunk("IHDR", TestPngWriter.Header(100_000, 100_000, 6, 16)),
            TestPngWriter.ImageData([0, 0, 0]),
            TestPngWriter.Chunk("IEND", []));

        // Act / Assert: the size limit is reported
        var exception = Assert.Throws<PdfFormatException>(() => PngDecoder.Decode(data));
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
    [InlineData("tRNS with alpha channel")]
    [InlineData("tRNS before PLTE")]
    [InlineData("tRNS after IDAT")]
    [InlineData("IDAT not consecutive")]
    [InlineData("no IDAT")]
    [InlineData("image data short")]
    [InlineData("image data long")]
    [InlineData("unknown row filter")]
    [InlineData("palette index beyond palette")]
    public void PngDecoder_Decode_MalformedData_ThrowsPdfFormatException(string name)
    {
        // Arrange: the damaged data
        var data = CreateMalformed(name);

        // Act / Assert: the defect is reported
        Assert.Throws<PdfFormatException>(() => PngDecoder.Decode(data));
    }

    /// <summary>
    ///     Proves that the CRC-32 matches the PNG value of the empty IEND chunk.
    /// </summary>
    [Fact]
    public void PngDecoder_ComputeCrc_EndChunk_MatchesKnownValue()
    {
        // Act: compute the CRC of the type of the IEND chunk
        var crc = PngDecoder.ComputeCrc("IEND"u8);

        // Assert: the value every PNG file ends with
        Assert.Equal(0xAE426082u, crc);
    }

    /// <summary>
    ///     Creates a palette of distinct RGB entries.
    /// </summary>
    /// <param name="entries">The number of entries.</param>
    /// <returns>The palette data.</returns>
    private static byte[] CreatePalette(int entries) =>
        [.. Enumerable.Range(0, entries).SelectMany(i => new[] { (byte)i, (byte)(255 - i), (byte)(i * 3) })];

    /// <summary>
    ///     Creates PNG data with one named defect.
    /// </summary>
    /// <param name="name">The name of the defect.</param>
    /// <returns>The damaged data.</returns>
    private static byte[] CreateMalformed(string name)
    {
        // A valid 4 × 2 8-bit gray image and the chunks it is made of
        var samples = TestPngWriter.CreatePattern(4, 2, 1, 8);
        var filtered = TestPngWriter.Filter(4, 2, 0, 8, samples, false);
        var header = TestPngWriter.Chunk("IHDR", TestPngWriter.Header(4, 2, 0, 8));
        var imageData = TestPngWriter.ImageData(filtered);
        var end = TestPngWriter.Chunk("IEND", []);
        var valid = TestPngWriter.Assemble(header, imageData, end);

        // A valid 2-bit palette image with a three-entry palette
        var paletteHeader = TestPngWriter.Chunk("IHDR", TestPngWriter.Header(4, 2, 3, 2));
        var palette = TestPngWriter.Chunk("PLTE", CreatePalette(3));
        var paletteData = TestPngWriter.ImageData(
            TestPngWriter.Filter(4, 2, 3, 2, TestPngWriter.CreateSamples(4, 2, 1, 2, (x, _, _) => x % 3), false));
        var rgbaHeader = TestPngWriter.Chunk("IHDR", TestPngWriter.Header(4, 2, 6, 8));

        return name switch
        {
            "bad signature" => [0x89, (byte)'P', (byte)'N', (byte)'X', .. valid[4..]],
            "truncated chunk" => valid[..(valid.Length - 20)],
            "chunk length past end" => [.. valid[..8], 0x7F, 0, 0, 0, .. valid[12..]],
            "no IEND" => TestPngWriter.Assemble(header, imageData),
            "IHDR not first" => TestPngWriter.Assemble(TestPngWriter.Chunk("gAMA", [0, 0, 0, 1]), header, imageData, end),
            "second IHDR" => TestPngWriter.Assemble(header, header, imageData, end),
            "IHDR length" => TestPngWriter.Assemble(TestPngWriter.Chunk("IHDR", [.. TestPngWriter.Header(4, 2, 0, 8), 0]), imageData, end),
            "zero width" => TestPngWriter.Assemble(TestPngWriter.Chunk("IHDR", TestPngWriter.Header(0, 2, 0, 8)), imageData, end),
            "width above 2^31" => TestPngWriter.Assemble(TestPngWriter.Chunk("IHDR", TestPngWriter.Header(0x80000000L, 2, 0, 8)), imageData, end),
            "invalid color type and depth" => TestPngWriter.Assemble(TestPngWriter.Chunk("IHDR", TestPngWriter.Header(4, 2, 2, 4)), imageData, end),
            "undefined compression" => TestPngWriter.Assemble(TestPngWriter.Chunk("IHDR", TestPngWriter.Header(4, 2, 0, 8, compression: 1)), imageData, end),
            "undefined interlace" => TestPngWriter.Assemble(TestPngWriter.Chunk("IHDR", TestPngWriter.Header(4, 2, 0, 8, 2)), imageData, end),
            "chunk type not letters" => TestPngWriter.Assemble(header, TestPngWriter.Chunk("a1b2", []), imageData, end),
            "PLTE in gray image" => TestPngWriter.Assemble(header, TestPngWriter.Chunk("PLTE", CreatePalette(2)), imageData, end),
            "PLTE length" => TestPngWriter.Assemble(paletteHeader, TestPngWriter.Chunk("PLTE", [1, 2, 3, 4]), paletteData, end),
            "PLTE too long for depth" => TestPngWriter.Assemble(paletteHeader, TestPngWriter.Chunk("PLTE", CreatePalette(5)), paletteData, end),
            "PLTE repeated" => TestPngWriter.Assemble(paletteHeader, palette, palette, paletteData, end),
            "PLTE after IDAT" => TestPngWriter.Assemble(paletteHeader, palette, paletteData, palette, end),
            "palette image without PLTE" => TestPngWriter.Assemble(paletteHeader, paletteData, end),
            "tRNS length" => TestPngWriter.Assemble(header, TestPngWriter.Chunk("tRNS", [0, 0, 0]), imageData, end),
            "tRNS with alpha channel" => TestPngWriter.Assemble(rgbaHeader, TestPngWriter.Chunk("tRNS", [0, 0]), imageData, end),
            "tRNS before PLTE" => TestPngWriter.Assemble(paletteHeader, TestPngWriter.Chunk("tRNS", [0]), palette, paletteData, end),
            "tRNS after IDAT" => TestPngWriter.Assemble(header, imageData, TestPngWriter.Chunk("tRNS", [0, 0]), end),
            "IDAT not consecutive" => TestPngWriter.Assemble(header, imageData, TestPngWriter.Chunk("tEXt", [0x41]), imageData, end),
            "no IDAT" => TestPngWriter.Assemble(header, end),
            "image data short" => TestPngWriter.Assemble(header, TestPngWriter.ImageData(filtered[..^1]), end),
            "image data long" => TestPngWriter.Assemble(header, TestPngWriter.ImageData([.. filtered, 0]), end),
            "unknown row filter" => TestPngWriter.Assemble(header, TestPngWriter.ImageData([5, .. filtered[1..]]), end),
            _ => TestPngWriter.Assemble(
                paletteHeader,
                palette,
                TestPngWriter.ImageData(TestPngWriter.Filter(4, 2, 3, 2, TestPngWriter.CreateSamples(4, 2, 1, 2, (x, _, _) => x), false)),
                end),
        };
    }
}
