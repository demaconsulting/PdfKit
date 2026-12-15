using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of the contract of the raw object graph: the guarantees that the documentation of
///     <see cref="PdfDocument.Catalog"/>, <see cref="PdfDocument.GetObject"/>, <see cref="PdfDocument.AddObject"/>,
///     <see cref="PdfDocument.SetObject"/>, <see cref="PdfDocument.Trailer"/>, <see cref="PdfRevision"/>, and
///     <see cref="PdfContentOperation.Serialize"/> state, and the worked examples of the user guide.
/// </summary>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves that a replaced stream is what the document holds after a full save and after an incremental save,
    ///     and that the incremental update keeps the original bytes.
    /// </summary>
    [Fact]
    public void PdfKitCore_RawObjectGraph_SetObject_ReplacedStreamSurvivesFullAndIncrementalSave()
    {
        // Arrange: a saved document whose catalog refers to a stream
        var original = CreateDocumentWithPrivateStream("old data");
        using var opened = PdfDocument.Open(original);
        var reference = Assert.IsType<PdfReference>(opened.Catalog.Get("PrivateStream"));

        // Act: replace the stream, then save in full and as an incremental update
        opened.SetObject(reference.Id, PdfStream.Create("new data"u8));
        var full = opened.ToArray();
        var incremental = opened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });

        // Assert: both outputs hold the new data, and the update is the original followed by the changes
        Assert.Equal("new data", ReadPrivateStream(full));
        Assert.Equal("new data", ReadPrivateStream(incremental));
        Assert.True(incremental.AsSpan(0, original.Length).SequenceEqual(original));
        Assert.True(incremental.Length > original.Length);
    }

    /// <summary>
    ///     Proves that an edit made in place to the catalog, and to a dictionary stored directly in it, is saved with no
    ///     further call.
    /// </summary>
    [Fact]
    public void PdfKitCore_RawObjectGraph_CatalogEditInPlace_WrittenByIncrementalSave()
    {
        // Arrange: a saved document
        using var opened = PdfDocument.Open(CreateDocumentWithPrivateStream("data"));

        // Act: edit the live catalog and a direct dictionary inside it, and save an update
        opened.Catalog["Lang"] = PdfString.FromText("en-US");
        opened.Catalog.Get<PdfDictionary>("ViewerPreferences", opened)!["HideToolbar"] = PdfBoolean.True;
        var updated = opened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });

        // Assert: both edits are in the saved file
        using var reopened = PdfDocument.Open(updated);
        Assert.Equal("en-US", reopened.Language);
        Assert.True(reopened.Catalog.Get<PdfDictionary>("ViewerPreferences", reopened)!.Get<PdfBoolean>("HideToolbar", reopened)!.Value);
    }

    /// <summary>
    ///     Proves that the document returns its own instance for an object number every time, and the null object for
    ///     an object it does not have.
    /// </summary>
    [Fact]
    public void PdfKitCore_RawObjectGraph_GetObject_SameInstanceEveryCallAndNullForMissing()
    {
        // Arrange: a saved document
        using var document = PdfDocument.Open(CreateDocumentWithPrivateStream("data"));
        var id = Assert.IsType<PdfReference>(document.Catalog.Get("PrivateStream")).Id;

        // Act: load the object twice, and an identity the file does not define
        var first = document.GetObject(id);
        var second = document.GetObject(id);
        var missing = document.GetObject(new PdfObjectId(9999, 0));

        // Assert: the same instance, and the null object
        Assert.Same(first, second);
        Assert.Same(PdfNull.Instance, missing);
    }

    /// <summary>
    ///     Proves that an object nothing refers to is dropped by a full save and written by an incremental save, and
    ///     that a stream stored directly in a dictionary cannot be saved.
    /// </summary>
    [Fact]
    public void PdfKitCore_RawObjectGraph_AddObject_ReachabilityDecidesWhatAFullSaveWrites()
    {
        // Arrange: a saved document, and an unreferenced object with a recognizable text
        const string marker = "unreachable-marker-text";
        using var document = PdfDocument.Open(CreateDocumentWithPrivateStream("data"));
        document.AddObject(new PdfDictionary { ["Note"] = PdfString.FromText(marker) });

        // Act: save in full and as an update
        var full = document.ToArray();
        var incremental = document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });

        // Assert: only the update writes it
        Assert.DoesNotContain(marker, Encoding.Latin1.GetString(full), StringComparison.Ordinal);
        Assert.Contains(marker, Encoding.Latin1.GetString(incremental), StringComparison.Ordinal);

        // Act and assert: a stream stored directly in the catalog is refused by the save
        document.Catalog["Direct"] = PdfStream.Create("direct"u8);
        Assert.Throws<InvalidOperationException>(() => document.ToArray());
    }

    /// <summary>
    ///     Proves the worked example of the user guide: the operations of a form XObject are parsed, edited, serialized
    ///     into a new stream, and stored in place of the old one.
    /// </summary>
    [Fact]
    public void PdfKitCore_RawObjectGraph_SerializeEditedOperations_ReplaceFormXObjectContent()
    {
        // Arrange: a document with a form XObject that shows text and fills a rectangle
        using var created = PdfDocument.Create();
        var formDictionary = new PdfDictionary
        {
            ["Type"] = new PdfName("XObject"),
            ["Subtype"] = new PdfName("Form"),
            ["BBox"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(100), new PdfInteger(100)]),
        };
        var form = PdfStream.Create("BT /F1 12 Tf (Hello) Tj ET 0 0 10 10 re f"u8, dictionary: formDictionary);
        created.Catalog["PrivateForm"] = created.AddObject(form);
        using var opened = PdfDocument.Open(created.ToArray());
        var reference = Assert.IsType<PdfReference>(opened.Catalog.Get("PrivateForm"));
        var oldForm = Assert.IsType<PdfStream>(opened.Resolve(reference));

        // Act: drop the text-showing operators and store the result in place of the old stream
        var operations = PdfContentParser.Parse(oldForm, opened);
        var edited = operations.Where(operation => operation.Operator is not ("Tj" or "TJ" or "'" or "\"")).ToList();
        opened.SetObject(reference.Id, PdfStream.Create(PdfContentOperation.Serialize(edited), [new PdfName("FlateDecode")], oldForm.Dictionary));

        // Assert: the saved form keeps its dictionary and holds the edited operations
        using var reopened = PdfDocument.Open(opened.ToArray());
        var newForm = Assert.IsType<PdfStream>(reopened.Resolve(reopened.Catalog.Get("PrivateForm")));
        Assert.Equal("XObject", newForm.Dictionary.Get<PdfName>("Type", reopened)?.Value);
        var remaining = PdfContentParser.Parse(newForm, reopened).Select(operation => operation.Operator).ToList();
        Assert.DoesNotContain("Tj", remaining);
        Assert.Equal(["BT", "Tf", "ET", "re", "f"], remaining);
    }

    /// <summary>
    ///     Proves that a custom entry of the trailer is not written back by a save: only the document entries of the
    ///     trailer persist.
    /// </summary>
    [Fact]
    public void PdfKitCore_RawObjectGraph_Trailer_CustomEntryIsNotPersisted()
    {
        // Arrange: a saved document
        using var document = PdfDocument.Open(CreateDocumentWithPrivateStream("data"));

        // Act: add an entry to the trailer and save in full
        document.Trailer["Custom"] = new PdfInteger(7);
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert: the document entries stay, the custom entry is gone
        Assert.True(reopened.Trailer.ContainsKey("Root"));
        Assert.False(reopened.Trailer.ContainsKey("Custom"));
    }

    /// <summary>
    ///     Proves that a typed read model that was read once does not follow a raw edit of the catalog, and that the
    ///     saved file shows it.
    /// </summary>
    [Fact]
    public void PdfKitCore_RawObjectGraph_FormSnapshot_RawEditAppearsAfterSaveAndOpen()
    {
        // Arrange: a document without a form, whose form model has been read
        using var document = PdfDocument.Open(CreateDocumentWithPrivateStream("data"));
        Assert.False(document.Form.IsPresent);

        // Act: add an /AcroForm to the live catalog
        document.Catalog["AcroForm"] = new PdfDictionary { ["Fields"] = new PdfArray() };
        var saved = document.ToArray();

        // Assert: the model that was read keeps its answer, and the saved file has the form
        Assert.False(document.Form.IsPresent);
        using var reopened = PdfDocument.Open(saved);
        Assert.True(reopened.Form.IsPresent);
    }

    /// <summary>
    ///     Proves the recipe "the document as it was at a revision": the bytes up to the end of a revision open as the
    ///     document of that revision, and are the original bytes of an incremental update.
    /// </summary>
    [Fact]
    public void PdfKitCore_RawObjectGraph_RevisionEndOffset_SlicesTheDocumentAsItWas()
    {
        // Arrange: a file and an incremental update of it that changes the subject
        var original = CreateDocumentWithPrivateStream("data");
        using var opened = PdfDocument.Open(original);
        opened.Info.Subject = "Reviewed";
        var updated = opened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var document = PdfDocument.Open(updated);

        // Act: cut the first revision out of the updated file and open it
        var end = (int)document.Revisions[0].EndOffset;
        using var asItWas = PdfDocument.Open(updated.AsMemory(0, end));

        // Assert: two revisions, the slice is the original file, and it has no subject
        Assert.Equal(2, document.Revisions.Count);
        Assert.Equal(original.Length, end);
        Assert.True(updated.AsSpan(0, end).SequenceEqual(original));
        Assert.Single(asItWas.Revisions);
        Assert.Null(asItWas.Info.Subject);
        Assert.Equal("Reviewed", document.Info.Subject);
    }

    /// <summary>
    ///     Proves that a caller's own resolver over an in-memory table works wherever the API takes a resolver: it
    ///     decodes a stream whose filter is an indirect object.
    /// </summary>
    [Fact]
    public void PdfKitCore_RawObjectGraph_CustomResolver_DecodesStreamWithIndirectFilter()
    {
        // Arrange: a table that holds the filter name as an indirect object, and a stream that refers to it
        var resolver = new TestObjectResolver();
        var filter = resolver.Add(1, new PdfName("ASCIIHexDecode"));
        var stream = new PdfStream(new PdfDictionary { ["Filter"] = filter }, "48 65 6C 6C 6F>"u8.ToArray());

        // Act: decode with the table as the resolver
        var data = stream.GetDecodedData(resolver);

        // Assert: the data is decoded
        Assert.Equal("Hello", Encoding.ASCII.GetString(data));
    }

    /// <summary>
    ///     Proves that the byte ranges of tracked values are reported by a full save and by an incremental save as
    ///     positions in the output, that the bytes at the ranges are the written values, and that a value that was not
    ///     written has no ranges.
    /// </summary>
    [Fact]
    public void PdfKitCore_RawObjectGraph_TrackedObjects_RangesInFullAndIncrementalSaves()
    {
        // Arrange: a saved document, a placeholder reachable from its catalog, and a tracked value that is never written
        var original = CreateDocumentWithPrivateStream("data");
        using var document = PdfDocument.Open(original);
        var placeholder = new PdfArray([new PdfInteger(1_000_000_000), new PdfInteger(1_000_000_000)]);
        var unwritten = new PdfArray([new PdfInteger(7)]);
        document.Catalog["Placeholder"] = document.AddObject(new PdfDictionary { ["Range"] = placeholder });
        var options = new PdfSaveOptions { TrackedObjects = [placeholder, unwritten] };

        // Act: save in full, then as an incremental update of the same instance
        using var fullStream = new MemoryStream();
        var fullResult = document.Save(fullStream, options);
        using var incrementalStream = new MemoryStream();
        var incrementalResult = document.Save(
            incrementalStream, new PdfSaveOptions { Mode = PdfSaveMode.Incremental, TrackedObjects = [placeholder, unwritten] });

        // Assert: both outputs hold the placeholder text at the reported range, and the update's range lies in the new bytes
        var fullRange = Assert.Single(fullResult.GetPositions(placeholder));
        var incrementalRange = Assert.Single(incrementalResult.GetPositions(placeholder));
        Assert.Equal("[1000000000 1000000000]", Encoding.ASCII.GetString(fullStream.ToArray(), (int)fullRange.Offset, (int)fullRange.Length));
        Assert.Equal(
            "[1000000000 1000000000]",
            Encoding.ASCII.GetString(incrementalStream.ToArray(), (int)incrementalRange.Offset, (int)incrementalRange.Length));
        Assert.True(incrementalRange.Offset >= incrementalResult.StartOffset);
        Assert.Empty(fullResult.GetPositions(unwritten));
        Assert.Empty(incrementalResult.GetPositions(unwritten));
    }

    /// <summary>
    ///     Proves that an incremental save of a document that nothing changed writes no new revision and reports no
    ///     ranges for a tracked value, even one of the document.
    /// </summary>
    [Fact]
    public void PdfKitCore_RawObjectGraph_TrackedObjects_UnchangedDocumentIncrementalSave_ReportsNothing()
    {
        // Arrange: a document that is only opened, and its catalog as the tracked value
        using var document = PdfDocument.Open(CreateDocumentWithPrivateStream("data"));

        // Act: save an update with no change
        using var stream = new MemoryStream();
        var result = document.Save(stream, new PdfSaveOptions { Mode = PdfSaveMode.Incremental, TrackedObjects = [document.Catalog] });

        // Assert: no new revision and no range
        Assert.False(result.HasNewRevision);
        Assert.Empty(result.GetPositions(document.Catalog));
    }

    /// <summary>
    ///     Proves that a builder completes its part of the catalog when the document is saved, with no further call,
    ///     while a raw edit of another catalog entry made around it is saved as well.
    /// </summary>
    [Fact]
    public void PdfKitCore_RawObjectGraph_OutlineBuilder_CompletedBySaveBesideRawCatalogEdit()
    {
        // Arrange: a document with a bookmark added through the builder and a raw edit of an entry the builder does not own
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A4);
        document.OutlineBuilder.Add("Chapter 1", PdfDestinationTarget.Fit(page));
        document.Catalog["Lang"] = PdfString.FromText("en-US");

        // Act: save, with no call that completes the builder
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert: the builder wrote /Outlines, and the raw edit is in the file too
        Assert.True(reopened.Catalog.ContainsKey("Outlines"));
        Assert.Equal(["Chapter 1"], reopened.Outline.Select(item => item.Title));
        Assert.Equal("en-US", reopened.Language);
    }

    /// <summary>
    ///     Creates a saved document whose catalog refers to an unfiltered stream with the given text.
    /// </summary>
    /// <param name="text">The text of the stream.</param>
    /// <returns>The bytes of the file.</returns>
    private static byte[] CreateDocumentWithPrivateStream(string text)
    {
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        document.Catalog["PrivateStream"] = document.AddObject(PdfStream.Create(Encoding.ASCII.GetBytes(text)));
        document.Catalog["ViewerPreferences"] = new PdfDictionary { ["HideToolbar"] = PdfBoolean.False };
        return document.ToArray();
    }

    /// <summary>
    ///     Reads the text of the stream the catalog refers to as <c>/PrivateStream</c>.
    /// </summary>
    /// <param name="data">The bytes of the file.</param>
    /// <returns>The decoded text.</returns>
    private static string ReadPrivateStream(byte[] data)
    {
        using var document = PdfDocument.Open(data);
        var stream = Assert.IsType<PdfStream>(document.Resolve(document.Catalog.Get("PrivateStream")));
        return Encoding.ASCII.GetString(stream.GetDecodedData(document));
    }
}
