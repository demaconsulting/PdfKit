using DemaConsulting.PdfKit.Filters;

namespace DemaConsulting.PdfKit.Images;

/// <summary>
///     Pixel samples separated into their color components and their alpha.
/// </summary>
/// <remarks>
///     A plain result of <see cref="RawImageEncoder"/>, independent of the PDF object model. The arrays are new and
///     owned by the receiver. Instances are immutable references to those arrays.
/// </remarks>
/// <param name="Color">The 8-bit color components of every pixel, in pixel order.</param>
/// <param name="Alpha">
///     The 8-bit alpha of every pixel, or <see langword="null"/> when every pixel is fully opaque (or the input has no
///     alpha), so that no soft mask is needed.
/// </param>
internal readonly record struct SeparatedSamples(byte[] Color, byte[]? Alpha);

/// <summary>
///     Prepares raw 8-bit pixel buffers for an image XObject: checks them, arranges color and alpha into separate
///     arrays, and compresses samples.
/// </summary>
/// <remarks>
///     <para>
///         PdfKit embeds images; it does not decode pixels. The pixel buffers this class handles were decoded or
///         rendered by the caller (for example with an imaging library such as CanvasNet), and the class only
///         arranges and compresses their bytes. PDF images keep color and transparency apart: the color samples form
///         the image, and the alpha becomes a separate grayscale image, the soft mask (<c>/SMask</c>, ISO 32000-2
///         §11.6.5.3). The alpha of an RGBA buffer is therefore moved out of the interleaved pixels, and a separate
///         alpha buffer is copied as it is. Alpha in which every pixel is fully opaque is dropped, because a soft mask
///         that changes nothing only costs space and needs PDF 1.4.
///     </para>
///     <para>
///         Samples are compressed with the <c>FlateDecode</c> filter through the library's encoder, once, when the
///         image is created. The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class RawImageEncoder
{
    /// <summary>
    ///     The value of a fully opaque alpha byte.
    /// </summary>
    private const byte Opaque = 0xFF;

    /// <summary>
    ///     The number of color components of an RGB pixel.
    /// </summary>
    private const int RgbComponents = 3;

    /// <summary>
    ///     Gets the number of bytes of one pixel in a pixel format.
    /// </summary>
    /// <param name="format">The pixel format.</param>
    /// <returns>1 for gray, 3 for RGB, and 4 for RGBA.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="format"/> is not defined.</exception>
    public static int GetBytesPerPixel(PdfPixelFormat format) => format switch
    {
        PdfPixelFormat.Gray8 => 1,
        PdfPixelFormat.Rgb24 => 3,
        PdfPixelFormat.Rgba32 => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "The pixel format is not defined."),
    };

    /// <summary>
    ///     Checks a raw pixel buffer and separates it into color samples and alpha.
    /// </summary>
    /// <param name="pixels">The pixels, tightly packed rows top to bottom, in <paramref name="format"/>.</param>
    /// <param name="width">The number of pixels per row; must be positive.</param>
    /// <param name="height">The number of rows; must be positive.</param>
    /// <param name="format">The layout of each pixel.</param>
    /// <returns>
    ///     The color samples (gray or RGB, 8 bits each) and, for <see cref="PdfPixelFormat.Rgba32"/> with any pixel
    ///     not fully opaque, the alpha.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="width"/> or <paramref name="height"/> is not positive or
    ///     <paramref name="format"/> is not defined.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the length of <paramref name="pixels"/> is not width × height × the bytes per pixel.
    /// </exception>
    public static SeparatedSamples SplitPixels(ReadOnlySpan<byte> pixels, int width, int height, PdfPixelFormat format)
    {
        CheckPixels(pixels, width, height, format);

        // Only RGBA carries alpha; the other formats are already plain color samples
        return format == PdfPixelFormat.Rgba32
            ? SplitAlpha(pixels, (long)width * height)
            : new SeparatedSamples(pixels.ToArray(), null);
    }

    /// <summary>
    ///     Checks a raw gray or RGB pixel buffer and a separate alpha buffer and copies them.
    /// </summary>
    /// <param name="pixels">The pixels, tightly packed rows top to bottom, in <paramref name="format"/>.</param>
    /// <param name="width">The number of pixels per row; must be positive.</param>
    /// <param name="height">The number of rows; must be positive.</param>
    /// <param name="format">The layout of each pixel: <see cref="PdfPixelFormat.Gray8"/> or <see cref="PdfPixelFormat.Rgb24"/>.</param>
    /// <param name="alpha">One alpha byte per pixel, in pixel order.</param>
    /// <returns>
    ///     A copy of the color samples and, when any pixel is not fully opaque, a copy of the alpha.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="width"/> or <paramref name="height"/> is not positive or
    ///     <paramref name="format"/> is not defined.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the length of <paramref name="pixels"/> is not width × height × the bytes per pixel, when
    ///     <paramref name="format"/> is <see cref="PdfPixelFormat.Rgba32"/>, which already carries alpha, or when the
    ///     length of <paramref name="alpha"/> is not width × height.
    /// </exception>
    public static SeparatedSamples SplitPixels(
        ReadOnlySpan<byte> pixels,
        int width,
        int height,
        PdfPixelFormat format,
        ReadOnlySpan<byte> alpha)
    {
        // Check the pixels as for the interleaved formats, then the alpha against the same pixel count
        CheckPixels(pixels, width, height, format);
        if (format == PdfPixelFormat.Rgba32)
        {
            throw new ArgumentException(
                "An Rgba32 buffer already carries alpha; pass it without a separate alpha buffer, or use Rgb24.",
                nameof(format));
        }

        var pixelCount = (long)width * height;
        if (alpha.Length != pixelCount)
        {
            throw new ArgumentException(
                $"The alpha buffer holds {alpha.Length} bytes, but {width} × {height} pixels need {pixelCount} bytes.",
                nameof(alpha));
        }

        return new SeparatedSamples(pixels.ToArray(), IsOpaque(alpha) ? null : alpha.ToArray());
    }

    /// <summary>
    ///     Determines whether alpha samples are all fully opaque.
    /// </summary>
    /// <param name="alpha">The 8-bit alpha samples.</param>
    /// <returns><see langword="true"/> when every byte is 255 (including when there are none).</returns>
    public static bool IsOpaque(ReadOnlySpan<byte> alpha) => alpha.IndexOfAnyExcept(Opaque) < 0;

    /// <summary>
    ///     Compresses samples for an image stream with the <c>FlateDecode</c> filter.
    /// </summary>
    /// <param name="samples">The uncompressed samples.</param>
    /// <returns>A new array holding the zlib stream.</returns>
    public static byte[] Compress(ReadOnlySpan<byte> samples) => FlateFilter.Encode(samples);

    /// <summary>
    ///     Checks the dimensions, format, and length of a raw pixel buffer.
    /// </summary>
    /// <param name="pixels">The pixels.</param>
    /// <param name="width">The number of pixels per row.</param>
    /// <param name="height">The number of rows.</param>
    /// <param name="format">The layout of each pixel.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="width"/> or <paramref name="height"/> is not positive or
    ///     <paramref name="format"/> is not defined.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the length of <paramref name="pixels"/> is not width × height × the bytes per pixel.
    /// </exception>
    private static void CheckPixels(ReadOnlySpan<byte> pixels, int width, int height, PdfPixelFormat format)
    {
        // Check the dimensions and the buffer size before touching the data; the product cannot overflow Int128
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        var bytesPerPixel = GetBytesPerPixel(format);
        var expected = (Int128)width * height * bytesPerPixel;
        if (pixels.Length != expected)
        {
            throw new ArgumentException(
                $"The pixel buffer holds {pixels.Length} bytes, but {width} × {height} pixels of {format} need " +
                $"{expected} bytes.",
                nameof(pixels));
        }
    }

    /// <summary>
    ///     Separates the interleaved RGB and alpha bytes of an RGBA buffer.
    /// </summary>
    /// <param name="pixels">The RGBA pixels, already checked to hold exactly <paramref name="pixelCount"/> pixels.</param>
    /// <param name="pixelCount">The number of pixels.</param>
    /// <returns>
    ///     The RGB components and the alpha; the alpha is <see langword="null"/> when every pixel is fully opaque.
    /// </returns>
    private static SeparatedSamples SplitAlpha(ReadOnlySpan<byte> pixels, long pixelCount)
    {
        // Copy each pixel's three color bytes and its alpha byte into their own arrays
        var color = new byte[pixelCount * RgbComponents];
        var alpha = new byte[pixelCount];
        for (long pixel = 0; pixel < pixelCount; pixel++)
        {
            var source = pixels.Slice((int)(pixel * (RgbComponents + 1)), RgbComponents + 1);
            source[..RgbComponents].CopyTo(color.AsSpan((int)(pixel * RgbComponents), RgbComponents));
            alpha[pixel] = source[RgbComponents];
        }

        return new SeparatedSamples(color, IsOpaque(alpha) ? null : alpha);
    }
}
