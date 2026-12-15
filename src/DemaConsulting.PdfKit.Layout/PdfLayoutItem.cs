using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     One item of the body of a page in reading order: a text block or a figure (never a header, footer, or page
///     number; those are decorations).
/// </summary>
/// <remarks>
///     <para>
///         The items of a page form one sequence in reading order, so text and images are read together: an image
///         between two paragraphs comes between them. <see cref="Kind"/> tells the two kinds apart without a type test.
///         Only the body is made of items: running headers, footers, page numbers, and other artifacts are
///         <see cref="PdfLayoutDecoration"/> instances in <see cref="PdfLayoutPage.Decorations"/>, not items.
///         <see cref="ReadingIndex"/> is the item's position in that sequence and <see cref="ContentIndex"/> its
///         position when the same items are ordered by where their first letter or image is drawn in the page
///         content.
///     </para>
///     <para>
///         <see cref="DisplayBounds"/> are in display space: points, origin at the top-left corner of the page as
///         shown, y down, the same space as <see cref="PdfLayoutPage.DisplayWidth"/> and <see cref="PdfLayoutPage.DisplayHeight"/>
///         and as the bounds of the page's decorations. On a page taken from the tagged structure (see
///         <see cref="PdfLayoutPage.Source"/>), <see cref="StructureType"/>, <see cref="HeadingLevel"/>, and
///         <see cref="StructureElement"/> describe the structure element the item comes from; on a page analyzed by
///         geometry they are null. Instances are immutable once returned by the analysis and safe to share between
///         threads. The class cannot be derived from outside this library.
///     </para>
/// </remarks>
public abstract class PdfLayoutItem
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutItem"/> class.
    /// </summary>
    /// <param name="kind">The kind of the item.</param>
    /// <param name="displayBounds">The bounds of the item in display space.</param>
    /// <param name="contentKey">The content-order key of the item's first content.</param>
    private protected PdfLayoutItem(PdfLayoutItemKind kind, PdfDisplayRectangle displayBounds, LayoutContentKey contentKey)
    {
        Kind = kind;
        DisplayBounds = displayBounds;
        ContentKey = contentKey;
    }

    /// <summary>
    ///     Gets the kind of the item: <see cref="PdfLayoutItemKind.Block"/> for a <see cref="PdfLayoutBlock"/>,
    ///     <see cref="PdfLayoutItemKind.Figure"/> for a <see cref="PdfLayoutFigure"/>.
    /// </summary>
    public PdfLayoutItemKind Kind { get; }

    /// <summary>
    ///     Gets the bounds of the item in display space (origin at the top-left corner of the page as shown, y down).
    /// </summary>
    public PdfDisplayRectangle DisplayBounds { get; }

    /// <summary>
    ///     Gets the position of the item in the reading order of its page, starting at 0; -1 until the item is ordered.
    /// </summary>
    public int ReadingIndex { get; private set; } = -1;

    /// <summary>
    ///     Gets the position of the item when the items of its page are ordered by where their first letter or image is
    ///     drawn in the page content, starting at 0; -1 until the item is ordered.
    /// </summary>
    public int ContentIndex { get; private set; } = -1;

    /// <summary>
    ///     Gets the zero-based index of the page the item is on (<see cref="PdfLayoutPage.PageIndex"/>), which tells
    ///     where a partner block of a continued paragraph is (see <see cref="PdfLayoutBlock.NextPart"/>); -1 until the
    ///     item is placed on a page.
    /// </summary>
    public int PageIndex { get; internal set; } = -1;

    /// <summary>
    ///     Gets the standard structure type of the element the item comes from (such as <c>P</c>, <c>H1</c>, or
    ///     <c>Figure</c>), or null on a page analyzed by geometry.
    /// </summary>
    public PdfName? StructureType { get; internal init; }

    /// <summary>
    ///     Gets the heading level of the element the item comes from (1 for <c>H1</c>), or null when it is not a
    ///     numbered heading or the page was analyzed by geometry.
    /// </summary>
    public int? HeadingLevel { get; internal init; }

    /// <summary>
    ///     Gets the structure element the item comes from, or null on a page analyzed by geometry.
    /// </summary>
    public PdfLogicalElement? StructureElement { get; internal init; }

    /// <summary>
    ///     Gets the content-order key of the item's first letter or image, shared by text and images.
    /// </summary>
    internal LayoutContentKey ContentKey { get; }

    /// <summary>
    ///     Numbers the items of a page: each item's <see cref="ReadingIndex"/> becomes its position in
    ///     <paramref name="ordered"/> and its <see cref="ContentIndex"/> its rank by <see cref="ContentKey"/> (ties by
    ///     reading position).
    /// </summary>
    /// <remarks>
    ///     Called once by the unit that orders the items of a page, before the items are returned.
    /// </remarks>
    /// <param name="ordered">The items of one page in reading order; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="ordered"/> is null.</exception>
    internal static void Number(IReadOnlyList<PdfLayoutItem> ordered)
    {
        ArgumentNullException.ThrowIfNull(ordered);

        // The reading index is the position in the given order
        for (var index = 0; index < ordered.Count; index++)
        {
            ordered[index].ReadingIndex = index;
        }

        // The content index is the rank by content key, ties kept in reading order
        var byContent = ordered
            .Select((item, index) => (Item: item, Index: index))
            .OrderBy(entry => entry.Item.ContentKey)
            .ThenBy(entry => entry.Index)
            .ToList();
        for (var rank = 0; rank < byContent.Count; rank++)
        {
            byContent[rank].Item.ContentIndex = rank;
        }
    }
}
