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
[Collection(PredefinedCMapRegistry.CollectionName)]
public class StructureSubsystemTests
{
    /// <summary>
    ///     Proves that cancellation in the middle of the work stops it: a token cancelled while the content of a page is
    ///     being extracted stops the linking of that page, the reading of the logical structure of a page, and the
    ///     reading of a whole document, each with the standard cancellation exception and no result.
    /// </summary>
    [Fact]
    public void StructureSubsystem_Cancellation_DuringExtraction_Throws()
    {
        // Arrange: a page that draws a form with a CJK font whose predefined CMap is requested from a provider that
        // cancels the token when it is asked
        PdfPredefinedCMaps.Reset();
        try
        {
            using var document = TaggedTestFile.Open(
                $"/StructTreeRoot << /K << /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >> >>",
                [TaggedTestFile.Tagged("P", 0, "Hello") + "/Fm1 Do\n"],
                builder => builder.Stream(
                    110,
                    $"/Type /XObject /Subtype /Form /BBox [0 0 612 792] /Resources << /Font << {CancellingCMapProvider.CjkFontResource} >> >>",
                    PdfTestFileBuilder.Latin1("BT /Cjk 12 Tf 72 600 Td <00410042> Tj ET")),
                resources: "/XObject << /Fm1 110 0 R >>");
            var tree = PdfStructureTree.Read(document, null, TestContext.Current.CancellationToken);
            var page = document.Pages[0];

            // Act / Assert: each operation is cancelled by the provider while it extracts the page
            foreach (var operation in new Action<CancellationToken>[]
            {
                token => PdfStructureContent.Link(tree, page, null, token),
                token => PdfLogicalStructure.ReadPage(page, null, token),
                token => PdfLogicalStructure.Read(document, null, token),
            })
            {
                PdfPredefinedCMaps.Reset();
                using var source = new CancellationTokenSource();
                var provider = new CancellingCMapProvider(source);
                PdfPredefinedCMaps.Register(provider);
                Assert.Throws<OperationCanceledException>(() => operation(source.Token));
                Assert.Equal(1, provider.Requests);
            }
        }
        finally
        {
            PdfPredefinedCMaps.Reset();
        }
    }

    /// <summary>
    ///     Proves that the issues of a linked page include what only the image pass found without repeating what both
    ///     passes found, and that a logical page counts its glyphs without Unicode text: the text pass stops at its text
    ///     limit before an unknown operator that the image pass still meets, and both passes meet an earlier one.
    /// </summary>
    [Fact]
    public void StructureSubsystem_ExtractionIssues_ImagePassOnlyDefectsKeptOnceAndUnmappedCounted()
    {
        // Arrange: an unknown operator, tagged text longer than the text limit, and another unknown operator
        using var document = TaggedTestFile.Open(
            $"/StructTreeRoot << /K << /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >> >>",
            [$"bar\n{TaggedTestFile.Tagged("P", 0, "Hello")}foo\n"]);
        var tree = PdfStructureTree.Read(document, null, TestContext.Current.CancellationToken);
        var options = new PdfStructureContentOptions { Text = new PdfTextExtractionOptions { MaxTextLength = 2 } };

        // Act: link the page with the small text limit
        var content = PdfStructureContent.Link(tree, document.Pages[0], options, TestContext.Current.CancellationToken);

        // Assert: the text limit is reported once; the operator before the text is reported once, although both passes
        // met it; the operator after the text limit is only the image pass's
        var operators = content.Issues.Where(issue => issue.Kind == PdfExtractionIssueKind.ContentOperation).Select(issue => issue.Message).ToArray();
        Assert.Single(content.Issues, issue => issue.Kind == PdfExtractionIssueKind.LimitReached && issue.LimitName == "MaxTextLength");
        Assert.Single(operators, message => message.Contains("bar", StringComparison.Ordinal));
        Assert.Single(operators, message => message.Contains("foo", StringComparison.Ordinal));
        Assert.Equal(2, operators.Length);

        // Arrange: a page that draws a form with two glyphs of a CID font without ToUnicode
        const string CidFont =
            "<< /Type /Font /Subtype /Type0 /BaseFont /CidFont /Encoding /Identity-H /DescendantFonts [<< /Type /Font /Subtype /CIDFontType2 " +
            "/BaseFont /CidFont /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> >>] >>";
        using var unmappedDocument = TaggedTestFile.Open(
            $"/StructTreeRoot << /K << /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >> >>",
            [TaggedTestFile.Tagged("P", 0, "A") + "/Fm1 Do\n"],
            builder => builder.Stream(
                110,
                $"/Type /XObject /Subtype /Form /BBox [0 0 612 792] /Resources << /Font << /F2 {CidFont} >> >>",
                PdfTestFileBuilder.Latin1("BT /F2 12 Tf 72 600 Td <00070008> Tj ET")),
            resources: "/XObject << /Fm1 110 0 R >>");

        // Act: read the logical structure
        var logical = PdfLogicalStructure.Read(unmappedDocument, null, TestContext.Current.CancellationToken);

        // Assert: the unmapped glyphs are counted and reported once for the font
        Assert.Equal(2, logical.Pages[0].UnmappedGlyphCount);
        Assert.Equal(2, Assert.Single(logical.Pages[0].Issues, issue => issue.Kind == PdfExtractionIssueKind.UnmappedGlyphs).Count);
    }

    /// <summary>
    ///     Proves that a logical page of a tagged document reports the hidden glyphs of its page through the
    ///     subsystem's whole read — tree, linked content, and logical reading — and that a page without hidden text
    ///     reports none.
    /// </summary>
    [Fact]
    public void StructureSubsystem_HiddenText_LogicalPagesCountHiddenGlyphs()
    {
        // Arrange: page 1 has tagged visible text and invisible text in two glyphs; page 2 has tagged visible text only
        using var document = TaggedTestFile.Open(
            $"/StructTreeRoot << /K << /S /Document /K [<< /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >> << /S /P /Pg {TaggedTestFile.PageRef(1)} /K 0 >>] >> >>",
            [TaggedTestFile.Tagged("P", 0, "Visible") + "BT /F1 10 Tf 3 Tr 72 500 Td (xy) Tj ET\n", TaggedTestFile.Tagged("P", 0, "Clean")]);

        // Act: read the logical structure
        var structure = PdfLogicalStructure.Read(document, null, TestContext.Current.CancellationToken);

        // Assert: the hidden glyphs of page 1 with their reason, and none on page 2
        Assert.Equal(2, structure.Pages[0].HiddenGlyphCount);
        Assert.Equal(2, structure.Pages[0].HiddenGlyphReasonCounts[PdfHiddenReason.InvisibleRenderMode]);
        Assert.Equal(0, structure.Pages[1].HiddenGlyphCount);
    }

    /// <summary>
    ///     Proves that cancellation reaches every entry point of the subsystem: a token that is already cancelled stops
    ///     reading the tree, linking a page, and reading the logical structure of a document and of a page, and the same
    ///     calls with a live token give the structure and its issues.
    /// </summary>
    [Fact]
    public void StructureSubsystem_Cancellation_ReadAndLink()
    {
        // Arrange: a tagged page with an unknown operator, its tree, and a cancelled token
        using var document = TaggedTestFile.Open(
            $"/StructTreeRoot << /K << /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >> >>",
            [TaggedTestFile.Tagged("P", 0, "Hello") + "foo\n"]);
        var page = document.Pages[0];
        var tree = PdfStructureTree.Read(document, null, TestContext.Current.CancellationToken);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        // Act / Assert: each entry point throws the cancellation
        Assert.Throws<OperationCanceledException>(() => PdfStructureTree.Read(document, null, cancelled.Token));
        Assert.Throws<OperationCanceledException>(() => PdfStructureContent.Link(tree, page, null, cancelled.Token));
        Assert.Throws<OperationCanceledException>(() => PdfLogicalStructure.Read(document, null, cancelled.Token));
        Assert.Throws<OperationCanceledException>(() => PdfLogicalStructure.ReadPage(page, null, cancelled.Token));

        // Act: the same calls with a live token
        var token = TestContext.Current.CancellationToken;
        var content = PdfStructureContent.Link(tree, page, null, token);
        var logical = PdfLogicalStructure.Read(document, null, token);

        // Assert: the content and the logical page report the page's issues, and the text is read
        Assert.Contains(content.Issues, issue => issue.Kind == PdfExtractionIssueKind.ContentOperation);
        Assert.Equal(content.Issues.Select(issue => issue.Message), logical.Pages[0].Issues.Select(issue => issue.Message));
        Assert.Equal("Hello", logical.Elements[0].GetText());
    }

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
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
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
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Act: link the page
        var content = PdfStructureContent.Link(tree, document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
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
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Act: link the page and look the content up both ways
        var content = PdfStructureContent.Link(tree, document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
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
    ///     Proves that the logical reading order of a built document keeps the element types a converter needs (headings,
    ///     paragraphs, lists, tables, figures, links, notes, code, and quotations), in tree order, with their text.
    /// </summary>
    [Fact]
    public void StructureSubsystem_LogicalOrder_TypesAndTextPreserved()
    {
        // Arrange: one text sequence per leaf element, in a page order different from the tree order
        string[] texts = ["Title", "Intro", "1.", "Item", "Name", "Ada", "Note", "x = 1", "Quote", "Site"];
        using var built = PdfDocument.Create();
        var page = built.AddPage(PdfPageSize.A4);
        var builder = page.BeginContent();
        for (var index = texts.Length - 1; index >= 0; index--)
        {
            builder.BeginMarkedContent(new PdfName("Span"), index)
                .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 100 + (index * 40)).ShowText(texts[index]).EndText()
                .EndMarkedContent();
        }

        builder.BeginMarkedContent(new PdfName("Figure"), texts.Length)
            .DrawImage(PdfImage.FromPixels([0, 0, 0], 1, 1, PdfPixelFormat.Rgb24), 300, 500, 20, 20)
            .EndMarkedContent()
            .Finish();
        var structure = new TestStructureBuilder(built);
        var root = structure.Element(null, "Document", page);
        void Leaf(PdfReference parent, string type, int mcid) => structure.Mcid(structure.Element(parent, type), mcid);
        Leaf(root, "H1", 0);
        Leaf(root, "P", 1);
        var item = structure.Element(structure.Element(root, "L"), "LI");
        Leaf(item, "Lbl", 2);
        Leaf(item, "LBody", 3);
        var row = structure.Element(structure.Element(root, "Table"), "TR");
        Leaf(row, "TH", 4);
        Leaf(row, "TD", 5);
        Leaf(root, "Note", 6);
        Leaf(root, "Code", 7);
        Leaf(root, "BlockQuote", 8);
        Leaf(root, "Link", 9);
        structure.Mcid(structure.Element(root, "Figure", entries: new PdfDictionary { ["Alt"] = PdfString.FromText("Logo") }), texts.Length);
        structure.Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: read the logical structure
        var logical = PdfLogicalStructure.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var elements = logical.EnumerateElements().ToList();

        // Assert: every type in tree order, the leaves' text, the heading level, and the figure's image and description
        Assert.Equal(
            ["Document", "H1", "P", "L", "LI", "Lbl", "LBody", "Table", "TR", "TH", "TD", "Note", "Code", "BlockQuote", "Link", "Figure"],
            elements.Select(element => element.StandardType?.Value));
        Assert.Equal(1, elements[1].HeadingLevel);
        Assert.Equal(texts, elements.Where(element => element.Children.Count == 0 && element.Type.Value != "Figure").Select(element => element.GetText()));
        Assert.Equal(string.Concat(texts), logical.Elements[0].GetText());
        Assert.Equal(PdfLogicalContentKind.Image, Assert.Single(elements[^1].Content).Kind);
        Assert.Equal("Logo", elements[^1].AlternateDescription);
        Assert.True(logical.IsUsable);
    }

    /// <summary>
    ///     Proves the fallback decision: a page whose text the structure references is usable, a page with untagged text
    ///     is not, and an untagged document gives no elements and is not usable.
    /// </summary>
    [Fact]
    public void StructureSubsystem_Usability_FallbackDecision()
    {
        // Arrange: page 1 tagged, page 2 with untagged text; and the same pages without structure
        static PdfDocument Build(bool tagged)
        {
            using var built = PdfDocument.Create();
            var first = built.AddPage(PdfPageSize.A4);
            var second = built.AddPage(PdfPageSize.A4);
            first.BeginContent()
                .BeginMarkedContent(new PdfName("P"), 0)
                .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Tagged").EndText()
                .EndMarkedContent()
                .Finish();
            second.BeginContent()
                .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Untagged").EndText()
                .Finish();
            if (tagged)
            {
                var structure = new TestStructureBuilder(built);
                structure.Mcid(structure.Element(null, "P", first), 0);
                structure.Finish();
            }

            return PdfDocument.Open(built.ToArray());
        }

        using var tagged = Build(tagged: true);
        using var untagged = Build(tagged: false);

        // Act: read both documents and the tagged one's pages alone
        var taggedStructure = PdfLogicalStructure.Read(tagged, null, cancellationToken: TestContext.Current.CancellationToken);
        var untaggedStructure = PdfLogicalStructure.Read(untagged, null, cancellationToken: TestContext.Current.CancellationToken);
        var secondPage = PdfLogicalStructure.ReadPage(tagged.Pages[1], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: page 1 usable, page 2 not, the document not (6 of 14 letters); the untagged document has no elements
        Assert.Equal([true, false], taggedStructure.Pages.Select(page => page.IsUsable));
        Assert.Equal(6.0 / 14, taggedStructure.Coverage.TextCoverage, 10);
        Assert.False(taggedStructure.IsUsable);
        Assert.True(taggedStructure.Tree.IsUsable);
        Assert.False(secondPage.IsUsable);
        Assert.Empty(secondPage.Elements);
        Assert.False(untaggedStructure.IsTagged);
        Assert.Empty(untaggedStructure.Elements);
        Assert.False(untaggedStructure.IsUsable);
        Assert.Equal(0.0, untaggedStructure.Coverage.TextCoverage);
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
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var budgeted = PdfStructureTree.Read(document, new PdfStructureReadOptions { MaxNodes = 50 }, TestContext.Current.CancellationToken);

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
        var fanOutTree = PdfStructureTree.Read(fanOutDocument, null, cancellationToken: TestContext.Current.CancellationToken);
        var fanOut = PdfStructureContent.Link(fanOutTree, fanOutDocument.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: one shared content list, counted once in the element's text
        Assert.Equal("Shared", fanOut.GetText(fanOutTree.Children[0]));
        Assert.Equal(100_000, fanOut.Coverage.ReferenceCount);
        Assert.Empty(fanOut.EmptyReferences);
        Assert.Equal(PdfLogicalContentKind.Text, Assert.Single(PdfLogicalStructure.Read(fanOutDocument, null, cancellationToken: TestContext.Current.CancellationToken).Elements[0].Content).Kind);
    }
}
