using System.Xml.Linq;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The custom XMP property members of <see cref="PdfDocument"/>: reading, writing, and removing named text
///     properties in a namespace the caller chooses.
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     Finds one custom XMP property of the document as text.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Looks in the document's XMP metadata (see <see cref="GetXmpMetadataDocument"/>) for the property
    ///         <paramref name="name"/> in the namespace <paramref name="namespaceUri"/>, in every
    ///         <c>rdf:Description</c>, as an attribute or as a child element. The text of a simple element is returned
    ///         exactly as stored; for an <c>rdf:Alt</c>, <c>rdf:Seq</c>, or <c>rdf:Bag</c> element the text of the
    ///         <c>x-default</c> item (else the first item) is returned, which reads packets other tools wrote. The first
    ///         occurrence wins. Any namespace may be read, those of the standard schemas included.
    ///     </para>
    ///     <para>
    ///         Reading never throws for the content of the document: missing metadata, metadata that cannot be decoded
    ///         or parsed (the reason is in <see cref="GetXmpInfo"/>), and a property that is absent or holds a
    ///         structure give <see langword="null"/>. Each call reads afresh and never changes the document.
    ///     </para>
    /// </remarks>
    /// <param name="namespaceUri">The namespace name of the property; must not be null or empty.</param>
    /// <param name="name">The local name of the property; must not be null or empty.</param>
    /// <returns>The text, or <see langword="null"/> when the document has no such property.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="namespaceUri"/> or <paramref name="name"/> is null or empty.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public string? FindXmpProperty(string namespaceUri, string name)
    {
        XmpPropertyEditor.ValidateLookup(namespaceUri, name);
        ThrowIfDisposed();
        return TryGetXmpPropertyDocument() is { } xmp ? XmpPropertyEditor.Find(xmp, namespaceUri, name) : null;
    }

    /// <summary>
    ///     Gets every custom XMP property of one namespace as text.
    /// </summary>
    /// <remarks>
    ///     The properties are found and read as <see cref="FindXmpProperty(string, string)"/> does, in the order of the
    ///     packet (attributes before child elements within a description), the first occurrence of a name winning; a
    ///     property that holds a structure is left out. The result is a snapshot. It is empty, never null, when the
    ///     document has no metadata, the metadata cannot be read, or no property of the namespace exists.
    /// </remarks>
    /// <param name="namespaceUri">The namespace name; must not be null or empty.</param>
    /// <returns>The local names and their text.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="namespaceUri"/> is null or empty.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public IReadOnlyDictionary<string, string> GetXmpProperties(string namespaceUri)
    {
        ArgumentException.ThrowIfNullOrEmpty(namespaceUri);
        ThrowIfDisposed();
        return TryGetXmpPropertyDocument() is { } xmp
            ? XmpPropertyEditor.ReadAll(xmp, namespaceUri)
            : new Dictionary<string, string>();
    }

    /// <summary>
    ///     Sets, or removes, one custom XMP property of the document as simple text, and keeps its PDF/A extension
    ///     schema description in step.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Reads the document's XMP metadata (a new packet when there is none), replaces every occurrence of the
    ///         property <paramref name="name"/> of the namespace <paramref name="namespaceUri"/> by one simple text
    ///         element, and writes the packet back as <see cref="SetXmpMetadata(XDocument)"/> does, only when it changed:
    ///         setting an equal value again adds nothing, and an incremental save then appends no new metadata stream.
    ///         If the packet already binds the namespace to a prefix, on any description or on an element around it,
    ///         that prefix is used and <paramref name="prefix"/> is ignored, and a new property goes to the
    ///         description that has the binding; otherwise <paramref name="prefix"/> is bound on the first
    ///         description, and is refused when the packet binds it to another namespace anywhere. A property that
    ///         already sits on a later description is replaced there, in place.
    ///     </para>
    ///     <para>
    ///         The property is also declared in a PDF/A extension schema description (value type <c>Text</c>, category
    ///         <c>external</c>), in the same <c>pdfaExtension:schemas</c> bag that describes the PDF/UA identification,
    ///         whether or not the document is a PDF/A document, so the declaration travels with the property: PDF/A-1,
    ///         PDF/A-2, and PDF/A-3 require every XMP property outside the schemas PDF/A defines to be described, and
    ///         <see cref="EnablePdfA(PdfAConformance)"/> and the PDF/A checker (<see cref="PdfAChecker"/>) work with
    ///         the result in either order. <paramref name="description"/> is the required description of the property:
    ///         it is used when the property is declared for the first time and replaces an existing description when
    ///         given; without one a valid existing description is kept and <c>Custom property {name}</c> is generated for
    ///         a new one. A <see langword="null"/> <paramref name="value"/> removes the property from every description
    ///         and its declaration from the extension schema (and the schema description and list when they become
    ///         empty); removing a property that is absent changes nothing and creates no metadata.
    ///     </para>
    ///     <para>
    ///         Values are text only (a deliberate limit: callers format numbers and dates themselves); an empty string is
    ///         a valid value. The text must consist of characters XML can hold and must not contain a carriage return
    ///         (XML readers normalize it, so it could not be read back exactly). Custom entries of the document
    ///         information dictionary (<see cref="PdfDocumentInfo.SetCustomEntry(string, string?)"/>) are independent:
    ///         PDF/A-1 to PDF/A-3 do not require them to be repeated in XMP and PdfKit does not mirror them, PDF/A-4
    ///         forbids the dictionary, so XMP is the place for facts that machines read.
    ///     </para>
    ///     <para>
    ///         <see cref="SetXmpMetadata(string)"/> and <see cref="RemoveXmpMetadata"/> replace or drop the whole packet,
    ///         custom properties included: set the raw XMP first, then the properties. Write the properties before
    ///         signing the document (<c>DemaConsulting.PdfKit.Signing</c>): properties written before are covered by the
    ///         signature, while a write after it becomes a later revision the signature does not cover, which the
    ///         verifier classifies as a change that no signature permits. The document, as every
    ///         <see cref="PdfDocument"/>, is not thread-safe.
    ///     </para>
    /// </remarks>
    /// <example>
    ///     <code>
    ///         document.SetXmpProperty("https://example.com/ns/report/1.0/", "rep", "Digest", "sha256:9f2c…",
    ///             "The digest of the source text");
    ///         var digest = document.FindXmpProperty("https://example.com/ns/report/1.0/", "Digest");
    ///     </code>
    /// </example>
    /// <param name="namespaceUri">
    ///     The namespace name, an absolute URI without white space; must not be one PDF/A or PdfKit manages (the
    ///     standard schemas, RDF, XML, the XMP wrapper, PDF/UA identification).
    /// </param>
    /// <param name="prefix">
    ///     The namespace prefix, an XML name without a colon that does not start with <c>xml</c> and is not a prefix
    ///     that PDF/A or XMP reserves (such as <c>dc</c>, <c>xmp</c>, <c>pdf</c>, <c>pdfaid</c>, <c>pdfaExtension</c>).
    /// </param>
    /// <param name="name">The local name of the property, an XML name without a colon.</param>
    /// <param name="value">The text; <see langword="null"/> removes the property.</param>
    /// <param name="description">
    ///     The human-readable description for the extension schema declaration; <see langword="null"/> keeps an existing
    ///     valid one or generates one; must not be empty or white space when given.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="namespaceUri"/>, <paramref name="prefix"/>, or <paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when an argument breaks the rules above: an empty argument, a namespace that is not an absolute URI or
    ///     is managed, a prefix that is reserved or bound to another namespace in the packet, a name that is not an XML
    ///     name, a value or description with characters XML cannot hold or a carriage return, or an empty description.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no object number is left for a new stream.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the existing metadata cannot be read (it is never replaced silently) or the catalog cannot be loaded.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the metadata stream uses an unknown or image filter.</exception>
    public void SetXmpProperty(string namespaceUri, string prefix, string name, string? value, string? description = null)
    {
        XmpPropertyEditor.ValidateWrite(namespaceUri, prefix, name, value, description);
        ThrowIfDisposed();
        if (XmpPropertyEditor.Edit(GetXmpMetadataDocument(), namespaceUri, prefix, name, value, description) is { } updated)
        {
            SetXmpMetadata(updated);
        }
    }

    /// <summary>
    ///     Parses the document's XMP metadata for a read that must not throw.
    /// </summary>
    /// <returns>The packet, or null when there is none or it cannot be read.</returns>
    private XDocument? TryGetXmpPropertyDocument()
    {
        try
        {
            return GetXmpMetadataDocument();
        }
        catch (PdfException)
        {
            // Metadata that cannot be decoded or parsed has no readable properties
            return null;
        }
    }
}
