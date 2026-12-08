using System.IO.Compression;
using DemaConsulting.PdfKit.Images;

namespace DemaConsulting.PdfKit.Core.Tests.Images;

/// <summary>
///     Unit tests for the <see cref="RawImageEncoder"/> class.
/// </summary>
/// <remarks>
///     The inputs are small hand-made pixel and alpha buffers whose expected color and alpha samples are written out
///     in each test. Compressed output is checked with the .NET decompressor, independent of the library's Flate code;
///     nothing is mocked.
/// </remarks>
public class RawImageEncoderTests
{
    /// <summary>
    ///     Proves that gray and RGB buffers are returned as a copy of the color samples, with no alpha.
    /// </summary>
    /// <param name="format">The pixel format.</param>
    /// <param name="length">The buffer length for 2 × 2 pixels.</param>
    [Theory]
    [InlineData(PdfPixelFormat.Gray8, 4)]
    [InlineData(PdfPixelFormat.Rgb24, 12)]
    public void RawImageEncoder_SplitPixels_GrayAndRgb_ReturnsCopyWithoutAlpha(PdfPixelFormat format, int length)
    {
        // Arrange: a 2 × 2 buffer
        var pixels = Enumerable.Range(1, length).Select(i => (byte)i).ToArray();

        // Act: separate the samples
        var samples = RawImageEncoder.SplitPixels(pixels, 2, 2, format);

        // Assert: an equal but separate color array, and no alpha
        Assert.Equal(pixels, samples.Color);
        Assert.NotSame(pixels, samples.Color);
        Assert.Null(samples.Alpha);
    }

    /// <summary>
    ///     Proves that an RGBA buffer is split into RGB samples and alpha.
    /// </summary>
    [Fact]
    public void RawImageEncoder_SplitPixels_Rgba_SplitsColorAndAlpha()
    {
        // Arrange: two pixels, one half transparent
        byte[] pixels = [10, 20, 30, 255, 40, 50, 60, 128];

        // Act: separate the samples
        var samples = RawImageEncoder.SplitPixels(pixels, 2, 1, PdfPixelFormat.Rgba32);

        // Assert: the colors and the alphas
        Assert.Equal([10, 20, 30, 40, 50, 60], samples.Color);
        Assert.Equal([255, 128], samples.Alpha);
    }

    /// <summary>
    ///     Proves that a fully opaque RGBA buffer produces no alpha.
    /// </summary>
    [Fact]
    public void RawImageEncoder_SplitPixels_OpaqueRgba_ReturnsNoAlpha()
    {
        // Arrange: two opaque pixels
        byte[] pixels = [1, 2, 3, 255, 4, 5, 6, 255];

        // Act: separate the samples
        var samples = RawImageEncoder.SplitPixels(pixels, 1, 2, PdfPixelFormat.Rgba32);

        // Assert: colors only
        Assert.Equal([1, 2, 3, 4, 5, 6], samples.Color);
        Assert.Null(samples.Alpha);
    }

    /// <summary>
    ///     Proves that invalid dimensions and undefined formats are rejected.
    /// </summary>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="format">The pixel format.</param>
    [Theory]
    [InlineData(0, 1, PdfPixelFormat.Gray8)]
    [InlineData(1, -1, PdfPixelFormat.Gray8)]
    [InlineData(1, 1, (PdfPixelFormat)7)]
    public void RawImageEncoder_SplitPixels_InvalidArguments_ThrowsArgumentOutOfRangeException(
        int width,
        int height,
        PdfPixelFormat format)
    {
        // Act / Assert: the argument is rejected
        Assert.Throws<ArgumentOutOfRangeException>(() => RawImageEncoder.SplitPixels([0], width, height, format));
    }

    /// <summary>
    ///     Proves that a buffer whose length does not match the size and format is rejected.
    /// </summary>
    [Fact]
    public void RawImageEncoder_SplitPixels_WrongLength_ThrowsArgumentException()
    {
        // Act / Assert: 3 × 2 RGB pixels need 18 bytes, not 17
        var exception = Assert.Throws<ArgumentException>(
            () => RawImageEncoder.SplitPixels(new byte[17], 3, 2, PdfPixelFormat.Rgb24));
        Assert.Equal("pixels", exception.ParamName);
    }

    /// <summary>
    ///     Proves that a gray or RGB buffer with a separate alpha buffer is returned as copies of both.
    /// </summary>
    [Fact]
    public void RawImageEncoder_SplitPixels_SeparateAlpha_ReturnsColorAndAlphaCopies()
    {
        // Arrange: two RGB pixels and their alphas
        byte[] pixels = [10, 20, 30, 40, 50, 60];
        byte[] alpha = [0, 128];

        // Act: separate the samples
        var samples = RawImageEncoder.SplitPixels(pixels, 2, 1, PdfPixelFormat.Rgb24, alpha);

        // Assert: equal but separate arrays
        Assert.Equal(pixels, samples.Color);
        Assert.NotSame(pixels, samples.Color);
        Assert.Equal(alpha, samples.Alpha);
        Assert.NotSame(alpha, samples.Alpha);
    }

    /// <summary>
    ///     Proves that a fully opaque separate alpha buffer produces no alpha.
    /// </summary>
    [Fact]
    public void RawImageEncoder_SplitPixels_SeparateOpaqueAlpha_ReturnsNoAlpha()
    {
        // Act: separate two gray pixels with opaque alpha
        var samples = RawImageEncoder.SplitPixels([1, 2], 1, 2, PdfPixelFormat.Gray8, [255, 255]);

        // Assert: colors only
        Assert.Equal([1, 2], samples.Color);
        Assert.Null(samples.Alpha);
    }

    /// <summary>
    ///     Proves that a separate alpha buffer whose length is not the pixel count is rejected.
    /// </summary>
    [Fact]
    public void RawImageEncoder_SplitPixels_SeparateAlphaWrongLength_ThrowsArgumentException()
    {
        // Act / Assert: 3 × 2 pixels need 6 alpha bytes, not 5
        var exception = Assert.Throws<ArgumentException>(
            () => RawImageEncoder.SplitPixels(new byte[6], 3, 2, PdfPixelFormat.Gray8, new byte[5]));
        Assert.Equal("alpha", exception.ParamName);
    }

    /// <summary>
    ///     Proves that a separate alpha buffer is rejected for an RGBA buffer, which already carries alpha.
    /// </summary>
    [Fact]
    public void RawImageEncoder_SplitPixels_SeparateAlphaWithRgba_ThrowsArgumentException()
    {
        // Act / Assert: the format is the wrong argument
        var exception = Assert.Throws<ArgumentException>(
            () => RawImageEncoder.SplitPixels(new byte[4], 1, 1, PdfPixelFormat.Rgba32, new byte[1]));
        Assert.Equal("format", exception.ParamName);
    }
    /// <summary>
    ///     Proves that the opaque check accepts only all-255 alpha, and no alpha at all.
    /// </summary>
    [Fact]
    public void RawImageEncoder_IsOpaque_Values_DetectsTransparency()
    {
        // Act / Assert: empty and full alpha are opaque; any lower byte is not
        Assert.True(RawImageEncoder.IsOpaque([]));
        Assert.True(RawImageEncoder.IsOpaque([255, 255, 255]));
        Assert.False(RawImageEncoder.IsOpaque([255, 254, 255]));
    }

    /// <summary>
    ///     Proves that compressed samples are a zlib stream of the original samples.
    /// </summary>
    [Fact]
    public void RawImageEncoder_Compress_Samples_ProducesZlibStream()
    {
        // Arrange: repetitive samples
        var samples = Enumerable.Range(0, 1000).Select(i => (byte)(i % 7)).ToArray();

        // Act: compress them
        var compressed = RawImageEncoder.Compress(samples);

        // Assert: smaller, and the .NET decompressor restores the samples
        Assert.True(compressed.Length < samples.Length);
        using var zlib = new ZLibStream(new MemoryStream(compressed), CompressionMode.Decompress);
        using var output = new MemoryStream();
        zlib.CopyTo(output);
        Assert.Equal(samples, output.ToArray());
    }

    /// <summary>
    ///     Proves that the bytes per pixel of each format are reported.
    /// </summary>
    [Fact]
    public void RawImageEncoder_GetBytesPerPixel_EachFormat_ReturnsSize()
    {
        // Act / Assert: 1, 3, and 4 bytes
        Assert.Equal(1, RawImageEncoder.GetBytesPerPixel(PdfPixelFormat.Gray8));
        Assert.Equal(3, RawImageEncoder.GetBytesPerPixel(PdfPixelFormat.Rgb24));
        Assert.Equal(4, RawImageEncoder.GetBytesPerPixel(PdfPixelFormat.Rgba32));
    }
}
