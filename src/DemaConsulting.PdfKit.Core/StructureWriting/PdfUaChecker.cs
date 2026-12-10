using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.StructureWriting;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Looks for common structural problems that keep a document from being accessible and from conforming to PDF/UA
///     (ISO 14289-1): untagged content, figures without a description, a missing language or title, table cells outside
///     rows, and annotations outside the structure.
/// </summary>
/// <remarks>
///     <para>
///         This is a checker, not a validator. It reads the document the way any consumer would, with
///         <see cref="PdfStructureTree"/> and <see cref="PdfStructureContent"/>, and reports what those readers can see:
///         <list type="bullet">
///             <item><description>the document is not tagged, or its structure is unreliable or could not be read completely;</description></item>
///             <item><description>text or images of a page that are neither in the structure tree nor artifacts;</description></item>
///             <item><description>figure and formula elements without an alternate description or replacement text;</description></item>
///             <item><description>table cells (<c>TD</c>, <c>TH</c>) outside a table row, and rows outside a table or table section;</description></item>
///             <item><description>annotations other than popups that are not referenced by the structure tree, and pages with annotations whose tab order does not follow the structure;</description></item>
///             <item><description>a missing document language, title, or title display preference;</description></item>
///             <item><description>XMP metadata without the PDF/UA identification.</description></item>
///         </list>
///         An empty result means that none of these was found, not that the document conforms: fonts, color contrast,
///         reading order, heading hierarchy, and many other PDF/UA requirements are not checked. Use a PDF/UA validator
///         such as veraPDF for conformance. The checker is stateless and never changes the document.
///     </para>
/// </remarks>
public static class PdfUaChecker
{
    /// <summary>
    ///     Checks a document.
    /// </summary>
    /// <param name="document">The document; must not be null.</param>
    /// <returns>The problems found, document-level problems first, then in page order; empty when none was found.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog or the page tree cannot be loaded.</exception>
    public static IReadOnlyList<PdfUaIssue> Check(PdfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var issues = new List<PdfUaIssue>();
        CheckDocument(document, issues);

        var tree = PdfStructureTree.Read(document);
        if (!tree.IsTagged)
        {
            issues.Add(new PdfUaIssue(PdfUaIssueKind.NotTagged, "The document has no structure tree or is not marked as tagged (/MarkInfo /Marked true)."));
            return issues;
        }

        if (tree.MarkInfo.Suspects || tree.IsTruncated || tree.Issues.Count > 0)
        {
            issues.Add(new PdfUaIssue(PdfUaIssueKind.UnreliableStructure, $"The structure tree is marked as suspect or could not be read completely ({tree.Issues.Count} issue(s))."));
        }

        CheckElements(tree, issues);
        foreach (var page in document.Pages)
        {
            CheckPage(tree, page, issues);
        }

        return issues;
    }

    /// <summary>
    ///     Checks the document-level entries: language, title, title display, and the PDF/UA identification.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckDocument(PdfDocument document, List<PdfUaIssue> issues)
    {
        if (document.Resolve(document.Catalog.Get("Lang")) is not PdfString { Bytes.Length: > 0 })
        {
            issues.Add(new PdfUaIssue(PdfUaIssueKind.MissingLanguage, "The catalog has no /Lang entry (the natural language of the document)."));
        }

        System.Xml.Linq.XDocument? xmp = null;
        try
        {
            xmp = document.GetXmpMetadataDocument();
        }
        catch (Exception exception) when (exception is PdfFormatException or PdfUnsupportedFeatureException)
        {
            // Unreadable metadata counts as absent
        }

        if (string.IsNullOrWhiteSpace(document.Info.Title) && !PdfUaMetadata.HasTitle(xmp))
        {
            issues.Add(new PdfUaIssue(PdfUaIssueKind.MissingTitle, "The document has no title in its XMP metadata or information dictionary."));
        }

        var preferences = document.Resolve(document.Catalog.Get("ViewerPreferences")) as PdfDictionary;
        if (document.Resolve(preferences?.Get("DisplayDocTitle")) is not PdfBoolean { Value: true })
        {
            issues.Add(new PdfUaIssue(PdfUaIssueKind.DisplayTitleNotSet, "The viewer preferences do not set /DisplayDocTitle to true."));
        }

        if (!PdfUaMetadata.HasIdentification(xmp))
        {
            issues.Add(new PdfUaIssue(PdfUaIssueKind.MissingPdfUaIdentification, "The XMP metadata does not identify the document as PDF/UA (pdfuaid:part)."));
        }
    }

    /// <summary>
    ///     Checks the elements: descriptions of figures and formulas, and the table structure.
    /// </summary>
    /// <param name="tree">The structure tree.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckElements(PdfStructureTree tree, List<PdfUaIssue> issues)
    {
        foreach (var element in tree.EnumerateElements())
        {
            var type = element.StandardType?.Value;
            var page = element.Page?.Index;
            switch (type)
            {
                case "Figure" or "Formula" when string.IsNullOrWhiteSpace(element.AlternateDescription) && string.IsNullOrWhiteSpace(element.ActualText):
                    issues.Add(new PdfUaIssue(PdfUaIssueKind.MissingAlternateDescription, $"A {type} element has no alternate description (/Alt) or replacement text.", page));
                    break;

                case "TD" or "TH" when element.Parent?.StandardType?.Value != "TR":
                    issues.Add(new PdfUaIssue(PdfUaIssueKind.TableStructure, $"A {type} table cell is not a child of a table row (TR).", page));
                    break;

                case "TR" when element.Parent?.StandardType?.Value is not ("Table" or "THead" or "TBody" or "TFoot"):
                    issues.Add(new PdfUaIssue(PdfUaIssueKind.TableStructure, "A table row (TR) is not a child of a table or table section.", page));
                    break;

                default:
                    break;
            }
        }
    }

    /// <summary>
    ///     Checks a page: untagged content, annotations outside the structure, and the tab order.
    /// </summary>
    /// <param name="tree">The structure tree.</param>
    /// <param name="page">The page.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckPage(PdfStructureTree tree, PdfPage page, List<PdfUaIssue> issues)
    {
        var content = PdfStructureContent.Link(tree, page);
        var coverage = content.Coverage;
        if (coverage.UnreferencedLetterCount > 0 || coverage.UnreferencedImageCount > 0)
        {
            issues.Add(new PdfUaIssue(
                PdfUaIssueKind.UntaggedContent,
                $"Page {page.Index + 1} has {coverage.UnreferencedLetterCount} letter(s) and {coverage.UnreferencedImageCount} image(s) that are neither in the structure tree nor artifacts.",
                page.Index));
        }

        foreach (var annotation in content.UnreferencedAnnotations.Where(item => item is not PdfPopupAnnotation))
        {
            issues.Add(new PdfUaIssue(
                PdfUaIssueKind.UnreferencedAnnotation,
                $"A {annotation.Subtype?.Value ?? "untyped"} annotation on page {page.Index + 1} is not referenced by the structure tree.",
                page.Index));
        }

        if (content.Annotations.Count > 0 &&
            NameTreeReader.TryResolve(page.Dictionary.Get("Tabs"), page.Resolver) is not PdfName { Value: "S" })
        {
            issues.Add(new PdfUaIssue(PdfUaIssueKind.TabOrderNotStructure, $"Page {page.Index + 1} has annotations but its tab order does not follow the structure (/Tabs /S).", page.Index));
        }
    }
}
