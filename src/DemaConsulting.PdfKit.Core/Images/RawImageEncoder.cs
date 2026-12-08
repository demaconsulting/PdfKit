using DemaConsulting.PdfKit.Filters;

namespace DemaConsulting.PdfKit.Images;

/// <summary>
///     Samples separated into their color components and their alpha channel.
/// </summary>
/// <remarks>
///     A plain result of <see cref="RawImageEncoder"/>, independent of the PDF object model. The arrays are new and
///     owned by the receiver. Instances are immutable references to those arrays.
/// </remarks>
/// <param name="Color">The color components of every pixel, in pixel order, at the input component size.</param>
/// <param name="Alpha">
///     The alpha of every pixel at the input component size, or <see langword="null"/> when every pixel is fully
///     opaque (or the input has no alpha), so that no soft mask is needed.
/// </param>
internal readonly record struct SeparatedSamples(byte[] Color, byte[]? Alpha);

/// <summary>
///     Prepares uncompressed pixel data for an image XObject: checks raw pixel buffers, splits interleaved alpha into
///     a separate soft mask, and compresses samples.
/// </summary>
/// <remarks>
///     <para>
///         PDF images keep color and transparency apart: the color samples form the image, and an alpha channel
///         becomes a separate grayscale image, the soft mask (<c>/SMask</c>, ISO 32000-2 §11.6.5.3). Raw RGBA buffers
///         and PNG images with an alpha channel (color types 4 and 6) both interleave alpha with color, so both use
///         <see cref="SplitAlpha"/>, for 8-bit and 16-bit components. An alpha channel in which every pixel is fully
///         opaque is dropped, because a soft mask that changes nothing only costs space and needs PDF 1.4.
///     </para>
///     <para>
///         Samples are compressed with the <c>FlateDecode</c> filter through the library's encoder, once, when the
///         image is created. The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class RawImageEncoder
{
    /// <summary>
    ///     The value of a fully opaque alpha byte; a 16-bit alpha is fully opaque when both of its bytes are.
    /// </summary>
    private const byte Opaque = 0xFF;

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

        // Only RGBA carries alpha; the other formats are already plain color samples
        return format == PdfPixelFormat.Rgba32
            ? SplitAlpha(pixels, (long)width * height, 3, 1)
            : new SeparatedSamples(pixels.ToArray(), null);
    }

    /// <summary>
    ///     Separates interleaved color and alpha samples.
    /// </summary>
    /// <param name="samples">
    ///     The samples: for every pixel, <paramref name="colorChannels"/> color components followed by one alpha
    ///     component, each <paramref name="bytesPerComponent"/> bytes (16-bit components most significant byte
    ///     first).
    /// </param>
    /// <param name="pixelCount">The number of pixels; the samples must hold exactly that many.</param>
    /// <param name="colorChannels">The number of color components per pixel: 1 (gray) or 3 (RGB).</param>
    /// <param name="bytesPerComponent">The size of each component: 1 (8-bit) or 2 (16-bit).</param>
    /// <returns>
    ///     The color components and the alpha, each at the input component size; the alpha is
    ///     <see langword="null"/> when every pixel is fully opaque.
    /// </returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when the sample length does not match the pixel count and the layout.
    /// </exception>
    public static SeparatedSamples SplitAlpha(
        ReadOnlySpan<byte> samples,
        long pixelCount,
        int colorChannels,
        int bytesPerComponent)
    {
        var colorBytes = colorChannels * bytesPerComponent;
        var pixelBytes = colorBytes + bytesPerComponent;
        if (samples.Length != pixelCount * pixelBytes)
        {
            throw new ArgumentException("The sample length does not match the pixel count.", nameof(samples));
        }

        // Copy each pixel's color components and its alpha component into their own arrays
        var color = new byte[pixelCount * colorBytes];
        var alpha = new byte[pixelCount * bytesPerComponent];
        for (long pixel = 0; pixel < pixelCount; pixel++)
        {
            var source = samples.Slice((int)(pixel * pixelBytes), pixelBytes);
            source[..colorBytes].CopyTo(color.AsSpan((int)(pixel * colorBytes), colorBytes));
            source[colorBytes..].CopyTo(alpha.AsSpan((int)(pixel * bytesPerComponent), bytesPerComponent));
        }

        return new SeparatedSamples(color, IsOpaque(alpha) ? null : alpha);
    }

    /// <summary>
    ///     Determines whether alpha samples are all fully opaque.
    /// </summary>
    /// <remarks>
    ///     For 8-bit alpha the opaque value is 255, for 16-bit alpha 65535; both are all bytes 0xFF, so one check
    ///     covers both sizes.
    /// </remarks>
    /// <param name="alpha">The alpha samples.</param>
    /// <returns><see langword="true"/> when every byte is 0xFF (including when there are none).</returns>
    public static bool IsOpaque(ReadOnlySpan<byte> alpha) => alpha.IndexOfAnyExcept(Opaque) < 0;

    /// <summary>
    ///     Compresses samples for an image stream with the <c>FlateDecode</c> filter.
    /// </summary>
    /// <param name="samples">The uncompressed samples.</param>
    /// <returns>A new array holding the zlib stream.</returns>
    public static byte[] Compress(ReadOnlySpan<byte> samples) => FlateFilter.Encode(samples);
}
