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
    ///     The objects 1 to 4 of the repair repro from the issue (a catalog, a page tree, a page, and its content
    ///     stream), without cross-reference data and trailer.
    /// </summary>
    private const string ReproObjects =
        "%PDF-1.7\n" +
        "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n" +
        "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 100 100] >>\nendobj\n" +
        "3 0 obj\n<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>\nendobj\n" +
        "4 0 obj\n<< /Length 16 >>\nstream\n10 10 40 40 re f\nendstream\nendobj\n";

    /// <summary>
    ///     Proves that the scan finds objects whose generation numbers are out of range (past 2<sup>64</sup>, and 233245),
    ///     with generation 0 and a record of each clamp, so that a reference to generation 0 resolves.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_OverflowingGeneration_FindsObjectWithGenerationZero()
    {
        // Arrange: the shape of the pdf.js file poppler-85140-0.pdf
        var data = LenientOpeningTestFiles.BadCountAndOverflowingGeneration();

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(data);

        // Assert: objects 3 and 4 are found with generation 0, and both clamps are recorded with the generation as written
        Assert.Equal(0, table.Entries[3].Generation);
        Assert.Equal(0, table.Entries[4].Generation);
        Assert.Equal(
            [("3", "18446744073709551616"), ("4", "233245")],
            table.ClampedGenerations.Select(clamp => (clamp.Id.Number.ToString(System.Globalization.CultureInfo.InvariantCulture), clamp.WrittenGeneration)));
        Assert.All(table.ClampedGenerations, clamp => Assert.Equal(0, clamp.Id.Generation));
        Assert.Equal(0, table.UnrecordedClampedGenerations);
        Assert.Equal(
            (long)Encoding.ASCII.GetString(data).IndexOf("3 18446744073709551616 obj", StringComparison.Ordinal),
            table.ClampedGenerations[0].Offset);
    }

    /// <summary>
    ///     Proves that the clamped generations are capped like the notes, with the rest counted.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_ManyClampedGenerations_RecordsCapped()
    {
        // Arrange: 150 objects with a generation number out of range
        var builder = new PdfTestFileBuilder().Object(1, Catalog);
        for (var number = 2; number < 152; number++)
        {
            builder.Raw($"{number} 99999 obj\n(v)\nendobj\n");
        }

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(builder.Build());

        // Assert: 100 records and 50 beyond them
        Assert.Equal(100, table.ClampedGenerations.Count);
        Assert.Equal(50, table.UnrecordedClampedGenerations);
    }

    /// <summary>
    ///     Proves that a generation number that is not a run of digits is not taken for an object header.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_GenerationNotDigits_FindsNoObject()
    {
        // Arrange: a catalog and a "header" whose generation is a decimal number
        var data = Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj\n" + Catalog + "\nendobj\n3 1.5 obj\n(x)\nendobj\n");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(data);

        // Assert: only object 1, and no clamp
        Assert.Equal([1], table.Entries.Keys);
        Assert.Empty(table.ClampedGenerations);
    }

    /// <summary>
    ///     Proves that the scan records the tops of page trees (a <c>/Type /Pages</c> node without a <c>/Parent</c>)
    ///     by their newest definition, and the <c>/Root</c> that the newest trailer declares, as written.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_PageTreeTopsAndDeclaredRoot_AreRecorded()
    {
        // Arrange: a top (3), an inner node (4), a top that a later definition turns into a string (5), a top (6), and two trailers
        var data = Encoding.ASCII.GetBytes(
            "%PDF-1.7\n" +
            "1 0 obj\n<< /Creator (x) >>\nendobj\n" +
            "3 0 obj\n<< /Type /Pages /Kids [4 0 R] /Count 1 >>\nendobj\n" +
            "4 0 obj\n<< /Type /Pages /Parent 3 0 R /Kids [] /Count 0 >>\nendobj\n" +
            "5 0 obj\n<< /Type /Pages /Kids [] /Count 0 >>\nendobj\n" +
            "6 0 obj\n<< /Type /Pages /Kids [] /Count 0 >>\nendobj\n" +
            "5 0 obj\n(not a page tree)\nendobj\n" +
            "trailer\n<< /Root 1 0 R >>\n" +
            "trailer\n<< /Root << /Pages 3 0 R >> >>\n");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(data);

        // Assert: the tops in file order, without the inner node and the replaced one, and the newest declared root
        Assert.Equal([new PdfObjectId(3, 0), new PdfObjectId(6, 0)], table.PageRootIds);
        var declared = Assert.IsType<PdfDictionary>(table.DeclaredRoot);
        Assert.Equal(new PdfReference(3, 0), declared[PdfNames.Pages]);
    }

    /// <summary>
    ///     Proves that a file without a trailer has no declared root.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_NoTrailer_HasNoDeclaredRoot()
    {
        // Arrange: objects and no trailer
        var data = Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj\n" + Catalog + "\nendobj\n");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(data);

        // Assert: no declared root, and no page tree tops
        Assert.Null(table.DeclaredRoot);
        Assert.Empty(table.PageRootIds);
    }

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
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
        Assert.Equal(4L, Assert.IsType<PdfInteger>(table.Trailer[PdfNames.Size]).Value);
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
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
        Assert.Equal(new PdfReference(3, 0), table.Trailer[PdfNames.Info]);
        Assert.Equal(3, Assert.IsType<PdfString>(Assert.IsType<PdfArray>(table.Trailer[PdfNames.ID])[0]).Bytes.Span[0]);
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
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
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
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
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
        Assert.Equal(new PdfReference(5, 1), first.Trailer[PdfNames.Root]);
        Assert.Equal(new PdfReference(1, 0), second.Trailer[PdfNames.Root]);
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
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
        Assert.Equal(new PdfReference(9, 0), table.Trailer[PdfNames.Info]);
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
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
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
        Assert.False(scanned.Trailer.ContainsKey(PdfNames.Root));
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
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
        Assert.Equal(new PdfReference(1, 0), compressedTable.Trailer[PdfNames.Root]);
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
        Assert.Equal(new PdfReference(1, 0), scanned.Trailer[PdfNames.Root]);
        Assert.Equal(new PdfReference(2, 0), table.Trailer[PdfNames.Root]);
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
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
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
    ///     Proves that a repaired plain file takes no <c>/Encrypt</c> from an older trailer.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_OlderTrailerEncrypt_NotCarried()
    {
        // Arrange: the verbatim repro of the issue: the first trailer names /Encrypt, the last does not
        var data = PdfTestFileBuilder.Latin1(
            ReproObjects +
            "5 0 obj\n<< /Filter /Standard /V 1 /R 2 /O <0102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f20> " +
            "/U <b9317c04dee95da5dad9f8e94606bdb3bc98edca8855406d46702300303a3cee> /P -4 >>\nendobj\n" +
            "trailer\n<< /Size 6 /Root 1 0 R /Encrypt 5 0 R /ID [<000102030405060708090a0b0c0d0e0f> <000102030405060708090a0b0c0d0e0f>] >>\n" +
            "trailer\n<< /Size 6 /Root 1 0 R /ID [<000102030405060708090a0b0c0d0e0f> <000102030405060708090a0b0c0d0e0f>] >>\n" +
            "%%EOF\n");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(data);

        // Assert: the root and ID of the newest trailer, but no encryption
        Assert.False(table.Trailer.ContainsKey(PdfNames.Encrypt));
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
        Assert.True(table.Trailer.ContainsKey(PdfNames.ID));
    }

    /// <summary>
    ///     Proves that the <c>/Encrypt</c> and <c>/ID</c> of the trailer that names the root are carried together.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_ChosenTrailerEncrypt_CarriedWithItsId()
    {
        // Arrange: an older trailer with another ID, and the newest trailer with /Encrypt and its own /ID
        var data = PdfTestFileBuilder.Latin1(
            ReproObjects +
            "5 0 obj\n<< /Filter /Standard >>\nendobj\n" +
            "trailer\n<< /Size 6 /Root 1 0 R /ID [<aa> <aa>] >>\n" +
            "trailer\n<< /Size 6 /Root 1 0 R /Encrypt 5 0 R /ID [<bb> <bb>] >>\n");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(data);

        // Assert: both come from the newest trailer
        Assert.Equal(new PdfReference(5, 0), table.Trailer[PdfNames.Encrypt]);
        var id = Assert.IsType<PdfArray>(table.Trailer[PdfNames.ID]);
        Assert.Equal(0xBB, Assert.IsType<PdfString>(id[0]).Bytes.Span[0]);
    }

    /// <summary>
    ///     Proves that when an older trailer supplies the root, its <c>/Encrypt</c> is the one used.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_RootFromOlderTrailer_TakesEncryptFromThatTrailer()
    {
        // Arrange: the newest trailer names a missing root, so the older trailer is chosen for /Root
        var data = PdfTestFileBuilder.Latin1(
            ReproObjects +
            "5 0 obj\n<< /Filter /Standard >>\nendobj\n" +
            "trailer\n<< /Size 6 /Root 1 0 R /Encrypt 5 0 R /ID [<aa> <aa>] >>\n" +
            "trailer\n<< /Size 6 /Root 99 0 R /ID [<bb> <bb>] >>\n");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(data);

        // Assert: encryption and ID come from the trailer that supplied the root
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
        Assert.Equal(new PdfReference(5, 0), table.Trailer[PdfNames.Encrypt]);
        var id = Assert.IsType<PdfArray>(table.Trailer[PdfNames.ID]);
        Assert.Equal(0xAA, Assert.IsType<PdfString>(id[0]).Bytes.Span[0]);
    }

    /// <summary>
    ///     Proves that decoy header text (a name, a comment, a string, or nothing) does not replace the real object.
    /// </summary>
    /// <param name="appended">The text appended after the four objects.</param>
    [Theory]
    [InlineData("5 0 obj\n<< /Note /3 0 obj << /Foo true >> >>\nendobj\n")]
    [InlineData("% 3 0 obj << /Foo true >>\n")]
    [InlineData("(3 0 obj << /Foo true >>)\n")]
    [InlineData("<33203020 6f626a3c3c>\n")]
    [InlineData("")]
    public void CrossReferenceRepair_Scan_DecoyHeaderText_KeepsRealObject(string appended)
    {
        // Arrange: the four real objects, the decoy text, and a trailer
        var data = PdfTestFileBuilder.Latin1(
            ReproObjects + appended + "trailer\n<< /Size 6 /Root 1 0 R >>\n%%EOF\n");

        // Act: scan the file and parse the page where the table says it is
        var table = CrossReferenceRepair.Scan(data);
        var page = new ObjectParser(new Lexer(data, (int)table.Entries[3].Offset)).ParseIndirectObject(3);

        // Assert: the page is the real one
        Assert.Equal(ReproObjects.IndexOf("3 0 obj", StringComparison.Ordinal), table.Entries[3].Offset);
        var dictionary = Assert.IsType<PdfDictionary>(page.Value);
        Assert.Equal(3, dictionary.Count);
        Assert.Equal(PdfNames.Page, dictionary.Get(PdfNames.Type));
        Assert.Empty(table.RepairNotes);
    }

    /// <summary>
    ///     Proves that a literal string spanning lines, with nested parentheses and escapes, hides a decoy header.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_MultilineStringBetweenObjects_HidesDecoyHeader()
    {
        // Arrange: a string with unescaped line breaks, a nested pair, and an escaped parenthesis holding a decoy
        var data = PdfTestFileBuilder.Latin1(
            ReproObjects +
            "(first line\n3 0 obj << /Foo true >> endobj\n(nested\n3 0 obj << /Bar true >>)\n\\)\n3 0 obj << /Baz true >>\nlast)\n" +
            "trailer\n<< /Size 6 /Root 1 0 R >>\n");

        // Act: scan the file and parse the page where the table says it is
        var table = CrossReferenceRepair.Scan(data);
        var page = new ObjectParser(new Lexer(data, (int)table.Entries[3].Offset)).ParseIndirectObject(3);

        // Assert: the real page, without a replacement note
        Assert.Equal(ReproObjects.IndexOf("3 0 obj", StringComparison.Ordinal), table.Entries[3].Offset);
        Assert.Equal(PdfNames.Page, Assert.IsType<PdfDictionary>(page.Value).Get(PdfNames.Type));
        Assert.Empty(table.RepairNotes);
    }

    /// <summary>
    ///     Proves that the <c>/ID</c> is taken only from the trailer that names the root.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_AnchorWithoutId_DoesNotBorrowOlderId()
    {
        // Arrange: an older trailer with an ID, and the newest (chosen) trailer without one
        var data = PdfTestFileBuilder.Latin1(
            ReproObjects +
            "trailer\n<< /Size 6 /Root 1 0 R /ID [<aa> <aa>] >>\n" +
            "trailer\n<< /Size 6 /Root 1 0 R >>\n");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(data);

        // Assert: no ID is carried
        Assert.False(table.Trailer.ContainsKey(PdfNames.ID));
    }

    /// <summary>
    ///     Proves that a comment between the generation number and <c>obj</c> does not hide the object.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_CommentBetweenGenerationAndObj_RegistersObject()
    {
        // Arrange: object 3 written as "3 0 % c" and "obj" on the next line
        var objects = ReproObjects.Replace("3 0 obj\n", "3 0 % c\nobj\n", StringComparison.Ordinal);
        var data = PdfTestFileBuilder.Latin1(objects + "trailer\n<< /Size 6 /Root 1 0 R >>\n");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(data);

        // Assert: the object is registered at the offset of its number
        Assert.Equal(objects.IndexOf("3 0 % c", StringComparison.Ordinal), table.Entries[3].Offset);
    }

    /// <summary>
    ///     Proves that a trailer keyword inside a comment, string, or name is not read as a trailer.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_DecoyTrailerInCommentOrString_IsIgnored()
    {
        // Arrange: decoy trailers in a comment, a string, and a name before the real trailer
        var data = PdfTestFileBuilder.Latin1(
            ReproObjects +
            "% trailer << /Root 3 0 R >>\n(trailer << /Root 3 0 R >>)\n/trailer\n" +
            "trailer\n<< /Size 6 /Root 1 0 R >>\n");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(data);

        // Assert: the real trailer's root
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
    }

    /// <summary>
    ///     Proves that unbalanced parentheses and angle brackets between objects do not hide later objects.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_UnbalancedParenthesisNoise_DoesNotHideObjects()
    {
        // Arrange: noise with opening delimiters that never close, longer than the string-skip window, and
        // delimiters whose partners are missing (the later objects hold only balanced strings of their own)
        var noise = "( < " + new string('x', 6000) + "\n";
        var builder = new PdfTestFileBuilder()
            .Raw(noise)
            .Raw("(\n")
            .Object(1, Catalog)
            .Raw("<\n")
            .Object(2, "(end)")
            .Raw(">\n");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(builder.Build());

        // Assert: both objects are found
        Assert.Equal(builder.ObjectOffsets[1], table.Entries[1].Offset);
        Assert.Equal(builder.ObjectOffsets[2], table.Entries[2].Offset);
    }

    /// <summary>
    ///     Proves that a long run of opening parentheses that never close costs look-ahead work linear in the file
    ///     size, and the objects before it are still found.
    /// </summary>
    /// <param name="unit">The text repeated 200,000 times after the objects.</param>
    [Theory]
    [InlineData("(")]
    [InlineData("(a")]
    public void CrossReferenceRepair_Scan_LongUnterminatedStringRun_LookaheadIsLinear(string unit)
    {
        // Arrange: the four real objects, then a run of unclosed parentheses and no cross-reference data
        var run = string.Concat(Enumerable.Repeat(unit, 200_000));
        var data = PdfTestFileBuilder.Latin1(ReproObjects + run + "\n%%EOF\n");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(data, out var failedLookaheadBytes);

        // Assert: the work spent on failed look-ahead scans is bounded by a small multiple of the file size, and
        // the objects are found
        Assert.True(
            failedLookaheadBytes <= (3L * data.Length) + (2L * 1024 * 1024),
            $"{failedLookaheadBytes} bytes of failed look-ahead for {data.Length} bytes of data");
        Assert.Equal([1, 2, 3, 4], table.Entries.Keys.Order());
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
    }

    /// <summary>
    ///     Proves that a string that closes is skipped without counting against the look-ahead budget, however many
    ///     there are.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_ManyClosedStrings_NoFailedLookahead()
    {
        // Arrange: the four real objects, then 50,000 balanced strings
        var data = PdfTestFileBuilder.Latin1(
            ReproObjects + string.Concat(Enumerable.Repeat("(a(b)c)\n", 50_000)) + "trailer\n<< /Size 6 /Root 1 0 R >>\n");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(data, out var failedLookaheadBytes);

        // Assert: no look-ahead failed, and the root is the catalog
        Assert.Equal(0, failedLookaheadBytes);
        Assert.Equal(new PdfReference(1, 0), table.Trailer[PdfNames.Root]);
    }

    /// <summary>
    ///     Proves that trailers naming the same root but disagreeing on <c>/Encrypt</c> are reported by the table,
    ///     and that agreeing trailers are not.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_TrailersDisagreeOnEncrypt_FlagsConflict()
    {
        // Arrange: one file whose trailers disagree on /Encrypt and one whose trailers agree
        var disagree = PdfTestFileBuilder.Latin1(
            ReproObjects + "5 0 obj\n<< /Filter /Standard >>\nendobj\n" +
            "trailer\n<< /Size 6 /Root 1 0 R /Encrypt 5 0 R >>\ntrailer\n<< /Size 6 /Root 1 0 R >>\n");
        var agree = PdfTestFileBuilder.Latin1(
            ReproObjects + "5 0 obj\n<< /Filter /Standard >>\nendobj\n" +
            "trailer\n<< /Size 6 /Root 1 0 R /Encrypt 5 0 R >>\ntrailer\n<< /Size 6 /Root 1 0 R /Encrypt 5 0 R >>\n");

        // Act: scan both files
        var conflicting = CrossReferenceRepair.Scan(disagree);
        var consistent = CrossReferenceRepair.Scan(agree);

        // Assert: only the first is flagged
        Assert.True(conflicting.HasConflictingEncrypt);
        Assert.False(consistent.HasConflictingEncrypt);
    }

    /// <summary>
    ///     Proves that a later definition replacing an earlier one is recorded as a repair note.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_LaterDefinition_RecordsRepairNote()
    {
        // Arrange: object 2 defined twice
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, "(old)")
            .Object(2, "(new)");

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(builder.Build());

        // Assert: one note naming the object and both offsets
        var note = Assert.Single(table.RepairNotes);
        Assert.Contains("Object 2", note, StringComparison.Ordinal);
        Assert.Contains(builder.ObjectOffsets[2].ToString(System.Globalization.CultureInfo.InvariantCulture), note, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the replaced-object notes are capped and summarized.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_ManyReplacements_NotesCapped()
    {
        // Arrange: object 2 defined 150 times, 149 replacements
        var builder = new PdfTestFileBuilder().Object(1, Catalog);
        for (var i = 0; i < 150; i++)
        {
            builder.Object(2, "(v)");
        }

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(builder.Build());

        // Assert: 100 notes and one summary of the other 49
        Assert.Equal(101, table.RepairNotes.Count);
        Assert.StartsWith("49 more", table.RepairNotes[^1], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the structured replacements are capped like the notes, with the rest counted.
    /// </summary>
    [Fact]
    public void CrossReferenceRepair_Scan_ManyReplacements_StructuredRecordsCapped()
    {
        // Arrange: object 2 defined 150 times, 149 replacements
        var builder = new PdfTestFileBuilder().Object(1, Catalog);
        for (var i = 0; i < 150; i++)
        {
            builder.Object(2, "(v)");
        }

        // Act: scan the file
        var table = CrossReferenceRepair.Scan(builder.Build());

        // Assert: 100 records in file order and 49 not recorded
        Assert.Equal(100, table.RepairReplacements.Count);
        Assert.All(table.RepairReplacements, replacement => Assert.Equal(new PdfObjectId(2, 0), replacement.Id));
        Assert.True(table.RepairReplacements[0].EarlierOffset < table.RepairReplacements[0].LaterOffset);
        Assert.Equal(table.RepairReplacements[0].LaterOffset, table.RepairReplacements[1].EarlierOffset);
        Assert.Equal(49, table.UnrecordedReplacements);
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
