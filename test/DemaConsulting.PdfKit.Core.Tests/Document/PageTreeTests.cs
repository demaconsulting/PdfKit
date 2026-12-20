using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PageTree unit: <see cref="PageTree"/>.
/// </summary>
/// <remarks>
///     Page trees are built in memory and their indirect objects supplied by the in-memory
///     <see cref="TestObjectResolver"/>, so the walk is tested without the parser or the object store.
/// </remarks>
public class PageTreeTests
{
    /// <summary>
    ///     Proves that the pages of a nested tree are listed in document order with their positions and identifiers.
    /// </summary>
    [Fact]
    public void PageTree_Build_NestedTree_ListsPagesInDocumentOrder()
    {
        // Arrange: root -> [page 10, node -> [page 11, page 12], page 13]
        var resolver = new TestObjectResolver();
        var inner = resolver.Add(20, Node(Page(resolver, 11), Page(resolver, 12)));
        var root = Node(Page(resolver, 10), inner, Page(resolver, 13));

        // Act: walk the tree
        var pages = PageTree.Build(Catalog(resolver, root), resolver);

        // Assert: four pages in order, with their positions and object numbers
        Assert.Equal([0, 1, 2, 3], pages.Select(page => page.Index));
        Assert.Equal([10, 11, 12, 13], pages.Select(page => page.ObjectId!.Value.Number));
    }

    /// <summary>
    ///     Proves that each page records the nodes from the root to its parent, with their identifiers, and the
    ///     crop box it inherits before it is limited to the media box.
    /// </summary>
    [Fact]
    public void PageTree_Build_NestedTree_RecordsAncestry()
    {
        // Arrange: root (object 1) -> [page 10, node 20 -> [direct node -> [page 11]]], with a root crop box
        var resolver = new TestObjectResolver();
        var direct = Node(Page(resolver, 11));
        var inner = Node(direct);
        var innerReference = resolver.Add(20, inner);
        var root = Node(Page(resolver, 10), innerReference);
        root[PdfNames.CropBox] = Box(-10, -10, 1000, 1000);

        // Act: walk the tree and shrink the second page's media box
        var pages = PageTree.Build(Catalog(resolver, root), resolver);
        pages[1].MediaBox = new PdfRectangle(0, 0, 100, 100);

        // Assert: the root alone for the first page; root, node 20, and the direct node for the second
        Assert.Equal([new PdfObjectId(1, 0)], pages[0].Ancestors.Select(node => node.Id!.Value));
        Assert.Same(root, pages[0].Ancestors[0].Node);
        Assert.Equal([new PdfObjectId(1, 0), new PdfObjectId(20, 0), null], pages[1].Ancestors.Select(node => node.Id));
        Assert.Same(direct, pages[1].Ancestors[2].Node);
        Assert.Equal(new PdfRectangle(0, 0, 100, 100), pages[1].CropBox);
    }

    /// <summary>
    ///     Proves that a page inherits each attribute from its nearest ancestor that defines it.
    /// </summary>
    [Fact]
    public void PageTree_Build_InheritableAttributes_UsesNearestAncestor()
    {
        // Arrange: the root defines everything; the inner node overrides the media box and rotation
        var resolver = new TestObjectResolver();
        var rootResources = new PdfDictionary { ["Font"] = new PdfDictionary() };
        var ownResources = new PdfDictionary { ["XObject"] = new PdfDictionary() };
        var plain = resolver.Add(11, new PdfDictionary { [PdfNames.Type] = PdfNames.Page });
        var own = resolver.Add(12, new PdfDictionary
        {
            [PdfNames.Type] = PdfNames.Page,
            [PdfNames.Resources] = ownResources,
            [PdfNames.CropBox] = Box(10, 10, 50, 50),
        });
        var inner = Node(plain, own);
        inner[PdfNames.MediaBox] = Box(0, 0, 300, 400);
        inner[PdfNames.Rotate] = new PdfInteger(90);
        var root = Node(resolver.Add(20, inner));
        root[PdfNames.MediaBox] = Box(0, 0, 100, 200);
        root[PdfNames.CropBox] = Box(5, 5, 95, 195);
        root[PdfNames.Rotate] = new PdfInteger(180);
        root[PdfNames.Resources] = rootResources;

        // Act: walk the tree
        var pages = PageTree.Build(Catalog(resolver, root), resolver);

        // Assert: the inner node's box and rotation, the root's crop box and resources unless overridden
        Assert.All(pages, page => Assert.Equal(new PdfRectangle(0, 0, 300, 400), page.MediaBox));
        Assert.All(pages, page => Assert.Equal(90, page.Rotation));
        Assert.Equal(new PdfRectangle(5, 5, 95, 195), pages[0].CropBox);
        Assert.Same(rootResources, pages[0].Resources);
        Assert.Equal(new PdfRectangle(10, 10, 50, 50), pages[1].CropBox);
        Assert.Same(ownResources, pages[1].Resources);
    }

    /// <summary>
    ///     Proves that a page without any media box, crop box, or resources gets the documented defaults.
    /// </summary>
    [Fact]
    public void PageTree_Build_NoAttributes_UsesDefaults()
    {
        // Arrange: a single page with no inheritable attributes anywhere
        var resolver = new TestObjectResolver();
        var root = Node(Page(resolver, 10));

        // Act: walk the tree
        var page = Assert.Single(PageTree.Build(Catalog(resolver, root), resolver));

        // Assert: US Letter, crop box equal to the media box, no rotation, empty resources
        Assert.Equal(new PdfRectangle(0, 0, 612, 792), page.MediaBox);
        Assert.Equal(page.MediaBox, page.CropBox);
        Assert.Equal(0, page.Rotation);
        Assert.Empty(page.Resources);
    }

    /// <summary>
    ///     Proves that the crop box is limited to the media box, and ignored when it does not overlap it.
    /// </summary>
    [Fact]
    public void PageTree_Build_CropBoxBeyondMediaBox_LimitsToMediaBox()
    {
        // Arrange: one crop box that extends beyond the media box and one entirely outside it
        var resolver = new TestObjectResolver();
        var overlapping = resolver.Add(10, new PdfDictionary
        {
            [PdfNames.Type] = PdfNames.Page,
            [PdfNames.CropBox] = Box(-50, 50, 50, 500),
        });
        var outside = resolver.Add(11, new PdfDictionary
        {
            [PdfNames.Type] = PdfNames.Page,
            [PdfNames.CropBox] = Box(1000, 1000, 1100, 1100),
        });
        var root = Node(overlapping, outside);
        root[PdfNames.MediaBox] = Box(0, 0, 100, 200);

        // Act: walk the tree
        var pages = PageTree.Build(Catalog(resolver, root), resolver);

        // Assert: the overlap, and the media box for the crop box outside it
        Assert.Equal(new PdfRectangle(0, 50, 50, 200), pages[0].CropBox);
        Assert.Equal(new PdfRectangle(0, 0, 100, 200), pages[1].CropBox);
    }

    /// <summary>
    ///     Proves that rotations are normalized to 0, 90, 180, or 270, and that invalid rotations read as 0.
    /// </summary>
    /// <param name="value">The <c>/Rotate</c> value.</param>
    /// <param name="expected">The expected effective rotation.</param>
    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(90.0, 90)]
    [InlineData(-90.0, 270)]
    [InlineData(450.0, 90)]
    [InlineData(-720.0, 0)]
    [InlineData(45.0, 0)]
    [InlineData(90.5, 0)]
    [InlineData(1e12, 0)]
    public void PageTree_Build_RotationValues_NormalizesRotation(double value, int expected)
    {
        // Arrange: a page with the rotation written as an integer when whole, otherwise as a real
        var resolver = new TestObjectResolver();
        PdfObject rotate = double.IsInteger(value) && Math.Abs(value) < 1e9
            ? new PdfInteger((long)value)
            : new PdfReal(value);
        var page = new PdfDictionary { [PdfNames.Type] = PdfNames.Page, [PdfNames.Rotate] = rotate };
        var root = Node(resolver.Add(10, page));

        // Act: walk the tree
        var rotation = Assert.Single(PageTree.Build(Catalog(resolver, root), resolver)).Rotation;

        // Assert: the normalized rotation
        Assert.Equal(expected, rotation);
    }

    /// <summary>
    ///     Proves that invalid inheritable values are ignored in favor of the inherited ones.
    /// </summary>
    [Fact]
    public void PageTree_Build_InvalidAttributes_UsesInheritedValues()
    {
        // Arrange: a page whose own media box has three numbers, crop box holds a name, rotation is a name,
        // and resources is an array
        var resolver = new TestObjectResolver();
        var page = resolver.Add(10, new PdfDictionary
        {
            [PdfNames.Type] = PdfNames.Page,
            [PdfNames.MediaBox] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(10)]),
            [PdfNames.CropBox] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfName("X"), new PdfInteger(10)]),
            [PdfNames.Rotate] = new PdfName("Ninety"),
            [PdfNames.Resources] = new PdfArray(),
        });
        var resources = new PdfDictionary();
        var root = Node(page);
        root[PdfNames.MediaBox] = Box(0, 0, 200, 300);
        root[PdfNames.Rotate] = new PdfInteger(270);
        root[PdfNames.Resources] = resources;

        // Act: walk the tree
        var result = Assert.Single(PageTree.Build(Catalog(resolver, root), resolver));

        // Assert: every attribute comes from the root
        Assert.Equal(new PdfRectangle(0, 0, 200, 300), result.MediaBox);
        Assert.Equal(result.MediaBox, result.CropBox);
        Assert.Equal(270, result.Rotation);
        Assert.Same(resources, result.Resources);
    }

    /// <summary>
    ///     Proves that untyped nodes are classified by the presence of <c>/Kids</c>, and that direct kids work.
    /// </summary>
    [Fact]
    public void PageTree_Build_UntypedAndDirectNodes_ClassifiedByKids()
    {
        // Arrange: an untyped node with kids holding an untyped direct page and a typed indirect page
        var resolver = new TestObjectResolver();
        var directPage = new PdfDictionary { [PdfNames.MediaBox] = Box(0, 0, 10, 10) };
        var untypedNode = new PdfDictionary { [PdfNames.Kids] = new PdfArray([directPage, Page(resolver, 11)]) };
        var root = new PdfDictionary { [PdfNames.Kids] = new PdfArray([resolver.Add(20, untypedNode)]) };

        // Act: walk the tree
        var pages = PageTree.Build(Catalog(resolver, root), resolver);

        // Assert: two pages; the direct page has no object identifier
        Assert.Equal(2, pages.Count);
        Assert.Null(pages[0].ObjectId);
        Assert.Same(directPage, pages[0].Dictionary);
        Assert.Equal(11, pages[1].ObjectId!.Value.Number);
    }

    /// <summary>
    ///     Proves that kids that are not dictionaries, and a node without a kids array, are skipped.
    /// </summary>
    [Fact]
    public void PageTree_Build_InvalidKids_AreSkipped()
    {
        // Arrange: kids with a number, a dangling reference, a null, and a /Pages node whose /Kids is a name
        var resolver = new TestObjectResolver();
        var emptyNode = new PdfDictionary { [PdfNames.Type] = PdfNames.Pages, [PdfNames.Kids] = new PdfName("None") };
        var root = Node(
            new PdfInteger(7),
            new PdfReference(99, 0),
            PdfNull.Instance,
            resolver.Add(20, emptyNode),
            Page(resolver, 10));

        // Act: walk the tree
        var pages = PageTree.Build(Catalog(resolver, root), resolver);

        // Assert: only the valid page remains
        Assert.Equal(10, Assert.Single(pages).ObjectId!.Value.Number);
    }

    /// <summary>
    ///     Proves that a cycle in the tree, and a page listed twice, end the walk without repeating pages.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact(Timeout = 10_000)]
    public async Task PageTree_Build_CycleAndRepeatedKids_VisitsEachNodeOnce()
    {
        // Arrange: a node that lists itself and its parent, and a page listed twice
        var resolver = new TestObjectResolver();
        var page = Page(resolver, 10);
        var node = new PdfDictionary { [PdfNames.Type] = PdfNames.Pages };
        var nodeReference = resolver.Add(20, node);
        var root = Node(nodeReference, page);
        var rootReference = resolver.Add(1, root);
        node[PdfNames.Kids] = new PdfArray([nodeReference, rootReference, page]);
        var catalog = new PdfDictionary { [PdfNames.Type] = PdfNames.Catalog, [PdfNames.Pages] = rootReference };

        // Act: walk the tree on a worker, so a hang fails the test instead of the run
        var pages = await Task.Run(() => PageTree.Build(catalog, resolver), TestContext.Current.CancellationToken);

        // Assert: the page appears once
        Assert.Equal(10, Assert.Single(pages).ObjectId!.Value.Number);
    }

    /// <summary>
    ///     Proves that a tree nested exactly to the depth limit is walked.
    /// </summary>
    [Fact]
    public void PageTree_Build_DepthAtLimit_ListsPage()
    {
        // Arrange: a chain of nodes with the page at the deepest allowed level
        var resolver = new TestObjectResolver();
        var root = Chain(resolver, PageTree.MaxDepth);

        // Act: walk the tree
        var pages = PageTree.Build(Catalog(resolver, root), resolver);

        // Assert: the page is found
        Assert.Single(pages);
    }

    /// <summary>
    ///     Proves that a tree nested deeper than the limit is reported instead of exhausting the stack.
    /// </summary>
    [Fact]
    public void PageTree_Build_DepthBeyondLimit_ThrowsPdfFormatException()
    {
        // Arrange: a chain one level deeper than allowed
        var resolver = new TestObjectResolver();
        var root = Chain(resolver, PageTree.MaxDepth + 1);

        // Act / Assert: the walk refuses the tree
        Assert.Throws<PdfFormatException>(() => PageTree.Build(Catalog(resolver, root), resolver));
    }

    /// <summary>
    ///     Proves that a tree within the depth limit is refused, as a refusal, when the calling thread's stack is
    ///     nearly exhausted, instead of overflowing it.
    /// </summary>
    [Fact]
    public void PageTree_Build_StackNearlyExhausted_ThrowsPdfFormatException()
    {
        // Arrange: a chain of two levels, well within the limit
        var resolver = new TestObjectResolver();
        var catalog = Catalog(resolver, Chain(resolver, 2));

        // Act: walk the tree with the stack nearly exhausted
        var failure = StackTestRunner.RunWithStackExhausted(() => PageTree.Build(catalog, resolver));

        // Assert: refused as malformed input, marked as a refusal
        Assert.True(Assert.IsType<PdfFormatException>(failure).IsRefusal);
    }

    /// <summary>
    ///     Proves that a catalog without a page tree root is reported.
    /// </summary>
    [Fact]
    public void PageTree_Build_MissingRoot_ThrowsPdfFormatException()
    {
        // Arrange: a catalog whose /Pages is missing, and one whose /Pages is a number
        var resolver = new TestObjectResolver();
        var missing = new PdfDictionary { [PdfNames.Type] = PdfNames.Catalog };
        var number = new PdfDictionary { [PdfNames.Type] = PdfNames.Catalog, [PdfNames.Pages] = new PdfInteger(3) };

        // Act / Assert: both are refused
        Assert.Throws<PdfFormatException>(() => PageTree.Build(missing, resolver));
        Assert.Throws<PdfFormatException>(() => PageTree.Build(number, resolver));
    }

    /// <summary>
    ///     Proves that null arguments are rejected.
    /// </summary>
    [Fact]
    public void PageTree_Build_NullArgument_ThrowsArgumentNullException()
    {
        // Act / Assert: both arguments are required
        Assert.Throws<ArgumentNullException>(() => PageTree.Build(null!, new TestObjectResolver()));
        Assert.Throws<ArgumentNullException>(() => PageTree.Build([], null!));
    }

    /// <summary>
    ///     Proves that the tolerant walk reports nodes reached a second time as cycles and still lists each page once.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact(Timeout = 10_000)]
    public async Task PageTree_BuildTolerant_Cycle_RecordsPageTreeCycle()
    {
        // Arrange: a node that lists itself and the root, and a page listed twice
        var resolver = new TestObjectResolver();
        var page = Page(resolver, 10);
        var node = new PdfDictionary { [PdfNames.Type] = PdfNames.Pages };
        var nodeReference = resolver.Add(20, node);
        var root = Node(nodeReference, page);
        var rootReference = resolver.Add(1, root);
        node[PdfNames.Kids] = new PdfArray([nodeReference, rootReference, page]);
        var catalog = new PdfDictionary { [PdfNames.Type] = PdfNames.Catalog, [PdfNames.Pages] = rootReference };
        var issues = new List<PdfIssue>();

        // Act: walk the tree on a worker, so a hang fails the test instead of the run
        var pages = await Task.Run(() => PageTree.Build(catalog, resolver, issues), TestContext.Current.CancellationToken);

        // Assert: the page is listed once; the node itself, the root, and the repeated page are cycles
        Assert.Equal(10, Assert.Single(pages).ObjectId!.Value.Number);
        Assert.Equal(3, issues.Count);
        Assert.All(issues, issue => Assert.Equal(PdfIssueKind.PageTreeCycle, issue.Kind));
        Assert.Equal(new PdfObjectId(20, 0), issues[0].ObjectId);
        Assert.Equal("object 20 0", issues[0].Context["parent"]);
        Assert.Equal(new PdfObjectId(1, 0), issues[1].ObjectId);
        Assert.Equal(new PdfObjectId(10, 0), issues[2].ObjectId);
    }

    /// <summary>
    ///     Proves that the tolerant walk reports kids that are not dictionaries once for their parent, and that a
    ///     node without kids is not an issue.
    /// </summary>
    [Fact]
    public void PageTree_BuildTolerant_NonDictionaryKid_RecordsSkippedNode()
    {
        // Arrange: kids with a number, a dangling reference, a null, a /Pages node whose /Kids is a name, and a page
        var resolver = new TestObjectResolver();
        var emptyNode = new PdfDictionary { [PdfNames.Type] = PdfNames.Pages, [PdfNames.Kids] = new PdfName("None") };
        var root = Node(
            new PdfInteger(7),
            new PdfReference(99, 0),
            PdfNull.Instance,
            resolver.Add(20, emptyNode),
            Page(resolver, 10));
        var issues = new List<PdfIssue>();

        // Act: walk the tree
        var pages = PageTree.Build(Catalog(resolver, root), resolver, issues);

        // Assert: the page is found and one issue names the parent and counts the three skipped kids
        Assert.Equal(10, Assert.Single(pages).ObjectId!.Value.Number);
        var issue = Assert.Single(issues);
        Assert.Equal(PdfIssueKind.SkippedPageTreeNode, issue.Kind);
        Assert.Equal(new PdfObjectId(1, 0), issue.ObjectId);
        Assert.Equal(3, issue.Count);
        Assert.Equal("3", issue.Context["notDictionary"]);
        Assert.Equal("0", issue.Context["loadFailed"]);
        Assert.Equal("0", issue.Context["firstKidIndex"]);
    }

    /// <summary>
    ///     Proves that the tolerant walk reports a kid that cannot be loaded and goes on with the next kid.
    /// </summary>
    [Fact]
    public void PageTree_BuildTolerant_LoadFailureKid_RecordsSkippedNode()
    {
        // Arrange: a kid that refers into a reference cycle (loading it fails), then a page
        var resolver = new TestObjectResolver();
        var root = Node(resolver.Add(30, new PdfReference(31, 0)), Page(resolver, 10));
        resolver.Add(31, new PdfReference(30, 0));
        var issues = new List<PdfIssue>();

        // Act: walk the tree
        var pages = PageTree.Build(Catalog(resolver, root), resolver, issues);

        // Assert: the page after the damaged kid is found; one issue counts the kid that fails to load
        Assert.Equal(10, Assert.Single(pages).ObjectId!.Value.Number);
        var issue = Assert.Single(issues);
        Assert.Equal(PdfIssueKind.SkippedPageTreeNode, issue.Kind);
        Assert.Equal(1, issue.Count);
        Assert.Equal("0", issue.Context["notDictionary"]);
        Assert.Equal("1", issue.Context["loadFailed"]);
    }

    /// <summary>
    ///     Proves that the tolerant walk keeps a page whose own inheritable attribute cannot be loaded, inheriting the
    ///     parent's value and reporting it, while the strict walk still throws.
    /// </summary>
    [Fact]
    public void PageTree_BuildTolerant_UnreadableAttribute_KeepsPageWithInheritedValue()
    {
        // Arrange: a page whose /MediaBox, /CropBox, /Rotate, and /Resources refer into a reference cycle (loading
        // them fails) under a root that defines the first three, and a second page that is intact
        var resolver = new TestObjectResolver();
        var resources = new PdfDictionary();
        var page = resolver.Add(10, new PdfDictionary
        {
            [PdfNames.Type] = PdfNames.Page,
            [PdfNames.MediaBox] = new PdfReference(30, 0),
            [PdfNames.CropBox] = new PdfReference(30, 0),
            [PdfNames.Rotate] = new PdfReference(30, 0),
            [PdfNames.Resources] = new PdfReference(30, 0),
        });
        resolver.Add(30, new PdfReference(31, 0));
        resolver.Add(31, new PdfReference(30, 0));
        var root = Node(page, Page(resolver, 11));
        root[PdfNames.MediaBox] = Box(0, 0, 200, 300);
        root[PdfNames.CropBox] = Box(0, 0, 100, 100);
        root[PdfNames.Rotate] = new PdfInteger(270);
        root[PdfNames.Resources] = resources;
        var catalog = Catalog(resolver, root);
        var issues = new List<PdfIssue>();

        // Act: walk the tree tolerantly
        var pages = PageTree.Build(catalog, resolver, issues);

        // Assert: both pages are kept, the first with the root's attributes, and each unreadable attribute is reported
        Assert.Equal([10, 11], pages.Select(item => item.ObjectId!.Value.Number).ToArray());
        Assert.Equal(new PdfRectangle(0, 0, 200, 300), pages[0].MediaBox);
        Assert.Equal(new PdfRectangle(0, 0, 100, 100), pages[0].CropBox);
        Assert.Equal(270, pages[0].Rotation);
        Assert.Same(resources, pages[0].Resources);
        Assert.Equal(4, issues.Count);
        Assert.All(issues, issue => Assert.Equal(PdfIssueKind.PageAccessFailure, issue.Kind));
        Assert.ThrowsAny<PdfException>(() => PageTree.Build(catalog, resolver));
    }

    /// <summary>
    ///     Proves that the tolerant walk prunes a branch deeper than the limit and records the limit.
    /// </summary>
    [Fact]
    public void PageTree_BuildTolerant_DepthBeyondLimit_PrunesAndRecordsLimit()
    {
        // Arrange: a chain one level deeper than allowed
        var resolver = new TestObjectResolver();
        var root = Chain(resolver, PageTree.MaxDepth + 1);
        var issues = new List<PdfIssue>();

        // Act: walk the tree
        var pages = PageTree.Build(Catalog(resolver, root), resolver, issues);

        // Assert: no page, a limit issue that names the depth limit, and the loss of the pages the chain listed
        Assert.Empty(pages);
        var issue = Assert.Single(issues, item => item.Kind == PdfIssueKind.LimitReached);
        Assert.Equal("PageTreeDepth", issue.LimitName);
        Assert.Equal(PageTree.MaxDepth, issue.LimitValue);
        Assert.Equal(PdfIssueKind.PagesNotRecoverable, Assert.Single(issues, item => item.Kind != PdfIssueKind.LimitReached).Kind);
    }

    /// <summary>
    ///     Proves that the tolerant walk prunes the tree, instead of throwing, when the calling thread's stack is
    ///     nearly exhausted.
    /// </summary>
    [Fact]
    public void PageTree_BuildTolerant_StackNearlyExhausted_PrunesAndRecordsLimit()
    {
        // Arrange: a chain of two levels, well within the limit
        var resolver = new TestObjectResolver();
        var catalog = Catalog(resolver, Chain(resolver, 2));
        var issues = new List<PdfIssue>();
        IReadOnlyList<PdfPage>? pages = null;

        // Act: walk the tree with the stack nearly exhausted
        var failure = StackTestRunner.RunWithStackExhausted(() => pages = PageTree.Build(catalog, resolver, issues));

        // Assert: nothing is thrown; the tree is pruned at the root and the limit is recorded
        Assert.Null(failure);
        Assert.Empty(pages!);
        Assert.Equal("PageTreeDepth", Assert.Single(issues, item => item.Kind == PdfIssueKind.LimitReached).LimitName);
        Assert.Single(issues, item => item.Kind == PdfIssueKind.PagesNotRecoverable);
    }

    /// <summary>
    ///     Proves that the tolerant walk returns no pages and records a page access failure when the catalog has no
    ///     page tree root, or the root cannot be loaded.
    /// </summary>
    [Fact]
    public void PageTree_BuildTolerant_MissingRoot_RecordsPageAccessFailure()
    {
        // Arrange: a catalog whose /Pages is missing, one whose /Pages is a number, and one whose /Pages is a cycle
        var resolver = new TestObjectResolver();
        var missing = new PdfDictionary { [PdfNames.Type] = PdfNames.Catalog };
        var number = new PdfDictionary { [PdfNames.Type] = PdfNames.Catalog, [PdfNames.Pages] = new PdfInteger(3) };
        var cycle = new PdfDictionary { [PdfNames.Type] = PdfNames.Catalog, [PdfNames.Pages] = resolver.Add(30, new PdfReference(31, 0)) };
        resolver.Add(31, new PdfReference(30, 0));

        foreach (var catalog in new[] { missing, number, cycle })
        {
            // Act: walk the tree
            var issues = new List<PdfIssue>();
            var pages = PageTree.Build(catalog, resolver, issues);

            // Assert: no pages, the failure, and the loss of every page with no declared count
            Assert.Empty(pages);
            var issue = Assert.Single(issues, item => item.Kind == PdfIssueKind.PageAccessFailure);
            Assert.Equal(PdfIssueSeverity.Error, issue.Severity);
            var lost = Assert.Single(issues, item => item.Kind == PdfIssueKind.PagesNotRecoverable);
            Assert.Equal(PdfIssueSeverity.Error, lost.Severity);
            Assert.Null(lost.Count);
            Assert.Equal(2, issues.Count);
        }
    }

    /// <summary>
    ///     Proves that the declared count of the root is read as a non-negative 32-bit integer, and is null when the
    ///     entry is absent, of another type, out of range, or cannot be loaded.
    /// </summary>
    [Fact]
    public void PageTree_ReadDeclaredCount_ValidAndInvalidEntries_ReturnsCountOrNull()
    {
        // Arrange: roots with a count, an indirect count, no count, a negative one, a real, a huge one, and a cycle
        var resolver = new TestObjectResolver();
        static PdfDictionary Root(PdfObject? count)
        {
            var root = new PdfDictionary { [PdfNames.Type] = PdfNames.Pages };
            if (count is not null)
            {
                root[PdfNames.Count] = count;
            }

            return root;
        }

        resolver.Add(40, new PdfInteger(7));
        resolver.Add(41, new PdfReference(42, 0));
        resolver.Add(42, new PdfReference(41, 0));

        // Act and assert
        Assert.Equal(5, PageTree.ReadDeclaredCount(Root(new PdfInteger(5)), resolver));
        Assert.Equal(7, PageTree.ReadDeclaredCount(Root(new PdfReference(40, 0)), resolver));
        Assert.Equal(0, PageTree.ReadDeclaredCount(Root(new PdfInteger(0)), resolver));
        Assert.Null(PageTree.ReadDeclaredCount(Root(null), resolver));
        Assert.Null(PageTree.ReadDeclaredCount(Root(new PdfInteger(-1)), resolver));
        Assert.Null(PageTree.ReadDeclaredCount(Root(new PdfReal(1.5)), resolver));
        Assert.Null(PageTree.ReadDeclaredCount(Root(new PdfInteger(long.MaxValue)), resolver));
        Assert.Null(PageTree.ReadDeclaredCount(Root(new PdfReference(41, 0)), resolver));
        Assert.Throws<ArgumentNullException>(() => PageTree.ReadDeclaredCount(null!, resolver));
    }

    /// <summary>
    ///     Proves that the tolerant walk records at most the issue cap and then one issue that says so.
    /// </summary>
    [Fact]
    public void PageTree_BuildTolerant_ManyIssues_CappedWithLimitIssue()
    {
        // Arrange: one page listed 151 times, so that 150 kids are reached a second time
        var resolver = new TestObjectResolver();
        var page = Page(resolver, 10);
        var root = Node(Enumerable.Repeat((PdfObject)page, 151).ToArray());
        var issues = new List<PdfIssue>();

        // Act: walk the tree
        var pages = PageTree.Build(Catalog(resolver, root), resolver, issues);

        // Assert: one page, the capped cycle issues, and the limit issue last
        Assert.Single(pages);
        Assert.Equal(PageTree.MaxIssues + 1, issues.Count);
        Assert.Equal(PdfIssueKind.PageTreeCycle, issues[PageTree.MaxIssues - 1].Kind);
        Assert.Equal(PdfIssueKind.IssueLimitReached, issues[^1].Kind);
        Assert.Equal("PageTreeIssues", issues[^1].LimitName);
    }

    /// <summary>
    ///     Proves that the terminal <see cref="PdfIssueKind.PagesNotRecoverable"/> error is recorded even when the
    ///     issue cap was reached by earlier issues, and no page could be recovered.
    /// </summary>
    [Fact]
    public void PageTree_BuildTolerant_ManyIssuesAndNoPage_StillRecordsPagesNotRecoverable()
    {
        // Arrange: an empty node listed 150 times, so that 149 kids are reached a second time and no page exists
        var resolver = new TestObjectResolver();
        var empty = resolver.Add(10, Node());
        var root = Node(Enumerable.Repeat((PdfObject)empty, 150).ToArray());
        var issues = new List<PdfIssue>();

        // Act: walk the tree
        var pages = PageTree.Build(Catalog(resolver, root), resolver, issues);

        // Assert: the cap and its limit issue are kept, and the page loss is reported after them
        Assert.Empty(pages);
        Assert.Equal(PageTree.MaxIssues, issues.Count(item => item.Kind == PdfIssueKind.PageTreeCycle));
        Assert.Single(issues, item => item.Kind == PdfIssueKind.IssueLimitReached);
        var lost = Assert.Single(issues, item => item.Kind == PdfIssueKind.PagesNotRecoverable);
        Assert.Equal(PdfIssueSeverity.Error, lost.Severity);
        Assert.Same(lost, issues[^1]);
    }

    /// <summary>
    ///     Proves that every issue message of the tolerant walk reads cleanly (a capital letter, a final period, no
    ///     doubled space, no placeholder left in it, no repeated phrase) for each kind of damage the walk reports.
    /// </summary>
    [Fact]
    public void PageTree_BuildTolerant_DamagedTrees_MessagesReadCleanly()
    {
        // Arrange: a catalog without a root, one whose root is a reference cycle, a tree with a cycle, skipped kids, an
        // unreadable attribute, and a depth beyond the limit, and a tree whose issues exceed the cap
        var resolver = new TestObjectResolver();
        resolver.Add(30, new PdfReference(31, 0));
        resolver.Add(31, new PdfReference(30, 0));
        var catalogs = new List<PdfDictionary>
        {
            new() { [PdfNames.Type] = PdfNames.Catalog },
            new() { [PdfNames.Type] = PdfNames.Catalog, [PdfNames.Pages] = new PdfReference(30, 0) },
            Catalog(resolver, Node(new PdfInteger(7), new PdfReference(99, 0), new PdfReference(30, 0))),
            Catalog(resolver, Node(Enumerable.Repeat((PdfObject)Page(resolver, 10), 151).ToArray())),
            Catalog(resolver, Chain(resolver, PageTree.MaxDepth + 1)),
        };
        var unreadable = new PdfDictionary
        {
            [PdfNames.Type] = PdfNames.Page,
            [PdfNames.MediaBox] = new PdfReference(30, 0),
        };
        catalogs.Add(Catalog(resolver, Node(resolver.Add(40, unreadable))));
        var messages = new List<string>();

        // Act: walk each tree
        foreach (var catalog in catalogs)
        {
            var issues = new List<PdfIssue>();
            _ = PageTree.Build(catalog, resolver, issues);
            messages.AddRange(issues.Select(issue => issue.Message));
        }

        // Assert
        IssueMessageAssert.AllReadCleanly(messages);
        Assert.Contains(messages, message => message.StartsWith("The page tree cannot be read", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the tolerant walk reads an intact tree like the strict walk and records nothing.
    /// </summary>
    [Fact]
    public void PageTree_BuildTolerant_IntactTree_SamePagesAndNoIssues()
    {
        // Arrange: a nested tree
        var resolver = new TestObjectResolver();
        var inner = resolver.Add(20, Node(Page(resolver, 11), Page(resolver, 12)));
        var catalog = Catalog(resolver, Node(Page(resolver, 10), inner, Page(resolver, 13)));
        var issues = new List<PdfIssue>();

        // Act: walk the tree both ways
        var tolerant = PageTree.Build(catalog, resolver, issues);
        var strict = PageTree.Build(catalog, resolver);

        // Assert: the same pages and no issues
        Assert.Empty(issues);
        Assert.Equal(strict.Select(page => page.ObjectId), tolerant.Select(page => page.ObjectId));
    }

    /// <summary>
    ///     Proves that the tolerant walk rejects null arguments.
    /// </summary>
    [Fact]
    public void PageTree_BuildTolerant_NullArgument_ThrowsArgumentNullException()
    {
        // Act / Assert: every argument is required
        var issues = new List<PdfIssue>();
        Assert.Throws<ArgumentNullException>(() => PageTree.Build(null!, new TestObjectResolver(), issues));
        Assert.Throws<ArgumentNullException>(() => PageTree.Build([], null!, issues));
        Assert.Throws<ArgumentNullException>(() => PageTree.Build([], new TestObjectResolver(), null!));
    }

    /// <summary>
    ///     Adds a page object to the resolver.
    /// </summary>
    /// <param name="resolver">The resolver.</param>
    /// <param name="number">The object number.</param>
    /// <returns>A reference to the page.</returns>
    private static PdfReference Page(TestObjectResolver resolver, int number) =>
        resolver.Add(number, new PdfDictionary { [PdfNames.Type] = PdfNames.Page });

    /// <summary>
    ///     Creates a <c>/Pages</c> node.
    /// </summary>
    /// <param name="kids">The kids.</param>
    /// <returns>The node dictionary.</returns>
    private static PdfDictionary Node(params PdfObject[] kids) =>
        new() { [PdfNames.Type] = PdfNames.Pages, [PdfNames.Kids] = new PdfArray(kids) };

    /// <summary>
    ///     Creates a rectangle array.
    /// </summary>
    /// <param name="left">The first x coordinate.</param>
    /// <param name="bottom">The first y coordinate.</param>
    /// <param name="right">The second x coordinate.</param>
    /// <param name="top">The second y coordinate.</param>
    /// <returns>The array of four integers.</returns>
    private static PdfArray Box(int left, int bottom, int right, int top) =>
        [new PdfInteger(left), new PdfInteger(bottom), new PdfInteger(right), new PdfInteger(top)];

    /// <summary>
    ///     Creates a catalog whose page tree root is stored as object 1.
    /// </summary>
    /// <param name="resolver">The resolver.</param>
    /// <param name="root">The root node.</param>
    /// <returns>The catalog dictionary.</returns>
    private static PdfDictionary Catalog(TestObjectResolver resolver, PdfDictionary root) =>
        new() { [PdfNames.Type] = PdfNames.Catalog, [PdfNames.Pages] = resolver.Add(1, root) };

    /// <summary>
    ///     Creates a chain of nodes, each the only kid of the previous one, ending in a page.
    /// </summary>
    /// <param name="resolver">The resolver.</param>
    /// <param name="pageDepth">The depth of the page below the root.</param>
    /// <returns>The root node.</returns>
    private static PdfDictionary Chain(TestObjectResolver resolver, int pageDepth)
    {
        // Build from the page upward: the page at depth pageDepth, nodes at depths pageDepth - 1 to 0
        PdfObject current = Page(resolver, 1000);
        for (var depth = pageDepth - 1; depth > 0; depth--)
        {
            current = resolver.Add(100 + depth, Node(current));
        }

        return Node(current);
    }
}
