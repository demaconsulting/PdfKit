namespace DemaConsulting.PdfKit;

/// <summary>
///     The options of reading the logical structure of a document with <see cref="PdfLogicalStructure.Read(PdfDocument, PdfLogicalReadingOptions, CancellationToken)"/> or
///     <see cref="PdfLogicalStructure.ReadPage(PdfPage, PdfLogicalReadingOptions, CancellationToken)"/>.
/// </summary>
/// <remarks>
///     An immutable record; <see cref="Default"/> holds the default values, and <see langword="with"/> changes a copy.
///     Thread-safe.
/// </remarks>
public sealed record PdfLogicalReadingOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfLogicalReadingOptions Default { get; } = new();

    /// <summary>
    ///     Gets the limits of reading the structure tree, or null for <see cref="PdfStructureReadOptions.Default"/>.
    /// </summary>
    public PdfStructureReadOptions? Structure { get; init; }

    /// <summary>
    ///     Gets the options of extracting and linking each page, or null for
    ///     <see cref="PdfStructureContentOptions.Default"/>.
    /// </summary>
    public PdfStructureContentOptions? Content { get; init; }

    /// <summary>
    ///     Gets the largest number of UTF-16 code units one <see cref="PdfLogicalElement.GetText()"/> call returns;
    ///     16,000,000 by default. Must not be negative.
    /// </summary>
    /// <remarks>
    ///     Replacement text can be shared by many elements, so the text of a subtree is bounded by this limit rather
    ///     than by the size of the file; longer text is cut and reported as truncated.
    /// </remarks>
    public int MaxTextLength { get; init; } = 16_000_000;

    /// <summary>
    ///     Gets the share of a page's non-artifact text the structure tree must reference for the page to be usable;
    ///     0.9 by default. Must be from 0 to 1.
    /// </summary>
    /// <remarks>
    ///     See <see cref="PdfLogicalPage.IsUsable"/> and <see cref="PdfStructureCoverage.TextCoverage"/>; the threshold
    ///     is a heuristic, which callers may tune.
    /// </remarks>
    public double MinimumCoverage { get; init; } = 0.9;

    /// <summary>
    ///     Gets a value indicating whether each page keeps its artifacts and its unreferenced letters, images, and
    ///     annotations; false by default, so that reading a large document holds only the linked content.
    /// </summary>
    public bool IncludeArtifacts { get; init; }
}
