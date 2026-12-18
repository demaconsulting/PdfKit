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
using DemaConsulting.PdfKit.Objects;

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
    /// <remarks>
    ///     PDF/A-1 needs one more change: it requires a <c>/CIDSet</c> in the descriptor of every subset CID font
    ///     (ISO 19005-1, 6.3.5), which PdfKit does not write because PDF/A-2 and later make it optional, so it is added
    ///     here, listing every CID. PDF/A-4 needs the revision (<c>pdfaid:rev</c> 2020) and no information dictionary in
    ///     the trailer; the PDF 2.0 header is set on the created document before the first save.
    /// </remarks>
    /// <param name="bytes">The saved PDF/A-3 document.</param>
    /// <param name="part">The part to claim.</param>
    /// <param name="conformance">The conformance letter to claim, or null for none.</param>
    /// <param name="change">Changes the opened document before it is saved again (to add the defect of a negative control), or null.</param>
    /// <param name="options">The options of the final save, or null for the defaults (a classic cross-reference table).</param>
    /// <param name="revision">The revision to claim (<c>pdfaid:rev</c>; 2020 for PDF/A-4), or null for none.</param>
    /// <param name="removeInformation">Whether to remove the information dictionary from the trailer, which PDF/A-4 requires (the XMP metadata keeps the data).</param>
    /// <returns>The bytes of the changed document.</returns>
    public static byte[] Apply(
        byte[] bytes,
        int part,
        string? conformance,
        Action<PdfDocument>? change = null,
        PdfSaveOptions? options = null,
        int? revision = null,
        bool removeInformation = false)
    {
        using var document = PdfDocument.Open(bytes);
        var xmp = document.GetXmpMetadataDocument() ?? throw new InvalidOperationException("The sample has no XMP metadata.");
        var description = xmp.Descendants(PdfAId + "part").First().Parent ?? throw new InvalidOperationException("The identification has no parent.");
        description.Elements(PdfAId + "part").Remove();
        description.Elements(PdfAId + "conformance").Remove();
        description.Elements(PdfAId + "rev").Remove();
        description.Add(new XElement(PdfAId + "part", part));
        if (conformance is not null)
        {
            description.Add(new XElement(PdfAId + "conformance", conformance));
        }

        if (revision is { } year)
        {
            description.Add(new XElement(PdfAId + "rev", year));
        }

        document.SetXmpMetadata(xmp);
        if (part == 1)
        {
            AddCidSets(document);
        }

        if (removeInformation)
        {
            document.Trailer.Remove("Info");
        }

        change?.Invoke(document);
        return document.ToArray(options);
    }

    /// <summary>
    ///     Adds a <c>/CIDSet</c> that lists every CID to the font descriptor of each CID font that has none.
    /// </summary>
    /// <param name="document">The document.</param>
    private static void AddCidSets(PdfDocument document)
    {
        var seen = new HashSet<PdfObjectId>();
        var pending = new Stack<PdfObject>();
        pending.Push(document.Catalog);
        PdfReference? cidSet = null;
        while (pending.Count > 0)
        {
            var value = pending.Pop();
            if (value is PdfReference reference)
            {
                if (!seen.Add(reference.Id))
                {
                    continue;
                }

                value = document.Resolve(reference);
            }

            switch (value)
            {
                case PdfStream stream:
                    pending.Push(stream.Dictionary);
                    break;
                case PdfDictionary dictionary:
                    if (IsCidFont(dictionary) && document.Resolve(dictionary.Get("FontDescriptor")) is PdfDictionary descriptor && !descriptor.ContainsKey("CIDSet"))
                    {
                        // One stream serves every descriptor: all 65,536 CIDs, which is more than any font here has
                        cidSet ??= document.AddObject(PdfStream.Create(Enumerable.Repeat((byte)0xFF, 8192).ToArray(), [new PdfName("FlateDecode")]));
                        descriptor["CIDSet"] = cidSet;
                    }

                    foreach (var (_, item) in dictionary)
                    {
                        pending.Push(item);
                    }

                    break;
                case PdfArray array:
                    foreach (var item in array)
                    {
                        pending.Push(item);
                    }

                    break;
                default:
                    break;
            }
        }
    }

    /// <summary>
    ///     Determines whether a dictionary is a CID font (<c>CIDFontType0</c> or <c>CIDFontType2</c>).
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <returns><see langword="true"/> for a CID font dictionary.</returns>
    private static bool IsCidFont(PdfDictionary dictionary) =>
        dictionary.Get("Subtype") is PdfName { Value: "CIDFontType0" or "CIDFontType2" };
}
