using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Structure;

/// <summary>
///     Unit tests for the PdfStructureContent unit (with PdfArtifact, PdfStructureCoverage, and the content options).
/// </summary>
/// <remarks>
///     Tagged documents are written by hand with <see cref="TaggedTestFile"/> and opened by the Document subsystem; the
///     tree is read by <see cref="PdfStructureTree"/> and the page's content extracted by the Extraction subsystem.
///     These are the unit's documented dependencies.
/// </remarks>
public class PdfStructureContentTests
{
    /// <summary>
    ///     The page resources naming the test image and form.
    /// </summary>
    private const string Resources = "/XObject << /Im1 130 0 R /Fm1 110 0 R >>";

    /// <summary>
    ///     Content that draws the test image at (72, 500) with size 10 by 10.
    /// </summary>
    private const string DrawImage = "q 10 0 0 10 72 500 cm /Im1 Do Q\n";

    /// <summary>
    ///     Proves that the linked content carries the extraction issues of the page, that a token that is already
    ///     cancelled stops linking, and that the image pass adds only the limits the text pass did not report.
    /// </summary>
    [Fact]
    public void PdfStructureContent_Issues_PageIssuesAndCancellation()
    {
        // Arrange: a page with text and an unknown operator, its tree, and a cancelled token
        using var document = TaggedTestFile.Open(
            $"/StructTreeRoot << /K << /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >> >>",
            [TaggedTestFile.Tagged("P", 0, "A") + "foo\n"]);
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act: link the page, and try with the cancelled token
        var content = PdfStructureContent.Link(tree, document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Throws<OperationCanceledException>(() => PdfStructureContent.Link(tree, document.Pages[0], null, source.Token));

        // Assert: the issues are the page text's, with the unknown operator among them
        Assert.Equal(content.Text.Issues, content.Issues);
        Assert.Contains(content.Issues, issue => issue.Kind == PdfIssueKind.ContentOperation);

        // Act: combine the text issues with image-pass issues that repeat one limit and one defect, and add a limit and a
        // defect the text pass did not see
        var operations = new PdfIssue(PdfIssueKind.LimitReached, PdfIssueSeverity.Error, "operations") { LimitName = "MaxOperations", LimitValue = 5 };
        var images = new PdfIssue(PdfIssueKind.LimitReached, PdfIssueSeverity.Error, "images") { LimitName = "MaxImages", LimitValue = 7 };
        var syntax = new PdfIssue(PdfIssueKind.ContentSyntax, PdfIssueSeverity.Warning, "repeated defect");
        var later = syntax with { Message = "defect after the text pass stopped" };
        var combined = PdfStructureContent.CombineIssues([operations, syntax], [operations with { Message = "again" }, images, syntax, later]);

        // Assert: what the text pass reported is not repeated, and what only the image pass found is kept
        Assert.Equal([operations, syntax, images, later], combined);
    }

    /// <summary>
    ///     Proves that when the text pass stops at its text limit, the defects the image pass finds later in the content
    ///     are still reported, and that the ones both passes find are reported once.
    /// </summary>
    [Fact]
    public void PdfStructureContent_Link_TextLimitStopsEarly_KeepsLaterImagePassIssues()
    {
        // Arrange: a page whose text passes the limit, followed by an unknown operator the text pass never reaches
        using var document = TaggedTestFile.Open(
            $"/StructTreeRoot << /K << /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >> >>",
            [TaggedTestFile.Tagged("P", 0, "ABCDEF") + "foo\n"]);
        var tree = PdfStructureTree.Read(document, null, TestContext.Current.CancellationToken);
        var options = new PdfStructureContentOptions { Text = new PdfTextExtractionOptions { MaxTextLength = 2 } };

        // Act: link the page
        var content = PdfStructureContent.Link(tree, document.Pages[0], options, TestContext.Current.CancellationToken);

        // Assert: the text pass stopped before the operator, the linked issues still name it, and the limit appears once
        Assert.True(content.Text.IsTruncated);
        Assert.DoesNotContain(content.Text.Issues, issue => issue.Kind == PdfIssueKind.ContentOperation);
        Assert.Single(content.Issues, issue => issue.Kind == PdfIssueKind.ContentOperation);
        Assert.Single(content.Issues, issue => issue.Kind == PdfIssueKind.LimitReached && issue.LimitName == "MaxTextLength");
    }

    /// <summary>
    ///     Proves that the page's MCIDs link each element to its letters and images in content order, and that an
    ///     element's text joins its kids' text in logical order.
    /// </summary>
    [Fact]
    public void PdfStructureContent_Link_PageMcids_LettersAndImagesPerElement()
    {
        // Arrange: P "Hello" (MCID 0), P "World" (MCID 1), and a Figure image (MCID 2), listed in reverse order
        using var document = Open(
            "<< /S /Document /Pg {page0} /K [103 0 R 102 0 R 104 0 R] >>",
            TaggedTestFile.Tagged("P", 0, "Hello") + TaggedTestFile.Tagged("P", 1, "World", 680) + "/Figure << /MCID 2 >> BDC " + DrawImage + "EMC\n",
            builder => builder
                .Object(102, "<< /S /P /K 0 >>")
                .Object(103, "<< /S /P /K 1 >>")
                .Object(104, "<< /S /Figure /K 2 >>"));
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Act: link the page
        var content = PdfStructureContent.Link(tree, document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
        var root = tree.Children[0];
        var (world, hello, figure) = ((PdfStructureElement)root.Kids[0], (PdfStructureElement)root.Kids[1], (PdfStructureElement)root.Kids[2]);

        // Assert: each element's content, and the logical order of the root's text
        Assert.Equal("Hello", string.Concat(content.GetLetters(hello).Select(letter => letter.Text)));
        Assert.Equal("World", content.GetText(world));
        Assert.Equal("WorldHello", content.GetText(root));
        Assert.Single(content.GetImages(figure));
        Assert.Empty(content.GetImages(hello));
        var mcr = Assert.IsType<PdfMarkedContentReference>(Assert.Single(hello.Kids));
        Assert.Same(content.GetLetters(mcr), content.GetLetters(mcr));
        Assert.Equal(5, content.GetLetters(mcr).Count);
        Assert.Same(document.Pages[0], content.Page);
        Assert.Same(tree, content.Tree);
    }

    /// <summary>
    ///     Proves that references to another page are linked only on that page.
    /// </summary>
    [Fact]
    public void PdfStructureContent_Link_McrOnOtherPage_NotLinkedHere()
    {
        // Arrange: a P with MCID 0 of page 1 ("A") and MCID 0 of page 2 ("B")
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K [101 0 R] >>",
            [TaggedTestFile.Tagged("P", 0, "A"), TaggedTestFile.Tagged("P", 0, "B")],
            builder => builder.Object(
                101,
                $"<< /S /P /K [<< /Type /MCR /MCID 0 /Pg {TaggedTestFile.PageRef(0)} >> << /Type /MCR /MCID 0 /Pg {TaggedTestFile.PageRef(1)} >>] >>"));
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var paragraph = tree.Children[0];

        // Act: link both pages
        var first = PdfStructureContent.Link(tree, document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
        var second = PdfStructureContent.Link(tree, document.Pages[1], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: each page gives its own part; the other page's reference gives nothing here
        Assert.Equal("A", first.GetText(paragraph));
        Assert.Equal("B", second.GetText(paragraph));
        Assert.Empty(first.GetLetters((PdfMarkedContentReference)paragraph.Kids[1]));
        Assert.Single(second.GetLetters((PdfMarkedContentReference)paragraph.Kids[1]));
    }

    /// <summary>
    ///     Proves that a marked-content reference into a form XObject is scoped to that form's MCIDs, not the page's,
    ///     and gives every draw of the form.
    /// </summary>
    [Fact]
    public void PdfStructureContent_Link_FormMcr_ScopedToStream()
    {
        // Arrange: page MCID 0 "Page", and a form drawn twice whose own MCID 0 shows "Form"
        using var document = Open(
            "<< /S /Document /Pg {page0} /K [<< /S /P /K 0 >> << /S /Note /K << /Type /MCR /MCID 0 /Stm 110 0 R >> >>] >>",
            TaggedTestFile.Tagged("P", 0, "Page") + "q /Fm1 Do Q q 1 0 0 1 0 -100 cm /Fm1 Do Q\n",
            formContent: TaggedTestFile.Tagged("Note", 0, "Form", 600));
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var root = tree.Children[0];

        // Act: link the page
        var content = PdfStructureContent.Link(tree, document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the page's MCID 0 and the form's MCID 0 are told apart; both draws of the form are linked
        Assert.Equal("Page", content.GetText(root.EnumerateElements().First()));
        Assert.Equal("FormForm", content.GetText(root.EnumerateElements().Last()));
        Assert.Empty(content.UnreferencedLetters);
    }

    /// <summary>
    ///     Proves that a form drawn inside a page sequence with an MCID, whose content has no MCIDs, belongs to that
    ///     page sequence.
    /// </summary>
    [Fact]
    public void PdfStructureContent_Link_PageMcidAroundForm_FormContentToPageMcid()
    {
        // Arrange: a page sequence with MCID 0 that draws a form showing "Inner" without marked content
        using var document = Open(
            "<< /S /P /Pg {page0} /K 0 >>",
            "/P << /MCID 0 >> BDC /Fm1 Do EMC\n",
            formContent: "BT /F1 12 Tf 72 600 Td (Inner) Tj ET\n");
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Act: link the page
        var content = PdfStructureContent.Link(tree, document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the form's text is the paragraph's
        Assert.Equal("Inner", content.GetText(tree.Children[0]));
        Assert.Equal(1.0, content.Coverage.TextCoverage);
    }

    /// <summary>
    ///     Proves that object references link an annotation, an image XObject drawn without marked content, and a
    ///     form XObject's content without MCIDs.
    /// </summary>
    [Fact]
    public void PdfStructureContent_Link_ObjrAnnotationAndImage_Linked()
    {
        // Arrange: a Link with text and its annotation, a Figure naming the image, and a Note naming the form
        using var document = Open(
            "<< /S /Document /Pg {page0} /K [<< /S /Link /K [0 << /Type /OBJR /Obj 120 0 R >>] >> " +
            "<< /S /Figure /K << /Type /OBJR /Obj 130 0 R >> >> << /S /Note /K << /Type /OBJR /Obj 110 0 R >> >>] >>",
            TaggedTestFile.Tagged("Link", 0, "here") + DrawImage + "/Fm1 Do\n",
            formContent: "BT /F1 12 Tf 72 600 Td (Note) Tj ET\n",
            annotations: true);
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var (link, figure, note) = (tree.Children[0].EnumerateElements().ElementAt(0), tree.Children[0].EnumerateElements().ElementAt(1), tree.Children[0].EnumerateElements().ElementAt(2));

        // Act: link the page
        var content = PdfStructureContent.Link(tree, document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the annotation, the image, and the form's text, each through its object reference
        var annotation = Assert.Single(content.Annotations);
        Assert.Same(annotation, content.GetAnnotation((PdfObjectReference)link.Kids[1]));
        Assert.Equal([annotation], content.GetAnnotations(link));
        Assert.Equal("here", content.GetText(link));
        Assert.Single(content.GetImages((PdfObjectReference)figure.Kids[0]));
        Assert.Single(content.GetImages(figure));
        Assert.Equal("Note", string.Concat(content.GetLetters((PdfObjectReference)note.Kids[0]).Select(letter => letter.Text)));
        Assert.Equal("Note", content.GetText(note));
        Assert.Empty(content.UnreferencedAnnotations);
        Assert.Empty(content.UnreferencedImages);
        Assert.Empty(content.EmptyReferences);
    }

    /// <summary>
    ///     Proves that letters, images, and annotations find their elements through the tree's references first and
    ///     the parent tree otherwise, and that artifacts find none.
    /// </summary>
    [Fact]
    public void PdfStructureContent_FindElement_LetterImageAnnotation_ForwardThenParentTree()
    {
        // Arrange: MCID 0 referenced by a P; MCID 1 only in the parent tree (its P has no kids); an artifact; an image in
        // MCID 2 of a Figure; an annotation only in the parent tree
        using var document = Open(
            "<< /S /Document /Pg {page0} /K [102 0 R 103 0 R 104 0 R] >>",
            TaggedTestFile.Tagged("P", 0, "A") + TaggedTestFile.Tagged("P", 1, "B", 680) +
            "/Artifact BMC BT /F1 12 Tf 72 40 Td (9) Tj ET EMC\n/Figure << /MCID 2 >> BDC " + DrawImage + "EMC\n",
            builder => builder
                .Object(102, "<< /S /P /K 0 >>")
                .Object(103, "<< /S /P /P 101 0 R >>")
                .Object(104, "<< /S /Figure /K 2 >>"),
            parentTree: "/ParentTree << /Nums [0 [102 0 R 103 0 R 104 0 R] 1 103 0 R] >>",
            annotations: true,
            annotationEntries: "/StructParent 1");
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var content = PdfStructureContent.Link(tree, document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
        var letters = content.Text.Letters;

        // Act: look up each piece of content
        var forward = content.FindElement(letters[0]);
        var throughParentTree = content.FindElement(letters[1]);
        var artifact = content.FindElement(letters[2]);
        var image = content.FindElement(Assert.Single(content.Images));
        var annotation = content.FindElement(Assert.Single(content.Annotations));

        // Assert: the referenced P; the P without kids found through the parent tree; nothing for the artifact; the
        // Figure; the annotation's element through its /StructParent
        Assert.Equal(new PdfObjectId(102, 0), forward?.ObjectId);
        Assert.Equal(new PdfObjectId(103, 0), throughParentTree?.ObjectId);
        Assert.Null(artifact);
        Assert.Equal(new PdfObjectId(104, 0), image?.ObjectId);
        Assert.Equal(new PdfObjectId(103, 0), annotation?.ObjectId);
        Assert.Contains(letters[1], content.UnreferencedLetters);
    }

    /// <summary>
    ///     Proves that artifacts are listed in content order with their type, subtype, bounding box, attachment, and
    ///     text, and that undeclared properties are absent.
    /// </summary>
    [Fact]
    public void PdfStructureContent_Artifacts_TypeSubtypeBBoxAttached()
    {
        // Arrange: a typed header artifact, then a bare artifact holding an image and text
        using var document = Open(
            "<< /S /P /Pg {page0} /K 0 >>",
            "/Artifact << /Type /Pagination /Subtype /Header /BBox [0 750 612 792] /Attached [/Top] >> BDC BT /F1 12 Tf 72 760 Td (Page 1) Tj ET EMC\n" +
            TaggedTestFile.Tagged("P", 0, "Body") + "/Artifact BMC " + DrawImage + "BT /F1 12 Tf 72 40 Td (x) Tj ET EMC\n");
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Act: link the page
        var content = PdfStructureContent.Link(tree, document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: two artifacts in content order with their properties
        Assert.Equal(2, content.Artifacts.Count);
        var header = content.Artifacts[0];
        Assert.Equal(("Pagination", "Header", "Page 1"), (header.Type?.Value, header.Subtype?.Value, header.Text));
        Assert.Equal(new PdfRectangle(0, 750, 612, 792), header.BoundingBox);
        Assert.Equal(["Top"], header.Attached.Select(edge => edge.Value));
        Assert.Equal(6, header.Letters.Count);
        var bare = content.Artifacts[1];
        Assert.Null(bare.Type);
        Assert.Null(bare.Subtype);
        Assert.Null(bare.BoundingBox);
        Assert.Empty(bare.Attached);
        Assert.Single(bare.Images);
        Assert.Equal("x", bare.Text);
        Assert.Equal("Body", content.GetText(tree.Children[0]));
    }

    /// <summary>
    ///     Proves that a huge <c>/Attached</c> array shared by thousands of artifacts gives each artifact only the
    ///     distinct valid edges among the first entries, so the artifacts cost the same whatever the array's length.
    /// </summary>
    [Fact]
    public void PdfStructureContent_Artifacts_SharedHugeAttached_Bounded()
    {
        // Arrange: 2,000 artifacts, each with its own inline property list naming one indirect /Attached array of
        // 100,000 entries that starts with a duplicate, a non-edge, and a number, and ends with an edge never read
        // and one artifact whose array lists all four edges before more entries
        const int Artifacts = 2_000;
        const int Entries = 100_000;
        var shared = "/Left /Left /Middle 7 /Top " + string.Join(' ', Enumerable.Repeat("/Top", Entries)) + " /Bottom";
        var content = new System.Text.StringBuilder("BT /F1 12 Tf 72 700 Td\n");
        for (var index = 0; index < Artifacts; index++)
        {
            content.Append("/Artifact << /Type /Pagination /Attached 150 0 R >> BDC (x) Tj EMC\n");
        }

        content.Append("/Artifact << /Attached [/Right /Bottom /Right /Top /Left /Bottom] >> BDC (y) Tj EMC\nET\n");
        content.Append(TaggedTestFile.Tagged("P", 0, "Body"));
        using var document = Open(
            "<< /S /P /Pg {page0} /K 0 >>",
            content.ToString(),
            builder => builder.Object(150, $"[{shared}]"));
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Act: link the page
        var linked = PdfStructureContent.Link(tree, document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: every shared-array artifact has Left and Top only; the last has the four edges once each
        Assert.Equal(Artifacts + 1, linked.Artifacts.Count);
        Assert.All(linked.Artifacts.Take(Artifacts), artifact => Assert.Equal(["Left", "Top"], artifact.Attached.Select(edge => edge.Value)));
        Assert.All(linked.Artifacts.Take(Artifacts), artifact => Assert.Equal("x", artifact.Text));
        Assert.Equal(["Right", "Bottom", "Top", "Left"], linked.Artifacts[^1].Attached.Select(edge => edge.Value));
        Assert.Equal("Body", linked.GetText(tree.Children[0]));
    }

    /// <summary>
    ///     Proves that the innermost of an artifact and an MCID sequence decides: an artifact inside tagged content is
    ///     an artifact, and tagged content inside an artifact is tagged.
    /// </summary>
    [Fact]
    public void PdfStructureContent_Artifacts_InnermostOfArtifactAndMcidDecides()
    {
        // Arrange: P (MCID 0) holding "A" and an artifact "B"; an artifact holding a Span (MCID 1) "C"
        using var document = Open(
            "<< /S /Document /Pg {page0} /K [<< /S /P /K 0 >> << /S /Span /K 1 >>] >>",
            "/P << /MCID 0 >> BDC BT /F1 12 Tf 72 700 Td (A) Tj ET /Artifact BMC BT /F1 12 Tf 72 680 Td (B) Tj ET EMC EMC\n" +
            "/Artifact BMC /Span << /MCID 1 >> BDC BT /F1 12 Tf 72 660 Td (C) Tj ET EMC EMC\n");
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Act: link the page
        var content = PdfStructureContent.Link(tree, document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: A and C tagged, B an artifact
        Assert.Equal("A", content.GetText(tree.Children[0].EnumerateElements().First()));
        Assert.Equal("C", content.GetText(tree.Children[0].EnumerateElements().Last()));
        Assert.Equal("B", Assert.Single(content.Artifacts).Text);
        Assert.Empty(content.UnreferencedLetters);
    }

    /// <summary>
    ///     Proves that content the tree misses is reported: letters with an MCID nobody references, letters without
    ///     marked content, an image, an annotation, and references that find nothing.
    /// </summary>
    [Fact]
    public void PdfStructureContent_Unreferenced_LettersImagesAnnotationsAndEmptyReferences()
    {
        // Arrange: see OpenPartlyTagged
        using var document = OpenPartlyTagged();
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Act: link the page
        var content = PdfStructureContent.Link(tree, document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: B and C unreferenced, the image and the annotation too, and the two empty references in tree order
        Assert.Equal("BC", string.Concat(content.UnreferencedLetters.Select(letter => letter.Text)));
        Assert.Single(content.UnreferencedImages);
        Assert.Single(content.UnreferencedAnnotations);
        Assert.Equal(2, content.EmptyReferences.Count);
        Assert.Equal(5, Assert.IsType<PdfMarkedContentReference>(content.EmptyReferences[0]).Mcid);
        Assert.IsType<PdfObjectReference>(content.EmptyReferences[1]);
    }

    /// <summary>
    ///     Proves the coverage counts: every letter and image counted once as referenced, artifact, or unreferenced,
    ///     the references and empty references, and the text coverage ratio.
    /// </summary>
    [Fact]
    public void PdfStructureContent_Coverage_CountsAndRatio()
    {
        // Arrange: see OpenPartlyTagged; and an untagged page without text
        using var document = OpenPartlyTagged();
        using var blank = TaggedTestFile.Open("/StructTreeRoot << >>", 1);

        // Act: link the pages
        var coverage = PdfStructureContent.Link(PdfStructureTree.Read(document, null, TestContext.Current.CancellationToken), document.Pages[0], null, TestContext.Current.CancellationToken).Coverage;
        var blankCoverage = PdfStructureContent.Link(PdfStructureTree.Read(blank, null, TestContext.Current.CancellationToken), blank.Pages[0], null, TestContext.Current.CancellationToken).Coverage;

        // Assert: four letters (A referenced, D an artifact, B and C not), one image unreferenced, three references
        // of which two are empty; one third of the real text covered; a page without text counts as covered
        Assert.Equal(new PdfStructureCoverage(4, 1, 1, 2, 1, 0, 0, 1, 3, 2), coverage);
        Assert.Equal(1.0 / 3, coverage.TextCoverage, 10);
        Assert.Equal(1.0, blankCoverage.TextCoverage);
        Assert.Equal(8, (coverage + coverage).LetterCount);
    }

    /// <summary>
    ///     Proves the text rules: an element's replacement text replaces its subtree, a marked-content replacement
    ///     span is written once (or not, as the options say), the alternate description is not substituted, and the
    ///     length limit cuts the text.
    /// </summary>
    [Fact]
    public void PdfStructureContent_GetText_ElementAndMarkedContentActualText()
    {
        // Arrange: an abbreviation "Dr." with /ActualText (Doctor), a span of "fi" with marked-content /ActualText
        // (FI), and a Figure with /Alt holding "X"
        using var document = Open(
            "<< /S /Document /Pg {page0} /K [<< /S /Span /ActualText (Doctor) /K [<< /S /Span /K 0 >>] >> << /S /Span /K 1 >> << /S /Figure /Alt (Chart) /K 2 >>] >>",
            TaggedTestFile.Tagged("Span", 0, "Dr.") +
            "/Span << /MCID 1 /ActualText (FI) >> BDC BT /F1 12 Tf 72 680 Td (f) Tj (i) Tj ET EMC\n" +
            TaggedTestFile.Tagged("Figure", 2, "X", 660));
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var root = tree.Children[0];
        var page = document.Pages[0];

        // Act: link with the default options, without replacement spans, and with a limit of 3
        var content = PdfStructureContent.Link(tree, page, null, cancellationToken: TestContext.Current.CancellationToken);
        var raw = PdfStructureContent.Link(tree, page, new PdfStructureContentOptions { Text = new PdfTextExtractionOptions { ApplyActualText = false } }, TestContext.Current.CancellationToken);
        var limited = PdfStructureContent.Link(tree, page, new PdfStructureContentOptions { Text = new PdfTextExtractionOptions { MaxTextLength = 3 } }, TestContext.Current.CancellationToken);
        var cut = limited.GetText(root, out var truncated);

        // Assert: the rules
        Assert.Equal("DoctorFIX", content.GetText(root));
        Assert.Equal("Doctor", content.GetText(root.EnumerateElements().First()));
        Assert.Equal("X", content.GetText(root.EnumerateElements().Last()));
        Assert.Equal("Doctor" + "fi" + "X", raw.GetText(root));
        Assert.Equal(("Doc", true), (cut, truncated));
        content.GetText(root, out var notTruncated);
        Assert.False(notTruncated);
    }

    /// <summary>
    ///     Proves that the caller's extraction results are used as given.
    /// </summary>
    [Fact]
    public void PdfStructureContent_Link_CallerExtractionResults_Used()
    {
        // Arrange: a tagged paragraph, extracted by the caller
        using var document = Open("<< /S /P /Pg {page0} /K 0 >>", TaggedTestFile.Tagged("P", 0, "Own"));
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var page = document.Pages[0];
        var text = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);
        var images = PdfImageExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);
        var annotations = page.GetAnnotations();

        // Act: link with the caller's results
        var content = PdfStructureContent.LinkExtracted(tree, page, text, images, annotations, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the same result objects, and the letters are the caller's
        Assert.Same(text, content.Text);
        Assert.Same(images, content.Images);
        Assert.Same(annotations, content.Annotations);
        Assert.Same(text.Letters[0], content.GetLetters(tree.Children[0])[0]);
        Assert.Equal("Own", content.GetText(tree.Children[0]));
    }

    /// <summary>
    ///     Proves that the linking phases after extraction poll the token: with the extraction results already in
    ///     hand and a token that is already cancelled, grouping the content and matching the references stop with the
    ///     standard cancellation exception, and a live token links the same results.
    /// </summary>
    [Fact]
    public void PdfStructureContent_LinkExtracted_CancelledToken_ThrowsInLinkingPhases()
    {
        // Arrange: a tagged paragraph extracted with a live token, and a cancelled token
        using var document = Open("<< /S /P /Pg {page0} /K 0 >>", TaggedTestFile.Tagged("P", 0, "Own"));
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var page = document.Pages[0];
        var text = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);
        var images = PdfImageExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);
        var annotations = page.GetAnnotations();
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        // Act / Assert: the grouping and matching stop; a live token links the same results
        Assert.Throws<OperationCanceledException>(() => PdfStructureContent.LinkExtracted(tree, page, text, images, annotations, cancelled.Token));
        var content = PdfStructureContent.LinkExtracted(tree, page, text, images, annotations, TestContext.Current.CancellationToken);
        Assert.Equal("Own", content.GetText(tree.Children[0]));
    }

    /// <summary>
    ///     Proves that a hostile fan-out of 100,000 references to one MCID shares one content list, counts the content
    ///     once in the element's letters and text, and reports no empty references.
    /// </summary>
    [Fact]
    public void PdfStructureContent_Link_HostileSharedMcidFanOut_ListsShared()
    {
        // Arrange: a P whose /K lists MCID 0 100,000 times; the page shows "Shared" in MCID 0
        const int FanOut = 100_000;
        using var document = Open(
            $"<< /S /P /Pg {{page0}} /K [{string.Join(' ', Enumerable.Repeat("0", FanOut))}] >>",
            TaggedTestFile.Tagged("P", 0, "Shared"));
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var paragraph = tree.Children[0];

        // Act: link the page
        var content = PdfStructureContent.Link(tree, document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: one shared list, the content counted once, every reference found content
        var first = content.GetLetters((PdfMarkedContentReference)paragraph.Kids[0]);
        var last = content.GetLetters((PdfMarkedContentReference)paragraph.Kids[^1]);
        Assert.Same(first, last);
        Assert.Equal(6, content.GetLetters(paragraph).Count);
        Assert.Equal("Shared", content.GetText(paragraph));
        Assert.Empty(content.EmptyReferences);
        Assert.Equal(FanOut, content.Coverage.ReferenceCount);
        Assert.Equal(1.0, content.Coverage.TextCoverage);
    }

    /// <summary>
    ///     Proves that invalid arguments are refused with the documented exceptions.
    /// </summary>
    [Fact]
    public void PdfStructureContent_Link_InvalidArguments_Throw()
    {
        // Arrange: a document, its tree and content, and a page of another document
        using var document = Open("<< /S /P /Pg {page0} /K 0 >>", TaggedTestFile.Tagged("P", 0, "x"));
        using var other = TaggedTestFile.Open(string.Empty, 1);
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var page = document.Pages[0];
        var content = PdfStructureContent.Link(tree, page, null, cancellationToken: TestContext.Current.CancellationToken);
        var text = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);

        // Act / Assert: nulls, a foreign page, and invalid text options
        Assert.Throws<ArgumentNullException>(() => PdfStructureContent.Link(null!, page, null, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => PdfStructureContent.Link(tree, null!, null, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => PdfStructureContent.LinkExtracted(tree, page, null!, [], [], cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => PdfStructureContent.LinkExtracted(tree, page, text, null!, [], cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => PdfStructureContent.LinkExtracted(tree, page, text, [], null!, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => PdfStructureContent.Link(tree, other.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfStructureContent.Link(tree, page, new PdfStructureContentOptions { Text = new PdfTextExtractionOptions { MaxTextLength = -1 } }, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => content.GetLetters((PdfStructureElement)null!));
        Assert.Throws<ArgumentNullException>(() => content.GetText(null!));
        Assert.Throws<ArgumentNullException>(() => content.FindElement((PdfLetter)null!));
        Assert.Throws<ArgumentNullException>(() => content.GetAnnotation(null!));
    }

    /// <summary>
    ///     Opens a one-page tagged document with the test image (object 130) and form (object 110) in the page's
    ///     resources, and a structure tree root whose only kid is the given element (object 101).
    /// </summary>
    /// <param name="element">The root element in PDF syntax; <c>{page0}</c> stands for a reference to the page.</param>
    /// <param name="content">The page content.</param>
    /// <param name="objects">Adds further objects, or null.</param>
    /// <param name="formContent">The form's content, or null for none.</param>
    /// <param name="parentTree">The root's parent tree entry in PDF syntax, or an empty string.</param>
    /// <param name="annotations">Whether the page has a link annotation (object 120).</param>
    /// <param name="annotationEntries">Further entries of the annotation.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    private static PdfDocument Open(
        string element,
        string content,
        Action<PdfTestFileBuilder>? objects = null,
        string? formContent = null,
        string parentTree = "",
        bool annotations = false,
        string annotationEntries = "") =>
        TaggedTestFile.Open(
            "/MarkInfo << /Marked true >> /StructTreeRoot 100 0 R",
            [content],
            builder =>
            {
                builder
                    .Object(100, $"<< /Type /StructTreeRoot /K [101 0 R] {parentTree} >>")
                    .Object(101, element.Replace("{page0}", TaggedTestFile.PageRef(0), StringComparison.Ordinal))
                    .Stream(
                        110,
                        $"/Type /XObject /Subtype /Form /BBox [0 0 612 792] /Resources << /Font << /F1 {TaggedTestFile.FontObject} 0 R >> >>",
                        PdfTestFileBuilder.Latin1(formContent ?? string.Empty))
                    .Object(120, $"<< /Type /Annot /Subtype /Link /Rect [72 690 120 710] {annotationEntries} >>")
                    .Stream(130, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8", [0x80]);
                objects?.Invoke(builder);
            },
            [annotations ? "/StructParents 0 /Annots [120 0 R]" : "/StructParents 0"],
            Resources);

    /// <summary>
    ///     Opens a page that is partly tagged: "A" in MCID 0 (referenced), "B" in MCID 1 (not referenced), "C" without
    ///     marked content, "D" in an artifact, an image without marked content, and an annotation; the tree also
    ///     references MCID 5, which the page lacks, and an object that is neither an annotation nor drawn.
    /// </summary>
    /// <returns>The opened document; the caller disposes it.</returns>
    private static PdfDocument OpenPartlyTagged() =>
        Open(
            "<< /S /P /Pg {page0} /K [0 5 << /Type /OBJR /Obj 140 0 R >>] >>",
            TaggedTestFile.Tagged("P", 0, "A") + TaggedTestFile.Tagged("P", 1, "B", 680) +
            "BT /F1 12 Tf 72 660 Td (C) Tj ET\n/Artifact BMC BT /F1 12 Tf 72 40 Td (D) Tj ET EMC\n" + DrawImage,
            builder => builder.Object(140, "<< /Foo 1 >>"),
            annotations: true);
}
