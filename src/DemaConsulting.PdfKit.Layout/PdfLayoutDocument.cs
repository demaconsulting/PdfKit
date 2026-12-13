namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The layout of a document: the layout of each analyzed page and what the document says about its tagging.
/// </summary>
/// <remarks>
///     Created by <see cref="PdfLayoutAnalyzer.Analyze(PdfDocument, PdfLayoutOptions)"/>. The pages are those of
///     <see cref="PdfLayoutOptions.PageIndexes"/>, in that order, or all pages in page order. Instances are immutable
///     and safe to share between threads; the letters and images they hold belong to the document, which must stay
///     open to decode image data.
/// </remarks>
public sealed class PdfLayoutDocument
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutDocument"/> class.
    /// </summary>
    /// <param name="pages">The analyzed pages.</param>
    /// <param name="documentIssues">The issues that belong to the document and to no analyzed page; not null.</param>
    internal PdfLayoutDocument(IReadOnlyList<PdfLayoutPage> pages, IReadOnlyList<PdfExtractionIssue>? documentIssues = null)
    {
        Pages = pages;
        IsTruncated = pages.Any(page => page.IsTruncated);
        UsedStructure = pages.Any(page => page.Source == PdfLayoutSource.Structure);
        UnmappedGlyphCount = pages.Sum(page => page.UnmappedGlyphCount);
        PrivateUseCount = pages.Sum(page => page.PrivateUseCount);
        HiddenGlyphCount = pages.Sum(page => page.HiddenGlyphCount);
        // The issues follow the page index, whatever order the pages were requested in (the sort is stable)
        Issues = [.. documentIssues ?? [], .. pages.OrderBy(page => page.PageIndex).SelectMany(page => page.Issues)];

        // The body size of the document is the size most block letters of all pages have
        var size = LayoutGeometry.WeightedMode(pages.SelectMany(page => page.Blocks).Select(block => (block.Font.FontSize, (double)block.Font.LetterCount)));
        BodyFontSize = Math.Max(size, 0.0);
    }

    /// <summary>
    ///     Gets the analyzed pages, in the order they were requested.
    /// </summary>
    public IReadOnlyList<PdfLayoutPage> Pages { get; }

    /// <summary>
    ///     Gets a value indicating whether the document claims to be tagged (<see cref="PdfStructureTree.IsTagged"/>),
    ///     whether or not its structure was used.
    /// </summary>
    public bool IsTagged { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether at least one page was laid out from the tagged structure.
    /// </summary>
    public bool UsedStructure { get; }

    /// <summary>
    ///     Gets the body font size of the document: the size most letters of the blocks of all pages have, in points; 0
    ///     when no page has text.
    /// </summary>
    public double BodyFontSize { get; }

    /// <summary>
    ///     Gets a value indicating whether a limit cut the letters of at least one page short.
    /// </summary>
    public bool IsTruncated { get; }

    /// <summary>
    ///     Gets all the problems found while analyzing the document: first the document-level issues
    ///     (<see cref="PdfExtractionIssue.PageIndex"/> is null), then the issues of each page
    ///     (<see cref="PdfLayoutPage.Issues"/>) in ascending page index order, even when
    ///     <see cref="PdfLayoutOptions.PageIndexes"/> requested the pages in another order (<see cref="Pages"/> stays in
    ///     the requested order). Never null.
    /// </summary>
    /// <remarks>
    ///     The document-level issues are the defects of the document's structure tree that no analyzed page lays
    ///     out from (for example an unresolved object, a limit of the tree reader, or any tree defect when the
    ///     structure is not used). They are reported once, never repeated on pages. The kinds are not exhaustive:
    ///     handle unknown values. Whenever <see cref="IsTruncated"/> is true, at least one issue of kind
    ///     <see cref="PdfExtractionIssueKind.LimitReached"/> explains it.
    /// </remarks>
    public IReadOnlyList<PdfExtractionIssue> Issues { get; }

    /// <summary>
    ///     Gets the number of letters of all pages that have no Unicode text and that no applied replacement text
    ///     supplies: the sum of <see cref="PdfLayoutPage.UnmappedGlyphCount"/>.
    /// </summary>
    public int UnmappedGlyphCount { get; }

    /// <summary>
    ///     Gets the number of letters of all pages whose text is a private use character: the sum of
    ///     <see cref="PdfLayoutPage.PrivateUseCount"/>.
    /// </summary>
    public int PrivateUseCount { get; }

    /// <summary>
    ///     Gets the number of letters of all pages that a reader cannot see: the sum of
    ///     <see cref="PdfLayoutPage.HiddenGlyphCount"/>. A value above zero means the document has text a person does
    ///     not read (for example the text layer of a scan), which a consumer that feeds the text to a language model
    ///     should treat as untrusted; see <see cref="PdfLayoutOptions.HiddenText"/>.
    /// </summary>
    public int HiddenGlyphCount { get; }

    /// <summary>
    ///     Returns the text of the document: the texts of its pages (see <see cref="PdfLayoutPage.GetText"/>),
    ///     separated by blank lines.
    /// </summary>
    /// <param name="options">How each block's lines are joined, or null for <see cref="PdfBlockTextOptions.Default"/>.</param>
    /// <returns>The text of the document.</returns>
    public string GetText(PdfBlockTextOptions? options = null) =>
        string.Join("\n\n", Pages.Select(page => page.GetText(options)).Where(text => text.Length > 0));
}
