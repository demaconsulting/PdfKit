using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Images;

/// <summary>
///     Subsystem tests for the Images subsystem.
/// </summary>
/// <remarks>
///     Each test drives the subsystem through its interface (the <see cref="PdfImage"/> factories and the image
///     XObjects it adds to a document) with the real units: the JPEG reader, PNG reader, and raw image encoder;
///     nothing is mocked. The inputs come from the independent <see cref="TestJpegBuilder"/> and
///     <see cref="TestPngWriter"/>, whose own chunk walk gives the PNG image data expected to be embedded;
///     <see cref="TestImageCollector"/> stands in for the document. The object model and the Flate encoder are
///     documented dependencies.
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
        Assert.Equal(new PdfName("DCTDecode"), stream.Dictionary[PdfNames.Filter]);
        Assert.Equal([1, 0, 1, 0, 1, 0, 1, 0], TestImageCollector.GetIntegers(stream.Dictionary["Decode"]));
        Assert.Equal(data, stream.EncodedData.ToArray());
    }

    /// <summary>
    ///     Proves that gray, RGB, and palette PNGs become image XObjects that hold the PNG image data unchanged, with
    ///     the bit depth, color space, and PNG predictor parameters that let readers decode it.
    /// </summary>
    /// <param name="colorType">The PNG color type.</param>
    /// <param name="bitDepth">The PNG bit depth.</param>
    /// <param name="colorSpace">The expected color space.</param>
    [Theory]
    [InlineData(0, 4, PdfImageColorSpace.DeviceGray)]
    [InlineData(2, 16, PdfImageColorSpace.DeviceRgb)]
    [InlineData(3, 8, PdfImageColorSpace.Indexed)]
    public void ImagesSubsystem_Png_ColorTypesAndDepths_EmbedImageDataWithPredictorParameters(
        int colorType,
        int bitDepth,
        PdfImageColorSpace colorSpace)
    {
        // Arrange: an 11 × 9 PNG with its data in two chunks (a full palette for type 3)
        var colors = TestPngWriter.GetChannels(colorType);
        var samples = TestPngWriter.CreatePattern(11, 9, colors, bitDepth);
        byte[]? palette = colorType == 3 ? [.. Enumerable.Range(0, 768).Select(i => (byte)i)] : null;
        var data = TestPngWriter.Write(11, 9, colorType, bitDepth, samples, palette: palette, imageDataChunks: 2);
        var collector = new TestImageCollector();

        // Act: create the image and add it
        var image = PdfImage.FromPng(data);
        var stream = collector.GetStream(image.AddTo(collector.Add));

        // Assert: the color space, the bit depth, the joined image data, and the decode parameters
        Assert.Equal(colorSpace, image.ColorSpace);
        Assert.Equal(bitDepth, TestImageCollector.GetInteger(stream.Dictionary, "BitsPerComponent"));
        Assert.Equal(PdfNames.FlateDecode, stream.Dictionary[PdfNames.Filter]);
        Assert.Equal(TestPngWriter.ReadImageData(data), stream.EncodedData.ToArray());
        var parameters = Assert.IsType<PdfDictionary>(stream.Dictionary[PdfNames.DecodeParms]);
        Assert.Equal(15, TestImageCollector.GetInteger(parameters, "Predictor"));
        Assert.Equal(colors, TestImageCollector.GetInteger(parameters, "Colors"));
        Assert.Equal(bitDepth, TestImageCollector.GetInteger(parameters, "BitsPerComponent"));
        Assert.Equal(11, TestImageCollector.GetInteger(parameters, "Columns"));
    }

    /// <summary>
    ///     Proves that PNGs whose pixels would have to be decoded are rejected as unsupported, with guidance to
    ///     decode them and pass the pixels.
    /// </summary>
    [Fact]
    public void ImagesSubsystem_Png_PixelDecodingRequired_ThrowsUnsupportedWithGuidance()
    {
        // Arrange: a gray-and-alpha PNG, an interlaced RGB PNG, and a palette PNG with a half-transparent entry
        var alpha = TestPngWriter.Write(2, 1, 4, 8, [10, 0, 20, 255]);
        var interlaced = TestPngWriter.Write(3, 3, 2, 8, TestPngWriter.CreatePattern(3, 3, 3, 8), interlaced: true);
        var paletteAlpha = TestPngWriter.Write(2, 1, 3, 8, [0, 1], palette: [0, 0, 0, 9, 9, 9], transparency: [64]);

        // Act / Assert: each is unsupported with its variant's code and names the remedy, but no consumer
        string[] codes = [PdfErrorCodes.ImagePngAlpha, PdfErrorCodes.ImagePngInterlaced, PdfErrorCodes.ImagePngPaletteTransparency];
        var files = new[] { alpha, interlaced, paletteAlpha };
        for (var index = 0; index < files.Length; index++)
        {
            var png = files[index];
            var exception = Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromPng(png));
            Assert.Equal(codes[index], exception.Code);
            Assert.DoesNotContain("CanvasNet", exception.Message, StringComparison.Ordinal);
            Assert.Contains("FromPixels", exception.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Proves that a PNG key color and a range of transparent palette entries become color key masks, and pixel
    ///     alpha becomes a soft mask.
    /// </summary>
    [Fact]
    public void ImagesSubsystem_Transparency_KeyPaletteAndAlpha_BecomeMasks()
    {
        // Arrange: an RGB PNG with a key color, a palette PNG with a transparent entry, and gray pixels with alpha
        var keyPng = TestPngWriter.Write(2, 1, 2, 8, [1, 2, 3, 4, 5, 6], transparency: [0, 1, 0, 2, 0, 3]);
        var palettePng = TestPngWriter.Write(
            2, 1, 3, 8, [0, 1], palette: [0, 0, 0, 9, 9, 9, 7, 7, 7], transparency: [255, 0]);
        var collector = new TestImageCollector();

        // Act: create the images and add them
        var key = collector.GetStream(PdfImage.FromPng(keyPng).AddTo(collector.Add));
        var palette = collector.GetStream(PdfImage.FromPng(palettePng).AddTo(collector.Add));
        var alpha = collector.GetStream(
            PdfImage.FromPixels([10, 20], 2, 1, PdfPixelFormat.Gray8, [0, 255]).AddTo(collector.Add));

        // Assert: color key masks on the key and on the palette index, and a soft mask from the alpha
        Assert.Equal([1, 1, 2, 2, 3, 3], TestImageCollector.GetIntegers(key.Dictionary["Mask"]));
        Assert.False(key.Dictionary.ContainsKey("SMask"));
        Assert.Equal([1, 1], TestImageCollector.GetIntegers(palette.Dictionary["Mask"]));
        Assert.False(palette.Dictionary.ContainsKey("SMask"));
        Assert.Equal([0, 255], TestImageCollector.Inflate(collector.GetStream(alpha.Dictionary["SMask"])));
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
    ///     Proves that an RGB pixel buffer with a separate alpha buffer becomes an RGB image with that alpha as a soft
    ///     mask.
    /// </summary>
    [Fact]
    public void ImagesSubsystem_Pixels_SeparateAlpha_BecomesSoftMask()
    {
        // Arrange: a 2 × 2 RGB buffer and its alphas
        byte[] pixels = [255, 0, 0, 0, 255, 0, 0, 0, 255, 9, 9, 9];
        var collector = new TestImageCollector();

        // Act: create the image and add it
        var image = PdfImage.FromPixels(pixels, 2, 2, PdfPixelFormat.Rgb24, [255, 128, 0, 255]);
        var stream = collector.GetStream(image.AddTo(collector.Add));

        // Assert: the RGB samples and the 8-bit alpha
        Assert.True(image.HasAlpha);
        Assert.Equal(pixels, TestImageCollector.Inflate(stream));
        Assert.Equal([255, 128, 0, 255], TestImageCollector.Inflate(collector.GetStream(stream.Dictionary["SMask"])));
    }
    /// <summary>
    ///     Proves that adding an image creates its soft mask and image streams through the callback and returns the
    ///     reference to the image.
    /// </summary>
    [Fact]
    public void ImagesSubsystem_ImageXObject_WithSoftMask_AddsMaskThenImage()
    {
        // Arrange: a translucent RGBA pixel
        var image = PdfImage.FromPixels([50, 60, 70, 100], 1, 1, PdfPixelFormat.Rgba32);
        var collector = new TestImageCollector();

        // Act: add the image
        var reference = image.AddTo(collector.Add);

        // Assert: two image XObjects, the image referring to the soft mask, and the image's reference returned
        Assert.Equal(new PdfReference(2, 0), reference);
        Assert.Equal(2, collector.Objects.Count);
        var mask = collector.GetStream(new PdfReference(1, 0));
        var stream = collector.GetStream(reference);
        Assert.Equal(new PdfName("Image"), mask.Dictionary[PdfNames.Subtype]);
        Assert.Equal(new PdfName("DeviceGray"), mask.Dictionary["ColorSpace"]);
        Assert.Equal(new PdfReference(1, 0), stream.Dictionary["SMask"]);
        Assert.Equal(new PdfName("XObject"), stream.Dictionary[PdfNames.Type]);
    }

    /// <summary>
    ///     Proves that images made from a PNG, a 16-bit RGB PNG, and a JPEG file come back from a saved and reopened
    ///     document as files whose compressed data is identical to the originals', with equivalent header, palette, and
    ///     transparency chunks: the mapping between containers and image dictionaries is one table for both
    ///     directions.
    /// </summary>
    [Fact]
    public void ImagesSubsystem_ContainerMapping_PngAndJpeg_RoundTripThroughExport()
    {
        // Arrange: a 2-bit palette PNG with three entries and a transparent index, a 16-bit RGB PNG with a key color,
        // and a JPEG, drawn on a page that is saved and opened again
        byte[] palette = [1, 2, 3, 4, 5, 6, 7, 8, 9];
        var paletteFile = TestPngWriter.Write(6, 5, 3, 2, TestPngWriter.CreatePattern(6, 5, 1, 2), palette: palette, transparency: [255, 0], imageDataChunks: 3);
        var rgbFile = TestPngWriter.Write(7, 4, 2, 16, TestPngWriter.CreatePattern(7, 4, 3, 16), transparency: [0, 1, 0, 2, 0, 3], imageDataChunks: 2);
        var jpeg = TestJpegBuilder.Create(8, 4, 3);
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .DrawImage(PdfImage.FromPng(paletteFile), 10, 10, 60, 50)
            .DrawImage(PdfImage.FromPng(rgbFile), 100, 10, 70, 40)
            .DrawImage(PdfImage.FromJpeg(jpeg), 200, 10, 80, 40)
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: export every image of the page
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var files = images.Select(image =>
        {
            Assert.True(image.TryExportFile(out var file, out var reason, TestContext.Current.CancellationToken), reason);
            return file;
        }).ToArray();

        // Assert: the palette PNG has the original header and transparency, its palette extended with black, and the
        // original compressed data
        var palettePng = TestPngWriter.ReadChunks(files[0].Data.ToArray());
        var paletteOriginal = TestPngWriter.ReadChunks(paletteFile);
        Assert.Equal(("image/png", ".png"), (files[0].MediaType, files[0].Extension));
        Assert.Equal(paletteOriginal[0].Data, palettePng[0].Data);
        Assert.Equal([.. palette, 0, 0, 0], palettePng.Single(chunk => chunk.Type == "PLTE").Data);
        Assert.Equal([255, 0], palettePng.Single(chunk => chunk.Type == "tRNS").Data);
        Assert.Equal(TestPngWriter.ReadImageData(paletteFile), TestPngWriter.ReadImageData(files[0].Data.ToArray()));

        // Assert: the RGB PNG has the original header, key color, and compressed data, and no palette
        var rgbPng = TestPngWriter.ReadChunks(files[1].Data.ToArray());
        Assert.Equal(TestPngWriter.ReadChunks(rgbFile)[0].Data, rgbPng[0].Data);
        Assert.Equal([0, 1, 0, 2, 0, 3], rgbPng.Single(chunk => chunk.Type == "tRNS").Data);
        Assert.DoesNotContain(rgbPng, chunk => chunk.Type == "PLTE");
        Assert.Equal(TestPngWriter.ReadImageData(rgbFile), TestPngWriter.ReadImageData(files[1].Data.ToArray()));

        // Assert: the JPEG file is the original
        Assert.Equal(("image/jpeg", ".jpg"), (files[2].MediaType, files[2].Extension));
        Assert.Equal(jpeg, files[2].Data.ToArray());
    }

    /// <summary>
    ///     Proves that images made from JPEG 2000 data, CCITT TIFF files, and an Adobe CMYK JPEG come back from a
    ///     saved and reopened document as files whose compressed data is identical to the originals': JPEG 2000 and
    ///     JPEG files unchanged, and TIFF files whose strip is the original strip (the strips of a one-dimensional
    ///     Group 3 file joined) with the tags the original had.
    /// </summary>
    [Fact]
    public void ImagesSubsystem_ContainerMapping_Jpeg2000TiffAndCmykJpeg_RoundTripThroughExport()
    {
        // Arrange: a JP2 file with an alpha channel, a raw codestream, a Group 4 TIFF (black is zero), a two-dimensional
        // Group 3 TIFF with fill bits, a one-dimensional Group 3 TIFF with two strips, and an Adobe YCCK JPEG
        var jp2 = TestJpeg2000Builder.Jp2(16, 8, 4, channels: [(0, 0, 1), (1, 0, 2), (2, 0, 3), (3, 1, 0)]);
        var codestream = TestJpeg2000Builder.Codestream(16, 8, 3);
        byte[] g4Strip = [0x26, 0xA0, 0x3F, 0x00, 0x10, 0x01];
        byte[] g3Strip = [0x00, 0x18, 0xAA, 0x55, 0x00, 0x1B];
        byte[][] twoStrips = [[0x00, 0x18, 0x01, 0x02], [0x00, 0x10, 0x03]];
        var g4 = TestTiffBuilder.Ccitt(64, 32, 4, [g4Strip], photometric: 1);
        var g3 = TestTiffBuilder.Ccitt(64, 32, 3, [g3Strip], littleEndian: false, t4Options: 5);
        var g3Strips = TestTiffBuilder.Ccitt(64, 4, 3, twoStrips, t4Options: 0, rowsPerStrip: 2);
        var cmyk = TestJpegBuilder.Create(8, 8, 4, adobeTransform: 2);
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .DrawImage(PdfImage.FromJpeg2000(jp2), 0, 0, 16, 8)
            .DrawImage(PdfImage.FromJpeg2000(codestream), 20, 0, 16, 8)
            .DrawImage(PdfImage.FromTiff(g4), 40, 0, 32, 16)
            .DrawImage(PdfImage.FromTiff(g3), 80, 0, 64, 32)
            .DrawImage(PdfImage.FromTiff(g3Strips), 160, 0, 128, 8)
            .DrawImage(PdfImage.FromJpeg(cmyk), 300, 0, 8, 8)
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: export every image of the page
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var files = images.Select(image =>
        {
            Assert.True(image.TryExportFile(out var file, out var reason, TestContext.Current.CancellationToken), reason);
            return file;
        }).ToArray();

        // Assert: JPEG 2000 and the JPEG are the original files
        Assert.Equal(("image/jp2", ".jp2"), (files[0].MediaType, files[0].Extension));
        Assert.Equal(jp2, files[0].Data.ToArray());
        Assert.Equal(("image/x-jp2-codestream", ".j2k"), (files[1].MediaType, files[1].Extension));
        Assert.Equal(codestream, files[1].Data.ToArray());
        Assert.Equal(cmyk, files[5].Data.ToArray());

        // Assert: the Group 4 file has the original strip and tags, the resolution of the drawn size (2 pixels per point)
        var tiff4 = new TestTiffReader(files[2].Data.ToArray());
        Assert.Equal(("image/tiff", ".tif"), (files[2].MediaType, files[2].Extension));
        Assert.Equal(g4Strip, tiff4.GetStrips());
        Assert.Equal(new uint[] { 64, 32, 4, 1 }, new[] { tiff4.Get(256), tiff4.Get(257), tiff4.Get(259), tiff4.Get(262) });
        Assert.Equal(144.0, tiff4.GetResolution(282));

        // Assert: the two-dimensional Group 3 file keeps its options, and the two strips are one strip of joined data
        var tiff3 = new TestTiffReader(files[3].Data.ToArray());
        Assert.Equal(g3Strip, tiff3.GetStrips());
        Assert.Equal(new uint[] { 3, 5, 0 }, new[] { tiff3.Get(259), tiff3.Get(292), tiff3.Get(262) });
        var tiffStrips = new TestTiffReader(files[4].Data.ToArray());
        Assert.Equal([.. twoStrips.SelectMany(strip => strip)], tiffStrips.GetStrips());
        Assert.Equal(0u, tiffStrips.Get(292));
    }

    /// <summary>
    ///     Proves that corrupt image data is rejected as malformed and unsupported variants as unsupported, when the
    ///     image is created.
    /// </summary>
    [Fact]
    public void ImagesSubsystem_InvalidInput_CorruptAndUnsupported_Rejected()
    {
        // Arrange: a PNG with a damaged CRC, a truncated PNG, a PNG whose image data is not a zlib stream, an
        // arithmetic-coded JPEG, and a 12-bit JPEG
        var png = TestPngWriter.Write(3, 3, 2, 8, TestPngWriter.CreatePattern(3, 3, 3, 8));
        var badCrc = png.ToArray();
        badCrc[20] ^= 0xFF;
        var truncated = png[..^15];
        var notZlib = TestPngWriter.Assemble(
            TestPngWriter.Chunk("IHDR", TestPngWriter.Header(3, 3, 2, 8)),
            TestPngWriter.Chunk("IDAT", [1, 2, 3, 4]),
            TestPngWriter.Chunk("IEND", []));

        // Act / Assert: each is rejected with the documented exception
        Assert.Throws<PdfFormatException>(() => PdfImage.FromPng(badCrc));
        Assert.Throws<PdfFormatException>(() => PdfImage.FromPng(truncated));
        Assert.Throws<PdfFormatException>(() => PdfImage.FromPng(notZlib));
        Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromJpeg(TestJpegBuilder.Create(8, 8, 3, 0xC9)));
        Assert.Throws<PdfUnsupportedFeatureException>(
            () => PdfImage.FromJpeg(TestJpegBuilder.Create(8, 8, 3, 0xC1, 12)));
    }
}
