using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfNamedDestinationBuilder unit: <see cref="PdfNamedDestinationBuilder"/> and the
///     <see cref="PdfDocument.NamedDestinationBuilder"/> property.
/// </summary>
/// <remarks>
///     Every test registers names through the builder and checks the result with the independent destination and name
///     tree readers of a reopened document, and with the raw dictionaries for the shape of the tree.
/// </remarks>
public class PdfNamedDestinationBuilderTests
{
    /// <summary>
    ///     Reads the root node of the document's <c>/Names /Dests</c> name tree.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The root node.</returns>
    private static PdfDictionary DestsRoot(PdfDocument document)
    {
        var names = Assert.IsType<PdfDictionary>(document.Resolve(document.Catalog["Names"]));
        return Assert.IsType<PdfDictionary>(document.Resolve(names["Dests"]));
    }

    /// <summary>
    ///     Proves that registered names, including one that needs UTF-16, are found by links and outline items of the
    ///     reopened document with the page and view they were registered with, that the names are written in ascending
    ///     byte order, and that a link added before its name is registered resolves once the name is registered.
    /// </summary>
    [Fact]
    public void PdfNamedDestinationBuilder_Add_FewNames_ResolvedByLinksAndOutlineAfterRoundTrip()
    {
        // Arrange: three pages, a link to a name that is registered afterwards, names registered out of order
        using var document = AnnotationTestFile.CreateDocument(3);
        var pages = document.Pages;
        pages[0].AddLinkAnnotation(new PdfRectangle(72, 700, 200, 714), PdfDestinationTarget.Named("sec-2"), "Section 2");
        document.NamedDestinationBuilder.Add("sec-2", PdfDestinationTarget.Position(pages[1], 72, 500, 2));
        document.NamedDestinationBuilder.Add("intro", PdfDestinationTarget.Fit(pages[0]));
        document.NamedDestinationBuilder.Add("Café-概要", PdfDestinationTarget.FitWidth(pages[2], 300));
        document.OutlineBuilder.Add("Café", PdfDestinationTarget.Named("Café-概要"));

        // Act: read the link in the same document, then save and reopen
        var sameDocumentLink = Assert.IsType<PdfLinkAnnotation>(Assert.Single(pages[0].GetAnnotations()));
        using var reopened = PdfDocument.Open(document.ToArray());
        var link = Assert.IsType<PdfLinkAnnotation>(Assert.Single(reopened.Pages[0].GetAnnotations()));
        var destination = Assert.IsType<PdfGoToAction>(link.Action).Destination!;
        var outlined = reopened.Outline[0].Destination!;
        var keys = DestsRoot(reopened)["Names"] is PdfArray { Count: 6 } array
            ? new[] { array[0], array[2], array[4] }.Cast<PdfString>().Select(key => key.Bytes.ToArray()).ToArray()
            : [];

        // Assert: the link resolves before and after saving, and so does the outline item
        Assert.Equal(1, Assert.IsType<PdfGoToAction>(sameDocumentLink.Action).Destination!.PageIndex);
        Assert.Equal(("sec-2", 1, PdfDestinationKind.XYZ), (destination.Name, destination.PageIndex!.Value, destination.Kind));
        Assert.Equal(new double?[] { 72, 500, 2 }, new[] { destination.Left, destination.Top, destination.Zoom });
        Assert.Equal(("Café-概要", 2, PdfDestinationKind.FitH), (outlined.Name, outlined.PageIndex!.Value, outlined.Kind));

        // Assert: three keys in strictly ascending byte order
        Assert.Equal(3, keys.Length);
        Assert.True(keys[0].AsSpan().SequenceCompareTo(keys[1]) < 0 && keys[1].AsSpan().SequenceCompareTo(keys[2]) < 0);
        Assert.Equal(["intro", "sec-2"], document.NamedDestinationBuilder.Names.Where(name => name.All(char.IsAscii)).Order(StringComparer.Ordinal));
        Assert.Equal(3, document.NamedDestinationBuilder.Count);
    }

    /// <summary>
    ///     Proves that more names than fit one node are written as a balanced tree with kids and limits, that no node
    ///     has more than 32 entries, and that every name is found again.
    /// </summary>
    [Fact]
    public void PdfNamedDestinationBuilder_Add_ManyNames_BalancedTreeAllFound()
    {
        // Arrange: 1,100 names, which needs an intermediate level of nodes (35 leaves of at most 32 names)
        using var document = AnnotationTestFile.CreateDocument(2);
        var names = Enumerable.Range(0, 1100).Select(index => $"dest-{index:D5}").ToList();
        for (var index = 0; index < names.Count; index++)
        {
            document.NamedDestinationBuilder.Add(names[index], PdfDestinationTarget.Fit(document.Pages[index % 2]));
        }

        // Act: save, reopen, and look at the shape of the tree
        using var reopened = PdfDocument.Open(document.ToArray());
        var root = DestsRoot(reopened);
        var rootKids = Assert.IsType<PdfArray>(root["Kids"]);
        var firstIntermediate = Assert.IsType<PdfDictionary>(reopened.Resolve(rootKids[0]));
        var firstLeaf = Assert.IsType<PdfDictionary>(reopened.Resolve(Assert.IsType<PdfArray>(firstIntermediate["Kids"])[0]));

        // Assert: root without limits, intermediate and leaf nodes with limits, small leaves, and every name found
        Assert.False(root.ContainsKey("Limits"));
        Assert.True(rootKids.Count <= TreeWriter.NodeSize);
        Assert.True(firstIntermediate.ContainsKey("Limits"));
        Assert.True(firstLeaf.ContainsKey("Limits"));
        Assert.Equal(TreeWriter.NodeSize * 2, Assert.IsType<PdfArray>(firstLeaf["Names"]).Count);
        var missing = names.Where(name => reopened.FindNamedDestination(PdfString.FromText(name)) is not PdfArray).ToList();
        Assert.Empty(missing);
        Assert.Null(reopened.FindNamedDestination(PdfString.FromText("dest-99999")));
    }

    /// <summary>
    ///     Proves that names are merged with the names the document already has, in a full save and in an incremental
    ///     update that keeps the original bytes, that a name registered with <c>Set</c> replaces the existing one, and
    ///     that other entries of the names dictionary survive.
    /// </summary>
    [Fact]
    public void PdfNamedDestinationBuilder_Complete_ExistingNames_MergedInFullAndIncrementalSaves()
    {
        // Arrange: a saved document with two names and another entry in the names dictionary
        using var source = AnnotationTestFile.CreateDocument(2);
        source.NamedDestinationBuilder.Add("alpha", PdfDestinationTarget.Fit(source.Pages[0]));
        source.NamedDestinationBuilder.Add("beta", PdfDestinationTarget.Fit(source.Pages[0]));
        _ = source.ToArray();
        ((PdfDictionary)source.Resolve(source.Catalog["Names"]))["JavaScript"] = new PdfDictionary();
        var original = source.ToArray();

        // Act: register a new name and replace one, in a full save and in an incremental update
        byte[] Update(PdfSaveOptions? options)
        {
            using var copy = PdfDocument.Open(original);
            Assert.True(copy.NamedDestinationBuilder.Contains("alpha"));
            Assert.False(copy.NamedDestinationBuilder.Contains("gamma"));
            copy.NamedDestinationBuilder.Add("gamma", PdfDestinationTarget.Fit(copy.Pages[1]));
            copy.NamedDestinationBuilder.Set("beta", PdfDestinationTarget.Fit(copy.Pages[1]));
            return copy.ToArray(options);
        }

        var full = Update(null);
        var incremental = Update(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });

        // Assert: both results have the three names, with beta replaced, and the other entry
        foreach (var bytes in new[] { full, incremental })
        {
            using var reopened = PdfDocument.Open(bytes);
            var pages = new[] { "alpha", "beta", "gamma" }
                .Select(name => PdfDestination.Read(PdfString.FromText(name), reopened, reopened)!.PageIndex)
                .ToArray();
            Assert.Equal([0, 1, 1], pages);
            Assert.True(((PdfDictionary)reopened.Resolve(reopened.Catalog["Names"])).ContainsKey("JavaScript"));
        }

        Assert.True(incremental.AsSpan(0, original.Length).SequenceEqual(original));
    }

    /// <summary>
    ///     Proves that saving again after more names were registered reuses the objects of the earlier write, so the
    ///     file does not grow by a tree per save.
    /// </summary>
    [Fact]
    public void PdfNamedDestinationBuilder_Complete_SavedAgain_ReusesTreeObjects()
    {
        // Arrange: 100 names (several nodes), saved once
        using var document = AnnotationTestFile.CreateDocument(1);
        for (var index = 0; index < 100; index++)
        {
            document.NamedDestinationBuilder.Add($"n{index:D3}", PdfDestinationTarget.Fit(document.Pages[0]));
        }

        var first = document.ToArray();
        var next = document.AddObject(PdfNull.Instance).Id.Number;

        // Act: register one more name and save again
        document.NamedDestinationBuilder.Add("n100", PdfDestinationTarget.Fit(document.Pages[0]));
        var second = document.ToArray();
        var after = document.AddObject(PdfNull.Instance).Id.Number;

        // Assert: no node objects were added (only the null object above), and the new name is there
        Assert.Equal(next + 1, after);
        Assert.True(second.Length > first.Length);
        using var reopened = PdfDocument.Open(second);
        Assert.NotNull(reopened.FindNamedDestination(PdfString.FromText("n100")));
    }

    /// <summary>
    ///     Proves that names registered between saves, and a name replaced with <c>Set</c> after it was written, are each
    ///     listed once with their latest destination, in a full save and in an incremental update.
    /// </summary>
    /// <param name="incremental"><see langword="true"/> to save incrementally.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PdfNamedDestinationBuilder_Complete_SavedRepeatedly_EachNameListedOnce(bool incremental)
    {
        // Arrange: a saved document with a name
        using var source = AnnotationTestFile.CreateDocument(2);
        source.NamedDestinationBuilder.Add("alpha", PdfDestinationTarget.Fit(source.Pages[0]));
        using var document = PdfDocument.Open(source.ToArray());
        var options = incremental ? new PdfSaveOptions { Mode = PdfSaveMode.Incremental } : null;

        // Act: register a name and save, then register another, replace the first, and save again
        document.NamedDestinationBuilder.Add("beta", PdfDestinationTarget.Fit(document.Pages[0]));
        document.ToArray(options);
        document.NamedDestinationBuilder.Add("gamma", PdfDestinationTarget.Fit(document.Pages[0]));
        document.NamedDestinationBuilder.Set("beta", PdfDestinationTarget.Fit(document.Pages[1]));
        using var reopened = PdfDocument.Open(document.ToArray(options));

        // Assert: three names, each once, with the latest destinations
        var names = Assert.IsType<PdfArray>(DestsRoot(reopened)["Names"]);
        Assert.Equal(6, names.Count);
        var pages = new[] { "alpha", "beta", "gamma" }
            .Select(name => PdfDestination.Read(PdfString.FromText(name), reopened, reopened)!.PageIndex)
            .ToArray();
        Assert.Equal([0, 1, 0], pages);
    }

    /// <summary>
    ///     Proves that a name that is already registered, through the builder or in the document, cannot be added
    ///     again, and that invalid names and destinations are refused.
    /// </summary>
    [Fact]
    public void PdfNamedDestinationBuilder_Add_InvalidArguments_Throw()
    {
        // Arrange: a document with one registered name and a page of another document
        using var document = AnnotationTestFile.CreateDocument(1);
        using var other = AnnotationTestFile.CreateDocument(1);
        var target = PdfDestinationTarget.Fit(document.Pages[0]);
        var builder = document.NamedDestinationBuilder;
        builder.Add("known", target);
        using var reopened = PdfDocument.Open(document.ToArray());

        // Act and assert: each invalid call
        Assert.Throws<ArgumentException>(() => builder.Add("known", target));
        Assert.Throws<ArgumentException>(() => reopened.NamedDestinationBuilder.Add("known", PdfDestinationTarget.Fit(reopened.Pages[0])));
        Assert.Throws<ArgumentNullException>(() => builder.Add(null!, target));
        Assert.Throws<ArgumentNullException>(() => builder.Add("x", null!));
        Assert.Throws<ArgumentNullException>(() => builder.Contains(null!));
        Assert.Throws<ArgumentException>(() => builder.Add(string.Empty, target));
        Assert.Throws<ArgumentException>(() => builder.Set(new string('x', PdfDestinationTarget.MaxNameLength + 1), target));
        Assert.Throws<ArgumentException>(() => builder.Add("named", PdfDestinationTarget.Named("other")));
        Assert.Throws<ArgumentException>(() => builder.Add("foreign", PdfDestinationTarget.Fit(other.Pages[0])));
        builder.Set("known", PdfDestinationTarget.FitHeight(document.Pages[0], 10));
        Assert.Equal(1, builder.Count);
        Assert.Throws<ObjectDisposedException>(() =>
        {
            var disposed = AnnotationTestFile.CreateDocument(1);
            disposed.Dispose();
            _ = disposed.NamedDestinationBuilder;
        });
    }

    /// <summary>
    ///     Proves that a merge that fails (here, an existing name tree nested deeper than the reader follows) keeps the
    ///     registered names pending, so that the next save writes them once the cause is removed, and that
    ///     <c>Set</c> refuses a disposed document.
    /// </summary>
    [Fact]
    public void PdfNamedDestinationBuilder_Complete_FailedMerge_RetriedByNextSave()
    {
        // Arrange: a name registered, and an existing name tree that is too deep to merge
        using var document = AnnotationTestFile.CreateDocument(1);
        document.NamedDestinationBuilder.Add("pending", PdfDestinationTarget.Fit(document.Pages[0]));
        document.Catalog["Names"] = new PdfDictionary { ["Dests"] = new PdfDictionary { ["Names"] = OversizedTree.Pairs() } };

        // Act: the save fails, then the cause is removed and the save is repeated
        Assert.Throws<InvalidOperationException>(() => document.ToArray());
        ((PdfDictionary)document.Catalog["Names"]).Remove("Dests");
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert: the pending name was not lost
        Assert.NotNull(reopened.FindNamedDestination(PdfString.FromText("pending")));
    }

    /// <summary>
    ///     Proves that a name cannot be registered with <c>Set</c> once the document has been disposed.
    /// </summary>
    [Fact]
    public void PdfNamedDestinationBuilder_Set_DisposedDocument_Throws()
    {
        // Arrange: a builder and a destination of a document that is then disposed
        using var document = AnnotationTestFile.CreateDocument(1);
        var builder = document.NamedDestinationBuilder;
        var target = PdfDestinationTarget.Fit(document.Pages[0]);
        document.Dispose();

        // Act and assert
        Assert.Throws<ObjectDisposedException>(() => builder.Set("late", target));
        Assert.Equal(0, builder.Count);
    }

    /// <summary>
    ///     Proves that a builder that registered no names writes no names dictionary, even after a lookup.
    /// </summary>
    [Fact]
    public void PdfNamedDestinationBuilder_Complete_NoNames_WritesNothing()
    {
        // Arrange: a document whose builder is obtained and never used
        using var document = AnnotationTestFile.CreateDocument(1);
        _ = document.NamedDestinationBuilder;

        // Act: look a name up and save
        var found = document.FindNamedDestination(PdfString.FromText("none"));
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert: nothing found and nothing written
        Assert.Null(found);
        Assert.False(reopened.Catalog.ContainsKey("Names"));
    }
}
