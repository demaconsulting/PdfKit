using System.Numerics;

namespace DemaConsulting.PdfKit.Images;

/// <summary>
///     The CCITT fax parameters of a PDF image, the values of its <c>CCITTFaxDecode</c> decode parameters (and of its
///     <c>/Decode</c> array) that decide how a TIFF file describes the same data.
/// </summary>
/// <param name="K">The <c>/K</c> parameter: negative for Group 4, zero for Group 3 one-dimensional, positive for Group 3 mixed.</param>
/// <param name="EndOfLine">Whether the data has an end-of-line code before every row (<c>/EndOfLine</c>).</param>
/// <param name="EncodedByteAlign">Whether every encoded row starts on a byte boundary (<c>/EncodedByteAlign</c>).</param>
/// <param name="BlackIs1">Whether the decoded samples of black pixels are 1 bits (<c>/BlackIs1</c>).</param>
/// <param name="IsInverted">Whether the image's <c>/Decode</c> array is <c>[1 0]</c>, the inverse of the default.</param>
internal readonly record struct CcittParameters(int K, bool EndOfLine, bool EncodedByteAlign, bool BlackIs1, bool IsInverted);

/// <summary>
///     The tags of a baseline TIFF file that describe CCITT-compressed data.
/// </summary>
/// <param name="Compression">The <c>Compression</c> tag: 3 (Group 3, T.4) or 4 (Group 4, T.6).</param>
/// <param name="T4Options">The <c>T4Options</c> tag of a Group 3 file (bit 0 two-dimensional, bit 2 fill bits); 0 for Group 4.</param>
/// <param name="Photometric">The <c>PhotometricInterpretation</c> tag: 0 (white is zero) or 1 (black is zero).</param>
internal readonly record struct TiffCcittTags(int Compression, int T4Options, int Photometric);

/// <summary>
///     The one mapping between image file containers and PDF image dictionaries that the lossless export and import
///     of images share.
/// </summary>
/// <remarks>
///     <para>
///         PdfKit moves some images between a PDF and a file without touching a single pixel: only headers,
///         dictionaries, and container chunks are written, and the compressed image data passes through unchanged.
///         Both directions (<c>PdfPageImage.TryExportFile</c> and <c>PdfImage.FromPng</c>, <c>FromTiff</c>, and
///         <c>FromJpeg2000</c>) read their rules from this class, so the table below is documented, implemented, and
///         verified once.
///     </para>
///     <list type="table">
///         <listheader>
///             <term>PDF image</term>
///             <description>File container</description>
///         </listheader>
///         <item>
///             <term><c>DCTDecode</c></term>
///             <description><c>.jpg</c>, the stream unchanged.</description>
///         </item>
///         <item>
///             <term><c>JPXDecode</c></term>
///             <description><c>.jp2</c> when the data starts with the JP2 signature box, otherwise <c>.j2k</c>, the stream unchanged.</description>
///         </item>
///         <item>
///             <term><c>FlateDecode</c> with PNG predictor</term>
///             <description>
///                 <c>.png</c>: DeviceGray at 1, 2, 4, 8, or 16 bits is color type 0; DeviceRGB at 8 or 16 bits is
///                 color type 2; <c>Indexed</c> over an 8-bit DeviceGray or DeviceRGB base at 1, 2, 4, or 8 bits is
///                 color type 3 with the palette as <c>PLTE</c>; <c>ICCBased</c> with N of 1 or 3 is color type 0 or
///                 2 with an <c>iCCP</c> chunk; a color key mask is <c>tRNS</c>; the stream is the <c>IDAT</c> data.
///             </description>
///         </item>
///         <item>
///             <term><c>CCITTFaxDecode</c></term>
///             <description>
///                 <c>.tif</c>, one strip: <c>/K</c> below 0 is Compression 4, otherwise Compression 3 with
///                 <c>T4Options</c> bit 0 for <c>/K</c> above 0 and bit 2 for <c>/EncodedByteAlign</c>; the
///                 photometric interpretation is 0 when <c>/BlackIs1</c> equals the inversion of <c>/Decode</c> and 1
///                 otherwise.
///             </description>
///         </item>
///     </list>
///     <para>
///         The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class ImageContainerMap
{
    /// <summary>
    ///     The media type of a JPEG file.
    /// </summary>
    public const string JpegMediaType = "image/jpeg";

    /// <summary>
    ///     The file extension of a JPEG file.
    /// </summary>
    public const string JpegExtension = ".jpg";

    /// <summary>
    ///     The media type of a JP2 file.
    /// </summary>
    public const string Jp2MediaType = "image/jp2";

    /// <summary>
    ///     The file extension of a JP2 file.
    /// </summary>
    public const string Jp2Extension = ".jp2";

    /// <summary>
    ///     The media type of a raw JPEG 2000 codestream.
    /// </summary>
    public const string CodestreamMediaType = "image/x-jp2-codestream";

    /// <summary>
    ///     The file extension of a raw JPEG 2000 codestream.
    /// </summary>
    public const string CodestreamExtension = ".j2k";

    /// <summary>
    ///     The media type of a PNG file.
    /// </summary>
    public const string PngMediaType = "image/png";

    /// <summary>
    ///     The file extension of a PNG file.
    /// </summary>
    public const string PngExtension = ".png";

    /// <summary>
    ///     The media type of a TIFF file.
    /// </summary>
    public const string TiffMediaType = "image/tiff";

    /// <summary>
    ///     The file extension of a TIFF file.
    /// </summary>
    public const string TiffExtension = ".tif";

    /// <summary>
    ///     The TIFF <c>Compression</c> value of CCITT Group 3 (T.4).
    /// </summary>
    public const int TiffGroup3 = 3;

    /// <summary>
    ///     The TIFF <c>Compression</c> value of CCITT Group 4 (T.6).
    /// </summary>
    public const int TiffGroup4 = 4;

    /// <summary>
    ///     The <c>T4Options</c> bit of two-dimensional coding.
    /// </summary>
    public const int T4TwoDimensional = 1;

    /// <summary>
    ///     The <c>T4Options</c> bit of uncompressed mode, which PDF cannot express.
    /// </summary>
    public const int T4Uncompressed = 2;

    /// <summary>
    ///     The <c>T4Options</c> bit of fill bits before the end-of-line codes, which keep every row on a byte boundary.
    /// </summary>
    public const int T4FillBits = 4;

    /// <summary>
    ///     The <c>/K</c> value a two-dimensional Group 3 TIFF becomes: any positive value tells a reader that rows
    ///     are tagged one-dimensional or two-dimensional; 4 is the value of fine-resolution fax.
    /// </summary>
    public const int MixedGroup3K = 4;

    /// <summary>
    ///     The number of zero bits an end-of-line code starts with before its one bit.
    /// </summary>
    private const int EndOfLineZeros = 11;

    /// <summary>
    ///     The first bytes of the signature box that every JP2 file starts with: a box of length 12, type <c>jP  </c>,
    ///     and the content <c>0D 0A 87 0A</c>.
    /// </summary>
    private static ReadOnlySpan<byte> Jp2Signature => [0x00, 0x00, 0x00, 0x0C, 0x6A, 0x50, 0x20, 0x20, 0x0D, 0x0A, 0x87, 0x0A];

    /// <summary>
    ///     The start-of-codestream and start-of-image-and-tile-size markers that every JPEG 2000 codestream starts
    ///     with.
    /// </summary>
    private static ReadOnlySpan<byte> CodestreamStart => [0xFF, 0x4F, 0xFF, 0x51];

    /// <summary>
    ///     Determines whether data starts with the JP2 signature box.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <returns><see langword="true"/> for a JP2 file.</returns>
    public static bool IsJp2(ReadOnlySpan<byte> data) => data.StartsWith(Jp2Signature);

    /// <summary>
    ///     Determines whether data starts like a raw JPEG 2000 codestream.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <returns><see langword="true"/> when the data starts with the SOC and SIZ markers.</returns>
    public static bool IsCodestream(ReadOnlySpan<byte> data) => data.StartsWith(CodestreamStart);

    /// <summary>
    ///     Determines whether data starts with a JPEG start-of-image marker.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <returns><see langword="true"/> when the data starts with <c>FF D8</c>.</returns>
    public static bool IsJpeg(ReadOnlySpan<byte> data) => data.Length >= 2 && data[0] == 0xFF && data[1] == 0xD8;

    /// <summary>
    ///     Determines whether a PNG color type allows a bit depth.
    /// </summary>
    /// <param name="colorType">The PNG color type: 0 gray, 2 RGB, or 3 palette.</param>
    /// <param name="bitDepth">The bit depth of the samples.</param>
    /// <returns>
    ///     <see langword="true"/> for gray at 1, 2, 4, 8, or 16 bits, RGB at 8 or 16 bits, and palette at 1, 2, 4, or
    ///     8 bits: exactly the images PDF can describe with PNG predictors and no other transformation.
    /// </returns>
    public static bool IsPngBitDepth(int colorType, int bitDepth) => colorType switch
    {
        PngReader.Gray => bitDepth is 1 or 2 or 4 or 8 or 16,
        PngReader.Rgb => bitDepth is 8 or 16,
        PngReader.Palette => bitDepth is 1 or 2 or 4 or 8,
        _ => false,
    };

    /// <summary>
    ///     Gets the number of samples per pixel of a PNG color type.
    /// </summary>
    /// <param name="colorType">The PNG color type: 0 gray, 2 RGB, or 3 palette.</param>
    /// <returns>3 for RGB; 1 for gray and palette.</returns>
    public static int GetPngColors(int colorType) => colorType == PngReader.Rgb ? 3 : 1;

    /// <summary>
    ///     Gets the image color space a PNG color type is embedded with.
    /// </summary>
    /// <param name="colorType">The PNG color type: 0 gray, 2 RGB, or 3 palette.</param>
    /// <returns>The matching device color space; indexed for palette images.</returns>
    public static PdfImageColorSpace GetImageColorSpace(int colorType) => colorType switch
    {
        PngReader.Gray => PdfImageColorSpace.DeviceGray,
        PngReader.Rgb => PdfImageColorSpace.DeviceRgb,
        _ => PdfImageColorSpace.Indexed,
    };

    /// <summary>
    ///     Creates the data of a <c>tRNS</c> chunk from the color key mask of an image.
    /// </summary>
    /// <param name="colorType">The PNG color type: 0 gray, 2 RGB, or 3 palette.</param>
    /// <param name="bitDepth">The bit depth of the samples.</param>
    /// <param name="ranges">
    ///     The color key mask, a minimum and a maximum for each component (one palette index range for palette images).
    /// </param>
    /// <param name="chunk">
    ///     The chunk data; <see langword="null" /> when no sample can match the key, so no chunk is needed.
    /// </param>
    /// <returns>
    ///     <see langword="true"/> when PNG can express the mask; <see langword="false"/> for a range with more than one
    ///     value in a gray or RGB image, an empty or negative range, or a mask of the wrong length.
    /// </returns>
    public static bool TryCreatePngTransparency(int colorType, int bitDepth, IReadOnlyList<int> ranges, out byte[]? chunk)
    {
        chunk = null;
        var components = colorType == PngReader.Rgb ? 3 : 1;
        if (ranges.Count != 2 * components || ranges.Any(value => value < 0))
        {
            return false;
        }

        var limit = (1 << bitDepth) - 1;

        // Palette: the entries of the range are fully transparent, those before it opaque; later entries default to opaque
        if (colorType == PngReader.Palette)
        {
            var first = ranges[0];
            var last = Math.Min(ranges[1], limit);
            if (ranges[0] > ranges[1])
            {
                return false;
            }

            if (first > limit)
            {
                return true;
            }

            chunk = new byte[last + 1];
            Array.Fill(chunk, (byte)255, 0, first);
            return true;
        }

        // Gray and RGB: a single key color; a component the bit depth cannot hold matches no sample
        var key = new byte[2 * components];
        var matchesNothing = false;
        for (var i = 0; i < components; i++)
        {
            if (ranges[2 * i] != ranges[(2 * i) + 1])
            {
                return false;
            }

            var value = ranges[2 * i];
            matchesNothing |= value > limit;
            key[2 * i] = (byte)(value >> 8);
            key[(2 * i) + 1] = (byte)value;
        }

        chunk = matchesNothing ? null : key;
        return true;
    }

    /// <summary>
    ///     Maps the CCITT parameters of a PDF image to the tags of a TIFF file.
    /// </summary>
    /// <param name="parameters">The parameters of the PDF image.</param>
    /// <param name="data">The CCITT data, to tell whether a Group 3 stream has end-of-line codes.</param>
    /// <param name="tags">The TIFF tags.</param>
    /// <returns>
    ///     <see langword="true"/> when a TIFF file can describe the data; <see langword="false"/> for Group 4 data
    ///     with byte-aligned rows (T.6 has no such option) and for Group 3 data without end-of-line codes, which TIFF
    ///     readers expect.
    /// </returns>
    public static bool TryToTiff(CcittParameters parameters, ReadOnlySpan<byte> data, out TiffCcittTags tags)
    {
        var photometric = parameters.BlackIs1 == parameters.IsInverted ? 0 : 1;
        if (parameters.K < 0)
        {
            tags = new TiffCcittTags(TiffGroup4, 0, photometric);
            return !parameters.EncodedByteAlign;
        }

        var t4Options = (parameters.K > 0 ? T4TwoDimensional : 0) | (parameters.EncodedByteAlign ? T4FillBits : 0);
        tags = new TiffCcittTags(TiffGroup3, t4Options, photometric);
        return parameters.EndOfLine || StartsWithEndOfLine(data);
    }

    /// <summary>
    ///     Maps the tags of a TIFF file to the CCITT parameters of a PDF image.
    /// </summary>
    /// <param name="tags">The TIFF tags; Compression 3 or 4, and no uncompressed mode.</param>
    /// <returns>
    ///     The parameters: Group 4 is <c>/K -1</c>; Group 3 has end-of-line codes and is <c>/K 0</c> or
    ///     <see cref="MixedGroup3K"/>; the photometric interpretation 1 is <c>/BlackIs1 true</c>. The mapping keeps how the
    ///     image looks: the usual fax photometric 0 (white is zero) is the PDF default <c>/BlackIs1 false</c>, which shows
    ///     the black runs as black, and photometric 1 is the inverted image, which is <c>/BlackIs1 true</c>.
    /// </returns>
    public static CcittParameters FromTiff(TiffCcittTags tags)
    {
        var blackIs1 = tags.Photometric == 1;
        if (tags.Compression == TiffGroup4)
        {
            return new CcittParameters(-1, false, false, blackIs1, false);
        }

        var k = (tags.T4Options & T4TwoDimensional) != 0 ? MixedGroup3K : 0;
        return new CcittParameters(k, true, (tags.T4Options & T4FillBits) != 0, blackIs1, false);
    }

    /// <summary>
    ///     Determines whether CCITT Group 3 data starts with an end-of-line code: at least 11 zero bits (any fill bits
    ///     included) followed by a one bit.
    /// </summary>
    /// <param name="data">The CCITT data.</param>
    /// <returns><see langword="true"/> when the first one bit is preceded by at least 11 zero bits.</returns>
    public static bool StartsWithEndOfLine(ReadOnlySpan<byte> data)
    {
        var zeros = 0;
        foreach (var value in data)
        {
            if (value == 0)
            {
                zeros += 8;
                continue;
            }

            return zeros + BitOperations.LeadingZeroCount((uint)value) - 24 >= EndOfLineZeros;
        }

        return false;
    }
}
