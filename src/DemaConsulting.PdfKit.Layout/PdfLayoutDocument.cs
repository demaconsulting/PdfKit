namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The layout of a document: the layout of each analyzed page and what the document says about its tagging.
/// </summary>
/// <remarks>
///     Created by <see cref="PdfLayoutAnalyzer.Analyze"/>. The pages are those of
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
    internal PdfLayoutDocument(IReadOnlyList<PdfLayoutPage> pages)
    {
        Pages = pages;
        IsTruncated = pages.Any(page => page.IsTruncated);
        UsedStructure = pages.Any(page => page.Source == PdfLayoutSource.Structure);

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
    ///     Returns the text of the document: the texts of its pages (see <see cref="PdfLayoutPage.GetText"/>),
    ///     separated by blank lines.
    /// </summary>
    /// <param name="options">How each block's lines are joined, or null for <see cref="PdfBlockTextOptions.Default"/>.</param>
    /// <returns>The text of the document.</returns>
    public string GetText(PdfBlockTextOptions? options = null) =>
        string.Join("\n\n", Pages.Select(page => page.GetText(options)).Where(text => text.Length > 0));
}
