using System.Xml;
using System.Xml.Linq;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Reads, writes, and removes custom XMP properties in a caller-named namespace, and keeps the PDF/A extension
///     schema description of each written property in step.
/// </summary>
/// <remarks>
///     <para>
///         Every method works on a parsed packet the caller owns; nothing here touches a document. The read methods
///         never throw for the content of a packet. The write methods edit the packet in place and return it only when
///         it changed, so that a caller can skip rewriting an equal packet.
///     </para>
///     <para>
///         A namespace name is an identifier compared as ordinal text and never fetched; nothing here makes a security
///         decision from a name.
///     </para>
///     <para>
///         Part of the XMP properties unit; stateless and thread-safe.
///     </para>
/// </remarks>
internal static class XmpPropertyEditor
{
    /// <summary>
    ///     The prefixes that PdfKit or PDF/A fixes for other namespaces; a custom namespace must not take them.
    /// </summary>
    private static readonly HashSet<string> ReservedPrefixes = new(StringComparer.Ordinal)
    {
        "rdf",
        "x",
        "dc",
        "xmp",
        "pdf",
        "pdfaid",
        "pdfuaid",
        "pdfaExtension",
        "pdfaSchema",
        "pdfaProperty",
        "pdfaType",
        "pdfaField",
        "xmpMM",
        "xmpRights",
        "xmpBJ",
        "xmpTPg",
        "photoshop",
        "tiff",
        "exif",
    };

    /// <summary>The value type every written property is declared with.</summary>
    private const string TextValueType = "Text";

    /// <summary>The category every written property is declared with: the property is not defined by XMP itself.</summary>
    private const string ExternalCategory = "external";

    /// <summary>The <c>pdfaSchema:namespaceURI</c> field name.</summary>
    private static readonly XName SchemaNamespaceField = PdfAMetadata.PdfASchema + "namespaceURI";

    /// <summary>The <c>pdfaSchema:prefix</c> field name.</summary>
    private static readonly XName SchemaPrefixField = PdfAMetadata.PdfASchema + "prefix";

    /// <summary>The <c>pdfaSchema:property</c> field name.</summary>
    private static readonly XName SchemaPropertyField = PdfAMetadata.PdfASchema + "property";

    /// <summary>The <c>pdfaProperty:name</c> field name.</summary>
    private static readonly XName PropertyNameField = PdfAMetadata.PdfAProperty + "name";

    /// <summary>The <c>pdfaProperty:valueType</c> field name.</summary>
    private static readonly XName PropertyValueTypeField = PdfAMetadata.PdfAProperty + "valueType";

    /// <summary>The <c>pdfaProperty:category</c> field name.</summary>
    private static readonly XName PropertyCategoryField = PdfAMetadata.PdfAProperty + "category";

    /// <summary>The <c>pdfaProperty:description</c> field name.</summary>
    private static readonly XName PropertyDescriptionField = PdfAMetadata.PdfAProperty + "description";

    /// <summary>The <c>pdfaExtension:schemas</c> element name.</summary>
    private static readonly XName SchemasElement = PdfAMetadata.PdfAExtension + "schemas";

    /// <summary>
    ///     Checks the arguments of a lookup.
    /// </summary>
    /// <param name="namespaceUri">The namespace name.</param>
    /// <param name="name">The local name.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when an argument is empty.</exception>
    internal static void ValidateLookup(string namespaceUri, string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(namespaceUri);
        ArgumentException.ThrowIfNullOrEmpty(name);
    }

    /// <summary>
    ///     Checks the arguments of a write.
    /// </summary>
    /// <param name="namespaceUri">The namespace name.</param>
    /// <param name="prefix">The prefix.</param>
    /// <param name="name">The local name.</param>
    /// <param name="value">The text, or null.</param>
    /// <param name="description">The description, or null.</param>
    /// <exception cref="ArgumentNullException">Thrown when the namespace, prefix, or name is null.</exception>
    /// <exception cref="ArgumentException">Thrown when an argument is not acceptable (see the public method).</exception>
    internal static void ValidateWrite(string namespaceUri, string prefix, string name, string? value, string? description)
    {
        ArgumentException.ThrowIfNullOrEmpty(namespaceUri);
        ArgumentException.ThrowIfNullOrEmpty(prefix);
        ArgumentException.ThrowIfNullOrEmpty(name);

        if (namespaceUri.Any(character => char.IsWhiteSpace(character) || char.IsControl(character)) || !Uri.TryCreate(namespaceUri, UriKind.Absolute, out _))
        {
            throw new ArgumentException("The namespace must be an absolute URI without white space or control characters.", nameof(namespaceUri));
        }

        if (!IsXmlText(namespaceUri))
        {
            throw new ArgumentException("The namespace contains a character that XML cannot hold.", nameof(namespaceUri));
        }

        if (PdfAMetadata.IsManagedNamespace(namespaceUri))
        {
            throw new ArgumentException("The namespace is one that PDF/A or PdfKit manages; custom properties need a namespace of their own.", nameof(namespaceUri));
        }

        if (!IsNCName(prefix) || prefix.StartsWith("xml", StringComparison.OrdinalIgnoreCase) || ReservedPrefixes.Contains(prefix))
        {
            throw new ArgumentException("The prefix must be an XML name without a colon that does not start with 'xml' and is not a prefix that PDF/A or XMP reserves.", nameof(prefix));
        }

        if (!IsNCName(name))
        {
            throw new ArgumentException("The name must be an XML name without a colon.", nameof(name));
        }

        if (value is not null && (value.Contains('\r') || !IsXmlText(value)))
        {
            throw new ArgumentException("The value must consist of characters XML can hold and must not contain a carriage return, which XML readers normalize.", nameof(value));
        }

        if (description is not null && (string.IsNullOrWhiteSpace(description) || description.Contains('\r') || !IsXmlText(description)))
        {
            throw new ArgumentException("The description must not be empty or white space and must consist of characters XML can hold, without a carriage return.", nameof(description));
        }
    }

    /// <summary>
    ///     Gets the text of one property.
    /// </summary>
    /// <param name="xmp">The packet.</param>
    /// <param name="namespaceUri">The namespace name.</param>
    /// <param name="name">The local name.</param>
    /// <returns>The text, or null when the packet has no readable property of that name.</returns>
    internal static string? Find(XDocument xmp, string namespaceUri, string name) =>
        ReadAll(xmp, namespaceUri).GetValueOrDefault(name);

    /// <summary>
    ///     Gets the text of every property of a namespace.
    /// </summary>
    /// <remarks>
    ///     Reads at most <see cref="PdfXmpInfo.MaxDescriptions"/> descriptions. Each description contributes its
    ///     attributes, then its child elements, in document order; the first occurrence of a name wins. An element is
    ///     read as its text, or as the text of the <c>x-default</c> item (else the first item) of an
    ///     <c>rdf:Alt</c>, <c>rdf:Seq</c>, or <c>rdf:Bag</c>; any other structure gives no value. Values are not cut.
    /// </remarks>
    /// <param name="xmp">The packet.</param>
    /// <param name="namespaceUri">The namespace name.</param>
    /// <returns>The local names and texts, in order of first occurrence.</returns>
    internal static OrderedDictionary<string, string> ReadAll(XDocument xmp, string namespaceUri)
    {
        var result = new OrderedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var description in Descriptions(xmp).Take(PdfXmpInfo.MaxDescriptions))
        {
            foreach (var attribute in description.Attributes().Where(item => !item.IsNamespaceDeclaration && item.Name.NamespaceName == namespaceUri))
            {
                result.TryAdd(attribute.Name.LocalName, attribute.Value);
            }

            foreach (var element in description.Elements().Where(item => item.Name.NamespaceName == namespaceUri))
            {
                if (ReadElement(element) is { } text)
                {
                    result.TryAdd(element.Name.LocalName, text);
                }
            }
        }

        return result;
    }

    /// <summary>
    ///     Sets or removes one property in a packet.
    /// </summary>
    /// <param name="existing">The parsed packet, which this method may change, or null when the document has none.</param>
    /// <param name="namespaceUri">The namespace name.</param>
    /// <param name="prefix">The prefix to use when the packet does not bind the namespace yet.</param>
    /// <param name="name">The local name.</param>
    /// <param name="value">The text, or null to remove the property and its declaration.</param>
    /// <param name="description">The description for the declaration, or null for the existing one or a generated one.</param>
    /// <returns>The packet to store, or null when the packet would not change.</returns>
    /// <exception cref="ArgumentException">Thrown when the prefix is bound to another namespace.</exception>
    internal static XDocument? Edit(XDocument? existing, string namespaceUri, string prefix, string name, string? value, string? description) =>
        value is null
            ? Remove(existing, namespaceUri, name)
            : Set(existing, namespaceUri, prefix, name, value, description);

    /// <summary>
    ///     Sets a property and declares it.
    /// </summary>
    /// <param name="existing">The parsed packet, or null.</param>
    /// <param name="namespaceUri">The namespace name.</param>
    /// <param name="prefix">The requested prefix.</param>
    /// <param name="name">The local name.</param>
    /// <param name="value">The text.</param>
    /// <param name="description">The description for the declaration, or null.</param>
    /// <returns>The packet to store, or null when it did not change.</returns>
    private static XDocument? Set(XDocument? existing, string namespaceUri, string prefix, string name, string value, string? description)
    {
        var xmp = existing ?? PdfAMetadata.NewPacket();
        var original = existing is null ? null : new XDocument(existing);
        var rdf = PdfAMetadata.GetOrAddRdf(ref xmp);
        var host = rdf.Elements(PdfAMetadata.RdfDescription).FirstOrDefault() ?? PdfAMetadata.AddDescription(rdf);
        var usedPrefix = WriteValue(xmp, host, namespaceUri, prefix, name, value);
        Declare(rdf, host, namespaceUri, usedPrefix, name, description?.Trim());
        return original is not null && XNode.DeepEquals(original, xmp) ? null : xmp;
    }

    /// <summary>
    ///     Writes the value of a property as one simple text element and removes every other occurrence.
    /// </summary>
    /// <remarks>
    ///     The first plain element of the property that has a prefix keeps its place and gets the new text, so that
    ///     setting an equal value again changes nothing; otherwise the element is appended to the host description.
    /// </remarks>
    /// <param name="xmp">The packet.</param>
    /// <param name="host">The description that receives a new element.</param>
    /// <param name="namespaceUri">The namespace name.</param>
    /// <param name="prefix">The requested prefix.</param>
    /// <param name="name">The local name.</param>
    /// <param name="value">The text.</param>
    /// <returns>The prefix the packet binds to the namespace at the property.</returns>
    /// <exception cref="ArgumentException">Thrown when the prefix is bound to another namespace.</exception>
    private static string WriteValue(XDocument xmp, XElement host, string namespaceUri, string prefix, string name, string value)
    {
        var propertyName = XNamespace.Get(namespaceUri) + name;
        XElement? keep = null;
        foreach (var description in Descriptions(xmp).ToList())
        {
            description.Attributes(propertyName).ToList().ForEach(attribute => attribute.Remove());
            foreach (var element in description.Elements(propertyName).ToList())
            {
                if (keep is null && !element.HasAttributes && !string.IsNullOrEmpty(element.GetPrefixOfNamespace(propertyName.Namespace)))
                {
                    keep = element;
                }
                else
                {
                    element.Remove();
                }
            }
        }

        if (keep is not null)
        {
            keep.ReplaceNodes(value);
            return keep.GetPrefixOfNamespace(propertyName.Namespace)!;
        }

        // One prefix per namespace: the packet's own binding wins; a requested prefix must not change what it means
        var usedPrefix = host.GetPrefixOfNamespace(propertyName.Namespace);
        if (string.IsNullOrEmpty(usedPrefix))
        {
            if (host.GetNamespaceOfPrefix(prefix) is { } bound && bound != propertyName.Namespace)
            {
                throw new ArgumentException($"The prefix '{prefix}' is already bound to another namespace in the XMP metadata.", nameof(prefix));
            }

            host.SetAttributeValue(XNamespace.Xmlns + prefix, namespaceUri);
            usedPrefix = prefix;
        }

        host.Add(new XElement(propertyName, value));
        return usedPrefix;
    }

    /// <summary>
    ///     Removes a property and its declaration.
    /// </summary>
    /// <param name="existing">The parsed packet, or null.</param>
    /// <param name="namespaceUri">The namespace name.</param>
    /// <param name="name">The local name.</param>
    /// <returns>The packet to store, or null when nothing changed.</returns>
    private static XDocument? Remove(XDocument? existing, string namespaceUri, string name)
    {
        if (existing is null)
        {
            return null;
        }

        var original = new XDocument(existing);
        var propertyName = XNamespace.Get(namespaceUri) + name;
        foreach (var description in Descriptions(existing).ToList())
        {
            description.Attributes(propertyName).ToList().ForEach(attribute => attribute.Remove());
            description.Elements(propertyName).ToList().ForEach(element => element.Remove());
        }

        foreach (var resource in PdfAMetadata.SchemaResources(existing).Where(item => PdfAMetadata.FieldText(item, SchemaNamespaceField) == namespaceUri).ToList())
        {
            RemoveEntry(resource, name);
        }

        return XNode.DeepEquals(original, existing) ? null : existing;
    }

    /// <summary>
    ///     Removes the declaration of a property from a schema description, and the description and the schema list
    ///     when that leaves them empty.
    /// </summary>
    /// <param name="resource">The schema description resource.</param>
    /// <param name="name">The local name of the property.</param>
    private static void RemoveEntry(XElement resource, string name)
    {
        var entries = PdfAMetadata.PropertyEntries(resource).Where(entry => PdfAMetadata.FieldText(entry, PropertyNameField) == name).ToList();
        if (entries.Count == 0)
        {
            return;
        }

        entries.ForEach(entry => entry.Remove());
        if (PdfAMetadata.PropertyEntries(resource).Any())
        {
            return;
        }

        var bag = resource.Parent;
        resource.Remove();
        if (bag is { HasElements: false } && bag.Parent is { } schemas && schemas.Name == SchemasElement)
        {
            schemas.Remove();
        }
    }

    /// <summary>
    ///     Declares a property in the extension schema description of its namespace, creating or repairing the
    ///     description as needed.
    /// </summary>
    /// <param name="rdf">The RDF element.</param>
    /// <param name="host">The description that receives a new schema list.</param>
    /// <param name="namespaceUri">The namespace name.</param>
    /// <param name="prefix">The prefix the packet binds to the namespace.</param>
    /// <param name="name">The local name.</param>
    /// <param name="description">The description text, or null to keep a valid existing one.</param>
    private static void Declare(XElement rdf, XElement host, string namespaceUri, string prefix, string name, string? description)
    {
        var resources = PdfAMetadata.SchemaResources(rdf).Where(item => PdfAMetadata.FieldText(item, SchemaNamespaceField) == namespaceUri).ToList();
        var resource = resources.FirstOrDefault(PdfAMetadata.IsCompleteSchema);

        // A description without a schema name, prefix, or property list is repaired by replacing it
        resources.Where(item => item != resource).ToList().ForEach(item => item.Remove());
        if (resource is null)
        {
            var bag = GetOrAddSchemaBag(rdf, host);
            bag.Add(NewSchema(prefix, namespaceUri, NewEntry(name, description)));
            return;
        }

        if (PdfAMetadata.FieldText(resource, SchemaPrefixField) != prefix)
        {
            SetField(resource, SchemaPrefixField, prefix);
        }

        var holder = resource.Element(PdfAMetadata.RdfDescription) ?? resource;
        var container = holder.Element(SchemaPropertyField)!;
        var list = container.Elements().FirstOrDefault(child => child.Name == PdfAMetadata.Rdf + "Seq" || child.Name == PdfAMetadata.Rdf + "Bag");
        if (list is null)
        {
            list = new XElement(PdfAMetadata.Rdf + "Seq");
            container.Add(list);
        }

        var entry = list.Elements(PdfAMetadata.Rdf + "li").FirstOrDefault(item => PdfAMetadata.FieldText(item, PropertyNameField) == name);
        if (entry is null || !IsCompleteEntry(entry))
        {
            entry?.Remove();
            list.Add(NewEntry(name, description));
        }
        else if (description is not null)
        {
            SetField(entry, PropertyDescriptionField, description);
        }
    }

    /// <summary>
    ///     Gets the bag of the extension schema list of a packet, adding the list, and the prefixes PDF/A fixes for
    ///     it, when they are missing.
    /// </summary>
    /// <param name="rdf">The RDF element.</param>
    /// <param name="host">The description that receives a new list.</param>
    /// <returns>The <c>rdf:Bag</c> element.</returns>
    private static XElement GetOrAddSchemaBag(XElement rdf, XElement host)
    {
        var bag = rdf.Descendants(SchemasElement).Select(element => element.Element(PdfAMetadata.Rdf + "Bag")).FirstOrDefault(element => element is not null);
        XElement owner;
        if (bag is null)
        {
            bag = new XElement(PdfAMetadata.Rdf + "Bag");
            host.Add(new XElement(SchemasElement, bag));
            owner = host;
        }
        else
        {
            owner = bag.Ancestors(PdfAMetadata.RdfDescription).FirstOrDefault() ?? host;
        }

        DeclarePrefix(owner, "pdfaExtension", PdfAMetadata.PdfAExtension);
        DeclarePrefix(owner, "pdfaSchema", PdfAMetadata.PdfASchema);
        DeclarePrefix(owner, "pdfaProperty", PdfAMetadata.PdfAProperty);
        return bag;
    }

    /// <summary>
    ///     Declares a prefix on an element unless the namespace is bound there already.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="prefix">The prefix.</param>
    /// <param name="space">The namespace.</param>
    private static void DeclarePrefix(XElement element, string prefix, XNamespace space)
    {
        if (string.IsNullOrEmpty(element.GetPrefixOfNamespace(space)) && element.GetNamespaceOfPrefix(prefix) is null)
        {
            element.SetAttributeValue(XNamespace.Xmlns + prefix, space.NamespaceName);
        }
    }

    /// <summary>
    ///     Builds the extension schema description of a custom namespace.
    /// </summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="namespaceUri">The namespace name.</param>
    /// <param name="entry">The declaration of the first property.</param>
    /// <returns>The <c>rdf:li</c> element.</returns>
    private static XElement NewSchema(string prefix, string namespaceUri, XElement entry) =>
        new(
            PdfAMetadata.Rdf + "li",
            new XAttribute(PdfAMetadata.Rdf + "parseType", "Resource"),
            new XElement(PdfAMetadata.PdfASchema + "schema", $"Custom properties ({prefix})"),
            new XElement(SchemaNamespaceField, namespaceUri),
            new XElement(SchemaPrefixField, prefix),
            new XElement(SchemaPropertyField, new XElement(PdfAMetadata.Rdf + "Seq", entry)));

    /// <summary>
    ///     Builds the declaration of a text property.
    /// </summary>
    /// <param name="name">The local name.</param>
    /// <param name="description">The description text, or null for the generated one.</param>
    /// <returns>The <c>rdf:li</c> element.</returns>
    private static XElement NewEntry(string name, string? description) =>
        new(
            PdfAMetadata.Rdf + "li",
            new XAttribute(PdfAMetadata.Rdf + "parseType", "Resource"),
            new XElement(PropertyNameField, name),
            new XElement(PropertyValueTypeField, TextValueType),
            new XElement(PropertyCategoryField, ExternalCategory),
            new XElement(PropertyDescriptionField, description ?? $"Custom property {name}"));

    /// <summary>
    ///     Determines whether a property declaration is one a text property can keep: a text value type, a category
    ///     PDF/A allows, and a description.
    /// </summary>
    /// <param name="entry">The declaration.</param>
    /// <returns><see langword="true"/> when the declaration needs no repair.</returns>
    private static bool IsCompleteEntry(XElement entry) =>
        PdfAMetadata.FieldText(entry, PropertyValueTypeField) == TextValueType
        && PdfAMetadata.FieldText(entry, PropertyCategoryField) is "external" or "internal"
        && !string.IsNullOrEmpty(PdfAMetadata.FieldText(entry, PropertyDescriptionField));

    /// <summary>
    ///     Sets a field of a schema or property description as text, in the form the description already uses.
    /// </summary>
    /// <param name="resource">The description resource.</param>
    /// <param name="field">The field name.</param>
    /// <param name="text">The text.</param>
    private static void SetField(XElement resource, XName field, string text)
    {
        var holder = resource.Element(PdfAMetadata.RdfDescription) ?? resource;
        if (holder.Element(field) is { } element)
        {
            element.Value = text;
        }
        else if (holder.Attribute(field) is { } attribute)
        {
            attribute.Value = text;
        }
        else
        {
            holder.Add(new XElement(field, text));
        }
    }

    /// <summary>
    ///     Enumerates the <c>rdf:Description</c> elements below the <c>rdf:RDF</c> elements of a packet.
    /// </summary>
    /// <param name="xmp">The packet.</param>
    /// <returns>The descriptions, in document order.</returns>
    private static IEnumerable<XElement> Descriptions(XDocument xmp) =>
        xmp.Descendants(PdfAMetadata.Rdf + "RDF").SelectMany(rdf => rdf.Descendants(PdfAMetadata.RdfDescription));

    /// <summary>
    ///     Reads the text of a property element.
    /// </summary>
    /// <param name="element">The property element.</param>
    /// <returns>The text, or null when the element holds a structure that is not read.</returns>
    private static string? ReadElement(XElement element)
    {
        if (!element.HasElements)
        {
            return element.Value;
        }

        var container = element.Elements().FirstOrDefault(child =>
            child.Name == PdfAMetadata.Rdf + "Alt" || child.Name == PdfAMetadata.Rdf + "Seq" || child.Name == PdfAMetadata.Rdf + "Bag");
        var items = container?.Elements(PdfAMetadata.Rdf + "li").Where(item => !item.HasElements).ToList() ?? [];
        var preferred = items.FirstOrDefault(item => string.Equals(item.Attribute(XNamespace.Xml + "lang")?.Value, "x-default", StringComparison.OrdinalIgnoreCase));
        return (preferred ?? items.FirstOrDefault())?.Value;
    }

    /// <summary>
    ///     Determines whether a text is an XML name without a colon.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when the text is an NCName.</returns>
    private static bool IsNCName(string text)
    {
        try
        {
            XmlConvert.VerifyNCName(text);
            return true;
        }
        catch (XmlException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Determines whether every character of a text is one XML 1.0 can hold.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when the text has no character XML forbids (lone surrogates included).</returns>
    private static bool IsXmlText(string text)
    {
        try
        {
            XmlConvert.VerifyXmlChars(text);
            return true;
        }
        catch (XmlException)
        {
            return false;
        }
    }
}
