using System.Globalization;
using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests for the PdfKitCore system.
/// </summary>
/// <remarks>
///     Each test uses only the public API, the way a consumer does: it opens a whole PDF file and asserts on what
///     the document reports. The files are the hand-authored and pypdf fixtures (see <c>Fixtures/README.md</c>)
///     and files built with the independent <see cref="PdfTestFileBuilder"/>; nothing is mocked. The embedded-font
///     tests (in <c>PdfKitCoreTests.EmbeddedFonts.cs</c>) use the OFL font fixtures and synthetic fonts, and check
///     the saved font programs and ToUnicode maps with the independent <see cref="SfntTestReader"/> and
///     <see cref="ToUnicodeTestParser"/>.
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     The decrypted content stream of every pypdf-encrypted fixture.
    /// </summary>
    private const string PypdfContent = "0 0 1 rg 20 20 60 60 re f";

    /// <summary>
    ///     Proves that a document opened from a byte array reports its page count; this test is the platform
    ///     evidence for every operating system and runtime.
    /// </summary>
    [Fact]
    public void PdfKitCore_Open_ByteArray_ReportsPageCount()
    {
        // Arrange: a single-page file
        var data = FixtureLoader.Load("classic-xref-single-page.pdf");

        // Act: open it and count the pages
        using var document = PdfDocument.Open(data);

        // Assert: one page
        Assert.Equal(1, document.PageCount);
    }

    /// <summary>
    ///     Proves that a document opened from a stream is read completely and the caller's stream stays open.
    /// </summary>
    [Fact]
    public void PdfKitCore_Open_Stream_ReadsDocumentAndLeavesStreamOpen()
    {
        // Arrange: a stream over a multi-page file
        using var stream = new MemoryStream(FixtureLoader.Load("multi-page-mixed-mediabox-rotate.pdf"));

        // Act: open the document, then dispose it
        var document = PdfDocument.Open(stream);
        var pageCount = document.PageCount;
        document.Dispose();

        // Assert: the pages were read and the stream is still open for its owner
        Assert.Equal(3, pageCount);
        Assert.True(stream.CanRead);
        stream.Position = 0;
        Assert.Equal((byte)'%', stream.ReadByte());
    }

    /// <summary>
    ///     Proves that opting in to a shared buffer reads a memory stream's own buffer without copying it, and that the
    ///     default overload still copies.
    /// </summary>
    [Fact]
    public void PdfKitCore_Open_SharedBuffer_UsesMemoryStreamBufferWithoutCopy()
    {
        // Arrange: a growable memory stream holding a file whose catalog names a string object (AAAA)
        var file = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Marker 4 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 100 100] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Object(4, "(AAAA)")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var stream = new MemoryStream();
        stream.Write(file);
        stream.Position = 0;

        // Act: open copying and sharing, then change the string in the stream's buffer before either reads it
        using var copied = PdfDocument.Open(stream);
        stream.Position = 0;
        using var shared = PdfDocument.Open(stream, null, new PdfOpenOptions { ShareMemoryStreamBuffer = true });
        Assert.True(stream.TryGetBuffer(out var segment));
        "BBBB"u8.CopyTo(segment.AsSpan()[segment.AsSpan().IndexOf("AAAA"u8)..]);

        // Assert: the copy kept the original text and the shared document sees the stream's buffer
        Assert.Equal("AAAA", Assert.IsType<PdfString>(copied.Resolve(copied.Catalog["Marker"])).ToText());
        Assert.Equal("BBBB", Assert.IsType<PdfString>(shared.Resolve(shared.Catalog["Marker"])).ToText());
    }

    /// <summary>
    ///     Proves that a document opened from a file path is read and the file is not held open.
    /// </summary>
    [Fact]
    public void PdfKitCore_Open_FilePath_ReadsDocumentWithoutLockingFile()
    {
        // Arrange: a fixture written to a temporary file
        using var workspace = ScratchDirectory.Create("pdfkit-test-");
        workspace.Scope.WriteFile("system.pdf", FixtureLoader.Load("contents-array-two-streams.pdf"));
        var path = workspace.PathOf("system.pdf");

        // Act: open the document and overwrite the file while it is open
        using var document = PdfDocument.Open(path);
        workspace.Scope.WriteFile("system.pdf", [0]);

        // Assert: the document reads its content from memory
        Assert.Equal("10 10 40\n40 re f", Encoding.ASCII.GetString(document.Pages[0].GetContentData()));
    }

    /// <summary>
    ///     Proves that read-only memory is opened without copying and can be shared by several documents.
    /// </summary>
    [Fact]
    public void PdfKitCore_Open_ReadOnlyMemory_SharesBuffer()
    {
        // Arrange: one buffer holding a file
        ReadOnlyMemory<byte> data = FixtureLoader.Load("object-stream.pdf");

        // Act: open two documents over it
        using var first = PdfDocument.Open(data);
        using var second = PdfDocument.Open(data);

        // Assert: both read the compressed page
        Assert.Equal(first.Pages[0].MediaBox, second.Pages[0].MediaBox);
        Assert.Equal(new PdfRectangle(0, 0, 220, 320), first.Pages[0].MediaBox);
    }

    /// <summary>
    ///     Proves that a disposed document, and the content of its pages, can no longer be used.
    /// </summary>
    [Fact]
    public void PdfKitCore_Dispose_OpenDocument_RejectsFurtherUse()
    {
        // Arrange: an open document and one of its pages
        var document = PdfDocument.Open(FixtureLoader.Load("content-stream-lzw.pdf"));
        var page = document.Pages[0];

        // Act: dispose the document
        document.Dispose();

        // Assert: document members and page content are refused
        Assert.Throws<ObjectDisposedException>(() => document.PageCount);
        Assert.Throws<ObjectDisposedException>(() => document.Catalog);
        Assert.Throws<ObjectDisposedException>(() => page.GetContentData());
    }

    /// <summary>
    ///     Proves that the header version is reported and that a catalog version from an update raises it.
    /// </summary>
    [Fact]
    public void PdfKitCore_Version_CatalogVersionInUpdate_RaisesVersion()
    {
        // Arrange: a PDF 1.4 file whose incremental update sets the catalog /Version to 1.7
        var data = new PdfTestFileBuilder("%PDF-1.4\n")
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .ClassicXref("/Root 1 0 R")
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Version /1.7 >>")
            .ClassicXref("/Root 1 0 R")
            .Build();

        // Act: open the document
        using var document = PdfDocument.Open(data);

        // Assert: the header and the effective version
        Assert.Equal(new Version(1, 4), document.HeaderVersion);
        Assert.Equal(new Version(1, 7), document.Version);
    }

    /// <summary>
    ///     Proves that the object model reached from the catalog holds typed objects whose references resolve.
    /// </summary>
    [Fact]
    public void PdfKitCore_ObjectModel_CatalogEntries_ResolveToTypedObjects()
    {
        // Arrange: a catalog with entries of every object type, one through a reference
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Sample 3 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .Object(3, "<< /Flag true /Count 42 /Scale 1.5 /Name /Value /Text (hello) /Items [1 null] /Next 4 0 R >>")
            .Object(4, "<< /Last (end) >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(data);

        // Act: resolve the sample dictionary and follow its reference
        var sample = document.Resolve<PdfDictionary>(document.Catalog["Sample"])!;
        var next = document.Resolve<PdfDictionary>(sample["Next"])!;

        // Assert: each entry has its type and value
        Assert.True(Assert.IsType<PdfBoolean>(sample["Flag"]).Value);
        Assert.Equal(42, Assert.IsType<PdfInteger>(sample["Count"]).Value);
        Assert.Equal(1.5, Assert.IsType<PdfReal>(sample["Scale"]).Value);
        Assert.Equal(new PdfName("Value"), sample["Name"]);
        Assert.Equal("hello", Assert.IsType<PdfString>(sample["Text"]).ToText());
        Assert.Same(PdfNull.Instance, Assert.IsType<PdfArray>(sample["Items"])[1]);
        Assert.Equal("end", Assert.IsType<PdfString>(next["Last"]).ToText());
    }

    /// <summary>
    ///     Proves that text strings in each encoding the standard allows are decoded.
    /// </summary>
    [Fact]
    public void PdfKitCore_TextStrings_InfoEncodings_DecodesText()
    {
        // Arrange: a UTF-16 title, a UTF-8 subject, and a PDFDocEncoding author (0x85 is the en dash)
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .Object(3, "<< /Title <FEFF03A0039403A6> /Subject <EFBBBF43C3A97A61> /Author (A \\205 B) >>")
            .ClassicXref("/Root 1 0 R /Info 3 0 R")
            .Build();

        // Act: read the information
        using var document = PdfDocument.Open(data);
        var info = document.Info;

        // Assert: each string decoded
        Assert.Equal("\u03A0\u0394\u03A6", info.Title);
        Assert.Equal("C\u00E9za", info.Subject);
        Assert.Equal("A \u2013 B", info.Author);
    }

    /// <summary>
    ///     Proves that classic tables, cross-reference streams, and hybrid files are read.
    /// </summary>
    /// <param name="fileName">The fixture.</param>
    [Theory]
    [InlineData("classic-xref-single-page.pdf")]
    [InlineData("xref-stream-single-page.pdf")]
    [InlineData("hybrid-xref.pdf")]
    public void PdfKitCore_CrossReference_SectionKinds_OpensWithoutRepair(string fileName)
    {
        // Arrange: the fixture
        var data = FixtureLoader.Load(fileName);

        // Act: open it
        using var document = PdfDocument.Open(data);

        // Assert: the page is found through the file's own cross-reference data
        Assert.Equal(1, document.PageCount);
        Assert.False(document.IsRepaired);
    }

    /// <summary>
    ///     Proves that the newest version of an object changed by incremental updates is read.
    /// </summary>
    [Fact]
    public void PdfKitCore_IncrementalUpdates_ChangedTitle_ReadsNewestVersion()
    {
        // Arrange: the title changed by two updates, the second written as a cross-reference stream
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .Object(3, "<< /Title (First) >>")
            .ClassicXref("/Root 1 0 R /Info 3 0 R")
            .Object(3, "<< /Title (Second) >>")
            .ClassicXref("/Root 1 0 R /Info 3 0 R")
            .Object(3, "<< /Title (Third) >>")
            .StreamXref(4, "/Root 1 0 R /Info 3 0 R")
            .Build();

        // Act: open the document
        using var document = PdfDocument.Open(data);

        // Assert: the newest title
        Assert.Equal("Third", document.Info.Title);
    }

    /// <summary>
    ///     Proves that the revisions of an updated file are reported with their offsets.
    /// </summary>
    [Fact]
    public void PdfKitCore_Revisions_UpdatedFile_ReportsEachRevision()
    {
        // Arrange: an original and two updates
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .ClassicXref("/Root 1 0 R")
            .Object(3, "(update one)")
            .ClassicXref("/Root 1 0 R")
            .Object(4, "(update two)")
            .StreamXref(5, "/Root 1 0 R");
        var data = builder.Build();

        // Act: open the document
        using var document = PdfDocument.Open(data);
        var revisions = document.Revisions;

        // Assert: three revisions, oldest first, ending where the builder ended them
        Assert.Equal(builder.CrossReferenceOffsets, revisions.Select(revision => revision.CrossReferenceOffset));
        Assert.Equal(builder.RevisionEndOffsets, revisions.Select(revision => revision.EndOffset));
        Assert.Equal([false, false, true], revisions.Select(revision => revision.IsCrossReferenceStream));
        Assert.Equal(data.Length, revisions[^1].EndOffset);
    }

    /// <summary>
    ///     Proves that the objects each revision of an updated file wrote are listed per revision.
    /// </summary>
    [Fact]
    public void PdfKitCore_RevisionObjects_UpdatedFile_ListsObjectsPerRevision()
    {
        // Arrange: an original and two updates, each adding or rewriting one object
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .ClassicXref("/Root 1 0 R")
            .Object(3, "(update one)")
            .ClassicXref("/Root 1 0 R")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 /Changed true >>")
            .ClassicXref("/Root 1 0 R")
            .Build();

        // Act: open the document
        using var document = PdfDocument.Open(data);

        // Assert: the objects of each revision, in object number order
        Assert.Equal(
            [[new PdfObjectId(1, 0), new PdfObjectId(2, 0)], [new PdfObjectId(3, 0)], [new PdfObjectId(2, 0)]],
            document.Revisions.Select(revision => revision.DefinedObjects.ToArray()));
    }

    /// <summary>
    ///     Proves that a page stored in an object stream is read.
    /// </summary>
    [Fact]
    public void PdfKitCore_ObjectStreams_CompressedPage_ReadsPage()
    {
        // Arrange: the fixture whose page dictionary is compressed
        using var document = PdfDocument.Open(FixtureLoader.Load("object-stream.pdf"));

        // Act: read the page
        var page = Assert.Single(document.Pages);

        // Assert: the compressed page dictionary
        Assert.Equal(PdfNames.Page, page.Dictionary[PdfNames.Type]);
        Assert.Equal(new PdfObjectId(3, 0), page.ObjectId);
    }

    /// <summary>
    ///     Proves that damaged files are repaired and read.
    /// </summary>
    /// <param name="fileName">The fixture.</param>
    [Theory]
    [InlineData("malformed-startxref.pdf")]
    [InlineData("linear-scan-stream-noise.pdf")]
    [InlineData("object-stream-linear-scan-fallback.pdf")]
    public void PdfKitCore_Repair_DamagedFiles_OpensAsRepaired(string fileName)
    {
        // Arrange: the fixture
        var data = FixtureLoader.Load(fileName);

        // Act: open it
        using var document = PdfDocument.Open(data);

        // Assert: repaired, with the page found
        Assert.True(document.IsRepaired);
        Assert.Equal(1, document.PageCount);
    }

    /// <summary>
    ///     Proves that a plain file whose older trailer names <c>/Encrypt</c> is not decrypted into garbage (the
    ///     verbatim repro of the issue).
    /// </summary>
    [Fact]
    public void PdfKitCore_Repair_OlderTrailerEncrypt_ReadsPlainContent()
    {
        // Arrange: no cross-reference data; the first trailer names /Encrypt, the last does not
        var data = PdfTestFileBuilder.Latin1(
            "%PDF-1.7\n" +
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n" +
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 100 100] >>\nendobj\n" +
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>\nendobj\n" +
            "4 0 obj\n<< /Length 16 >>\nstream\n10 10 40 40 re f\nendstream\nendobj\n" +
            "5 0 obj\n<< /Filter /Standard /V 1 /R 2 /O <0102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f20> " +
            "/U <b9317c04dee95da5dad9f8e94606bdb3bc98edca8855406d46702300303a3cee> /P -4 >>\nendobj\n" +
            "trailer\n<< /Size 6 /Root 1 0 R /Encrypt 5 0 R /ID [<000102030405060708090a0b0c0d0e0f> <000102030405060708090a0b0c0d0e0f>] >>\n" +
            "trailer\n<< /Size 6 /Root 1 0 R /ID [<000102030405060708090a0b0c0d0e0f> <000102030405060708090a0b0c0d0e0f>] >>\n" +
            "%%EOF\n");

        // Act: open the file and read the page content
        using var document = PdfDocument.Open(data);

        // Assert: repaired, plain, and the content is intact
        Assert.True(document.IsRepaired);
        Assert.False(document.IsEncrypted);
        Assert.Equal(1, document.PageCount);
        Assert.Equal("10 10 40 40 re f", Encoding.ASCII.GetString(document.Pages[0].GetContentData()));
    }

    /// <summary>
    ///     Proves that a file whose cross-reference table is readable but wrong, and whose later bare trailer names
    ///     the same root without <c>/Encrypt</c>, is read as plain and reports the disagreement (the verbatim
    ///     774-byte repro of the issue).
    /// </summary>
    [Fact]
    public void PdfKitCore_Repair_WrongOffsetsAndLaterTrailerWithoutEncrypt_ReadsPlainContent()
    {
        // Arrange: a parseable xref whose offsets are wrong (only per-object repair applies), a trailer with
        // /Encrypt, and a bare trailer after %%EOF
        var data = PdfTestFileBuilder.Latin1(
            "%PDF-1.7\n" +
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n" +
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 100 100] >>\nendobj\n" +
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>\nendobj\n" +
            "4 0 obj\n<< /Length 16 >>\nstream\n10 10 40 40 re f\nendstream\nendobj\n" +
            "5 0 obj\n<< /Filter /Standard /V 1 /R 2 /O <2055C756C72E1AD702608E8196ACAD447AD32D17CFF583235F6DD15FED7DAB67> " +
            "/U <ADDF9B12364980BC9F7B53B24C9C804C6078666D88B05B9F78C94907DCF0AEBD> /P -3904 >>\nendobj\n" +
            "xref\n0 6\n0000000000 65535 f \n0000000058 00000 n \n0000000058 00000 n \n0000000139 00000 n \n" +
            "0000000202 00000 n \n0000000268 00000 n \n" +
            "trailer\n<< /Size 6 /Root 1 0 R /Encrypt 5 0 R /ID [<C0C1C2C3C4C5C6C7C8C9CACBCCCDCECF> <C0C1C2C3C4C5C6C7C8C9CACBCCCDCECF>] >>\n" +
            "startxref\n466\n%%EOF\n" +
            "trailer\n<< /Size 6 /Root 1 0 R >>\n");

        // Act: open the file and read the page content and the issues
        using var document = PdfDocument.Open(data);
        var issues = document.Issues;

        // Assert: repaired and plain, the content intact, and one issue about the trailers
        Assert.Equal(774, data.Length);
        Assert.True(document.IsRepaired);
        Assert.False(document.IsEncrypted);
        Assert.Equal("10 10 40 40 re f", Encoding.ASCII.GetString(document.Pages[0].GetContentData()));
        Assert.Contains(issues, issue => issue.Kind == PdfIssueKind.ConflictingTrailers);
    }

    /// <summary>
    ///     Proves that the encryption is decided before any object is decrypted: only the content stream has a wrong
    ///     offset in a readable table, so the catalog and the encryption dictionary load normally, and a later bare
    ///     trailer for the same root still makes the document plain, with the content intact and the disagreement
    ///     reported.
    /// </summary>
    [Fact]
    public void PdfKitCore_Repair_WrongOffsetOfContentAndLaterTrailerWithoutEncrypt_ReadsPlainContent()
    {
        // Arrange: every offset is right except object 4's, and a bare trailer follows %%EOF
        var objects =
            "%PDF-1.7\n" +
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n" +
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 100 100] >>\nendobj\n" +
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>\nendobj\n" +
            "4 0 obj\n<< /Length 16 >>\nstream\n10 10 40 40 re f\nendstream\nendobj\n" +
            "5 0 obj\n<< /Filter /Standard /V 1 /R 2 /O <2055C756C72E1AD702608E8196ACAD447AD32D17CFF583235F6DD15FED7DAB67> " +
            "/U <ADDF9B12364980BC9F7B53B24C9C804C6078666D88B05B9F78C94907DCF0AEBD> /P -3904 >>\nendobj\n";
        string Entry(string header, bool wrong) =>
            string.Create(CultureInfo.InvariantCulture, $"{(wrong ? 5 : objects.IndexOf(header, StringComparison.Ordinal)):D10} 00000 n \n");
        var data = PdfTestFileBuilder.Latin1(
            objects +
            "xref\n0 6\n0000000000 65535 f \n" +
            Entry("1 0 obj", false) + Entry("2 0 obj", false) + Entry("3 0 obj", false) + Entry("4 0 obj", true) + Entry("5 0 obj", false) +
            "trailer\n<< /Size 6 /Root 1 0 R /Encrypt 5 0 R /ID [<C0C1C2C3C4C5C6C7C8C9CACBCCCDCECF> <C0C1C2C3C4C5C6C7C8C9CACBCCCDCECF>] >>\n" +
            $"startxref\n{objects.Length}\n%%EOF\n" +
            "trailer\n<< /Size 6 /Root 1 0 R >>\n");

        // Act: open the file and read the page content and the issues
        using var document = PdfDocument.Open(data);

        // Assert: repaired and plain, the content intact, and one issue about the trailers
        Assert.True(document.IsRepaired);
        Assert.False(document.IsEncrypted);
        Assert.Equal("10 10 40 40 re f", Encoding.ASCII.GetString(document.Pages[0].GetContentData()));
        Assert.Contains(document.Issues, issue => issue.Kind == PdfIssueKind.ConflictingTrailers);
    }

    /// <summary>
    ///     Proves that a stream whose length cannot be used is delimited by the first <c>endstream</c> followed by
    ///     <c>endobj</c>, so a decoy object inside the payload does not replace the page (the verbatim 396-byte
    ///     repro of the issue).
    /// </summary>
    /// <param name="length">The <c>/Length</c> entry of the stream: an indirect and a direct unusable length.</param>
    [Theory]
    [InlineData("6 0 R")]
    [InlineData("9999")]
    public void PdfKitCore_Repair_UnusableLengthWithFalseEndstream_KeepsPageContent(string length)
    {
        // Arrange: object 4 holds a false endstream, a decoy page definition, and the real endstream
        var data = PdfTestFileBuilder.Latin1(
            "%PDF-1.7\n" +
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n" +
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 100 100] >>\nendobj\n" +
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /Contents 5 0 R >>\nendobj\n" +
            $"4 0 obj\n<< /Length {length} >>\nstream\nX\nendstream\n3 0 obj\n<< /Bogus (decoy) >>\nendobj\nY\nendstream\nendobj\n" +
            "5 0 obj\n<< /Length 16 >>\nstream\n10 10 40 40 re f\nendstream\nendobj\n" +
            "6 0 obj\n9999\nendobj\n" +
            "%%EOF\n");

        // Act: open the file and read the page content and the issues
        using var document = PdfDocument.Open(data);

        // Assert: one page with its content, and no replaced object
        Assert.True(document.IsRepaired);
        Assert.Equal(1, document.PageCount);
        Assert.Equal("10 10 40 40 re f", Encoding.ASCII.GetString(document.Pages[0].GetContentData()));
        Assert.DoesNotContain(document.Issues, issue => issue.Kind == PdfIssueKind.ReplacedObject);
    }

    /// <summary>
    ///     Proves that a real <c>endstream</c> glued to the data after a false <c>endstream</c> ends a stream
    ///     whose length cannot be used, so the next object (the page content) is not swallowed (the repro of
    ///     issue 33 item 1, and the variant without the decoy object).
    /// </summary>
    /// <param name="between">The text between the false <c>endstream</c> and the glued data.</param>
    [Theory]
    [InlineData("7 0 obj\n<< /Bogus (decoy) >>\nendobj\n")]
    [InlineData("")]
    public void PdfKitCore_Repair_GluedEndstreamAfterFalseEndstream_KeepsPageContent(string between)
    {
        // Arrange: object 4 holds a false endstream, an optional decoy, and a glued real endstream
        var data = PdfTestFileBuilder.Latin1(
            "%PDF-1.7\n" +
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n" +
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 100 100] >>\nendobj\n" +
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /Contents 5 0 R >>\nendobj\n" +
            $"4 0 obj\n<< /Length 9999 >>\nstream\nXXXXX\nendstream\n{between}YYYY" + "endstream\nendobj\n" +
            "5 0 obj\n<< /Length 16 /Length 16 >>\nstream\n10 10 40 40 re f\nendstream\nendobj\n" +
            "trailer\n<< /Root 1 0 R /Size 8 >>\n%%EOF\n");

        // Act: open the file and read the page content
        using var document = PdfDocument.Open(data);

        // Assert: the content is intact
        Assert.Equal(1, document.PageCount);
        Assert.Equal("10 10 40 40 re f", Encoding.ASCII.GetString(document.Pages[0].GetContentData()));
        Assert.DoesNotContain(document.Issues, issue => issue.Kind == PdfIssueKind.ReplacedObject);
    }

    /// <summary>
    ///     Proves that a file with a long run of unclosed parentheses after its objects opens with its page (the
    ///     repro of the issue, whose cost was proportional to the run length times the look-ahead window).
    /// </summary>
    /// <param name="unit">The text repeated 200,000 times after the objects.</param>
    [Theory]
    [InlineData("(")]
    [InlineData("(a")]
    public void PdfKitCore_Repair_LongUnterminatedStringRun_OpensWithPage(string unit)
    {
        // Arrange: a valid head, a run of unclosed parentheses, and no xref
        var head =
            "%PDF-1.7\n" +
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n" +
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 100 100] >>\nendobj\n" +
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>\nendobj\n" +
            "4 0 obj\n<< /Length 16 >>\nstream\n10 10 40 40 re f\nendstream\nendobj\n";
        var data = PdfTestFileBuilder.Latin1(head + string.Concat(Enumerable.Repeat(unit, 200_000)) + "\n%%EOF\n");

        // Act: open the file and read the page content
        using var document = PdfDocument.Open(data);

        // Assert: repaired, with the page and its content
        Assert.True(document.IsRepaired);
        Assert.Equal(1, document.PageCount);
        Assert.Equal("10 10 40 40 re f", Encoding.ASCII.GetString(document.Pages[0].GetContentData()));
    }

    /// <summary>
    ///     Proves that decoy object text and a comment before <c>obj</c> do not lose the page content on repair.
    /// </summary>
    /// <param name="appended">The text added before the trailer.</param>
    /// <param name="commentedHeader">Whether object 3's header is written with a comment before <c>obj</c>.</param>
    [Theory]
    [InlineData("5 0 obj\n<< /Note /3 0 obj << /Foo true >> >>\nendobj\n", false)]
    [InlineData("% 3 0 obj << /Foo true >>\n", false)]
    [InlineData("", false)]
    [InlineData("", true)]
    public void PdfKitCore_Repair_DecoyObjectText_KeepsPageContent(string appended, bool commentedHeader)
    {
        // Arrange: the issue's objects 1 to 4 without cross-reference data, plus the decoy text
        var pageHeader = commentedHeader ? "3 0 % c\nobj" : "3 0 obj";
        var data = PdfTestFileBuilder.Latin1(
            "%PDF-1.7\n" +
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n" +
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 100 100] >>\nendobj\n" +
            $"{pageHeader}\n<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>\nendobj\n" +
            "4 0 obj\n<< /Length 16 >>\nstream\n10 10 40 40 re f\nendstream\nendobj\n" +
            appended +
            "trailer\n<< /Size 6 /Root 1 0 R >>\n%%EOF\n");

        // Act: open the file and read the page content
        using var document = PdfDocument.Open(data);

        // Assert: one page with its content
        Assert.True(document.IsRepaired);
        Assert.Equal(1, document.PageCount);
        Assert.Equal("10 10 40 40 re f", Encoding.ASCII.GetString(document.Pages[0].GetContentData()));
    }

    /// <summary>
    ///     Proves that page content encoded with each standard filter is decoded.
    /// </summary>
    /// <param name="fileName">The fixture.</param>
    [Theory]
    [InlineData("content-stream-ascii85.pdf")]
    [InlineData("content-stream-asciihex.pdf")]
    [InlineData("content-stream-lzw.pdf")]
    [InlineData("content-stream-runlength.pdf")]
    public void PdfKitCore_StreamDecoding_FilteredContent_DecodesContent(string fileName)
    {
        // Arrange: the fixture
        using var document = PdfDocument.Open(FixtureLoader.Load(fileName));

        // Act: decode the page content
        var content = Encoding.ASCII.GetString(document.Pages[0].GetContentData());

        // Assert: the filled rectangle every fixture holds
        Assert.Contains("10 10 80 80 re f", content, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an image stream is decoded up to its image filter, which is reported instead of applied.
    /// </summary>
    [Fact]
    public void PdfKitCore_ImageFilterPassThrough_JpegImage_ReturnsUndecodedImageData()
    {
        // Arrange: an image stream with ASCIIHex then DCT filters (a JPEG start-of-image marker)
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Image 3 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .Stream(3, "/Type /XObject /Subtype /Image /Filter [/AHx /DCTDecode]", Encoding.ASCII.GetBytes("FFD8FFD9>"))
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(data);
        var image = document.Resolve<PdfStream>(document.Catalog["Image"])!;

        // Act: decode the image stream
        var result = image.Decode(document);

        // Assert: the JPEG bytes, with the DCT filter left to the caller
        Assert.False(result.IsComplete);
        Assert.Equal(new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 }, result.Data.ToArray());
        Assert.Equal(new PdfName("DCTDecode"), Assert.Single(result.RemainingFilters));
        Assert.Throws<PdfUnsupportedFeatureException>(() => image.GetDecodedData(document));
    }

    /// <summary>
    ///     Proves that every pypdf-encrypted fixture opens with its user password and decrypts.
    /// </summary>
    /// <param name="fileName">The fixture.</param>
    /// <param name="password">The user password; null for the empty password.</param>
    [Theory]
    [InlineData("encrypted-rc4-40-r2-user-password.pdf", "user-secret")]
    [InlineData("encrypted-rc4-128-r3-user-password.pdf", "user-secret")]
    [InlineData("encrypted-aes128-r4-user-password.pdf", "user-secret")]
    [InlineData("encrypted-aes256-r5-user-password.pdf", "user-secret")]
    [InlineData("encrypted-aes256-r6-user-password.pdf", "user-secret")]
    [InlineData("encrypted-aes256-r6-empty-user-password.pdf", null)]
    [InlineData("encrypted-aes256-r6-utf8-password.pdf", "p\u00e4ssw\u00f6rd\u20ac")]
    public void PdfKitCore_Decryption_UserPassword_DecryptsContentAndInfo(string fileName, string? password)
    {
        // Arrange: the fixture
        var data = FixtureLoader.Load(fileName);

        // Act: open it with the user password
        using var document = PdfDocument.Open(data, password);

        // Assert: encrypted, with plain content and producer
        Assert.True(document.IsEncrypted);
        Assert.Equal(PypdfContent, Encoding.ASCII.GetString(document.Pages[0].GetContentData()));
        Assert.Equal("pypdf", document.Info.Producer);
    }

    /// <summary>
    ///     Proves that every pypdf-encrypted fixture also opens with its owner password.
    /// </summary>
    /// <param name="fileName">The fixture.</param>
    [Theory]
    [InlineData("encrypted-rc4-40-r2-user-password.pdf")]
    [InlineData("encrypted-rc4-128-r3-user-password.pdf")]
    [InlineData("encrypted-aes128-r4-user-password.pdf")]
    [InlineData("encrypted-aes256-r5-user-password.pdf")]
    [InlineData("encrypted-aes256-r6-user-password.pdf")]
    [InlineData("encrypted-aes256-r6-empty-user-password.pdf")]
    [InlineData("encrypted-aes256-r6-utf8-password.pdf")]
    public void PdfKitCore_Decryption_OwnerPassword_DecryptsContent(string fileName)
    {
        // Arrange: the fixture
        var data = FixtureLoader.Load(fileName);

        // Act: open it with the owner password
        using var document = PdfDocument.Open(data, "owner-secret");

        // Assert: the plain content
        Assert.Equal(PypdfContent, Encoding.ASCII.GetString(document.Pages[0].GetContentData()));
    }

    /// <summary>
    ///     Proves that a wrong or missing password is reported as a password problem.
    /// </summary>
    /// <param name="password">The wrong password; null for none.</param>
    [Theory]
    [InlineData("wrong")]
    [InlineData(null)]
    public void PdfKitCore_WrongPassword_EncryptedFile_ThrowsPdfPasswordException(string? password)
    {
        // Arrange: a fixture that needs a password
        var data = FixtureLoader.Load("encrypted-aes128-r4-user-password.pdf");

        // Act / Assert: opening is refused with a password exception, which is a PDF exception
        var exception = Assert.Throws<PdfPasswordException>(() => PdfDocument.Open(data, password));
        Assert.IsType<PdfException>(exception, exactMatch: false);
    }

    /// <summary>
    ///     Proves that failures reached through the public API carry stable machine-readable codes: a wrong and a missing
    ///     password (with the encryption scheme), a public-key handler (with its name), and a file without structure.
    /// </summary>
    [Fact]
    public void PdfKitCore_ErrorCodes_Failures_CarryStableCodes()
    {
        // Arrange: a fixture that needs a password, one for the public-key handler, and a file with nothing to read
        var encrypted = FixtureLoader.Load("encrypted-aes128-r4-user-password.pdf");
        var publicKey = FixtureLoader.Load("encrypted-trailer.pdf");

        // Act: open each
        var wrong = Assert.Throws<PdfPasswordException>(() => PdfDocument.Open(encrypted, "wrong"));
        var missing = Assert.Throws<PdfPasswordException>(() => PdfDocument.Open(encrypted, null));
        var unsupported = Assert.Throws<PdfUnsupportedFeatureException>(() => PdfDocument.Open(publicKey));
        var empty = Assert.Throws<PdfFormatException>(() => PdfDocument.Open("%PDF-1.4\nnothing here\n"u8.ToArray()));

        // Assert: the codes, the scheme of the encrypted document, and the handler
        Assert.Equal((PdfErrorCodes.EncryptionPasswordIncorrect, PdfErrorCodes.EncryptionPasswordRequired), (wrong.Code, missing.Code));
        Assert.Equal(("Standard", 4, 4), (wrong.Filter, wrong.Version, wrong.Revision));
        Assert.Equal(PdfErrorCodes.EncryptionUnsupportedHandler, unsupported.Code);
        Assert.False(string.IsNullOrEmpty(unsupported.Feature));
        Assert.Equal(PdfErrorCodes.FormatXrefInvalid, empty.Code);
    }

    /// <summary>
    ///     Proves that the encryption details of every pypdf-encrypted fixture are public, with the credential
    ///     that opened the document.
    /// </summary>
    /// <param name="fileName">The fixture.</param>
    /// <param name="password">The password; null for the empty password.</param>
    /// <param name="algorithm">The expected algorithm.</param>
    /// <param name="keyBits">The expected key length in bits.</param>
    /// <param name="credential">The expected credential.</param>
    [Theory]
    [InlineData("encrypted-rc4-40-r2-user-password.pdf", "user-secret", PdfEncryptionAlgorithm.Rc4, 40, PdfEncryptionCredential.UserPassword)]
    [InlineData("encrypted-rc4-128-r3-user-password.pdf", "owner-secret", PdfEncryptionAlgorithm.Rc4, 128, PdfEncryptionCredential.OwnerPassword)]
    [InlineData("encrypted-aes128-r4-user-password.pdf", "user-secret", PdfEncryptionAlgorithm.Aes128, 128, PdfEncryptionCredential.UserPassword)]
    [InlineData("encrypted-aes256-r5-user-password.pdf", "owner-secret", PdfEncryptionAlgorithm.Aes256, 256, PdfEncryptionCredential.OwnerPassword)]
    [InlineData("encrypted-aes256-r6-user-password.pdf", "user-secret", PdfEncryptionAlgorithm.Aes256, 256, PdfEncryptionCredential.UserPassword)]
    [InlineData("encrypted-aes256-r6-empty-user-password.pdf", null, PdfEncryptionAlgorithm.Aes256, 256, PdfEncryptionCredential.EmptyUserPassword)]
    public void PdfKitCore_EncryptionInfo_EncryptedFixture_ReportsDetails(
        string fileName,
        string? password,
        PdfEncryptionAlgorithm algorithm,
        int keyBits,
        PdfEncryptionCredential credential)
    {
        // Arrange / Act: open the fixture with the password
        using var document = PdfDocument.Open(FixtureLoader.Load(fileName), password);
        var encryption = document.Encryption;

        // Assert: the details agree with the document
        Assert.NotNull(encryption);
        Assert.True(document.IsEncrypted);
        Assert.Equal("Standard", encryption.Filter);
        Assert.Equal(algorithm, encryption.Algorithm);
        Assert.Equal(keyBits, encryption.KeyLengthBits);
        Assert.Equal(credential, encryption.Credential);
        Assert.True(encryption.EncryptMetadata);
        Assert.Same(encryption, document.Encryption);
    }

    /// <summary>
    ///     Proves that a document that is not encrypted has no encryption details.
    /// </summary>
    [Fact]
    public void PdfKitCore_EncryptionInfo_UnencryptedDocument_IsNull()
    {
        // Arrange / Act: open an unencrypted fixture, and create a new document
        using var opened = PdfDocument.Open(FixtureLoader.Load("classic-xref-single-page.pdf"));
        using var created = PdfDocument.Create();

        // Assert: no encryption details
        Assert.False(opened.IsEncrypted);
        Assert.Null(opened.Encryption);
        Assert.Null(created.Encryption);
    }

    /// <summary>
    ///     Proves that the details of a built document with chosen permissions and <c>/EncryptMetadata false</c>
    ///     are public.
    /// </summary>
    [Fact]
    public void PdfKitCore_EncryptionInfo_PermissionsAndEncryptMetadataFalse_AreReported()
    {
        // Arrange: a revision 3 RC4 document that allows printing and filling forms but not copying, and an AES-128 one
        var allowed = PdfPermissions.Print | PdfPermissions.FillForms;
        var permissions = unchecked((int)0xFFFFF0C0) | (int)allowed;
        var encryptor = PdfTestEncryptor.CreateRc4(3, 128, "user", "owner", permissions);
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Object(4, encryptor.EncryptDictionaryText)
            .ClassicXref("/Root 1 0 R /Encrypt 4 0 R " + PdfTestEncryptor.TrailerId)
            .Build();
        var noMetadata = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner", encryptMetadata: false);
        var noMetadataData = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Object(4, noMetadata.EncryptDictionaryText)
            .ClassicXref("/Root 1 0 R /Encrypt 4 0 R " + PdfTestEncryptor.TrailerId)
            .Build();

        // Act: open both with the user password
        using var document = PdfDocument.Open(data, "user");
        using var noMetadataDocument = PdfDocument.Open(noMetadataData, "user");

        // Assert: permissions decoded with the signed raw value; metadata flag reported
        Assert.Equal(allowed, document.Encryption!.Permissions);
        Assert.Equal(permissions, document.Encryption.RawPermissions);
        Assert.False(document.Encryption.Permissions.HasFlag(PdfPermissions.Copy));
        Assert.False(noMetadataDocument.Encryption!.EncryptMetadata);
        Assert.Equal(PdfCryptMethod.AesV2, noMetadataDocument.Encryption.StreamMethod);
    }

    /// <summary>
    ///     Proves that reading the encryption details of a disposed document is refused.
    /// </summary>
    [Fact]
    public void PdfKitCore_EncryptionInfo_DisposedDocument_ThrowsObjectDisposedException()
    {
        // Arrange: a disposed encrypted document
        var document = PdfDocument.Open(FixtureLoader.Load("encrypted-aes128-r4-user-password.pdf"), "user-secret");
        document.Dispose();

        // Act / Assert: the details are no longer available
        Assert.Throws<ObjectDisposedException>(() => document.Encryption);
    }
    /// <summary>
    ///     Proves that encryption with a security handler other than the Standard one is reported as unsupported.
    /// </summary>
    [Fact]
    public void PdfKitCore_UnsupportedEncryption_PublicKeyHandler_ThrowsPdfUnsupportedFeatureException()
    {
        // Arrange: the fixture encrypted for the public-key handler
        var data = FixtureLoader.Load("encrypted-trailer.pdf");

        // Act / Assert: opening is refused as unsupported
        Assert.Throws<PdfUnsupportedFeatureException>(() => PdfDocument.Open(data));
    }

    /// <summary>
    ///     Proves that the pages of a multi-page document are listed in order.
    /// </summary>
    [Fact]
    public void PdfKitCore_Pages_MultiPageDocument_ListsPagesInOrder()
    {
        // Arrange: the three-page fixture
        using var document = PdfDocument.Open(FixtureLoader.Load("multi-page-mixed-mediabox-rotate.pdf"));

        // Act: list the pages
        var pages = document.Pages;

        // Assert: three pages in document order
        Assert.Equal(3, document.PageCount);
        Assert.Equal([0, 1, 2], pages.Select(page => page.Index));
        Assert.Equal([3, 4, 5], pages.Select(page => page.ObjectId!.Value.Number));
    }

    /// <summary>
    ///     Proves that each page reports its effective media box, crop box, and rotation.
    /// </summary>
    [Fact]
    public void PdfKitCore_PageGeometry_InheritedAndOwnValues_ReportsEffectiveGeometry()
    {
        // Arrange: the three-page fixture with own and inherited boxes and rotations
        using var document = PdfDocument.Open(FixtureLoader.Load("multi-page-mixed-mediabox-rotate.pdf"));

        // Act: read the geometry
        var pages = document.Pages;

        // Assert: own boxes on the first two pages, the inherited box on the third, and the rotations
        Assert.Equal(new PdfRectangle(0, 0, 200, 300), pages[0].MediaBox);
        Assert.Equal(new PdfRectangle(0, 0, 400, 100), pages[1].MediaBox);
        Assert.Equal(new PdfRectangle(0, 0, 150, 250), pages[2].MediaBox);
        Assert.Equal(pages[2].MediaBox, pages[2].CropBox);
        Assert.Equal([0, 90, 180], pages.Select(page => page.Rotation));
    }

    /// <summary>
    ///     Proves that a page reports the resources inherited from its page tree.
    /// </summary>
    [Fact]
    public void PdfKitCore_PageResources_InheritedResources_ReportsResources()
    {
        // Arrange: resources on the page tree root, inherited by the page
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /Resources 4 0 R >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Object(4, "<< /Font << /F1 5 0 R >> >>")
            .Object(5, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(data);

        // Act: read the page's font through its resources
        var fonts = document.Resolve<PdfDictionary>(document.Pages[0].Resources["Font"])!;
        var font = document.Resolve<PdfDictionary>(fonts["F1"])!;

        // Assert: the inherited font
        Assert.Equal(new PdfName("Helvetica"), font["BaseFont"]);
    }

    /// <summary>
    ///     Proves that the content of a page with several content streams is decoded and joined.
    /// </summary>
    [Fact]
    public void PdfKitCore_PageContent_ContentsArray_JoinsStreams()
    {
        // Arrange: the fixture with two content streams, and the fixture with none
        using var document = PdfDocument.Open(FixtureLoader.Load("contents-array-two-streams.pdf"));
        using var blank = PdfDocument.Open(FixtureLoader.Load("no-contents-page.pdf"));

        // Act: read the content of both
        var content = Encoding.ASCII.GetString(document.Pages[0].GetContentData());
        var empty = blank.Pages[0].GetContentData();

        // Assert: the streams joined by a line feed, and a blank page
        Assert.Equal("10 10 40\n40 re f", content);
        Assert.Empty(empty);
    }

    /// <summary>
    ///     Proves that the document information is reported, including dates.
    /// </summary>
    [Fact]
    public void PdfKitCore_DocumentInfo_InfoDictionary_ReportsEntries()
    {
        // Arrange: an information dictionary with every standard entry
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .Object(3, "<< /Title (Report) /Author (Author) /Subject (Subject) /Keywords (one two) " +
                "/Creator (Editor) /Producer (Writer) /CreationDate (D:20240229120000Z) " +
                "/ModDate (D:20240301083000-05'00') >>")
            .ClassicXref("/Root 1 0 R /Info 3 0 R")
            .Build();

        // Act: read the information
        using var document = PdfDocument.Open(data);
        var info = document.Info;

        // Assert: every entry
        Assert.Equal("Report", info.Title);
        Assert.Equal("Author", info.Author);
        Assert.Equal("Subject", info.Subject);
        Assert.Equal("one two", info.Keywords);
        Assert.Equal("Editor", info.Creator);
        Assert.Equal("Writer", info.Producer);
        Assert.Equal(new DateTimeOffset(2024, 2, 29, 12, 0, 0, TimeSpan.Zero), info.CreationDate);
        Assert.Equal(new DateTimeOffset(2024, 3, 1, 8, 30, 0, TimeSpan.FromHours(-5)), info.ModificationDate);
    }

    /// <summary>
    ///     Proves that data that is not a PDF document is reported as malformed input.
    /// </summary>
    /// <param name="text">The data as text.</param>
    [Theory]
    [InlineData("")]
    [InlineData("This is a text file.")]
    [InlineData("%PDF-1.7\n%%EOF\n")]
    [InlineData("%PDF-1.7\n1 0 obj\n<< /Type /Catalog\n")]
    public void PdfKitCore_MalformedInput_NotADocument_ThrowsPdfFormatException(string text)
    {
        // Arrange: the data
        var data = Encoding.ASCII.GetBytes(text);

        // Act / Assert: opening is refused as malformed input
        Assert.Throws<PdfFormatException>(() => PdfDocument.Open(data));
    }

    /// <summary>
    ///     Proves that files with the defects of real-world documents that other readers open are opened with an issue
    ///     that names the defect: a missing header, a header without a minor version, and (added with each leniency) a
    ///     wrong root and an out-of-range generation number.
    /// </summary>
    /// <param name="defect">The name of the defect, for the failure message.</param>
    /// <param name="data">The file bytes.</param>
    /// <param name="code">The code the issue about the defect carries.</param>
    [Theory]
    [MemberData(nameof(LenientOpeningData))]
    public void PdfKitCore_LenientOpening_RealWorldDefects_OpenWithIssues(string defect, byte[] data, string code)
    {
        // Act: open the file with the public API
        using var document = PdfDocument.Open(data);

        // Assert: the page is read and the defect is reported with its code
        Assert.True(document.PageCount >= 1, defect);
        Assert.Contains(document.Issues, issue => issue.Kind == PdfIssueKind.FileStructureRepaired && issue.Code == code);
    }

    /// <summary>
    ///     Gets the reproductions of <see cref="PdfKitCore_LenientOpening_RealWorldDefects_OpenWithIssues"/>.
    /// </summary>
    public static TheoryData<string, byte[], string> LenientOpeningData =>
        new()
        {
            {
                "no header",
                new PdfTestFileBuilder("%\u00E2\u00E3\u00CF\u00D3\n")
                    .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
                    .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 50] >>")
                    .Object(3, "<< /Type /Page /Parent 2 0 R >>")
                    .ClassicXref("/Root 1 0 R")
                    .Build(),
                PdfErrorCodes.FormatHeaderMissing
            },
            {
                "header without a minor version",
                new PdfTestFileBuilder("%PDF-1.\n")
                    .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
                    .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 50] >>")
                    .Object(3, "<< /Type /Page /Parent 2 0 R >>")
                    .Raw("trailer\n<< /Root 1 0 R >>\n")
                    .Build(),
                PdfErrorCodes.FormatHeaderVersionInvalid
            },
            {
                "generation number out of range",
                LenientOpeningTestFiles.BadCountAndOverflowingGeneration(),
                PdfErrorCodes.FormatGenerationClamped
            },
            {
                "trailer root is not the catalog",
                LenientOpeningTestFiles.RootIsNotTheCatalog(),
                PdfErrorCodes.FormatRootFallback
            },
            {
                "no catalog, only the top of a page tree",
                LenientOpeningTestFiles.OnlyThePageTreeTop(),
                PdfErrorCodes.FormatRootFallback
            },
            {
                "page tree top inside an object stream",
                LenientOpeningTestFiles.CompressedPageTreeTop(),
                PdfErrorCodes.FormatRootFallback
            },
            {
                "direct root dictionary and a header without a minor version",
                LenientOpeningTestFiles.DirectRootDictionary(),
                PdfErrorCodes.FormatHeaderVersionInvalid
            },
        };

    /// <summary>
    ///     Proves that a document stored with the Brotli filter (object stream, cross-reference stream, and page content)
    ///     is read through the public API, and that the PDF/A check flags the filter.
    /// </summary>
    [Fact]
    public void PdfKitCore_BrotliStreams_Document_ReadsPageContentAndFlagsPdfA()
    {
        // Arrange and act: open a document made of Brotli streams
        using var document = PdfDocument.Open(DecodingTestFiles.BrotliDocument());

        // Assert: the page and its content are read, and PDF/A reports the filter
        Assert.Equal(1, document.PageCount);
        Assert.Equal(DecodingTestFiles.ContentText, Encoding.ASCII.GetString(document.Pages[0].GetContentData()));
        Assert.Contains(
            PdfAChecker.Check(document),
            issue => issue.Kind == PdfAIssueKind.ForbiddenFilter && issue.Message.Contains("BrotliDecode", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a document whose trailer names an encryption dictionary that cannot be read (the shape of the pdf.js
    ///     file <c>PDFBOX-4352-0.pdf</c>) opens through the public API with its page count and page size, the error issue
    ///     with its code, and no encryption details, while its streams cannot be read and the document cannot be saved.
    /// </summary>
    [Fact]
    public void PdfKitCore_UnreadableEncryption_Document_OpensWithIssue()
    {
        // Arrange and act: open the repaired file with the damaged encryption dictionary
        using var document = PdfDocument.Open(DecodingTestFiles.DamagedEncryptDictionaryWithoutXref());

        // Assert: the pages are available and the problem is reported as an error with the code
        Assert.Equal(1, document.PageCount);
        Assert.Equal(200, document.Pages[0].MediaBox.Width);
        Assert.Contains(
            document.Issues,
            issue => issue.Kind == PdfIssueKind.EncryptionUnreadable && issue.Severity == PdfIssueSeverity.Error && issue.Code == "encryption.unreadable");
        Assert.True(document.IsEncrypted);
        Assert.Null(document.Encryption);

        // Assert: what needs decryption is refused, and the document is not written
        Assert.Throws<PdfFormatException>(() => document.Pages[0].GetContentData());
        Assert.Throws<PdfUnsupportedFeatureException>(() => document.ToArray());
    }

    /// <summary>
    ///     Proves that a document that encrypts only its embedded files with an <c>/EFOpen</c> crypt filter (the shape of the
    ///     pdf.js file <c>auth-event-ef-open.pdf</c>) opens through the public API without a password, lists no locked file
    ///     but reports it with the code that asks for the password, and gives the file's plain bytes when opened with the
    ///     password.
    /// </summary>
    [Fact]
    public void PdfKitCore_EmbeddedFileAuthentication_EfOpenDocument_OpensAndLocksFiles()
    {
        // Arrange: the document, built with an independent encryptor
        var encryptor = PdfTestEncryptor.CreateAes256(6, "user", "owner", "Identity", "Identity", "StdCF", "EFOpen");
        var data = DecodingTestFiles.EmbeddedFileEncryptedDocument(encryptor, "attachment text"u8.ToArray());

        // Act: open without and with the password
        using var locked = PdfDocument.Open(data);
        using var unlocked = PdfDocument.Open(data, "user");

        // Assert: without a password the page is read, the file is reported as locked, and nothing is returned as its contents
        Assert.Equal(1, locked.PageCount);
        Assert.Equal(PdfEncryptionCredential.NotAuthenticated, locked.Encryption!.Credential);
        Assert.Empty(locked.EmbeddedFiles);
        Assert.Contains(locked.EmbeddedFiles.Issues, issue => issue.Kind == PdfIssueKind.EmbeddedFileDefect && issue.Code == "encryption.password-required");

        // Assert: with the password the file is listed and read
        Assert.Equal("attachment text", Encoding.ASCII.GetString(Assert.Single(unlocked.EmbeddedFiles).GetBytes()));
    }

    /// <summary>
    ///     Proves that truncating a document anywhere yields either a readable document or a PDF exception, and
    ///     never another exception or a hang.
    /// </summary>
    /// <param name="fileName">The fixture to truncate.</param>
    /// <param name="password">The fixture's password; null for none.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory(Timeout = 60_000)]
    [InlineData("hybrid-xref.pdf", null)]
    [InlineData("object-stream.pdf", null)]
    [InlineData("encrypted-aes128-r4-user-password.pdf", "user-secret")]
    public async Task PdfKitCore_MalformedInput_TruncatedFiles_ThrowOnlyPdfExceptions(string fileName, string? password)
    {
        // Arrange: the fixture, cut at every length
        var full = FixtureLoader.Load(fileName);

        // Act: open every truncation and read everything, collecting any non-PDF exception
        var failures = await Task.Run(
            () => Enumerable.Range(0, full.Length)
                .Select(length => TryReadAll(full.AsMemory(0, length), password))
                .OfType<Exception>()
                .ToList(),
            TestContext.Current.CancellationToken);

        // Assert: only PDF exceptions occurred
        Assert.Empty(failures);
    }

    /// <summary>
    ///     Proves that a page tree that refers back to itself is read without hanging.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact(Timeout = 10_000)]
    public async Task PdfKitCore_MalformedInput_CyclicPageTree_ReturnsWithoutHanging()
    {
        // Arrange: the cyclic page tree fixture
        using var document = PdfDocument.Open(FixtureLoader.Load("cyclic-page-tree.pdf"));

        // Act: count the pages on a worker, so a hang fails the test instead of the run
        var count = await Task.Run(() => document.PageCount, TestContext.Current.CancellationToken);

        // Assert: the cycle contributes no pages
        Assert.Equal(0, count);
    }

    /// <summary>
    ///     Proves that the damage a reader tolerates is reported as typed issues instead of being invisible: the cyclic
    ///     page tree fixture reports its cycle without throwing, and a document with a dangling page content entry
    ///     reports it when the pages are validated.
    /// </summary>
    [Fact]
    public void PdfKitCore_DocumentIssues_DamagedFiles_ReportedAsIssues()
    {
        // Arrange: the cyclic page tree fixture, and a page whose /Contents names a missing object
        using var cyclic = PdfDocument.Open(FixtureLoader.Load("cyclic-page-tree.pdf"));
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 9 0 R /UserUnit 2 >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var dangling = PdfDocument.Open(data);

        // Act: read the issues of both
        var cyclicIssues = cyclic.Issues;
        var danglingBefore = dangling.Issues;
        var danglingIssues = dangling.ValidatePages();

        // Assert: the cycle is reported; the dangling entry only after validation, naming its page and object
        Assert.Contains(cyclicIssues, issue => issue.Kind == PdfIssueKind.PageTreeCycle);
        Assert.Empty(danglingBefore);
        var invalid = Assert.Single(danglingIssues);
        Assert.Equal(PdfIssueKind.InvalidPageContents, invalid.Kind);
        Assert.Equal(0, invalid.PageIndex);
        Assert.Equal(new PdfObjectId(9, 0), invalid.ObjectId);
        Assert.Equal(2.0, dangling.Pages[0].UserUnit);
    }

    /// <summary>
    ///     Proves that a document created from scratch, with pages built through the object model, saves and
    ///     reopens with the same pages and content; this test is platform evidence for writing, which depends on
    ///     the platform's compressor.
    /// </summary>
    [Fact]
    public void PdfKitCore_Save_CreatedDocument_ReopensWithSamePages()
    {
        // Arrange: a created document with a Letter page and an A4 page
        using var document = PdfDocument.Create();
        AddManualPage(document, new PdfRectangle(0, 0, 612, 792), "BT /F1 12 Tf 72 720 Td (Letter) Tj ET");
        AddManualPage(document, new PdfRectangle(0, 0, 595.28, 841.89), "0 0 1 rg 10 10 50 50 re f");

        // Act: save and open the result
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert: the same pages and content
        Assert.Equal(2, reopened.PageCount);
        Assert.Equal(new PdfRectangle(0, 0, 612, 792), reopened.Pages[0].MediaBox);
        Assert.Equal(new PdfRectangle(0, 0, 595.28, 841.89), reopened.Pages[1].MediaBox);
        Assert.Equal("0 0 1 rg 10 10 50 50 re f", Encoding.ASCII.GetString(reopened.Pages[1].GetContentData()));
    }

    /// <summary>
    ///     Proves that a new document has a catalog and an empty page tree and saves to a valid file without
    ///     pages.
    /// </summary>
    [Fact]
    public void PdfKitCore_CreateDocument_NewDocument_SavesEmptyDocument()
    {
        // Arrange: a created document
        using var document = PdfDocument.Create();

        // Act: save it and open the result
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert: an empty, well-formed PDF 1.7 document
        Assert.Equal(0, document.PageCount);
        Assert.Equal(0, reopened.PageCount);
        Assert.Equal(new Version(1, 7), reopened.Version);
        Assert.False(reopened.IsRepaired);
    }

    /// <summary>
    ///     Proves that a document saved to a stream, a file, and a byte array reads back with the same pages and
    ///     objects, both for a created document and for an edited opened one.
    /// </summary>
    [Fact]
    public void PdfKitCore_SaveDocument_StreamFileAndArray_ReadBackSameDocument()
    {
        // Arrange: an opened multi-page fixture with an edit, and a temporary path
        using var document = PdfDocument.Open(FixtureLoader.Load("multi-page-mixed-mediabox-rotate.pdf"));
        document.Catalog["PageLabelsNote"] = document.AddObject(new PdfString(Encoding.ASCII.GetBytes("edited")));
        using var workspace = ScratchDirectory.Create("pdfkit-test-");
        var path = workspace.PathOf("save.pdf");
        using var stream = new MemoryStream();

        // Act: save in the three ways
        document.Save(stream);
        document.Save(path);
        var array = document.ToArray();
        using var fromStream = PdfDocument.Open(stream.ToArray());
        using var fromFile = PdfDocument.Open(path);
        using var fromArray = PdfDocument.Open(array);

        // Assert: every copy has the pages, geometry, and the added object
        Assert.All(new[] { fromStream, fromFile, fromArray }, copy =>
        {
            Assert.Equal(3, copy.PageCount);
            Assert.Equal(document.Pages.Select(page => page.MediaBox), copy.Pages.Select(page => page.MediaBox));
            Assert.Equal(document.Pages.Select(page => page.Rotation), copy.Pages.Select(page => page.Rotation));
            Assert.Equal("edited", copy.Resolve<PdfString>(copy.Catalog["PageLabelsNote"])!.ToText());
        });
    }

    /// <summary>
    ///     Proves that values that need escapes or careful number formatting are written so that they read back
    ///     equal: names, literal and hexadecimal strings, small and large reals, and nested containers.
    /// </summary>
    [Fact]
    public void PdfKitCore_SerializeObjects_EdgeValues_ReadBackEqual()
    {
        // Arrange: a created document whose catalog refers to an object full of edge values
        using var document = PdfDocument.Create();
        byte[] binary = [(byte)'(', (byte)')', (byte)'\\', (byte)'\r', (byte)'\n', 0, 0x80, 0xFF];
        var values = new PdfDictionary
        {
            [PdfName.FromBytes("A name#with/delims ()é"u8)] = new PdfInteger(long.MaxValue),
            ["Literal"] = new PdfString(binary, PdfStringFormat.Literal),
            ["Hex"] = new PdfString(binary, PdfStringFormat.Hexadecimal),
            ["Small"] = new PdfReal(1e-7),
            ["Large"] = new PdfReal(1e20),
            ["Nested"] = new PdfArray([new PdfArray([new PdfDictionary { ["Deep"] = PdfBoolean.True }]), PdfNull.Instance]),
        };
        document.Catalog["Values"] = document.AddObject(values);

        // Act: save, then open the result
        var bytes = document.ToArray(new PdfSaveOptions { CompressStreams = false });
        using var reopened = PdfDocument.Open(bytes);
        var read = reopened.Resolve<PdfDictionary>(reopened.Catalog["Values"])!;

        // Assert: every value is equal, and reals are written without exponents
        Assert.Equal(long.MaxValue, Assert.IsType<PdfInteger>(read[PdfName.FromBytes("A name#with/delims ()é"u8)]).Value);
        Assert.Equal(binary, Assert.IsType<PdfString>(read["Literal"]).Bytes.ToArray());
        Assert.Equal(binary, Assert.IsType<PdfString>(read["Hex"]).Bytes.ToArray());
        Assert.Equal(1e-7, Assert.IsType<PdfReal>(read["Small"]).Value);
        Assert.Equal(1e20, Assert.IsType<PdfReal>(read["Large"]).Value);
        Assert.Equal(PdfBoolean.True, read.Get<PdfArray>("Nested")!.Get<PdfArray>(0)!.Get<PdfDictionary>(0)!["Deep"]);
        var text = Encoding.Latin1.GetString(bytes);
        Assert.Contains("0.0000001", text, StringComparison.Ordinal);
        Assert.Contains("100000000000000000000.0", text, StringComparison.Ordinal);
        Assert.DoesNotContain("E-", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a full save can write a classic table or a cross-reference stream with or without object
    ///     streams, with stream compression on or off, and that every combination reads back.
    /// </summary>
    [Fact]
    public void PdfKitCore_SaveFormats_AllCombinations_ReadBack()
    {
        // Arrange: a fixture whose content is filtered, and the combinations
        using var document = PdfDocument.Open(FixtureLoader.Load("contents-array-two-streams.pdf"));
        var expected = document.Pages[0].GetContentData();
        PdfCrossReferenceFormat[] formats = [PdfCrossReferenceFormat.Table, PdfCrossReferenceFormat.Stream];
        bool[] flags = [false, true];
        var combinations =
            from format in formats
            from objectStreams in flags
            from compress in flags
            where format == PdfCrossReferenceFormat.Stream || !objectStreams
            select new PdfSaveOptions { CrossReferenceFormat = format, UseObjectStreams = objectStreams, CompressStreams = compress };

        // Act / Assert: each combination reads back with the right section kind and content
        foreach (var options in combinations)
        {
            using var reopened = PdfDocument.Open(document.ToArray(options));
            Assert.False(reopened.IsRepaired);
            Assert.Equal(options.CrossReferenceFormat == PdfCrossReferenceFormat.Stream, reopened.Revisions[0].IsCrossReferenceStream);
            Assert.Equal(expected, reopened.Pages[0].GetContentData());
        }
    }

    /// <summary>
    ///     Proves that a full save leaves unreachable objects behind and numbers the written objects densely, even
    ///     from very large object numbers, while an incremental save keeps the large number.
    /// </summary>
    [Fact]
    public void PdfKitCore_CompactSave_UnreachableAndLargeNumbers_WrittenDensely()
    {
        // Arrange: an opened fixture with an unreachable new object and a reachable object numbered 1,000,000
        using var document = PdfDocument.Open(FixtureLoader.Load("classic-xref-single-page.pdf"));
        document.AddObject(new PdfString(Encoding.ASCII.GetBytes("unreachable")));
        var large = new PdfObjectId(1_000_000, 0);
        document.SetObject(large, new PdfString(Encoding.ASCII.GetBytes("large")));
        document.Catalog["Large"] = new PdfReference(large);

        // Act: save in full and incrementally
        using var stream = new MemoryStream();
        var full = document.Save(stream);
        var update = document.Save(new MemoryStream(), new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var reopened = PdfDocument.Open(stream.ToArray());

        // Assert: the full save numbered 1 to N without the unreachable object; the update kept 1,000,000
        var numbers = full.ObjectIds.Values.Select(id => id.Number).Order().ToList();
        Assert.Equal(Enumerable.Range(1, numbers.Count), numbers);
        Assert.DoesNotContain(full.ObjectIds.Keys, id => id.Number == 4);
        Assert.Equal("large", reopened.Resolve<PdfString>(reopened.Catalog["Large"])!.ToText());
        Assert.Contains(large, update.ObjectIds.Keys);
    }

    /// <summary>
    ///     Proves that every save writes a file identifier whose permanent part is kept and whose changing part
    ///     differs from the previous save.
    /// </summary>
    [Fact]
    public void PdfKitCore_FileIdentifier_SuccessiveSaves_KeepPermanentPart()
    {
        // Arrange: a created document saved once, then reopened and edited
        using var created = PdfDocument.Create();
        var first = created.ToArray();
        using var reopened = PdfDocument.Open(first);
        reopened.Info.Title = "Second save";

        // Act: save the edited document in full and incrementally
        using var full = PdfDocument.Open(reopened.ToArray());
        using var updated = PdfDocument.Open(reopened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

        // Assert: the same permanent part, a new changing part
        var original = IdOf(reopened);
        Assert.All(new[] { IdOf(full), IdOf(updated) }, id =>
        {
            Assert.Equal(original[0], id[0]);
            Assert.NotEqual(original[1], id[1]);
        });
    }

    /// <summary>
    ///     Proves that added objects, replaced objects, and edits nested in loaded objects are all saved.
    /// </summary>
    [Fact]
    public void PdfKitCore_EditObjects_AddReplaceAndNestedEdit_Saved()
    {
        // Arrange: a fixture with an added object, a replaced content stream, and a nested edit
        using var document = PdfDocument.Open(FixtureLoader.Load("content-stream-lzw.pdf"));
        var page = document.Pages[0];
        var contentReference = Assert.IsType<PdfReference>(page.Dictionary[PdfNames.Contents]);
        document.SetObject(contentReference.Id, PdfStream.Create("1 0 0 rg 0 0 10 10 re f"u8));
        page.Dictionary["ExtraNote"] = document.AddObject(new PdfDictionary { ["Kind"] = new PdfName("Note") });

        // Act: save incrementally and in full
        using var updated = PdfDocument.Open(document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));
        using var full = PdfDocument.Open(document.ToArray());

        // Assert: both saves show all three edits
        Assert.All(new[] { updated, full }, saved =>
        {
            Assert.Equal("1 0 0 rg 0 0 10 10 re f", Encoding.ASCII.GetString(saved.Pages[0].GetContentData()));
            Assert.Equal(new PdfName("Note"), saved.Resolve<PdfDictionary>(saved.Pages[0].Dictionary["ExtraNote"])!["Kind"]);
        });
    }

    /// <summary>
    ///     Proves that every document information property can be set and removed and is saved.
    /// </summary>
    [Fact]
    public void PdfKitCore_EditDocumentInfo_AllProperties_Saved()
    {
        // Arrange: a fixture with information, and new values
        using var document = PdfDocument.Open(FixtureLoader.Load("classic-xref-single-page.pdf"));
        var created = new DateTimeOffset(2020, 2, 29, 12, 0, 0, TimeSpan.FromHours(2));
        var modified = new DateTimeOffset(2026, 12, 7, 23, 43, 55, TimeSpan.FromHours(-5));

        // Act: set every property, remove one, and save
        var info = document.Info;
        info.Title = "Title \u00E9";
        info.Author = "Author \u4E2D";
        info.Subject = "Subject";
        info.Keywords = "one, two";
        info.Creator = "Creator";
        info.Producer = "Producer";
        info.CreationDate = created;
        info.ModificationDate = modified;
        info.Keywords = null;
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: every value as set
        Assert.Equal("Title \u00E9", saved.Info.Title);
        Assert.Equal("Author \u4E2D", saved.Info.Author);
        Assert.Equal("Subject", saved.Info.Subject);
        Assert.Null(saved.Info.Keywords);
        Assert.Equal("Creator", saved.Info.Creator);
        Assert.Equal("Producer", saved.Info.Producer);
        Assert.Equal(created, saved.Info.CreationDate);
        Assert.Equal(modified, saved.Info.ModificationDate);
    }

    /// <summary>
    ///     Proves that the PDF version of the saved document can be set.
    /// </summary>
    [Fact]
    public void PdfKitCore_SetVersion_CreatedDocument_SavedWithVersion()
    {
        // Arrange: a created document
        using var document = PdfDocument.Create();

        // Act: set version 2.0 and save
        document.Version = new Version(2, 0);
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the saved document has version 2.0
        Assert.Equal(new Version(2, 0), saved.Version);
        Assert.Equal(new Version(2, 0), saved.HeaderVersion);
    }

    /// <summary>
    ///     Proves that an incremental save appends only new and changed objects after the unchanged original bytes,
    ///     adds one revision whose section is where the save reports it, and keeps the section kind of the original.
    /// </summary>
    /// <param name="fixture">The original file.</param>
    /// <param name="isStream">Whether the original's newest section is a cross-reference stream.</param>
    [Theory]
    [InlineData("classic-xref-single-page.pdf", false)]
    [InlineData("xref-stream-single-page.pdf", true)]
    public void PdfKitCore_IncrementalSave_ChangedDocument_AppendsRevision(string fixture, bool isStream)
    {
        // Arrange: the fixture with a changed title and a new object
        var original = FixtureLoader.Load(fixture);
        using var document = PdfDocument.Open(original);
        document.Info.Title = "Updated";
        document.Catalog["Note"] = document.AddObject(new PdfString(Encoding.ASCII.GetBytes("appended")));

        // Act: save incrementally and open the result
        using var stream = new MemoryStream();
        var result = document.Save(stream, new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        var updated = stream.ToArray();
        using var reopened = PdfDocument.Open(updated);

        // Assert: the original prefix, one more revision at the reported offset, the same kind, and the edits
        Assert.Equal(original, updated[..original.Length]);
        Assert.Equal(document.Revisions.Count + 1, reopened.Revisions.Count);
        Assert.Equal(result.CrossReferenceOffset, reopened.Revisions[^1].CrossReferenceOffset);
        Assert.Equal(isStream, reopened.Revisions[^1].IsCrossReferenceStream);
        Assert.Equal("Updated", reopened.Info.Title);
        Assert.Equal("appended", reopened.Resolve<PdfString>(reopened.Catalog["Note"])!.ToText());
        Assert.False(reopened.IsRepaired);
    }

    /// <summary>
    ///     Proves that an encrypted document is saved only as a requested decrypted full copy, and never
    ///     incrementally.
    /// </summary>
    [Fact]
    public void PdfKitCore_SaveEncrypted_EncryptedDocument_RefusedUnlessDecryptedCopy()
    {
        // Arrange: an encrypted fixture opened with its password
        using var document = PdfDocument.Open(FixtureLoader.Load("encrypted-aes128-r4-user-password.pdf"), "user-secret");

        // Act: request a decrypted copy
        using var copy = PdfDocument.Open(document.ToArray(new PdfSaveOptions { RemoveEncryption = true }));

        // Assert: the refusals, and a copy that opens without a password with the same content
        Assert.Throws<PdfUnsupportedFeatureException>(() => document.ToArray());
        Assert.Throws<PdfUnsupportedFeatureException>(() => document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));
        Assert.False(copy.IsEncrypted);
        Assert.Equal(PypdfContent, Encoding.ASCII.GetString(copy.Pages[0].GetContentData()));
    }

    /// <summary>
    ///     Proves that a document is saved encrypted with each scheme and opens again with its passwords, with the
    ///     content and the permissions intact, and that a copy decrypted afterwards equals the original.
    /// </summary>
    [Fact]
    public void PdfKitCore_SaveEncryption_EachScheme_ReadsBackWithPasswords()
    {
        // Arrange: an unencrypted fixture
        using var document = PdfDocument.Open(FixtureLoader.Load("classic-xref-single-page.pdf"));
        var original = document.Pages[0].GetContentData();
        var schemes = new[]
        {
            PdfEncryptionOptions.Aes256("user", "owner", PdfPermissions.Print),
            PdfEncryptionOptions.Aes128("user", "owner", PdfPermissions.Print),
            PdfEncryptionOptions.LegacyRc4Key128("user", "owner", PdfPermissions.Print),
            PdfEncryptionOptions.LegacyRc4Key40("user", "owner", PdfPermissions.Print),
        };

        foreach (var encryption in schemes)
        {
            // Act: save encrypted, open with each password, and save a decrypted copy
            var bytes = document.ToArray(new PdfSaveOptions { Encryption = encryption });
            using var asUser = PdfDocument.Open(bytes, "user");
            using var asOwner = PdfDocument.Open(bytes, "owner");
            using var copy = PdfDocument.Open(asOwner.ToArray(new PdfSaveOptions { RemoveEncryption = true }));

            // Assert: the credentials and permissions, the content, and the refusals
            Assert.Equal(PdfEncryptionCredential.UserPassword, asUser.Encryption!.Credential);
            Assert.Equal(PdfEncryptionCredential.OwnerPassword, asOwner.Encryption!.Credential);
            Assert.Equal(PdfPermissions.Print, asUser.Encryption.Permissions);
            Assert.Equal(original, asUser.Pages[0].GetContentData());
            Assert.False(copy.IsEncrypted);
            Assert.Equal(original, copy.Pages[0].GetContentData());
            Assert.Throws<PdfPasswordException>(() => PdfDocument.Open(bytes, "wrong"));
            Assert.Throws<PdfUnsupportedFeatureException>(() => asUser.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));
        }
    }

    /// <summary>
    ///     Proves that the positions of tracked values are reported so that placeholders of equal length can be
    ///     patched in the saved file, which then reads the patched values.
    /// </summary>
    [Fact]
    public void PdfKitCore_WrittenPositions_PatchedPlaceholders_ReadBack()
    {
        // Arrange: a fixture with a signature-like dictionary holding two placeholders
        using var document = PdfDocument.Open(FixtureLoader.Load("classic-xref-single-page.pdf"));
        var contents = new PdfString(new byte[8], PdfStringFormat.Hexadecimal);
        var byteRange = new PdfArray([new PdfInteger(1_000_000_000), new PdfInteger(1_000_000_000)]);
        document.Catalog["Placeholder"] = document.AddObject(new PdfDictionary { ["Contents"] = contents, ["ByteRange"] = byteRange });
        var options = new PdfSaveOptions { Mode = PdfSaveMode.Incremental, TrackedObjects = [contents, byteRange] };

        // Act: save, then patch both ranges with values of the same length
        using var stream = new MemoryStream();
        var result = document.Save(stream, options);
        var bytes = stream.ToArray();
        var contentsRange = Assert.Single(result.GetPositions(contents));
        var rangeRange = Assert.Single(result.GetPositions(byteRange));
        var written = Encoding.ASCII.GetString(bytes, (int)rangeRange.Offset, (int)rangeRange.Length);
        Encoding.ASCII.GetBytes("<0102030405060708>").CopyTo(bytes, contentsRange.Offset);
        Encoding.ASCII.GetBytes("[0000000012 0000000034]").CopyTo(bytes, rangeRange.Offset);
        using var patched = PdfDocument.Open(bytes);
        var placeholder = patched.Resolve<PdfDictionary>(patched.Catalog["Placeholder"])!;

        // Assert: the written placeholder, and the patched values read back
        Assert.Equal("[1000000000 1000000000]", written);
        Assert.Equal(18, contentsRange.Length);
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, Assert.IsType<PdfString>(placeholder["Contents"]).Bytes.ToArray());
        Assert.Equal(new long[] { 12, 34 }, placeholder.Get<PdfArray>("ByteRange")!.Select(item => ((PdfInteger)item).Value));
        Assert.False(patched.IsRepaired);
    }

    /// <summary>
    ///     Proves that streams created with FlateDecode, ASCIIHexDecode, ASCII85Decode, and a chain of them are
    ///     saved and decode to the original data.
    /// </summary>
    [Fact]
    public void PdfKitCore_EncodeStreams_EncodedContent_DecodesAfterSave()
    {
        // Arrange: a created document with one page per filter choice
        using var document = PdfDocument.Create();
        var content = Encoding.ASCII.GetBytes("q 1 0 0 1 72 72 cm 0 0 100 100 re S Q");
        PdfName[][] choices =
        [
            [PdfNames.FlateDecode],
            [PdfNames.ASCIIHexDecode],
            [PdfNames.ASCII85Decode],
            [PdfNames.ASCII85Decode, PdfNames.FlateDecode],
        ];
        foreach (var filters in choices)
        {
            AddManualPage(document, new PdfRectangle(0, 0, 200, 200), PdfStream.Create(content, filters));
        }

        // Act: save and open the result
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert: every page decodes to the original content
        Assert.Equal(choices.Length, reopened.PageCount);
        Assert.All(reopened.Pages, page => Assert.Equal(content, page.GetContentData()));
    }

    /// <summary>
    ///     Proves that pages can be inserted, reordered, and removed, that a page moved out of its subtree keeps the
    ///     attributes it inherited, and that a subtree left empty is removed from the saved file.
    /// </summary>
    [Fact]
    public void PdfKitCore_EditPages_InsertMoveRemove_SavedWithEffectiveAttributes()
    {
        // Arrange: root -> [node 3 -> [10, 11], node 4 (100 by 100, rotated 180) -> [12]]
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 3 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Pages /Parent 2 0 R /Kids [10 0 R 11 0 R] /Count 2 >>")
            .Object(4, "<< /Type /Pages /Parent 2 0 R /Kids [12 0 R] /Count 1 /MediaBox [0 0 100 100] /Rotate 180 >>")
            .Object(10, "<< /Type /Page /Parent 3 0 R >>")
            .Object(11, "<< /Type /Page /Parent 3 0 R >>")
            .Object(12, "<< /Type /Page /Parent 4 0 R >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(data);

        // Act: move page 12 to the front, insert an A4 page second, remove page 11, and save
        document.MovePage(2, 0);
        document.InsertPage(1, PdfPageSize.A4);
        document.RemovePage(3);
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: 12 (its own size and rotation), A4, 10; node 4 removed; the root counts three pages
        Assert.Equal(
            new[] { new PdfRectangle(0, 0, 100, 100), PdfPageSize.A4, PdfPageSize.Letter },
            saved.Pages.Select(page => page.MediaBox));
        Assert.Equal([180, 0, 0], saved.Pages.Select(page => page.Rotation));
        var root = saved.Resolve<PdfDictionary>(saved.Catalog[PdfNames.Pages])!;
        Assert.Single(root.Get<PdfArray>(PdfNames.Kids)!);
        Assert.Equal(3, Assert.IsType<PdfInteger>(root[PdfNames.Count]).Value);
    }

    /// <summary>
    ///     Proves that a page's media box, crop box, and rotation can be set and are saved.
    /// </summary>
    [Fact]
    public void PdfKitCore_EditPageGeometry_AllSetters_Saved()
    {
        // Arrange: a created document with an A4 page
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A4);

        // Act: change the media box, crop box, and rotation, and save
        page.MediaBox = PdfPageSize.Legal;
        page.CropBox = new PdfRectangle(36, 36, 576, 972);
        page.Rotation = 90;
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the geometry as set
        Assert.Equal(PdfPageSize.Legal, saved.Pages[0].MediaBox);
        Assert.Equal(new PdfRectangle(36, 36, 576, 972), saved.Pages[0].CropBox);
        Assert.Equal(90, saved.Pages[0].Rotation);
    }

    /// <summary>
    ///     Proves that a page's content can be replaced and appended to, and is saved.
    /// </summary>
    [Fact]
    public void PdfKitCore_EditPageContent_ReplaceAndAppend_Saved()
    {
        // Arrange: a fixture page with LZW-encoded content
        using var document = PdfDocument.Open(FixtureLoader.Load("content-stream-lzw.pdf"));
        var page = document.Pages[0];

        // Act: replace the content, append to it, and save incrementally
        page.SetContent("q 1 0 0 rg 0 0 10 10 re f Q"u8);
        page.AppendContent("q 0 0 1 rg 20 20 10 10 re f Q"u8);
        using var updated = PdfDocument.Open(document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

        // Assert: the replaced content followed by the appended content
        Assert.Equal(
            "q 1 0 0 rg 0 0 10 10 re f Q\nq 0 0 1 rg 20 20 10 10 re f Q",
            Encoding.ASCII.GetString(updated.Pages[0].GetContentData()));
    }

    /// <summary>
    ///     Proves that documents can be merged and pages imported, with resources shared by imported pages copied
    ///     once and the content of every page preserved.
    /// </summary>
    [Fact]
    public void PdfKitCore_ImportPages_MergeDocuments_SharedResourcesCopiedOnce()
    {
        // Arrange: a source whose two pages share a font, and the three-page fixture
        var shared = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 /MediaBox [0 0 300 300] /Resources << /Font << /F1 5 0 R >> >> >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 6 0 R >>")
            .Object(4, "<< /Type /Page /Parent 2 0 R /Contents 7 0 R >>")
            .Object(5, "<< /Type /Font /Subtype /Type1 /BaseFont /Times-Roman >>")
            .Stream(6, string.Empty, "BT /F1 9 Tf (first) Tj ET"u8.ToArray())
            .Stream(7, string.Empty, "BT /F1 9 Tf (second) Tj ET"u8.ToArray())
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var fonts = PdfDocument.Open(shared);
        using var mixed = PdfDocument.Open(FixtureLoader.Load("multi-page-mixed-mediabox-rotate.pdf"));
        using var merged = PdfDocument.Create();

        // Act: append the fixture, import the second shared page first and the first one later, and save
        merged.AppendDocument(mixed);
        merged.ImportPages(fonts, [1], new PdfImportOptions { InsertIndex = 0 });
        merged.ImportPages(fonts, [0]);
        using var saved = PdfDocument.Open(merged.ToArray());

        // Assert: five pages in order with their geometry and content, and one font object for both pages
        Assert.Equal(5, saved.PageCount);
        Assert.Equal(mixed.Pages.Select(page => page.MediaBox), saved.Pages.Skip(1).Take(3).Select(page => page.MediaBox));
        Assert.Equal(mixed.Pages.Select(page => page.Rotation), saved.Pages.Skip(1).Take(3).Select(page => page.Rotation));
        Assert.Equal("BT /F1 9 Tf (second) Tj ET", Encoding.ASCII.GetString(saved.Pages[0].GetContentData()));
        Assert.Equal("BT /F1 9 Tf (first) Tj ET", Encoding.ASCII.GetString(saved.Pages[4].GetContentData()));
        Assert.Equal(saved.Pages[0].Resources["Font"], saved.Pages[4].Resources["Font"]);
    }

    /// <summary>
    ///     Proves that pages imported from an encrypted document, whose streams name crypt filters directly and
    ///     through indirect <c>/Filter</c> and <c>/DecodeParms</c> objects, are saved without crypt filters, in a full save
    ///     with a classic table, in a full save with a cross-reference stream and object streams, and in an
    ///     incremental update of an unencrypted document, so the file reopens unencrypted with the same content.
    /// </summary>
    /// <param name="mode">The save: <c>Table</c>, <c>ObjectStreams</c>, or <c>Incremental</c>.</param>
    [Theory]
    [InlineData("Table")]
    [InlineData("ObjectStreams")]
    [InlineData("Incremental")]
    public void PdfKitCore_NoCryptFilters_PagesImportedFromEncryptedSource_SavedWithoutCryptFilters(string mode)
    {
        // Arrange: an encrypted source whose content streams name crypt filters, and the target for the save
        using var source = PdfDocument.Open(EncryptedSourceWithCryptFilters(), "user");
        var expected = source.Pages[0].GetContentData();
        var incremental = mode == "Incremental";
        using var target = incremental
            ? PdfDocument.Open(FixtureLoader.Load("classic-xref-single-page.pdf"))
            : PdfDocument.Create();
        var options = mode switch
        {
            "Table" => new PdfSaveOptions(),
            "ObjectStreams" => new PdfSaveOptions { CrossReferenceFormat = PdfCrossReferenceFormat.Stream, UseObjectStreams = true },
            _ => new PdfSaveOptions { Mode = PdfSaveMode.Incremental },
        };

        // Act: import the page and save
        target.ImportPages(source, [0]);
        var bytes = target.ToArray(options);
        using var saved = PdfDocument.Open(bytes);
        var page = saved.Pages[incremental ? 1 : 0];

        // Assert: the file names no crypt filter, reopens unencrypted, and the page content decodes as before
        var text = Encoding.Latin1.GetString(bytes);
        Assert.DoesNotContain("/Crypt", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/StdCF", text, StringComparison.Ordinal);
        Assert.False(saved.IsEncrypted);
        Assert.Equal(expected, page.GetContentData());
        Assert.Equal(
            "q 1 0 0 rg 0 0 10 10 re f Q\nq 0 0 1 rg 20 20 10 10 re f Q\nq 0 1 0 rg 40 40 10 10 re f Q\nq 1 1 0 rg 60 60 10 10 re f Q",
            Encoding.ASCII.GetString(page.GetContentData()));
    }

    /// <summary>
    ///     Proves that a decrypted copy of an encrypted document whose content streams name crypt filters, directly
    ///     and through indirect <c>/Filter</c> and <c>/DecodeParms</c> objects, is saved without crypt filters, so
    ///     the file reopens unencrypted with the same content.
    /// </summary>
    [Fact]
    public void PdfKitCore_NoCryptFilters_DecryptedCopyWithIndirectFilters_SavedWithoutCryptFilters()
    {
        // Arrange: the encrypted source opened with its password
        using var source = PdfDocument.Open(EncryptedSourceWithCryptFilters(), "user");
        var expected = source.Pages[0].GetContentData();

        // Act: write the decrypted copy and reopen it
        var bytes = source.ToArray(new PdfSaveOptions { RemoveEncryption = true });
        using var copy = PdfDocument.Open(bytes);

        // Assert: the file names no crypt filter or encryption, reopens unencrypted, and the content is the same
        var text = Encoding.Latin1.GetString(bytes);
        Assert.DoesNotContain("/Crypt", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/StdCF", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/Encrypt", text, StringComparison.Ordinal);
        Assert.False(copy.IsEncrypted);
        Assert.Equal(expected, copy.Pages[0].GetContentData());
        Assert.Equal(
            "q 1 0 0 rg 0 0 10 10 re f Q\nq 0 0 1 rg 20 20 10 10 re f Q\nq 0 1 0 rg 40 40 10 10 re f Q\nq 1 1 0 rg 60 60 10 10 re f Q",
            Encoding.ASCII.GetString(copy.Pages[0].GetContentData()));
    }

    /// <summary>
    ///     Proves that the 14 standard fonts are available by name with the metrics of Adobe's font metrics files.
    /// </summary>
    [Fact]
    public void PdfKitCore_StandardFonts_All14_ProvideNamesAndMetrics()
    {
        // Arrange: the PostScript names of the 14 standard fonts in enumeration order
        string[] expected =
        [
            "Helvetica", "Helvetica-Bold", "Helvetica-Oblique", "Helvetica-BoldOblique",
            "Times-Roman", "Times-Bold", "Times-Italic", "Times-BoldItalic",
            "Courier", "Courier-Bold", "Courier-Oblique", "Courier-BoldOblique",
            "Symbol", "ZapfDingbats",
        ];

        // Act: get every font by name
        var fonts = Enum.GetValues<PdfStandardFontName>().Select(PdfStandardFont.Get).ToList();

        // Assert: each font's name, and spot checks of Adobe's metrics
        Assert.Equal(expected, fonts.Select(font => font.BaseFontName));
        Assert.All(fonts, font => Assert.True(font.Metrics.Ascent > font.Metrics.Descent));
        Assert.Equal(718, PdfStandardFont.Helvetica.Metrics.CapHeight);
        Assert.Equal(450, PdfStandardFont.TimesRoman.Metrics.XHeight);
        Assert.True(PdfStandardFont.CourierBoldOblique.Metrics.IsFixedPitch);
        Assert.True(PdfStandardFont.HelveticaOblique.Metrics.ItalicAngle < 0);
    }

    /// <summary>
    ///     Proves that text is encoded for the text fonts and the symbolic fonts, and that characters a font cannot
    ///     show are substituted or rejected as the caller chooses.
    /// </summary>
    [Fact]
    public void PdfKitCore_TextEncoding_TextAndSymbolicFonts_EncodeSubstituteOrReject()
    {
        // Act: encode Latin text with WinAnsi characters, Greek for Symbol, a dingbat, and a character the font cannot encode
        var latin = PdfStandardFont.TimesItalic.Encode("\u201CNa\u00EFve\u201D \u2013 \u20AC1");
        var greek = PdfStandardFont.Symbol.Encode("\u03A9\u03B1");
        var dingbat = PdfStandardFont.ZapfDingbats.Encode("\u2702");
        var substituted = PdfStandardFont.Helvetica.Encode("\u4E2D");

        // Assert: the WinAnsi and built-in codes, the substitute, and a rejection
        Assert.Equal([0x93, 0x4E, 0x61, 0xEF, 0x76, 0x65, 0x94, 0x20, 0x96, 0x20, 0x80, 0x31], latin);
        Assert.Equal([0x57, 0x61], greek);
        Assert.Equal([0x22], dingbat);
        Assert.Equal([0x3F], substituted);
        Assert.Throws<ArgumentException>(
            () => PdfStandardFont.Helvetica.Encode("\u4E2D", PdfUnmappableCharacterHandling.Throw));
    }

    /// <summary>
    ///     Proves that text is measured at a font size with and without kerning, and that line heights follow the
    ///     font metrics.
    /// </summary>
    [Fact]
    public void PdfKitCore_TextMeasurement_HelveticaAndTimes_MatchAdobeMetrics()
    {
        // Arrange: a word with kerned pairs
        const string text = "AVATAR";

        // Act: measure it in Helvetica and Times-Roman at 10 points
        var helvetica = PdfStandardFont.Helvetica.MeasureWidth(text, 10);
        var helveticaKerned = PdfStandardFont.Helvetica.MeasureWidth(text, 10, kerning: true);
        var lineHeight = PdfStandardFont.TimesRoman.GetLineHeight(10);

        // Assert: 3 × 667 + 667 + 611 + 722 = 4,001 units, less the A-V, V-A, A-T, and T-A pairs (−70, −80, −120,
        // −120), and Times-Roman's (683 + 217) / 1000 × 10
        Assert.Equal(40.01, helvetica, 10);
        Assert.Equal(36.11, helveticaKerned, 10);
        Assert.Equal(9.0, lineHeight, 10);
    }

    /// <summary>
    ///     Proves that the library carries the license notices of the third-party font data it embeds.
    /// </summary>
    [Fact]
    public void PdfKitCore_ThirdPartyNotices_FontData_NoticesEmbeddedInLibrary()
    {
        // Arrange: the library assembly
        var assembly = typeof(PdfStandardFont).Assembly;

        // Act: read the embedded notice and glyph list
        var notice = Encoding.Latin1.GetString(ReadResource(assembly, "DemaConsulting.PdfKit.Fonts.Data.MustRead.html.gz"));
        var glyphList = Encoding.Latin1.GetString(ReadResource(assembly, "DemaConsulting.PdfKit.Fonts.Data.glyphlist.txt.gz"));

        // Assert: Adobe's AFM notice and the BSD license of the glyph list are retained
        Assert.Contains("the AFM files are not distributed without this file", notice, StringComparison.Ordinal);
        Assert.Contains("Copyright 2002-2019 Adobe", glyphList, StringComparison.Ordinal);
        Assert.Contains("Redistribution and use in source and binary forms", glyphList, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the library stores the standard font data compressed to at most a third of its size, and that
    ///     the stored data decompresses to the unmodified third-party files.
    /// </summary>
    [Fact]
    public void PdfKitCore_CompactFontData_EmbeddedData_CompressedAndUnmodified()
    {
        // Arrange: the library assembly and its font data resources
        var assembly = typeof(PdfStandardFont).Assembly;
        var names = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith("DemaConsulting.PdfKit.Fonts.Data.", StringComparison.Ordinal))
            .ToList();

        // Act: measure the stored and the decompressed size of every file, and hash two of them
        var stored = names.Sum(name => ResourceLength(assembly, name));
        var original = names.Sum(name => (long)ReadResource(assembly, name).Length);
        var helvetica = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            ReadResource(assembly, "DemaConsulting.PdfKit.Fonts.Data.Helvetica.afm.gz")));
        var notice = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            ReadResource(assembly, "DemaConsulting.PdfKit.Fonts.Data.MustRead.html.gz")));

        // Assert: 14 AFM files, the notice, and two glyph lists; at most a third of the size; and the checksums
        // recorded in the provenance README when the files were imported
        Assert.Equal(17, names.Count);
        Assert.True(stored * 3 <= original, $"The font data is stored in {stored} of {original} bytes.");
        Assert.Equal("DB772F2830FB6D000907791D8D26A12524D96943A9A739E520EE855C6B25C96F", helvetica);
        Assert.Equal("B226BFC00E1B8B8A80C7B3CFBBC322D13B4B0401F94CDEAFDD93B2210AD802EB", notice);
    }

    /// <summary>
    ///     Proves that gray, RGB, and CMYK JPEGs, baseline and progressive, become images with their size, depth,
    ///     and color space.
    /// </summary>
    [Fact]
    public void PdfKitCore_JpegImages_GrayRgbCmyk_ReportSizeAndColorSpace()
    {
        // Arrange: a baseline gray JPEG, a progressive RGB JPEG, and an Adobe CMYK JPEG
        var gray = TestJpegBuilder.Create(800, 600, 1);
        var rgb = TestJpegBuilder.Create(1024, 768, 3, 0xC2);
        var cmyk = TestJpegBuilder.Create(300, 200, 4, adobeTransform: 2);

        // Act: create the images, one from a stream
        var grayImage = PdfImage.FromJpeg(gray);
        using var rgbStream = new MemoryStream(rgb);
        var rgbImage = PdfImage.FromJpeg(rgbStream);
        var cmykImage = PdfImage.FromJpeg(cmyk);

        // Assert: the size, 8-bit depth, and color space of each
        Assert.Equal((800, 600, 8, PdfImageColorSpace.DeviceGray), Describe(grayImage));
        Assert.Equal((1024, 768, 8, PdfImageColorSpace.DeviceRgb), Describe(rgbImage));
        Assert.Equal((300, 200, 8, PdfImageColorSpace.DeviceCmyk), Describe(cmykImage));
        Assert.False(grayImage.HasAlpha || rgbImage.HasAlpha || cmykImage.HasAlpha);
    }

    /// <summary>
    ///     Proves that gray, RGB, and palette PNGs are embedded with their image data unchanged, saved, and decoded
    ///     again to the samples written, through the library's own Flate and PNG predictor reading path, with their
    ///     key color and transparent palette entry as color key masks.
    /// </summary>
    [Fact]
    public void PdfKitCore_PngImages_GrayRgbPalette_EmbeddedUnchangedAndDecodable()
    {
        // Arrange: a 1-bit gray PNG with a key color, a 16-bit RGB PNG, and a 4-bit palette PNG whose entry 0 is
        // transparent
        var graySamples = TestPngWriter.CreatePattern(9, 7, 1, 1);
        var rgbSamples = TestPngWriter.CreatePattern(9, 7, 3, 16);
        var paletteSamples = TestPngWriter.CreateSamples(9, 7, 1, 4, (x, y, _) => (x + y) % 3);
        var files = new[]
        {
            TestPngWriter.Write(9, 7, 0, 1, graySamples, transparency: [0, 1]),
            TestPngWriter.Write(9, 7, 2, 16, rgbSamples, imageDataChunks: 3),
            TestPngWriter.Write(
                9, 7, 3, 4, paletteSamples, palette: [0, 0, 0, 128, 128, 128, 255, 255, 255], transparency: [0]),
        };
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.Letter);

        // Act: create the images, draw them, then save and reopen
        var images = files.Select(file => PdfImage.FromPng(file)).ToArray();
        page.BeginContent()
            .DrawImage(images[0], 72, 500, 90, 70)
            .DrawImage(images[1], 200, 500, 90, 70)
            .DrawImage(images[2], 328, 500, 90, 70)
            .Finish();
        using var saved = PdfDocument.Open(document.ToArray());
        var resources = saved.Resolve<PdfDictionary>(saved.Pages[0].Resources["XObject"])!;
        string[] imageNames = ["Im1", "Im2", "Im3"];
        var streams = imageNames.Select(name => saved.Resolve<PdfStream>(resources[name])!).ToArray();

        // Assert: the reported depth, color space, and masks
        Assert.Equal((9, 7, 1, PdfImageColorSpace.DeviceGray), Describe(images[0]));
        Assert.True(images[0].HasColorKeyMask);
        Assert.Equal((9, 7, 16, PdfImageColorSpace.DeviceRgb), Describe(images[1]));
        Assert.False(images[1].HasAlpha || images[1].HasColorKeyMask);
        Assert.Equal((9, 7, 4, PdfImageColorSpace.Indexed), Describe(images[2]));
        Assert.True(images[2].HasColorKeyMask);
        Assert.False(images[2].HasAlpha);

        // Assert: each saved stream holds the PNG image data unchanged with the PNG predictor parameters
        var colors = new[] { 1, 3, 1 };
        var depths = new[] { 1, 16, 4 };
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(new PdfName("FlateDecode"), streams[i].Dictionary["Filter"]);
            Assert.Equal(TestPngWriter.ReadImageData(files[i]), streams[i].EncodedData.ToArray());
            var parameters = saved.Resolve<PdfDictionary>(streams[i].Dictionary["DecodeParms"])!;
            Assert.Equal(15, Assert.IsType<PdfInteger>(parameters["Predictor"]).Value);
            Assert.Equal(colors[i], Assert.IsType<PdfInteger>(parameters["Colors"]).Value);
            Assert.Equal(depths[i], Assert.IsType<PdfInteger>(parameters["BitsPerComponent"]).Value);
            Assert.Equal(9, Assert.IsType<PdfInteger>(parameters["Columns"]).Value);
        }

        // Assert: the masks are on the gray key and on the palette index
        Assert.Equal(new long[] { 1, 1 }, saved.Resolve<PdfArray>(streams[0].Dictionary["Mask"])!.Select(item => ((PdfInteger)item).Value));
        Assert.Equal(new long[] { 0, 0 }, saved.Resolve<PdfArray>(streams[2].Dictionary["Mask"])!.Select(item => ((PdfInteger)item).Value));

        // Assert: decoding the saved streams again gives the samples written
        Assert.Equal(graySamples, streams[0].GetDecodedData(saved));
        Assert.Equal(rgbSamples, streams[1].GetDecodedData(saved));
        Assert.Equal(paletteSamples, streams[2].GetDecodedData(saved));
    }

    /// <summary>
    ///     Proves that PNGs whose pixels would have to be decoded (alpha channels, interlacing, and partially
    ///     transparent palette entries) are rejected as unsupported with guidance, and that the documented fallback,
    ///     the decoded pixels passed with a separate alpha buffer, keeps their transparency.
    /// </summary>
    [Fact]
    public void PdfKitCore_PngImagesNeedingDecoding_AlphaInterlaceOrPaletteAlpha_ThrowUnsupported()
    {
        // Arrange: an RGBA PNG with known samples, a gray-and-alpha PNG, an interlaced gray PNG, and a palette PNG
        // with a half-transparent entry
        var rgbaSamples = TestPngWriter.CreateSamples(4, 2, 4, 8, (x, _, c) => c == 3 ? x * 85 : 200 - (c * 50));
        var files = new[]
        {
            TestPngWriter.Write(4, 2, 6, 8, rgbaSamples),
            TestPngWriter.Write(4, 2, 4, 8, TestPngWriter.CreatePattern(4, 2, 2, 8)),
            TestPngWriter.Write(4, 2, 0, 8, TestPngWriter.CreatePattern(4, 2, 1, 8), interlaced: true),
            TestPngWriter.Write(4, 2, 3, 8, new byte[8], palette: [0, 0, 0, 9, 9, 9], transparency: [128]),
        };

        // Act: create each PNG image, then the fallback image from the decoded RGBA samples
        var errors = files.Select(png => Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromPng(png))).ToArray();
        var rgb = Enumerable.Range(0, 8).SelectMany(p => rgbaSamples.Skip(p * 4).Take(3)).ToArray();
        var alpha = Enumerable.Range(0, 8).Select(p => rgbaSamples[(p * 4) + 3]).ToArray();
        var fallback = PdfImage.FromPixels(rgb, 4, 2, PdfPixelFormat.Rgb24, alpha);

        // Assert: every rejection names the remedy and has the code of its variant, and the fallback image keeps the
        // alpha as a soft mask
        Assert.All(errors, error => Assert.Contains("FromPixels", error.Message, StringComparison.Ordinal));
        Assert.Equal(
            [PdfErrorCodes.ImagePngAlpha, PdfErrorCodes.ImagePngAlpha, PdfErrorCodes.ImagePngInterlaced, PdfErrorCodes.ImagePngPaletteTransparency],
            errors.Select(error => error.Code));
        Assert.Equal((4, 2, 8, PdfImageColorSpace.DeviceRgb), Describe(fallback));
        Assert.True(fallback.HasAlpha);
    }

    /// <summary>
    ///     Proves that JP2 files and raw JPEG 2000 codestreams become images that report their size, depth, and color
    ///     space, with the alpha channel a channel definition declares, and that a layout that cannot be described is
    ///     unsupported.
    /// </summary>
    [Fact]
    public void PdfKitCore_Jpeg2000Images_Jp2AndCodestream_ReportHeaderAndAlpha()
    {
        // Arrange: a gray JP2 file, an RGB JP2 file with alpha, a CMYK codestream, and a codestream of two components
        var gray = TestJpeg2000Builder.Jp2(640, 480, 1, 17);
        var rgba = TestJpeg2000Builder.Jp2(320, 200, 4, channels: [(0, 0, 1), (1, 0, 2), (2, 0, 3), (3, 1, 0)]);
        var cmyk = TestJpeg2000Builder.Codestream(100, 50, 4, 10);

        // Act: create the images, one from a stream
        var grayImage = PdfImage.FromJpeg2000(gray);
        using var rgbaStream = new MemoryStream(rgba);
        var rgbaImage = PdfImage.FromJpeg2000(rgbaStream);
        var cmykImage = PdfImage.FromJpeg2000(cmyk);

        // Assert: the size, depth, color space, and alpha of each
        Assert.Equal((640, 480, 8, PdfImageColorSpace.DeviceGray), Describe(grayImage));
        Assert.Equal((320, 200, 8, PdfImageColorSpace.DeviceRgb), Describe(rgbaImage));
        Assert.Equal((100, 50, 10, PdfImageColorSpace.DeviceCmyk), Describe(cmykImage));
        Assert.Equal([false, true, false], [grayImage.HasAlpha, rgbaImage.HasAlpha, cmykImage.HasAlpha]);
        var error = Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromJpeg2000(TestJpeg2000Builder.Codestream(8, 8, 2)));
        Assert.Equal(PdfErrorCodes.ImageJpeg2000Unsupported, error.Code);
    }

    /// <summary>
    ///     Proves that CCITT Group 3 and Group 4 TIFF files become bilevel images whose strips are embedded unchanged,
    ///     that other TIFF compressions are unsupported with the TIFF code, and that the images are written to and read
    ///     back from a saved document with their decode parameters.
    /// </summary>
    [Fact]
    public void PdfKitCore_TiffImages_CcittGroup3And4_EmbedStripsWithDecodeParameters()
    {
        // Arrange: a Group 4 file (big-endian), a Group 3 file with fill bits, and a PackBits file
        byte[] g4Strip = [0x26, 0xA0, 0x3F, 0x00, 0x10, 0x01];
        byte[] g3Strip = [0x00, 0x18, 0xAA, 0x55];
        var g4 = TestTiffBuilder.Ccitt(200, 100, 4, [g4Strip], littleEndian: false);
        var g3 = TestTiffBuilder.Ccitt(64, 8, 3, [g3Strip], t4Options: 4);
        using var document = PdfDocument.Create();

        // Act: create the images, draw them, then save and reopen
        var images = new[] { PdfImage.FromTiff(g4), PdfImage.FromTiff(g3) };
        document.AddPage(PdfPageSize.Letter).BeginContent()
            .DrawImage(images[0], 72, 500, 100, 50)
            .DrawImage(images[1], 200, 500, 64, 8)
            .Finish();
        using var saved = PdfDocument.Open(document.ToArray());
        var found = PdfImageExtractor.Extract(saved.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: bilevel gray images over the unchanged strips, with the parameters of the tags
        Assert.Equal((200, 100, 1, PdfImageColorSpace.DeviceGray), Describe(images[0]));
        Assert.Equal(g4Strip, found[0].EncodedData.ToArray());
        Assert.Equal(g3Strip, found[1].EncodedData.ToArray());
        Assert.Equal(["CCITTFaxDecode"], found[0].Filters.Select(filter => filter.Value));
        var group4 = Assert.IsType<PdfDictionary>(found[0].DecodeParms);
        Assert.Equal(-1, Assert.IsType<PdfInteger>(group4["K"]).Value);
        Assert.Equal(200, Assert.IsType<PdfInteger>(group4["Columns"]).Value);
        var group3 = Assert.IsType<PdfDictionary>(found[1].DecodeParms);
        Assert.Equal(PdfBoolean.True, group3["EncodedByteAlign"]);

        // Assert: other compressions are unsupported with the TIFF code
        var error = Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromTiff(TestTiffBuilder.Ccitt(8, 8, 32773, [[1, 2, 3]])));
        Assert.Equal(PdfErrorCodes.ImageTiffUnsupported, error.Code);
    }

    /// <summary>
    ///     Proves that the images of a built document that need no decoding (PNG, JPEG, JPEG 2000, and CCITT TIFF
    ///     images) are exported as files with their compressed data unchanged, and that an image that needs decoding is
    ///     refused with its reason code.
    /// </summary>
    [Fact]
    public void PdfKitCore_ExportImages_EmbeddedImages_FilesWithUnchangedData()
    {
        // Arrange: one image of each kind and a pixel image, saved and reopened
        var png = TestPngWriter.Write(6, 4, 2, 8, TestPngWriter.CreatePattern(6, 4, 3, 8), imageDataChunks: 2);
        var jpeg = TestJpegBuilder.Create(8, 8, 3);
        var jp2 = TestJpeg2000Builder.Jp2(16, 16, 3);
        byte[] strip = [0x26, 0xA0, 0x3F, 0x00, 0x10, 0x01];
        var tiff = TestTiffBuilder.Ccitt(64, 32, 4, [strip]);
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .DrawImage(PdfImage.FromPng(png), 10, 10, 60, 40)
            .DrawImage(PdfImage.FromJpeg(jpeg), 100, 10, 40, 40)
            .DrawImage(PdfImage.FromJpeg2000(jp2), 200, 10, 40, 40)
            .DrawImage(PdfImage.FromTiff(tiff), 300, 10, 64, 32)
            .DrawImage(PdfImage.FromPixels([1, 2, 3], 1, 1, PdfPixelFormat.Rgb24), 400, 10, 10, 10)
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: export every image of the page
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var results = images.Select(image => (Ok: image.TryExportFile(out var file, out var reason, TestContext.Current.CancellationToken), File: file, Reason: reason)).ToArray();

        // Assert: the file types, and the compressed data inside each unchanged
        Assert.Equal([".png", ".jpg", ".jp2", ".tif"], results.Take(4).Select(result => result.File!.Extension));
        Assert.Equal(TestPngWriter.ReadImageData(png), TestPngWriter.ReadImageData(results[0].File!.Data.ToArray()));
        Assert.Equal(jpeg, results[1].File!.Data.ToArray());
        Assert.Equal(jp2, results[2].File!.Data.ToArray());
        Assert.Equal(strip, new TestTiffReader(results[3].File!.Data.ToArray()).GetStrips());

        // Assert: the pixel image needs a decoder
        Assert.Equal((false, PdfErrorCodes.ExportNeedsDecode), (results[4].Ok, results[4].Reason));
    }

    /// <summary>
    ///     Proves that raw gray, RGB, and RGBA pixel buffers, and gray or RGB buffers with a separate alpha buffer,
    ///     become 8-bit images, with alpha only where a pixel is not opaque.
    /// </summary>
    [Fact]
    public void PdfKitCore_PixelImages_GrayRgbRgba_ReportColorSpaceAndAlpha()
    {
        // Arrange: 2 × 2 buffers; one RGBA buffer fully opaque and one with a transparent pixel
        byte[] opaque = [1, 2, 3, 255, 4, 5, 6, 255, 7, 8, 9, 255, 10, 11, 12, 255];
        byte[] translucent = [.. opaque[..^1], 0];

        // Act: create the images, two with a separate alpha buffer
        var gray = PdfImage.FromPixels([0, 85, 170, 255], 2, 2, PdfPixelFormat.Gray8);
        var rgb = PdfImage.FromPixels(new byte[12], 2, 2, PdfPixelFormat.Rgb24);
        var opaqueImage = PdfImage.FromPixels(opaque, 2, 2, PdfPixelFormat.Rgba32);
        var translucentImage = PdfImage.FromPixels(translucent, 2, 2, PdfPixelFormat.Rgba32);
        var grayWithAlpha = PdfImage.FromPixels([0, 85, 170, 255], 2, 2, PdfPixelFormat.Gray8, [255, 128, 0, 255]);
        var rgbWithOpaqueAlpha = PdfImage.FromPixels(new byte[12], 2, 2, PdfPixelFormat.Rgb24, [255, 255, 255, 255]);

        // Assert: color spaces at 8 bits, and alpha for the translucent buffers only
        Assert.Equal((2, 2, 8, PdfImageColorSpace.DeviceGray), Describe(gray));
        Assert.Equal((2, 2, 8, PdfImageColorSpace.DeviceRgb), Describe(rgb));
        Assert.Equal((2, 2, 8, PdfImageColorSpace.DeviceRgb), Describe(opaqueImage));
        Assert.False(opaqueImage.HasAlpha);
        Assert.True(translucentImage.HasAlpha);
        Assert.Equal((2, 2, 8, PdfImageColorSpace.DeviceGray), Describe(grayWithAlpha));
        Assert.True(grayWithAlpha.HasAlpha);
        Assert.False(rgbWithOpaqueAlpha.HasAlpha);
    }

    /// <summary>
    ///     Proves that corrupt image data is rejected as malformed, unsupported image variants as unsupported, and
    ///     invalid pixel buffers as invalid arguments, when the image is created.
    /// </summary>
    [Fact]
    public void PdfKitCore_InvalidImages_CorruptOrUnsupported_ThrowDocumentedExceptions()
    {
        // Arrange: a PNG with a damaged CRC, a JPEG cut off before its scan, and a lossless JPEG
        var png = TestPngWriter.Write(4, 4, 2, 8, TestPngWriter.CreatePattern(4, 4, 3, 8));
        png[^5] ^= 0x10;
        var jpeg = TestJpegBuilder.Create(8, 8, 3)[..40];
        var lossless = TestJpegBuilder.Create(8, 8, 3, 0xC3);

        // Act / Assert: the documented exception for each
        var pngError = Assert.Throws<PdfFormatException>(() => PdfImage.FromPng(png));
        Assert.NotNull(pngError.Offset);
        Assert.Throws<PdfFormatException>(() => PdfImage.FromJpeg(jpeg));
        Assert.Throws<PdfUnsupportedFeatureException>(() => PdfImage.FromJpeg(lossless));
        Assert.Throws<ArgumentException>(() => PdfImage.FromPixels(new byte[5], 2, 2, PdfPixelFormat.Gray8));
    }

    /// <summary>
    ///     Proves that shapes, colors, line styles, transformations, and clipping drawn with the content builder on
    ///     a new page are saved and read back as the expected content stream.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawGraphics_ShapesAndColors_SavedAndReopened()
    {
        // Arrange: a created document with one page
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.Letter);

        // Act: draw a clipped, rotated, dashed rounded rectangle and a filled CMYK ellipse, then save and reopen
        page.BeginContent()
            .SaveState()
            .Rectangle(0, 0, 300, 300).Clip().EndPath()
            .Translate(100, 100).Rotate(90)
            .SetLineWidth(2).SetLineCap(PdfLineCap.Round).SetLineJoin(PdfLineJoin.Round).SetMiterLimit(2)
            .SetDashPattern([4, 2], 1).SetStrokeColor(PdfColor.FromRgb(0, 0.5, 1))
            .RoundedRectangle(0, 0, 80, 40, 8).Stroke()
            .RestoreState()
            .SetFillColor(PdfColor.FromCmyk(0, 1, 1, 0)).Ellipse(400, 400, 50, 25).Fill()
            .SetFillColor(PdfColor.FromGray(0.5)).MoveTo(10, 10).LineTo(60, 10).CurveTo(60, 40, 10, 40, 10, 10).ClosePath().FillAndStroke()
            .Finish();
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the decoded content starts with the clip and transformation and holds every drawing operator
        var content = Encoding.ASCII.GetString(saved.Pages[0].GetContentData());
        Assert.StartsWith(
            "q\n0 0 300 300 re\nW\nn\n1 0 0 1 100 100 cm\n0 1 -1 0 0 0 cm\n2 w\n1 J\n1 j\n2 M\n[4 2] 1 d\n0 0.5 1 RG\n8 0 m\n",
            content,
            StringComparison.Ordinal);
        Assert.Contains("h\nS\nQ\n0 1 1 0 k\n450 400 m\n", content, StringComparison.Ordinal);
        Assert.EndsWith("0.5 g\n10 10 m\n60 10 l\n60 40 10 40 10 10 c\nh\nB\n", content, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that content appended to a page of an existing file is isolated from the existing content, that a
    ///     second append wraps only itself, and that both survive an incremental save.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawGraphics_AppendToExistingPage_IsolatedAndSavedIncrementally()
    {
        // Arrange: a fixture page with LZW-encoded content
        using var document = PdfDocument.Open(FixtureLoader.Load("content-stream-lzw.pdf"));
        var original = Encoding.ASCII.GetString(document.Pages[0].GetContentData());

        // Act: append two stamps and save incrementally
        document.Pages[0].BeginContent().SetFillColor(PdfColor.FromRgb(1, 0, 0)).Rectangle(5, 5, 10, 10).Fill().Finish();
        document.Pages[0].BeginContent().SetFillColor(PdfColor.FromRgb(0, 0, 1)).Rectangle(20, 5, 10, 10).Fill().Finish();
        using var saved = PdfDocument.Open(document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

        // Assert: the original content in q … Q once, then each stamp in its own q … Q
        Assert.Equal(
            "q\n\n" + original + "\nQ\nq\n1 0 0 rg\n5 5 10 10 re\nf\nQ\n\nq\n0 0 1 rg\n20 5 10 10 re\nf\nQ\n",
            Encoding.ASCII.GetString(saved.Pages[0].GetContentData()));
    }

    /// <summary>
    ///     Proves that text in standard fonts, including kerned text, Symbol, and ZapfDingbats, is saved with font
    ///     dictionaries that name the font and its encoding, and with the encoded text in the content stream.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawText_StandardFontsKerned_SavedWithFontDictionaries()
    {
        // Arrange: a created document with one page
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A4);

        // Act: show text in four fonts, kerned in Helvetica, then save and reopen
        page.BeginContent()
            .BeginText()
            .SetFont(PdfStandardFont.Helvetica, 24).SetTextLeading(30).MoveText(72, 760).ShowText("AVATAR \u20AC", kerning: true)
            .SetFont(PdfStandardFont.TimesBoldItalic, 12).NextLineShowText("Caf\u00E9")
            .SetFont(PdfStandardFont.Symbol, 12).NextLine().ShowText("\u03B1\u2264\u03C9")
            .SetFont(PdfStandardFont.ZapfDingbats, 12).NextLine().ShowText("\u2713\u2702")
            .EndText()
            .Finish();
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the encoded, kerned text in the content stream
        var content = Encoding.Latin1.GetString(saved.Pages[0].GetContentData());
        Assert.Contains("/F1 24 Tf\n30 TL\n72 760 Td\n[(A) 70 (V) 80 (A) 120 (T) 120 (AR \u0080)] TJ\n", content, StringComparison.Ordinal);
        Assert.Contains("/F2 12 Tf\n(Caf\u00E9) '\n", content, StringComparison.Ordinal);
        Assert.Contains("/F3 12 Tf\nT*\n(a\u00A3w) Tj\n", content, StringComparison.Ordinal);
        Assert.Contains("/F4 12 Tf\nT*\n(3\u0022) Tj\n", content, StringComparison.Ordinal);

        // Assert: the font dictionaries: Type1 standard fonts, WinAnsiEncoding for the text fonts only
        var fonts = saved.Resolve<PdfDictionary>(saved.Pages[0].Resources["Font"])!;
        var expected = new (string Name, string BaseFont, bool WinAnsi)[]
        {
            ("F1", "Helvetica", true), ("F2", "Times-BoldItalic", true), ("F3", "Symbol", false), ("F4", "ZapfDingbats", false),
        };
        foreach (var (name, baseFont, winAnsi) in expected)
        {
            var font = saved.Resolve<PdfDictionary>(fonts[name])!;
            Assert.Equal(new PdfName("Font"), font["Type"]);
            Assert.Equal(new PdfName("Type1"), font["Subtype"]);
            Assert.Equal(new PdfName(baseFont), font["BaseFont"]);
            Assert.Equal(winAnsi, font.ContainsKey("Encoding"));
            if (winAnsi)
            {
                Assert.Equal(new PdfName("WinAnsiEncoding"), font["Encoding"]);
            }
        }
    }

    /// <summary>
    ///     Proves that JPEG, PNG, and pixel images drawn on a page are saved as image XObjects with their masks: the
    ///     JPEG data unchanged with DCTDecode, the PNG image data unchanged with its transparent palette entry as a
    ///     color key mask, and pixel samples and alpha that decode to the input.
    /// </summary>
    [Fact]
    public void PdfKitCore_DrawImages_JpegPngAndPixels_SavedAsImageXObjects()
    {
        // Arrange: a JPEG, a palette PNG with a transparent entry, and an RGBA pixel buffer with varying alpha
        var jpegData = TestJpegBuilder.Create(64, 48, 3);
        var paletteSamples = TestPngWriter.CreateSamples(4, 2, 1, 2, (x, _, _) => x);
        var pngData = TestPngWriter.Write(
            4, 2, 3, 2, paletteSamples, palette: [0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255], transparency: [0]);
        byte[] rgba = [200, 0, 0, 0, 0, 200, 0, 85, 0, 0, 200, 170, 9, 9, 9, 255];
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.Letter);

        // Act: draw the three images, then save and reopen
        page.BeginContent()
            .DrawImage(PdfImage.FromJpeg(jpegData), 72, 500, 128, 96)
            .DrawImage(PdfImage.FromPng(pngData), 250, 500, 100, 50)
            .DrawImage(PdfImage.FromPixels(rgba, 2, 2, PdfPixelFormat.Rgba32), 400, 500, 50, 50)
            .Finish();
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the placement operators
        Assert.Equal(
            "q\n128 0 0 96 72 500 cm\n/Im1 Do\nQ\nq\n100 0 0 50 250 500 cm\n/Im2 Do\nQ\nq\n50 0 0 50 400 500 cm\n/Im3 Do\nQ\n",
            Encoding.ASCII.GetString(saved.Pages[0].GetContentData()));

        // Assert: the JPEG XObject holds the original bytes with DCTDecode
        var images = saved.Resolve<PdfDictionary>(saved.Pages[0].Resources["XObject"])!;
        var jpeg = saved.Resolve<PdfStream>(images["Im1"])!;
        Assert.Equal(new PdfName("Image"), jpeg.Dictionary["Subtype"]);
        Assert.Equal(new PdfName("DCTDecode"), jpeg.Dictionary["Filter"]);
        Assert.Equal(jpegData, jpeg.EncodedData.ToArray());

        // Assert: the PNG XObject is indexed with a color key mask on index 0, and decodes to the palette indices
        var png = saved.Resolve<PdfStream>(images["Im2"])!;
        Assert.Equal(new PdfName("Indexed"), saved.Resolve<PdfArray>(png.Dictionary["ColorSpace"])![0]);
        Assert.Equal(TestPngWriter.ReadImageData(pngData), png.EncodedData.ToArray());
        Assert.Equal(0, Assert.IsType<PdfInteger>(saved.Resolve<PdfArray>(png.Dictionary["Mask"])![0]).Value);
        Assert.Equal(paletteSamples, png.GetDecodedData(saved));

        // Assert: the pixel XObject decodes to the RGB samples, with a gray soft mask holding the alpha
        var pixels = saved.Resolve<PdfStream>(images["Im3"])!;
        Assert.Equal(new PdfName("DeviceRGB"), pixels.Dictionary["ColorSpace"]);
        Assert.Equal(new byte[] { 200, 0, 0, 0, 200, 0, 0, 0, 200, 9, 9, 9 }, pixels.GetDecodedData(saved));
        var mask = saved.Resolve<PdfStream>(pixels.Dictionary["SMask"])!;
        Assert.Equal(new PdfName("DeviceGray"), mask.Dictionary["ColorSpace"]);
        Assert.Equal(new byte[] { 0, 85, 170, 255 }, mask.GetDecodedData(saved));
    }
    /// <summary>
    ///     Proves that a font, image, and graphics state used on several pages are saved once each, that each page
    ///     names its resources uniquely, and that names already used by an existing file are not overwritten.
    /// </summary>
    [Fact]
    public void PdfKitCore_ContentResources_SharedAcrossPagesAndExistingNames_SavedOnce()
    {
        // Arrange: a file whose page uses /F1 and /Im1 for its own resources, plus two new pages
        using var document = PdfDocument.Open(new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 300] /Resources << /Font << /F1 4 0 R >> /XObject << /Im1 5 0 R >> >> >>")
            .Object(4, "<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>")
            .Stream(5, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8", [0])
            .ClassicXref("/Root 1 0 R")
            .Build());
        document.AddPage(PdfPageSize.A5);
        document.AddPage(PdfPageSize.A5);
        var image = PdfImage.FromPixels([1, 2, 3, 4], 2, 2, PdfPixelFormat.Gray8);
        var state = new PdfExtGState { FillAlpha = 0.5 };

        // Act: draw the same resources on all three pages, then save and reopen
        foreach (var page in document.Pages)
        {
            page.BeginContent()
                .SetGraphicsState(state).DrawImage(image)
                .BeginText().SetFont(PdfStandardFont.Helvetica, 10).ShowText("x").EndText()
                .Finish();
        }

        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the existing page got the next free names and keeps its own resources
        var existingFonts = saved.Resolve<PdfDictionary>(saved.Pages[0].Resources["Font"])!;
        var existingImages = saved.Resolve<PdfDictionary>(saved.Pages[0].Resources["XObject"])!;
        Assert.Equal(["F1", "F2"], existingFonts.Keys.Select(key => key.Value));
        Assert.Equal(["Im1", "Im2"], existingImages.Keys.Select(key => key.Value));
        Assert.Equal(new PdfName("Courier"), saved.Resolve<PdfDictionary>(existingFonts["F1"])!["BaseFont"]);

        // Assert: the new pages use /F1, /Im1, and /GS1 for the same objects as the existing page's new names
        foreach (var page in saved.Pages.Skip(1))
        {
            Assert.Equal(existingFonts["F2"], saved.Resolve<PdfDictionary>(page.Resources["Font"])!["F1"]);
            Assert.Equal(existingImages["Im2"], saved.Resolve<PdfDictionary>(page.Resources["XObject"])!["Im1"]);
            Assert.Equal(
                saved.Resolve<PdfDictionary>(saved.Pages[0].Resources["ExtGState"])!["GS1"],
                saved.Resolve<PdfDictionary>(page.Resources["ExtGState"])!["GS1"]);
        }
    }

    /// <summary>
    ///     Proves that opacity, blend modes, and a transparency group are saved as graphics state parameter
    ///     dictionaries and a form group.
    /// </summary>
    [Fact]
    public void PdfKitCore_Transparency_OpacityBlendModeAndGroup_Saved()
    {
        // Arrange: a document, a page, and an isolated group form
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A5);
        var form = document.CreateFormXObject(
            new PdfRectangle(0, 0, 100, 100),
            group: new PdfTransparencyGroup { ColorSpace = PdfDeviceColorSpace.DeviceRgb, IsIsolated = true });
        form.BeginContent().SetFillColor(PdfColor.FromRgb(0, 1, 0)).Circle(50, 50, 50).Fill().Finish();

        // Act: draw with a translucent multiply state, then the group form, and save
        page.BeginContent()
            .SaveState()
            .SetGraphicsState(new PdfExtGState { FillAlpha = 0.25, StrokeAlpha = 0.75, BlendMode = PdfBlendMode.Multiply })
            .DrawForm(form, 10, 10)
            .RestoreState()
            .Finish();
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the content, the parameter dictionary, and the form's group
        Assert.Equal(
            "q\n/GS1 gs\nq\n1 0 0 1 10 10 cm\n/Fm1 Do\nQ\nQ\n",
            Encoding.ASCII.GetString(saved.Pages[0].GetContentData()));
        var state = saved.Resolve<PdfDictionary>(saved.Resolve<PdfDictionary>(saved.Pages[0].Resources["ExtGState"])!["GS1"])!;
        Assert.Equal(new PdfName("ExtGState"), state["Type"]);
        Assert.Equal(0.25, saved.Resolve<PdfNumber>(state["ca"])!.ToDouble());
        Assert.Equal(0.75, saved.Resolve<PdfNumber>(state["CA"])!.ToDouble());
        Assert.Equal(new PdfName("Multiply"), state["BM"]);
        var formStream = saved.Resolve<PdfStream>(saved.Resolve<PdfDictionary>(saved.Pages[0].Resources["XObject"])!["Fm1"])!;
        var group = saved.Resolve<PdfDictionary>(formStream.Dictionary["Group"])!;
        Assert.Equal(new PdfName("Transparency"), group["S"]);
        Assert.Equal(new PdfName("DeviceRGB"), group["CS"]);
        Assert.Equal(PdfBoolean.True, group["I"]);
    }

    /// <summary>
    ///     Proves that marked-content sequences with tags, property lists, and marked-content identifiers are saved
    ///     in the content stream.
    /// </summary>
    [Fact]
    public void PdfKitCore_MarkedContent_TagsPropertiesAndMcid_Saved()
    {
        // Arrange: a document with one page
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A5);

        // Act: mark an artifact with properties and a paragraph with an MCID, then save
        page.BeginContent()
            .BeginMarkedContent(new PdfName("Artifact"), new PdfDictionary { ["Type"] = new PdfName("Layout") })
            .Rectangle(0, 0, 10, 10).Stroke()
            .EndMarkedContent()
            .BeginText().SetFont(PdfStandardFont.Courier, 10)
            .BeginMarkedContent(new PdfName("P"), 7).ShowText("tagged").EndMarkedContent()
            .BeginMarkedContent(new PdfName("Span")).ShowText("!").EndMarkedContent()
            .EndText()
            .Finish();
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the sequences in the decoded content
        Assert.Equal(
            "/Artifact <</Type /Layout>> BDC\n0 0 10 10 re\nS\nEMC\nBT\n/F1 10 Tf\n/P <</MCID 7>> BDC\n(tagged) Tj\nEMC\n" +
            "/Span BMC\n(!) Tj\nEMC\nET\n",
            Encoding.ASCII.GetString(saved.Pages[0].GetContentData()));
    }

    /// <summary>
    ///     Proves that a form XObject drawn on two pages is saved once with its bounding box, matrix, resources, and
    ///     content, and painted by both pages.
    /// </summary>
    [Fact]
    public void PdfKitCore_FormXObjects_FormOnTwoPages_SavedOnceWithResources()
    {
        // Arrange: a document with two pages and a scaled form that uses a font and an image
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        document.AddPage(PdfPageSize.A4);
        var form = document.CreateFormXObject(new PdfRectangle(0, 0, 200, 50), PdfMatrix.Scaling(0.5, 0.5));
        form.BeginContent()
            .DrawImage(PdfImage.FromPixels([255, 0, 0], 1, 1, PdfPixelFormat.Rgb24), 0, 0, 50, 50)
            .BeginText().SetFont(PdfStandardFont.HelveticaBold, 18).MoveText(60, 18).ShowText("Logo").EndText()
            .Finish();

        // Act: paint the form on both pages, then save and reopen
        foreach (var page in document.Pages)
        {
            page.BeginContent().DrawForm(form, 400, 780).Finish();
        }

        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: both pages paint the same form object
        var first = saved.Resolve<PdfDictionary>(saved.Pages[0].Resources["XObject"])!["Fm1"];
        Assert.Equal(first, saved.Resolve<PdfDictionary>(saved.Pages[1].Resources["XObject"])!["Fm1"]);
        Assert.Equal("q\n1 0 0 1 400 780 cm\n/Fm1 Do\nQ\n", Encoding.ASCII.GetString(saved.Pages[1].GetContentData()));

        // Assert: the form's dictionary, resources, and content
        var stream = saved.Resolve<PdfStream>(first)!;
        Assert.Equal(new PdfName("Form"), stream.Dictionary["Subtype"]);
        Assert.Equal([0.0, 0, 200, 50], saved.Resolve<PdfArray>(stream.Dictionary["BBox"])!.Select(item => ((PdfNumber)item).ToDouble()));
        Assert.Equal([0.5, 0, 0, 0.5, 0, 0], saved.Resolve<PdfArray>(stream.Dictionary["Matrix"])!.Select(item => ((PdfNumber)item).ToDouble()));
        var resources = saved.Resolve<PdfDictionary>(stream.Dictionary["Resources"])!;
        Assert.True(resources.ContainsKey("Font"));
        Assert.True(resources.ContainsKey("XObject"));
        Assert.Equal(
            "q\n50 0 0 50 0 0 cm\n/Im1 Do\nQ\nBT\n/F1 18 Tf\n60 18 Td\n(Logo) Tj\nET\n",
            Encoding.ASCII.GetString(stream.GetDecodedData(saved)));
    }

    /// <summary>
    ///     Proves that misuse of the content builder is refused with the documented exceptions and that incomplete
    ///     content leaves the page unchanged.
    /// </summary>
    [Fact]
    public void PdfKitCore_ContentValidation_MisuseRefused_PageUnchanged()
    {
        // Arrange: a document with a page and a builder in a text object
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A5);
        var builder = page.BeginContent().BeginText();

        // Act / Assert: operators out of place, text without a font, invalid operands, and an incomplete finish
        Assert.Throws<InvalidOperationException>(() => builder.MoveTo(0, 0));
        Assert.Throws<InvalidOperationException>(() => builder.ShowText("x"));
        Assert.Throws<InvalidOperationException>(() => builder.SaveState());
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.SetCharacterSpacing(double.NaN));
        Assert.Throws<ArgumentNullException>(() => builder.SetFont(null!, 10));
        Assert.Throws<InvalidOperationException>(builder.Finish);
        Assert.Throws<InvalidOperationException>(() => page.BeginContent().RestoreState());

        // Assert: the page still has no content, also after saving
        Assert.Empty(page.GetContentStreams());
        using var saved = PdfDocument.Open(document.ToArray());
        Assert.Empty(saved.Pages[0].GetContentStreams());
    }

    /// <summary>
    ///     Summarizes the size, depth, and color space of an image for comparison.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <returns>The width, height, bits per component, and color space.</returns>
    private static (int Width, int Height, int BitsPerComponent, PdfImageColorSpace ColorSpace) Describe(
        PdfImage image) =>
        (image.Width, image.Height, image.BitsPerComponent, image.ColorSpace);

    /// <summary>
    ///     Reads a gzip-compressed embedded resource of an assembly and decompresses it.
    /// </summary>
    /// <param name="assembly">The assembly.</param>
    /// <param name="name">The logical name of the resource.</param>
    /// <returns>The decompressed bytes.</returns>
    private static byte[] ReadResource(System.Reflection.Assembly assembly, string name)
    {
        using var stream = assembly.GetManifestResourceStream(name);
        Assert.NotNull(stream);
        using var gzip = new System.IO.Compression.GZipStream(stream, System.IO.Compression.CompressionMode.Decompress);
        using var content = new MemoryStream();
        gzip.CopyTo(content);
        return content.ToArray();
    }

    /// <summary>
    ///     Gets the length of an embedded resource of an assembly as stored.
    /// </summary>
    /// <param name="assembly">The assembly.</param>
    /// <param name="name">The logical name of the resource.</param>
    /// <returns>The stored length in bytes.</returns>
    private static long ResourceLength(System.Reflection.Assembly assembly, string name)
    {
        using var stream = assembly.GetManifestResourceStream(name);
        Assert.NotNull(stream);
        return stream.Length;
    }

    /// <summary>
    ///     Builds a version 4 AES-128 encrypted single-page file (user password <c>user</c>) whose content streams
    ///     name crypt filters: <c>[/Crypt /FlateDecode]</c> with <c>[&lt;&lt;/Name /StdCF&gt;&gt; null]</c>, and
    ///     <c>/Crypt</c> with <c>&lt;&lt;/Name /Identity&gt;&gt;</c> over data in the clear, each once directly and
    ///     once through indirect <c>/Filter</c> (and <c>/DecodeParms</c>) objects: stream 7 with <c>/Filter 8 0 R</c>
    ///     and <c>/DecodeParms 9 0 R</c>, and stream 10 with <c>/Filter 11 0 R</c>.
    /// </summary>
    /// <returns>The file bytes.</returns>
    private static byte[] EncryptedSourceWithCryptFilters()
    {
        var encryptor = PdfTestEncryptor.CreateVersion4("AESV2", "user", "owner");
        var encrypted = encryptor.EncryptStream(4, 0, TestEncoders.ZlibCompress("q 1 0 0 rg 0 0 10 10 re f Q"u8.ToArray()), filterName: "StdCF");
        var indirectEncrypted = encryptor.EncryptStream(7, 0, TestEncoders.ZlibCompress("q 0 1 0 rg 40 40 10 10 re f Q"u8.ToArray()), filterName: "StdCF");
        return new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents [4 0 R 5 0 R 7 0 R 10 0 R] >>")
            .Stream(4, "/Filter [/Crypt /FlateDecode] /DecodeParms [<< /Name /StdCF >> null]", encrypted)
            .Stream(5, "/Filter /Crypt /DecodeParms << /Name /Identity >>", "q 0 0 1 rg 20 20 10 10 re f Q"u8.ToArray())
            .Object(6, encryptor.EncryptDictionaryText)
            .Stream(7, "/Filter 8 0 R /DecodeParms 9 0 R", indirectEncrypted)
            .Object(8, "[/Crypt /FlateDecode]")
            .Object(9, "[<< /Name /StdCF >> null]")
            .Stream(10, "/Filter 11 0 R /DecodeParms << /Name /Identity >>", "q 1 1 0 rg 60 60 10 10 re f Q"u8.ToArray())
            .Object(11, "/Crypt")
            .ClassicXref("/Root 1 0 R /Encrypt 6 0 R " + PdfTestEncryptor.TrailerId)
            .Build();
    }

    /// <summary>
    ///     Reads the two parts of a document's file identifier as hexadecimal text.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The permanent and changing parts.</returns>
    private static string[] IdOf(PdfDocument document) =>
        [.. document.Trailer.Get<PdfArray>(PdfNames.ID)!.Select(item => Convert.ToHexString(((PdfString)item).Bytes.Span))];

    /// <summary>
    ///     Adds a page with the given media box and unencoded content to a document, through the object model.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="mediaBox">The media box.</param>
    /// <param name="content">The content stream text.</param>
    private static void AddManualPage(PdfDocument document, PdfRectangle mediaBox, string content) =>
        AddManualPage(document, mediaBox, PdfStream.Create(Encoding.ASCII.GetBytes(content)));

    /// <summary>
    ///     Adds a page with the given media box and content stream to a document, through the object model.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="mediaBox">The media box.</param>
    /// <param name="content">The content stream.</param>
    private static void AddManualPage(PdfDocument document, PdfRectangle mediaBox, PdfStream content)
    {
        var rootReference = Assert.IsType<PdfReference>(document.Catalog[PdfNames.Pages]);
        var root = Assert.IsType<PdfDictionary>(document.GetObject(rootReference.Id));
        var page = new PdfDictionary
        {
            [PdfNames.Type] = PdfNames.Page,
            [PdfNames.Parent] = rootReference,
            [PdfNames.MediaBox] = new PdfArray([new PdfReal(mediaBox.Left), new PdfReal(mediaBox.Bottom), new PdfReal(mediaBox.Right), new PdfReal(mediaBox.Top)]),
            [PdfNames.Resources] = new PdfDictionary(),
            [PdfNames.Contents] = document.AddObject(content),
        };
        var kids = root.Get<PdfArray>(PdfNames.Kids)!;
        kids.Add(document.AddObject(page));
        root[PdfNames.Count] = new PdfInteger(kids.Count);
    }

    /// <summary>
    ///     Proves that a document assembled from pages of another document keeps the outline items, form fields, and
    ///     structure that belong to its pages, grouped under a title, and loses what belonged to a page that is removed
    ///     afterwards.
    /// </summary>
    [Fact]
    public void PdfKitCore_ImportFeatures_OutlinesFormsStructure_FollowImportedAndRemovedPages()
    {
        // Arrange: a saved source of three pages with an outline, a form, and structure
        using var source = PdfDocument.Open(ImportFeatureFixture.Build().ToArray());
        using var target = PdfDocument.Create();

        // Act: import the last two pages with their outline items grouped under a title
        target.ImportPages(source, [1, 2], new PdfImportOptions { OutlineTitle = "From source" });
        using var imported = PdfDocument.Open(target.ToArray());

        // Assert: the chapter of the first page stays as a plain item to hold its section, and the form and structure follow
        Assert.Equal(
            ["From source", "From source/Ch1", "From source/Ch1/S1@0", "From source/Ch2@1"],
            ImportFeatureFixture.Outline(imported));
        Assert.Equal(["Other", "Third"], ImportFeatureFixture.FieldNames(imported));
        Assert.Equal(3, ImportFeatureFixture.StructureElementCount(imported));

        // Act: remove the first imported page, and save
        target.RemovePage(0);
        using var removed = PdfDocument.Open(target.ToArray());

        // Assert: the section and the field of the page are gone; the structure is tagged content of the other page only
        Assert.Equal(["From source", "From source/Ch1", "From source/Ch2@0"], ImportFeatureFixture.Outline(removed));
        Assert.Equal(["Third"], ImportFeatureFixture.FieldNames(removed));
        Assert.Equal(2, ImportFeatureFixture.StructureElementCount(removed));
        var logical = PdfLogicalStructure.Read(removed, null, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(logical.IsTagged);
        var page = Assert.Single(logical.Pages);
        Assert.True(page.IsUsable);
        Assert.Equal(1.0, page.Coverage.TextCoverage);

        // Assert: the source is unchanged
        Assert.Equal(3, source.PageCount);
        Assert.Equal(["Name", "Other", "Third"], ImportFeatureFixture.FieldNames(source));
    }

    /// <summary>
    ///     Proves that a signature field of an imported page is imported empty, so the target never claims a valid
    ///     signature, while the other fields keep their values and the source is unchanged.
    /// </summary>
    [Fact]
    public void PdfKitCore_ImportFeatures_SignedSignatureField_ImportedEmpty()
    {
        // Arrange: a saved source with a signed signature field and a text field with a value
        using var source = PdfDocument.Open(ImportFeatureFixture.BuildSigned().ToArray());
        using var target = PdfDocument.Create();

        // Act
        target.ImportPages(source, [0]);
        using var reopened = PdfDocument.Open(target.ToArray());

        // Assert: the signature field stays, empty; the text field keeps its value
        Assert.Equal(["Sign", "Name"], ImportFeatureFixture.FieldNames(reopened));
        var signature = ImportFeatureFixture.Field(reopened, "Sign");
        Assert.Equal("Sig", Assert.IsType<PdfName>(signature["FT"]).Value);
        Assert.False(signature.ContainsKey("V"));
        Assert.False(signature.ContainsKey("AP"));
        Assert.Equal("Ada", Assert.IsType<PdfString>(ImportFeatureFixture.Field(reopened, "Name")["V"]).ToText());

        // Assert: the source still holds its signature
        Assert.True(ImportFeatureFixture.Field(source, "Sign").ContainsKey("V"));
    }

    /// <summary>
    ///     Opens data and reads the pages, their content, and the information, reporting any exception that is not
    ///     a PDF exception.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <param name="password">The password; null for none.</param>
    /// <returns>The unexpected exception, or <see langword="null"/>.</returns>
    private static Exception? TryReadAll(ReadOnlyMemory<byte> data, string? password)
    {
        try
        {
            using var document = PdfDocument.Open(data, password);
            _ = document.Info;
            foreach (var page in document.Pages)
            {
                _ = page.GetContentData();
            }

            return null;
        }
        catch (PdfException)
        {
            return null;
        }
        catch (Exception exception)
        {
            // Intentional catch-all: this harness exists to hand any unexpected exception type to the caller's assertion
            return exception;
        }
    }
}
