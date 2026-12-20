using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;
using DemaConsulting.PdfKit.Security;
using DemaConsulting.PdfKit.Writing;

namespace DemaConsulting.PdfKit.Core.Tests.Writing;

/// <summary>
///     Subsystem tests for the Writing subsystem.
/// </summary>
/// <remarks>
///     Each test assembles complete PDF files from the subsystem's units and reads them back with the Parsing
///     subsystem (<see cref="CrossReferenceReader"/>, <see cref="ObjectParser"/>, and
///     <see cref="ObjectStreamReader"/>), which serves as an independent read-back oracle. Nothing is mocked.
/// </remarks>
public class WritingSubsystemTests
{
    /// <summary>
    ///     String bytes that need every literal-string escape, plus raw NUL and high bytes.
    /// </summary>
    private static readonly byte[] LiteralBytes = [.. "(a)\\\r\n"u8, 0x00, 0xFF];

    /// <summary>
    ///     Proves that an object holding every object type is written so that reading it back gives equal values.
    /// </summary>
    [Fact]
    public void WritingSubsystem_SerializeObjects_EveryObjectType_ReadsBackEqual()
    {
        // Arrange: a dictionary holding one value of each type, including awkward names, strings, and reals
        var value = new PdfDictionary
        {
            { "Null", PdfNull.Instance },
            { "Bool", PdfBoolean.True },
            { "Int", new PdfInteger(-42) },
            { "Real", new PdfReal(0.0000001) },
            { "Big", new PdfReal(1e20) },
            { "Name", new PdfName("A B#/(x)Ü") },
            { "Literal", new PdfString(LiteralBytes) },
            { "Hex", new PdfString(new byte[] { 0, 1, 254, 255 }, PdfStringFormat.Hexadecimal) },
            { "Array", new PdfArray { new PdfInteger(1), new PdfArray(), new PdfDictionary() } },
            { "Ref", new PdfReference(2, 0) },
        };

        // Act: write a file holding the value as object 1 and a stream as object 2, then read both back
        var file = BuildFile(
            (serializer, entries) =>
            {
                entries.Add((1, CrossReferenceEntry.InUse(serializer.WriteIndirectObject(new PdfObjectId(1, 0), value), 0)));
                entries.Add((2, CrossReferenceEntry.InUse(serializer.WriteIndirectObject(new PdfObjectId(2, 0), new PdfStream([], "data"u8.ToArray())), 0)));
            });
        var objects = ReadAll(file);

        // Assert: the dictionary reads back equal, and the stream data and length are exact
        AssertEquivalent(value, objects[1]);
        var stream = Assert.IsType<PdfStream>(objects[2]);
        Assert.Equal("data"u8.ToArray(), stream.EncodedData.ToArray());
        Assert.Equal(4L, ((PdfInteger)stream.Dictionary[PdfNames.Length]).Value);
    }

    /// <summary>
    ///     Proves that objects packed into an object stream and located by a cross-reference stream read back.
    /// </summary>
    [Fact]
    public void WritingSubsystem_CrossReferenceStreams_ObjectStreamFile_ReadsBack()
    {
        // Arrange: a catalog and a page tree to pack, and a content stream to write directly
        var catalog = new PdfDictionary { { PdfNames.Type, PdfNames.Catalog }, { PdfNames.Pages, new PdfReference(2, 0) } };
        var pages = new PdfDictionary { { PdfNames.Type, PdfNames.Pages }, { PdfNames.Kids, new PdfArray() }, { PdfNames.Count, new PdfInteger(0) } };

        // Act: write the object stream (object 3) and a cross-reference stream (object 4)
        var file = BuildFile(
            (serializer, entries) =>
            {
                var packed = ObjectStreamWriter.Build(
                    [(1, ObjectSerializer.ToBytes(catalog, serializer.Settings)), (2, ObjectSerializer.ToBytes(pages, serializer.Settings))],
                    compress: true);
                entries.Add((3, CrossReferenceEntry.InUse(serializer.WriteIndirectObject(new PdfObjectId(3, 0), packed), 0)));
                entries.Add((1, CrossReferenceEntry.Compressed(3, 0)));
                entries.Add((2, CrossReferenceEntry.Compressed(3, 1)));
            },
            streamNumber: 4);
        var table = CrossReferenceReader.Read(file.Bytes);
        var stream = Assert.IsType<PdfStream>(Parse(file.Bytes, table.Entries[3]));
        var reader = new ObjectStreamReader(new PdfObjectId(3, 0), stream);

        // Assert: a stream section, compressed entries, and both objects read back through the object stream
        Assert.True(Assert.Single(table.Sections).IsStream);
        Assert.Equal(CrossReferenceEntry.Compressed(3, 1), table.Entries[2]);
        AssertEquivalent(catalog, reader.ReadObject(0, 1));
        AssertEquivalent(pages, reader.ReadObject(1, 2));
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
    }

    /// <summary>
    ///     Proves that compression on output stores unfiltered streams Flate-compressed, decoding to the original.
    /// </summary>
    [Fact]
    public void WritingSubsystem_StreamCompression_UnfilteredStream_ReadsBackCompressed()
    {
        // Arrange: repetitive page content in an unfiltered stream
        var content = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("BT (Writing) Tj ET\n", 100)));
        var stream = new PdfStream([], content);

        // Act: write it with compression on, then read it back
        var file = BuildFile(
            (serializer, entries) => entries.Add((1, CrossReferenceEntry.InUse(serializer.WriteIndirectObject(new PdfObjectId(1, 0), stream), 0))),
            settings: new SerializerSettings(true, null, [], null));
        var written = Assert.IsType<PdfStream>(ReadAll(file)[1]);

        // Assert: compressed in the file, original when decoded, and the in-memory stream unchanged
        Assert.Equal(PdfNames.FlateDecode, written.Dictionary[PdfNames.Filter]);
        Assert.True(written.EncodedData.Length < content.Length);
        Assert.Equal(content, written.GetDecodedData());
        Assert.Empty(stream.Dictionary);
    }

    /// <summary>
    ///     Proves that the file identifier keeps a source's permanent part and derives the changing part from
    ///     the written content.
    /// </summary>
    [Fact]
    public void WritingSubsystem_FileIdentifier_ContentDigest_ChangesWithContent()
    {
        // Arrange: two different contents and a source identifier
        var permanent = Enumerable.Repeat((byte)0x5A, 16).ToArray();
        PdfArray sourceId = [new PdfString(permanent), new PdfString(permanent)];

        // Act: write files with the first content twice, the second content once, and the source identifier once
        var first = BuildFile((s, e) => e.Add((1, CrossReferenceEntry.InUse(s.WriteIndirectObject(new(1, 0), new PdfInteger(1)), 0))));
        var again = BuildFile((s, e) => e.Add((1, CrossReferenceEntry.InUse(s.WriteIndirectObject(new(1, 0), new PdfInteger(1)), 0))));
        var other = BuildFile((s, e) => e.Add((1, CrossReferenceEntry.InUse(s.WriteIndirectObject(new(1, 0), new PdfInteger(2)), 0))));
        var kept = BuildFile((s, e) => e.Add((1, CrossReferenceEntry.InUse(s.WriteIndirectObject(new(1, 0), new PdfInteger(1)), 0))), existingId: sourceId);

        // Assert: deterministic for equal content, different for other content, and the permanent part kept
        Assert.Equal(Id(first, 1), Id(again, 1));
        Assert.NotEqual(Id(first, 1), Id(other, 1));
        Assert.Equal(Id(first, 0), Id(first, 1));
        Assert.Equal(permanent, Id(kept, 0));
        Assert.Equal(Id(first, 1), Id(kept, 1));
    }

    /// <summary>
    ///     Proves that the reported positions of tracked placeholders can be patched with bytes of equal length
    ///     and the file still reads back, with the patched values.
    /// </summary>
    [Fact]
    public void WritingSubsystem_Positions_PatchedPlaceholders_ReadBackPatchedValues()
    {
        // Arrange: a signature-like dictionary with a zero-filled contents string and a fixed-width byte range
        var contents = new PdfString(new byte[4], PdfStringFormat.Hexadecimal);
        var range = new PdfArray { new PdfInteger(0), new PdfInteger(1000000000) };
        var signature = new PdfDictionary { { PdfNames.Type, new PdfName("Sig") }, { "Contents", contents }, { "ByteRange", range } };
        var settings = new SerializerSettings(false, null, [contents, range], null);

        // Act: write the file, then patch both placeholders in place with values of the same length
        var file = BuildFile(
            (serializer, entries) => entries.Add((1, CrossReferenceEntry.InUse(serializer.WriteIndirectObject(new PdfObjectId(1, 0), signature), 0))),
            settings: settings);
        var bytes = file.Bytes;
        var contentsRange = Assert.Single(file.Serializer.Positions[contents]);
        var rangeRange = Assert.Single(file.Serializer.Positions[range]);
        Encoding.ASCII.GetBytes("<CAFEBABE>").CopyTo(bytes, contentsRange.Offset);
        Encoding.ASCII.GetBytes("[1 1234567890]").CopyTo(bytes, rangeRange.Offset);
        var patched = Assert.IsType<PdfDictionary>(ReadAll(file)[1]);

        // Assert: the ranges held the placeholders, and the patched file reads back with the new values
        Assert.Equal(10, contentsRange.Length);
        Assert.Equal(14, rangeRange.Length);
        Assert.Equal(new byte[] { 0xCA, 0xFE, 0xBA, 0xBE }, patched.Get<PdfString>("Contents")!.Bytes.ToArray());
        Assert.Equal(1234567890L, patched.Get<PdfArray>("ByteRange")!.Get<PdfInteger>(1)!.Value);
    }

    /// <summary>
    ///     Gets one part of the file identifier of a written file.
    /// </summary>
    /// <param name="file">The written file.</param>
    /// <param name="index">0 for the permanent part, 1 for the changing part.</param>
    /// <returns>The bytes of the part.</returns>
    private static byte[] Id(WrittenFile file, int index) =>
        ((PdfString)((PdfArray)CrossReferenceReader.Read(file.Bytes).Trailer[PdfNames.ID])[index]).Bytes.ToArray();

    /// <summary>
    ///     Writes a complete single-revision file: header, body, cross-reference section, trailer, and end.
    /// </summary>
    /// <param name="writeBody">Writes the body objects and adds their entries.</param>
    /// <param name="settings">The serializer settings; plain when null.</param>
    /// <param name="existingId">The source file identifier, or null.</param>
    /// <param name="streamNumber">The number of a cross-reference stream, or null for a classic table.</param>
    /// <returns>The bytes and the serializer used.</returns>
    private static WrittenFile BuildFile(
        Action<ObjectSerializer, List<(int Number, CrossReferenceEntry Entry)>> writeBody,
        SerializerSettings? settings = null,
        PdfArray? existingId = null,
        int? streamNumber = null)
    {
        using var memory = new MemoryStream();
        ObjectSerializer serializer;
        using (var output = new PdfOutput(memory))
        {
            // Header and body, hashed for the file identifier
            serializer = new ObjectSerializer(output, settings ?? SerializerSettings.Plain);
            output.StartHash();
            output.WriteAscii("%PDF-1.7\n");
            var entries = new List<(int Number, CrossReferenceEntry Entry)>();
            writeBody(serializer, entries);
            var size = Math.Max(entries.Max(item => item.Number), streamNumber ?? 0) + 1;
            var trailer = TrailerBuilder.BuildFull(new PdfReference(1, 0), null, size, existingId, output.GetHash());

            // The cross-reference section of the requested kind, and the end of the revision
            var offset = streamNumber is { } number
                ? CrossReferenceWriter.WriteStream(serializer, number, entries, trailer, 0, compress: true, includeFreeListHead: true)
                : CrossReferenceWriter.WriteTable(serializer, entries, trailer, includeFreeListHead: true);
            CrossReferenceWriter.WriteEnd(output, offset);
            output.Flush();
        }

        return new WrittenFile(memory.ToArray(), serializer);
    }

    /// <summary>
    ///     Reads every in-use object of a written file with the Parsing subsystem.
    /// </summary>
    /// <param name="file">The written file.</param>
    /// <returns>The objects by number.</returns>
    private static Dictionary<int, PdfObject> ReadAll(WrittenFile file)
    {
        var table = CrossReferenceReader.Read(file.Bytes);
        return table.Entries
            .Where(entry => entry.Value.Type == CrossReferenceEntryType.InUse)
            .ToDictionary(entry => entry.Key, entry => Parse(file.Bytes, entry.Value));
    }

    /// <summary>
    ///     Parses the indirect object at an entry's offset.
    /// </summary>
    /// <param name="bytes">The file bytes.</param>
    /// <param name="entry">The in-use entry.</param>
    /// <returns>The object's value.</returns>
    private static PdfObject Parse(byte[] bytes, CrossReferenceEntry entry) =>
        new ObjectParser(new Lexer(bytes, (int)entry.Offset)).ParseIndirectObject().Value;

    /// <summary>
    ///     Asserts that two objects have the same type and value, recursively.
    /// </summary>
    /// <param name="expected">The expected object.</param>
    /// <param name="actual">The actual object.</param>
    private static void AssertEquivalent(PdfObject expected, PdfObject actual)
    {
        Assert.Equal(expected.GetType(), actual.GetType());
        switch (expected)
        {
            case PdfArray array:
                var actualArray = (PdfArray)actual;
                Assert.Equal(array.Count, actualArray.Count);
                for (var i = 0; i < array.Count; i++)
                {
                    AssertEquivalent(array[i], actualArray[i]);
                }

                break;
            case PdfDictionary dictionary:
                var actualDictionary = (PdfDictionary)actual;
                Assert.Equal(dictionary.Keys, actualDictionary.Keys);
                foreach (var (key, value) in dictionary)
                {
                    AssertEquivalent(value, actualDictionary[key]);
                }

                break;
            case PdfString text:
                Assert.Equal(text.Bytes.ToArray(), ((PdfString)actual).Bytes.ToArray());
                Assert.Equal(text.Format, ((PdfString)actual).Format);
                break;
            case PdfReal real:
                Assert.Equal(real.Value, ((PdfReal)actual).Value);
                break;
            default:
                Assert.Equal(expected.ToString(), actual.ToString());
                break;
        }
    }

    /// <summary>
    ///     A written test file and the serializer that wrote it.
    /// </summary>
    /// <param name="Bytes">The file bytes.</param>
    /// <param name="Serializer">The serializer, for its recorded positions.</param>
    private sealed record WrittenFile(byte[] Bytes, ObjectSerializer Serializer);

    /// <summary>
    ///     Proves that a full save of a document with a page, content, and information reads back with the same
    ///     page tree, content, and information in every output format.
    /// </summary>
    /// <param name="format">The cross-reference format.</param>
    /// <param name="objectStreams">Whether object streams are used.</param>
    /// <param name="compress">Whether streams are compressed.</param>
    [Theory]
    [InlineData(PdfCrossReferenceFormat.Table, false, true)]
    [InlineData(PdfCrossReferenceFormat.Table, false, false)]
    [InlineData(PdfCrossReferenceFormat.Stream, false, true)]
    [InlineData(PdfCrossReferenceFormat.Stream, true, true)]
    [InlineData(PdfCrossReferenceFormat.Stream, true, false)]
    public void WritingSubsystem_FullSave_Document_ReadsBackSamePagesAndContent(PdfCrossReferenceFormat format, bool objectStreams, bool compress)
    {
        // Arrange: a one-page document with content and a title
        var content = "BT /F1 24 Tf 72 700 Td (Full save) Tj ET\n"u8.ToArray();
        var resolver = new TestObjectResolver();
        resolver.Add(1, new PdfDictionary { { PdfNames.Type, PdfNames.Catalog }, { PdfNames.Pages, new PdfReference(2, 0) } });
        resolver.Add(2, new PdfDictionary { { PdfNames.Type, PdfNames.Pages }, { PdfNames.Kids, new PdfArray { new PdfReference(3, 0) } }, { PdfNames.Count, new PdfInteger(1) } });
        resolver.Add(3, new PdfDictionary
        {
            { PdfNames.Type, PdfNames.Page }, { PdfNames.Parent, new PdfReference(2, 0) },
            { PdfNames.MediaBox, new PdfArray { new PdfInteger(0), new PdfInteger(0), new PdfInteger(612), new PdfInteger(792) } },
            { PdfNames.Contents, new PdfReference(4, 0) },
        });
        resolver.Add(4, new PdfStream([], content));
        resolver.Add(5, new PdfDictionary { { PdfNames.Title, PdfString.FromText("Writing") } });
        var trailer = new PdfDictionary { { PdfNames.Root, new PdfReference(1, 0) }, { PdfNames.Info, new PdfReference(5, 0) } };
        var options = new PdfSaveOptions { CrossReferenceFormat = format, UseObjectStreams = objectStreams, CompressStreams = compress };

        // Act: save and read back through the Parsing subsystem
        using var memory = new MemoryStream();
        DocumentWriter.Write(memory, new FullSaveInput(resolver, trailer, new Version(1, 7), false), options);
        var parsed = new ParsedPdf(memory.ToArray());

        // Assert: the page tree, the page box, the decoded content, and the title
        var pages = parsed.Catalog.Get<PdfDictionary>(PdfNames.Pages, parsed)!;
        var page = pages.Get<PdfArray>(PdfNames.Kids)!.Get<PdfDictionary>(0, parsed)!;
        Assert.Equal(1L, pages.Get<PdfInteger>(PdfNames.Count)!.Value);
        Assert.Equal(612L, page.Get<PdfArray>(PdfNames.MediaBox)!.Get<PdfInteger>(2)!.Value);
        Assert.Equal(content, page.Get<PdfStream>(PdfNames.Contents, parsed)!.GetDecodedData(parsed));
        Assert.Equal("Writing", parsed.Trailer.Get<PdfDictionary>(PdfNames.Info, parsed)!.Get<PdfString>(PdfNames.Title)!.ToText());
        Assert.Equal(format == PdfCrossReferenceFormat.Stream, parsed.Table.Sections[0].IsStream);
    }

    /// <summary>
    ///     Proves that a full save writes only reachable objects, numbered densely, and turns references to
    ///     objects it does not write into null.
    /// </summary>
    [Fact]
    public void WritingSubsystem_Renumber_SparseAndUnreachable_WritesDenseReachableObjects()
    {
        // Arrange: a catalog at 500 with a page tree at 90000, an orphan at 3, and a reference to a missing object
        var resolver = new TestObjectResolver();
        resolver.Add(500, new PdfDictionary { { PdfNames.Type, PdfNames.Catalog }, { PdfNames.Pages, new PdfReference(90000, 0) }, { "Gone", new PdfReference(77, 0) } });
        resolver.Add(90000, new PdfDictionary { { PdfNames.Type, PdfNames.Pages }, { PdfNames.Kids, new PdfArray() }, { PdfNames.Count, new PdfInteger(0) } });
        resolver.Add(3, new PdfDictionary { { "Orphan", PdfBoolean.True } });
        var trailer = new PdfDictionary { { PdfNames.Root, new PdfReference(500, 0) } };

        // Act: save and read back
        using var memory = new MemoryStream();
        var result = DocumentWriter.Write(memory, new FullSaveInput(resolver, trailer, new Version(1, 7), false), new PdfSaveOptions());
        var parsed = new ParsedPdf(memory.ToArray());

        // Assert: objects 1 and 2 only, the catalog first, and null for the missing target
        Assert.Equal([1, 2], parsed.ObjectNumbers());
        Assert.Equal(new PdfObjectId(1, 0), result.ObjectIds[new PdfObjectId(500, 0)]);
        Assert.False(result.ObjectIds.ContainsKey(new PdfObjectId(3, 0)));
        Assert.Same(PdfNull.Instance, parsed.Catalog["Gone"]);
    }

    /// <summary>
    ///     Proves that an incremental update keeps the original bytes and appends a revision that reads back with
    ///     the changes.
    /// </summary>
    [Fact]
    public void WritingSubsystem_IncrementalSave_ClassicFixture_AppendsRevision()
    {
        // Arrange: the classic fixture with a changed page and a new information dictionary
        var original = FixtureLoader.Load("classic-xref-single-page.pdf");
        var source = new ParsedPdf(original);
        var page = (PdfDictionary)source.GetObject(new PdfObjectId(3, 0));
        page[PdfNames.Rotate] = new PdfInteger(90);
        var trailer = source.Trailer;
        trailer[PdfNames.Info] = new PdfReference(4, 0);
        var info = new PdfDictionary { { PdfNames.Title, PdfString.FromText("Updated") } };
        var input = new IncrementalSaveInput(
            original,
            source.Table.Sections[^1].Offset,
            false,
            0,
            trailer,
            4,
            [new(new PdfObjectId(3, 0), page), new(new PdfObjectId(4, 0), info)],
            source);

        // Act: write the update and read it back
        using var memory = new MemoryStream();
        var result = IncrementalWriter.Write(memory, input, new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        var updated = new ParsedPdf(memory.ToArray());

        // Assert: the original prefix, a second revision at the reported offset, and the changes
        Assert.Equal(original, memory.ToArray()[..original.Length]);
        Assert.Equal(2, updated.Table.Sections.Count);
        Assert.Equal(result.CrossReferenceOffset, updated.Table.Sections[1].Offset);
        Assert.Equal(90L, ((PdfDictionary)updated.GetObject(new PdfObjectId(3, 0))).Get<PdfInteger>(PdfNames.Rotate)!.Value);
        Assert.Equal("Updated", updated.Trailer.Get<PdfDictionary>(PdfNames.Info, updated)!.Get<PdfString>(PdfNames.Title)!.ToText());
    }

    /// <summary>
    ///     Proves that encrypted documents are refused by both save operations unless a decrypted full copy is
    ///     requested.
    /// </summary>
    [Fact]
    public void WritingSubsystem_Encryption_EncryptedDocument_RefusedUnlessDecryptedCopy()
    {
        // Arrange: an encrypted document state for each operation
        var resolver = new TestObjectResolver();
        resolver.Add(1, new PdfDictionary { { PdfNames.Type, PdfNames.Catalog } });
        var trailer = new PdfDictionary { { PdfNames.Root, new PdfReference(1, 0) }, { PdfNames.Encrypt, new PdfReference(2, 0) } };
        var full = new FullSaveInput(resolver, trailer, new Version(1, 7), true);
        var incremental = new IncrementalSaveInput(FixtureLoader.Load("classic-xref-single-page.pdf"), 186, false, 0, trailer, 4, [new(new PdfObjectId(1, 0), PdfNull.Instance)], resolver);

        // Act: attempt each save, then the decrypted copy
        using var memory = new MemoryStream();
        var fullError = Record.Exception(() => DocumentWriter.Write(memory, full, new PdfSaveOptions()));
        var incrementalError = Record.Exception(() => IncrementalWriter.Write(memory, incremental, new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));
        var refusedLength = memory.Length;
        DocumentWriter.Write(memory, full, new PdfSaveOptions { RemoveEncryption = true });

        // Assert: both refused without output; the copy has no encryption entry
        Assert.IsType<PdfUnsupportedFeatureException>(fullError);
        Assert.IsType<PdfUnsupportedFeatureException>(incrementalError);
        Assert.Equal(0, refusedLength);
        Assert.False(new ParsedPdf(memory.ToArray()).Trailer.ContainsKey(PdfNames.Encrypt));
    }

    /// <summary>
    ///     Proves that a full save with encryption writes an encryption dictionary and encrypted strings and streams
    ///     (also inside encrypted object streams) that the Security subsystem decrypts to the original values.
    /// </summary>
    [Fact]
    public void WritingSubsystem_Encryption_EncryptedSave_DecryptsWithSecurityHandler()
    {
        // Arrange: a catalog with a string and a Flate-less stream, in a document state saved with object streams
        var content = "BT /F1 12 Tf (Hello) Tj ET"u8.ToArray();
        var resolver = new TestObjectResolver();
        var stream = resolver.Add(3, new PdfStream(new PdfDictionary(), content));
        resolver.Add(1, new PdfDictionary { { PdfNames.Type, PdfNames.Catalog }, { "Note", PdfString.FromText("secret note") }, { "Content", stream } });
        var trailer = new PdfDictionary { { PdfNames.Root, new PdfReference(1, 0) } };
        var input = new FullSaveInput(resolver, trailer, new Version(1, 7), false);
        var options = new PdfSaveOptions
        {
            CrossReferenceFormat = PdfCrossReferenceFormat.Stream,
            UseObjectStreams = true,
            CompressStreams = false,
            Encryption = PdfEncryptionOptions.Aes256("user", "owner"),
        };

        // Act: write it, read the file with the Parsing subsystem, and authenticate with the Security subsystem
        using var memory = new MemoryStream();
        DocumentWriter.Write(memory, input, options);
        var parsed = new ParsedPdf(memory.ToArray());
        var encryptReference = Assert.IsType<PdfReference>(parsed.Trailer[PdfNames.Encrypt]);
        var encryptDictionary = Assert.IsType<PdfDictionary>(parsed.GetObject(encryptReference.Id));
        var handler = StandardSecurityHandler.Create(encryptDictionary, ((PdfString)((PdfArray)parsed.Trailer[PdfNames.ID])[0]).Bytes.Span, "user", parsed, encryptReference.Id);

        // Assert: the catalog is packed in an object stream, which is the encrypted object; decrypting that stream
        // gives the catalog with its string in the clear (the strings of packed objects are not encrypted one by one)
        var entry = parsed.Table.Entries[1];
        Assert.Equal(CrossReferenceEntryType.Compressed, entry.Type);
        var containerId = new PdfObjectId(entry.StreamNumber, 0);
        var container = Assert.IsType<PdfStream>(parsed.GetObject(containerId));
        var plainContainer = new PdfStream(container.Dictionary, handler.DecryptStreamData(containerId, container.Dictionary, container.EncodedData));
        var catalog = Assert.IsType<PdfDictionary>(new ObjectStreamReader(containerId, plainContainer, parsed).ReadObject(entry.StreamIndex, 1));
        Assert.Equal("secret note", ((PdfString)catalog["Note"]).ToText());

        // Assert: the content stream is encrypted in the file and decrypts to the original; nothing secret is in the clear
        var contentId = Assert.IsType<PdfReference>(catalog["Content"]).Id;
        var contentStream = Assert.IsType<PdfStream>(parsed.GetObject(contentId));
        Assert.NotEqual(content, contentStream.EncodedData.ToArray());
        Assert.Equal(content, handler.DecryptStreamData(contentId, contentStream.Dictionary, contentStream.EncodedData).ToArray());
        Assert.DoesNotContain("secret note", Encoding.Latin1.GetString(memory.ToArray()), StringComparison.Ordinal); Assert.False(handler.IsOwnerAuthenticated);
    }

    /// <summary>
    ///     Proves that a decrypted copy names no crypt filter in its streams, which still decode to their content.
    /// </summary>
    [Fact]
    public void WritingSubsystem_Encryption_DecryptedCopy_WritesStreamsWithoutCryptFilters()
    {
        // Arrange: an encrypted document state whose content streams name crypt filters, alone and before Flate
        var content = "BT /F1 12 Tf (Hello) Tj ET"u8.ToArray();
        var resolver = new TestObjectResolver();
        var single = resolver.Add(3, new PdfStream(
            new PdfDictionary { { PdfNames.Filter, new PdfName("Crypt") }, { PdfNames.DecodeParms, new PdfDictionary { { "Name", new PdfName("StdCF") } } } },
            content));
        var chained = resolver.Add(4, new PdfStream(
            new PdfDictionary { { PdfNames.Filter, new PdfArray { new PdfName("Crypt"), PdfNames.FlateDecode } } },
            TestEncoders.ZlibCompress(content)));
        resolver.Add(1, new PdfDictionary { { PdfNames.Type, PdfNames.Catalog }, { "Streams", new PdfArray { single, chained } } });
        var trailer = new PdfDictionary { { PdfNames.Root, new PdfReference(1, 0) }, { PdfNames.Encrypt, new PdfReference(2, 0) } };
        var input = new FullSaveInput(resolver, trailer, new Version(1, 7), true);

        // Act: write the decrypted copy and read the streams back
        using var memory = new MemoryStream();
        DocumentWriter.Write(memory, input, new PdfSaveOptions { RemoveEncryption = true });
        var parsed = new ParsedPdf(memory.ToArray());
        var streams = parsed.Catalog.Get<PdfArray>("Streams")!.Select(value => Assert.IsType<PdfStream>(parsed.Resolve(value))).ToList();

        // Assert: no crypt filter or its parameters remain, and both streams decode to the content
        Assert.All(streams, stream => Assert.DoesNotContain(new PdfName("Crypt"), stream.Dictionary.Get(PdfNames.Filter) as PdfArray ?? []));
        Assert.All(streams, stream => Assert.NotEqual(new PdfName("Crypt"), stream.Dictionary.Get(PdfNames.Filter)));
        Assert.All(streams, stream => Assert.False(stream.Dictionary.ContainsKey(PdfNames.DecodeParms)));
        Assert.All(streams, stream => Assert.Equal(content, stream.GetDecodedData()));
    }

    /// <summary>
    ///     Proves that neither a full save nor an incremental update of an unencrypted document writes a crypt
    ///     filter, as for pages imported from an encrypted document, and that the streams still decode.
    /// </summary>
    [Fact]
    public void WritingSubsystem_NoCryptFilters_FullAndIncrementalSaves_WriteStreamsWithoutCryptFilters()
    {
        // Arrange: crypt-filtered streams, alone with parameters and before Flate with aligned parameters
        var content = "BT /F1 12 Tf (Hello) Tj ET"u8.ToArray();
        PdfStream Alone() => new(
            new PdfDictionary { { PdfNames.Filter, new PdfName("Crypt") }, { PdfNames.DecodeParms, new PdfDictionary { { "Name", new PdfName("StdCF") } } } },
            content);
        PdfStream Chained() => new(
            new PdfDictionary
            {
                { PdfNames.Filter, new PdfArray { new PdfName("Crypt"), PdfNames.FlateDecode } },
                { PdfNames.DecodeParms, new PdfArray { new PdfDictionary { { "Name", new PdfName("StdCF") } }, PdfNull.Instance } },
            },
            TestEncoders.ZlibCompress(content));

        // Arrange: an unencrypted full save state holding both streams
        var resolver = new TestObjectResolver();
        var single = resolver.Add(3, Alone());
        var chained = resolver.Add(4, Chained());
        resolver.Add(1, new PdfDictionary { { PdfNames.Type, PdfNames.Catalog }, { "Streams", new PdfArray { single, chained } } });
        var full = new FullSaveInput(resolver, new PdfDictionary { { PdfNames.Root, new PdfReference(1, 0) } }, new Version(1, 7), false);

        // Arrange: an incremental update of the classic fixture whose catalog gains both streams as new objects
        var original = FixtureLoader.Load("classic-xref-single-page.pdf");
        var catalog = new PdfDictionary
        {
            { PdfNames.Type, PdfNames.Catalog },
            { PdfNames.Pages, new PdfReference(2, 0) },
            { "Streams", new PdfArray { new PdfReference(4, 0), new PdfReference(5, 0) } },
        };
        var incremental = new IncrementalSaveInput(
            original,
            186,
            false,
            0,
            new PdfDictionary { { PdfNames.Size, new PdfInteger(4) }, { PdfNames.Root, new PdfReference(1, 0) } },
            4,
            [new(new PdfObjectId(1, 0), catalog), new(new PdfObjectId(4, 0), Alone()), new(new PdfObjectId(5, 0), Chained())],
            new ParsedPdf(original));

        // Act: write the full save and the incremental update
        using var fullMemory = new MemoryStream();
        DocumentWriter.Write(fullMemory, full, new PdfSaveOptions());
        using var incrementalMemory = new MemoryStream();
        IncrementalWriter.Write(incrementalMemory, incremental, new PdfSaveOptions { Mode = PdfSaveMode.Incremental });

        // Assert: neither file names a crypt filter, and every stream decodes to the content without parameters
        foreach (var bytes in new[] { fullMemory.ToArray(), incrementalMemory.ToArray() })
        {
            Assert.DoesNotContain("/Crypt", Encoding.Latin1.GetString(bytes), StringComparison.Ordinal);
            var parsed = new ParsedPdf(bytes);
            var streams = parsed.Catalog.Get<PdfArray>("Streams")!.Select(value => Assert.IsType<PdfStream>(parsed.Resolve(value))).ToList();
            Assert.Equal(2, streams.Count);
            Assert.All(streams, stream => Assert.False(stream.Dictionary.ContainsKey(PdfNames.DecodeParms)));
            Assert.All(streams, stream => Assert.Equal(content, stream.GetDecodedData()));
        }
    }

    /// <summary>
    ///     Proves that neither a full save nor an incremental update writes a crypt filter named through an
    ///     indirect <c>/Filter</c> or <c>/DecodeParms</c>, that the full save leaves out the filter objects only
    ///     those entries referred to, and that the streams still decode.
    /// </summary>
    [Fact]
    public void WritingSubsystem_NoCryptFilters_IndirectFilterEntries_WriteStreamsWithoutCryptFilters()
    {
        // Arrange: crypt-filtered streams whose filter entries are indirect references: a lone crypt filter with
        // indirect parameters, and a crypt filter before Flate with indirect aligned parameters
        var content = "BT /F1 12 Tf (Hello) Tj ET"u8.ToArray();
        static void AddFilterObjects(TestObjectResolver table, int first)
        {
            table.Add(first, new PdfName("Crypt"));
            table.Add(first + 1, new PdfDictionary { { "Name", new PdfName("StdCF") } });
            table.Add(first + 2, new PdfArray { new PdfName("Crypt"), PdfNames.FlateDecode });
            table.Add(first + 3, new PdfArray { new PdfDictionary { { "Name", new PdfName("StdCF") } }, PdfNull.Instance });
        }

        PdfStream Alone(int first) => new(
            new PdfDictionary { { PdfNames.Filter, new PdfReference(first, 0) }, { PdfNames.DecodeParms, new PdfReference(first + 1, 0) } },
            content);
        PdfStream Chained(int first) => new(
            new PdfDictionary { { PdfNames.Filter, new PdfReference(first + 2, 0) }, { PdfNames.DecodeParms, new PdfReference(first + 3, 0) } },
            TestEncoders.ZlibCompress(content));

        // Arrange: an unencrypted full save state holding both streams and their filter objects (5 to 8)
        var resolver = new TestObjectResolver();
        AddFilterObjects(resolver, 5);
        var single = resolver.Add(3, Alone(5));
        var chained = resolver.Add(4, Chained(5));
        resolver.Add(1, new PdfDictionary { { PdfNames.Type, PdfNames.Catalog }, { "Streams", new PdfArray { single, chained } } });
        var full = new FullSaveInput(resolver, new PdfDictionary { { PdfNames.Root, new PdfReference(1, 0) } }, new Version(1, 7), false);

        // Arrange: an incremental update of the classic fixture whose catalog gains both streams as new objects,
        // with their filter objects (6 to 9) resolvable but not among the changes
        var original = FixtureLoader.Load("classic-xref-single-page.pdf");
        var overlay = new TestObjectResolver();
        AddFilterObjects(overlay, 6);
        var catalog = new PdfDictionary
        {
            { PdfNames.Type, PdfNames.Catalog },
            { PdfNames.Pages, new PdfReference(2, 0) },
            { "Streams", new PdfArray { new PdfReference(4, 0), new PdfReference(5, 0) } },
        };
        var incremental = new IncrementalSaveInput(
            original,
            186,
            false,
            0,
            new PdfDictionary { { PdfNames.Size, new PdfInteger(4) }, { PdfNames.Root, new PdfReference(1, 0) } },
            4,
            [new(new PdfObjectId(1, 0), catalog), new(new PdfObjectId(4, 0), Alone(6)), new(new PdfObjectId(5, 0), Chained(6))],
            overlay);

        // Act: write the full save and the incremental update
        using var fullMemory = new MemoryStream();
        DocumentWriter.Write(fullMemory, full, new PdfSaveOptions());
        using var incrementalMemory = new MemoryStream();
        IncrementalWriter.Write(incrementalMemory, incremental, new PdfSaveOptions { Mode = PdfSaveMode.Incremental });

        // Assert: neither file names a crypt filter, and every stream decodes to the content without parameters
        foreach (var bytes in new[] { fullMemory.ToArray(), incrementalMemory.ToArray() })
        {
            var text = Encoding.Latin1.GetString(bytes);
            Assert.DoesNotContain("/Crypt", text, StringComparison.Ordinal);
            Assert.DoesNotContain("/StdCF", text, StringComparison.Ordinal);
            var parsed = new ParsedPdf(bytes);
            var streams = parsed.Catalog.Get<PdfArray>("Streams")!.Select(value => Assert.IsType<PdfStream>(parsed.Resolve(value))).ToList();
            Assert.Equal(2, streams.Count);
            Assert.All(streams, stream => Assert.False(stream.Dictionary.ContainsKey(PdfNames.DecodeParms)));
            Assert.All(streams, stream => Assert.Equal(content, stream.GetDecodedData()));
        }

        // Assert: the full save writes only the catalog and the two streams
        Assert.Equal(3, new ParsedPdf(fullMemory.ToArray()).ObjectCount);
    }

    /// <summary>
    ///     Proves that a full save keeps document information held directly in the trailer, as an object the new
    ///     trailer names.
    /// </summary>
    [Fact]
    public void WritingSubsystem_FullSave_DirectInfo_KeepsDocumentInformation()
    {
        // Arrange: a document state whose trailer holds the information directly
        var resolver = new TestObjectResolver();
        resolver.Add(1, new PdfDictionary { { PdfNames.Type, PdfNames.Catalog } });
        var trailer = new PdfDictionary
        {
            { PdfNames.Root, new PdfReference(1, 0) },
            { PdfNames.Info, new PdfDictionary { { PdfNames.Title, PdfString.FromText("Direct") }, { PdfNames.Author, PdfString.FromText("Me") } } },
        };
        var input = new FullSaveInput(resolver, trailer, new Version(1, 7), false);

        // Act: save and read back
        using var memory = new MemoryStream();
        DocumentWriter.Write(memory, input, new PdfSaveOptions());
        var parsed = new ParsedPdf(memory.ToArray());

        // Assert: /Info is a reference to an object holding both entries
        Assert.IsType<PdfReference>(parsed.Trailer[PdfNames.Info]);
        var info = parsed.Trailer.Get<PdfDictionary>(PdfNames.Info, parsed)!;
        Assert.Equal("Direct", info.Get<PdfString>(PdfNames.Title)!.ToText());
        Assert.Equal("Me", info.Get<PdfString>(PdfNames.Author)!.ToText());
    }

    /// <summary>
    ///     Proves that invalid save options are refused before anything is written.
    /// </summary>
    [Fact]
    public void WritingSubsystem_Options_InvalidCombination_RefusedBeforeWriting()
    {
        // Arrange: object streams with a classic table
        var resolver = new TestObjectResolver();
        resolver.Add(1, new PdfDictionary { { PdfNames.Type, PdfNames.Catalog } });
        var input = new FullSaveInput(resolver, new PdfDictionary { { PdfNames.Root, new PdfReference(1, 0) } }, new Version(1, 7), false);

        // Act: attempt the save
        using var memory = new MemoryStream();
        var error = Record.Exception(() => DocumentWriter.Write(memory, input, new PdfSaveOptions { UseObjectStreams = true }));

        // Assert: refused with nothing written
        Assert.IsType<ArgumentException>(error);
        Assert.Equal(0, memory.Length);
    }
}
