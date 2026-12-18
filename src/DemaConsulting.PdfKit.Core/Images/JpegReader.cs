namespace DemaConsulting.PdfKit.Images;

/// <summary>
///     The values of a JPEG file that an image XObject needs, read from its markers.
/// </summary>
/// <remarks>
///     A plain result of <see cref="JpegReader.Read"/>, independent of the PDF object model, so the reader stays free
///     of PDF concerns. Instances are immutable and thread-safe.
/// </remarks>
/// <param name="Width">The number of samples per line, at least 1.</param>
/// <param name="Height">The number of lines, at least 1.</param>
/// <param name="Components">The number of color components: 1 (gray), 3 (color), or 4 (CMYK or YCCK).</param>
/// <param name="BitsPerComponent">The sample precision in bits; always 8.</param>
/// <param name="IsProgressive">Whether the frame is coded progressively (SOF2) rather than sequentially.</param>
/// <param name="AdobeTransform">
///     The color transform byte of an Adobe APP14 marker (0 none, 1 YCbCr, 2 YCCK), or <see langword="null"/> when
///     the file has no Adobe marker.
/// </param>
internal sealed record JpegInfo(
    int Width,
    int Height,
    int Components,
    int BitsPerComponent,
    bool IsProgressive,
    int? AdobeTransform);

/// <summary>
///     Reads the frame header and the Adobe marker of JPEG data, so the data can be embedded unchanged in a PDF.
/// </summary>
/// <remarks>
///     <para>
///         PDF readers decode JPEG data themselves through the <c>DCTDecode</c> filter (ISO 32000-2 §7.4.8), so
///         embedding a JPEG needs no decoding, only the values the image dictionary must state: width, height, the
///         number of components (which selects the color space), and the precision. These come from the frame header
///         (SOF marker). The Adobe APP14 marker is reported too, because a four-component JPEG with that marker
///         (as written by Adobe applications) stores inverted CMYK values.
///     </para>
///     <para>
///         The reader walks the marker segments (ITU-T T.81 Annex B) from the start-of-image marker to the first
///         start-of-scan marker, skipping fill bytes and the standalone markers, and checks every segment length
///         against the data. The entropy-coded data after the start-of-scan marker is not decoded, but it is walked
///         without decoding anything (stuffed bytes, restart markers, and the segments between the scans of a
///         progressive image) to check that every scan has data and that the end-of-image marker follows, so a
///         truncated file is reported rather than embedded. Baseline (SOF0),
///         extended sequential (SOF1), and progressive (SOF2) Huffman frames with 8-bit precision and 1, 3, or 4
///         components are accepted, which covers the JPEG files cameras, browsers, and image editors write. Lossless,
///         hierarchical, and arithmetic-coded frames, 12-bit precision, other component counts, and a height deferred
///         to a DNL marker are reported as unsupported, because readers widely lack them or PDF cannot describe
///         them. The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class JpegReader
{
    /// <summary>
    ///     The marker prefix byte that starts every marker.
    /// </summary>
    private const byte MarkerPrefix = 0xFF;

    /// <summary>
    ///     The start-of-image marker code (SOI).
    /// </summary>
    private const byte StartOfImage = 0xD8;

    /// <summary>
    ///     The end-of-image marker code (EOI).
    /// </summary>
    private const byte EndOfImage = 0xD9;

    /// <summary>
    ///     The start-of-scan marker code (SOS).
    /// </summary>
    private const byte StartOfScan = 0xDA;

    /// <summary>
    ///     The APP14 marker code, which Adobe applications use for their color transform marker.
    /// </summary>
    private const byte AdobeApplicationMarker = 0xEE;

    /// <summary>
    ///     The baseline sequential frame marker code (SOF0).
    /// </summary>
    private const byte BaselineFrame = 0xC0;

    /// <summary>
    ///     The extended sequential Huffman frame marker code (SOF1).
    /// </summary>
    private const byte ExtendedFrame = 0xC1;

    /// <summary>
    ///     The progressive Huffman frame marker code (SOF2).
    /// </summary>
    private const byte ProgressiveFrame = 0xC2;

    /// <summary>
    ///     The only sample precision accepted, in bits.
    /// </summary>
    private const int SupportedPrecision = 8;

    /// <summary>
    ///     The length of the fixed part of a frame header, before the component specifications.
    /// </summary>
    private const int FrameHeaderLength = 6;

    /// <summary>
    ///     The length of one component specification in a frame header.
    /// </summary>
    private const int ComponentSpecificationLength = 3;

    /// <summary>
    ///     The length of an Adobe APP14 payload: the identifier <c>Adobe</c>, a version, two flag words, and the
    ///     transform byte.
    /// </summary>
    private const int AdobeSegmentLength = 12;

    /// <summary>
    ///     The position of the color transform byte in an Adobe APP14 payload.
    /// </summary>
    private const int AdobeTransformIndex = 11;

    /// <summary>
    ///     Reads the values an image XObject needs from JPEG data.
    /// </summary>
    /// <param name="data">The complete JPEG data, starting with the start-of-image marker.</param>
    /// <returns>The frame values and the Adobe transform, if any.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data does not start with a start-of-image marker, a byte where a marker is expected is not
    ///     one, a segment length is invalid or runs past the data, the data ends before a start-of-scan marker, the
    ///     end-of-image or a second start-of-image marker comes first, a scan comes before the frame header, a second
    ///     frame header appears, the frame header is invalid (wrong length, zero width, no components, or a
    ///     precision JPEG does not define), a scan has no entropy-coded data, or the data ends before the
    ///     end-of-image marker that closes the last scan. <see cref="PdfFormatException.Offset"/> is the position in
    ///     the JPEG data.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the frame is lossless, hierarchical, or arithmetic-coded, has 12-bit precision, has a component
    ///     count other than 1, 3, or 4, or defers its height to a DNL marker.
    /// </exception>
    public static JpegInfo Read(ReadOnlySpan<byte> data)
    {
        // Every JPEG file starts with the start-of-image marker
        if (data.Length < 2 || data[0] != MarkerPrefix || data[1] != StartOfImage)
        {
            throw new PdfFormatException("The data does not start with a JPEG start-of-image marker.", 0) { Code = PdfErrorCodes.FormatImageInvalid };
        }

        // Walk the marker segments until the first scan, collecting the frame header and the Adobe marker
        JpegInfo? frame = null;
        int? adobeTransform = null;
        var position = 2;
        while (true)
        {
            var (marker, segmentStart) = ReadMarker(data, position);
            if (IsStandalone(marker))
            {
                position = segmentStart;
                continue;
            }

            CheckNotImageBoundary(marker, segmentStart);
            var segment = ReadSegment(data, segmentStart);
            switch (marker)
            {
                case StartOfScan:
                    // The first scan ends the walk of the headers: everything an image dictionary needs has been read
                    if (frame is null)
                    {
                        throw new PdfFormatException("A JPEG scan starts before the frame header.", segmentStart - 2) { Code = PdfErrorCodes.FormatImageInvalid };
                    }

                    // The rest must still be a complete image, or the embedded stream would not show in readers
                    CheckScansEnd(data, segmentStart + 2 + segment.Length);
                    return frame with { AdobeTransform = adobeTransform };
                case AdobeApplicationMarker:
                    adobeTransform ??= ReadAdobeTransform(segment);
                    break;
                case var _ when IsFrameMarker(marker):
                    frame = frame is null
                        ? ReadFrame(marker, segment, segmentStart - 2)
                        : throw new PdfFormatException("The JPEG data has a second frame header.", segmentStart - 2) { Code = PdfErrorCodes.FormatImageInvalid };
                    break;
                default:
                    // Tables, comments, and application data do not affect the image dictionary
                    break;
            }

            position = segmentStart + 2 + segment.Length;
        }
    }

    /// <summary>
    ///     Checks that the data after the first scan header holds entropy-coded data and ends with an end-of-image
    ///     marker, without decoding anything.
    /// </summary>
    /// <remarks>
    ///     Inside entropy-coded data a <c>FF</c> byte is followed by a stuffed zero, a restart marker, fill bytes, or
    ///     the next marker (T.81 §B.1.1.5 and §F.1.2.3). Segments between scans of a multi-scan (progressive) image are
    ///     skipped by their lengths. Bytes after the end-of-image marker are ignored, as readers ignore them.
    /// </remarks>
    /// <param name="data">The JPEG data.</param>
    /// <param name="position">The position just after the first scan header.</param>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a scan has no entropy-coded data, a segment between scans is invalid, a second start-of-image
    ///     marker appears, or the data ends before the end-of-image marker.
    /// </exception>
    private static void CheckScansEnd(ReadOnlySpan<byte> data, int position)
    {
        var hasEntropyData = false;
        var index = position;
        while (index < data.Length)
        {
            // Entropy-coded bytes belong to the scan
            if (data[index] != MarkerPrefix)
            {
                hasEntropyData = true;
                index++;
                continue;
            }

            // Any number of fill bytes may precede the marker code
            var code = index + 1;
            while (code < data.Length && data[code] == MarkerPrefix)
            {
                code++;
            }

            if (code >= data.Length)
            {
                break;
            }

            var marker = data[code];
            if (marker == EndOfImage)
            {
                if (!hasEntropyData)
                {
                    throw new PdfFormatException("A JPEG scan has no entropy-coded data.", index) { Code = PdfErrorCodes.FormatImageInvalid };
                }

                return;
            }

            if (marker == StartOfImage)
            {
                throw new PdfFormatException("The JPEG data has a second start-of-image marker.", index) { Code = PdfErrorCodes.FormatImageInvalid };
            }

            if (marker == 0 || IsStandalone(marker))
            {
                // A stuffed zero is a data byte; a restart marker carries no data, so it does not make a scan
                // non-empty
                hasEntropyData = hasEntropyData || marker == 0;
                index = code + 1;
                continue;
            }

            // A table, the next scan header, or another segment: skip it, and the next scan needs its own data
            var segment = ReadSegment(data, code + 1);
            index = code + 1 + 2 + segment.Length;
            hasEntropyData = marker != StartOfScan && hasEntropyData;
        }

        throw new PdfFormatException("The JPEG data ends before the end-of-image marker.", data.Length) { Code = PdfErrorCodes.FormatImageInvalid };
    }

    /// <summary>
    ///     Reads the marker at a position, skipping the fill bytes that may precede its code.
    /// </summary>
    /// <param name="data">The JPEG data.</param>
    /// <param name="position">The position where a marker must start.</param>
    /// <returns>The marker code and the position just after it.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data ends, or the byte at <paramref name="position"/> is not a marker prefix, or the prefix
    ///     is followed by a stuffed zero byte, which only appears inside entropy-coded data.
    /// </exception>
    private static (byte Marker, int Next) ReadMarker(ReadOnlySpan<byte> data, int position)
    {
        if (position >= data.Length)
        {
            throw new PdfFormatException("The JPEG data ends before the start-of-scan marker.", position) { Code = PdfErrorCodes.FormatImageInvalid };
        }

        if (data[position] != MarkerPrefix)
        {
            throw new PdfFormatException("The JPEG data has no marker where one is expected.", position) { Code = PdfErrorCodes.FormatImageInvalid };
        }

        // Any number of 0xFF fill bytes may precede the marker code (T.81 §B.1.1.2)
        var index = position;
        while (index < data.Length && data[index] == MarkerPrefix)
        {
            index++;
        }

        if (index >= data.Length)
        {
            throw new PdfFormatException("The JPEG data ends inside a marker.", position) { Code = PdfErrorCodes.FormatImageInvalid };
        }

        if (data[index] == 0)
        {
            throw new PdfFormatException("The JPEG data has a stuffed zero byte outside a scan.", position) { Code = PdfErrorCodes.FormatImageInvalid };
        }

        return (data[index], index + 1);
    }

    /// <summary>
    ///     Determines whether a marker stands alone, without a length and payload.
    /// </summary>
    /// <param name="marker">The marker code.</param>
    /// <returns><see langword="true"/> for TEM (0x01) and the restart markers RST0 to RST7 (0xD0 to 0xD7).</returns>
    private static bool IsStandalone(byte marker) => marker is 0x01 or >= 0xD0 and <= 0xD7;

    /// <summary>
    ///     Rejects the image boundary markers, which cannot appear between the start of the image and its first scan.
    /// </summary>
    /// <param name="marker">The marker code.</param>
    /// <param name="next">The position just after the marker.</param>
    /// <exception cref="PdfFormatException">
    ///     Thrown for a second start-of-image marker or an end-of-image marker before any scan.
    /// </exception>
    private static void CheckNotImageBoundary(byte marker, int next)
    {
        if (marker == StartOfImage)
        {
            throw new PdfFormatException("The JPEG data has a second start-of-image marker.", next - 2) { Code = PdfErrorCodes.FormatImageInvalid };
        }

        if (marker == EndOfImage)
        {
            throw new PdfFormatException("The JPEG data ends its image before any scan.", next - 2) { Code = PdfErrorCodes.FormatImageInvalid };
        }
    }

    /// <summary>
    ///     Reads the payload of a marker segment from its two-byte length.
    /// </summary>
    /// <param name="data">The JPEG data.</param>
    /// <param name="position">The position of the length field, just after the marker code.</param>
    /// <returns>The payload, which excludes the length field.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the length field is cut off, is less than 2 (it counts itself), or runs past the data.
    /// </exception>
    private static ReadOnlySpan<byte> ReadSegment(ReadOnlySpan<byte> data, int position)
    {
        if (position + 2 > data.Length)
        {
            throw new PdfFormatException("The JPEG data ends inside a segment length.", position) { Code = PdfErrorCodes.FormatImageInvalid };
        }

        var length = (data[position] << 8) | data[position + 1];
        if (length < 2)
        {
            throw new PdfFormatException($"The JPEG segment length {length} is less than 2.", position) { Code = PdfErrorCodes.FormatImageInvalid };
        }

        if (position + length > data.Length)
        {
            throw new PdfFormatException(
                $"The JPEG segment of {length} bytes runs past the end of the data.", position)
            { Code = PdfErrorCodes.FormatImageInvalid };
        }

        return data.Slice(position + 2, length - 2);
    }

    /// <summary>
    ///     Determines whether a marker is a start-of-frame marker of any coding process.
    /// </summary>
    /// <param name="marker">The marker code.</param>
    /// <returns>
    ///     <see langword="true"/> for SOF0 to SOF15 (0xC0 to 0xCF) except DHT (0xC4), JPG (0xC8), and DAC (0xCC).
    /// </returns>
    private static bool IsFrameMarker(byte marker) => marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC);

    /// <summary>
    ///     Reads the transform byte of an APP14 segment written by Adobe.
    /// </summary>
    /// <param name="segment">The APP14 payload.</param>
    /// <returns>
    ///     The transform byte, or <see langword="null"/> when the segment is not an Adobe marker (other applications
    ///     may use APP14 too).
    /// </returns>
    private static int? ReadAdobeTransform(ReadOnlySpan<byte> segment) =>
        segment.Length >= AdobeSegmentLength && segment.StartsWith("Adobe"u8)
            ? segment[AdobeTransformIndex]
            : null;

    /// <summary>
    ///     Reads and checks a frame header.
    /// </summary>
    /// <param name="marker">The frame marker code, which names the coding process.</param>
    /// <param name="segment">The frame header payload.</param>
    /// <param name="offset">The position of the marker, for error reports.</param>
    /// <returns>The frame values, without the Adobe transform.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the header length does not match its component count, or the width, component count, or
    ///     precision is invalid.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown for an unsupported coding process, 12-bit precision, a height of zero (deferred to a DNL marker), or
    ///     a component count other than 1, 3, or 4.
    /// </exception>
    private static JpegInfo ReadFrame(byte marker, ReadOnlySpan<byte> segment, int offset)
    {
        // Only the Huffman-coded sequential and progressive processes are widely supported by readers
        if (marker is not (BaselineFrame or ExtendedFrame or ProgressiveFrame))
        {
            throw new PdfUnsupportedFeatureException(
                $"The JPEG coding process of marker 0x{marker:X2} ({DescribeProcess(marker)}) is not supported; " +
                "only baseline, extended sequential, and progressive Huffman coding are.")
            {
                Code = PdfErrorCodes.ImageUnsupported,
            };
        }

        // The header is the precision, height, width, and component count, then three bytes per component
        if (segment.Length < FrameHeaderLength ||
            segment.Length != FrameHeaderLength + (ComponentSpecificationLength * segment[5]))
        {
            throw new PdfFormatException("The JPEG frame header length does not match its component count.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
        }

        var precision = segment[0];
        var height = (segment[1] << 8) | segment[2];
        var width = (segment[3] << 8) | segment[4];
        var components = segment[5];
        CheckPrecision(precision, offset);
        CheckComponents(components, offset);
        if (width == 0)
        {
            throw new PdfFormatException("The JPEG frame header has a width of zero.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
        }

        if (height == 0)
        {
            throw new PdfUnsupportedFeatureException(
                "The JPEG frame defers its height to a DNL marker, which is not supported.")
            {
                Code = PdfErrorCodes.ImageUnsupported,
            };
        }

        return new JpegInfo(width, height, components, precision, marker == ProgressiveFrame, null);
    }

    /// <summary>
    ///     Checks the sample precision of a frame.
    /// </summary>
    /// <param name="precision">The precision in bits.</param>
    /// <param name="offset">The position of the frame marker, for error reports.</param>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown for 12-bit precision.</exception>
    /// <exception cref="PdfFormatException">Thrown for a precision other than 8 or 12.</exception>
    private static void CheckPrecision(int precision, int offset)
    {
        if (precision == 12)
        {
            throw new PdfUnsupportedFeatureException("JPEG data with 12-bit precision is not supported.") { Code = PdfErrorCodes.ImageUnsupported };
        }

        if (precision != SupportedPrecision)
        {
            throw new PdfFormatException($"The JPEG sample precision {precision} is not defined.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
        }
    }

    /// <summary>
    ///     Checks the component count of a frame.
    /// </summary>
    /// <param name="components">The number of components.</param>
    /// <param name="offset">The position of the frame marker, for error reports.</param>
    /// <exception cref="PdfFormatException">Thrown for zero components.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown for a count other than 1, 3, or 4.</exception>
    private static void CheckComponents(int components, int offset)
    {
        if (components == 0)
        {
            throw new PdfFormatException("The JPEG frame header has no components.", offset) { Code = PdfErrorCodes.FormatImageInvalid };
        }

        if (components is not (1 or 3 or 4))
        {
            throw new PdfUnsupportedFeatureException(
                $"JPEG data with {components} components is not supported; only 1, 3, or 4 are.")
            {
                Code = PdfErrorCodes.ImageUnsupported,
            };
        }
    }

    /// <summary>
    ///     Names the coding process of an unsupported frame marker, for the error message.
    /// </summary>
    /// <param name="marker">The frame marker code.</param>
    /// <returns>A short description of the process.</returns>
    private static string DescribeProcess(byte marker) => marker switch
    {
        0xC3 => "lossless",
        0xC5 or 0xC6 or 0xC7 => "hierarchical",
        0xC9 or 0xCA => "arithmetic-coded",
        0xCB => "lossless arithmetic-coded",
        _ => "hierarchical arithmetic-coded",
    };
}
