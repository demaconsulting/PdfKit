using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Xml.Linq;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Writes the PDF/A identification, the extension schemas, and the properties synchronized with the document
///     information dictionary into the XMP metadata of a document, finds the schemas a packet uses without a
///     description and the properties it uses without a declaration, and provides the packet helpers the custom
///     property editor shares.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="Write"/> adds <c>pdfaid:part</c> (3) and <c>pdfaid:conformance</c> to the document's existing XMP
///         metadata, or to a new packet when there is none. For every entry the information dictionary has (title,
///         author, subject, keywords, creator, producer, creation date, modification date, and trapping state) it replaces the matching
///         XMP property (<c>dc:title</c>, <c>dc:creator</c>, <c>dc:description</c>, <c>pdf:Keywords</c>,
///         <c>xmp:CreatorTool</c>, <c>pdf:Producer</c>, <c>xmp:CreateDate</c>, <c>xmp:ModifyDate</c>, <c>pdf:Trapped</c>), so that both agree
///         as PDF/A requires. When the packet uses the PDF/UA identification (<c>pdfuaid</c>), which is not one of the
///         schemas PDF/A defines, it adds the extension schema description PDF/A requires for it. Other properties of
///         existing metadata are kept (the custom properties of <see cref="PdfDocument.SetXmpProperty"/> and their extension
///         schema descriptions among them, which are merged into the same <c>pdfaExtension:schemas</c> bag), and the
///         metadata is written back only when it changed. Custom entries of the information dictionary have no XMP
///         counterpart and are not mirrored: PDF/A-1 to PDF/A-3 require only the standard entries to agree.
///     </para>
///     <para>
///         Part of the PDF/A output unit; stateless and thread-safe.
///     </para>
/// </remarks>
[SuppressMessage("Security", "S5332:Using clear-text protocols is security-sensitive",
    Justification = "Fixed XML namespace names defined by their standards, compared as text and never fetched.")]
[SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded",
    Justification = "Fixed XML namespace names defined by their standards, not configurable locations.")]
internal static class PdfAMetadata
{
    /// <summary>
    ///     The namespace names of the schemas PDF/A defines, which need no extension schema description.
    /// </summary>
    private static readonly HashSet<string> PredefinedNamespaces = new(StringComparer.Ordinal)
    {
        "http://purl.org/dc/elements/1.1/",
        "http://ns.adobe.com/xap/1.0/",
        "http://ns.adobe.com/pdf/1.3/",
        "http://ns.adobe.com/xap/1.0/mm/",
        "http://ns.adobe.com/xap/1.0/rights/",
        "http://ns.adobe.com/xap/1.0/bj/",
        "http://ns.adobe.com/xap/1.0/t/pg/",
        "http://ns.adobe.com/photoshop/1.0/",
        "http://ns.adobe.com/tiff/1.0/",
        "http://ns.adobe.com/exif/1.0/",
        "http://www.aiim.org/pdfa/ns/id/",
        "http://www.aiim.org/pdfa/ns/extension/",
        "http://www.aiim.org/pdfa/ns/schema#",
        "http://www.aiim.org/pdfa/ns/property#",
        "http://www.aiim.org/pdfa/ns/type#",
        "http://www.aiim.org/pdfa/ns/field#",
    };

    /// <summary>The RDF namespace.</summary>
    internal static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";

    /// <summary>The XMP wrapper namespace.</summary>
    internal static readonly XNamespace XmpMeta = "adobe:ns:meta/";

    /// <summary>The Dublin Core namespace.</summary>
    private static readonly XNamespace DublinCore = "http://purl.org/dc/elements/1.1/";

    /// <summary>The XMP Basic namespace.</summary>
    private static readonly XNamespace XmpBasic = "http://ns.adobe.com/xap/1.0/";

    /// <summary>The Adobe PDF namespace.</summary>
    private static readonly XNamespace AdobePdf = "http://ns.adobe.com/pdf/1.3/";

    /// <summary>The PDF/A identification namespace.</summary>
    private static readonly XNamespace PdfAId = "http://www.aiim.org/pdfa/ns/id/";

    /// <summary>The PDF/A extension namespace.</summary>
    internal static readonly XNamespace PdfAExtension = "http://www.aiim.org/pdfa/ns/extension/";

    /// <summary>The PDF/A schema description namespace.</summary>
    internal static readonly XNamespace PdfASchema = "http://www.aiim.org/pdfa/ns/schema#";

    /// <summary>The PDF/A property description namespace.</summary>
    internal static readonly XNamespace PdfAProperty = "http://www.aiim.org/pdfa/ns/property#";

    /// <summary>The PDF/UA identification namespace.</summary>
    internal static readonly XNamespace PdfUaId = "http://www.aiim.org/pdfua/ns/id/";

    /// <summary>The name of the RDF <c>Description</c> element.</summary>
    internal static readonly XName RdfDescription = Rdf + "Description";

    /// <summary>
    ///     The properties <see cref="Write"/> manages: the identification and every property synchronized with the
    ///     information dictionary. All are removed before the current values are added, so that a value that was cleared
    ///     in the information dictionary does not stay behind in the XMP metadata.
    /// </summary>
    private static readonly XName[] ManagedProperties =
    [
        PdfAId + "part",
        PdfAId + "conformance",
        DublinCore + "title",
        DublinCore + "creator",
        DublinCore + "description",
        AdobePdf + "Keywords",
        AdobePdf + "Producer",
        AdobePdf + "Trapped",
        XmpBasic + "CreatorTool",
        XmpBasic + "CreateDate",
        XmpBasic + "ModifyDate",
    ];

    /// <summary>
    ///     Writes the PDF/A identification and the properties synchronized with the information dictionary.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="conformance">The conformance level to identify.</param>
    /// <exception cref="PdfFormatException">Thrown when existing XMP metadata cannot be read.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal static void Write(PdfDocument document, PdfAConformance conformance)
    {
        var existing = document.GetXmpMetadataDocument();
        var xmp = existing ?? NewPacket();
        var original = existing is null ? null : new XDocument(existing);
        var rdf = GetOrAddRdf(ref xmp);
        var description = rdf.Elements(RdfDescription).FirstOrDefault() ?? AddDescription(rdf);

        // Replace what is written here, however the earlier values were written
        var properties = new List<XElement>
        {
            new(PdfAId + "part", "3"),
            new(PdfAId + "conformance", conformance.ToString()[^1..].ToUpperInvariant()),
        };
        properties.AddRange(InfoProperties(document.Info));
        RemoveProperties(rdf, ManagedProperties);
        DeclarePrefixes(description);

        // The extension schemas come before the properties, which are written last, so that a rewrite is stable
        AddExtensionSchemas(rdf, description);
        description.Add(properties);

        if (original is null || !XNode.DeepEquals(original, xmp))
        {
            document.SetXmpMetadata(xmp);
        }
    }

    /// <summary>
    ///     Finds the namespaces the properties of an XMP packet use that PDF/A does not predefine and the packet does
    ///     not describe in an extension schema.
    /// </summary>
    /// <param name="xmp">The metadata.</param>
    /// <returns>The distinct namespace names, in order of first use.</returns>
    internal static IReadOnlyList<string> FindNamespacesWithoutDescription(XDocument xmp)
    {
        var described = SchemaResources(xmp).Where(IsCompleteSchema)
            .Select(resource => FieldText(resource, PdfASchema + "namespaceURI")!).ToHashSet(StringComparer.Ordinal);
        var used = new List<string>();
        foreach (var description in xmp.Descendants(RdfDescription))
        {
            var names = description.Elements().Select(element => element.Name)
                .Concat(description.Attributes().Where(attribute => !attribute.IsNamespaceDeclaration).Select(attribute => attribute.Name));
            used.AddRange(names.Select(name => name.NamespaceName));
        }

        return used
            .Where(space => space.Length > 0 && space != Rdf.NamespaceName && space != XNamespace.Xml.NamespaceName)
            .Where(space => !PredefinedNamespaces.Contains(space) && !described.Contains(space))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    ///     Finds the properties a packet uses in a namespace that PDF/A does not predefine, whose extension schema
    ///     description is complete but does not declare the property.
    /// </summary>
    /// <remarks>
    ///     A namespace without a complete description is reported by <see cref="FindNamespacesWithoutDescription"/>
    ///     instead, and the individual properties of the predefined schemas are not checked. A property counts as used
    ///     when it is an element or an attribute of an <c>rdf:Description</c>.
    /// </remarks>
    /// <param name="xmp">The metadata.</param>
    /// <returns>The distinct properties (prefix as the packet binds it, namespace name, local name), in order of first use.</returns>
    internal static IReadOnlyList<(string Prefix, string Namespace, string Name)> FindUndeclaredProperties(XDocument xmp)
    {
        var declared = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var resource in SchemaResources(xmp).Where(IsCompleteSchema))
        {
            var space = FieldText(resource, PdfASchema + "namespaceURI")!;
            if (!declared.TryGetValue(space, out var names))
            {
                names = new HashSet<string>(StringComparer.Ordinal);
                declared[space] = names;
            }

            foreach (var entry in PropertyEntries(resource))
            {
                if (FieldText(entry, PdfAProperty + "name") is { Length: > 0 } name)
                {
                    names.Add(name);
                }
            }
        }

        var found = new List<(string Prefix, string Namespace, string Name)>();
        var seen = new HashSet<(string, string)>();
        foreach (var description in xmp.Descendants(RdfDescription))
        {
            var used = description.Attributes().Where(attribute => !attribute.IsNamespaceDeclaration)
                .Select(attribute => (attribute.Name, Prefix: description.GetPrefixOfNamespace(attribute.Name.Namespace)))
                .Concat(description.Elements().Select(element => (element.Name, Prefix: element.GetPrefixOfNamespace(element.Name.Namespace))));
            foreach (var (name, prefix) in used)
            {
                var space = name.NamespaceName;
                if (declared.TryGetValue(space, out var names) && !names.Contains(name.LocalName) && seen.Add((space, name.LocalName)))
                {
                    found.Add((prefix ?? string.Empty, space, name.LocalName));
                }
            }
        }

        return found;
    }

    /// <summary>
    ///     Gets the property entries of a schema description: the <c>rdf:li</c> items of the sequence (or bag) of its
    ///     <c>pdfaSchema:property</c> field.
    /// </summary>
    /// <param name="resource">The schema description resource.</param>
    /// <returns>The entries; empty when the description has none.</returns>
    internal static IEnumerable<XElement> PropertyEntries(XElement resource)
    {
        var holder = resource.Element(RdfDescription) ?? resource;
        var container = holder.Element(PdfASchema + "property")?.Elements().FirstOrDefault(child => child.Name == Rdf + "Seq" || child.Name == Rdf + "Bag");
        return container?.Elements(Rdf + "li") ?? [];
    }

    /// <summary>
    ///     Determines whether a namespace name is one PDF/A or PdfKit manages itself: a predefined schema, the
    ///     RDF, XML, and XMP wrapper namespaces, or the PDF/UA identification.
    /// </summary>
    /// <remarks>
    ///     The comparison is an ordinal comparison of an XML namespace name, which is an identifier and never fetched.
    /// </remarks>
    /// <param name="namespaceName">The namespace name.</param>
    /// <returns><see langword="true"/> when custom properties must not use the namespace.</returns>
    internal static bool IsManagedNamespace(string namespaceName) =>
        PredefinedNamespaces.Contains(namespaceName)
        || namespaceName == Rdf.NamespaceName
        || namespaceName == XNamespace.Xml.NamespaceName
        || namespaceName == XNamespace.Xmlns.NamespaceName
        || namespaceName == XmpMeta.NamespaceName
        || namespaceName == PdfUaId.NamespaceName;

    /// <summary>
    ///     Formats a date as an XMP date: ISO 8601 with a time zone offset, to the second.
    /// </summary>
    /// <param name="value">The date.</param>
    /// <returns>The text.</returns>
    internal static string FormatDate(DateTimeOffset value) =>
        value.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) + value.ToString("zzz", CultureInfo.InvariantCulture);

    /// <summary>
    ///     Builds the XMP properties for the entries the information dictionary has.
    /// </summary>
    /// <param name="info">The document information.</param>
    /// <returns>The elements, in the order they are written.</returns>
    private static List<XElement> InfoProperties(PdfDocumentInfo info)
    {
        // An entry the information dictionary has is written even when it is empty, so that the checker, which
        // compares every present entry, finds the property
        var list = new List<XElement>();
        if (info.Title is not null)
        {
            list.Add(LanguageAlternative(DublinCore + "title", info.Title));
        }

        if (info.Author is not null)
        {
            list.Add(new XElement(DublinCore + "creator", new XElement(Rdf + "Seq", new XElement(Rdf + "li", info.Author))));
        }

        if (info.Subject is not null)
        {
            list.Add(LanguageAlternative(DublinCore + "description", info.Subject));
        }

        AddText(list, AdobePdf + "Keywords", info.Keywords);
        AddText(list, AdobePdf + "Producer", info.Producer);
        AddText(list, XmpBasic + "CreatorTool", info.Creator);
        AddText(list, XmpBasic + "CreateDate", info.CreationDate is { } created ? FormatDate(created) : null);
        AddText(list, XmpBasic + "ModifyDate", info.ModificationDate is { } modified ? FormatDate(modified) : null);
        AddText(list, AdobePdf + "Trapped", info.Trapped?.ToString());
        return list;
    }

    /// <summary>
    ///     Adds a simple text property when it has a value.
    /// </summary>
    /// <param name="list">The list to add to.</param>
    /// <param name="name">The property name.</param>
    /// <param name="value">The text, or null to add nothing; an empty text adds an empty property.</param>
    private static void AddText(List<XElement> list, XName name, string? value)
    {
        if (value is not null)
        {
            list.Add(new XElement(name, value));
        }
    }

    /// <summary>
    ///     Determines whether a packet has a property written by <see cref="Write"/>, as an element or an attribute of a
    ///     description, whatever its value, empty included.
    /// </summary>
    /// <param name="xmp">The metadata.</param>
    /// <param name="property">The property as the checker names it: <c>dc:title</c>, <c>pdf:Keywords</c>, and so on.</param>
    /// <returns><see langword="true"/> when the property is present.</returns>
    internal static bool HasProperty(XDocument xmp, string property)
    {
        var name = property switch
        {
            "dc:title" => DublinCore + "title",
            "dc:creator" => DublinCore + "creator",
            "dc:description" => DublinCore + "description",
            "pdf:Keywords" => AdobePdf + "Keywords",
            "pdf:Producer" => AdobePdf + "Producer",
            "xmp:CreatorTool" => XmpBasic + "CreatorTool",
            "xmp:CreateDate" => XmpBasic + "CreateDate",
            "xmp:ModifyDate" => XmpBasic + "ModifyDate",
            _ => null,
        };
        return name is not null &&
            xmp.Descendants(RdfDescription).Any(description => description.Element(name) is not null || description.Attribute(name) is not null);
    }

    /// <summary>
    ///     Builds a language alternative property with the default language.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <param name="text">The text.</param>
    /// <returns>The element.</returns>
    private static XElement LanguageAlternative(XName name, string text) =>
        new(name, new XElement(Rdf + "Alt", new XElement(Rdf + "li", new XAttribute(XNamespace.Xml + "lang", "x-default"), text)));

    /// <summary>
    ///     Removes properties from every description, as elements and as attributes.
    /// </summary>
    /// <param name="rdf">The RDF element.</param>
    /// <param name="names">The property names.</param>
    private static void RemoveProperties(XElement rdf, IEnumerable<XName> names)
    {
        var list = names.ToList();
        foreach (var description in rdf.Elements(RdfDescription))
        {
            description.Elements().Where(element => list.Contains(element.Name)).ToList().ForEach(element => element.Remove());
            description.Attributes().Where(attribute => list.Contains(attribute.Name)).ToList().ForEach(attribute => attribute.Remove());
        }
    }

    /// <summary>
    ///     Declares the prefixes of the properties written on a description.
    /// </summary>
    /// <param name="description">The description.</param>
    private static void DeclarePrefixes(XElement description)
    {
        description.SetAttributeValue(XNamespace.Xmlns + "pdfaid", PdfAId.NamespaceName);
        description.SetAttributeValue(XNamespace.Xmlns + "dc", DublinCore.NamespaceName);
        description.SetAttributeValue(XNamespace.Xmlns + "pdf", AdobePdf.NamespaceName);
        description.SetAttributeValue(XNamespace.Xmlns + "xmp", XmpBasic.NamespaceName);
    }

    /// <summary>
    ///     Adds the extension schema description for the PDF/UA identification when the packet uses it and does not
    ///     describe it yet.
    /// </summary>
    /// <param name="rdf">The RDF element.</param>
    /// <param name="description">The description that receives the extension schemas.</param>
    private static void AddExtensionSchemas(XElement rdf, XElement description)
    {
        var uaUser = rdf.Elements(RdfDescription).FirstOrDefault(item =>
            item.Elements().Any(element => element.Name.Namespace == PdfUaId) || item.Attributes().Any(attribute => attribute.Name.Namespace == PdfUaId));
        if (uaUser is null)
        {
            return;
        }

        // The prefix the packet binds is the one the description has to declare, whatever the generator chose
        var prefix = uaUser.GetPrefixOfNamespace(PdfUaId);
        prefix = string.IsNullOrEmpty(prefix) ? "pdfuaid" : prefix;

        // A description that lacks the schema name, the prefix, or the part property is repaired, not trusted
        var resources = SchemaResources(rdf).Where(resource => FieldText(resource, PdfASchema + "namespaceURI") == PdfUaId.NamespaceName).ToList();
        if (resources.Any(resource => IsCompleteUaSchema(resource, prefix)))
        {
            return;
        }

        resources.ForEach(resource => resource.Remove());
        description.SetAttributeValue(XNamespace.Xmlns + "pdfaExtension", PdfAExtension.NamespaceName);
        description.SetAttributeValue(XNamespace.Xmlns + "pdfaSchema", PdfASchema.NamespaceName);
        description.SetAttributeValue(XNamespace.Xmlns + "pdfaProperty", PdfAProperty.NamespaceName);
        var bag = rdf.Descendants(PdfAExtension + "schemas").Select(element => element.Element(Rdf + "Bag")).FirstOrDefault(element => element is not null);
        if (bag is null)
        {
            bag = new XElement(Rdf + "Bag");
            description.Add(new XElement(PdfAExtension + "schemas", bag));
        }

        bag.Add(PdfUaSchema(prefix));
    }

    /// <summary>
    ///     Finds the schema descriptions of the extension schemas of a packet: the <c>rdf:li</c> resources of a
    ///     <c>pdfaExtension:schemas</c> bag that name a namespace.
    /// </summary>
    /// <param name="xmp">The packet or one of its elements.</param>
    /// <returns>The schema description resources.</returns>
    internal static IEnumerable<XElement> SchemaResources(XContainer xmp) =>
        xmp.Descendants(PdfAExtension + "schemas").Descendants(Rdf + "li")
            .Where(resource => FieldText(resource, PdfASchema + "namespaceURI") is not null);

    /// <summary>
    ///     Gets the text of a field of a schema description, written as an element or as an attribute, directly or in
    ///     a nested <c>rdf:Description</c>.
    /// </summary>
    /// <param name="resource">The schema description resource.</param>
    /// <param name="name">The field name.</param>
    /// <returns>The trimmed text, or null when the field is missing.</returns>
    internal static string? FieldText(XElement resource, XName name)
    {
        var holder = resource.Element(RdfDescription) ?? resource;
        return (holder.Element(name)?.Value ?? holder.Attribute(name)?.Value)?.Trim();
    }

    /// <summary>
    ///     Determines whether a schema description names the schema, a namespace, a prefix, and at least one property,
    ///     as PDF/A requires of every extension schema.
    /// </summary>
    /// <param name="resource">The schema description resource.</param>
    /// <returns><see langword="true"/> when the description is complete.</returns>
    internal static bool IsCompleteSchema(XElement resource)
    {
        var holder = resource.Element(RdfDescription) ?? resource;
        return !string.IsNullOrEmpty(FieldText(resource, PdfASchema + "schema"))
            && !string.IsNullOrEmpty(FieldText(resource, PdfASchema + "prefix"))
            && holder.Element(PdfASchema + "property") is not null;
    }

    /// <summary>
    ///     Determines whether a schema description of the PDF/UA identification is complete: it is a complete schema
    ///     description with the prefix the packet binds and the <c>part</c> property.
    /// </summary>
    /// <param name="resource">The schema description resource.</param>
    /// <param name="prefix">The prefix the packet binds to the PDF/UA namespace.</param>
    /// <returns><see langword="true"/> when the description is complete.</returns>
    private static bool IsCompleteUaSchema(XElement resource, string prefix) =>
        IsCompleteSchema(resource)
        && FieldText(resource, PdfASchema + "prefix") == prefix
        && resource.Descendants(PdfAProperty + "name").Any(element => element.Value.Trim() == "part");

    /// <summary>
    ///     Builds the extension schema description of the PDF/UA identification schema.
    /// </summary>
    /// <param name="prefix">The prefix the packet binds to the PDF/UA namespace.</param>
    /// <returns>The <c>rdf:li</c> element.</returns>
    private static XElement PdfUaSchema(string prefix) =>
        new(
            Rdf + "li",
            new XAttribute(Rdf + "parseType", "Resource"),
            new XElement(PdfASchema + "schema", "PDF/UA identification schema"),
            new XElement(PdfASchema + "namespaceURI", PdfUaId.NamespaceName),
            new XElement(PdfASchema + "prefix", prefix),
            new XElement(
                PdfASchema + "property",
                new XElement(
                    Rdf + "Seq",
                    new XElement(
                        Rdf + "li",
                        new XAttribute(Rdf + "parseType", "Resource"),
                        new XElement(PdfAProperty + "name", "part"),
                        new XElement(PdfAProperty + "valueType", "Integer"),
                        new XElement(PdfAProperty + "category", "internal"),
                        new XElement(PdfAProperty + "description", "Indicates, which part of ISO 14289 standard is followed")))));

    /// <summary>
    ///     Gets the RDF element of a packet, adding it to the wrapper, or to a new packet, when it is missing.
    /// </summary>
    /// <param name="xmp">The packet; replaced by a new packet when the wrapper cannot hold the RDF element.</param>
    /// <returns>The RDF element.</returns>
    internal static XElement GetOrAddRdf(ref XDocument xmp)
    {
        var rdf = xmp.Descendants(Rdf + "RDF").FirstOrDefault();
        if (rdf is not null)
        {
            return rdf;
        }

        var wrapper = xmp.Root is { } root && root.Name == XmpMeta + "xmpmeta" ? root : null;
        if (wrapper is null)
        {
            xmp = NewPacket();
            wrapper = xmp.Root!;
        }

        rdf = new XElement(Rdf + "RDF", new XAttribute(XNamespace.Xmlns + "rdf", Rdf.NamespaceName));
        wrapper.Add(rdf);
        return rdf;
    }

    /// <summary>
    ///     Adds an empty RDF description to an RDF element.
    /// </summary>
    /// <param name="rdf">The RDF element.</param>
    /// <returns>The description.</returns>
    internal static XElement AddDescription(XElement rdf)
    {
        var description = new XElement(RdfDescription, new XAttribute(Rdf + "about", string.Empty));
        rdf.Add(description);
        return description;
    }

    /// <summary>
    ///     Creates an empty XMP packet with an RDF description.
    /// </summary>
    /// <returns>The packet.</returns>
    internal static XDocument NewPacket() => new(
        new XProcessingInstruction("xpacket", "begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\""),
        new XElement(
            XmpMeta + "xmpmeta",
            new XAttribute(XNamespace.Xmlns + "x", XmpMeta.NamespaceName),
            new XElement(
                Rdf + "RDF",
                new XAttribute(XNamespace.Xmlns + "rdf", Rdf.NamespaceName),
                new XElement(RdfDescription, new XAttribute(Rdf + "about", string.Empty)))),
        new XProcessingInstruction("xpacket", "end=\"w\""));
}
