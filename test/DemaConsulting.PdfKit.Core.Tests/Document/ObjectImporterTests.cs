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
        Assert.False(page.ContainsKey(PdfNames.Parent));
        Assert.False(page.ContainsKey(PdfNames.StructParents));
        Assert.False(page.ContainsKey(PdfNames.B));
        Assert.Equal(90, Assert.IsType<PdfInteger>(page[PdfNames.Rotate]).Value);
        Assert.Equal(4, Assert.IsType<PdfArray>(page[PdfNames.MediaBox]).Count);
        var resources = Assert.IsType<PdfDictionary>(target.Resolve(page[PdfNames.Resources]));
        var font = Assert.IsType<PdfDictionary>(target.Resolve(resources.Get<PdfDictionary>("Font")!["F1"]));
        Assert.Equal(new PdfName("Helvetica"), font["BaseFont"]);
        Assert.True(source.Page10.ContainsKey(PdfNames.Parent));
        Assert.True(source.Page10.ContainsKey(PdfNames.StructParents));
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
        var annotations = Assert.IsType<PdfArray>(page[PdfNames.Annots]);
        Assert.Equal(2, annotations.Count);
        var link = Assert.IsType<PdfDictionary>(target.Resolve(annotations[0]));
        var destination = Assert.IsType<PdfArray>(link.Get<PdfDictionary>(PdfNames.A)!["D"]);
        Assert.Equal(copies[1].Reference, destination[0]);
        Assert.Equal(new PdfName("Fit"), destination[1]);
        var widget = Assert.IsType<PdfDictionary>(target.Resolve(annotations[1]));
        Assert.False(widget.ContainsKey(PdfNames.Parent));
        Assert.False(widget.ContainsKey(PdfNames.StructParent));
        Assert.Equal(copies[0].Reference, widget[PdfNames.P]);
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
        var resources = Assert.IsType<PdfDictionary>(target.Resolve(copies[0].Page[PdfNames.Resources]));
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
        Assert.Equal(first[0].Page[PdfNames.Resources], second[0].Page[PdfNames.Resources]);
        Assert.Equal(first[0].Page[PdfNames.Resources], second[1].Page[PdfNames.Resources]);
        Assert.NotEqual(first[0].Reference, second[1].Reference);
        Assert.NotEqual(
            Assert.IsType<PdfArray>(first[0].Page[PdfNames.Annots])[^1],
            Assert.IsType<PdfArray>(second[1].Page[PdfNames.Annots])[^1]);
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
        var stream = Assert.IsType<PdfStream>(target.Resolve(copies[0].Page[PdfNames.Contents]));
        Assert.True(stream.EncodedData.Equals(source.Content.EncodedData));
        Assert.False(stream.Dictionary.ContainsKey(PdfNames.Length));
        Assert.Equal(PdfNames.ASCIIHexDecode, stream.Dictionary[PdfNames.Filter]);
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
            new PdfDictionary { [PdfNames.Filter] = new PdfName("Crypt"), [PdfNames.DecodeParms] = aloneParameters },
            content);
        var chained = new PdfStream(
            new PdfDictionary
            {
                [PdfNames.Filter] = new PdfArray([new PdfName("Crypt"), PdfNames.FlateDecode]),
                [PdfNames.DecodeParms] = new PdfArray([new PdfDictionary(), PdfNull.Instance]),
            },
            TestEncoders.ZlibCompress(content));
        var page = resolver.Add(10, new PdfDictionary
        {
            [PdfNames.Type] = PdfNames.Page,
            [PdfNames.Contents] = new PdfArray([resolver.Add(40, alone), resolver.Add(41, chained)]),
        });
        var catalog = new PdfDictionary { [PdfNames.Pages] = resolver.Add(1, new PdfDictionary { [PdfNames.Type] = PdfNames.Pages, [PdfNames.Kids] = new PdfArray([page]) }) };
        var pages = PageTree.Build(catalog, resolver);
        var target = new TrackingTestResolver();

        // Act: import the page
        var copies = ObjectImporter.Import(resolver, pages, pages, target, target.Tracker, []);

        // Assert: the lone crypt filter is gone with its parameters, and the data is shared and decodes
        var contents = Assert.IsType<PdfArray>(copies[0].Page[PdfNames.Contents]);
        var copiedAlone = Assert.IsType<PdfStream>(target.Resolve(contents[0]));
        Assert.False(copiedAlone.Dictionary.ContainsKey(PdfNames.Filter));
        Assert.False(copiedAlone.Dictionary.ContainsKey(PdfNames.DecodeParms));
        Assert.True(copiedAlone.EncodedData.Equals(alone.EncodedData));
        Assert.Equal(content, copiedAlone.GetDecodedData(target));

        // Assert: before Flate, only Flate remains and the parameters left with only nulls are gone
        var copiedChained = Assert.IsType<PdfStream>(target.Resolve(contents[1]));
        Assert.Equal([PdfNames.FlateDecode], Assert.IsType<PdfArray>(copiedChained.Dictionary[PdfNames.Filter]));
        Assert.False(copiedChained.Dictionary.ContainsKey(PdfNames.DecodeParms));
        Assert.True(copiedChained.EncodedData.Equals(chained.EncodedData));
        Assert.Equal(content, copiedChained.GetDecodedData(target));

        // Assert: the source streams still name their crypt filters
        Assert.Equal(new PdfName("Crypt"), alone.Dictionary[PdfNames.Filter]);
        Assert.Same(aloneParameters, alone.Dictionary[PdfNames.DecodeParms]);
        Assert.Equal(2, Assert.IsType<PdfArray>(chained.Dictionary[PdfNames.Filter]).Count);
        Assert.Equal(2, Assert.IsType<PdfArray>(chained.Dictionary[PdfNames.DecodeParms]).Count);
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
        var chainedFilter = resolver.Add(45, new PdfArray([new PdfName("Crypt"), PdfNames.FlateDecode]));
        var chainedParameters = resolver.Add(46, new PdfArray([new PdfDictionary { ["Name"] = new PdfName("StdCF") }, PdfNull.Instance]));
        var flateFilter = resolver.Add(47, PdfNames.FlateDecode);
        var alone = new PdfStream(new PdfDictionary { [PdfNames.Filter] = aloneFilter, [PdfNames.DecodeParms] = aloneParameters }, content);
        var chained = new PdfStream(
            new PdfDictionary { [PdfNames.Filter] = chainedFilter, [PdfNames.DecodeParms] = chainedParameters },
            TestEncoders.ZlibCompress(content));
        var untouched = new PdfStream(new PdfDictionary { [PdfNames.Filter] = flateFilter }, TestEncoders.ZlibCompress(content));
        var page = resolver.Add(10, new PdfDictionary
        {
            [PdfNames.Type] = PdfNames.Page,
            [PdfNames.Contents] = new PdfArray([resolver.Add(40, alone), resolver.Add(41, chained), resolver.Add(42, untouched)]),
        });
        var catalog = new PdfDictionary { [PdfNames.Pages] = resolver.Add(1, new PdfDictionary { [PdfNames.Type] = PdfNames.Pages, [PdfNames.Kids] = new PdfArray([page]) }) };
        var pages = PageTree.Build(catalog, resolver);
        var target = new TrackingTestResolver();

        // Act: import the page
        var copies = ObjectImporter.Import(resolver, pages, pages, target, target.Tracker, []);

        // Assert: the lone indirect crypt filter is gone with its parameters, and the data decodes
        var contents = Assert.IsType<PdfArray>(copies[0].Page[PdfNames.Contents]);
        var copiedAlone = Assert.IsType<PdfStream>(target.Resolve(contents[0]));
        Assert.False(copiedAlone.Dictionary.ContainsKey(PdfNames.Filter));
        Assert.False(copiedAlone.Dictionary.ContainsKey(PdfNames.DecodeParms));
        Assert.Equal(content, copiedAlone.GetDecodedData(target));

        // Assert: the indirect array is inlined with only Flate, and the parameters left with only nulls are gone
        var copiedChained = Assert.IsType<PdfStream>(target.Resolve(contents[1]));
        Assert.Equal([PdfNames.FlateDecode], Assert.IsType<PdfArray>(copiedChained.Dictionary[PdfNames.Filter]));
        Assert.False(copiedChained.Dictionary.ContainsKey(PdfNames.DecodeParms));
        Assert.Equal(content, copiedChained.GetDecodedData(target));

        // Assert: the indirect Flate filter is copied as a reference to its copy, and the data decodes
        var copiedUntouched = Assert.IsType<PdfStream>(target.Resolve(contents[2]));
        var copiedFilter = Assert.IsType<PdfReference>(copiedUntouched.Dictionary[PdfNames.Filter]);
        Assert.Equal(PdfNames.FlateDecode, target.Resolve(copiedFilter));
        Assert.Equal(content, copiedUntouched.GetDecodedData(target));

        // Assert: only the page, the three streams, and the Flate filter were added; the removed entries'
        // objects were never copied
        Assert.Equal(5, target.Tracker.Count);

        // Assert: the source streams still name their indirect entries
        Assert.Same(aloneFilter, alone.Dictionary[PdfNames.Filter]);
        Assert.Same(aloneParameters, alone.Dictionary[PdfNames.DecodeParms]);
        Assert.Same(chainedFilter, chained.Dictionary[PdfNames.Filter]);
        Assert.Same(chainedParameters, chained.Dictionary[PdfNames.DecodeParms]);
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

        var page = resolver.Add(10, new PdfDictionary { [PdfNames.Type] = PdfNames.Page, ["Deep"] = nested });
        var catalog = new PdfDictionary { [PdfNames.Pages] = resolver.Add(1, new PdfDictionary { [PdfNames.Type] = PdfNames.Pages, [PdfNames.Kids] = new PdfArray([page]) }) };
        var pages = PageTree.Build(catalog, resolver);
        var target = new TrackingTestResolver();

        // Act / Assert: the import is refused
        Assert.Throws<InvalidOperationException>(() => ObjectImporter.Import(resolver, pages, pages, target, target.Tracker, []));
    }

    /// <summary>
    ///     Proves that a signature field that holds a signature loses its value and appearance in the copy, keeps its
    ///     other entries, and leaves the source widget unchanged.
    /// </summary>
    [Fact]
    public void ObjectImporter_Import_SignedSignatureField_DropsValueAndAppearance()
    {
        // Arrange: a page whose widget is a signed signature field
        var resolver = new TestObjectResolver();
        var widget = SignatureWidget(resolver, withValue: true);
        var pages = BuildPageWithAnnotations(resolver, widget);
        var target = new TrackingTestResolver();

        // Act
        var copies = ObjectImporter.Import(resolver, pages, pages, target, target.Tracker, []);

        // Assert: the copy has the field's other entries but neither value nor appearance
        var copy = CopiedAnnotation(target, copies[0].Page, 0);
        Assert.Equal(new PdfName("Sig"), copy["FT"]);
        Assert.Equal("Sign", Assert.IsType<PdfString>(copy["T"]).ToText());
        Assert.False(copy.ContainsKey("V"));
        Assert.False(copy.ContainsKey("AP"));

        // Assert: the source widget is unchanged
        Assert.True(widget.ContainsKey("V"));
        Assert.True(widget.ContainsKey("AP"));
    }

    /// <summary>
    ///     Proves that a signature widget whose type and value are inherited from its parent field also loses its own
    ///     appearance and value entries in the copy.
    /// </summary>
    [Fact]
    public void ObjectImporter_Import_SignatureFieldWithInheritedValue_DropsValueAndAppearance()
    {
        // Arrange: a widget whose parent field is the signature field with the value, and that has an appearance
        var resolver = new TestObjectResolver();
        var parent = resolver.Add(
            61,
            new PdfDictionary
            {
                ["FT"] = new PdfName("Sig"),
                ["T"] = PdfString.FromText("Sign"),
                ["V"] = new PdfDictionary { ["Type"] = new PdfName("Sig") },
            });
        var widget = new PdfDictionary
        {
            [PdfNames.Subtype] = new PdfName("Widget"),
            [PdfNames.Parent] = parent,
            ["V"] = new PdfDictionary { ["Type"] = new PdfName("Sig") },
            ["AP"] = new PdfDictionary { ["N"] = new PdfDictionary() },
        };
        var pages = BuildPageWithAnnotations(resolver, widget);
        var target = new TrackingTestResolver();

        // Act
        var copies = ObjectImporter.Import(resolver, pages, pages, target, target.Tracker, []);

        // Assert
        var copy = CopiedAnnotation(target, copies[0].Page, 0);
        Assert.False(copy.ContainsKey("V"));
        Assert.False(copy.ContainsKey("AP"));
        Assert.False(copy.ContainsKey(PdfNames.Parent));
    }

    /// <summary>
    ///     Proves that a signature field without a value, and a field of another type with a value, are copied with
    ///     their value and appearance.
    /// </summary>
    [Fact]
    public void ObjectImporter_Import_UnsignedSignatureField_KeepsValueAndAppearance()
    {
        // Arrange: an empty signature field, and a text field with a value and an appearance
        var resolver = new TestObjectResolver();
        var empty = SignatureWidget(resolver, withValue: false);
        var text = new PdfDictionary
        {
            [PdfNames.Subtype] = new PdfName("Widget"),
            ["FT"] = new PdfName("Tx"),
            ["V"] = PdfString.FromText("Ada"),
            ["AP"] = new PdfDictionary { ["N"] = new PdfDictionary() },
        };
        var pages = BuildPageWithAnnotations(resolver, empty, text);
        var target = new TrackingTestResolver();

        // Act
        var copies = ObjectImporter.Import(resolver, pages, pages, target, target.Tracker, []);

        // Assert: the appearance of the empty signature field and the value of the text field are kept
        Assert.True(CopiedAnnotation(target, copies[0].Page, 0).ContainsKey("AP"));
        var copiedText = CopiedAnnotation(target, copies[0].Page, 1);
        Assert.Equal("Ada", Assert.IsType<PdfString>(copiedText["V"]).ToText());
        Assert.True(copiedText.ContainsKey("AP"));
    }

    /// <summary>
    ///     Proves that after a run the importer maps the imported pages and the annotations of those pages to their
    ///     copies.
    /// </summary>
    [Fact]
    public void ObjectImporter_Run_ImportedPagesAndAnnotations_MapSourceToCopies()
    {
        // Arrange: the source tree, an importer created for it, and an empty target
        var source = BuildSource();
        var sourcePages = PageTree.Build(source.Catalog, source.Resolver);
        var target = new TrackingTestResolver();
        var importer = ObjectImporter.Create(source.Resolver, sourcePages, target, target.Tracker, []);

        // Act: import pages 10 and 12
        var copies = importer.Run([sourcePages[0], sourcePages[2]]);

        // Assert: both imported pages map to their copies, and the page that was not imported has no copy
        Assert.Equal(copies[0].Reference, importer.ImportedPages[new PdfObjectId(10, 0)]);
        Assert.Equal(copies[1].Reference, importer.ImportedPages[new PdfObjectId(12, 0)]);
        Assert.False(importer.ImportedPages.ContainsKey(new PdfObjectId(11, 0)));

        // Assert: the annotations of page 10 map to the entries of the copied /Annots; the link to page 11 was removed
        // after it was copied, so it is still mapped but no longer listed
        var annotations = Assert.IsType<PdfArray>(copies[0].Page[PdfNames.Annots]);
        Assert.Equal(importer.ImportedAnnotations[new PdfObjectId(51, 0)], annotations[0]);
        Assert.Equal(importer.ImportedAnnotations[new PdfObjectId(52, 0)], annotations[1]);
        Assert.True(importer.ImportedAnnotations.ContainsKey(new PdfObjectId(50, 0)));
    }

    /// <summary>
    ///     Proves that a value copied after a run leads to the copies the imported pages use for the same source
    ///     objects, and that a new object is copied once.
    /// </summary>
    [Fact]
    public void ObjectImporter_CopyValue_Reference_CopiesWithSharedMapping()
    {
        // Arrange: the source tree with an extra object, imported page 10
        var source = BuildSource();
        source.Resolver.Add(81, new PdfDictionary { ["X"] = new PdfInteger(1), ["Font"] = new PdfReference(30, 0) });
        var sourcePages = PageTree.Build(source.Catalog, source.Resolver);
        var target = new TrackingTestResolver();
        var importer = ObjectImporter.Create(source.Resolver, sourcePages, target, target.Tracker, []);
        var copies = importer.Run([sourcePages[0]]);
        var resources = Assert.IsType<PdfDictionary>(target.Resolve(copies[0].Page[PdfNames.Resources]));
        var pageFont = resources.Get<PdfDictionary>("Font")!["F1"];

        // Act: copy a reference to the font of the page, and twice a reference to the new object
        var font = importer.CopyValue(new PdfReference(30, 0));
        var first = importer.CopyValue(new PdfReference(81, 0));
        var second = importer.CopyValue(new PdfArray([new PdfReference(81, 0)]));

        // Assert: the font is the page's copy; the new object is copied once, with its reference to that same font
        Assert.Equal(pageFont, font);
        var copied = Assert.IsType<PdfDictionary>(target.Resolve(first));
        Assert.Equal(1, Assert.IsType<PdfInteger>(copied["X"]).Value);
        Assert.Equal(pageFont, copied["Font"]);
        Assert.Equal(first, Assert.IsType<PdfArray>(second)[0]);
    }

    /// <summary>
    ///     Proves that a non-terminal field node is copied without its kids and parent, with its other entries copied
    ///     like those of a page.
    /// </summary>
    [Fact]
    public void ObjectImporter_CopyFieldNode_NonTerminalField_CopiesWithoutKidsAndParent()
    {
        // Arrange: the source tree imported, and a field node with kids, a parent, and resources that use the page font
        var source = BuildSource();
        var sourcePages = PageTree.Build(source.Catalog, source.Resolver);
        var target = new TrackingTestResolver();
        var importer = ObjectImporter.Create(source.Resolver, sourcePages, target, target.Tracker, []);
        var copies = importer.Run([sourcePages[0]]);
        var node = new PdfDictionary
        {
            ["FT"] = new PdfName("Btn"),
            ["T"] = PdfString.FromText("Group"),
            [PdfNames.Kids] = new PdfArray([new PdfReference(52, 0)]),
            [PdfNames.Parent] = new PdfReference(60, 0),
            ["DR"] = new PdfDictionary { ["Font"] = new PdfDictionary { ["F1"] = new PdfReference(30, 0) } },
        };

        // Act
        var copy = importer.CopyFieldNode(node);

        // Assert: no kids or parent; the name is kept; the font is the page's copy; the source node is unchanged
        Assert.False(copy.ContainsKey(PdfNames.Kids));
        Assert.False(copy.ContainsKey(PdfNames.Parent));
        Assert.Equal("Group", Assert.IsType<PdfString>(copy["T"]).ToText());
        var resources = Assert.IsType<PdfDictionary>(target.Resolve(copies[0].Page[PdfNames.Resources]));
        Assert.Equal(resources.Get<PdfDictionary>("Font")!["F1"], copy.Get<PdfDictionary>("DR")!.Get<PdfDictionary>("Font")!["F1"]);
        Assert.True(node.ContainsKey(PdfNames.Kids));
        Assert.True(node.ContainsKey(PdfNames.Parent));
    }

    /// <summary>
    ///     Builds a signature widget with an appearance, with or without a signature value.
    /// </summary>
    /// <param name="resolver">The source resolver.</param>
    /// <param name="withValue">Whether the field holds a signature value.</param>
    /// <returns>The widget (a field and its widget in one dictionary).</returns>
    private static PdfDictionary SignatureWidget(TestObjectResolver resolver, bool withValue)
    {
        var appearance = resolver.Add(60, new PdfDictionary { ["Type"] = new PdfName("XObject") });
        var widget = new PdfDictionary
        {
            [PdfNames.Subtype] = new PdfName("Widget"),
            ["FT"] = new PdfName("Sig"),
            ["T"] = PdfString.FromText("Sign"),
            ["AP"] = new PdfDictionary { ["N"] = appearance },
        };
        if (withValue)
        {
            widget["V"] = new PdfDictionary { ["Type"] = new PdfName("Sig"), ["Filter"] = new PdfName("Adobe.PPKLite") };
        }

        return widget;
    }

    /// <summary>
    ///     Builds a source of one page (object 10) that has the given annotations as the objects 50 and up.
    /// </summary>
    /// <param name="resolver">The source resolver.</param>
    /// <param name="annotations">The annotation dictionaries.</param>
    /// <returns>The pages of the source.</returns>
    private static IReadOnlyList<PdfPage> BuildPageWithAnnotations(TestObjectResolver resolver, params PdfDictionary[] annotations)
    {
        var references = annotations.Select((annotation, index) => (PdfObject)resolver.Add(50 + index, annotation));
        var page = resolver.Add(
            10,
            new PdfDictionary
            {
                [PdfNames.Type] = PdfNames.Page,
                [PdfNames.Annots] = new PdfArray(references),
            });
        var catalog = new PdfDictionary
        {
            [PdfNames.Pages] = resolver.Add(1, new PdfDictionary { [PdfNames.Type] = PdfNames.Pages, [PdfNames.Kids] = new PdfArray([page]) }),
        };
        return PageTree.Build(catalog, resolver);
    }

    /// <summary>
    ///     Gets the copy of an annotation of an imported page.
    /// </summary>
    /// <param name="target">The target resolver.</param>
    /// <param name="page">The copied page.</param>
    /// <param name="index">The position in the page's <c>/Annots</c>.</param>
    /// <returns>The annotation dictionary.</returns>
    private static PdfDictionary CopiedAnnotation(TrackingTestResolver target, PdfDictionary page, int index) =>
        Assert.IsType<PdfDictionary>(target.Resolve(Assert.IsType<PdfArray>(page[PdfNames.Annots])[index]));

    /// <summary>
    ///     Builds the source document: root 1 (media box, resources 20, rotation 90) with pages 10, 11, and 12.
    /// </summary>
    /// <returns>The source objects.</returns>
    private static Source BuildSource()
    {
        var resolver = new TestObjectResolver();

        // A font that refers to a helper that refers back, inside inherited resources
        var font = new PdfDictionary { [PdfNames.Type] = new PdfName("Font"), ["BaseFont"] = new PdfName("Helvetica") };
        resolver.Add(30, font);
        font["Self"] = resolver.Add(31, new PdfDictionary { ["Back"] = new PdfReference(30, 0) });
        var resources = resolver.Add(20, new PdfDictionary { ["Font"] = new PdfDictionary { ["F1"] = new PdfReference(30, 0) } });

        // A hexadecimal content stream with its length
        var content = new PdfStream(
            new PdfDictionary { [PdfNames.Length] = new PdfInteger(11), [PdfNames.Filter] = PdfNames.ASCIIHexDecode },
            Encoding.ASCII.GetBytes("4254204554>"));
        resolver.Add(40, content);

        // Annotations of page 10: a link to page 11, a GoTo link to page 12, and a widget of a form field
        resolver.Add(50, new PdfDictionary { [PdfNames.Subtype] = new PdfName("Link"), [PdfNames.Dest] = new PdfArray([new PdfReference(11, 0), new PdfName("Fit")]), [PdfNames.StructParent] = new PdfInteger(3) });
        var goTo = new PdfDictionary { ["S"] = new PdfName("GoTo"), ["D"] = new PdfArray([new PdfReference(12, 0), new PdfName("Fit")]) };
        resolver.Add(51, new PdfDictionary { [PdfNames.Subtype] = new PdfName("Link"), [PdfNames.A] = goTo });
        resolver.Add(52, new PdfDictionary { [PdfNames.Subtype] = new PdfName("Widget"), [PdfNames.Parent] = new PdfReference(60, 0), [PdfNames.P] = new PdfReference(10, 0), [PdfNames.StructParent] = new PdfInteger(4) });
        resolver.Add(60, new PdfDictionary { ["FT"] = new PdfName("Tx") });

        // A page object outside the tree, and the pages
        resolver.Add(70, new PdfDictionary { [PdfNames.Type] = PdfNames.Page });
        var page10 = new PdfDictionary
        {
            [PdfNames.Type] = PdfNames.Page,
            [PdfNames.Parent] = new PdfReference(1, 0),
            [PdfNames.Contents] = new PdfReference(40, 0),
            [PdfNames.StructParents] = new PdfInteger(0),
            [PdfNames.B] = new PdfArray([new PdfReference(80, 0)]),
            [PdfNames.Annots] = new PdfArray([new PdfReference(50, 0), new PdfReference(51, 0), new PdfReference(52, 0)]),
            ["Tree"] = new PdfReference(1, 0),
            ["Stray"] = new PdfReference(70, 0),
        };
        resolver.Add(10, page10);
        resolver.Add(11, new PdfDictionary { [PdfNames.Type] = PdfNames.Page, [PdfNames.Parent] = new PdfReference(1, 0) });
        resolver.Add(12, new PdfDictionary { [PdfNames.Type] = PdfNames.Page, [PdfNames.Parent] = new PdfReference(1, 0) });

        // The root, which the pages inherit from
        var root = new PdfDictionary
        {
            [PdfNames.Type] = PdfNames.Pages,
            [PdfNames.Kids] = new PdfArray([new PdfReference(10, 0), new PdfReference(11, 0), new PdfReference(12, 0)]),
            [PdfNames.Count] = new PdfInteger(3),
            [PdfNames.MediaBox] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(500), new PdfInteger(500)]),
            [PdfNames.Resources] = resources,
            [PdfNames.Rotate] = new PdfInteger(90),
        };
        var catalog = new PdfDictionary { [PdfNames.Type] = PdfNames.Catalog, [PdfNames.Pages] = resolver.Add(1, root) };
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
