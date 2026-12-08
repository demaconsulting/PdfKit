namespace DemaConsulting.PdfKit;

/// <summary>
///     The color space of the samples of a <see cref="PdfImage"/>.
/// </summary>
/// <remarks>
///     The color space determines how many components each sample has and how a reader turns them into colors
///     (ISO 32000-2 §8.6). Callers use it to check what an image was decoded to, for example that a PNG with a
///     palette stayed an indexed image.
/// </remarks>
public enum PdfImageColorSpace
{
    /// <summary>
    ///     One gray component per sample (<c>/DeviceGray</c>).
    /// </summary>
    DeviceGray,

    /// <summary>
    ///     Red, green, and blue components per sample (<c>/DeviceRGB</c>).
    /// </summary>
    DeviceRgb,

    /// <summary>
    ///     Cyan, magenta, yellow, and black components per sample (<c>/DeviceCMYK</c>).
    /// </summary>
    DeviceCmyk,

    /// <summary>
    ///     One palette index per sample, looked up in a table of RGB colors (<c>/Indexed</c> with base
    ///     <c>/DeviceRGB</c>).
    /// </summary>
    Indexed,
}
