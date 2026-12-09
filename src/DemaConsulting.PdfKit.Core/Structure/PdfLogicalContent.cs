using DemaConsulting.PdfKit.Structure;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One item of a logical element's content: a child element, the letters of a marked-content sequence, an image,
///     or an annotation, in the element's logical order.
/// </summary>
/// <remarks>
///     <para>
///         A marked-content reference gives one <see cref="PdfLogicalContentKind.Text"/> item with its letters (when it
///         has any) followed by one <see cref="PdfLogicalContentKind.Image"/> item per drawn image; an object reference
///         gives an <see cref="PdfLogicalContentKind.Annotation"/> item, image items, or the text and images of a form.
///         Content referenced by several references appears only at the first.
///     </para>
///     <para>
///         Created by <see cref="PdfLogicalStructure"/>; immutable (the text is computed on first use and cached). The
///         letter lists are shared with the page's linked content.
///     </para>
/// </remarks>
public sealed class PdfLogicalContent
{
    /// <summary>
    ///     The group a text item's letters come from, or null.
    /// </summary>
    private readonly ContentGroup? _group;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLogicalContent"/> class.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="pageIndex">The page index, or -1 for an element item.</param>
    /// <param name="source">The reference the item comes from, or null for an element item.</param>
    /// <param name="group">The group of a text item, or null.</param>
    private PdfLogicalContent(PdfLogicalContentKind kind, int pageIndex, PdfStructureNode? source, ContentGroup? group)
    {
        Kind = kind;
        PageIndex = pageIndex;
        Source = source;
        _group = group;
    }

    /// <summary>
    ///     Gets the kind of the item.
    /// </summary>
    public PdfLogicalContentKind Kind { get; }

    /// <summary>
    ///     Gets the child element of an <see cref="PdfLogicalContentKind.Element"/> item; otherwise null.
    /// </summary>
    public PdfLogicalElement? Element { get; private init; }

    /// <summary>
    ///     Gets the letters of a <see cref="PdfLogicalContentKind.Text"/> item in content order; otherwise empty.
    /// </summary>
    public IReadOnlyList<PdfLetter> Letters => _group?.Letters ?? (IReadOnlyList<PdfLetter>)[];

    /// <summary>
    ///     Gets the text of a <see cref="PdfLogicalContentKind.Text"/> item: its letters' text with marked-content
    ///     replacement text written once per span, as the extraction options say; otherwise null.
    /// </summary>
    public string? Text => _group?.GetText();

    /// <summary>
    ///     Gets the image of an <see cref="PdfLogicalContentKind.Image"/> item; otherwise null.
    /// </summary>
    public PdfPageImage? Image { get; private init; }

    /// <summary>
    ///     Gets the annotation of an <see cref="PdfLogicalContentKind.Annotation"/> item; otherwise null.
    /// </summary>
    public PdfAnnotation? Annotation { get; private init; }

    /// <summary>
    ///     Gets the zero-based index of the page the item is on; -1 for an element item.
    /// </summary>
    public int PageIndex { get; }

    /// <summary>
    ///     Gets the marked-content or object reference the item comes from; null for an element item.
    /// </summary>
    public PdfStructureNode? Source { get; }

    /// <summary>
    ///     Gets the content group of a text item, for the element's text.
    /// </summary>
    internal ContentGroup? Group => _group;

    /// <summary>
    ///     Describes the item, for diagnostics.
    /// </summary>
    /// <returns>The kind and its value, for example <c>Text 'Hello'</c>.</returns>
    public override string ToString() => Kind switch
    {
        PdfLogicalContentKind.Element => $"Element {Element}",
        PdfLogicalContentKind.Text => $"Text '{Text}'",
        PdfLogicalContentKind.Image => $"Image {Image}",
        _ => $"Annotation {Annotation}",
    };

    /// <summary>
    ///     Creates an element item.
    /// </summary>
    /// <param name="element">The child element.</param>
    /// <returns>The item.</returns>
    internal static PdfLogicalContent ForElement(PdfLogicalElement element) =>
        new(PdfLogicalContentKind.Element, -1, null, null) { Element = element };

    /// <summary>
    ///     Creates a text item.
    /// </summary>
    /// <param name="group">The group of letters.</param>
    /// <param name="source">The reference.</param>
    /// <returns>The item.</returns>
    internal static PdfLogicalContent ForText(ContentGroup group, PdfStructureNode source) =>
        new(PdfLogicalContentKind.Text, group.PageIndex, source, group);

    /// <summary>
    ///     Creates an image item.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <param name="pageIndex">The page index.</param>
    /// <param name="source">The reference.</param>
    /// <returns>The item.</returns>
    internal static PdfLogicalContent ForImage(PdfPageImage image, int pageIndex, PdfStructureNode source) =>
        new(PdfLogicalContentKind.Image, pageIndex, source, null) { Image = image };

    /// <summary>
    ///     Creates an annotation item.
    /// </summary>
    /// <param name="annotation">The annotation.</param>
    /// <param name="pageIndex">The page index.</param>
    /// <param name="source">The reference.</param>
    /// <returns>The item.</returns>
    internal static PdfLogicalContent ForAnnotation(PdfAnnotation annotation, int pageIndex, PdfStructureNode source) =>
        new(PdfLogicalContentKind.Annotation, pageIndex, source, null) { Annotation = annotation };
}
