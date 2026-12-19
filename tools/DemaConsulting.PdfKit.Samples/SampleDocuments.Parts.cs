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

using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Samples;

/// <summary>
///     The samples of the PDF/A parts other than 3: PDF/A-2 documents, which PdfKit does not write itself, and their
///     negative controls.
/// </summary>
/// <remarks>
///     PdfKit writes PDF/A-3 only, so each sample is the PDF/A-3 document that <see cref="PdfDocument.EnablePdfA"/>
///     writes with the identification of the part changed through the public API (<see cref="SamplePdfARetargeting"/>);
///     the content avoids what the part forbids. The negative controls add one construct that the part forbids, so that
///     the report of veraPDF names that rule.
/// </remarks>
internal static partial class SampleDocuments
{
    /// <summary>
    ///     Creates an untagged PDF/A-2b or PDF/A-2u sample: text in a TrueType and a CFF font, a JPEG and a PNG image, an
    ///     image with a soft mask, review annotations (which use transparency), a link, an outline, and page labels. It has
    ///     no attachment, because PDF/A-2 allows only PDF/A attachments.
    /// </summary>
    /// <param name="letter">The conformance letter: <c>B</c> or <c>U</c>.</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA2(string letter)
    {
        var level = letter == "U" ? PdfAConformance.A3u : PdfAConformance.A3b;
        var bytes = BuildUntagged(level, false, false, $"PdfKit PDF/A-2{letter.ToLowerInvariant()} sample", null);
        return SamplePdfARetargeting.Apply(bytes, 2, letter);
    }

    /// <summary>
    ///     Creates the tagged PDF/A-2a sample, the document of <see cref="CreateTaggedPdfA3aUa1"/> without the attachment.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateTaggedPdfA2a() =>
        SamplePdfARetargeting.Apply(BuildTagged("PdfKit PDF/A-2a sample", false), 2, "A");

    /// <summary>
    ///     Creates a PDF/A-2b sample that has a PDF/A-2b document attached, which PDF/A-2 allows.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA2WithPdfAAttachment()
    {
        var attachment = CreatePdfA2("B");
        var bytes = BuildUntagged(PdfAConformance.A3b, false, false, "PdfKit PDF/A-2b sample with a PDF/A attachment", document =>
            document.EmbeddedFileBuilder.Add(
                "attached-pdfa-2b.pdf",
                attachment,
                new PdfEmbeddedFileOptions
                {
                    MediaType = "application/pdf",
                    Description = "A PDF/A-2b document",
                    ModificationDate = FixedDate,
                    Relationship = PdfAssociatedFileRelationship.Alternative,
                }));
        return SamplePdfARetargeting.Apply(bytes, 2, "B");
    }

    /// <summary>
    ///     Creates the negative control for the attachment rule of PDF/A-2: a PDF/A-2b document with the Markdown source
    ///     attached, which is not a PDF/A file.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA2WithMarkdownAttachment()
    {
        var bytes = BuildUntagged(PdfAConformance.A3b, false, true, "PdfKit PDF/A-2b negative control: attachment", null);
        return SamplePdfARetargeting.Apply(bytes, 2, "B");
    }

    /// <summary>
    ///     Creates the negative control for the action rule of PDF/A-2: a PDF/A-2b document whose open action runs
    ///     JavaScript.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA2WithJavaScript()
    {
        var bytes = BuildUntagged(PdfAConformance.A3b, false, false, "PdfKit PDF/A-2b negative control: JavaScript", null);
        return SamplePdfARetargeting.Apply(bytes, 2, "B", document =>
            document.Catalog["OpenAction"] = new PdfDictionary
            {
                ["S"] = new PdfName("JavaScript"),
                ["JS"] = PdfString.FromText("app.alert('PdfKit');"),
            });
    }

    /// <summary>
    ///     Creates the negative control for the action rule of PDF/A-2: an open action whose type is not one that ISO 32000
    ///     defines, which veraPDF does not accept (rule 6.5.1-1 lists the allowed types).
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA2WithUnknownAction()
    {
        var bytes = BuildUntagged(PdfAConformance.A3b, false, false, "PdfKit PDF/A-2b negative control: unknown action", null);
        return SamplePdfARetargeting.Apply(bytes, 2, "B", document =>
            document.Catalog["OpenAction"] = new PdfDictionary { ["S"] = new PdfName("Bogus") });
    }

    /// <summary>
    ///     Creates the negative control for the header rule of PDF/A-2: a PDF/A-2b document whose header names PDF 2.0.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA2WithHeader20()
    {
        var bytes = BuildUntagged(PdfAConformance.A3b, false, false, "PdfKit PDF/A-2b negative control: PDF 2.0 header", document => document.Version = new Version(2, 0));
        return SamplePdfARetargeting.Apply(bytes, 2, "B");
    }
}
