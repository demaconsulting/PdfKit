using DemaConsulting.PdfKit.Images;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     An image that page content can draw: a JPEG, a JPEG 2000 file, a PNG, a CCITT-compressed TIFF, or a raw pixel
///     buffer, ready to be written as an image XObject.
/// </summary>
/// <remarks>
///     <para>
///         PdfKit embeds images; it does not decode pixels. Compressed image files are embedded in a form PDF readers
///         decode themselves, and pictures that need their pixels decoded are decoded by the caller with an imaging
///         library such as CanvasNet and passed as raw pixels to
///         <see cref="FromPixels(ReadOnlySpan{byte}, int, int, PdfPixelFormat)"/>.
///     </para>
///     <para>
///         An image is created once and can be drawn any number of times, on any page of any document: each document
///         stores it as one image XObject (ISO 32000-2 §8.9.5), however often it is drawn. All checking happens in the
///         factory methods, so malformed or unsupported data is reported when the image is created, never later when a
///         document is saved. The instance then holds the final, encoded sample data.
///     </para>
///     <para>
///         <see cref="FromJpeg(ReadOnlySpan{byte})"/> embeds JPEG data unchanged with the <c>DCTDecode</c> filter, so
///         there is no loss of quality and no decoding cost; readers decode it themselves. Gray, RGB (YCbCr), and
///         CMYK JPEGs, baseline or progressive, are supported; Adobe CMYK JPEGs, which store inverted values, get a
///         <c>/Decode</c> array that inverts them back, and a JPEG with an Adobe APP14 marker states the color
///         transform of the marker in the <c>/ColorTransform</c> decode parameter. EXIF orientation is not applied.
///     </para>
///     <para>
///         <see cref="FromJpeg2000(ReadOnlySpan{byte})"/> embeds a JPEG 2000 file or codestream unchanged with the
///         <c>JPXDecode</c> filter (alpha of the data as <c>/SMaskInData</c>), and
///         <see cref="FromTiff(ReadOnlySpan{byte})"/> embeds the CCITT Group 3 or Group 4 strips of a single-page
///         TIFF unchanged with the <c>CCITTFaxDecode</c> filter and the decode parameters its tags give; other TIFF
///         compressions are rejected with <see cref="PdfErrorCodes.ImageTiffUnsupported"/>. Neither decodes a pixel.
///         The reverse direction, <c>PdfPageImage.TryExportFile</c>, writes such images back to files from the same
///         container mapping.
///     </para>
///     <para>
///         <see cref="FromPng(ReadOnlySpan{byte})"/> embeds the compressed image data of a gray, RGB, or palette PNG
///         that is not interlaced unchanged, with the <c>FlateDecode</c> filter and the PNG predictor parameters
///         (<c>/DecodeParms</c>), so readers decode it themselves. Palette images stay indexed; a transparent key color
///         and a consecutive range of fully transparent palette entries become a color key mask (<c>/Mask</c>). PNGs
///         that would need their pixels decoded (an alpha channel, Adam7 interlacing, or partially transparent palette
///         entries) are rejected with <see cref="PdfUnsupportedFeatureException"/> and a specific
///         <see cref="PdfException.Code"/> (<see cref="PdfErrorCodes.ImagePngAlpha"/>,
///         <see cref="PdfErrorCodes.ImagePngInterlaced"/>, or <see cref="PdfErrorCodes.ImagePngPaletteTransparency"/>);
///         the exact accepted subset is described at <see cref="FromPng(ReadOnlySpan{byte})"/>. Gamma, color profiles,
///         and other ancillary chunks are not applied.
///     </para>
///     <para>
///         <see cref="FromPixels(ReadOnlySpan{byte}, int, int, PdfPixelFormat)"/> compresses a raw gray, RGB, or RGBA
///         buffer, and the alpha of an RGBA buffer, or a separate alpha buffer passed to
///         <see cref="FromPixels(ReadOnlySpan{byte}, int, int, PdfPixelFormat, ReadOnlySpan{byte})"/>, becomes a soft
///         mask (<c>/SMask</c>). Alpha in which every pixel is fully opaque never produces a soft mask.
///     </para>
///     <para>
///         <c>FlateDecode</c> with predictors needs PDF 1.2, color key masks PDF 1.3, soft masks PDF 1.4, 16-bit
///         samples and JPEG 2000 (<c>JPXDecode</c>, with <c>/SMaskInData</c>) PDF 1.5, and CCITT fax data PDF 1.0. The
///         document version is not raised automatically: the caller chooses a version that covers
///         the features used. Instances are immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class PdfImage
{
    /// <summary>
    ///     The predictor value that announces PNG row filters, chosen per row (ISO 32000-2 §7.4.4.4).
    /// </summary>
    private const int PngPredictor = 15;

    /// <summary>
    ///     The name <c>XObject</c>, the type of an image dictionary.
    /// </summary>
    private static readonly PdfName XObjectName = new("XObject");

    /// <summary>
    ///     The name <c>Image</c>, the subtype of an image dictionary.
    /// </summary>
    private static readonly PdfName ImageName = new("Image");

    /// <summary>
    ///     The name <c>Width</c>, the key of the image width.
    /// </summary>
    private static readonly PdfName WidthKey = new("Width");

    /// <summary>
    ///     The name <c>Height</c>, the key of the image height.
    /// </summary>
    private static readonly PdfName HeightKey = new("Height");

    /// <summary>
    ///     The name <c>ColorSpace</c>, the key of the image color space.
    /// </summary>
    private static readonly PdfName ColorSpaceKey = new("ColorSpace");

    /// <summary>
    ///     The name <c>BitsPerComponent</c>, the key of the sample component size.
    /// </summary>
    private static readonly PdfName BitsPerComponentKey = new("BitsPerComponent");

    /// <summary>
    ///     The name <c>Decode</c>, the key of the decode array that maps samples to color component values.
    /// </summary>
    private static readonly PdfName DecodeKey = new("Decode");

    /// <summary>
    ///     The name <c>Mask</c>, the key of a color key mask.
    /// </summary>
    private static readonly PdfName MaskKey = new("Mask");

    /// <summary>
    ///     The name <c>SMask</c>, the key of a soft mask.
    /// </summary>
    private static readonly PdfName SoftMaskKey = new("SMask");

    /// <summary>
    ///     The name <c>Predictor</c>, the key of the predictor in the decode parameters.
    /// </summary>
    private static readonly PdfName PredictorKey = new("Predictor");

    /// <summary>
    ///     The name <c>Colors</c>, the key of the number of samples per pixel in the decode parameters.
    /// </summary>
    private static readonly PdfName ColorsKey = new("Colors");

    /// <summary>
    ///     The name <c>Columns</c>, the key of the number of pixels per row in the decode parameters.
    /// </summary>
    private static readonly PdfName ColumnsKey = new("Columns");

    /// <summary>
    ///     The name <c>ColorTransform</c>, the key of the color transform in the <c>DCTDecode</c> decode parameters.
    /// </summary>
    private static readonly PdfName ColorTransformKey = new("ColorTransform");

    /// <summary>
    ///     The name <c>K</c>, the key of the CCITT coding scheme in the decode parameters.
    /// </summary>
    private static readonly PdfName KKey = new("K");

    /// <summary>
    ///     The name <c>Rows</c>, the key of the number of rows in the CCITT decode parameters.
    /// </summary>
    private static readonly PdfName RowsKey = new("Rows");

    /// <summary>
    ///     The name <c>BlackIs1</c>, the key of the CCITT pixel polarity.
    /// </summary>
    private static readonly PdfName BlackIs1Key = new("BlackIs1");

    /// <summary>
    ///     The name <c>EncodedByteAlign</c>, the key of the CCITT row alignment.
    /// </summary>
    private static readonly PdfName EncodedByteAlignKey = new("EncodedByteAlign");

    /// <summary>
    ///     The name <c>EndOfLine</c>, the key of the CCITT end-of-line codes.
    /// </summary>
    private static readonly PdfName EndOfLineKey = new("EndOfLine");

    /// <summary>
    ///     The name <c>EndOfBlock</c>, the key of the CCITT end-of-block code.
    /// </summary>
    private static readonly PdfName EndOfBlockKey = new("EndOfBlock");

    /// <summary>
    ///     The name <c>DCTDecode</c>, the filter of JPEG data.
    /// </summary>
    private static readonly PdfName DctDecodeName = new("DCTDecode");

    /// <summary>
    ///     The name <c>JPXDecode</c>, the filter of JPEG 2000 data.
    /// </summary>
    private static readonly PdfName JpxDecodeName = new("JPXDecode");

    /// <summary>
    ///     The name <c>CCITTFaxDecode</c>, the filter of CCITT Group 3 and Group 4 data.
    /// </summary>
    private static readonly PdfName CcittFaxDecodeName = new("CCITTFaxDecode");

    /// <summary>
    ///     The name <c>SMaskInData</c>, the key that tells readers the alpha channel of JPEG 2000 data is the soft mask.
    /// </summary>
    private static readonly PdfName SMaskInDataKey = new("SMaskInData");

    /// <summary>
    ///     The name <c>DeviceGray</c>.
    /// </summary>
    private static readonly PdfName DeviceGrayName = new("DeviceGray");

    /// <summary>
    ///     The name <c>DeviceRGB</c>.
    /// </summary>
    private static readonly PdfName DeviceRgbName = new("DeviceRGB");

    /// <summary>
    ///     The name <c>DeviceCMYK</c>.
    /// </summary>
    private static readonly PdfName DeviceCmykName = new("DeviceCMYK");

    /// <summary>
    ///     The name <c>Indexed</c>, the family of palette color spaces.
    /// </summary>
    private static readonly PdfName IndexedName = new("Indexed");

    /// <summary>
    ///     The decode array that inverts the four components of an Adobe CMYK JPEG, which stores inverted values.
    /// </summary>
    private static readonly int[] InvertedCmykDecode = [1, 0, 1, 0, 1, 0, 1, 0];

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfImage"/> class with its image stream content.
    /// </summary>
    /// <param name="width">The width in samples.</param>
    /// <param name="height">The height in samples.</param>
    /// <param name="bitsPerComponent">The component size in bits.</param>
    /// <param name="colorSpace">The color space of the samples.</param>
    /// <param name="filter">The filter that encoded <paramref name="data"/>.</param>
    /// <param name="data">The encoded samples, owned by the instance.</param>
    private PdfImage(
        int width,
        int height,
        int bitsPerComponent,
        PdfImageColorSpace colorSpace,
        PdfName filter,
        byte[] data)
    {
        Width = width;
        Height = height;
        BitsPerComponent = bitsPerComponent;
        ColorSpace = colorSpace;
        Filter = filter;
        Data = data;
    }

    /// <summary>
    ///     Gets the width of the image in samples (pixels).
    /// </summary>
    public int Width { get; }

    /// <summary>
    ///     Gets the height of the image in samples (pixels).
    /// </summary>
    public int Height { get; }

    /// <summary>
    ///     Gets the number of bits of each color component (of each palette index for an indexed image): 1, 2, 4, 8,
    ///     or 16; for JPEG 2000 data, the depth its first component has, which the data itself carries.
    /// </summary>
    public int BitsPerComponent { get; }

    /// <summary>
    ///     Gets the color space of the samples; for JPEG 2000 data, the color space its channels imply (gray, RGB, or
    ///     CMYK), although the color space the data states is used when it has one.
    /// </summary>
    public PdfImageColorSpace ColorSpace { get; }

    /// <summary>
    ///     Gets a value indicating whether the image has varying transparency, written as a soft mask
    ///     (<c>/SMask</c>), or for JPEG 2000 data as the alpha channel the data carries (<c>/SMaskInData</c>).
    /// </summary>
    /// <remarks>
    ///     The alpha of an RGBA buffer or a separate alpha buffer, when some pixel is not fully opaque, and the alpha
    ///     channel of a JPEG 2000 file whose channel definitions declare one. JPEG, PNG, and TIFF images never have
    ///     one.
    /// </remarks>
    public bool HasAlpha => SoftMask is not null || SMaskInData > 0;

    /// <summary>
    ///     Gets a value indicating whether the image has fully transparent samples, written as a color key mask
    ///     (<c>/Mask</c>).
    /// </summary>
    /// <remarks>
    ///     Only PNG images can have a color key mask: the transparent key color of a gray or RGB PNG, or the range of
    ///     fully transparent palette entries of a palette PNG.
    /// </remarks>
    public bool HasColorKeyMask => ColorKeyMask is not null;

    /// <summary>
    ///     Gets the filter that encoded <see cref="Data"/>: <c>DCTDecode</c>, <c>FlateDecode</c>, <c>JPXDecode</c>, or
    ///     <c>CCITTFaxDecode</c>.
    /// </summary>
    private PdfName Filter { get; }

    /// <summary>
    ///     Gets the encoded samples; never modified, so every document's image stream can share them.
    /// </summary>
    private byte[] Data { get; }

    /// <summary>
    ///     Gets the palette as RGB triples for an indexed image, or <see langword="null"/>.
    /// </summary>
    private byte[]? Palette { get; init; }

    /// <summary>
    ///     Gets the decode array, or <see langword="null"/> for the default mapping.
    /// </summary>
    private int[]? DecodeValues { get; init; }

    /// <summary>
    ///     Gets the color key mask as minimum and maximum pairs per component (palette indices for an indexed image),
    ///     or <see langword="null"/>.
    /// </summary>
    private int[]? ColorKeyMask { get; init; }

    /// <summary>
    ///     Gets the Flate-encoded 8-bit alpha samples of the soft mask, or <see langword="null"/>.
    /// </summary>
    private byte[]? SoftMask { get; init; }

    /// <summary>
    ///     Gets the decode parameters of the filter (<c>/DecodeParms</c>) as keys and immutable values, or
    ///     <see langword="null"/> when the data needs none.
    /// </summary>
    private IReadOnlyList<KeyValuePair<PdfName, PdfObject>>? FilterParameters { get; init; }

    /// <summary>
    ///     Gets the <c>/SMaskInData</c> value of JPEG 2000 data whose alpha channel is the soft mask: 1, or 2 for
    ///     premultiplied color; 0 for none.
    /// </summary>
    private int SMaskInData { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the image dictionary leaves out the color space because the JPEG 2000 data
    ///     states it (ISO 32000-2 §8.9.5.1: a color space is not required for <c>JPXDecode</c>, and when present it
    ///     overrides the data's own). The bit depth is always left out for <c>JPXDecode</c>.
    /// </summary>
    private bool UsesColorSpaceOfData { get; init; }

    /// <summary>
    ///     Creates an image from JPEG data (a <c>byte[]</c> converts implicitly).
    /// </summary>
    /// <remarks>
    ///     The JPEG markers up to the first scan are read for the width, height, component count (1 gray, 3 RGB, 4
    ///     CMYK), and the entropy-coded data is checked, without decoding it, to end with the end-of-image marker.
    ///     The data itself is embedded unchanged with the <c>DCTDecode</c> filter. A
    ///     four-component JPEG with an Adobe APP14 marker gets the decode array <c>[1 0 1 0 1 0 1 0]</c>, because
    ///     Adobe applications store CMYK inverted; a three- or four-component JPEG with that marker also gets the
    ///     decode parameter <c>/ColorTransform</c> from the marker's transform byte (1 for YCbCr or YCCK, 0 for
    ///     RGB or CMYK), so the dictionary states what the marker announces.
    /// </remarks>
    /// <param name="data">The complete JPEG data; copied.</param>
    /// <returns>The image, embedding the data unchanged.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the JPEG data is malformed: no start-of-image marker, a missing or invalid frame header, an
    ///     invalid or truncated marker segment, no start-of-scan marker, a scan without entropy-coded data, or no
    ///     end-of-image marker after the last scan. <see cref="PdfFormatException.Offset"/>
    ///     is the position in the JPEG data.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the JPEG is lossless, hierarchical, or arithmetic-coded, has 12-bit precision, has a component
    ///     count other than 1, 3, or 4, or defers its height to a DNL marker.
    /// </exception>
    public static PdfImage FromJpeg(ReadOnlySpan<byte> data)
    {
        // Read the frame values; the data itself is embedded as it is
        var info = JpegReader.Read(data);
        var colorSpace = info.Components switch
        {
            1 => PdfImageColorSpace.DeviceGray,
            3 => PdfImageColorSpace.DeviceRgb,
            _ => PdfImageColorSpace.DeviceCmyk,
        };

        return new PdfImage(info.Width, info.Height, info.BitsPerComponent, colorSpace, DctDecodeName, data.ToArray())
        {
            DecodeValues = info.Components == 4 && info.AdobeTransform is not null ? InvertedCmykDecode : null,
            FilterParameters = GetColorTransform(info),
        };
    }

    /// <summary>
    ///     Creates an image from JPEG data read from a stream.
    /// </summary>
    /// <param name="stream">The stream, read from its current position to its end and left open.</param>
    /// <returns>The image, embedding the data unchanged.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="stream"/> is not readable.</exception>
    /// <exception cref="IOException">Thrown when reading the stream fails.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the JPEG data is malformed (see <see cref="FromJpeg(ReadOnlySpan{byte})"/>).
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the JPEG uses a feature that is not supported (see <see cref="FromJpeg(ReadOnlySpan{byte})"/>).
    /// </exception>
    public static PdfImage FromJpeg(Stream stream) => FromJpeg(ReadAll(stream));

    /// <summary>
    ///     Creates an image from PNG data (a <c>byte[]</c> converts implicitly), embedding its compressed image data without decoding any pixel.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         PdfKit embeds images; it does not decode pixels. The image data of the PNG (its <c>IDAT</c> chunks
    ///         joined) is embedded unchanged with the <c>FlateDecode</c> filter and the decode parameters
    ///         <c>&lt;&lt;/Predictor 15 /Colors c /BitsPerComponent d /Columns w&gt;&gt;</c>, with which PDF readers
    ///         reverse the PNG row filters themselves.
    ///     </para>
    ///     <para>
    ///         <strong>Accepted subset.</strong> Exactly these PNGs are embedded, and only when they are not
    ///         interlaced (interlace method 0):
    ///     </para>
    ///     <list type="bullet">
    ///         <item>
    ///             <description>
    ///                 color type 0 (gray) at bit depth 1, 2, 4, 8, or 16, as DeviceGray at that bit depth;
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <description>
    ///                 color type 2 (RGB) at bit depth 8 or 16, as DeviceRGB at that bit depth;
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <description>
    ///                 color type 3 (palette) at bit depth 1, 2, 4, or 8, as
    ///                 <c>[/Indexed /DeviceRGB n &lt;palette&gt;]</c> with the palette extended with black entries to
    ///                 2^depth entries (n = 2^depth − 1), so that any index a pixel can hold has a defined color.
    ///             </description>
    ///         </item>
    ///     </list>
    ///     <para>
    ///         <strong>Transparency (<c>tRNS</c>).</strong> The transparent key color of a gray or RGB PNG becomes a
    ///         color key mask <c>/Mask [v v]</c> or <c>[r r g g b b]</c>, unless it lies beyond the bit depth and so
    ///         matches no pixel. In a palette PNG, <c>tRNS</c> is accepted only when every entry it lists is fully
    ///         transparent (alpha 0) or fully opaque (alpha 255; entries beyond the chunk are opaque) and the fully
    ///         transparent entries are consecutive: they become the index color key mask <c>/Mask [first last]</c>, and
    ///         a chunk of only opaque entries adds no mask. A palette PNG with a partially transparent entry (alpha 1
    ///         to 254), or with transparent entries that are not one range of indices, is rejected.
    ///     </para>
    ///     <para>
    ///         <strong>Chunks.</strong> The signature, every chunk's length and CRC-32, the order and content of
    ///         <c>IHDR</c>, <c>PLTE</c>, <c>tRNS</c>, <c>IDAT</c>, and <c>IEND</c>, and the two-byte zlib header of the
    ///         image data are checked; the compressed data is not inflated, so damage inside it is not detected here,
    ///         and readers show such an image damaged. Ancillary chunks are skipped and have no effect: gamma
    ///         (<c>gAMA</c>), chromaticities (<c>cHRM</c>), the color profile (<c>iCCP</c>), the sRGB rendering intent
    ///         (<c>sRGB</c>), the suggested palette (<c>sPLT</c>), the background, physical size, text, and time
    ///         chunks are not applied or written; the image is always DeviceGray, DeviceRGB, or an indexed DeviceRGB.
    ///         An unknown critical chunk is rejected.
    ///     </para>
    ///     <para>
    ///         <strong>Rejected variants.</strong> A PNG that would need its pixels decoded is rejected with
    ///         <see cref="PdfUnsupportedFeatureException"/>, whose message names the variant and points to
    ///         <see cref="FromPixels(ReadOnlySpan{byte}, int, int, PdfPixelFormat)"/> (which supports alpha), and whose
    ///         <see cref="PdfException.Code"/> is specific:
    ///     </para>
    ///     <list type="bullet">
    ///         <item>
    ///             <description>
    ///                 an alpha channel, color type 4 (gray with alpha) or 6 (RGB with alpha):
    ///                 <see cref="PdfErrorCodes.ImagePngAlpha"/>;
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <description>
    ///                 Adam7 interlacing: <see cref="PdfErrorCodes.ImagePngInterlaced"/>;
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <description>
    ///                 palette transparency that is partial or not one range of fully transparent entries:
    ///                 <see cref="PdfErrorCodes.ImagePngPaletteTransparency"/>;
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <description>
    ///                 an unknown critical chunk: <see cref="PdfErrorCodes.ImageUnsupported"/>.
    ///             </description>
    ///         </item>
    ///     </list>
    ///     <para>
    ///         Decode such a PNG with an imaging library (for example CanvasNet) and create the image with
    ///         <see cref="FromPixels(ReadOnlySpan{byte}, int, int, PdfPixelFormat)"/> or
    ///         <see cref="FromPixels(ReadOnlySpan{byte}, int, int, PdfPixelFormat, ReadOnlySpan{byte})"/>.
    ///     </para>
    /// </remarks>
    /// <param name="data">The complete PNG data; only read.</param>
    /// <returns>The image, embedding the compressed PNG image data unchanged.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the PNG data is malformed: wrong signature, a truncated chunk, a CRC mismatch, a missing,
    ///     invalid, or misplaced required chunk, an invalid palette or transparency chunk, image data that does not
    ///     start with a valid zlib header, or a header that implies more than 512 MiB of image data.
    ///     <see cref="PdfFormatException.Offset"/> is the position in the PNG data.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the PNG has an alpha channel, is interlaced, has partially transparent palette entries or fully
    ///     transparent palette entries that are not one range of indices, or has an unknown critical chunk; see the
    ///     remarks for the code of each. The message tells the caller to decode the image and pass its pixels
    ///     to <c>FromPixels</c> instead.
    /// </exception>
    public static PdfImage FromPng(ReadOnlySpan<byte> data)
    {
        // Read the container only; the compressed image data is embedded as it is
        var png = PngReader.Read(data);
        var colorSpace = ImageContainerMap.GetImageColorSpace(png.ColorType);
        return new PdfImage(png.Width, png.Height, png.BitDepth, colorSpace, PdfNames.FlateDecode, png.ImageData)
        {
            Palette = png.Palette,
            ColorKeyMask = png.TransparentRanges,
            FilterParameters =
            [
                new(PredictorKey, new PdfInteger(PngPredictor)),
                new(ColorsKey, new PdfInteger(png.Colors)),
                new(BitsPerComponentKey, new PdfInteger(png.BitDepth)),
                new(ColumnsKey, new PdfInteger(png.Width)),
            ],
        };
    }

    /// <summary>
    ///     Creates an image from PNG data read from a stream.
    /// </summary>
    /// <param name="stream">The stream, read from its current position to its end and left open.</param>
    /// <returns>The image, embedding the compressed PNG image data unchanged.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="stream"/> is not readable.</exception>
    /// <exception cref="IOException">Thrown when reading the stream fails.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the PNG data is malformed (see <see cref="FromPng(ReadOnlySpan{byte})"/>).
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the PNG would need its pixels decoded or has an unknown critical chunk (see
    ///     <see cref="FromPng(ReadOnlySpan{byte})"/>).
    /// </exception>
    public static PdfImage FromPng(Stream stream) => FromPng(ReadAll(stream));

    /// <summary>
    ///     Creates an image from JPEG 2000 data (a <c>byte[]</c> converts implicitly), embedding it unchanged with the
    ///     <c>JPXDecode</c> filter.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         PdfKit embeds images; it does not decode pixels. The data (a <c>.jp2</c> file or a raw <c>.j2k</c>
    ///         codestream) is embedded unchanged and PDF readers decode it themselves (ISO 32000-2 §7.4.9). Only
    ///         headers are read: for a JP2 file the image header, color specification, palette, and channel definition
    ///         boxes (ISO/IEC 15444-1 Annex I), and for both the SIZ marker segment of the codestream.
    ///     </para>
    ///     <para>
    ///         <strong>Image dictionary.</strong> <c>/Width</c> and <c>/Height</c> come from the data.
    ///         <c>/BitsPerComponent</c> is left out because the data carries its own depth. <c>/ColorSpace</c> is
    ///         left out when the JP2 file has a color specification box, because PDF readers then use the data's own
    ///         color space (ISO 32000-2 §8.9.5.1: the entry is not required for <c>JPXDecode</c>, and when present it
    ///         overrides the data's); for a JP2 file without one and for a raw codestream, which has none, it is
    ///         <c>DeviceGray</c>, <c>DeviceRGB</c>, or <c>DeviceCMYK</c> by the number of color channels (1, 3, or 4;
    ///         a raw codestream has no channel definitions, so its 1, 3, or 4 components are gray, RGB, or CMYK, and a
    ///         four-component codestream is CMYK, never RGB with alpha). <see cref="ColorSpace"/> reports that same
    ///         color space for every JPEG 2000 image, and <see cref="BitsPerComponent"/> the depth of the first
    ///         component.
    ///     </para>
    ///     <para>
    ///         <strong>Alpha.</strong> A JP2 file whose channel definition box declares an opacity channel (type 1)
    ///         gets <c>/SMaskInData 1</c>, and one that declares a premultiplied opacity channel (type 2)
    ///         <c>/SMaskInData 2</c>, so readers use the channel as the image's soft mask; <see cref="HasAlpha"/> is
    ///         then true. Without a channel definition box no channel is taken for alpha. More than one alpha channel
    ///         is unsupported.
    ///     </para>
    ///     <para>
    ///         JPEG 2000 needs PDF 1.5. The color channels must be 1 (gray), 3 (RGB or sYCC), or 4 (CMYK); a palette
    ///         makes its columns the channels. The codestream is not examined beyond SIZ, so damage inside it is not
    ///         detected here.
    ///     </para>
    /// </remarks>
    /// <param name="data">The complete JPEG 2000 data; copied.</param>
    /// <returns>The image, embedding the data unchanged.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data is neither a JP2 file nor a codestream, a box or the SIZ segment is invalid, cut off, or
    ///     runs past the data, a JP2 file has no header or codestream box, or the header boxes disagree with the
    ///     codestream. <see cref="PdfFormatException.Offset"/> is the position in the data.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown with <see cref="PdfErrorCodes.ImageJpeg2000Unsupported"/> when the channels are not gray, RGB, or CMYK
    ///     with at most one alpha channel, or a raw codestream has a component count other than 1, 3, or 4.
    /// </exception>
    public static PdfImage FromJpeg2000(ReadOnlySpan<byte> data)
    {
        // Read the header values; the data itself is embedded as it is
        var info = Jpeg2000Reader.Read(data);
        var colorSpace = info.ColorChannels switch
        {
            1 => PdfImageColorSpace.DeviceGray,
            3 => PdfImageColorSpace.DeviceRgb,
            _ => PdfImageColorSpace.DeviceCmyk,
        };

        return new PdfImage(info.Width, info.Height, info.BitsPerComponent, colorSpace, JpxDecodeName, data.ToArray())
        {
            SMaskInData = info.AlphaMode,
            UsesColorSpaceOfData = info.IsJp2 && info.HasColorSpecification,
        };
    }

    /// <summary>
    ///     Creates an image from JPEG 2000 data read from a stream.
    /// </summary>
    /// <param name="stream">The stream, read from its current position to its end and left open.</param>
    /// <returns>The image, embedding the data unchanged.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="stream"/> is not readable.</exception>
    /// <exception cref="IOException">Thrown when reading the stream fails.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data is malformed (see <see cref="FromJpeg2000(ReadOnlySpan{byte})"/>).
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the channel layout is not supported (see <see cref="FromJpeg2000(ReadOnlySpan{byte})"/>).
    /// </exception>
    public static PdfImage FromJpeg2000(Stream stream) => FromJpeg2000(ReadAll(stream));

    /// <summary>
    ///     Creates an image from a single-page TIFF file with CCITT Group 3 or Group 4 compression (a <c>byte[]</c>
    ///     converts implicitly), embedding its compressed strips unchanged with the <c>CCITTFaxDecode</c> filter.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         PdfKit embeds images; it does not decode pixels. CCITT data is the same bit stream in a TIFF file and
    ///         in a PDF stream, so only the tags are read (both byte orders) and the data is embedded unchanged; PDF
    ///         readers decode it themselves (ISO 32000-2 §7.4.6). The image is bilevel: 1 bit per component,
    ///         <c>DeviceGray</c>.
    ///     </para>
    ///     <para>
    ///         <strong>Decode parameters</strong> (the table the export shares, see
    ///         <c>PdfPageImage.TryExportFile</c>): Compression 4 is <c>/K -1</c>; Compression 3 is <c>/K 0</c>, or
    ///         <c>/K 4</c> when <c>T4Options</c> bit 0 says two-dimensional coding (any positive value tells readers
    ///         that rows are tagged), with <c>/EndOfLine true</c> and <c>/EncodedByteAlign true</c> when bit 2 says
    ///         fill bits. Photometric interpretation 1 (black is zero) is <c>/BlackIs1 true</c>; 0 (white is zero) is
    ///         the default. <c>/Columns</c> is the image width, <c>/Rows</c> its length, and <c>/EndOfBlock false</c>,
    ///         because the number of rows is known and a TIFF strip carries no end-of-block code of its own. The
    ///         resolution tags are not used (the size on the page is set when the image is drawn).
    ///     </para>
    ///     <para>
    ///         <strong>Strips.</strong> Every strip of a TIFF file is coded independently, so a Group 4 file with
    ///         several strips cannot simply have its strips joined: the second strip's first row would be coded against
    ///         a white line instead of the row above it. A single strip is always accepted. Several strips are accepted
    ///         only for one-dimensional Group 3 data (T4Options bit 0 clear), whose rows do not depend on one another
    ///         and each start with an end-of-line code, so the strips are joined unchanged in strip order; every strip
    ///         must then start with an end-of-line code. Group 4 and two-dimensional Group 3 files with several strips
    ///         are unsupported.
    ///     </para>
    ///     <para>
    ///         <strong>Unsupported</strong> (<see cref="PdfErrorCodes.ImageTiffUnsupported"/>, with a message that points
    ///         to <see cref="FromPixels(ReadOnlySpan{byte}, int, int, PdfPixelFormat)"/>): other compressions, several
    ///         pages, BigTIFF, anything but one bilevel sample per pixel, a fill order other than 1, the uncompressed
    ///         mode, and the several-strip cases above. The data is not examined beyond the tags, so damage inside it is
    ///         not detected here.
    ///     </para>
    /// </remarks>
    /// <param name="data">The complete TIFF file; only read.</param>
    /// <returns>The image, embedding the compressed strips unchanged.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the TIFF data is malformed: not a TIFF file, a directory entry, value, or strip that is invalid
    ///     or runs past the data, a missing required tag, or a strip count that does not match the image length.
    ///     <see cref="PdfFormatException.Offset"/> is the position in the data.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown with <see cref="PdfErrorCodes.ImageTiffUnsupported"/> for a TIFF that would need its pixels processed
    ///     or whose strips cannot be joined unchanged.
    /// </exception>
    public static PdfImage FromTiff(ReadOnlySpan<byte> data)
    {
        // Read the tags and the strips; the compressed data is embedded as it is
        var tiff = TiffReader.Read(data);
        var ccitt = ImageContainerMap.FromTiff(tiff.Tags);
        List<KeyValuePair<PdfName, PdfObject>> parameters =
        [
            new(KKey, new PdfInteger(ccitt.K)),
            new(ColumnsKey, new PdfInteger(tiff.Width)),
            new(RowsKey, new PdfInteger(tiff.Height)),
        ];
        AddFlag(parameters, BlackIs1Key, ccitt.BlackIs1);
        AddFlag(parameters, EncodedByteAlignKey, ccitt.EncodedByteAlign);
        AddFlag(parameters, EndOfLineKey, ccitt.EndOfLine);

        // The number of rows is known, so readers need no end-of-block code
        parameters.Add(new(EndOfBlockKey, PdfBoolean.False));
        return new PdfImage(tiff.Width, tiff.Height, 1, PdfImageColorSpace.DeviceGray, CcittFaxDecodeName, tiff.Data)
        {
            FilterParameters = parameters,
        };
    }

    /// <summary>
    ///     Creates an image from a single-page CCITT-compressed TIFF file read from a stream.
    /// </summary>
    /// <param name="stream">The stream, read from its current position to its end and left open.</param>
    /// <returns>The image, embedding the compressed strips unchanged.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="stream"/> is not readable.</exception>
    /// <exception cref="IOException">Thrown when reading the stream fails.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the TIFF data is malformed (see <see cref="FromTiff(ReadOnlySpan{byte})"/>).
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the TIFF would need its pixels processed (see <see cref="FromTiff(ReadOnlySpan{byte})"/>).
    /// </exception>
    public static PdfImage FromTiff(Stream stream) => FromTiff(ReadAll(stream));

    /// <summary>
    ///     Creates an image from a raw pixel buffer.
    /// </summary>
    /// <remarks>
    ///     This is the way to place pictures whose pixels were decoded or rendered by the caller, for example with an
    ///     imaging library such as CanvasNet: PdfKit only arranges and compresses the bytes. The pixels are compressed
    ///     with <c>FlateDecode</c> as an 8-bit gray or RGB image. The alpha of <see cref="PdfPixelFormat.Rgba32"/>
    ///     (straight, not premultiplied) becomes an 8-bit soft mask, unless every pixel is fully opaque.
    /// </remarks>
    /// <param name="pixels">
    ///     The pixels in <paramref name="format"/>, rows top to bottom, left to right, without row padding; copied.
    /// </param>
    /// <param name="width">The number of pixels per row; must be positive.</param>
    /// <param name="height">The number of rows; must be positive.</param>
    /// <param name="format">The layout of each pixel.</param>
    /// <returns>The image.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="width"/> or <paramref name="height"/> is not positive or
    ///     <paramref name="format"/> is not defined.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the length of <paramref name="pixels"/> is not width × height × the bytes per pixel of
    ///     <paramref name="format"/>.
    /// </exception>
    public static PdfImage FromPixels(ReadOnlySpan<byte> pixels, int width, int height, PdfPixelFormat format) =>
        FromSamples(RawImageEncoder.SplitPixels(pixels, width, height, format), width, height, format);

    /// <summary>
    ///     Creates an image from a raw gray or RGB pixel buffer and a separate alpha buffer.
    /// </summary>
    /// <remarks>
    ///     Imaging libraries often hold the alpha of a picture apart from its colors; this overload takes both without
    ///     interleaving them first. The pixels are compressed with <c>FlateDecode</c> as an 8-bit gray or RGB image,
    ///     and the alpha (straight, not premultiplied; 0 fully transparent, 255 fully opaque) becomes an 8-bit soft
    ///     mask, unless every pixel is fully opaque. PdfKit only arranges and compresses the bytes.
    /// </remarks>
    /// <param name="pixels">
    ///     The pixels in <paramref name="format"/>, rows top to bottom, left to right, without row padding; copied.
    /// </param>
    /// <param name="width">The number of pixels per row; must be positive.</param>
    /// <param name="height">The number of rows; must be positive.</param>
    /// <param name="format">
    ///     The layout of each pixel: <see cref="PdfPixelFormat.Gray8"/> or <see cref="PdfPixelFormat.Rgb24"/>.
    /// </param>
    /// <param name="alpha">One alpha byte per pixel, in the same order as <paramref name="pixels"/>; copied.</param>
    /// <returns>The image.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="width"/> or <paramref name="height"/> is not positive or
    ///     <paramref name="format"/> is not defined.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the length of <paramref name="pixels"/> is not width × height × the bytes per pixel of
    ///     <paramref name="format"/>, when <paramref name="format"/> is <see cref="PdfPixelFormat.Rgba32"/>, which
    ///     already carries alpha, or when the length of <paramref name="alpha"/> is not width × height.
    /// </exception>
    public static PdfImage FromPixels(
        ReadOnlySpan<byte> pixels,
        int width,
        int height,
        PdfPixelFormat format,
        ReadOnlySpan<byte> alpha) =>
        FromSamples(RawImageEncoder.SplitPixels(pixels, width, height, format, alpha), width, height, format);

    /// <summary>
    ///     Adds the image XObject of this image, and its soft mask if it has one, to a document.
    /// </summary>
    /// <remarks>
    ///     The content building code calls this once per document and image, and refers to the returned reference
    ///     from page and form resources. Each call creates new stream objects (sharing the immutable encoded data),
    ///     so the image can be added to any number of documents. The soft mask, when present, is added first and
    ///     referenced from the image's <c>/SMask</c> entry. The streams carry their <c>/Filter</c> (and, for PNG data,
    ///     their <c>/DecodeParms</c>), so a save writes them as they are.
    /// </remarks>
    /// <param name="addObject">
    ///     Adds an object to the document as a new indirect object and returns its reference, for example
    ///     <see cref="PdfDocument.AddObject"/>.
    /// </param>
    /// <returns>The reference to the image XObject.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="addObject"/> is null.</exception>
    internal PdfReference AddTo(Func<PdfObject, PdfReference> addObject)
    {
        ArgumentNullException.ThrowIfNull(addObject);

        // The image dictionary states the size, color space, component size, and filter of the samples; JPEG 2000 data
        // carries its own component size and, when it has a color specification, its own color space
        var dictionary = CreateImageDictionary(
            UsesColorSpaceOfData ? null : CreateColorSpace(),
            Filter == JpxDecodeName ? null : BitsPerComponent,
            Filter);
        if (DecodeValues is not null)
        {
            dictionary[DecodeKey] = CreateIntegerArray(DecodeValues);
        }

        if (ColorKeyMask is not null)
        {
            dictionary[MaskKey] = CreateIntegerArray(ColorKeyMask);
        }

        if (SMaskInData > 0)
        {
            dictionary[SMaskInDataKey] = new PdfInteger(SMaskInData);
        }

        // The filter's parameters (PNG predictors, CCITT fax parameters, the JPEG color transform) let readers decode
        if (FilterParameters is not null)
        {
            var parameters = new PdfDictionary();
            foreach (var (key, value) in FilterParameters)
            {
                parameters[key] = value;
            }

            dictionary[PdfNames.DecodeParms] = parameters;
        }

        // The soft mask is an 8-bit gray image of the same size whose samples are the alpha values
        if (SoftMask is not null)
        {
            var maskDictionary = CreateImageDictionary(DeviceGrayName, 8, PdfNames.FlateDecode);
            dictionary[SoftMaskKey] = addObject(new PdfStream(maskDictionary, SoftMask));
        }

        return addObject(new PdfStream(dictionary, Data));
    }

    /// <summary>
    ///     Creates an 8-bit image from checked and separated pixel samples.
    /// </summary>
    /// <param name="samples">The color samples and the optional alpha from <see cref="RawImageEncoder"/>.</param>
    /// <param name="width">The number of pixels per row.</param>
    /// <param name="height">The number of rows.</param>
    /// <param name="format">The pixel format the samples came from; gray stays gray, the others are RGB.</param>
    /// <returns>The image, with a soft mask when there is alpha.</returns>
    private static PdfImage FromSamples(SeparatedSamples samples, int width, int height, PdfPixelFormat format)
    {
        var colorSpace = format == PdfPixelFormat.Gray8 ? PdfImageColorSpace.DeviceGray : PdfImageColorSpace.DeviceRgb;
        return new PdfImage(
            width, height, 8, colorSpace, PdfNames.FlateDecode, RawImageEncoder.Compress(samples.Color))
        {
            SoftMask = CompressOptional(samples.Alpha),
        };
    }

    /// <summary>
    ///     Compresses optional samples.
    /// </summary>
    /// <param name="samples">The samples, or <see langword="null"/>.</param>
    /// <returns>The compressed samples, or <see langword="null"/>.</returns>
    private static byte[]? CompressOptional(byte[]? samples) =>
        samples is null ? null : RawImageEncoder.Compress(samples);

    /// <summary>
    ///     Creates the <c>DCTDecode</c> decode parameters that state the color transform an Adobe APP14 marker
    ///     announces.
    /// </summary>
    /// <param name="info">The JPEG values.</param>
    /// <returns>
    ///     <c>/ColorTransform 1</c> (YCbCr or YCCK) or <c>/ColorTransform 0</c> (RGB or CMYK) for a three- or
    ///     four-component JPEG with an Adobe marker; null otherwise, where the defaults (1 for three components, 0 for
    ///     four) already agree with what readers infer.
    /// </returns>
    private static KeyValuePair<PdfName, PdfObject>[]? GetColorTransform(JpegInfo info)
    {
        if (info.AdobeTransform is not { } transform || info.Components is not (3 or 4))
        {
            return null;
        }

        var isTransformed = transform != 0;
        return [new(ColorTransformKey, new PdfInteger(isTransformed ? 1 : 0))];
    }

    /// <summary>
    ///     Adds a boolean decode parameter that is true; a false value is the default and is left out.
    /// </summary>
    /// <param name="parameters">The parameters.</param>
    /// <param name="key">The parameter name.</param>
    /// <param name="value">The value.</param>
    private static void AddFlag(List<KeyValuePair<PdfName, PdfObject>> parameters, PdfName key, bool value)
    {
        if (value)
        {
            parameters.Add(new(key, PdfBoolean.True));
        }
    }

    /// <summary>
    ///     Reads the rest of a stream into memory.
    /// </summary>
    /// <param name="stream">The stream; left open.</param>
    /// <returns>The bytes from the current position to the end.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="stream"/> is not readable.</exception>
    private static byte[] ReadAll(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead)
        {
            throw new ArgumentException("The stream is not readable.", nameof(stream));
        }

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    /// <summary>
    ///     Creates an array of integers.
    /// </summary>
    /// <param name="values">The values.</param>
    /// <returns>A new array object.</returns>
    private static PdfArray CreateIntegerArray(int[] values) => [.. values.Select(value => new PdfInteger(value))];

    /// <summary>
    ///     Creates the dictionary of an image stream of this image's size.
    /// </summary>
    /// <param name="colorSpace">The color space object, or <see langword="null"/> to leave it out.</param>
    /// <param name="bitsPerComponent">The component size in bits, or <see langword="null"/> to leave it out.</param>
    /// <param name="filter">The filter of the stream data.</param>
    /// <returns>A new image dictionary.</returns>
    private PdfDictionary CreateImageDictionary(PdfObject? colorSpace, int? bitsPerComponent, PdfName filter)
    {
        var dictionary = new PdfDictionary
        {
            [PdfNames.Type] = XObjectName,
            [PdfNames.Subtype] = ImageName,
            [WidthKey] = new PdfInteger(Width),
            [HeightKey] = new PdfInteger(Height),
        };
        if (colorSpace is not null)
        {
            dictionary[ColorSpaceKey] = colorSpace;
        }

        if (bitsPerComponent is not null)
        {
            dictionary[BitsPerComponentKey] = new PdfInteger(bitsPerComponent.Value);
        }

        dictionary[PdfNames.Filter] = filter;
        return dictionary;
    }

    /// <summary>
    ///     Creates the color space object of the image.
    /// </summary>
    /// <returns>
    ///     A device color space name, or for an indexed image the array
    ///     <c>[/Indexed /DeviceRGB n &lt;palette&gt;]</c>, where n is the highest palette index.
    /// </returns>
    private PdfObject CreateColorSpace() => ColorSpace switch
    {
        PdfImageColorSpace.DeviceGray => DeviceGrayName,
        PdfImageColorSpace.DeviceRgb => DeviceRgbName,
        PdfImageColorSpace.DeviceCmyk => DeviceCmykName,
        _ => new PdfArray(
        [
            IndexedName,
            DeviceRgbName,
            new PdfInteger((Palette!.Length / 3) - 1),
            new PdfString(Palette, PdfStringFormat.Hexadecimal),
        ]),
    };
}
