using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Structure;

/// <summary>
///     Reads the attributes of structure elements: their own attribute objects (<c>/A</c>), their attribute classes
///     (<c>/C</c>) expanded through the class map, and the standard attributes with their default values.
/// </summary>
/// <remarks>
///     <para>
///         <c>/A</c> is an attribute object (a dictionary, or a stream whose dictionary holds the attributes), or an
///         array of them in which an integer after an object is that object's revision number (ISO 32000-2
///         §14.7.6.1). <c>/C</c> is a class name, or an array of class names, each optionally followed by a revision
///         number; the structure tree root's <c>/ClassMap</c> maps each class to an attribute object or an array of
///         them.
///     </para>
///     <para>
///         Every own attribute object, class name, class attribute object, and <c>/Headers</c> identifier entry (once
///         per array object) costs one node of the read's budget; the attribute objects of a class are read once,
///         when the class is first used, shared by every element that names it (once however often it is named), and
///         their standard attributes indexed by (owner, key), so a hostile class map cannot multiply the work by the
///         number of elements or classes. Entries that are not attribute objects, class names, or revision numbers
///         are reported as <see cref="PdfStructureIssueKind.InvalidAttribute"/> and skipped.
///     </para>
///     <para>
///         Part of the <see cref="PdfStructureAttribute"/> unit; stateless (the state of a read is in the
///         <see cref="StructureTreeReader"/> it is given).
///     </para>
/// </remarks>
internal static class StructureAttributeReader
{
    /// <summary>
    ///     The default list numbering, <c>/None</c>.
    /// </summary>
    internal static readonly PdfName NoneName = new("None");

    /// <summary>
    ///     The default placement, <c>/Inline</c>.
    /// </summary>
    internal static readonly PdfName InlineName = new("Inline");

    /// <summary>
    ///     The owner entry of an attribute object.
    /// </summary>
    private static readonly PdfName OwnerKey = new("O");

    /// <summary>
    ///     The owner of attributes defined by a PDF 2.0 namespace.
    /// </summary>
    private static readonly PdfName NamespaceOwner = new("NSO");

    /// <summary>
    ///     The namespace entry of an <c>/NSO</c> attribute object.
    /// </summary>
    private static readonly PdfName NamespaceKey = new("NS");

    /// <summary>
    ///     The class entry of an element.
    /// </summary>
    private static readonly PdfName ClassKey = new("C");

    /// <summary>
    ///     The table attribute giving the rows a cell spans.
    /// </summary>
    private static readonly PdfName RowSpanKey = new("RowSpan");

    /// <summary>
    ///     The table attribute giving the columns a cell spans.
    /// </summary>
    private static readonly PdfName ColSpanKey = new("ColSpan");

    /// <summary>
    ///     The table attribute naming a cell's header cells.
    /// </summary>
    private static readonly PdfName HeadersKey = new("Headers");

    /// <summary>
    ///     The table attribute giving a header cell's scope.
    /// </summary>
    private static readonly PdfName ScopeKey = new("Scope");

    /// <summary>
    ///     The table attribute giving a table's summary.
    /// </summary>
    private static readonly PdfName SummaryKey = new("Summary");

    /// <summary>
    ///     The list attribute giving the numbering.
    /// </summary>
    private static readonly PdfName ListNumberingKey = new("ListNumbering");

    /// <summary>
    ///     The layout attribute giving the placement.
    /// </summary>
    private static readonly PdfName PlacementKey = new("Placement");

    /// <summary>
    ///     The layout attribute giving the bounding box.
    /// </summary>
    private static readonly PdfName BBoxKey = new("BBox");

    /// <summary>
    ///     The standard attributes read for every element with attributes, which classes index.
    /// </summary>
    internal static readonly HashSet<PdfName> StandardKeys =
        [RowSpanKey, ColSpanKey, HeadersKey, ScopeKey, SummaryKey, ListNumberingKey, PlacementKey, BBoxKey];

    /// <summary>
    ///     The valid values of a header cell's scope.
    /// </summary>
    private static readonly HashSet<PdfName> Scopes = [new("Row"), new("Column"), new("Both")];

    /// <summary>
    ///     Reads an element's own attribute objects, class names, and classes, and then its standard attributes.
    /// </summary>
    /// <param name="element">The element being read.</param>
    /// <param name="reader">The read, for resolution, the node budget, issues, and the class map.</param>
    /// <returns>
    ///     <see langword="false"/> when the node budget ran out (in the attribute objects, the class names, or the
    ///     <c>/Headers</c> identifiers), so the walk must end.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal static bool Read(PdfStructureElement element, StructureTreeReader reader)
    {
        // Own attribute objects
        if (element.Dictionary.Get(PdfName.A) is { } own &&
            !ReadObjects(reader.Resolve(own, element.ObjectId), null, element.OwnAttributes, reader, element.ObjectId, keepRevisions: true))
        {
            return false;
        }

        // Class names, each with the shared attributes of its class
        if (element.Dictionary.Get(ClassKey) is { } classes && !ReadClasses(element, reader.Resolve(classes, element.ObjectId), reader))
        {
            return false;
        }

        // The standard attributes, only when the element has any attributes at all
        if (element.OwnAttributes.Count > 0 || element.ClassList.Count > 0)
        {
            return ReadStandard(element, reader);
        }

        return true;
    }

    /// <summary>
    ///     Reads the attribute objects of a class from the class map.
    /// </summary>
    /// <param name="className">The class name.</param>
    /// <param name="value">The class map's value for the class, resolved.</param>
    /// <param name="reader">The read.</param>
    /// <returns>The class, or null when its value has no attribute object or the budget ran out first.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal static StructureClass? ReadClass(PdfName className, PdfObject? value, StructureTreeReader reader)
    {
        var attributes = new List<PdfStructureAttribute>();
        ReadObjects(value, className, attributes, reader, null, keepRevisions: false);
        return attributes.Count == 0 ? null : new StructureClass(className, attributes);
    }

    /// <summary>
    ///     Reads attribute objects: one object, or an array of objects each optionally followed by a revision number.
    /// </summary>
    /// <param name="value">The resolved <c>/A</c> or class map value.</param>
    /// <param name="className">The class the objects belong to, or null for own attributes.</param>
    /// <param name="target">The list the attributes are added to.</param>
    /// <param name="reader">The read.</param>
    /// <param name="elementId">The element's identifier, for issues.</param>
    /// <param name="keepRevisions">Whether revision numbers are kept (own attributes) or set to 0 (class attributes).</param>
    /// <returns><see langword="false"/> when the node budget ran out.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static bool ReadObjects(
        PdfObject? value,
        PdfName? className,
        List<PdfStructureAttribute> target,
        StructureTreeReader reader,
        PdfObjectId? elementId,
        bool keepRevisions)
    {
        // A single attribute object
        if (value is not PdfArray array)
        {
            return ReadSingleObject(value, className, target, reader, elementId);
        }

        return ReadObjectArray(array, className, target, reader, elementId, keepRevisions);
    }

    /// <summary>
    ///     Reads a value that is not an array: one attribute object, or an ignored entry that is reported unless it is
    ///     absent or null.
    /// </summary>
    /// <param name="value">The resolved <c>/A</c> or class map value.</param>
    /// <param name="className">The class the object belongs to, or null for own attributes.</param>
    /// <param name="target">The list the attribute is added to.</param>
    /// <param name="reader">The read.</param>
    /// <param name="elementId">The element's identifier, for issues.</param>
    /// <returns><see langword="false"/> when the node budget ran out.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static bool ReadSingleObject(
        PdfObject? value,
        PdfName? className,
        List<PdfStructureAttribute> target,
        StructureTreeReader reader,
        PdfObjectId? elementId)
    {
        if (AttributeDictionary(value) is { } single)
        {
            if (!reader.TryCharge())
            {
                return false;
            }

            target.Add(Create(single, 0, className, reader));
        }
        else if (value is not null and not PdfNull)
        {
            reader.Report(PdfStructureIssueKind.InvalidAttribute, elementId, "An attribute entry is not an attribute object; it is ignored.");
        }

        return true;
    }

    /// <summary>
    ///     Reads an array of attribute objects, each optionally followed by its revision number.
    /// </summary>
    /// <param name="array">The resolved <c>/A</c> or class map array.</param>
    /// <param name="className">The class the objects belong to, or null for own attributes.</param>
    /// <param name="target">The list the attributes are added to.</param>
    /// <param name="reader">The read.</param>
    /// <param name="elementId">The element's identifier, for issues.</param>
    /// <param name="keepRevisions">Whether revision numbers are kept (own attributes) or set to 0 (class attributes).</param>
    /// <returns><see langword="false"/> when the node budget ran out.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static bool ReadObjectArray(
        PdfArray array,
        PdfName? className,
        List<PdfStructureAttribute> target,
        StructureTreeReader reader,
        PdfObjectId? elementId,
        bool keepRevisions)
    {
        // Every entry costs a node, so classes sharing one huge array cannot multiply the work
        var index = 0;
        while (index < array.Count)
        {
            if (!reader.TryCharge())
            {
                return false;
            }

            var entry = reader.Resolve(array[index], elementId);
            if (AttributeDictionary(entry) is not { } dictionary)
            {
                reader.Report(PdfStructureIssueKind.InvalidAttribute, elementId, $"Attribute entry {index} is not an attribute object; it is ignored.");
                index++;
                continue;
            }

            // A revision number after the object belongs to it and is consumed with it
            index++;
            var revision = ReadRevision(array, ref index, reader, elementId, keepRevisions);
            target.Add(Create(dictionary, revision, className, reader));
        }

        return true;
    }

    /// <summary>
    ///     Reads the revision number that may follow an attribute object in an array, consuming it when present.
    /// </summary>
    /// <param name="array">The array of attribute objects.</param>
    /// <param name="index">The index after the object; advanced past a revision number.</param>
    /// <param name="reader">The read.</param>
    /// <param name="elementId">The element's identifier, for issues.</param>
    /// <param name="keepRevisions">Whether revision numbers are kept (own attributes) or set to 0 (class attributes).</param>
    /// <returns>The revision number, or 0 when there is none or revisions are not kept.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static int ReadRevision(PdfArray array, ref int index, StructureTreeReader reader, PdfObjectId? elementId, bool keepRevisions)
    {
        if (index < array.Count && reader.Resolve(array[index], elementId) is PdfInteger { Value: >= 0 and <= int.MaxValue } number)
        {
            index++;
            return keepRevisions ? (int)number.Value : 0;
        }

        return 0;
    }

    /// <summary>
    ///     Reads an element's class names (<c>/C</c>) and attaches the classes the class map defines.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="value">The resolved <c>/C</c> value.</param>
    /// <param name="reader">The read.</param>
    /// <returns><see langword="false"/> when the node budget ran out.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static bool ReadClasses(PdfStructureElement element, PdfObject? value, StructureTreeReader reader)
    {
        var names = new List<PdfName>();
        HashSet<StructureClass>? added = null;
        IReadOnlyList<PdfObject> entries = value switch
        {
            PdfArray array => array,
            null => [],
            _ => [value],
        };
        foreach (var entry in entries)
        {
            // Every entry costs a node, whatever it is
            if (!reader.TryCharge())
            {
                element.Classes = names.AsReadOnly();
                return false;
            }

            switch (reader.Resolve(entry, element.ObjectId))
            {
                case PdfName name:
                    // A class named again adds nothing: its attribute objects are listed once
                    names.Add(name);
                    if (reader.GetClass(name) is { } @class && (added ??= new HashSet<StructureClass>(ReferenceEqualityComparer.Instance)).Add(@class))
                    {
                        element.ClassList.Add(@class);
                    }

                    break;

                case PdfInteger:
                    // A revision number of the class before it
                    break;

                case null:
                    break;

                default:
                    reader.Report(PdfStructureIssueKind.InvalidAttribute, element.ObjectId, "A class entry is not a class name; it is ignored.");
                    break;
            }
        }

        element.Classes = names.AsReadOnly();
        return true;
    }

    /// <summary>
    ///     Reads the standard table, list, and layout attributes of an element, using their defaults for absent and
    ///     malformed values and reporting malformed ones once for the element.
    /// </summary>
    /// <remarks>
    ///     Every <c>/Headers</c> identifier entry costs a node (once per array object, see
    ///     <see cref="StructureTreeReader.ReadHeaders"/>); the other standard attributes are single values and cost
    ///     nothing. When the budget runs out inside <c>/Headers</c>, the identifiers read so far are kept and the other
    ///     attributes are still read, so the element is consistent, but the walk must end.
    /// </remarks>
    /// <param name="element">The element.</param>
    /// <param name="reader">The read.</param>
    /// <returns><see langword="false"/> when the node budget ran out while reading <c>/Headers</c>.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static bool ReadStandard(PdfStructureElement element, StructureTreeReader reader)
    {
        var invalid = new List<string>();
        var complete = true;
        element.RowSpan = ReadSpan(element, RowSpanKey, invalid);
        element.ColSpan = ReadSpan(element, ColSpanKey, invalid);

        // Header cell identifiers: an array of byte strings, each entry charged to the node budget
        switch (element.GetAttribute(PdfStructureElement.TableOwner, HeadersKey))
        {
            case null:
                break;

            case PdfArray headers:
                var (ids, malformed, cut) = reader.ReadHeaders(headers);
                element.TableHeaders = ids;
                complete = !cut;
                if (malformed)
                {
                    invalid.Add("Headers");
                }

                break;

            default:
                invalid.Add("Headers");
                break;
        }

        // Scope and summary
        switch (element.GetAttribute(PdfStructureElement.TableOwner, ScopeKey))
        {
            case null:
                break;

            case PdfName scope when Scopes.Contains(scope):
                element.TableScope = scope;
                break;

            default:
                invalid.Add("Scope");
                break;
        }

        switch (element.GetAttribute(PdfStructureElement.TableOwner, SummaryKey))
        {
            case null:
                break;

            case PdfString summary:
                element.TableSummary = reader.Text(summary);
                break;

            default:
                invalid.Add("Summary");
                break;
        }

        // List numbering and layout placement: any name, defaults otherwise
        element.ListNumbering = ReadName(element, PdfStructureElement.ListOwner, ListNumberingKey, NoneName, invalid);
        element.Placement = ReadName(element, PdfStructureElement.LayoutOwner, PlacementKey, InlineName, invalid);

        // Bounding box: four numbers
        if (element.GetAttribute(PdfStructureElement.LayoutOwner, BBoxKey) is { } box)
        {
            if (PdfRectangle.TryRead(box, reader.Resolver, out var rectangle))
            {
                element.BoundingBox = rectangle;
            }
            else
            {
                invalid.Add("BBox");
            }
        }

        // One issue for the element, naming every malformed attribute
        if (invalid.Count > 0)
        {
            reader.Report(
                PdfStructureIssueKind.InvalidAttribute,
                element.ObjectId,
                $"Malformed standard attributes ({string.Join(", ", invalid.Distinct(StringComparer.Ordinal))}) of {element.Type}; their defaults are used.");
        }

        return complete;
    }

    /// <summary>
    ///     Reads a table span attribute.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="key">The attribute name.</param>
    /// <param name="invalid">The names of malformed attributes, added to when this one is.</param>
    /// <returns>The span, or 1 when absent or not an integer of at least 1.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static int ReadSpan(PdfStructureElement element, PdfName key, List<string> invalid)
    {
        switch (element.GetAttribute(PdfStructureElement.TableOwner, key))
        {
            case null:
                return 1;

            case PdfInteger { Value: >= 1 and <= int.MaxValue } span:
                return (int)span.Value;

            default:
                invalid.Add(key.Value);
                return 1;
        }
    }

    /// <summary>
    ///     Reads a name-valued standard attribute.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="owner">The owner.</param>
    /// <param name="key">The attribute name.</param>
    /// <param name="fallback">The default value.</param>
    /// <param name="invalid">The names of malformed attributes, added to when this one is.</param>
    /// <returns>The name, or the default when absent or not a name.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static PdfName ReadName(PdfStructureElement element, PdfName owner, PdfName key, PdfName fallback, List<string> invalid)
    {
        switch (element.GetAttribute(owner, key))
        {
            case null:
                return fallback;

            case PdfName name:
                return name;

            default:
                invalid.Add(key.Value);
                return fallback;
        }
    }

    /// <summary>
    ///     Gets the dictionary of an attribute object.
    /// </summary>
    /// <param name="value">The resolved object.</param>
    /// <returns>The dictionary, the stream's dictionary, or null when the object is neither.</returns>
    private static PdfDictionary? AttributeDictionary(PdfObject? value) => value switch
    {
        PdfDictionary dictionary => dictionary,
        PdfStream stream => stream.Dictionary,
        _ => null,
    };

    /// <summary>
    ///     Creates an attribute from its dictionary.
    /// </summary>
    /// <param name="dictionary">The attribute dictionary.</param>
    /// <param name="revision">The revision number.</param>
    /// <param name="className">The class, or null.</param>
    /// <param name="reader">The read.</param>
    /// <returns>The attribute.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static PdfStructureAttribute Create(PdfDictionary dictionary, int revision, PdfName? className, StructureTreeReader reader)
    {
        var owner = NameTreeReader.TryResolve(dictionary.Get(OwnerKey), reader.Resolver) as PdfName;
        var ns = owner == NamespaceOwner ? reader.NamespaceOf(dictionary.Get(NamespaceKey)) : null;
        return new PdfStructureAttribute(dictionary, owner, ns, revision, className, reader.Resolver);
    }
}

/// <summary>
///     An attribute class of the class map: its attribute objects, shared by every element that names the class, and
///     an index of the first attribute object of each owner that defines each standard attribute.
/// </summary>
/// <remarks>
///     Part of the <see cref="PdfStructureAttribute"/> unit. The index is built once when the class is first used, by
///     looking up each standard attribute (<see cref="StructureAttributeReader.StandardKeys"/>) in each attribute
///     object, so it costs a fixed amount per attribute object however many keys the objects have; reading the
///     standard attributes of every element naming the class then costs the same however many attribute objects the
///     class has. Other keys are found by scanning the attribute objects. Immutable once built.
/// </remarks>
internal sealed class StructureClass
{
    /// <summary>
    ///     The first attribute object of each (owner, standard key).
    /// </summary>
    private readonly Dictionary<(PdfName Owner, PdfName Key), PdfStructureAttribute> _index = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="StructureClass"/> class.
    /// </summary>
    /// <param name="name">The class name.</param>
    /// <param name="attributes">The class's attribute objects, in order.</param>
    internal StructureClass(PdfName name, List<PdfStructureAttribute> attributes)
    {
        Name = name;
        Attributes = attributes.AsReadOnly();
        foreach (var attribute in attributes)
        {
            if (attribute.Owner is not { } owner)
            {
                continue;
            }

            foreach (var key in StructureAttributeReader.StandardKeys.Where(attribute.Dictionary.ContainsKey))
            {
                _index.TryAdd((owner, key), attribute);
            }
        }
    }

    /// <summary>
    ///     Gets the class name.
    /// </summary>
    internal PdfName Name { get; }

    /// <summary>
    ///     Gets the class's attribute objects, in order.
    /// </summary>
    internal IReadOnlyList<PdfStructureAttribute> Attributes { get; }

    /// <summary>
    ///     Finds the first attribute object of an owner that defines a key.
    /// </summary>
    /// <param name="owner">The owner.</param>
    /// <param name="key">The key.</param>
    /// <returns>The attribute object, or null.</returns>
    internal PdfStructureAttribute? Find(PdfName owner, PdfName key)
    {
        if (StructureAttributeReader.StandardKeys.Contains(key))
        {
            return _index.GetValueOrDefault((owner, key));
        }

        foreach (var attribute in Attributes)
        {
            if (attribute.Owner == owner && attribute.Dictionary.ContainsKey(key))
            {
                return attribute;
            }
        }

        return null;
    }
}
