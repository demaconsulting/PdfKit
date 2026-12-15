using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the outline writing members of the PdfOutline unit: <see cref="PdfOutlineBuilder"/>,
///     <see cref="PdfOutlineItemBuilder"/>, and <see cref="PdfDestinationTarget"/>.
/// </summary>
/// <remarks>
///     Every test writes through the builder and checks the result with the independent outline and destination readers
///     of a reopened document, and with the raw dictionaries for the entries the readers do not expose.
/// </remarks>
public class PdfOutlineBuilderTests
{
    /// <summary>
    ///     Reads the dictionary an entry of another dictionary refers to.
    /// </summary>
    /// <param name="document">The document that resolves the reference.</param>
    /// <param name="owner">The dictionary that has the entry.</param>
    /// <param name="key">The entry key.</param>
    /// <returns>The resolved dictionary.</returns>
    private static PdfDictionary Follow(PdfDocument document, PdfDictionary owner, string key) =>
        Assert.IsType<PdfDictionary>(document.Resolve(owner[key]));

    /// <summary>
    ///     Proves that a nested outline round-trips: titles (including a title that needs UTF-16), levels, destinations
    ///     with their views, open and closed state, colors, and styles.
    /// </summary>
    [Fact]
    public void PdfOutlineBuilder_Add_NestedItems_RoundTrip()
    {
        // Arrange: three pages and an outline that uses every kind of detail
        using var document = AnnotationTestFile.CreateDocument(3);
        var pages = document.Pages;
        var chapter = document.OutlineBuilder.Add("Chapter 1", PdfDestinationTarget.Fit(pages[0]), isOpen: true);
        chapter.Add("Section 1.1", PdfDestinationTarget.Position(pages[1], 72, 700, 1.5));
        var colored = chapter.Add("Café – 概要", PdfDestinationTarget.FitWidth(pages[2], 500), style: PdfOutlineItemStyles.Bold | PdfOutlineItemStyles.Italic);
        colored.Color = PdfColor.FromRgb(1, 0, 0.5);
        var appendix = document.OutlineBuilder.Add("Appendix", PdfDestinationTarget.Named("app-a"));
        appendix.Add("Hidden child", PdfDestinationTarget.FitRectangle(pages[1], new PdfRectangle(10, 20, 300, 400)));

        // Act: save and read back
        using var reopened = PdfDocument.Open(document.ToArray());
        var outline = reopened.Outline;

        // Assert: the structure and every detail
        Assert.Equal(["Chapter 1", "Appendix"], outline.Select(item => item.Title));
        var first = outline[0];
        Assert.True(first.IsOpen);
        Assert.Equal(0, first.PageIndex);
        Assert.Equal(PdfDestinationKind.Fit, first.Destination!.Kind);
        Assert.Equal(["Section 1.1", "Café – 概要"], first.Children.Select(item => item.Title));
        var position = first.Children[0].Destination!;
        Assert.Equal(PdfDestinationKind.XYZ, position.Kind);
        Assert.Equal(new double?[] { 72, 700, 1.5 }, new[] { position.Left, position.Top, position.Zoom });
        Assert.Equal(1, position.PageIndex);
        var styled = first.Children[1];
        Assert.Equal(PdfDestinationKind.FitH, styled.Destination!.Kind);
        Assert.Equal(2, styled.PageIndex);
        Assert.Equal(500.0, styled.Destination.Top);
        Assert.True(styled.IsBold && styled.IsItalic);
        Assert.Equal([1.0, 0.0, 0.5], styled.Color);
        Assert.Null(first.Children[0].Color);
        var last = outline[1];
        Assert.False(last.IsOpen);
        Assert.Equal("app-a", last.Destination!.Name);
        Assert.False(last.Destination.IsResolved);
        var rectangle = last.Children[0].Destination!;
        Assert.Equal(PdfDestinationKind.FitR, rectangle.Kind);
        Assert.Equal(new double?[] { 10, 20, 300, 400 }, new[] { rectangle.Left, rectangle.Bottom, rectangle.Right, rectangle.Top });
        Assert.Equal(5, outline.TotalCount);
        Assert.Empty(outline.Issues);
    }

    /// <summary>
    ///     Proves that the links and counts follow ISO 32000-2 §12.3.3: /First, /Last, /Next, /Prev, /Parent, and a
    ///     /Count that is the number of visible descendants, negative for a closed item and with nested open items
    ///     included.
    /// </summary>
    [Fact]
    public void PdfOutlineBuilder_Complete_LinksAndCounts_FollowSpecification()
    {
        // Arrange: A (open) with A1 (open, two children) and A2; B (closed) with two children
        using var document = AnnotationTestFile.CreateDocument(1);
        var target = PdfDestinationTarget.Fit(document.Pages[0]);
        var builder = document.OutlineBuilder;
        var a = builder.Add("A", target, isOpen: true);
        var a1 = a.Add("A1", target, isOpen: true);
        a1.Add("A1a", target);
        a1.Add("A1b", target);
        a.Add("A2", target);
        var b = builder.Add("B", target);
        b.Add("B1", target);
        b.Add("B2", target);

        // Act: save and open the result
        using var reopened = PdfDocument.Open(document.ToArray());
        var root = Assert.IsType<PdfDictionary>(reopened.Resolve(reopened.Catalog["Outlines"]));
        var itemA = Follow(reopened, root, "First");
        var itemB = Follow(reopened, root, "Last");
        var itemA1 = Follow(reopened, itemA, "First");
        var itemA2 = Follow(reopened, itemA, "Last");

        // Assert: the counts
        Assert.Equal("Outlines", ((PdfName)root[PdfNames.Type]).Value);
        Assert.Equal(6L, ((PdfInteger)root["Count"]).Value);
        Assert.Equal(4L, ((PdfInteger)itemA["Count"]).Value);
        Assert.Equal(2L, ((PdfInteger)itemA1["Count"]).Value);
        Assert.Equal(-2L, ((PdfInteger)itemB["Count"]).Value);
        Assert.False(itemA2.ContainsKey("Count"));

        // Assert: the links between siblings and to the parent
        Assert.Same(itemB, Follow(reopened, itemA, "Next"));
        Assert.Same(itemA, Follow(reopened, itemB, "Prev"));
        Assert.Same(itemA2, Follow(reopened, itemA1, "Next"));
        Assert.Same(itemA1, Follow(reopened, itemA2, "Prev"));
        Assert.Same(itemA, Follow(reopened, itemA1, "Parent"));
        Assert.Same(root, Follow(reopened, itemA, "Parent"));
        Assert.False(itemA.ContainsKey("Prev"));
        Assert.False(itemB.ContainsKey("Next"));
    }

    /// <summary>
    ///     Proves that a title that PDFDocEncoding can represent is written as a literal string and any other title as
    ///     UTF-16BE with a byte order mark.
    /// </summary>
    [Fact]
    public void PdfOutlineBuilder_Complete_Titles_UseTextStringEncoding()
    {
        // Arrange: one plain title and one with characters outside PDFDocEncoding
        using var document = AnnotationTestFile.CreateDocument(1);
        var target = PdfDestinationTarget.Fit(document.Pages[0]);
        document.OutlineBuilder.Add("Plain Café", target);
        document.OutlineBuilder.Add("概要", target);

        // Act: save and read the raw titles
        using var reopened = PdfDocument.Open(document.ToArray());
        var root = Assert.IsType<PdfDictionary>(reopened.Resolve(reopened.Catalog["Outlines"]));
        var plain = Follow(reopened, root, "First");
        var wide = Follow(reopened, root, "Last");

        // Assert: PDFDocEncoding bytes and a UTF-16BE string with the byte order mark
        var plainTitle = Assert.IsType<PdfString>(plain[PdfNames.Title]);
        var wideTitle = Assert.IsType<PdfString>(wide[PdfNames.Title]);
        Assert.NotEqual(0xFE, plainTitle.Bytes.Span[0]);
        Assert.Equal([0xFE, 0xFF], wideTitle.Bytes.Span[..2].ToArray());
        Assert.Equal("概要", wideTitle.ToText());
    }

    /// <summary>
    ///     Proves that reading the outline of the document, or saving it again, writes what the builder holds, reuses
    ///     the objects of the earlier write, and shows a later change.
    /// </summary>
    [Fact]
    public void PdfOutlineBuilder_Complete_ReadAndSaveAgain_ReusesObjectsAndShowsChanges()
    {
        // Arrange: a one-item outline with a child, read through the document before any save
        using var document = AnnotationTestFile.CreateDocument(1);
        var target = PdfDestinationTarget.Fit(document.Pages[0]);
        var parent = document.OutlineBuilder.Add("Parent", target);
        parent.Add("Child", target);
        var closed = document.Outline;
        var firstSize = document.ToArray().Length;

        // Act: open the parent, read again, and save again
        parent.IsOpen = true;
        var open = document.Outline;
        var secondSize = document.ToArray().Length;

        // Assert: the change is seen at once and the second save has the same objects
        Assert.False(closed[0].IsOpen);
        Assert.True(open[0].IsOpen);
        Assert.NotSame(closed, open);
        Assert.Same(open, document.Outline);
        Assert.InRange(Math.Abs(secondSize - firstSize), 0, 8);
        Assert.Equal(document.Outline[0].Children[0].Title, PdfDocument.Open(document.ToArray()).Outline[0].Children[0].Title);
    }

    /// <summary>
    ///     Proves that by default the items are appended to the outline the document already has, in a full save and in
    ///     an incremental update that leaves the original bytes unchanged.
    /// </summary>
    [Fact]
    public void PdfOutlineBuilder_Complete_ExistingOutline_AppendsInFullAndIncrementalSaves()
    {
        // Arrange: a saved document with a two-item outline, one of them with a child
        using var source = AnnotationTestFile.CreateDocument(2);
        var sourceTarget = PdfDestinationTarget.Fit(source.Pages[0]);
        source.OutlineBuilder.Add("One", sourceTarget, isOpen: true).Add("One a", sourceTarget);
        source.OutlineBuilder.Add("Two", sourceTarget);
        var original = source.ToArray();

        // Act: append two items to a copy, in a full save and in an incremental update
        using var full = PdfDocument.Open(original);
        full.OutlineBuilder.Add("Three", PdfDestinationTarget.Fit(full.Pages[1]));
        full.OutlineBuilder.Add("Four", PdfDestinationTarget.Fit(full.Pages[1]), isOpen: true).Add("Four a", PdfDestinationTarget.Fit(full.Pages[1]));
        var fullBytes = full.ToArray();
        using var incremental = PdfDocument.Open(original);
        incremental.OutlineBuilder.Add("Three", PdfDestinationTarget.Fit(incremental.Pages[1]));
        incremental.OutlineBuilder.Add("Four", PdfDestinationTarget.Fit(incremental.Pages[1]), isOpen: true).Add("Four a", PdfDestinationTarget.Fit(incremental.Pages[1]));
        var incrementalBytes = incremental.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });

        // Assert: both results list the old items and then the new ones, with the right count
        foreach (var bytes in new[] { fullBytes, incrementalBytes })
        {
            using var reopened = PdfDocument.Open(bytes);
            Assert.Equal(["One", "Two", "Three", "Four"], reopened.Outline.Select(item => item.Title));
            Assert.Equal(["One a"], reopened.Outline[0].Children.Select(item => item.Title));
            Assert.Equal(["Four a"], reopened.Outline[3].Children.Select(item => item.Title));
            Assert.Equal([0, 0, 1, 1], reopened.Outline.Select(item => item.PageIndex!.Value));
            var root = Assert.IsType<PdfDictionary>(reopened.Resolve(reopened.Catalog["Outlines"]));
            Assert.Equal(6L, ((PdfInteger)root["Count"]).Value);
            var two = Follow(reopened, root, "First");
            two = Follow(reopened, two, "Next");
            Assert.Equal("Two", ((PdfString)two[PdfNames.Title]).ToText());
            Assert.Equal("Three", ((PdfString)Follow(reopened, two, "Next")[PdfNames.Title]).ToText());
            Assert.Equal("Two", ((PdfString)Follow(reopened, Follow(reopened, two, "Next"), "Prev")[PdfNames.Title]).ToText());
        }

        Assert.True(incrementalBytes.AsSpan(0, original.Length).SequenceEqual(original));
    }

    /// <summary>
    ///     Proves that an existing outline is replaced only when asked, that the replacement lists only the builder's
    ///     items, and that replacing without items removes the outline.
    /// </summary>
    [Fact]
    public void PdfOutlineBuilder_Replace_ReplacesOrRemovesOutline()
    {
        // Arrange: a saved document with an outline
        using var source = AnnotationTestFile.CreateDocument(1);
        source.OutlineBuilder.Add("Old", PdfDestinationTarget.Fit(source.Pages[0]));
        var original = source.ToArray();

        // Act: replace it with one item, and in another copy replace it with nothing
        using var replaced = PdfDocument.Open(original);
        replaced.OutlineBuilder.Replace();
        replaced.OutlineBuilder.Add("New", PdfDestinationTarget.Fit(replaced.Pages[0]));
        using var removed = PdfDocument.Open(original);
        removed.OutlineBuilder.Replace();
        using var replacedAgain = PdfDocument.Open(replaced.ToArray());
        using var removedAgain = PdfDocument.Open(removed.ToArray());

        // Assert: only the new item, and no outline
        Assert.Equal(["New"], replacedAgain.Outline.Select(item => item.Title));
        Assert.Empty(removedAgain.Outline);
        Assert.False(removedAgain.Catalog.ContainsKey("Outlines"));
    }

    /// <summary>
    ///     Proves that saving again after more items were added to an appended outline writes every item once: the items
    ///     of the earlier save are neither linked a second time nor orphaned, children added to an item that was already
    ///     written are listed, and the counts and links follow the actual chain, in full and incremental saves.
    /// </summary>
    /// <param name="incremental"><see langword="true"/> to save incrementally.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PdfOutlineBuilder_Complete_AppendedAndSavedRepeatedly_EveryItemWrittenOnce(bool incremental)
    {
        // Arrange: a saved document with a two-item outline, opened for appending
        using var source = AnnotationTestFile.CreateDocument(2);
        var sourceTarget = PdfDestinationTarget.Fit(source.Pages[0]);
        source.OutlineBuilder.Add("One", sourceTarget, isOpen: true).Add("One a", sourceTarget);
        source.OutlineBuilder.Add("Two", sourceTarget);
        using var document = PdfDocument.Open(source.ToArray());
        var target = PdfDestinationTarget.Fit(document.Pages[1]);
        var options = incremental ? new PdfSaveOptions { Mode = PdfSaveMode.Incremental } : null;

        // Act: save after each of three changes: a first batch, one more item, and a child of an item already written
        var three = document.OutlineBuilder.Add("Three", target);
        document.ToArray(options);
        document.OutlineBuilder.Add("Four", target);
        document.ToArray(options);
        three.IsOpen = true;
        three.Add("Three a", target);
        document.OutlineBuilder.Add("Five", target, isOpen: true).Add("Five a", target);
        using var reopened = PdfDocument.Open(document.ToArray(options));

        // Assert: each item once, in order, with the children and the counts of the actual chain
        Assert.Equal(["One", "Two", "Three", "Four", "Five"], reopened.Outline.Select(item => item.Title));
        Assert.Equal(["Three a"], reopened.Outline[2].Children.Select(item => item.Title));
        Assert.Equal(["Five a"], reopened.Outline[4].Children.Select(item => item.Title));
        Assert.Equal(8, reopened.Outline.TotalCount);
        Assert.Empty(reopened.Outline.Issues);
        var root = Assert.IsType<PdfDictionary>(reopened.Resolve(reopened.Catalog["Outlines"]));
        Assert.Equal(8L, ((PdfInteger)root["Count"]).Value);
        var item = Follow(reopened, root, "First");
        var titles = new List<string>();
        PdfDictionary? previous = null;
        while (true)
        {
            titles.Add(((PdfString)item[PdfNames.Title]).ToText());
            Assert.Same(previous, previous is null ? null : Follow(reopened, item, "Prev"));
            previous = item;
            if (!item.ContainsKey("Next"))
            {
                break;
            }

            item = Follow(reopened, item, "Next");
        }

        Assert.Equal(["One", "Two", "Three", "Four", "Five"], titles);
        Assert.Same(previous, Follow(reopened, root, "Last"));
    }

    /// <summary>
    ///     Proves that repeated saves of a builder that replaces the existing outline, and of a builder for a document
    ///     without an outline, write each item once.
    /// </summary>
    /// <param name="replace"><see langword="true"/> to replace an existing outline.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PdfOutlineBuilder_Complete_FreshOutlineSavedRepeatedly_EveryItemWrittenOnce(bool replace)
    {
        // Arrange: a document that has an outline to replace, or none
        using var source = AnnotationTestFile.CreateDocument(1);
        if (replace)
        {
            source.OutlineBuilder.Add("Old", PdfDestinationTarget.Fit(source.Pages[0]));
        }

        using var document = PdfDocument.Open(source.ToArray());
        var target = PdfDestinationTarget.Fit(document.Pages[0]);
        if (replace)
        {
            document.OutlineBuilder.Replace();
        }


        // Act: save, add an item and a child, and save again
        document.OutlineBuilder.Add("A", target);
        document.ToArray();
        document.OutlineBuilder.Add("B", target);
        document.OutlineBuilder.Items[0].Add("A1", target);
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert
        Assert.Equal(["A", "B"], reopened.Outline.Select(item => item.Title));
        Assert.Equal(["A1"], reopened.Outline[0].Children.Select(item => item.Title));
        Assert.Equal(3, reopened.Outline.TotalCount);
        Assert.Empty(reopened.Outline.Issues);
    }

    /// <summary>
    ///     Proves that an outline can be appended to the existing outline by one save, read, and saved again after an
    ///     item was added (the read writes the builder's items first).
    /// </summary>
    [Fact]
    public void PdfOutlineBuilder_Complete_ReadBetweenAppends_EveryItemListedOnce()
    {
        // Arrange: an existing outline with one item
        using var source = AnnotationTestFile.CreateDocument(1);
        source.OutlineBuilder.Add("Old", PdfDestinationTarget.Fit(source.Pages[0]));
        using var document = PdfDocument.Open(source.ToArray());
        var target = PdfDestinationTarget.Fit(document.Pages[0]);

        // Act: append, read, append, read
        document.OutlineBuilder.Add("A", target);
        var first = document.Outline.Select(item => item.Title).ToList();
        document.OutlineBuilder.Add("B", target);
        var second = document.Outline.Select(item => item.Title).ToList();

        // Assert
        Assert.Equal(["Old", "A"], first);
        Assert.Equal(["Old", "A", "B"], second);
        Assert.Equal(3, document.Outline.TotalCount);
    }

    /// <summary>
    ///     Proves that an outline builder that holds no items writes nothing, even after the outline is read.
    /// </summary>
    [Fact]
    public void PdfOutlineBuilder_Complete_NoItems_WritesNothing()
    {
        // Arrange: a document whose builder was obtained but never used
        using var document = AnnotationTestFile.CreateDocument(1);

        // Act: read the outline and save
        var outline = document.OutlineBuilder.Items;
        var count = document.Outline.Count;
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert: nothing in the catalog
        Assert.Empty(outline);
        Assert.Equal(0, count);
        Assert.False(reopened.Catalog.ContainsKey("Outlines"));
    }

    /// <summary>
    ///     Proves that the builder refuses invalid items: a missing title or destination, a title longer than the
    ///     reader keeps, a page of another document, an undefined style, a color that is not RGB, and nesting beyond the
    ///     reader's limit.
    /// </summary>
    [Fact]
    public void PdfOutlineBuilder_Add_InvalidArguments_Throw()
    {
        // Arrange: a document, a foreign page, and a deep chain of items
        using var document = AnnotationTestFile.CreateDocument(1);
        using var other = AnnotationTestFile.CreateDocument(1);
        var target = PdfDestinationTarget.Fit(document.Pages[0]);
        var builder = document.OutlineBuilder;
        var item = builder.Add("Level 0", target);

        // Act and assert: each invalid argument
        Assert.Throws<ArgumentNullException>(() => builder.Add(null!, target));
        Assert.Throws<ArgumentNullException>(() => builder.Add("Title", null!));
        Assert.Throws<ArgumentException>(() => builder.Add(new string('x', PdfOutline.MaxTitleLength + 1), target));
        Assert.Throws<ArgumentException>(() => builder.Add("Foreign", PdfDestinationTarget.Fit(other.Pages[0])));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Add("Style", target, style: (PdfOutlineItemStyles)4));
        Assert.Throws<ArgumentOutOfRangeException>(() => item.Style = (PdfOutlineItemStyles)8);
        Assert.Throws<ArgumentException>(() => item.Color = PdfColor.FromGray(0.5));
        for (var level = 1; level < PdfOutline.MaxDepth; level++)
        {
            item = item.Add($"Level {level}", target);
        }

        Assert.Equal(PdfOutline.MaxDepth - 1, item.Level);
        Assert.Throws<InvalidOperationException>(() => item.Add("Too deep", target));
        Assert.Equal(PdfOutline.MaxDepth, builder.Count);
        Assert.Throws<ObjectDisposedException>(() =>
        {
            var disposed = AnnotationTestFile.CreateDocument(1);
            disposed.Dispose();
            _ = disposed.OutlineBuilder;
        });
    }
}
