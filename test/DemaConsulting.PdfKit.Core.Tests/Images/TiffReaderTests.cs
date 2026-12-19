using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Images;

namespace DemaConsulting.PdfKit.Core.Tests.Images;

/// <summary>
///     Unit tests for the TIFF reader of the ImageContainerMap unit: <see cref="TiffReader"/>.
/// </summary>
/// <remarks>
///     The inputs are TIFF files from <see cref="TestTiffBuilder"/>, an independent builder that writes either byte
///     order, with the strips given in each test. The reader decodes nothing and has no dependencies to mock.
/// </remarks>
public class TiffReaderTests
{
    /// <summary>
    ///     A strip that starts with an end-of-line code (11 zero bits and a one), then filler.
    /// </summary>
    private static readonly byte[] EolStrip = [0x00, 0x18, 0xAA, 0x55];

    /// <summary>
    ///     Proves that a single-strip Group 4 file is read in both byte orders, with its size, tags, and the strip
    ///     unchanged.
    /// </summary>
    /// <param name="littleEndian">Whether the file is little-endian.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TiffReader_Read_Group4SingleStrip_ReadsTagsAndStrip(bool littleEndian)
    {
        // Arrange: a 300 × 200 Group 4 image whose photometric interpretation is black is zero
        byte[] strip = [1, 2, 3, 4, 5, 6, 7, 8, 9];
        var data = TestTiffBuilder.Ccitt(300, 200, 4, [strip], littleEndian, photometric: 1);

        // Act
        var info = TiffReader.Read(data);

        // Assert
        Assert.Equal((300, 200, new TiffCcittTags(4, 0, 1)), (info.Width, info.Height, info.Tags));
        Assert.Equal(strip, info.Data);
    }

    /// <summary>
    ///     Proves that a Group 3 file gives its <c>T4Options</c>, and that fill bits and two-dimensional coding are
    ///     read.
    /// </summary>
    [Fact]
    public void TiffReader_Read_Group3_ReadsOptions()
    {
        // Act
        var info = TiffReader.Read(TestTiffBuilder.Ccitt(16, 4, 3, [EolStrip], littleEndian: false, t4Options: 5, rowsPerStrip: 4));

        // Assert
        Assert.Equal(new TiffCcittTags(3, 5, 0), info.Tags);
        Assert.Equal(EolStrip, info.Data);
    }

    /// <summary>
    ///     Proves that several strips of one-dimensional Group 3 data, each starting with an end-of-line code, are joined
    ///     unchanged in strip order.
    /// </summary>
    [Fact]
    public void TiffReader_Read_Group3OneDimensionalStrips_JoinedUnchanged()
    {
        // Arrange: three strips of 2, 2, and 1 rows
        byte[][] strips = [EolStrip, [0x00, 0x10, 0x11], [0x00, 0x08, 0x77, 0x01]];
        var data = TestTiffBuilder.Ccitt(16, 5, 3, strips, t4Options: 0, rowsPerStrip: 2);

        // Act
        var info = TiffReader.Read(data);

        // Assert
        Assert.Equal([.. strips.SelectMany(strip => strip)], info.Data);
    }

    /// <summary>
    ///     Proves that several strips that cannot be joined without changing their meaning are unsupported with the
    ///     TIFF code: Group 4, two-dimensional Group 3, and Group 3 strips that do not start with an end-of-line code.
    /// </summary>
    [Fact]
    public void TiffReader_Read_StripsThatCannotBeJoined_ThrowsPdfUnsupportedFeatureException()
    {
        // Arrange
        byte[][] twoStrips = [EolStrip, EolStrip];
        var group4 = TestTiffBuilder.Ccitt(16, 4, 4, twoStrips, rowsPerStrip: 2);
        var twoDimensional = TestTiffBuilder.Ccitt(16, 4, 3, twoStrips, t4Options: 1, rowsPerStrip: 2);
        var noEol = TestTiffBuilder.Ccitt(16, 4, 3, [EolStrip, [0x55, 0xAA]], t4Options: 0, rowsPerStrip: 2);

        // Act and assert
        foreach (var data in new[] { group4, twoDimensional, noEol })
        {
            var error = Assert.Throws<PdfUnsupportedFeatureException>(() => TiffReader.Read(data));
            Assert.Equal(PdfErrorCodes.ImageTiffUnsupported, error.Code);
            Assert.Contains("FromPixels", error.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that TIFF files that would need their pixels processed are unsupported with the TIFF code and
    ///     guidance: other compressions, other photometric interpretations, more than one bit or sample per pixel, a
    ///     fill order of 2, the uncompressed mode, several pages, and BigTIFF.
    /// </summary>
    [Fact]
    public void TiffReader_Read_PixelProcessingRequired_ThrowsPdfUnsupportedFeatureException()
    {
        // Arrange
        byte[][] strip = [EolStrip];
        var lzw = TestTiffBuilder.Ccitt(16, 4, 5, strip);
        var packBits = TestTiffBuilder.Ccitt(16, 4, 32773, strip);
        var rgb = TestTiffBuilder.Ccitt(16, 4, 4, strip, photometric: 2);
        var gray = TestTiffBuilder.Ccitt(16, 4, 4, strip, extra: [(258, 8)]);
        var samples = TestTiffBuilder.Ccitt(16, 4, 4, strip, extra: [(277, 3)]);
        var fillOrder = TestTiffBuilder.Ccitt(16, 4, 4, strip, extra: [(266, 2)]);
        var uncompressedG3 = TestTiffBuilder.Ccitt(16, 4, 3, strip, t4Options: 2);
        var uncompressedG4 = TestTiffBuilder.Ccitt(16, 4, 4, strip, t4Options: 2);
        var pages = TestTiffBuilder.Ccitt(16, 4, 4, strip, nextDirectory: 200);
        var bigTiff = (byte[])TestTiffBuilder.Ccitt(16, 4, 4, strip).Clone();
        bigTiff[2] = 43;

        // Act and assert
        foreach (var data in new[] { lzw, packBits, rgb, gray, samples, fillOrder, uncompressedG3, uncompressedG4, pages, bigTiff })
        {
            var error = Assert.Throws<PdfUnsupportedFeatureException>(() => TiffReader.Read(data));
            Assert.Equal(PdfErrorCodes.ImageTiffUnsupported, error.Code);
        }
    }

    /// <summary>
    ///     Proves that malformed TIFF data is rejected with <see cref="PdfFormatException"/>: not a TIFF file, a bad
    ///     magic number or directory offset, an empty or cut-off directory, values and strips that run past the data, a
    ///     missing required tag, and a strip count that does not match the image.
    /// </summary>
    [Fact]
    public void TiffReader_Read_MalformedData_ThrowsPdfFormatException()
    {
        // Arrange
        byte[][] strip = [EolStrip];
        var good = TestTiffBuilder.Ccitt(16, 4, 4, strip);
        var badMagic = (byte[])good.Clone();
        badMagic[2] = 41;
        var badOffset = (byte[])good.Clone();
        badOffset[4] = 0xFF;
        badOffset[5] = 0xFF;
        var noWidth = TestTiffBuilder.Ccitt(16, 4, 4, strip, removeTags: [256]);
        var noPhotometric = TestTiffBuilder.Ccitt(16, 4, 4, strip, removeTags: [262]);
        var noCompression = TestTiffBuilder.Ccitt(16, 4, 4, strip, removeTags: [259]);
        var zeroWidth = TestTiffBuilder.Ccitt(0, 4, 4, strip);
        var stripCount = TestTiffBuilder.Ccitt(16, 4, 4, strip, rowsPerStrip: 1);
        var zeroRows = TestTiffBuilder.Ccitt(16, 4, 4, strip, rowsPerStrip: 0);
        var emptyStrip = TestTiffBuilder.Ccitt(16, 4, 4, [[]]);

        // Act and assert
        Assert.Throws<PdfFormatException>(() => TiffReader.Read([1, 2, 3]));
        Assert.Throws<PdfFormatException>(() => TiffReader.Read(badMagic));
        Assert.Throws<PdfFormatException>(() => TiffReader.Read(badOffset));
        Assert.Throws<PdfFormatException>(() => TiffReader.Read(good.AsSpan(..20)));
        Assert.Throws<PdfFormatException>(() => TiffReader.Read(good.AsSpan(..^1)));
        Assert.Throws<PdfFormatException>(() => TiffReader.Read(noWidth));
        Assert.Throws<PdfFormatException>(() => TiffReader.Read(noPhotometric));
        Assert.Throws<PdfFormatException>(() => TiffReader.Read(noCompression));
        Assert.Throws<PdfFormatException>(() => TiffReader.Read(zeroWidth));
        Assert.Throws<PdfFormatException>(() => TiffReader.Read(stripCount));
        Assert.Throws<PdfFormatException>(() => TiffReader.Read(zeroRows));
        var error = Assert.Throws<PdfFormatException>(() => TiffReader.Read(emptyStrip));
        Assert.Equal(PdfErrorCodes.FormatImageInvalid, error.Code);
    }

    /// <summary>
    ///     Proves that strips that overlap — a small file declaring many strips over the same bytes, so that their
    ///     combined size far exceeds the data — are rejected as malformed before any allocation.
    /// </summary>
    [Fact]
    public void TiffReader_Read_OverlappingStrips_ThrowsPdfFormatException()
    {
        // Arrange: four strips that all start at the first strip's bytes (each strip is valid on its own)
        byte[][] strips = [EolStrip, EolStrip, EolStrip, EolStrip];
        var data = TestTiffBuilder.Ccitt(16, 8, 3, strips, t4Options: 0, rowsPerStrip: 2, overlapStrips: true);

        // Act
        var error = Assert.Throws<PdfFormatException>(() => TiffReader.Read(data));

        // Assert
        Assert.Equal(PdfErrorCodes.FormatImageInvalid, error.Code);
    }
}
