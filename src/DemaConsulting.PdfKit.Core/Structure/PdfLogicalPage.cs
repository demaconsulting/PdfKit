namespace DemaConsulting.PdfKit;

/// <summary>
///     One page of a logical reading: how much of its text the structure covers, whether the structure is usable for
///     it, and, on request, its artifacts and the content the structure misses.
/// </summary>
/// <remarks>
///     Created by <see cref="PdfLogicalStructure"/>, one per page read, in page order. Immutable.
/// </remarks>
public sealed class PdfLogicalPage
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLogicalPage"/> class.
    /// </summary>
    /// <param name="content">The page's linked content.</param>
    /// <param name="treeUsable">Whether the structure tree is usable.</param>
    /// <param name="options">The reading options.</param>
    internal PdfLogicalPage(PdfStructureContent content, bool treeUsable, PdfLogicalReadingOptions options)
    {
        PageIndex = content.Page.Index;
        Coverage = content.Coverage;
        IsTruncated = content.Text.IsTruncated;
        Issues = content.Issues;
        Statistics = content.Text.Statistics;
        IsUsable = treeUsable && !IsTruncated && IsCovered(Coverage, options.MinimumCoverage);
        if (options.IncludeArtifacts)
        {
            Artifacts = content.Artifacts;
            UnreferencedLetters = content.UnreferencedLetters;
            UnreferencedImages = content.UnreferencedImages;
            UnreferencedAnnotations = content.UnreferencedAnnotations;
        }
    }

    /// <summary>
    ///     Gets the zero-based index of the page.
    /// </summary>
    public int PageIndex { get; }

    /// <summary>
    ///     Gets how much of the page's content the structure tree accounts for.
    /// </summary>
    public PdfStructureCoverage Coverage { get; }

    /// <summary>
    ///     Gets a value indicating whether the structure is usable for this page: the tree is usable
    ///     (<see cref="PdfStructureTree.IsUsable"/>), the page's text extraction was not cut short by a limit
    ///     (<see cref="IsTruncated"/>), it references at least
    ///     <see cref="PdfLogicalReadingOptions.MinimumCoverage"/> of the page's non-artifact text, and, when it has
    ///     references to the page, at least one of them found content. When it is not, a consumer falls back to layout
    ///     analysis for the page.
    /// </summary>
    public bool IsUsable { get; }

    /// <summary>
    ///     Gets a value indicating whether the page's text extraction was cut short by a limit.
    /// </summary>
    public bool IsTruncated { get; }

    /// <summary>
    ///     Gets the problems found while extracting the page's content (see <see cref="PdfStructureContent.Issues"/>):
    ///     content and font defects, glyphs without Unicode text, and the limits that were reached. Never null.
    /// </summary>
    /// <remarks>
    ///     Whenever <see cref="IsTruncated"/> is true, at least one issue of kind
    ///     <see cref="PdfIssueKind.LimitReached"/> explains it. Issues of the structure tree itself are not
    ///     included: they belong to the document (<see cref="PdfStructureTree.Issues"/>).
    /// </remarks>
    public IReadOnlyList<PdfIssue> Issues { get; }

    /// <summary>
    ///     Gets the counts of glyphs without Unicode text, private use characters, hidden glyphs, and glyphs with
    ///     undetermined visibility that the page's text
    ///     extraction saw (see <see cref="PdfPageText.Statistics"/>).
    /// </summary>
    public PdfTextStatistics Statistics { get; }

    /// <summary>
    ///     Gets the page's artifacts; empty unless <see cref="PdfLogicalReadingOptions.IncludeArtifacts"/>.
    /// </summary>
    public IReadOnlyList<PdfArtifact> Artifacts { get; } = [];

    /// <summary>
    ///     Gets the letters the structure misses; empty unless <see cref="PdfLogicalReadingOptions.IncludeArtifacts"/>.
    /// </summary>
    public IReadOnlyList<PdfLetter> UnreferencedLetters { get; } = [];

    /// <summary>
    ///     Gets the drawn images the structure misses; empty unless
    ///     <see cref="PdfLogicalReadingOptions.IncludeArtifacts"/>.
    /// </summary>
    public IReadOnlyList<PdfPageImage> UnreferencedImages { get; } = [];

    /// <summary>
    ///     Gets the annotations the structure misses; empty unless
    ///     <see cref="PdfLogicalReadingOptions.IncludeArtifacts"/>.
    /// </summary>
    public IReadOnlyList<PdfAnnotation> UnreferencedAnnotations { get; } = [];

    /// <summary>
    ///     Describes the page, for diagnostics.
    /// </summary>
    /// <returns>The page number and the text coverage, for example <c>page 1 coverage 0.95</c>.</returns>
    public override string ToString() =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"page {PageIndex + 1} coverage {Coverage.TextCoverage:0.##}");

    /// <summary>
    ///     Determines whether a coverage describes its content well enough to use the structure.
    /// </summary>
    /// <remarks>
    ///     The text coverage must reach the threshold, and references that all found nothing (a page, or pages, with
    ///     no non-artifact text, such as image-only pages, whose coverage is 1) do not count as describing the
    ///     content.
    /// </remarks>
    /// <param name="coverage">The coverage of a page or the pages read.</param>
    /// <param name="minimumCoverage">The text coverage threshold.</param>
    /// <returns><see langword="true"/> when the coverage reaches the threshold and some reference found content or there are none.</returns>
    internal static bool IsCovered(PdfStructureCoverage coverage, double minimumCoverage) =>
        coverage.TextCoverage >= minimumCoverage &&
        (coverage.ReferenceCount == 0 || coverage.EmptyReferenceCount < coverage.ReferenceCount);
}
