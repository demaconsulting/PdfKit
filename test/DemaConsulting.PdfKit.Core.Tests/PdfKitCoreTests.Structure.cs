using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of tagged PDF structure: reading the structure tree, linking it to page content, the logical
///     reading order, the usability verdict, and the bounds on hostile trees.
/// </summary>
/// <remarks>
///     Like the other system tests, each test uses only the public API on whole PDF files: tagged documents built with
///     PdfKit's content builder (which writes marked content with MCIDs) and given their structure tree through the
///     object model (<see cref="TestStructureBuilder"/>, since PdfKit writes no structure), saved, and read back; and
///     hostile files from the independent <see cref="TaggedTestFile"/>.
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves that the structure tree of a built tagged document is read after saving and reopening: mark
    ///     information, elements in order with roles, properties, and attributes, and lookups by identifier.
    /// </summary>
    [Fact]
    public void PdfKitCore_StructureTree_BuiltTaggedDocument_SavedAndReopened()
    {
        // Arrange: a built two-page report with a role-mapped heading, a figure with a description, and a table cell
        using var built = PdfDocument.Create();
        var first = built.AddPage(PdfPageSize.A4);
        var second = built.AddPage(PdfPageSize.A4);
        first.BeginContent()
            .BeginMarkedContent(new PdfName("Title"), 0)
            .BeginText().SetFont(PdfStandardFont.HelveticaBold, 18).MoveText(72, 760).ShowText("Report").EndText()
            .EndMarkedContent()
            .Finish();
        second.BeginContent()
            .BeginMarkedContent(new PdfName("TD"), 0)
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("42").EndText()
            .EndMarkedContent()
            .Finish();
        var structure = new TestStructureBuilder(built);
        structure.Root["RoleMap"] = new PdfDictionary { ["Title"] = new PdfName("H1") };
        var root = structure.Element(null, "Document", first, new PdfDictionary { ["Lang"] = PdfString.FromText("en") });
        var title = structure.Element(root, "Title", entries: new PdfDictionary { ["ID"] = PdfString.FromText("t") });
        structure.Mcid(title, 0);
        structure.Element(root, "Figure", entries: new PdfDictionary { ["Alt"] = PdfString.FromText("Logo") });
        var table = structure.Element(root, "Table", second);
        var row = structure.Element(table, "TR");
        structure.Mcid(structure.Element(row, "TD", entries: new PdfDictionary { ["A"] = new PdfDictionary { ["O"] = new PdfName("Table"), ["ColSpan"] = new PdfInteger(2) } }), 0);
        structure.Root["IDTree"] = new PdfDictionary { ["Names"] = new PdfArray([PdfString.FromText("t"), title]) };
        structure.Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: read the tree
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var elements = tree.EnumerateElements().ToList();

        // Assert: tagged, every element in tree order with its standard type and properties
        Assert.True(tree.IsTagged);
        Assert.True(tree.IsUsable);
        Assert.Equal(["Document", "H1", "Figure", "Table", "TR", "TD"], elements.Select(element => element.StandardType?.Value));
        Assert.Equal(1, elements[1].HeadingLevel);
        Assert.Equal("Logo", elements[2].AlternateDescription);
        Assert.Equal(("en", 1), (elements[5].EffectiveLanguage, elements[5].Page?.Index));
        Assert.Equal(2, elements[5].ColSpan);
        Assert.Same(elements[1], tree.FindById("t"));
        Assert.Equal(2, tree.ContentReferenceCount);
        Assert.Empty(tree.Issues);
    }

    /// <summary>
    ///     Proves that a built tagged document links its structure to the content of each page after saving: a
    ///     paragraph continued across two pages, a figure's image, a link's text and annotation, the header artifacts,
    ///     and the way back from letters and annotations to their elements.
    /// </summary>
    [Fact]
    public void PdfKitCore_StructureContent_LettersImagesAnnotationsLinked()
    {
        // Arrange: page 1 with a header artifact, a paragraph start, and a link; page 2 with the paragraph end and an
        // image; a link annotation on page 1
        using var built = PdfDocument.Create();
        var first = built.AddPage(PdfPageSize.A4);
        var second = built.AddPage(PdfPageSize.A4);
        var header = new PdfDictionary { ["Type"] = new PdfName("Pagination"), ["Subtype"] = new PdfName("Header") };
        first.BeginContent()
            .BeginMarkedContent(new PdfName("Artifact"), header)
            .BeginText().SetFont(PdfStandardFont.Helvetica, 9).MoveText(72, 810).ShowText("Page 1").EndText()
            .EndMarkedContent()
            .BeginMarkedContent(new PdfName("P"), 0)
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 60).ShowText("Split ").EndText()
            .EndMarkedContent()
            .BeginMarkedContent(new PdfName("Link"), 1)
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("site").EndText()
            .EndMarkedContent()
            .Finish();
        second.BeginContent()
            .BeginMarkedContent(new PdfName("P"), 0)
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 760).ShowText("text").EndText()
            .EndMarkedContent()
            .BeginMarkedContent(new PdfName("Figure"), 1)
            .DrawImage(PdfImage.FromPixels([0, 128, 255], 1, 1, PdfPixelFormat.Rgb24), 72, 600, 40, 40)
            .EndMarkedContent()
            .Finish();
        var annotation = built.AddObject(new PdfDictionary
        {
            [PdfName.Type] = new PdfName("Annot"),
            [PdfName.Subtype] = new PdfName("Link"),
            ["Rect"] = new PdfArray([new PdfInteger(72), new PdfInteger(695), new PdfInteger(100), new PdfInteger(712)]),
            [PdfName.StructParent] = new PdfInteger(2),
        });
        first.Dictionary["Annots"] = new PdfArray([annotation]);
        var structure = new TestStructureBuilder(built);
        var root = structure.Element(null, "Document", first);
        var paragraph = structure.Element(root, "P");
        structure.Mcr(paragraph, 0, first).Mcr(paragraph, 0, second);
        var link = structure.Element(root, "Link");
        structure.Mcid(link, 1).Objr(link, annotation);
        structure.Mcid(structure.Element(root, "Figure", second), 1);
        structure.ParentTree(2, link);
        structure.Finish();
        using var document = PdfDocument.Open(built.ToArray());
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Act: link both pages
        var page1 = PdfStructureContent.Link(tree, document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
        var page2 = PdfStructureContent.Link(tree, document.Pages[1], null, cancellationToken: TestContext.Current.CancellationToken);
        var elements = tree.Children[0].Elements.ToList();

        // Assert: the paragraph on both pages, the link's text and annotation, the figure's image, the artifact
        Assert.Equal("Split ", page1.GetText(elements[0]));
        Assert.Equal("text", page2.GetText(elements[0]));
        Assert.Equal("site", page1.GetText(elements[1]));
        Assert.Single(page1.GetAnnotations(elements[1]));
        Assert.Single(page2.GetImages(elements[2]));
        Assert.Equal("Page 1", Assert.Single(page1.Artifacts).Text);
        Assert.Equal(1.0, page1.Coverage.TextCoverage);

        // Assert: back from a letter of each page and from the annotation
        Assert.Same(elements[0], page2.FindElement(page2.Text.Letters[0]));
        Assert.Same(elements[1], page1.FindElement(page1.Annotations[0]));
        Assert.Same(elements[1], tree.FindElement(page1.Annotations[0]));
    }

    /// <summary>
    ///     Proves that the logical reading order of a built two-page document gives a converter what it needs: element
    ///     types in tree order (headings with levels, paragraphs, a list, a table, a figure with its description), the
    ///     text of each element across pages, and the header artifacts left out, enough to write an outline.
    /// </summary>
    [Fact]
    public void PdfKitCore_LogicalReadingOrder_MarkdownRelevantTypesAndText()
    {
        // Arrange: page 1 has a header artifact, the title, and the start of a paragraph; page 2 the paragraph's end,
        // a section heading, a list item, a table row, and a figure
        using var built = PdfDocument.Create();
        var first = built.AddPage(PdfPageSize.A4);
        var second = built.AddPage(PdfPageSize.A4);
        static void Text(PdfContentBuilder content, int mcid, string text, double y) =>
            content.BeginMarkedContent(new PdfName("Span"), mcid)
                .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, y).ShowText(text).EndText()
                .EndMarkedContent();
        var page1 = first.BeginContent()
            .BeginMarkedContent(new PdfName("Artifact"))
            .BeginText().SetFont(PdfStandardFont.Helvetica, 9).MoveText(72, 810).ShowText("Header").EndText()
            .EndMarkedContent();
        Text(page1, 0, "Guide", 760);
        Text(page1, 1, "Tagged PDF ", 60);
        page1.Finish();
        var page2 = second.BeginContent();
        Text(page2, 0, "keeps order.", 780);
        Text(page2, 1, "Usage", 740);
        Text(page2, 2, "-", 700);
        Text(page2, 3, "Read it", 700);
        Text(page2, 4, "Pages", 660);
        Text(page2, 5, "2", 660);
        page2.BeginMarkedContent(new PdfName("Figure"), 6)
            .DrawImage(PdfImage.FromPixels([9], 1, 1, PdfPixelFormat.Gray8), 72, 500, 30, 30)
            .EndMarkedContent()
            .Finish();
        var structure = new TestStructureBuilder(built);
        var root = structure.Element(null, "Document", first);
        structure.Mcid(structure.Element(root, "H1"), 0);
        var paragraph = structure.Element(root, "P");
        structure.Mcid(paragraph, 1).Mcr(paragraph, 0, second);
        var section = structure.Element(root, "Sect", second);
        structure.Mcid(structure.Element(section, "H2"), 1);
        var item = structure.Element(structure.Element(section, "L"), "LI");
        structure.Mcid(structure.Element(item, "Lbl"), 2);
        structure.Mcid(structure.Element(item, "LBody"), 3);
        var row = structure.Element(structure.Element(section, "Table"), "TR");
        structure.Mcid(structure.Element(row, "TH"), 4);
        structure.Mcid(structure.Element(row, "TD"), 5);
        structure.Mcid(structure.Element(section, "Figure", entries: new PdfDictionary { ["Alt"] = PdfString.FromText("Diagram") }), 6);
        structure.Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: read the logical structure and write an outline from it, as a converter would
        var logical = PdfLogicalStructure.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var outline = new List<string>();
        foreach (var element in logical.EnumerateElements())
        {
            switch (element.StandardType?.Value)
            {
                case "H1" or "H2":
                    outline.Add($"{new string('#', element.HeadingLevel!.Value)} {element.GetText()}");
                    break;
                case "P":
                    outline.Add(element.GetText());
                    break;
                case "LI":
                    outline.Add($"{element.Children[0].GetText()} {element.Children[1].GetText()}");
                    break;
                case "TR":
                    outline.Add($"| {string.Join(" | ", element.Children.Select(cell => cell.GetText()))} |");
                    break;
                case "Figure":
                    outline.Add($"![{element.AlternateDescription}]");
                    break;
            }
        }

        // Assert: the outline in logical order, the paragraph joined across pages, the header left out
        Assert.Equal(["# Guide", "Tagged PDF keeps order.", "## Usage", "- Read it", "| Pages | 2 |", "![Diagram]"], outline);
        Assert.Equal([0, 1], logical.EnumerateElements().First(element => element.StandardType?.Value == "P").PageIndexes);
        Assert.True(logical.IsUsable);
        Assert.False(logical.IsTruncated);
        Assert.Equal(1.0, logical.Coverage.TextCoverage);
    }

    /// <summary>
    ///     Proves the usability verdict on built documents: an untagged document and one whose tags are flagged as
    ///     suspect are not usable, a tagged one is.
    /// </summary>
    [Fact]
    public void PdfKitCore_StructureUsability_UntaggedSuspectAndTagged()
    {
        // Arrange: the same one-paragraph page without structure, with suspect structure, and with good structure
        static byte[] Build(bool tagged, bool suspects)
        {
            using var built = PdfDocument.Create();
            var page = built.AddPage(PdfPageSize.A4);
            page.BeginContent()
                .BeginMarkedContent(new PdfName("P"), 0)
                .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Text").EndText()
                .EndMarkedContent()
                .Finish();
            if (tagged)
            {
                var structure = new TestStructureBuilder(built);
                structure.Mcid(structure.Element(null, "P", page), 0);
                structure.Finish(suspects: suspects);
            }

            return built.ToArray();
        }

        using var untagged = PdfDocument.Open(Build(tagged: false, suspects: false));
        using var suspect = PdfDocument.Open(Build(tagged: true, suspects: true));
        using var tagged = PdfDocument.Open(Build(tagged: true, suspects: false));

        // Act: read the three trees
        var untaggedTree = PdfStructureTree.Read(untagged, null, cancellationToken: TestContext.Current.CancellationToken);
        var suspectTree = PdfStructureTree.Read(suspect, null, cancellationToken: TestContext.Current.CancellationToken);
        var taggedTree = PdfStructureTree.Read(tagged, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: only the good tree is usable; the suspect one still claims to be tagged
        Assert.Equal((false, false), (untaggedTree.IsTagged, untaggedTree.IsUsable));
        Assert.Equal((true, true, false), (suspectTree.IsTagged, suspectTree.MarkInfo.Suspects, suspectTree.IsUsable));
        Assert.Equal((true, true), (taggedTree.IsTagged, taggedTree.IsUsable));

        // Assert: the logical reading agrees, page by page
        Assert.False(PdfLogicalStructure.Read(untagged, null, cancellationToken: TestContext.Current.CancellationToken).IsUsable);
        Assert.False(PdfLogicalStructure.Read(suspect, null, cancellationToken: TestContext.Current.CancellationToken).Pages[0].IsUsable);
        var logical = PdfLogicalStructure.Read(tagged, null, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(logical.IsUsable);
        Assert.True(logical.Pages[0].IsUsable);
    }

    /// <summary>
    ///     Proves that a hostile tree (cycles, sharing, 10,000-level nesting, and a role-map cycle) is read within the
    ///     documented limits, reported, and judged unusable.
    /// </summary>
    [Fact]
    public void PdfKitCore_StructureLimits_HostileTree_Bounded()
    {
        // Arrange: a Sect listing itself, a Div sharing it, a role-map cycle, and a 10,000-deep chain
        const int Levels = 10_000;
        using var document = TaggedTestFile.Open(
            "/MarkInfo << /Marked true >> /StructTreeRoot << /RoleMap << /X /Y /Y /X >> /K [101 0 R 102 0 R << /S /X >> 1000 0 R] >>",
            1,
            builder =>
            {
                builder
                    .Object(101, "<< /S /Sect /K [101 0 R] >>")
                    .Object(102, "<< /S /Div /K [101 0 R] >>");
                for (var level = 0; level < Levels; level++)
                {
                    builder.Object(1000 + level, level + 1 < Levels ? $"<< /S /Div /K {1001 + level} 0 R >>" : "<< /S /P >>");
                }
            });

        // Act: read the tree
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: cut at the default depth, every defect reported, unusable
        Assert.Equal(3 + PdfStructureReadOptions.Default.MaxDepth, tree.ElementCount);
        Assert.True(tree.IsTruncated);
        Assert.False(tree.IsUsable);
        Assert.Contains(tree.Issues, issue => issue.Kind == PdfStructureIssueKind.CyclicElement);
        Assert.Contains(tree.Issues, issue => issue.Kind == PdfStructureIssueKind.SharedElement);
        Assert.Contains(tree.Issues, issue => issue.Kind == PdfStructureIssueKind.RoleMapCycle);
        Assert.Contains(tree.Issues, issue => issue.Kind == PdfStructureIssueKind.DepthExceeded);
    }
}
