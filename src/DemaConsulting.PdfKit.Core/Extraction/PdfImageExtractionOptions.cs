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

    /// <summary>
    ///     Gets the context optional content is evaluated in by <see cref="PdfImageExtractor.Extract(PdfPage, PdfImageExtractionOptions, CancellationToken)"/>,
    ///     or null for <see cref="PdfOptionalContentContext.Default"/>. It decides <see cref="PdfPageImage.IsInHiddenOptionalContent"/>.
    /// </summary>
    /// <remarks>
    ///     Used when the static <c>Extract</c> methods create the interpreter. A caller that runs the page with its own
    ///     interpreter sets <see cref="PdfInterpreterOptions.OptionalContent"/> there instead. Images in hidden optional
    ///     content are listed either way, with the flag set.
    /// </remarks>
    public PdfOptionalContentContext? OptionalContent { get; init; }
}
