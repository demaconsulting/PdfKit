namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     An item of a list of a page, from a tagged <c>/LI</c> element or detected from the page geometry: its label, its
///     body, and the lists and tables nested in it.
/// </summary>
/// <remarks>
///     <para>
///         The label (<c>/Lbl</c>) is the bullet or number the producer wrote as text; it may be absent (items of a
///         bulleted list drawn as graphics have none). The body (<c>/LBody</c>) is everything else in the item that
///         is not a nested region; when the producer wrote the item's content without an <c>/LBody</c>, that content
///         is the body. Lists and tables inside the item (usually inside its body) are in <see cref="Regions"/>, not in
///         the body items. A list item with no content on this page is not reported. Immutable and safe to share
///         between threads.
///     </para>
/// </remarks>
public sealed class PdfLayoutListItem
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutListItem"/> class.
    /// </summary>
    /// <param name="element">The <c>/LI</c> element (or the nested <c>/L</c> element of an item without one).</param>
    /// <param name="index">The index of the item among the items of the whole list.</param>
    /// <param name="labelBlocks">The blocks of the label.</param>
    /// <param name="bodyItems">The items of the body.</param>
    /// <param name="regions">The lists and tables nested in the item.</param>
    /// <param name="bounds">The bounds of the item's content.</param>
    internal PdfLayoutListItem(
        PdfLogicalElement element,
        int index,
        IReadOnlyList<PdfLayoutBlock> labelBlocks,
        IReadOnlyList<PdfLayoutItem> bodyItems,
        IReadOnlyList<PdfLayoutRegion> regions,
        PdfDisplayRectangle bounds)
    {
        StructureElement = element;
        Index = index;
        LabelBlocks = labelBlocks;
        BodyItems = bodyItems;
        BodyBlocks = [.. bodyItems.OfType<PdfLayoutBlock>()];
        Regions = regions;
        DisplayBounds = bounds;
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLayoutListItem"/> class for an item detected by geometry.
    /// </summary>
    /// <param name="index">The index of the item among the items of the list.</param>
    /// <param name="labelBlock">The block of the label (the bullet or number).</param>
    /// <param name="bodyBlock">The block of the body.</param>
    internal PdfLayoutListItem(int index, PdfLayoutBlock labelBlock, PdfLayoutBlock? bodyBlock)
    {
        Index = index;
        LabelBlocks = [labelBlock];
        BodyItems = bodyBlock is null ? [] : [bodyBlock];
        BodyBlocks = bodyBlock is null ? [] : [bodyBlock];
        Regions = [];
        DisplayBounds = LayoutGeometry.Union(LabelBlocks.Select(block => block.DisplayBounds).Concat(BodyBlocks.Select(block => block.DisplayBounds)));
    }

    /// <summary>
    ///     Gets the structure element of the item, or null for an item detected by geometry.
    /// </summary>
    public PdfLogicalElement? StructureElement { get; }

    /// <summary>
    ///     Gets the zero-based index of the item among the items of the whole list (on all pages).
    /// </summary>
    public int Index { get; }

    /// <summary>
    ///     Gets the blocks of the item's label (<c>/Lbl</c>) on this page; empty when it has none.
    /// </summary>
    public IReadOnlyList<PdfLayoutBlock> LabelBlocks { get; }

    /// <summary>
    ///     Gets the text of the label (the blocks' texts, with the clean-up of <see cref="PdfLayoutOptions.Text"/>
    ///     applied, separated by spaces), or null when the item has no label here. It is joined from the blocks when
    ///     read, so it always equals their cleaned text.
    /// </summary>
    public string? LabelText => LabelBlocks.Count > 0 ? string.Join(' ', LabelBlocks.Select(block => block.Text)) : null;

    /// <summary>
    ///     Gets the layout items (blocks and figures) of the item's body on this page in reading order, without the
    ///     items of nested regions.
    /// </summary>
    public IReadOnlyList<PdfLayoutItem> BodyItems { get; }

    /// <summary>
    ///     Gets the blocks among <see cref="BodyItems"/>.
    /// </summary>
    public IReadOnlyList<PdfLayoutBlock> BodyBlocks { get; }

    /// <summary>
    ///     Gets the text of the body: the texts of its blocks (with the clean-up of <see cref="PdfLayoutOptions.Text"/>
    ///     applied), separated by line feeds; empty when there is none. It is joined from the blocks when read, so it
    ///     always equals their cleaned text.
    /// </summary>
    public string BodyText => string.Join('\n', BodyBlocks.Select(block => block.Text));

    /// <summary>
    ///     Gets the lists and tables nested in the item, in reading order; empty when it has none on this page.
    /// </summary>
    public IReadOnlyList<PdfLayoutRegion> Regions { get; }

    /// <summary>
    ///     Gets the bounds of everything the item holds on this page (label, body, and nested regions) in display space.
    /// </summary>
    public PdfDisplayRectangle DisplayBounds { get; }

    /// <summary>
    ///     Describes the item, for diagnostics.
    /// </summary>
    /// <returns>The label and the body text, for example <c>1. First</c>.</returns>
    public override string ToString() => LabelText is null ? BodyText : $"{LabelText} {BodyText}";
}
