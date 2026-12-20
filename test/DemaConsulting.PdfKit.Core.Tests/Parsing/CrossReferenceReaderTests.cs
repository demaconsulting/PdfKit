using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit.Core.Tests.Parsing;

/// <summary>
///     Unit tests for the <see cref="CrossReferenceReader"/> class.
/// </summary>
/// <remarks>
///     Files come from the independent <see cref="PdfTestFileBuilder"/>, which records the real offsets, and
///     from the hand-authored fixtures (see <c>Fixtures/README.md</c>). The reader's documented dependencies
///     (lexer, object parser, filter pipeline) are real.
/// </remarks>
public class CrossReferenceReaderTests
{
    /// <summary>
    ///     The catalog body used by the synthetic files.
    /// </summary>
    private const string Catalog = "<< /Type /Catalog /Pages 2 0 R >>";

    /// <summary>
    ///     The page tree body used by the synthetic files.
    /// </summary>
    private const string Pages = "<< /Type /Pages /Kids [] /Count 0 >>";

    /// <summary>
    ///     Proves that a classic table locates every object with its generation and frees the list head.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_ClassicTable_LocatesObjects()
    {
        // Arrange: three objects, one with generation 2
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .Object(3, "(three)", generation: 2)
            .ClassicXref("/Root 1 0 R");

        // Act: read the cross-reference data
        var table = CrossReferenceReader.Read(builder.Build());

        // Assert: entries, trailer, and one classic section
        Assert.Equal(CrossReferenceEntry.Free(65535), table.Entries[0]);
        Assert.Equal(CrossReferenceEntry.InUse(builder.ObjectOffsets[1], 0), table.Entries[1]);
        Assert.Equal(CrossReferenceEntry.InUse(builder.ObjectOffsets[3], 2), table.Entries[3]);
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
        Assert.Equal(4L, Assert.IsType<PdfInteger>(table.Trailer[PdfNames.Size]).Value);
        Assert.False(table.IsRepaired);
        var section = Assert.Single(table.Sections);
        Assert.False(section.IsStream);
        Assert.Equal(builder.CrossReferenceOffsets[0], section.Offset);
    }

    /// <summary>
    ///     Proves that the classic-table fixture is read with the offsets written in its table.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_ClassicFixture_LocatesObjects()
    {
        // Arrange: the hand-authored classic fixture
        var data = FixtureLoader.Load("classic-xref-single-page.pdf");

        // Act: read the cross-reference data
        var table = CrossReferenceReader.Read(data);

        // Assert: the three objects at their table offsets
        Assert.Equal(9L, table.Entries[1].Offset);
        Assert.Equal(58L, table.Entries[2].Offset);
        Assert.Equal(139L, table.Entries[3].Offset);
        Assert.Equal(186L, table.Sections[0].Offset);
    }

    /// <summary>
    ///     Proves that classic entries are read with each two-byte end-of-line form.
    /// </summary>
    /// <param name="endOfLine">The end-of-line after each entry.</param>
    [Theory]
    [InlineData("\r\n")]
    [InlineData(" \n")]
    [InlineData(" \r")]
    public void CrossReferenceReader_Read_EntryEndOfLineForms_ReadsEntries(string endOfLine)
    {
        // Arrange: a classic table written with the end-of-line form
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ClassicXref("/Root 1 0 R", new PdfTestXrefOptions { EntryEndOfLine = endOfLine });

        // Act: read the cross-reference data
        var table = CrossReferenceReader.Read(builder.Build());

        // Assert: both objects are located
        Assert.Equal(builder.ObjectOffsets[1], table.Entries[1].Offset);
        Assert.Equal(builder.ObjectOffsets[2], table.Entries[2].Offset);
    }

    /// <summary>
    ///     Proves that a cross-reference stream locates direct and compressed objects, compressed or not.
    /// </summary>
    /// <param name="uncompressed">Whether the stream data is written without a filter.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CrossReferenceReader_Read_CrossReferenceStream_LocatesObjectsAndCompressedObjects(bool uncompressed)
    {
        // Arrange: direct objects, an object stream holding two objects, and the cross-reference stream
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ObjectStream(3, (4, "<< /Type /Page >>"), (5, "42"))
            .StreamXref(6, "/Root 1 0 R", new PdfTestXrefOptions { Uncompressed = uncompressed });

        // Act: read the cross-reference data
        var table = CrossReferenceReader.Read(builder.Build());

        // Assert: direct, compressed, and self entries, with the stream dictionary as trailer
        Assert.Equal(CrossReferenceEntry.InUse(builder.ObjectOffsets[1], 0), table.Entries[1]);
        Assert.Equal(CrossReferenceEntry.InUse(builder.ObjectOffsets[3], 0), table.Entries[3]);
        Assert.Equal(CrossReferenceEntry.Compressed(3, 0), table.Entries[4]);
        Assert.Equal(CrossReferenceEntry.Compressed(3, 1), table.Entries[5]);
        Assert.Equal(CrossReferenceEntry.InUse(builder.ObjectOffsets[6], 0), table.Entries[6]);
        Assert.Equal(CrossReferenceEntryType.Free, table.Entries[0].Type);
        Assert.Equal(PdfNames.XRef, table.Trailer[PdfNames.Type]);
        Assert.True(Assert.Single(table.Sections).IsStream);
    }

    /// <summary>
    ///     Proves that a cross-reference stream compressed with Brotli (the shape of a Brotli-Prototype file) locates its
    ///     objects, including those in a Brotli object stream.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_BrotliXrefStream_ReadsEntries()
    {
        // Arrange: direct objects, a Brotli object stream, and a Brotli cross-reference stream
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .BrotliObjectStream(3, (4, "<< /Type /Page >>"), (5, "42"))
            .StreamXref(6, "/Root 1 0 R", new PdfTestXrefOptions { Brotli = true });

        // Act: read the cross-reference data
        var table = CrossReferenceReader.Read(builder.Build());

        // Assert: direct, compressed, and self entries are located
        Assert.Equal(CrossReferenceEntry.InUse(builder.ObjectOffsets[1], 0), table.Entries[1]);
        Assert.Equal(CrossReferenceEntry.Compressed(3, 0), table.Entries[4]);
        Assert.Equal(CrossReferenceEntry.Compressed(3, 1), table.Entries[5]);
        Assert.Equal(CrossReferenceEntry.InUse(builder.ObjectOffsets[6], 0), table.Entries[6]);
        Assert.True(Assert.Single(table.Sections).IsStream);
    }

    /// <summary>
    ///     Proves that the cross-reference-stream fixture is read.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_StreamFixture_LocatesObjects()
    {
        // Arrange: the hand-authored cross-reference stream fixture
        var data = FixtureLoader.Load("xref-stream-single-page.pdf");

        // Act: read the cross-reference data
        var table = CrossReferenceReader.Read(data);

        // Assert: the four objects at their offsets
        Assert.Equal([9L, 58L, 139L, 186L], Enumerable.Range(1, 4).Select(number => table.Entries[number].Offset));
        Assert.True(table.Sections[0].IsStream);
    }

    /// <summary>
    ///     Proves that a hybrid file fills in, from its stream, the objects its classic table marks free.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_HybridFile_MergesStreamEntries()
    {
        // Arrange: object 3 lives in object stream 4, so the classic table marks it free
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ObjectStream(4, (3, "<< /Type /Page /Parent 2 0 R >>"))
            .HybridXref(5, "/Root 1 0 R");
        var data = builder.Build();

        // Act: read the cross-reference data
        var table = CrossReferenceReader.Read(data);

        // Assert: object 3 is compressed, the others direct, and the hybrid stream is recorded
        Assert.Equal(CrossReferenceEntry.Compressed(4, 0), table.Entries[3]);
        Assert.Equal(CrossReferenceEntry.InUse(builder.ObjectOffsets[4], 0), table.Entries[4]);
        var section = Assert.Single(table.Sections);
        Assert.False(section.IsStream);
        Assert.Equal(IndexOf(data, "5 0 obj"), section.HybridStreamOffset);
        Assert.Equal(section.HybridStreamOffset, Assert.IsType<PdfInteger>(table.Trailer[PdfNames.XRefStm]).Value);
    }

    /// <summary>
    ///     Proves that the hybrid fixture is read with its compressed object.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_HybridFixture_LocatesCompressedObject()
    {
        // Arrange: the hand-authored hybrid fixture
        var data = FixtureLoader.Load("hybrid-xref.pdf");

        // Act: read the cross-reference data
        var table = CrossReferenceReader.Read(data);

        // Assert: object 3 is compressed in stream 4
        Assert.Equal(CrossReferenceEntry.Compressed(4, 0), table.Entries[3]);
        Assert.Equal(277L, table.Sections[0].HybridStreamOffset);
    }

    /// <summary>
    ///     Proves that an incremental update's entries win over the original's.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_IncrementalUpdate_NewestEntryWins()
    {
        // Arrange: object 2 rewritten and object 3 added by an update
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, "(old)")
            .ClassicXref("/Root 1 0 R");
        var oldOffset = builder.ObjectOffsets[2];
        builder.Object(2, "(new)").Object(3, "(added)").ClassicXref("/Root 1 0 R");

        // Act: read the cross-reference data
        var table = CrossReferenceReader.Read(builder.Build());

        // Assert: the newest object 2, the added object, and the unchanged object 1
        Assert.NotEqual(oldOffset, table.Entries[2].Offset);
        Assert.Equal(builder.ObjectOffsets[2], table.Entries[2].Offset);
        Assert.Equal(builder.ObjectOffsets[3], table.Entries[3].Offset);
        Assert.Equal(builder.ObjectOffsets[1], table.Entries[1].Offset);
        Assert.Equal(2, table.Sections.Count);
    }

    /// <summary>
    ///     Proves that the chain is followed across classic tables and cross-reference streams.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_IncrementalUpdateMixedKinds_FollowsPrevChain()
    {
        // Arrange: a classic revision, a stream revision, and another classic revision
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ClassicXref("/Root 1 0 R")
            .Object(3, "(three)")
            .StreamXref(4, "/Root 1 0 R")
            .Object(5, "(five)")
            .ClassicXref("/Root 1 0 R");

        // Act: read the cross-reference data
        var table = CrossReferenceReader.Read(builder.Build());

        // Assert: objects from every revision, and the section kinds oldest first
        Assert.All([1, 2, 3, 4, 5], number => Assert.Equal(builder.ObjectOffsets[number], table.Entries[number].Offset));
        Assert.Equal([false, true, false], table.Sections.Select(section => section.IsStream));
    }

    /// <summary>
    ///     Proves that the revisions are recorded with their offsets, kinds, ends, and trailers.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_IncrementalUpdate_RecordsRevisions()
    {
        // Arrange: a classic original and a cross-reference stream update
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ClassicXref("/Root 1 0 R")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 /Changed true >>")
            .StreamXref(3, "/Root 1 0 R");
        var data = builder.Build();

        // Act: read the cross-reference data
        var table = CrossReferenceReader.Read(data);

        // Assert: both revisions in order, each ending after its %%EOF line
        Assert.Equal(builder.CrossReferenceOffsets, table.Sections.Select(section => section.Offset));
        Assert.Equal(builder.RevisionEndOffsets, table.Sections.Select(section => section.EndOffset));
        Assert.Equal(data.Length, table.Sections[1].EndOffset);
        Assert.Null(table.Sections[0].PreviousOffset);
        Assert.Equal(builder.CrossReferenceOffsets[0], table.Sections[1].PreviousOffset);
        Assert.Same(table.Trailer, table.Sections[1].Trailer);
        Assert.False(table.Sections[0].Trailer.ContainsKey(PdfNames.Prev));
    }

    /// <summary>
    ///     Proves that a revision without its own startxref line has an unknown end.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_RevisionWithoutEndMarker_ReportsUnknownEnd()
    {
        // Arrange: an original revision without startxref and %%EOF, then an update
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ClassicXref("/Root 1 0 R", new PdfTestXrefOptions { OmitStartXref = true })
            .Object(3, "(three)")
            .ClassicXref("/Root 1 0 R");

        // Act: read the cross-reference data
        var table = CrossReferenceReader.Read(builder.Build());

        // Assert: the original's end is unknown, the update's is known
        Assert.Equal(-1L, table.Sections[0].EndOffset);
        Assert.Equal(builder.RevisionEndOffsets[1], table.Sections[1].EndOffset);
    }

    /// <summary>
    ///     Proves that a /Prev chain that loops back ends instead of repeating.
    /// </summary>
    [Fact(Timeout = 10_000)]
    public async Task CrossReferenceReader_Read_PrevCycle_StopsAtRepeatedSection()
    {
        // Arrange: an update whose /Prev points at its own section
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ClassicXref("/Root 1 0 R")
            .Object(3, "(three)");
        var updateOffset = builder.Position;
        builder.ClassicXref("/Root 1 0 R", new PdfTestXrefOptions { Prev = updateOffset });
        var data = builder.Build();

        // Act: read the cross-reference data
        var table = await Task.Run(() => CrossReferenceReader.Read(data), TestContext.Current.CancellationToken);

        // Assert: the update is read once and the chain ends
        Assert.Equal(updateOffset, Assert.Single(table.Sections).Offset);
        Assert.Equal(builder.ObjectOffsets[3], table.Entries[3].Offset);
    }

    /// <summary>
    ///     Proves that a first subsection numbered from 1 that starts with the free-list head is renumbered.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_SubsectionStartsAtOne_CorrectsNumbering()
    {
        // Arrange: a table whose first subsection header says 1 instead of 0
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ClassicXref("/Root 1 0 R", new PdfTestXrefOptions { SubsectionStartsAtOne = true });

        // Act: read the cross-reference data
        var table = CrossReferenceReader.Read(builder.Build());

        // Assert: the objects are at their real numbers
        Assert.Equal(CrossReferenceEntryType.Free, table.Entries[0].Type);
        Assert.Equal(builder.ObjectOffsets[1], table.Entries[1].Offset);
        Assert.Equal(builder.ObjectOffsets[2], table.Entries[2].Offset);
    }

    /// <summary>
    ///     Proves that junk before the header, which shifts every offset, is corrected.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_JunkBeforeHeader_CorrectsOffsets()
    {
        // Arrange: a file whose offsets are relative to its header, preceded by junk
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ClassicXref("/Root 1 0 R");
        var junk = Encoding.ASCII.GetBytes("Content-Type: application/pdf\r\n\r\n");
        byte[] data = [.. junk, .. builder.Build()];

        // Act: find the header and read the cross-reference data
        var header = CrossReferenceReader.FindHeaderOffset(data);
        var table = CrossReferenceReader.Read(data);

        // Assert: every physical offset is shifted by the junk
        Assert.Equal(junk.Length, header);
        Assert.Equal(builder.ObjectOffsets[1] + junk.Length, table.Entries[1].Offset);
        Assert.Equal(builder.CrossReferenceOffsets[0] + junk.Length, table.Sections[0].Offset);
        Assert.Equal(builder.RevisionEndOffsets[0] + junk.Length, table.Sections[0].EndOffset);
    }

    /// <summary>
    ///     Proves that the reader reports the offset base it applied: the junk length for a file whose offsets
    ///     count from its header, and 0 for a normal file and for junk-prefixed data whose offsets are physical.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_OffsetConventions_ReportsOffsetBase()
    {
        // Arrange: the same file as written, behind junk, and with physical offsets behind junk
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ClassicXref("/Root 1 0 R");
        var junk = Encoding.ASCII.GetBytes("JUNK\n");
        var physical = new PdfTestFileBuilder("JUNK\n%PDF-1.7\n")
            .Object(1, Catalog)
            .Object(2, Pages)
            .ClassicXref("/Root 1 0 R")
            .Build();

        // Act: read each
        var normal = CrossReferenceReader.Read(builder.Build());
        byte[] shiftedData = [.. junk, .. builder.Build()];
        var shifted = CrossReferenceReader.Read(shiftedData);
        var physicalTable = CrossReferenceReader.Read(physical);

        // Assert: only the header-relative file has a base
        Assert.Equal(0, normal.OffsetBase);
        Assert.Equal(junk.Length, shifted.OffsetBase);
        Assert.Equal(0, physicalTable.OffsetBase);
    }

    /// <summary>
    ///     Proves that a subsection with fewer entries than declared ends at the trailer.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_ShortSubsection_StopsAtTrailer()
    {
        // Arrange: a subsection declaring five entries but holding two
        var builder = new PdfTestFileBuilder().Object(1, Catalog);
        var xref = builder.Position;
        builder.Raw($"xref\n0 5\n0000000000 65535 f\r\n{builder.ObjectOffsets[1]:D10} 00000 n\r\n");
        builder.Raw($"trailer\n<< /Size 2 /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");

        // Act: read the cross-reference data
        var table = CrossReferenceReader.Read(builder.Build());

        // Assert: the two entries are read
        Assert.Equal(2, table.Entries.Count);
        Assert.Equal(builder.ObjectOffsets[1], table.Entries[1].Offset);
    }

    /// <summary>
    ///     Proves that the entry limit counts the rows a classic table declares, not the unique object numbers, so a
    ///     table repeating the same object number cannot evade it.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_DuplicateRowsBeyondLimit_ThrowsPdfFormatException()
    {
        // Arrange: a table of five rows for only three object numbers (1 to 3, then 1 and 2 again), in two subsections
        var builder = new PdfTestFileBuilder().Object(1, Catalog);
        var xref = builder.Position;
        var row = $"{builder.ObjectOffsets[1]:D10} 00000 n\r\n";
        builder.Raw($"xref\n1 3\n{row}{row}{row}1 2\n{row}{row}");
        builder.Raw($"trailer\n<< /Size 2 /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        var data = builder.Build();

        // Act: read with a limit equal to the rows, and one row below
        var atLimit = CrossReferenceReader.Read(data, 5);
        var below = Assert.Throws<PdfFormatException>(() => CrossReferenceReader.Read(data, 4));

        // Assert: three unique entries are read at the limit of five rows, and the limit counts rows
        Assert.Equal(3, atLimit.Entries.Count);
        Assert.Contains("too many entries", below.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that in-use entries at offset 0 and stream entries of undefined type are read as free.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_UnusableEntries_ReadAsFree()
    {
        // Arrange: a classic entry at offset 0, and a stream row of type 7
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ClassicXref("/Root 1 0 R", new PdfTestXrefOptions { OffsetOverrides = new Dictionary<int, long> { [2] = 0 } });
        var stream = BuildManualStreamFile("/Type /XRef /Size 2 /W [1 1 1]", [0, 0, 0, 7, 9, 9]);

        // Act: read both files
        var classic = CrossReferenceReader.Read(builder.Build());
        var undefined = CrossReferenceReader.Read(stream);

        // Assert: both entries are free
        Assert.Equal(CrossReferenceEntryType.Free, classic.Entries[2].Type);
        Assert.Equal(CrossReferenceEntryType.Free, undefined.Entries[1].Type);
    }

    /// <summary>
    ///     Proves that a cross-reference stream whose length is indirect or wrong is delimited by endstream.
    /// </summary>
    /// <param name="length">The length text.</param>
    [Theory]
    [InlineData("9 0 R")]
    [InlineData("1")]
    public void CrossReferenceReader_Read_StreamWithUnusableLength_FindsEndstream(string length)
    {
        // Arrange: an uncompressed cross-reference stream with the length
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .StreamXref(3, "/Root 1 0 R", new PdfTestXrefOptions { Uncompressed = true, StreamLength = length });

        // Act: read the cross-reference data
        var table = CrossReferenceReader.Read(builder.Build());

        // Assert: the entries are read
        Assert.Equal(builder.ObjectOffsets[2], table.Entries[2].Offset);
    }

    /// <summary>
    ///     Proves that a missing, invalid, or misdirected startxref is reported.
    /// </summary>
    /// <param name="case">The defect: none, outside, header, or text.</param>
    [Theory]
    [InlineData("none")]
    [InlineData("outside")]
    [InlineData("header")]
    [InlineData("text")]
    public void CrossReferenceReader_Read_BadStartXref_ThrowsPdfFormatException(string @case)
    {
        // Arrange: a file with the defect
        var data = @case switch
        {
            "none" => FixtureLoader.Load("malformed-startxref.pdf"),
            "outside" => BuildSimpleFile(new PdfTestXrefOptions { StartXref = 999_999 }),
            "header" => BuildSimpleFile(new PdfTestXrefOptions { StartXref = 0 }),
            _ => PdfTestFileBuilder.Latin1("%PDF-1.7\nstartxref\nabc\n%%EOF\n"),
        };

        // Act / Assert: reading reports malformed input
        Assert.Throws<PdfFormatException>(() => CrossReferenceReader.Read(data));
    }

    /// <summary>
    ///     Proves that malformed classic tables and trailers are reported.
    /// </summary>
    /// <param name="table">The text from the xref keyword to the trailer dictionary.</param>
    [Theory]
    [InlineData("xref\n0 1\nabc 65535 f\r\ntrailer\n<< /Size 1 >>")]
    [InlineData("xref\n0 1\n0000000000 65535 x\r\ntrailer\n<< /Size 1 >>")]
    [InlineData("xref\nzero 1\ntrailer\n<< /Size 1 >>")]
    [InlineData("xref\n0 1\n0000000000 65535 f\r\ntrailer\n[1 2]")]
    [InlineData("xref\n0 1\n0000000000 65535 f\r\ntrailer\n<< /Size 1 /Prev (x) >>")]
    [InlineData("xref\n0 1\n0000000000 65535 f\r\ntrailer\n<< /Size 1 /XRefStm 999999 >>")]
    public void CrossReferenceReader_Read_MalformedClassicTable_ThrowsPdfFormatException(string table)
    {
        // Arrange: a file holding the table
        var builder = new PdfTestFileBuilder();
        var xref = builder.Position;
        builder.Raw($"{table}\nstartxref\n{xref}\n%%EOF\n");

        // Act / Assert: reading reports malformed input
        Assert.Throws<PdfFormatException>(() => CrossReferenceReader.Read(builder.Build()));
    }

    /// <summary>
    ///     Proves that malformed cross-reference streams are reported.
    /// </summary>
    /// <param name="dictionary">The stream dictionary entries.</param>
    /// <param name="rowCount">The number of three-byte rows of data.</param>
    [Theory]
    [InlineData("/Type /XRef /Size 5 /W [1 1 1]", 2)]
    [InlineData("/Type /XRef /Size 1 /W [1 1]", 1)]
    [InlineData("/Type /XRef /Size 1 /W [1 9 1]", 1)]
    [InlineData("/Type /XRef /Size 1 /W [0 0 0]", 1)]
    [InlineData("/Type /XRef /Size 1 /W [1 -1 1]", 1)]
    [InlineData("/Type /XRef /W [1 1 1]", 1)]
    [InlineData("/Type /XRef /Size 1 /W [1 1 1] /Index [0]", 1)]
    [InlineData("/Type /XRef /Size 1 /W [1 1 1] /Index [2147483647 2]", 2)]
    [InlineData("/Type /ObjStm /Size 1 /W [1 1 1]", 1)]
    [InlineData("/Type /XRef /Size 1 /W [1 1 1] /Filter /Unknown", 1)]
    [InlineData("/Type /XRef /Size 1 /W [1 1 1] /Filter /DCTDecode", 1)]
    [InlineData("/Type /XRef /Size 1 /W [1 1 1] /Filter 5 0 R", 1)]
    [InlineData("/Type /XRef /Size 9000000 /W [1 0 0]", 1)]
    public void CrossReferenceReader_Read_MalformedStream_ThrowsPdfFormatException(string dictionary, int rowCount)
    {
        // Arrange: a file holding the stream with zeroed rows
        var data = BuildManualStreamFile(dictionary, new byte[rowCount * 3]);

        // Act / Assert: reading reports malformed input
        Assert.Throws<PdfFormatException>(() => CrossReferenceReader.Read(data));
    }

    /// <summary>
    ///     Proves that an <c>/Index</c> range whose start is near the 64-bit limit is refused, rather than
    ///     wrapping around in the range check and producing negative object numbers.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_IndexStartNearInt64Max_ThrowsPdfFormatException()
    {
        // Arrange: a range starting at long.MaxValue with two entries, whose last number wraps past 2^63
        var data = BuildManualStreamFile(
            "/Type /XRef /Size 1 /W [1 1 1] /Index [9223372036854775807 2]",
            new byte[6]);

        // Act: read the file
        var exception = Assert.Throws<PdfFormatException>(() => CrossReferenceReader.Read(data));

        // Assert: the /Index entry is reported as invalid
        Assert.Contains("/Index", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the limit on the entries of one section is a parameter of the reader: a classic table and a
    ///     cross-reference stream with exactly as many entries as the limit are read, one more is refused, and the
    ///     default allows the documented 8,388,608.
    /// </summary>
    [Fact]
    public void CrossReferenceReader_Read_EntryLimitParameter_RefusesOnlyBeyondLimit()
    {
        // Arrange: a classic table of three entries (the free head and two objects) and a stream of three entries
        var classic = BuildSimpleFile(new PdfTestXrefOptions());
        var stream = BuildManualStreamFile("/Type /XRef /Size 3 /W [1 1 1]", new byte[9]);

        // Act: read each with a limit equal to its entries, and one entry below
        var classicAtLimit = CrossReferenceReader.Read(classic, 3);
        var streamAtLimit = CrossReferenceReader.Read(stream, 3);
        var classicBelow = Assert.Throws<PdfFormatException>(() => CrossReferenceReader.Read(classic, 2));
        var streamBelow = Assert.Throws<PdfFormatException>(() => CrossReferenceReader.Read(stream, 2));

        // Assert: the limit decides, and the default is the documented one
        Assert.Equal(3, classicAtLimit.Entries.Count);
        Assert.Equal(3, streamAtLimit.Entries.Count);
        Assert.Contains("too many entries", classicBelow.Message, StringComparison.Ordinal);
        Assert.Contains("too many entries", streamBelow.Message, StringComparison.Ordinal);
        Assert.Equal(8_388_608, CrossReferenceReader.MaxEntriesPerSection);
        Assert.Equal(3, CrossReferenceReader.Read(classic).Entries.Count);
    }

    /// <summary>
    ///     Builds a well-formed two-object file with a classic table.
    /// </summary>
    /// <param name="options">The options for the table.</param>
    /// <returns>The file bytes.</returns>
    private static byte[] BuildSimpleFile(PdfTestXrefOptions options) =>
        new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ClassicXref("/Root 1 0 R", options)
            .Build();

    /// <summary>
    ///     Builds a file whose only section is a hand-written, uncompressed cross-reference stream object 1.
    /// </summary>
    /// <param name="dictionary">The stream dictionary entries, without <c>/Length</c>.</param>
    /// <param name="rows">The stream data.</param>
    /// <returns>The file bytes.</returns>
    private static byte[] BuildManualStreamFile(string dictionary, byte[] rows)
    {
        var builder = new PdfTestFileBuilder();
        var offset = builder.Position;
        builder.Raw($"1 0 obj\n<< {dictionary} /Length {rows.Length} >>\nstream\n");
        builder.Raw(rows);
        builder.Raw($"\nendstream\nendobj\nstartxref\n{offset}\n%%EOF\n");
        return builder.Build();
    }

    /// <summary>
    ///     Finds ISO 8859-1 text in file bytes.
    /// </summary>
    /// <param name="data">The file bytes.</param>
    /// <param name="text">The text.</param>
    /// <returns>The offset of the first occurrence.</returns>
    private static long IndexOf(byte[] data, string text) => data.AsSpan().IndexOf(PdfTestFileBuilder.Latin1(text));
}
