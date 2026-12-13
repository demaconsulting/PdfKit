using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A list of a page, from a tagged <c>/L</c> element or detected from the page geometry: its items on the page,
///     each made of a label and a body.
/// </summary>
/// <remarks>
///     <para>
///         A list detected by geometry (<see cref="PdfLayoutRegion.Source"/> is
///         <see cref="PdfLayoutRegionSource.Geometric"/>) has the same shape: each item has the label (the bullet or
///         enumerator) as one block and the rest of the item (its text and continuation lines) as one body block.
///         Nested lists are not detected as such: an indented sub-list ends the list and is a list of its own, and
///         a table inside a list item is not detected as nested (geometric regions are flat, see
///         <see cref="PdfLayoutRegion"/>).
///     </para>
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
    ///     Initializes a new instance of the <see cref="PdfLayoutList"/> class for a list detected by geometry.
    /// </summary>
    /// <param name="contentItems">The items of the list on the page: label and body of each item.</param>
    /// <param name="pageIndex">The page of the list.</param>
    /// <param name="confidence">The confidence of the detection.</param>
    /// <param name="path">The synthetic path that identifies the list.</param>
    /// <param name="numbering">The numbering of the list.</param>
    /// <param name="listItems">The items of the list.</param>
    internal PdfLayoutList(
        IReadOnlyList<PdfLayoutItem> contentItems,
        int pageIndex,
        double confidence,
        string path,
        PdfName numbering,
        IReadOnlyList<PdfLayoutListItem> listItems)
        : base(PdfLayoutRegionKind.List, contentItems, pageIndex, confidence, path)
    {
        ListNumbering = numbering;
        ListItems = listItems;
        ItemCount = listItems.Count;
    }

    /// <summary>
    ///     Gets the numbering of the list (<c>/ListNumbering</c>), such as <c>/Decimal</c>, <c>/Disc</c>, or
    ///     <c>/UpperRoman</c>; <c>/None</c> when the producer states none. For a list detected by geometry it is read
    ///     from the labels: <c>/Decimal</c>, <c>/LowerAlpha</c>, <c>/UpperAlpha</c>, <c>/LowerRoman</c>,
    ///     <c>/UpperRoman</c>, <c>/Disc</c> (a filled round bullet), <c>/Circle</c>, <c>/Square</c>, or
    ///     <c>/Unordered</c> (any other marker).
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
