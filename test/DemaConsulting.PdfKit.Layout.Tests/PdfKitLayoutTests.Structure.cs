using DemaConsulting.PdfKit.Layout.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     System tests for the tagged-structure path, its fallback to geometry, and the analysis of caller-extracted
///     letters.
/// </summary>
public partial class PdfKitLayoutTests
{
    /// <summary>
    ///     Proves that a tagged page is laid out from its structure: items in logical order (not content order) with
    ///     their structure types, heading levels, elements, figure descriptions, and artifacts as decorations.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_TaggedDocument_UsesStructureWithTypes()
    {
        // Arrange: a heading, a paragraph with an emphasized span, a figure, a table row, and a closing paragraph,
        // drawn in a different order than the structure lists them, and a footer artifact
        using var document = BuildTaggedArticle();

        // Act: analyze the document
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the structure path with the logical order and the structure types
        var page = Assert.Single(layout.Pages);
        Assert.True(layout.IsTagged);
        Assert.True(layout.UsedStructure);
        Assert.Equal(PdfLayoutSource.Structure, page.Source);
        Assert.Equal(1.0, page.Coverage!.Value.TextCoverage);
        Assert.Equal(["H1", "P", "Figure", "TD", "TD", "P"], page.Items.Select(item => item.StructureType!.Value));
        Assert.Equal([1, null, null, null, null, null], page.Items.Select(item => item.HeadingLevel));
        Assert.Equal("Introduction", page.Blocks[0].Text);
        Assert.Equal("The opening paragraph\nwith emphasized words", page.Blocks[1].Text);
        Assert.Equal(["Cell A", "Cell B"], page.Blocks.Where(block => block.StructureType!.Value == "TD").Select(block => block.Text));
        Assert.StartsWith("The closing", page.Blocks[^1].Text, StringComparison.Ordinal);
        Assert.All(page.Items, item => Assert.Same(item.StructureType, item.StructureElement!.StandardType));
        Assert.Equal([0, 1, 2, 3, 4, 5], page.Items.Select(item => item.ReadingIndex));
        var figure = Assert.Single(page.Figures);
        Assert.Equal(("Sales chart", "Q1"), (figure.AlternateDescription, figure.Text));
        Assert.NotNull(figure.Image);
        var footer = Assert.Single(page.Decorations);
        Assert.Equal((PdfLayoutDecorationKind.Footer, "Page 1"), (footer.Kind, footer.Text));
    }

    /// <summary>
    ///     Proves that a document written with the structure builder is laid out from its structure on every page: the
    ///     repeated header row of a table that continues on the second page is an artifact and appears once as a
    ///     decoration, not as table content, and the running header and footer are decorations.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_DocumentWrittenWithStructureBuilder_UsesStructureAndSkipsArtifacts()
    {
        // Arrange: a table with a header row and a data row on page 1, the header row repeated as an artifact and a
        // second data row on page 2, and a running header and footer on both pages
        using var built = PdfDocument.Create();
        var structure = built.StructureBuilder;
        var pages = new[] { built.AddPage(PdfPageSize.A4), built.AddPage(PdfPageSize.A4) };
        using (var table = structure.BeginElement(PdfStandardStructureType.Table))
        {
            for (var index = 0; index < pages.Length; index++)
            {
                var content = pages[index].BeginContent();
                using (content.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Header))
                {
                    Text(content, 72, 810, "Running header");
                }

                if (index == 0)
                {
                    using var headerRow = table.BeginChild(PdfStandardStructureType.TR);
                    using var headerCell = headerRow.BeginChild(PdfStandardStructureType.TH);
                    using (content.Tag(headerCell))
                    {
                        Text(content, 72, 700, "Item");
                    }
                }
                else
                {
                    using (content.Artifact(PdfArtifactType.Layout))
                    {
                        Text(content, 72, 700, "Item");
                    }
                }

                using (var row = table.BeginChild(PdfStandardStructureType.TR))
                {
                    using var cell = row.BeginChild(PdfStandardStructureType.TD);
                    using (content.Tag(cell))
                    {
                        Text(content, 72, 680, "Row " + (index + 1));
                    }
                }

                using (content.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Footer))
                {
                    Text(content, 72, 30, "Page " + (index + 1));
                }

                content.Finish();
            }
        }

        using var document = PdfDocument.Open(built.ToArray());

        // Act: analyze the document
        var layout = PdfLayoutAnalyzer.Analyze(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: both pages from structure; the table reads as one table of three rows without a second "Item"
        Assert.True(layout.UsedStructure);
        Assert.All(layout.Pages, page => Assert.Equal(PdfLayoutSource.Structure, page.Source));
        var cells = layout.Pages.SelectMany(page => page.Blocks).Select(block => block.Text).ToList();
        Assert.Equal(["Item", "Row 1", "Row 2"], cells);
        Assert.All(layout.Pages, page => Assert.Contains(page.Decorations, decoration => decoration is { Kind: PdfLayoutDecorationKind.Header, Text: "Running header" }));
        Assert.All(layout.Pages, page => Assert.Contains(page.Decorations, decoration => decoration.Text.StartsWith("Page ", StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Draws a line of text.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="x">The horizontal position.</param>
    /// <param name="y">The vertical position.</param>
    /// <param name="text">The text.</param>
    private static void Text(PdfContentBuilder content, double x, double y, string text) =>
        content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(x, y).ShowText(text).EndText();
    /// <summary>
    ///     Proves that pages without a usable structure fall back to geometry, page by page, and say so.
    /// </summary>
    [Fact]
    public void PdfKitLayout_Analyze_UntaggedAndPoorlyTaggedPages_FallBackToGeometry()
    {
        // Arrange: an untagged two-column page; a tagged document whose second page is mostly untagged; and a tagged
        // document whose tags are suspect
        using var untagged = LayoutTestDocuments.Build(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 700, 220, Leading, "RIGHT " + LayoutTestDocuments.Filler(110, 40))
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, "LEFT " + LayoutTestDocuments.Filler(111, 40)));
        using var partly = LayoutTestDocuments.BuildTagged(2, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("P", 0, content => content.Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 468, Leading, "TAGGED " + LayoutTestDocuments.Filler(112, 40)))
                .Finish();
            pages[1].BeginContent()
                .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 740, Leading, "Small"))
                .Paragraph(PdfStandardFont.Helvetica, Size, 320, 700, 220, Leading, "RIGHT " + LayoutTestDocuments.Filler(113, 40))
                .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, "LEFT " + LayoutTestDocuments.Filler(114, 40))
                .Finish();
            var root = structure.Element(null, "Document");
            structure.Mcid(structure.Element(root, "P", pages[0]), 0);
            structure.Mcid(structure.Element(root, "P", pages[1]), 0);
        });
        using var suspect = LayoutTestDocuments.BuildTagged(
            1,
            (pages, structure) =>
            {
                pages[0].BeginContent()
                    .Tagged("P", 0, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 700, Leading, "Suspect tags"))
                    .Finish();
                structure.Mcid(structure.Element(null, "P", pages[0]), 0);
            },
            suspects: true);

        // Act: analyze each document, and the partly tagged one by geometry only and page by page
        var plain = PdfLayoutAnalyzer.Analyze(untagged, null, cancellationToken: TestContext.Current.CancellationToken);
        var mixed = PdfLayoutAnalyzer.Analyze(partly, null, cancellationToken: TestContext.Current.CancellationToken);
        var forced = PdfLayoutAnalyzer.Analyze(partly, new PdfLayoutOptions { Mode = PdfLayoutMode.Geometry }, TestContext.Current.CancellationToken);
        var second = PdfLayoutAnalyzer.AnalyzePage(partly, 1, null, cancellationToken: TestContext.Current.CancellationToken);
        var doubted = PdfLayoutAnalyzer.Analyze(suspect, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: geometry for the untagged document, with column order and no coverage
        Assert.Equal((false, false), (plain.IsTagged, plain.UsedStructure));
        Assert.Equal(PdfLayoutSource.Geometry, plain.Pages[0].Source);
        Assert.Null(plain.Pages[0].Coverage);
        Assert.Equal(["LEFT", "RIGHT"], Starts(plain.Pages[0]));

        // Assert: structure for the tagged page and geometry for the poorly tagged one, with its coverage
        Assert.Equal([PdfLayoutSource.Structure, PdfLayoutSource.Geometry], mixed.Pages.Select(page => page.Source));
        Assert.True(mixed.UsedStructure);
        Assert.True(mixed.Pages[1].Coverage!.Value.TextCoverage < 0.9);
        Assert.Equal(["Small", "LEFT", "RIGHT"], Starts(mixed.Pages[1]));
        Assert.All(mixed.Pages[1].Items, item => Assert.Null(item.StructureType));
        Assert.Equal((1, PdfLayoutSource.Geometry), (second.PageIndex, second.Source));

        // Assert: geometry when asked for, and when the tags are suspect
        Assert.All(forced.Pages, page => Assert.Equal(PdfLayoutSource.Geometry, page.Source));
        Assert.Equal((true, false), (forced.IsTagged, forced.UsedStructure));
        Assert.Equal((true, PdfLayoutSource.Geometry), (doubted.IsTagged, doubted.Pages[0].Source));
    }

    /// <summary>
    ///     Proves that letters and images a caller extracted are analyzed exactly like the geometry path of the
    ///     analyzer.
    /// </summary>
    [Fact]
    public void PdfKitLayout_AnalyzeLetters_ExtractedLetters_SameAsAnalyze()
    {
        // Arrange: a two-column page with a figure and a footer artifact, and its letters and images extracted
        using var document = LayoutTestDocuments.Build(content => content
            .Paragraph(PdfStandardFont.Helvetica, Size, 72, 700, 220, Leading, "LEFT " + LayoutTestDocuments.Filler(120, 60))
            .Picture(320, 520, 200, 150)
            .Paragraph(PdfStandardFont.Helvetica, Size, 320, 500, 220, Leading, "RIGHT " + LayoutTestDocuments.Filler(121, 30))
            .Artifact("Footer", footer => footer.TextLines(PdfStandardFont.Helvetica, 9, 72, 30, 11, "Footer text")));
        var page = document.Pages[0];
        var letters = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Letters;
        var images = PdfImageExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);

        // Act: analyze the extracted letters with and without the images, and the document by geometry
        var fromLetters = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, images, null, cancellationToken: TestContext.Current.CancellationToken);
        var textOnly = PdfLayoutAnalyzer.AnalyzeLetters(page, letters, null, null, cancellationToken: TestContext.Current.CancellationToken);
        var analyzed = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Mode = PdfLayoutMode.Geometry }, TestContext.Current.CancellationToken).Pages[0];

        // Assert: the same items, decorations, and letters as the analyzer's own extraction
        Assert.Equal(PdfLayoutSource.Geometry, fromLetters.Source);
        Assert.Equal(Sequence(analyzed), Sequence(fromLetters));
        Assert.Equal(["LEFT", "FIGURE", "RIGHT"], Sequence(fromLetters));
        Assert.Equal(analyzed.GetText(), fromLetters.GetText());
        Assert.Equal(analyzed.Decorations.Select(decoration => decoration.Text), fromLetters.Decorations.Select(decoration => decoration.Text));
        Assert.Same(letters[0], fromLetters.Blocks[0].Letters[0]);
        Assert.Empty(textOnly.Figures);
        Assert.Equal(["LEFT", "RIGHT"], Sequence(textOnly));
    }

    /// <summary>
    ///     Builds the tagged article of the structure tests: a heading, a paragraph with a span, a figure with an
    ///     image and a label, a table row of two cells, and a closing paragraph, with a footer artifact. The content
    ///     draws the closing paragraph first and the heading after the paragraph, so content order and logical order
    ///     differ.
    /// </summary>
    /// <returns>The reopened document; the caller disposes it.</returns>
    internal static PdfDocument BuildTaggedArticle() =>
        LayoutTestDocuments.BuildTagged(1, (pages, structure) =>
        {
            pages[0].BeginContent()
                .Tagged("P", 3, content => content.Paragraph(PdfStandardFont.Helvetica, Size, 72, 300, 468, Leading, "The closing " + LayoutTestDocuments.Filler(130, 30)))
                .Tagged("P", 1, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 690, Leading, "The opening paragraph"))
                .Tagged("Span", 4, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 678, Leading, "with emphasized words"))
                .Tagged("H1", 0, content => content.TextLines(PdfStandardFont.HelveticaBold, 18, 72, 720, 20, "Introduction"))
                .Tagged("Figure", 2, content => content.Picture(72, 450, 200, 150).TextLines(PdfStandardFont.Helvetica, 8, 80, 460, 10, "Q1"))
                .Tagged("TD", 5, content => content.TextLines(PdfStandardFont.Helvetica, Size, 72, 400, Leading, "Cell A"))
                .Tagged("TD", 6, content => content.TextLines(PdfStandardFont.Helvetica, Size, 200, 400, Leading, "Cell B"))
                .Artifact("Footer", content => content.TextLines(PdfStandardFont.Helvetica, 9, 300, 30, 11, "Page 1"))
                .Finish();
            var root = structure.Element(null, "Document", pages[0]);
            structure.Mcid(structure.Element(root, "H1"), 0);
            var paragraph = structure.Element(root, "P");
            structure.Mcid(paragraph, 1);
            structure.Mcid(structure.Element(paragraph, "Span"), 4);
            structure.Mcid(structure.Element(root, "Figure", entries: new PdfDictionary { ["Alt"] = PdfString.FromText("Sales chart") }), 2);
            var row = structure.Element(structure.Element(root, "Table"), "TR");
            structure.Mcid(structure.Element(row, "TD"), 5);
            structure.Mcid(structure.Element(row, "TD"), 6);
            structure.Mcid(structure.Element(root, "P"), 3);
        });
}
