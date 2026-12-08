using DemaConsulting.PdfKit.Images;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     An image that page content can draw: a JPEG, a PNG, or a raw pixel buffer, ready to be written as an image
///     XObject.
/// </summary>
/// <remarks>
///     <para>
///         An image is created once and can be drawn any number of times, on any page of any document: each document
///         stores it as one image XObject (ISO 32000-2 §8.9.5), however often it is drawn. All decoding and checking
///         happens in the factory methods, so malformed or unsupported data is reported when the image is created,
///         never later when a document is saved. The instance then holds the final, encoded sample data.
///     </para>
///     <para>
///         <see cref="FromJpeg(ReadOnlySpan{byte})"/> embeds JPEG data unchanged with the <c>DCTDecode</c> filter, so
///         there is no loss of quality and no decoding cost; readers decode it themselves. Gray, RGB (YCbCr), and
///         CMYK JPEGs, baseline or progressive, are supported; Adobe CMYK JPEGs, which store inverted values, get a
///         <c>/Decode</c> array that inverts them back. EXIF orientation is not applied.
///     </para>
///     <para>
///         <see cref="FromPng(ReadOnlySpan{byte})"/> decodes every PNG color type, bit depth, and interlace method
///         and re-compresses the samples with <c>FlateDecode</c> at their own bit depth. Palette images stay indexed;
///         an alpha channel becomes a soft mask (<c>/SMask</c>), the palette transparency of a palette image becomes
///         an 8-bit soft mask, and the transparent key color of a gray or RGB image becomes a color key mask
///         (<c>/Mask</c>). Gamma, color profiles, and other ancillary chunks are not applied.
///     </para>
///     <para>
///         <see cref="FromPixels"/> compresses a raw gray, RGB, or RGBA buffer; the alpha of an RGBA buffer becomes a
///         soft mask. An alpha channel in which every pixel is fully opaque never produces a soft mask.
///     </para>
///     <para>
///         Soft masks need PDF 1.4 and 16-bit samples need PDF 1.5. The document version is not raised
///         automatically: the caller chooses a version that covers the features used. Instances are immutable and
///         thread-safe.
///     </para>
/// </remarks>
public sealed class PdfImage
{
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
    public bool HasAlpha => SoftMask is not null;

    /// <summary>
    ///     Gets a value indicating whether the image has a transparent key color, written as a color key mask
    ///     (<c>/Mask</c>).
    /// </summary>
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
    ///     Gets the color key mask as minimum and maximum pairs per component, or <see langword="null"/>.
    /// </summary>
    private int[]? ColorKeyMask { get; init; }

    /// <summary>
    ///     Gets the Flate-encoded alpha samples of the soft mask, or <see langword="null"/>.
    /// </summary>
    private byte[]? SoftMask { get; init; }

    /// <summary>
    ///     Gets the component size of the soft mask in bits: 8 or 16.
    /// </summary>
    private int SoftMaskBits { get; init; }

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
    /// <returns>The decoded image.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the PNG data is malformed (see <see cref="FromPng(ReadOnlySpan{byte})"/>).
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the PNG has an unknown critical chunk.
    /// </exception>
    public static PdfImage FromPng(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return FromPng(new ReadOnlySpan<byte>(data));
    }

    /// <summary>
    ///     Creates an image from PNG data.
    /// </summary>
    /// <remarks>
    ///     Every color type (gray, RGB, palette, gray with alpha, RGB with alpha), every bit depth it allows (1, 2, 4,
    ///     8, 16), and both interlace methods are decoded. Gray and RGB images keep their bit depth, with a
    ///     transparent key color (<c>tRNS</c>) as a color key mask; palette images become indexed images, with their
    ///     palette transparency as an 8-bit soft mask; images with an alpha channel become gray or RGB images with
    ///     the alpha as a soft mask of the same bit depth, unless every pixel is fully opaque.
    /// </remarks>
    /// <param name="data">The complete PNG data; only read.</param>
    /// <returns>The decoded image.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the PNG data is malformed: wrong signature, a truncated chunk, a CRC mismatch, a missing,
    ///     invalid, or misplaced required chunk, an invalid palette or transparency chunk, image data that does not
    ///     inflate to the size the header implies or has an unknown row filter, a palette index beyond the palette,
    ///     or image data over 512 MiB. <see cref="PdfFormatException.Offset"/> is the position in the PNG data.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the PNG has an unknown critical chunk.
    /// </exception>
    public static PdfImage FromPng(ReadOnlySpan<byte> data)
    {
        // Decode the samples, then map the PNG color type to a PDF color space and masks
        var png = PngDecoder.Decode(data);
        return png.ColorType switch
        {
            PngDecoder.Gray => FromPngColor(png, PdfImageColorSpace.DeviceGray),
            PngDecoder.Rgb => FromPngColor(png, PdfImageColorSpace.DeviceRgb),
            PngDecoder.Palette => FromPngPalette(png),
            _ => FromPngAlpha(png),
        };
    }

    /// <summary>
    ///     Creates an image from PNG data read from a stream.
    /// </summary>
    /// <param name="stream">The stream, read from its current position to its end and left open.</param>
    /// <returns>The decoded image.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="stream"/> is not readable.</exception>
    /// <exception cref="IOException">Thrown when reading the stream fails.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the PNG data is malformed (see <see cref="FromPng(ReadOnlySpan{byte})"/>).
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the PNG has an unknown critical chunk.
    /// </exception>
    public static PdfImage FromPng(Stream stream) => FromPng(ReadAll(stream));

    /// <summary>
    ///     Creates an image from a raw pixel buffer.
    /// </summary>
    /// <remarks>
    ///     The pixels are compressed with <c>FlateDecode</c> as an 8-bit gray or RGB image. The alpha of
    ///     <see cref="PdfPixelFormat.Rgba32"/> (straight, not premultiplied) becomes an 8-bit soft mask, unless every
    ///     pixel is fully opaque.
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
    public static PdfImage FromPixels(ReadOnlySpan<byte> pixels, int width, int height, PdfPixelFormat format)
    {
        var samples = RawImageEncoder.SplitPixels(pixels, width, height, format);
        var colorSpace = format == PdfPixelFormat.Gray8 ? PdfImageColorSpace.DeviceGray : PdfImageColorSpace.DeviceRgb;
        return new PdfImage(
            width, height, 8, colorSpace, PdfName.FlateDecode, RawImageEncoder.Compress(samples.Color))
        {
            SoftMask = CompressOptional(samples.Alpha),
            SoftMaskBits = 8,
        };
    }

    /// <summary>
    ///     Adds the image XObject of this image, and its soft mask if it has one, to a document.
    /// </summary>
    /// <remarks>
    ///     The content building code calls this once per document and image, and refers to the returned reference
    ///     from page and form resources. Each call creates new stream objects (sharing the immutable encoded data),
    ///     so the image can be added to any number of documents. The soft mask, when present, is added first and
    ///     referenced from the image's <c>/SMask</c> entry. The streams carry their <c>/Filter</c>, so a save
    ///     writes them as they are.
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

        // The soft mask is a gray image of the same size whose samples are the alpha values
        if (SoftMask is not null)
        {
            var maskDictionary = CreateImageDictionary(DeviceGrayName, SoftMaskBits, PdfName.FlateDecode);
            dictionary[SoftMaskKey] = addObject(new PdfStream(maskDictionary, SoftMask));
        }

        return addObject(new PdfStream(dictionary, Data));
    }

    /// <summary>
    ///     Maps a decoded gray or RGB PNG, with its transparent key color if any.
    /// </summary>
    /// <param name="png">The decoded PNG.</param>
    /// <param name="colorSpace">The color space of its samples.</param>
    /// <returns>The image.</returns>
    private static PdfImage FromPngColor(PngImage png, PdfImageColorSpace colorSpace) =>
        new(png.Width, png.Height, png.BitDepth, colorSpace, PdfName.FlateDecode, RawImageEncoder.Compress(png.Samples))
        {
            ColorKeyMask = GetColorKeyMask(png),
        };

    /// <summary>
    ///     Maps a decoded palette PNG to an indexed image, with its palette transparency as a soft mask if any.
    /// </summary>
    /// <param name="png">The decoded PNG.</param>
    /// <returns>The image.</returns>
    private static PdfImage FromPngPalette(PngImage png) =>
        new(png.Width, png.Height, png.BitDepth, PdfImageColorSpace.Indexed, PdfName.FlateDecode,
            RawImageEncoder.Compress(png.Samples))
        {
            Palette = png.Palette,
            SoftMask = CompressOptional(GetPaletteAlpha(png)),
            SoftMaskBits = 8,
        };

    /// <summary>
    ///     Maps a decoded PNG with an alpha channel to a gray or RGB image with a soft mask of the same bit depth.
    /// </summary>
    /// <param name="png">The decoded PNG of color type 4 or 6.</param>
    /// <returns>The image.</returns>
    private static PdfImage FromPngAlpha(PngImage png)
    {
        var samples = RawImageEncoder.SplitAlpha(
            png.Samples, (long)png.Width * png.Height, png.Channels - 1, png.BitDepth / 8);
        var colorSpace = png.ColorType == PngDecoder.GrayAlpha
            ? PdfImageColorSpace.DeviceGray
            : PdfImageColorSpace.DeviceRgb;
        return new PdfImage(
            png.Width, png.Height, png.BitDepth, colorSpace, PdfName.FlateDecode, RawImageEncoder.Compress(samples.Color))
        {
            SoftMask = CompressOptional(samples.Alpha),
            SoftMaskBits = png.BitDepth,
        };
    }

    /// <summary>
    ///     Converts the transparent key color of a gray or RGB PNG into a color key mask.
    /// </summary>
    /// <param name="png">The decoded PNG.</param>
    /// <returns>
    ///     A minimum and maximum (both the key) per component, or <see langword="null"/> when the PNG has no key, or
    ///     its key lies beyond the bit depth and so matches no pixel.
    /// </returns>
    private static int[]? GetColorKeyMask(PngImage png)
    {
        if (png.Transparency is not { } key)
        {
            return null;
        }

        // Each key component is a 16-bit value; one beyond the bit depth can match no sample
        var maximum = (1 << png.BitDepth) - 1;
        var mask = new int[png.Channels * 2];
        for (var i = 0; i < png.Channels; i++)
        {
            var value = (key[i * 2] << 8) | key[(i * 2) + 1];
            if (value > maximum)
            {
                return null;
            }

            mask[i * 2] = value;
            mask[(i * 2) + 1] = value;
        }

        return mask;
    }

    /// <summary>
    ///     Builds the per-pixel alpha of a palette PNG from its palette transparency.
    /// </summary>
    /// <param name="png">The decoded palette PNG.</param>
    /// <returns>
    ///     One alpha byte per pixel (255 for entries beyond the transparency chunk), or <see langword="null"/> when
    ///     the PNG has no transparency or every pixel is fully opaque.
    /// </returns>
    private static byte[]? GetPaletteAlpha(PngImage png)
    {
        if (png.Transparency is not { } entryAlpha || RawImageEncoder.IsOpaque(entryAlpha))
        {
            return null;
        }

        // Look up the alpha of each pixel's palette entry
        var alpha = new byte[(long)png.Width * png.Height];
        var rowBytes = (int)PngDecoder.GetRowBytes(png.Width, 1, png.BitDepth);
        for (var y = 0; y < png.Height; y++)
        {
            var row = png.Samples.AsSpan(y * rowBytes, rowBytes);
            for (var x = 0; x < png.Width; x++)
            {
                var index = PngDecoder.ReadSample(row, x, png.BitDepth);
                alpha[((long)y * png.Width) + x] = index < entryAlpha.Length ? entryAlpha[index] : byte.MaxValue;
            }
        }

        return RawImageEncoder.IsOpaque(alpha) ? null : alpha;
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
    private static PdfArray CreateIntegerArray(int[] values) => new(values.Select(value => new PdfInteger(value)));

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
