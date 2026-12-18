using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Images;

namespace DemaConsulting.PdfKit.Core.Tests.Images;

/// <summary>
///     Unit tests for the <see cref="JpegReader"/> class.
/// </summary>
/// <remarks>
///     The inputs are synthetic marker streams from <see cref="TestJpegBuilder"/>, so every value read can be checked
///     against the bytes it came from. The reader has no dependencies beyond the exception types, so nothing is
///     mocked.
/// </remarks>
public class JpegReaderTests
{
    /// <summary>
    ///     Proves that a baseline RGB JPEG reports its frame values and no Adobe marker.
    /// </summary>
    [Fact]
    public void JpegReader_Read_BaselineRgb_ReadsFrameValues()
    {
        // Arrange: a 640 × 480 baseline JPEG with three components and a JFIF marker
        var data = TestJpegBuilder.Create(640, 480, 3);

        // Act: read the markers
        var info = JpegReader.Read(data);

        // Assert: the frame values, sequential coding, and no Adobe transform
        Assert.Equal(new JpegInfo(640, 480, 3, 8, false, null), info);
    }

    /// <summary>
    ///     Proves that a gray JPEG reports one component.
    /// </summary>
    [Fact]
    public void JpegReader_Read_Gray_ReadsOneComponent()
    {
        // Act: read a gray JPEG
        var info = JpegReader.Read(TestJpegBuilder.Create(17, 9, 1));

        // Assert: one component of 8 bits
        Assert.Equal(1, info.Components);
        Assert.Equal(8, info.BitsPerComponent);
        Assert.Equal(17, info.Width);
        Assert.Equal(9, info.Height);
    }

    /// <summary>
    ///     Proves that extended sequential and progressive frames are accepted and progressive coding is reported.
    /// </summary>
    /// <param name="marker">The frame marker code.</param>
    /// <param name="progressive">Whether the frame is progressive.</param>
    [Theory]
    [InlineData(0xC1, false)]
    [InlineData(0xC2, true)]
    public void JpegReader_Read_ExtendedAndProgressiveFrames_Accepted(byte marker, bool progressive)
    {
        // Act: read a JPEG with the frame marker
        var info = JpegReader.Read(TestJpegBuilder.Create(300, 200, 3, marker));

        // Assert: the frame is read and its coding reported
        Assert.Equal(300, info.Width);
        Assert.Equal(200, info.Height);
        Assert.Equal(progressive, info.IsProgressive);
    }

    /// <summary>
    ///     Proves that the transform byte of an Adobe APP14 marker is reported for a CMYK JPEG.
    /// </summary>
    /// <param name="transform">The Adobe transform byte.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void JpegReader_Read_AdobeCmyk_ReportsTransform(int transform)
    {
        // Act: read a four-component JPEG with an Adobe marker
        var info = JpegReader.Read(TestJpegBuilder.Create(50, 40, 4, adobeTransform: transform));

        // Assert: four components and the transform
        Assert.Equal(4, info.Components);
        Assert.Equal(transform, info.AdobeTransform);
    }

    /// <summary>
    ///     Proves that an Adobe marker after the frame header is still reported, since all markers before the scan
    ///     are read.
    /// </summary>
    [Fact]
    public void JpegReader_Read_AdobeMarkerAfterFrame_Reported()
    {
        // Arrange: the Adobe marker between the frame header and the scan
        var data = TestJpegBuilder.Concat(
            TestJpegBuilder.StartOfImage,
            TestJpegBuilder.Frame(0xC0, 8, 8, 8, 4),
            TestJpegBuilder.Adobe(2),
            TestJpegBuilder.Scan(4),
            TestJpegBuilder.EndOfImage);

        // Act: read the markers
        var info = JpegReader.Read(data);

        // Assert: the transform is reported
        Assert.Equal(2, info.AdobeTransform);
    }

    /// <summary>
    ///     Proves that an APP14 segment from another application, or one too short, is not taken as an Adobe marker.
    /// </summary>
    [Fact]
    public void JpegReader_Read_OtherApp14_NotAdobe()
    {
        // Arrange: a short Adobe-named APP14 and an APP14 of another application
        var data = TestJpegBuilder.Concat(
            TestJpegBuilder.StartOfImage,
            TestJpegBuilder.Segment(0xEE, (byte)'A', (byte)'d', (byte)'o', (byte)'b', (byte)'e', 0x00),
            TestJpegBuilder.Segment(0xEE, (byte)'O', (byte)'t', (byte)'h', (byte)'e', (byte)'r', 0, 0, 0, 0, 0, 0, 2),
            TestJpegBuilder.Frame(0xC0, 8, 8, 8, 4),
            TestJpegBuilder.Scan(4),
            TestJpegBuilder.EndOfImage);

        // Act: read the markers
        var info = JpegReader.Read(data);

        // Assert: no Adobe transform
        Assert.Null(info.AdobeTransform);
    }

    /// <summary>
    ///     Proves that fill bytes before a marker and standalone markers between segments are skipped.
    /// </summary>
    [Fact]
    public void JpegReader_Read_FillBytesAndStandaloneMarkers_Skipped()
    {
        // Arrange: fill bytes before the frame marker, and TEM and RST0 markers between segments
        var data = TestJpegBuilder.Concat(
            TestJpegBuilder.StartOfImage,
            [0xFF, 0x01],
            [0xFF, 0xFF, 0xFF],
            TestJpegBuilder.Frame(0xC0, 8, 12, 34, 1),
            [0xFF, 0xD0],
            TestJpegBuilder.Scan(1),
            TestJpegBuilder.EndOfImage);

        // Act: read the markers
        var info = JpegReader.Read(data);

        // Assert: the frame values are read
        Assert.Equal(12, info.Width);
        Assert.Equal(34, info.Height);
    }

    /// <summary>
    ///     Proves that a progressive image with several scans, fill bytes before the end-of-image marker, and bytes
    ///     after it is accepted.
    /// </summary>
    [Fact]
    public void JpegReader_Read_MultipleScansAndTrailingBytes_Accepted()
    {
        // Arrange: two scans with a table between them, fill bytes before EOI, and trailing padding
        var data = TestJpegBuilder.Concat(
            TestJpegBuilder.StartOfImage,
            TestJpegBuilder.Frame(0xC2, 8, 8, 8, 1),
            TestJpegBuilder.Scan(1),
            TestJpegBuilder.HuffmanTable(),
            TestJpegBuilder.Scan(1),
            [0xFF, 0xFF],
            TestJpegBuilder.EndOfImage,
            [0x00, 0x00, 0x12]);

        // Act: read the markers
        var info = JpegReader.Read(data);

        // Assert: the frame is read
        Assert.True(info.IsProgressive);
    }

    /// <summary>
    ///     Proves that lossless, hierarchical, and arithmetic-coded frames are reported as unsupported.
    /// </summary>
    /// <param name="marker">The frame marker code.</param>
    [Theory]
    [InlineData(0xC3)]
    [InlineData(0xC5)]
    [InlineData(0xC6)]
    [InlineData(0xC7)]
    [InlineData(0xC9)]
    [InlineData(0xCA)]
    [InlineData(0xCB)]
    [InlineData(0xCD)]
    [InlineData(0xCE)]
    [InlineData(0xCF)]
    public void JpegReader_Read_UnsupportedCodingProcess_ThrowsPdfUnsupportedFeatureException(byte marker)
    {
        // Arrange: a JPEG with the frame marker
        var data = TestJpegBuilder.Create(8, 8, 3, marker);

        // Act / Assert: the coding process is named as unsupported
        var exception = Assert.Throws<PdfUnsupportedFeatureException>(() => JpegReader.Read(data));
        Assert.Contains($"0x{marker:X2}", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that 12-bit precision, component counts other than 1, 3, or 4, and a height deferred to a DNL
    ///     marker are reported as unsupported.
    /// </summary>
    /// <param name="precision">The sample precision.</param>
    /// <param name="height">The height.</param>
    /// <param name="components">The number of components.</param>
    [Theory]
    [InlineData(12, 8, 3)]
    [InlineData(8, 8, 2)]
    [InlineData(8, 8, 5)]
    [InlineData(8, 0, 3)]
    public void JpegReader_Read_UnsupportedFrameValues_ThrowsPdfUnsupportedFeatureException(
        int precision,
        int height,
        int components)
    {
        // Arrange: a JPEG with the frame values
        var data = TestJpegBuilder.Create(8, height, components, 0xC2, precision);

        // Act / Assert: the values are unsupported
        Assert.Throws<PdfUnsupportedFeatureException>(() => JpegReader.Read(data));
    }

    /// <summary>
    ///     Proves that malformed JPEG data is reported with the position of the defect.
    /// </summary>
    /// <param name="name">The name of the defect.</param>
    /// <param name="offset">The expected offset of the defect.</param>
    [Theory]
    [InlineData("empty", 0)]
    [InlineData("no start-of-image", 0)]
    [InlineData("ends after start-of-image", 2)]
    [InlineData("garbage where a marker belongs", 2)]
    [InlineData("stuffed zero outside a scan", 2)]
    [InlineData("ends in fill bytes", 2)]
    [InlineData("segment length cut off", 4)]
    [InlineData("segment length below 2", 4)]
    [InlineData("segment runs past the end", 4)]
    [InlineData("second start-of-image", 2)]
    [InlineData("end-of-image before scan", 2)]
    [InlineData("scan before frame", 2)]
    [InlineData("second frame header", 21)]
    [InlineData("frame length mismatch", 2)]
    [InlineData("zero width", 2)]
    [InlineData("zero components", 2)]
    [InlineData("undefined precision", 2)]
    [InlineData("no scan", 21)]
    [InlineData("ends after scan header", 35)]
    [InlineData("ends in entropy data without end-of-image", 42)]
    [InlineData("scan without entropy data", 35)]
    [InlineData("scan with only restart markers", 39)]
    [InlineData("second start-of-image in scan", 36)]
    [InlineData("segment between scans runs past the end", 44)]
    public void JpegReader_Read_MalformedData_ThrowsPdfFormatException(string name, long offset)
    {
        // Arrange: the damaged data
        var data = CreateMalformed(name);

        // Act / Assert: the defect is reported at its position
        var exception = Assert.Throws<PdfFormatException>(() => JpegReader.Read(data));
        Assert.Equal(offset, exception.Offset);
    }

    /// <summary>
    ///     Creates JPEG data with one named defect.
    /// </summary>
    /// <param name="name">The name of the defect.</param>
    /// <returns>The damaged data.</returns>
    private static byte[] CreateMalformed(string name)
    {
        var soi = TestJpegBuilder.StartOfImage;
        var frame = TestJpegBuilder.Frame(0xC0, 8, 8, 8, 3);
        var scan = TestJpegBuilder.Scan(3);
        return name switch
        {
            "empty" => [],
            "no start-of-image" => TestJpegBuilder.Concat([0xFF, 0xD9], frame, scan),
            "ends after start-of-image" => soi,
            "garbage where a marker belongs" => TestJpegBuilder.Concat(soi, [0x12, 0x34], frame, scan),
            "stuffed zero outside a scan" => TestJpegBuilder.Concat(soi, [0xFF, 0x00], frame, scan),
            "ends in fill bytes" => TestJpegBuilder.Concat(soi, [0xFF, 0xFF]),
            "segment length cut off" => TestJpegBuilder.Concat(soi, [0xFF, 0xE0, 0x00]),
            "segment length below 2" => TestJpegBuilder.Concat(soi, [0xFF, 0xE0, 0x00, 0x01], frame, scan),
            "segment runs past the end" => TestJpegBuilder.Concat(soi, [0xFF, 0xE0, 0x00, 0x40, 0x01]),
            "second start-of-image" => TestJpegBuilder.Concat(soi, soi, frame, scan),
            "end-of-image before scan" => TestJpegBuilder.Concat(soi, TestJpegBuilder.EndOfImage),
            "scan before frame" => TestJpegBuilder.Concat(soi, scan, frame),
            "second frame header" => TestJpegBuilder.Concat(soi, frame, frame, scan),
            "frame length mismatch" => TestJpegBuilder.Concat(
                soi, TestJpegBuilder.Segment(0xC0, 8, 0, 8, 0, 8, 3, 1, 0x11, 0), scan),
            "zero width" => TestJpegBuilder.Concat(soi, TestJpegBuilder.Frame(0xC0, 8, 0, 8, 3), scan),
            "zero components" => TestJpegBuilder.Concat(soi, TestJpegBuilder.Frame(0xC0, 8, 8, 8, 0), scan),
            "undefined precision" => TestJpegBuilder.Concat(soi, TestJpegBuilder.Frame(0xC0, 16, 8, 8, 3), scan),
            "ends after scan header" => TestJpegBuilder.Concat(soi, frame, scan[..14]),
            "ends in entropy data without end-of-image" => TestJpegBuilder.Concat(soi, frame, scan),
            "scan without entropy data" => TestJpegBuilder.Concat(soi, frame, scan[..14], TestJpegBuilder.EndOfImage),
            "scan with only restart markers" => TestJpegBuilder.Concat(
                soi, frame, scan[..14], [0xFF, 0xD0, 0xFF, 0xD1], TestJpegBuilder.EndOfImage),
            "second start-of-image in scan" => TestJpegBuilder.Concat(soi, frame, scan[..14], [0x12], soi),
            "segment between scans runs past the end" => TestJpegBuilder.Concat(soi, frame, scan, [0xFF, 0xC4, 0x00, 0x40]),
            _ => TestJpegBuilder.Concat(soi, frame),
        };
    }
}
