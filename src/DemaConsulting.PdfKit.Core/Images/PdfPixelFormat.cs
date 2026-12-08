namespace DemaConsulting.PdfKit;

/// <summary>
///     The layout of the pixels passed to
///     <see cref="PdfImage.FromPixels(ReadOnlySpan{byte}, int, int, PdfPixelFormat)"/> and
///     <see cref="PdfImage.FromPixels(ReadOnlySpan{byte}, int, int, PdfPixelFormat, ReadOnlySpan{byte})"/>.
/// </summary>
/// <remarks>
///     Applications that render their own pictures (charts, diagrams, screenshots), or decode image files with an
///     imaging library such as CanvasNet, hold them as uncompressed pixel buffers; these formats are the common layouts
///     of such buffers. Every format has 8 bits per component, pixels ordered left to right and rows top to bottom,
///     and rows tightly packed (no padding between rows). <see cref="Gray8"/> and <see cref="Rgb24"/> can be paired
///     with a separate buffer of one alpha byte per pixel.
/// </remarks>
public enum PdfPixelFormat
{
    /// <summary>
    ///     One byte per pixel: the gray level, 0 black to 255 white. Alpha, if any, is passed as a separate buffer.
    /// </summary>
    Gray8,

    /// <summary>
    ///     Three bytes per pixel: red, green, and blue, each 0 to 255. Alpha, if any, is passed as a separate buffer.
    /// </summary>
    Rgb24,

    /// <summary>
    ///     Four bytes per pixel: red, green, blue, and alpha, each 0 to 255. The alpha is straight (the color is not
    ///     premultiplied by it); 0 is fully transparent and 255 fully opaque. It cannot be paired with a separate alpha
    ///     buffer.
    /// </summary>
    Rgba32,
}
