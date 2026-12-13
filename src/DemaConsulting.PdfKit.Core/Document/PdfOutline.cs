using System.Collections;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The outline (bookmarks) of a document: the tree of titled items that lead to places in the document, which the
///     author wrote as a table of contents.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="PdfDocument.Outline"/> returns the snapshot, read once from the catalog's <c>/Outlines</c>
///         dictionary (ISO 32000-2 §12.3.3). The collection is the read-only list of the top-level
///         <see cref="PdfOutlineItem"/> entries in document order; each item has its <see cref="PdfOutlineItem.Children"/>
///         (<see cref="PdfOutlineItem.Level"/> is the depth), and <see cref="Descendants"/> walks every item. For an
///         untagged document the outline is the best available evidence of its headings: title, level, and target page.
///         A document without an outline has an empty collection.
///     </para>
///     <para>
///         <b>Hostile and damaged files.</b> The reading never throws for malformed data and cannot be made to loop.
///         The <c>/First</c> and <c>/Next</c> links are followed once per item (an item reached again, which is a
///         cycle or a shared item, ends the list it was met in), a link that does not lead to a dictionary ends the list,
///         at most 100,000 items are kept, nesting is followed at most 64 levels, and a title is cut at 4,096 characters.
///         Each defect is reported in <see cref="Issues"/> (kind <see cref="PdfExtractionIssueKind.MetadataDefect"/>); a
///         limit is reported there as <see cref="PdfExtractionIssueKind.LimitReached"/> with
///         <see cref="PdfExtractionIssue.LimitName"/> <c>OutlineItems</c> or <c>OutlineDepth</c>, and
///         <see cref="IsTruncated"/> is set.
///     </para>
///     <para>
///         The snapshot is read once, when first requested, and does not follow later edits of the document. It is
///         thread-safe. Instances are created only by the library.
///     </para>
/// </remarks>
/// <example>
///     Print the outline as an indented table of contents with page numbers:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Open("manual.pdf");
///     foreach (var item in document.Outline.Descendants())
///     {
///         var page = item.PageIndex is { } index ? $" ... {document.GetPageLabel(index)}" : string.Empty;
///         Console.WriteLine($"{new string(' ', item.Level * 2)}{item.Title}{page}");
///     }
///     </code>
/// </example>
public sealed partial class PdfOutline : IReadOnlyList<PdfOutlineItem>
{
    /// <summary>
    ///     The largest number of items kept.
    /// </summary>
    internal const int MaxItems = 100_000;

    /// <summary>
    ///     The largest number of levels followed; items nested deeper are not read.
    /// </summary>
    internal const int MaxDepth = 64;

    /// <summary>
    ///     The longest title kept, in characters.
    /// </summary>
    internal const int MaxTitleLength = 4_096;

    /// <summary>
    ///     The issues found while reading.
    /// </summary>
    private readonly ExtractionIssueLog _log = new(ExtractionIssueMapper.CreateMetadataDefect, "outline");

    /// <summary>
    ///     The top-level items; complete when the reader returns.
    /// </summary>
    private IReadOnlyList<PdfOutlineItem> _items = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfOutline"/> class without items.
    /// </summary>
    private PdfOutline()
    {
    }

    /// <summary>
    ///     Gets the number of top-level items.
    /// </summary>
    public int Count => _items.Count;

    /// <summary>
    ///     Gets the number of items at every level.
    /// </summary>
    public int TotalCount { get; private set; }

    /// <summary>
    ///     Gets whether a limit cut the reading short, so that the outline is incomplete. Whenever it is set,
    ///     <see cref="Issues"/> has an issue of kind <see cref="PdfExtractionIssueKind.LimitReached"/> that says which
    ///     limit.
    /// </summary>
    public bool IsTruncated => _log.IsTruncated;

    /// <summary>
    ///     Gets the defects found while reading, in the order found: those of kind
    ///     <see cref="PdfExtractionIssueKind.MetadataDefect"/>, and <see cref="PdfExtractionIssueKind.LimitReached"/>
    ///     for a limit with <see cref="PdfExtractionIssue.LimitName"/> <c>OutlineItems</c> or <c>OutlineDepth</c>;
    ///     empty when there are none.
    /// </summary>
    /// <remarks>
    ///     A snapshot is returned on each call. Each distinct message is reported once. At most 100 defects are kept,
    ///     followed by one issue that says so; issues that report a limit are always kept.
    /// </remarks>
    public IReadOnlyList<PdfExtractionIssue> Issues => _log.Snapshot();

    /// <summary>
    ///     Gets the top-level item at an index.
    /// </summary>
    /// <param name="index">The zero-based index, in document order.</param>
    /// <returns>The item.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> is out of range.</exception>
    public PdfOutlineItem this[int index] => _items[index];

    /// <summary>
    ///     Enumerates every item of the outline at every level, depth first in pre-order (an item before its children).
    /// </summary>
    /// <returns>The items; empty when the document has no outline.</returns>
    public IEnumerable<PdfOutlineItem> Descendants() => PdfOutlineItem.Enumerate(_items);

    /// <summary>
    ///     Gets an enumerator over the top-level items.
    /// </summary>
    /// <returns>The enumerator.</returns>
    public IEnumerator<PdfOutlineItem> GetEnumerator() => _items.GetEnumerator();

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
