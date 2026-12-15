using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Objects;

/// <summary>
///     Subsystem tests for the Objects subsystem: the object model units working together as a graph.
/// </summary>
public class ObjectsSubsystemTests
{
    /// <summary>
    ///     Proves that every basic PDF object type and references can be combined in one graph and told apart
    ///     by type.
    /// </summary>
    [Fact]
    public void ObjectsSubsystem_ObjectGraph_AllTypes_RepresentedDistinctly()
    {
        // Arrange: a dictionary holding one value of every object type
        var stream = new PdfStream([], "BT ET"u8.ToArray());
        var graph = new PdfDictionary
        {
            { "Null", PdfNull.Instance },
            { "Boolean", PdfBoolean.True },
            { "Integer", new PdfInteger(7) },
            { "Real", new PdfReal(0.25) },
            { "String", new PdfString("text"u8.ToArray()) },
            { "Name", PdfNames.Page },
            { "Array", new PdfArray { new PdfInteger(1) } },
            { "Dictionary", new PdfDictionary() },
            { "Stream", stream },
            { "Reference", new PdfReference(3, 0) },
        };

        // Act: classify each value by its concrete type
        var kinds = graph.Select(entry => entry.Value switch
        {
            PdfNull => "Null",
            PdfBoolean => "Boolean",
            PdfInteger => "Integer",
            PdfReal => "Real",
            PdfString => "String",
            PdfName => "Name",
            PdfArray => "Array",
            PdfDictionary => "Dictionary",
            PdfStream => "Stream",
            PdfReference => "Reference",
            _ => "Unknown",
        }).ToList();

        // Assert: each value is recognized as the type its key names
        Assert.Equal(graph.Keys.Select(key => key.Value).ToList(), kinds);
    }

    /// <summary>
    ///     Proves that a dictionary key built from file bytes finds the entry stored under a predefined name.
    /// </summary>
    [Fact]
    public void ObjectsSubsystem_DictionaryLookup_ParsedNameBytes_MatchesPredefinedName()
    {
        // Arrange: a page dictionary built with predefined names
        var page = new PdfDictionary { { PdfNames.Type, PdfNames.Page }, { PdfNames.Rotate, new PdfInteger(90) } };

        // Act: look up with names created from bytes, as a parser creates them
        var type = page.Get<PdfName>(PdfName.FromBytes("Type"u8));
        var rotate = page.Get<PdfInteger>(PdfName.FromBytes("Rotate"u8));

        // Assert: byte-equal names match regardless of how they were created
        Assert.True(type == PdfName.FromBytes("Page"u8));
        Assert.Equal(90, rotate?.Value);
    }

    /// <summary>
    ///     Proves that the same text stored in each text-string encoding decodes to the same text.
    /// </summary>
    [Fact]
    public void ObjectsSubsystem_TextStrings_AllEncodings_DecodeToSameText()
    {
        // Arrange: "Café €" in PDFDocEncoding, UTF-16BE, and UTF-8
        var info = new PdfDictionary
        {
            { PdfNames.Title, new PdfString(new byte[] { 0x43, 0x61, 0x66, 0xE9, 0x20, 0xA0 }) },
            {
                PdfNames.Author,
                new PdfString(
                    new byte[] { 0xFE, 0xFF, 0x00, 0x43, 0x00, 0x61, 0x00, 0x66, 0x00, 0xE9, 0x00, 0x20, 0x20, 0xAC },
                    PdfStringFormat.Hexadecimal)
            },
            {
                PdfNames.Subject,
                new PdfString(new byte[] { 0xEF, 0xBB, 0xBF, 0x43, 0x61, 0x66, 0xC3, 0xA9, 0x20, 0xE2, 0x82, 0xAC })
            },
        };

        // Act: decode every entry as text
        var texts = info.Values.Cast<PdfString>().Select(value => value.ToText()).ToList();

        // Assert: all three encodings produce the same text
        Assert.All(texts, text => Assert.Equal("Caf\u00e9 \u20ac", text));
    }

    /// <summary>
    ///     Proves that references inside nested containers resolve to typed targets through a resolver.
    /// </summary>
    [Fact]
    public void ObjectsSubsystem_ReferenceResolution_NestedReferences_ResolveToTypedTargets()
    {
        // Arrange: catalog -> pages (by reference) -> kids array -> page (by reference)
        var resolver = new TestObjectResolver();
        var page = new PdfDictionary { { PdfNames.Type, PdfNames.Page } };
        var pageReference = resolver.Add(3, page);
        var pages = new PdfDictionary { { PdfNames.Kids, new PdfArray { pageReference } } };
        var catalog = new PdfDictionary { { PdfNames.Pages, resolver.Add(2, pages) } };

        // Act: walk the graph through the typed accessors
        var firstPage = catalog
            .Get<PdfDictionary>(PdfNames.Pages, resolver)?
            .Get<PdfArray>(PdfNames.Kids, resolver)?
            .Get<PdfDictionary>(0, resolver);

        // Assert: the walk reaches the page dictionary
        Assert.Same(page, firstPage);
    }

    /// <summary>
    ///     Proves that a reference cycle is reported as malformed input.
    /// </summary>
    [Fact]
    public void ObjectsSubsystem_ReferenceResolution_Cycle_ThrowsPdfFormatException()
    {
        // Arrange: object 1 refers to object 2, which refers back to object 1
        var resolver = new TestObjectResolver();
        var first = resolver.Add(1, new PdfReference(2, 0));
        resolver.Add(2, first);

        // Act / Assert: the shared chain resolution reports the cycle
        Assert.Throws<PdfFormatException>(() => PdfReference.ResolveChain(resolver, first));
    }

    /// <summary>
    ///     Proves that nested containers can be edited and the edits are visible through the graph.
    /// </summary>
    [Fact]
    public void ObjectsSubsystem_Editing_NestedContainers_ChangesVisibleThroughGraph()
    {
        // Arrange: a page with a media box array and a resources dictionary
        var mediaBox = new PdfArray { new PdfInteger(0), new PdfInteger(0), new PdfInteger(612), new PdfInteger(792) };
        var page = new PdfDictionary
        {
            { PdfNames.Type, PdfNames.Page },
            { PdfNames.MediaBox, mediaBox },
            { PdfNames.Resources, new PdfDictionary() },
        };

        // Act: edit the nested array and dictionary, and replace a top-level value
        page.Get<PdfArray>(PdfNames.MediaBox)![3] = new PdfReal(842.5);
        page.Get<PdfDictionary>(PdfNames.Resources)!.Add("ProcSet", new PdfArray());
        page[PdfNames.Type] = PdfNames.Page;

        // Assert: every edit is visible and the key order is unchanged
        Assert.Equal(842.5, page.Get<PdfArray>(PdfNames.MediaBox)!.Get<PdfNumber>(3)!.ToDouble());
        Assert.True(page.Get<PdfDictionary>(PdfNames.Resources)!.ContainsKey("ProcSet"));
        Assert.Equal(["Type", "MediaBox", "Resources"], page.Keys.Select(key => key.Value).ToList());
    }

    /// <summary>
    ///     Proves that a stream keeps its dictionary and encoded data together inside a graph.
    /// </summary>
    [Fact]
    public void ObjectsSubsystem_StreamData_StoredInGraph_RetainsDictionaryAndData()
    {
        // Arrange: a content stream referenced from a page through a resolver
        var resolver = new TestObjectResolver();
        var content = new PdfStream(
            new PdfDictionary { { PdfNames.Length, new PdfInteger(5) } },
            "0 0 m"u8.ToArray());
        var page = new PdfDictionary { { PdfNames.Contents, resolver.Add(4, content) } };

        // Act: reach the stream through the page
        var stream = page.Get<PdfStream>(PdfNames.Contents, resolver);

        // Assert: dictionary and data travel together
        Assert.NotNull(stream);
        Assert.Equal(5, stream.Dictionary.Get<PdfInteger>(PdfNames.Length)?.Value);
        Assert.Equal("0 0 m"u8.ToArray(), stream.EncodedData.ToArray());
    }

    /// <summary>
    ///     Proves that a compressed stream reached through the graph gives access to its decoded data, with its
    ///     indirect decode parameters followed through the same resolver.
    /// </summary>
    [Fact]
    public void ObjectsSubsystem_StreamDecoding_CompressedStreamInGraph_DecodesData()
    {
        // Arrange: a page whose content stream is compressed and whose parameters are an indirect object
        var resolver = new TestObjectResolver();
        var text = "BT /F1 24 Tf (Decoded) Tj ET"u8.ToArray();
        var parms = resolver.Add(5, new PdfDictionary { { "Predictor", new PdfInteger(1) } });
        var content = new PdfStream(
            new PdfDictionary { { PdfNames.Filter, new PdfName("FlateDecode") }, { PdfNames.DecodeParms, parms } },
            TestEncoders.ZlibCompress(text));
        var page = new PdfDictionary { { PdfNames.Contents, resolver.Add(4, content) } };

        // Act: reach the stream through the page and decode it
        var decoded = page.Get<PdfStream>(PdfNames.Contents, resolver)?.GetDecodedData(resolver);

        // Assert: the content text is returned
        Assert.Equal(text, decoded);
    }

    /// <summary>
    ///     Proves that values created for writing (a text string and an encoded stream) read back through the
    ///     object graph as the original text and data.
    /// </summary>
    [Fact]
    public void ObjectsSubsystem_CreateValues_TextStringAndEncodedStream_ReadBackFromGraph()
    {
        // Arrange: a page that refers to a newly created, encoded content stream, with a text title
        var content = "BT /F1 12 Tf 72 712 Td (Hello) Tj ET\n"u8.ToArray();
        var resolver = new TestObjectResolver();
        var contents = resolver.Add(5, PdfStream.Create(content, [PdfNames.ASCII85Decode, PdfNames.FlateDecode]));
        var page = new PdfDictionary
        {
            { PdfNames.Title, PdfString.FromText("Café 日本") },
            { PdfNames.Contents, contents },
        };

        // Act: read the title and the content back through the graph
        var title = page.Get<PdfString>(PdfNames.Title)!.ToText();
        var stream = page.Get<PdfStream>(PdfNames.Contents, resolver)!;

        // Assert: the text and the decoded data equal what was created
        Assert.Equal("Café 日本", title);
        Assert.Equal(content, stream.GetDecodedData(resolver));
    }

    /// <summary>
    ///     Proves that an edit deep inside a graph flags exactly the container that was changed.
    /// </summary>
    [Fact]
    public void ObjectsSubsystem_ModificationTracking_NestedEdit_FlagsOnlyEditedContainer()
    {
        // Arrange: a page with a nested resources dictionary and annotation array, all marked unmodified
        var fonts = new PdfDictionary { { "F1", new PdfReference(new PdfObjectId(7, 0)) } };
        var resources = new PdfDictionary { { PdfNames.Resources, fonts } };
        var annotations = new PdfArray { new PdfReference(new PdfObjectId(8, 0)) };
        var page = new PdfDictionary { { PdfNames.Resources, resources }, { PdfNames.Annots, annotations } };
        foreach (var container in new PdfObject[] { fonts, resources, annotations, page })
        {
            if (container is PdfDictionary dictionary)
            {
                dictionary.MarkUnmodified();
            }
            else
            {
                ((PdfArray)container).MarkUnmodified();
            }
        }

        // Act: add a font two levels below the page
        fonts["F2"] = new PdfReference(new PdfObjectId(9, 0));

        // Assert: only the font dictionary is flagged; its ancestors and siblings are not
        Assert.True(fonts.IsModified);
        Assert.False(resources.IsModified);
        Assert.False(annotations.IsModified);
        Assert.False(page.IsModified);
    }
}
