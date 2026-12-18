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
using System.Xml.Linq;

namespace DemaConsulting.PdfKit.Samples;

/// <summary>
///     Changes the PDF/A identification of a document that PdfKit wrote, so that the samples of the other parts can be
///     made with the public API.
/// </summary>
/// <remarks>
///     <see cref="PdfDocument.EnablePdfA"/> writes PDF/A-3 and rewrites the identification at every save. The document
///     is therefore saved, opened again (an opened document does not write the identification), given the identification
///     of the part in its XMP metadata, and saved in full. The content, the output intent, and the file identifier stay
///     as PdfKit wrote them. Stateless and thread-safe.
/// </remarks>
internal static class SamplePdfARetargeting
{
    /// <summary>
    ///     The XMP namespace of the PDF/A identification.
    /// </summary>
    [SuppressMessage("Security", "S5332:Using clear-text protocols is security-sensitive",
        Justification = "The namespace name of the PDF/A identification is the fixed identifier of the XMP schema, never fetched.")]
    private static readonly XNamespace PdfAId = "http://www.aiim.org/pdfa/ns/id/";

    /// <summary>
    ///     Gives a saved PDF/A-3 document the identification of another part.
    /// </summary>
    /// <param name="bytes">The saved PDF/A-3 document.</param>
    /// <param name="part">The part to claim.</param>
    /// <param name="conformance">The conformance letter to claim, or null for none.</param>
    /// <param name="change">Changes the opened document before it is saved again (to add the defect of a negative control), or null.</param>
    /// <returns>The bytes of the changed document.</returns>
    public static byte[] Apply(byte[] bytes, int part, string? conformance, Action<PdfDocument>? change = null)
    {
        using var document = PdfDocument.Open(bytes);
        var xmp = document.GetXmpMetadataDocument() ?? throw new InvalidOperationException("The sample has no XMP metadata.");
        var description = xmp.Descendants(PdfAId + "part").First().Parent ?? throw new InvalidOperationException("The identification has no parent.");
        description.Elements(PdfAId + "part").Remove();
        description.Elements(PdfAId + "conformance").Remove();
        description.Add(new XElement(PdfAId + "part", part));
        if (conformance is not null)
        {
            description.Add(new XElement(PdfAId + "conformance", conformance));
        }

        document.SetXmpMetadata(xmp);
        change?.Invoke(document);
        return document.ToArray();
    }
}
