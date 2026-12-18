// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Reflection;
using System.Text;

namespace DemaConsulting.PdfKit.Samples;

/// <summary>
///     The fixed inputs of the sample documents: two OFL-licensed fonts, a JPEG image, a PNG image with transparency,
///     and the Markdown source that the documents embed.
/// </summary>
/// <remarks>
///     Everything is fixed data embedded in the assembly, so the samples do not depend on the machine they are
///     generated on. The class is stateless and thread-safe.
/// </remarks>
internal static class SampleAssets
{
    /// <summary>
    ///     The name of the embedded Markdown source.
    /// </summary>
    public const string MarkdownFileName = "sample.md";

    /// <summary>
    ///     The Markdown source that every sample embeds as an associated file.
    /// </summary>
    private const string MarkdownSource = "# PdfKit sample\n\nThis document was generated with the public API of DemaConsulting.PdfKit.Core.\n\n"
        + "- It is validated with veraPDF in the build.\n- Its source is embedded as an associated file.\n";

    /// <summary>
    ///     Loads Open Sans Regular, a TrueType font, which a document embeds as a subset.
    /// </summary>
    /// <returns>The font.</returns>
    public static PdfEmbeddedFont LoadTrueTypeFont() => PdfEmbeddedFont.Load(ReadResource("Fonts.OpenSans-Regular.ttf"));

    /// <summary>
    ///     Loads Source Sans 3 Regular, an OpenType font with CFF outlines, which a document embeds as a subset.
    /// </summary>
    /// <returns>The font.</returns>
    public static PdfEmbeddedFont LoadCffFont() => PdfEmbeddedFont.Load(ReadResource("Fonts.SourceSans3-Regular.otf"));

    /// <summary>
    ///     Loads the JPEG image (48 by 32 pixels, baseline, YCbCr, with a color gradient).
    /// </summary>
    /// <returns>The image.</returns>
    public static PdfImage LoadJpegImage() => PdfImage.FromJpeg(ReadResource("Assets.sample.jpg"));

    /// <summary>
    ///     Loads the PNG image (48 by 32 pixels, RGB, with a color gradient and a checkerboard of two color schemes).
    /// </summary>
    /// <returns>The image.</returns>
    public static PdfImage LoadPngImage() => PdfImage.FromPng(ReadResource("Assets.sample.png"));

    /// <summary>
    ///     Creates an image from RGBA pixels (16 by 16, a white-to-blue gradient with a transparency gradient), which
    ///     a document embeds with a soft mask, or from the same pixels without the alpha channel, which a document embeds
    ///     as an opaque image.
    /// </summary>
    /// <param name="withAlpha">Whether the image has the transparency gradient (a soft mask); PDF/A-1 forbids it.</param>
    /// <returns>The image.</returns>
    public static PdfImage CreatePixelImage(bool withAlpha = true)
    {
        const int size = 16;
        var pixels = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var offset = ((y * size) + x) * 4;
                pixels[offset] = (byte)(255 - (x * 16));
                pixels[offset + 1] = (byte)(255 - (x * 16));
                pixels[offset + 2] = 255;
                pixels[offset + 3] = (byte)(255 - (y * 16));
            }
        }

        if (withAlpha)
        {
            return PdfImage.FromPixels(pixels, size, size, PdfPixelFormat.Rgba32);
        }

        var opaque = new byte[size * size * 3];
        for (var pixel = 0; pixel < size * size; pixel++)
        {
            Array.Copy(pixels, pixel * 4, opaque, pixel * 3, 3);
        }

        return PdfImage.FromPixels(opaque, size, size, PdfPixelFormat.Rgb24);
    }

    /// <summary>
    ///     Gets the bytes of the Markdown source.
    /// </summary>
    /// <returns>The UTF-8 bytes.</returns>
    public static byte[] GetMarkdownBytes() => Encoding.UTF8.GetBytes(MarkdownSource);

    /// <summary>
    ///     Reads an embedded resource of this assembly.
    /// </summary>
    /// <param name="name">The logical name of the resource.</param>
    /// <returns>The bytes of the resource.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the assembly has no such resource.</exception>
    private static byte[] ReadResource(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"The resource '{name}' is not embedded in the sample generator.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
