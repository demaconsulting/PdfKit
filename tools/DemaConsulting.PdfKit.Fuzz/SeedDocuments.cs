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

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     Builds the seed documents in code, with the public API of the library, so that no binary corpus has to be
///     stored in the repository. The documents are saved without stream compression so that the mutations reach the
///     content, the fonts, and the object dictionaries.
/// </summary>
internal static class SeedDocuments
{
    /// <summary>The user password of the encrypted seeds.</summary>
    public const string UserPassword = "user";

    private static readonly PdfSaveOptions Plain = new() { CompressStreams = false };

    /// <summary>
    ///     Builds the documents for the document, page tree, and extraction targets.
    /// </summary>
    /// <param name="context">The seed sources.</param>
    /// <param name="includeEncrypted">Whether to include encrypted documents.</param>
    /// <returns>The documents.</returns>
    public static IEnumerable<byte[]> Documents(SeedContext context, bool includeEncrypted)
    {
        var font = context.Fixture("OpenSans-Regular.ttf");
        var cff = context.Fixture("SourceSans3-Regular.otf");
        yield return Save(Rich(font, cff), Plain);
        yield return Save(Rich(font, cff), new PdfSaveOptions { CompressStreams = false, UseObjectStreams = true, CrossReferenceFormat = PdfCrossReferenceFormat.Stream });
        yield return Save(Rich(font, cff), new PdfSaveOptions { UseObjectStreams = true, CrossReferenceFormat = PdfCrossReferenceFormat.Stream });
        yield return Save(Tagged(font), Plain);
        yield return Incremental(Save(Rich(null, null), Plain));
        yield return Save(Tiny(), Plain);
        if (includeEncrypted)
        {
            yield return Save(Tiny(), new PdfSaveOptions { CompressStreams = false, Encryption = PdfEncryptionOptions.Aes128(UserPassword) });
            yield return Save(Tiny(), new PdfSaveOptions { CompressStreams = false, Encryption = PdfEncryptionOptions.Aes256(UserPassword) });
            yield return Save(Tiny(), new PdfSaveOptions { CompressStreams = false, Encryption = PdfEncryptionOptions.LegacyRc4Key128(UserPassword) });
            yield return Save(Tiny(), new PdfSaveOptions { CompressStreams = false, Encryption = PdfEncryptionOptions.LegacyRc4Key40(UserPassword) });
        }
    }

    /// <summary>
    ///     Builds a small document: a page with text, a rectangle, and a link.
    /// </summary>
    /// <returns>The document.</returns>
    public static PdfDocument Tiny()
    {
        var document = PdfDocument.Create();
        document.Info.Title = "Tiny";
        var page = document.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Hello fuzzing").EndText();
        content.Rectangle(50, 50, 100, 100).Stroke();
        content.Finish();
        return document;
    }

    /// <summary>
    ///     Builds a document that uses most of what the readers read: fonts, shapes, images, forms, links, annotations,
    ///     an outline, named destinations, page labels, metadata, and an embedded file.
    /// </summary>
    /// <param name="fontData">A TrueType font, or null.</param>
    /// <param name="cffData">An OpenType font with CFF outlines, or null.</param>
    /// <returns>The document.</returns>
    public static PdfDocument Rich(byte[]? fontData, byte[]? cffData)
    {
        var document = PdfDocument.Create();
        document.Language = "en-US";
        document.Info.Title = "Rich seed";
        document.Info.Author = "Fuzz";
        var first = document.AddPage(PdfPageSize.Letter);
        var second = document.AddPage(PdfPageSize.A4);
        document.NamedDestinationBuilder.Add("second", PdfDestinationTarget.Position(second, 72, 700));
        var outline = document.OutlineBuilder.Add("First", PdfDestinationTarget.Fit(first), isOpen: true);
        outline.Add("Child", PdfDestinationTarget.Named("second"));
        document.OutlineBuilder.Add("Second", PdfDestinationTarget.Position(second, 10, 20));
        document.SetPageLabels([new PdfPageLabelRange(0, PdfPageLabelStyle.LowerRoman, null, 1), new PdfPageLabelRange(1, PdfPageLabelStyle.DecimalArabic, "A-", 5)]);

        var form = document.CreateFormXObject(new PdfRectangle(0, 0, 50, 50));
        var formContent = form.BeginContent();
        formContent.SetFillColor(PdfColor.FromRgb(0.2, 0.4, 0.8)).Rectangle(0, 0, 50, 50).Fill();
        formContent.Finish();

        var image = PdfImage.FromPixels(Enumerable.Range(0, 4 * 4 * 3).Select(i => (byte)(i * 5)).ToArray(), 4, 4, PdfPixelFormat.Rgb24);
        var content = first.BeginContent();
        content.SetFillColor(PdfColor.FromRgb(0, 0, 0));
        content.BeginText().SetFont(PdfStandardFont.TimesRoman, 14).MoveText(72, 720).ShowText("Times roman text with (parentheses) and \\ slashes").EndText();
        content.BeginText().SetFont(PdfStandardFont.Courier, 10).MoveText(72, 700).ShowText("Courier text").NextLine().ShowText("second line").EndText();
        if (fontData != null)
        {
            var embedded = PdfEmbeddedFont.Load(fontData);
            content.BeginText().SetFont(embedded, 12).MoveText(72, 660).ShowText("Embedded TrueType AVATAR Tom ffi", true).EndText();
        }

        if (cffData != null)
        {
            var embedded = PdfEmbeddedFont.Load(cffData);
            content.BeginText().SetFont(embedded, 12).MoveText(72, 640).ShowText("Embedded CFF font text", true).EndText();
        }

        content.SaveState().Translate(300, 500).Rotate(15).Scale(1.5, 1).Circle(0, 0, 30).Stroke().RestoreState();
        content.MoveTo(10, 10).CurveTo(20, 40, 50, 40, 60, 10).LineTo(60, 60).ClosePath().Fill();
        content.DrawImage(image, 100, 400, 64, 64);
        content.DrawForm(form, 200, 400);
        content.SaveState().Rectangle(0, 0, 300, 300).Clip().EndPath().RestoreState();
        content.BeginMarkedContent(PdfName.Of("Artifact")).Rectangle(5, 5, 5, 5).Fill().EndMarkedContent();
        content.Finish();

        first.AddLinkAnnotation(new PdfRectangle(72, 600, 200, 620), new Uri("https://example.org/"), "Example");
        first.AddLinkAnnotation(new PdfRectangle(72, 560, 200, 580), PdfDestinationTarget.Named("second"), "Jump");
        first.AddTextAnnotation(new PdfRectangle(400, 700, 420, 720), "Note");
        first.AddHighlightAnnotation([new PdfQuadrilateral((72, 717), (200, 717), (200, 731), (72, 731))], "Highlight");
        first.AddFreeTextAnnotation(new PdfRectangle(300, 600, 400, 640), "Free text");

        var next = second.BeginContent();
        next.BeginText().SetFont(PdfStandardFont.HelveticaBold, 18).MoveText(72, 760).ShowText("Second page").EndText();
        next.Finish();

        document.SetXmpMetadata("<?xpacket begin='\uFEFF' id='W5M0MpCehiHzreSzNTczkc9d'?><x:xmpmeta xmlns:x='adobe:ns:meta/'><rdf:RDF xmlns:rdf='http://www.w3.org/1999/02/22-rdf-syntax-ns#'><rdf:Description rdf:about='' xmlns:dc='http://purl.org/dc/elements/1.1/'><dc:title><rdf:Alt><rdf:li xml:lang='x-default'>Seed</rdf:li></rdf:Alt></dc:title></rdf:Description></rdf:RDF></x:xmpmeta><?xpacket end='w'?>");
        document.EmbeddedFileBuilder.Add("note.txt", "embedded file"u8.ToArray(), new PdfEmbeddedFileOptions { MediaType = "text/plain" });
        return document;
    }

    /// <summary>
    ///     Builds a tagged document: headings, paragraphs, and a link, with the structure tree.
    /// </summary>
    /// <param name="fontData">A TrueType font, or null for a standard font.</param>
    /// <returns>The document.</returns>
    public static PdfDocument Tagged(byte[]? fontData)
    {
        var document = PdfDocument.Create();
        document.Language = "en";
        PdfFont font = fontData != null ? PdfEmbeddedFont.Load(fontData) : PdfStandardFont.Helvetica;
        var page = document.AddPage(PdfPageSize.Letter);
        var structure = document.StructureBuilder;
        var content = page.BeginContent();
        using (var root = structure.BeginElement(PdfStandardStructureType.Document))
        {
            using (var heading = root.BeginChild(PdfStandardStructureType.H1))
            using (content.Tag(heading))
            {
                content.BeginText().SetFont(font, 20).MoveText(72, 720).ShowText("Heading", true).EndText();
            }

            using (var paragraph = root.BeginChild(PdfStandardStructureType.P))
            using (content.Tag(paragraph))
            {
                content.BeginText().SetFont(font, 11).MoveText(72, 690).ShowText("A tagged paragraph of text.", true).EndText();
            }

            using (var list = root.BeginChild(PdfStandardStructureType.L))
            {
                for (var i = 0; i < 2; i++)
                {
                    using var item = list.BeginChild(PdfStandardStructureType.LI);
                    using var body = item.BeginChild(PdfStandardStructureType.LBody);
                    using (content.Tag(body))
                    {
                        content.BeginText().SetFont(font, 11).MoveText(90, 660 - (i * 16)).ShowText($"Item {i}", true).EndText();
                    }
                }
            }
        }

        content.Finish();
        structure.EnablePdfUa("Tagged seed");
        return document;
    }

    /// <summary>
    ///     Appends an incremental update (a new page and a changed title) to a saved document.
    /// </summary>
    /// <param name="original">The bytes of the document.</param>
    /// <returns>The bytes of the document with the update appended.</returns>
    public static byte[] Incremental(byte[] original)
    {
        using var document = PdfDocument.Open(original);
        document.Info.Title = "Updated";
        var page = document.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Appended").EndText();
        content.Finish();
        using var output = new MemoryStream();
        document.Save(output, new PdfSaveOptions { Mode = PdfSaveMode.Incremental, CompressStreams = false });
        return output.ToArray();
    }

    /// <summary>
    ///     Saves a document and disposes it.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="options">The save options.</param>
    /// <returns>The bytes.</returns>
    public static byte[] Save(PdfDocument document, PdfSaveOptions options)
    {
        using (document)
        {
            return document.ToArray(options);
        }
    }
}
