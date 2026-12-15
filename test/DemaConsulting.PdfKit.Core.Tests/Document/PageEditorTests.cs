using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the <see cref="PageEditor"/> class.
/// </summary>
/// <remarks>
///     Page trees are built in memory in a <see cref="TrackingTestResolver"/>, which plays the document: its table
///     holds the existing objects and its tracker the new ones. The page lists come from the real
///     <see cref="PageTree"/>, a documented dependency of the editor, which is also used to read the tree back.
/// </remarks>
public class PageEditorTests
{

    /// <summary>
    ///     Proves that pages inserted at the start, in the middle, and at the end of a flat tree take those positions
    ///     with their parent set and the counts updated.
    /// </summary>
    [Fact]
    public void PageEditor_InsertAt_Positions_InsertsInOrder()
    {
        // Arrange: a flat tree of pages 10 and 11
        var resolver = new TrackingTestResolver();
        var catalog = Catalog(resolver, Node(Page(resolver, 10), Page(resolver, 11)));

        // Act: insert new pages at 0, then 2 (the middle), then at the end
        foreach (var index in new[] { 0, 2, 4 })
        {
            var pages = PageTree.Build(catalog, resolver);
            var point = PageEditor.FindInsertionPoint(catalog, resolver, pages, index);
            var page = NewPage();
            PageEditor.InsertAt(point, [(resolver.Tracker.Add(page), page)], resolver);
        }

        var result = PageEditor.UpdateCounts(catalog, resolver);

        // Assert: the new pages 1000 to 1002 at their positions, under the root, with the count updated
        Assert.Equal([1000, 10, 1001, 11, 1002], result.Select(page => page.ObjectId!.Value.Number));
        Assert.All(result.Where(page => page.ObjectId!.Value.Number >= 1000), page => Assert.Equal(new PdfReference(1, 0), page.Dictionary[PdfNames.Parent]));
        Assert.Equal(5, Assert.IsType<PdfInteger>(Root(resolver)[PdfNames.Count]).Value);
    }

    /// <summary>
    ///     Proves that a page inserted into an empty tree joins the root.
    /// </summary>
    [Fact]
    public void PageEditor_InsertAt_EmptyTree_AddsToRoot()
    {
        // Arrange: an empty tree whose root has no kids array
        var resolver = new TrackingTestResolver();
        var catalog = Catalog(resolver, new PdfDictionary { [PdfNames.Type] = PdfNames.Pages, [PdfNames.Count] = new PdfInteger(0) });

        // Act: insert a page
        var point = PageEditor.FindInsertionPoint(catalog, resolver, PageTree.Build(catalog, resolver), 0);
        var page = NewPage();
        PageEditor.InsertAt(point, [(resolver.Tracker.Add(page), page)], resolver);
        var result = PageEditor.UpdateCounts(catalog, resolver);

        // Assert: one page under the root, with explicit empty resources
        Assert.Single(result);
        Assert.Equal(new PdfReference(1, 0), page[PdfNames.Parent]);
        Assert.Empty(Assert.IsType<PdfDictionary>(page[PdfNames.Resources]));
        Assert.Equal(1, Assert.IsType<PdfInteger>(Root(resolver)[PdfNames.Count]).Value);
    }

    /// <summary>
    ///     Proves that a page inserted under a node that defines a crop box and a rotation gets its media box as
    ///     crop box and no rotation, so the node does not change its appearance.
    /// </summary>
    [Fact]
    public void PageEditor_InsertAt_ParentWithCropBoxAndRotation_AppliesDefaults()
    {
        // Arrange: a root that crops and rotates its page
        var resolver = new TrackingTestResolver();
        var root = Node(Page(resolver, 10));
        root[PdfNames.CropBox] = Box(5, 5, 50, 50);
        root[PdfNames.Rotate] = new PdfInteger(90);
        var catalog = Catalog(resolver, root);

        // Act: append a page of 200 by 300
        var point = PageEditor.FindInsertionPoint(catalog, resolver, PageTree.Build(catalog, resolver), 1);
        var page = NewPage();
        PageEditor.InsertAt(point, [(resolver.Tracker.Add(page), page)], resolver);
        var result = PageEditor.UpdateCounts(catalog, resolver);

        // Assert: the new page is neither rotated nor cropped
        Assert.Equal(0, result[1].Rotation);
        Assert.Equal(new PdfRectangle(0, 0, 200, 300), result[1].CropBox);
        Assert.Equal(90, result[0].Rotation);
    }

    /// <summary>
    ///     Proves that insertion points outside the page list, and parents that are not indirect objects, are
    ///     refused before anything changes.
    /// </summary>
    [Fact]
    public void PageEditor_FindInsertionPoint_InvalidPlaces_Throw()
    {
        // Arrange: a tree whose second page sits in a direct node
        var resolver = new TrackingTestResolver();
        var catalog = Catalog(resolver, Node(Page(resolver, 10), Node(Page(resolver, 11))));
        var pages = PageTree.Build(catalog, resolver);

        // Act / Assert: negative and too large positions, and the direct node, are refused
        Assert.Throws<ArgumentOutOfRangeException>(() => PageEditor.FindInsertionPoint(catalog, resolver, pages, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PageEditor.FindInsertionPoint(catalog, resolver, pages, 3));
        Assert.Throws<PdfUnsupportedFeatureException>(() => PageEditor.FindInsertionPoint(catalog, resolver, pages, 1));
    }

    /// <summary>
    ///     Proves that removing the only page of an intermediate node removes the node too and updates the counts.
    /// </summary>
    [Fact]
    public void PageEditor_Remove_LastPageOfNode_PrunesNodeAndUpdatesCounts()
    {
        // Arrange: root -> [node 2 -> [10, 11], node 3 -> [12]]
        var resolver = new TrackingTestResolver();
        var catalog = TwoLevelTree(resolver);
        var pages = PageTree.Build(catalog, resolver);

        // Act: remove page 12
        PageEditor.Remove(pages, 2, resolver);
        var result = PageEditor.UpdateCounts(catalog, resolver);

        // Assert: node 3 is gone, and the root counts two pages
        Assert.Equal([10, 11], result.Select(page => page.ObjectId!.Value.Number));
        Assert.Equal(new PdfObject[] { new PdfReference(2, 0) }, Root(resolver).Get<PdfArray>(PdfNames.Kids)!);
        Assert.Equal(2, Assert.IsType<PdfInteger>(Root(resolver)[PdfNames.Count]).Value);
    }

    /// <summary>
    ///     Proves that removing the only page leaves an empty root, which is never pruned.
    /// </summary>
    [Fact]
    public void PageEditor_Remove_OnlyPage_LeavesEmptyRoot()
    {
        // Arrange: a tree with one page
        var resolver = new TrackingTestResolver();
        var catalog = Catalog(resolver, Node(Page(resolver, 10)));

        // Act: remove it
        PageEditor.Remove(PageTree.Build(catalog, resolver), 0, resolver);
        var result = PageEditor.UpdateCounts(catalog, resolver);

        // Assert: no pages, an empty root with a zero count
        Assert.Empty(result);
        Assert.Empty(Root(resolver).Get<PdfArray>(PdfNames.Kids)!);
        Assert.Equal(0, Assert.IsType<PdfInteger>(Root(resolver)[PdfNames.Count]).Value);
        Assert.Throws<ArgumentOutOfRangeException>(() => PageEditor.Remove(result, 0, resolver));
    }

    /// <summary>
    ///     Proves that a page moved into another subtree owns the attributes it inherited, keeping its effective
    ///     media box, rotation, and resources, and that the counts of both subtrees are updated.
    /// </summary>
    [Fact]
    public void PageEditor_Move_ToOtherSubtree_MaterializesInheritedAttributes()
    {
        // Arrange: root (rotated 90) -> [node 2 (own media box and resources) -> [10, 11], node 3 (cropped) -> [12]]
        var resolver = new TrackingTestResolver();
        var catalog = TwoLevelTree(resolver);
        var pages = PageTree.Build(catalog, resolver);
        var before = pages[0];

        // Act: move page 10 to the end, after page 12 in node 3
        PageEditor.Move(pages, 0, 2, resolver);
        var result = PageEditor.UpdateCounts(catalog, resolver);

        // Assert: same effective attributes, the resources still a reference, a new parent, and updated counts
        var moved = result[2];
        Assert.Equal([11, 12, 10], result.Select(page => page.ObjectId!.Value.Number));
        Assert.Equal(before.MediaBox, moved.MediaBox);
        Assert.Equal(before.CropBox, moved.CropBox);
        Assert.Equal(before.Rotation, moved.Rotation);
        Assert.Same(before.Resources, moved.Resources);
        Assert.Equal(new PdfReference(50, 0), moved.Dictionary[PdfNames.Resources]);
        Assert.Equal(new PdfReference(3, 0), moved.Dictionary[PdfNames.Parent]);
        Assert.Equal(1, Assert.IsType<PdfInteger>(Resolved(resolver, 2)[PdfNames.Count]).Value);
        Assert.Equal(2, Assert.IsType<PdfInteger>(Resolved(resolver, 3)[PdfNames.Count]).Value);
    }

    /// <summary>
    ///     Proves that a page moved within its parent is reordered without gaining inherited entries.
    /// </summary>
    [Fact]
    public void PageEditor_Move_WithinParent_ReordersWithoutMaterializing()
    {
        // Arrange: a flat tree whose root defines the media box
        var resolver = new TrackingTestResolver();
        var root = Node(Page(resolver, 10), Page(resolver, 11), Page(resolver, 12));
        root[PdfNames.MediaBox] = Box(0, 0, 100, 100);
        var catalog = Catalog(resolver, root);

        // Act: move the last page to the front
        PageEditor.Move(PageTree.Build(catalog, resolver), 2, 0, resolver);
        var result = PageEditor.UpdateCounts(catalog, resolver);

        // Assert: reordered, still inheriting
        Assert.Equal([12, 10, 11], result.Select(page => page.ObjectId!.Value.Number));
        Assert.False(result[0].Dictionary.ContainsKey(PdfNames.MediaBox));
        Assert.Equal(new PdfRectangle(0, 0, 100, 100), result[0].MediaBox);
    }

    /// <summary>
    ///     Proves that invalid moves are refused, including moving a page written directly in its parent, and
    ///     that a move to the same position changes nothing.
    /// </summary>
    [Fact]
    public void PageEditor_Move_InvalidMoves_Throw()
    {
        // Arrange: a root holding an indirect and a direct page
        var resolver = new TrackingTestResolver();
        var catalog = Catalog(resolver, Node(Page(resolver, 10), new PdfDictionary { [PdfNames.Type] = PdfNames.Page }));
        var pages = PageTree.Build(catalog, resolver);

        // Act: move a page to its own position
        PageEditor.Move(pages, 0, 0, resolver);

        // Assert: nothing changed, and invalid moves are refused
        Assert.Equal(2, Root(resolver).Get<PdfArray>(PdfNames.Kids)!.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => PageEditor.Move(pages, -1, 0, resolver));
        Assert.Throws<ArgumentOutOfRangeException>(() => PageEditor.Move(pages, 0, 2, resolver));
        Assert.Throws<PdfUnsupportedFeatureException>(() => PageEditor.Move(pages, 1, 0, resolver));
    }

    /// <summary>
    ///     Proves that correct counts are left unmodified and wrong ones are rewritten.
    /// </summary>
    [Fact]
    public void PageEditor_UpdateCounts_CorrectAndWrongCounts_RewritesOnlyWrongOnes()
    {
        // Arrange: node 2 with a correct count and the root with a wrong one, all marked unmodified
        var resolver = new TrackingTestResolver();
        var catalog = TwoLevelTree(resolver);
        var node = Resolved(resolver, 2);
        node[PdfNames.Count] = new PdfInteger(2);
        Root(resolver)[PdfNames.Count] = new PdfInteger(99);
        ChangeTracker.MarkUnmodified(node);
        ChangeTracker.MarkUnmodified(Root(resolver));

        // Act: update the counts
        PageEditor.UpdateCounts(catalog, resolver);

        // Assert: node 2 untouched, the root corrected
        Assert.False(ChangeTracker.IsModified(node));
        Assert.Equal(3, Assert.IsType<PdfInteger>(Root(resolver)[PdfNames.Count]).Value);
    }

    /// <summary>
    ///     Builds root (object 1, rotated 90) -> [node 2 (media box 0 0 300 400, resources object 50) -> [pages 10,
    ///     11], node 3 (crop box) -> [page 12]].
    /// </summary>
    /// <param name="resolver">The resolver to add the objects to.</param>
    /// <returns>The catalog.</returns>
    private static PdfDictionary TwoLevelTree(TrackingTestResolver resolver)
    {
        var left = Node(Page(resolver, 10), Page(resolver, 11));
        left[PdfNames.MediaBox] = Box(0, 0, 300, 400);
        left[PdfNames.Resources] = resolver.Add(50, new PdfDictionary { ["Font"] = new PdfDictionary() });
        var right = Node(Page(resolver, 12));
        right[PdfNames.CropBox] = Box(10, 10, 20, 20);
        var root = Node(resolver.Add(2, left), resolver.Add(3, right));
        root[PdfNames.Rotate] = new PdfInteger(90);
        return Catalog(resolver, root);
    }

    /// <summary>
    ///     Creates a new page dictionary of 200 by 300.
    /// </summary>
    /// <returns>The page dictionary.</returns>
    private static PdfDictionary NewPage() =>
        new() { [PdfNames.Type] = PdfNames.Page, [PdfNames.MediaBox] = Box(0, 0, 200, 300) };

    /// <summary>
    ///     Adds a page object to the resolver.
    /// </summary>
    /// <param name="resolver">The resolver.</param>
    /// <param name="number">The object number.</param>
    /// <returns>A reference to the page.</returns>
    private static PdfReference Page(TrackingTestResolver resolver, int number) =>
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
    private static PdfDictionary Catalog(TrackingTestResolver resolver, PdfDictionary root) =>
        new() { [PdfNames.Type] = PdfNames.Catalog, [PdfNames.Pages] = resolver.Add(1, root) };

    /// <summary>
    ///     Returns the root node, object 1.
    /// </summary>
    /// <param name="resolver">The resolver.</param>
    /// <returns>The root node.</returns>
    private static PdfDictionary Root(TrackingTestResolver resolver) => Resolved(resolver, 1);

    /// <summary>
    ///     Returns a dictionary object by number.
    /// </summary>
    /// <param name="resolver">The resolver.</param>
    /// <param name="number">The object number.</param>
    /// <returns>The dictionary.</returns>
    private static PdfDictionary Resolved(TrackingTestResolver resolver, int number) =>
        Assert.IsType<PdfDictionary>(resolver.GetObject(new PdfObjectId(number, 0)));
}
