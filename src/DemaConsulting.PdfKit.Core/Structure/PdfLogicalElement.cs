using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Structure;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One element of the logical reading order: a structure element with its content in logical order (child
///     elements, text, images, and annotations), its type, and its text.
/// </summary>
/// <remarks>
///     <para>
///         Mirrors a <see cref="PdfStructureElement"/> of the tree, with the element's kids resolved to the content of
///         the pages read. Consumers walk <see cref="Content"/> to convert the element by its type
///         (<see cref="StandardType"/>, <see cref="HeadingLevel"/>), and use <see cref="GetText()"/> for the plain text
///         of the whole subtree.
///     </para>
///     <para>
///         Created by <see cref="PdfLogicalStructure"/>; immutable, and safe to read from several threads once created
///         (<see cref="GetText()"/> builds its text afresh on each call).
///     </para>
/// </remarks>
public sealed class PdfLogicalElement
{
    /// <summary>
    ///     The content items, filled while the structure is built.
    /// </summary>
    private readonly List<PdfLogicalContent> _content = [];

    /// <summary>
    ///     The child elements, filled while the structure is built.
    /// </summary>
    private readonly List<PdfLogicalElement> _children = [];

    /// <summary>
    ///     The text rules, with the reading's text length limit.
    /// </summary>
    private readonly StructureTextRules _rules;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLogicalElement"/> class.
    /// </summary>
    /// <param name="element">The structure element.</param>
    /// <param name="parent">The parent logical element, or null.</param>
    /// <param name="rules">The text rules.</param>
    internal PdfLogicalElement(PdfStructureElement element, PdfLogicalElement? parent, StructureTextRules rules)
    {
        Element = element;
        Parent = parent;
        _rules = rules;
        Content = _content.AsReadOnly();
        Children = _children.AsReadOnly();
    }

    /// <summary>
    ///     Gets the structure element.
    /// </summary>
    public PdfStructureElement Element { get; }

    /// <summary>
    ///     Gets the structure type as written.
    /// </summary>
    public PdfName Type => Element.Type;

    /// <summary>
    ///     Gets the standard structure type, such as <c>/H1</c>, <c>/P</c>, <c>/L</c>, <c>/Table</c>, or
    ///     <c>/Figure</c>; null when the type resolves to none.
    /// </summary>
    public PdfName? StandardType => Element.StandardType;

    /// <summary>
    ///     Gets the level of a numbered heading, or null.
    /// </summary>
    public int? HeadingLevel => Element.HeadingLevel;

    /// <summary>
    ///     Gets the nesting depth in the structure tree (1 for a kid of the root).
    /// </summary>
    public int Depth => Element.Depth;

    /// <summary>
    ///     Gets the parent logical element, or null for a root element.
    /// </summary>
    public PdfLogicalElement? Parent { get; }

    /// <summary>
    ///     Gets the child elements, in logical order.
    /// </summary>
    public IReadOnlyList<PdfLogicalElement> Children { get; }

    /// <summary>
    ///     Gets the content in logical order: child elements, text, images, and annotations.
    /// </summary>
    public IReadOnlyList<PdfLogicalContent> Content { get; }

    /// <summary>
    ///     Gets the indexes of the pages the element's own content (not its children's) is on, ascending.
    /// </summary>
    public IReadOnlyList<int> PageIndexes { get; private set; } = [];

    /// <summary>
    ///     Gets the alternate description (<c>/Alt</c>), such as a figure's text equivalent; never part of
    ///     <see cref="GetText()"/>.
    /// </summary>
    public string? AlternateDescription => Element.AlternateDescription;

    /// <summary>
    ///     Gets the replacement text (<c>/ActualText</c>), which <see cref="GetText()"/> gives in place of the subtree.
    /// </summary>
    public string? ActualText => Element.ActualText;

    /// <summary>
    ///     Gets the effective language (own, inherited, or the document's).
    /// </summary>
    public string? Language => Element.EffectiveLanguage;

    /// <summary>
    ///     Gets the plain text of the element and its descendants.
    /// </summary>
    /// <remarks>
    ///     <para>The text follows these rules:</para>
    ///     <list type="number">
    ///         <item>An element with <c>/ActualText</c> gives that text in place of its whole subtree.</item>
    ///         <item>
    ///             Otherwise the text is the text of its content in logical order: child elements' text and each text
    ///             item's letters, with the unmapped-character text for letters without text and each marked-content
    ///             replacement-text span written once, at its first letter (as the extraction options say).
    ///         </item>
    ///         <item><c>/Alt</c> and <c>/E</c> are never substituted.</item>
    ///         <item>No spaces or line breaks are inserted between elements, and nothing is reordered.</item>
    ///         <item>Artifacts never contribute.</item>
    ///     </list>
    ///     <para>
    ///         Computed on each call with an explicit stack, and cut at
    ///         <see cref="PdfLogicalReadingOptions.MaxTextLength"/>; use <see cref="GetText(out bool)"/> to know whether
    ///         it was.
    ///     </para>
    /// </remarks>
    /// <returns>The text.</returns>
    public string GetText() => GetText(out _);

    /// <summary>
    ///     Gets the plain text of the element and its descendants, telling whether the length limit cut it.
    /// </summary>
    /// <param name="isTruncated">Set when the text was cut at the length limit.</param>
    /// <returns>The text (see <see cref="GetText()"/>).</returns>
    public string GetText(out bool isTruncated)
    {
        // The walk holds either an element still to expand or a text item to write, in logical order
        var text = new StructureTextBuilder(_rules.MaxTextLength);
        var stack = new Stack<(PdfLogicalElement? Element, ContentGroup? Group)>();
        stack.Push((this, null));
        while (stack.Count > 0 && !text.IsFull)
        {
            var (element, group) = stack.Pop();
            if (group is not null)
            {
                text.AppendLetters(group.Letters, group.PageIndex, _rules);
                continue;
            }

            // An element's replacement text stands for its whole subtree
            if (element!.ActualText is { } actualText)
            {
                text.Append(actualText);
                continue;
            }

            // Child elements and text items are pushed in reverse so they come out in logical order
            for (var index = element._content.Count - 1; index >= 0; index--)
            {
                var item = element._content[index];
                if (item.Element is { } child)
                {
                    stack.Push((child, null));
                }
                else if (item.Group is { } itemGroup)
                {
                    stack.Push((null, itemGroup));
                }
            }
        }

        isTruncated = text.IsTruncated;
        return text.ToString();
    }

    /// <summary>
    ///     Describes the element, for diagnostics.
    /// </summary>
    /// <returns>The structure element's description.</returns>
    public override string ToString() => Element.ToString();

    /// <summary>
    ///     Adds a content item.
    /// </summary>
    /// <param name="item">The item.</param>
    internal void Add(PdfLogicalContent item)
    {
        _content.Add(item);
        if (item.Element is { } child)
        {
            _children.Add(child);
        }
    }

    /// <summary>
    ///     Computes <see cref="PageIndexes"/> from the content items once they are all added.
    /// </summary>
    internal void Complete() =>
        PageIndexes = _content.Where(item => item.PageIndex >= 0).Select(item => item.PageIndex).Distinct().Order().ToList().AsReadOnly();
}
