namespace DemaConsulting.PdfKit;

/// <summary>
///     The layout of the pixels passed to <see cref="PdfImage.FromPixels"/>.
/// </summary>
/// <remarks>
///     Applications that render their own pictures (charts, diagrams, screenshots) hold them as uncompressed pixel
///     buffers; these formats are the common layouts of such buffers. Every format has 8 bits per component, pixels
///     ordered left to right and rows top to bottom, and rows tightly packed (no padding between rows).
/// </remarks>
public enum PdfPixelFormat
{
    /// <summary>
    ///     One byte per pixel: the gray level, 0 black to 255 white.
    /// </summary>
    Gray8,

    /// <summary>
    ///     Three bytes per pixel: red, green, and blue, each 0 to 255.
    /// </summary>
    Rgb24,

    /// <summary>
    ///     Four bytes per pixel: red, green, blue, and alpha, each 0 to 255. The alpha is straight (the color is not
    ///     premultiplied by it); 0 is fully transparent and 255 fully opaque.
    /// </summary>
    Rgba32,
}
