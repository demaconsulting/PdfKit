using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfDocument unit: <see cref="PdfDocument"/> and <see cref="PdfRevision"/>.
/// </summary>
/// <remarks>
///     The document is the public facade over the object store and the page tree, so it is tested over real file
///     bytes from the independent <see cref="PdfTestFileBuilder"/> and the fixtures; nothing is mocked.
/// </remarks>
public class PdfDocumentTests
{
    /// <summary>
    ///     Proves that opening from a stream reads from the current position and leaves the stream open.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_Stream_ReadsFromPositionAndLeavesStreamOpen()
    {
        // Arrange: a stream holding a prefix the caller has already consumed, then the file
        var file = SimpleFile();
        var stream = new MemoryStream();
        stream.Write(Encoding.ASCII.GetBytes("consumed by the caller"));
        var start = stream.Position;
        stream.Write(file);
        stream.Position = start;

        // Act: open the document
        using var document = PdfDocument.Open(stream);

        // Assert: the document is read, and the stream is still usable by its owner
        Assert.Equal(1, document.PageCount);
        Assert.True(stream.CanRead);
        Assert.Equal(stream.Length, stream.Position);
        stream.Position = 0;
        Assert.Equal((byte)'c', stream.ReadByte());
    }

    /// <summary>
    ///     Proves that opening from a file reads it and releases it before returning.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_FilePath_ReadsFileAndReleasesIt()
    {
        // Arrange: the file on disk
        var path = Path.Combine(Path.GetTempPath(), $"pdfkit-{Guid.NewGuid():N}.pdf");
        File.WriteAllBytes(path, SimpleFile());
        try
        {
            // Act: open the document, then delete the file while the document is in use
            using var document = PdfDocument.Open(path);
            File.Delete(path);

            // Assert: the document is still readable
            Assert.Equal(1, document.PageCount);
            Assert.False(File.Exists(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    ///     Proves that a byte array and read-only memory are opened without copying, and that several documents
    ///     can share one buffer.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_ArrayAndMemory_ShareTheBuffer()
    {
        // Arrange: one buffer
        var data = SimpleFile();

        // Act: open it twice, as an array and as memory
        using var first = PdfDocument.Open(data);
        using var second = PdfDocument.Open(new ReadOnlyMemory<byte>(data));

        // Assert: both documents read the same objects independently
        Assert.Equal(1, first.PageCount);
        Assert.Equal(1, second.PageCount);
        Assert.NotSame(first.Catalog, second.Catalog);
    }

    /// <summary>
    ///     Proves that invalid arguments are rejected as caller errors.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_InvalidArguments_ThrowArgumentExceptions()
    {
        // Arrange: a stream that can no longer be read
        var closed = new MemoryStream(SimpleFile());
        closed.Dispose();

        // Act / Assert: each invalid argument is refused
        Assert.Throws<ArgumentNullException>(() => PdfDocument.Open((Stream)null!));
        Assert.Throws<ArgumentNullException>(() => PdfDocument.Open((string)null!));
        Assert.Throws<ArgumentNullException>(() => PdfDocument.Open((byte[])null!));
        Assert.Throws<ArgumentException>(() => PdfDocument.Open(string.Empty));
        Assert.Throws<ArgumentException>(() => PdfDocument.Open(closed));
    }

    /// <summary>
    ///     Proves that a missing file is reported as an input/output error.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_MissingFile_ThrowsFileNotFoundException()
    {
        // Arrange: a path that does not exist
        var path = Path.Combine(Path.GetTempPath(), $"pdfkit-missing-{Guid.NewGuid():N}.pdf");

        // Act / Assert: the file system error propagates
        Assert.Throws<FileNotFoundException>(() => PdfDocument.Open(path));
    }

    /// <summary>
    ///     Proves that the header version is read and that a later catalog version takes precedence.
    /// </summary>
    /// <param name="header">The header version.</param>
    /// <param name="catalogVersion">The catalog's <c>/Version</c>, or an empty string for none.</param>
    /// <param name="expected">The expected effective version.</param>
    [Theory]
    [InlineData("1.4", "", "1.4")]
    [InlineData("1.4", "/1.7", "1.7")]
    [InlineData("2.0", "/1.7", "2.0")]
    [InlineData("1.5", "/Bogus", "1.5")]
    public void PdfDocument_Version_HeaderAndCatalog_ReportsLaterVersion(string header, string catalogVersion, string expected)
    {
        // Arrange: a file with the header and catalog versions
        var version = catalogVersion.Length > 0 ? $" /Version {catalogVersion}" : string.Empty;
        var data = new PdfTestFileBuilder($"%PDF-{header}\n")
            .Object(1, $"<< /Type /Catalog /Pages 2 0 R{version} >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .ClassicXref("/Root 1 0 R")
            .Build();

        // Act: open the document
        using var document = PdfDocument.Open(data);

        // Assert: the header version and the effective version
        Assert.Equal(Version.Parse(header), document.HeaderVersion);
        Assert.Equal(Version.Parse(expected), document.Version);
    }

    /// <summary>
    ///     Proves that a catalog <c>/Version</c> referring to a damaged object is ignored instead of failing the
    ///     open, because the entry is optional and advisory.
    /// </summary>
    [Fact]
    public void PdfDocument_Version_DamagedCatalogVersion_UsesHeaderVersion()
    {
        // Arrange: the catalog's /Version refers to object 3, an unterminated dictionary
        var data = new PdfTestFileBuilder("%PDF-1.6\n")
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Version 3 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .Object(3, "<< /Key [1 2")
            .ClassicXref("/Root 1 0 R")
            .Build();

        // Act: open the document
        using var document = PdfDocument.Open(data);

        // Assert: the document opens with the header version, and the damaged object is still reported on access
        Assert.Equal(new Version(1, 6), document.Version);
        Assert.Equal(0, document.PageCount);
        Assert.Throws<PdfFormatException>(() => document.GetObject(new PdfObjectId(3, 0)));
    }

    /// <summary>
    ///     Proves that bytes before the header are tolerated.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_JunkBeforeHeader_OpensDocument()
    {
        // Arrange: a file preceded by junk, with offsets written relative to the header
        var file = SimpleFile();
        var data = Encoding.ASCII.GetBytes("junk from a mail gateway\r\n").Concat(file).ToArray();

        // Act: open the document
        using var document = PdfDocument.Open(data);

        // Assert: the header version and the page
        Assert.Equal(new Version(1, 7), document.HeaderVersion);
        Assert.Equal(1, document.PageCount);
    }

    /// <summary>
    ///     Proves that data without a valid header is not accepted as a PDF document.
    /// </summary>
    /// <param name="text">The data as text.</param>
    [Theory]
    [InlineData("")]
    [InlineData("GIF89a not a PDF file")]
    [InlineData("%PDF-x.y\n1 0 obj << /Type /Catalog >> endobj\n")]
    [InlineData("%PDF-1\n1 0 obj << /Type /Catalog >> endobj\n")]
    public void PdfDocument_Open_MissingOrInvalidHeader_ThrowsPdfFormatException(string text)
    {
        // Arrange: the data
        var data = Encoding.ASCII.GetBytes(text);

        // Act / Assert: the data is refused
        Assert.Throws<PdfFormatException>(() => PdfDocument.Open(data));
    }

    /// <summary>
    ///     Proves that the trailer and the catalog are exposed.
    /// </summary>
    [Fact]
    public void PdfDocument_TrailerAndCatalog_Read_ReturnDictionaries()
    {
        // Arrange: the classic fixture
        using var document = PdfDocument.Open(FixtureLoader.Load("classic-xref-single-page.pdf"));

        // Act: read the trailer and catalog
        var trailer = document.Trailer;
        var catalog = document.Catalog;

        // Assert: the trailer names the catalog
        Assert.Equal(new PdfReference(1, 0), trailer[PdfName.Root]);
        Assert.Same(catalog, document.GetObject(new PdfObjectId(1, 0)));
        Assert.Equal(PdfName.Catalog, catalog[PdfName.Type]);
    }

    /// <summary>
    ///     Proves that each cross-reference section becomes a revision with its offsets, kind, and trailer.
    /// </summary>
    [Fact]
    public void PdfDocument_Revisions_IncrementalUpdates_DescribesEachRevision()
    {
        // Arrange: a classic original, a cross-reference stream update, and a hybrid update
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .ClassicXref("/Root 1 0 R")
            .Object(3, "(first update)")
            .StreamXref(4, "/Root 1 0 R")
            .ObjectStream(6, (5, "(second update)"));
        var hybridStreamOffset = builder.Position;
        builder.HybridXref(7, "/Root 1 0 R");
        var data = builder.Build();

        // Act: open the document
        using var document = PdfDocument.Open(data);
        var revisions = document.Revisions;

        // Assert: three revisions, oldest first, with the builder's offsets
        Assert.Equal(3, revisions.Count);
        for (var index = 0; index < 3; index++)
        {
            Assert.Equal(index, revisions[index].Index);
            Assert.Equal(builder.CrossReferenceOffsets[index], revisions[index].CrossReferenceOffset);
            Assert.Equal(builder.RevisionEndOffsets[index], revisions[index].EndOffset);
        }

        Assert.Equal([false, true, false], revisions.Select(revision => revision.IsCrossReferenceStream));
        Assert.Null(revisions[0].HybridStreamOffset);
        Assert.Equal(hybridStreamOffset, revisions[2].HybridStreamOffset);
        Assert.Equal(data.Length, revisions[2].EndOffset);
        Assert.Equal(revisions[1].CrossReferenceOffset, Assert.IsType<PdfInteger>(revisions[2].Trailer[PdfName.Prev]).Value);
        Assert.Equal("second update", Assert.IsType<PdfString>(document.GetObject(new PdfObjectId(5, 0))).ToText());
        Assert.Contains("ends at", revisions[0].ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a repaired document reports the repair and has no revisions.
    /// </summary>
    [Fact]
    public void PdfDocument_Revisions_RepairedDocument_IsEmpty()
    {
        // Arrange: the fixture without any cross-reference data
        using var document = PdfDocument.Open(FixtureLoader.Load("malformed-startxref.pdf"));

        // Act: read the revisions
        var revisions = document.Revisions;

        // Assert: repaired, without revisions
        Assert.True(document.IsRepaired);
        Assert.Empty(revisions);
    }

    /// <summary>
    ///     Proves that objects are loaded and references resolved, with typed resolution.
    /// </summary>
    [Fact]
    public void PdfDocument_GetObjectAndResolve_References_ReturnObjects()
    {
        // Arrange: a document whose object 3 refers to object 4 through object 5
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Extra 3 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .Object(3, "5 0 R")
            .Object(4, "<< /Final true >>")
            .Object(5, "4 0 R")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(data);

        // Act: load and resolve through the chain
        var direct = document.GetObject(new PdfObjectId(3, 0));
        var resolved = document.Resolve(document.Catalog["Extra"]);
        var typed = document.Resolve<PdfDictionary>(document.Catalog["Extra"]);
        var wrongType = document.Resolve<PdfArray>(document.Catalog["Extra"]);

        // Assert: the stored reference, the end of the chain, and the typed results
        Assert.Equal(new PdfReference(5, 0), direct);
        Assert.Same(document.GetObject(new PdfObjectId(4, 0)), resolved);
        Assert.Same(resolved, typed);
        Assert.Null(wrongType);
        Assert.Same(PdfNull.Instance, document.Resolve(null));
    }

    /// <summary>
    ///     Proves that a reference cycle is reported instead of looping.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact(Timeout = 10_000)]
    public async Task PdfDocument_Resolve_ReferenceCycle_ThrowsPdfFormatException()
    {
        // Arrange: objects 3 and 4 refer to each other
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .Object(3, "4 0 R")
            .Object(4, "3 0 R")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(data);

        // Act / Assert: resolving the cycle is reported
        await Assert.ThrowsAsync<PdfFormatException>(
            () => Task.Run(() => document.Resolve(new PdfReference(3, 0)), TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that the page list and document information are built once and cached.
    /// </summary>
    [Fact]
    public void PdfDocument_PagesAndInfo_RepeatedAccess_ReturnSameInstances()
    {
        // Arrange: a document with an information dictionary
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Object(4, "<< /Title (Cached) >>")
            .ClassicXref("/Root 1 0 R /Info 4 0 R")
            .Build();
        using var document = PdfDocument.Open(data);

        // Act: read the pages and information twice
        var pages = document.Pages;
        var info = document.Info;

        // Assert: the same instances, with their content
        Assert.Same(pages, document.Pages);
        Assert.Same(info, document.Info);
        Assert.Equal(1, document.PageCount);
        Assert.Equal("Cached", info.Title);
    }

    /// <summary>
    ///     Proves that a document without an information dictionary reports empty information.
    /// </summary>
    [Fact]
    public void PdfDocument_Info_NoInfoDictionary_ReturnsEmptyInformation()
    {
        // Arrange: a document without /Info
        using var document = PdfDocument.Open(SimpleFile());

        // Act: read the information
        var info = document.Info;

        // Assert: nothing is reported
        Assert.Empty(info.Dictionary);
        Assert.Null(info.Title);
        Assert.Null(info.CreationDate);
    }

    /// <summary>
    ///     Proves that an encrypted document is reported as encrypted and opened only with a valid password.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_EncryptedDocument_ReportsEncryption()
    {
        // Arrange: an AES-256 fixture with a user password, and an unencrypted file
        var data = FixtureLoader.Load("encrypted-aes256-r6-user-password.pdf");

        // Act: open with the password, and without
        using var encrypted = PdfDocument.Open(data, "user-secret");
        using var plain = PdfDocument.Open(SimpleFile());

        // Assert: the encryption flag, and the refusal of a missing password
        Assert.True(encrypted.IsEncrypted);
        Assert.False(plain.IsEncrypted);
        Assert.Throws<PdfPasswordException>(() => PdfDocument.Open(data));
    }

    /// <summary>
    ///     Proves that every member refuses use after disposal, and that disposing twice is harmless.
    /// </summary>
    [Fact]
    public void PdfDocument_Dispose_Members_ThrowObjectDisposedException()
    {
        // Arrange: an open document, disposed twice
        var document = PdfDocument.Open(SimpleFile());
        document.Dispose();
        document.Dispose();

        // Act / Assert: every member refuses
        Assert.Throws<ObjectDisposedException>(() => document.HeaderVersion);
        Assert.Throws<ObjectDisposedException>(() => document.Version);
        Assert.Throws<ObjectDisposedException>(() => document.Trailer);
        Assert.Throws<ObjectDisposedException>(() => document.Catalog);
        Assert.Throws<ObjectDisposedException>(() => document.Info);
        Assert.Throws<ObjectDisposedException>(() => document.Pages);
        Assert.Throws<ObjectDisposedException>(() => document.PageCount);
        Assert.Throws<ObjectDisposedException>(() => document.Revisions);
        Assert.Throws<ObjectDisposedException>(() => document.IsEncrypted);
        Assert.Throws<ObjectDisposedException>(() => document.IsRepaired);
        Assert.Throws<ObjectDisposedException>(() => document.GetObject(new PdfObjectId(1, 0)));
        Assert.Throws<ObjectDisposedException>(() => document.Resolve(null));
        Assert.Throws<ObjectDisposedException>(() => document.Resolve<PdfDictionary>(null));
    }

    /// <summary>
    ///     Builds a well-formed single-page file.
    /// </summary>
    /// <returns>The file bytes.</returns>
    private static byte[] SimpleFile() =>
        new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
}
