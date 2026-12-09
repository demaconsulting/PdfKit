namespace DemaConsulting.PdfKit;

/// <summary>
///     How much of a page's content a structure tree accounts for: the letters and images it references, those marked
///     as artifacts, and those it misses, with the references that found no content.
/// </summary>
/// <remarks>
///     Given by <see cref="PdfStructureContent.Coverage"/> per page and summed by <see cref="PdfLogicalStructure"/>.
///     Every letter and every drawn image of the page is counted exactly once as referenced, artifact, or
///     unreferenced. An immutable value, thread-safe.
/// </remarks>
/// <param name="LetterCount">The letters extracted from the page.</param>
/// <param name="ReferencedLetterCount">The letters the structure tree links to an element.</param>
/// <param name="ArtifactLetterCount">The letters inside <c>/Artifact</c> marked content.</param>
/// <param name="UnreferencedLetterCount">The letters that are neither linked nor artifacts.</param>
/// <param name="ImageCount">The images drawn on the page.</param>
/// <param name="ReferencedImageCount">The drawn images the structure tree links to an element.</param>
/// <param name="ArtifactImageCount">The drawn images inside <c>/Artifact</c> marked content.</param>
/// <param name="UnreferencedImageCount">The drawn images that are neither linked nor artifacts.</param>
/// <param name="ReferenceCount">The content references of the structure tree whose page this is.</param>
/// <param name="EmptyReferenceCount">The references among them that found no content on the page.</param>
public readonly record struct PdfStructureCoverage(
    int LetterCount,
    int ReferencedLetterCount,
    int ArtifactLetterCount,
    int UnreferencedLetterCount,
    int ImageCount,
    int ReferencedImageCount,
    int ArtifactImageCount,
    int UnreferencedImageCount,
    int ReferenceCount,
    int EmptyReferenceCount)
{
    /// <summary>
    ///     Gets the share of the page's real (non-artifact) text that the structure tree references:
    ///     <see cref="ReferencedLetterCount"/> divided by the referenced and unreferenced letters; 1 when the page has
    ///     no such letters.
    /// </summary>
    /// <remarks>
    ///     A page whose text is mostly unreferenced is not described by its structure; a consumer then falls back to
    ///     layout analysis for it (see <see cref="PdfLogicalReadingOptions.MinimumCoverage"/>).
    /// </remarks>
    public double TextCoverage =>
        ReferencedLetterCount + UnreferencedLetterCount == 0
            ? 1.0
            : (double)ReferencedLetterCount / (ReferencedLetterCount + UnreferencedLetterCount);

    /// <summary>
    ///     Adds the counts of two coverages, for example of two pages.
    /// </summary>
    /// <param name="left">The first coverage.</param>
    /// <param name="right">The second coverage.</param>
    /// <returns>The sums of every count.</returns>
    public static PdfStructureCoverage operator +(PdfStructureCoverage left, PdfStructureCoverage right) => new(
        left.LetterCount + right.LetterCount,
        left.ReferencedLetterCount + right.ReferencedLetterCount,
        left.ArtifactLetterCount + right.ArtifactLetterCount,
        left.UnreferencedLetterCount + right.UnreferencedLetterCount,
        left.ImageCount + right.ImageCount,
        left.ReferencedImageCount + right.ReferencedImageCount,
        left.ArtifactImageCount + right.ArtifactImageCount,
        left.UnreferencedImageCount + right.UnreferencedImageCount,
        left.ReferenceCount + right.ReferenceCount,
        left.EmptyReferenceCount + right.EmptyReferenceCount);
}
