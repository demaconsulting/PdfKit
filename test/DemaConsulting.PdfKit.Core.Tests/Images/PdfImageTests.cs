using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Images;

/// <summary>
///     Unit tests for the <see cref="PdfImage"/> class.
/// </summary>
/// <remarks>
///     The inputs are synthetic JPEG marker streams, PNG files from the independent <see cref="TestPngWriter"/>, and
///     hand-made pixel buffers. The image XObjects are inspected through the internal hook that adds them to a
///     document, with <see cref="TestImageCollector"/> standing in for the document. The JPEG reader, PNG reader,
///     raw image encoder, and object model are documented dependencies used as they are; nothing is mocked.
/// </remarks>
public class PdfImageTests
{
    /// <summary>
    ///     Proves that a JPEG is embedded unchanged with the DCTDecode filter and its frame values.
    /// </summary>
    [Fact]
    public void PdfImage_FromJpeg_Rgb_EmbedsDataUnchanged()
    {
        // Arrange: a 64 × 48 RGB JPEG
        var data = TestJpegBuilder.Create(64, 48, 3);
        var collector = new TestImageCollector();

        // Act: create the image and add it
        var image = PdfImage.FromJpeg(data);
        var stream = collector.GetStream(image.AddTo(collector.Add));

        // Assert: the properties, and an image dictionary over the unchanged JPEG bytes
        Assert.Equal(64, image.Width);
        Assert.Equal(48, image.Height);
        Assert.Equal(8, image.BitsPerComponent);
        Assert.Equal(PdfImageColorSpace.DeviceRgb, image.ColorSpace);
        Assert.False(image.HasAlpha);
        Assert.False(image.HasColorKeyMask);
        Assert.Equal(new PdfName("XObject"), stream.Dictionary["Type"]);
        Assert.Equal(new PdfName("Image"), stream.Dictionary["Subtype"]);
        Assert.Equal(64, TestImageCollector.GetInteger(stream.Dictionary, "Width"));
        Assert.Equal(48, TestImageCollector.GetInteger(stream.Dictionary, "Height"));
        Assert.Equal(8, TestImageCollector.GetInteger(stream.Dictionary, "BitsPerComponent"));
        Assert.Equal(new PdfName("DeviceRGB"), stream.Dictionary["ColorSpace"]);
        Assert.Equal(new PdfName("DCTDecode"), stream.Dictionary["Filter"]);
        Assert.False(stream.Dictionary.ContainsKey("Decode"));
        Assert.Equal(data, stream.EncodedData.ToArray());
    }

    /// <summary>
    ///     Proves that the component count of a JPEG selects its color space, and only an Adobe CMYK JPEG gets the
    ///     inverting decode array.
    /// </summary>
    /// <param name="components">The number of components.</param>
    /// <param name="adobe">Whether the JPEG has an Adobe marker.</param>
    /// <param name="colorSpace">The expected color space name.</param>
    /// <param name="inverted">Whether the decode array is expected.</param>
    [Theory]
    [InlineData(1, false, "DeviceGray", false)]
    [InlineData(3, true, "DeviceRGB", false)]
    [InlineData(4, false, "DeviceCMYK", false)]
    [InlineData(4, true, "DeviceCMYK", true)]
    public void PdfImage_FromJpeg_ComponentCounts_SelectColorSpaceAndDecode(
        int components,
        bool adobe,
        string colorSpace,
        bool inverted)
    {
        // Arrange: a JPEG with the component count and optional Adobe marker
        var data = TestJpegBuilder.Create(8, 8, components, adobeTransform: adobe ? 2 : null);
        var collector = new TestImageCollector();

        // Act: create the image and add it
        var stream = collector.GetStream(PdfImage.FromJpeg(data).AddTo(collector.Add));

        // Assert: the color space and, for Adobe CMYK only, the inverting decode array
        Assert.Equal(new PdfName(colorSpace), stream.Dictionary["ColorSpace"]);
        Assert.Equal(inverted, stream.Dictionary.ContainsKey("Decode"));
        if (inverted)
        {
            Assert.Equal([1, 0, 1, 0, 1, 0, 1, 0], TestImageCollector.GetIntegers(stream.Dictionary["Decode"]));
        }
    }

    /// <summary>
    ///     Proves that the JPEG data is copied, so later changes to the caller's array do not change the image.
    /// </summary>
    [Fact]
    public void PdfImage_FromJpeg_ArrayChangedAfterwards_ImageUnchanged()
    {
        // Arrange: create an image, then overwrite the caller's array
        var data = TestJpegBuilder.Create(8, 8, 1);
        var original = data.ToArray();
        var image = PdfImage.FromJpeg(data);
        Array.Fill(data, (byte)0);
        var collector = new TestImageCollector();

        // Act: add the image
        var stream = collector.GetStream(image.AddTo(collector.Add));

        // Assert: the image holds the original bytes
        Assert.Equal(original, stream.EncodedData.ToArray());
    }

    /// <summary>
    ///     Proves that a JPEG is read from a stream, from its current position to its end, leaving it open.
    /// </summary>
    [Fact]
    public void PdfImage_FromJpeg_Stream_ReadsFromPosition()
    {
        // Arrange: a stream with two leading bytes before the JPEG
        var data = TestJpegBuilder.Create(30, 20, 3);
        using var stream = new MemoryStream([0, 0, .. data]);
        stream.Position = 2;

        // Act: create the image from the stream
        var image = PdfImage.FromJpeg(stream);

        // Assert: the JPEG was read and the stream is still usable
        Assert.Equal(30, image.Width);
        Assert.True(stream.CanRead);
    }

    /// <summary>
    ///     Proves that the Adobe APP14 transform of a three- or four-component JPEG becomes the
    ///     <c>/ColorTransform</c> decode parameter, and that a JPEG without the marker has no decode parameters.
    /// </summary>
    /// <param name="components">The number of components.</param>
    /// <param name="transform">The Adobe transform byte, or -1 for no marker.</param>
    /// <param name="expected">The expected <c>/ColorTransform</c>, or -1 for none.</param>
    [Theory]
    [InlineData(3, 0, 0)]
    [InlineData(3, 1, 1)]
    [InlineData(4, 0, 0)]
    [InlineData(4, 2, 1)]
    [InlineData(3, -1, -1)]
    [InlineData(4, -1, -1)]
    [InlineData(1, 0, -1)]
    public void PdfImage_FromJpeg_AdobeTransform_StatesColorTransform(int components, int transform, int expected)
    {
        // Arrange
        var data = TestJpegBuilder.Create(8, 8, components, adobeTransform: transform < 0 ? null : transform);
        var collector = new TestImageCollector();

        // Act
        var stream = collector.GetStream(PdfImage.FromJpeg(data).AddTo(collector.Add));

        // Assert
        if (expected < 0)
        {
            Assert.False(stream.Dictionary.ContainsKey(PdfNames.DecodeParms));
        }
        else
        {
            var parameters = Assert.IsType<PdfDictionary>(stream.Dictionary[PdfNames.DecodeParms]);
            Assert.Equal(expected, TestImageCollector.GetInteger(parameters, "ColorTransform"));
        }
    }

    /// <summary>
    ///     Proves that a JP2 file with a color specification becomes a <c>JPXDecode</c> image without
    ///     <c>/ColorSpace</c> and <c>/BitsPerComponent</c>, over the unchanged file, and that a file without one, and a
    ///     raw codestream, state the color space their channels imply.
    /// </summary>
    [Fact]
    public void PdfImage_FromJpeg2000_ColorSpecification_OmitsColorSpaceAndDepth()
    {
        // Arrange: a JP2 file with an sRGB specification, one without, a raw codestream, and a CMYK file
        var jp2 = TestJpeg2000Builder.Jp2(40, 30, 3, depth: 12);
        var noColor = TestJpeg2000Builder.Jp2(40, 30, 1, enumeratedColorSpace: null);
        var codestream = TestJpeg2000Builder.Codestream(41, 31, 3);
        var cmyk = TestJpeg2000Builder.Jp2(8, 8, 4, 12);
        var collector = new TestImageCollector();

        // Act
        var image = PdfImage.FromJpeg2000(jp2);
        var stream = collector.GetStream(image.AddTo(collector.Add));
        var noColorStream = collector.GetStream(PdfImage.FromJpeg2000(noColor).AddTo(collector.Add));
        var codestreamImage = PdfImage.FromJpeg2000(codestream);
        var codestreamStream = collector.GetStream(codestreamImage.AddTo(collector.Add));
        var cmykImage = PdfImage.FromJpeg2000(cmyk);

        // Assert: the properties, and the dictionary over the unchanged file
        Assert.Equal((40, 30, 12, PdfImageColorSpace.DeviceRgb, false), (image.Width, image.Height, image.BitsPerComponent, image.ColorSpace, image.HasAlpha));
        Assert.Equal(new PdfName("JPXDecode"), stream.Dictionary["Filter"]);
        Assert.Equal(40, TestImageCollector.GetInteger(stream.Dictionary, "Width"));
        Assert.Equal(30, TestImageCollector.GetInteger(stream.Dictionary, "Height"));
        Assert.False(stream.Dictionary.ContainsKey("ColorSpace"));
        Assert.False(stream.Dictionary.ContainsKey("BitsPerComponent"));
        Assert.False(stream.Dictionary.ContainsKey("SMaskInData"));
        Assert.False(stream.Dictionary.ContainsKey(PdfNames.DecodeParms));
        Assert.Equal(jp2, stream.EncodedData.ToArray());
        Assert.Equal(new PdfName("DeviceGray"), noColorStream.Dictionary["ColorSpace"]);
        Assert.False(noColorStream.Dictionary.ContainsKey("BitsPerComponent"));
        Assert.Equal((PdfImageColorSpace.DeviceRgb, 41, 31), (codestreamImage.ColorSpace, codestreamImage.Width, codestreamImage.Height));
        Assert.Equal(new PdfName("DeviceRGB"), codestreamStream.Dictionary["ColorSpace"]);
        Assert.Equal(codestream, codestreamStream.EncodedData.ToArray());
        Assert.Equal(PdfImageColorSpace.DeviceCmyk, cmykImage.ColorSpace);
    }

    /// <summary>
    ///     Proves that an opacity channel declared by the channel definition box becomes <c>/SMaskInData</c>, 1 for
    ///     straight and 2 for premultiplied opacity.
    /// </summary>
    /// <param name="type">The type of the alpha channel.</param>
    /// <param name="expected">The expected <c>/SMaskInData</c>.</param>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    public void PdfImage_FromJpeg2000_AlphaChannel_StatesSMaskInData(int type, int expected)
    {
        // Arrange: RGB plus alpha
        var data = TestJpeg2000Builder.Jp2(8, 8, 4, channels: [(0, 0, 1), (1, 0, 2), (2, 0, 3), (3, type, 0)]);
        var collector = new TestImageCollector();

        // Act
        var image = PdfImage.FromJpeg2000(data);
        var stream = collector.GetStream(image.AddTo(collector.Add));

        // Assert: an alpha image with the soft mask setting, and the RGB color space for its color channels
        Assert.True(image.HasAlpha);
        Assert.Equal(PdfImageColorSpace.DeviceRgb, image.ColorSpace);
        Assert.Equal(expected, TestImageCollector.GetInteger(stream.Dictionary, "SMaskInData"));
        Assert.False(stream.Dictionary.ContainsKey("SMask"));
    }

    /// <summary>
    ///     Proves that a JPEG 2000 image is read from a stream, and that malformed and unsupported data is rejected
    ///     with the exceptions and codes of the reader.
    /// </summary>
    [Fact]
    public void PdfImage_FromJpeg2000_StreamAndInvalidData_ReadOrThrow()
    {
        // Arrange
        var data = TestJpeg2000Builder.Jp2(12, 9, 1, 17);
        using var stream = new MemoryStream([0, .. data]);
        stream.Position = 1;

        // Act and assert
        var image = PdfImage.FromJpeg2000(stream);
        Assert.Equal((12, 9), (image.Width, image.Height));
        Assert.Throws<PdfFormatException>(() => PdfImage.FromJpeg2000([1, 2, 3]));
        var unsupported = Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromJpeg2000(TestJpeg2000Builder.Codestream(8, 8, 2)));
        Assert.Equal(PdfErrorCodes.ImageJpeg2000Unsupported, unsupported.Code);
        Assert.Throws<ArgumentNullException>(() => PdfImage.FromJpeg2000((Stream)null!));
    }

    /// <summary>
    ///     Proves that a single-strip Group 4 TIFF becomes a bilevel <c>CCITTFaxDecode</c> image over the unchanged strip
    ///     with the decode parameters of its tags, in both byte orders, and that a Group 3 TIFF with two-dimensional
    ///     coding and fill bits states them.
    /// </summary>
    [Fact]
    public void PdfImage_FromTiff_Ccitt_StatesDecodeParameters()
    {
        // Arrange: Group 4 in both byte orders (black is zero in one), and Group 3 with two-dimensional coding and fill bits
        byte[] strip = [0x00, 0x18, 0xAA, 0x55];
        var group4 = TestTiffBuilder.Ccitt(300, 200, 4, [strip], littleEndian: true);
        var group4Inverted = TestTiffBuilder.Ccitt(300, 200, 4, [strip], littleEndian: false, photometric: 1);
        var group3 = TestTiffBuilder.Ccitt(16, 4, 3, [strip], t4Options: 5);
        var collector = new TestImageCollector();

        // Act
        var image = PdfImage.FromTiff(group4);
        var stream = collector.GetStream(image.AddTo(collector.Add));
        var invertedStream = collector.GetStream(PdfImage.FromTiff(group4Inverted).AddTo(collector.Add));
        var group3Stream = collector.GetStream(PdfImage.FromTiff(group3).AddTo(collector.Add));

        // Assert: bilevel gray over the unchanged strip
        Assert.Equal((300, 200, 1, PdfImageColorSpace.DeviceGray, false), (image.Width, image.Height, image.BitsPerComponent, image.ColorSpace, image.HasAlpha));
        Assert.Equal(new PdfName("CCITTFaxDecode"), stream.Dictionary["Filter"]);
        Assert.Equal(new PdfName("DeviceGray"), stream.Dictionary["ColorSpace"]);
        Assert.Equal(1, TestImageCollector.GetInteger(stream.Dictionary, "BitsPerComponent"));
        Assert.Equal(strip, stream.EncodedData.ToArray());

        // Assert: Group 4 parameters, with black is one only for the photometric interpretation 1
        var parameters = Assert.IsType<PdfDictionary>(stream.Dictionary[PdfNames.DecodeParms]);
        Assert.Equal((-1, 300, 200), (TestImageCollector.GetInteger(parameters, "K"), TestImageCollector.GetInteger(parameters, "Columns"), TestImageCollector.GetInteger(parameters, "Rows")));
        Assert.Equal(PdfBoolean.False, parameters["EndOfBlock"]);
        Assert.False(parameters.ContainsKey("BlackIs1"));
        Assert.False(parameters.ContainsKey("EncodedByteAlign"));
        Assert.False(parameters.ContainsKey("EndOfLine"));
        var invertedParameters = Assert.IsType<PdfDictionary>(invertedStream.Dictionary[PdfNames.DecodeParms]);
        Assert.Equal(PdfBoolean.True, invertedParameters["BlackIs1"]);

        // Assert: Group 3 with two-dimensional coding, end-of-line codes, and byte alignment
        var group3Parameters = Assert.IsType<PdfDictionary>(group3Stream.Dictionary[PdfNames.DecodeParms]);
        Assert.Equal(4, TestImageCollector.GetInteger(group3Parameters, "K"));
        Assert.Equal(PdfBoolean.True, group3Parameters["EndOfLine"]);
        Assert.Equal(PdfBoolean.True, group3Parameters["EncodedByteAlign"]);
    }

    /// <summary>
    ///     Proves that a TIFF is read from a stream, and that other compressions, malformed data, and a null stream are
    ///     rejected with the exceptions and codes of the reader.
    /// </summary>
    [Fact]
    public void PdfImage_FromTiff_StreamAndInvalidData_ReadOrThrow()
    {
        // Arrange
        var data = TestTiffBuilder.Ccitt(16, 4, 4, [[1, 2, 3]]);
        using var stream = new MemoryStream([0, 0, .. data]);
        stream.Position = 2;
        var packBits = TestTiffBuilder.Ccitt(16, 4, 32773, [[1, 2, 3]]);

        // Act and assert
        Assert.Equal(16, PdfImage.FromTiff(stream).Width);
        Assert.Throws<PdfFormatException>(() => PdfImage.FromTiff([1, 2, 3]));
        var unsupported = Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromTiff(packBits));
        Assert.Equal(PdfErrorCodes.ImageTiffUnsupported, unsupported.Code);
        Assert.Throws<ArgumentNullException>(() => PdfImage.FromTiff((Stream)null!));
    }

    /// <summary>
    ///     Proves that null inputs and an unreadable stream are rejected.
    /// </summary>
    [Fact]
    public void PdfImage_Factories_InvalidInputs_ThrowArgumentExceptions()
    {
        // Arrange: a stream that cannot be read
        var closed = new MemoryStream();
        closed.Dispose();

        // Act / Assert: null streams and the closed stream are rejected, and a null array (an empty span) is malformed data
        Assert.Throws<PdfFormatException>(() => PdfImage.FromJpeg((byte[])null!));
        Assert.Throws<ArgumentNullException>(() => PdfImage.FromJpeg((Stream)null!));
        Assert.Throws<PdfFormatException>(() => PdfImage.FromPng((byte[])null!));
        Assert.Throws<ArgumentNullException>(() => PdfImage.FromPng((Stream)null!));
        Assert.Throws<ArgumentException>(() => PdfImage.FromPng(closed));
    }

    /// <summary>
    ///     Proves that malformed and unsupported image data surfaces as the documented exceptions at creation.
    /// </summary>
    [Fact]
    public void PdfImage_Factories_CorruptOrUnsupportedData_ThrowPdfExceptions()
    {
        // Arrange: a truncated JPEG, a lossless JPEG, a PNG with a broken signature, and a PNG with an alpha channel
        var truncated = TestJpegBuilder.Create(8, 8, 3)[..10];
        var lossless = TestJpegBuilder.Create(8, 8, 3, 0xC3);
        var png = TestPngWriter.Write(2, 2, 0, 8, TestPngWriter.CreatePattern(2, 2, 1, 8));
        png[1] = 0;
        var alphaPng = TestPngWriter.Write(2, 2, 6, 8, TestPngWriter.CreatePattern(2, 2, 4, 8));

        // Act / Assert: each is rejected with its exception type
        Assert.Throws<PdfFormatException>(() => PdfImage.FromJpeg(truncated));
        Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromJpeg(lossless));
        Assert.Throws<PdfFormatException>(() => PdfImage.FromPng(png));
        Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromPng(alphaPng));
    }

    /// <summary>
    ///     Proves that gray and RGB PNGs keep their bit depth and embed their image data unchanged, with the decode
    ///     parameters that reverse the PNG row filters.
    /// </summary>
    /// <param name="colorType">The PNG color type.</param>
    /// <param name="bitDepth">The PNG bit depth.</param>
    /// <param name="colorSpace">The expected color space.</param>
    /// <param name="colors">The expected number of samples per pixel.</param>
    [Theory]
    [InlineData(0, 1, PdfImageColorSpace.DeviceGray, 1)]
    [InlineData(0, 16, PdfImageColorSpace.DeviceGray, 1)]
    [InlineData(2, 8, PdfImageColorSpace.DeviceRgb, 3)]
    [InlineData(2, 16, PdfImageColorSpace.DeviceRgb, 3)]
    public void PdfImage_FromPng_GrayAndRgb_EmbedImageDataWithDecodeParms(
        int colorType,
        int bitDepth,
        PdfImageColorSpace colorSpace,
        int colors)
    {
        // Arrange: a 7 × 5 PNG
        var samples = TestPngWriter.CreatePattern(7, 5, TestPngWriter.GetChannels(colorType), bitDepth);
        var data = TestPngWriter.Write(7, 5, colorType, bitDepth, samples);
        var collector = new TestImageCollector();

        // Act: create the image and add it
        var image = PdfImage.FromPng(data);
        var stream = collector.GetStream(image.AddTo(collector.Add));

        // Assert: the depth and color space, the unchanged image data, and the PNG predictor parameters
        Assert.Equal(colorSpace, image.ColorSpace);
        Assert.Equal(bitDepth, image.BitsPerComponent);
        Assert.Equal(bitDepth, TestImageCollector.GetInteger(stream.Dictionary, "BitsPerComponent"));
        Assert.Equal(PdfNames.FlateDecode, stream.Dictionary[PdfNames.Filter]);
        Assert.Equal(TestPngWriter.ReadImageData(data), stream.EncodedData.ToArray());
        var parameters = Assert.IsType<PdfDictionary>(stream.Dictionary[PdfNames.DecodeParms]);
        Assert.Equal(15, TestImageCollector.GetInteger(parameters, "Predictor"));
        Assert.Equal(colors, TestImageCollector.GetInteger(parameters, "Colors"));
        Assert.Equal(bitDepth, TestImageCollector.GetInteger(parameters, "BitsPerComponent"));
        Assert.Equal(7, TestImageCollector.GetInteger(parameters, "Columns"));
        Assert.False(image.HasAlpha);
        Assert.Single(collector.Objects);
    }

    /// <summary>
    ///     Proves that the transparent key color of a gray or RGB PNG becomes a color key mask.
    /// </summary>
    /// <param name="colorType">The PNG color type.</param>
    /// <param name="key">The tRNS data.</param>
    /// <param name="mask">The expected mask ranges.</param>
    [Theory]
    [InlineData(0, new byte[] { 0, 9 }, new long[] { 9, 9 })]
    [InlineData(2, new byte[] { 0, 1, 0, 2, 0, 3 }, new long[] { 1, 1, 2, 2, 3, 3 })]
    public void PdfImage_FromPng_KeyColor_AddsColorKeyMask(int colorType, byte[] key, long[] mask)
    {
        // Arrange: an 8-bit PNG with a key color
        var samples = TestPngWriter.CreatePattern(3, 3, TestPngWriter.GetChannels(colorType), 8);
        var data = TestPngWriter.Write(3, 3, colorType, 8, samples, transparency: key);
        var collector = new TestImageCollector();

        // Act: create the image and add it
        var image = PdfImage.FromPng(data);
        var stream = collector.GetStream(image.AddTo(collector.Add));

        // Assert: a color key mask with the key as minimum and maximum of each component
        Assert.True(image.HasColorKeyMask);
        Assert.False(image.HasAlpha);
        Assert.Equal(mask, TestImageCollector.GetIntegers(stream.Dictionary["Mask"]));
    }

    /// <summary>
    ///     Proves that a key color beyond the bit depth, which matches no pixel, adds no mask.
    /// </summary>
    [Fact]
    public void PdfImage_FromPng_KeyBeyondBitDepth_AddsNoMask()
    {
        // Arrange: a 4-bit gray PNG whose key is 16
        var samples = TestPngWriter.CreatePattern(3, 3, 1, 4);
        var data = TestPngWriter.Write(3, 3, 0, 4, samples, transparency: [0, 16]);

        // Act: create the image
        var image = PdfImage.FromPng(data);

        // Assert: no mask
        Assert.False(image.HasColorKeyMask);
    }

    /// <summary>
    ///     Proves that a palette PNG becomes an indexed image over its image data, with its palette extended to every
    ///     index the bit depth can express, as a hexadecimal string.
    /// </summary>
    [Fact]
    public void PdfImage_FromPng_Palette_BecomesIndexedImage()
    {
        // Arrange: a 2-bit palette PNG with three entries
        byte[] palette = [255, 0, 0, 0, 255, 0, 0, 0, 255];
        var samples = TestPngWriter.CreateSamples(5, 2, 1, 2, (x, _, _) => x % 3);
        var data = TestPngWriter.Write(5, 2, 3, 2, samples, palette: palette);
        var collector = new TestImageCollector();

        // Act: create the image and add it
        var image = PdfImage.FromPng(data);
        var stream = collector.GetStream(image.AddTo(collector.Add));

        // Assert: [/Indexed /DeviceRGB 3 <palette + black>] with 2-bit indices and one color per pixel
        Assert.Equal(PdfImageColorSpace.Indexed, image.ColorSpace);
        Assert.Equal(2, image.BitsPerComponent);
        var colorSpace = Assert.IsType<PdfArray>(stream.Dictionary["ColorSpace"]);
        Assert.Equal(new PdfName("Indexed"), colorSpace[0]);
        Assert.Equal(new PdfName("DeviceRGB"), colorSpace[1]);
        Assert.Equal(3, Assert.IsType<PdfInteger>(colorSpace[2]).Value);
        var lookup = Assert.IsType<PdfString>(colorSpace[3]);
        Assert.Equal(PdfStringFormat.Hexadecimal, lookup.Format);
        Assert.Equal([.. palette, 0, 0, 0], lookup.Bytes.ToArray());
        Assert.Equal(TestPngWriter.ReadImageData(data), stream.EncodedData.ToArray());
        var parameters = Assert.IsType<PdfDictionary>(stream.Dictionary[PdfNames.DecodeParms]);
        Assert.Equal(1, TestImageCollector.GetInteger(parameters, "Colors"));
        Assert.Equal(2, TestImageCollector.GetInteger(parameters, "BitsPerComponent"));
        Assert.False(image.HasAlpha);
    }

    /// <summary>
    ///     Proves that fully transparent palette entries become a color key mask over their index range.
    /// </summary>
    [Fact]
    public void PdfImage_FromPng_TransparentPaletteEntries_AddsIndexMask()
    {
        // Arrange: a 1-bit palette PNG whose first entry is transparent
        var samples = TestPngWriter.CreateSamples(3, 2, 1, 1, (x, y, _) => (x + y) % 2);
        var data = TestPngWriter.Write(3, 2, 3, 1, samples, palette: [0, 0, 0, 255, 255, 255], transparency: [0]);
        var collector = new TestImageCollector();

        // Act: create the image and add it
        var image = PdfImage.FromPng(data);
        var stream = collector.GetStream(image.AddTo(collector.Add));

        // Assert: /Mask [0 0] on the indices, and no soft mask
        Assert.True(image.HasColorKeyMask);
        Assert.False(image.HasAlpha);
        Assert.Equal([0, 0], TestImageCollector.GetIntegers(stream.Dictionary["Mask"]));
        Assert.Single(collector.Objects);
    }

    /// <summary>
    ///     Proves that palette transparency in which every entry is fully opaque adds no mask.
    /// </summary>
    [Fact]
    public void PdfImage_FromPng_OpaquePaletteTransparency_AddsNoMask()
    {
        // Arrange: both entries of the transparency chunk are opaque
        var samples = TestPngWriter.CreateSamples(2, 2, 1, 8, (x, _, _) => x);
        var data = TestPngWriter.Write(2, 2, 3, 8, samples, palette: [1, 2, 3, 4, 5, 6], transparency: [255, 255]);

        // Act: create the image
        var image = PdfImage.FromPng(data);

        // Assert: no mask of either kind
        Assert.False(image.HasColorKeyMask);
        Assert.False(image.HasAlpha);
    }

    /// <summary>
    ///     Proves that PNGs whose pixels would have to be decoded are rejected through the public factory with the code
    ///     of their variant and a message that names the variant and the pixel factory.
    /// </summary>
    [Fact]
    public void PdfImage_FromPng_PixelDecodingRequired_ThrowsPdfUnsupportedFeatureException()
    {
        // Arrange: an RGBA PNG, an interlaced gray PNG, and a palette PNG with a half-transparent entry
        var rgba = TestPngWriter.Write(4, 3, 6, 8, TestPngWriter.CreatePattern(4, 3, 4, 8));
        var interlaced = TestPngWriter.Write(4, 3, 0, 8, TestPngWriter.CreatePattern(4, 3, 1, 8), interlaced: true);
        var halfTransparent = TestPngWriter.Write(2, 1, 3, 8, [0, 1], palette: [0, 0, 0, 9, 9, 9], transparency: [255, 128]);

        // Act / Assert: each is unsupported with its own code and names the pixel factory
        var alphaError = Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromPng(rgba));
        var interlaceError = Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromPng(interlaced));
        var paletteError = Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromPng(halfTransparent));
        Assert.Equal(PdfErrorCodes.ImagePngAlpha, alphaError.Code);
        Assert.Equal(PdfErrorCodes.ImagePngInterlaced, interlaceError.Code);
        Assert.Equal(PdfErrorCodes.ImagePngPaletteTransparency, paletteError.Code);
        Assert.Contains("alpha channel", alphaError.Message, StringComparison.Ordinal);
        Assert.Contains("Adam7-interlaced", interlaceError.Message, StringComparison.Ordinal);
        Assert.Contains("partially transparent", paletteError.Message, StringComparison.Ordinal);
        Assert.All(
            new[] { alphaError, interlaceError, paletteError },
            error =>
            {
                Assert.Contains("PdfImage.FromPixels", error.Message, StringComparison.Ordinal);
                Assert.DoesNotContain("CanvasNet", error.Message, StringComparison.Ordinal);
            });
    }

    /// <summary>
    ///     Proves that every accepted PNG color type and bit depth is embedded.
    /// </summary>
    /// <param name="colorType">The PNG color type.</param>
    /// <param name="bitDepth">The bit depth.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(0, 2)]
    [InlineData(0, 4)]
    [InlineData(0, 8)]
    [InlineData(0, 16)]
    [InlineData(2, 8)]
    [InlineData(2, 16)]
    [InlineData(3, 1)]
    [InlineData(3, 2)]
    [InlineData(3, 4)]
    [InlineData(3, 8)]
    public void PdfImage_FromPng_AcceptedColorTypesAndDepths_Embedded(int colorType, int bitDepth)
    {
        // Arrange: a PNG of the accepted combination
        var channels = TestPngWriter.GetChannels(colorType);
        var palette = colorType == 3 ? new byte[] { 0, 0, 0, 255, 255, 255 } : null;
        var data = TestPngWriter.Write(5, 4, colorType, bitDepth, TestPngWriter.CreatePattern(5, 4, channels, bitDepth), palette: palette);

        // Act: create the image
        var image = PdfImage.FromPng(data);

        // Assert: the size and bit depth are those of the PNG
        Assert.Equal((5, 4, bitDepth), (image.Width, image.Height, image.BitsPerComponent));
    }
    /// <summary>
    ///     Proves that a PNG is read from a stream.
    /// </summary>
    [Fact]
    public void PdfImage_FromPng_Stream_ReadsImage()
    {
        // Arrange: a PNG in a stream
        using var stream = new MemoryStream(TestPngWriter.Write(6, 2, 0, 8, TestPngWriter.CreatePattern(6, 2, 1, 8)));

        // Act: create the image
        var image = PdfImage.FromPng(stream);

        // Assert: the size
        Assert.Equal(6, image.Width);
        Assert.Equal(2, image.Height);
    }

    /// <summary>
    ///     Proves that raw pixel buffers become 8-bit gray or RGB images, with RGBA alpha as a soft mask.
    /// </summary>
    [Fact]
    public void PdfImage_FromPixels_Formats_MapToColorSpacesAndSoftMask()
    {
        // Arrange: a 2 × 1 buffer in each format
        var collector = new TestImageCollector();

        // Act: create the images and add the RGBA one
        var gray = PdfImage.FromPixels([1, 2], 2, 1, PdfPixelFormat.Gray8);
        var rgb = PdfImage.FromPixels([1, 2, 3, 4, 5, 6], 2, 1, PdfPixelFormat.Rgb24);
        var rgba = PdfImage.FromPixels([1, 2, 3, 0, 4, 5, 6, 200], 2, 1, PdfPixelFormat.Rgba32);
        var stream = collector.GetStream(rgba.AddTo(collector.Add));

        // Assert: color spaces, alpha, and the separated samples
        Assert.Equal(PdfImageColorSpace.DeviceGray, gray.ColorSpace);
        Assert.Equal(PdfImageColorSpace.DeviceRgb, rgb.ColorSpace);
        Assert.False(gray.HasAlpha || rgb.HasAlpha);
        Assert.True(rgba.HasAlpha);
        Assert.Equal(8, rgba.BitsPerComponent);
        Assert.Equal([1, 2, 3, 4, 5, 6], TestImageCollector.Inflate(stream));
        Assert.Equal([0, 200], TestImageCollector.Inflate(collector.GetStream(stream.Dictionary["SMask"])));
    }

    /// <summary>
    ///     Proves that a separate alpha buffer becomes an 8-bit soft mask, added before the image.
    /// </summary>
    [Fact]
    public void PdfImage_FromPixels_SeparateAlpha_AddsSoftMask()
    {
        // Arrange: two RGB pixels and their alphas
        var collector = new TestImageCollector();

        // Act: create the image and add it
        var image = PdfImage.FromPixels([1, 2, 3, 4, 5, 6], 2, 1, PdfPixelFormat.Rgb24, [0, 200]);
        var stream = collector.GetStream(image.AddTo(collector.Add));

        // Assert: an RGB image whose soft mask, object 1, holds the alphas
        Assert.Equal(PdfImageColorSpace.DeviceRgb, image.ColorSpace);
        Assert.True(image.HasAlpha);
        Assert.Equal(new PdfReference(1, 0), stream.Dictionary["SMask"]);
        var mask = collector.GetStream(stream.Dictionary["SMask"]);
        Assert.Equal(new PdfName("DeviceGray"), mask.Dictionary["ColorSpace"]);
        Assert.Equal(8, TestImageCollector.GetInteger(mask.Dictionary, "BitsPerComponent"));
        Assert.Equal([1, 2, 3, 4, 5, 6], TestImageCollector.Inflate(stream));
        Assert.Equal([0, 200], TestImageCollector.Inflate(mask));
    }

    /// <summary>
    ///     Proves that a fully opaque separate alpha buffer adds no soft mask.
    /// </summary>
    [Fact]
    public void PdfImage_FromPixels_OpaqueSeparateAlpha_AddsNoSoftMask()
    {
        // Arrange: a 2 × 1 gray buffer with opaque alpha
        var collector = new TestImageCollector();

        // Act: create the image and add it
        var image = PdfImage.FromPixels([10, 20], 2, 1, PdfPixelFormat.Gray8, [255, 255]);
        image.AddTo(collector.Add);

        // Assert: a gray image alone
        Assert.Equal(PdfImageColorSpace.DeviceGray, image.ColorSpace);
        Assert.False(image.HasAlpha);
        Assert.Single(collector.Objects);
    }

    /// <summary>
    ///     Proves that a separate alpha buffer of the wrong length, or with a format that already carries alpha, is
    ///     rejected.
    /// </summary>
    [Fact]
    public void PdfImage_FromPixels_SeparateAlphaInvalid_ThrowArgumentExceptions()
    {
        // Act: a short alpha buffer and an RGBA buffer with a separate alpha
        var shortAlpha = Assert.Throws<ArgumentException>(
            () => PdfImage.FromPixels([1, 2], 2, 1, PdfPixelFormat.Gray8, [0]));
        var rgba = Assert.Throws<ArgumentException>(
            () => PdfImage.FromPixels([1, 2, 3, 4], 1, 1, PdfPixelFormat.Rgba32, [0]));

        // Assert: each names the argument that is wrong
        Assert.Equal("alpha", shortAlpha.ParamName);
        Assert.Equal("format", rgba.ParamName);
    }
    /// <summary>
    ///     Proves that invalid pixel buffers are rejected.
    /// </summary>
    [Fact]
    public void PdfImage_FromPixels_InvalidArguments_ThrowArgumentExceptions()
    {
        // Act / Assert: a zero, negative, and non-positive width or height, and a short buffer
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfImage.FromPixels([1], 0, 1, PdfPixelFormat.Gray8));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfImage.FromPixels([1], -1, 1, PdfPixelFormat.Gray8));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfImage.FromPixels([1], 1, 0, PdfPixelFormat.Gray8));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfImage.FromPixels([1], 1, -1, PdfPixelFormat.Gray8));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfImage.FromPixels([1], int.MinValue, int.MinValue, PdfPixelFormat.Gray8));
        Assert.Throws<ArgumentException>(() => PdfImage.FromPixels([1, 2], 1, 1, PdfPixelFormat.Rgb24));
    }

    /// <summary>
    ///     Proves that each call adds new stream objects, so the image can be added to any number of documents.
    /// </summary>
    [Fact]
    public void PdfImage_AddTo_CalledTwice_AddsNewObjectsEachTime()
    {
        // Arrange: an RGBA image with a soft mask
        var image = PdfImage.FromPixels([1, 2, 3, 4], 1, 1, PdfPixelFormat.Rgba32);
        var collector = new TestImageCollector();

        // Act: add it twice
        var first = image.AddTo(collector.Add);
        var second = image.AddTo(collector.Add);

        // Assert: two images and two soft masks, distinct objects with equal data
        Assert.Equal(new PdfReference(2, 0), first);
        Assert.Equal(new PdfReference(4, 0), second);
        Assert.Equal(4, collector.Objects.Count);
        Assert.NotSame(collector.GetStream(first), collector.GetStream(second));
        Assert.Equal(collector.GetStream(first).EncodedData.ToArray(), collector.GetStream(second).EncodedData.ToArray());
    }

    /// <summary>
    ///     Proves that a null callback is rejected.
    /// </summary>
    [Fact]
    public void PdfImage_AddTo_NullCallback_ThrowsArgumentNullException()
    {
        // Arrange: any image
        var image = PdfImage.FromPixels([0], 1, 1, PdfPixelFormat.Gray8);

        // Act / Assert: the callback is required
        Assert.Throws<ArgumentNullException>(() => image.AddTo(null!));
    }
}
