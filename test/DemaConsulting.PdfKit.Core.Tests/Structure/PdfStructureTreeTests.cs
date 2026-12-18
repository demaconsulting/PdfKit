using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Structure;

/// <summary>
///     Unit tests for the PdfStructureTree unit.
/// </summary>
/// <remarks>
///     Tagged documents are written by hand with <see cref="TaggedTestFile"/> and opened by the Document subsystem; the
///     reverse lookups of letters use the Extraction subsystem. These are the unit's documented dependencies.
/// </remarks>
public class PdfStructureTreeTests
{
    /// <summary>
    ///     Proves that a token that is already cancelled stops reading the structure tree before the document is read,
    ///     while the same read with a token that is not cancelled gives the tree.
    /// </summary>
    [Fact]
    public void PdfStructureTree_Read_PreCancelledToken_Throws()
    {
        // Arrange: a tagged document and a cancelled token
        using var document = TaggedTestFile.Open(
            "/MarkInfo << /Marked true >> /StructTreeRoot << /K << /S /Document >> >>",
            1);
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert: the read throws the cancellation; with a live token it reads the tree
        Assert.Throws<OperationCanceledException>(() => PdfStructureTree.Read(document, null, source.Token));
        Assert.True(PdfStructureTree.Read(document, null, CancellationToken.None).IsPresent);
    }

    /// <summary>
    ///     Proves that a document without a structure tree reads as an empty tree that is neither present, tagged, nor
    ///     usable, and whose lookups find nothing.
    /// </summary>
    [Fact]
    public void PdfStructureTree_Read_UntaggedDocument_NotPresentNotUsable()
    {
        // Arrange: a one-page document without /MarkInfo or /StructTreeRoot
        using var document = TaggedTestFile.Open(string.Empty, 1);

        // Act: read the tree
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: empty and unusable, lookups give nothing, standard types still resolve to themselves
        Assert.False(tree.IsPresent);
        Assert.False(tree.IsTagged);
        Assert.False(tree.IsUsable);
        Assert.False(tree.MarkInfo.IsPresent);
        Assert.Null(tree.Dictionary);
        Assert.Empty(tree.Children);
        Assert.Empty(tree.Issues);
        Assert.Empty(tree.EnumerateElements());
        Assert.Equal(0, tree.ElementCount);
        Assert.Null(tree.FindElement(document.Pages[0], 0));
        Assert.Null(tree.FindById("x"));
        Assert.Equal("P", tree.GetStandardType(new PdfName("P"))?.Value);
        Assert.Null(tree.GetStandardType(new PdfName("Custom")));
        Assert.Same(document, tree.Document);
    }

    /// <summary>
    ///     Proves that the mark information flags are read, that a flag that is not a boolean reads as false, and that
    ///     a present tree with <c>/Marked true</c> is tagged.
    /// </summary>
    [Fact]
    public void PdfStructureTree_Read_MarkInfo_FlagsRead()
    {
        // Arrange: two documents with mark information, one with a flag written as a string
        using var marked = TaggedTestFile.Open(
            "/MarkInfo << /Marked true /Suspects true /UserProperties true >> /StructTreeRoot << /Type /StructTreeRoot >>",
            1);
        using var odd = TaggedTestFile.Open("/MarkInfo << /Marked (yes) >>", 1);

        // Act: read both
        var markedTree = PdfStructureTree.Read(marked, null, cancellationToken: TestContext.Current.CancellationToken);
        var oddTree = PdfStructureTree.Read(odd, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: every flag of the first; the second has mark information but is not marked
        Assert.Equal(new PdfMarkInfo(true, true, true, true), markedTree.MarkInfo);
        Assert.True(markedTree.IsTagged);
        Assert.Equal(new PdfMarkInfo(true, false, false, false), oddTree.MarkInfo);
        Assert.False(oddTree.IsTagged);
    }

    /// <summary>
    ///     Proves that nested elements are read with their kids in order, their parents, positions, and depths, and
    ///     are enumerated depth first in tree order.
    /// </summary>
    [Fact]
    public void PdfStructureTree_Read_NestedElements_KidsInOrder()
    {
        // Arrange: Document [H1 [MCID 0], P [MCID 1, Span [MCID 2]], P [MCID 3]] on one page
        using var document = TaggedTestFile.Open(
            "/MarkInfo << /Marked true >> /StructTreeRoot 100 0 R",
            1,
            builder => builder
                .Object(100, "<< /Type /StructTreeRoot /K [101 0 R] /ParentTreeNextKey 4 >>")
                .Object(101, $"<< /Type /StructElem /S /Document /P 100 0 R /Pg {TaggedTestFile.PageRef(0)} /K [102 0 R 103 0 R 105 0 R] >>")
                .Object(102, "<< /S /H1 /P 101 0 R /K [0] >>")
                .Object(103, "<< /S /P /P 101 0 R /K [1 104 0 R] >>")
                .Object(104, "<< /S /Span /P 103 0 R /K 2 >>")
                .Object(105, "<< /S /P /P 101 0 R /K 3 >>"));

        // Act: read the tree
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the root element and its kids in order
        var root = Assert.Single(tree.Children);
        Assert.Equal("Document", root.Type.Value);
        Assert.Equal(new PdfObjectId(101, 0), root.ObjectId);
        Assert.Equal(["H1", "P", "P"], root.EnumerateElements().Select(element => element.Type.Value));
        var paragraph = (PdfStructureElement)root.Kids[1];
        Assert.Same(root, paragraph.Parent);
        Assert.Equal(1, paragraph.IndexInParent);
        Assert.Equal(2, paragraph.Depth);
        Assert.Equal(1, Assert.IsType<PdfMarkedContentReference>(paragraph.Kids[0]).Mcid);
        var span = Assert.IsType<PdfStructureElement>(paragraph.Kids[1]);
        Assert.Equal(3, span.Depth);
        Assert.Equal(1, span.IndexInParent);

        // Assert: the counts, the order of enumeration, and the description
        Assert.Equal(5, tree.ElementCount);
        Assert.Equal(4, tree.ContentReferenceCount);
        Assert.Equal(4, tree.ParentTreeNextKey);
        Assert.Equal(["Document", "H1", "P", "Span", "P"], tree.EnumerateElements().Select(element => element.Type.Value));
        Assert.Equal("/Document (Document) 101 0 R", root.ToString());
        Assert.False(tree.IsTruncated);
        Assert.Empty(tree.Issues);
    }

    /// <summary>
    ///     Proves that a <c>/K</c> written as a single kid instead of an array is read, whether it is an indirect
    ///     element, an integer MCID, or a direct element dictionary.
    /// </summary>
    [Fact]
    public void PdfStructureTree_Read_SingleKidNotArray_Read()
    {
        // Arrange: the root's /K is one reference, the Sect's /K one direct dictionary, the P's /K one integer
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K 101 0 R >>",
            1,
            builder => builder.Object(101, $"<< /S /Sect /Pg {TaggedTestFile.PageRef(0)} /K << /S /P /K 7 >> >>"));

        // Act: read the tree
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: Sect, its direct P without an identifier, and the P's MCID
        var sect = Assert.Single(tree.Children);
        var paragraph = Assert.Single(sect.EnumerateElements());
        Assert.Null(paragraph.ObjectId);
        Assert.Equal(7, Assert.IsType<PdfMarkedContentReference>(Assert.Single(paragraph.Kids)).Mcid);
    }

    /// <summary>
    ///     Proves that elements are found by identifier through the ID tree, by text and by bytes, and that unknown
    ///     identifiers find nothing.
    /// </summary>
    [Fact]
    public void PdfStructureTree_FindById_IdTree_FindsElement()
    {
        // Arrange: two elements with identifiers in an ID tree with kids
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot 100 0 R",
            1,
            builder => builder
                .Object(100, "<< /K [101 0 R 102 0 R] /IDTree << /Kids [110 0 R] >> >>")
                .Object(101, "<< /S /TH /ID (head1) >>")
                .Object(102, "<< /S /TD /ID (cell1) >>")
                .Object(110, "<< /Limits [(cell1) (head1)] /Names [(cell1) 102 0 R (head1) 101 0 R] >>"));

        // Act: look up both identifiers and a missing one
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var head = tree.FindById("head1");
        var cell = tree.FindById("cell1"u8);
        var missing = tree.FindById("none");

        // Assert: the elements with their identifiers
        Assert.Equal("TH", head?.Type.Value);
        Assert.Equal("head1", head?.Id?.ToText());
        Assert.Equal("TD", cell?.Type.Value);
        Assert.Null(missing);
    }

    /// <summary>
    ///     Proves that the parent tree leads back from a page's MCIDs, a form XObject's MCIDs, an annotation, and the
    ///     extracted letters of both page and form content to their elements.
    /// </summary>
    [Fact]
    public void PdfStructureTree_FindElement_ParentTree_PageFormAndAnnotation()
    {
        // Arrange: a page with MCIDs 0 and 1 and a form with MCID 0, an annotation, and a parent tree for all three
        using var document = OpenParentTreeDocument("/ParentTree << /Nums [0 [102 0 R 103 0 R] 1 [104 0 R] 2 105 0 R] >>");
        var page = document.Pages[0];
        var form = document.Resolve<PdfStream>(new PdfReference(110, 0))!;
        var annotation = Assert.Single(page.GetAnnotations());
        var letters = PdfTextExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken).Letters;

        // Act: look up each kind of content
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var first = tree.FindElement(page, 0);
        var second = tree.FindElement(page, 1);
        var beyond = tree.FindElement(page, 2);
        var negative = tree.FindElement(page, -1);
        var inForm = tree.FindElement(form, 0);
        var link = tree.FindElement(annotation);
        var pageLetter = tree.FindElement(letters[0]);
        var formLetter = tree.FindElement(letters[^1]);

        // Assert: each element; nothing beyond the array or for a negative MCID
        Assert.Equal(new PdfObjectId(102, 0), first?.ObjectId);
        Assert.Equal(new PdfObjectId(103, 0), second?.ObjectId);
        Assert.Null(beyond);
        Assert.Null(negative);
        Assert.Equal(new PdfObjectId(104, 0), inForm?.ObjectId);
        Assert.Equal(new PdfObjectId(105, 0), link?.ObjectId);
        Assert.Same(first, pageLetter);
        Assert.Same(inForm, formLetter);
    }

    /// <summary>
    ///     Proves that reverse lookups find nothing when the parent tree is missing or its entries are not of the
    ///     expected kind.
    /// </summary>
    [Fact]
    public void PdfStructureTree_FindElement_MissingParentTree_ReturnsNull()
    {
        // Arrange: the same document without a parent tree, and with entries of the wrong kinds
        using var missing = OpenParentTreeDocument(string.Empty);
        using var wrong = OpenParentTreeDocument("/ParentTree << /Nums [0 102 0 R 2 [105 0 R]] >>");

        // Act: look up the page MCID and the annotation in both
        var missingTree = PdfStructureTree.Read(missing, null, cancellationToken: TestContext.Current.CancellationToken);
        var wrongTree = PdfStructureTree.Read(wrong, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: nothing found, nothing thrown
        Assert.Null(missingTree.FindElement(missing.Pages[0], 0));
        Assert.Null(missingTree.FindElement(Assert.Single(missing.Pages[0].GetAnnotations())));
        Assert.Null(wrongTree.FindElement(wrong.Pages[0], 0));
        Assert.Null(wrongTree.FindElement(Assert.Single(wrong.Pages[0].GetAnnotations())));
    }

    /// <summary>
    ///     Proves that a parent tree larger than the node limit is read only up to the limit, and that the cut is
    ///     reported as a node limit issue by the read itself, so the issues of the snapshot never change afterwards.
    /// </summary>
    [Fact]
    public void PdfStructureTree_FindElement_ParentTreeOverNodeLimit_Reported()
    {
        // Arrange: the parent tree document with 1,000 more pairs after its own, read with a limit of 9 nodes, which
        // the tree's 9 kids use up exactly
        var filler = string.Join(' ', Enumerable.Range(3, 1_000).Select(key => $"{key} 102 0 R"));
        using var document = OpenParentTreeDocument($"/ParentTree << /Nums [0 [102 0 R 103 0 R] 1 [104 0 R] 2 105 0 R {filler}] >>");

        // Act: read the tree, then look up the page's first MCID
        var tree = PdfStructureTree.Read(document, new PdfStructureReadOptions { MaxNodes = 9 }, TestContext.Current.CancellationToken);
        var issues = tree.Issues;
        var first = tree.FindElement(document.Pages[0], 0);

        // Assert: the tree complete, the parent tree's cut already reported by the read, the lookup answered, and the
        // issues the same list afterwards
        Assert.False(tree.IsTruncated);
        Assert.Equal(new PdfObjectId(102, 0), first?.ObjectId);
        var issue = Assert.Single(issues);
        Assert.Equal("NodeLimitReached", issue.Context["source"]);
        Assert.Contains("parent tree", issue.Message, StringComparison.Ordinal);
        Assert.NotNull(tree.FindElement(document.Pages[0], 1));
        Assert.Single(tree.Issues);
        Assert.Same(issues, tree.Issues);

        // Assert: with the default limit the whole parent tree is read and nothing is reported
        var unlimited = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(unlimited.FindElement(document.Pages[0], 0));
        Assert.Empty(unlimited.Issues);
    }

    /// <summary>
    ///     Proves that a parent tree nested deeper than the fixed depth limit of the number tree reader is reported as
    ///     that depth limit (with its own limit name and value), not as the entry limit of the read options.
    /// </summary>
    [Fact]
    public void PdfStructureTree_FindElement_ParentTreeOverDepthLimit_ReportedAsDepthLimit()
    {
        // Arrange: a parent tree of single-kid nodes (objects 300 up), the leaf with the pairs 33 levels below the root
        const int First = 300;
        var levels = NumberTreeReader.MaxDepth + 1;
        using var document = OpenParentTreeDocument(
            $"/ParentTree {First} 0 R",
            builder =>
            {
                for (var level = 0; level < levels; level++)
                {
                    builder.Object(First + level, $"<< /Kids [{First + level + 1} 0 R] >>");
                }

                builder.Object(First + levels, "<< /Nums [0 [102 0 R 103 0 R]] >>");
            });

        // Act: read the tree with the default limits
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: one depth issue naming the fixed depth, not the entry budget, and the leaf's pair not read
        var issue = Assert.Single(tree.Issues);
        Assert.Equal("ParentTreeDepthExceeded", issue.Context["source"]);
        Assert.Equal((PdfIssueKind.LimitReached, "ParentTreeDepth", (long?)NumberTreeReader.MaxDepth), (issue.Kind, issue.LimitName, issue.LimitValue));
        Assert.Equal(PdfErrorCodes.LimitNestingDepth, issue.Code);
        Assert.Contains("32 levels", issue.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("entries", issue.Message, StringComparison.Ordinal);
        Assert.Null(tree.FindElement(document.Pages[0], 0));
    }

    /// <summary>
    ///     Proves the usability verdict: usable for a complete tree with content references, not usable when the mark
    ///     information says suspects, when no content is referenced, or when the read was truncated.
    /// </summary>
    [Fact]
    public void PdfStructureTree_IsUsable_SuspectsNoReferencesTruncated_False()
    {
        // Arrange: a good tree, the same with suspects, one without references, and the good one read with 1 node
        const string Good = "/StructTreeRoot << /K [101 0 R 102 0 R] >>";
        Action<PdfTestFileBuilder> elements = builder => builder
            .Object(101, $"<< /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >>")
            .Object(102, $"<< /S /P /Pg {TaggedTestFile.PageRef(0)} /K 1 >>");
        using var good = TaggedTestFile.Open(Good, 1, elements);
        using var suspects = TaggedTestFile.Open("/MarkInfo << /Marked true /Suspects true >> " + Good, 1, elements);
        using var empty = TaggedTestFile.Open("/StructTreeRoot << /K << /S /Document >> >>", 1);

        // Act: read each
        var goodTree = PdfStructureTree.Read(good, null, cancellationToken: TestContext.Current.CancellationToken);
        var suspectsTree = PdfStructureTree.Read(suspects, null, cancellationToken: TestContext.Current.CancellationToken);
        var emptyTree = PdfStructureTree.Read(empty, null, cancellationToken: TestContext.Current.CancellationToken);
        var truncatedTree = PdfStructureTree.Read(good, new PdfStructureReadOptions { MaxNodes = 1 }, TestContext.Current.CancellationToken);

        // Assert: only the good tree is usable
        Assert.True(goodTree.IsUsable);
        Assert.False(suspectsTree.IsUsable);
        Assert.False(emptyTree.IsUsable);
        Assert.Equal(1, emptyTree.ElementCount);
        Assert.False(truncatedTree.IsUsable);
        Assert.True(truncatedTree.IsTruncated);
    }

    /// <summary>
    ///     Proves that an element listing its own ancestor (through <c>/K</c>, and itself) is reported as a cycle, the
    ///     cycle is cut, and the read ends with every element read once.
    /// </summary>
    [Fact]
    public void PdfStructureTree_Read_CyclicElement_ReportedAndTerminates()
    {
        // Arrange: Sect -> Div -> [Sect, Div, P]
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K [101 0 R] >>",
            1,
            builder => builder
                .Object(101, "<< /S /Sect /K [102 0 R] >>")
                .Object(102, "<< /S /Div /P 101 0 R /K [101 0 R 102 0 R 103 0 R] >>")
                .Object(103, "<< /S /P /P 102 0 R >>"));

        // Act: read the tree
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: three elements, two cycles reported, the P still read after them
        Assert.Equal(3, tree.ElementCount);
        Assert.Equal(2, tree.Issues.Count(issue => issue.Context["source"] == "CyclicElement"));
        Assert.All(tree.Issues, issue => Assert.Equal((PdfIssueKind.StructureDefect, PdfErrorCodes.StructureCyclicElement, PdfIssueSeverity.Information), (issue.Kind, issue.Code, issue.Severity)));
        var div = Assert.Single(Assert.Single(tree.Children).EnumerateElements());
        Assert.Equal("P", Assert.Single(div.EnumerateElements()).Type.Value);
        Assert.False(tree.IsTruncated);
    }

    /// <summary>
    ///     Proves that an element that is a kid of two parents is listed only under the first, and reported.
    /// </summary>
    [Fact]
    public void PdfStructureTree_Read_SharedElement_ListedOnce()
    {
        // Arrange: two Divs both listing the same P
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K [101 0 R 102 0 R] >>",
            1,
            builder => builder
                .Object(101, "<< /S /Div /K [103 0 R] >>")
                .Object(102, "<< /S /Div /K [103 0 R] >>")
                .Object(103, "<< /S /P >>"));

        // Act: read the tree
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the P under the first Div only, a shared-element issue naming it
        Assert.Equal(3, tree.ElementCount);
        Assert.Single(tree.Children[0].EnumerateElements());
        Assert.Empty(tree.Children[1].EnumerateElements());
        var issue = Assert.Single(tree.Issues);
        Assert.Equal(("SharedElement", new PdfObjectId(103, 0)), (issue.Context["source"], issue.ObjectId));
    }

    /// <summary>
    ///     Proves that a chain of 10,000 nested elements is read only to the depth limit (the default 256, or a smaller
    ///     one), with a depth issue and the tree marked truncated, and without exhausting the stack.
    /// </summary>
    [Fact]
    public void PdfStructureTree_Read_DeepNesting_DepthLimitTruncates()
    {
        // Arrange: Div 1000 -> Div 1001 -> ... -> Div 10999
        const int Levels = 10_000;
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K 1000 0 R >>",
            1,
            builder =>
            {
                for (var level = 0; level < Levels; level++)
                {
                    builder.Object(1000 + level, level + 1 < Levels ? $"<< /S /Div /K {1001 + level} 0 R >>" : "<< /S /P >>");
                }
            });

        // Act: read with the default limit and with a limit of 3
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var shallow = PdfStructureTree.Read(document, new PdfStructureReadOptions { MaxDepth = 3 }, TestContext.Current.CancellationToken);

        // Assert: 256 and 3 elements, each with one depth issue and truncated
        Assert.Equal(256, tree.ElementCount);
        Assert.Equal(256, tree.EnumerateElements().Max(element => element.Depth));
        var depthIssue = Assert.Single(tree.Issues);
        Assert.Equal("DepthExceeded", depthIssue.Context["source"]);
        Assert.Equal((PdfIssueKind.LimitReached, PdfErrorCodes.LimitExceeded, "MaxDepth", 256L), (depthIssue.Kind, depthIssue.Code, depthIssue.LimitName, depthIssue.LimitValue));
        Assert.True(tree.IsTruncated);
        Assert.Equal(3, shallow.ElementCount);
        Assert.True(shallow.IsTruncated);
    }

    /// <summary>
    ///     Proves that the node budget stops the read, reports the limit once, and marks the tree truncated.
    /// </summary>
    [Fact]
    public void PdfStructureTree_Read_NodeLimit_Truncates()
    {
        // Arrange: a Document with ten P kids, each with an MCID
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K [101 0 R] >>",
            1,
            builder => builder.Object(
                101,
                $"<< /S /Document /Pg {TaggedTestFile.PageRef(0)} /K [{string.Join(' ', Enumerable.Range(0, 10).Select(index => $"<< /S /P /K {index} >>"))}] >>"));

        // Act: read with four nodes, and with the default budget
        var limited = PdfStructureTree.Read(document, new PdfStructureReadOptions { MaxNodes = 4 }, TestContext.Current.CancellationToken);
        var full = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the four nodes read (Document, P, MCID, P) and one limit issue; the full read has every node
        Assert.Equal(3, limited.ElementCount);
        Assert.Equal(1, limited.ContentReferenceCount);
        Assert.True(limited.IsTruncated);
        Assert.Equal("NodeLimitReached", Assert.Single(limited.Issues).Context["source"]);
        Assert.Equal(11, full.ElementCount);
        Assert.Equal(10, full.ContentReferenceCount);
        Assert.Equal(1_048_576, PdfStructureReadOptions.Default.MaxNodes);
        Assert.Equal(256, PdfStructureReadOptions.Default.MaxDepth);
    }

    /// <summary>
    ///     Proves that damaged kids are skipped and reported with their kind, while the valid kids around them are
    ///     read, and that an element without a type is kept as <c>/NonStruct</c>.
    /// </summary>
    [Fact]
    public void PdfStructureTree_Read_DamagedKids_SkippedAndReported()
    {
        // Arrange: a P whose kids are a string, a negative MCID, an MCR without MCID, an MCR with a /Stm that is not a
        // stream, an OBJR without /Obj, an unknown dictionary, a reference that cannot be loaded, a StructElem without
        // /S, an MCR whose /Pg is not a page, and finally a good MCID
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K [101 0 R] >>",
            1,
            builder => builder
                .Object(101, $"<< /S /P /Pg {TaggedTestFile.PageRef(0)} /K [(junk) -1 << /Type /MCR >> << /Type /MCR /MCID 1 /Stm 5 >> " +
                             "<< /Type /OBJR >> << /Foo 1 >> 200 0 R << /Type /StructElem /K 2 >> << /Type /MCR /MCID 3 /Pg 99 0 R >> 4] >>")
                .Object(200, "200 0 R"));

        // Act: read the tree
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the type-less element and the good MCID read; every defect reported
        var paragraph = Assert.Single(tree.Children);
        Assert.Equal(["NonStruct"], paragraph.EnumerateElements().Select(element => element.Type.Value));
        Assert.Equal(4, Assert.IsType<PdfMarkedContentReference>(paragraph.Kids[^1]).Mcid);
        Assert.Equal(7, tree.Issues.Count(issue => issue.Context["source"] == "InvalidKid"));
        Assert.Contains(tree.Issues, issue => issue.Context["source"] == "UnresolvedObject" && issue.ObjectId == new PdfObjectId(200, 0));
        Assert.Contains(tree.Issues, issue => issue.Context["source"] == "MissingType");
        Assert.Equal(2, tree.Issues.Count(issue => issue.Context["source"] == "MissingPage"));
        Assert.False(tree.IsTruncated);
    }

    /// <summary>
    ///     Proves that invalid arguments and a disposed document are refused with the documented exceptions.
    /// </summary>
    [Fact]
    public void PdfStructureTree_Read_InvalidArguments_Throw()
    {
        // Arrange: a document, a tree, and a disposed document
        using var document = TaggedTestFile.Open("/StructTreeRoot << >>", 1);
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var disposed = TaggedTestFile.Open(string.Empty, 1);
        disposed.Dispose();

        // Act / Assert: null arguments, limits below 1, and the disposed document
        Assert.Throws<ArgumentNullException>(() => PdfStructureTree.Read(null!, null, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfStructureTree.Read(document, new PdfStructureReadOptions { MaxDepth = 0 }, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfStructureTree.Read(document, new PdfStructureReadOptions { MaxNodes = 0 }, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => tree.FindElement((PdfPage)null!, 0));
        Assert.Throws<ArgumentNullException>(() => tree.FindElement((PdfStream)null!, 0));
        Assert.Throws<ArgumentNullException>(() => tree.FindElement((PdfAnnotation)null!));
        Assert.Throws<ArgumentNullException>(() => tree.FindElement((PdfLetter)null!));
        Assert.Throws<ArgumentNullException>(() => tree.FindElement((PdfPageImage)null!));
        Assert.Throws<ArgumentNullException>(() => tree.FindById((string)null!));
        Assert.Throws<ArgumentNullException>(() => tree.GetStandardType(null!));
        Assert.Throws<ArgumentNullException>(() => tree.GetClassAttributes(null!));
        Assert.Throws<ObjectDisposedException>(() => PdfStructureTree.Read(disposed, null, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Opens a one-page document whose page content has MCIDs 0 and 1 and draws a form XObject with MCID 0, with an
    ///     annotation, the elements of all three, and the given parent tree entry.
    /// </summary>
    /// <param name="parentTree">The root's <c>/ParentTree</c> entry in PDF syntax, or an empty string.</param>
    /// <param name="more">Adds further objects (the nodes of the parent tree, for example), or null.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    private static PdfDocument OpenParentTreeDocument(string parentTree, Action<PdfTestFileBuilder>? more = null) =>
        TaggedTestFile.Open(
            "/StructTreeRoot 100 0 R",
            [TaggedTestFile.Tagged("P", 0, "Hi") + TaggedTestFile.Tagged("P", 1, "Yo", 680) + "q /Fm1 Do Q\n"],
            builder =>
            {
                builder
                    .Object(100, $"<< /K [101 0 R] {parentTree} >>")
                    .Object(101, $"<< /S /Document /Pg {TaggedTestFile.PageRef(0)} /K [102 0 R 103 0 R 104 0 R 105 0 R] >>")
                    .Object(102, "<< /S /P /K 0 >>")
                    .Object(103, "<< /S /P /K 1 >>")
                    .Object(104, "<< /S /Figure /K << /Type /MCR /MCID 0 /Stm 110 0 R >> >>")
                    .Object(105, "<< /S /Link /K << /Type /OBJR /Obj 120 0 R >> >>")
                    .Stream(
                        110,
                        $"/Type /XObject /Subtype /Form /BBox [0 0 612 792] /StructParents 1 /Resources << /Font << /F1 {TaggedTestFile.FontObject} 0 R >> >>",
                        PdfTestFileBuilder.Latin1(TaggedTestFile.Tagged("Figure", 0, "F", 600)))
                    .Object(120, "<< /Type /Annot /Subtype /Link /Rect [72 600 100 620] /StructParent 2 >>");
                more?.Invoke(builder);
            },
            ["/StructParents 0 /Annots [120 0 R]"],
            "/XObject << /Fm1 110 0 R >>");
}
