using DemaConsulting.PdfKit.Images;

namespace DemaConsulting.PdfKit.Core.Tests.Images;

/// <summary>
///     Unit tests for the mapping part of the ImageContainerMap unit: <see cref="ImageContainerMap"/>.
/// </summary>
/// <remarks>
///     Pure functions over small inputs; nothing is mocked. The expected values are the ones the mapping table of the
///     design document lists.
/// </remarks>
public class ImageContainerMapTests
{
    /// <summary>
    ///     Proves which bit depths each PNG color type allows, and the components and color space it maps to.
    /// </summary>
    /// <param name="colorType">The PNG color type.</param>
    /// <param name="bitDepth">The bit depth.</param>
    /// <param name="expected">Whether the combination can be described.</param>
    [Theory]
    [InlineData(0, 1, true)]
    [InlineData(0, 16, true)]
    [InlineData(0, 3, false)]
    [InlineData(2, 8, true)]
    [InlineData(2, 16, true)]
    [InlineData(2, 4, false)]
    [InlineData(3, 1, true)]
    [InlineData(3, 8, true)]
    [InlineData(3, 16, false)]
    [InlineData(4, 8, false)]
    [InlineData(6, 8, false)]
    public void ImageContainerMap_IsPngBitDepth_ColorTypeAndDepth_OnlyTheSubset(int colorType, int bitDepth, bool expected)
    {
        // Act and assert
        Assert.Equal(expected, ImageContainerMap.IsPngBitDepth(colorType, bitDepth));
    }

    /// <summary>
    ///     Proves the number of samples per pixel and the image color space of each PNG color type.
    /// </summary>
    [Fact]
    public void ImageContainerMap_PngColorTypes_ColorsAndColorSpace()
    {
        // Assert
        Assert.Equal([1, 3, 1], new[] { ImageContainerMap.GetPngColors(0), ImageContainerMap.GetPngColors(2), ImageContainerMap.GetPngColors(3) });
        Assert.Equal(PdfImageColorSpace.DeviceGray, ImageContainerMap.GetImageColorSpace(0));
        Assert.Equal(PdfImageColorSpace.DeviceRgb, ImageContainerMap.GetImageColorSpace(2));
        Assert.Equal(PdfImageColorSpace.Indexed, ImageContainerMap.GetImageColorSpace(3));
    }

    /// <summary>
    ///     Proves how a color key mask becomes <c>tRNS</c> data, and which masks PNG cannot express.
    /// </summary>
    [Fact]
    public void ImageContainerMap_TryCreatePngTransparency_Masks_ChunkOrRefusal()
    {
        // Act and assert: a gray key, an RGB key, a palette range, and a key beyond the depth
        Assert.True(ImageContainerMap.TryCreatePngTransparency(0, 8, [200, 200], out var gray));
        Assert.Equal([0, 200], gray);
        Assert.True(ImageContainerMap.TryCreatePngTransparency(2, 16, [256, 256, 1, 1, 65535, 65535], out var rgb));
        Assert.Equal([1, 0, 0, 1, 255, 255], rgb);
        Assert.True(ImageContainerMap.TryCreatePngTransparency(3, 8, [2, 4], out var palette));
        Assert.Equal([255, 255, 0, 0, 0], palette);
        Assert.True(ImageContainerMap.TryCreatePngTransparency(3, 2, [2, 9], out var clamped));
        Assert.Equal([255, 255, 0, 0], clamped);
        Assert.True(ImageContainerMap.TryCreatePngTransparency(3, 2, [4, 5], out var beyondPalette));
        Assert.Null(beyondPalette);
        Assert.True(ImageContainerMap.TryCreatePngTransparency(0, 1, [2, 2], out var beyond));
        Assert.Null(beyond);

        // Act and assert: ranges of several values, the wrong number of values, empty ranges, and negative values
        Assert.False(ImageContainerMap.TryCreatePngTransparency(0, 8, [1, 2], out _));
        Assert.False(ImageContainerMap.TryCreatePngTransparency(2, 8, [1, 1, 2, 2, 3, 4], out _));
        Assert.False(ImageContainerMap.TryCreatePngTransparency(2, 8, [1, 1], out _));
        Assert.False(ImageContainerMap.TryCreatePngTransparency(3, 8, [4, 2], out _));
        Assert.False(ImageContainerMap.TryCreatePngTransparency(0, 8, [-1, -1], out _));
    }

    /// <summary>
    ///     Proves the table between the CCITT parameters of a PDF image and the TIFF tags, in both directions.
    /// </summary>
    /// <param name="k">The <c>/K</c> value.</param>
    /// <param name="byteAlign">The <c>/EncodedByteAlign</c> value.</param>
    /// <param name="blackIs1">The <c>/BlackIs1</c> value.</param>
    /// <param name="inverted">Whether <c>/Decode</c> is inverted.</param>
    /// <param name="compression">The expected <c>Compression</c>.</param>
    /// <param name="t4Options">The expected <c>T4Options</c>.</param>
    /// <param name="photometric">The expected <c>PhotometricInterpretation</c>.</param>
    [Theory]
    [InlineData(-1, false, false, false, 4, 0, 0)]
    [InlineData(-1, false, true, false, 4, 0, 1)]
    [InlineData(-1, false, false, true, 4, 0, 1)]
    [InlineData(-1, false, true, true, 4, 0, 0)]
    [InlineData(0, false, false, false, 3, 0, 0)]
    [InlineData(0, true, false, false, 3, 4, 0)]
    [InlineData(3, false, false, true, 3, 1, 1)]
    [InlineData(3, true, true, true, 3, 5, 0)]
    public void ImageContainerMap_TiffMapping_ParametersToTags(
        int k,
        bool byteAlign,
        bool blackIs1,
        bool inverted,
        int compression,
        int t4Options,
        int photometric)
    {
        // Act: data that starts with an end-of-line code, so that Group 3 passes
        var ok = ImageContainerMap.TryToTiff(new CcittParameters(k, false, byteAlign, blackIs1, inverted), [0x00, 0x10], out var tags);

        // Assert
        Assert.True(ok);
        Assert.Equal(new TiffCcittTags(compression, t4Options, photometric), tags);
    }

    /// <summary>
    ///     Proves that the TIFF to PDF direction reverses the table for every TIFF a file can hold: the parameters
    ///     map back to the same tags.
    /// </summary>
    /// <param name="compression">The <c>Compression</c>.</param>
    /// <param name="t4Options">The <c>T4Options</c>.</param>
    /// <param name="photometric">The <c>PhotometricInterpretation</c>.</param>
    /// <param name="k">The expected <c>/K</c>.</param>
    /// <param name="byteAlign">The expected <c>/EncodedByteAlign</c>.</param>
    [Theory]
    [InlineData(4, 0, 0, -1, false)]
    [InlineData(4, 0, 1, -1, false)]
    [InlineData(3, 0, 0, 0, false)]
    [InlineData(3, 4, 1, 0, true)]
    [InlineData(3, 1, 0, 4, false)]
    [InlineData(3, 5, 1, 4, true)]
    public void ImageContainerMap_TiffMapping_TagsToParametersAndBack(int compression, int t4Options, int photometric, int k, bool byteAlign)
    {
        // Arrange and act
        var tags = new TiffCcittTags(compression, t4Options, photometric);
        var parameters = ImageContainerMap.FromTiff(tags);
        var ok = ImageContainerMap.TryToTiff(parameters, [0x00, 0x10], out var back);

        // Assert: the parameters, and the same tags from them
        Assert.Equal(k, parameters.K);
        Assert.Equal(byteAlign, parameters.EncodedByteAlign);
        Assert.Equal(photometric == 1, parameters.BlackIs1);
        Assert.False(parameters.IsInverted);
        Assert.Equal(compression == 3, parameters.EndOfLine);
        Assert.True(ok);
        Assert.Equal(tags, back);
    }

    /// <summary>
    ///     Proves that a TIFF cannot describe Group 4 data with byte-aligned rows or Group 3 data without end-of-line
    ///     codes.
    /// </summary>
    [Fact]
    public void ImageContainerMap_TryToTiff_ParametersATiffCannotDescribe_Refused()
    {
        // Act and assert
        Assert.False(ImageContainerMap.TryToTiff(new CcittParameters(-1, false, true, false, false), [0x00, 0x10], out _));
        Assert.False(ImageContainerMap.TryToTiff(new CcittParameters(0, false, false, false, false), [0x55, 0x00, 0x10], out _));
        Assert.True(ImageContainerMap.TryToTiff(new CcittParameters(0, true, false, false, false), [0x55, 0x00, 0x10], out _));
    }

    /// <summary>
    ///     Proves how the end-of-line check counts zero bits.
    /// </summary>
    /// <param name="hex">The data as hexadecimal text.</param>
    /// <param name="expected">Whether the data starts with an end-of-line code.</param>
    [Theory]
    [InlineData("0010", true)]
    [InlineData("0020", false)]
    [InlineData("0001", true)]
    [InlineData("000000000001", true)]
    [InlineData("0000", false)]
    [InlineData("01", false)]
    [InlineData("80", false)]
    [InlineData("", false)]
    public void ImageContainerMap_StartsWithEndOfLine_ZeroBitsBeforeFirstOne(string hex, bool expected)
    {
        // Act and assert
        Assert.Equal(expected, ImageContainerMap.StartsWithEndOfLine(Convert.FromHexString(hex)));
    }

    /// <summary>
    ///     Proves the signatures that tell the file formats apart.
    /// </summary>
    [Fact]
    public void ImageContainerMap_Signatures_TellFormatsApart()
    {
        // Assert
        Assert.True(ImageContainerMap.IsJpeg([0xFF, 0xD8, 0xFF]));
        Assert.False(ImageContainerMap.IsJpeg([0xFF]));
        Assert.True(ImageContainerMap.IsJp2([0, 0, 0, 0x0C, 0x6A, 0x50, 0x20, 0x20, 0x0D, 0x0A, 0x87, 0x0A, 0]));
        Assert.False(ImageContainerMap.IsJp2([0, 0, 0, 0x0C, 0x6A, 0x50, 0x20, 0x20]));
        Assert.True(ImageContainerMap.IsCodestream([0xFF, 0x4F, 0xFF, 0x51, 0]));
        Assert.False(ImageContainerMap.IsCodestream([0xFF, 0x4F, 0xFF]));
        Assert.Equal(["image/jpeg", "image/jp2", "image/x-jp2-codestream", "image/png", "image/tiff"], new[] { ImageContainerMap.JpegMediaType, ImageContainerMap.Jp2MediaType, ImageContainerMap.CodestreamMediaType, ImageContainerMap.PngMediaType, ImageContainerMap.TiffMediaType });
        Assert.Equal([".jpg", ".jp2", ".j2k", ".png", ".tif"], new[] { ImageContainerMap.JpegExtension, ImageContainerMap.Jp2Extension, ImageContainerMap.CodestreamExtension, ImageContainerMap.PngExtension, ImageContainerMap.TiffExtension });
    }
}
