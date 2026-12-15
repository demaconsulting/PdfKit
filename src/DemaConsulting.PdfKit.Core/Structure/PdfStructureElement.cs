using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Structure;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A structure element of a tagged document (ISO 32000-2 §14.7.2): one node of the logical structure, such as a
///     heading, a paragraph, a list item, a table cell, or a figure, with its kids, properties, and attributes.
/// </summary>
/// <remarks>
///     <para>
///         <b>Type.</b> <see cref="Type"/> is the type as written (<c>/S</c>), which may be the producer's own name;
///         <see cref="StandardType"/> is the standard type the role maps resolve it to, which is what consumers act on
///         (see <see cref="PdfStructureTree.GetStandardType"/>). <see cref="HeadingLevel"/> gives the level of a
///         numbered heading.
///     </para>
///     <para>
///         <b>Kids.</b> <see cref="Kids"/> lists child elements, marked-content references, and object references in
///         logical order (<c>/K</c>). The structure is read as a tree: an element that is a kid of several parents is
///         listed only under the first, and cycles are cut (see <see cref="PdfStructureTree.Issues"/>).
///     </para>
///     <para>
///         <b>Properties.</b> <see cref="Title"/>, <see cref="Language"/>, <see cref="AlternateDescription"/>,
///         <see cref="ActualText"/>, and <see cref="Expansion"/> are the element's own text entries;
///         <see cref="EffectiveLanguage"/> and <see cref="PdfStructureNode.Page"/> are inherited from the ancestors
///         when the element has none.
///     </para>
///     <para>
///         <b>Attributes.</b> <see cref="Attributes"/> lists the element's own attribute objects and then those of its
///         classes; <see cref="GetAttribute"/> finds a value with that precedence, and the typed properties
///         (<see cref="RowSpan"/>, <see cref="ListNumbering"/>, <see cref="Placement"/>, ...) read the standard
///         attributes with their default values.
///     </para>
///     <para>
///         Created by <see cref="PdfStructureTree.Read(PdfDocument, PdfStructureReadOptions, CancellationToken)"/>; immutable afterwards. <see cref="GetAttribute"/> loads
///         objects from the document, so the same thread-safety rules as for <see cref="PdfDocument"/> apply.
///     </para>
/// </remarks>
public sealed class PdfStructureElement : PdfStructureNode
{
    /// <summary>
    ///     The owner name of the table attributes.
    /// </summary>
    internal static readonly PdfName TableOwner = new("Table");

    /// <summary>
    ///     The owner name of the list attributes.
    /// </summary>
    internal static readonly PdfName ListOwner = new("List");

    /// <summary>
    ///     The owner name of the layout attributes.
    /// </summary>
    internal static readonly PdfName LayoutOwner = new("Layout");

    /// <summary>
    ///     The kids, filled in tree order while the tree is read.
    /// </summary>
    private readonly List<PdfStructureNode> _kids = [];

    /// <summary>
    ///     The element's own attribute objects, from <c>/A</c>.
    /// </summary>
    private readonly List<PdfStructureAttribute> _ownAttributes = [];

    /// <summary>
    ///     The classes named by <c>/C</c> that the class map defines, in order.
    /// </summary>
    private readonly List<StructureClass> _classes = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfStructureElement"/> class.
    /// </summary>
    /// <param name="parent">The parent element, or null for a kid of the root.</param>
    /// <param name="indexInParent">The position among the parent's kids.</param>
    /// <param name="page">The page, own or inherited, or null.</param>
    /// <param name="dictionary">The element dictionary.</param>
    /// <param name="objectId">The identifier of the element dictionary when it was reached through a reference.</param>
    /// <param name="type">The structure type (<c>/S</c>).</param>
    internal PdfStructureElement(
        PdfStructureElement? parent,
        int indexInParent,
        PdfPage? page,
        PdfDictionary dictionary,
        PdfObjectId? objectId,
        PdfName type)
        : base(parent, indexInParent, page)
    {
        Dictionary = dictionary;
        ObjectId = objectId;
        Type = type;
        Depth = parent is null ? 1 : parent.Depth + 1;
        Kids = _kids.AsReadOnly();
    }

    /// <summary>
    ///     Gets the element dictionary.
    /// </summary>
    /// <remarks>
    ///     The document's live dictionary: a direct edit is saved, and this snapshot, read once, does not change with
    ///     it. Once a structure builder has been used, the structure entries belong to it.
    /// </remarks>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Gets the identifier of the element dictionary, or null when the element is a direct object.
    /// </summary>
    public PdfObjectId? ObjectId { get; }

    /// <summary>
    ///     Gets the structure type as written (<c>/S</c>), such as <c>/H1</c> or a producer's own <c>/Heading1</c>;
    ///     <c>/NonStruct</c> when the element has no valid type (reported with the code
    ///     <see cref="PdfErrorCodes.StructureMissingType"/>).
    /// </summary>
    public PdfName Type { get; }

    /// <summary>
    ///     Gets the standard structure type the role maps resolve <see cref="Type"/> to, such as <c>/H1</c>; null when
    ///     the type is not standard and no role map leads to a standard type.
    /// </summary>
    public PdfName? StandardType { get; internal init; }

    /// <summary>
    ///     Gets the level of a numbered heading: n when <see cref="StandardType"/> is <c>/H</c><i>n</i>; null for any
    ///     other type, including the unnumbered <c>/H</c>.
    /// </summary>
    public int? HeadingLevel => StructureRoleMap.GetHeadingLevel(StandardType);

    /// <summary>
    ///     Gets the element's namespace (<c>/NS</c>, PDF 2.0), or null when it has none (the PDF 1.7 namespace).
    /// </summary>
    public PdfStructureNamespace? Namespace { get; internal init; }

    /// <summary>
    ///     Gets the nesting depth: 1 for a kid of the structure tree root, one more for each level below.
    /// </summary>
    public int Depth { get; }

    /// <summary>
    ///     Gets the kids in logical order: child elements, marked-content references, and object references.
    /// </summary>
    public IReadOnlyList<PdfStructureNode> Kids { get; }

    /// <summary>
    ///     Enumerates the child elements in logical order (the kids that are elements).
    /// </summary>
    /// <remarks>
    ///     The sequence is lazy: it is evaluated as it is enumerated, and each call starts a new enumeration.
    /// </remarks>
    /// <returns>The child elements.</returns>
    public IEnumerable<PdfStructureElement> EnumerateElements() => _kids.OfType<PdfStructureElement>();

    /// <summary>
    ///     Gets the element identifier (<c>/ID</c>, a byte string), which the tree's ID tree maps back to the element
    ///     and table header cells are referred to by; null when absent.
    /// </summary>
    public PdfString? Id { get; internal init; }

    /// <summary>
    ///     Gets the title (<c>/T</c>), or null.
    /// </summary>
    public string? Title { get; internal init; }

    /// <summary>
    ///     Gets the element's own language (<c>/Lang</c>, such as <c>en-US</c>), or null; an empty string means the
    ///     language is unknown.
    /// </summary>
    public string? Language { get; internal init; }

    /// <summary>
    ///     Gets the language in effect: <see cref="Language"/> when the element has one, else the nearest ancestor's,
    ///     else the document catalog's <c>/Lang</c>; null when none says.
    /// </summary>
    public string? EffectiveLanguage { get; internal init; }

    /// <summary>
    ///     Gets the alternate description (<c>/Alt</c>): a description of the element for readers that cannot see it,
    ///     such as the text equivalent of a figure. Never substituted for the element's text.
    /// </summary>
    public string? AlternateDescription { get; internal init; }

    /// <summary>
    ///     Gets the replacement text (<c>/ActualText</c>): the exact text the element's content stands for, used in
    ///     place of the text of the whole subtree.
    /// </summary>
    public string? ActualText { get; internal init; }

    /// <summary>
    ///     Gets the expansion of an abbreviation or acronym (<c>/E</c>), or null. Never substituted for the element's
    ///     text.
    /// </summary>
    public string? Expansion { get; internal init; }

    /// <summary>
    ///     Gets the attribute class names (<c>/C</c>) in order, revision numbers dropped; empty when none.
    /// </summary>
    public IReadOnlyList<PdfName> Classes { get; internal set; } = [];

    /// <summary>
    ///     Gets the attribute objects: the element's own (<c>/A</c>) in order, then those of each class in
    ///     <see cref="Classes"/> that the class map defines, a class named more than once only at its first name.
    /// </summary>
    /// <remarks>
    ///     The list is a view over the element's own attributes and the classes' shared lists, so it costs nothing to
    ///     get however large the classes are.
    /// </remarks>
    public IReadOnlyList<PdfStructureAttribute> Attributes => new AttributeList(_ownAttributes, _classes);

    /// <summary>
    ///     Gets the number of rows a table cell spans (<c>/Table /RowSpan</c>); 1 by default and when the value is not
    ///     an integer of at least 1.
    /// </summary>
    public int RowSpan { get; internal set; } = 1;

    /// <summary>
    ///     Gets the number of columns a table cell spans (<c>/Table /ColSpan</c>); 1 by default and when the value is
    ///     not an integer of at least 1.
    /// </summary>
    public int ColSpan { get; internal set; } = 1;

    /// <summary>
    ///     Gets the identifiers of the header cells of a table cell (<c>/Table /Headers</c>): the <see cref="Id"/> of
    ///     each <c>/TH</c> element, which <see cref="PdfStructureTree.FindById(ReadOnlySpan{byte})"/> finds; empty when
    ///     absent.
    /// </summary>
    /// <remarks>
    ///     Each identifier entry counts against <see cref="PdfStructureReadOptions.MaxNodes"/> (once per array
    ///     object), so the list may be cut short when the node limit ran out while it was read; the tree's
    ///     <see cref="PdfStructureTree.IsTruncated"/> is then <see langword="true"/>.
    /// </remarks>
    public IReadOnlyList<PdfString> TableHeaders { get; internal set; } = [];

    /// <summary>
    ///     Gets the scope of a table header cell (<c>/Table /Scope</c>): <c>/Row</c>, <c>/Column</c>, or
    ///     <c>/Both</c>; null when absent or another value.
    /// </summary>
    public PdfName? TableScope { get; internal set; }

    /// <summary>
    ///     Gets the summary of a table (<c>/Table /Summary</c>, PDF 2.0), or null.
    /// </summary>
    public string? TableSummary { get; internal set; }

    /// <summary>
    ///     Gets the numbering of a list (<c>/List /ListNumbering</c>), such as <c>/Decimal</c> or <c>/Disc</c>;
    ///     <c>/None</c> by default and when the value is not a name.
    /// </summary>
    public PdfName ListNumbering { get; internal set; } = StructureAttributeReader.NoneName;

    /// <summary>
    ///     Gets the placement of the element in its parent (<c>/Layout /Placement</c>), such as <c>/Block</c>;
    ///     <c>/Inline</c> by default and when the value is not a name.
    /// </summary>
    public PdfName Placement { get; internal set; } = StructureAttributeReader.InlineName;

    /// <summary>
    ///     Gets the bounding box of the element's content on its page (<c>/Layout /BBox</c>), or null when absent or
    ///     not an array of four numbers.
    /// </summary>
    public PdfRectangle? BoundingBox { get; internal set; }

    /// <summary>
    ///     Gets the kids list being filled while the tree is read.
    /// </summary>
    internal List<PdfStructureNode> KidList => _kids;

    /// <summary>
    ///     Gets the own attribute list being filled while the tree is read.
    /// </summary>
    internal List<PdfStructureAttribute> OwnAttributes => _ownAttributes;

    /// <summary>
    ///     Gets the class list being filled while the tree is read.
    /// </summary>
    internal List<StructureClass> ClassList => _classes;

    /// <summary>
    ///     Gets the value of an attribute: from the element's own attribute objects of that owner first, then from its
    ///     classes', in order.
    /// </summary>
    /// <remarks>
    ///     The first attribute object of the owner that defines the key wins, so own attributes take precedence over
    ///     class attributes (ISO 32000-2 §14.7.6.2). Costs the number of the element's own attribute objects and
    ///     classes for the standard attributes, whose class lookups are indexed; another key also costs the classes'
    ///     attribute objects.
    /// </remarks>
    /// <param name="owner">The owner, such as <c>/Table</c>; must not be null.</param>
    /// <param name="key">The attribute name, such as <c>/RowSpan</c>; must not be null.</param>
    /// <returns>The value, resolved; null when no attribute object of the owner defines it or it cannot be loaded.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="owner"/> or <paramref name="key"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfObject? GetAttribute(PdfName owner, PdfName key)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(key);

        // Own attribute objects first, in order
        foreach (var attribute in _ownAttributes)
        {
            if (attribute.Owner == owner && attribute.Dictionary.ContainsKey(key))
            {
                return attribute.Get(key);
            }
        }

        // Then each class's first attribute object of the owner that defines the key
        foreach (var @class in _classes)
        {
            if (@class.Find(owner, key) is { } attribute)
            {
                return attribute.Get(key);
            }
        }

        return null;
    }

    /// <summary>
    ///     Describes the element, for diagnostics.
    /// </summary>
    /// <returns>The type, the standard type, and the identifier, for example <c>/Heading1 (H1) 12 0 R</c>.</returns>
    public override string ToString()
    {
        var text = StandardType is null ? Type.ToString() : $"{Type} ({StandardType.Value})";
        return ObjectId is { } id ? $"{text} {id} R" : text;
    }

    /// <summary>
    ///     A read-only view of an element's own attribute objects followed by its classes' attribute objects.
    /// </summary>
    /// <param name="own">The own attribute objects.</param>
    /// <param name="classes">The classes.</param>
    private sealed class AttributeList(List<PdfStructureAttribute> own, List<StructureClass> classes) : IReadOnlyList<PdfStructureAttribute>
    {
        /// <inheritdoc />
        public int Count => own.Count + classes.Sum(@class => @class.Attributes.Count);

        /// <inheritdoc />
        public PdfStructureAttribute this[int index]
        {
            get
            {
                ArgumentOutOfRangeException.ThrowIfNegative(index);
                if (index < own.Count)
                {
                    return own[index];
                }

                // Find the class segment holding the index
                index -= own.Count;
                foreach (var attributes in classes.Select(@class => @class.Attributes))
                {
                    if (index < attributes.Count)
                    {
                        return attributes[index];
                    }

                    index -= attributes.Count;
                }

                throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        /// <inheritdoc />
        public IEnumerator<PdfStructureAttribute> GetEnumerator() =>
            own.Concat(classes.SelectMany(@class => @class.Attributes)).GetEnumerator();

        /// <inheritdoc />
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
