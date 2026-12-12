using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Structure;

/// <summary>
///     Unit tests for the PdfStructureElement unit (with its kid types PdfStructureNode, PdfMarkedContentReference, and
///     PdfObjectReference).
/// </summary>
/// <remarks>
///     Elements are created by reading hand-written tagged documents (<see cref="TaggedTestFile"/>) with
///     <see cref="PdfStructureTree"/>, their only producer.
/// </remarks>
public class PdfStructureElementTests
{
    /// <summary>
    ///     Proves that the element's own text entries are read, including a string shared through a reference and a
    ///     UTF-16 string, and that absent entries are null.
    /// </summary>
    [Fact]
    public void PdfStructureElement_Properties_IdTitleAltActualTextExpansion()
    {
        // Arrange: a Figure with every entry, the alternate description shared with a second Figure, and a bare Span
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K [101 0 R 102 0 R 103 0 R] >>",
            1,
            builder => builder
                .Object(101, "<< /S /Figure /ID (fig-1) /T (Chart) /Alt 110 0 R /ActualText <FEFF00E9> /E (Figure one) >>")
                .Object(102, "<< /S /Figure /Alt 110 0 R >>")
                .Object(103, "<< /S /Span >>")
                .Object(110, "(A bar chart)"));

        // Act: read the elements
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var (figure, second, span) = (tree.Children[0], tree.Children[1], tree.Children[2]);

        // Assert: every entry of the first, the shared description, and nulls for the Span
        Assert.Equal("fig-1", figure.Id?.ToText());
        Assert.Equal("Chart", figure.Title);
        Assert.Equal("A bar chart", figure.AlternateDescription);
        Assert.Equal("\u00E9", figure.ActualText);
        Assert.Equal("Figure one", figure.Expansion);
        Assert.Equal("A bar chart", second.AlternateDescription);
        Assert.Null(span.Id);
        Assert.Null(span.Title);
        Assert.Null(span.AlternateDescription);
        Assert.Null(span.ActualText);
        Assert.Null(span.Expansion);
        Assert.Same(figure.Dictionary, document.Resolve(new PdfReference(101, 0)));
    }

    /// <summary>
    ///     Proves that the effective language is the element's own, else the nearest ancestor's, else the catalog's.
    /// </summary>
    [Fact]
    public void PdfStructureElement_Language_InheritedFromAncestorsAndCatalog()
    {
        // Arrange: catalog en-US; Sect de-DE -> P (none) -> Span fr; and a top-level P without a language
        using var document = TaggedTestFile.Open(
            "/Lang (en-US) /StructTreeRoot << /K [101 0 R 104 0 R] >>",
            1,
            builder => builder
                .Object(101, "<< /S /Sect /Lang (de-DE) /K [102 0 R] >>")
                .Object(102, "<< /S /P /K [103 0 R] >>")
                .Object(103, "<< /S /Span /Lang (fr) >>")
                .Object(104, "<< /S /P >>"));

        // Act: read the elements
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var elements = tree.EnumerateElements().ToList();

        // Assert: own and effective languages
        Assert.Equal(("de-DE", "de-DE"), (elements[0].Language, elements[0].EffectiveLanguage));
        Assert.Equal((null, "de-DE"), (elements[1].Language, elements[1].EffectiveLanguage));
        Assert.Equal(("fr", "fr"), (elements[2].Language, elements[2].EffectiveLanguage));
        Assert.Equal((null, "en-US"), (elements[3].Language, elements[3].EffectiveLanguage));
    }

    /// <summary>
    ///     Proves that the page of an element and of its content references is its own <c>/Pg</c>, else inherited from
    ///     the nearest ancestor.
    /// </summary>
    [Fact]
    public void PdfStructureElement_Page_InheritedByKids()
    {
        // Arrange: Document on page 1 -> [P (inherits) -> MCID 0, P on page 2 -> [MCID 0, MCR with its own page 1]]
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K [101 0 R] >>",
            2,
            builder => builder
                .Object(101, $"<< /S /Document /Pg {TaggedTestFile.PageRef(0)} /K [102 0 R 103 0 R] >>")
                .Object(102, "<< /S /P /K 0 >>")
                .Object(103, $"<< /S /P /Pg {TaggedTestFile.PageRef(1)} /K [0 << /Type /MCR /MCID 5 /Pg {TaggedTestFile.PageRef(0)} >>] >>"));

        // Act: read the elements
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var root = Assert.Single(tree.Children);
        var (first, second) = ((PdfStructureElement)root.Kids[0], (PdfStructureElement)root.Kids[1]);

        // Assert: each node's page index
        Assert.Equal(0, root.Page?.Index);
        Assert.Equal(0, first.Page?.Index);
        Assert.Equal(0, first.Kids[0].Page?.Index);
        Assert.Equal(1, second.Page?.Index);
        Assert.Equal(1, second.Kids[0].Page?.Index);
        Assert.Equal(0, second.Kids[1].Page?.Index);
        Assert.Same(document.Pages[1], second.Page);
    }

    /// <summary>
    ///     Proves that the kids are typed in order: an element, an integer MCID, a marked-content reference dictionary,
    ///     and an object reference, with their parents and positions.
    /// </summary>
    [Fact]
    public void PdfStructureElement_Kids_McidMcrObjr_Typed()
    {
        // Arrange: a Link with a Span, MCID 3, an MCR with MCID 4 (written without /Type), and an OBJR to an annotation
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K [101 0 R] >>",
            1,
            builder => builder
                .Object(101, $"<< /S /Link /Pg {TaggedTestFile.PageRef(0)} /K [<< /S /Span >> 3 << /MCID 4 >> << /Type /OBJR /Obj 120 0 R >>] >>")
                .Object(120, "<< /Type /Annot /Subtype /Link /Rect [0 0 10 10] >>"));

        // Act: read the kids
        var link = Assert.Single(PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken).Children);

        // Assert: their types, values, parents, and positions
        Assert.IsType<PdfStructureElement>(link.Kids[0]);
        var mcid = Assert.IsType<PdfMarkedContentReference>(link.Kids[1]);
        Assert.Equal((3, true, null), (mcid.Mcid, mcid.IsInPageContent, mcid.Dictionary));
        var mcr = Assert.IsType<PdfMarkedContentReference>(link.Kids[2]);
        Assert.Equal(4, mcr.Mcid);
        Assert.NotNull(mcr.Dictionary);
        var objr = Assert.IsType<PdfObjectReference>(link.Kids[3]);
        Assert.Equal(new PdfObjectId(120, 0), objr.ObjectId);
        Assert.Equal("Annot", Assert.IsType<PdfDictionary>(objr.Object).Get<PdfName>("Type")?.Value);
        Assert.All(link.Kids, kid => Assert.Same(link, kid.Parent));
        Assert.Equal([0, 1, 2, 3], link.Kids.Select(kid => kid.IndexInParent));
        Assert.Equal("MCID 3", mcid.ToString());
        Assert.Equal("OBJR 120 0 R", objr.ToString());
    }

    /// <summary>
    ///     Proves that a marked-content reference into a form XObject gives the stream, its identifier, and its owner.
    /// </summary>
    [Fact]
    public void PdfStructureElement_MarkedContentReference_StmAndStmOwn()
    {
        // Arrange: an MCR with /Stm to a form and /StmOwn to an annotation
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K [101 0 R] >>",
            1,
            builder => builder
                .Object(101, $"<< /S /P /Pg {TaggedTestFile.PageRef(0)} /K << /Type /MCR /MCID 2 /Stm 110 0 R /StmOwn 120 0 R >> >>")
                .Stream(110, "/Type /XObject /Subtype /Form /BBox [0 0 10 10]", [])
                .Object(120, "<< /Type /Annot /Subtype /Widget /Rect [0 0 10 10] >>"));

        // Act: read the reference
        var reference = Assert.IsType<PdfMarkedContentReference>(Assert.Single(Assert.Single(PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken).Children).Kids));

        // Assert: the stream and its owner
        Assert.False(reference.IsInPageContent);
        Assert.Equal(new PdfObjectId(110, 0), reference.StreamId);
        Assert.Same(document.Resolve(new PdfReference(110, 0)), reference.Stream);
        Assert.Equal("Widget", Assert.IsType<PdfDictionary>(reference.StreamOwner).Get<PdfName>("Subtype")?.Value);
        Assert.Equal("MCID 2 in 110 0 R", reference.ToString());
    }

    /// <summary>
    ///     Proves that an element's standard type comes from the role map, with the heading level of numbered headings,
    ///     and that an unmappable type and a role-map cycle have none (the cycle reported once).
    /// </summary>
    [Fact]
    public void PdfStructureElement_StandardType_RoleMappedWithHeadingLevel()
    {
        // Arrange: Heading2 -> H2, Para -> P, a cycle Loop -> Again -> Loop used twice, an unknown type, and plain H
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /RoleMap << /Heading2 /H2 /Para /P /Loop /Again /Again /Loop >> " +
            "/K [<< /S /Heading2 >> << /S /Para >> << /S /Loop >> << /S /Loop >> << /S /Mystery >> << /S /H >>] >>",
            1);

        // Act: read the elements
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var elements = tree.Children;

        // Assert: standard types and heading levels
        Assert.Equal(("Heading2", "H2", 2), (elements[0].Type.Value, elements[0].StandardType?.Value, elements[0].HeadingLevel));
        Assert.Equal(("P", (int?)null), (elements[1].StandardType?.Value, elements[1].HeadingLevel));
        Assert.Null(elements[2].StandardType);
        Assert.Null(elements[4].StandardType);
        Assert.Equal(("H", (int?)null), (elements[5].StandardType?.Value, elements[5].HeadingLevel));
        Assert.Equal(PdfStructureIssueKind.RoleMapCycle, Assert.Single(tree.Issues).Kind);
        Assert.Equal("H2", tree.RoleMap[new PdfName("Heading2")].Value);
        Assert.Equal("/Heading2 (H2)", elements[0].ToString());
    }

    /// <summary>
    ///     Proves that PDF 2.0 namespaces are read: the root's namespace list, each element's namespace, PDF 2.0
    ///     standard types, and a custom namespace's role map.
    /// </summary>
    [Fact]
    public void PdfStructureElement_Namespace_Pdf2Read()
    {
        // Arrange: the PDF 2.0 namespace and a custom one mapping Chapter to [Sect pdf2]; an H7 and a Chapter
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /Namespaces [110 0 R 111 0 R] /K [<< /S /H7 /NS 110 0 R >> << /S /Chapter /NS 111 0 R >> << /S /Title >>] >>",
            1,
            builder => builder
                .Object(110, "<< /Type /Namespace /NS (http://iso.org/pdf2/ssn) >>")
                .Object(111, "<< /Type /Namespace /NS (urn:example:book) /RoleMapNS << /Chapter [/Sect 110 0 R] >> >>"));

        // Act: read the tree
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var elements = tree.Children;

        // Assert: the namespaces, shared by identity; the standard types in and out of the PDF 2.0 namespace
        Assert.Equal(["http://iso.org/pdf2/ssn", "urn:example:book"], tree.Namespaces.Select(ns => ns.Uri));
        Assert.Same(tree.Namespaces[0], elements[0].Namespace);
        Assert.True(elements[0].Namespace!.IsStandard);
        Assert.Equal(("H7", 7), (elements[0].StandardType?.Value, elements[0].HeadingLevel));
        Assert.Same(tree.Namespaces[1], elements[1].Namespace);
        Assert.Equal("Sect", elements[1].StandardType?.Value);
        Assert.Null(elements[2].Namespace);
        Assert.Null(elements[2].StandardType);
        Assert.Equal("Sect", tree.GetStandardType(new PdfName("Chapter"), tree.Namespaces[1])?.Value);
    }
}
