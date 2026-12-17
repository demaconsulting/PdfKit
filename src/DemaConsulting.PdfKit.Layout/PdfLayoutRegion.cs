using System.Diagnostics.CodeAnalysis;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A structured region of a page: a table or a list, declared by the tagged structure or detected from the page
///     geometry, with the layout items that make it up grouped into rows and cells, or list items with their labels
///     and bodies.
/// </summary>
/// <remarks>
///     <para>
///         <b>Compatibility.</b> Regions are reported next to the items, not among them:
///         <see cref="PdfLayoutPage.Items"/>, <see cref="PdfLayoutPage.Blocks"/>, and <see cref="PdfLayoutPage.GetText"/>
///         are the same with and without regions, and every block of a table cell or list item is still an item (a
///         <c>TH</c> or <c>TD</c> is a block; a <c>Lbl</c> and an <c>LBody</c> are blocks). A consumer that only reads
///         blocks is not affected; a consumer that wants tables and lists reads <see cref="PdfLayoutPage.Regions"/>
///         and uses <see cref="FirstItemIndex"/> to put each region where its first content is read:
///         iterate <see cref="PdfLayoutPage.Items"/>, emit the region when <see cref="PdfLayoutItem.ReadingIndex"/>
///         equals <see cref="FirstItemIndex"/>, and skip the items <see cref="PdfLayoutPage.GetRegionOf"/> reports as
///         belonging to a region. Tagged regions (<see cref="Source"/> <see cref="PdfLayoutSource.Structure"/>)
///         exist only for pages laid out from the tagged structure (<see cref="PdfLayoutSource.Structure"/>) and only
///         while <see cref="PdfLayoutOptions.StructuredRegions"/> is set (the default). Geometric regions
///         (<see cref="PdfLayoutSource.Geometry"/>) exist only when <see cref="PdfLayoutOptions.RegionDetection"/>
///         asks for them, on pages laid out by geometry; they are heuristic and carry a <see cref="Confidence"/>
///         below 1. The items of a geometric region are blocks the detection made (a table cell's words are grouped
///         per cell, a list item's label and body per item), so <see cref="PdfLayoutPage.Items"/> of a page with
///         geometric regions differ from the same page without them: the region's items are consecutive in reading
///         order, row by row and item by item.
///     </para>
///     <para>
///         <b>Nesting.</b> <see cref="PdfLayoutPage.Regions"/> holds the outermost regions only. A table or list inside
///         a table cell or a list item is in that cell's or item's <c>Regions</c>; its items are also among the
///         <see cref="ContentItems"/> of the outer region, but not among the cell's or list item's own blocks. This
///         is for tagged regions only: <b>geometric regions are flat</b>. A list inside a cell of a geometric table is
///         not detected as a list (its lines are part of the cell's blocks), and a table inside a list item is not
///         reported as nested (if the detection finds it at all, it is a region of its own beside the list); every
///         geometric region of <see cref="PdfLayoutPage.Regions"/> is outermost and the <c>Regions</c> of a geometric
///         cell or item are empty.
///     </para>
///     <para>
///         <b>Across pages.</b> A region reports what is on its page: a table that continues on the next page is
///         reported on each page with that page's rows, and a list with that page's items. Every page's region carries
///         the same <see cref="StructureElementId"/> (when the element is an indirect object) and
///         <see cref="StructurePath"/> (a geometric table that is joined across pages shares the path of its first
///         part), the same <see cref="FirstPageIndex"/> and <see cref="LastPageIndex"/>, and the
///         position of each row or item in the whole table or list, so the parts can be joined. This holds when all
///         pages of the document are analyzed together: a page analyzed alone
///         (<see cref="PdfLayoutAnalyzer.AnalyzePage(PdfDocument, int, PdfLayoutOptions, CancellationToken)"/> or
///         <see cref="PdfLayoutOptions.PageIndexes"/>) reads only its own part of the structure, so the counts, row and
///         item indexes, and page range then describe that part; the identifier and path are the same either way.
///         Tables that the
///         producer tagged as separate tables per page (a new <c>/Table</c> element on each page) cannot be joined by
///         the structure and are separate regions.
///     </para>
///     <para>
///         <b>Troubleshooting: <see cref="PdfLayoutPage.Regions"/> is empty.</b> The tagged blocks of a table or list
///         can be read in <see cref="PdfLayoutPage.Items"/> and still have no region, because a tagged region needs
///         all of these:
///     </para>
///     <list type="number">
///         <item>
///             <description>
///                 <see cref="PdfLayoutOptions.RegionDetection"/> is <see cref="PdfLayoutRegionDetection.Tagged"/> (the
///                 default) or <see cref="PdfLayoutRegionDetection.TaggedThenGeometric"/>.
///                 <see cref="PdfLayoutRegionDetection.Geometric"/> reports geometric regions only and drops the tagged
///                 ones on purpose, even on a page laid out from its tags (its items are still read from the tags).
///                 <see cref="PdfLayoutOptions.StructuredRegions"/> is not turned off.
///             </description>
///         </item>
///         <item>
///             <description>
///                 The page is laid out from its structure: <see cref="PdfLayoutPage.Source"/> is
///                 <see cref="PdfLayoutSource.Structure"/>. With <see cref="PdfLayoutMode.Geometry"/>, or when the tags
///                 cover less than 90 % of the page's non-artifact text (see <see cref="PdfLayoutOptions.Reading"/>),
///                 the page is laid out by geometry and has no tagged regions; tag all of its text, or mark the
///                 decoration as an artifact.
///             </description>
///         </item>
///         <item>
///             <description>
///                 The elements form the hierarchy of a region (types of your own count when the role map maps them
///                 to these): a <c>/Table</c> holds <c>/TR</c> rows (directly, or inside <c>/THead</c>, <c>/TBody</c>,
///                 and <c>/TFoot</c> sections) and an optional <c>/Caption</c>; each <c>/TR</c> holds <c>/TH</c> and
///                 <c>/TD</c> cells; an <c>/L</c> holds <c>/LI</c> items (or a nested <c>/L</c>), each with an optional
///                 <c>/Lbl</c> label and an <c>/LBody</c> body. Rows and cells that sit under other elements (a
///                 <c>/Div</c> between a table and its rows, say) are not found, and an element of another type is
///                 plain content.
///             </description>
///         </item>
///         <item>
///             <description>
///                 The text is tagged <em>under the cell, label, or body element</em>: the element that is the parent
///                 of the marked content (<c>PdfContentBuilder.Tag</c>) is the <c>/TD</c>, <c>/Lbl</c>, or
///                 <c>/LBody</c> itself or one of its descendants. A table or list element with no content on the page
///                 gives no region on it, and a row or item with no content is not counted.
///             </description>
///         </item>
///     </list>
///     <para>
///         For a geometric region, see <see cref="PdfGeometricRegionOptions"/>: a page laid out by geometry has no
///         region unless <see cref="PdfLayoutOptions.RegionDetection"/> asks for them and the text meets the
///         thresholds.
///     </para>
///     <para>
///         Instances are immutable and safe to share between threads. The class cannot be derived from outside this
///         library.
///     </para>
/// </remarks>
/// <example>
///     Write a tagged table and a tagged list with the structure builder, analyze the page with the default options,
///     and read the rows and cells of the <see cref="PdfLayoutTable"/> and the items of the
///     <see cref="PdfLayoutList"/>:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Layout;
///
///     using var document = PdfDocument.Create();
///     var structure = document.StructureBuilder;
///     var content = document.AddPage(PdfPageSize.Letter).BeginContent();
///
///     // Begin each element under its parent; Table and L are the roots of the regions
///     var root = structure.BeginElement(PdfStandardStructureType.Document);
///
///     // A table: rows (TR) hold cells, TH for the header and TD for the data; the THead and TBody sections are optional
///     var table = structure.BeginElement(PdfStandardStructureType.Table, root);
///     string[][] rows = [["Item", "Quantity"], ["Bolts", "120"], ["Nuts", "80"]];
///     for (var r = 0; r &lt; rows.Length; r++)
///     {
///         var section = structure.BeginElement(r == 0 ? PdfStandardStructureType.THead : PdfStandardStructureType.TBody, table);
///         var row = structure.BeginElement(PdfStandardStructureType.TR, section);
///         for (var c = 0; c &lt; 2; c++)
///         {
///             // The cell element is the parent of the marked content that draws its text
///             var cell = structure.BeginElement(r == 0 ? PdfStandardStructureType.TH : PdfStandardStructureType.TD, row);
///             using (content.Tag(cell))
///             {
///                 content.BeginText().SetFont(PdfStandardFont.Helvetica, 11).MoveText(72 + (c * 150), 700 - (r * 20)).ShowText(rows[r][c]).EndText();
///             }
///
///             cell.End();
///         }
///
///         row.End();
///         section.End();
///     }
///
///     table.End();
///
///     // A list: items (LI) hold a label (Lbl) and a body (LBody), each with tagged text
///     var list = structure.BeginElement(PdfStandardStructureType.L, root);
///     list.ListNumbering = PdfStructureListNumbering.Decimal;
///     string[] bodies = ["Check the parts", "Count the parts"];
///     for (var i = 0; i &lt; bodies.Length; i++)
///     {
///         var item = structure.BeginElement(PdfStandardStructureType.LI, list);
///         var label = structure.BeginElement(PdfStandardStructureType.Lbl, item);
///         using (content.Tag(label))
///         {
///             content.BeginText().SetFont(PdfStandardFont.Helvetica, 11).MoveText(72, 600 - (i * 20)).ShowText($"{i + 1}.").EndText();
///         }
///
///         label.End();
///         var body = structure.BeginElement(PdfStandardStructureType.LBody, item);
///         using (content.Tag(body))
///         {
///             content.BeginText().SetFont(PdfStandardFont.Helvetica, 11).MoveText(90, 600 - (i * 20)).ShowText(bodies[i]).EndText();
///         }
///
///         body.End();
///         item.End();
///     }
///
///     list.End();
///     root.End();
///     content.Finish();
///
///     // The default options report the tagged regions; PdfLayoutRegionDetection.Geometric would not
///     var page = PdfLayoutAnalyzer.AnalyzePage(document, 0);
///     Console.WriteLine($"{page.Source}, {page.Regions.Count} regions");
///     foreach (var region in page.Regions)
///     {
///         switch (region)
///         {
///             case PdfLayoutTable layoutTable:
///                 Console.WriteLine($"table {layoutTable.RowCount} rows x {layoutTable.ColumnCount} columns");
///                 foreach (var layoutRow in layoutTable.Rows)
///                 {
///                     Console.WriteLine($"  {(layoutRow.IsHeader ? "head" : "body")}: " + string.Join(" | ", layoutRow.Cells.Select(cell =&gt; cell.Text)));
///                 }
///
///                 break;
///             case PdfLayoutList layoutList:
///                 Console.WriteLine($"list ({layoutList.ListNumbering}) {layoutList.ItemCount} items");
///                 foreach (var layoutItem in layoutList.ListItems)
///                 {
///                     Console.WriteLine($"  {layoutItem.LabelText} {layoutItem.BodyText}");
///                 }
///
///                 break;
///         }
///     }
///
///     // Prints:
///     //   Structure, 2 regions
///     //   table 3 rows x 2 columns
///     //     head: Item | Quantity
///     //     body: Bolts | 120
///     //     body: Nuts | 80
///     //   list (/Decimal) 2 items
///     //     1. Check the parts
///     //     2. Count the parts
///     </code>
/// </example>
public abstract class PdfLayoutRegion
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutRegion"/> class.
    /// </summary>
    /// <param name="kind">The kind of the region.</param>
    /// <param name="element">The structure element of the region.</param>
    /// <param name="contentItems">The items of the region in reading order; must not be empty.</param>
    /// <param name="firstPageIndex">The first page the region's element has content on.</param>
    /// <param name="lastPageIndex">The last page the region's element has content on.</param>
    private protected PdfLayoutRegion(
        PdfLayoutRegionKind kind,
        PdfLogicalElement element,
        IReadOnlyList<PdfLayoutItem> contentItems,
        int firstPageIndex,
        int lastPageIndex)
        : this(kind, element, contentItems, firstPageIndex, lastPageIndex, PdfLayoutSource.Structure, 1.0, ComputePath(element))
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutRegion"/> class for a region detected by geometry.
    /// </summary>
    /// <param name="kind">The kind of the region.</param>
    /// <param name="contentItems">The items of the region in reading order; must not be empty.</param>
    /// <param name="pageIndex">The page of the region.</param>
    /// <param name="confidence">The confidence of the detection, in (0, 1).</param>
    /// <param name="path">The synthetic path that identifies the region.</param>
    private protected PdfLayoutRegion(
        PdfLayoutRegionKind kind,
        IReadOnlyList<PdfLayoutItem> contentItems,
        int pageIndex,
        double confidence,
        string path)
        : this(kind, null, contentItems, pageIndex, pageIndex, PdfLayoutSource.Geometry, confidence, path)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutRegion"/> class.
    /// </summary>
    /// <param name="kind">The kind of the region.</param>
    /// <param name="element">The structure element of the region, or null for a geometric region.</param>
    /// <param name="contentItems">The items of the region in reading order; must not be empty.</param>
    /// <param name="firstPageIndex">The first page the region has content on.</param>
    /// <param name="lastPageIndex">The last page the region has content on.</param>
    /// <param name="source">Where the region comes from.</param>
    /// <param name="confidence">The confidence of the region.</param>
    /// <param name="path">The path that identifies the region.</param>
    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
        Justification = "A private constructor that takes the independent attributes of a region, which the factory methods compute; grouping them would only add a type that the factories fill in the same way.")]
    private PdfLayoutRegion(
        PdfLayoutRegionKind kind,
        PdfLogicalElement? element,
        IReadOnlyList<PdfLayoutItem> contentItems,
        int firstPageIndex,
        int lastPageIndex,
        PdfLayoutSource source,
        double confidence,
        string path)
    {
        Kind = kind;
        StructureElement = element;
        ContentItems = contentItems;
        FirstPageIndex = firstPageIndex;
        LastPageIndex = lastPageIndex;
        FirstItemIndex = contentItems.Min(item => item.ReadingIndex);
        DisplayBounds = LayoutGeometry.Union(contentItems.Select(item => item.DisplayBounds));
        Source = source;
        Confidence = confidence;
        StructurePath = path;
    }

    /// <summary>
    ///     Gets the kind of the region: <see cref="PdfLayoutRegionKind.Table"/> for a <see cref="PdfLayoutTable"/>,
    ///     <see cref="PdfLayoutRegionKind.List"/> for a <see cref="PdfLayoutList"/>.
    /// </summary>
    public PdfLayoutRegionKind Kind { get; }

    /// <summary>
    ///     Gets where the region comes from: the tagged structure or the geometry of the page.
    /// </summary>
    public PdfLayoutSource Source { get; }

    /// <summary>
    ///     Gets how sure the detection is that the region is what it says, in (0, 1]: 1 for a tagged region (the
    ///     producer declared it), below 1 for a geometric one. The value is a heuristic score and not a probability
    ///     (see the user guide for how it is computed); compare it with a threshold of your own to keep only the
    ///     regions you trust.
    /// </summary>
    public double Confidence { get; }

    /// <summary>
    ///     Gets the structure element of the region (the <c>/Table</c> or <c>/L</c> element), or null for a geometric
    ///     region, which no structure element declares.
    /// </summary>
    public PdfLogicalElement? StructureElement { get; }

    /// <summary>
    ///     Gets the identifier of the structure element's dictionary, or null when the element is a direct object or
    ///     the region is geometric. Equal on every page the region continues on, so the parts of a table or list that
    ///     spans pages can be joined.
    /// </summary>
    public PdfObjectId? StructureElementId => StructureElement?.Element.ObjectId;

    /// <summary>
    ///     Gets the position of the structure element in the tree as the indexes of its ancestors and itself among
    ///     their parents, separated by slashes (for example <c>0/3/1</c>). Always set, equal on every page the region
    ///     continues on, and equal between separate analyses of the same document, so it identifies the region even
    ///     when the element is a direct object. For a geometric region it is <c>geometric/{page}/{n}</c>: the
    ///     zero-based page of the region (the first page, for a table joined across pages) and the zero-based
    ///     position of the region among the geometric regions of that page.
    /// </summary>
    public string StructurePath { get; internal set; }

    /// <summary>
    ///     Gets the bounds of everything the region holds on this page, in display space (the union of the bounds of
    ///     <see cref="ContentItems"/>).
    /// </summary>
    public PdfDisplayRectangle DisplayBounds { get; }

    /// <summary>
    ///     Gets the reading index (<see cref="PdfLayoutItem.ReadingIndex"/>) of the region's first item: where the
    ///     region is read among the items of the page.
    /// </summary>
    public int FirstItemIndex { get; }

    /// <summary>
    ///     Gets the zero-based index of the first page the region's structure element has content on, which is this
    ///     page for a region that does not continue from an earlier one.
    /// </summary>
    public int FirstPageIndex { get; internal set; }

    /// <summary>
    ///     Gets the zero-based index of the last page the region's structure element has content on.
    /// </summary>
    public int LastPageIndex { get; internal set; }

    /// <summary>
    ///     Gets every item of the page that belongs to the region, nested regions included, in reading order
    ///     (ascending <see cref="PdfLayoutItem.ReadingIndex"/>). Never empty.
    /// </summary>
    public IReadOnlyList<PdfLayoutItem> ContentItems { get; }

    /// <summary>
    ///     Computes the path of an element in the structure tree.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>The indexes among the parents from the outermost ancestor, separated by slashes.</returns>
    private static string ComputePath(PdfLogicalElement element)
    {
        var indexes = new List<int>();
        for (PdfStructureElement? node = element.Element; node is not null; node = node.Parent)
        {
            indexes.Add(node.IndexInParent);
        }

        indexes.Reverse();
        return string.Join('/', indexes.Select(index => index.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }
}
