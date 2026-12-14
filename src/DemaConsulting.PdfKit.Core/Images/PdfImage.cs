using DemaConsulting.PdfKit.Images;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     An image that page content can draw: a JPEG, a PNG, or a raw pixel buffer, ready to be written as an image
///     XObject.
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
///         <c>/Decode</c> array that inverts them back. EXIF orientation is not applied.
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
///         <c>FlateDecode</c> with predictors needs PDF 1.2, color key masks PDF 1.3, soft masks PDF 1.4, and 16-bit
///         samples PDF 1.5. The document version is not raised automatically: the caller chooses a version that covers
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
    ///     The name <c>DCTDecode</c>, the filter of JPEG data.
    /// </summary>
    private static readonly PdfName DctDecodeName = new("DCTDecode");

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
    ///     or 16.
    /// </summary>
    public int BitsPerComponent { get; }

    /// <summary>
    ///     Gets the color space of the samples.
    /// </summary>
    public PdfImageColorSpace ColorSpace { get; }

    /// <summary>
    ///     Gets a value indicating whether the image has varying transparency, written as a soft mask
    ///     (<c>/SMask</c>).
    /// </summary>
    /// <remarks>
    ///     Only images created from pixel buffers can have a soft mask: the alpha of an RGBA buffer or a separate alpha
    ///     buffer, when some pixel is not fully opaque. JPEG and PNG images never have one.
    /// </remarks>
    public bool HasAlpha => SoftMask is not null;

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
    ///     Gets the filter that encoded <see cref="Data"/>: <c>DCTDecode</c> or <c>FlateDecode</c>.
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
    ///     Gets the number of samples per pixel of PNG-predicted data (the <c>/Colors</c> decode parameter), or 0 when
    ///     the data is not predicted and needs no decode parameters.
    /// </summary>
    private int PredictorColors { get; init; }

    /// <summary>
    ///     Creates an image from JPEG data held in an array.
    /// </summary>
    /// <param name="data">The complete JPEG data; copied, so the caller may reuse the array.</param>
    /// <returns>The image, embedding the data unchanged.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the JPEG data is malformed (see <see cref="FromJpeg(ReadOnlySpan{byte})"/>).
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the JPEG uses a feature that is not supported (see <see cref="FromJpeg(ReadOnlySpan{byte})"/>).
    /// </exception>
    public static PdfImage FromJpeg(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return FromJpeg(new ReadOnlySpan<byte>(data));
    }

    /// <summary>
    ///     Creates an image from JPEG data.
    /// </summary>
    /// <remarks>
    ///     The JPEG markers up to the first scan are read for the width, height, component count (1 gray, 3 RGB, 4
    ///     CMYK), and precision; the data itself is embedded unchanged with the <c>DCTDecode</c> filter. A
    ///     four-component JPEG with an Adobe APP14 marker gets the decode array <c>[1 0 1 0 1 0 1 0]</c>, because
    ///     Adobe applications store CMYK inverted.
    /// </remarks>
    /// <param name="data">The complete JPEG data; copied.</param>
    /// <returns>The image, embedding the data unchanged.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the JPEG data is malformed: no start-of-image marker, a missing or invalid frame header, an
    ///     invalid or truncated marker segment, or no start-of-scan marker. <see cref="PdfFormatException.Offset"/>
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
    ///     Creates an image from PNG data held in an array.
    /// </summary>
    /// <param name="data">The complete PNG data; only read.</param>
    /// <returns>The image, embedding the compressed PNG image data unchanged.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the PNG data is malformed (see <see cref="FromPng(ReadOnlySpan{byte})"/>).
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the PNG would need its pixels decoded or has an unknown critical chunk (see
    ///     <see cref="FromPng(ReadOnlySpan{byte})"/>).
    /// </exception>
    public static PdfImage FromPng(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return FromPng(new ReadOnlySpan<byte>(data));
    }

    /// <summary>
    ///     Creates an image from PNG data, embedding its compressed image data without decoding any pixel.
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
        var colorSpace = png.ColorType switch
        {
            PngReader.Gray => PdfImageColorSpace.DeviceGray,
            PngReader.Rgb => PdfImageColorSpace.DeviceRgb,
            _ => PdfImageColorSpace.Indexed,
        };

        return new PdfImage(png.Width, png.Height, png.BitDepth, colorSpace, PdfName.FlateDecode, png.ImageData)
        {
            Palette = png.Palette,
            ColorKeyMask = png.TransparentRanges,
            PredictorColors = png.Colors,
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

        // The image dictionary states the size, color space, component size, and filter of the samples
        var dictionary = CreateImageDictionary(CreateColorSpace(), BitsPerComponent, Filter);
        if (DecodeValues is not null)
        {
            dictionary[DecodeKey] = CreateIntegerArray(DecodeValues);
        }

        if (ColorKeyMask is not null)
        {
            dictionary[MaskKey] = CreateIntegerArray(ColorKeyMask);
        }

        // PNG image data is still PNG-filtered; the decode parameters let readers reverse the row filters
        if (PredictorColors > 0)
        {
            dictionary[PdfName.DecodeParms] = new PdfDictionary
            {
                [PredictorKey] = new PdfInteger(PngPredictor),
                [ColorsKey] = new PdfInteger(PredictorColors),
                [BitsPerComponentKey] = new PdfInteger(BitsPerComponent),
                [ColumnsKey] = new PdfInteger(Width),
            };
        }

        // The soft mask is an 8-bit gray image of the same size whose samples are the alpha values
        if (SoftMask is not null)
        {
            var maskDictionary = CreateImageDictionary(DeviceGrayName, 8, PdfName.FlateDecode);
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
            width, height, 8, colorSpace, PdfName.FlateDecode, RawImageEncoder.Compress(samples.Color))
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
    /// <param name="colorSpace">The color space object.</param>
    /// <param name="bitsPerComponent">The component size in bits.</param>
    /// <param name="filter">The filter of the stream data.</param>
    /// <returns>A new image dictionary.</returns>
    private PdfDictionary CreateImageDictionary(PdfObject colorSpace, int bitsPerComponent, PdfName filter) =>
        new()
        {
            [PdfName.Type] = XObjectName,
            [PdfName.Subtype] = ImageName,
            [WidthKey] = new PdfInteger(Width),
            [HeightKey] = new PdfInteger(Height),
            [ColorSpaceKey] = colorSpace,
            [BitsPerComponentKey] = new PdfInteger(bitsPerComponent),
            [PdfName.Filter] = filter,
        };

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
