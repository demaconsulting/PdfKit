using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Structure;

/// <summary>
///     Subsystem tests for the Structure subsystem: reading the structure tree of tagged documents, resolving roles,
///     attributes, and inherited properties, and bounding the work of hostile trees.
/// </summary>
/// <remarks>
///     Tagged documents are built with PdfKit's content builder and fonts (Content and Fonts subsystems), their
///     structure added through the object model (<see cref="TestStructureBuilder"/>), saved, and reopened (Document
///     subsystem), or written by hand with <see cref="TaggedTestFile"/>. These are the subsystem's documented
///     dependencies; nothing is mocked.
/// </remarks>
public class StructureSubsystemTests
{
    /// <summary>
    ///     Proves that a built tagged document's tree is read after saving: producer types resolved through the role
    ///     map, class and own attributes combined, languages inherited, and elements found by identifier and through the
    ///     parent tree.
    /// </summary>
    [Fact]
    public void StructureSubsystem_RoleMapAttributesLanguage_Resolved()
    {
        // Arrange: a document in en-US with a Sect in de-DE holding a Heading1, a table cell with a class and own
        // attributes, and an ID tree
        using var built = PdfDocument.Create();
        var page = built.AddPage(PdfPageSize.A4);
        page.BeginContent()
            .BeginMarkedContent(new PdfName("Heading1"), 0)
            .BeginText().SetFont(PdfStandardFont.Helvetica, 18).MoveText(72, 760).ShowText("Title").EndText()
            .EndMarkedContent()
            .Finish();
        var structure = new TestStructureBuilder(built);
        structure.Root["RoleMap"] = new PdfDictionary { ["Heading1"] = new PdfName("H1"), ["Cell"] = new PdfName("TD") };
        structure.Root["ClassMap"] = new PdfDictionary { ["Wide"] = new PdfDictionary { ["O"] = new PdfName("Table"), ["ColSpan"] = new PdfInteger(2) } };
        var sect = structure.Element(null, "Sect", page, new PdfDictionary { ["Lang"] = PdfString.FromText("de-DE") });
        var heading = structure.Element(sect, "Heading1", entries: new PdfDictionary { ["ID"] = PdfString.FromText("h-1") });
        structure.Mcid(heading, 0);
        structure.Element(null, "Cell", page, new PdfDictionary
        {
            ["C"] = new PdfName("Wide"),
            ["A"] = new PdfDictionary { ["O"] = new PdfName("Table"), ["RowSpan"] = new PdfInteger(3) },
        });
        structure.Root["IDTree"] = new PdfDictionary { ["Names"] = new PdfArray([PdfString.FromText("h-1"), heading]) };
        structure.ParentTree(0, new PdfArray([heading]));
        page.Dictionary["StructParents"] = new PdfInteger(0);
        built.Catalog["Lang"] = PdfString.FromText("en-US");
        structure.Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: read the tree
        var tree = PdfStructureTree.Read(document);
        var headingElement = tree.FindById("h-1");
        var cell = tree.Children[1];

        // Assert: tagged and usable, roles resolved, languages inherited, attributes combined
        Assert.True(tree.IsTagged);
        Assert.True(tree.IsUsable);
        Assert.Equal(("Heading1", "H1", 1), (headingElement?.Type.Value, headingElement?.StandardType?.Value, headingElement?.HeadingLevel));
        Assert.Equal(("de-DE", "de-DE"), (tree.Children[0].Language, headingElement?.EffectiveLanguage));
        Assert.Equal(("TD", "en-US"), (cell.StandardType?.Value, cell.EffectiveLanguage));
        Assert.Equal((3, 2), (cell.RowSpan, cell.ColSpan));
        Assert.Equal(["Wide"], cell.Classes.Select(name => name.Value));
        Assert.Same(document.Pages[0], headingElement?.Page);
        Assert.Same(headingElement, tree.FindElement(document.Pages[0], 0));
        Assert.Empty(tree.Issues);
    }

    /// <summary>
    ///     Proves that a built tagged page links its structure to its content after saving: headings, paragraphs, and
    ///     a figure get their letters and image, the header artifact is typed, untagged text is reported, and the mark
    ///     information and elements are read.
    /// </summary>
    [Fact]
    public void StructureSubsystem_TaggedDocument_TreeLinkedToContent()
    {
        // Arrange: a page with a header artifact, an H1, a P, a Figure image, and an untagged page number
        using var built = PdfDocument.Create();
        var page = built.AddPage(PdfPageSize.A4);
        var header = new PdfDictionary { ["Type"] = new PdfName("Pagination"), ["Subtype"] = new PdfName("Header") };
        page.BeginContent()
            .BeginMarkedContent(new PdfName("Artifact"), header)
            .BeginText().SetFont(PdfStandardFont.Helvetica, 9).MoveText(72, 810).ShowText("Report").EndText()
            .EndMarkedContent()
            .BeginMarkedContent(new PdfName("H1"), 0)
            .BeginText().SetFont(PdfStandardFont.HelveticaBold, 18).MoveText(72, 760).ShowText("Intro").EndText()
            .EndMarkedContent()
            .BeginMarkedContent(new PdfName("P"), 1)
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 730).ShowText("Body").EndText()
            .EndMarkedContent()
            .BeginMarkedContent(new PdfName("Figure"), 2)
            .DrawImage(PdfImage.FromPixels([255, 0, 0], 1, 1, PdfPixelFormat.Rgb24), 72, 600, 50, 50)
            .EndMarkedContent()
            .BeginText().SetFont(PdfStandardFont.Helvetica, 9).MoveText(300, 30).ShowText("1").EndText()
            .Finish();
        var structure = new TestStructureBuilder(built);
        var root = structure.Element(null, "Document", page);
        structure.Mcid(structure.Element(root, "H1"), 0);
        structure.Mcid(structure.Element(root, "P"), 1);
        structure.Mcid(structure.Element(root, "Figure", entries: new PdfDictionary { ["Alt"] = PdfString.FromText("Red square") }), 2);
        structure.Finish();
        using var document = PdfDocument.Open(built.ToArray());
        var tree = PdfStructureTree.Read(document);

        // Act: link the page
        var content = PdfStructureContent.Link(tree, document.Pages[0]);
        var elements = tree.Children[0].Elements.ToList();

        // Assert: the tree, each element's content, the artifact, and the untagged page number
        Assert.True(tree.MarkInfo.Marked);
        Assert.Equal(["H1", "P", "Figure"], elements.Select(element => element.Type.Value));
        Assert.Equal("Intro", content.GetText(elements[0]));
        Assert.Equal("Body", content.GetText(elements[1]));
        Assert.Single(content.GetImages(elements[2]));
        Assert.Equal("Red square", elements[2].AlternateDescription);
        Assert.Equal("IntroBody", content.GetText(tree.Children[0]));
        var artifact = Assert.Single(content.Artifacts);
        Assert.Equal(("Pagination", "Header", "Report"), (artifact.Type?.Value, artifact.Subtype?.Value, artifact.Text));
        Assert.Equal("1", Assert.Single(content.UnreferencedLetters).Text);
        Assert.Equal(new PdfStructureCoverage(16, 9, 6, 1, 1, 1, 0, 0, 3, 0), content.Coverage);
    }

    /// <summary>
    ///     Proves that content in a form XObject with its own MCIDs and an annotation are linked in both directions:
    ///     from the elements to the content, and from the letters and annotation back to the elements, through the
    ///     tree's references and the parent tree.
    /// </summary>
    [Fact]
    public void StructureSubsystem_FormXObjectAndAnnotations_LinkedBothWays()
    {
        // Arrange: a form whose MCID 0 shows "Note", drawn on a page whose MCID 0 shows "Link"; a link annotation
        using var built = PdfDocument.Create();
        var page = built.AddPage(PdfPageSize.A4);
        var form = built.CreateFormXObject(new PdfRectangle(0, 0, 200, 50));
        form.BeginContent()
            .BeginMarkedContent(new PdfName("Note"), 0)
            .BeginText().SetFont(PdfStandardFont.Helvetica, 10).MoveText(0, 10).ShowText("Note").EndText()
            .EndMarkedContent()
            .Finish();
        page.BeginContent()
            .BeginMarkedContent(new PdfName("Link"), 0)
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Link").EndText()
            .EndMarkedContent()
            .DrawForm(form, 72, 400)
            .Finish();
        var annotation = built.AddObject(new PdfDictionary
        {
            [PdfName.Type] = new PdfName("Annot"),
            [PdfName.Subtype] = new PdfName("Link"),
            ["Rect"] = new PdfArray([new PdfInteger(72), new PdfInteger(695), new PdfInteger(110), new PdfInteger(712)]),
            [PdfName.StructParent] = new PdfInteger(2),
        });
        page.Dictionary["Annots"] = new PdfArray([annotation]);
        page.Dictionary[PdfName.StructParents] = new PdfInteger(0);
        ((PdfStream)built.Resolve(form.Reference)).Dictionary[PdfName.StructParents] = new PdfInteger(1);
        var structure = new TestStructureBuilder(built);
        var root = structure.Element(null, "Document", page);
        var link = structure.Element(root, "Link");
        structure.Mcid(link, 0).Objr(link, annotation);
        var note = structure.Element(root, "Note");
        structure.Mcr(note, 0, stream: form.Reference);
        structure.ParentTree(0, new PdfArray([link])).ParentTree(1, new PdfArray([note])).ParentTree(2, link);
        structure.Finish();
        using var document = PdfDocument.Open(built.ToArray());
        var tree = PdfStructureTree.Read(document);

        // Act: link the page and look the content up both ways
        var content = PdfStructureContent.Link(tree, document.Pages[0]);
        var (linkElement, noteElement) = (tree.Children[0].Elements.First(), tree.Children[0].Elements.Last());
        var letters = content.Text.Letters;

        // Assert: forward
        Assert.Equal("Link", content.GetText(linkElement));
        Assert.Equal("Note", content.GetText(noteElement));
        Assert.Same(Assert.Single(content.Annotations), Assert.Single(content.GetAnnotations(linkElement)));

        // Assert: backward, through the references and through the parent tree
        Assert.Same(linkElement, content.FindElement(letters[0]));
        Assert.Same(noteElement, content.FindElement(letters[^1]));
        Assert.Same(linkElement, content.FindElement(content.Annotations[0]));
        Assert.Same(noteElement, tree.FindElement(letters[^1]));
        Assert.Same(linkElement, tree.FindElement(content.Annotations[0]));
        Assert.Empty(content.UnreferencedLetters);
        Assert.Empty(content.UnreferencedAnnotations);
    }

    /// <summary>
    ///     Proves that hostile trees are read within bounds and reported: cycles through kids, shared elements, nesting
    ///     10,000 levels deep, a role-map cycle, and a node budget; that a missing parent tree gives no reverse
    ///     lookups; and that 100,000 references to one MCID share its content.
    /// </summary>
    [Fact]
    public void StructureSubsystem_HostileTrees_BoundedAndReported()
    {
        // Arrange: a root listing a cyclic Sect, a Div sharing it, a role-map cycle, and a 10,000-deep chain of Divs
        const int Levels = 10_000;
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /RoleMap << /A /B /B /A >> /K [101 0 R 102 0 R << /S /A >> 1000 0 R] >>",
            [TaggedTestFile.Tagged("P", 0, "x")],
            builder =>
            {
                builder
                    .Object(101, $"<< /S /Sect /Pg {TaggedTestFile.PageRef(0)} /K [101 0 R 0] >>")
                    .Object(102, "<< /S /Div /K [101 0 R] >>");
                for (var level = 0; level < Levels; level++)
                {
                    builder.Object(1000 + level, level + 1 < Levels ? $"<< /S /Div /K {1001 + level} 0 R >>" : "<< /S /P >>");
                }
            },
            ["/StructParents 0"]);

        // Act: read with the defaults and with a budget of 50 nodes
        var tree = PdfStructureTree.Read(document);
        var budgeted = PdfStructureTree.Read(document, new PdfStructureReadOptions { MaxNodes = 50 });

        // Assert: every defect reported, the depth cut at 256 levels, the tree truncated
        var kinds = tree.Issues.Select(issue => issue.Kind).ToHashSet();
        Assert.Superset(
            new HashSet<PdfStructureIssueKind>
            {
                PdfStructureIssueKind.CyclicElement,
                PdfStructureIssueKind.SharedElement,
                PdfStructureIssueKind.RoleMapCycle,
                PdfStructureIssueKind.DepthExceeded,
            },
            kinds);
        Assert.Equal(3 + 256, tree.ElementCount);
        Assert.True(tree.IsTruncated);
        Assert.False(tree.IsUsable);

        // Assert: the budget stops the read early and is reported; no parent tree means no reverse lookup
        Assert.True(budgeted.ElementCount < 50);
        Assert.Contains(budgeted.Issues, issue => issue.Kind == PdfStructureIssueKind.NodeLimitReached);
        Assert.Null(tree.FindElement(document.Pages[0], 0));

        // Act: a P listing MCID 0 100,000 times, linked to a page showing "Shared" in MCID 0
        using var fanOutDocument = TaggedTestFile.Open(
            $"/StructTreeRoot << /K << /S /P /Pg {TaggedTestFile.PageRef(0)} /K [{string.Join(' ', Enumerable.Repeat("0", 100_000))}] >> >>",
            [TaggedTestFile.Tagged("P", 0, "Shared")]);
        var fanOutTree = PdfStructureTree.Read(fanOutDocument);
        var fanOut = PdfStructureContent.Link(fanOutTree, fanOutDocument.Pages[0]);

        // Assert: one shared content list, counted once in the element's text
        Assert.Equal("Shared", fanOut.GetText(fanOutTree.Children[0]));
        Assert.Equal(100_000, fanOut.Coverage.ReferenceCount);
        Assert.Empty(fanOut.EmptyReferences);
    }
}
