namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds synthetic JPEG marker streams for the JPEG reader tests.
/// </summary>
/// <remarks>
///     The JPEG reader only reads the markers before the first scan, so a test file needs correct marker segments
///     but no real image: the tables are short stubs and the entropy-coded data is a few arbitrary bytes. Each part
///     is a separate method, so malformed files can be made by leaving out or changing one part. All members are
///     stateless and thread-safe.
/// </remarks>
internal static class TestJpegBuilder
{
    /// <summary>
    ///     The start-of-image marker.
    /// </summary>
    public static readonly byte[] StartOfImage = [0xFF, 0xD8];

    /// <summary>
    ///     The end-of-image marker.
    /// </summary>
    public static readonly byte[] EndOfImage = [0xFF, 0xD9];

    /// <summary>
    ///     Builds a complete JPEG marker stream: SOI, an APP0 or Adobe APP14 marker, a quantization table, the frame
    ///     header, a Huffman table, a scan with a few entropy-coded bytes, and EOI.
    /// </summary>
    /// <param name="width">The width in the frame header.</param>
    /// <param name="height">The height in the frame header.</param>
    /// <param name="components">The number of components.</param>
    /// <param name="frameMarker">The frame marker code (0xC0 baseline by default).</param>
    /// <param name="precision">The sample precision.</param>
    /// <param name="adobeTransform">The Adobe APP14 transform byte, or <see langword="null"/> for a JFIF APP0.</param>
    /// <returns>The JPEG data.</returns>
    public static byte[] Create(
        int width,
        int height,
        int components,
        byte frameMarker = 0xC0,
        int precision = 8,
        int? adobeTransform = null) =>
        Concat(
            StartOfImage,
            adobeTransform is null ? Jfif() : Adobe(adobeTransform.Value),
            QuantizationTable(),
            Frame(frameMarker, precision, width, height, components),
            HuffmanTable(),
            Scan(components),
            EndOfImage);

    /// <summary>
    ///     Builds a marker segment: the marker, the length (counting itself), and the payload.
    /// </summary>
    /// <param name="marker">The marker code.</param>
    /// <param name="payload">The payload.</param>
    /// <returns>The segment.</returns>
    public static byte[] Segment(byte marker, params byte[] payload)
    {
        var length = payload.Length + 2;
        return [0xFF, marker, (byte)(length >> 8), (byte)length, .. payload];
    }

    /// <summary>
    ///     Builds a frame header segment.
    /// </summary>
    /// <param name="marker">The frame marker code.</param>
    /// <param name="precision">The sample precision.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="components">The number of components, each with sampling 1×1 and table 0.</param>
    /// <returns>The segment.</returns>
    public static byte[] Frame(byte marker, int precision, int width, int height, int components)
    {
        var payload = new List<byte>
        {
            (byte)precision, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, (byte)components,
        };
        for (var i = 1; i <= components; i++)
        {
            payload.AddRange([(byte)i, 0x11, 0x00]);
        }

        return Segment(marker, [.. payload]);
    }

    /// <summary>
    ///     Builds an Adobe APP14 segment.
    /// </summary>
    /// <param name="transform">The color transform byte.</param>
    /// <returns>The segment.</returns>
    public static byte[] Adobe(int transform) =>
        Segment(0xEE, (byte)'A', (byte)'d', (byte)'o', (byte)'b', (byte)'e', 0x00, 0x64, 0x00, 0x00, 0x00, 0x00, (byte)transform);

    /// <summary>
    ///     Builds a JFIF APP0 segment.
    /// </summary>
    /// <returns>The segment.</returns>
    public static byte[] Jfif() =>
        Segment(0xE0, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00);

    /// <summary>
    ///     Builds a stub quantization table segment.
    /// </summary>
    /// <returns>The segment.</returns>
    public static byte[] QuantizationTable() => Segment(0xDB, 0x00, 0x10, 0x0B, 0x0C);

    /// <summary>
    ///     Builds a stub Huffman table segment.
    /// </summary>
    /// <returns>The segment.</returns>
    public static byte[] HuffmanTable() => Segment(0xC4, 0x00, 0x01, 0x00);

    /// <summary>
    ///     Builds a scan header with a few entropy-coded bytes, including a stuffed 0xFF and a restart marker.
    /// </summary>
    /// <param name="components">The number of components in the scan.</param>
    /// <returns>The scan.</returns>
    public static byte[] Scan(int components)
    {
        var header = new List<byte> { (byte)components };
        for (var i = 1; i <= components; i++)
        {
            header.AddRange([(byte)i, 0x00]);
        }

        header.AddRange([0x00, 0x3F, 0x00]);
        return [.. Segment(0xDA, [.. header]), 0x12, 0xFF, 0x00, 0x34, 0xFF, 0xD0, 0x56];
    }

    /// <summary>
    ///     Joins parts into one array.
    /// </summary>
    /// <param name="parts">The parts.</param>
    /// <returns>The joined bytes.</returns>
    public static byte[] Concat(params byte[][] parts) => [.. parts.SelectMany(part => part)];
}
