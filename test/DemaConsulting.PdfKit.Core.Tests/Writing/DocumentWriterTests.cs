using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;
using DemaConsulting.PdfKit.Writing;

namespace DemaConsulting.PdfKit.Core.Tests.Writing;

/// <summary>
///     Unit tests for the DocumentWriter unit (full save).
/// </summary>
/// <remarks>
///     The document state is an in-memory <see cref="TestObjectResolver"/>, standing in for a document. The
///     written files are read back with <see cref="ParsedPdf"/>, which uses the Parsing subsystem as an independent
///     read-back oracle. The other Writing units are the writer's documented dependencies and are used as they are.
/// </remarks>
public partial class DocumentWriterTests
{
    /// <summary>
    ///     Proves that the header holds the document version and a binary comment line, raised to 1.5 for a
    ///     cross-reference stream.
    /// </summary>
    /// <param name="major">The document's major version.</param>
    /// <param name="minor">The document's minor version.</param>
    /// <param name="format">The cross-reference format.</param>
    /// <param name="expected">The expected first line.</param>
    [Theory]
    [InlineData(1, 7, PdfCrossReferenceFormat.Table, "%PDF-1.7")]
    [InlineData(1, 4, PdfCrossReferenceFormat.Table, "%PDF-1.4")]
    [InlineData(1, 4, PdfCrossReferenceFormat.Stream, "%PDF-1.5")]
    [InlineData(2, 0, PdfCrossReferenceFormat.Stream, "%PDF-2.0")]
    public void DocumentWriter_Write_Header_WritesVersionAndBinaryComment(int major, int minor, PdfCrossReferenceFormat format, string expected)
    {
        // Arrange: a minimal document of the given version
        var document = MinimalDocument();

        // Act: save it
        var bytes = Save(document.Input(new Version(major, minor)), new PdfSaveOptions { CrossReferenceFormat = format });

        // Assert: the version line, then a comment line of four bytes above 127
        Assert.Equal([.. Encoding.ASCII.GetBytes(expected + "\n"), (byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n'], bytes[..(expected.Length + 7)]);
    }

    /// <summary>
    ///     Proves that only objects reachable from the catalog and the document information are written.
    /// </summary>
    [Fact]
    public void DocumentWriter_Write_UnreachableObjects_AreOmitted()
    {
        // Arrange: a document with information and an orphan object
        var document = MinimalDocument();
        document.Resolver.Add(5, new PdfDictionary { { PdfNames.Title, PdfString.FromText("Kept") } });
        document.Resolver.Add(9, new PdfDictionary { { PdfNames.Title, PdfString.FromText("Orphan") } });
        document.Trailer[PdfNames.Info] = new PdfReference(5, 0);

        // Act: save and read back
        var parsed = new ParsedPdf(Save(document.Input(), new PdfSaveOptions()));

        // Assert: catalog, page tree, and information only; the information reads back
        Assert.Equal([1, 2, 3], parsed.ObjectNumbers());
        Assert.Equal("Kept", parsed.Trailer.Get<PdfDictionary>(PdfNames.Info, parsed)!.Get<PdfString>(PdfNames.Title)!.ToText());
    }

    /// <summary>
    ///     Proves that objects are renumbered densely in breadth-first order with generation 0, and that a
    ///     reference to an object that is not written becomes null.
    /// </summary>
    [Fact]
    public void DocumentWriter_Write_SparseNumbers_RenumbersDensely()
    {
        // Arrange: a catalog at 1000000 referring to a page tree at 7 (generation 0) and a missing object at 8
        var resolver = new TestObjectResolver();
        resolver.Add(1000000, new PdfDictionary { { PdfNames.Type, PdfNames.Catalog }, { PdfNames.Pages, new PdfReference(7, 0) }, { "Missing", new PdfReference(8, 0) } });
        resolver.Add(7, EmptyPages());
        var trailer = new PdfDictionary { { PdfNames.Root, new PdfReference(1000000, 0) } };
        var input = new FullSaveInput(resolver, trailer, new Version(1, 7), false);

        // Act: save and read back
        using var memory = new MemoryStream();
        var result = DocumentWriter.Write(memory, input, new PdfSaveOptions());
        var parsed = new ParsedPdf(memory.ToArray());

        // Assert: numbers 1 and 2, the identity map, the renumbered reference, and null for the missing object
        Assert.Equal([1, 2], parsed.ObjectNumbers());
        Assert.Equal(new PdfObjectId(1, 0), result.ObjectIds[new PdfObjectId(1000000, 0)]);
        Assert.Equal(new PdfObjectId(2, 0), result.ObjectIds[new PdfObjectId(7, 0)]);
        Assert.Equal(new PdfReference(2, 0), parsed.Catalog[PdfNames.Pages]);
        Assert.Same(PdfNull.Instance, parsed.Catalog["Missing"]);
        Assert.Equal(3L, ((PdfInteger)parsed.Trailer[PdfNames.Size]).Value);
    }

    /// <summary>
    ///     Proves that the table format writes one classic section with a full-save trailer and reports the
    ///     offsets of the section and of every object.
    /// </summary>
    [Fact]
    public void DocumentWriter_Write_TableFormat_WritesClassicSection()
    {
        // Arrange: a minimal document with a source identifier
        var document = MinimalDocument();
        var permanent = Enumerable.Repeat((byte)0x42, 16).ToArray();
        document.Trailer[PdfNames.ID] = new PdfArray { new PdfString(permanent), new PdfString(permanent) };

        // Act: save it
        using var memory = new MemoryStream();
        var result = DocumentWriter.Write(memory, document.Input(), new PdfSaveOptions());
        var parsed = new ParsedPdf(memory.ToArray());

        // Assert: one classic section at the reported offset, the trailer keys, the kept identifier, and offsets
        var section = Assert.Single(parsed.Table.Sections);
        Assert.False(section.IsStream);
        Assert.Equal(result.CrossReferenceOffset, section.Offset);
        Assert.Equal([PdfNames.Size, PdfNames.Root, PdfNames.ID], parsed.Trailer.Keys);
        Assert.Equal(permanent, ((PdfString)((PdfArray)parsed.Trailer[PdfNames.ID])[0]).Bytes.ToArray());
        Assert.Equal(parsed.Table.Entries[2].Offset, result.ObjectOffsets[new PdfObjectId(2, 0)]);
        Assert.Equal(memory.Length, result.Length);
        Assert.True(result.HasNewRevision);
        Assert.Equal(0, result.StartOffset);
    }

    /// <summary>
    ///     Proves that the stream format writes a cross-reference stream numbered after the body objects.
    /// </summary>
    [Fact]
    public void DocumentWriter_Write_StreamFormat_WritesCrossReferenceStream()
    {
        // Arrange: a minimal document
        var document = MinimalDocument();

        // Act: save it with a cross-reference stream
        using var memory = new MemoryStream();
        var result = DocumentWriter.Write(memory, document.Input(), new PdfSaveOptions { CrossReferenceFormat = PdfCrossReferenceFormat.Stream });
        var parsed = new ParsedPdf(memory.ToArray());

        // Assert: a stream section as object 3, after the two body objects, and the catalog reads back
        Assert.True(Assert.Single(parsed.Table.Sections).IsStream);
        Assert.Equal(CrossReferenceEntry.InUse(result.CrossReferenceOffset, 0), parsed.Table.Entries[3]);
        Assert.Equal(4L, ((PdfInteger)parsed.Trailer[PdfNames.Size]).Value);
        Assert.Equal(PdfNames.Catalog, parsed.Catalog[PdfNames.Type]);
    }

    /// <summary>
    ///     Proves that object streams hold every non-stream object, at most 100 per stream, while streams and
    ///     objects containing tracked values are written directly.
    /// </summary>
    [Fact]
    public void DocumentWriter_Write_ObjectStreams_PacksNonStreamObjects()
    {
        // Arrange: a catalog whose array refers to 150 dictionaries, a content stream, and a tracked dictionary
        var document = MinimalDocument();
        var list = new PdfArray();
        for (var i = 0; i < 150; i++)
        {
            list.Add(document.Resolver.Add(100 + i, new PdfDictionary { { "Index", new PdfInteger(i) } }));
        }

        list.Add(document.Resolver.Add(300, new PdfStream([], "content"u8.ToArray())));
        var placeholder = new PdfString(new byte[4], PdfStringFormat.Hexadecimal);
        list.Add(document.Resolver.Add(301, new PdfDictionary { { "Contents", placeholder } }));
        document.Catalog["List"] = list;
        var options = new PdfSaveOptions { CrossReferenceFormat = PdfCrossReferenceFormat.Stream, UseObjectStreams = true, TrackedObjects = [placeholder] };

        // Act: save it and read every object back
        using var memory = new MemoryStream();
        var result = DocumentWriter.Write(memory, document.Input(), options);
        var parsed = new ParsedPdf(memory.ToArray());
        var entries = parsed.Table.Entries;

        // Assert: 152 packed objects in two object streams, the stream and tracked object direct, all readable
        var compressed = entries.Values.Where(entry => entry.Type == CrossReferenceEntryType.Compressed).ToList();
        Assert.Equal(152, compressed.Count);
        Assert.Equal(2, compressed.Select(entry => entry.StreamNumber).Distinct().Count());
        Assert.Equal(CrossReferenceEntryType.InUse, entries[result.ObjectIds[new PdfObjectId(300, 0)].Number].Type);
        Assert.Equal(CrossReferenceEntryType.InUse, entries[result.ObjectIds[new PdfObjectId(301, 0)].Number].Type);
        Assert.Single(result.GetPositions(placeholder));
        var last = parsed.Resolve(parsed.Catalog.Get<PdfArray>("List")![149]);
        Assert.Equal(149L, ((PdfDictionary)last).Get<PdfInteger>("Index")!.Value);
    }

    /// <summary>
    ///     Proves that an encrypted document is refused unless a decrypted copy is requested, and that the copy
    ///     has no encryption entry.
    /// </summary>
    [Fact]
    public void DocumentWriter_Write_EncryptedInput_RequiresRemoveEncryption()
    {
        // Arrange: an encrypted document whose trailer refers to an encryption dictionary
        var document = MinimalDocument();
        document.Trailer[PdfNames.Encrypt] = document.Resolver.Add(20, new PdfDictionary { { PdfNames.Filter, new PdfName("Standard") } });
        var input = document.Input() with { IsEncrypted = true };

        // Act: save with the opt-in
        using var refused = new MemoryStream();
        var exception = Record.Exception(() => DocumentWriter.Write(refused, input, new PdfSaveOptions()));
        var parsed = new ParsedPdf(Save(input, new PdfSaveOptions { RemoveEncryption = true }));

        // Assert: refused without writing anything; the copy has no encryption and no encryption dictionary
        Assert.IsType<PdfUnsupportedFeatureException>(exception);
        Assert.Equal(0, refused.Length);
        Assert.False(parsed.Trailer.ContainsKey(PdfNames.Encrypt));
        Assert.Equal([1, 2], parsed.ObjectNumbers());
    }

    /// <summary>
    ///     Proves that an information dictionary held directly in the trailer is written as an object of its own,
    ///     named by the new trailer, with its entries and the objects it refers to.
    /// </summary>
    /// <param name="format">The cross-reference format.</param>
    [Theory]
    [InlineData(PdfCrossReferenceFormat.Table)]
    [InlineData(PdfCrossReferenceFormat.Stream)]
    public void DocumentWriter_Write_DirectInfo_WritesInformationObject(PdfCrossReferenceFormat format)
    {
        // Arrange: a trailer holding the information directly, with a title and an author stored as an object
        var document = MinimalDocument();
        document.Resolver.Add(7, PdfString.FromText("Indirect Author"));
        var info = new PdfDictionary { { PdfNames.Title, PdfString.FromText("Direct") }, { PdfNames.Author, new PdfReference(7, 0) } };
        document.Trailer[PdfNames.Info] = info;

        // Act: save and read back
        var parsed = new ParsedPdf(Save(document.Input(), new PdfSaveOptions { CrossReferenceFormat = format }));

        // Assert: /Info is a reference to a new object 2, right after the catalog as for a referenced /Info, with
        // both entries; the trailer in memory is unchanged
        var reference = Assert.IsType<PdfReference>(parsed.Trailer[PdfNames.Info]);
        Assert.Equal(new PdfObjectId(2, 0), reference.Id);
        var written = Assert.IsType<PdfDictionary>(parsed.Resolve(reference));
        Assert.Equal("Direct", written.Get<PdfString>(PdfNames.Title)!.ToText());
        Assert.Equal("Indirect Author", Assert.IsType<PdfString>(parsed.Resolve(written[PdfNames.Author])).ToText());
        Assert.Same(info, document.Trailer[PdfNames.Info]);
    }

    /// <summary>
    ///     Proves that a full save writes streams without their crypt filters, for a decrypted copy of an encrypted
    ///     document and for an unencrypted document holding such streams (pages imported from an encrypted
    ///     document), while the data still decodes.
    /// </summary>
    /// <param name="encrypted">Whether the input is encrypted, and so saved as a decrypted copy.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DocumentWriter_Write_CryptFilteredStreams_RemovesCryptFilters(bool encrypted)
    {
        // Arrange: a document, encrypted or not, with a Flate stream whose first filter is a named crypt filter
        var document = MinimalDocument();
        var content = "0 0 m 10 10 l S"u8.ToArray();
        var cryptParameters = new PdfDictionary { { "Name", new PdfName("StdCF") } };
        var stream = new PdfStream(
            new PdfDictionary
            {
                { PdfNames.Filter, new PdfArray { new PdfName("Crypt"), PdfNames.FlateDecode } },
                { PdfNames.DecodeParms, new PdfArray { cryptParameters, PdfNull.Instance } },
            },
            TestEncoders.ZlibCompress(content));
        document.Catalog["Content"] = document.Resolver.Add(4, stream);
        var input = document.Input() with { IsEncrypted = encrypted };

        // Act: save it (a decrypted copy when encrypted) and read the stream back
        var parsed = new ParsedPdf(Save(input, new PdfSaveOptions { RemoveEncryption = encrypted }));
        var written = Assert.IsType<PdfStream>(parsed.Resolve(parsed.Catalog["Content"]));

        // Assert: only Flate remains, the parameters are gone, and the data decodes
        Assert.Equal([PdfNames.FlateDecode], Assert.IsType<PdfArray>(written.Dictionary[PdfNames.Filter]));
        Assert.False(written.Dictionary.ContainsKey(PdfNames.DecodeParms));
        Assert.Equal(content, written.GetDecodedData());
    }

    /// <summary>
    ///     Proves that a full save writes streams whose <c>/Filter</c> or <c>/DecodeParms</c> is an indirect
    ///     reference naming a crypt filter without it, and does not write the filter and parameter objects that
    ///     only those entries referred to, for a decrypted copy and for an unencrypted document.
    /// </summary>
    /// <param name="encrypted">Whether the input is encrypted, and so saved as a decrypted copy.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DocumentWriter_Write_IndirectCryptFilterEntries_OmitsCryptFiltersAndTheirObjects(bool encrypted)
    {
        // Arrange: a Flate stream whose indirect filter array starts with a named crypt filter and whose
        // indirect parameters belong to it, and a stream whose indirect filter is a lone crypt filter
        var document = MinimalDocument();
        var content = "0 0 m 10 10 l S"u8.ToArray();
        var flate = new PdfStream(
            new PdfDictionary
            {
                { PdfNames.Filter, document.Resolver.Add(5, new PdfArray { new PdfName("Crypt"), PdfNames.FlateDecode }) },
                { PdfNames.DecodeParms, document.Resolver.Add(6, new PdfArray { new PdfDictionary { { "Name", new PdfName("StdCF") } }, PdfNull.Instance }) },
            },
            TestEncoders.ZlibCompress(content));
        var plain = new PdfStream(
            new PdfDictionary { { PdfNames.Filter, document.Resolver.Add(8, new PdfName("Crypt")) } },
            content);
        document.Catalog["Content"] = document.Resolver.Add(4, flate);
        document.Catalog["Plain"] = document.Resolver.Add(7, plain);
        var input = document.Input() with { IsEncrypted = encrypted };

        // Act: save it (a decrypted copy when encrypted) without compression and read the streams back
        var bytes = Save(input, new PdfSaveOptions { RemoveEncryption = encrypted, CompressStreams = false });
        var text = Encoding.Latin1.GetString(bytes);
        var parsed = new ParsedPdf(bytes);
        var writtenFlate = Assert.IsType<PdfStream>(parsed.Resolve(parsed.Catalog["Content"]));
        var writtenPlain = Assert.IsType<PdfStream>(parsed.Resolve(parsed.Catalog["Plain"]));

        // Assert: the filters are inlined without the crypt filter, and the data decodes
        Assert.Equal([PdfNames.FlateDecode], Assert.IsType<PdfArray>(writtenFlate.Dictionary[PdfNames.Filter]));
        Assert.False(writtenFlate.Dictionary.ContainsKey(PdfNames.DecodeParms));
        Assert.Equal(content, writtenFlate.GetDecodedData());
        Assert.False(writtenPlain.Dictionary.ContainsKey(PdfNames.Filter));
        Assert.Equal(content, writtenPlain.GetDecodedData());

        // Assert: only the catalog, the page tree, and the two streams are written; no crypt filter is named
        Assert.Equal(4, ObjectHeaderPattern().Count(text));
        Assert.DoesNotContain("/Crypt", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/StdCF", text, StringComparison.Ordinal);

        // Assert: the document's objects are unchanged
        Assert.IsType<PdfReference>(flate.Dictionary[PdfNames.Filter]);
        Assert.IsType<PdfReference>(plain.Dictionary[PdfNames.Filter]);
    }

    /// <summary>
    ///     Proves that saving the same document twice gives identical bytes.
    /// </summary>
    /// <param name="format">The cross-reference format.</param>
    [Theory]
    [InlineData(PdfCrossReferenceFormat.Table)]
    [InlineData(PdfCrossReferenceFormat.Stream)]
    public void DocumentWriter_Write_SameInputTwice_ProducesIdenticalBytes(PdfCrossReferenceFormat format)
    {
        // Arrange: a document with a compressible content stream
        var document = MinimalDocument();
        document.Catalog["Content"] = document.Resolver.Add(4, new PdfStream([], Encoding.ASCII.GetBytes(new string('x', 500))));
        var options = new PdfSaveOptions { CrossReferenceFormat = format, UseObjectStreams = format == PdfCrossReferenceFormat.Stream };

        // Act: save twice
        var first = Save(document.Input(), options);
        var second = Save(document.Input(), options);

        // Assert: byte-identical output
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that a document without a catalog, an unreadable reachable object, and invalid options are
    ///     reported.
    /// </summary>
    [Fact]
    public void DocumentWriter_Write_InvalidInput_Throws()
    {
        // Arrange: no catalog reference, a catalog reference to a missing object, a failing resolver, bad options
        var noRoot = new FullSaveInput(new TestObjectResolver(), [], new Version(1, 7), false);
        var missingRoot = new FullSaveInput(new TestObjectResolver(), new PdfDictionary { { PdfNames.Root, new PdfReference(1, 0) } }, new Version(1, 7), false);
        var failing = MinimalDocument().Input() with { Resolver = new FailingResolver() };
        var badOptions = new PdfSaveOptions { UseObjectStreams = true };

        // Act / Assert: each is reported
        Assert.Throws<PdfFormatException>(() => Save(noRoot, new PdfSaveOptions()));
        Assert.Throws<PdfFormatException>(() => Save(missingRoot, new PdfSaveOptions()));
        Assert.Throws<PdfFormatException>(() => Save(failing, new PdfSaveOptions()));
        Assert.Throws<ArgumentException>(() => Save(MinimalDocument().Input(), badOptions));
    }

    /// <summary>
    ///     Saves a document to a new array.
    /// </summary>
    /// <param name="input">The document state.</param>
    /// <param name="options">The options.</param>
    /// <returns>The file bytes.</returns>
    private static byte[] Save(FullSaveInput input, PdfSaveOptions options)
    {
        using var memory = new MemoryStream();
        DocumentWriter.Write(memory, input, options);
        return memory.ToArray();
    }

    /// <summary>
    ///     Creates an empty page tree dictionary.
    /// </summary>
    /// <returns>The page tree root.</returns>
    private static PdfDictionary EmptyPages() =>
        new() { { PdfNames.Type, PdfNames.Pages }, { PdfNames.Kids, new PdfArray() }, { PdfNames.Count, new PdfInteger(0) } };

    /// <summary>
    ///     Creates a document with a catalog (object 1) and an empty page tree (object 2).
    /// </summary>
    /// <returns>The document.</returns>
    private static TestDocument MinimalDocument()
    {
        var resolver = new TestObjectResolver();
        var catalog = new PdfDictionary { { PdfNames.Type, PdfNames.Catalog }, { PdfNames.Pages, new PdfReference(2, 0) } };
        resolver.Add(1, catalog);
        resolver.Add(2, EmptyPages());
        return new TestDocument(resolver, catalog, new PdfDictionary { { PdfNames.Root, new PdfReference(1, 0) } });
    }

    /// <summary>
    ///     An in-memory document for the tests.
    /// </summary>
    /// <param name="Resolver">The objects.</param>
    /// <param name="Catalog">The catalog dictionary (object 1).</param>
    /// <param name="Trailer">The trailer.</param>
    private sealed record TestDocument(TestObjectResolver Resolver, PdfDictionary Catalog, PdfDictionary Trailer)
    {
        /// <summary>
        ///     Creates the full-save input of the document.
        /// </summary>
        /// <param name="version">The version; 1.7 when null.</param>
        /// <returns>The input.</returns>
        public FullSaveInput Input(Version? version = null) => new(Resolver, Trailer, version ?? new Version(1, 7), false);
    }

    /// <summary>
    ///     A resolver whose objects cannot be read, standing in for a damaged file.
    /// </summary>
    private sealed class FailingResolver : IPdfObjectResolver
    {
        /// <inheritdoc />
        public PdfObject GetObject(PdfObjectId id) => throw new PdfFormatException("The object cannot be read.");

        /// <inheritdoc />
        public PdfObject Resolve(PdfObject? value) => value is PdfReference reference ? GetObject(reference.Id) : value ?? PdfNull.Instance;
    }

    /// <summary>
    ///     Matches the header line of an indirect object of generation 0 in the text of a written file.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\d+ 0 obj\n")]
    private static partial Regex ObjectHeaderPattern();
}
