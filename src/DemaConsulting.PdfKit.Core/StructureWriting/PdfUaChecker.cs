using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.StructureWriting;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Looks for common structural problems that keep a document from being accessible and from conforming to PDF/UA
///     (ISO 14289-1): untagged content, figures without a description, a missing language or title, table, list, and
///     heading structure, fonts that are not embedded, and annotations outside the structure or without a description.
/// </summary>
/// <remarks>
///     <para>
///         This is a checker, not a validator. It reads the document the way any consumer would, with
///         <see cref="PdfStructureTree"/> and <see cref="PdfStructureContent"/>, and reports what those readers can see:
///         <list type="bullet">
///             <item><description>the document is not tagged, or its structure is unreliable or could not be read completely;</description></item>
///             <item><description>text or images of a page that are neither in the structure tree nor artifacts;</description></item>
///             <item><description>text in fonts whose font program is not embedded (such as the standard fonts), and text that shows the <c>.notdef</c> glyph of a composite font;</description></item>
///             <item><description>figure and formula elements without an alternate description or replacement text;</description></item>
///             <item><description>table cells (<c>TD</c>, <c>TH</c>) outside a table row, rows outside a table or table section, rows that span different numbers of columns, and header cells without a scope when the data cells name no resolvable header cells;</description></item>
///             <item><description>lists and list items with children of the wrong types, and headings that start below <c>H1</c>, skip a level, or mix <c>H</c> with <c>H1</c> to <c>H6</c>;</description></item>
///             <item><description>annotations other than popups that are not referenced by the structure tree, visible annotations without a description (<c>/Contents</c> or an alternate description of their element), and pages with annotations whose tab order does not follow the structure;</description></item>
///             <item><description>a missing document language, title, or title display preference;</description></item>
///             <item><description>XMP metadata without the PDF/UA identification.</description></item>
///         </list>
///         An empty result means that none of these was found, not that the document conforms: color contrast, reading
///         order, and many other PDF/UA requirements are not checked. Use a PDF/UA validator such as veraPDF for
///         conformance. The checker is stateless and never changes the document.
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

        if (tree.MarkInfo.HasSuspects || tree.IsTruncated || tree.Issues.Count > 0)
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

        string? infoTitle = null;
        try
        {
            infoTitle = document.Info.Title;
        }
        catch (Exception exception) when (exception is PdfFormatException or PdfUnsupportedFeatureException)
        {
            // An unreadable information dictionary counts as absent
        }

        if (string.IsNullOrWhiteSpace(infoTitle) && !PdfUaMetadata.HasTitle(xmp))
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
    ///     Checks the elements: descriptions of figures and formulas, the table and list structure, and the heading
    ///     levels.
    /// </summary>
    /// <param name="tree">The structure tree.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckElements(PdfStructureTree tree, List<PdfUaIssue> issues)
    {
        var headings = new HeadingState();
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

                case "Table":
                    CheckTable(tree, element, page, issues);
                    break;

                case "L" or "LI":
                    CheckListChildren(element, type, page, issues);
                    break;

                case "H" or "H1" or "H2" or "H3" or "H4" or "H5" or "H6":
                    CheckHeading(element, headings, page, issues);
                    break;

                default:
                    break;
            }
        }
    }

    /// <summary>
    ///     Tracks the headings seen so far: the level of the last numbered heading and whether plain and numbered
    ///     headings were mixed.
    /// </summary>
    private sealed class HeadingState
    {
        /// <summary>Gets or sets the level of the last numbered heading (0 before the first one).</summary>
        public int LastLevel { get; set; }

        /// <summary>Gets or sets a value indicating whether a plain <c>H</c> element was seen.</summary>
        public bool SawPlain { get; set; }

        /// <summary>Gets or sets a value indicating whether a numbered heading was seen.</summary>
        public bool SawNumbered { get; set; }

        /// <summary>Gets or sets a value indicating whether the mix of plain and numbered headings was reported.</summary>
        public bool MixReported { get; set; }
    }

    /// <summary>
    ///     Checks a heading: the first numbered heading must be <c>H1</c>, a descending sequence must not skip a level,
    ///     and plain <c>H</c> and numbered headings must not be mixed (ISO 14289-1 7.4.2 and 7.4.4).
    /// </summary>
    /// <param name="element">The heading element.</param>
    /// <param name="state">The headings seen so far.</param>
    /// <param name="page">The zero-based page index of the element, or null.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckHeading(PdfStructureElement element, HeadingState state, int? page, List<PdfUaIssue> issues)
    {
        if (element.HeadingLevel is not { } level)
        {
            state.SawPlain = true;
        }
        else
        {
            if (level > state.LastLevel + 1)
            {
                var message = state.LastLevel == 0
                    ? $"The first heading is H{level}; the first numbered heading must be H1."
                    : $"A heading H{level} follows H{state.LastLevel}, which skips a heading level.";
                issues.Add(new PdfUaIssue(PdfUaIssueKind.HeadingStructure, message, page));
            }

            state.LastLevel = level;
            state.SawNumbered = true;
        }

        if (state.SawPlain && state.SawNumbered && !state.MixReported)
        {
            state.MixReported = true;
            issues.Add(new PdfUaIssue(PdfUaIssueKind.HeadingStructure, "The document uses both plain H headings and numbered headings (H1 to H6).", page));
        }
    }

    /// <summary>
    ///     Checks that a list holds only lists, list items, and captions, and a list item only labels and bodies.
    /// </summary>
    /// <param name="element">The <c>L</c> or <c>LI</c> element.</param>
    /// <param name="type">The standard type of the element.</param>
    /// <param name="page">The zero-based page index of the element, or null.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckListChildren(PdfStructureElement element, string type, int? page, List<PdfUaIssue> issues)
    {
        var isList = type == "L";
        var offender = element.EnumerateElements().FirstOrDefault(child => isList
            ? child.StandardType?.Value is not ("L" or "LI" or "Caption")
            : child.StandardType?.Value is not ("Lbl" or "LBody"));
        if (offender is not null)
        {
            var message = isList
                ? $"A list (L) holds a {offender.StandardType?.Value ?? offender.Type.Value} element; a list may hold only L, LI, and Caption elements."
                : $"A list item (LI) holds a {offender.StandardType?.Value ?? offender.Type.Value} element; a list item may hold only Lbl and LBody elements.";
            issues.Add(new PdfUaIssue(PdfUaIssueKind.ListStructure, message, page));
        }
    }

    /// <summary>
    ///     Tells whether a cell names its headers: it has a <c>/Headers</c> list and every identifier in it resolves to a
    ///     header cell (<c>TH</c>) of the structure tree.
    /// </summary>
    /// <param name="tree">The structure tree.</param>
    /// <param name="cell">The cell.</param>
    /// <returns>True when the list is not empty and all its identifiers resolve to header cells.</returns>
    private static bool NamesHeaders(PdfStructureTree tree, PdfStructureElement cell) =>
        cell.TableHeaders.Count > 0 &&
        cell.TableHeaders.All(id => tree.FindById(id.Bytes.Span)?.StandardType?.Value == "TH");

    /// <summary>
    ///     Checks a table: header cells need a scope unless the data cells name their headers (ISO 14289-1 7.5), and every
    ///     row must span the same number of columns, counting column spans and the rows that row spans of earlier rows still
    ///     occupy (7.2).
    /// </summary>
    /// <param name="tree">The structure tree, which resolves the identifiers of the headers.</param>
    /// <param name="table">The <c>Table</c> element.</param>
    /// <param name="page">The zero-based page index of the element, or null.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckTable(PdfStructureTree tree, PdfStructureElement table, int? page, List<PdfUaIssue> issues)
    {
        var rows = CollectTableRows(table);

        // The header cells need a scope unless the data cells name their headers (each identifier must be a TH)
        var cells = rows.SelectMany(row => row.EnumerateElements()).Where(item => item.StandardType?.Value is "TD" or "TH").ToList();
        if (cells.Any(cell => cell.StandardType?.Value == "TH" && cell.TableScope is null) &&
            cells.Any(cell => cell.StandardType?.Value == "TD" && !NamesHeaders(tree, cell)))
        {
            issues.Add(new PdfUaIssue(PdfUaIssueKind.TableStructure, "A table has header cells (TH) without a scope, and its data cells do not name their headers; set the scope of the header cells (SetTableScope) or the headers of the data cells (SetTableHeaders).", page));
        }

        CheckRowWidths(rows, page, issues);
    }

    /// <summary>
    ///     Collects the rows of a table, whether they are direct children or held by a header, body, or footer group, so
    ///     the checks of the table see every row in document order.
    /// </summary>
    /// <param name="table">The <c>Table</c> element.</param>
    /// <returns>The <c>TR</c> elements of the table.</returns>
    private static List<PdfStructureElement> CollectTableRows(PdfStructureElement table)
    {
        var rows = new List<PdfStructureElement>();
        foreach (var child in table.EnumerateElements())
        {
            switch (child.StandardType?.Value)
            {
                case "TR":
                    rows.Add(child);
                    break;

                case "THead" or "TBody" or "TFoot":
                    rows.AddRange(child.EnumerateElements().Where(row => row.StandardType?.Value == "TR"));
                    break;

                default:
                    break;
            }
        }

        return rows;
    }

    /// <summary>
    ///     Checks that every row of a table spans the same number of columns, and reports the first row that differs.
    /// </summary>
    /// <param name="rows">The rows of the table in document order.</param>
    /// <param name="page">The zero-based page index of the element, or null.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckRowWidths(List<PdfStructureElement> rows, int? page, List<PdfUaIssue> issues)
    {
        // The rows each column is still occupied by an earlier cell with a row span
        var occupied = new List<int>();
        int? expected = null;
        foreach (var row in rows)
        {
            var column = 0;
            foreach (var cell in row.EnumerateElements().Where(item => item.StandardType?.Value is "TD" or "TH"))
            {
                column = PlaceCell(occupied, column, cell);
            }

            // The row ends after its last cell or the last column a row span of an earlier row still occupies
            var width = occupied.FindLastIndex(rowsLeft => rowsLeft > 0) + 1;
            for (var index = 0; index < occupied.Count; index++)
            {
                occupied[index] = Math.Max(occupied[index] - 1, 0);
            }

            expected ??= width;
            if (width != expected)
            {
                issues.Add(new PdfUaIssue(PdfUaIssueKind.TableStructure, $"A table row spans {width} column(s) but an earlier row spans {expected}; all rows of a table must span the same number of columns.", page));
                return;
            }
        }
    }

    /// <summary>
    ///     Places a cell in the first free column at or after the given column and marks the columns it spans as
    ///     occupied for as many rows as its row span, so later rows skip them.
    /// </summary>
    /// <param name="occupied">The rows each column is still occupied; grown as needed.</param>
    /// <param name="column">The column the cell starts searching from.</param>
    /// <param name="cell">The <c>TD</c> or <c>TH</c> cell.</param>
    /// <returns>The column after the last column the cell spans.</returns>
    private static int PlaceCell(List<int> occupied, int column, PdfStructureElement cell)
    {
        while (column < occupied.Count && occupied[column] > 0)
        {
            column++;
        }

        for (var span = 0; span < Math.Max(cell.ColSpan, 1); span++)
        {
            while (occupied.Count <= column + span)
            {
                occupied.Add(0);
            }

            occupied[column + span] = Math.Max(cell.RowSpan, 1);
        }

        return column + Math.Max(cell.ColSpan, 1);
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

        CheckFonts(content, page, issues);
        CheckAnnotationDescriptions(tree, content, page, issues);

        if (content.Annotations.Count > 0 &&
            NameTreeReader.TryResolve(page.Dictionary.Get("Tabs"), page.Resolver) is not PdfName { Value: "S" })
        {
            issues.Add(new PdfUaIssue(PdfUaIssueKind.TabOrderNotStructure, $"Page {page.Index + 1} has annotations but its tab order does not follow the structure (/Tabs /S).", page.Index));
        }
    }

    /// <summary>
    ///     Checks the fonts of the text of a page: every font program must be embedded (ISO 14289-1 7.21.4.1) and no
    ///     text may show the <c>.notdef</c> glyph (7.21.8).
    /// </summary>
    /// <param name="content">The structure content of the page.</param>
    /// <param name="page">The page.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckFonts(PdfStructureContent content, PdfPage page, List<PdfUaIssue> issues)
    {
        var reported = new HashSet<PdfDocumentFont>();
        var notdef = new HashSet<PdfDocumentFont>();
        foreach (var letter in content.Text.Letters)
        {
            var font = letter.Font;
            if (font.Kind is not (PdfDocumentFontKind.Type3 or PdfDocumentFontKind.Unknown) && font.Program is null && reported.Add(font))
            {
                issues.Add(new PdfUaIssue(
                    PdfUaIssueKind.FontNotEmbedded,
                    $"The font {font.BaseFontName} used on page {page.Index + 1} is not embedded; PDF/UA requires every font program to be embedded (use PdfEmbeddedFont, not a standard font).",
                    page.Index));
            }

            if (font.IsComposite && letter.GlyphId == 0 && notdef.Add(font))
            {
                issues.Add(new PdfUaIssue(
                    PdfUaIssueKind.NotdefGlyph,
                    $"Text on page {page.Index + 1} shows the .notdef glyph of the font {font.BaseFontName}; the font lacks a character of the text.",
                    page.Index));
            }
        }
    }

    /// <summary>
    ///     Checks that a visible annotation other than a popup or widget has a description: a <c>/Contents</c> entry, or
    ///     an alternate description of the structure element that holds it (ISO 14289-1 7.18.1 and 7.18.5).
    /// </summary>
    /// <param name="tree">The structure tree.</param>
    /// <param name="content">The structure content of the page.</param>
    /// <param name="page">The page.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckAnnotationDescriptions(PdfStructureTree tree, PdfStructureContent content, PdfPage page, List<PdfUaIssue> issues)
    {
        foreach (var annotation in content.Annotations)
        {
            if (annotation is PdfPopupAnnotation ||
                annotation.Subtype?.Value == "Widget" ||
                annotation.Flags.HasFlag(PdfAnnotationFlags.Hidden) ||
                !string.IsNullOrWhiteSpace(annotation.Contents) ||
                !string.IsNullOrWhiteSpace(tree.FindElement(annotation)?.AlternateDescription))
            {
                continue;
            }

            issues.Add(new PdfUaIssue(
                PdfUaIssueKind.MissingAnnotationDescription,
                $"A {annotation.Subtype?.Value ?? "untyped"} annotation on page {page.Index + 1} has no description (/Contents).",
                page.Index));
        }
    }
}
