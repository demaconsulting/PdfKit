using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests for the PdfKitCore system.
/// </summary>
/// <remarks>
///     Each test uses only the public API, the way a consumer does: it opens a whole PDF file and asserts on what
///     the document reports. The files are the hand-authored and pypdf fixtures (see <c>Fixtures/README.md</c>)
///     and files built with the independent <see cref="PdfTestFileBuilder"/>; nothing is mocked.
/// </remarks>
public class PdfKitCoreTests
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
    ///     Proves that a document opened from a file path is read and the file is not held open.
    /// </summary>
    [Fact]
    public void PdfKitCore_Open_FilePath_ReadsDocumentWithoutLockingFile()
    {
        // Arrange: a fixture written to a temporary file
        var path = Path.Combine(Path.GetTempPath(), $"pdfkit-system-{Guid.NewGuid():N}.pdf");
        File.WriteAllBytes(path, FixtureLoader.Load("contents-array-two-streams.pdf"));
        try
        {
            // Act: open the document and overwrite the file while it is open
            using var document = PdfDocument.Open(path);
            File.WriteAllBytes(path, [0]);

            // Assert: the document reads its content from memory
            Assert.Equal("10 10 40\n40 re f", Encoding.ASCII.GetString(document.Pages[0].GetContentData()));
        }
        finally
        {
            File.Delete(path);
        }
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
        Assert.Equal(PdfName.Page, page.Dictionary[PdfName.Type]);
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
        Assert.IsAssignableFrom<PdfException>(exception);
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
            return exception;
        }
    }
}
