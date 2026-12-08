using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the <see cref="ObjectImporter"/> class.
/// </summary>
/// <remarks>
///     The source document is a page tree built in memory in a <see cref="TestObjectResolver"/>, with its page list
///     from the real <see cref="PageTree"/>; the target is a <see cref="TrackingTestResolver"/>, whose tracker
///     receives the copies. <see cref="PageEditor"/>, which the importer uses to make inherited attributes the
///     page's own, is a documented dependency and is used as is.
/// </remarks>
public class ObjectImporterTests
{
    /// <summary>
    ///     Proves that imported pages are deep copies with new numbers, without parent, structure, and bead entries,
    ///     with the attributes they inherited as their own, and that the source is not changed.
    /// </summary>
    [Fact]
    public void ObjectImporter_Import_Pages_DeepCopiesWithInheritedAttributes()
    {
        // Arrange: the source tree and an empty target
        var source = BuildSource();
        var sourcePages = PageTree.Build(source.Catalog, source.Resolver);
        var target = new TrackingTestResolver();

        // Act: import pages 10 and 12
        var copies = ObjectImporter.Import(source.Resolver, sourcePages, [sourcePages[0], sourcePages[2]], target, target.Tracker, []);

        // Assert: two new pages with their own attributes and resolvable copied resources
        Assert.Equal(2, copies.Count);
        var page = copies[0].Page;
        Assert.Same(page, target.GetObject(copies[0].Reference.Id));
        Assert.False(page.ContainsKey(PdfName.Parent));
        Assert.False(page.ContainsKey(PdfName.StructParents));
        Assert.False(page.ContainsKey(PdfName.B));
        Assert.Equal(90, Assert.IsType<PdfInteger>(page[PdfName.Rotate]).Value);
        Assert.Equal(4, Assert.IsType<PdfArray>(page[PdfName.MediaBox]).Count);
        var resources = Assert.IsType<PdfDictionary>(target.Resolve(page[PdfName.Resources]));
        var font = Assert.IsType<PdfDictionary>(target.Resolve(resources.Get<PdfDictionary>("Font")!["F1"]));
        Assert.Equal(new PdfName("Helvetica"), font["BaseFont"]);
        Assert.True(source.Page10.ContainsKey(PdfName.Parent));
        Assert.True(source.Page10.ContainsKey(PdfName.StructParents));
    }

    /// <summary>
    ///     Proves that a link to an imported page leads to its copy, a link to a page that was not imported is
    ///     removed, a widget loses its form field parent, and references to the source page tree become null.
    /// </summary>
    [Fact]
    public void ObjectImporter_Import_PageReferences_RemappedOrRemoved()
    {
        // Arrange: the source tree and an empty target
        var source = BuildSource();
        var sourcePages = PageTree.Build(source.Catalog, source.Resolver);
        var target = new TrackingTestResolver();

        // Act: import pages 10 and 12, but not 11
        var copies = ObjectImporter.Import(source.Resolver, sourcePages, [sourcePages[0], sourcePages[2]], target, target.Tracker, []);

        // Assert: the link to 11 is gone; the GoTo link leads to the copy of 12; the widget and tree references are cut
        var page = copies[0].Page;
        var annotations = Assert.IsType<PdfArray>(page[PdfName.Annots]);
        Assert.Equal(2, annotations.Count);
        var link = Assert.IsType<PdfDictionary>(target.Resolve(annotations[0]));
        var destination = Assert.IsType<PdfArray>(link.Get<PdfDictionary>(PdfName.A)!["D"]);
        Assert.Equal(copies[1].Reference, destination[0]);
        Assert.Equal(new PdfName("Fit"), destination[1]);
        var widget = Assert.IsType<PdfDictionary>(target.Resolve(annotations[1]));
        Assert.False(widget.ContainsKey(PdfName.Parent));
        Assert.False(widget.ContainsKey(PdfName.StructParent));
        Assert.Equal(copies[0].Reference, widget[PdfName.P]);
        Assert.Same(PdfNull.Instance, page["Tree"]);
        Assert.Same(PdfNull.Instance, page["Stray"]);
    }

    /// <summary>
    ///     Proves that a cycle of references is copied once, with the copies referring to each other.
    /// </summary>
    [Fact]
    public void ObjectImporter_Import_CyclicReferences_CopiedOnce()
    {
        // Arrange: the source tree, whose font 30 and helper 31 refer to each other
        var source = BuildSource();
        var sourcePages = PageTree.Build(source.Catalog, source.Resolver);
        var target = new TrackingTestResolver();

        // Act: import page 11
        var copies = ObjectImporter.Import(source.Resolver, sourcePages, [sourcePages[1]], target, target.Tracker, []);

        // Assert: the copied font's helper refers back to the copied font
        var resources = Assert.IsType<PdfDictionary>(target.Resolve(copies[0].Page[PdfName.Resources]));
        var fontReference = Assert.IsType<PdfReference>(resources.Get<PdfDictionary>("Font")!["F1"]);
        var font = Assert.IsType<PdfDictionary>(target.GetObject(fontReference.Id));
        var helper = Assert.IsType<PdfDictionary>(target.Resolve(font["Self"]));
        Assert.Equal(fontReference, helper["Back"]);
    }

    /// <summary>
    ///     Proves that objects shared by pages imported in separate calls with the same mapping are copied once,
    ///     while annotations are copied for every import.
    /// </summary>
    [Fact]
    public void ObjectImporter_Import_SeparateCallsWithSharedMapping_CopiesSharedObjectsOnce()
    {
        // Arrange: the source tree, an empty target, and one mapping for the source
        var source = BuildSource();
        var sourcePages = PageTree.Build(source.Catalog, source.Resolver);
        var target = new TrackingTestResolver();
        var mapping = new Dictionary<PdfObjectId, PdfReference>();

        // Act: import page 10, then pages 11 and 10 again
        var first = ObjectImporter.Import(source.Resolver, sourcePages, [sourcePages[0]], target, target.Tracker, mapping);
        var second = ObjectImporter.Import(source.Resolver, sourcePages, [sourcePages[1], sourcePages[0]], target, target.Tracker, mapping);

        // Assert: one copy of the resources for all three pages, but new annotations for the second copy of 10
        Assert.Equal(first[0].Page[PdfName.Resources], second[0].Page[PdfName.Resources]);
        Assert.Equal(first[0].Page[PdfName.Resources], second[1].Page[PdfName.Resources]);
        Assert.NotEqual(first[0].Reference, second[1].Reference);
        Assert.NotEqual(
            Assert.IsType<PdfArray>(first[0].Page[PdfName.Annots])[^1],
            Assert.IsType<PdfArray>(second[1].Page[PdfName.Annots])[^1]);
    }

    /// <summary>
    ///     Proves that a copied stream keeps the source's encoded data without its length, which a save writes.
    /// </summary>
    [Fact]
    public void ObjectImporter_Import_ContentStream_KeepsEncodedDataWithoutLength()
    {
        // Arrange: the source tree and an empty target
        var source = BuildSource();
        var sourcePages = PageTree.Build(source.Catalog, source.Resolver);
        var target = new TrackingTestResolver();

        // Act: import page 10
        var copies = ObjectImporter.Import(source.Resolver, sourcePages, [sourcePages[0]], target, target.Tracker, []);

        // Assert: the same encoded bytes, no length, and the filter kept
        var stream = Assert.IsType<PdfStream>(target.Resolve(copies[0].Page[PdfName.Contents]));
        Assert.True(stream.EncodedData.Equals(source.Content.EncodedData));
        Assert.False(stream.Dictionary.ContainsKey(PdfName.Length));
        Assert.Equal(PdfName.ASCIIHexDecode, stream.Dictionary[PdfName.Filter]);
        Assert.Equal("BT ET", Encoding.ASCII.GetString(stream.GetDecodedData(target)));
    }

    /// <summary>
    ///     Proves that copied streams lose their crypt filters and the parameters that belong to them, keeping the
    ///     encoded data and the other filters, while the source streams are not changed.
    /// </summary>
    [Fact]
    public void ObjectImporter_Import_CryptFilteredStreams_CopiesWithoutCryptFilters()
    {
        // Arrange: a page whose contents are a lone crypt-filtered stream and one with a crypt filter before Flate
        var resolver = new TestObjectResolver();
        var content = "BT ET"u8.ToArray();
        var aloneParameters = new PdfDictionary { ["Name"] = new PdfName("StdCF") };
        var alone = new PdfStream(
            new PdfDictionary { [PdfName.Filter] = new PdfName("Crypt"), [PdfName.DecodeParms] = aloneParameters },
            content);
        var chained = new PdfStream(
            new PdfDictionary
            {
                [PdfName.Filter] = new PdfArray([new PdfName("Crypt"), PdfName.FlateDecode]),
                [PdfName.DecodeParms] = new PdfArray([new PdfDictionary(), PdfNull.Instance]),
            },
            TestEncoders.ZlibCompress(content));
        var page = resolver.Add(10, new PdfDictionary
        {
            [PdfName.Type] = PdfName.Page,
            [PdfName.Contents] = new PdfArray([resolver.Add(40, alone), resolver.Add(41, chained)]),
        });
        var catalog = new PdfDictionary { [PdfName.Pages] = resolver.Add(1, new PdfDictionary { [PdfName.Type] = PdfName.Pages, [PdfName.Kids] = new PdfArray([page]) }) };
        var pages = PageTree.Build(catalog, resolver);
        var target = new TrackingTestResolver();

        // Act: import the page
        var copies = ObjectImporter.Import(resolver, pages, pages, target, target.Tracker, []);

        // Assert: the lone crypt filter is gone with its parameters, and the data is shared and decodes
        var contents = Assert.IsType<PdfArray>(copies[0].Page[PdfName.Contents]);
        var copiedAlone = Assert.IsType<PdfStream>(target.Resolve(contents[0]));
        Assert.False(copiedAlone.Dictionary.ContainsKey(PdfName.Filter));
        Assert.False(copiedAlone.Dictionary.ContainsKey(PdfName.DecodeParms));
        Assert.True(copiedAlone.EncodedData.Equals(alone.EncodedData));
        Assert.Equal(content, copiedAlone.GetDecodedData(target));

        // Assert: before Flate, only Flate remains and the parameters left with only nulls are gone
        var copiedChained = Assert.IsType<PdfStream>(target.Resolve(contents[1]));
        Assert.Equal([PdfName.FlateDecode], Assert.IsType<PdfArray>(copiedChained.Dictionary[PdfName.Filter]));
        Assert.False(copiedChained.Dictionary.ContainsKey(PdfName.DecodeParms));
        Assert.True(copiedChained.EncodedData.Equals(chained.EncodedData));
        Assert.Equal(content, copiedChained.GetDecodedData(target));

        // Assert: the source streams still name their crypt filters
        Assert.Equal(new PdfName("Crypt"), alone.Dictionary[PdfName.Filter]);
        Assert.Same(aloneParameters, alone.Dictionary[PdfName.DecodeParms]);
        Assert.Equal(2, Assert.IsType<PdfArray>(chained.Dictionary[PdfName.Filter]).Count);
        Assert.Equal(2, Assert.IsType<PdfArray>(chained.Dictionary[PdfName.DecodeParms]).Count);
    }

    /// <summary>
    ///     Proves that copied streams lose crypt filters named through indirect <c>/Filter</c> and
    ///     <c>/DecodeParms</c> entries, which are inlined without copying the objects they referred to, while an
    ///     indirect entry without a crypt filter is copied as a mapped reference and the source is not changed.
    /// </summary>
    [Fact]
    public void ObjectImporter_Import_IndirectCryptFilterEntries_CopiesWithoutCryptFilters()
    {
        // Arrange: a page whose contents are a stream with an indirect lone crypt filter and indirect parameters,
        // one with an indirect crypt-then-Flate array and indirect parameters, and one with an indirect Flate filter
        var resolver = new TestObjectResolver();
        var content = "BT ET"u8.ToArray();
        var aloneFilter = resolver.Add(43, new PdfName("Crypt"));
        var aloneParameters = resolver.Add(44, new PdfDictionary { ["Name"] = new PdfName("StdCF") });
        var chainedFilter = resolver.Add(45, new PdfArray([new PdfName("Crypt"), PdfName.FlateDecode]));
        var chainedParameters = resolver.Add(46, new PdfArray([new PdfDictionary { ["Name"] = new PdfName("StdCF") }, PdfNull.Instance]));
        var flateFilter = resolver.Add(47, PdfName.FlateDecode);
        var alone = new PdfStream(new PdfDictionary { [PdfName.Filter] = aloneFilter, [PdfName.DecodeParms] = aloneParameters }, content);
        var chained = new PdfStream(
            new PdfDictionary { [PdfName.Filter] = chainedFilter, [PdfName.DecodeParms] = chainedParameters },
            TestEncoders.ZlibCompress(content));
        var untouched = new PdfStream(new PdfDictionary { [PdfName.Filter] = flateFilter }, TestEncoders.ZlibCompress(content));
        var page = resolver.Add(10, new PdfDictionary
        {
            [PdfName.Type] = PdfName.Page,
            [PdfName.Contents] = new PdfArray([resolver.Add(40, alone), resolver.Add(41, chained), resolver.Add(42, untouched)]),
        });
        var catalog = new PdfDictionary { [PdfName.Pages] = resolver.Add(1, new PdfDictionary { [PdfName.Type] = PdfName.Pages, [PdfName.Kids] = new PdfArray([page]) }) };
        var pages = PageTree.Build(catalog, resolver);
        var target = new TrackingTestResolver();

        // Act: import the page
        var copies = ObjectImporter.Import(resolver, pages, pages, target, target.Tracker, []);

        // Assert: the lone indirect crypt filter is gone with its parameters, and the data decodes
        var contents = Assert.IsType<PdfArray>(copies[0].Page[PdfName.Contents]);
        var copiedAlone = Assert.IsType<PdfStream>(target.Resolve(contents[0]));
        Assert.False(copiedAlone.Dictionary.ContainsKey(PdfName.Filter));
        Assert.False(copiedAlone.Dictionary.ContainsKey(PdfName.DecodeParms));
        Assert.Equal(content, copiedAlone.GetDecodedData(target));

        // Assert: the indirect array is inlined with only Flate, and the parameters left with only nulls are gone
        var copiedChained = Assert.IsType<PdfStream>(target.Resolve(contents[1]));
        Assert.Equal([PdfName.FlateDecode], Assert.IsType<PdfArray>(copiedChained.Dictionary[PdfName.Filter]));
        Assert.False(copiedChained.Dictionary.ContainsKey(PdfName.DecodeParms));
        Assert.Equal(content, copiedChained.GetDecodedData(target));

        // Assert: the indirect Flate filter is copied as a reference to its copy, and the data decodes
        var copiedUntouched = Assert.IsType<PdfStream>(target.Resolve(contents[2]));
        var copiedFilter = Assert.IsType<PdfReference>(copiedUntouched.Dictionary[PdfName.Filter]);
        Assert.Equal(PdfName.FlateDecode, target.Resolve(copiedFilter));
        Assert.Equal(content, copiedUntouched.GetDecodedData(target));

        // Assert: only the page, the three streams, and the Flate filter were added; the removed entries'
        // objects were never copied
        Assert.Equal(5, target.Tracker.Count);

        // Assert: the source streams still name their indirect entries
        Assert.Same(aloneFilter, alone.Dictionary[PdfName.Filter]);
        Assert.Same(aloneParameters, alone.Dictionary[PdfName.DecodeParms]);
        Assert.Same(chainedFilter, chained.Dictionary[PdfName.Filter]);
        Assert.Same(chainedParameters, chained.Dictionary[PdfName.DecodeParms]);
        Assert.Equal(2, Assert.IsType<PdfArray>(resolver.Resolve(chainedFilter)).Count);
    }

    /// <summary>
    ///     Proves that a direct value nested deeper than the parser allows is refused.
    /// </summary>
    [Fact]
    public void ObjectImporter_Import_TooDeepValue_ThrowsInvalidOperationException()
    {
        // Arrange: a page holding arrays nested 70 deep
        var resolver = new TestObjectResolver();
        PdfObject nested = new PdfInteger(1);
        for (var level = 0; level < 70; level++)
        {
            nested = new PdfArray([nested]);
        }

        var page = resolver.Add(10, new PdfDictionary { [PdfName.Type] = PdfName.Page, ["Deep"] = nested });
        var catalog = new PdfDictionary { [PdfName.Pages] = resolver.Add(1, new PdfDictionary { [PdfName.Type] = PdfName.Pages, [PdfName.Kids] = new PdfArray([page]) }) };
        var pages = PageTree.Build(catalog, resolver);
        var target = new TrackingTestResolver();

        // Act / Assert: the import is refused
        Assert.Throws<InvalidOperationException>(() => ObjectImporter.Import(resolver, pages, pages, target, target.Tracker, []));
    }

    /// <summary>
    ///     Builds the source document: root 1 (media box, resources 20, rotation 90) with pages 10, 11, and 12.
    /// </summary>
    /// <returns>The source objects.</returns>
    private static Source BuildSource()
    {
        var resolver = new TestObjectResolver();

        // A font that refers to a helper that refers back, inside inherited resources
        var font = new PdfDictionary { [PdfName.Type] = new PdfName("Font"), ["BaseFont"] = new PdfName("Helvetica") };
        resolver.Add(30, font);
        font["Self"] = resolver.Add(31, new PdfDictionary { ["Back"] = new PdfReference(30, 0) });
        var resources = resolver.Add(20, new PdfDictionary { ["Font"] = new PdfDictionary { ["F1"] = new PdfReference(30, 0) } });

        // A hexadecimal content stream with its length
        var content = new PdfStream(
            new PdfDictionary { [PdfName.Length] = new PdfInteger(11), [PdfName.Filter] = PdfName.ASCIIHexDecode },
            Encoding.ASCII.GetBytes("4254204554>"));
        resolver.Add(40, content);

        // Annotations of page 10: a link to page 11, a GoTo link to page 12, and a widget of a form field
        resolver.Add(50, new PdfDictionary { [PdfName.Subtype] = new PdfName("Link"), [PdfName.Dest] = new PdfArray([new PdfReference(11, 0), new PdfName("Fit")]), [PdfName.StructParent] = new PdfInteger(3) });
        var goTo = new PdfDictionary { ["S"] = new PdfName("GoTo"), ["D"] = new PdfArray([new PdfReference(12, 0), new PdfName("Fit")]) };
        resolver.Add(51, new PdfDictionary { [PdfName.Subtype] = new PdfName("Link"), [PdfName.A] = goTo });
        resolver.Add(52, new PdfDictionary { [PdfName.Subtype] = new PdfName("Widget"), [PdfName.Parent] = new PdfReference(60, 0), [PdfName.P] = new PdfReference(10, 0), [PdfName.StructParent] = new PdfInteger(4) });
        resolver.Add(60, new PdfDictionary { ["FT"] = new PdfName("Tx") });

        // A page object outside the tree, and the pages
        resolver.Add(70, new PdfDictionary { [PdfName.Type] = PdfName.Page });
        var page10 = new PdfDictionary
        {
            [PdfName.Type] = PdfName.Page,
            [PdfName.Parent] = new PdfReference(1, 0),
            [PdfName.Contents] = new PdfReference(40, 0),
            [PdfName.StructParents] = new PdfInteger(0),
            [PdfName.B] = new PdfArray([new PdfReference(80, 0)]),
            [PdfName.Annots] = new PdfArray([new PdfReference(50, 0), new PdfReference(51, 0), new PdfReference(52, 0)]),
            ["Tree"] = new PdfReference(1, 0),
            ["Stray"] = new PdfReference(70, 0),
        };
        resolver.Add(10, page10);
        resolver.Add(11, new PdfDictionary { [PdfName.Type] = PdfName.Page, [PdfName.Parent] = new PdfReference(1, 0) });
        resolver.Add(12, new PdfDictionary { [PdfName.Type] = PdfName.Page, [PdfName.Parent] = new PdfReference(1, 0) });

        // The root, which the pages inherit from
        var root = new PdfDictionary
        {
            [PdfName.Type] = PdfName.Pages,
            [PdfName.Kids] = new PdfArray([new PdfReference(10, 0), new PdfReference(11, 0), new PdfReference(12, 0)]),
            [PdfName.Count] = new PdfInteger(3),
            [PdfName.MediaBox] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(500), new PdfInteger(500)]),
            [PdfName.Resources] = resources,
            [PdfName.Rotate] = new PdfInteger(90),
        };
        var catalog = new PdfDictionary { [PdfName.Type] = PdfName.Catalog, [PdfName.Pages] = resolver.Add(1, root) };
        return new Source(resolver, catalog, page10, content);
    }

    /// <summary>
    ///     The source objects a test inspects.
    /// </summary>
    /// <param name="Resolver">The source resolver.</param>
    /// <param name="Catalog">The source catalog.</param>
    /// <param name="Page10">The dictionary of page 10.</param>
    /// <param name="Content">The content stream of page 10.</param>
    private sealed record Source(TestObjectResolver Resolver, PdfDictionary Catalog, PdfDictionary Page10, PdfStream Content);
}
