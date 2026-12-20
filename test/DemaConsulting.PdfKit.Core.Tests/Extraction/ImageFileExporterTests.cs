using System.IO.Compression;
using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Images;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests for the ImageFileExporter unit: <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)"/>
///     and <see cref="PdfExportedImage"/>.
/// </summary>
/// <remarks>
///     Each test opens a hand-written one-page document (<see cref="ExtractionTestFile"/>) with an image XObject of its
///     case, extracts the image, and exports it. The exported files are checked with independent code: a chunk walk
///     with its own CRC-32 for PNG files and <see cref="TestTiffReader"/> for TIFF files; the compressed data in the
///     files is compared byte for byte with the stream data.
/// </remarks>
public class ImageFileExporterTests
{
    /// <summary>
    ///     The stream data of the 4 × 3 gray 8-bit images: a valid zlib stream of three rows with their filter types.
    /// </summary>
    private static readonly byte[] FlateData = Rows(1, 8);

    /// <summary>
    ///     A palette of four RGB entries: black, red, green, and blue.
    /// </summary>
    private const string RgbPalette = "<000000 FF0000 00FF00 0000FF>";

    /// <summary>
    ///     Proves that predicted Flate images of every supported color space and bit depth become PNG files whose
    ///     header describes the image and whose <c>IDAT</c> payload is the stream data, byte for byte, and that
    ///     PdfKit's own PNG reader accepts the file.
    /// </summary>
    /// <param name="colorSpace">The color space entry.</param>
    /// <param name="bitsPerComponent">The bit depth.</param>
    /// <param name="colors">The number of samples per pixel.</param>
    /// <param name="colorType">The expected PNG color type.</param>
    [Theory]
    [InlineData("/DeviceGray", 1, 1, 0)]
    [InlineData("/DeviceGray", 2, 1, 0)]
    [InlineData("/DeviceGray", 4, 1, 0)]
    [InlineData("/DeviceGray", 8, 1, 0)]
    [InlineData("/DeviceGray", 16, 1, 0)]
    [InlineData("/DeviceRGB", 8, 3, 2)]
    [InlineData("/DeviceRGB", 16, 3, 2)]
    [InlineData("[/Indexed /DeviceRGB 3 " + RgbPalette + "]", 1, 1, 3)]
    [InlineData("[/Indexed /DeviceRGB 3 " + RgbPalette + "]", 2, 1, 3)]
    [InlineData("[/Indexed /DeviceRGB 3 " + RgbPalette + "]", 4, 1, 3)]
    [InlineData("[/Indexed /DeviceRGB 3 " + RgbPalette + "]", 8, 1, 3)]
    public void ImageFileExporter_TryExportFile_PredictedFlate_PngWithUnchangedImageData(
        string colorSpace,
        int bitsPerComponent,
        int colors,
        int colorType)
    {
        // Arrange and act: export a 4 × 3 image
        var data = Rows(colors, bitsPerComponent);
        var (file, reason) = Export(Png(colorSpace, bitsPerComponent, colors), data);

        // Assert: a PNG with the header values and the stream as IDAT data
        Assert.Null(reason);
        Assert.NotNull(file);
        Assert.Equal(("image/png", ".png"), (file.MediaType, file.Extension));
        var chunks = ReadChunks(file.Data.ToArray());
        Assert.Equal((4, 3, bitsPerComponent, colorType), ReadHeader(chunks));
        Assert.Equal(data, TestPngWriter.ReadImageData(file.Data.ToArray()));
        Assert.Equal("IEND", chunks[^1].Type);

        // Assert: PdfKit's reader, which checks every CRC and the chunk order, accepts it and returns the same data
        var info = PngReader.Read(file.Data.Span);
        Assert.Equal((4, 3, colorType, bitsPerComponent, colors), (info.Width, info.Height, info.ColorType, info.BitDepth, info.Colors));
        Assert.Equal(data, info.ImageData);
    }

    /// <summary>
    ///     Proves that a Flate stream is split into chunks of at most 64 KiB whose data joins to the stream, and that a
    ///     stream larger than one decode chunk is validated without being held in memory.
    /// </summary>
    [Fact]
    public void ImageFileExporter_TryExportFile_LargeStream_SplitIntoImageDataChunks()
    {
        // Arrange: 40 000 rows of a 4-pixel gray image, 200 000 bytes of incompressible samples in stored blocks
        var raw = new byte[200_000];
        new Random(7).NextBytes(raw);
        for (var row = 0; row < 40_000; row++)
        {
            raw[row * 5] = (byte)(row % 5);
        }

        var data = TestEncoders.ZlibCompress(raw, CompressionLevel.NoCompression);

        // Act
        var (file, reason) = Export("/Width 4 /Height 40000 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode /DecodeParms << /Predictor 15 /Columns 4 >>", data);

        // Assert: four IDAT chunks (3 × 65 536 + the rest) that join to the stream
        Assert.Null(reason);
        var sizes = ReadChunks(file!.Data.ToArray()).Where(chunk => chunk.Type == "IDAT").Select(chunk => chunk.Data.Length).ToArray();
        Assert.Equal([65536, 65536, 65536, data.Length - (3 * 65536)], sizes);
        Assert.Equal(data, TestPngWriter.ReadImageData(file.Data.ToArray()));
    }

    /// <summary>
    ///     Proves that an indexed image becomes a palette PNG with a <c>PLTE</c> chunk of one entry per index the bit
    ///     depth can express: a gray base is written as RGB, and entries the palette lacks are black.
    /// </summary>
    [Fact]
    public void ImageFileExporter_TryExportFile_IndexedPalette_PlteExtendedAndGrayBasePadded()
    {
        // Act: an RGB palette of three entries at 2 bits, and a gray palette of three entries at 2 bits
        var (rgb, _) = Export(Png("[/Indexed /DeviceRGB 2 <010203 040506 070809>]", 2, 1), Rows(1, 2));
        var (gray, _) = Export(Png("[/Indexed /DeviceGray 2 <10 80 FF>]", 2, 1), Rows(1, 2));

        // Assert: four entries each; the fourth is black
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9, 0, 0, 0], ReadChunks(rgb!.Data.ToArray()).Single(chunk => chunk.Type == "PLTE").Data);
        Assert.Equal(
            [0x10, 0x10, 0x10, 0x80, 0x80, 0x80, 0xFF, 0xFF, 0xFF, 0, 0, 0],
            ReadChunks(gray!.Data.ToArray()).Single(chunk => chunk.Type == "PLTE").Data);
    }

    /// <summary>
    ///     Proves that a color key mask becomes a <c>tRNS</c> chunk: one key color for gray and RGB images and the
    ///     transparent index range of an indexed image; a key beyond the bit depth needs no chunk.
    /// </summary>
    /// <param name="colorSpace">The color space entry.</param>
    /// <param name="bitsPerComponent">The bit depth.</param>
    /// <param name="colors">The number of samples per pixel.</param>
    /// <param name="mask">The mask array.</param>
    /// <param name="expected">The expected <c>tRNS</c> data, or null for no chunk.</param>
    [Theory]
    [InlineData("/DeviceGray", 8, 1, "[5 5]", new byte[] { 0, 5 })]
    [InlineData("/DeviceGray", 16, 1, "[258 258]", new byte[] { 1, 2 })]
    [InlineData("/DeviceGray", 4, 1, "[16 16]", null)]
    [InlineData("/DeviceRGB", 8, 3, "[1 1 2 2 3 3]", new byte[] { 0, 1, 0, 2, 0, 3 })]
    [InlineData("[/Indexed /DeviceRGB 3 " + RgbPalette + "]", 2, 1, "[1 2]", new byte[] { 255, 0, 0 })]
    [InlineData("[/Indexed /DeviceRGB 3 " + RgbPalette + "]", 2, 1, "[0 0]", new byte[] { 0 })]
    public void ImageFileExporter_TryExportFile_ColorKeyMask_TransparencyChunk(
        string colorSpace,
        int bitsPerComponent,
        int colors,
        string mask,
        byte[]? expected)
    {
        // Act
        var data = Rows(colors, bitsPerComponent);
        var (file, reason) = Export(Png(colorSpace, bitsPerComponent, colors, $"/Mask {mask}"), data);

        // Assert
        Assert.Null(reason);
        var transparency = ReadChunks(file!.Data.ToArray()).Where(chunk => chunk.Type == "tRNS").Select(chunk => chunk.Data).SingleOrDefault();
        Assert.Equal(expected, transparency);
        Assert.Equal(data, PngReader.Read(file.Data.Span).ImageData);
    }

    /// <summary>
    ///     Proves that an ICC-based image with one or three components becomes a PNG with an <c>iCCP</c> chunk that
    ///     holds the decoded profile, compressed again, and that the profile may itself be filtered.
    /// </summary>
    /// <param name="components">The number of components of the profile.</param>
    /// <param name="signature">The data color space signature of the profile.</param>
    /// <param name="colorType">The expected PNG color type.</param>
    [Theory]
    [InlineData(1, "GRAY", 0)]
    [InlineData(3, "RGB ", 2)]
    public void ImageFileExporter_TryExportFile_IccBased_ProfileChunk(int components, string signature, int colorType)
    {
        // Arrange: a profile whose header names its color space, stored Flate-compressed
        var profile = CreateProfile(signature);

        // Act
        var (file, reason) = Export(
            Png("[/ICCBased 6 0 R]", 8, components),
            Rows(components, 8),
            builder => builder.Stream(6, $"/N {components} /Filter /FlateDecode", TestEncoders.ZlibCompress(profile)));

        // Assert: PNG color type, and an iCCP chunk named ICC with compression method 0 whose data inflates to the profile
        Assert.Null(reason);
        var chunks = ReadChunks(file!.Data.ToArray());
        Assert.Equal(colorType, ReadHeader(chunks).ColorType);
        var icc = chunks.Single(chunk => chunk.Type == "iCCP").Data;
        Assert.Equal("ICC", Encoding.Latin1.GetString(icc, 0, 3));
        Assert.Equal([0, 0], icc[3..5]);
        Assert.Equal(profile, Inflate(icc[5..]));
        Assert.True(chunks.FindIndex(chunk => chunk.Type == "iCCP") < chunks.FindIndex(chunk => chunk.Type == "IDAT"));
    }

    /// <summary>
    ///     Proves that ASCII filters before the Flate filter are removed and the data is exported as if it had never
    ///     had them, and that the image filter must be the last one.
    /// </summary>
    [Fact]
    public void ImageFileExporter_TryExportFile_AsciiFilters_RemovedBeforeExport()
    {
        // Arrange: the same predicted Flate data in ASCII hex, in ASCII 85 behind an abbreviated name, and in both
        var hex = Encoding.ASCII.GetBytes(Convert.ToHexString(FlateData) + ">");
        var a85 = TestEncoders.Ascii85Encode(FlateData);

        // Act
        var (viaHex, hexReason) = Export(Png("/DeviceGray", 8, 1, filter: "[/ASCIIHexDecode /FlateDecode]"), hex);
        var (viaA85, a85Reason) = Export(Png("/DeviceGray", 8, 1, filter: "[/A85 /Fl]"), a85);

        // Assert: both PNGs carry the original compressed data
        Assert.Null(hexReason);
        Assert.Null(a85Reason);
        Assert.Equal(FlateData, TestPngWriter.ReadImageData(viaHex!.Data.ToArray()));
        Assert.Equal(FlateData, TestPngWriter.ReadImageData(viaA85!.Data.ToArray()));
    }

    /// <summary>
    ///     Proves that images that need decoding or would lose information are refused, each with the code of its
    ///     reason, and that the method never throws.
    /// </summary>
    /// <param name="entries">The image dictionary entries.</param>
    /// <param name="expected">The expected reason.</param>
    [Theory]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode", PdfErrorCodes.ExportNeedsDecode)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode /DecodeParms << /Predictor 2 /Colors 1 /Columns 4 >>", PdfErrorCodes.ExportNeedsDecode)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /LZWDecode", PdfErrorCodes.ExportNeedsDecode)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /RunLengthDecode", PdfErrorCodes.ExportNeedsDecode)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /BrotliDecode", PdfErrorCodes.ExportNeedsDecode)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 1 /Filter /JBIG2Decode", PdfErrorCodes.ExportNeedsDecode)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8", PdfErrorCodes.ExportNeedsDecode)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /ASCIIHexDecode", PdfErrorCodes.ExportNeedsDecode)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter [/FlateDecode /DCTDecode]", PdfErrorCodes.ExportFilterChain)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter [/LZWDecode /FlateDecode]", PdfErrorCodes.ExportFilterChain)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /Bogus", PdfErrorCodes.ExportFilterChain)]
    [InlineData("/Width 4 /Height 3 /ImageMask true /BitsPerComponent 1 /Filter /CCITTFaxDecode", PdfErrorCodes.ExportImageMask)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /SMask 6 0 R /Filter /FlateDecode /DecodeParms << /Predictor 15 /Columns 4 >>", PdfErrorCodes.ExportSoftMask)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /SMaskInData 1 /Filter /FlateDecode /DecodeParms << /Predictor 15 /Columns 4 >>", PdfErrorCodes.ExportSoftMask)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Mask 6 0 R /Filter /FlateDecode /DecodeParms << /Predictor 15 /Columns 4 >>", PdfErrorCodes.ExportMask)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Mask [1 3] /Filter /FlateDecode /DecodeParms << /Predictor 15 /Columns 4 >>", PdfErrorCodes.ExportMask)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Decode [1 0] /Filter /FlateDecode /DecodeParms << /Predictor 15 /Columns 4 >>", PdfErrorCodes.ExportDecodeArray)]
    [InlineData("/Width 4 /Height 3 /ColorSpace [/Indexed /DeviceRGB 1 <000000FFFFFF>] /BitsPerComponent 1 /Decode [1 0] /Filter /FlateDecode /DecodeParms << /Predictor 15 /Columns 4 >>", PdfErrorCodes.ExportDecodeArray)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceCMYK /BitsPerComponent 8 /Filter /FlateDecode /DecodeParms << /Predictor 15 /Colors 4 /Columns 4 >>", PdfErrorCodes.ExportUnsupportedColorSpace)]
    [InlineData("/Width 4 /Height 3 /ColorSpace [/Lab << /WhitePoint [1 1 1] >>] /BitsPerComponent 8 /Filter /FlateDecode /DecodeParms << /Predictor 15 /Colors 3 /Columns 4 >>", PdfErrorCodes.ExportUnsupportedColorSpace)]
    [InlineData("/Width 4 /Height 3 /ColorSpace [/CalRGB << /WhitePoint [1 1 1] >>] /BitsPerComponent 8 /Filter /FlateDecode /DecodeParms << /Predictor 15 /Colors 3 /Columns 4 >>", PdfErrorCodes.ExportUnsupportedColorSpace)]
    [InlineData("/Width 4 /Height 3 /ColorSpace [/Indexed [/CalRGB << /WhitePoint [1 1 1] >>] 1 <000000FFFFFF>] /BitsPerComponent 1 /Filter /FlateDecode /DecodeParms << /Predictor 15 /Columns 4 >>", PdfErrorCodes.ExportUnsupportedColorSpace)]
    [InlineData("/Width 4 /Height 3 /ColorSpace [/Indexed /DeviceCMYK 1 <0000000000000000>] /BitsPerComponent 1 /Filter /FlateDecode /DecodeParms << /Predictor 15 /Columns 4 >>", PdfErrorCodes.ExportUnsupportedColorSpace)]
    [InlineData("/Width 4 /Height 3 /BitsPerComponent 8 /Filter /FlateDecode /DecodeParms << /Predictor 15 /Columns 4 >>", PdfErrorCodes.ExportUnsupportedColorSpace)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceRGB /BitsPerComponent 4 /Filter /FlateDecode /DecodeParms << /Predictor 15 /Colors 3 /BitsPerComponent 4 /Columns 4 >>", PdfErrorCodes.ExportUnsupportedBitDepth)]
    [InlineData("/Width 4 /Height 3 /ColorSpace [/Indexed /DeviceRGB 1 <000000FFFFFF>] /BitsPerComponent 16 /Filter /FlateDecode /DecodeParms << /Predictor 15 /BitsPerComponent 16 /Columns 4 >>", PdfErrorCodes.ExportUnsupportedBitDepth)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /Filter /FlateDecode /DecodeParms << /Predictor 15 /Columns 4 >>", PdfErrorCodes.ExportUnsupportedBitDepth)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode /DecodeParms << /Predictor 15 /Columns 5 >>", PdfErrorCodes.ExportParameterMismatch)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode /DecodeParms << /Predictor 15 >>", PdfErrorCodes.ExportParameterMismatch)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode /DecodeParms << /Predictor 15 /Colors 3 /Columns 4 >>", PdfErrorCodes.ExportParameterMismatch)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode /DecodeParms << /Predictor 15 /BitsPerComponent 4 /Columns 4 >>", PdfErrorCodes.ExportParameterMismatch)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode /DecodeParms << /Predictor (x) /Columns 4 >>", PdfErrorCodes.ExportInvalidData)]
    [InlineData("/Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter [/ASCII85Decode /FlateDecode] /DecodeParms [null << /Predictor 15 /Columns 4 >>]", PdfErrorCodes.ExportInvalidData)]
    public void ImageFileExporter_TryExportFile_NeedsDecodeOrLosesInformation_ReasonCode(string entries, string expected)
    {
        // Arrange: a stencil-mask case has no color space; the others carry data that is never inflated. Objects 6
        // is a mask image for the mask cases.
        var data = entries.Contains("ASCII85Decode", StringComparison.Ordinal) ? "vvvvv~>"u8.ToArray() : FlateData;

        // Act
        var (file, reason) = Export(entries, data, builder => builder.Stream(6, "/Type /XObject /Subtype /Image /Width 4 /Height 3 /ColorSpace /DeviceGray /BitsPerComponent 8", [1, 2, 3]));

        // Assert: refused with the code, and no file
        Assert.Null(file);
        Assert.Equal(expected, reason);
    }

    /// <summary>
    ///     Proves that a profile that does not fit the image is refused: four components, a color space signature that
    ///     does not match the component count, and a range that changes the default decode array.
    /// </summary>
    [Fact]
    public void ImageFileExporter_TryExportFile_IccBasedMismatches_Refused()
    {
        // Act: N 4, a gray profile for three components, a short profile, and a non-default range
        var (_, four) = Export(Png("[/ICCBased 6 0 R]", 8, 4), FlateData, builder => builder.Stream(6, "/N 4", CreateProfile("CMYK")));
        var (_, mismatch) = Export(Png("[/ICCBased 6 0 R]", 8, 3), FlateData, builder => builder.Stream(6, "/N 3", CreateProfile("GRAY")));
        var (_, shortProfile) = Export(Png("[/ICCBased 6 0 R]", 8, 3), FlateData, builder => builder.Stream(6, "/N 3", [1, 2, 3]));
        var (_, range) = Export(Png("[/ICCBased 6 0 R]", 8, 3), FlateData, builder => builder.Stream(6, "/N 3 /Range [0 255 0 255 0 255]", CreateProfile("RGB ")));

        // Assert
        Assert.Equal(PdfErrorCodes.ExportUnsupportedColorSpace, four);
        Assert.Equal(PdfErrorCodes.ExportUnsupportedColorSpace, mismatch);
        Assert.Equal(PdfErrorCodes.ExportUnsupportedColorSpace, shortProfile);
        Assert.Equal(PdfErrorCodes.ExportDecodeArray, range);
    }

    /// <summary>
    ///     Proves that data that does not start with a zlib header is refused, rather than written into a PNG.
    /// </summary>
    [Fact]
    public void ImageFileExporter_TryExportFile_NotZlibData_InvalidData()
    {
        // Act
        var (file, reason) = Export(Png("/DeviceGray", 8, 1), [1, 2, 3, 4]);

        // Assert
        Assert.Null(file);
        Assert.Equal(PdfErrorCodes.ExportInvalidData, reason);
    }

    /// <summary>
    ///     Proves that a JPEG image is exported as the stream bytes, also behind an ASCII filter, with its default
    ///     decode array.
    /// </summary>
    [Fact]
    public void ImageFileExporter_TryExportFile_Jpeg_StreamUnchanged()
    {
        // Arrange: an RGB JPEG, plainly and in ASCII hex
        var jpeg = TestJpegBuilder.Create(8, 4, 3);
        var hex = Encoding.ASCII.GetBytes(Convert.ToHexString(jpeg) + ">");

        // Act
        var (plain, plainReason) = Export("/Width 8 /Height 4 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Decode [0 1 0 1 0 1] /Filter /DCTDecode", jpeg);
        var (wrapped, wrappedReason) = Export("/Width 8 /Height 4 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter [/AHx /DCT]", hex);

        // Assert: the JPEG file, byte for byte
        Assert.Null(plainReason);
        Assert.Null(wrappedReason);
        Assert.Equal(("image/jpeg", ".jpg"), (plain!.MediaType, plain.Extension));
        Assert.Equal(jpeg, plain.Data.ToArray());
        Assert.Equal(jpeg, wrapped!.Data.ToArray());
    }

    /// <summary>
    ///     Proves that the inverting decode array of an Adobe CMYK JPEG is the one non-default decode array a JPEG
    ///     export accepts, and that every other non-default array, and the same array without an Adobe marker, is
    ///     refused.
    /// </summary>
    [Fact]
    public void ImageFileExporter_TryExportFile_JpegDecodeArray_OnlyAdobeInversionAccepted()
    {
        // Arrange: CMYK JPEGs with and without the Adobe marker, and an RGB JPEG
        var adobe = TestJpegBuilder.Create(8, 4, 4, adobeTransform: 2);
        var plainCmyk = TestJpegBuilder.Create(8, 4, 4);
        var rgb = TestJpegBuilder.Create(8, 4, 3);
        const string cmyk = "/Width 8 /Height 4 /ColorSpace /DeviceCMYK /BitsPerComponent 8 /Filter /DCTDecode";

        // Act
        var (inverted, invertedReason) = Export(cmyk + " /Decode [1 0 1 0 1 0 1 0]", adobe);
        var (unmarked, unmarkedReason) = Export(cmyk + " /Decode [1 0 1 0 1 0 1 0]", plainCmyk);
        var (other, otherReason) = Export(cmyk + " /Decode [0 1 0 1 0 1 1 0]", adobe);
        var (rgbInverted, rgbReason) = Export("/Width 8 /Height 4 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Decode [1 0 1 0 1 0] /Filter /DCTDecode", rgb);

        // Assert
        Assert.Null(invertedReason);
        Assert.Equal(adobe, inverted!.Data.ToArray());
        Assert.Null(unmarked);
        Assert.Equal(PdfErrorCodes.ExportDecodeArray, unmarkedReason);
        Assert.Null(other);
        Assert.Equal(PdfErrorCodes.ExportDecodeArray, otherReason);
        Assert.Null(rgbInverted);
        Assert.Equal(PdfErrorCodes.ExportDecodeArray, rgbReason);
    }

    /// <summary>
    ///     Proves that a JPEG export is refused for a color space the file cannot carry, a component count that differs
    ///     from the JPEG's, a color transform parameter that disagrees with the JPEG data, a color key mask, and data
    ///     that is not a JPEG.
    /// </summary>
    [Fact]
    public void ImageFileExporter_TryExportFile_JpegMismatches_Refused()
    {
        // Arrange
        var rgb = TestJpegBuilder.Create(8, 4, 3);
        var adobeRgb = TestJpegBuilder.Create(8, 4, 3, adobeTransform: 0);
        const string entries = "/Width 8 /Height 4 /BitsPerComponent 8 /Filter /DCTDecode";

        // Act
        var (_, calibrated) = Export(entries + " /ColorSpace [/CalRGB << /WhitePoint [1 1 1] >>]", rgb);
        var (_, count) = Export(entries + " /ColorSpace /DeviceGray", rgb);
        var (_, transform) = Export(entries + " /ColorSpace /DeviceRGB /DecodeParms << /ColorTransform 0 >>", rgb);
        var (okTransform, okTransformReason) = Export(entries + " /ColorSpace /DeviceRGB /DecodeParms << /ColorTransform 1 >>", rgb);
        var (adobeOverrides, adobeReason) = Export(entries + " /ColorSpace /DeviceRGB /DecodeParms << /ColorTransform 1 >>", adobeRgb);
        var (_, keyed) = Export(entries + " /ColorSpace /DeviceRGB /Mask [0 0 0 0 0 0]", rgb);
        var (_, notJpeg) = Export(entries + " /ColorSpace /DeviceRGB", [1, 2, 3, 4]);
        var (_, brokenJpeg) = Export(entries + " /ColorSpace /DeviceRGB", [0xFF, 0xD8, 0xFF]);

        // Assert
        Assert.Equal(PdfErrorCodes.ExportUnsupportedColorSpace, calibrated);
        Assert.Equal(PdfErrorCodes.ExportUnsupportedColorSpace, count);
        Assert.Equal(PdfErrorCodes.ExportParameterMismatch, transform);
        Assert.Null(okTransformReason);
        Assert.NotNull(okTransform);
        Assert.Null(adobeReason);
        Assert.NotNull(adobeOverrides);
        Assert.Equal(PdfErrorCodes.ExportMask, keyed);
        Assert.Equal(PdfErrorCodes.ExportInvalidData, notJpeg);
        Assert.Equal(PdfErrorCodes.ExportInvalidData, brokenJpeg);
    }

    /// <summary>
    ///     Proves that JPEG 2000 data is exported unchanged as a JP2 file when it starts with the signature box and as
    ///     a codestream otherwise, with its alpha channel (<c>/SMaskInData</c>) kept, and that unknown data, a soft
    ///     mask, and a color key mask are refused.
    /// </summary>
    [Fact]
    public void ImageFileExporter_TryExportFile_Jpeg2000_StreamUnchanged()
    {
        // Arrange: a JP2 file start, a codestream start, and neither
        byte[] jp2 = [0, 0, 0, 0x0C, 0x6A, 0x50, 0x20, 0x20, 0x0D, 0x0A, 0x87, 0x0A, 1, 2, 3];
        byte[] codestream = [0xFF, 0x4F, 0xFF, 0x51, 9, 8, 7];
        const string entries = "/Width 8 /Height 4 /Filter /JPXDecode";

        // Act
        var (file, fileReason) = Export(entries + " /SMaskInData 1", jp2);
        var (stream, streamReason) = Export(entries + " /ColorSpace /DeviceRGB /Decode [1 0 1 0 1 0]", codestream);
        var (_, unknown) = Export(entries, [1, 2, 3, 4]);
        var (_, softMask) = Export(entries + " /SMask 6 0 R", jp2, builder => builder.Stream(6, "/Type /XObject /Subtype /Image /Width 8 /Height 4 /ColorSpace /DeviceGray /BitsPerComponent 8", [1]));
        var (_, keyed) = Export(entries + " /Mask [0 0]", jp2);

        // Assert
        Assert.Null(fileReason);
        Assert.Equal(("image/jp2", ".jp2"), (file!.MediaType, file.Extension));
        Assert.Equal(jp2, file.Data.ToArray());
        Assert.Null(streamReason);
        Assert.Equal(("image/x-jp2-codestream", ".j2k"), (stream!.MediaType, stream.Extension));
        Assert.Equal(codestream, stream.Data.ToArray());
        Assert.Equal(PdfErrorCodes.ExportInvalidData, unknown);
        Assert.Equal(PdfErrorCodes.ExportSoftMask, softMask);
        Assert.Equal(PdfErrorCodes.ExportMask, keyed);
    }

    /// <summary>
    ///     Proves that CCITT data becomes a baseline TIFF with one strip that holds the stream unchanged, with the
    ///     compression, options, and photometric interpretation the parameters call for, and the size from the image.
    /// </summary>
    /// <param name="parameters">The <c>/DecodeParms</c> entries.</param>
    /// <param name="decode">The <c>/Decode</c> entry, or empty.</param>
    /// <param name="compression">The expected <c>Compression</c>.</param>
    /// <param name="options">The expected <c>T4Options</c> (Group 3) or <c>T6Options</c> (Group 4).</param>
    /// <param name="photometric">The expected <c>PhotometricInterpretation</c>.</param>
    [Theory]
    [InlineData("/K -1 /Columns 16", "", 4, 0, 0)]
    [InlineData("/K -1 /Columns 16 /BlackIs1 true", "", 4, 0, 1)]
    [InlineData("/K -1 /Columns 16", "/Decode [1 0]", 4, 0, 1)]
    [InlineData("/K -1 /Columns 16 /BlackIs1 true", "/Decode [1 0]", 4, 0, 0)]
    [InlineData("/K -1 /Columns 16", "/Decode [0 1]", 4, 0, 0)]
    [InlineData("/K 0 /Columns 16 /EndOfLine true", "", 3, 0, 0)]
    [InlineData("/K 4 /Columns 16 /EndOfLine true", "", 3, 1, 0)]
    [InlineData("/K 0 /Columns 16 /EndOfLine true /EncodedByteAlign true", "", 3, 4, 0)]
    [InlineData("/K 2 /Columns 16 /EndOfLine true /EncodedByteAlign true", "", 3, 5, 0)]
    public void ImageFileExporter_TryExportFile_Ccitt_TiffWithUnchangedStrip(
        string parameters,
        string decode,
        int compression,
        int options,
        int photometric)
    {
        // Arrange: CCITT data that starts like an end-of-line code (for the Group 3 cases without checking)
        byte[] data = [0x00, 0x1A, 0x55, 0xAA, 0x12, 0x34];

        // Act: a 16 × 8 image drawn 72 × 36 points
        var (file, reason) = Export(
            $"/Width 16 /Height 8 /ColorSpace /DeviceGray /BitsPerComponent 1 {decode} /Filter /CCITTFaxDecode /DecodeParms << {parameters} >>",
            data);

        // Assert: little-endian TIFF with the tags, one strip with the stream, and a resolution from the drawn size
        Assert.Null(reason);
        Assert.Equal(("image/tiff", ".tif"), (file!.MediaType, file.Extension));
        var bytes = file.Data.ToArray();
        Assert.Equal("II"u8.ToArray(), bytes[..2]);
        var tiff = new TestTiffReader(bytes);
        Assert.Equal(0u, tiff.NextDirectory);
        Assert.Equal(tiff.Tags.Order(), tiff.Tags);
        Assert.Equal(
            new uint[] { 16, 8, 1, (uint)compression, (uint)photometric, 1, 8 },
            new[] { tiff.Get(256), tiff.Get(257), tiff.Get(258), tiff.Get(259), tiff.Get(262), tiff.Get(277), tiff.Get(278) });
        Assert.Equal(compression == 3, tiff.Has(292));
        Assert.Equal(compression == 4, tiff.Has(293));
        Assert.Equal((uint)options, tiff.Get(compression == 3 ? 292 : 293));
        Assert.Equal(2u, tiff.Get(296));
        Assert.Equal(data, tiff.GetStrips());
        Assert.Equal((uint)data.Length, tiff.Get(279));
        Assert.Equal((16.0, 16.0), (tiff.GetResolution(282), tiff.GetResolution(283)));
    }

    /// <summary>
    ///     Proves that a TIFF is made from Group 3 data without the <c>/EndOfLine</c> flag when the data starts with an
    ///     end-of-line code, takes its length from <c>/Rows</c> when the dictionary has no height, and uses 72 pixels
    ///     per inch for an image that is not drawn.
    /// </summary>
    [Fact]
    public void ImageFileExporter_TryExportFile_CcittDefaults_LengthFromRowsAndDefaultResolution()
    {
        // Arrange: Group 3 data that starts with an end-of-line code, no /Height, and an image that is not drawn
        byte[] data = [0x00, 0x18, 0x55];
        using var document = ExtractionTestFile.Open(
            string.Empty,
            "/XObject << /Im0 5 0 R >>",
            objects: builder => builder.Stream(5, "/Type /XObject /Subtype /Image /Width 16 /ColorSpace /DeviceGray /BitsPerComponent 1 /Filter /CCITTFaxDecode /DecodeParms << /K 0 /Columns 16 /Rows 9 >>", data));
        var image = Assert.Single(PdfImageExtractor.Extract(document.Pages[0], new PdfImageExtractionOptions { IncludeUndrawnImages = true }, TestContext.Current.CancellationToken));

        // Act
        var ok = image.TryExportFile(out var file, out var reason, TestContext.Current.CancellationToken);

        // Assert: length 9 from /Rows, and 72 pixels per inch for want of a placement
        Assert.True(ok);
        Assert.Null(reason);
        var tiff = new TestTiffReader(file!.Data.ToArray());
        Assert.Equal(9u, tiff.Get(257));
        Assert.Equal(72.0, tiff.GetResolution(282));
        Assert.Equal(72.0, tiff.GetResolution(283));
        Assert.Equal(0u, tiff.Get(262));
    }

    /// <summary>
    ///     Proves that CCITT images the TIFF format cannot describe, or that lack information, are refused with the
    ///     code of the reason.
    /// </summary>
    /// <param name="entries">The image dictionary entries.</param>
    /// <param name="expected">The expected reason.</param>
    [Theory]
    [InlineData("/Width 16 /Height 8 /ColorSpace /DeviceGray /BitsPerComponent 1 /Filter /CCITTFaxDecode /DecodeParms << /K -1 /Columns 16 /EncodedByteAlign true >>", PdfErrorCodes.ExportUnsupportedCcitt)]
    [InlineData("/Width 16 /Height 8 /ColorSpace /DeviceGray /BitsPerComponent 1 /Filter /CCITTFaxDecode /DecodeParms << /K 0 /Columns 16 >>", PdfErrorCodes.ExportUnsupportedCcitt)]
    [InlineData("/Width 16 /Height 8 /ColorSpace /DeviceGray /BitsPerComponent 1 /Filter /CCITTFaxDecode /DecodeParms << /K -1 >>", PdfErrorCodes.ExportParameterMismatch)]
    [InlineData("/Width 16 /Height 8 /ColorSpace /DeviceGray /BitsPerComponent 1 /Filter /CCITTFaxDecode /DecodeParms << /K -1 /Columns 16 /Rows 7 >>", PdfErrorCodes.ExportParameterMismatch)]
    [InlineData("/Width 16 /ColorSpace /DeviceGray /BitsPerComponent 1 /Filter /CCITTFaxDecode /DecodeParms << /K -1 /Columns 16 >>", PdfErrorCodes.ExportUnknownSize)]
    [InlineData("/Width 16 /Height 8 /ColorSpace /DeviceRGB /BitsPerComponent 1 /Filter /CCITTFaxDecode /DecodeParms << /K -1 /Columns 16 >>", PdfErrorCodes.ExportUnsupportedColorSpace)]
    [InlineData("/Width 16 /Height 8 /ColorSpace [/Indexed /DeviceRGB 1 <000000FF0000>] /BitsPerComponent 1 /Filter /CCITTFaxDecode /DecodeParms << /K -1 /Columns 16 >>", PdfErrorCodes.ExportUnsupportedColorSpace)]
    [InlineData("/Width 16 /Height 8 /ColorSpace /DeviceGray /BitsPerComponent 2 /Filter /CCITTFaxDecode /DecodeParms << /K -1 /Columns 16 >>", PdfErrorCodes.ExportUnsupportedBitDepth)]
    [InlineData("/Width 16 /Height 8 /ColorSpace /DeviceGray /BitsPerComponent 1 /Decode [0 0.5] /Filter /CCITTFaxDecode /DecodeParms << /K -1 /Columns 16 >>", PdfErrorCodes.ExportDecodeArray)]
    [InlineData("/Width 16 /Height 8 /ColorSpace /DeviceGray /BitsPerComponent 1 /Mask [0 0] /Filter /CCITTFaxDecode /DecodeParms << /K -1 /Columns 16 >>", PdfErrorCodes.ExportMask)]
    [InlineData("/Width 16 /Height 8 /ColorSpace /DeviceGray /BitsPerComponent 1 /Filter /CCITTFaxDecode /DecodeParms << /K (a) /Columns 16 >>", PdfErrorCodes.ExportInvalidData)]
    [InlineData("/Width 16 /Height 8 /ColorSpace /DeviceGray /BitsPerComponent 1 /Filter /CCITTFaxDecode /DecodeParms << /K -1 /Columns 16 /BlackIs1 3 >>", PdfErrorCodes.ExportInvalidData)]
    public void ImageFileExporter_TryExportFile_CcittThatTiffCannotDescribe_ReasonCode(string entries, string expected)
    {
        // Act
        var (file, reason) = Export(entries, [0x55, 0x00, 0x1A]);

        // Assert
        Assert.Null(file);
        Assert.Equal(expected, reason);
    }

    /// <summary>
    ///     Proves that an image listed from an inline image, which has expanded keys and no stream object, is exported
    ///     like an image XObject.
    /// </summary>
    [Fact]
    public void ImageFileExporter_TryExportFile_InlineImage_Exported()
    {
        // Arrange: an inline image with an abbreviated predicted Flate filter; the sample data is a zlib stream
        var content = Encoding.Latin1.GetBytes("q 20 0 0 10 0 0 cm BI /W 4 /H 3 /CS /G /BPC 8 /F /Fl /DP << /Predictor 15 /Columns 4 >> ID ")
            .Concat(FlateData).Concat(Encoding.Latin1.GetBytes("\nEI Q")).ToArray();
        using var document = ExtractionTestFile.Open(content);
        var image = Assert.Single(PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken));

        // Act
        var ok = image.TryExportFile(out var file, out var reason, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(ok);
        Assert.Null(reason);
        Assert.Equal(FlateData, TestPngWriter.ReadImageData(file!.Data.ToArray()));
    }

    /// <summary>
    ///     Proves that a Flate stream that is a complete zlib stream of exactly the rows of the image, with valid
    ///     filter types, is exported, and that damage in the compressed data is refused with <c>export.corrupt-data</c>
    ///     or <c>export.length-mismatch</c> rather than written into a PNG that no decoder can read.
    /// </summary>
    /// <param name="damage">The damage to the 8 × 8 RGB image data.</param>
    /// <param name="expected">The expected reason, or null when the image is exported.</param>
    [Theory]
    [InlineData("none", null)]
    [InlineData("truncated", PdfErrorCodes.ExportCorruptData)]
    [InlineData("header-only", PdfErrorCodes.ExportCorruptData)]
    [InlineData("checksum", PdfErrorCodes.ExportCorruptData)]
    [InlineData("missing-checksum", PdfErrorCodes.ExportCorruptData)]
    [InlineData("trailing", PdfErrorCodes.ExportCorruptData)]
    [InlineData("filter-type", PdfErrorCodes.ExportCorruptData)]
    [InlineData("deflate-data", PdfErrorCodes.ExportCorruptData)]
    [InlineData("short", PdfErrorCodes.ExportLengthMismatch)]
    [InlineData("long", PdfErrorCodes.ExportLengthMismatch)]
    [InlineData("partial-row", PdfErrorCodes.ExportLengthMismatch)]
    public void ImageFileExporter_TryExportFile_DamagedFlateData_CorruptOrLengthMismatch(string damage, string? expected)
    {
        // Arrange: the repro of the issue, an 8 × 8 DeviceRGB image with predictor 15 (25 bytes per row)
        var rows = CreateRows(8, 8, 3, 8);
        var data = damage switch
        {
            "none" => TestEncoders.ZlibCompress(rows),
            "truncated" => TestEncoders.ZlibCompress(rows)[..(TestEncoders.ZlibCompress(rows).Length / 2)],
            "header-only" => [0x78, 0x9C],
            "checksum" => FlipLastByte(TestEncoders.ZlibCompress(rows)),
            "missing-checksum" => TestEncoders.ZlibCompress(rows)[..^2],
            "trailing" => [.. TestEncoders.ZlibCompress(rows), 0x0A],
            "filter-type" => TestEncoders.ZlibCompress(SetByte(rows, 3 * 25, 5)),
            "deflate-data" => TestEncoders.ZlibCompress(rows, CompressionLevel.NoCompression).Select((value, index) => index == 3 ? (byte)(value ^ 0xFF) : value).ToArray(),
            "short" => TestEncoders.ZlibCompress(rows[..(7 * 25)]),
            "long" => TestEncoders.ZlibCompress([.. rows, .. rows[..25]]),
            "partial-row" => TestEncoders.ZlibCompress(rows[..^3]),
            _ => throw new ArgumentOutOfRangeException(nameof(damage)),
        };
        const string entries = "/Width 8 /Height 8 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode " +
                               "/DecodeParms << /Predictor 15 /Colors 3 /BitsPerComponent 8 /Columns 8 >>";

        // Act
        var (file, reason) = Export(entries, data);

        // Assert: a file only for intact data, otherwise the reason and no file
        Assert.Equal(expected, reason);
        Assert.Equal(expected is null, file is not null);
        if (file is not null)
        {
            Assert.Equal(data, TestPngWriter.ReadImageData(file.Data.ToArray()));
        }
    }

    /// <summary>
    ///     Proves that data that inflates to more than one decode chunk (1 MiB), with back-references that cross the
    ///     chunk boundaries, passes validation: the checksum is computed over every byte, so a wrong window or a
    ///     dropped chunk would fail it.
    /// </summary>
    [Fact]
    public void ImageFileExporter_TryExportFile_MultiChunkFlateData_Validated()
    {
        // Arrange: 3 100 rows of 1 024 gray samples (3.1 MiB) built from a repeating pattern with a long period
        const int width = 1024;
        const int height = 3100;
        var pattern = TestEncoders.CreateSampleData(40_000);
        var raw = new byte[height * (width + 1)];
        for (var row = 0; row < height; row++)
        {
            raw[row * (width + 1)] = (byte)(row % 5);
            Array.Copy(pattern, (row * 997) % (pattern.Length - width), raw, (row * (width + 1)) + 1, width);
        }

        var data = TestEncoders.ZlibCompress(raw);
        var damaged = FlipLastByte(data);
        var entries = $"/Width {width} /Height {height} /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode /DecodeParms << /Predictor 15 /Columns {width} >>";

        // Act
        var (file, reason) = Export(entries, data);
        var (damagedFile, damagedReason) = Export(entries, damaged);

        // Assert
        Assert.Null(reason);
        Assert.NotNull(file);
        Assert.Null(damagedFile);
        Assert.Equal(PdfErrorCodes.ExportCorruptData, damagedReason);
    }

    /// <summary>
    ///     Proves that an export with a token that is already canceled throws <see cref="OperationCanceledException"/>
    ///     instead of returning a refusal, for Flate data and for a container that needs no inflation, and that the
    ///     same image exports when the token is not canceled.
    /// </summary>
    [Fact]
    public void ImageFileExporter_TryExportFile_PreCanceledToken_ThrowsOperationCanceledException()
    {
        // Arrange: a valid Flate image and an image that needs a decoder, exported with a token that is already canceled
        var entries = Png("/DeviceGray", 8, 1);

        // Act / Assert: the canceled export throws, the live one exports
        Assert.ThrowsAny<OperationCanceledException>(() => Export(entries, FlateData, canceled: true));
        Assert.ThrowsAny<OperationCanceledException>(() => Export("/Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /LZWDecode", [0], canceled: true));
        var (file, reason) = Export(entries, FlateData);
        Assert.NotNull(file);
        Assert.Null(reason);
    }

    /// <summary>
    ///     Proves that a token that is canceled while a large stream is being inflated stops the validation with
    ///     <see cref="OperationCanceledException"/> at the next chunk, long before the stream has been inflated,
    ///     instead of the validation inflating all of it. The token is canceled by a hook that runs after a known
    ///     chunk, so the test does not depend on timing.
    /// </summary>
    [Fact]
    public void ImageFileExporter_TryExportFile_CanceledWhileInflating_ThrowsOperationCanceledException()
    {
        // Arrange: 8 192 rows of 8 192 gray samples (64 MiB when inflated, 64 chunks) that compress to a few kilobytes
        const int width = 8192;
        const int height = 8192;
        const int cancelAfterChunk = 2;
        var data = TestEncoders.ZlibCompress(new byte[height * (width + 1)]);
        using var source = new CancellationTokenSource();
        var chunks = 0;

        // Act: the hook cancels the token while the second chunk is passing, so the check of the third chunk throws
        var exception = Record.Exception(() => PngDataValidator.Validate(
            data,
            height,
            width,
            source.Token,
            chunk =>
            {
                chunks = chunk;
                if (chunk == cancelAfterChunk)
                {
                    source.Cancel();
                }
            }));

        // Assert: the validation was stopped right after the chunk that canceled, and the same data validates with a
        // token that stays live
        Assert.IsType<OperationCanceledException>(exception, exactMatch: false);
        Assert.Equal(cancelAfterChunk, chunks);
        Assert.Equal(PngDataVerdict.Valid, PngDataValidator.Validate(data, height, width, CancellationToken.None));
    }

    /// <summary>
    ///     Proves that the validation reads ASCII-filtered data after the ASCII filters are removed, so that the
    ///     refusal of damaged data does not depend on how the stream is wrapped.
    /// </summary>
    [Fact]
    public void ImageFileExporter_TryExportFile_DamagedFlateDataBehindAsciiFilter_Corrupt()
    {
        // Arrange: the 4 × 3 gray data with a damaged checksum, in ASCII hex
        var damaged = FlipLastByte(FlateData);
        var hex = Encoding.ASCII.GetBytes(Convert.ToHexString(damaged) + ">");

        // Act
        var (file, reason) = Export(Png("/DeviceGray", 8, 1, filter: "[/ASCIIHexDecode /FlateDecode]"), hex);

        // Assert
        Assert.Null(file);
        Assert.Equal(PdfErrorCodes.ExportCorruptData, reason);
    }

    /// <summary>
    ///     Creates the filtered rows of a predicted image: a filter-type byte (0 to 4) and sample bytes per row.
    /// </summary>
    /// <param name="width">The number of pixels per row.</param>
    /// <param name="height">The number of rows.</param>
    /// <param name="colors">The number of samples per pixel.</param>
    /// <param name="bitsPerComponent">The number of bits per sample.</param>
    /// <returns>The rows, uncompressed.</returns>
    private static byte[] CreateRows(int width, int height, int colors, int bitsPerComponent)
    {
        var rowLength = 1 + (((width * colors * bitsPerComponent) + 7) / 8);
        var rows = new byte[height * rowLength];
        for (var row = 0; row < height; row++)
        {
            rows[row * rowLength] = (byte)(row % 5);
            for (var column = 1; column < rowLength; column++)
            {
                rows[(row * rowLength) + column] = (byte)((row * 31) + (column * 7) + 1);
            }
        }

        return rows;
    }

    /// <summary>
    ///     Creates the zlib data of the 4 × 3 image of <see cref="Png"/>.
    /// </summary>
    /// <param name="colors">The number of samples per pixel.</param>
    /// <param name="bitsPerComponent">The number of bits per sample.</param>
    /// <returns>The zlib stream.</returns>
    private static byte[] Rows(int colors, int bitsPerComponent) =>
        TestEncoders.ZlibCompress(CreateRows(4, 3, colors, bitsPerComponent));

    /// <summary>
    ///     Copies data with its last byte changed.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <returns>The copy, whose last byte is inverted.</returns>
    private static byte[] FlipLastByte(byte[] data)
    {
        var copy = (byte[])data.Clone();
        copy[^1] ^= 0xFF;
        return copy;
    }

    /// <summary>
    ///     Copies data with one byte set.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <param name="index">The position.</param>
    /// <param name="value">The new value.</param>
    /// <returns>The copy.</returns>
    private static byte[] SetByte(byte[] data, int index, byte value)
    {
        var copy = (byte[])data.Clone();
        copy[index] = value;
        return copy;
    }

    /// <summary>
    ///     Reads a PNG file's chunks, checking every CRC with an independent implementation.
    /// </summary>
    /// <param name="png">The PNG file.</param>
    /// <returns>The chunk types and data in file order.</returns>
    private static List<(string Type, byte[] Data)> ReadChunks(byte[] png)
    {
        var chunks = TestPngWriter.ReadChunks(png);
        Assert.Equal("IHDR", chunks[0].Type);
        Assert.Equal(png.Length, 8 + chunks.Sum(chunk => 12 + chunk.Data.Length));
        return chunks;
    }

    /// <summary>
    ///     Reads the header values of a PNG from its chunks.
    /// </summary>
    /// <param name="chunks">The chunks.</param>
    /// <returns>The width, height, bit depth, and color type.</returns>
    private static (int Width, int Height, int BitDepth, int ColorType) ReadHeader(List<(string Type, byte[] Data)> chunks)
    {
        var header = chunks[0].Data;
        Assert.Equal(13, header.Length);
        Assert.Equal([0, 0, 0], header[10..13]);
        return ((header[0] << 24) | (header[1] << 16) | (header[2] << 8) | header[3], (header[4] << 24) | (header[5] << 16) | (header[6] << 8) | header[7], header[8], header[9]);
    }

    /// <summary>
    ///     Inflates zlib data with the .NET decompressor.
    /// </summary>
    /// <param name="data">The zlib data.</param>
    /// <returns>The inflated bytes.</returns>
    private static byte[] Inflate(byte[] data)
    {
        using var input = new MemoryStream(data);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        zlib.CopyTo(output);
        return output.ToArray();
    }

    /// <summary>
    ///     Creates a 160-byte ICC profile stand-in whose header names its data color space.
    /// </summary>
    /// <param name="signature">The four-character color space signature.</param>
    /// <returns>The profile bytes.</returns>
    private static byte[] CreateProfile(string signature)
    {
        var profile = TestEncoders.CreateSampleData(160);
        Encoding.ASCII.GetBytes(signature).CopyTo(profile, 16);
        return profile;
    }

    /// <summary>
    ///     Creates the entries of a 4 × 3 predicted Flate image.
    /// </summary>
    /// <param name="colorSpace">The color space entry.</param>
    /// <param name="bitsPerComponent">The bit depth.</param>
    /// <param name="colors">The samples per pixel.</param>
    /// <param name="extra">Further entries.</param>
    /// <param name="filter">The filter entry.</param>
    /// <returns>The dictionary entries.</returns>
    private static string Png(string colorSpace, int bitsPerComponent, int colors, string extra = "", string filter = "/FlateDecode") =>
        $"/Width 4 /Height 3 /ColorSpace {colorSpace} /BitsPerComponent {bitsPerComponent} {extra} /Filter {filter} " +
        $"/DecodeParms << /Predictor 15 /Colors {colors} /BitsPerComponent {bitsPerComponent} /Columns 4 >>";

    /// <summary>
    ///     Exports the one image of a document that draws an image stream, which is 72 by 36 points.
    /// </summary>
    /// <param name="entries">The image dictionary entries, without type and subtype.</param>
    /// <param name="data">The stream data.</param>
    /// <param name="extra">Adds further objects from number 6 on, or null.</param>
    /// <param name="canceled">Whether the export gets a token that is already canceled; otherwise the token of the test.</param>
    /// <returns>The file or the reason.</returns>
    private static (PdfExportedImage? File, string? Reason) Export(string entries, byte[] data, Action<PdfTestFileBuilder>? extra = null, bool canceled = false)
    {
        using var document = ExtractionTestFile.Open(
            "q 72 0 0 36 0 0 cm /Im0 Do Q",
            "/XObject << /Im0 5 0 R >>",
            objects: builder =>
            {
                builder.Stream(5, "/Type /XObject /Subtype /Image " + entries, data);
                extra?.Invoke(builder);
            });
        var image = Assert.Single(PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken));
        using var source = new CancellationTokenSource();
        if (canceled)
        {
            source.Cancel();
        }

        var ok = image.TryExportFile(out var file, out var reason, canceled ? source.Token : TestContext.Current.CancellationToken);
        Assert.Equal(ok, file is not null);
        Assert.Equal(!ok, reason is not null);
        return (file, reason);
    }
}
