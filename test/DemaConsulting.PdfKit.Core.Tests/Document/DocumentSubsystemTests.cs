using System.Globalization;
using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Subsystem tests for the Document subsystem.
/// </summary>
/// <remarks>
///     Each test drives the subsystem through its entry point, <see cref="PdfDocument"/>, so the object store,
///     page tree, pages, document information, and date parsing work together over the real parsing, filter, and
///     security subsystems. Inputs are the hand-authored and pypdf fixtures and files from the independent
///     <see cref="PdfTestFileBuilder"/>; nothing is mocked.
/// </remarks>
public class DocumentSubsystemTests
{
    /// <summary>
    ///     Proves that a stream, a file, a byte array, and read-only memory holding the same file open the same
    ///     document, and that the stream is left open.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_Open_AllSources_ReadSameDocument()
    {
        // Arrange: the same fixture as a stream, a file, an array, and memory
        var data = FixtureLoader.Load("multi-page-mixed-mediabox-rotate.pdf");
        using var stream = new MemoryStream(data);
        using var workspace = ScratchDirectory.Create("pdfkit-test-");
        workspace.Scope.WriteFile("subsystem.pdf", data);
        var path = workspace.PathOf("subsystem.pdf");

        // Act: open the four documents
        using var fromStream = PdfDocument.Open(stream);
        using var fromFile = PdfDocument.Open(path);
        using var fromArray = PdfDocument.Open(data);
        using var fromMemory = PdfDocument.Open(new ReadOnlyMemory<byte>(data));

        // Assert: the same pages from every source, and the stream still open
        PdfDocument[] documents = [fromStream, fromFile, fromArray, fromMemory];
        Assert.All(documents, document => Assert.Equal(3, document.PageCount));
        Assert.All(documents, document => Assert.Equal(new PdfRectangle(0, 0, 400, 100), document.Pages[1].MediaBox));
        Assert.True(stream.CanRead);
    }

    /// <summary>
    ///     Proves that the trailer, catalog, and objects are reached through the document, with caching, typed
    ///     resolution, and the null object for missing objects.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_ObjectAccess_CatalogAndReferences_ResolvesObjects()
    {
        // Arrange: the classic fixture
        using var document = PdfDocument.Open(FixtureLoader.Load("classic-xref-single-page.pdf"));

        // Act: follow the trailer to the catalog and the catalog to the page tree
        var catalog = document.Resolve<PdfDictionary>(document.Trailer[PdfNames.Root]);
        var pages = document.Resolve<PdfDictionary>(document.Catalog[PdfNames.Pages]);

        // Assert: the catalog, the cached page tree, and the null object for a missing number
        Assert.Same(document.Catalog, catalog);
        Assert.Same(pages, document.GetObject(new PdfObjectId(2, 0)));
        Assert.Equal(PdfNames.Pages, pages![PdfNames.Type]);
        Assert.Same(PdfNull.Instance, document.GetObject(new PdfObjectId(77, 0)));
    }

    /// <summary>
    ///     Proves that the header version is reported and that the catalog version takes precedence when later.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_Version_HeaderAndCatalog_ReportsEffectiveVersion()
    {
        // Arrange: a PDF 1.3 header and a catalog that declares 2.0
        var data = new PdfTestFileBuilder("%PDF-1.3\n")
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Version /2.0 >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .ClassicXref("/Root 1 0 R")
            .Build();

        // Act: open the document
        using var document = PdfDocument.Open(data);

        // Assert: both versions
        Assert.Equal(new Version(1, 3), document.HeaderVersion);
        Assert.Equal(new Version(2, 0), document.Version);
    }

    /// <summary>
    ///     Proves that the page of each kind of cross-reference fixture is found with its geometry.
    /// </summary>
    /// <param name="fileName">The fixture.</param>
    /// <param name="width">The expected media box width.</param>
    /// <param name="height">The expected media box height.</param>
    [Theory]
    [InlineData("classic-xref-single-page.pdf", 200, 300)]
    [InlineData("xref-stream-single-page.pdf", 200, 300)]
    [InlineData("hybrid-xref.pdf", 250, 350)]
    [InlineData("object-stream.pdf", 220, 320)]
    public void DocumentSubsystem_ReadPages_CrossReferenceKinds_FindsPage(string fileName, int width, int height)
    {
        // Arrange: the fixture
        var data = FixtureLoader.Load(fileName);

        // Act: open it and read its pages
        using var document = PdfDocument.Open(data);
        var page = Assert.Single(document.Pages);

        // Assert: the inherited media box, without repair
        Assert.Equal(new PdfRectangle(0, 0, width, height), page.MediaBox);
        Assert.False(document.IsRepaired);
        Assert.Single(document.Revisions);
    }

    /// <summary>
    ///     Proves that pages report their own or inherited media box and rotation.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_PageGeometry_MixedPages_ReportsEffectiveGeometry()
    {
        // Arrange: three pages with their own, own, and inherited media boxes and three rotations
        using var document = PdfDocument.Open(FixtureLoader.Load("multi-page-mixed-mediabox-rotate.pdf"));

        // Act: read the pages
        var pages = document.Pages;

        // Assert: each page's effective geometry
        Assert.Equal(3, document.PageCount);
        Assert.Equal(new PdfRectangle(0, 0, 200, 300), pages[0].MediaBox);
        Assert.Equal(new PdfRectangle(0, 0, 400, 100), pages[1].MediaBox);
        Assert.Equal(new PdfRectangle(0, 0, 150, 250), pages[2].MediaBox);
        Assert.Equal([0, 90, 180], pages.Select(page => page.Rotation));
        Assert.All(pages, page => Assert.Equal(page.MediaBox, page.CropBox));
    }

    /// <summary>
    ///     Proves that content encoded with each standard filter decodes to the same content.
    /// </summary>
    /// <param name="fileName">The fixture.</param>
    [Theory]
    [InlineData("content-stream-ascii85.pdf")]
    [InlineData("content-stream-asciihex.pdf")]
    [InlineData("content-stream-lzw.pdf")]
    [InlineData("content-stream-runlength.pdf")]
    public void DocumentSubsystem_PageContent_FilteredStreams_DecodesContent(string fileName)
    {
        // Arrange: the fixture
        using var document = PdfDocument.Open(FixtureLoader.Load(fileName));

        // Act: decode the page content
        var content = Encoding.ASCII.GetString(document.Pages[0].GetContentData());

        // Assert: the filled rectangle
        Assert.Equal("1 0 0 rg 10 10 80 80 re f", content.Trim());
    }

    /// <summary>
    ///     Proves that a contents array is joined and that a page without contents is blank.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_PageContent_ArrayAndBlankPage_JoinsOrIsEmpty()
    {
        // Arrange: the fixtures with two content streams and with none
        using var twoStreams = PdfDocument.Open(FixtureLoader.Load("contents-array-two-streams.pdf"));
        using var blank = PdfDocument.Open(FixtureLoader.Load("no-contents-page.pdf"));

        // Act: decode the content of both
        var joined = Encoding.ASCII.GetString(twoStreams.Pages[0].GetContentData());
        var empty = blank.Pages[0].GetContentData();

        // Assert: the parts joined by a line feed, and nothing for the blank page
        Assert.Equal(2, twoStreams.Pages[0].GetContentStreams().Count);
        Assert.Equal("10 10 40\n40 re f", joined);
        Assert.Empty(empty);
    }

    /// <summary>
    ///     Proves that the document information is read with text and dates decoded.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_DocumentInfo_InfoDictionary_ReportsTextAndDates()
    {
        // Arrange: an information dictionary with a UTF-16 title and both dates
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .Object(3, "<< /Title <FEFF005200650070006F00720074> /Author (A. Author) /Producer 4 0 R " +
                "/CreationDate (D:20230405060708+02'00') /ModDate (D:2024) >>")
            .Object(4, "(PdfKit Tests)")
            .ClassicXref("/Root 1 0 R /Info 3 0 R")
            .Build();

        // Act: open the document and read the information
        using var document = PdfDocument.Open(data);
        var info = document.Info;

        // Assert: decoded text, the indirect producer, and both dates
        Assert.Equal("Report", info.Title);
        Assert.Equal("A. Author", info.Author);
        Assert.Equal("PdfKit Tests", info.Producer);
        Assert.Equal(new DateTimeOffset(2023, 4, 5, 6, 7, 8, TimeSpan.FromHours(2)), info.CreationDate);
        Assert.Equal(new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero), info.ModificationDate);
    }

    /// <summary>
    ///     Proves that every pypdf-encrypted fixture opens with its user password and decrypts its content and
    ///     information.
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
    public void DocumentSubsystem_Decryption_PypdfFixtures_DecryptsContentAndInfo(string fileName, string? password)
    {
        // Arrange: the fixture
        var data = FixtureLoader.Load(fileName);

        // Act: open it and read the content and producer
        using var document = PdfDocument.Open(data, password);
        var content = Encoding.ASCII.GetString(document.Pages[0].GetContentData());

        // Assert: the plain content and producer
        Assert.True(document.IsEncrypted);
        Assert.Equal("0 0 1 rg 20 20 60 60 re f", content);
        Assert.Equal("pypdf", document.Info.Producer);
    }

    /// <summary>
    ///     Proves that the document reports the encryption details and credential of every pypdf-encrypted
    ///     fixture, and none for an unencrypted fixture.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_Encryption_PypdfFixtures_ReportsDetailsAndCredential()
    {
        // Arrange / Act: open an RC4-40 fixture with its user password, an AES-128 fixture with its owner password,
        // and an unencrypted fixture
        using var rc4 = PdfDocument.Open(FixtureLoader.Load("encrypted-rc4-40-r2-user-password.pdf"), "user-secret");
        using var aes = PdfDocument.Open(FixtureLoader.Load("encrypted-aes128-r4-user-password.pdf"), "owner-secret");
        using var plain = PdfDocument.Open(FixtureLoader.Load("classic-xref-single-page.pdf"));

        // Assert: algorithm, key length, and credential agree with each file; the plain file has none
        Assert.Equal(PdfEncryptionAlgorithm.Rc4, rc4.Encryption!.Algorithm);
        Assert.Equal(40, rc4.Encryption.KeyLengthBits);
        Assert.Equal(PdfEncryptionCredential.UserPassword, rc4.Encryption.Credential);
        Assert.Equal(PdfEncryptionAlgorithm.Aes128, aes.Encryption!.Algorithm);
        Assert.Equal(PdfEncryptionCredential.OwnerPassword, aes.Encryption.Credential);
        Assert.Null(plain.Encryption);
    }
    /// <summary>
    ///     Proves that damaged files are repaired and their pages found.
    /// </summary>
    /// <param name="fileName">The fixture.</param>
    /// <param name="width">The expected media box width.</param>
    [Theory]
    [InlineData("malformed-startxref.pdf", 180)]
    [InlineData("linear-scan-stream-noise.pdf", 150)]
    [InlineData("object-stream-linear-scan-fallback.pdf", 100)]
    public void DocumentSubsystem_Repair_DamagedFixtures_FindsPages(string fileName, int width)
    {
        // Arrange: the fixture
        var data = FixtureLoader.Load(fileName);

        // Act: open it and read the page
        using var document = PdfDocument.Open(data);
        var page = Assert.Single(document.Pages);

        // Assert: repaired, with the page found
        Assert.True(document.IsRepaired);
        Assert.Equal(width, page.MediaBox.Width);
    }

    /// <summary>
    ///     Proves that an incremental update that replaces a page is read at its newest version, with every
    ///     revision reported.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_IncrementalUpdate_ReplacedPage_ReadsNewestVersion()
    {
        // Arrange: an original page, then an update that rotates it and replaces its content
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>")
            .Stream(4, string.Empty, Encoding.ASCII.GetBytes("(original) Tj"))
            .ClassicXref("/Root 1 0 R")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 5 0 R /Rotate 90 >>")
            .Stream(5, string.Empty, Encoding.ASCII.GetBytes("(updated) Tj"))
            .ClassicXref("/Root 1 0 R");
        var data = builder.Build();

        // Act: open the document and read the page
        using var document = PdfDocument.Open(data);
        var page = Assert.Single(document.Pages);

        // Assert: the updated page and both revisions
        Assert.Equal(90, page.Rotation);
        Assert.Equal("(updated) Tj", Encoding.ASCII.GetString(page.GetContentData()));
        Assert.Equal(builder.RevisionEndOffsets, document.Revisions.Select(revision => revision.EndOffset));
    }

    /// <summary>
    ///     Proves that an incremental update saved by the document lists the objects it rewrote and added in its
    ///     revision, and nothing it left unchanged.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_RevisionObjects_IncrementalUpdate_ListsChangedObjects()
    {
        // Arrange: an original with a page, opened and edited (page rotated, one object added), saved incrementally
        var original = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var editor = PdfDocument.Open(original);
        editor.Pages[0].Dictionary[PdfNames.Rotate] = new PdfInteger(90);
        var added = editor.AddObject(PdfString.FromText("added"));
        var updated = editor.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });

        // Act: open the updated file
        using var document = PdfDocument.Open(updated);

        // Assert: the update lists exactly the page and the added object
        Assert.Equal(2, document.Revisions.Count);
        Assert.Equal([new PdfObjectId(3, 0), added.Id], document.Revisions[1].DefinedObjects);
        Assert.Empty(document.Revisions[1].FreedObjectNumbers);
    }

    /// <summary>
    ///     Proves that a page tree that contains itself is walked without hanging.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact(Timeout = 10_000)]
    public async Task DocumentSubsystem_MalformedInput_CyclicPageTree_EndsWalk()
    {
        // Arrange: the fixture whose page tree node lists itself as its only kid
        using var document = PdfDocument.Open(FixtureLoader.Load("cyclic-page-tree.pdf"));

        // Act: read the pages on a worker, so a hang fails the test instead of the run
        var pages = await Task.Run(() => document.Pages, TestContext.Current.CancellationToken);

        // Assert: the tree has no pages
        Assert.Empty(pages);
    }

    /// <summary>
    ///     Proves that a document with several kinds of damage opens and reads, and reports each kind in
    ///     <see cref="PdfDocument.Issues"/> instead of failing.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_Diagnostics_DamagedDocument_ReportsIssuesWithoutThrowing()
    {
        // Arrange: no cross-reference data (so the file is repaired), page 3 defined twice, a page tree that lists its
        // own root and a missing object, and a page whose /Contents is dangling
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 2 0 R 9 0 R] /Count 3 >>")
            .Object(3, "(not a page)")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 10 0 R >>")
            .Build();

        // Act: open the document with validation and read the pages
        using var document = PdfDocument.Open(data, null, new PdfOpenOptions { ValidatePages = true });
        var count = document.PageCount;

        // Assert: the page is read; the issues are in the documented order, tree first and repair last
        Assert.True(document.IsRepaired);
        Assert.Equal(1, count);
        Assert.Equal(
            [
                PdfIssueKind.PageTreeCycle,
                PdfIssueKind.SkippedPageTreeNode,
                PdfIssueKind.InvalidPageContents,
                PdfIssueKind.ReplacedObject,
            ],
            document.Issues.Select(issue => issue.Kind));
    }

    /// <summary>
    ///     Proves that a page whose content stream starts a long chain of streams, each with its <c>/Length</c>
    ///     referring to the next stream, is read without exhausting the stack.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact(Timeout = 30_000)]
    public async Task DocumentSubsystem_MalformedInput_IndirectLengthChain_ReadsContent()
    {
        // Arrange: a page whose content is stream 4, which starts a chain of 5000 streams
        const int first = 4;
        const int last = first + 5000 - 1;
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] /Contents 4 0 R >>");
        for (var number = first; number <= last; number++)
        {
            builder.Stream(number, string.Empty, Encoding.ASCII.GetBytes("0 0 m"), number == last ? null : string.Create(CultureInfo.InvariantCulture, $"{number + 1} 0 R"));
        }

        using var document = PdfDocument.Open(builder.ClassicXref("/Root 1 0 R").Build());

        // Act: read the page content on a worker, so a hang fails the test instead of the run
        var content = await Task.Run(() => document.Pages[0].GetContentData(), TestContext.Current.CancellationToken);

        // Assert: the content of the first stream
        Assert.Equal("0 0 m", Encoding.ASCII.GetString(content));
    }

    /// <summary>
    ///     Proves that the document and its pages refuse content access after disposal, while captured page
    ///     values stay readable.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_Disposal_DocumentAndPages_RefuseContentAccess()
    {
        // Arrange: a document and its page
        var document = PdfDocument.Open(FixtureLoader.Load("contents-array-two-streams.pdf"));
        var page = document.Pages[0];

        // Act: dispose the document
        document.Dispose();

        // Assert: the page geometry is kept; content and document access are refused
        Assert.Equal(new PdfRectangle(0, 0, 100, 100), page.MediaBox);
        Assert.Throws<ObjectDisposedException>(() => page.GetContentData());
        Assert.Throws<ObjectDisposedException>(() => document.GetObject(new PdfObjectId(1, 0)));
    }

    /// <summary>
    ///     Proves that a created document is a valid empty document that can be saved and read back.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_Create_SavedAndReopened_IsEmptyDocument()
    {
        // Arrange: a created document
        using var document = PdfDocument.Create();

        // Act: save it with each cross-reference format and open the results
        using var table = PdfDocument.Open(document.ToArray());
        using var stream = PdfDocument.Open(document.ToArray(new PdfSaveOptions { CrossReferenceFormat = PdfCrossReferenceFormat.Stream }));

        // Assert: both are well-formed documents without pages
        Assert.All(new[] { table, stream }, saved =>
        {
            Assert.Equal(0, saved.PageCount);
            Assert.False(saved.IsRepaired);
            Assert.Equal(PdfNames.Catalog, saved.Catalog[PdfNames.Type]);
        });
    }

    /// <summary>
    ///     Proves that every kind of fixture saved in full, in each format and with and without compression, opens
    ///     without repair and reports the same pages, geometry, and content.
    /// </summary>
    /// <param name="fixture">The fixture file name.</param>
    [Theory]
    [InlineData("classic-xref-single-page.pdf")]
    [InlineData("xref-stream-single-page.pdf")]
    [InlineData("hybrid-xref.pdf")]
    [InlineData("object-stream.pdf")]
    [InlineData("multi-page-mixed-mediabox-rotate.pdf")]
    [InlineData("contents-array-two-streams.pdf")]
    [InlineData("content-stream-lzw.pdf")]
    public void DocumentSubsystem_Save_FixtureFullSaves_ReopenWithSamePages(string fixture)
    {
        // Arrange: the fixture and the save variants
        using var document = PdfDocument.Open(FixtureLoader.Load(fixture));
        PdfSaveOptions[] variants =
        [
            new(),
            new() { CompressStreams = false },
            new() { CrossReferenceFormat = PdfCrossReferenceFormat.Stream, UseObjectStreams = true },
            new() { CrossReferenceFormat = PdfCrossReferenceFormat.Stream, CompressStreams = false },
        ];

        // Act: save with each variant and open the results
        var saved = variants.Select(options => PdfDocument.Open(document.ToArray(options))).ToList();

        // Assert: every result matches the original page by page
        foreach (var copy in saved)
        {
            using (copy)
            {
                Assert.False(copy.IsRepaired);
                Assert.Equal(document.PageCount, copy.PageCount);
                for (var index = 0; index < document.PageCount; index++)
                {
                    Assert.Equal(document.Pages[index].MediaBox, copy.Pages[index].MediaBox);
                    Assert.Equal(document.Pages[index].CropBox, copy.Pages[index].CropBox);
                    Assert.Equal(document.Pages[index].Rotation, copy.Pages[index].Rotation);
                    Assert.Equal(document.Pages[index].GetContentData(), copy.Pages[index].GetContentData());
                }
            }
        }
    }

    /// <summary>
    ///     Proves that an incremental update of a cross-reference stream file keeps the original bytes, appends a
    ///     cross-reference stream section, and rewrites a changed object from an object stream as a plain object
    ///     that the reopened file reads.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_IncrementalSave_ObjectStreamOriginal_AppendsStreamSection()
    {
        // Arrange: the object-stream fixture, whose page is compressed, with the page edited
        var original = FixtureLoader.Load("object-stream.pdf");
        using var document = PdfDocument.Open(original);
        document.Pages[0].Dictionary[PdfNames.Rotate] = new PdfInteger(270);

        // Act: save incrementally and open the result
        var updated = document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var reopened = PdfDocument.Open(updated);

        // Assert: the original prefix, a new stream section, and the edit
        Assert.Equal(original, updated[..original.Length]);
        Assert.Equal(document.Revisions.Count + 1, reopened.Revisions.Count);
        Assert.True(reopened.Revisions[^1].IsCrossReferenceStream);
        Assert.Equal(270, reopened.Pages[0].Rotation);
        Assert.False(reopened.IsRepaired);
    }

    /// <summary>
    ///     Proves that an incremental update of a hybrid file appends a classic section, and that an update of a
    ///     file whose offsets count from a header preceded by junk records offsets in the same convention.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_IncrementalSave_HybridAndJunkPrefixedOriginals_ReopenWithoutRepair()
    {
        // Arrange: the hybrid fixture and the classic fixture behind junk, each with its page edited
        var hybridOriginal = FixtureLoader.Load("hybrid-xref.pdf");
        byte[] junkOriginal = [.. "HTTP junk\r\n"u8.ToArray(), .. FixtureLoader.Load("classic-xref-single-page.pdf")];
        using var hybrid = PdfDocument.Open(hybridOriginal);
        using var junk = PdfDocument.Open(junkOriginal);
        hybrid.Pages[0].Dictionary[PdfNames.Rotate] = new PdfInteger(90);
        junk.Pages[0].Dictionary[PdfNames.Rotate] = new PdfInteger(90);

        // Act: save both incrementally and open the results
        var incremental = new PdfSaveOptions { Mode = PdfSaveMode.Incremental };
        using var hybridUpdated = PdfDocument.Open(hybrid.ToArray(incremental));
        using var junkUpdated = PdfDocument.Open(junk.ToArray(incremental));

        // Assert: both read without repair and show the edit; the hybrid update is a classic section
        Assert.False(hybridUpdated.Revisions[^1].IsCrossReferenceStream);
        Assert.All(new[] { hybridUpdated, junkUpdated }, updated =>
        {
            Assert.False(updated.IsRepaired);
            Assert.Equal(2, updated.Revisions.Count);
            Assert.Equal(90, updated.Pages[0].Rotation);
        });
    }

    /// <summary>
    ///     Proves that the documented refusals apply: incremental saves of created, repaired, and encrypted
    ///     documents, and full saves of encrypted documents without the request for a decrypted copy.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_SaveRefusals_UnsupportedSaves_Refused()
    {
        // Arrange: the three kinds of document
        var incremental = new PdfSaveOptions { Mode = PdfSaveMode.Incremental };
        using var created = PdfDocument.Create();
        using var repaired = PdfDocument.Open(FixtureLoader.Load("malformed-startxref.pdf"));
        using var encrypted = PdfDocument.Open(FixtureLoader.Load("encrypted-rc4-128-r3-user-password.pdf"), "user-secret");

        // Act: write a decrypted full copy
        using var copy = PdfDocument.Open(encrypted.ToArray(new PdfSaveOptions { RemoveEncryption = true }));

        // Assert: the refusals, and the copy's content equals the decrypted original
        Assert.Throws<InvalidOperationException>(() => created.ToArray(incremental));
        Assert.Throws<InvalidOperationException>(() => repaired.ToArray(incremental));
        Assert.Throws<PdfUnsupportedFeatureException>(() => encrypted.ToArray(incremental));
        Assert.Throws<PdfUnsupportedFeatureException>(() => encrypted.ToArray());
        Assert.False(copy.IsEncrypted);
        Assert.Equal(encrypted.Pages[0].GetContentData(), copy.Pages[0].GetContentData());
    }

    /// <summary>
    ///     Proves that embedded fonts used by a document are written completed by a full save, by an incremental
    ///     save, and in the copies of imported pages.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_CompleteFontsOnSave_FullIncrementalAndImport_WriteCompletedFonts()
    {
        // Arrange: the synthetic font drawn on a created page and on a page of an opened file
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        using var created = PdfDocument.Create();
        created.AddPage(PdfPageSize.A5).BeginContent().BeginText().SetFont(font, 12).ShowText("AB").EndText().Finish();
        using var opened = PdfDocument.Open(FixtureLoader.Load("classic-xref-single-page.pdf"));
        opened.Pages[0].BeginContent().BeginText().SetFont(font, 12).ShowText("V").EndText().Finish();
        using var target = PdfDocument.Create();

        // Act: save the created page in full, the opened file incrementally, and import the created page
        using var full = PdfDocument.Open(created.ToArray());
        using var updated = PdfDocument.Open(opened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));
        target.ImportPages(created, [0]);
        using var merged = PdfDocument.Open(target.ToArray());

        // Assert: each written font program is the subset of the glyphs shown with it
        Assert.Equal(SyntheticFontBuilder.BGlyph + 1, FontProgram(full).GlyphCount);
        Assert.Equal(SyntheticFontBuilder.VGlyph + 1, FontProgram(updated).GlyphCount);
        Assert.Equal(SyntheticFontBuilder.BGlyph + 1, FontProgram(merged).GlyphCount);
        Assert.True(FontProgram(updated).GetGlyphLengths()[SyntheticFontBuilder.VGlyph] > 0);

        // Reads the font program of the single font of the first page
        static SfntTestReader FontProgram(PdfDocument document)
        {
            var fonts = document.Resolve<PdfDictionary>(document.Pages[0].Resources["Font"])!;
            var type0 = document.Resolve<PdfDictionary>(Assert.Single(fonts).Value)!;
            var cidFont = document.Resolve<PdfDictionary>(document.Resolve<PdfArray>(type0["DescendantFonts"])![0])!;
            var descriptor = document.Resolve<PdfDictionary>(cidFont["FontDescriptor"])!;
            return SfntTestReader.Parse(document.Resolve<PdfStream>(descriptor["FontFile2"])!.GetDecodedData(document));
        }
    }

    /// <summary>
    ///     Proves that added and replaced objects are resolved by the document and written by both kinds of save.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_EditObjects_AddedAndReplacedObjects_Saved()
    {
        // Arrange: the classic fixture, a new stream object, and a replacement page
        var original = FixtureLoader.Load("classic-xref-single-page.pdf");
        using var document = PdfDocument.Open(original);
        var page = document.Pages[0];
        var content = document.AddObject(PdfStream.Create("0 0 m 5 5 l S"u8));
        var replacement = new PdfDictionary
        {
            [PdfNames.Type] = PdfNames.Page,
            [PdfNames.Parent] = page.Dictionary[PdfNames.Parent],
            [PdfNames.MediaBox] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(300), new PdfInteger(300)]),
            [PdfNames.Contents] = content,
        };

        // Act: replace the page and save both ways
        document.SetObject(page.ObjectId!.Value, replacement);
        using var full = PdfDocument.Open(document.ToArray());
        using var updated = PdfDocument.Open(document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

        // Assert: both saves show the replacement page with the new content
        Assert.All(new[] { full, updated }, saved =>
        {
            Assert.Equal(new PdfRectangle(0, 0, 300, 300), saved.Pages[0].MediaBox);
            Assert.Equal("0 0 m 5 5 l S", Encoding.ASCII.GetString(saved.Pages[0].GetContentData()));
        });
    }

    /// <summary>
    ///     Proves that an incremental save writes exactly the objects edited in place, however deeply nested the
    ///     edit, and nothing for objects that were only read.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_ChangeTracking_NestedEdit_OnlyEditedObjectWritten()
    {
        // Arrange: a file whose page has direct nested resources, every object read
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>")
            .Object(4, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>")
            .Stream(5, string.Empty, "BT ET"u8.ToArray())
            .Object(6, "<< /Title (Read only) >>")
            .ClassicXref("/Root 1 0 R /Info 6 0 R")
            .Build();
        using var document = PdfDocument.Open(data);
        _ = document.Pages[0].GetContentData();
        _ = document.Info.Title;
        var fonts = document.Pages[0].Resources.Get<PdfDictionary>("Font")!;
        _ = document.Resolve(fonts["F1"]);

        // Act: edit the nested font dictionary and save incrementally
        fonts["F2"] = new PdfReference(4, 0);
        var result = document.Save(new MemoryStream(), new PdfSaveOptions { Mode = PdfSaveMode.Incremental });

        // Assert: only the page object was written
        Assert.Equal(new[] { new PdfObjectId(3, 0) }, result.ObjectIds.Keys);
    }

    /// <summary>
    ///     Proves that document information set and removed through the properties is saved, including on a
    ///     document that had no information dictionary.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_EditDocumentInfo_SetAndRemove_Saved()
    {
        // Arrange: a fixture without information and one with a title
        using var withoutInfo = PdfDocument.Open(FixtureLoader.Load("classic-xref-single-page.pdf"));
        using var created = PdfDocument.Create();
        var date = new DateTimeOffset(2025, 5, 6, 7, 8, 9, TimeSpan.FromHours(-4));

        // Act: set entries on both, remove one, and save each in a different mode
        withoutInfo.Info.Title = "Added \u2603";
        withoutInfo.Info.CreationDate = date;
        created.Info.Author = "Someone";
        created.Info.Subject = "Temporary";
        created.Info.Subject = null;
        using var updated = PdfDocument.Open(withoutInfo.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));
        using var saved = PdfDocument.Open(created.ToArray());

        // Assert: the values read back
        Assert.Equal("Added \u2603", updated.Info.Title);
        Assert.Equal(date, updated.Info.CreationDate);
        Assert.Equal("Someone", saved.Info.Author);
        Assert.Null(saved.Info.Subject);
    }

    /// <summary>
    ///     Proves that document information held directly in the trailer survives a full save unedited, and that
    ///     an edit of it is written by both a full and an incremental save together with the existing entries.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_EditDocumentInfo_DirectInfoDictionary_Saved()
    {
        // Arrange: a cross-reference stream file whose trailer holds the information directly
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .StreamXref(4, "/Root 1 0 R /Info << /Title (Direct) /Producer (Tool) >>")
            .Build();
        using var unedited = PdfDocument.Open(data);
        using var edited = PdfDocument.Open(data);

        // Act: save one unedited, and set the author of the other and save it both ways
        using var copy = PdfDocument.Open(unedited.ToArray());
        edited.Info.Author = "Me";
        using var full = PdfDocument.Open(edited.ToArray());
        using var updated = PdfDocument.Open(edited.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

        // Assert: the unedited copy keeps the information, as an object
        Assert.Equal(("Direct", "Tool"), (copy.Info.Title, copy.Info.Producer));
        Assert.IsType<PdfReference>(copy.Trailer[PdfNames.Info]);

        // Assert: both saves of the edit carry the existing entries and the author, the update as a new revision
        Assert.Equal(("Direct", "Tool", "Me"), (full.Info.Title, full.Info.Producer, full.Info.Author));
        Assert.Equal(("Direct", "Tool", "Me"), (updated.Info.Title, updated.Info.Producer, updated.Info.Author));
        Assert.Equal(2, updated.Revisions.Count);
        Assert.False(updated.IsRepaired);
    }

    /// <summary>
    ///     Proves that a version set on a created document is written in the header of a full save, and a raised
    ///     version of an opened document is carried by an incremental save.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_SetVersion_CreatedAndOpened_SavedVersion()
    {
        // Arrange: a created document and a 1.7 fixture
        using var created = PdfDocument.Create();
        using var opened = PdfDocument.Open(FixtureLoader.Load("classic-xref-single-page.pdf"));

        // Act: set the versions and save
        created.Version = new Version(1, 5);
        opened.Version = new Version(2, 0);
        using var savedCreated = PdfDocument.Open(created.ToArray());
        using var updated = PdfDocument.Open(opened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

        // Assert: the header of the full save and the effective version of the update
        Assert.Equal(new Version(1, 5), savedCreated.HeaderVersion);
        Assert.Equal(new Version(1, 7), updated.HeaderVersion);
        Assert.Equal(new Version(2, 0), updated.Version);
    }

    /// <summary>
    ///     Proves that pages inserted, moved out of their subtree, and removed in a two-level page tree keep their
    ///     effective attributes after saving, and that the saved tree has correct counts and no empty nodes.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_EditPages_TwoLevelTree_KeepsEffectiveAttributes()
    {
        // Arrange: root 2 -> [node 3 (300 by 400, rotated 90, font resources) -> [10, 11], node 4 -> [12]]
        using var document = PdfDocument.Open(TwoLevelTreeFile());
        var before = document.Pages[0];
        var expected = (before.MediaBox, before.Rotation, Font: FontName(document, before));

        // Act: move page 10 behind page 12, remove page 12, insert an A5 page first, and save
        document.MovePage(0, 2);
        document.RemovePage(1);
        document.InsertPage(0, PdfPageSize.A5);
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: A5, page 11, page 10 with its attributes; node 4 kept for page 10 and counts that match
        var moved = saved.Pages[2];
        Assert.Equal(3, saved.PageCount);
        Assert.Equal(PdfPageSize.A5, saved.Pages[0].MediaBox);
        Assert.Equal(expected, (moved.MediaBox, moved.Rotation, FontName(saved, moved)));
        var root = saved.Resolve<PdfDictionary>(saved.Catalog[PdfNames.Pages])!;
        Assert.Equal(3, Assert.IsType<PdfInteger>(root[PdfNames.Count]).Value);
        Assert.All(root.Get<PdfArray>(PdfNames.Kids)!, kid =>
        {
            var node = Assert.IsType<PdfDictionary>(saved.Resolve(kid));
            Assert.NotEmpty(node.Get<PdfArray>(PdfNames.Kids, saved)!);
            Assert.Equal(node.Get<PdfArray>(PdfNames.Kids, saved)!.Count, Assert.IsType<PdfInteger>(node[PdfNames.Count]).Value);
        });
    }

    /// <summary>
    ///     Proves that page geometry set on an opened document is saved incrementally and read back.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_EditPageGeometry_SetValues_SavedIncrementally()
    {
        // Arrange: the three-page fixture
        using var document = PdfDocument.Open(FixtureLoader.Load("multi-page-mixed-mediabox-rotate.pdf"));

        // Act: set the geometry of the second page and save incrementally
        var page = document.Pages[1];
        page.MediaBox = new PdfRectangle(0, 0, 250.5, 300);
        page.CropBox = new PdfRectangle(10, 10, 240, 290);
        page.Rotation = -90;
        using var updated = PdfDocument.Open(document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

        // Assert: the new geometry, and the other pages unchanged
        Assert.Equal(new PdfRectangle(0, 0, 250.5, 300), updated.Pages[1].MediaBox);
        Assert.Equal(new PdfRectangle(10, 10, 240, 290), updated.Pages[1].CropBox);
        Assert.Equal(270, updated.Pages[1].Rotation);
        Assert.Equal(document.Pages[0].MediaBox, updated.Pages[0].MediaBox);
    }

    /// <summary>
    ///     Proves that the content of a page of an opened file, split over two streams, is read as one list of
    ///     operations, and that the edited list replaces the content and is saved incrementally and read back.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_ContentOperations_EditedList_SavedIncrementally()
    {
        // Arrange: the fixture whose page has two content streams, and its operations
        using var document = PdfDocument.Open(FixtureLoader.Load("contents-array-two-streams.pdf"));
        var page = document.Pages[0];
        var (readOperations, issues) = page.ReadContentOperations();
        var original = ContentOperationText.Describe(readOperations);
        var operations = readOperations.ToList();

        // Act: wrap the content in q and Q, store it, and save incrementally
        operations.Insert(0, new PdfContentOperation("q"));
        operations.Add(new PdfContentOperation("Q"));
        page.SetContent(operations);
        using var updated = PdfDocument.Open(document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

        // Assert: the saved page holds one content stream with the original operations wrapped in q and Q
        Assert.Empty(issues);
        Assert.NotEmpty(original);
        var saved = updated.Pages[0];
        Assert.Single(saved.GetContentStreams());
        Assert.Equal(["q", .. original, "Q"], ContentOperationText.Describe(saved.GetContentOperations()));
    }

    /// <summary>
    ///     Proves that page content replaced and appended on an opened document is saved and read back.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_EditPageContent_SetAndAppend_Saved()
    {
        // Arrange: the fixture whose page has two content streams, and a document with a blank page
        using var document = PdfDocument.Open(FixtureLoader.Load("contents-array-two-streams.pdf"));
        var original = Encoding.ASCII.GetString(document.Pages[0].GetContentData());

        // Act: append to the page, then add a page with new content, and save both ways
        document.Pages[0].AppendContent("0 0 1 rg"u8);
        document.AddPage(PdfPageSize.Letter).SetContent("BT ET"u8);
        using var full = PdfDocument.Open(document.ToArray());
        using var updated = PdfDocument.Open(document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

        // Assert: the joined and the new content in both saves
        Assert.All(new[] { full, updated }, saved =>
        {
            Assert.Equal(original + "\n0 0 1 rg", Encoding.ASCII.GetString(saved.Pages[0].GetContentData()));
            Assert.Equal("BT ET", Encoding.ASCII.GetString(saved.Pages[1].GetContentData()));
        });
    }

    /// <summary>
    ///     Proves that content built on a page of an opened file whose pages inherit their resources is appended
    ///     isolated in q and Q, gets the page its own resources without changing the inherited ones, and survives
    ///     an incremental save; and that replaced content replaces the old content.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_BuildPageContent_AppendAndReplace_SavedIncrementally()
    {
        // Arrange: two pages that inherit /F1 from their parent
        using var document = PdfDocument.Open(new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 /MediaBox [0 0 200 200] /Resources << /Font << /F1 5 0 R >> >> >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 6 0 R >>")
            .Object(4, "<< /Type /Page /Parent 2 0 R /Contents 7 0 R >>")
            .Object(5, "<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>")
            .Stream(6, string.Empty, "BT /F1 9 Tf (old) Tj ET"u8.ToArray())
            .Stream(7, string.Empty, "0 0 m 9 9 l S"u8.ToArray())
            .ClassicXref("/Root 1 0 R")
            .Build());

        // Act: append text in a new font to the first page, replace the second page's content, save incrementally
        document.Pages[0].BeginContent()
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).ShowText("new").EndText()
            .Finish();
        document.Pages[1].BeginContent(PdfContentPlacement.Replace).Rectangle(1, 1, 2, 2).Fill().Finish();
        using var saved = PdfDocument.Open(document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

        // Assert: the old content isolated before the new; /F1 kept and /F2 added on the first page only
        Assert.Equal(
            "q\n\nBT /F1 9 Tf (old) Tj ET\nQ\nq\nBT\n/F2 12 Tf\n(new) Tj\nET\nQ\n",
            Encoding.ASCII.GetString(saved.Pages[0].GetContentData()));
        Assert.Equal("1 1 2 2 re\nf\n", Encoding.ASCII.GetString(saved.Pages[1].GetContentData()));
        var firstFonts = saved.Resolve<PdfDictionary>(saved.Pages[0].Resources["Font"])!;
        Assert.Equal(["F1", "F2"], firstFonts.Keys.Select(key => key.Value));
        Assert.Single(saved.Resolve<PdfDictionary>(saved.Pages[1].Resources["Font"])!);
    }

    /// <summary>
    ///     Proves that content built repeatedly on a page of an opened file whose pages share one indirect content
    ///     array wraps the page's existing content once, leaves the other page's content unchanged, and survives a
    ///     full and an incremental save.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_BuildPageContent_SharedContentsRepeatedAppends_IsolatedPerPage()
    {
        // Arrange: two pages whose /Contents name the same indirect array
        using var document = PdfDocument.Open(new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 5 0 R >>")
            .Object(4, "<< /Type /Page /Parent 2 0 R /Contents 5 0 R >>")
            .Object(5, "[6 0 R]")
            .Stream(6, string.Empty, "5 w 0 0 m 9 9 l S"u8.ToArray())
            .ClassicXref("/Root 1 0 R")
            .Build());

        // Act: build three times on the first page, and save both ways
        for (var index = 0; index < 3; index++)
        {
            document.Pages[0].BeginContent().Rectangle(index, 0, 1, 1).Fill().Finish();
        }

        using var full = PdfDocument.Open(document.ToArray());
        using var updated = PdfDocument.Open(document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

        // Assert: the first page wraps the old content once and isolates each part; the second page is unchanged
        Assert.All(new[] { full, updated }, saved =>
        {
            Assert.Equal(
                "q\n\n5 w 0 0 m 9 9 l S\nQ\nq\n0 0 1 1 re\nf\nQ\n\nq\n1 0 1 1 re\nf\nQ\n\nq\n2 0 1 1 re\nf\nQ\n",
                Encoding.ASCII.GetString(saved.Pages[0].GetContentData()));
            Assert.Equal("5 w 0 0 m 9 9 l S", Encoding.ASCII.GetString(saved.Pages[1].GetContentData()));
        });
    }

    /// <summary>
    ///     Proves that content built on one of two pages of an opened file that share one indirect resource
    ///     dictionary (with an indirect font dictionary) registers its resources in a copy of the page, so an
    ///     incremental save leaves the shared dictionaries, and so the other page's resources, unchanged.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_BuildPageContent_SharedIndirectResources_OtherPageUnchanged()
    {
        // Arrange: two pages whose /Resources name the same indirect dictionary, whose /Font is indirect too
        var original = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Resources 5 0 R >>")
            .Object(4, "<< /Type /Page /Parent 2 0 R /Resources 5 0 R >>")
            .Object(5, "<< /Font 6 0 R >>")
            .Object(6, "<< /F1 7 0 R >>")
            .Object(7, "<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(original);

        // Act: use a new font and a graphics state on the first page, and save incrementally
        document.Pages[0].BeginContent()
            .SetGraphicsState(new PdfExtGState { FillAlpha = 0.5 })
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).ShowText("new").EndText()
            .Finish();
        var updated = document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var saved = PdfDocument.Open(updated);

        // Assert: the first page has its own resources with /F1, /F2, and the state; the shared dictionaries,
        // named by the second page, are unchanged and not rewritten by the update
        var firstFonts = saved.Resolve<PdfDictionary>(saved.Pages[0].Resources["Font"])!;
        Assert.Equal(["F1", "F2"], firstFonts.Keys.Select(key => key.Value));
        Assert.True(saved.Pages[0].Resources.ContainsKey("ExtGState"));
        Assert.IsType<PdfReference>(saved.Pages[1].Dictionary[PdfNames.Resources]);
        Assert.Equal(["Font"], saved.Pages[1].Resources.Keys.Select(key => key.Value));
        var secondFonts = saved.Resolve<PdfDictionary>(saved.Pages[1].Resources["Font"])!;
        Assert.Equal(["F1"], secondFonts.Keys.Select(key => key.Value));
        var update = Encoding.ASCII.GetString(updated[original.Length..]);
        Assert.DoesNotContain("\n5 0 obj", update, StringComparison.Ordinal);
        Assert.DoesNotContain("\n6 0 obj", update, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a form XObject created by a document, painted on two pages with a shared font, is saved as
    ///     one form object that both pages name.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_CreateForms_FormPaintedOnTwoPages_SavedOnce()
    {
        // Arrange: a document with two pages and a form
        using var document = PdfDocument.Create();
        var form = document.CreateFormXObject(new PdfRectangle(0, 0, 100, 20));
        form.BeginContent().BeginText().SetFont(PdfStandardFont.TimesItalic, 14).ShowText("Header").EndText().Finish();
        document.AddPage(PdfPageSize.A5);
        document.AddPage(PdfPageSize.A5);

        // Act: paint the form on both pages and save
        foreach (var page in document.Pages)
        {
            page.BeginContent().DrawForm(form, 20, 500).Finish();
        }

        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: both pages name the same form object, which holds its own font resources
        var first = saved.Resolve<PdfDictionary>(saved.Pages[0].Resources["XObject"])!;
        var second = saved.Resolve<PdfDictionary>(saved.Pages[1].Resources["XObject"])!;
        Assert.Equal(first["Fm1"], second["Fm1"]);
        var stream = saved.Resolve<PdfStream>(first["Fm1"])!;
        Assert.Equal(new PdfName("Form"), stream.Dictionary["Subtype"]);
        Assert.Equal("BT\n/F1 14 Tf\n(Header) Tj\nET\n", Encoding.ASCII.GetString(stream.GetDecodedData(saved)));
    }

    /// <summary>
    ///     Proves that pages imported in two calls share one copy of their common font in the saved file, that a
    ///     link to a page that was not imported is removed, and that nothing of the source's page tree is copied.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_ImportPages_SharedFont_CopiedOnce()
    {
        // Arrange: a source whose two pages share a font and whose first page links to its third page
        using var source = PdfDocument.Open(MergeSourceFile());
        using var target = PdfDocument.Create();

        // Act: import the two pages in separate calls and save in full
        target.ImportPages(source, [0]);
        target.ImportPages(source, [1]);
        var bytes = target.ToArray(new PdfSaveOptions { CompressStreams = false });
        using var saved = PdfDocument.Open(bytes);
        var parsed = new ParsedPdf(bytes);

        // Assert: both pages use one font object, the link is gone, and only the needed objects were written
        var fonts = saved.Pages.Select(page => page.Resources.Get<PdfDictionary>("Font")!["F1"]).ToList();
        Assert.Equal(fonts[0], fonts[1]);
        var fontObjects = parsed.ObjectNumbers().Count(number => parsed.GetObject(new PdfObjectId(number, 0)) is PdfDictionary { } dictionary && dictionary.Get("Type") is PdfName { Value: "Font" });
        Assert.Equal(1, fontObjects);
        Assert.Empty(saved.Pages[0].Dictionary.Get<PdfArray>(PdfNames.Annots, saved)!);
        Assert.Equal(2 + 2 + 2 + 1, parsed.ObjectCount);
    }

    /// <summary>
    ///     Proves that a page's crop box, mapped by a rotation, is described by a quadrilateral that keeps the box's
    ///     corners, with the rotated box as its bounds.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_Quadrilateral_RotatedPageBox()
    {
        // Arrange: a 200 by 100 page
        using var document = PdfDocument.Create();
        var page = document.AddPage(new PdfRectangle(0, 0, 200, 100));

        // Act: map the crop box by a quarter turn
        var quad = PdfQuadrilateral.FromRectangle(page.CropBox, PdfMatrix.Rotation(90));

        // Assert: the box's corners in order, now standing upright left of the origin
        Assert.Equal([(0.0, 0.0), (0.0, 200.0), (-100.0, 200.0), (-100.0, 0.0)], new[] { quad.BottomLeft, quad.BottomRight, quad.TopRight, quad.TopLeft });
        Assert.Equal(new PdfRectangle(-100, 0, 0, 200), quad.GetBounds());
    }

    /// <summary>
    ///     Proves that the pages of a multi-page file with inherited and differing media boxes and rotations each map
    ///     their own crop box to a top-left-origin display rectangle of their displayed size, after a save and reopen.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_DisplaySpace_MixedRotations_EachPageFromTopLeft()
    {
        // Arrange: the fixture with three pages of different boxes and rotations, one page rotated and cropped by
        // editing, saved and reopened
        using var original = PdfDocument.Open(FixtureLoader.Load("multi-page-mixed-mediabox-rotate.pdf"));
        original.Pages[0].CropBox = new PdfRectangle(10, 20, 110, 220);
        original.Pages[0].Rotation = 270;
        using var document = PdfDocument.Open(original.ToArray());

        // Act / Assert: every page's crop box fills its display from the top-left corner, quarter turns swapping
        // the displayed width and height
        foreach (var page in document.Pages)
        {
            var swapped = page.Rotation is 90 or 270;
            Assert.Equal(swapped ? page.CropBox.Height : page.CropBox.Width, page.DisplayWidth);
            Assert.Equal(swapped ? page.CropBox.Width : page.CropBox.Height, page.DisplayHeight);
            Assert.Equal(new PdfDisplayRectangle(0, 0, page.DisplayWidth, page.DisplayHeight), page.ToDisplay(page.CropBox));
        }

        // Assert: the edited page shows its upper-right crop corner at the top left
        Assert.Equal(new PdfPoint(0.0, 0.0), document.Pages[0].ToDisplay(110, 220));
    }
    /// <summary>
    ///     Proves that pages imported from an encrypted document hold no crypt filter in the target, before and
    ///     after an incremental update of an unencrypted document, and that their content still decodes.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_ImportPages_EncryptedSource_CopiesWithoutCryptFilters()
    {
        // Arrange: an encrypted source whose content streams name crypt filters, and an unencrypted target
        using var source = PdfDocument.Open(BuildEncryptedSourceWithCryptFilters(), "user");
        var original = FixtureLoader.Load("classic-xref-single-page.pdf");
        using var target = PdfDocument.Open(original);
        var expected = source.Pages[0].GetContentData();

        // Act: import the page, inspect its content streams in memory, and save incrementally
        target.ImportPages(source, [0]);
        var copied = target.Resolve<PdfArray>(target.Pages[1].Dictionary[PdfNames.Contents])!
            .Select(value => target.Resolve<PdfStream>(value)!)
            .ToList();
        var bytes = target.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var saved = PdfDocument.Open(bytes);

        // Assert: the copies in memory, including those whose filters were indirect, name no crypt filter and
        // have no decode parameters
        Assert.Equal(4, copied.Count);
        Assert.All(copied, stream => Assert.DoesNotContain("Crypt", FilterNames(stream)));
        Assert.All(copied, stream => Assert.False(stream.Dictionary.ContainsKey(PdfNames.DecodeParms)));

        // Assert: the update names no crypt filter or encryption, adds one revision, and the content decodes
        var text = Encoding.Latin1.GetString(bytes);
        Assert.DoesNotContain("/Crypt", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/StdCF", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/Encrypt", text, StringComparison.Ordinal);
        Assert.Equal(original, bytes[..original.Length]);
        Assert.Equal(2, saved.Revisions.Count);
        Assert.False(saved.IsEncrypted);
        Assert.Equal(expected, saved.Pages[1].GetContentData());
        Assert.Contains("0 0 10 10 re f", Encoding.ASCII.GetString(expected), StringComparison.Ordinal);
        Assert.Contains("60 60 10 10 re f", Encoding.ASCII.GetString(expected), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the Flate-compressed XMP metadata of a hand-written file is read as text and parsed as XML.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_ReadXmp_HandWrittenFile_TextAndXml()
    {
        // Arrange: the hand-written file with metadata and annotations
        using var document = PdfDocument.Open(AnnotatedFile());

        // Act: read the metadata as text and as XML
        var text = document.GetXmpMetadata();
        var xml = document.GetXmpMetadataDocument();

        // Assert: the stored packet, parsed
        Assert.Equal(AnnotatedFileXmp, text);
        Assert.Equal("Annotated", xml!.Root!.Value);
    }

    /// <summary>
    ///     Proves that metadata written to an opened file survives an incremental save, uncompressed, and that removing
    ///     it survives a further save.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_WriteXmp_IncrementalSaveThenRemove_Persisted()
    {
        // Arrange: the hand-written file, reopened with replaced metadata
        var original = AnnotatedFile();
        using var document = PdfDocument.Open(original);
        document.SetXmpMetadata("<x:xmpmeta xmlns:x=\"adobe:ns:meta/\">Replaced</x:xmpmeta>");

        // Act: save incrementally and reopen; then remove and save in full
        var updated = document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var saved = PdfDocument.Open(updated);
        var replaced = saved.GetXmpMetadata();
        saved.RemoveXmpMetadata();
        using var removed = PdfDocument.Open(saved.ToArray());

        // Assert: the replacement is stored as plain text after the original bytes; then it is gone
        Assert.Equal(original, updated[..original.Length]);
        Assert.Contains(">Replaced<", Encoding.UTF8.GetString(updated[original.Length..]), StringComparison.Ordinal);
        Assert.Equal("<x:xmpmeta xmlns:x=\"adobe:ns:meta/\">Replaced</x:xmpmeta>", replaced);
        Assert.Null(removed.GetXmpMetadata());
    }

    /// <summary>
    ///     Proves that the annotations of a hand-written file are read by type, placed in display space on a cropped
    ///     and rotated page, and linked through their popup and reply relationships.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_Annotations_HandWrittenFile_TypedPlacedAndLinked()
    {
        // Arrange: the hand-written file
        using var document = PdfDocument.Open(AnnotatedFile());
        var page = document.Pages[0];

        // Act: read the annotations of the first page
        var (annotations, issues) = page.ReadAnnotations();

        // Assert: nine annotations by type and one skipped entry
        Assert.Equal(9, annotations.Count);
        Assert.Equal("9", Assert.Single(issues).Context["annotationIndex"]);
        Assert.All(annotations.Take(6), annotation => Assert.IsType<PdfLinkAnnotation>(annotation));
        var highlight = Assert.IsType<PdfTextMarkupAnnotation>(annotations[6]);
        var popup = Assert.IsType<PdfPopupAnnotation>(annotations[7]);
        var reply = Assert.IsType<PdfTextAnnotation>(annotations[8]);

        // Assert: display placement on the page cropped to (36, 36)-(576, 756) and rotated 90
        Assert.Equal(new PdfDisplayRectangle(664, 36, 20, 100), annotations[0].DisplayRectangle);

        // Assert: the highlight's entries, quadrilateral, popup, and reply
        Assert.Equal("Ann", highlight.Title);
        Assert.Equal("Check", highlight.Contents);
        Assert.Equal(new DateTimeOffset(2024, 5, 6, 7, 8, 9, TimeSpan.FromHours(2)), highlight.ModificationDate);
        Assert.Equal(new PdfQuadrilateral((72, 400), (172, 400), (172, 412), (72, 412)), Assert.Single(highlight.QuadPoints));
        Assert.Same(popup, highlight.Popup);
        Assert.Same(highlight, popup.Parent);
        Assert.True(popup.IsOpen);
        Assert.Same(highlight, reply.InReplyTo);
        Assert.Same(reply, Assert.Single(highlight.Replies));
    }

    /// <summary>
    ///     Proves that the links of a hand-written file resolve URI, explicit, and named destinations (from the
    ///     <c>/Dests</c> dictionary and a name tree with kids) to page indexes, and report remote and launch actions raw.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_Links_HandWrittenFile_ActionsAndDestinationsResolved()
    {
        // Arrange: the links of the hand-written file's first page
        using var document = PdfDocument.Open(AnnotatedFile());
        var links = document.Pages[0].GetAnnotations().OfType<PdfLinkAnnotation>().ToList();

        // Act: read the actions and destinations
        var uri = Assert.IsType<PdfUriAction>(links[0].Action);
        var goTo = Assert.IsType<PdfGoToAction>(links[1].Action).Destination!;
        var fromDests = links[2].Destination!;
        var fromTree = links[3].Destination!;
        var remote = Assert.IsType<PdfRemoteGoToAction>(links[4].Action);
        var launch = Assert.IsType<PdfLaunchAction>(links[5].Action);

        // Assert: every target
        Assert.Equal("https://example.com/", uri.Uri);
        Assert.Equal((1, PdfDestinationKind.XYZ, 72.0, 720.0), (goTo.PageIndex, goTo.Kind, goTo.Left, goTo.Top));
        Assert.Equal(("chap1", 1, PdfDestinationKind.Fit), (fromDests.Name, fromDests.PageIndex, fromDests.Kind));
        Assert.Equal(("sec-b", 1, PdfDestinationKind.FitH, 500.0), (fromTree.Name, fromTree.PageIndex, fromTree.Kind, fromTree.Top));
        Assert.Equal("other.pdf", remote.FileName);
        Assert.IsType<PdfArray>(remote.Destination);
        Assert.Equal("run.bat", launch.FileName);
    }

    /// <summary>
    ///     Proves that the outline items, form fields, and structure of imported pages follow them to the target, at the
    ///     positions the copies take, while what belongs to the pages that were not imported stays behind.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_ImportPages_OutlinesFormsStructure_FollowPages()
    {
        // Arrange: a saved source of three pages with an outline, a form, and structure; a target with one blank page
        using var source = PdfDocument.Open(ImportFeatureFixture.Build().ToArray());
        using var target = PdfDocument.Create();
        target.AddPage(PdfPageSize.A4);

        // Act: import the first two pages, save, and open the result
        target.ImportPages(source, [0, 1]);
        using var reopened = PdfDocument.Open(target.ToArray());

        // Assert: Ch2 and its page stayed behind; the items lead to the copies at positions 1 and 2
        Assert.Equal(3, reopened.PageCount);
        Assert.Equal(["Ch1@1", "Ch1/S1@2"], ImportFeatureFixture.Outline(reopened));
        Assert.Equal(2, Assert.IsType<PdfInteger>(Assert.IsType<PdfDictionary>(reopened.Resolve(reopened.Catalog["Outlines"]))["Count"]).Value);

        // Assert: the fields of the imported pages, with widgets on the copies of their pages
        Assert.Equal(["Name", "Other"], ImportFeatureFixture.FieldNames(reopened));
        Assert.Equal(reopened.Pages[1].ObjectId, Assert.IsType<PdfReference>(ImportFeatureFixture.Field(reopened, "Name")["P"]).Id);
        Assert.Equal(reopened.Pages[2].ObjectId, Assert.IsType<PdfReference>(ImportFeatureFixture.Field(reopened, "Other")["P"]).Id);

        // Assert: a tagged document of the Document element and two paragraphs, with a parent tree entry per page
        Assert.True(Assert.IsType<PdfBoolean>(Assert.IsType<PdfDictionary>(reopened.Catalog["MarkInfo"])["Marked"]).Value);
        Assert.Equal(3, ImportFeatureFixture.StructureElementCount(reopened));
        Assert.Equal(2, ImportFeatureFixture.ParentTreeEntryCount(reopened));
        Assert.False(reopened.Pages[0].Dictionary.ContainsKey("StructParents"));
        Assert.True(reopened.Pages[1].Dictionary.ContainsKey("StructParents"));
        Assert.True(reopened.Pages[2].Dictionary.ContainsKey("StructParents"));
    }

    /// <summary>
    ///     Proves that removing a page removes the outline items that lead to it, takes its widgets out of the form, and
    ///     removes its structure content with the elements that it leaves empty.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_RemovePage_OutlinesFormsStructure_Removed()
    {
        // Arrange: a saved document of three pages with an outline, a form, and structure
        using var document = PdfDocument.Open(ImportFeatureFixture.Build().ToArray());
        Assert.Equal(4, ImportFeatureFixture.StructureElementCount(document));
        Assert.Equal(3, ImportFeatureFixture.ParentTreeEntryCount(document));

        // Act: remove the middle page
        document.RemovePage(1);
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert: the section of the page is gone, the chapter that has no other item stays, and so do the others
        Assert.Equal(2, reopened.PageCount);
        Assert.Equal(["Ch1@0", "Ch2@1"], ImportFeatureFixture.Outline(reopened));
        Assert.Equal(["Name", "Third"], ImportFeatureFixture.FieldNames(reopened));
        Assert.Equal(3, ImportFeatureFixture.StructureElementCount(reopened));
        Assert.Equal(2, ImportFeatureFixture.ParentTreeEntryCount(reopened));

        // Act: remove the page the first chapter leads to
        reopened.RemovePage(0);
        using var again = PdfDocument.Open(reopened.ToArray());

        // Assert: only what belongs to the last page is left
        Assert.Equal(["Ch2@0"], ImportFeatureFixture.Outline(again));
        Assert.Equal(["Third"], ImportFeatureFixture.FieldNames(again));
        Assert.Equal(2, ImportFeatureFixture.StructureElementCount(again));
        Assert.Equal(1, ImportFeatureFixture.ParentTreeEntryCount(again));
    }

    /// <summary>
    ///     The XMP text stored in <see cref="AnnotatedFile"/>.
    /// </summary>
    private const string AnnotatedFileXmp = "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\">Annotated</x:xmpmeta>";

    /// <summary>
    ///     Builds a hand-written file with compressed XMP metadata, a cropped and rotated first page holding links of
    ///     every action kind, a highlight with a popup and a reply, and a broken entry, named destinations in both the
    ///     <c>/Dests</c> dictionary and a two-kid name tree, and a second page as the target.
    /// </summary>
    /// <returns>The file bytes.</returns>
    private static byte[] AnnotatedFile() =>
        new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Dests 20 0 R /Names << /Dests 21 0 R >> /Metadata 30 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /CropBox [36 36 576 756] /Rotate 90 " +
                       "/Annots [10 0 R 11 0 R 12 0 R 13 0 R 14 0 R 15 0 R 16 0 R 17 0 R 18 0 R (junk)] >>")
            .Object(4, "<< /Type /Page /Parent 2 0 R >>")
            .Object(10, "<< /Type /Annot /Subtype /Link /Rect [72 700 172 720] /A << /S /URI /URI (https://example.com/) >> >>")
            .Object(11, "<< /Type /Annot /Subtype /Link /Rect [72 650 172 670] /A << /S /GoTo /D [4 0 R /XYZ 72 720 0] >> >>")
            .Object(12, "<< /Type /Annot /Subtype /Link /Rect [72 600 172 620] /Dest /chap1 >>")
            .Object(13, "<< /Type /Annot /Subtype /Link /Rect [72 550 172 570] /Dest (sec-b) >>")
            .Object(14, "<< /Type /Annot /Subtype /Link /Rect [72 500 172 520] /A << /S /GoToR /F (other.pdf) /D [0 /Fit] >> >>")
            .Object(15, "<< /Type /Annot /Subtype /Link /Rect [72 450 172 470] /A << /S /Launch /F (run.bat) >> >>")
            .Object(16, "<< /Type /Annot /Subtype /Highlight /Rect [72 400 172 412] /T (Ann) /Contents (Check) " +
                        "/M (D:20240506070809+02'00') /QuadPoints [72 412 172 412 72 400 172 400] /Popup 17 0 R >>")
            .Object(17, "<< /Type /Annot /Subtype /Popup /Rect [200 400 300 450] /Parent 16 0 R /Open true >>")
            .Object(18, "<< /Type /Annot /Subtype /Text /Rect [72 350 92 370] /IRT 16 0 R /Contents (Agreed) >>")
            .Object(20, "<< /chap1 [4 0 R /Fit] >>")
            .Object(21, "<< /Kids [22 0 R 23 0 R] >>")
            .Object(22, "<< /Limits [(a) (m)] /Names [(intro) [3 0 R /Fit]] >>")
            .Object(23, "<< /Limits [(n) (z)] /Names [(sec-b) << /D [4 0 R /FitH 500] >>] >>")
            .Stream(30, "/Type /Metadata /Subtype /XML /Filter /FlateDecode", TestEncoders.ZlibCompress(Encoding.UTF8.GetBytes(AnnotatedFileXmp)))
            .ClassicXref("/Root 1 0 R")
            .Build();

    /// <summary>
    ///     Builds a file whose page tree has two levels with inherited attributes.
    /// </summary>
    /// <returns>The file bytes.</returns>
    private static byte[] TwoLevelTreeFile() =>
        new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 3 >>")
            .Object(3, "<< /Type /Pages /Parent 2 0 R /Kids [10 0 R 11 0 R] /Count 2 /MediaBox [0 0 300 400] /Rotate 90 /Resources 20 0 R >>")
            .Object(4, "<< /Type /Pages /Parent 2 0 R /Kids [12 0 R] /Count 1 /MediaBox [0 0 100 100] >>")
            .Object(10, "<< /Type /Page /Parent 3 0 R >>")
            .Object(11, "<< /Type /Page /Parent 3 0 R >>")
            .Object(12, "<< /Type /Page /Parent 4 0 R >>")
            .Object(20, "<< /Font << /F1 21 0 R >> >>")
            .Object(21, "<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>")
            .ClassicXref("/Root 1 0 R")
            .Build();

    /// <summary>
    ///     Builds a three-page file whose first two pages share a font and whose first page links to the third.
    /// </summary>
    /// <returns>The file bytes.</returns>
    private static byte[] MergeSourceFile() =>
        new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R 5 0 R] /Count 3 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Resources << /Font << /F1 6 0 R >> >> /Contents 7 0 R /Annots [9 0 R] >>")
            .Object(4, "<< /Type /Page /Parent 2 0 R /Resources << /Font << /F1 6 0 R >> >> /Contents 8 0 R >>")
            .Object(5, "<< /Type /Page /Parent 2 0 R >>")
            .Object(6, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>")
            .Stream(7, string.Empty, "BT /F1 9 Tf (one) Tj ET"u8.ToArray())
            .Stream(8, string.Empty, "BT /F1 9 Tf (two) Tj ET"u8.ToArray())
            .Object(9, "<< /Type /Annot /Subtype /Link /Rect [0 0 10 10] /Dest [5 0 R /Fit] >>")
            .ClassicXref("/Root 1 0 R")
            .Build();

    /// <summary>
    ///     Builds a version 4 AES-128 encrypted single-page file (user password <c>user</c>) whose content streams
    ///     name crypt filters: <c>[/Crypt /FlateDecode]</c> with <c>[&lt;&lt;/Name /StdCF&gt;&gt; null]</c>, and
    ///     <c>/Crypt</c> with <c>&lt;&lt;/Name /Identity&gt;&gt;</c> over data in the clear, each once directly and
    ///     once through indirect <c>/Filter</c> (and <c>/DecodeParms</c>) objects: stream 7 with <c>/Filter 8 0 R</c>
    ///     and <c>/DecodeParms 9 0 R</c>, and stream 10 with <c>/Filter 11 0 R</c>.
    /// </summary>
    /// <returns>The file bytes.</returns>
    private static byte[] BuildEncryptedSourceWithCryptFilters()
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
    ///     Lists the filter names of a stream, whether its <c>/Filter</c> is one name or an array.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <returns>The filter names; empty when there is no filter.</returns>
    private static List<string> FilterNames(PdfStream stream) => stream.Dictionary.Get(PdfNames.Filter) switch
    {
        PdfName name => [name.Value],
        PdfArray array => [.. array.OfType<PdfName>().Select(name => name.Value)],
        _ => [],
    };

    /// <summary>
    ///     Reads the base font of a page's font F1.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <returns>The base font name.</returns>
    private static PdfObject FontName(PdfDocument document, PdfPage page) =>
        document.Resolve<PdfDictionary>(page.Resources.Get<PdfDictionary>("Font", document)!["F1"])!["BaseFont"];

    /// <summary>
    ///     Proves that a number tree of an opened document (the page labels, with two kids, one of them listed twice
    ///     and one listing the root again) is read completely through the document's objects, each node once, and that
    ///     a small budget bounds the read.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_NumberTrees_HandWrittenTree_LookupBounded()
    {
        // Arrange: a page label tree with a root of two kids, the second kid repeated and listing the root
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /PageLabels 10 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Object(10, "<< /Kids [11 0 R 12 0 R 12 0 R] >>")
            .Object(11, "<< /Limits [0 0] /Nums [0 << /S /r >>] >>")
            .Object(12, "<< /Limits [3 9] /Kids [10 0 R] /Nums [3 << /S /D /St 1 >> 9 << /P (A-) >>] >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(data);
        var root = document.Catalog.Get("PageLabels");

        // Act: read the whole tree, and again with a budget of two tree entries (the root and its first kid entry)
        var labels = NumberTreeReader.ReadAll(root, document, out var cutoff);
        var bounded = NumberTreeReader.ReadAll(root, document, 2, out var boundedCutoff);

        // Assert: every key with its value as written (references kept), and the bounded read cut and reported
        Assert.Equal(NameTreeReader.Cutoffs.None, cutoff);
        Assert.Equal([0L, 3L, 9L], labels.Keys.Order());
        Assert.Equal("D", document.Resolve<PdfDictionary>(labels[3])!.Get<PdfName>("S")!.Value);
        Assert.Equal(NameTreeReader.Cutoffs.Entries, boundedCutoff);
        Assert.True(bounded.Count < labels.Count);
    }

    /// <summary>
    ///     Proves that the Document subsystem reads the optional content of a layered document and evaluates what its
    ///     content names — a group, a membership dictionary, and a visibility expression — and the optional content
    ///     entry of an annotation, for viewing and for printing.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_OptionalContent_LayeredDocument_ReadAndEvaluated()
    {
        // Arrange: a document with a layer that is on, one that is off but prints, and one that never prints; and a
        // note annotation in the printing layer
        using var document = OptionalContentTestFile.Open(
            string.Empty,
            "<< /OCGs [10 0 R 11 0 R 12 0 R] /D << /OFF [11 0 R] /AS [<< /Event /Print /Category [/Print] /OCGs [10 0 R 11 0 R 12 0 R] >>] " +
            "/Order [10 0 R 11 0 R 12 0 R] >> /Configs [<< /Name (Everything) /BaseState /ON >>] >>",
            [
                "<< /Type /OCG /Name (On) >>",
                "<< /Type /OCG /Name (Prints) /Usage << /Print << /PrintState /ON >> >> >>",
                "<< /Type /OCG /Name (Screen) /Usage << /Print << /PrintState /OFF >> >> >>",
                "<< /Type /Annot /Subtype /Text /Rect [10 10 20 20] /OC 11 0 R >>",
            ],
            pageEntries: "/Annots [13 0 R]");
        var optionalContent = document.OptionalContent;
        var membership = ContentTestWorld.Parse("<< /Type /OCMD /OCGs [10 0 R 11 0 R] /P /AllOn >>");
        var expression = ContentTestWorld.Parse("<< /Type /OCMD /VE [/And 10 0 R [/Not 11 0 R]] >>");
        var annotation = Assert.Single(document.Pages[0].GetAnnotations());

        // Act: evaluate when viewing and when printing
        var print = PdfOptionalContentContext.ForPrint;
        bool Visible(PdfObject oc, PdfOptionalContentContext? context = null) => optionalContent.IsVisible(oc, context);

        // Assert: three groups in order, with a default configuration, an alternate one, and the order
        Assert.Equal(["On", "Prints", "Screen"], optionalContent.Groups.Select(group => group.Name).ToArray());
        Assert.Equal(3, optionalContent.DefaultConfiguration.Order.Count);
        Assert.Equal("Everything", Assert.Single(optionalContent.AlternateConfigurations).Name);
        Assert.Empty(optionalContent.Issues);

        // Assert: groups follow the default configuration, and the print event applies the usage of the groups
        Assert.Equal([true, false, true], optionalContent.Groups.Select(group => group.IsOnByDefault).ToArray());
        Assert.Equal([true, true, false], optionalContent.Groups.Select(group => optionalContent.IsOn(group, print)).ToArray());
        Assert.False(Visible(new PdfReference(11, 0)));
        Assert.True(Visible(new PdfReference(11, 0), print));

        // Assert: a membership dictionary and an expression combine the groups in each context
        Assert.False(Visible(membership));
        Assert.True(Visible(membership, print));
        Assert.True(Visible(expression));
        Assert.False(Visible(expression, print));

        // Assert: the annotation in the off layer is hidden when viewing and visible when printing
        Assert.False(annotation.IsOptionalContentVisible());
        Assert.True(annotation.IsOptionalContentVisible(print));
    }

    /// <summary>
    ///     Proves that the Document subsystem reads the interactive form of a filled document: the field tree with its
    ///     inherited type, the text, check box, radio, and multiple-selection values, and the widgets with their pages,
    ///     together with the page annotations they are.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_Form_FilledDocument_Read()
    {
        // Arrange: a person group with a text field and a check box on page 1, a radio group and a multiple-selection
        // list on page 2, and a signed signature field
        const string rect = "/Rect [100 700 200 720]";
        using var document = FormTestFile.Open(
            "<< /Fields [10 0 R 14 0 R 17 0 R 18 0 R] /NeedAppearances true /DA (/Helv 0 Tf 0 g) >>",
            [
                "<< /T (person) /FT /Tx /Kids [11 0 R 12 0 R] >>",
                $"<< /T (name) /Parent 10 0 R /V (Ann) /Subtype /Widget {rect} /P 3 0 R >>",
                $"<< /T (agree) /Parent 10 0 R /FT /Btn /V /Yes /AS /Yes /AP << /N << /Yes 99 0 R /Off 99 0 R >> >> /Subtype /Widget {rect} /P 3 0 R >>",
                "<< >>",
                "<< /T (size) /FT /Btn /Ff 32768 /Opt [(S) (L)] /V /1 /Kids [15 0 R 16 0 R] >>",
                "<< /Parent 14 0 R /Subtype /Widget /Rect [0 0 10 10] /AS /Off /AP << /N << /0 99 0 R /Off 99 0 R >> >> >>",
                "<< /Parent 14 0 R /Subtype /Widget /Rect [20 0 30 10] /AS /1 /AP << /N << /1 99 0 R /Off 99 0 R >> >> >>",
                "<< /T (tags) /FT /Ch /Ff 2097152 /Opt [[(a) (Alpha)] [(b) (Beta)]] /V [(a) (b)] >>",
                "<< /T (signature) /FT /Sig /V << /Type /Sig >> >>",
            ],
            ["11 0 R 12 0 R", "15 0 R 16 0 R"]);

        // Act: read the form
        var form = document.Form;
        var name = form.FindField("person.name")!;
        var agree = form.FindField("person.agree")!;
        var size = form.FindField("size")!;
        var tags = form.FindField("tags")!;

        // Assert: the tree and the form-level entries
        Assert.Equal(
            ["person", "person.name", "person.agree", "size", "tags", "signature"],
            form.Fields.Select(field => field.FullName).ToArray());
        Assert.True(form.NeedAppearances);
        Assert.Equal("/Helv 0 Tf 0 g", name.DefaultAppearance);
        Assert.Equal((4, 1), (form.FilledFieldCount, form.SignedFieldCount));

        // Assert: the values of each field type
        Assert.Equal((PdfFormFieldType.Text, "Ann"), (name.FieldType, name.Value));
        Assert.Equal((PdfFormFieldType.CheckBox, "Yes"), (agree.FieldType, agree.ExportValue));
        Assert.Equal((PdfFormFieldType.RadioButton, "L"), (size.FieldType, size.ExportValue));
        Assert.Equal(["a", "b"], tags.SelectedValues);
        Assert.Equal(["Alpha", "Beta"], tags.SelectedDisplayValues);

        // Assert: the widgets know their pages and are the page's annotations
        Assert.Equal(0, name.Widgets[0].PageIndex);
        Assert.Equal([1, 1], size.Widgets.Select(widget => widget.PageIndex).ToArray());
        Assert.Equal(new PdfDisplayRectangle(100, 72, 100, 20), name.Widgets[0].DisplayRectangle);
        Assert.Equal(0, name.Widgets[0].GetAnnotation()!.Index);
        Assert.Empty(form.Issues);
    }

    /// <summary>
    ///     Proves that the Document subsystem selects the appearance of widgets and free text annotations and maps it
    ///     into their rectangles: a check box takes its appearance state, a text field the single stream, and a free
    ///     text note whose form is turned fits its rectangle.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_AnnotationAppearance_WidgetAndFreeText_SelectedAndMapped()
    {
        // Arrange: a check box in the state Yes, a text field with one stream, and a rotated free text note
        using var document = AppearanceTestFile.Open(
            "10 0 R 11 0 R 12 0 R",
            builder =>
            {
                builder.Object(10, "<< /Type /Annot /Subtype /Widget /FT /Btn /T (agree) /Rect [100 600 112 612] /AS /Yes /AP << /N << /Yes 20 0 R /Off 21 0 R >> >> >>");
                builder.Object(11, "<< /Type /Annot /Subtype /Widget /FT /Tx /T (name) /V (Ann) /Rect [100 580 200 592] /AP << /N 22 0 R >> >>");
                builder.Object(12, "<< /Type /Annot /Subtype /FreeText /Rect [300 300 340 500] /AP << /N 23 0 R >> >>");
                AppearanceTestFile.Form(builder, 20, "[0 0 12 12]", string.Empty);
                AppearanceTestFile.Form(builder, 21, "[0 0 12 12]", string.Empty);
                AppearanceTestFile.Form(builder, 22, "[0 0 100 12]", AppearanceTestFile.Text("Ann"));
                AppearanceTestFile.Form(builder, 23, "[0 0 200 40]", AppearanceTestFile.Text("Note"), "/Matrix [0 1 -1 0 0 0]");
            },
            catalogEntries: "/AcroForm << /Fields [10 0 R 11 0 R] >>");
        var annotations = document.Pages[0].GetAnnotations();

        // Act: select the normal appearance of each annotation
        var checkBox = annotations[0].GetAppearance();
        var textField = annotations[1].GetAppearance();
        var freeText = annotations[2].GetAppearance();

        // Assert: the state of the check box, a pure translation for the text field
        Assert.Equal("Yes", checkBox?.State);
        Assert.Equal(new PdfMatrix(1, 0, 0, 1, 100, 580), textField!.FitMatrix);
        Assert.Null(textField.State);

        // Assert: the turned note's 200 by 40 form becomes 40 by 200 and fills its rectangle
        var corners = new[] { (0.0, 0.0), (200.0, 40.0) }.Select(corner => freeText!.FormToPageMatrix.Transform(corner.Item1, corner.Item2)).ToArray();
        Assert.Equal((340.0, 300.0), (Math.Round(corners[0].X, 9), Math.Round(corners[0].Y, 9)));
        Assert.Equal((300.0, 500.0), (Math.Round(corners[1].X, 9), Math.Round(corners[1].Y, 9)));
    }

    /// <summary>
    ///     Proves that the Document subsystem's annotations give the text they cover: a highlight with a quadrilateral
    ///     and a link with only a rectangle over the page's letters, the highlight's marked letters leaving out the
    ///     letters of annotation appearances.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_AnnotationText_HighlightAndLink_MarkedAndLinkText()
    {
        // Arrange: "Hello" and "World" on two lines, a highlight over "World" (quadrilateral), a link over "Hello"
        // (rectangle), and a stamp whose appearance draws "Stamp" over "Hello"
        using var document = ExtractionTestFile.Open(
            "BT /F1 10 Tf 100 700 Td (Hello) Tj 0 -14 Td (World) Tj ET",
            "/Font << /F1 5 0 R >>",
            "/Annots [10 0 R 11 0 R 12 0 R]",
            builder => builder
                .Object(5, ExtractionTestFile.TestFont())
                .Object(10, "<< /Type /Annot /Subtype /Highlight /Rect [100 684 125 694] /QuadPoints [100 694 125 694 100 684 125 684] >>")
                .Object(11, "<< /Type /Annot /Subtype /Link /Rect [100 698 125 708] /A << /S /URI /URI (https://example.com) >> >>")
                .Object(12, "<< /Type /Annot /Subtype /Stamp /Rect [100 698 125 708] /AP << /N 13 0 R >> >>")
                .Stream(13, "/Type /XObject /Subtype /Form /BBox [0 0 25 10] /Resources << /Font << /F1 5 0 R >> >>", PdfTestFileBuilder.Latin1("BT /F1 10 Tf 0 2 Td (Stamp) Tj ET")));
        var options = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.Stamps };
        var text = PdfTextExtractor.Extract(document.Pages[0], options, TestContext.Current.CancellationToken);
        var annotations = document.Pages[0].GetAnnotations();

        // Act: ask the annotations for their text
        var marked = Assert.IsType<PdfTextMarkupAnnotation>(annotations[0]).GetMarkedText(text);
        var linked = Assert.IsType<PdfLinkAnnotation>(annotations[1]).GetLinkText(text);

        // Assert: the page's own letters under each; the stamp's letters are in the page text but not in the quote
        Assert.Contains(text.Letters, letter => letter.SourceAnnotation is not null);
        Assert.Equal("World", marked);
        Assert.Equal("Hello", linked);
    }

    /// <summary>
    ///     Proves that the Document subsystem reads the embedded files of a document end to end: a name-tree attachment
    ///     stored compressed, a file attachment annotation on a page, and an associated file with a relationship, with
    ///     the portfolio description, the decoded data, and the checksum.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_EmbeddedFiles_Document_Read()
    {
        // Arrange: a portfolio with a compressed attachment in the name tree, an annotation on page 2, and a catalog /AF
        using var document = EmbeddedFileTestFile.Open(
            "/Names << /EmbeddedFiles << /Names [(report.txt) 10 0 R] >> >> /AF [12 0 R] /Collection << /View /T /Schema << /Size << /Subtype /Size /N (Size) >> >> >>",
            [
                EmbeddedFileTestFile.Spec("(report.txt)", 20, "/Desc (Quarterly report)"),
                "<< /Type /Annot /Subtype /FileAttachment /Rect [10 10 20 20] /FS 13 0 R >>",
                EmbeddedFileTestFile.Spec("(data.csv)", 21, "/AFRelationship /Data"),
                EmbeddedFileTestFile.Spec("(note.bin)", 22),
            ],
            ["", "/Annots [11 0 R]"],
            builder =>
            {
                EmbeddedFileTestFile.Stream(builder, 20, EmbeddedFileTestFile.Bytes("hello world"), "/Params << /CheckSum <5EB63BBBE01EEED093CB22BB8F5ACDC3> >>", flate: true);
                EmbeddedFileTestFile.Stream(builder, 21, EmbeddedFileTestFile.Bytes("a,b"));
                EmbeddedFileTestFile.Stream(builder, 22, EmbeddedFileTestFile.Bytes("note"));
            });

        // Act: read the files
        var files = document.EmbeddedFiles;

        // Assert: three files from the three places, in the documented order
        Assert.Equal(["report.txt", "note.bin", "data.csv"], files.Select(file => file.Name).ToArray());
        Assert.Equal(
            [PdfEmbeddedFileSources.NameTree, PdfEmbeddedFileSources.Annotation, PdfEmbeddedFileSources.Associated],
            files.Select(file => file.Source).ToArray());
        Assert.Equal((1, "Data"), (files[1].PageIndex, files[2].Relationship));

        // Assert: the descriptive entries, decoded data, and checksum of the compressed attachment
        Assert.Equal("Quarterly report", files[0].Description);
        Assert.Equal("hello world", Encoding.ASCII.GetString(files[0].GetBytes()));
        Assert.True(files[0].VerifyCheckSum());

        // Assert: the portfolio, and a clean read
        Assert.Equal(("T", "Size"), (files.Portfolio!.View, Assert.Single(files.Portfolio.Schema).Key));
        Assert.Empty(files.Issues);
    }

    /// <summary>
    ///     Proves that the Document subsystem reads the outline of a hand-written document end to end: a title written as
    ///     UTF-16, destinations that are explicit, named, and in a go-to action, the levels and the pre-order walk, and
    ///     a damaged link (an item that lists an earlier item as its sibling) that ends its list with one issue.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_Outline_HandWrittenFile_TitlesLevelsAndDestinations()
    {
        // Arrange: two pages; a "Café" chapter with a section, a chapter that names a destination, and a link back to the first
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Outlines 5 0 R /Dests << /end [4 0 R /Fit] >> >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Object(4, "<< /Type /Page /Parent 2 0 R >>")
            .Object(5, "<< /Type /Outlines /First 6 0 R /Last 8 0 R >>")
            .Object(6, "<< /Title <FEFF00430061006600E9> /Parent 5 0 R /Next 8 0 R /First 7 0 R /Last 7 0 R /Dest [3 0 R /Fit] >>")
            .Object(7, "<< /Title (Section) /Parent 6 0 R /A << /S /GoTo /D [4 0 R /Fit] >> /Next 6 0 R >>")
            .Object(8, "<< /Title (End) /Parent 5 0 R /Prev 6 0 R /Dest /end >>");
        using var document = PdfDocument.Open(builder.ClassicXref("/Root 1 0 R").Build());

        // Act: read the outline
        var outline = document.Outline;

        // Assert: the decoded title, the levels, the pre-order walk, and the pages
        Assert.Equal(["Café", "Section", "End"], outline.Descendants().Select(item => item.Title));
        Assert.Equal([0, 1, 0], outline.Descendants().Select(item => item.Level));
        Assert.Equal([0, 1, 1], outline.Descendants().Select(item => item.PageIndex));
        Assert.Equal("end", outline[1].Destination!.Name);

        // Assert: the repeated sibling is one defect that does not hide the other items
        Assert.Equal(PdfIssueKind.MetadataDefect, Assert.Single(outline.Issues).Kind);
        Assert.False(outline.IsTruncated);
    }

    /// <summary>
    ///     Proves that the Document subsystem reads the page labels, the language, and the typed XMP metadata of a
    ///     document end to end: the labels of three pages in two ranges and both lookups, the catalog language, and the
    ///     PDF/A identification and title of the metadata stream, with no issues.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_PageLabelsAndXmp_Document_Read()
    {
        // Arrange: three pages with Roman then prefixed decimal labels, a language, and PDF/A-2b metadata
        var xmp = Encoding.UTF8.GetBytes(XmpTestPackets.Wrap(
            "<rdf:Description xmlns:pdfaid=\"http://www.aiim.org/pdfa/ns/id/\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\" pdfaid:part=\"2\" pdfaid:conformance=\"B\">" +
            "<dc:title><rdf:Alt><rdf:li xml:lang=\"x-default\">Annual report</rdf:li></rdf:Alt></dc:title></rdf:Description>"));
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Lang (en-GB) /Metadata 6 0 R /PageLabels << /Nums [0 << /S /r >> 1 << /S /D /P (Ch-) /St 7 >>] >> >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R 5 0 R] /Count 3 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Object(4, "<< /Type /Page /Parent 2 0 R >>")
            .Object(5, "<< /Type /Page /Parent 2 0 R >>")
            .Stream(6, "/Type /Metadata /Subtype /XML", xmp);
        using var document = PdfDocument.Open(builder.ClassicXref("/Root 1 0 R").Build());

        // Act: read the labels, the language, and the typed metadata
        var labels = document.Pages.Select(page => page.Label).ToArray();
        var found = document.TryGetPageIndex("Ch-8", out var index);
        var info = document.GetXmpInfo()!;

        // Assert: the labels both ways
        Assert.Equal(["i", "Ch-7", "Ch-8"], labels);
        Assert.True(found);
        Assert.Equal(2, index);
        Assert.Empty(document.PageLabels.Issues);

        // Assert: the language and the typed metadata
        Assert.Equal("en-GB", document.Language);
        Assert.Equal("PDF/A-2b", info.PdfA!.ToString());
        Assert.Equal("Annual report", info.Title);
        Assert.Empty(info.Issues);
    }

    /// <summary>
    ///     Proves that the Document subsystem writes an outline end to end through the document: the items of the
    ///     builder are written when the document is saved in full, appended after the outline of the saved file in an
    ///     incremental update, and replace it when asked, and each result reads back through the outline reader.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_OutlineWriting_BuilderSavedFullAppendedAndReplaced_ReadsBack()
    {
        // Arrange: a two-page document with one bookmark
        using var built = PdfDocument.Create();
        var first = built.AddPage(PdfPageSize.A4);
        var second = built.AddPage(PdfPageSize.A4);
        built.OutlineBuilder.Add("First", PdfDestinationTarget.Fit(first)).Add("First child", PdfDestinationTarget.Fit(second));
        var original = built.ToArray();

        // Act: append one bookmark in an incremental update, and replace the outline in a full save
        using var appended = PdfDocument.Open(original);
        appended.OutlineBuilder.Add("Second", PdfDestinationTarget.Position(appended.Pages[1], 10, 20));
        using var appendedReopened = PdfDocument.Open(appended.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));
        using var replaced = PdfDocument.Open(original);
        replaced.OutlineBuilder.Replace();
        replaced.OutlineBuilder.Add("Only", PdfDestinationTarget.Fit(replaced.Pages[0]));
        using var replacedReopened = PdfDocument.Open(replaced.ToArray());

        // Assert: the appended and the replaced outlines
        Assert.Equal(["First", "Second"], appendedReopened.Outline.Select(item => item.Title));
        Assert.Equal([0, 1], appendedReopened.Outline.Select(item => item.PageIndex));
        Assert.Equal(["First child"], appendedReopened.Outline[0].Children.Select(item => item.Title));
        Assert.Equal(["Only"], replacedReopened.Outline.Select(item => item.Title));
        Assert.Empty(appendedReopened.Outline.Issues);
    }

    /// <summary>
    ///     Proves that the Document subsystem registers named destinations end to end: names added through the document
    ///     are merged with the names of a saved file in a full save and in an incremental update, found by links and
    ///     outline items, and a name tree larger than one node is written as a balanced tree whose every name is found.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_NamedDestinations_MergedSavedAndLargeTree_FoundByLinksAndOutline()
    {
        // Arrange: a saved two-page file with one name, and a document with 70 names
        using var source = PdfDocument.Create();
        var firstPage = source.AddPage(PdfPageSize.A4);
        source.AddPage(PdfPageSize.A4);
        source.NamedDestinationBuilder.Add("old", PdfDestinationTarget.Fit(firstPage));
        var original = source.ToArray();
        using var large = PdfDocument.Create();
        var largePage = large.AddPage(PdfPageSize.A4);
        for (var index = 0; index < 70; index++)
        {
            large.NamedDestinationBuilder.Add($"name-{index:D3}", PdfDestinationTarget.Fit(largePage));
        }

        // Act: add a name and a link to the saved file in an incremental update, and save the large document
        using var updated = PdfDocument.Open(original);
        updated.NamedDestinationBuilder.Add("new", PdfDestinationTarget.Fit(updated.Pages[1]));
        updated.Pages[0].AddLinkAnnotation(new PdfRectangle(10, 10, 50, 30), PdfDestinationTarget.Named("new"));
        updated.OutlineBuilder.Add("Old", PdfDestinationTarget.Named("old"));
        using var updatedReopened = PdfDocument.Open(updated.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));
        using var largeReopened = PdfDocument.Open(large.ToArray());

        // Assert: both names found through the link and the outline, and every name of the large tree
        var link = Assert.IsType<PdfLinkAnnotation>(Assert.Single(updatedReopened.Pages[0].GetAnnotations()));
        Assert.Equal(1, Assert.IsType<PdfGoToAction>(link.Action).Destination!.PageIndex);
        Assert.Equal(0, updatedReopened.Outline[0].PageIndex);
        var tree = Assert.IsType<PdfDictionary>(largeReopened.Resolve(((PdfDictionary)largeReopened.Resolve(largeReopened.Catalog["Names"]))["Dests"]));
        Assert.True(tree.ContainsKey("Kids"));
        Assert.Equal(70, Enumerable.Range(0, 70).Count(index => largeReopened.FindNamedDestination(PdfString.FromText($"name-{index:D3}")) is PdfArray));
    }

    /// <summary>
    ///     Proves that the Document subsystem writes page labels end to end: labels set on a document are written with
    ///     the catalog, replace the labels of an opened file in a full save and in an incremental update, show in the
    ///     document at once, and are removed again, and that the pages report their labels throughout.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_PageLabelsWriting_SetReplacedAndRemoved_PagesReportLabels()
    {
        // Arrange: a hand-written six-page file whose labels are Roman then decimal
        using var document = PageLabelTestFile.Open(6, PageLabelTestFile.Labels("0 << /S /r >> 2 << /S /D >>"));
        var before = document.Pages.Select(page => page.Label).ToArray();

        // Act: replace the labels, save in full and incrementally, then remove them
        document.SetPageLabels([new(0, PdfPageLabelStyle.UpperRoman, null, 1), new(4, PdfPageLabelStyle.DecimalArabic, "p", 10)]);
        var during = document.Pages.Select(page => page.Label).ToArray();
        using var full = PdfDocument.Open(document.ToArray());
        using var incremental = PdfDocument.Open(document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));
        document.RemovePageLabels();
        using var removed = PdfDocument.Open(document.ToArray());

        // Assert: before, during, in both saved files, and after removal
        Assert.Equal(["i", "ii", "1", "2", "3", "4"], before);
        Assert.Equal(["I", "II", "III", "IV", "p10", "p11"], during);
        Assert.Equal(during, full.Pages.Select(page => page.Label));
        Assert.Equal(during, incremental.Pages.Select(page => page.Label));
        Assert.Equal(["1", "2", "3", "4", "5", "6"], removed.Pages.Select(page => page.Label));
        Assert.False(removed.PageLabels.IsPresent);
        Assert.Empty(removed.PageLabels);
    }

    /// <summary>
    ///     Proves that the Document subsystem embeds files end to end: attachments, a catalog associated file, and a
    ///     page associated file added through the document are listed by the embedded files reader in the same
    ///     document at once and after saving, merged with the attachment of a saved file in a full save and in an
    ///     incremental update, with data, checksums, and relationships intact.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_EmbeddedFileWriting_AttachmentsAndAssociatedFiles_ListedAndMerged()
    {
        // Arrange: a saved one-page file with an attachment
        using var source = PdfDocument.Create();
        source.AddPage(PdfPageSize.A4);
        source.EmbeddedFileBuilder.Add("first.txt", "first"u8.ToArray());
        var original = source.ToArray();

        // Act: embed a catalog file and a page file, read before saving, and save in full and incrementally
        byte[] Update(PdfSaveOptions? options, out int listedBeforeSave)
        {
            using var copy = PdfDocument.Open(original);
            copy.EmbeddedFileBuilder.Add("source.md", "# Title"u8.ToArray(), new PdfEmbeddedFileOptions
            {
                MediaType = "text/markdown",
                Relationship = PdfAssociatedFileRelationship.Source,
            });
            copy.EmbeddedFileBuilder.Add("page.txt", "page"u8.ToArray(), new PdfEmbeddedFileOptions
            {
                Relationship = PdfAssociatedFileRelationship.Alternative,
                AssociatedPage = copy.Pages[0],
            });
            listedBeforeSave = copy.EmbeddedFiles.Count;
            return copy.ToArray(options);
        }

        var full = Update(null, out var listedFull);
        var incremental = Update(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }, out var listedIncremental);

        // Assert: three files listed at once, and in both saved files with their data, places, and checksums
        Assert.Equal((3, 3), (listedFull, listedIncremental));
        foreach (var bytes in new[] { full, incremental })
        {
            using var reopened = PdfDocument.Open(bytes);
            var files = reopened.EmbeddedFiles.ToDictionary(file => file.Name!, StringComparer.Ordinal);
            Assert.Equal(["first.txt", "page.txt", "source.md"], files.Keys.Order(StringComparer.Ordinal));
            Assert.Equal("Source", files["source.md"].Relationship);
            Assert.Equal(0, files["page.txt"].PageIndex);
            Assert.Null(files["first.txt"].Relationship);
            Assert.Equal("# Title"u8.ToArray(), files["source.md"].GetBytes());
            Assert.All(files.Values, file => Assert.True(file.VerifyCheckSum()));
            Assert.Empty(reopened.EmbeddedFiles.Issues);
        }

        Assert.True(incremental.AsSpan(0, original.Length).SequenceEqual(original));
    }

    /// <summary>
    ///     Proves that the Document subsystem writes PDF/A-3 end to end: a tagged document with an embedded source file
    ///     is enabled for PDF/A-3a and PDF/UA-1, and the saved file carries the identification, the output intent with the
    ///     embedded profile, the extension schema, the associated file, and passes both checkers.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_PdfAOutput_TaggedDocumentWithSource_WrittenAndChecked()
    {
        // Arrange and act: build, save, and reopen
        using var built = PdfAOutputTests.BuildTagged();
        built.EmbeddedFileBuilder.Add("source.md", "# Report"u8.ToArray(), new PdfEmbeddedFileOptions { MediaType = "text/markdown", Relationship = PdfAssociatedFileRelationship.Source });
        using var document = PdfDocument.Open(built.ToArray());

        // Assert
        var identification = document.GetXmpInfo();
        Assert.Equal(new PdfAIdentification(3, "A", null, null), identification!.PdfA);
        Assert.Equal(1, identification.PdfUaPart);
        Assert.Equal("Source", Assert.Single(document.EmbeddedFiles).Relationship);
        Assert.Single(Assert.IsType<PdfArray>(document.Resolve(document.Catalog["OutputIntents"])));
        Assert.Empty(PdfAChecker.Check(document));
        Assert.Empty(PdfUaChecker.Check(document));
    }

    /// <summary>
    ///     Proves that the Document subsystem checks the levels of PDF/A-1, PDF/A-2, PDF/A-3, and PDF/A-4 end to end: a
    ///     document written as PDF/A-3 is saved, given the claim of each level (for PDF/A-4 also the PDF 2.0 header, the
    ///     revision, and no information dictionary), saved again, and reopened, and is checked against the claimed level
    ///     and against the level named explicitly, in memory and after the save, while a claim of a part this version
    ///     does not check is reported and never passes.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_PdfAChecker_LevelsOfParts_ClaimedAndExplicitChecked()
    {
        // Arrange: the levels with the part, letter, and whether the document is tagged
        var levels = new (int Part, string Letter, PdfAConformance Level, bool Tagged)[]
        {
            (1, "A", PdfAConformance.A1a, true),
            (1, "B", PdfAConformance.A1b, false),
            (2, "A", PdfAConformance.A2a, true),
            (2, "B", PdfAConformance.A2b, false),
            (2, "U", PdfAConformance.A2u, false),
            (3, "A", PdfAConformance.A3a, true),
            (3, "B", PdfAConformance.A3b, false),
            (3, "U", PdfAConformance.A3u, false),
        };

        foreach (var (part, letter, level, tagged) in levels)
        {
            // Act: write the claim, save, and reopen
            using var claimed = PdfATestDocuments.Claiming(part, letter, tagged: tagged);
            using var reopened = PdfDocument.Open(claimed.ToArray());

            // Assert: clean as claimed and as the level, before and after the save; the claim is read back
            Assert.Empty(PdfAChecker.Check(claimed));
            Assert.Empty(PdfAChecker.Check(reopened));
            Assert.Empty(PdfAChecker.Check(reopened, level));
            Assert.True(reopened.GetXmpInfo()!.PdfA!.TryGetConformance(out var read));
            Assert.Equal(level, read);
        }

        // Arrange and assert: the same for the levels of PDF/A-4, where level F needs an embedded file
        var part4 = new (string? Letter, PdfAConformance Level)[] { (null, PdfAConformance.A4), ("E", PdfAConformance.A4e), ("F", PdfAConformance.A4f) };
        foreach (var (letter, level) in part4)
        {
            Action<PdfDocument>? attach = letter == "F"
                ? built => built.EmbeddedFileBuilder.Add("notes.txt", "notes"u8.ToArray(), new PdfEmbeddedFileOptions { MediaType = "text/plain", Relationship = PdfAssociatedFileRelationship.Data })
                : null;
            using var claimed = PdfATestDocuments.ClaimingPart4(letter, attach);
            using var reopened = PdfDocument.Open(claimed.ToArray());

            Assert.Empty(PdfAChecker.Check(claimed));
            Assert.Empty(PdfAChecker.Check(reopened));
            Assert.Empty(PdfAChecker.Check(reopened, level));
            Assert.True(reopened.GetXmpInfo()!.PdfA!.TryGetConformance(out var read));
            Assert.Equal(level, read);
        }

        // Assert: a claim of a part that is not checked is reported, not passed
        using var unknown = PdfATestDocuments.Claiming(9, "B");
        Assert.Equal(PdfAIssueKind.UnsupportedConformance, Assert.Single(PdfAChecker.Check(unknown)).Kind);
    }

    /// <summary>
    ///     Proves that the Document subsystem writes review annotations end to end: a highlight over the letters of a
    ///     word extracted from the page marks the same word when it is read back, a note with a reply and a review state
    ///     resolves through the reader, and annotations added to the saved file by an incremental update keep the
    ///     original bytes and read back with the earlier ones.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_ReviewAnnotations_HighlightNoteAndStates_ReadBackAndAppendedIncrementally()
    {
        // Arrange: a page with a line of text, and a highlight over its first word, from the extracted letters
        using var built = PdfDocument.Create();
        var page = built.AddPage(PdfPageSize.A4);
        page.BeginContent().BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Reviewed text here").EndText().Finish();
        var text = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var word = text.Letters.Take("Reviewed".Length).Select(letter => letter.Quad).ToList();
        var highlight = page.AddHighlightAnnotation(word, "Check this word", new PdfMarkupAnnotationOptions { Author = "Reviewer", IncludePopup = true });
        var note = page.AddTextAnnotation(new PdfRectangle(72, 720, 92, 740), "Which word?", new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { Author = "Reviewer", InReplyTo = highlight } });
        var original = built.ToArray();

        // Act: reopen, accept the highlight in an incremental update, and read both revisions
        using var opened = PdfDocument.Open(original);
        var target = opened.Pages[0].GetAnnotations()[0];
        opened.Pages[0].AddTextAnnotation(
            target.Rectangle,
            null,
            new PdfTextAnnotationOptions { State = "Accepted", Markup = new PdfMarkupAnnotationOptions { Author = "Author", InReplyTo = target } });
        var updated = opened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var reopened = PdfDocument.Open(updated);
        var annotations = reopened.Pages[0].GetAnnotations();
        var reread = Assert.IsType<PdfTextMarkupAnnotation>(annotations[0]);

        // Assert: the marked word, the popup, the thread, the review state, and the original bytes
        Assert.Equal("Reviewed", reread.GetMarkedText(PdfTextExtractor.Extract(reopened.Pages[0], null, TestContext.Current.CancellationToken)));
        Assert.Equal("Reviewed", highlight.GetMarkedText(text));
        Assert.Equal("Check this word", reread.Contents);
        Assert.IsType<PdfPopupAnnotation>(reread.Popup);
        Assert.Equal(["Which word?", null], reread.Replies.Select(reply => reply.Contents));
        Assert.Equal("Accepted", reread.GetReviewState().ReviewState);
        Assert.Equal("Author", reread.GetReviewState().ReviewAuthor);
        Assert.Equal(note.Contents, annotations.OfType<PdfTextAnnotation>().First(item => item.State is null).Contents);
        Assert.Equal(2, reopened.Revisions.Count);
        Assert.True(updated.AsSpan().StartsWith(original));
    }

    /// <summary>
    ///     Proves that the linearization works with the file reader, the revisions, and saving: a linearized file reads as
    ///     valid with two revisions, an incremental update of it is reported as a later revision and makes it not valid,
    ///     and a full save of it is not linearized.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_Linearization_LinearizedFileAndIncrementalUpdate_ValidThenInvalid()
    {
        // Arrange: a linearized file, opened, and the same document edited and saved incrementally and in full
        var bytes = new LinearizedTestFile().ToBytes();
        using var document = PdfDocument.Open(bytes);
        var original = document.Linearization;
        document.Info.Title = "Edited";

        // Act
        var incremental = document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        var full = document.ToArray();
        using var updated = PdfDocument.Open(incremental);
        using var rewritten = PdfDocument.Open(full);

        // Assert: the original file is a valid fast web view of its two revisions and three pages
        Assert.NotNull(original);
        Assert.True(original.IsValid);
        Assert.Equal(2, document.Revisions.Count);
        Assert.Equal(document.PageCount, original.PageCount);

        // Assert: the incremental update is a third revision and the linearization no longer holds
        Assert.Equal(3, updated.Revisions.Count);
        Assert.NotNull(updated.Linearization);
        Assert.True(updated.Linearization.HasLaterRevisions);
        Assert.False(updated.Linearization.IsValid);
        Assert.Equal("Edited", updated.Info.Title);

        // Assert: the full save is not linearized
        Assert.Null(rewritten.Linearization);
        Assert.Equal("Edited", rewritten.Info.Title);
    }

    /// <summary>
    ///     Proves that the JavaScript inventory works with the catalog, the name tree, the page tree, the annotations, the
    ///     interactive form, and saving: a document that has a script at every location lists them all with their
    ///     triggers, pages, and field names, and a full save of it gives the same inventory.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_JavaScriptInventory_AllLocations_ListedWithTriggers()
    {
        // Arrange: a script in the name tree, open action, catalog action, page action, link, widget, and loose field
        using var document = new JavaScriptTestFile()
            .Catalog("/Names << /JavaScript 10 0 R >> /OpenAction 13 0 R /AA << /WC 14 0 R >> /AcroForm << /Fields [20 0 R 21 0 R] >>")
            .Page("/AA << /O 15 0 R >> /Annots [22 0 R 20 0 R]")
            .Object(10, "<< /Names [(start) 30 0 R] >>")
            .Object(13, JavaScriptTestFile.Script("open();"))
            .Object(14, JavaScriptTestFile.Script("closing();"))
            .Object(15, JavaScriptTestFile.Script("pageOpened();"))
            .Object(16, JavaScriptTestFile.Script("linked();"))
            .Object(17, JavaScriptTestFile.Script("keyed();"))
            .Object(18, JavaScriptTestFile.Script("calculated();"))
            .Object(20, JavaScriptTestFile.TextField("total", "/AA << /K 17 0 R >>"))
            .Object(21, JavaScriptTestFile.TextField("loose", "/AA << /C 18 0 R >>"))
            .Object(22, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A 16 0 R >>")
            .Object(30, JavaScriptTestFile.Script("named();"))
            .Open();

        // Act: read the inventory, then again from a full save of the document
        var scripts = PdfJavaScriptInventory.Read(document, null, TestContext.Current.CancellationToken);
        using var saved = PdfDocument.Open(document.ToArray());
        var savedScripts = PdfJavaScriptInventory.Read(saved, null, TestContext.Current.CancellationToken);

        // Assert: every location is found, each script once
        Assert.Equal(Enum.GetValues<PdfJavaScriptLocation>().Order(), scripts.Select(script => script.Location).Distinct().Order());
        Assert.Equal(7, scripts.Count);
        Assert.Equal(["named();", "open();", "closing();", "pageOpened();", "linked();", "keyed();", "calculated();"], scripts.Select(script => script.Source));
        Assert.Equal("total", scripts.Single(script => script.Location == PdfJavaScriptLocation.AnnotationAdditionalAction).FieldName);
        Assert.Equal("loose", scripts.Single(script => script.Location == PdfJavaScriptLocation.FormFieldAdditionalAction).FieldName);
        Assert.False(scripts.IsTruncated);
        Assert.Empty(scripts.Issues);

        // Assert: the saved copy reports the same scripts
        Assert.Equal(
            scripts.Select(script => (script.Location, script.Trigger, script.Name, script.PageIndex, script.FieldName, script.Source)),
            savedScripts.Select(script => (script.Location, script.Trigger, script.Name, script.PageIndex, script.FieldName, script.Source)));
    }

    /// <summary>
    ///     Proves that the font inventory works with the page tree, the resources of pages and forms, and saving: a document
    ///     that mixes a standard font and an embedded font reports which fonts are not embedded and the pages that use
    ///     them, and a saved copy gives the same inventory.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_FontInventory_MixedFonts_ReportsMissingEmbeddingWithPages()
    {
        // Arrange: page 0 uses Helvetica; page 1 uses an embedded subset through a form and Helvetica; page 2 uses the subset
        using var document = new FontInventoryTestFile()
            .Page("/Resources << /Font << /F1 10 0 R >> >>")
            .Page("/Resources << /Font << /F1 10 0 R >> /XObject << /Fm0 40 0 R >> >>")
            .Page("/Resources << /Font << /F2 11 0 R >> >>")
            .Object(10, FontInventoryTestFile.Font("Type1", "Helvetica"))
            .Object(11, FontInventoryTestFile.Font("TrueType", "ABCDEF+OpenSans", "/FontDescriptor 20 0 R"))
            .Object(20, FontInventoryTestFile.Descriptor("ABCDEF+OpenSans", "/FontFile2 30 0 R"))
            .Stream(30, string.Empty, "font program")
            .Stream(40, "/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Resources << /Font << /F2 11 0 R >> >>")
            .Open();

        // Act: read the inventory, then again from a full save of the document
        var fonts = PdfFontInventory.Read(document, null, TestContext.Current.CancellationToken);
        using var saved = PdfDocument.Open(document.ToArray());
        var savedFonts = PdfFontInventory.Read(saved, null, TestContext.Current.CancellationToken);

        // Assert: the standard font is the one that is not embedded, with the pages that use it
        Assert.False(fonts.AllEmbedded);
        var missing = Assert.Single(fonts, font => !font.IsEmbedded);
        Assert.Equal("Helvetica", missing.Name);
        Assert.Equal([0, 1], missing.PageIndexes);
        Assert.Equal([1, 2], fonts.Single(font => font.IsEmbedded).PageIndexes);

        // Assert: the saved copy reports the same fonts
        Assert.Equal(
            fonts.Select(font => (font.Name, font.Kind, font.IsEmbedded, font.IsSubset, font.IsStandard14, Pages: string.Join(',', font.PageIndexes))),
            savedFonts.Select(font => (font.Name, font.Kind, font.IsEmbedded, font.IsSubset, font.IsStandard14, Pages: string.Join(',', font.PageIndexes))));
    }

    /// <summary>
    ///     Proves that the viewer settings work with the catalog, the incremental and full save, the outline, and the
    ///     change tracking: an opened file with an indirect preferences dictionary and an outline is edited, a full save
    ///     and an incremental update both read the edits back, the original revision is untouched, and the page mode of a
    ///     file with an outline reads as the bookmarks being shown.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_ViewerPreferences_WrittenAndSaved_ReadBackFullAndIncremental()
    {
        // Arrange: a file with an indirect preferences dictionary, an outline, and a page mode, as another producer wrote it
        var original = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Outlines 5 0 R /PageMode /UseOutlines /ViewerPreferences 6 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Object(5, "<< /Type /Outlines /First 7 0 R /Last 7 0 R /Count 1 >>")
            .Object(6, "<< /DisplayDocTitle false /Direction /L2R >>")
            .Object(7, "<< /Title (Chapter) /Parent 5 0 R /Dest [3 0 R /Fit] >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(original);
        Assert.Equal(PdfPageMode.UseOutlines, document.PageMode);
        Assert.Single(document.Outline);

        // Act: edit the dictionary and the layout, then save in full and as an update
        document.ViewerPreferences.DisplayDocTitle = true;
        document.ViewerPreferences.Direction = null;
        document.ViewerPreferences.PrintScaling = PdfPrintScaling.None;
        document.PageLayout = PdfPageLayout.TwoColumnRight;
        var updatedBytes = document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var full = PdfDocument.Open(document.ToArray());
        using var updated = PdfDocument.Open(updatedBytes);

        // Assert: the update keeps the original bytes and adds a revision
        Assert.True(updatedBytes.AsSpan(0, original.Length).SequenceEqual(original));
        Assert.Equal(2, updated.Revisions.Count);

        // Assert: both saved files read the same edited settings, and the outline and page mode are untouched
        foreach (var saved in new[] { full, updated })
        {
            Assert.True(saved.ViewerPreferences.DisplayDocTitle);
            Assert.Null(saved.ViewerPreferences.Direction);
            Assert.Equal(PdfPrintScaling.None, saved.ViewerPreferences.PrintScaling);
            Assert.Equal(PdfPageLayout.TwoColumnRight, saved.PageLayout);
            Assert.Equal(PdfPageMode.UseOutlines, saved.PageMode);
            Assert.Equal("Chapter", saved.Outline[0].Title);
            Assert.Empty(saved.ViewerPreferences.Issues);
        }

        // Assert: the first revision still reads the original values
        using var first = PdfDocument.Open(original);
        Assert.False(first.ViewerPreferences.DisplayDocTitle);
        Assert.Equal(PdfPageLayout.SinglePage, first.PageLayout);
    }

    /// <summary>
    ///     Proves that custom XMP properties work with the rest of the subsystem: a property set on a created document
    ///     is saved and read back, an opened document edits it by an incremental update that keeps the first revision
    ///     readable as it was, and a removal is persisted.
    /// </summary>
    [Fact]
    public void DocumentSubsystem_CustomProperties_SetSaveIncrementalRemove_Persisted()
    {
        // Arrange: a created document with two properties and an Info entry
        const string Namespace = "https://example.com/ns/report/1.0/";
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4);
        built.Info.SetCustomEntry("SourceId", "A-42");
        built.SetXmpProperty(Namespace, "rep", "Digest", "one");
        built.SetXmpProperty(Namespace, "rep", "Anchor", "top");
        var original = built.ToArray();

        // Act: change one and remove the other in an opened copy, saved incrementally, then remove both in another update
        using var opened = PdfDocument.Open(original);
        opened.SetXmpProperty(Namespace, "rep", "Digest", "two");
        opened.SetXmpProperty(Namespace, "rep", "Anchor", null);
        var firstUpdate = opened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var afterFirst = PdfDocument.Open(firstUpdate);
        afterFirst.SetXmpProperty(Namespace, "rep", "Digest", null);
        var secondUpdate = afterFirst.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });

        // Assert: each update keeps the bytes before it and adds a revision
        Assert.True(firstUpdate.AsSpan().StartsWith(original));
        Assert.True(secondUpdate.AsSpan().StartsWith(firstUpdate));
        using var first = PdfDocument.Open(original);
        using var second = PdfDocument.Open(firstUpdate);
        using var afterSecond = PdfDocument.Open(secondUpdate);
        Assert.Equal([1, 2, 3], [first.Revisions.Count, second.Revisions.Count, afterSecond.Revisions.Count]);

        // Assert: every state reads its own values; the Info entry is untouched
        Assert.Equal(["one", "top"], first.GetXmpProperties(Namespace).Values);
        Assert.Equal(["two"], second.GetXmpProperties(Namespace).Values);
        Assert.Empty(afterSecond.GetXmpProperties(Namespace));
        Assert.Equal("A-42", afterSecond.Info.FindText("SourceId"));
    }
}
