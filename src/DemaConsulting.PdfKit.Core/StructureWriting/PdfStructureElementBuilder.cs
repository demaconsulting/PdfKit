using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A structure element being written to a tagged PDF: its type, properties, attributes, classes, and kids (child
///     elements, tagged content, and annotations), created by <see cref="PdfStructureBuilder"/>.
/// </summary>
/// <remarks>
///     <para>
///         An element is created with <see cref="PdfStructureBuilder.BeginElement(PdfStandardStructureType, PdfStructureElementBuilder?)"/>
///         or <see cref="BeginChild(PdfStandardStructureType)"/>, which add it to the document at once as a
///         <c>/StructElem</c> and as the next kid of its parent. It stays <em>open</em> until <see cref="End"/> (or
///         <see cref="Dispose"/>), which may happen pages later: a table element can stay open while its rows are
///         tagged on several pages. Content is attached with <see cref="PdfContentBuilder.Tag"/>, and annotations with
///         <see cref="AddAnnotation(PdfPage, PdfReference)"/>; each becomes a kid in the order it is attached, so the
///         order of the calls is the logical reading order.
///     </para>
///     <para>
///         Properties and attributes are written to the element's dictionary as they are set, and can be changed until
///         the document is saved, also after <see cref="End"/>. PdfKit records what the caller says and checks the
///         bookkeeping (open and ended elements, unique identifiers, defined classes); it does not infer structure or
///         check that the element types form a sensible hierarchy (see <see cref="PdfUaChecker"/> for common
///         problems). Not thread-safe, like its document.
///     </para>
/// </remarks>
public sealed class PdfStructureElementBuilder : IDisposable
{
    /// <summary>
    ///     The kids entry.
    /// </summary>
    private static readonly PdfName KidsKey = new("K");

    /// <summary>
    ///     The attributes entry.
    /// </summary>
    private static readonly PdfName AttributesKey = new("A");

    /// <summary>
    ///     The classes entry.
    /// </summary>
    private static readonly PdfName ClassesKey = new("C");

    /// <summary>
    ///     The owner entry of an attribute dictionary.
    /// </summary>
    private static readonly PdfName OwnerKey = new("O");

    /// <summary>
    ///     The owner of layout attributes.
    /// </summary>
    private static readonly PdfName LayoutOwner = new("Layout");

    /// <summary>
    ///     The owner of table attributes.
    /// </summary>
    private static readonly PdfName TableOwner = new("Table");

    /// <summary>
    ///     The owner of list attributes.
    /// </summary>
    private static readonly PdfName ListOwner = new("List");

    /// <summary>
    ///     The builder that created the element.
    /// </summary>
    private readonly PdfStructureBuilder _builder;

    /// <summary>
    ///     The element's dictionary.
    /// </summary>
    private readonly PdfDictionary _dictionary;

    /// <summary>
    ///     The attribute dictionaries, one per owner, in the order they were first set.
    /// </summary>
    private readonly List<PdfDictionary> _attributes = [];

    /// <summary>
    ///     The names of the classes of the element, in the order they were added.
    /// </summary>
    private readonly List<PdfName> _classes = [];

    /// <summary>
    ///     The kids array, created when the first kid is added.
    /// </summary>
    private PdfArray? _kids;

    /// <summary>
    ///     The number of child elements that are still open.
    /// </summary>
    private int _openChildren;

    /// <summary>
    ///     The identifier set by <see cref="Id"/>, or null.
    /// </summary>
    private string? _id;

    /// <summary>
    ///     The values of the typed attributes, as last set.
    /// </summary>
    private PdfRectangle? _boundingBox;
    private PdfStructurePlacement? _placement;
    private PdfStructureTableScope? _tableScope;
    private string? _tableSummary;
    private PdfStructureListNumbering? _listNumbering;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfStructureElementBuilder"/> class.
    /// </summary>
    /// <param name="builder">The builder that creates the element.</param>
    /// <param name="parent">The parent element, or null for a child of the structure tree root.</param>
    /// <param name="type">The structure type as written in the file.</param>
    /// <param name="role">The standard type the element has, directly or through the role map.</param>
    /// <param name="dictionary">The element's dictionary, already added to the document.</param>
    /// <param name="reference">The reference of the dictionary.</param>
    internal PdfStructureElementBuilder(
        PdfStructureBuilder builder,
        PdfStructureElementBuilder? parent,
        PdfName type,
        PdfStandardStructureType role,
        PdfDictionary dictionary,
        PdfReference reference)
    {
        _builder = builder;
        Parent = parent;
        Type = type;
        StandardType = role;
        _dictionary = dictionary;
        Reference = reference;
        IsOpen = true;
    }

    /// <summary>
    ///     Gets the parent element, or <see langword="null"/> when the element is a child of the structure tree root.
    /// </summary>
    public PdfStructureElementBuilder? Parent { get; }

    /// <summary>
    ///     Gets the structure type as written in the file: a standard type name, or the name of a type of your own.
    /// </summary>
    public PdfName Type { get; }

    /// <summary>
    ///     Gets the standard structure type the element has: its own type, or the type its own type is mapped to by the
    ///     role map.
    /// </summary>
    public PdfStandardStructureType StandardType { get; }

    /// <summary>
    ///     Gets a value indicating whether the element is open: it has not been ended, so it can still get kids.
    /// </summary>
    public bool IsOpen { get; private set; }

    /// <summary>
    ///     Gets the object identifier of the element's dictionary.
    /// </summary>
    public PdfObjectId ObjectId => Reference.Id;

    /// <summary>
    ///     Gets the reference to the element's dictionary.
    /// </summary>
    internal PdfReference Reference { get; }

    /// <summary>
    ///     Gets the element's dictionary.
    /// </summary>
    internal PdfDictionary Dictionary => _dictionary;

    /// <summary>
    ///     Gets the builder that created the element.
    /// </summary>
    internal PdfStructureBuilder Builder => _builder;

    /// <summary>
    ///     Gets or sets the identifier of the page that holds the element's own integer kids (its <c>/Pg</c>), or null
    ///     before the first one.
    /// </summary>
    internal PdfObjectId? PageId { get; set; }

    /// <summary>
    ///     Gets or sets the element's title (<c>/T</c>); <see langword="null"/> removes it.
    /// </summary>
    public string? Title
    {
        get => (_dictionary.Get("T") as PdfString)?.ToText();
        set => SetText("T", value);
    }

    /// <summary>
    ///     Gets or sets the natural language of the element's content (<c>/Lang</c>), for example <c>en-US</c>;
    ///     <see langword="null"/> removes it.
    /// </summary>
    public string? Language
    {
        get => (_dictionary.Get("Lang") as PdfString)?.ToText();
        set => SetText("Lang", value);
    }

    /// <summary>
    ///     Gets or sets the alternate description of the element (<c>/Alt</c>), which stands in for content that has no
    ///     text, such as a figure; <see langword="null"/> removes it.
    /// </summary>
    public string? AlternateDescription
    {
        get => (_dictionary.Get("Alt") as PdfString)?.ToText();
        set => SetText("Alt", value);
    }

    /// <summary>
    ///     Gets or sets the replacement text of the element (<c>/ActualText</c>), the text the content stands for, for
    ///     example when its glyphs do not map to the characters; <see langword="null"/> removes it.
    /// </summary>
    public string? ActualText
    {
        get => (_dictionary.Get("ActualText") as PdfString)?.ToText();
        set => SetText("ActualText", value);
    }

    /// <summary>
    ///     Gets or sets the expansion of an abbreviation (<c>/E</c>); <see langword="null"/> removes it.
    /// </summary>
    public string? Expansion
    {
        get => (_dictionary.Get("E") as PdfString)?.ToText();
        set => SetText("E", value);
    }

    /// <summary>
    ///     Gets or sets the bounding box of the element's content on its page in default user space (the <c>/BBox</c>
    ///     layout attribute); <see langword="null"/> removes it.
    /// </summary>
    public PdfRectangle? BoundingBox
    {
        get => _boundingBox;
        set
        {
            SetOrRemove(LayoutOwner, "BBox", value?.ToPdfArray());
            _boundingBox = value;
        }
    }

    /// <summary>
    ///     Gets or sets how the element is placed (the <c>/Placement</c> layout attribute); <see langword="null"/>
    ///     removes it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not defined.</exception>
    public PdfStructurePlacement? Placement
    {
        get => _placement;
        set
        {
            SetOrRemove(LayoutOwner, "Placement", value is { } placement ? new PdfName(Checked(placement).ToString()) : null);
            _placement = value;
        }
    }

    /// <summary>
    ///     Gets or sets the cells a header cell labels (the <c>/Scope</c> table attribute); <see langword="null"/>
    ///     removes it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not defined.</exception>
    public PdfStructureTableScope? TableScope
    {
        get => _tableScope;
        set
        {
            SetOrRemove(TableOwner, "Scope", value is { } scope ? new PdfName(Checked(scope).ToString()) : null);
            _tableScope = value;
        }
    }

    /// <summary>
    ///     Gets or sets the summary of a table (the <c>/Summary</c> table attribute); <see langword="null"/> removes it.
    /// </summary>
    public string? TableSummary
    {
        get => _tableSummary;
        set
        {
            SetOrRemove(TableOwner, "Summary", value is null ? null : PdfString.FromText(value));
            _tableSummary = value;
        }
    }

    /// <summary>
    ///     Gets or sets how the items of a list are numbered (the <c>/ListNumbering</c> list attribute);
    ///     <see langword="null"/> removes it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not defined.</exception>
    public PdfStructureListNumbering? ListNumbering
    {
        get => _listNumbering;
        set
        {
            SetOrRemove(ListOwner, "ListNumbering", value is { } numbering ? new PdfName(Checked(numbering).ToString()) : null);
            _listNumbering = value;
        }
    }
    /// <summary>
    ///     Gets or sets the element's identifier (<c>/ID</c>), unique in the document and registered in the ID tree
    ///     written when the document is saved; <see langword="null"/> removes it.
    /// </summary>
    /// <remarks>
    ///     Table header cells need identifiers that <see cref="SetTableHeaders"/> can refer to.
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown on set when another element already has the identifier.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown on set when the document already has an ID tree that was not written by this builder (an existing tree
    ///     is not merged).
    /// </exception>
    public string? Id
    {
        get => _id;
        set
        {
            _builder.RegisterId(this, _id, value);
            _id = value;
        }
    }

    /// <summary>
    ///     Begins a child element of a standard type, as the next kid of this element.
    /// </summary>
    /// <param name="type">The standard structure type.</param>
    /// <returns>The new, open element.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="type"/> is not defined.</exception>
    /// <exception cref="InvalidOperationException">Thrown when this element has ended.</exception>
    public PdfStructureElementBuilder BeginChild(PdfStandardStructureType type) => _builder.BeginElement(type, this);

    /// <summary>
    ///     Begins a child element of a type of your own, as the next kid of this element.
    /// </summary>
    /// <param name="customType">The type name; must not be a standard type.</param>
    /// <param name="mapsTo">The standard type the role map maps <paramref name="customType"/> to.</param>
    /// <returns>The new, open element.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="customType"/> is null, empty, or a standard type name.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when this element has ended, or the role map already maps the type to another standard type.
    /// </exception>
    public PdfStructureElementBuilder BeginChild(string customType, PdfStandardStructureType mapsTo) =>
        _builder.BeginElement(customType, mapsTo, this);

    /// <summary>
    ///     Ends the element: it gets no more kids. Does nothing when the element has already ended.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when a child element of this element is still open.</exception>
    public void End()
    {
        if (!IsOpen)
        {
            return;
        }

        if (_openChildren > 0)
        {
            throw new InvalidOperationException($"The {Type} element cannot end while {_openChildren} child element(s) are still open.");
        }

        IsOpen = false;
        Parent?.ChildEnded();
        _builder.ElementEnded();
    }

    /// <summary>
    ///     Ends the element, like <see cref="End"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when a child element of this element is still open.</exception>
    public void Dispose() => End();

    /// <summary>
    ///     Adds a class to the element (<c>/C</c>): a named set of attributes defined with
    ///     <see cref="PdfStructureBuilder.DefineClass"/>.
    /// </summary>
    /// <param name="className">The class name; must be defined and not already added.</param>
    /// <exception cref="ArgumentException">Thrown when the name is null, empty, or already added to this element.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the document's class map does not define the class.</exception>
    public void AddClass(string className)
    {
        ArgumentException.ThrowIfNullOrEmpty(className);
        var name = new PdfName(className);
        if (_classes.Contains(name))
        {
            throw new ArgumentException($"The element already has the class {name}.", nameof(className));
        }

        _builder.RequireClass(name);
        _classes.Add(name);
        _dictionary[ClassesKey] = _classes.Count == 1 ? name : new PdfArray(_classes);
    }

    /// <summary>
    ///     Sets an attribute of an attribute owner (an entry of the element's <c>/A</c> dictionary for the owner).
    /// </summary>
    /// <remarks>
    ///     One attribute dictionary is kept for each owner; the element's <c>/A</c> is that dictionary, or an array of
    ///     them when several owners are used. The typed properties such as <see cref="BoundingBox"/> call this with the
    ///     standard owners.
    /// </remarks>
    /// <param name="owner">The attribute owner, for example <c>Layout</c>, <c>Table</c>, <c>List</c>, or your own.</param>
    /// <param name="key">The attribute name; must not be <c>O</c>, which names the owner.</param>
    /// <param name="value">The value; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="key"/> is the owner entry.</exception>
    public void SetAttribute(PdfName owner, PdfName key, PdfObject value)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        if (key == OwnerKey)
        {
            throw new ArgumentException("The /O entry names the attribute owner; it cannot be set as an attribute.", nameof(key));
        }

        var attributes = _attributes.Find(item => item.Get(OwnerKey) is PdfName existing && existing == owner);
        if (attributes is null)
        {
            attributes = new PdfDictionary { [OwnerKey] = owner };
            _attributes.Add(attributes);
            _dictionary[AttributesKey] = _attributes.Count == 1 ? attributes : new PdfArray(_attributes);
        }

        attributes[key] = value;
    }

    /// <summary>
    ///     Sets the number of rows and columns a table cell spans (the <c>/RowSpan</c> and <c>/ColSpan</c> table
    ///     attributes); a span of 1, the default, is not written, and removes the value set earlier.
    /// </summary>
    /// <param name="rowSpan">The number of rows; at least 1.</param>
    /// <param name="colSpan">The number of columns; at least 1.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a span is less than 1.</exception>
    public void SetCellSpan(int rowSpan, int colSpan)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rowSpan, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(colSpan, 1);
        SetOrRemoveSpan(new PdfName("RowSpan"), rowSpan);
        SetOrRemoveSpan(new PdfName("ColSpan"), colSpan);
    }

    /// <summary>
    ///     Writes a span attribute, or removes it when the span is the default of 1.
    /// </summary>
    /// <param name="key">The attribute name.</param>
    /// <param name="span">The span.</param>
    private void SetOrRemoveSpan(PdfName key, int span)
    {
        if (span > 1)
        {
            SetAttribute(TableOwner, key, new PdfInteger(span));
        }
        else
        {
            RemoveAttribute(TableOwner, key);
        }
    }

    /// <summary>
    ///     Sets an attribute, or removes it when the value is null.
    /// </summary>
    /// <param name="owner">The attribute owner.</param>
    /// <param name="key">The attribute name.</param>
    /// <param name="value">The value, or null to remove the attribute.</param>
    private void SetOrRemove(PdfName owner, string key, PdfObject? value)
    {
        if (value is null)
        {
            RemoveAttribute(owner, new PdfName(key));
        }
        else
        {
            SetAttribute(owner, new PdfName(key), value);
        }
    }

    /// <summary>
    ///     Removes an attribute of an attribute owner, and the owner's dictionary when nothing but the owner is left.
    /// </summary>
    /// <param name="owner">The attribute owner.</param>
    /// <param name="key">The attribute name.</param>
    private void RemoveAttribute(PdfName owner, PdfName key)
    {
        var attributes = _attributes.Find(item => item.Get(OwnerKey) is PdfName existing && existing == owner);
        if (attributes is null || !attributes.Remove(key))
        {
            return;
        }

        if (attributes.Count > 1)
        {
            return;
        }

        // Only the owner entry is left: drop the dictionary, and with it /A when it was the last
        _attributes.Remove(attributes);
        switch (_attributes.Count)
        {
            case 0:
                _dictionary.Remove(AttributesKey);
                break;
            case 1:
                _dictionary[AttributesKey] = _attributes[0];
                break;
            default:
                _dictionary[AttributesKey] = new PdfArray(_attributes);
                break;
        }
    }

    /// <summary>
    ///     Sets the header cells that label a table cell (the <c>/Headers</c> table attribute).
    /// </summary>
    /// <param name="headerIds">The identifiers (<see cref="Id"/>) of the header cells; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when the list or an identifier is null.</exception>
    public void SetTableHeaders(IEnumerable<string> headerIds)
    {
        ArgumentNullException.ThrowIfNull(headerIds);
        var array = new PdfArray();
        foreach (var identifier in headerIds)
        {
            if (identifier is null)
            {
                throw new ArgumentNullException(nameof(headerIds), "An identifier is null.");
            }

            array.Add(PdfString.FromText(identifier));
        }

        SetAttribute(TableOwner, new PdfName("Headers"), array);
    }

    /// <summary>
    ///     Adds an annotation of a page to the element, so that assistive technology reaches it through the structure:
    ///     the element gets an object reference kid (<c>/OBJR</c>) and the annotation a <c>/StructParent</c> key that
    ///     leads back to the element through the parent tree.
    /// </summary>
    /// <remarks>
    ///     The annotation must be an indirect object of the page's <c>/Annots</c>; link annotations are created with
    ///     <see cref="PdfPage.AddLinkAnnotation(PdfRectangle, Uri, string?, IReadOnlyList{PdfQuadrilateral}?)"/>. A link
    ///     element normally holds the tagged link text as well as the annotation.
    /// </remarks>
    /// <param name="page">The page that holds the annotation; must not be null.</param>
    /// <param name="annotation">The reference to the annotation dictionary; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the reference does not lead to a dictionary, or the annotation is not in the page's
    ///     <c>/Annots</c> array.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the element has ended, the annotation already belongs to the structure, or the page is not a page
    ///     of the document.
    /// </exception>
    public void AddAnnotation(PdfPage page, PdfReference annotation)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(annotation);
        _builder.AddAnnotation(this, page, annotation);
    }

    /// <summary>
    ///     Adds an annotation read from a page to the element; see <see cref="AddAnnotation(PdfPage, PdfReference)"/>.
    /// </summary>
    /// <param name="page">The page that holds the annotation; must not be null.</param>
    /// <param name="annotation">The annotation, from <see cref="PdfPage.GetAnnotations()"/>; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the annotation is not an indirect object.</exception>
    /// <exception cref="InvalidOperationException">Thrown as described for <see cref="AddAnnotation(PdfPage, PdfReference)"/>.</exception>
    public void AddAnnotation(PdfPage page, PdfAnnotation annotation)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(annotation);
        var id = annotation.ObjectId ?? throw new ArgumentException("The annotation is not an indirect object.", nameof(annotation));
        AddAnnotation(page, new PdfReference(id));
    }

    /// <summary>
    ///     Adds a kid to the element.
    /// </summary>
    /// <param name="kid">An integer marked-content identifier, a marked-content or object reference dictionary, or an element reference.</param>
    /// <exception cref="InvalidOperationException">Thrown when the element has ended.</exception>
    internal void AddKid(PdfObject kid)
    {
        if (!IsOpen)
        {
            throw new InvalidOperationException($"The {Type} element has ended and cannot get more kids.");
        }

        if (_kids is null)
        {
            _kids = [];
            _dictionary[KidsKey] = _kids;
        }

        _kids.Add(kid);
    }

    /// <summary>
    ///     Records that a child element was begun.
    /// </summary>
    internal void ChildBegun() => _openChildren++;

    /// <summary>
    ///     Records that a child element ended.
    /// </summary>
    private void ChildEnded() => _openChildren--;

    /// <summary>
    ///     Sets or removes a text string entry.
    /// </summary>
    /// <param name="key">The entry name.</param>
    /// <param name="value">The text, or null to remove the entry.</param>
    private void SetText(string key, string? value)
    {
        if (value is null)
        {
            _dictionary.Remove(key);
        }
        else
        {
            _dictionary[key] = PdfString.FromText(value);
        }
    }

    /// <summary>
    ///     Checks that an enumeration value is defined.
    /// </summary>
    /// <typeparam name="T">The enumeration type.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not defined.</exception>
    private static T Checked<T>(T value)
        where T : struct, Enum =>
        Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The value is not defined.");
}
