using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfOutline unit: <see cref="PdfOutline"/>, <see cref="PdfOutlineItem"/>, and
///     <see cref="PdfOutlineItemStyles"/>, and the <see cref="PdfDocument.Outline"/> property.
/// </summary>
/// <remarks>
///     Outlines are written as low-level objects into the catalog of a created document, so each test controls every
///     entry, including the links that make a tree cyclic or broken.
/// </remarks>
public class PdfOutlineTests
{
    /// <summary>
    ///     Proves that a document without an outline has an empty, cached one, and that an outline root that is not a
    ///     dictionary is reported.
    /// </summary>
    [Fact]
    public void PdfOutline_Document_NoOutlineOrBadRoot_EmptyAndCached()
    {
        // Arrange: one document without /Outlines and one whose /Outlines is a number
        using var plain = AnnotationTestFile.CreateDocument(1);
        using var bad = AnnotationTestFile.CreateDocument(1);
        bad.Catalog["Outlines"] = new PdfInteger(5);

        // Act: read the outlines twice
        var first = plain.Outline;
        var second = plain.Outline;
        var broken = bad.Outline;

        // Assert: empty, never null, the same instance, and one defect for the bad root
        Assert.Same(first, second);
        Assert.Empty(first);
        Assert.Equal(0, first.TotalCount);
        Assert.False(first.IsTruncated);
        Assert.Empty(first.Issues);
        Assert.Empty(first.Descendants());
        Assert.Empty(broken);
        Assert.Equal(PdfExtractionIssueKind.MetadataDefect, Assert.Single(broken.Issues).Kind);
    }

    /// <summary>
    ///     Proves that a nested outline is read with titles, levels, children, and open state, and that the items are
    ///     enumerated depth first in pre-order.
    /// </summary>
    [Fact]
    public void PdfOutline_Items_NestedTree_LevelsChildrenAndPreOrder()
    {
        // Arrange: A (open) with children A1 and A2 (A2 has A2a), then B (closed, with a child)
        using var document = AnnotationTestFile.CreateDocument(1);
        var a = Item(document, "A");
        var a1 = Item(document, "A1");
        var a2 = Item(document, "A2");
        var a2a = Item(document, "A2a");
        var b = Item(document, "B");
        var b1 = Item(document, "B1");
        Link(null, a, b);
        Link(a, a1, a2);
        Link(a2, a2a);
        Link(b, b1);
        a.Dictionary["Count"] = new PdfInteger(3);
        b.Dictionary["Count"] = new PdfInteger(-1);
        SetRoot(document, a, b);

        // Act: read the outline
        var outline = document.Outline;

        // Assert: the top level, the nesting, and the pre-order of every item with its level
        Assert.Equal(2, outline.Count);
        Assert.Equal(6, outline.TotalCount);
        Assert.Equal("A", outline[0].Title);
        Assert.Equal(["A", "A1", "A2", "A2a", "B", "B1"], outline.Descendants().Select(item => item.Title));
        Assert.Equal([0, 1, 1, 2, 0, 1], outline.Descendants().Select(item => item.Level));
        Assert.Equal(["A1", "A2", "A2a"], outline[0].Descendants().Select(item => item.Title));
        Assert.Equal(["A", "B"], outline.Select(item => item.Title));
        Assert.True(outline[0].IsOpen);
        Assert.False(outline[1].IsOpen);
        Assert.False(outline[0].Children[0].IsOpen);
        Assert.Same(a.Dictionary, outline[0].Dictionary);
        Assert.Empty(outline[0].Children[0].Children);
        Assert.Equal("  A1", outline[0].Children[0].ToString());
        Assert.Empty(outline.Issues);
        Assert.Throws<ArgumentOutOfRangeException>(() => outline[2]);
    }

    /// <summary>
    ///     Proves that titles are decoded as PDF text strings: UTF-16 with a byte order mark and PDFDocEncoding.
    /// </summary>
    [Fact]
    public void PdfOutline_Titles_Utf16AndPdfDocEncoding_Decoded()
    {
        // Arrange: a UTF-16BE title with a non-Latin letter and a PDFDocEncoding title with a bullet (0x80)
        using var document = AnnotationTestFile.CreateDocument(1);
        var wide = Item(document, null);
        wide.Dictionary["Title"] = new PdfString(new byte[] { 0xFE, 0xFF, 0x4E, 0x2D, 0x00, 0x41 });
        var legacy = Item(document, null);
        legacy.Dictionary["Title"] = new PdfString(new byte[] { 0x41, 0x80 });
        Link(null, wide, legacy);
        SetRoot(document, wide, legacy);

        // Act: read the outline
        var outline = document.Outline;

        // Assert: both decoded
        Assert.Equal("\u4E2DA", outline[0].Title);
        Assert.Equal("A\u2022", outline[1].Title);
    }

    /// <summary>
    ///     Proves that a destination is read from <c>/Dest</c> (explicit and named) and from a go-to action, that other
    ///     actions leave it null, and that the action is kept.
    /// </summary>
    [Fact]
    public void PdfOutline_Destinations_ExplicitNamedAndActions_Resolved()
    {
        // Arrange: items with an explicit destination, a named one, one not found, a go-to action, and a URI action
        using var document = AnnotationTestFile.CreateDocument(3);
        document.Catalog["Dests"] = new PdfDictionary { ["chap"] = new PdfArray([AnnotationTestFile.PageReference(document, 2), new PdfName("Fit")]) };
        var explicitItem = Item(document, "Explicit");
        explicitItem.Dictionary["Dest"] = new PdfArray([AnnotationTestFile.PageReference(document, 1), new PdfName("XYZ"), new PdfInteger(10), new PdfInteger(700), new PdfInteger(0)]);
        var named = Item(document, "Named");
        named.Dictionary["Dest"] = PdfString.FromText("chap");
        var missing = Item(document, "Missing");
        missing.Dictionary["Dest"] = new PdfName("nowhere");
        var goTo = Item(document, "GoTo");
        var goToAction = AnnotationTestFile.Action("GoTo");
        goToAction["D"] = new PdfArray([AnnotationTestFile.PageReference(document, 0), new PdfName("Fit")]);
        goTo.Dictionary["A"] = goToAction;
        var uri = Item(document, "Uri");
        var uriAction = AnnotationTestFile.Action("URI");
        uriAction["URI"] = PdfString.FromText("https://example.com/");
        uri.Dictionary["A"] = uriAction;
        var none = Item(document, "None");
        Link(null, explicitItem, named, missing, goTo, uri, none);
        SetRoot(document, explicitItem, none);

        // Act: read the outline
        var items = document.Outline.ToList();

        // Assert: pages and views of the resolved ones
        Assert.Equal(1, items[0].PageIndex);
        Assert.Equal(PdfDestinationKind.XYZ, items[0].Destination!.Kind);
        Assert.Equal(700.0, items[0].Destination!.Top);
        Assert.Equal(2, items[1].PageIndex);
        Assert.Equal("chap", items[1].Destination!.Name);

        // Assert: a name that is not found is unresolved; the go-to action gives the destination and is kept
        Assert.False(items[2].Destination!.IsResolved);
        Assert.Null(items[2].PageIndex);
        Assert.Equal(0, items[3].PageIndex);
        Assert.IsType<PdfGoToAction>(items[3].Action);

        // Assert: a URI action has no destination; an item without either has neither
        Assert.IsType<PdfUriAction>(items[4].Action);
        Assert.Null(items[4].Destination);
        Assert.Null(items[5].Action);
        Assert.Null(items[5].Destination);
    }

    /// <summary>
    ///     Proves that the color and text style are read, that only the defined style bits are kept, and that a color
    ///     that is not three numbers reads as null.
    /// </summary>
    [Fact]
    public void PdfOutline_Style_ColorAndFlags_Read()
    {
        // Arrange: a red bold italic item, a bold one with extra bits, a plain one, and ones with bad colors
        using var document = AnnotationTestFile.CreateDocument(1);
        var red = Item(document, "Red");
        red.Dictionary["C"] = AnnotationTestFile.Numbers(1, 0, 0.5);
        red.Dictionary["F"] = new PdfInteger(3);
        var bold = Item(document, "Bold");
        bold.Dictionary["F"] = new PdfInteger(2 | 4 | 8);
        var plain = Item(document, "Plain");
        plain.Dictionary["F"] = PdfString.FromText("3");
        var shortColor = Item(document, "Short");
        shortColor.Dictionary["C"] = AnnotationTestFile.Numbers(1, 0);
        var nameColor = Item(document, "Name");
        nameColor.Dictionary["C"] = new PdfArray([new PdfInteger(1), new PdfName("x"), new PdfInteger(0)]);
        Link(null, red, bold, plain, shortColor, nameColor);
        SetRoot(document, red, nameColor);

        // Act: read the outline
        var items = document.Outline.ToList();

        // Assert: the red item, the defined bits only, and the defaults
        Assert.Equal(new[] { 1.0, 0.0, 0.5 }, items[0].Color!);
        Assert.True(items[0].IsBold);
        Assert.True(items[0].IsItalic);
        Assert.Equal(PdfOutlineItemStyles.Bold | PdfOutlineItemStyles.Italic, items[0].Style);
        Assert.Equal(PdfOutlineItemStyles.Bold, items[1].Style);
        Assert.False(items[1].IsItalic);
        Assert.Equal(PdfOutlineItemStyles.None, items[2].Style);
        Assert.Null(items[2].Color);
        Assert.Null(items[3].Color);
        Assert.Null(items[4].Color);
    }

    /// <summary>
    ///     Proves that a cycle and a link to a missing or non-dictionary object end the list they are met in, keeping the
    ///     items read before, and that each kind of defect is reported once.
    /// </summary>
    [Fact]
    public void PdfOutline_Links_CyclesAndBrokenChains_EndWithIssues()
    {
        // Arrange: A -> S -> D -> E -> (missing object); A's child C lists A again; D's /First is a number
        using var document = AnnotationTestFile.CreateDocument(1);
        var a = Item(document, "A");
        var c = Item(document, "C");
        var s = Item(document, "S");
        var d = Item(document, "D");
        var e = Item(document, "E");
        a.Dictionary["Next"] = s.Reference;
        s.Dictionary["Next"] = d.Reference;
        d.Dictionary["Next"] = e.Reference;
        e.Dictionary["Next"] = new PdfReference(new PdfObjectId(9999, 0));
        a.Dictionary["First"] = c.Reference;
        c.Dictionary["First"] = a.Reference;
        d.Dictionary["First"] = new PdfInteger(7);
        SetRoot(document, a, e);

        // Act: read the outline
        var outline = document.Outline;

        // Assert: every item once; the repeat of A is one defect, and the two broken links share one message
        Assert.Equal(["A", "C", "S", "D", "E"], outline.Descendants().Select(item => item.Title));
        Assert.Equal(5, outline.TotalCount);
        Assert.False(outline.IsTruncated);
        Assert.Equal(2, outline.Issues.Count);
        Assert.All(outline.Issues, issue => Assert.Equal(PdfExtractionIssueKind.MetadataDefect, issue.Kind));
    }

    /// <summary>
    ///     Proves that an item that lists itself as its own sibling is read once.
    /// </summary>
    [Fact]
    public void PdfOutline_Links_SelfReference_ReadOnce()
    {
        // Arrange: an item whose /Next is itself
        using var document = AnnotationTestFile.CreateDocument(1);
        var only = Item(document, "Only");
        only.Dictionary["Next"] = only.Reference;
        SetRoot(document, only, only);

        // Act: read the outline
        var outline = document.Outline;

        // Assert: one item and one issue
        Assert.Equal("Only", Assert.Single(outline).Title);
        Assert.Single(outline.Issues);
    }

    /// <summary>
    ///     Proves that nesting deeper than 64 levels is not read and is reported as a limit.
    /// </summary>
    [Fact]
    public void PdfOutline_Bounds_TooDeep_TruncatedWithLimitIssue()
    {
        // Arrange: a chain of 70 items, each the only child of the one before
        using var document = AnnotationTestFile.CreateDocument(1);
        var chain = Enumerable.Range(0, 70).Select(index => Item(document, $"L{index}")).ToList();
        for (var index = 0; index < chain.Count - 1; index++)
        {
            Link(chain[index], chain[index + 1]);
        }

        SetRoot(document, chain[0], chain[0]);

        // Act: read the outline
        var outline = document.Outline;

        // Assert: levels 0 to 63, the flag, and one limit issue that names the limit
        Assert.Equal(64, outline.TotalCount);
        Assert.Equal(63, outline.Descendants().Max(item => item.Level));
        Assert.True(outline.IsTruncated);
        var issue = Assert.Single(outline.Issues);
        Assert.Equal(PdfExtractionIssueKind.LimitReached, issue.Kind);
        Assert.Equal("OutlineDepth", issue.LimitName);
        Assert.Equal(64, issue.LimitValue);
    }

    /// <summary>
    ///     Proves that more than 100,000 items are not kept and are reported as a limit.
    /// </summary>
    [Fact]
    public void PdfOutline_Bounds_TooManyItems_TruncatedWithLimitIssue()
    {
        // Arrange: 100,001 top-level items
        using var document = AnnotationTestFile.CreateDocument(1);
        var items = Enumerable.Range(0, PdfOutline.MaxItems + 1).Select(index => Item(document, "x")).ToList();
        Link(null, items.ToArray());
        SetRoot(document, items[0], items[^1]);

        // Act: read the outline
        var outline = document.Outline;

        // Assert: 100,000 kept, the flag, and one limit issue that names the limit
        Assert.Equal(PdfOutline.MaxItems, outline.Count);
        Assert.Equal(PdfOutline.MaxItems, outline.TotalCount);
        Assert.True(outline.IsTruncated);
        var issue = Assert.Single(outline.Issues);
        Assert.Equal(PdfExtractionIssueKind.LimitReached, issue.Kind);
        Assert.Equal("OutlineItems", issue.LimitName);
    }

    /// <summary>
    ///     Proves that a missing title is empty and reported, and that a title of 5,000 characters is cut at 4,096.
    /// </summary>
    [Fact]
    public void PdfOutline_Titles_MissingOrTooLong_EmptyOrCutWithIssue()
    {
        // Arrange: an item without a title, one whose title is a number, and one with a very long title
        using var document = AnnotationTestFile.CreateDocument(1);
        var missing = Item(document, null);
        var number = Item(document, null);
        number.Dictionary["Title"] = new PdfInteger(1);
        var longTitle = Item(document, new string('x', 5000));
        Link(null, missing, number, longTitle);
        SetRoot(document, missing, longTitle);

        // Act: read the outline
        var items = document.Outline.ToList();

        // Assert: empty titles, the cut title, and one issue for each kind of defect
        Assert.Equal(string.Empty, items[0].Title);
        Assert.Equal(string.Empty, items[1].Title);
        Assert.Equal(PdfOutline.MaxTitleLength, items[2].Title.Length);
        Assert.Equal(2, document.Outline.Issues.Count);
    }

    /// <summary>
    ///     Proves that reading after disposal throws and that concurrent first reads share one snapshot.
    /// </summary>
    [Fact]
    public async Task PdfOutline_Document_DisposedAndConcurrent_ThrowsAndSharesInstance()
    {
        // Arrange: a document with an outline, read from many threads at once
        using var document = AnnotationTestFile.CreateDocument(1);
        var only = Item(document, "Only");
        Link(null, only);
        SetRoot(document, only, only);

        // Act: first access from eight tasks
        var outlines = Enumerable.Range(0, 8).Select(_ => Task.Run(() => document.Outline, TestContext.Current.CancellationToken)).ToArray();
        var results = await Task.WhenAll(outlines);

        // Assert: one instance, and a disposed document refuses
        Assert.Single(results.Distinct());
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => document.Outline);
    }

    /// <summary>
    ///     An outline item under construction: its reference and dictionary.
    /// </summary>
    /// <param name="Reference">The reference to the item.</param>
    /// <param name="Dictionary">The item dictionary.</param>
    private sealed record TestItem(PdfReference Reference, PdfDictionary Dictionary);

    /// <summary>
    ///     Adds an outline item object to a document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="title">The title, or null to leave it out.</param>
    /// <returns>The item.</returns>
    private static TestItem Item(PdfDocument document, string? title)
    {
        var dictionary = new PdfDictionary();
        if (title is not null)
        {
            dictionary["Title"] = PdfString.FromText(title);
        }

        return new TestItem(document.AddObject(dictionary), dictionary);
    }

    /// <summary>
    ///     Links items as siblings under a parent: <c>/Parent</c>, <c>/Prev</c>, <c>/Next</c>, <c>/First</c>, and
    ///     <c>/Last</c>.
    /// </summary>
    /// <param name="parent">The parent item, or null for the top level (only the siblings are linked).</param>
    /// <param name="items">The siblings, in order.</param>
    private static void Link(TestItem? parent, params TestItem[] items)
    {
        for (var index = 0; index < items.Length; index++)
        {
            if (parent is not null)
            {
                items[index].Dictionary["Parent"] = parent.Reference;
            }

            if (index > 0)
            {
                items[index].Dictionary["Prev"] = items[index - 1].Reference;
            }

            if (index < items.Length - 1)
            {
                items[index].Dictionary["Next"] = items[index + 1].Reference;
            }
        }

        if (parent is not null)
        {
            parent.Dictionary["First"] = items[0].Reference;
            parent.Dictionary["Last"] = items[^1].Reference;
        }
    }

    /// <summary>
    ///     Writes the outline root into the catalog.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="first">The first top-level item.</param>
    /// <param name="last">The last top-level item.</param>
    private static void SetRoot(PdfDocument document, TestItem first, TestItem last)
    {
        var root = new PdfDictionary
        {
            [PdfName.Type] = new PdfName("Outlines"),
            ["First"] = first.Reference,
            ["Last"] = last.Reference,
        };
        document.Catalog["Outlines"] = document.AddObject(root);
    }
}
