// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Diagnostics.CodeAnalysis;

namespace DemaConsulting.PdfKit.Samples;

/// <summary>
///     The samples of the custom document properties: a custom entry of the information dictionary and custom XMP
///     properties in two namespaces of the caller's choice, which PDF/A requires to be declared in an extension schema,
///     and a negative control without the declaration.
/// </summary>
/// <remarks>
///     The properties are set with <see cref="PdfDocument.SetXmpProperty"/> before PDF/A is enabled, so the samples also
///     show that the order does not matter; the unit tests cover the other order. The information entry is not copied
///     into the XMP metadata, because PDF/A-1 to PDF/A-3 do not require it.
/// </remarks>
internal static partial class SampleDocuments
{
    /// <summary>
    ///     The namespace of the first custom schema of the samples.
    /// </summary>
    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded", Justification = "The namespace name is a fixed identifier of the sample schema, never fetched.")]
    private const string DigestNamespace = "https://demaconsulting.com/ns/pdfkit-sample/digest/1.0/";

    /// <summary>
    ///     The namespace of the second custom schema of the samples.
    /// </summary>
    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded", Justification = "The namespace name is a fixed identifier of the sample schema, never fetched.")]
    private const string ReviewNamespace = "https://demaconsulting.com/ns/pdfkit-sample/review/1.0/";

    /// <summary>
    ///     The XMP packet of the negative control: one property of a private namespace and no extension schema.
    /// </summary>
    private const string UndeclaredPropertyPacket =
        "<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?>" +
        "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
        "<rdf:Description rdf:about=\"\" xmlns:digest=\"" + DigestNamespace + "\"><digest:ContentDigest>sha256:0</digest:ContentDigest></rdf:Description>" +
        "</rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>";

    /// <summary>
    ///     Creates an untagged PDF/A-3b sample with a custom Info entry and custom XMP properties in two namespaces, each
    ///     declared in an extension schema description.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA3Properties() =>
        BuildUntagged(PdfAConformance.A3b, false, true, "PdfKit PDF/A-3b custom properties sample", AddProperties);

    /// <summary>
    ///     Creates the PDF/A-2b sample with the custom properties, the document of <see cref="CreatePdfA3Properties"/>
    ///     without the attachment.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA2Properties() =>
        SamplePdfARetargeting.Apply(BuildUntagged(PdfAConformance.A3b, false, false, "PdfKit PDF/A-2b custom properties sample", AddProperties), 2, "B");

    /// <summary>
    ///     Creates the PDF/A-1b sample with the custom properties.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA1Properties() =>
        BuildPdfA1("B", "PdfKit PDF/A-1b custom properties sample", AddProperties, null, null);

    /// <summary>
    ///     Creates the negative control for the extension schema rule: a PDF/A-3b document whose XMP metadata has a
    ///     custom property in a namespace that no extension schema describes, which veraPDF must report as a property
    ///     that is not defined (ISO 19005-3, 6.6.2.3.1).
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA3UndeclaredProperty() =>
        BuildUntagged(PdfAConformance.A3b, false, true, "PdfKit PDF/A-3b negative control: undeclared property", document => document.SetXmpMetadata(UndeclaredPropertyPacket));

    /// <summary>
    ///     Adds the custom properties of the samples: an entry of the information dictionary and XMP properties in two
    ///     namespaces (the XMP properties carry their extension schema declaration).
    /// </summary>
    /// <param name="document">The document.</param>
    private static void AddProperties(PdfDocument document)
    {
        document.Info.SetCustomEntry("SourceId", "PDFKIT-SAMPLE-001");
        document.SetXmpProperty(DigestNamespace, "digest", "ContentDigest", "sha256:3b4c5d6e7f", "The digest of the text that the document was made from");
        document.SetXmpProperty(DigestNamespace, "digest", "DigestAlgorithm", "SHA-256", "The algorithm that made the content digest");
        document.SetXmpProperty(ReviewNamespace, "review", "Approver", "Jane & Partners <legal>", "The name of the person who approved the document");
    }
}
