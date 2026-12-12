using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A list of a page, from a tagged <c>/L</c> element: its items on the page, each made of a label and a body.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="ListItems"/> are the list's <c>/LI</c> elements that have content on the page, in logical order,
///         each with its label (<c>/Lbl</c>: the bullet or number) and body (<c>/LBody</c>) blocks. A list inside a
///         list item is in that item's <see cref="PdfLayoutListItem.Regions"/>; an <c>/L</c> written directly in the
///         list (without an <c>/LI</c>) is reported as an item of its own with no label and no body, holding the
///         nested list. <see cref="ItemCount"/> and <see cref="PdfLayoutListItem.Index"/> count the items of the whole
///         list, so a list that continues on another page fits together.
///     </para>
/// </remarks>
public sealed class PdfLayoutList : PdfLayoutRegion
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutList"/> class.
    /// </summary>
    /// <param name="element">The <c>/L</c> element.</param>
    /// <param name="contentItems">The items of the list on the page.</param>
    /// <param name="firstPageIndex">The first page the list has content on.</param>
    /// <param name="lastPageIndex">The last page the list has content on.</param>
    /// <param name="listItems">The items of the list on the page.</param>
    /// <param name="itemCount">The number of items of the whole list.</param>
    internal PdfLayoutList(
        PdfLogicalElement element,
        IReadOnlyList<PdfLayoutItem> contentItems,
        int firstPageIndex,
        int lastPageIndex,
        IReadOnlyList<PdfLayoutListItem> listItems,
        int itemCount)
        : base(PdfLayoutRegionKind.List, element, contentItems, firstPageIndex, lastPageIndex)
    {
        ListNumbering = element.Element.ListNumbering;
        ListItems = listItems;
        ItemCount = itemCount;
    }

    /// <summary>
    ///     Gets the numbering of the list (<c>/ListNumbering</c>), such as <c>/Decimal</c>, <c>/Disc</c>, or
    ///     <c>/UpperRoman</c>; <c>/None</c> when the producer states none.
    /// </summary>
    public PdfName ListNumbering { get; }

    /// <summary>
    ///     Gets the items of the list that have content on this page, in logical order.
    /// </summary>
    public IReadOnlyList<PdfLayoutListItem> ListItems { get; }

    /// <summary>
    ///     Gets the number of items of the whole list, on all pages.
    /// </summary>
    public int ItemCount { get; }

    /// <summary>
    ///     Describes the list, for diagnostics.
    /// </summary>
    /// <returns>For example <c>list 3 items of 8 (Decimal)</c>.</returns>
    public override string ToString() =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"list {ListItems.Count} items of {ItemCount} ({ListNumbering.Value})");
}
