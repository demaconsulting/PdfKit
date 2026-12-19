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
///     Creates the sample documents with the public API of DemaConsulting.PdfKit.Core only, the way a consumer such as
///     PrintMark does.
/// </summary>
/// <remarks>
///     The documents use fixed dates, fonts, images, and text, so the content does not depend on the machine. The class
///     is stateless and thread-safe.
/// </remarks>
internal static partial class SampleDocuments
{
    /// <summary>
    ///     The date written as the creation and modification date of every sample.
    /// </summary>
    private static readonly DateTimeOffset FixedDate = new(2026, 1, 15, 9, 30, 0, TimeSpan.Zero);

    /// <summary>
    ///     The text color of the samples, in the RGB color space of the output intent.
    /// </summary>
    private static readonly PdfColor Black = PdfColor.FromRgb(0, 0, 0);

    /// <summary>
    ///     Creates the tagged sample for PDF/A-3a and PDF/UA-1: headings, paragraphs, a table with header cells, figures
    ///     with an alternate description, a list, a link to a named destination, review annotations, an outline, page
    ///     labels, a TrueType and a CFF font, a JPEG and a PNG image, and the embedded Markdown source.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateTaggedPdfA3aUa1() => BuildTagged("PdfKit PDF/A-3a and PDF/UA-1 sample", true);

    /// <summary>
    ///     Builds the tagged sample that <see cref="CreateTaggedPdfA3aUa1"/> describes, with the choices the samples of
    ///     the other parts need.
    /// </summary>
    /// <param name="title">The document title.</param>
    /// <param name="withMarkdownSource">Whether the Markdown source is embedded as an associated file.</param>
    /// <param name="forPdfA1">Whether the document is made for PDF/A-1: PDF 1.4, none of the transparency that PDF/A-1 forbids (no review annotations, an opaque image), and no PDF/UA identification.</param>
    /// <returns>The bytes of the PDF/A-3a document.</returns>
    private static byte[] BuildTagged(string title, bool withMarkdownSource, bool forPdfA1 = false)
    {
        using var document = PdfDocument.Create();
        var body = SampleAssets.LoadTrueTypeFont();
        var heading = SampleAssets.LoadCffFont();
        var structure = document.StructureBuilder;
        document.Language = "en-US";
        Describe(document, title);
        if (forPdfA1)
        {
            document.Version = new Version(1, 4);
        }

        var first = document.AddPage(PdfPageSize.Letter);
        var second = document.AddPage(PdfPageSize.Letter);
        document.NamedDestinationBuilder.Add("details", PdfDestinationTarget.Position(second, 72, 740));
        var overview = document.OutlineBuilder.Add("Overview", PdfDestinationTarget.Fit(first), isOpen: true);
        var details = document.OutlineBuilder.Add("Details", PdfDestinationTarget.Named("details"));
        details.Add("Closing remarks", PdfDestinationTarget.Position(second, 72, 600));
        overview.Add("Table and figures", PdfDestinationTarget.Position(first, 72, 540));
        document.SetPageLabels(
        [
            new PdfPageLabelRange(0, PdfPageLabelStyle.LowerRoman, null, 1),
            new PdfPageLabelRange(1, PdfPageLabelStyle.DecimalArabic, null, 1),
        ]);

        var content = first.BeginContent();
        var next = second.BeginContent();
        content.SetFillColor(Black).SetStrokeColor(Black);
        next.SetFillColor(Black).SetStrokeColor(Black);
        using (var root = structure.BeginElement(PdfStandardStructureType.Document))
        {
            AddFirstPage(first, content, root, body, heading, forPdfA1);
            AddSecondPage(next, root, body, heading);
        }

        content.Finish();
        next.Finish();
        if (withMarkdownSource)
        {
            AddMarkdownSource(document);
        }

        if (!forPdfA1)
        {
            structure.EnablePdfUa(title);
        }

        document.EnablePdfA(PdfAConformance.A3a);
        return document.ToArray();
    }

    /// <summary>
    ///     Creates an untagged sample for PDF/A-3b or PDF/A-3u: text in a TrueType and a CFF font, a JPEG and a PNG image,
    ///     review annotations, a link, an outline, page labels, and the embedded Markdown source.
    /// </summary>
    /// <param name="conformance">The conformance level, <see cref="PdfAConformance.A3b"/> or <see cref="PdfAConformance.A3u"/>.</param>
    /// <param name="withStandardFont">
    ///     Whether the document also shows text in the standard font Helvetica, whose font program is not embedded, which
    ///     PDF/A forbids: the negative control that veraPDF must reject.
    /// </param>
    /// <returns>The bytes of the document.</returns>
    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded", Justification = "The link target is fixed sample data and is never fetched.")]
    public static byte[] CreateUntagged(PdfAConformance conformance, bool withStandardFont) =>
        BuildUntagged(conformance, withStandardFont, true, null, null);

    /// <summary>
    ///     Builds the untagged sample that <see cref="CreateUntagged"/> describes, with the choices the samples of the
    ///     other parts need.
    /// </summary>
    /// <param name="conformance">The PDF/A-3 level that PdfKit writes.</param>
    /// <param name="withStandardFont">Whether the document also shows text in the standard font Helvetica.</param>
    /// <param name="withMarkdownSource">Whether the Markdown source is embedded as an associated file.</param>
    /// <param name="title">The document title, or null for the title of the PDF/A-3 sample.</param>
    /// <param name="configure">Changes the document before it is saved, or null.</param>
    /// <param name="forPdfA1">Whether the document is made for PDF/A-1: PDF 1.4 and none of the transparency that PDF/A-1 forbids (review annotations and an image with a soft mask).</param>
    /// <returns>The bytes of the document.</returns>
    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded", Justification = "The link target is fixed sample data and is never fetched.")]
    private static byte[] BuildUntagged(PdfAConformance conformance, bool withStandardFont, bool withMarkdownSource, string? title, Action<PdfDocument>? configure, bool forPdfA1 = false)
    {
        using var document = PdfDocument.Create();
        var body = SampleAssets.LoadTrueTypeFont();
        var heading = SampleAssets.LoadCffFont();
        var level = conformance == PdfAConformance.A3u ? "3u" : "3b";
        Describe(document, title ?? (withStandardFont ? "PdfKit PDF/A-3b negative control" : $"PdfKit PDF/A-{level} sample"));
        if (forPdfA1)
        {
            // PDF/A-1 is based on PDF 1.4
            document.Version = new Version(1, 4);
        }

        var first = document.AddPage(PdfPageSize.A4);
        var second = document.AddPage(PdfPageSize.A4);
        document.OutlineBuilder.Add("First page", PdfDestinationTarget.Fit(first));
        document.OutlineBuilder.Add("Second page", PdfDestinationTarget.Position(second, 72, 700));
        document.SetPageLabels([new PdfPageLabelRange(0, PdfPageLabelStyle.DecimalArabic, null, 1)]);

        var content = first.BeginContent();
        content.SetFillColor(Black).SetStrokeColor(Black);
        content.BeginText().SetFont(heading, 22).MoveText(72, 760).ShowText("PdfKit untagged sample", true).EndText();
        const string line = "Text in a subset TrueType font with kerning, such as AVATAR and Tom.";
        content.BeginText().SetFont(body, 11).MoveText(72, 720).ShowText(line, true).EndText();
        content.DrawImage(SampleAssets.LoadJpegImage(), 72, 620, 96, 64);
        content.DrawImage(SampleAssets.LoadPngImage(), 200, 620, 96, 64);
        content.DrawImage(SampleAssets.CreatePixelImage(!forPdfA1), 330, 620, 64, 64);
        if (withStandardFont)
        {
            content.BeginText().SetFont(PdfStandardFont.Helvetica, 11).MoveText(72, 580).ShowText("Helvetica is not embedded.").EndText();
        }

        if (!forPdfA1)
        {
            // The appearance streams of review annotations use blend modes and alpha, which PDF/A-1 forbids
            var width = body.MeasureWidth(line, 11, true);
            first.AddHighlightAnnotation(
                [new PdfQuadrilateral((72, 717), (72 + width, 717), (72 + width, 731), (72, 731))],
                "Highlighted for review.",
                new PdfMarkupAnnotationOptions { Author = "Reviewer", Subject = "Review", Color = PdfColor.FromRgb(1, 1, 0), CreationDate = FixedDate, ModificationDate = FixedDate });
            first.AddTextAnnotation(
                new PdfRectangle(480, 715, 500, 735),
                "A note for the author.",
                new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { Author = "Reviewer", Subject = "Note", CreationDate = FixedDate, ModificationDate = FixedDate } });
        }

        first.AddLinkAnnotation(new PdfRectangle(72, 560, 200, 574), new Uri("https://github.com/demaconsulting/PdfKit"), "PdfKit on GitHub");
        content.Finish();

        var next = second.BeginContent();
        next.SetFillColor(Black).SetStrokeColor(Black);
        next.BeginText().SetFont(heading, 22).MoveText(72, 760).ShowText("Second page", true).EndText();
        next.BeginText().SetFont(body, 11).MoveText(72, 720).ShowText("More text in the TrueType font.", true).EndText();
        next.Finish();

        if (withMarkdownSource)
        {
            AddMarkdownSource(document);
        }

        configure?.Invoke(document);
        document.EnablePdfA(conformance);
        return document.ToArray();
    }

    /// <summary>
    ///     Sets the document information that PDF/A copies into the XMP metadata: the title, author, subject, keywords,
    ///     creator, and fixed dates.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="title">The title.</param>
    private static void Describe(PdfDocument document, string title)
    {
        document.Info.Title = title;
        document.Info.Author = "DEMA Consulting";
        document.Info.Subject = "Sample for the validation of PdfKit output with veraPDF";
        document.Info.Keywords = "PdfKit, PDF/A, PDF/UA, veraPDF";
        document.Info.Creator = "DemaConsulting.PdfKit.Samples";
        document.Info.CreationDate = FixedDate;
        document.Info.ModificationDate = FixedDate;
    }

    /// <summary>
    ///     Embeds the Markdown source as an associated file with the relationship Source.
    /// </summary>
    /// <param name="document">The document.</param>
    private static void AddMarkdownSource(PdfDocument document) =>
        document.EmbeddedFileBuilder.Add(
            SampleAssets.MarkdownFileName,
            SampleAssets.GetMarkdownBytes(),
            new PdfEmbeddedFileOptions
            {
                MediaType = "text/markdown",
                Description = "Markdown source of this document",
                ModificationDate = FixedDate,
                Relationship = PdfAssociatedFileRelationship.Source,
            });

    /// <summary>
    ///     Writes one tagged line of text.
    /// </summary>
    /// <param name="content">The content of the page.</param>
    /// <param name="element">The structure element that the text belongs to.</param>
    /// <param name="font">The font.</param>
    /// <param name="size">The font size.</param>
    /// <param name="x">The horizontal position.</param>
    /// <param name="y">The baseline.</param>
    /// <param name="text">The text.</param>
    private static void WriteTagged(PdfContentBuilder content, PdfStructureElementBuilder element, PdfFont font, double size, double x, double y, string text)
    {
        using (content.Tag(element))
        {
            content.BeginText().SetFont(font, size).MoveText(x, y).ShowText(text, true).EndText();
        }
    }

    /// <summary>
    ///     Writes the first page: a gradient banner (an artifact), a heading, a paragraph with review annotations, a
    ///     link, a table, three figures and a gradient figure, and a list.
    /// </summary>
    /// <param name="page">The first page.</param>
    /// <param name="content">The content of the first page.</param>
    /// <param name="root">The document element.</param>
    /// <param name="body">The TrueType body font.</param>
    /// <param name="heading">The CFF heading font.</param>
    /// <param name="forPdfA1">Whether the page is made for PDF/A-1: no review annotations and an opaque image.</param>
    private static void AddFirstPage(
        PdfPage page,
        PdfContentBuilder content,
        PdfStructureElementBuilder root,
        PdfFont body,
        PdfFont heading,
        bool forPdfA1)
    {
        // A decorative gradient bar above the heading: an artifact, not content of the structure tree
        var banner = PdfShading.Axial(
            (72, 0),
            (540, 0),
            [new PdfGradientStop(0, PdfColor.FromRgb(0.1, 0.3, 0.7)), new PdfGradientStop(1, PdfColor.FromRgb(0.5, 0.8, 0.9))]);
        using (content.Artifact(PdfArtifactType.Layout))
        {
            content.SaveState().Rectangle(72, 762, 468, 8).Clip().EndPath().PaintShading(banner).RestoreState();
        }

        using (var title = root.BeginChild(PdfStandardStructureType.H1))
        {
            WriteTagged(content, title, heading, 24, 72, 720, "PdfKit tagged sample");
        }

        const string paragraphText = "This paragraph is tagged, uses a subset TrueType font with kerning, and is reviewed.";
        using (var paragraph = root.BeginChild(PdfStandardStructureType.P))
        {
            WriteTagged(content, paragraph, body, 11, 72, 690, paragraphText);
        }

        if (!forPdfA1)
        {
            AddReviewAnnotations(page, root, body, paragraphText);
        }

        using (var paragraph = root.BeginChild(PdfStandardStructureType.P))
        {
            using var link = paragraph.BeginChild(PdfStandardStructureType.Link);
            var annotation = page.AddLinkAnnotation(new PdfRectangle(72, 656, 200, 670), PdfDestinationTarget.Named("details"), "Go to the details page");
            WriteTagged(content, link, body, 11, 72, 658, "Go to the details page");
            link.AddAnnotation(page, annotation);
        }

        AddTable(content, root, body, heading);
        AddFigures(content, root, body, !forPdfA1);
        AddList(content, root, body);
    }

    /// <summary>
    ///     Adds the highlight and text annotations that review the first paragraph, each in an <c>Annot</c> structure
    ///     element; their appearance streams use blend modes and alpha, which PDF/A-1 forbids.
    /// </summary>
    /// <param name="page">The first page.</param>
    /// <param name="root">The document element.</param>
    /// <param name="body">The TrueType body font.</param>
    /// <param name="paragraphText">The text of the paragraph that is highlighted.</param>
    private static void AddReviewAnnotations(PdfPage page, PdfStructureElementBuilder root, PdfFont body, string paragraphText)
    {
        var width = body.MeasureWidth(paragraphText, 11, true);
        var highlight = page.AddHighlightAnnotation(
            [new PdfQuadrilateral((72, 687), (72 + width, 687), (72 + width, 701), (72, 701))],
            "Highlighted for review.",
            new PdfMarkupAnnotationOptions { Author = "Reviewer", Subject = "Review", Color = PdfColor.FromRgb(1, 1, 0), CreationDate = FixedDate, ModificationDate = FixedDate });
        var note = page.AddTextAnnotation(
            new PdfRectangle(560, 690, 580, 710),
            "A note for the author.",
            new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { Author = "Reviewer", Subject = "Note", CreationDate = FixedDate, ModificationDate = FixedDate } });
        using (var element = root.BeginChild(PdfStandardStructureType.Annot))
        {
            element.AddAnnotation(page, highlight);
        }

        using (var element = root.BeginChild(PdfStandardStructureType.Annot))
        {
            element.AddAnnotation(page, note);
        }
    }

    /// <summary>
    ///     Writes a heading and a table with a header row; the cell borders are artifacts.
    /// </summary>
    /// <param name="content">The content of the page.</param>
    /// <param name="root">The document element.</param>
    /// <param name="body">The TrueType body font.</param>
    /// <param name="heading">The CFF heading font.</param>
    private static void AddTable(PdfContentBuilder content, PdfStructureElementBuilder root, PdfFont body, PdfFont heading)
    {
        using (var title = root.BeginChild(PdfStandardStructureType.H2))
        {
            WriteTagged(content, title, heading, 16, 72, 620, "A table");
        }

        string[][] rows = [["Item", "Quantity", "Price"], ["Widget", "4", "12.50"], ["Gadget", "2", "7.25"]];
        double[] columns = [72, 240, 360];
        using (var table = root.BeginChild(PdfStandardStructureType.Table))
        {
            for (var row = 0; row < rows.Length; row++)
            {
                using var tableRow = table.BeginChild(PdfStandardStructureType.TR);
                for (var column = 0; column < columns.Length; column++)
                {
                    using var cell = tableRow.BeginChild(row == 0 ? PdfStandardStructureType.TH : PdfStandardStructureType.TD);
                    if (row == 0)
                    {
                        cell.TableScope = PdfStructureTableScope.Column;
                    }

                    WriteTagged(content, cell, body, 11, columns[column], 596 - (row * 20), rows[row][column]);
                }
            }
        }

        using (content.Artifact())
        {
            content.SetLineWidth(0.5);
            for (var row = 0; row <= rows.Length; row++)
            {
                content.MoveTo(66, 612 - (row * 20)).LineTo(460, 612 - (row * 20)).Stroke();
            }
        }
    }

    /// <summary>
    ///     Writes four figures, a JPEG image, a PNG image, an image from pixels with a soft mask, and a rectangle
    ///     filled with a gradient, and a rectangle hatched with a tiling pattern, each with an alternate description.
    /// </summary>
    /// <param name="content">The content of the page.</param>
    /// <param name="root">The document element.</param>
    /// <param name="body">The TrueType body font.</param>
    /// <param name="withSoftMask">Whether the image from pixels has a soft mask (PDF/A-1 forbids it).</param>
    private static void AddFigures(PdfContentBuilder content, PdfStructureElementBuilder root, PdfFont body, bool withSoftMask)
    {
        using (var figure = root.BeginChild(PdfStandardStructureType.Figure))
        {
            figure.AlternateDescription = "A JPEG image with a gradient from black to red and from black to green.";
            using (content.Tag(figure))
            {
                content.DrawImage(SampleAssets.LoadJpegImage(), 72, 470, 96, 64);
            }
        }

        using (var figure = root.BeginChild(PdfStandardStructureType.Figure))
        {
            figure.AlternateDescription = "A PNG image with a gradient and a checkerboard of two color schemes.";
            using (content.Tag(figure))
            {
                content.DrawImage(SampleAssets.LoadPngImage(), 200, 470, 96, 64);
            }
        }

        using (var figure = root.BeginChild(PdfStandardStructureType.Figure))
        {
            figure.AlternateDescription = withSoftMask
                ? "A square image from pixels, a white-to-blue gradient that fades out toward the bottom."
                : "A square image from pixels, a white-to-blue gradient.";
            using (content.Tag(figure))
            {
                content.DrawImage(SampleAssets.CreatePixelImage(withSoftMask), 330, 470, 64, 64);
            }
        }

        using (var figure = root.BeginChild(PdfStandardStructureType.Figure))
        {
            figure.AlternateDescription = "A rectangle filled with a gradient from orange to purple.";
            using (content.Tag(figure))
            {
                // The gradient is the fill color (a shading pattern), placed over the rectangle by its matrix
                var gradient = PdfShading.Axial(
                    (0, 0),
                    (1, 0),
                    [new PdfGradientStop(0, PdfColor.FromRgb(1, 0.6, 0)), new PdfGradientStop(1, PdfColor.FromRgb(0.5, 0, 0.6))]);
                content.SaveState()
                    .SetFillShading(gradient, new PdfMatrix(100, 0, 0, 64, 430, 470))
                    .Rectangle(430, 470, 100, 64)
                    .Fill()
                    .RestoreState();
            }
        }

        using (var figure = root.BeginChild(PdfStandardStructureType.Figure))
        {
            figure.AlternateDescription = "A rectangle hatched with blue diagonal lines.";
            using (content.Tag(figure))
            {
                // A tiling pattern as the fill color: the cell is a diagonal line; the pattern is not artifact content
                var hatch = PdfTilingPattern.Colored(
                    PdfRectangle.FromSize(0, 0, 6, 6),
                    cell => cell.SetStrokeColor(PdfColor.FromRgb(0.1, 0.3, 0.7)).SetLineWidth(1).MoveTo(0, 0).LineTo(6, 6).Stroke());
                content.SaveState()
                    .SetFillPattern(hatch)
                    .Rectangle(72, 300, 160, 60)
                    .Fill()
                    .RestoreState();
            }
        }

        using var caption = root.BeginChild(PdfStandardStructureType.Caption);
        WriteTagged(content, caption, body, 10, 72, 450, "Figure 1: a JPEG image, a PNG image, an image from pixels, a gradient, and a hatch.");
    }

    /// <summary>
    ///     Writes a numbered list of three items, each with a label and a body.
    /// </summary>
    /// <param name="content">The content of the page.</param>
    /// <param name="root">The document element.</param>
    /// <param name="body">The TrueType body font.</param>
    private static void AddList(PdfContentBuilder content, PdfStructureElementBuilder root, PdfFont body)
    {
        string[] items = ["First item of the list.", "Second item of the list.", "Third item of the list."];
        using var list = root.BeginChild(PdfStandardStructureType.L);
        list.ListNumbering = PdfStructureListNumbering.Decimal;
        for (var index = 0; index < items.Length; index++)
        {
            var y = 420 - (index * 18);
            using var item = list.BeginChild(PdfStandardStructureType.LI);
            using (var label = item.BeginChild(PdfStandardStructureType.Lbl))
            {
                WriteTagged(content, label, body, 11, 72, y, $"{index + 1}.");
            }

            using var itemBody = item.BeginChild(PdfStandardStructureType.LBody);
            WriteTagged(content, itemBody, body, 11, 90, y, items[index]);
        }
    }

    /// <summary>
    ///     Writes the second page: the heading that the named destination and the outline lead to, and a paragraph.
    /// </summary>
    /// <param name="content">The content of the second page.</param>
    /// <param name="root">The document element.</param>
    /// <param name="body">The TrueType body font.</param>
    /// <param name="heading">The CFF heading font.</param>
    private static void AddSecondPage(PdfContentBuilder content, PdfStructureElementBuilder root, PdfFont body, PdfFont heading)
    {
        using (var title = root.BeginChild(PdfStandardStructureType.H1))
        {
            WriteTagged(content, title, heading, 24, 72, 720, "Details");
        }

        using var paragraph = root.BeginChild(PdfStandardStructureType.P);
        WriteTagged(content, paragraph, body, 11, 72, 690, "This page is the target of the named destination, the link, and the outline.");
    }
}
