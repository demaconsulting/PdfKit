using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;
using DemaConsulting.PdfKit.Writing;

namespace DemaConsulting.PdfKit.Core.Tests.Writing;

/// <summary>
///     Unit tests for the IncrementalWriter unit (incremental update).
/// </summary>
/// <remarks>
///     Originals are the hand-authored fixtures. Their section offsets and objects, and the updated files, are
///     read with <see cref="ParsedPdf"/>, which uses the Parsing subsystem as an independent read-back oracle. The
///     other Writing units are the writer's documented dependencies and are used as they are.
/// </remarks>
public class IncrementalWriterTests
{
    /// <summary>
    ///     Proves that an update of a classic file keeps the original bytes, appends the changed and new objects,
    ///     and adds a classic section that points at the previous one.
    /// </summary>
    [Fact]
    public void IncrementalWriter_Write_ClassicOriginal_PreservesPrefixAndAppendsTable()
    {
        // Arrange: the classic fixture with its page changed and a new object added
        var original = FixtureLoader.Load("classic-xref-single-page.pdf");
        var source = new ParsedPdf(original);
        var page = (PdfDictionary)source.GetObject(new PdfObjectId(3, 0));
        page[PdfNames.Rotate] = new PdfInteger(90);
        page["Extra"] = new PdfReference(4, 0);
        var input = Input(source, (3, page), (4, new PdfString("new"u8.ToArray())));

        // Act: write the update
        var (bytes, result) = Update(input);
        var updated = new ParsedPdf(bytes);

        // Assert: the exact prefix, two classic sections linked by /Prev, and the changes read back
        Assert.Equal(original, bytes[..original.Length]);
        Assert.Equal(2, updated.Table.Sections.Count);
        Assert.False(updated.Table.Sections[1].IsStream);
        Assert.Equal(source.Table.Sections[0].Offset, updated.Table.Sections[1].PreviousOffset);
        Assert.Equal(result.CrossReferenceOffset, updated.Table.Sections[1].Offset);
        Assert.Equal(90L, ((PdfDictionary)updated.GetObject(new PdfObjectId(3, 0))).Get<PdfInteger>(PdfNames.Rotate)!.Value);
        Assert.Equal("new", ((PdfString)updated.GetObject(new PdfObjectId(4, 0))).ToText());
        Assert.Equal(updated.Table.Entries[4].Offset, result.ObjectOffsets[new PdfObjectId(4, 0)]);
        Assert.Equal(5L, ((PdfInteger)updated.Trailer[PdfNames.Size]).Value);
        Assert.Equal(new PdfReference(1, 0), updated.Trailer[PdfNames.Root]);
        Assert.Equal(original.Length, result.StartOffset);
        Assert.Equal(bytes.Length, result.Length);
    }

    /// <summary>
    ///     Proves that an update of a file whose newest section is a cross-reference stream writes a
    ///     cross-reference stream numbered past every existing object.
    /// </summary>
    [Fact]
    public void IncrementalWriter_Write_StreamOriginal_AppendsStreamSection()
    {
        // Arrange: the cross-reference stream fixture with its catalog changed
        var original = FixtureLoader.Load("xref-stream-single-page.pdf");
        var source = new ParsedPdf(original);
        var catalog = (PdfDictionary)source.GetObject(new PdfObjectId(1, 0));
        catalog["Lang"] = new PdfString("en"u8.ToArray());
        var input = Input(source, (1, catalog));

        // Act: write the update
        var (bytes, result) = Update(input);
        var updated = new ParsedPdf(bytes);

        // Assert: a stream section as object 5 (the old /Size), linked to the previous one, without stream keys
        var section = updated.Table.Sections[^1];
        Assert.True(section.IsStream);
        Assert.Equal(source.Table.Sections[0].Offset, section.PreviousOffset);
        Assert.Equal(CrossReferenceEntry.InUse(result.CrossReferenceOffset, 0), updated.Table.Entries[5]);
        Assert.Equal(6L, ((PdfInteger)updated.Trailer[PdfNames.Size]).Value);
        Assert.Equal("en", updated.Catalog.Get<PdfString>("Lang")!.ToText());
        Assert.Equal(original, bytes[..original.Length]);
    }

    /// <summary>
    ///     Proves that an update of a hybrid file writes a classic section without the hybrid stream link, and
    ///     that objects located through the hybrid stream stay readable.
    /// </summary>
    [Fact]
    public void IncrementalWriter_Write_HybridOriginal_AppendsClassicTableWithoutXRefStm()
    {
        // Arrange: the hybrid fixture with its page tree changed
        var original = FixtureLoader.Load("hybrid-xref.pdf");
        var source = new ParsedPdf(original);
        var pages = (PdfDictionary)source.GetObject(new PdfObjectId(2, 0));
        pages[PdfNames.Rotate] = new PdfInteger(180);
        var input = Input(source, (2, pages));

        // Act: write the update
        var (bytes, _) = Update(input);
        var updated = new ParsedPdf(bytes);

        // Assert: a classic newest section, no /XRefStm in it, and the page from the object stream still reads
        Assert.False(updated.Table.Sections[^1].IsStream);
        Assert.False(updated.Trailer.ContainsKey(PdfNames.XRefStm));
        Assert.Equal(180L, ((PdfDictionary)updated.GetObject(new PdfObjectId(2, 0))).Get<PdfInteger>(PdfNames.Rotate)!.Value);
        Assert.Equal(PdfNames.Page, ((PdfDictionary)updated.GetObject(new PdfObjectId(3, 0)))[PdfNames.Type]);
    }

    /// <summary>
    ///     Proves that the offsets of an update follow the original's convention when bytes precede its header.
    /// </summary>
    [Fact]
    public void IncrementalWriter_Write_JunkBeforeHeader_WritesOffsetsRelativeToBase()
    {
        // Arrange: the classic fixture after 13 bytes of junk, whose offsets count from the header
        var junk = "JUNK BEFORE\r\n"u8.ToArray();
        byte[] original = [.. junk, .. FixtureLoader.Load("classic-xref-single-page.pdf")];
        var source = new ParsedPdf(original);
        var page = (PdfDictionary)source.GetObject(new PdfObjectId(3, 0));
        page[PdfNames.Rotate] = new PdfInteger(270);
        var input = Input(source, (3, page)) with { OffsetBase = junk.Length };

        // Act: write the update
        var (bytes, result) = Update(input);
        var updated = new ParsedPdf(bytes);

        // Assert: the reader finds the new section and the changed page at their physical offsets
        Assert.Equal(2, updated.Table.Sections.Count);
        Assert.Equal(result.CrossReferenceOffset, updated.Table.Sections[1].Offset);
        Assert.Equal(result.ObjectOffsets[new PdfObjectId(3, 0)], updated.Table.Entries[3].Offset);
        Assert.Equal(270L, ((PdfDictionary)updated.GetObject(new PdfObjectId(3, 0))).Get<PdfInteger>(PdfNames.Rotate)!.Value);
        var startxref = Encoding.ASCII.GetString(bytes).Split("startxref\n")[^1].Split('\n')[0];
        Assert.Equal((result.CrossReferenceOffset - junk.Length).ToString(System.Globalization.CultureInfo.InvariantCulture), startxref);
    }

    /// <summary>
    ///     Proves that an update without changes writes the original bytes only and reports no new revision.
    /// </summary>
    [Fact]
    public void IncrementalWriter_Write_NoChanges_WritesOriginalOnly()
    {
        // Arrange: the classic fixture without changes
        var original = FixtureLoader.Load("classic-xref-single-page.pdf");
        var input = Input(new ParsedPdf(original));

        // Act: write the update
        var (bytes, result) = Update(input);

        // Assert: the output is the original, and the result says so
        Assert.Equal(original, bytes);
        Assert.False(result.HasNewRevision);
        Assert.Equal(original.Length, result.Length);
        Assert.Equal(0, result.CrossReferenceOffset);
        Assert.Empty(result.ObjectOffsets);
    }

    /// <summary>
    ///     Proves that a line feed separates the update from an original that does not end with a line break.
    /// </summary>
    [Fact]
    public void IncrementalWriter_Write_OriginalWithoutFinalLineBreak_AddsSeparator()
    {
        // Arrange: the classic fixture without its final line feed
        var full = FixtureLoader.Load("classic-xref-single-page.pdf");
        var original = full.AsSpan().TrimEnd("\r\n"u8).ToArray();
        var source = new ParsedPdf(original);
        var input = Input(source, (3, source.GetObject(new PdfObjectId(3, 0))));

        // Act: write the update
        var (bytes, result) = Update(input);

        // Assert: the original, a line feed, then the first changed object; the file reads back
        Assert.EndsWith("%%EOF", Encoding.ASCII.GetString(original));
        Assert.Equal((byte)'\n', bytes[original.Length]);
        Assert.Equal(original.Length + 1, result.ObjectOffsets[new PdfObjectId(3, 0)]);
        Assert.Equal(2, new ParsedPdf(bytes).Table.Sections.Count);
    }

    /// <summary>
    ///     Proves that sparse object numbers get one subsection each and that /Size covers the highest number.
    /// </summary>
    [Fact]
    public void IncrementalWriter_Write_HighObjectNumber_KeepsNumberAndExtendsSize()
    {
        // Arrange: a new object 1000000 and a change to object 1
        var source = new ParsedPdf(FixtureLoader.Load("classic-xref-single-page.pdf"));
        var input = Input(source, (1000000, new PdfInteger(7)), (1, source.GetObject(new PdfObjectId(1, 0))));

        // Act: write the update
        var (bytes, result) = Update(input);
        var updated = new ParsedPdf(bytes);
        var text = Encoding.ASCII.GetString(bytes[(int)result.CrossReferenceOffset..]);

        // Assert: both subsections, the identity kept, and the size past the highest number
        Assert.StartsWith("xref\n1 1\n", text);
        Assert.Contains("\n1000000 1\n", text, StringComparison.Ordinal);
        Assert.Equal(new PdfObjectId(1000000, 0), result.ObjectIds[new PdfObjectId(1000000, 0)]);
        Assert.Equal(7L, ((PdfInteger)updated.GetObject(new PdfObjectId(1000000, 0))).Value);
        Assert.Equal(1000001L, ((PdfInteger)updated.Trailer[PdfNames.Size]).Value);
    }

    /// <summary>
    ///     Proves that a tracked placeholder in an update can be patched in place and the file still reads back.
    /// </summary>
    [Fact]
    public void IncrementalWriter_Write_TrackedPlaceholder_PatchedFileReadsBack()
    {
        // Arrange: a new signature-like object with a zero-filled hexadecimal placeholder
        var source = new ParsedPdf(FixtureLoader.Load("classic-xref-single-page.pdf"));
        var contents = new PdfString(new byte[8], PdfStringFormat.Hexadecimal);
        var input = Input(source, (4, new PdfDictionary { { "Contents", contents } }));

        // Act: write the update and patch the placeholder
        var (bytes, result) = Update(input, new PdfSaveOptions { TrackedObjects = [contents] });
        var range = Assert.Single(result.GetPositions(contents));
        Encoding.ASCII.GetBytes("<0123456789ABCDEF>").CopyTo(bytes, range.Offset);
        var updated = new ParsedPdf(bytes);

        // Assert: the range lies in the update and the patched value reads back
        Assert.True(range.Offset > result.StartOffset);
        Assert.Equal(18, range.Length);
        Assert.Equal(new byte[] { 0x01, 0x23, 0x45, 0x67, 0x89, 0xAB, 0xCD, 0xEF }, ((PdfDictionary)updated.GetObject(new PdfObjectId(4, 0))).Get<PdfString>("Contents")!.Bytes.ToArray());
    }

    /// <summary>
    ///     Proves that a new or changed stream that names a crypt filter, such as the content of a page imported
    ///     from an encrypted document, is appended without the crypt filter and its parameters, and still decodes.
    /// </summary>
    [Fact]
    public void IncrementalWriter_Write_CryptFilteredStream_WritesWithoutCryptFilters()
    {
        // Arrange: the classic fixture whose page gains a content stream filtered by a named crypt filter and Flate
        var original = FixtureLoader.Load("classic-xref-single-page.pdf");
        var source = new ParsedPdf(original);
        var page = (PdfDictionary)source.GetObject(new PdfObjectId(3, 0));
        page[PdfNames.Contents] = new PdfReference(4, 0);
        var content = "0 0 m 10 10 l S"u8.ToArray();
        var stream = new PdfStream(
            new PdfDictionary
            {
                { PdfNames.Filter, new PdfArray { new PdfName("Crypt"), PdfNames.FlateDecode } },
                { PdfNames.DecodeParms, new PdfArray { new PdfDictionary { { "Name", new PdfName("StdCF") } }, PdfNull.Instance } },
            },
            TestEncoders.ZlibCompress(content));
        var input = Input(source, (3, page), (4, stream));

        // Act: write the update and read the stream back
        var (bytes, _) = Update(input);
        var updated = new ParsedPdf(bytes);
        var written = Assert.IsType<PdfStream>(updated.GetObject(new PdfObjectId(4, 0)));

        // Assert: the appended bytes name no crypt filter, only Flate remains, and the data decodes
        Assert.DoesNotContain("/Crypt", Encoding.Latin1.GetString(bytes[original.Length..]), StringComparison.Ordinal);
        Assert.Equal([PdfNames.FlateDecode], Assert.IsType<PdfArray>(written.Dictionary[PdfNames.Filter]));
        Assert.False(written.Dictionary.ContainsKey(PdfNames.DecodeParms));
        Assert.Equal(content, written.GetDecodedData());
        Assert.Equal(original, bytes[..original.Length]);
    }

    /// <summary>
    ///     Proves that a changed stream whose <c>/Filter</c> and <c>/DecodeParms</c> are indirect references naming
    ///     a crypt filter is appended without it, following the entries through the input's resolver, while the
    ///     filter objects themselves, which are not changes, are not written.
    /// </summary>
    [Fact]
    public void IncrementalWriter_Write_IndirectCryptFilterEntries_WritesWithoutCryptFilters()
    {
        // Arrange: the classic fixture whose page gains a content stream whose indirect filter array starts with
        // a named crypt filter; the filter and parameter objects are resolvable but are not changes
        var original = FixtureLoader.Load("classic-xref-single-page.pdf");
        var source = new ParsedPdf(original);
        var page = (PdfDictionary)source.GetObject(new PdfObjectId(3, 0));
        page[PdfNames.Contents] = new PdfReference(4, 0);
        var content = "0 0 m 10 10 l S"u8.ToArray();
        var resolver = new TestObjectResolver();
        var stream = new PdfStream(
            new PdfDictionary
            {
                { PdfNames.Filter, resolver.Add(5, new PdfArray { new PdfName("Crypt"), PdfNames.FlateDecode }) },
                { PdfNames.DecodeParms, resolver.Add(6, new PdfArray { new PdfDictionary { { "Name", new PdfName("StdCF") } }, PdfNull.Instance }) },
            },
            TestEncoders.ZlibCompress(content));
        var input = Input(source, (3, page), (4, stream)) with { Resolver = resolver };

        // Act: write the update and read the stream back
        var (bytes, result) = Update(input);
        var appended = Encoding.Latin1.GetString(bytes[original.Length..]);
        var written = Assert.IsType<PdfStream>(new ParsedPdf(bytes).GetObject(new PdfObjectId(4, 0)));

        // Assert: the appended bytes name no crypt filter, the filter is inlined, and the data decodes
        Assert.DoesNotContain("/Crypt", appended, StringComparison.Ordinal);
        Assert.DoesNotContain("/StdCF", appended, StringComparison.Ordinal);
        Assert.Equal([PdfNames.FlateDecode], Assert.IsType<PdfArray>(written.Dictionary[PdfNames.Filter]));
        Assert.False(written.Dictionary.ContainsKey(PdfNames.DecodeParms));
        Assert.Equal(content, written.GetDecodedData());

        // Assert: only the two changes are written, and the original is unchanged
        Assert.Equal([3, 4], result.ObjectOffsets.Keys.Select(id => id.Number).Order());
        Assert.Equal(original, bytes[..original.Length]);
    }

    /// <summary>
    ///     Proves that an update of an encrypted file, duplicate changes, and invalid offsets are refused before
    ///     anything is written.
    /// </summary>
    [Fact]
    public void IncrementalWriter_Write_InvalidInput_RefusedBeforeWriting()
    {
        // Arrange: an encrypted trailer, a duplicate change, and an offset base beyond the previous section
        var source = new ParsedPdf(FixtureLoader.Load("classic-xref-single-page.pdf"));
        var encryptedTrailer = new PdfDictionary { { PdfNames.Root, new PdfReference(1, 0) }, { PdfNames.Encrypt, new PdfReference(9, 0) } };
        var encrypted = Input(source, (1, PdfNull.Instance)) with { Trailer = encryptedTrailer };
        var duplicate = Input(source, (1, PdfNull.Instance), (1, PdfBoolean.True));
        var badBase = Input(source, (1, PdfNull.Instance)) with { OffsetBase = 100000 };

        // Act: attempt each update
        using var memory = new MemoryStream();
        var encryptedError = Record.Exception(() => IncrementalWriter.Write(memory, encrypted, new PdfSaveOptions()));
        var duplicateError = Record.Exception(() => IncrementalWriter.Write(memory, duplicate, new PdfSaveOptions()));
        var baseError = Record.Exception(() => IncrementalWriter.Write(memory, badBase, new PdfSaveOptions()));
        var optionsError = Record.Exception(() => IncrementalWriter.Write(memory, duplicate, new PdfSaveOptions { RemoveEncryption = true }));

        // Assert: each is refused and nothing was written
        Assert.IsType<PdfUnsupportedFeatureException>(encryptedError);
        Assert.IsType<ArgumentException>(duplicateError);
        Assert.IsType<ArgumentException>(baseError);
        Assert.IsType<ArgumentException>(optionsError);
        Assert.Equal(0, memory.Length);
    }

    /// <summary>
    ///     Proves that an offset base beyond, or a previous section offset at or beyond, the length of the original
    ///     data is refused before anything is written.
    /// </summary>
    [Fact]
    public void IncrementalWriter_Write_OffsetsBeyondOriginal_RefusedBeforeWriting()
    {
        // Arrange: inputs whose previous section offset equals, or exceeds, the original length, and whose offset
        // base lies past the original
        var source = new ParsedPdf(FixtureLoader.Load("classic-xref-single-page.pdf"));
        var length = source.Bytes.Length;
        var good = Input(source, (1, PdfNull.Instance));
        var badPrevious = good with { PreviousSectionOffset = length + 1 };
        var atLength = good with { PreviousSectionOffset = length };
        var badBase = good with { OffsetBase = length + 1, PreviousSectionOffset = length + 1 };

        // Act: attempt each update
        using var memory = new MemoryStream();
        var previousError = Record.Exception(() => IncrementalWriter.Write(memory, badPrevious, new PdfSaveOptions()));
        var atLengthError = Record.Exception(() => IncrementalWriter.Write(memory, atLength, new PdfSaveOptions()));
        var baseError = Record.Exception(() => IncrementalWriter.Write(memory, badBase, new PdfSaveOptions()));

        // Assert: all are refused and nothing was written
        Assert.IsType<ArgumentException>(previousError);
        Assert.IsType<ArgumentException>(atLengthError);
        Assert.IsType<ArgumentException>(baseError);
        Assert.Equal(0, memory.Length);
    }

    /// <summary>
    ///     Proves that an update whose cross-reference stream number or <c>/Size</c> would exceed the largest
    ///     integer is refused before anything is written, instead of wrapping to numbers below those in use.
    /// </summary>
    [Fact]
    public void IncrementalWriter_Write_SizePastMaximum_RefusedBeforeWriting()
    {
        // Arrange: a stream original whose previous size is the largest integer, and a classic original with a
        // change to object number int.MaxValue
        var streamSource = new ParsedPdf(FixtureLoader.Load("xref-stream-single-page.pdf"));
        var streamInput = Input(streamSource, (1, streamSource.GetObject(new PdfObjectId(1, 0)))) with { PreviousSize = int.MaxValue };
        var classicSource = new ParsedPdf(FixtureLoader.Load("classic-xref-single-page.pdf"));
        var classicInput = Input(classicSource, (int.MaxValue, new PdfInteger(7)));

        // Act: attempt each update
        using var streamOutput = new MemoryStream();
        using var classicOutput = new MemoryStream();
        var streamError = Record.Exception(() => IncrementalWriter.Write(streamOutput, streamInput, new PdfSaveOptions()));
        var classicError = Record.Exception(() => IncrementalWriter.Write(classicOutput, classicInput, new PdfSaveOptions()));

        // Assert: both refused and nothing written, not even the original
        Assert.IsType<InvalidOperationException>(streamError);
        Assert.IsType<InvalidOperationException>(classicError);
        Assert.Equal(0, streamOutput.Length);
        Assert.Equal(0, classicOutput.Length);
    }

    /// <summary>
    ///     Builds the update input for a parsed original and its changes.
    /// </summary>
    /// <param name="source">The parsed original.</param>
    /// <param name="changes">The changes, by object number (generation 0).</param>
    /// <returns>The input, resolving through the parsed original.</returns>
    private static IncrementalSaveInput Input(ParsedPdf source, params (int Number, PdfObject Value)[] changes)
    {
        var newest = source.Table.Sections[^1];
        var size = (int)((PdfInteger)source.Trailer[PdfNames.Size]).Value;
        return new IncrementalSaveInput(
            source.Bytes,
            newest.Offset,
            newest.IsStream,
            0,
            source.Trailer,
            size,
            [.. changes.Select(change => new KeyValuePair<PdfObjectId, PdfObject>(new PdfObjectId(change.Number, 0), change.Value))],
            source);
    }

    /// <summary>
    ///     Writes an update to a new array.
    /// </summary>
    /// <param name="input">The input.</param>
    /// <param name="options">The options; defaults when null.</param>
    /// <returns>The file bytes and the result.</returns>
    private static (byte[] Bytes, PdfSaveResult Result) Update(IncrementalSaveInput input, PdfSaveOptions? options = null)
    {
        using var memory = new MemoryStream();
        var result = IncrementalWriter.Write(memory, input, options ?? new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        return (memory.ToArray(), result);
    }
}
