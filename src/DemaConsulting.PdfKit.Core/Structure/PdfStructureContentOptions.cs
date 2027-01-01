namespace DemaConsulting.PdfKit;

/// <summary>
///     The options of linking a structure tree to a page's content with
///     <see cref="PdfStructureContent.Link(PdfStructureTree, PdfPage, PdfStructureContentOptions, CancellationToken)"/>: the options of
///     the extractions it runs.
/// </summary>
/// <remarks>
///     An immutable record; <see cref="Default"/> holds the default values, and <see langword="with"/> changes a copy.
///     Thread-safe.
/// </remarks>
public sealed record PdfStructureContentOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfStructureContentOptions Default { get; } = new();

    /// <summary>
    ///     Gets the options of the text extraction, or null for <see cref="PdfTextExtractionOptions.Default"/>.
    /// </summary>
    /// <remarks>
    ///     They also govern the text the linked content gives: <see cref="PdfTextExtractionOptions.UnmappedCharacter"/>
    ///     for letters without text, <see cref="PdfTextExtractionOptions.ApplyActualText"/> for marked-content
    ///     replacement text, and <see cref="PdfTextExtractionOptions.MaxTextLength"/> as the length limit of
    ///     <see cref="PdfStructureContent.GetText(PdfStructureElement)"/>. <see cref="PdfTextExtractionOptions.ContentKinds"/>
    ///     applies too: the letters of a kind that is not chosen are not extracted, so they are in no element and in no
    ///     <see cref="PdfStructureContent.Artifacts"/> entry either (use <see cref="PdfLogicalReadingOptions.IncludeArtifacts"/>
    ///     to read artifacts with the logical structure).
    /// </remarks>
    public PdfTextExtractionOptions? Text { get; init; }

    /// <summary>
    ///     Gets the options of the image extraction, or null for <see cref="PdfImageExtractionOptions.Default"/>.
    ///     Images that are not drawn are never linked, whatever these options say.
    /// </summary>
    public PdfImageExtractionOptions? Images { get; init; }
}
