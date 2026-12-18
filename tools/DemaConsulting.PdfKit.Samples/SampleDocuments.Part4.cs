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
///     The samples of PDF/A-4: PDF/A-4, PDF/A-4e, and PDF/A-4f documents, which PdfKit does not write itself, and their
///     negative controls.
/// </summary>
/// <remarks>
///     Like the samples of the other parts, each sample is the PDF/A-3 document that <see cref="PdfDocument.EnablePdfA"/>
///     writes, made for PDF 2.0 (the header is set before the first save), with the identification of PDF/A-4
///     (<c>pdfaid:part</c> 4 and <c>pdfaid:rev</c> 2020, plus <c>pdfaid:conformance</c> for 4e and 4f) and without the
///     information dictionary, which PDF/A-4 forbids (the XMP metadata keeps the data); see
///     <see cref="SamplePdfARetargeting"/>. Each negative control breaks one rule, so that the report of veraPDF names
///     that rule.
/// </remarks>
internal static partial class SampleDocuments
{
    /// <summary>
    ///     The revision of ISO 19005-4 that <c>pdfaid:rev</c> names.
    /// </summary>
    private const int PdfA4Revision = 2020;

    /// <summary>
    ///     Creates the untagged PDF/A-4 sample: PDF 2.0, no information dictionary, <c>pdfaid:rev</c> 2020 and no
    ///     conformance letter; text in a TrueType and a CFF font, images, review annotations, a link, an outline, and page
    ///     labels. It has no attachment, because the base level allows only PDF/A attachments.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA4() => BuildPdfA4(null, "PdfKit PDF/A-4 sample", false, null, null, true);

    /// <summary>
    ///     Creates the PDF/A-4e sample: the document of <see cref="CreatePdfA4"/> that claims the engineering level.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA4e() => BuildPdfA4("E", "PdfKit PDF/A-4e sample", false, null, null, true);

    /// <summary>
    ///     Creates the PDF/A-4f sample: the document of <see cref="CreatePdfA4"/> with the Markdown source attached, which
    ///     level F allows in any format and needs at least once.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA4f() => BuildPdfA4("F", "PdfKit PDF/A-4f sample", true, null, null, true);

    /// <summary>
    ///     Creates a PDF/A-4 sample whose open action runs JavaScript, which PDF/A-4 allows (the earlier parts forbid it).
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA4WithJavaScript() =>
        BuildPdfA4(null, "PdfKit PDF/A-4 sample with JavaScript", false, null, AddJavaScriptOpenAction, true);

    /// <summary>
    ///     Creates a PDF/A-4 sample that has a PDF/A-4 document attached, which the base level allows (a PDF/A-1, PDF/A-2,
    ///     or PDF/A-4 file).
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA4WithPdfAAttachment()
    {
        var attachment = CreatePdfA4();
        return BuildPdfA4(
            null,
            "PdfKit PDF/A-4 sample with a PDF/A attachment",
            false,
            document => document.EmbeddedFileBuilder.Add(
                "attached-pdfa-4.pdf",
                attachment,
                new PdfEmbeddedFileOptions
                {
                    MediaType = "application/pdf",
                    Description = "A PDF/A-4 document",
                    ModificationDate = FixedDate,
                    Relationship = PdfAssociatedFileRelationship.Alternative,
                }),
            null,
            true);
    }

    /// <summary>
    ///     Creates the negative control for the information dictionary rule of PDF/A-4: a document whose trailer keeps an
    ///     information dictionary with a title.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA4WithInformation() =>
        BuildPdfA4(null, "PdfKit PDF/A-4 negative control: information dictionary", false, null, null, false);

    /// <summary>
    ///     Creates the negative control for the revision rule of PDF/A-4: a document that claims part 4 without
    ///     <c>pdfaid:rev</c>.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA4WithoutRevision() =>
        SamplePdfARetargeting.Apply(
            BuildUntagged(PdfAConformance.A3b, false, false, "PdfKit PDF/A-4 negative control: no revision", UsePdf20),
            4,
            null,
            removeInformation: true);

    /// <summary>
    ///     Creates the negative control for the header rule of PDF/A-4: a document whose header names PDF 1.7.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA4WithHeader17() =>
        SamplePdfARetargeting.Apply(
            BuildUntagged(PdfAConformance.A3b, false, false, "PdfKit PDF/A-4 negative control: PDF 1.7 header", document => document.Version = new Version(1, 7)),
            4,
            null,
            revision: PdfA4Revision,
            removeInformation: true);

    /// <summary>
    ///     Creates the negative control for the attachment rule of the base level of PDF/A-4: a document with the Markdown
    ///     source attached, which is not a PDF/A file.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA4WithMarkdownAttachment() =>
        BuildPdfA4(null, "PdfKit PDF/A-4 negative control: attachment", true, null, null, true);

    /// <summary>
    ///     Creates the negative control for the embedded file rule of PDF/A-4f: a document that claims level F and has no
    ///     embedded file.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA4fWithoutAttachment() =>
        BuildPdfA4("F", "PdfKit PDF/A-4f negative control: no embedded file", false, null, null, true);

    /// <summary>
    ///     Creates the negative control for the additional actions rule of PDF/A-4: a page whose <c>/AA</c> has the key
    ///     <c>O</c>, which PDF/A-4 does not allow (E, X, D, U, Fo, and Bl are allowed).
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA4WithPageOpenAction() =>
        BuildPdfA4(
            null,
            "PdfKit PDF/A-4 negative control: additional actions",
            false,
            null,
            document => document.Pages[0].Dictionary["AA"] = new PdfDictionary
            {
                ["O"] = new PdfDictionary { ["S"] = new PdfName("Named"), ["N"] = new PdfName("NextPage") },
            },
            true);

    /// <summary>
    ///     Builds an untagged PDF/A-4 sample.
    /// </summary>
    /// <param name="letter">The conformance letter to claim: <c>E</c> or <c>F</c>, or null for the base level.</param>
    /// <param name="title">The document title.</param>
    /// <param name="withMarkdownSource">Whether the Markdown source is embedded.</param>
    /// <param name="configure">Changes the created document before it is saved, or null.</param>
    /// <param name="change">Changes the reopened document before it is saved again, or null.</param>
    /// <param name="removeInformation">Whether the information dictionary is removed from the trailer, which PDF/A-4 requires.</param>
    /// <returns>The bytes of the document.</returns>
    private static byte[] BuildPdfA4(string? letter, string title, bool withMarkdownSource, Action<PdfDocument>? configure, Action<PdfDocument>? change, bool removeInformation) =>
        SamplePdfARetargeting.Apply(
            BuildUntagged(
                PdfAConformance.A3b,
                false,
                withMarkdownSource,
                title,
                document =>
                {
                    UsePdf20(document);
                    configure?.Invoke(document);
                }),
            4,
            letter,
            change,
            revision: PdfA4Revision,
            removeInformation: removeInformation);

    /// <summary>
    ///     Sets the header version of the document to PDF 2.0, which PDF/A-4 is based on.
    /// </summary>
    /// <param name="document">The created document.</param>
    private static void UsePdf20(PdfDocument document) => document.Version = new Version(2, 0);

    /// <summary>
    ///     Gives the document an open action that runs JavaScript.
    /// </summary>
    /// <param name="document">The opened document.</param>
    private static void AddJavaScriptOpenAction(PdfDocument document) =>
        document.Catalog["OpenAction"] = new PdfDictionary
        {
            ["S"] = new PdfName("JavaScript"),
            ["JS"] = PdfString.FromText("app.alert('PdfKit');"),
        };
}
