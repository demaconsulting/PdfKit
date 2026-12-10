using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit.Core.Tests.Parsing;

/// <summary>
///     Unit tests for the <see cref="CrossReferenceRepair"/> class.
/// </summary>
/// <remarks>
///     Damaged files come from the independent <see cref="PdfTestFileBuilder"/> and the hand-authored repair
///     fixtures. The object-stream callback is implemented in the test with the real parser and object stream
///     reader, the way the object store implements it.
/// </remarks>
public class CrossReferenceRepairTests
{
    /// <summary>
    ///     The catalog body used by the synthetic files.
    /// </summary>
    private const string Catalog = "<< /Type /Catalog /Pages 2 0 R >>";

    /// <summary>
    ///     Proves that a file without cross-reference data is rebuilt from its objects, with the catalog as root.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_FileWithoutCrossReference_LocatesObjects()
    {
        // Arrange: the fixture with objects but no table, trailer, or startxref
        var data = FixtureLoader.Load("malformed-startxref.pdf");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(data);

        // Assert: the three objects, the catalog as root, and the repaired flag
        Assert.Equal([9L, 58L, 139L], Enumerable.Range(1, 3).Select(number => table.Entries[number].Offset));
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfName.Root]);
        Assert.Equal(4L, Assert.IsType<PdfInteger>(table.Trailer[PdfName.Size]).Value);
        Assert.True(table.IsRepaired);
        Assert.Empty(table.Sections);
    }

    /// <summary>
    ///     Proves that a later definition of an object wins and the trailers are merged newest first.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_IncrementalUpdate_LaterDefinitionWinsAndTrailersMerge()
    {
        // Arrange: object 2 redefined by an update; /Info only in the original trailer
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, "(old)")
            .Object(3, "<< /Title (t) >>")
            .ClassicXref("/Root 1 0 R /Info 3 0 R /ID [<01> <02>]")
            .Object(2, "(new)")
            .ClassicXref("/Root 1 0 R /ID [<03> <04>]");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(builder.Build());

        // Assert: the newest object 2 and a trailer combining both
        Assert.Equal(builder.ObjectOffsets[2], table.Entries[2].Offset);
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfName.Root]);
        Assert.Equal(new PdfReference(3, 0), table.Trailer[PdfName.Info]);
        Assert.Equal(3, Assert.IsType<PdfString>(Assert.IsType<PdfArray>(table.Trailer[PdfName.ID])[0]).Bytes.Span[0]);
    }

    /// <summary>
    ///     Proves that object and trailer markers inside stream data and strings are not mistaken for real ones.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_MarkersInsideStreamsAndStrings_AreIgnored()
    {
        // Arrange: a stream and a string that contain an object header and a trailer
        var decoy = "9 0 obj (fake) endobj trailer << /Root 9 0 R >>";
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Stream(2, string.Empty, Encoding.ASCII.GetBytes(decoy))
            .Object(3, $"({decoy})")
            .Raw("x1 0 obj endobj obj\n");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(builder.Build());

        // Assert: only the real objects, and the real catalog as root
        Assert.Equal([1, 2, 3], table.Entries.Keys.Order());
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfName.Root]);
    }

    /// <summary>
    ///     Proves that the stream-noise fixture, whose stream data is not valid PDF syntax, is scanned.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_StreamNoiseFixture_LocatesObjects()
    {
        // Arrange: the fixture whose stream holds bytes that are not valid tokens
        var data = FixtureLoader.Load("linear-scan-stream-noise.pdf");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(data);

        // Assert: all four objects
        Assert.Equal([1, 2, 3, 4], table.Entries.Keys.Order());
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfName.Root]);
    }

    /// <summary>
    ///     Proves that a stream with a wrong length does not hide the objects that follow it.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_StreamWithWrongLength_LocatesFollowingObjects()
    {
        // Arrange: a stream declaring a length far beyond its data, followed by another object
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Stream(2, string.Empty, Encoding.ASCII.GetBytes("abc"), length: "99999")
            .Object(3, "(after)");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(builder.Build());

        // Assert: both objects at their offsets
        Assert.Equal(builder.ObjectOffsets[2], table.Entries[2].Offset);
        Assert.Equal(builder.ObjectOffsets[3], table.Entries[3].Offset);
    }

    /// <summary>
    ///     Proves that without a trailer the last catalog becomes the root, and a trailer naming a missing object is
    ///     overridden.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_NoUsableTrailer_UsesLastCatalog()
    {
        // Arrange: two catalogs without a trailer; and a trailer naming a missing root
        var withoutTrailer = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(5, Catalog, generation: 1)
            .Build();
        var missingRoot = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Raw("trailer\n<< /Root 7 0 R >>\n")
            .Build();

        // Act: scan both files
        var first = CrossReferenceRepair.Scan(withoutTrailer);
        var second = CrossReferenceRepair.Scan(missingRoot);

        // Assert: the last catalog, with its generation, and the existing catalog
        Assert.Equal(new PdfReference(5, 1), first.Trailer[PdfName.Root]);
        Assert.Equal(new PdfReference(1, 0), second.Trailer[PdfName.Root]);
    }

    /// <summary>
    ///     Proves that a cross-reference stream dictionary serves as a trailer and object streams are recorded.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_StreamTrailerAndObjectStream_AreRecorded()
    {
        // Arrange: a file whose only trailer is a cross-reference stream, holding an object stream
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .ObjectStream(3, (2, "<< /Type /Pages /Kids [] /Count 0 >>"))
            .StreamXref(4, "/Root 1 0 R /Info 9 0 R", new PdfTestXrefOptions { StartXref = 5 });

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(builder.Build());

        // Assert: the stream's trailer entries and the object stream
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfName.Root]);
        Assert.Equal(new PdfReference(9, 0), table.Trailer[PdfName.Info]);
        Assert.Equal([new PdfObjectId(3, 0)], table.ObjectStreamIds);
        Assert.False(table.Entries.ContainsKey(2));
    }

    /// <summary>
    ///     Proves that the objects of an object stream are added, as in the object-stream repair fixture.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_AddObjectStreams_ObjectStream_AddsCompressedObjects()
    {
        // Arrange: the fixture whose page lives in object stream 5 and that has no table
        var data = FixtureLoader.Load("object-stream-linear-scan-fallback.pdf");
        var scanned = CrossReferenceRepair.Scan(data);

        // Act: add the object streams
        var table = CrossReferenceRepair.AddObjectStreams(scanned, id => OpenObjectStream(data, scanned, id));

        // Assert: object 3 is compressed in stream 5, the others are unchanged
        Assert.Equal(CrossReferenceEntry.Compressed(5, 0), table.Entries[3]);
        Assert.Equal(scanned.Entries[4], table.Entries[4]);
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfName.Root]);
        Assert.True(table.IsRepaired);
    }

    /// <summary>
    ///     Proves that a catalog found only inside an object stream becomes the root.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_AddObjectStreams_CompressedCatalog_SetsRoot()
    {
        // Arrange: a file whose catalog and page tree are both compressed, with no trailer
        var data = new PdfTestFileBuilder()
            .ObjectStream(3, (1, Catalog), (2, "<< /Type /Pages /Kids [] /Count 0 >>"))
            .Build();
        var scanned = CrossReferenceRepair.Scan(data);

        // Act: add the object streams
        var table = CrossReferenceRepair.AddObjectStreams(scanned, id => OpenObjectStream(data, scanned, id));

        // Assert: the compressed catalog is the root; the scanned trailer is unchanged
        Assert.False(scanned.Trailer.ContainsKey(PdfName.Root));
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfName.Root]);
        Assert.Equal(CrossReferenceEntry.Compressed(3, 1), table.Entries[2]);
    }

    /// <summary>
    ///     Proves that the object streams are opened once to register their objects, and opened again one at a
    ///     time only when a compressed catalog must be searched for, so no decoded stream is kept between openings.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_AddObjectStreams_CatalogSearch_ReopensStreamsOneAtATime()
    {
        // Arrange: two object streams, the second holding the catalog; one file has a direct catalog as well
        var compressedOnly = new PdfTestFileBuilder()
            .ObjectStream(3, (4, "(four)"))
            .ObjectStream(5, (1, Catalog), (2, "<< /Type /Pages /Kids [] /Count 0 >>"))
            .Build();
        var withDirectCatalog = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .ObjectStream(3, (4, "(four)"))
            .ObjectStream(5, (2, "<< /Type /Pages /Kids [] /Count 0 >>"))
            .Build();
        var compressedScan = CrossReferenceRepair.Scan(compressedOnly);
        var directScan = CrossReferenceRepair.Scan(withDirectCatalog);
        var compressedOpened = new List<int>();
        var directOpened = new List<int>();

        // Act: add the object streams, recording every opening
        var compressedTable = CrossReferenceRepair.AddObjectStreams(compressedScan, id =>
        {
            compressedOpened.Add(id.Number);
            return OpenObjectStream(compressedOnly, compressedScan, id);
        });
        CrossReferenceRepair.AddObjectStreams(directScan, id =>
        {
            directOpened.Add(id.Number);
            return OpenObjectStream(withDirectCatalog, directScan, id);
        });

        // Assert: registration opens each stream once in file order; only the catalog search opens them again
        Assert.Equal([3, 5, 3, 5], compressedOpened);
        Assert.Equal(new PdfReference(1, 0), compressedTable.Trailer[PdfName.Root]);
        Assert.Equal([3, 5], directOpened);
    }

    /// <summary>
    ///     Proves that the file position decides between a direct and a compressed version of an object.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_AddObjectStreams_DirectAndCompressedVersions_LaterWins()
    {
        // Arrange: object 5 direct then compressed; object 4 compressed then direct
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(5, "(old five)")
            .ObjectStream(6, (5, "(new five)"), (4, "(old four)"))
            .Object(4, "(new four)");
        var data = builder.Build();
        var scanned = CrossReferenceRepair.Scan(data);

        // Act: add the object streams
        var table = CrossReferenceRepair.AddObjectStreams(scanned, id => OpenObjectStream(data, scanned, id));

        // Assert: the compressed five and the direct four
        Assert.Equal(CrossReferenceEntry.Compressed(6, 0), table.Entries[5]);
        Assert.Equal(CrossReferenceEntry.InUse(builder.ObjectOffsets[4], 0), table.Entries[4]);
    }

    /// <summary>
    ///     Proves that an object stream that cannot be opened is skipped.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_AddObjectStreams_UnreadableStream_IsSkipped()
    {
        // Arrange: a file with an object stream, and callbacks that fail or find nothing
        var data = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .ObjectStream(3, (2, "(two)"))
            .Build();
        var scanned = CrossReferenceRepair.Scan(data);

        // Act: add the object streams through failing callbacks
        var failing = CrossReferenceRepair.AddObjectStreams(scanned, _ => throw new PdfFormatException("damaged"));
        var missing = CrossReferenceRepair.AddObjectStreams(scanned, _ => null);

        // Assert: nothing is added
        Assert.False(failing.Entries.ContainsKey(2));
        Assert.False(missing.Entries.ContainsKey(2));
        Assert.Equal(scanned.Entries.Count, failing.Entries.Count);
    }

    /// <summary>
    ///     Proves that a trailer root naming an existing object that is not a catalog does not suppress the
    ///     discovery of the real compressed catalog.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_AddObjectStreams_RootNamesNonCatalog_UsesCompressedCatalog()
    {
        // Arrange: object 1 is a page tree, named as root by the trailer, while the catalog is compressed
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Pages /Kids [] /Count 0 >>")
            .ObjectStream(3, (2, Catalog))
            .Raw("trailer\n<< /Root 1 0 R >>\n")
            .Build();
        var scanned = CrossReferenceRepair.Scan(data);

        // Act: add the object streams
        var table = CrossReferenceRepair.AddObjectStreams(scanned, id => OpenObjectStream(data, scanned, id));

        // Assert: the compressed catalog replaces the non-catalog root; the scanned trailer is unchanged
        Assert.Equal(new PdfReference(1, 0), scanned.Trailer[PdfName.Root]);
        Assert.Equal(new PdfReference(2, 0), table.Trailer[PdfName.Root]);
    }

    /// <summary>
    ///     Proves that a trailer root naming a compressed catalog is kept.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_AddObjectStreams_RootNamesCompressedCatalog_KeepsRoot()
    {
        // Arrange: two compressed catalogs, the trailer naming the first
        var data = new PdfTestFileBuilder()
            .ObjectStream(3, (1, Catalog), (2, Catalog))
            .Raw("trailer\n<< /Root 1 0 R >>\n")
            .Build();
        var scanned = CrossReferenceRepair.Scan(data);

        // Act: add the object streams
        var table = CrossReferenceRepair.AddObjectStreams(scanned, id => OpenObjectStream(data, scanned, id));

        // Assert: the named catalog stays the root
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfName.Root]);
    }

    /// <summary>
    ///     Proves that a file without any object is reported.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_NoObjects_ThrowsPdfFormatException()
    {
        // Arrange: a header and junk only
        var data = PdfTestFileBuilder.Latin1("%PDF-1.7\nthis is not a PDF obj\ntrailer\n<< >>\n");

        // Act / Assert: scanning reports malformed input
        Assert.Throws<PdfFormatException>(() => CrossReferenceRepair.Scan(data));
    }

    /// <summary>
    ///     Proves that random noise around objects is scanned to the end without failing.
    /// </summary>
    [Fact(Timeout = 30_000)]
    public async Task CrossReferenceRepair_Scan_RandomNoiseAroundObjects_LocatesObjects()
    {
        // Arrange: deterministic random bytes around two objects
        var random = new Random(20_240_101);
        var noise = new byte[256 * 1024];
        random.NextBytes(noise);
        var builder = new PdfTestFileBuilder()
            .Raw(noise[..(noise.Length / 2)])
            .Raw("\n")
            .Object(1, Catalog)
            .Raw(noise[(noise.Length / 2)..])
            .Raw("\n")
            .Object(2, "(end)");
        var data = builder.Build();

        // Act: scan the file
        var table = await Task.Run(() => CrossReferenceRepair.Scan(data), TestContext.Current.CancellationToken);

        // Assert: both objects are found
        Assert.Equal(builder.ObjectOffsets[1], table.Entries[1].Offset);
        Assert.Equal(builder.ObjectOffsets[2], table.Entries[2].Offset);
    }

    /// <summary>
    ///     Opens an object stream the way the object store does: parse it at its entry and read it.
    /// </summary>
    /// <param name="data">The file data.</param>
    /// <param name="table">The scanned table.</param>
    /// <param name="id">The object stream identity.</param>
    /// <returns>The reader.</returns>
    private static ObjectStreamReader OpenObjectStream(byte[] data, CrossReferenceTable table, PdfObjectId id)
    {
        var parsed = new ObjectParser(new Lexer(data, (int)table.Entries[id.Number].Offset)).ParseIndirectObject(id.Number);
        return new ObjectStreamReader(id, Assert.IsType<PdfStream>(parsed.Value));
    }
}
