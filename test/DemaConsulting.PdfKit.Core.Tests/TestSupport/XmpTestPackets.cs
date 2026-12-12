using System.Text;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Hand-written XMP packets and a one-page document builder for the tests of the typed XMP reading.
/// </summary>
/// <remarks>
///     The packets are written as XML text so that every property the reader must find is visible in the test, in the
///     two forms writers produce: properties as attributes of <c>rdf:Description</c>, and as child elements with
///     <c>rdf:Alt</c>, <c>rdf:Seq</c>, and <c>rdf:Bag</c> containers. Stateless and thread-safe.
/// </remarks>
internal static class XmpTestPackets
{
    /// <summary>
    ///     The namespace declarations every packet below uses, as attributes of <c>rdf:Description</c>.
    /// </summary>
    private const string Namespaces =
        "xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\" " +
        "xmlns:pdf=\"http://ns.adobe.com/pdf/1.3/\" xmlns:pdfaid=\"http://www.aiim.org/pdfa/ns/id/\" " +
        "xmlns:pdfuaid=\"http://www.aiim.org/pdfua/ns/id/\"";

    /// <summary>
    ///     A PDF/A-2b packet whose properties are attributes of the description.
    /// </summary>
    public static readonly string PdfA2bAttributes = Wrap(
        $"<rdf:Description rdf:about=\"\" {Namespaces} pdfaid:part=\"2\" pdfaid:conformance=\"B\" xmp:CreatorTool=\"Writer 9\" " +
        "xmp:CreateDate=\"2024-03-05T10:20:30+02:00\" xmp:ModifyDate=\"2024-03-06\" pdf:Producer=\"Engine 3\" pdf:Keywords=\"alpha; beta\" />");

    /// <summary>
    ///     A packet whose properties are child elements: language alternatives, a sequence, and bags.
    /// </summary>
    public static readonly string ElementForm = Wrap(
        $"<rdf:Description rdf:about=\"\" {Namespaces}>" +
        "<dc:title><rdf:Alt><rdf:li xml:lang=\"de\">Heading</rdf:li><rdf:li xml:lang=\"x-default\">Title</rdf:li></rdf:Alt></dc:title>" +
        "<dc:description><rdf:Alt><rdf:li xml:lang=\"fr\">Premier</rdf:li><rdf:li xml:lang=\"de\">Second</rdf:li></rdf:Alt></dc:description>" +
        "<dc:rights><rdf:Alt><rdf:li xml:lang=\"x-default\">(c) Example</rdf:li></rdf:Alt></dc:rights>" +
        "<dc:creator><rdf:Seq><rdf:li>Ada</rdf:li><rdf:li></rdf:li><rdf:li>Grace</rdf:li></rdf:Seq></dc:creator>" +
        "<dc:subject><rdf:Bag><rdf:li>pdf</rdf:li><rdf:li>xmp</rdf:li></rdf:Bag></dc:subject>" +
        "<dc:language><rdf:Bag><rdf:li>en-US</rdf:li></rdf:Bag></dc:language>" +
        "<dc:date><rdf:Seq><rdf:li>2023-12-31T23:59:59Z</rdf:li></rdf:Seq></dc:date>" +
        "<xmp:CreatorTool>Writer 9</xmp:CreatorTool><xmp:CreateDate>2024-03-05T10:20:30.5-05:00</xmp:CreateDate>" +
        "<pdf:Producer>Engine 3</pdf:Producer>" +
        "<pdfaid:part>3</pdfaid:part><pdfaid:conformance>U</pdfaid:conformance><pdfaid:rev>2012</pdfaid:rev><pdfaid:amd>1</pdfaid:amd>" +
        "</rdf:Description>");

    /// <summary>
    ///     A PDF/UA-1 packet written the way <c>PdfStructureBuilder</c> writes it (a nested description is not used).
    /// </summary>
    public static readonly string PdfUa1 = Wrap(
        $"<rdf:Description rdf:about=\"\" {Namespaces} pdfuaid:part=\"1\" pdfuaid:rev=\"2024\">" +
        "<dc:title><rdf:Alt><rdf:li xml:lang=\"x-default\">Accessible</rdf:li></rdf:Alt></dc:title></rdf:Description>");

    /// <summary>
    ///     Text that is not well-formed XML.
    /// </summary>
    public const string Malformed = "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF";

    /// <summary>
    ///     A packet with a document type definition, which the reader must refuse.
    /// </summary>
    public const string WithDtd =
        "<!DOCTYPE x [<!ENTITY e \"boom\">]><x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\"/></x:xmpmeta>";

    /// <summary>
    ///     Wraps description elements in the packet and RDF elements.
    /// </summary>
    /// <param name="descriptions">One or more <c>rdf:Description</c> elements in XML.</param>
    /// <returns>The packet.</returns>
    public static string Wrap(string descriptions) =>
        "<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?>" +
        "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
        descriptions +
        "</rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>";

    /// <summary>
    ///     Builds and opens a one-page document whose catalog names a metadata stream.
    /// </summary>
    /// <param name="metadata">The stream's bytes as stored.</param>
    /// <param name="streamEntries">The metadata stream's dictionary entries (for example a filter).</param>
    /// <param name="catalogEntries">Further catalog entries in PDF syntax (for example <c>/Lang (en-US)</c>).</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument Open(byte[] metadata, string streamEntries = "/Type /Metadata /Subtype /XML", string catalogEntries = "")
    {
        var builder = new PdfTestFileBuilder()
            .Object(1, $"<< /Type /Catalog /Pages 2 0 R /Metadata 4 0 R {catalogEntries} >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Stream(4, streamEntries, metadata);
        return PdfDocument.Open(builder.ClassicXref("/Root 1 0 R").Build());
    }

    /// <summary>
    ///     Builds and opens a one-page document whose catalog names a UTF-8 metadata stream.
    /// </summary>
    /// <param name="text">The XMP text.</param>
    /// <param name="catalogEntries">Further catalog entries in PDF syntax.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument Open(string text, string catalogEntries = "") =>
        Open(Encoding.UTF8.GetBytes(text), catalogEntries: catalogEntries);
}
