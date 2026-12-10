using System.Diagnostics.CodeAnalysis;
using System.Xml.Linq;

namespace DemaConsulting.PdfKit.StructureWriting;

/// <summary>
///     Writes and reads the PDF/UA identification and the title of a document in its XMP metadata.
/// </summary>
/// <remarks>
///     <para>
///         PDF/UA-1 (ISO 14289-1) requires the XMP metadata to hold the identification
///         <c>pdfuaid:part</c> = 1 (namespace <c>http://www.aiim.org/pdfua/ns/id/</c>) and the document title
///         <c>dc:title</c>. <see cref="Write"/> adds both to the document's existing XMP metadata, or to a new packet when
///         there is none, and sets the title in the document information dictionary too, so that the two agree. Other
///         properties of existing metadata are kept.
///     </para>
///     <para>
///         The read members look for the same two properties, as an attribute or as an element of any description, and
///         are used by <see cref="PdfUaChecker"/>. Part of the PDF/UA helper unit; stateless and thread-safe.
///     </para>
/// </remarks>
internal static class PdfUaMetadata
{
    /// <summary>
    ///     The RDF namespace.
    /// </summary>
    [SuppressMessage("Security", "S5332:Using clear-text protocols is security-sensitive",
        Justification = "A fixed XML namespace name defined by its standard, compared as text and never fetched.")]
    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded",
        Justification = "A fixed XML namespace name defined by its standard, not a configurable location.")]
    private const string RdfUri = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";

    /// <summary>
    ///     The namespace of RdfUri.
    /// </summary>
    private static readonly XNamespace Rdf = RdfUri;

    /// <summary>
    ///     The name of the RDF <c>Description</c> element, which holds the properties of the XMP packet.
    /// </summary>
    private static readonly XName RdfDescription = Rdf + "Description";


    /// <summary>
    ///     The Dublin Core namespace.
    /// </summary>
    [SuppressMessage("Security", "S5332:Using clear-text protocols is security-sensitive",
        Justification = "A fixed XML namespace name defined by its standard, compared as text and never fetched.")]
    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded",
        Justification = "A fixed XML namespace name defined by its standard, not a configurable location.")]
    private const string DublinCoreUri = "http://purl.org/dc/elements/1.1/";

    /// <summary>
    ///     The namespace of DublinCoreUri.
    /// </summary>
    private static readonly XNamespace DublinCore = DublinCoreUri;

    /// <summary>
    ///     The PDF/UA identification namespace.
    /// </summary>
    [SuppressMessage("Security", "S5332:Using clear-text protocols is security-sensitive",
        Justification = "A fixed XML namespace name defined by its standard, compared as text and never fetched.")]
    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded",
        Justification = "A fixed XML namespace name defined by its standard, not a configurable location.")]
    private const string PdfUaIdUri = "http://www.aiim.org/pdfua/ns/id/";

    /// <summary>
    ///     The namespace of PdfUaIdUri.
    /// </summary>
    private static readonly XNamespace PdfUaId = PdfUaIdUri;

    /// <summary>
    ///     The XMP wrapper namespace.
    /// </summary>
    private static readonly XNamespace XmpMeta = "adobe:ns:meta/";

    /// <summary>
    ///     Writes the PDF/UA identification and the title into the document's XMP metadata and information dictionary.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="title">The title.</param>
    /// <exception cref="PdfFormatException">Thrown when existing XMP metadata cannot be read.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal static void Write(PdfDocument document, string title)
    {
        var xmp = document.GetXmpMetadataDocument() ?? NewPacket();
        var rdf = xmp.Descendants(Rdf + "RDF").FirstOrDefault();
        if (rdf is null)
        {
            // Existing metadata without RDF: put the RDF in the wrapper, or make a new packet
            var wrapper = xmp.Root is { } root && root.Name == XmpMeta + "xmpmeta" ? root : null;
            if (wrapper is null)
            {
                xmp = NewPacket();
                wrapper = xmp.Root!;
            }

            rdf = new XElement(Rdf + "RDF");
            wrapper.Add(rdf);
        }

        var description = rdf.Elements(RdfDescription).FirstOrDefault();
        if (description is null)
        {
            description = new XElement(RdfDescription, new XAttribute(Rdf + "about", string.Empty));
            rdf.Add(description);
        }

        // Replace the identification and the title, however the earlier ones were written
        foreach (var node in rdf.Elements(RdfDescription).SelectMany(item => item.Elements(PdfUaId + "part").Concat(item.Elements(DublinCore + "title"))).ToList())
        {
            node.Remove();
        }

        foreach (var item in rdf.Elements(RdfDescription))
        {
            item.Attribute(PdfUaId + "part")?.Remove();
            item.Attribute(DublinCore + "title")?.Remove();
        }

        description.SetAttributeValue(XNamespace.Xmlns + "pdfuaid", PdfUaId.NamespaceName);
        description.SetAttributeValue(XNamespace.Xmlns + "dc", DublinCore.NamespaceName);
        description.Add(
            new XElement(PdfUaId + "part", "1"),
            new XElement(
                DublinCore + "title",
                new XElement(Rdf + "Alt", new XElement(Rdf + "li", new XAttribute(XNamespace.Xml + "lang", "x-default"), title))));
        document.SetXmpMetadata(xmp);
        document.Info.Title = title;
    }

    /// <summary>
    ///     Determines whether XMP metadata carries the PDF/UA identification.
    /// </summary>
    /// <param name="xmp">The metadata, or null.</param>
    /// <returns><see langword="true"/> when <c>pdfuaid:part</c> is present with the value 1 (PDF/UA-1).</returns>
    internal static bool HasIdentification(XDocument? xmp) =>
        xmp is not null && Values(xmp, PdfUaId + "part").Any(value => value == "1");

    /// <summary>
    ///     Determines whether XMP metadata carries a title.
    /// </summary>
    /// <param name="xmp">The metadata, or null.</param>
    /// <returns><see langword="true"/> when <c>dc:title</c> is present with text.</returns>
    internal static bool HasTitle(XDocument? xmp) =>
        xmp is not null && Values(xmp, DublinCore + "title").Any(value => value.Length > 0);

    /// <summary>
    ///     Gets the text values of a property, written as an attribute or an element of a description.
    /// </summary>
    /// <param name="xmp">The metadata.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The trimmed texts.</returns>
    private static IEnumerable<string> Values(XDocument xmp, XName name) =>
        xmp.Descendants(RdfDescription)
            .SelectMany(description => description.Attributes(name).Select(attribute => attribute.Value)
                .Concat(description.Elements(name).Select(element => element.Value)))
            .Select(value => value.Trim());

    /// <summary>
    ///     Creates an empty XMP packet with an RDF description.
    /// </summary>
    /// <returns>The packet.</returns>
    private static XDocument NewPacket() => new(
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
