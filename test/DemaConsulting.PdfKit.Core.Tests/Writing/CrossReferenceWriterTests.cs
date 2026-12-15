using System.Text;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;
using DemaConsulting.PdfKit.Writing;

namespace DemaConsulting.PdfKit.Core.Tests.Writing;

/// <summary>
///     Unit tests for the CrossReferenceWriter unit.
/// </summary>
/// <remarks>
///     The writer is driven through a real <see cref="ObjectSerializer"/> (a documented dependency). Written
///     sections are checked byte for byte and read back with the Parsing subsystem's
///     <see cref="CrossReferenceReader"/>, an independent read-back oracle.
/// </remarks>
public class CrossReferenceWriterTests
{
    /// <summary>
    ///     Proves that a classic table is written with the free-list head, 20-byte entries, and the trailer.
    /// </summary>
    [Fact]
    public void CrossReferenceWriter_WriteTable_Entries_Writes20ByteEntriesAndTrailer()
    {
        // Arrange: two in-use objects given out of order, and a trailer
        (int, CrossReferenceEntry)[] entries = [(2, CrossReferenceEntry.InUse(100, 0)), (1, CrossReferenceEntry.InUse(15, 0))];
        var trailer = new PdfDictionary { { PdfNames.Size, new PdfInteger(3) } };

        // Act: write the table after five leading bytes
        long offset = 0;
        var text = Write(serializer =>
        {
            serializer.Output.WriteAscii("12345");
            offset = CrossReferenceWriter.WriteTable(serializer, entries, trailer, includeFreeListHead: true);
        });

        // Assert: the offset of the keyword and the exact table
        Assert.Equal(5, offset);
        Assert.Equal(
            "12345xref\n0 3\n0000000000 65535 f\r\n0000000015 00000 n\r\n0000000100 00000 n\r\ntrailer\n<</Size 3>>\n",
            text);
    }

    /// <summary>
    ///     Proves that each run of consecutive object numbers becomes its own subsection.
    /// </summary>
    [Fact]
    public void CrossReferenceWriter_WriteTable_SparseNumbers_WritesOneSubsectionPerRun()
    {
        // Arrange: objects 1, 2, 5, and 1000000, one of them free
        (int, CrossReferenceEntry)[] entries =
        [
            (1000000, CrossReferenceEntry.InUse(300, 0)), (5, CrossReferenceEntry.Free(1)),
            (1, CrossReferenceEntry.InUse(10, 0)), (2, CrossReferenceEntry.InUse(20, 3)),
        ];

        // Act: write the table without the free-list head, as an update does
        var text = Write(serializer => CrossReferenceWriter.WriteTable(serializer, entries, [], includeFreeListHead: false));

        // Assert: three subsections in number order
        Assert.Equal(
            "xref\n1 2\n0000000010 00000 n\r\n0000000020 00003 n\r\n5 1\n0000000000 00001 f\r\n" +
            "1000000 1\n0000000300 00000 n\r\ntrailer\n<<>>\n",
            text);
    }

    /// <summary>
    ///     Proves that entries a classic table cannot hold are refused.
    /// </summary>
    [Fact]
    public void CrossReferenceWriter_WriteTable_InvalidEntries_ThrowsArgumentException()
    {
        // Arrange: a duplicate number, object 0, a compressed entry, an offset beyond ten digits, and entries whose
        // generation or offset is outside its range (which would give an entry that is not 20 bytes)
        (int, CrossReferenceEntry)[] duplicate = [(1, CrossReferenceEntry.InUse(1, 0)), (1, CrossReferenceEntry.InUse(2, 0))];
        (int, CrossReferenceEntry)[] zero = [(0, CrossReferenceEntry.InUse(1, 0))];
        (int, CrossReferenceEntry)[] compressed = [(1, CrossReferenceEntry.Compressed(2, 0))];
        (int, CrossReferenceEntry)[] huge = [(1, CrossReferenceEntry.InUse(10_000_000_000, 0))];
        (int, CrossReferenceEntry)[] generationTooBig = [(1, CrossReferenceEntry.InUse(1, 65_536))];
        (int, CrossReferenceEntry)[] generationNegative = [(1, CrossReferenceEntry.InUse(1, -1))];
        (int, CrossReferenceEntry)[] offsetNegative = [(1, CrossReferenceEntry.InUse(-1, 0))];
        (int, CrossReferenceEntry)[] freeGenerationTooBig = [(1, CrossReferenceEntry.Free(65_536))];
        (int, CrossReferenceEntry)[] freeOffsetTooBig = [(1, CrossReferenceEntry.Free() with { Offset = 10_000_000_000 })];

        // Act / Assert: each is refused
        foreach (var entries in new[]
                 {
                     duplicate, zero, compressed, huge, generationTooBig, generationNegative, offsetNegative,
                     freeGenerationTooBig, freeOffsetTooBig,
                 })
        {
            Assert.Throws<ArgumentException>(() => Write(s => CrossReferenceWriter.WriteTable(s, entries, [], true)));
        }
    }

    /// <summary>
    ///     Proves that the boundary generation and offset values are accepted and still written as 20-byte entries.
    /// </summary>
    [Fact]
    public void CrossReferenceWriter_WriteTable_BoundaryValues_Writes20ByteEntries()
    {
        // Arrange / Act: the largest generation and the largest ten-digit offset
        var text = Write(s => CrossReferenceWriter.WriteTable(
            s,
            [(1, CrossReferenceEntry.InUse(9_999_999_999, 65_535))],
            [],
            false));

        // Assert: both are zero-padded to their field widths
        Assert.Contains("9999999999 65535 n\r\n", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a cross-reference stream refuses entries whose fields cannot be expressed.
    /// </summary>
    [Fact]
    public void CrossReferenceWriter_WriteStream_InvalidEntries_ThrowsArgumentException()
    {
        // Arrange: a negative offset, an out-of-range generation, and a compressed entry with a negative index
        (int, CrossReferenceEntry)[] offsetNegative = [(1, CrossReferenceEntry.InUse(-1, 0))];
        (int, CrossReferenceEntry)[] generationTooBig = [(1, CrossReferenceEntry.InUse(1, 65_536))];
        (int, CrossReferenceEntry)[] indexNegative = [(1, CrossReferenceEntry.Compressed(2, -1))];

        // Act / Assert: each is refused
        foreach (var entries in new[] { offsetNegative, generationTooBig, indexNegative })
        {
            Assert.Throws<ArgumentException>(() => WriteBytes(
                s => CrossReferenceWriter.WriteStream(s, 5, entries, [], 0, false, false)));
        }
    }

    /// <summary>
    ///     Proves that a complete file with a classic table and the end marker is read back by the reader.
    /// </summary>
    [Fact]
    public void CrossReferenceWriter_WriteTableAndEnd_MinimalFile_ReadsBack()
    {
        // Arrange / Act: a header, two objects, the table, and the end of the revision
        var bytes = WriteBytes(serializer =>
        {
            serializer.Output.WriteAscii("%PDF-1.7\n");
            var catalog = serializer.WriteIndirectObject(new PdfObjectId(1, 0), new PdfDictionary { { PdfNames.Type, PdfNames.Catalog }, { PdfNames.Pages, new PdfReference(2, 0) } });
            var pages = serializer.WriteIndirectObject(new PdfObjectId(2, 0), new PdfDictionary { { PdfNames.Type, PdfNames.Pages }, { PdfNames.Kids, new PdfArray() }, { PdfNames.Count, new PdfInteger(0) } });
            var trailer = new PdfDictionary { { PdfNames.Size, new PdfInteger(3) }, { PdfNames.Root, new PdfReference(1, 0) } };
            var xref = CrossReferenceWriter.WriteTable(serializer, [(1, CrossReferenceEntry.InUse(catalog, 0)), (2, CrossReferenceEntry.InUse(pages, 0))], trailer, true);
            CrossReferenceWriter.WriteEnd(serializer.Output, xref);
        });

        // Assert: the reader finds both objects and the trailer
        var table = CrossReferenceReader.Read(bytes);
        Assert.Equal(CrossReferenceEntryType.InUse, table.Entries[1].Type);
        Assert.Equal(CrossReferenceEntryType.InUse, table.Entries[2].Type);
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
        Assert.False(Assert.Single(table.Sections).IsStream);
    }

    /// <summary>
    ///     Proves that a cross-reference stream holds every entry, including its own, and is read back by the
    ///     reader with and without compression.
    /// </summary>
    /// <param name="compress">Whether the entry data is compressed.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CrossReferenceWriter_WriteStream_Entries_ReadsBackWithOwnEntry(bool compress)
    {
        // Arrange / Act: a header, one object, a compressed-object entry, and the stream as object 5
        long xref = 0;
        long catalog = 0;
        var bytes = WriteBytes(serializer =>
        {
            serializer.Output.WriteAscii("%PDF-1.5\n");
            catalog = serializer.WriteIndirectObject(new PdfObjectId(1, 0), new PdfDictionary { { PdfNames.Type, PdfNames.Catalog } });
            var trailer = new PdfDictionary { { PdfNames.Size, new PdfInteger(6) }, { PdfNames.Root, new PdfReference(1, 0) } };
            xref = CrossReferenceWriter.WriteStream(
                serializer,
                5,
                [(1, CrossReferenceEntry.InUse(catalog, 0)), (3, CrossReferenceEntry.Compressed(4, 7))],
                trailer,
                offsetBase: 0,
                compress,
                includeFreeListHead: true);
            CrossReferenceWriter.WriteEnd(serializer.Output, xref);
        });

        // Assert: every entry, the stream's own entry at its offset, and the trailer entries in the dictionary
        var table = CrossReferenceReader.Read(bytes);
        var section = Assert.Single(table.Sections);
        Assert.True(section.IsStream);
        Assert.Equal(CrossReferenceEntry.InUse(catalog, 0), table.Entries[1]);
        Assert.Equal(CrossReferenceEntry.Compressed(4, 7), table.Entries[3]);
        Assert.Equal(CrossReferenceEntry.InUse(xref, 0), table.Entries[5]);
        Assert.Equal(CrossReferenceEntryType.Free, table.Entries[0].Type);
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
        Assert.Equal(compress, table.Trailer.ContainsKey(PdfNames.Filter));
    }

    /// <summary>
    ///     Proves that the field widths are the narrowest that hold the largest values, and that the index lists
    ///     each run of consecutive numbers.
    /// </summary>
    [Fact]
    public void CrossReferenceWriter_WriteStream_LargeOffset_UsesNarrowestWidths()
    {
        // Arrange / Act: an entry beyond 65535 bytes, and the stream far from object 1
        var bytes = WriteBytes(serializer =>
        {
            serializer.Output.WriteAscii("%PDF-1.5\n" + new string(' ', 70000));
            CrossReferenceWriter.WriteStream(
                serializer,
                9,
                [(1, CrossReferenceEntry.InUse(70000, 0)), (2, CrossReferenceEntry.InUse(70010, 0))],
                [],
                offsetBase: 0,
                compress: false,
                includeFreeListHead: false);
        });

        // Assert: three bytes hold the offsets, one byte the generations, and two runs are indexed
        var stream = Assert.IsType<PdfStream>(new ObjectParser(new Lexer(bytes, 70009)).ParseIndirectObject().Value);
        Assert.Equal("[1 3 1]", Text(stream.Dictionary[PdfNames.W]));
        Assert.Equal("[1 2 9 1]", Text(stream.Dictionary[PdfNames.Index]));
        Assert.Equal(15, stream.EncodedData.Length);
    }

    /// <summary>
    ///     Proves that the stream's own entry is written relative to the given offset base.
    /// </summary>
    [Fact]
    public void CrossReferenceWriter_WriteStream_OffsetBase_SubtractsBaseFromOwnEntry()
    {
        // Arrange / Act: ten bytes before the stream and a base of four
        var bytes = WriteBytes(serializer =>
        {
            serializer.Output.WriteAscii("0123456789");
            CrossReferenceWriter.WriteStream(serializer, 1, [], [], offsetBase: 4, compress: false, includeFreeListHead: false);
        });

        // Assert: the single entry is type 1 at offset 6
        var stream = Assert.IsType<PdfStream>(new ObjectParser(new Lexer(bytes, 10)).ParseIndirectObject().Value);
        Assert.Equal(new byte[] { 1, 6, 0 }, stream.EncodedData.ToArray());
    }

    /// <summary>
    ///     Proves that the end of a revision is the startxref line, the offset, and the end-of-file marker.
    /// </summary>
    [Fact]
    public void CrossReferenceWriter_WriteEnd_Offset_WritesStartXrefAndEof()
    {
        // Arrange / Act: write the end for offset 1234
        var text = Write(serializer => CrossReferenceWriter.WriteEnd(serializer.Output, 1234));

        // Assert: the exact lines; a negative offset is refused
        Assert.Equal("startxref\n1234\n%%EOF\n", text);
        Assert.Throws<ArgumentOutOfRangeException>(() => Write(s => CrossReferenceWriter.WriteEnd(s.Output, -1)));
    }

    /// <summary>
    ///     Serializes a value to text.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    private static string Text(PdfObject value) => Encoding.ASCII.GetString(ObjectSerializer.ToBytes(value, SerializerSettings.Plain));

    /// <summary>
    ///     Runs an action against a serializer over memory and returns the text written.
    /// </summary>
    /// <param name="action">The writing action.</param>
    /// <returns>The text (Latin-1).</returns>
    private static string Write(Action<ObjectSerializer> action) => Encoding.Latin1.GetString(WriteBytes(action));

    /// <summary>
    ///     Runs an action against a serializer over memory and returns the bytes written.
    /// </summary>
    /// <param name="action">The writing action.</param>
    /// <returns>The bytes.</returns>
    private static byte[] WriteBytes(Action<ObjectSerializer> action)
    {
        using var memory = new MemoryStream();
        using (var output = new PdfOutput(memory))
        {
            action(new ObjectSerializer(output, SerializerSettings.Plain));
            output.Flush();
        }

        return memory.ToArray();
    }
}
