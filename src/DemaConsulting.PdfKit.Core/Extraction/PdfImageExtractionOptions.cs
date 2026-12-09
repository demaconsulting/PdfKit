namespace DemaConsulting.PdfKit;

/// <summary>
///     The options of image listing with <see cref="PdfImageExtractor"/>.
/// </summary>
/// <remarks>
///     An immutable record; <see cref="Default"/> holds the default values, and <see langword="with"/> changes a copy.
///     Thread-safe.
/// </remarks>
public sealed record PdfImageExtractionOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfImageExtractionOptions Default { get; } = new();

    /// <summary>
    ///     Gets a value indicating whether image XObjects that the page's resources (or the resources of the form
    ///     XObjects the page draws) define but the content never draws are listed too, after the drawn images, with
    ///     <see cref="PdfPageImage.IsDrawn"/> false and no placement; false by default, which lists only what is drawn.
    /// </summary>
    public bool IncludeUndrawnImages { get; init; }
}
