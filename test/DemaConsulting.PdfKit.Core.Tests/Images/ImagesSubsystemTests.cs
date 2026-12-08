using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Images;

/// <summary>
///     Subsystem tests for the Images subsystem.
/// </summary>
/// <remarks>
///     Each test drives the subsystem through its interface (the <see cref="PdfImage"/> factories and the image
///     XObjects it adds to a document) with the real units: the JPEG reader, PNG decoder, and raw image encoder;
///     nothing is mocked. The inputs come from the independent <see cref="TestJpegBuilder"/> and
///     <see cref="TestPngWriter"/>; <see cref="TestImageCollector"/> stands in for the document. The object model
///     and the Flate code are documented dependencies.
/// </remarks>
public class ImagesSubsystemTests
{
    /// <summary>
    ///     Proves that an Adobe CMYK progressive JPEG passes through unchanged as a CMYK image with an inverting
    ///     decode array.
    /// </summary>
    [Fact]
    public void ImagesSubsystem_Jpeg_AdobeCmykProgressive_PassesThroughWithInvertedDecode()
    {
        // Arrange: a progressive four-component JPEG with an Adobe YCCK marker
        var data = TestJpegBuilder.Create(120, 80, 4, 0xC2, adobeTransform: 2);
        var collector = new TestImageCollector();

        // Act: create the image and add it to the document stand-in
        var image = PdfImage.FromJpeg(data);
        var stream = collector.GetStream(image.AddTo(collector.Add));

        // Assert: CMYK at 8 bits, inverted by the decode array, over the unchanged JPEG bytes
        Assert.Equal(PdfImageColorSpace.DeviceCmyk, image.ColorSpace);
        Assert.Equal(120, image.Width);
        Assert.Equal(80, image.Height);
        Assert.Equal(new PdfName("DCTDecode"), stream.Dictionary[PdfName.Filter]);
        Assert.Equal([1, 0, 1, 0, 1, 0, 1, 0], TestImageCollector.GetIntegers(stream.Dictionary["Decode"]));
        Assert.Equal(data, stream.EncodedData.ToArray());
    }

    /// <summary>
    ///     Proves that PNGs of every color type, interlaced, decode to image XObjects whose samples equal the written
    ///     samples at the PNG's bit depth.
    /// </summary>
    /// <param name="colorType">The PNG color type.</param>
    /// <param name="bitDepth">The PNG bit depth.</param>
    /// <param name="colorSpace">The expected color space.</param>
    [Theory]
    [InlineData(0, 4, PdfImageColorSpace.DeviceGray)]
    [InlineData(2, 16, PdfImageColorSpace.DeviceRgb)]
    [InlineData(3, 8, PdfImageColorSpace.Indexed)]
    public void ImagesSubsystem_Png_InterlacedColorTypes_DecodeToMatchingSamples(
        int colorType,
        int bitDepth,
        PdfImageColorSpace colorSpace)
    {
        // Arrange: an interlaced 11 × 9 PNG (a full palette for type 3)
        var samples = TestPngWriter.CreatePattern(11, 9, TestPngWriter.GetChannels(colorType), bitDepth);
        byte[]? palette = colorType == 3 ? [.. Enumerable.Range(0, 768).Select(i => (byte)i)] : null;
        var data = TestPngWriter.Write(11, 9, colorType, bitDepth, samples, interlaced: true, palette: palette);
        var collector = new TestImageCollector();

        // Act: create the image and add it
        var image = PdfImage.FromPng(data);
        var stream = collector.GetStream(image.AddTo(collector.Add));

        // Assert: the color space, the bit depth, and the de-interlaced samples
        Assert.Equal(colorSpace, image.ColorSpace);
        Assert.Equal(bitDepth, TestImageCollector.GetInteger(stream.Dictionary, "BitsPerComponent"));
        Assert.Equal(samples, TestImageCollector.Inflate(stream));
    }

    /// <summary>
    ///     Proves that the three kinds of PNG transparency become the matching masks.
    /// </summary>
    [Fact]
    public void ImagesSubsystem_Transparency_AlphaKeyAndPalette_BecomeMasks()
    {
        // Arrange: a gray-and-alpha PNG, an RGB PNG with a key color, and a palette PNG with palette alpha
        var alphaPng = TestPngWriter.Write(2, 1, 4, 8, [10, 0, 20, 255]);
        var keyPng = TestPngWriter.Write(2, 1, 2, 8, [1, 2, 3, 4, 5, 6], transparency: [0, 1, 0, 2, 0, 3]);
        var palettePng = TestPngWriter.Write(2, 1, 3, 8, [0, 1], palette: [0, 0, 0, 9, 9, 9], transparency: [64]);
        var collector = new TestImageCollector();

        // Act: create the images and add them
        var alpha = collector.GetStream(PdfImage.FromPng(alphaPng).AddTo(collector.Add));
        var key = collector.GetStream(PdfImage.FromPng(keyPng).AddTo(collector.Add));
        var palette = collector.GetStream(PdfImage.FromPng(palettePng).AddTo(collector.Add));

        // Assert: soft masks from the alpha channel and the palette alpha, and a color key mask from the key color
        Assert.Equal([0, 255], TestImageCollector.Inflate(collector.GetStream(alpha.Dictionary["SMask"])));
        Assert.Equal([1, 1, 2, 2, 3, 3], TestImageCollector.GetIntegers(key.Dictionary["Mask"]));
        Assert.False(key.Dictionary.ContainsKey("SMask"));
        Assert.Equal([64, 255], TestImageCollector.Inflate(collector.GetStream(palette.Dictionary["SMask"])));
    }

    /// <summary>
    ///     Proves that an RGBA pixel buffer becomes an RGB image with its alpha as a soft mask.
    /// </summary>
    [Fact]
    public void ImagesSubsystem_Pixels_Rgba_SplitIntoImageAndSoftMask()
    {
        // Arrange: a 2 × 2 RGBA buffer with varying alpha
        byte[] pixels = [255, 0, 0, 255, 0, 255, 0, 128, 0, 0, 255, 0, 9, 9, 9, 255];
        var collector = new TestImageCollector();

        // Act: create the image and add it
        var image = PdfImage.FromPixels(pixels, 2, 2, PdfPixelFormat.Rgba32);
        var stream = collector.GetStream(image.AddTo(collector.Add));

        // Assert: RGB samples and 8-bit alpha
        Assert.Equal(PdfImageColorSpace.DeviceRgb, image.ColorSpace);
        Assert.Equal([255, 0, 0, 0, 255, 0, 0, 0, 255, 9, 9, 9], TestImageCollector.Inflate(stream));
        Assert.Equal([255, 128, 0, 255], TestImageCollector.Inflate(collector.GetStream(stream.Dictionary["SMask"])));
    }

    /// <summary>
    ///     Proves that adding an image creates its soft mask and image streams through the callback and returns the
    ///     reference to the image.
    /// </summary>
    [Fact]
    public void ImagesSubsystem_ImageXObject_WithSoftMask_AddsMaskThenImage()
    {
        // Arrange: a gray-and-alpha PNG
        var image = PdfImage.FromPng(TestPngWriter.Write(1, 1, 4, 8, [50, 100]));
        var collector = new TestImageCollector();

        // Act: add the image
        var reference = image.AddTo(collector.Add);

        // Assert: two image XObjects, the image referring to the soft mask, and the image's reference returned
        Assert.Equal(new PdfReference(2, 0), reference);
        Assert.Equal(2, collector.Objects.Count);
        var mask = collector.GetStream(new PdfReference(1, 0));
        var stream = collector.GetStream(reference);
        Assert.Equal(new PdfName("Image"), mask.Dictionary[PdfName.Subtype]);
        Assert.Equal(new PdfName("DeviceGray"), mask.Dictionary["ColorSpace"]);
        Assert.Equal(new PdfReference(1, 0), stream.Dictionary["SMask"]);
        Assert.Equal(new PdfName("XObject"), stream.Dictionary[PdfName.Type]);
    }

    /// <summary>
    ///     Proves that corrupt image data is rejected as malformed and unsupported variants as unsupported, when the
    ///     image is created.
    /// </summary>
    [Fact]
    public void ImagesSubsystem_InvalidInput_CorruptAndUnsupported_Rejected()
    {
        // Arrange: a PNG with a damaged CRC, a truncated PNG, an arithmetic-coded JPEG, and a 12-bit JPEG
        var png = TestPngWriter.Write(3, 3, 2, 8, TestPngWriter.CreatePattern(3, 3, 3, 8));
        var badCrc = png.ToArray();
        badCrc[20] ^= 0xFF;
        var truncated = png[..^15];

        // Act / Assert: each is rejected with the documented exception
        Assert.Throws<PdfFormatException>(() => PdfImage.FromPng(badCrc));
        Assert.Throws<PdfFormatException>(() => PdfImage.FromPng(truncated));
        Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromJpeg(TestJpegBuilder.Create(8, 8, 3, 0xC9)));
        Assert.Throws<PdfUnsupportedFeatureException>(
            () => PdfImage.FromJpeg(TestJpegBuilder.Create(8, 8, 3, 0xC1, 12)));
    }
}
