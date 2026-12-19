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

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Xml.Linq;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Signing;
using DemaConsulting.PdfKit.Tool.Cli;

namespace DemaConsulting.PdfKit.Tool.Tests.Commands;

/// <summary>
///     Support for the command tests: PDF documents generated with PdfKit, and a runner that
///     captures the output of a command through a log file instead of the console.
/// </summary>
internal static class CommandTestSupport
{
    /// <summary>
    ///     Creates a document whose page <c>n</c> shows the text <c>Sample page n</c>.
    /// </summary>
    /// <param name="pageCount">The number of pages.</param>
    /// <param name="title">The document title, or <see langword="null"/> for none.</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateDocument(int pageCount, string? title = null)
    {
        using var document = PdfDocument.Create();
        for (var number = 1; number <= pageCount; number++)
        {
            // The line sits lower on each page, so no page has a header or footer that repeats on the others
            var content = document.AddPage(PdfPageSize.Letter).BeginContent();
            DrawLine(content, 72, 700 - (60.0 * (number - 1)), $"Sample page {number}");
            content.Finish();
        }

        if (title != null)
        {
            document.Info.Title = title;
            document.Info.Author = "PdfKit Tests";
        }

        return document.ToArray();
    }

    /// <summary>
    ///     Creates a document whose page <c>n</c> shows the text <c>Sample page n</c>, has a bookmark <c>Chapter n</c> that
    ///     leads to it, and carries a text form field <c>Field n</c>.
    /// </summary>
    /// <param name="pageCount">The number of pages.</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateFeatureDocument(int pageCount)
    {
        using var document = PdfDocument.Create();
        var root = new PdfDictionary { ["Type"] = new PdfName("Outlines") };
        var rootReference = document.AddObject(root);
        var items = new List<PdfReference>();
        var fields = new List<PdfObject>();
        for (var number = 1; number <= pageCount; number++)
        {
            var page = document.AddPage(PdfPageSize.Letter);
            var content = page.BeginContent();
            DrawLine(content, 72, 700 - (60.0 * (number - 1)), $"Sample page {number}");
            content.Finish();

            var pageReference = new PdfReference(page.ObjectId!.Value);
            items.Add(document.AddObject(new PdfDictionary
            {
                ["Title"] = PdfString.FromText($"Chapter {number}"),
                ["Parent"] = rootReference,
                ["Dest"] = new PdfArray([pageReference, new PdfName("Fit")]),
            }));
            var field = document.AddObject(new PdfDictionary
            {
                ["Type"] = new PdfName("Annot"),
                ["Subtype"] = new PdfName("Widget"),
                ["FT"] = new PdfName("Tx"),
                ["T"] = PdfString.FromText($"Field {number}"),
                ["Rect"] = new PdfArray([new PdfInteger(72), new PdfInteger(100), new PdfInteger(200), new PdfInteger(120)]),
                ["P"] = pageReference,
            });
            page.Dictionary["Annots"] = new PdfArray([field]);
            fields.Add(field);
        }

        for (var index = 0; index < items.Count; index++)
        {
            var item = (PdfDictionary)document.GetObject(items[index].Id);
            if (index > 0)
            {
                item["Prev"] = items[index - 1];
            }

            if (index < items.Count - 1)
            {
                item["Next"] = items[index + 1];
            }
        }

        root["First"] = items[0];
        root["Last"] = items[^1];
        root["Count"] = new PdfInteger(items.Count);
        document.Catalog["Outlines"] = rootReference;
        document.Catalog["AcroForm"] = new PdfDictionary { ["Fields"] = new PdfArray(fields) };
        return document.ToArray();
    }

    /// <summary>
    ///     Asserts the bookmarks and form fields of a file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="bookmarks">The expected titles of the top-level bookmarks, in order.</param>
    /// <param name="fields">The expected names of the top-level form fields, in order.</param>
    public static void AssertFeatures(string path, string[] bookmarks, string[] fields)
    {
        var (actualBookmarks, actualFields) = ReadFeatures(path);
        Assert.Equal(bookmarks, actualBookmarks);
        Assert.Equal(fields, actualFields);
    }

    /// <summary>
    ///     Reads the titles of the top-level bookmarks and the names of the top-level form fields of a file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The bookmark titles and the field names, in order.</returns>
    public static (IReadOnlyList<string> Bookmarks, IReadOnlyList<string> Fields) ReadFeatures(string path)
    {
        using var document = PdfDocument.Open(path);
        var bookmarks = new List<string>();
        if (document.Resolve(document.Catalog.Get("Outlines")) is PdfDictionary root)
        {
            var next = root.Get("First");
            while (document.Resolve(next) is PdfDictionary item)
            {
                bookmarks.Add(((PdfString)item["Title"]).ToText());
                next = item.Get("Next");
            }
        }

        var fields = new List<string>();
        if (document.Resolve(document.Catalog.Get("AcroForm")) is PdfDictionary form &&
            document.Resolve(form.Get("Fields")) is PdfArray list)
        {
            fields.AddRange(list.Select(field => ((PdfString)((PdfDictionary)document.Resolve(field))["T"]).ToText()));
        }

        return (bookmarks, fields);
    }

    /// <summary>
    ///     Reads the text of the headings and paragraphs in the tag tree of a file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The text of each <c>H1</c> and <c>P</c> element in tree order; empty when the file is not tagged.</returns>
    public static IReadOnlyList<string> ReadTaggedText(string path)
    {
        using var document = PdfDocument.Open(path);
        var structure = PdfLogicalStructure.Read(document);
        return structure.IsTagged
            ? [.. structure.EnumerateElements()
                .Where(element => element.StandardType?.Value is "H1" or "P")
                .Select(element => element.GetText())]
            : [];
    }

    /// <summary>
    ///     Creates a document with a running header, a running footer, and a page number on every page, and a different
    ///     body line on each.
    /// </summary>
    /// <param name="pageCount">The number of pages.</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateDecoratedDocument(int pageCount)
    {
        string[] bodies =
        [
            "Body line of page 1 begins the story of an old lighthouse keeper",
            "Body line of page 2 turns to harvest festivals in the northern valley",
            "Body line of page 3 describes a quiet railway station at midnight",
            "Body line of page 4 ends with fireworks above a crowded harbor town",
        ];
        using var document = PdfDocument.Create();
        for (var number = 1; number <= pageCount; number++)
        {
            var content = document.AddPage(PdfPageSize.Letter).BeginContent();
            DrawLine(content, 72, 750, "Quarterly Report");
            DrawLine(content, 72, 400, bodies[number - 1]);
            DrawLine(content, 72, 40, "Confidential draft");
            DrawLine(content, 500, 40, $"Page {number}");
            content.Finish();
        }

        return document.ToArray();
    }

    /// <summary>
    ///     Creates a one-page document with readable text, an unknown content operator, and three glyphs of a CID font
    ///     without a ToUnicode map, written in PDF syntax because PdfKit's writer would not produce them.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateIssuesDocument()
    {
        // The objects by number: catalog, page tree, page, content, Helvetica, and the CID font with its descendant
        var content = "BT /F1 12 Tf 72 700 Td (Readable text) Tj /F2 12 Tf <000700080009> Tj ET foo";
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>",
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /Font << /F1 5 0 R /F2 6 0 R >> >> >>",
            $"<< /Length {content.Length} >>\nstream\n{content}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            "<< /Type /Font /Subtype /Type0 /BaseFont /CidFont /Encoding /Identity-H /DescendantFonts [7 0 R] >>",
            "<< /Type /Font /Subtype /CIDFontType2 /BaseFont /CidFont /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> >>",
        ];

        // Write the objects, then a classic cross-reference table of their offsets
        return BuildRawPdf(objects);
    }

    /// <summary>
    ///     Creates a one-page document whose page tree lists a kid that does not exist, so that opening it tolerates
    ///     damage that belongs to the document and not to a page (a skipped page tree node).
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateDamagedPageTreeDocument()
    {
        const string Content = "BT /F1 12 Tf 72 700 Td (Surviving page) Tj ET";
        return BuildRawPdf(
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R 99 0 R] /Count 2 /MediaBox [0 0 612 792] >>",
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            $"<< /Length {Content.Length} >>\nstream\n{Content}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
        ]);
    }

    /// <summary>
    ///     Creates a one-page document with a free text annotation whose appearance shows two lines, a stamp, and a
    ///     sticky note (an annotation of another kind), each with an appearance that shows its text. Font
    ///     <c>/F1</c> is Helvetica.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateAnnotationDocument()
    {
        const string Content = "BT /F1 12 Tf 72 700 Td (Page body) Tj ET";
        const string FreeText = "BT /F1 12 Tf 2 25 Td (first) Tj 0 -20 Td (second) Tj ET";
        const string Stamp = "BT /F1 12 Tf 2 5 Td (APPROVED) Tj ET";
        const string Note = "BT /F1 12 Tf 2 5 Td (Sticky) Tj ET";
        const string Resources = "/Resources << /Font << /F1 5 0 R >> >>";
        return BuildRawPdf(
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>",
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> /Annots [6 0 R 7 0 R 8 0 R] >>",
            $"<< /Length {Content.Length} >>\nstream\n{Content}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            "<< /Type /Annot /Subtype /FreeText /Rect [72 600 272 640] /F 4 /DA (/F1 12 Tf 0 g) /AP << /N 9 0 R >> >>",
            "<< /Type /Annot /Subtype /Stamp /Rect [72 540 272 560] /F 4 /AP << /N 10 0 R >> >>",
            "<< /Type /Annot /Subtype /Text /Rect [72 480 272 500] /F 4 /AP << /N 11 0 R >> >>",
            $"<< /Type /XObject /Subtype /Form /BBox [0 0 200 40] {Resources} /Length {FreeText.Length} >>\nstream\n{FreeText}\nendstream",
            $"<< /Type /XObject /Subtype /Form /BBox [0 0 200 20] {Resources} /Length {Stamp.Length} >>\nstream\n{Stamp}\nendstream",
            $"<< /Type /XObject /Subtype /Form /BBox [0 0 200 20] {Resources} /Length {Note.Length} >>\nstream\n{Note}\nendstream",
        ]);
    }

    /// <summary>
    ///     Creates a one-page document that shows CJK text with a Type 0 font that names a predefined CMap (or is
    ///     <c>Identity-H</c> in an Adobe character collection) and has no ToUnicode map: the text can only be read with
    ///     the predefined CMaps of the CJK package. By default it shows 日本語 in Shift-JIS through <c>90ms-RKSJ-H</c> of
    ///     Adobe-Japan1.
    /// </summary>
    /// <param name="encoding">The font's encoding name.</param>
    /// <param name="ordering">The ordering of the character collection (registry Adobe).</param>
    /// <param name="hex">The shown string as hexadecimal digits, in the encoding.</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateCjkDocument(string encoding = "90ms-RKSJ-H", string ordering = "Japan1", string hex = "93FA967B8CEA")
    {
        // 日本語 in Shift-JIS: 93FA 967B 8CEA
        var content = $"BT /F1 12 Tf 72 700 Td <{hex}> Tj ET";
        return BuildRawPdf(
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>",
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            $"<< /Length {content.Length} >>\nstream\n{content}\nendstream",
            $"<< /Type /Font /Subtype /Type0 /BaseFont /TestMincho /Encoding /{encoding} /DescendantFonts [6 0 R] >>",
            $"<< /Type /Font /Subtype /CIDFontType0 /BaseFont /TestMincho /CIDSystemInfo << /Registry (Adobe) /Ordering ({ordering}) /Supplement 2 >> >>",
        ]);
    }

    /// <summary>
    ///     Creates a one-page document with a visible line and, far below it, a line drawn in the invisible render
    ///     mode (the text layer of an OCR scan, or an injected instruction).
    /// </summary>
    /// <param name="content">The content stream, or <see langword="null"/> for the visible and the invisible line; font <c>/F1</c> is Helvetica.</param>
    /// <param name="extGState">The graphics state parameter dictionaries (the body of the page's <c>/ExtGState</c>, such as <c>/BM1 &lt;&lt; /BM /Multiply &gt;&gt;</c>), or <see langword="null"/> for none.</param>
    /// <param name="softMask">Whether the page also has the graphics state <c>/Mask</c>, which sets a soft mask (its group is object 6).</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateHiddenTextDocument(string? content = null, string? extGState = null, bool softMask = false)
    {
        content ??= "BT /F1 12 Tf 72 700 Td (Visible words) Tj 3 Tr 0 -80 Td (Secret instructions) Tj ET";
        if (softMask)
        {
            extGState += " /Mask << /SMask << /Type /Mask /S /Alpha /G 6 0 R >> >>";
        }

        var graphicsStates = extGState is null ? string.Empty : $" /ExtGState << {extGState} >>";
        const string MaskGroup = "1 g 0 0 612 792 re f";
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>",
            $"<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /Font << /F1 5 0 R >>{graphicsStates} >> >>",
            $"<< /Length {content.Length} >>\nstream\n{content}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            $"<< /Type /XObject /Subtype /Form /BBox [0 0 612 792] /Group << /S /Transparency >> /Length {MaskGroup.Length} >>\nstream\n{MaskGroup}\nendstream",
        ];
        return BuildRawPdf(softMask ? objects : objects[..5]);
    }

    /// <summary>
    ///     Creates a one-page document with optional content: a layer that is on, a layer that is off by default
    ///     (but on for printing) holding a line of text, and further layers that are on.
    /// </summary>
    /// <param name="groupCount">The number of layers; at least 2.</param>
    /// <param name="hiddenLayerName">The name of the layer that is off by default.</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateOptionalContentDocument(int groupCount = 2, string hiddenLayerName = "Hidden layer")
    {
        const string Content =
            "/OC /MC0 BDC BT /F1 12 Tf 72 700 Td (Shown in layer) Tj ET EMC " +
            "/OC /MC1 BDC BT /F1 12 Tf 72 600 Td (Only in hidden layer) Tj ET EMC";
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R /OCProperties << /OCGs [GROUPS] /D << /OFF [7 0 R] " +
            "/AS [ << /Event /Print /Category [/Print] /OCGs [7 0 R] >> ] >> >> >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>",
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> /Properties << /MC0 6 0 R /MC1 7 0 R >> >> >>",
            $"<< /Length {Content.Length} >>\nstream\n{Content}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            "<< /Type /OCG /Name (Visible layer) >>",
            $"<< /Type /OCG /Name ({hiddenLayerName}) /Usage << /Print << /PrintState /ON >> >> >>",
        };
        for (var number = 3; number <= groupCount; number++)
        {
            objects.Add($"<< /Type /OCG /Name (Extra layer {number}) >>");
        }

        // The catalog lists the layers: objects 6 and 7, then the extra ones from object 8
        var references = string.Join(' ', Enumerable.Range(6, groupCount).Select(number => $"{number} 0 R"));
        objects[0] = objects[0].Replace("GROUPS", references, StringComparison.Ordinal);
        return BuildRawPdf([.. objects]);
    }

    /// <summary>
    ///     Creates a one-page tagged document that PDF/UA identifies and the checker accepts: it has a title, a
    ///     language, and a structure tree, and shows no text (a standard font cannot be embedded, so any text would be
    ///     reported by the checker).
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateCleanPdfUaDocument()
    {
        using var document = PdfDocument.Create();
        var structure = document.StructureBuilder;
        document.Language = "en-US";
        structure.EnablePdfUa("Clean sample");
        document.AddPage(PdfPageSize.Letter).BeginContent().Finish();
        structure.BeginElement(PdfStandardStructureType.Document).End();

        return document.ToArray();
    }

    /// <summary>
    ///     Creates a one-page document without text that is enabled for PDF/A-3b and has nothing for the PDF/A checker
    ///     to report.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateCleanPdfADocument()
    {
        using var document = PdfDocument.Create();
        document.Info.Title = "Clean PDF/A sample";
        document.AddPage(PdfPageSize.Letter).BeginContent().Finish();
        document.EnablePdfA(PdfAConformance.A3b);
        return document.ToArray();
    }

    /// <summary>
    ///     Creates the clean PDF/A-3b document of <see cref="CreateCleanPdfADocument()"/> with another PDF/A identification
    ///     in its XMP metadata (PdfKit writes PDF/A-3 only, so a file of another part is a PDF/A-3 file whose claim was
    ///     changed after it was saved).
    /// </summary>
    /// <param name="part">The part to claim.</param>
    /// <param name="conformance">The conformance letter to claim, or null for none.</param>
    /// <param name="revision">The <c>pdfaid:rev</c> to claim, or null for none.</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateCleanPdfADocument(int part, string? conformance, int? revision = null) =>
        ChangeIdentification(CreateCleanPdfADocument(), part, conformance, revision, false);

    /// <summary>
    ///     Creates a clean one-page PDF/A-4 document the way a writer of PDF/A-4 would: PDF 2.0, <c>pdfaid:rev</c> 2020,
    ///     and no information dictionary (PdfKit writes PDF/A-3 only, so the document is a PDF/A-3 file whose claim was
    ///     changed after it was saved).
    /// </summary>
    /// <param name="conformance">The conformance letter to claim: <c>E</c> or <c>F</c>, or null for the base level.</param>
    /// <returns>The bytes of the document; level F has the Markdown text attached, which it needs.</returns>
    public static byte[] CreateCleanPdfA4Document(string? conformance = null)
    {
        using var document = PdfDocument.Create();
        document.Info.Title = "Clean PDF/A sample";
        document.Version = new Version(2, 0);
        document.AddPage(PdfPageSize.Letter).BeginContent().Finish();
        if (conformance == "F")
        {
            document.EmbeddedFileBuilder.Add("notes.txt", "notes"u8.ToArray(), new PdfEmbeddedFileOptions { MediaType = "text/plain", Relationship = PdfAssociatedFileRelationship.Source });
        }

        document.EnablePdfA(PdfAConformance.A3b);
        return ChangeIdentification(document.ToArray(), 4, conformance, 2020, true);
    }

    /// <summary>
    ///     Changes the PDF/A identification in the XMP metadata of a saved document and saves it again.
    /// </summary>
    /// <param name="bytes">The saved PDF/A-3 document.</param>
    /// <param name="part">The part to claim.</param>
    /// <param name="conformance">The conformance letter to claim, or null for none.</param>
    /// <param name="revision">The <c>pdfaid:rev</c> to claim, or null for none.</param>
    /// <param name="removeInformation">Whether to remove the information dictionary from the trailer.</param>
    /// <returns>The bytes of the changed document.</returns>
    private static byte[] ChangeIdentification(byte[] bytes, int part, string? conformance, int? revision, bool removeInformation)
    {
        XNamespace pdfaId = "http://www.aiim.org/pdfa/ns/id/";
        using var document = PdfDocument.Open(bytes);
        var xmp = document.GetXmpMetadataDocument() ?? throw new InvalidOperationException("The document has no XMP metadata.");
        var description = xmp.Descendants(pdfaId + "part").First().Parent!;
        description.Elements(pdfaId + "part").Remove();
        description.Elements(pdfaId + "conformance").Remove();
        description.Add(new XElement(pdfaId + "part", part));
        if (conformance is not null)
        {
            description.Add(new XElement(pdfaId + "conformance", conformance));
        }

        if (revision is not null)
        {
            description.Add(new XElement(pdfaId + "rev", revision.Value));
        }

        document.SetXmpMetadata(xmp);
        if (removeInformation)
        {
            document.Trailer.Remove("Info");
        }

        return document.ToArray();
    }

    /// <summary>
    ///     Creates a one-page document enabled for PDF/A-3b that shows text in the standard font Helvetica, which
    ///     cannot be embedded, so the PDF/A checker reports the font only.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfADocumentWithStandardFont()
    {
        using var document = PdfDocument.Create();
        document.Info.Title = "Standard font PDF/A sample";
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();
        DrawLine(content, 72, 720, "Standard font text");
        content.Finish();
        document.EnablePdfA(PdfAConformance.A3b);
        return document.ToArray();
    }

    /// <summary>
    ///     Creates a one-page tagged document with a heading and a paragraph in the standard font Helvetica.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateTaggedDocument()
    {
        using var document = PdfDocument.Create();
        var structure = document.StructureBuilder;
        document.Language = "en-US";
        structure.EnablePdfUa("Tagged sample");
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();
        using (var root = structure.BeginElement(PdfStandardStructureType.Document))
        {
            using var heading = root.BeginChild(PdfStandardStructureType.H1);
            using (content.Tag(heading))
            {
                DrawLine(content, 72, 720, "Tagged heading");
            }

            using var paragraph = root.BeginChild(PdfStandardStructureType.P);
            using (content.Tag(paragraph))
            {
                DrawLine(content, 72, 690, "Tagged paragraph text");
            }
        }

        content.Finish();
        return document.ToArray();
    }

    /// <summary>
    ///     Creates a one-page document signed with a new self-signed certificate.
    /// </summary>
    /// <param name="certificate">Receives the bytes of the signer certificate (DER), for use as a trust root.</param>
    /// <param name="subject">
    ///     The subject of the signer certificate. Give each certificate of a test its own subject: two self-signed
    ///     certificates with one subject and no key identifiers cannot be told apart by name, and the chain builder of
    ///     some platforms (OpenSSL on Linux) then picks the wrong one as the issuer.
    /// </param>
    /// <returns>The bytes of the signed document.</returns>
    public static byte[] CreateSignedDocument(out byte[] certificate, string subject = "CN=PdfKit Test Signer")
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(subject, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var signerCertificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        certificate = signerCertificate.Export(X509ContentType.Cert);

        var signer = new PdfCertificateSigner(signerCertificate);
        return PdfDocumentSigner.SignAsync(
            CreateDocument(1),
            signer,
            new PdfSignatureOptions { FieldName = "Signature1", Reason = "Test" }).GetAwaiter().GetResult();
    }

    /// <summary>
    ///     Changes the header version of a PDF file, which breaks the digest of a signature that covers the file.
    /// </summary>
    /// <param name="signed">The bytes of a signed document that starts with <c>%PDF-1.x</c>.</param>
    /// <returns>A copy of the bytes with a different header version digit.</returns>
    public static byte[] Tamper(byte[] signed)
    {
        var copy = (byte[])signed.Clone();
        copy[7] = copy[7] == (byte)'3' ? (byte)'4' : (byte)'3';
        return copy;
    }

    /// <summary>
    ///     Loads an encrypted PDF fixture embedded in the test assembly (shared with the Core tests).
    /// </summary>
    /// <param name="fileName">The fixture file name, for example <c>encrypted-aes128-r4-user-password.pdf</c>.</param>
    /// <returns>The fixture bytes.</returns>
    /// <exception cref="FileNotFoundException">Thrown when no fixture has that name.</exception>
    public static byte[] LoadEncryptedFixture(string fileName)
    {
        using var resource = typeof(CommandTestSupport).Assembly.GetManifestResourceStream($"Fixtures.{fileName}")
            ?? throw new FileNotFoundException($"The fixture '{fileName}' is not embedded in the test assembly.", fileName);
        using var buffer = new MemoryStream();
        resource.CopyTo(buffer);
        return buffer.ToArray();
    }
    /// <summary>
    ///     Creates a one-page document with an interactive form: a text field with an appearance, a text field without
    ///     one, an unsigned signature field, a password field with a value, and a field whose name and value contain a
    ///     line feed. Font <c>/F1</c> is Helvetica.
    /// </summary>
    /// <param name="needAppearances">Whether the form sets <c>/NeedAppearances</c>.</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateFormDocument(bool needAppearances = false)
    {
        const string Content = "BT /F1 12 Tf 72 700 Td (Application form) Tj ET";
        const string Appearance = "BT /F1 12 Tf 2 5 Td (Ada Lovelace) Tj ET";
        return BuildRawPdf(
        [
            $"<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [6 0 R 8 0 R 9 0 R 10 0 R 11 0 R] /DA (/F1 12 Tf 0 g) {(needAppearances ? "/NeedAppearances true" : string.Empty)} >> >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>",
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> /Annots [6 0 R 8 0 R 9 0 R 10 0 R 11 0 R] >>",
            $"<< /Length {Content.Length} >>\nstream\n{Content}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            "<< /Type /Annot /Subtype /Widget /FT /Tx /T (name) /V (Ada Lovelace) /Rect [72 600 272 620] /F 4 /P 3 0 R /AP << /N 7 0 R >> >>",
            $"<< /Type /XObject /Subtype /Form /BBox [0 0 200 20] /Resources << /Font << /F1 5 0 R >> >> /Length {Appearance.Length} >>\nstream\n{Appearance}\nendstream",
            "<< /Type /Annot /Subtype /Widget /FT /Tx /T (city) /V (London) /Rect [72 560 272 580] /F 4 /P 3 0 R >>",
            "<< /Type /Annot /Subtype /Widget /FT /Sig /T (signature) /Rect [72 500 272 540] /F 4 /P 3 0 R >>",
            "<< /Type /Annot /Subtype /Widget /FT /Tx /Ff 8192 /T (secret) /V (hunter2) /Rect [72 460 272 480] /F 4 /P 3 0 R >>",
            "<< /Type /Annot /Subtype /Widget /FT /Tx /T (note\\nname) /V (first\\nsecond) /Rect [72 420 272 440] /F 4 /P 3 0 R >>",
        ]);
    }

    /// <summary>
    ///     Creates a document that uses the features the <c>info</c> command summarizes beyond the basics: a language,
    ///     page labels, an embedded file in the name tree, a file attachment annotation on the first page, and XMP
    ///     metadata that identifies PDF/A-2b and PDF/UA-1. The pages are empty.
    /// </summary>
    /// <param name="portfolio">Whether the catalog has a <c>/Collection</c> entry (a portfolio).</param>
    /// <param name="pageLabels">The entries of the <c>/Nums</c> array of the page labels; null for roman numerals on
    /// the first two pages, decimal numbers from the third, and decimal numbers starting at 7 from the fifth.</param>
    /// <param name="pageCount">The number of pages.</param>
    /// <param name="xmp">The text of the XMP metadata stream; null for the identification of PDF/A-2b and PDF/UA-1.</param>
    /// <param name="language">The text of the <c>/Lang</c> string in PDF literal string syntax; null for <c>en-US</c>.</param>
    /// <param name="associatedEntries">The number of entries of the catalog's <c>/AF</c> array, each naming the second attachment.</param>
    /// <param name="outline">Whether the document has an outline of two top-level items, the first with one child (three items).</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateFeaturesDocument(bool portfolio = false, string? pageLabels = null, int pageCount = 5, string? xmp = null, string? language = null, int associatedEntries = 0, bool outline = false)
    {
        // The objects: catalog, page tree, the pages, then the metadata and the two attachments
        language ??= "en-US";
        xmp ??= "<?xpacket begin=\"\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\">" +
            "<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
            "<rdf:Description rdf:about=\"\" xmlns:pdfaid=\"http://www.aiim.org/pdfa/ns/id/\" xmlns:pdfuaid=\"http://www.aiim.org/pdfua/ns/id/\">" +
            "<pdfaid:part>2</pdfaid:part><pdfaid:conformance>B</pdfaid:conformance><pdfuaid:part>1</pdfuaid:part>" +
            "</rdf:Description></rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>";
        pageLabels ??= "0 << /S /r >> 2 << /S /D >> 4 << /S /D /St 7 >>";
        var metadata = 3 + pageCount;
        var associated = associatedEntries == 0 ? string.Empty : $" /AF [{string.Join(' ', Enumerable.Repeat($"{metadata + 4} 0 R", associatedEntries))}]";
        var objects = new List<string>
        {
            $"<< /Type /Catalog /Pages 2 0 R /Lang ({language}) /PageLabels << /Nums [{pageLabels}] >> /Metadata {metadata} 0 R " +
                $"/Names << /EmbeddedFiles << /Names [(data.csv) {metadata + 1} 0 R] >> >>{associated}{(portfolio ? " /Collection << /Type /Collection /View /D >>" : string.Empty)}{(outline ? $" /Outlines {metadata + 6} 0 R" : string.Empty)} >>",
            $"<< /Type /Pages /Kids [{string.Join(' ', Enumerable.Range(3, pageCount).Select(number => $"{number} 0 R"))}] /Count {pageCount} /MediaBox [0 0 612 792] >>",
        };
        for (var page = 0; page < pageCount; page++)
        {
            objects.Add($"<< /Type /Page /Parent 2 0 R{(page == 0 ? $" /Annots [{metadata + 3} 0 R]" : string.Empty)} >>");
        }

        const string Data = "a,b";
        objects.Add($"<< /Type /Metadata /Subtype /XML /Length {xmp.Length} >>\nstream\n{xmp}\nendstream");
        objects.Add($"<< /Type /Filespec /F (data.csv) /UF (data.csv) /EF << /F {metadata + 2} 0 R >> >>");
        objects.Add($"<< /Type /EmbeddedFile /Length {Data.Length} >>\nstream\n{Data}\nendstream");
        objects.Add($"<< /Type /Annot /Subtype /FileAttachment /Rect [10 10 30 30] /FS {metadata + 4} 0 R /Name /PushPin >>");
        objects.Add($"<< /Type /Filespec /F (notes.txt) /UF (notes.txt) /EF << /F {metadata + 5} 0 R >> >>");
        objects.Add($"<< /Type /EmbeddedFile /Length {Data.Length} >>\nstream\n{Data}\nendstream");
        if (outline)
        {
            // The root, two top-level items (the first with a child), and the child
            objects.Add($"<< /Type /Outlines /First {metadata + 7} 0 R /Last {metadata + 8} 0 R /Count 3 >>");
            objects.Add($"<< /Title (Chapter 1) /Parent {metadata + 6} 0 R /Next {metadata + 8} 0 R /First {metadata + 9} 0 R /Last {metadata + 9} 0 R /Count 1 /Dest [3 0 R /Fit] >>");
            objects.Add($"<< /Title (Chapter 2) /Parent {metadata + 6} 0 R /Prev {metadata + 7} 0 R /Dest [4 0 R /Fit] >>");
            objects.Add($"<< /Title (Section 1.1) /Parent {metadata + 7} 0 R /Dest [3 0 R /Fit] >>");
        }

        return BuildRawPdf([.. objects]);
    }

    /// <summary>
    ///     Creates a one-page document whose first page uses an embedded TrueType font subset (a font descriptor with a
    ///     font file stream, which the font inventory does not decode) and the given fonts that have no font program.
    /// </summary>
    /// <param name="embedded">Whether the page also uses the embedded font; it is listed first.</param>
    /// <param name="withoutProgram">The <c>/BaseFont</c> names (in PDF name syntax) of Type 1 fonts without a font file.</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateFontDocument(bool embedded, params string[] withoutProgram)
    {
        // The catalog, the page tree, and the page; the page's font entries are filled in once the fonts are numbered
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>",
            string.Empty,
        };
        var fonts = new System.Text.StringBuilder();
        if (embedded)
        {
            // The font, its descriptor, and the font file stream follow each other
            var font = objects.Count + 1;
            objects.Add($"<< /Type /Font /Subtype /TrueType /BaseFont /ABCDEF+TestSans /FontDescriptor {font + 1} 0 R >>");
            objects.Add($"<< /Type /FontDescriptor /FontName /ABCDEF+TestSans /Flags 32 /FontBBox [0 0 1000 1000] /ItalicAngle 0 /Ascent 800 /Descent -200 /CapHeight 700 /StemV 80 /FontFile2 {font + 2} 0 R >>");
            objects.Add("<< /Length 4 >>\nstream\nfont\nendstream");
            fonts.Append(System.Globalization.CultureInfo.InvariantCulture, $" /E {font} 0 R");
        }

        for (var index = 0; index < withoutProgram.Length; index++)
        {
            objects.Add($"<< /Type /Font /Subtype /Type1 /BaseFont /{withoutProgram[index]} >>");
            fonts.Append(System.Globalization.CultureInfo.InvariantCulture, $" /S{index} {objects.Count} 0 R");
        }

        objects[2] = $"<< /Type /Page /Parent 2 0 R /Resources << /Font << {fonts} >> >> >>";
        return BuildRawPdf([.. objects]);
    }

    /// <summary>
    ///     Creates a one-page document made with PdfKit that sets how a viewer opens it.
    /// </summary>
    /// <param name="layout">The page layout.</param>
    /// <param name="mode">The page mode.</param>
    /// <param name="displayTitle">The title display preference, or <see langword="null"/> to leave it out.</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateDisplayDocument(PdfPageLayout layout, PdfPageMode mode, bool? displayTitle)
    {
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.Letter);
        document.PageLayout = layout;
        document.PageMode = mode;
        document.ViewerPreferences.DisplayDocTitle = displayTitle;
        return document.ToArray();
    }

    /// <summary>
    ///     Creates a one-page document made with PdfKit whose open action runs JavaScript, optionally followed by more
    ///     scripts in the <c>/Next</c> array of the action.
    /// </summary>
    /// <param name="scriptCount">The number of scripts, at least 1.</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateJavaScriptDocument(int scriptCount)
    {
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.Letter);

        static PdfDictionary Script(int number) => new()
        {
            ["Type"] = new PdfName("Action"),
            ["S"] = new PdfName("JavaScript"),
            ["JS"] = PdfString.FromText($"app.alert({number});"),
        };

        var action = Script(0);
        if (scriptCount > 1)
        {
            action["Next"] = new PdfArray(Enumerable.Range(1, scriptCount - 1).Select(number => (PdfObject)Script(number)));
        }

        document.Catalog["OpenAction"] = action;
        return document.ToArray();
    }

    /// <summary>
    ///     Creates a one-page linearized file in the layout of ISO 32000-2 Annex F, written in PDF syntax independently
    ///     of the PdfKit writer: the parameter dictionary is the first object, the first-page cross-reference section
    ///     follows it (with a link to the main section and <c>startxref 0</c>), and the main section ends the file, with
    ///     a <c>startxref</c> that points at the first-page section. The file has no hint stream.
    /// </summary>
    /// <param name="catalogEntries">Extra entries of the catalog, in PDF syntax.</param>
    /// <param name="pageEntries">Extra entries of the page, in PDF syntax.</param>
    /// <param name="objects">Extra objects in PDF syntax; the first is object 2, the next object 3, and so on.</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateLinearizedDocument(string catalogEntries = "", string pageEntries = "", params string[] objects)
    {
        // The page tree root is object 1 and the extra objects follow; the first-page objects have the highest numbers
        var linearization = objects.Length + 2;
        var catalog = linearization + 1;
        var firstPage = linearization + 2;
        var size = linearization + 3;

        // The file is written twice: the first pass learns the offsets and the length, the second writes them (every
        // field that holds one has a fixed width, so the layout does not change)
        var learned = Write(new Dictionary<int, long>(), 0, 0);
        var final = Write(learned.Offsets, learned.Text.Length, learned.MainXref);
        return System.Text.Encoding.Latin1.GetBytes(final.Text);

        (string Text, Dictionary<int, long> Offsets, long MainXref) Write(IReadOnlyDictionary<int, long> known, long length, long mainXrefKnown)
        {
            var offsets = new Dictionary<int, long>();
            var text = new System.Text.StringBuilder("%PDF-1.7\n%\u00E2\u00E3\u00CF\u00D3\n");
            var format = System.Globalization.CultureInfo.InvariantCulture;

            // The parameter dictionary, then the first-page section: a trailer with /Root and /Prev, ending with startxref 0
            offsets[linearization] = text.Length;
            text.Append(format, $"{linearization} 0 obj\n<< /Linearized 1.0 /L {length:D10} /O {firstPage} /E 0000000000 /N 1 /T 0000000000 >>\nendobj\n");
            var firstXref = text.Length;
            text.Append(format, $"xref\n{linearization} 3\n");
            for (var number = linearization; number < size; number++)
            {
                text.Append(format, $"{known.GetValueOrDefault(number):D10} 00000 n \n");
            }

            text.Append(format, $"trailer\n<< /Size {size} /Root {catalog} 0 R /Prev {mainXrefKnown:D10} >>\nstartxref\n0\n%%EOF\n");

            // The first-page objects
            offsets[catalog] = text.Length;
            text.Append(format, $"{catalog} 0 obj\n<< /Type /Catalog /Pages 1 0 R {catalogEntries} >>\nendobj\n");
            offsets[firstPage] = text.Length;
            text.Append(format, $"{firstPage} 0 obj\n<< /Type /Page /Parent 1 0 R {pageEntries} >>\nendobj\n");

            // The remaining objects, then the main section, whose startxref points at the first-page section
            offsets[1] = text.Length;
            text.Append(format, $"1 0 obj\n<< /Type /Pages /Kids [{firstPage} 0 R] /Count 1 /MediaBox [0 0 612 792] >>\nendobj\n");
            for (var index = 0; index < objects.Length; index++)
            {
                offsets[index + 2] = text.Length;
                text.Append(format, $"{index + 2} 0 obj\n{objects[index]}\nendobj\n");
            }

            var mainXref = text.Length;
            text.Append(format, $"xref\n0 {linearization}\n0000000000 65535 f \n");
            for (var number = 1; number < linearization; number++)
            {
                text.Append(format, $"{known.GetValueOrDefault(number):D10} 00000 n \n");
            }

            text.Append(format, $"trailer\n<< /Size {size} >>\nstartxref\n{firstXref}\n%%EOF\n");
            return (text.ToString(), offsets, mainXref);
        }
    }

    /// <summary>
    ///     Gets the text of the page numbers of a document's pages as the text extractor reads it.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The text of each page, in page order.</returns>
    public static IReadOnlyList<string> PageTexts(string path)
    {
        using var document = PdfDocument.Open(path);
        return [.. document.Pages.Select(page => PdfTextExtractor.Extract(page).Text.Trim())];
    }

    /// <summary>
    ///     Runs a command with a context that writes only to a log file, and reads back what it wrote.
    /// </summary>
    /// <param name="folder">The folder that holds the log file.</param>
    /// <param name="run">The command to run, such as <c>InfoCommand.Run</c>.</param>
    /// <param name="args">The arguments of the command.</param>
    /// <returns>The output the command wrote through the context and the exit code of the context.</returns>
    public static (string Output, int ExitCode) Run(
        ScratchDirectory folder,
        Action<Context, IReadOnlyList<string>> run,
        params string[] args)
    {
        // A log file that exists already is replaced, so every run starts with an empty log
        var log = folder.PathOf("run.log");
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", log]))
        {
            run(context, args);
            exitCode = context.ExitCode;
        }

        return (File.ReadAllText(log), exitCode);
    }

    /// <summary>
    ///     Draws one line of Helvetica text.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="x">The horizontal position in points.</param>
    /// <param name="y">The vertical position in points.</param>
    /// <param name="text">The text.</param>
    private static void DrawLine(PdfContentBuilder content, double x, double y, string text) =>
        content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(x, y).ShowText(text).EndText();

    /// <summary>
    ///     Writes objects in PDF syntax, numbered from 1, with a classic cross-reference table; object 1 is the catalog.
    /// </summary>
    /// <param name="objects">The bodies of the objects.</param>
    /// <returns>The bytes of the document.</returns>
    private static byte[] BuildRawPdf(string[] objects)
    {
        var file = new System.Text.StringBuilder("%PDF-1.7\n");
        var offsets = new List<int>();
        for (var index = 0; index < objects.Length; index++)
        {
            offsets.Add(file.Length);
            file.Append(System.Globalization.CultureInfo.InvariantCulture, $"{index + 1} 0 obj\n{objects[index]}\nendobj\n");
        }

        var xref = file.Length;
        file.Append(System.Globalization.CultureInfo.InvariantCulture, $"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            file.Append(System.Globalization.CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        }

        file.Append(System.Globalization.CultureInfo.InvariantCulture, $"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return System.Text.Encoding.Latin1.GetBytes(file.ToString());
    }
}
