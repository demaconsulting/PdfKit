using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit.Core.Tests.Parsing;

/// <summary>
///     Subsystem tests for the Parsing subsystem.
/// </summary>
/// <remarks>
///     Each test drives the subsystem the way the object store will: read (or repair) the cross-reference data,
///     then parse objects at their entries, through object streams for compressed objects. Inputs are the
///     hand-authored fixtures and files from the independent <see cref="PdfTestFileBuilder"/>; nothing is mocked.
/// </remarks>
public class ParsingSubsystemTests
{
    /// <summary>
    ///     Proves that the offset correction applied to a file whose offsets count from a header preceded by junk
    ///     is reported, and that the corrected entries locate the objects.
    /// </summary>
    [Fact]
    public void ParsingSubsystem_OffsetBase_JunkBeforeHeader_ReportsCorrection()
    {
        // Arrange: the classic fixture behind 7 bytes of junk
        byte[] data = [.. "JUNK\r\n\n"u8.ToArray(), .. FixtureLoader.Load("classic-xref-single-page.pdf")];

        // Act: read the table and load the catalog
        var table = CrossReferenceReader.Read(data);
        var objects = LoadAll(data, table);

        // Assert: the correction is the junk length and the objects are found
        Assert.Equal(7, table.OffsetBase);
        Assert.Equal(PdfNames.Catalog, Assert.IsType<PdfDictionary>(objects[1])[PdfNames.Type]);
    }
    /// <summary>
    ///     Proves that every object of a classic file is parsed at its cross-reference entry.
    /// </summary>
    [Fact]
    public void ParsingSubsystem_ReadObjects_ClassicFile_ParsesEveryObject()
    {
        // Arrange: the classic fixture
        var data = FixtureLoader.Load("classic-xref-single-page.pdf");

        // Act: read the table and load every in-use object
        var table = CrossReferenceReader.Read(data);
        var objects = LoadAll(data, table);

        // Assert: catalog, page tree, and page with their identities
        Assert.Equal(PdfNames.Catalog, Assert.IsType<PdfDictionary>(objects[1])[PdfNames.Type]);
        Assert.Equal(new PdfReference(3, 0), Assert.Single(Assert.IsType<PdfArray>(((PdfDictionary)objects[2])[PdfNames.Kids])));
        Assert.Equal(new PdfReference(2, 0), ((PdfDictionary)objects[3])[PdfNames.Parent]);
    }

    /// <summary>
    ///     Proves that a compressed object is parsed through its object stream, located by a cross-reference stream.
    /// </summary>
    [Fact]
    public void ParsingSubsystem_ReadObjects_CompressedObject_ParsesThroughObjectStream()
    {
        // Arrange: the object-stream fixture, whose page is compressed
        var data = FixtureLoader.Load("object-stream.pdf");

        // Act: read the table and load the page through its object stream
        var table = CrossReferenceReader.Read(data);
        var page = LoadObject(data, table, 3);

        // Assert: the page dictionary
        Assert.Equal(CrossReferenceEntryType.Compressed, table.Entries[3].Type);
        Assert.Equal(PdfNames.Page, Assert.IsType<PdfDictionary>(page)[PdfNames.Type]);
    }

    /// <summary>
    ///     Proves that a hybrid file's compressed object is parsed through the hybrid stream's entry.
    /// </summary>
    [Fact]
    public void ParsingSubsystem_ReadObjects_HybridFile_ParsesCompressedObject()
    {
        // Arrange: the hybrid fixture
        var data = FixtureLoader.Load("hybrid-xref.pdf");

        // Act: read the table and load the compressed page
        var table = CrossReferenceReader.Read(data);
        var page = LoadObject(data, table, 3);

        // Assert: the page and its parent
        Assert.Equal(new PdfReference(2, 0), Assert.IsType<PdfDictionary>(page)[PdfNames.Parent]);
    }

    /// <summary>
    ///     Proves that a file with three revisions reports them and resolves every object to its newest version.
    /// </summary>
    [Fact]
    public void ParsingSubsystem_IncrementalUpdates_ThreeRevisions_ReportsRevisionsAndNewestObjects()
    {
        // Arrange: a classic original, a cross-reference stream update with an object stream, and a classic update
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .Object(3, "(version 1)")
            .ClassicXref("/Root 1 0 R")
            .ObjectStream(4, (3, "(version 2)"))
            .StreamXref(5, "/Root 1 0 R")
            .Object(3, "(version 3)", generation: 1)
            .ClassicXref("/Root 1 0 R");
        var data = builder.Build();

        // Act: read the table and load object 3
        var table = CrossReferenceReader.Read(data);
        var newest = LoadObject(data, table, 3);

        // Assert: three revisions oldest first with their kinds and ends, and the newest object 3
        Assert.Equal(builder.CrossReferenceOffsets, table.Sections.Select(section => section.Offset));
        Assert.Equal([false, true, false], table.Sections.Select(section => section.IsStream));
        Assert.Equal(builder.RevisionEndOffsets, table.Sections.Select(section => section.EndOffset));
        Assert.Equal("version 3", Assert.IsType<PdfString>(newest).ToText());
        Assert.Equal(1, table.Entries[3].Generation);
    }

    /// <summary>
    ///     Proves that a file whose cross-reference data is wrong is recovered by repair.
    /// </summary>
    [Fact]
    public void ParsingSubsystem_Repair_BrokenCrossReference_RecoversObjects()
    {
        // Arrange: a file whose table points every object at the wrong offset and whose startxref is wrong
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .ClassicXref(
                "/Root 1 0 R",
                new PdfTestXrefOptions { StartXref = 3, OffsetOverrides = new Dictionary<int, long> { [1] = 50, [2] = 60 } });
        var data = builder.Build();

        // Act: reading fails, so the table is repaired and the catalog loaded
        Assert.Throws<PdfFormatException>(() => CrossReferenceReader.Read(data));
        var table = CrossReferenceRepair.Scan(data);
        var catalog = LoadObject(data, table, ((PdfReference)table.Trailer[PdfNames.Root]).Id.Number);

        // Assert: the catalog from the real offsets
        Assert.True(table.IsRepaired);
        Assert.Equal(builder.ObjectOffsets[1], table.Entries[1].Offset);
        Assert.Equal(PdfNames.Catalog, Assert.IsType<PdfDictionary>(catalog)[PdfNames.Type]);
    }

    /// <summary>
    ///     Proves that a compressed object of a file without cross-reference data is recovered.
    /// </summary>
    [Fact]
    public void ParsingSubsystem_Repair_ObjectStreamWithoutCrossReference_RecoversCompressedObject()
    {
        // Arrange: the repair fixture whose page is compressed and which has no table
        var data = FixtureLoader.Load("object-stream-linear-scan-fallback.pdf");

        // Act: scan, add the object streams, and load the page
        var scanned = CrossReferenceRepair.Scan(data);
        var table = CrossReferenceRepair.AddObjectStreams(scanned, id => OpenObjectStream(data, scanned, id));
        var page = LoadObject(data, table, 3);

        // Assert: the page with its contents reference
        Assert.Equal(new PdfReference(4, 0), Assert.IsType<PdfDictionary>(page)[PdfNames.Contents]);
    }

    /// <summary>
    ///     Proves that stream data is delimited correctly whether its length is direct, indirect, or wrong.
    /// </summary>
    [Fact]
    public void ParsingSubsystem_StreamLength_DirectIndirectAndWrong_DelimitsData()
    {
        // Arrange: three streams holding the same data with different length entries
        var content = Encoding.ASCII.GetBytes("BT /F1 12 Tf (endstream inside) Tj ET");
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog >>")
            .Stream(2, string.Empty, content)
            .Stream(3, string.Empty, content, length: "5 0 R")
            .Stream(4, string.Empty, content, length: "7")
            .Object(5, content.Length.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .ClassicXref("/Root 1 0 R");
        var data = builder.Build();
        var table = CrossReferenceReader.Read(data);

        // Act: load the three streams, resolving the indirect length through the table
        int[] streamNumbers = [2, 3, 4];
        var streams = streamNumbers.Select(number => Assert.IsType<PdfStream>(LoadObject(data, table, number))).ToList();

        // Assert: the direct and indirect lengths keep the whole data; the wrong length also finds it, because the
        // endstream followed by endobj is preferred over the one inside the data
        Assert.Equal(content, streams[0].EncodedData.ToArray());
        Assert.Equal(content, streams[1].EncodedData.ToArray());
        Assert.Equal(content, streams[2].EncodedData.ToArray());
    }

    /// <summary>
    ///     Proves that a comment between the declared-length data and <c>endstream</c> still delimits the data.
    /// </summary>
    [Fact]
    public void ParsingSubsystem_StreamLength_CommentBeforeEndstream_DelimitsData()
    {
        // Arrange: a stream whose data holds "endstream" and is followed by a comment before the keyword
        var data = PdfTestFileBuilder.Latin1(
            "1 0 obj\n<< /Length 17 >>\nstream\nabc endstream def\n% note\nendstream\nendobj\n");

        // Act: parse the object
        var parsed = new ObjectParser(new Lexer(data)).ParseIndirectObject();

        // Assert: exactly the declared bytes, and the length was not repaired
        Assert.Equal("abc endstream def", Encoding.ASCII.GetString(Assert.IsType<PdfStream>(parsed.Value).EncodedData.Span));
        Assert.False(parsed.IsStreamLengthRepaired);
    }

    /// <summary>
    ///     Proves that the older trailer's encryption is not applied to a repaired plain file.
    /// </summary>
    [Fact]
    public void ParsingSubsystem_Repair_OlderTrailerEncrypt_DoesNotDecryptPlainFile()
    {
        // Arrange: a file without cross-reference data whose first trailer names /Encrypt and the last does not
        var data = PdfTestFileBuilder.Latin1(
            "1 0 obj\n<< /Type /Catalog >>\nendobj\n5 0 obj\n<< /Filter /Standard >>\nendobj\n" +
            "trailer\n<< /Root 1 0 R /Encrypt 5 0 R /ID [<aa> <aa>] >>\ntrailer\n<< /Root 1 0 R /ID [<aa> <aa>] >>\n");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(data);

        // Assert: the repaired trailer carries no /Encrypt
        Assert.False(table.Trailer.ContainsKey(PdfNames.Encrypt));
    }

    /// <summary>
    ///     Proves that decoy and commented headers do not hide or replace real objects when a file is repaired.
    /// </summary>
    [Fact]
    public void ParsingSubsystem_Repair_DecoyAndCommentedHeaders_KeepRealObjects()
    {
        // Arrange: a real object with a comment before obj, then a name decoy and a comment decoy for it
        var data = PdfTestFileBuilder.Latin1(
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n2 0 % c\nobj\n<< /Type /Pages /Kids [] /Count 0 >>\nendobj\n" +
            "/2 0 obj << /Fake true >>\n% 2 0 obj << /Fake true >>\ntrailer\n<< /Root 1 0 R >>\n");

        // Act: scan the file and load the second object
        var table = CrossReferenceRepair.Scan(data);
        var pages = Assert.IsType<PdfDictionary>(LoadObject(data, table, 2));

        // Assert: the real page tree, registered despite the comment
        Assert.Equal(PdfNames.Pages, pages[PdfNames.Type]);
        Assert.Empty(table.RepairNotes);
    }

    /// <summary>
    ///     Proves that a file with several common writer mistakes is read the way mainstream readers read it.
    /// </summary>
    [Fact]
    public void ParsingSubsystem_CommonDefects_WriterMistakes_AreRead()
    {
        // Arrange: junk before the header, a subsection numbered from 1, a doubled sign, and a key without value
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 /Offset --5 /Broken >>")
            .ClassicXref("/Root 1 0 R", new PdfTestXrefOptions { SubsectionStartsAtOne = true });
        byte[] data = [.. "\r\n\r\n"u8.ToArray(), .. builder.Build()];

        // Act: read the table and load the page tree
        var table = CrossReferenceReader.Read(data);
        var pages = Assert.IsType<PdfDictionary>(LoadObject(data, table, 2));

        // Assert: the tolerant readings
        Assert.Equal(-5L, Assert.IsType<PdfInteger>(pages["Offset"]).Value);
        Assert.Same(PdfNull.Instance, pages["Broken"]);
        Assert.Equal(builder.ObjectOffsets[2] + 4, table.Entries[2].Offset);
    }

    /// <summary>
    ///     Proves that hostile nesting and a cyclic <c>/Prev</c> chain neither hang nor crash.
    /// </summary>
    [Fact(Timeout = 30_000)]
    public async Task ParsingSubsystem_MalformedInput_DeepNestingAndPrevCycle_ReportOrTerminate()
    {
        // Arrange: an object nested a million levels deep, and an update whose /Prev points at itself
        var nested = new PdfTestFileBuilder()
            .Object(1, new string('[', 1_000_000))
            .ClassicXref("/Root 1 0 R")
            .Build();
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog >>")
            .ClassicXref("/Root 1 0 R")
            .Object(2, "(two)");
        builder.ClassicXref("/Root 1 0 R", new PdfTestXrefOptions { Prev = builder.Position });
        var cyclic = builder.Build();

        // Act: load the nested object, and read the cyclic chain
        var nestedTable = CrossReferenceReader.Read(nested);
        var nestedError = await Task.Run(
            () => Assert.Throws<PdfFormatException>(() => LoadObject(nested, nestedTable, 1)),
            TestContext.Current.CancellationToken);
        var cyclicTable = await Task.Run(() => CrossReferenceReader.Read(cyclic), TestContext.Current.CancellationToken);

        // Assert: the nesting is reported with an offset; the cycle ends after one section
        Assert.NotNull(nestedError.Offset);
        Assert.Single(cyclicTable.Sections);
    }

    /// <summary>
    ///     Loads every in-use or compressed object of a table.
    /// </summary>
    /// <param name="data">The file data.</param>
    /// <param name="table">The cross-reference table.</param>
    /// <returns>The objects keyed by object number.</returns>
    private static Dictionary<int, PdfObject> LoadAll(byte[] data, CrossReferenceTable table) =>
        table.Entries
            .Where(entry => entry.Value.Type != CrossReferenceEntryType.Free)
            .ToDictionary(entry => entry.Key, entry => LoadObject(data, table, entry.Key));

    /// <summary>
    ///     Loads one object the way the object store does, with a resolver over the same table for lengths.
    /// </summary>
    /// <param name="data">The file data.</param>
    /// <param name="table">The cross-reference table.</param>
    /// <param name="number">The object number.</param>
    /// <returns>The object, or null for a free or missing entry.</returns>
    private static PdfObject LoadObject(byte[] data, CrossReferenceTable table, int number)
    {
        if (!table.Entries.TryGetValue(number, out var entry) || entry.Type == CrossReferenceEntryType.Free)
        {
            return PdfNull.Instance;
        }

        if (entry.Type == CrossReferenceEntryType.Compressed)
        {
            var reader = OpenObjectStream(data, table, new PdfObjectId(entry.StreamNumber, 0));
            return reader.ReadObject(entry.StreamIndex, number);
        }

        var parser = new ObjectParser(new Lexer(data, (int)entry.Offset), new TableResolver(data, table));
        return parser.ParseIndirectObject(number).Value;
    }

    /// <summary>
    ///     Opens an object stream by loading it through the table.
    /// </summary>
    /// <param name="data">The file data.</param>
    /// <param name="table">The cross-reference table.</param>
    /// <param name="id">The object stream identity.</param>
    /// <returns>The reader.</returns>
    private static ObjectStreamReader OpenObjectStream(byte[] data, CrossReferenceTable table, PdfObjectId id) =>
        new(id, Assert.IsType<PdfStream>(LoadObject(data, table, id.Number)), new TableResolver(data, table));

    /// <summary>
    ///     A minimal resolver over a cross-reference table, standing in for the object store.
    /// </summary>
    /// <remarks>
    ///     Loads objects without caching; references are followed at most once, enough for stream lengths.
    /// </remarks>
    /// <param name="data">The file data.</param>
    /// <param name="table">The cross-reference table.</param>
    private sealed class TableResolver(byte[] data, CrossReferenceTable table) : IPdfObjectResolver
    {
        /// <inheritdoc />
        public PdfObject GetObject(PdfObjectId id) => LoadObject(data, table, id.Number);

        /// <inheritdoc />
        public PdfObject Resolve(PdfObject? value) => value is PdfReference reference ? GetObject(reference.Id) : value ?? PdfNull.Instance;
    }
}
