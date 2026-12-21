using System.Globalization;
using System.Text;
using System.Xml.Linq;
using DemaConsulting.FileScope;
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
    ///     Proves the rule for optional document features: the read models of a form, page labels, and optional content
    ///     are never null and say whether the document has the feature (<c>IsPresent</c>), while the scalar results
    ///     (encryption and XMP metadata) stay null when absent.
    /// </summary>
    [Fact]
    public void PdfDocument_OptionalFeatures_Absent_NeverNullWithIsPresentFalse()
    {
        // Arrange: a created document has none of the features; the others have a form and page labels
        using var document = AnnotationTestFile.CreateDocument(2);
        using var withForm = FormTestFile.Open("<< /Fields [10 0 R] >>", ["<< /T (a) /FT /Tx /V (x) >>"]);
        using var withLabels = AnnotationTestFile.CreateDocument(2);
        withLabels.SetPageLabels([new PdfPageLabelRange(0, PdfPageLabelStyle.LowerRoman, null, 1)]);

        // Act: read the models
        var form = document.Form;
        var labels = document.PageLabels;
        var optionalContent = document.OptionalContent;

        // Assert: absent features are empty, present and never null; their issues are empty and their members work
        Assert.False(form.IsPresent);
        Assert.Empty(form.Fields);
        Assert.Empty(form.Issues);
        Assert.False(labels.IsPresent);
        Assert.Empty(labels);
        Assert.Equal("2", labels.GetLabel(1));
        Assert.False(optionalContent.IsPresent);
        Assert.Empty(optionalContent.Groups);
        Assert.True(optionalContent.IsVisible(new PdfDictionary()));
        Assert.True(withForm.Form.IsPresent);
        Assert.True(withLabels.PageLabels.IsPresent);
        Assert.Equal("ii", withLabels.PageLabels.GetLabel(1));

        // Assert: scalar results stay nullable
        Assert.Null(document.Encryption);
        Assert.Null(document.GetXmpInfo());
    }

    /// <summary>
    ///     Proves that the form member is not present (and not null) for a document without a form, is read on first
    ///     access, and throws once the document is disposed.
    /// </summary>
    [Fact]
    public void PdfDocument_Form_Lazy_NotPresentWithoutAcroForm()
    {
        // Arrange: a created document, which has no form, and a file with one
        using var document = AnnotationTestFile.CreateDocument(1);
        using var withForm = FormTestFile.Open("<< /Fields [10 0 R] >>", ["<< /T (a) /FT /Tx /V (x) >>"]);

        // Act: read the forms, then dispose the first document
        var none = document.Form;
        var form = withForm.Form;
        document.Dispose();

        // Assert: no form for the created document, the field for the file, and a throw after disposal
        Assert.NotNull(none);
        Assert.False(none.IsPresent);
        Assert.Empty(none.Fields);
        Assert.True(form.IsPresent);
        Assert.Equal("x", Assert.Single(form.Fields).Value);
        Assert.Throws<ObjectDisposedException>(() => document.Form);
    }

    /// <summary>
    ///     Proves that the embedded files member is never null, is empty for a document that embeds nothing, is read
    ///     on first access and cached, and throws once the document is disposed.
    /// </summary>
    [Fact]
    public void PdfDocument_EmbeddedFiles_Lazy_EmptyAndCached()
    {
        // Arrange: a created document, which embeds nothing, and a file with one attachment
        using var document = AnnotationTestFile.CreateDocument(1);
        using var withFile = EmbeddedFileTestFile.Open(
            "/AF [10 0 R]",
            [EmbeddedFileTestFile.Spec("(a.txt)", 20)],
            more: builder => EmbeddedFileTestFile.Stream(builder, 20, EmbeddedFileTestFile.Bytes("a")));

        // Act: read the lists twice, then dispose the first document
        var none = document.EmbeddedFiles;
        var files = withFile.EmbeddedFiles;
        var again = withFile.EmbeddedFiles;
        document.Dispose();

        // Assert: empty for the created document, the file for the other (cached), and a throw after disposal
        Assert.Empty(none);
        Assert.Equal("a.txt", Assert.Single(files).Name);
        Assert.Same(files, again);
        Assert.Throws<ObjectDisposedException>(() => document.EmbeddedFiles);
    }

    /// <summary>
    ///     Proves that the language member is the catalog's <c>/Lang</c> text, null when it is absent, empty, or not a
    ///     string, never throws for a damaged value, and throws once the document is disposed.
    /// </summary>
    [Fact]
    public void PdfDocument_Language_CatalogLang_TextOrNull()
    {
        // Arrange: documents with a language, a UTF-16 language, an empty one, a number, a missing reference, and none
        using var english = PageLabelTestFile.Open(1, "/Lang (en-US)");
        using var utf16 = PageLabelTestFile.Open(1, $"/Lang {EmbeddedFileTestFile.Utf16("de-\u00C4")}");
        using var empty = PageLabelTestFile.Open(1, "/Lang ()");
        using var number = PageLabelTestFile.Open(1, "/Lang 5");
        using var missing = PageLabelTestFile.Open(1, "/Lang 99 0 R");
        using var none = PageLabelTestFile.Open(1, string.Empty);
        var disposed = PageLabelTestFile.Open(1, "/Lang (en)");
        disposed.Dispose();

        // Act and assert: the text, or null
        Assert.Equal("en-US", english.Language);
        Assert.Equal("de-\u00C4", utf16.Language);
        Assert.Null(empty.Language);
        Assert.Null(number.Language);
        Assert.Null(missing.Language);
        Assert.Null(none.Language);
        Assert.Throws<ObjectDisposedException>(() => disposed.Language);
    }

    /// <summary>
    ///     Proves that the typed XMP member reads the same metadata stream as the XMP text member, returns a new object
    ///     on each call, and throws once the document is disposed.
    /// </summary>
    [Fact]
    public void PdfDocument_GetXmpInfo_Metadata_ReadsEachCallAndThrowsWhenDisposed()
    {
        // Arrange: a document whose metadata is an element-form packet
        using var document = XmpTestPackets.Open(XmpTestPackets.ElementForm);

        // Act: read twice, and read the text form
        var first = document.GetXmpInfo()!;
        var second = document.GetXmpInfo()!;
        var text = document.GetXmpMetadata();

        // Assert: equal content in separate objects, from the same stream
        Assert.NotSame(first, second);
        Assert.Equal(first.Title, second.Title);
        Assert.Contains("<dc:title>", text, StringComparison.Ordinal);
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => document.GetXmpInfo());
    }

    /// <summary>
    ///     Proves that metadata written with <see cref="PdfDocument.SetXmpMetadata(string)"/> is read by the typed view.
    /// </summary>
    [Fact]
    public void PdfDocument_GetXmpInfo_SetXmpMetadata_ReadBack()
    {
        // Arrange: a created document with PDF/A-1b metadata set
        using var document = AnnotationTestFile.CreateDocument(1);
        document.SetXmpMetadata(XmpTestPackets.Wrap(
            "<rdf:Description xmlns:pdfaid=\"http://www.aiim.org/pdfa/ns/id/\" pdfaid:part=\"1\" pdfaid:conformance=\"B\"/>"));

        // Act: read the typed view
        var info = document.GetXmpInfo()!;

        // Assert: the claim
        Assert.Equal("PDF/A-1b", info.PdfA!.ToString());
    }

    /// <summary>
    ///     Proves that opening from a stream reads from the current position and leaves the stream open.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_Stream_ReadsFromPositionAndLeavesStreamOpen()
    {
        // Arrange: a stream holding a prefix the caller has already consumed, then the file
        var file = SimpleFile();
        using var stream = new MemoryStream();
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
    ///     Proves that opting in to a shared buffer reads a visible <see cref="MemoryStream"/> buffer in place from the
    ///     current position, without copying, and leaves the stream open at its position.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_SharedBufferMemoryStream_SharesBytesFromPosition()
    {
        // Arrange: a growable memory stream (visible buffer) with a consumed prefix, then the file
        using var stream = new MemoryStream();
        stream.Write(Encoding.ASCII.GetBytes("consumed by the caller"));
        var start = stream.Position;
        stream.Write(MarkerFile());
        stream.Position = start;

        // Act: open with sharing, then change the marker string in the stream's buffer before it is first read
        using var document = PdfDocument.Open(stream, null, new PdfOpenOptions { ShareMemoryStreamBuffer = true });
        Assert.True(stream.TryGetBuffer(out var segment));
        var marker = segment.AsSpan().IndexOf("AAAA"u8);
        "BBBB"u8.CopyTo(segment.AsSpan()[marker..]);
        var value = Assert.IsType<PdfString>(document.Resolve(document.Catalog["Marker"]));

        // Assert: the document saw the change (it reads the stream's own buffer), and the stream is untouched
        Assert.Equal("BBBB", value.ToText());
        Assert.Equal(1, document.PageCount);
        Assert.True(stream.CanRead);
        Assert.Equal(start, stream.Position);
    }

    /// <summary>
    ///     Proves that with sharing requested, a stream whose buffer cannot be shared is copied, and that without it a
    ///     memory stream is always copied.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_SharedBufferNonMemoryStream_CopiesAndLeavesStreamOpen()
    {
        // Arrange: a memory stream over an array (buffer not visible), and a growable stream opened without sharing
        var hidden = MarkerFile();
        using var hiddenStream = new MemoryStream(hidden);
        using var copiedStream = new MemoryStream();
        copiedStream.Write(MarkerFile());
        copiedStream.Position = 0;
        using var wrapped = new BufferedStream(new MemoryStream(MarkerFile()));

        // Act: open each, then change the marker in the buffers they were read from
        using var first = PdfDocument.Open(hiddenStream, null, new PdfOpenOptions { ShareMemoryStreamBuffer = true });
        "BBBB"u8.CopyTo(hidden.AsSpan(hidden.AsSpan().IndexOf("AAAA"u8)));
        using var second = PdfDocument.Open(copiedStream, null, new PdfOpenOptions { ShareMemoryStreamBuffer = false });
        Assert.True(copiedStream.TryGetBuffer(out var segment));
        "BBBB"u8.CopyTo(segment.AsSpan()[segment.AsSpan().IndexOf("AAAA"u8)..]);
        using var third = PdfDocument.Open(wrapped, null, new PdfOpenOptions { ShareMemoryStreamBuffer = true });

        // Assert: the documents copied the original text, and the streams are still open
        Assert.Equal("AAAA", Assert.IsType<PdfString>(first.Resolve(first.Catalog["Marker"])).ToText());
        Assert.Equal("AAAA", Assert.IsType<PdfString>(second.Resolve(second.Catalog["Marker"])).ToText());
        Assert.Equal("AAAA", Assert.IsType<PdfString>(third.Resolve(third.Catalog["Marker"])).ToText());
        Assert.True(hiddenStream.CanRead);
        Assert.True(copiedStream.CanRead);
        Assert.True(wrapped.CanRead);
    }

    /// <summary>
    ///     Proves that opening from a file reads it and releases it before returning.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_FilePath_ReadsFileAndReleasesIt()
    {
        // Arrange: the file on disk
        using var workspace = ScratchDirectory.Create("pdfkit-test-");
        workspace.Scope.WriteFile("document.pdf", SimpleFile());
        var path = workspace.PathOf("document.pdf");

        // Act: open the document, then delete the file while the document is in use
        using var document = PdfDocument.Open(path);
        workspace.Scope.Delete("document.pdf");

        // Assert: the document is still readable
        Assert.Equal(1, document.PageCount);
        Assert.False(workspace.Scope.FileExists("document.pdf"));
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
        Assert.Throws<PdfFormatException>(() => PdfDocument.Open((byte[])null!));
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
        using var workspace = ScratchDirectory.Create("pdfkit-test-");
        var path = workspace.PathOf("missing.pdf");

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
    ///     Proves that data that is not a PDF document is refused, whatever it holds: with no header and no PDF
    ///     structure the refusal says that the data is not a PDF file.
    /// </summary>
    /// <param name="data">The data.</param>
    [Theory]
    [MemberData(nameof(NotAPdfData))]
    public void PdfDocument_Open_NotAPdf_ThrowsPdfFormatException(byte[] data)
    {
        // Act: open the data
        var exception = Assert.Throws<PdfFormatException>(() => PdfDocument.Open(data));

        // Assert: the data is refused as not being a PDF file
        Assert.Equal("The data has no %PDF- header; it is not a PDF file.", exception.Message);
    }

    /// <summary>
    ///     Proves that data with a header but no usable structure is refused.
    /// </summary>
    /// <param name="text">The data as text.</param>
    [Theory]
    [InlineData("%PDF-1.7")]
    [InlineData("%PDF-1.7\n%%EOF\n")]
    [InlineData("%PDF-x.y\n")]
    public void PdfDocument_Open_HeaderWithoutStructure_ThrowsPdfFormatException(string text)
    {
        // Arrange: the data
        var data = Encoding.ASCII.GetBytes(text);

        // Act / Assert: the data is refused
        Assert.Throws<PdfFormatException>(() => PdfDocument.Open(data));
    }

    /// <summary>
    ///     Proves that a file with no header is opened, with an issue, when it has a classic cross-reference table (the
    ///     shape of the pdf.js file <c>bug1606566.pdf</c>, which starts with a binary comment line).
    /// </summary>
    [Fact]
    public void PdfDocument_Open_NoHeader_OpensWithHeaderMissingIssue()
    {
        // Arrange: a one-page file whose first line is a comment of binary bytes and whose table is correct
        var data = new PdfTestFileBuilder("%\u00E2\u00E3\u00CF\u00D3\n")
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .ClassicXref("/Root 1 0 R")
            .Build();

        // Act: open the document
        using var document = PdfDocument.Open(data);

        // Assert: the page is read, the version is assumed, and the missing header is reported
        Assert.Equal(1, document.PageCount);
        Assert.False(document.IsRepaired);
        Assert.Equal(new Version(1, 4), document.HeaderVersion);
        var issue = Assert.Single(document.Issues);
        Assert.Equal(PdfIssueKind.FileStructureRepaired, issue.Kind);
        Assert.Equal(PdfErrorCodes.FormatHeaderMissing, issue.Code);
        Assert.Equal(PdfIssueSeverity.Warning, issue.Severity);
        Assert.Equal("1.4", issue.Context["assumedVersion"]);
    }

    /// <summary>
    ///     Proves that a file with neither a header nor cross-reference data is opened through the repair scan.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_NoHeaderAndNoXref_OpensThroughRepair()
    {
        // Arrange: objects and a trailer, with no header and no cross-reference table
        var data = new PdfTestFileBuilder(string.Empty)
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Raw("trailer\n<< /Root 1 0 R >>\n")
            .Build();

        // Act: open the document
        using var document = PdfDocument.Open(data);

        // Assert: the repaired document has its page and reports the missing header
        Assert.True(document.IsRepaired);
        Assert.Equal(1, document.PageCount);
        Assert.Contains(document.Issues, issue => issue.Code == PdfErrorCodes.FormatHeaderMissing);
    }

    /// <summary>
    ///     Proves that a header whose version is missing or malformed is tolerated with an issue that quotes the header
    ///     (the shape of the pdf.js file <c>issue9105_other.pdf</c>, which has <c>%PDF-1.</c>).
    /// </summary>
    /// <param name="header">The header line.</param>
    [Theory]
    [InlineData("%PDF-1.")]
    [InlineData("%PDF-1")]
    [InlineData("%PDF-x.y")]
    public void PdfDocument_Open_HeaderWithoutValidVersion_OpensWithInvalidVersionIssue(string header)
    {
        // Arrange: a one-page file without cross-reference data and with the malformed header
        var data = new PdfTestFileBuilder(header + "\n")
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Raw("trailer\n<< /Root 1 0 R >>\n")
            .Build();

        // Act: open the document
        using var document = PdfDocument.Open(data);

        // Assert: the page is read and the invalid version is reported with the header text
        Assert.Equal(1, document.PageCount);
        Assert.Equal(new Version(1, 4), document.HeaderVersion);
        var issue = Assert.Single(document.Issues);
        Assert.Equal(PdfIssueKind.FileStructureRepaired, issue.Kind);
        Assert.Equal(PdfErrorCodes.FormatHeaderVersionInvalid, issue.Code);
        Assert.Equal(header, issue.Context["header"]);
        Assert.Equal("1.4", issue.Context["assumedVersion"]);
    }

    /// <summary>
    ///     Proves that a file with no header is only accepted when its objects lead to a catalog with a page tree:
    ///     objects that are not a document, and a catalog without pages, are not a PDF file.
    /// </summary>
    /// <param name="text">The data as text.</param>
    [Theory]
    [InlineData("1 0 obj\n(just a string)\nendobj\ntrailer\n<< /Root 1 0 R >>\n")]
    [InlineData("1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n")]
    [InlineData("1 0 obj\n<< /Type /Font /BaseFont /Helvetica >>\nendobj\n")]
    public void PdfDocument_Open_NoHeaderWithoutCatalogAndPages_ThrowsNotAPdf(string text)
    {
        // Arrange: objects that do not make a document
        var data = Encoding.ASCII.GetBytes(text);

        // Act: open the data
        var exception = Assert.Throws<PdfFormatException>(() => PdfDocument.Open(data));

        // Assert: it is refused as not being a PDF file
        Assert.Contains("not a PDF file", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a document with a valid header has no header issue.
    /// </summary>
    [Fact]
    public void PdfDocument_Issues_ValidHeader_HasNoHeaderIssue()
    {
        // Arrange: a well-formed file
        using var document = PdfDocument.Open(SimpleFile());

        // Act: read the issues
        var issues = document.Issues;

        // Assert: no structure issue, and the header is as written
        Assert.DoesNotContain(issues, issue => issue.Kind == PdfIssueKind.FileStructureRepaired);
        Assert.Equal(new Version(1, 7), document.HeaderVersion);
    }

    /// <summary>
    ///     Proves that a trailer whose <c>/Root</c> is not the catalog (the shape of the pdf.js file
    ///     <c>issue9418.pdf</c>) opens with the catalog the scan finds, reads the page, and reports which object
    ///     replaced the declared root.
    /// </summary>
    [Fact]
    public void PdfDocument_Pages_BadRootFile_ReportsCatalogFallbackAndOnePage()
    {
        // Arrange: the root is an information-like dictionary and the catalog is object 2
        var data = LenientOpeningTestFiles.RootIsNotTheCatalog();

        // Act: open the document and read its issues
        using var document = PdfDocument.Open(data);
        var issues = document.Issues;

        // Assert: one page, the catalog of object 2, and one warning that names both roots
        Assert.Equal(1, document.PageCount);
        Assert.Equal(new PdfReference(2, 0), document.Trailer[PdfNames.Root]);
        Assert.Same(document.GetObject(new PdfObjectId(2, 0)), document.Catalog);
        Assert.DoesNotContain(issues, issue => issue.Code is PdfErrorCodes.PageAccessFailure or PdfErrorCodes.PagesNoneRecoverable);
        var issue = Assert.Single(issues, item => item.Code == PdfErrorCodes.FormatRootFallback);
        Assert.Equal(PdfIssueKind.FileStructureRepaired, issue.Kind);
        Assert.Equal(PdfIssueSeverity.Warning, issue.Severity);
        Assert.Equal(new PdfObjectId(2, 0), issue.ObjectId);
        Assert.Equal("catalog", issue.Context["fallback"]);
        Assert.Equal("1 0 R", issue.Context["declaredRoot"]);
    }

    /// <summary>
    ///     Proves that a file with only the top of a page tree reads its page through a catalog made for it, that the
    ///     catalog is part of the document so that a full save writes it, and that the saved file needs no fallback.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_OnlyThePageTreeTop_ReadsPageWithMadeCatalogAndSavesIt()
    {
        // Arrange: the root is an information-like dictionary and there is no catalog
        using var document = PdfDocument.Open(LenientOpeningTestFiles.OnlyThePageTreeTop());

        // Act: read the pages and issues, then save in full and open the result
        var pageCount = document.PageCount;
        var issues = document.Issues;
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the page is read, the made catalog is the document's catalog with its own object, and the issue names the page tree
        Assert.Equal(1, pageCount);
        var reference = Assert.IsType<PdfReference>(document.Trailer[PdfNames.Root]);
        Assert.Same(document.GetObject(reference.Id), document.Catalog);
        Assert.Equal(new PdfReference(3, 0), document.Catalog[PdfNames.Pages]);
        var issue = Assert.Single(issues, item => item.Code == PdfErrorCodes.FormatRootFallback);
        Assert.Equal("page-tree-root", issue.Context["fallback"]);
        Assert.Equal(new PdfObjectId(3, 0), issue.ObjectId);
        Assert.Equal(1, saved.PageCount);
        Assert.DoesNotContain(saved.Issues, item => item.Code == PdfErrorCodes.FormatRootFallback);
    }

    /// <summary>
    ///     Proves that a catalog without a page tree and nothing better to use keeps today's result: no pages, the
    ///     page access failure and the lost pages reported, no repair, and no fallback issue.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_RootWithoutPagesAndNoAlternative_KeepsPageAccessFailure()
    {
        // Arrange: a catalog without /Pages, and nothing else
        using var document = PdfDocument.Open(LenientOpeningTestFiles.CatalogWithoutPagesAndNoAlternative());

        // Act: read the issues
        var issues = document.Issues;

        // Assert: no pages, the two issues as before, and no fallback
        Assert.Equal(0, document.PageCount);
        Assert.False(document.IsRepaired);
        Assert.Contains(issues, issue => issue.Code == PdfErrorCodes.PageAccessFailure);
        Assert.Contains(issues, issue => issue.Code == PdfErrorCodes.PagesNoneRecoverable);
        Assert.DoesNotContain(issues, issue => issue.Code == PdfErrorCodes.FormatRootFallback);
    }

    /// <summary>
    ///     Proves that a trailer root that is a direct dictionary naming a page tree opens as it always did (the shape of
    ///     the pdf.js file <c>issue9105_other.pdf</c>, which also lacks the minor version of the header): the page is read, and
    ///     only the header is reported.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_DirectRootDictionary_ReadsPageAndReportsOnlyTheHeader()
    {
        // Arrange: the file
        using var document = PdfDocument.Open(LenientOpeningTestFiles.DirectRootDictionary());

        // Act: read the issues
        var issues = document.Issues;

        // Assert: one page, and one issue, about the header
        Assert.Equal(1, document.PageCount);
        Assert.Equal(PdfErrorCodes.FormatHeaderVersionInvalid, Assert.Single(issues).Code);
    }

    /// <summary>
    ///     Proves that a file with a wrong page count and an out-of-range generation number reads its page (the shape
    ///     of the pdf.js file <c>poppler-85140-0.pdf</c>), reports the clamps, and does not report the pages as lost.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_BadCountAndOverflowingGeneration_ReadsOnePage()
    {
        // Arrange: the file
        var data = LenientOpeningTestFiles.BadCountAndOverflowingGeneration();

        // Act: open the document and read its issues
        using var document = PdfDocument.Open(data);
        var issues = document.Issues;

        // Assert: one page, the declared count kept, a clamp issue for each object, and no lost-pages error
        Assert.Equal(1, document.PageCount);
        Assert.Equal(213804087, document.DeclaredPageCount);
        Assert.DoesNotContain(issues, issue => issue.Code == PdfErrorCodes.PagesNoneRecoverable);
        var clamps = issues.Where(issue => issue.Code == PdfErrorCodes.FormatGenerationClamped).ToList();
        Assert.Equal([new PdfObjectId(3, 0), new PdfObjectId(4, 0)], clamps.Select(issue => issue.ObjectId!.Value));
        Assert.All(clamps, issue => Assert.Equal(PdfIssueKind.FileStructureRepaired, issue.Kind));
        Assert.All(clamps, issue => Assert.Equal(PdfIssueSeverity.Warning, issue.Severity));
        Assert.Equal("18446744073709551616", clamps[0].Context["writtenGeneration"]);
        Assert.Equal("233245", clamps[1].Context["writtenGeneration"]);
    }

    /// <summary>
    ///     Proves that a clamp noted after <see cref="PdfDocument.Issues"/> was read refreshes the list the next time it
    ///     is read, for a file whose table is sound.
    /// </summary>
    [Fact]
    public void PdfDocument_Issues_LazyClamp_InvalidatesSnapshot()
    {
        // Arrange: the issues are read once, when only the page (object 3, generation 65536) has been loaded
        using var document = PdfDocument.Open(LenientOpeningTestFiles.ClampedGenerationInSoundTable());
        var first = document.Issues;

        // Act: load the object that the page tree does not reach, then read the issues again
        _ = document.GetObject(new PdfObjectId(4, 0));
        var second = document.Issues;

        // Assert: the page's clamp was there at first, and the second list has one more
        Assert.Equal([new PdfObjectId(3, 0)], first.Where(issue => issue.Code == PdfErrorCodes.FormatGenerationClamped).Select(issue => issue.ObjectId!.Value));
        Assert.Equal(
            [new PdfObjectId(3, 0), new PdfObjectId(4, 0)],
            second.Where(issue => issue.Code == PdfErrorCodes.FormatGenerationClamped).Select(issue => issue.ObjectId!.Value));
        Assert.Same(second, document.Issues);
    }

    /// <summary>
    ///     Gets the data that is not a PDF file: empty and tiny data, text, the start of a PNG file, and random bytes.
    /// </summary>
    public static TheoryData<byte[]> NotAPdfData
    {
        get
        {
            var random = new byte[4096];
            new Random(85).NextBytes(random);
            return new TheoryData<byte[]>
            {
                Array.Empty<byte>(),
                new byte[] { 0x25 },
                Encoding.ASCII.GetBytes("GIF89a not a PDF file"),
                Encoding.ASCII.GetBytes("This is a text file."),
                new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x02 },
                random,
            };
        }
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
        Assert.Equal(new PdfReference(1, 0), trailer[PdfNames.Root]);
        Assert.Same(catalog, document.GetObject(new PdfObjectId(1, 0)));
        Assert.Equal(PdfNames.Catalog, catalog[PdfNames.Type]);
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
        Assert.Equal(revisions[1].CrossReferenceOffset, Assert.IsType<PdfInteger>(revisions[2].Trailer[PdfNames.Prev]).Value);
        Assert.Equal("second update", Assert.IsType<PdfString>(document.GetObject(new PdfObjectId(5, 0))).ToText());
        Assert.Contains("ends at", revisions[0].ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that each revision lists the objects its section marks in use (compressed ones with generation 0,
    ///     hybrid stream entries included) and the object numbers it marks free.
    /// </summary>
    [Fact]
    public void PdfDocument_Revisions_IncrementalUpdates_ListDefinedAndFreedObjects()
    {
        // Arrange: a classic original with objects 1 to 3; a hybrid update with object 5 compressed in object
        // stream 6; then a hand-written classic update that rewrites object 2, frees object 3, and adds object 4
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .Object(3, "(to be freed)")
            .ClassicXref("/Root 1 0 R")
            .ObjectStream(6, (5, "(compressed)"))
            .HybridXref(7, "/Root 1 0 R");
        var object2Offset = builder.Position;
        builder.Raw("2 0 obj\n<< /Type /Pages /Kids [] /Count 0 /Changed true >>\nendobj\n");
        var object4Offset = builder.Position;
        builder.Raw("4 0 obj\n(added)\nendobj\n");
        var updateOffset = builder.Position;
        builder.Raw(
            $"xref\n0 1\n0000000003 65535 f\r\n2 3\n{object2Offset:D10} 00000 n\r\n0000000000 00001 f\r\n" +
            $"{object4Offset:D10} 00000 n\r\ntrailer\n<< /Size 8 /Root 1 0 R /Prev {builder.CrossReferenceOffsets[1]} >>\n" +
            $"startxref\n{updateOffset}\n%%EOF\n");

        // Act: open the document
        using var document = PdfDocument.Open(builder.Build());
        var revisions = document.Revisions;

        // Assert: the original lists its objects, the hybrid update its object stream and the compressed object
        // (generation 0) from the hybrid stream, and the last update its rewrite, addition, and freed number
        Assert.Equal(3, revisions.Count);
        Assert.Equal([new PdfObjectId(1, 0), new PdfObjectId(2, 0), new PdfObjectId(3, 0)], revisions[0].DefinedObjects);
        Assert.Empty(revisions[0].FreedObjectNumbers);
        Assert.Contains(new PdfObjectId(5, 0), revisions[1].DefinedObjects);
        Assert.Contains(new PdfObjectId(6, 0), revisions[1].DefinedObjects);
        Assert.Equal([new PdfObjectId(2, 0), new PdfObjectId(4, 0)], revisions[2].DefinedObjects);
        Assert.Equal([3], revisions[2].FreedObjectNumbers);
        Assert.All(revisions, revision => Assert.DoesNotContain(revision.DefinedObjects, id => id.Number == 0));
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
    ///     Proves that the encryption details are reported for an encrypted document, are null for a plain or
    ///     created document, and are refused after disposal.
    /// </summary>
    [Fact]
    public void PdfDocument_Encryption_EncryptedPlainAndDisposed_ReportsNullsOrThrows()
    {
        // Arrange: an AES-256 fixture opened with its owner password, a plain file, and a created document
        var data = FixtureLoader.Load("encrypted-aes256-r6-user-password.pdf");
        using var encrypted = PdfDocument.Open(data, "owner-secret");
        using var plain = PdfDocument.Open(SimpleFile());
        using var created = PdfDocument.Create();

        // Act: read the details of each
        var details = encrypted.Encryption;
        var plainDetails = plain.Encryption;
        var createdDetails = created.Encryption;
        encrypted.Dispose(); // disposing twice is harmless; the declaration's disposal covers a failure before this line

        // Assert: details for the encrypted document only, refused once disposed
        Assert.NotNull(details);
        Assert.Equal(PdfEncryptionAlgorithm.Aes256, details.Algorithm);
        Assert.Equal(PdfEncryptionCredential.OwnerPassword, details.Credential);
        Assert.Null(plainDetails);
        Assert.Null(createdDetails);
        Assert.Throws<ObjectDisposedException>(() => encrypted.Encryption);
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
        Assert.Throws<ObjectDisposedException>(() => document.AddObject(PdfNull.Instance));
        Assert.Throws<ObjectDisposedException>(() => document.SetObject(new PdfObjectId(1, 0), PdfNull.Instance));
        Assert.Throws<ObjectDisposedException>(() => document.ToArray());
        Assert.Throws<ObjectDisposedException>(() => document.Save(new MemoryStream()));
        Assert.Throws<ObjectDisposedException>(() => document.Version = new Version(1, 4));
    }

    /// <summary>
    ///     Proves that information obtained before the document was disposed refuses changes afterwards, even when
    ///     the information dictionary already is an object of the document, and leaves the dictionary unchanged.
    /// </summary>
    [Fact]
    public void PdfDocument_Info_SetAfterDispose_ThrowsObjectDisposedException()
    {
        // Arrange: a file whose trailer names an indirect information dictionary; read it, then dispose
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .Object(3, "<< /Title (Old) >>")
            .ClassicXref("/Root 1 0 R /Info 3 0 R")
            .Build();
        var document = PdfDocument.Open(data);
        var info = document.Info;
        document.Dispose();

        // Act: attempt to change the title
        var error = Record.Exception(() => info.Title = "New");

        // Assert: refused, with the entry and the property unchanged
        Assert.IsType<ObjectDisposedException>(error);
        Assert.Equal("Old", info.Title);
        Assert.Equal("Old", Assert.IsType<PdfString>(info.Dictionary[PdfNames.Title]).ToText());
    }

    /// <summary>
    ///     Proves that a created document has version 1.7, a catalog naming an empty page tree, no information, no
    ///     revisions, and is neither encrypted nor repaired.
    /// </summary>
    [Fact]
    public void PdfDocument_Create_NewDocument_HasCatalogAndEmptyPageTree()
    {
        // Act: create a document
        using var document = PdfDocument.Create();

        // Assert: the minimal structure
        Assert.Equal(new Version(1, 7), document.Version);
        Assert.Equal(new Version(1, 7), document.HeaderVersion);
        Assert.Equal(new PdfReference(1, 0), document.Trailer[PdfNames.Root]);
        Assert.Equal(PdfNames.Catalog, document.Catalog[PdfNames.Type]);
        Assert.Equal(new PdfReference(2, 0), document.Catalog[PdfNames.Pages]);
        var root = Assert.IsType<PdfDictionary>(document.GetObject(new PdfObjectId(2, 0)));
        Assert.Equal(new PdfInteger(0).Value, Assert.IsType<PdfInteger>(root[PdfNames.Count]).Value);
        Assert.Equal(0, document.PageCount);
        Assert.Empty(document.Revisions);
        Assert.False(document.IsEncrypted);
        Assert.False(document.IsRepaired);
        Assert.False(document.Trailer.ContainsKey(PdfNames.Info));
    }

    /// <summary>
    ///     Proves that a created document has a valid header (it is not a file with a missing or invalid header), so it
    ///     reports no header issue.
    /// </summary>
    [Fact]
    public void PdfDocument_Create_NewDocument_HasValidHeaderAndNoHeaderIssue()
    {
        // Act: create a document
        using var document = PdfDocument.Create();

        // Assert: the header is valid, the version is the created version, and no header issue is reported
        Assert.True(document.HasValidHeader);
        Assert.Equal(new Version(1, 7), document.HeaderVersion);
        Assert.DoesNotContain(
            document.Issues,
            issue => issue.Code is PdfErrorCodes.FormatHeaderMissing or PdfErrorCodes.FormatHeaderVersionInvalid);
    }

    /// <summary>
    ///     Proves that a created document saves to a file that opens with the same structure.
    /// </summary>
    [Fact]
    public void PdfDocument_Save_CreatedDocument_ReopensEmpty()
    {
        // Arrange: a created document
        using var document = PdfDocument.Create();

        // Act: save it and open the result
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert: an empty, well-formed document
        Assert.Equal(0, reopened.PageCount);
        Assert.False(reopened.IsRepaired);
        Assert.Single(reopened.Revisions);
        Assert.Equal(new Version(1, 7), reopened.HeaderVersion);
    }

    /// <summary>
    ///     Proves that an added object is numbered past every number the file declares, resolves at once, and is
    ///     saved when referenced.
    /// </summary>
    [Fact]
    public void PdfDocument_AddObject_NewObject_NumberedPastFileAndSaved()
    {
        // Arrange: a file whose trailer declares /Size 20
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .ClassicXref("/Root 1 0 R /Size 20")
            .Build();
        using var document = PdfDocument.Open(data);
        var value = new PdfDictionary { ["Note"] = new PdfInteger(5) };

        // Act: add the object and refer to it from the catalog
        var reference = document.AddObject(value);
        document.Catalog["Extra"] = reference;
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: number 20, resolvable now and after saving
        Assert.Equal(new PdfObjectId(20, 0), reference.Id);
        Assert.Same(value, document.GetObject(reference.Id));
        var extra = Assert.IsType<PdfDictionary>(saved.Resolve(saved.Catalog["Extra"]));
        Assert.Equal(5, Assert.IsType<PdfInteger>(extra["Note"]).Value);
    }

    /// <summary>
    ///     Proves that a file using object number <see cref="int.MaxValue"/> leaves no number to add an object
    ///     under, so the addition is refused instead of reusing a lower number, and that an incremental save of an
    ///     edit to that object is refused before anything is written.
    /// </summary>
    [Fact]
    public void PdfDocument_AddObject_MaximumObjectNumberInFile_ThrowsInvalidOperationException()
    {
        // Arrange: a classic file holding object int.MaxValue, with an edit to that object
        using var document = PdfDocument.Open(MaximumObjectNumberFile());
        var highest = Assert.IsType<PdfDictionary>(document.GetObject(new PdfObjectId(int.MaxValue, 0)));
        highest["Note"] = new PdfInteger(2);

        // Act: attempt an addition and an incremental save
        var addError = Record.Exception(() => document.AddObject(new PdfDictionary()));
        using var output = new MemoryStream();
        var saveError = Record.Exception(() => document.Save(output, new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

        // Assert: both refused, and nothing was written
        Assert.IsType<InvalidOperationException>(addError);
        Assert.IsType<InvalidOperationException>(saveError);
        Assert.Equal(0, output.Length);
    }

    /// <summary>
    ///     Proves that a set object replaces the loaded one, rebuilds the page list, and rejects invalid numbers.
    /// </summary>
    [Fact]
    public void PdfDocument_SetObject_ReplacedObject_TakesPrecedence()
    {
        // Arrange: the single-page file, with its page list built
        using var document = PdfDocument.Open(SimpleFile());
        var before = document.Pages;
        var replacement = new PdfDictionary
        {
            [PdfNames.Type] = PdfNames.Page,
            [PdfNames.Parent] = new PdfReference(2, 0),
            [PdfNames.MediaBox] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(100), new PdfInteger(200)]),
        };

        // Act: replace the page object
        document.SetObject(new PdfObjectId(3, 0), replacement);

        // Assert: the replacement is loaded and the page list reflects it
        Assert.Same(replacement, document.GetObject(new PdfObjectId(3, 0)));
        Assert.Same(PdfNull.Instance, document.GetObject(new PdfObjectId(3, 1)));
        Assert.NotSame(before, document.Pages);
        Assert.Equal(new PdfRectangle(0, 0, 100, 200), document.Pages[0].MediaBox);
        Assert.Throws<ArgumentOutOfRangeException>(() => document.SetObject(new PdfObjectId(0, 0), PdfNull.Instance));
        Assert.Throws<ArgumentNullException>(() => document.SetObject(new PdfObjectId(4, 0), null!));
        Assert.Throws<ArgumentNullException>(() => document.AddObject(null!));
    }

    /// <summary>
    ///     Proves that saving to a stream, a file, and an array writes the same full save, leaving the stream
    ///     open, and that edits to loaded objects are written.
    /// </summary>
    [Fact]
    public void PdfDocument_Save_TargetKinds_WriteSameFullSave()
    {
        // Arrange: an opened file with an edited page and a temporary path
        using var document = PdfDocument.Open(SimpleFile());
        document.Pages[0].Dictionary[PdfNames.Rotate] = new PdfInteger(90);
        using var workspace = ScratchDirectory.Create("pdfkit-test-");
        var path = workspace.PathOf("save.pdf");
        using var stream = new MemoryStream();

        // Act: save in each way
        var result = document.Save(stream);
        document.Save(path);
        var array = document.ToArray();

        // Assert: identical output, the edit written, and the stream left open
        Assert.Equal(array, stream.ToArray());
        Assert.Equal(array, workspace.Scope.ReadAllBytes("save.pdf"));
        Assert.Equal(array.Length, result.Length);
        Assert.True(stream.CanWrite);
        using var reopened = PdfDocument.Open(array);
        Assert.Equal(90, reopened.Pages[0].Rotation);
    }

    /// <summary>
    ///     Proves that invalid save arguments are refused before anything is written.
    /// </summary>
    [Fact]
    public void PdfDocument_Save_InvalidArguments_ThrowArgumentExceptions()
    {
        // Arrange: a document, a read-only stream, and an invalid option combination
        using var document = PdfDocument.Create();
        using var readOnly = new MemoryStream([], writable: false);
        using var output = new MemoryStream();
        var invalid = new PdfSaveOptions { UseObjectStreams = true };

        // Act / Assert: each is refused, and nothing is written
        Assert.Throws<ArgumentNullException>(() => document.Save((Stream)null!));
        Assert.Throws<ArgumentNullException>(() => document.Save((string)null!));
        Assert.Throws<ArgumentException>(() => document.Save(string.Empty));
        Assert.Throws<ArgumentException>(() => document.Save(readOnly));
        Assert.Throws<ArgumentException>(() => document.Save(output, invalid));
        Assert.Equal(0, output.Length);
    }

    /// <summary>
    ///     Proves that a seekable stream that is not at its start is refused for both save modes before anything is
    ///     written, because the offsets the file records would not match the stream.
    /// </summary>
    [Fact]
    public void PdfDocument_Save_StreamNotAtStart_ThrowsArgumentException()
    {
        // Arrange: an edited document and a stream already holding three bytes, positioned after them
        using var document = PdfDocument.Open(SimpleFile());
        document.Pages[0].Dictionary[PdfNames.Rotate] = new PdfInteger(90);
        using var stream = new MemoryStream();
        stream.Write([1, 2, 3]);

        // Act: attempt a full and an incremental save
        var fullError = Record.Exception(() => document.Save(stream));
        var incrementalError = Record.Exception(() => document.Save(stream, new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

        // Assert: both refused as invalid arguments, and the stream is unchanged
        Assert.Equal("output", Assert.IsType<ArgumentException>(fullError).ParamName);
        Assert.Equal("output", Assert.IsType<ArgumentException>(incrementalError).ParamName);
        Assert.Equal(3, stream.Length);
        Assert.Equal(3, stream.Position);
    }

    /// <summary>
    ///     Proves that an incremental save keeps the original bytes, appends only the changed object, and adds a
    ///     revision that the saved file reports.
    /// </summary>
    [Fact]
    public void PdfDocument_Save_Incremental_AppendsChangedObjects()
    {
        // Arrange: the single-page file with an edited page
        var original = SimpleFile();
        using var document = PdfDocument.Open(original);
        document.Pages[0].Dictionary[PdfNames.Rotate] = new PdfInteger(180);

        // Act: save incrementally
        using var stream = new MemoryStream();
        var result = document.Save(stream, new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        var updated = stream.ToArray();
        using var reopened = PdfDocument.Open(updated);

        // Assert: the original prefix, only object 3 written, and a second revision with the edit
        Assert.Equal(original, updated[..original.Length]);
        Assert.True(result.HasNewRevision);
        Assert.Equal(original.Length, result.StartOffset);
        Assert.Equal(new[] { new PdfObjectId(3, 0) }, result.ObjectIds.Keys);
        Assert.Equal(2, reopened.Revisions.Count);
        Assert.Equal(result.CrossReferenceOffset, reopened.Revisions[1].CrossReferenceOffset);
        Assert.Equal(180, reopened.Pages[0].Rotation);
        Assert.Single(document.Revisions);
    }

    /// <summary>
    ///     Proves that an incremental save of a document that was only read writes the original unchanged.
    /// </summary>
    [Fact]
    public void PdfDocument_Save_IncrementalWithoutChanges_WritesOriginal()
    {
        // Arrange: a document whose pages and information were read
        var original = SimpleFile();
        using var document = PdfDocument.Open(original);
        _ = document.Pages[0].GetContentData();
        _ = document.Info.Title;

        // Act: save incrementally
        using var stream = new MemoryStream();
        var result = document.Save(stream, new PdfSaveOptions { Mode = PdfSaveMode.Incremental });

        // Assert: the original bytes and no new revision
        Assert.Equal(original, stream.ToArray());
        Assert.False(result.HasNewRevision);
    }

    /// <summary>
    ///     Proves that incremental saves are refused for created, repaired, and encrypted documents, and full
    ///     saves of encrypted documents unless a decrypted copy is requested.
    /// </summary>
    [Fact]
    public void PdfDocument_Save_Refusals_ThrowDocumentedExceptions()
    {
        // Arrange: a created, a repaired, and an encrypted document
        var incremental = new PdfSaveOptions { Mode = PdfSaveMode.Incremental };
        using var created = PdfDocument.Create();
        using var repaired = PdfDocument.Open(FixtureLoader.Load("malformed-startxref.pdf"));
        using var encrypted = PdfDocument.Open(FixtureLoader.Load("encrypted-aes256-r6-user-password.pdf"), "user-secret");

        // Act: write a decrypted copy of the encrypted document
        using var copy = PdfDocument.Open(encrypted.ToArray(new PdfSaveOptions { RemoveEncryption = true }));

        // Assert: the refusals, and the decrypted copy opens without a password
        Assert.Throws<InvalidOperationException>(() => created.ToArray(incremental));
        Assert.Throws<InvalidOperationException>(() => repaired.ToArray(incremental));
        Assert.Throws<PdfUnsupportedFeatureException>(() => encrypted.ToArray(incremental));
        Assert.Throws<PdfUnsupportedFeatureException>(() => encrypted.ToArray());
        Assert.False(copy.IsEncrypted);
        Assert.Equal(encrypted.PageCount, copy.PageCount);
    }

    /// <summary>
    ///     Proves that setting the version of a created document sets its header version, and that raising the
    ///     version of an opened document writes the catalog version, which an incremental save carries.
    /// </summary>
    [Fact]
    public void PdfDocument_Version_Set_WritesHeaderOrCatalogVersion()
    {
        // Arrange: a created document and an opened 1.7 file
        using var created = PdfDocument.Create();
        using var opened = PdfDocument.Open(SimpleFile());

        // Act: set version 1.4 on the created document and 2.0 on the opened one
        created.Version = new Version(1, 4);
        opened.Version = new Version(2, 0);
        using var savedCreated = PdfDocument.Open(created.ToArray());
        using var updated = PdfDocument.Open(opened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

        // Assert: the created header, and the raised effective version of the update
        Assert.Equal(new Version(1, 4), created.HeaderVersion);
        Assert.Equal(new Version(1, 4), savedCreated.HeaderVersion);
        Assert.Equal(new PdfName("2.0"), opened.Catalog[PdfNames.Version]);
        Assert.Equal(new Version(1, 7), updated.HeaderVersion);
        Assert.Equal(new Version(2, 0), updated.Version);
    }

    /// <summary>
    ///     Proves that lowering the version again removes the catalog version, and that values that are not PDF
    ///     versions are refused.
    /// </summary>
    [Fact]
    public void PdfDocument_Version_InvalidOrLowered_RefusedOrCatalogVersionRemoved()
    {
        // Arrange: an opened 1.7 file whose version was raised
        using var document = PdfDocument.Open(SimpleFile());
        document.Version = new Version(2, 0);

        // Act: lower it to the header version
        document.Version = new Version(1, 7);

        // Assert: no catalog version, and invalid versions refused
        Assert.False(document.Catalog.ContainsKey(PdfNames.Version));
        Assert.Equal(new Version(1, 7), document.Version);
        Assert.Throws<ArgumentOutOfRangeException>(() => document.Version = new Version(1, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.Version = new Version(2, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.Version = new Version(3, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.Version = new Version(1, 7, 0));
        Assert.Throws<ArgumentNullException>(() => document.Version = null!);
    }

    /// <summary>
    ///     Proves that setting the information of a document without an information dictionary adds one to the
    ///     document and the trailer, and that the saved file reports it.
    /// </summary>
    [Fact]
    public void PdfDocument_Info_FirstChange_AddsInformationDictionary()
    {
        // Arrange: a created document, whose information was read
        using var document = PdfDocument.Create();
        var info = document.Info;
        var trailerHadInfo = document.Trailer.Get(PdfNames.Info) is not null;

        // Act: set the title and save
        info.Title = "Created";
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: reading did not add /Info, the change did, and the saved file has the title
        Assert.False(trailerHadInfo);
        var reference = Assert.IsType<PdfReference>(document.Trailer[PdfNames.Info]);
        Assert.Same(info.Dictionary, document.GetObject(reference.Id));
        Assert.Equal("Created", saved.Info.Title);
    }

    /// <summary>
    ///     Proves that an information dictionary held directly in the trailer is read without changing the
    ///     document, and on the first change becomes a new object named by the trailer, so that both a full and an
    ///     incremental save keep the existing entries and the change.
    /// </summary>
    [Fact]
    public void PdfDocument_Info_DirectDictionary_PromotedOnFirstChange()
    {
        // Arrange: a file whose trailer holds the information directly; read it before changing it
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .ClassicXref("/Root 1 0 R /Info << /Title (Direct) >>")
            .Build();
        using var document = PdfDocument.Open(data);
        var title = document.Info.Title;
        var unchanged = document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });

        // Act: add an author, then save in full and incrementally
        document.Info.Author = "Me";
        using var full = PdfDocument.Open(document.ToArray());
        using var incremental = PdfDocument.Open(document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

        // Assert: reading wrote no update; the change made /Info a reference to the same dictionary
        Assert.Equal("Direct", title);
        Assert.Equal(data, unchanged);
        var reference = Assert.IsType<PdfReference>(document.Trailer[PdfNames.Info]);
        Assert.Same(document.Info.Dictionary, document.GetObject(reference.Id));

        // Assert: both saves keep the title and add the author; the update is a new revision
        Assert.Equal(("Direct", "Me"), (full.Info.Title, full.Info.Author));
        Assert.Equal(("Direct", "Me"), (incremental.Info.Title, incremental.Info.Author));
        Assert.Equal(2, incremental.Revisions.Count);
        Assert.IsType<PdfReference>(incremental.Trailer[PdfNames.Info]);
    }

    /// <summary>
    ///     Proves that a custom entry set directly in the information dictionary of a document without one adds
    ///     the dictionary to the document and the trailer, so that a save writes the entry.
    /// </summary>
    [Fact]
    public void PdfDocument_Info_DictionaryOnlyChange_AddsInformationDictionary()
    {
        // Arrange: a created document, whose information was read
        using var document = PdfDocument.Create();
        var info = document.Info;
        var trailerHadInfo = document.Trailer.Get(PdfNames.Info) is not null;

        // Act: set a custom entry directly in the dictionary, then save
        info.Dictionary["Custom"] = PdfString.FromText("Value");
        var trailerEntry = document.Trailer.Get(PdfNames.Info);
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the change named the dictionary in the trailer at once, and the saved file has the entry
        Assert.False(trailerHadInfo);
        var reference = Assert.IsType<PdfReference>(trailerEntry);
        Assert.Same(info.Dictionary, document.GetObject(reference.Id));
        Assert.Equal("Value", saved.Info.Dictionary.Get<PdfString>("Custom")!.ToText());
    }

    /// <summary>
    ///     Proves that a custom entry set directly in an information dictionary held in the trailer promotes it to
    ///     an object, so that an incremental save writes a new revision with the entry and the existing ones.
    /// </summary>
    [Fact]
    public void PdfDocument_Info_DirectDictionaryOnlyChange_PromotedAndSavedIncrementally()
    {
        // Arrange: a file whose trailer holds the information directly
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .ClassicXref("/Root 1 0 R /Info << /Title (Direct) >>")
            .Build();
        using var document = PdfDocument.Open(data);

        // Act: set a custom entry directly in the dictionary, then save incrementally
        document.Info.Dictionary["Custom"] = PdfString.FromText("Value");
        using var stream = new MemoryStream();
        var result = document.Save(stream, new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var updated = PdfDocument.Open(stream.ToArray());

        // Assert: a new revision whose information object has both entries
        Assert.True(result.HasNewRevision);
        Assert.Equal(2, updated.Revisions.Count);
        Assert.IsType<PdfReference>(updated.Trailer[PdfNames.Info]);
        Assert.Equal("Direct", updated.Info.Title);
        Assert.Equal("Value", updated.Info.Dictionary.Get<PdfString>("Custom")!.ToText());
    }

    /// <summary>
    ///     Proves that pages can be added, inserted, moved, and removed, that the returned pages accept content,
    ///     and that the saved document has the edited page list.
    /// </summary>
    [Fact]
    public void PdfDocument_PageOperations_CreatedDocument_EditsPageList()
    {
        // Arrange: a created document
        using var document = PdfDocument.Create();

        // Act: add Letter and A4, insert A5 first, move it last, remove the A4 page, and give the first page content
        document.AddPage(PdfPageSize.Letter).SetContent("0 0 m 1 1 l S"u8);
        document.AddPage(PdfPageSize.A4);
        document.InsertPage(0, PdfPageSize.A5);
        document.MovePage(0, 2);
        document.RemovePage(1);
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: Letter (with content) then A5, in memory and saved
        Assert.Equal(new[] { PdfPageSize.Letter, PdfPageSize.A5 }, document.Pages.Select(page => page.MediaBox));
        Assert.Equal(new[] { PdfPageSize.Letter, PdfPageSize.A5 }, saved.Pages.Select(page => page.MediaBox));
        Assert.Equal("0 0 m 1 1 l S", Encoding.ASCII.GetString(saved.Pages[0].GetContentData()));
        Assert.Equal(2, Assert.IsType<PdfInteger>(saved.Resolve<PdfDictionary>(saved.Catalog[PdfNames.Pages])![PdfNames.Count]).Value);
    }

    /// <summary>
    ///     Proves that page positions outside the page list are refused.
    /// </summary>
    [Fact]
    public void PdfDocument_PageOperations_InvalidIndexes_ThrowArgumentOutOfRangeException()
    {
        // Arrange: a document with one page
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.Letter);

        // Act / Assert: every operation refuses positions outside the list
        Assert.Throws<ArgumentOutOfRangeException>(() => document.InsertPage(-1, PdfPageSize.Letter));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.InsertPage(2, PdfPageSize.Letter));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.RemovePage(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.MovePage(0, 1));
        Assert.Equal(1, document.PageCount);
    }

    /// <summary>
    ///     Proves that pages imported from another document are inserted at the requested position in the
    ///     requested order, with their content, and are returned.
    /// </summary>
    [Fact]
    public void PdfDocument_ImportPages_OtherDocument_InsertsCopies()
    {
        // Arrange: a source of three pages with distinct content, and a target with one page
        using var source = PdfDocument.Create();
        foreach (var text in new[] { "A", "B", "C" })
        {
            source.AddPage(PdfPageSize.Letter).SetContent(Encoding.ASCII.GetBytes(text));
        }

        using var target = PdfDocument.Create();
        target.AddPage(PdfPageSize.A4).SetContent("T"u8);

        // Act: import pages 2 and 0 before the target's page, then append the whole source
        var imported = target.ImportPages(source, [2, 0], new PdfImportOptions { InsertIndex = 0 });
        var appended = target.AppendDocument(source);

        // Assert: C, A, T, A, B, C, with the returned pages being the new ones
        Assert.Equal(["C", "A", "T", "A", "B", "C"], target.Pages.Select(page => Encoding.ASCII.GetString(page.GetContentData())));
        Assert.Equal([0, 1], imported.Select(page => page.Index));
        Assert.Equal([3, 4, 5], appended.Select(page => page.Index));
        Assert.Empty(target.ImportPages(source, []));
    }

    /// <summary>
    ///     Proves that invalid imports are refused before anything is copied.
    /// </summary>
    [Fact]
    public void PdfDocument_ImportPages_InvalidArguments_Throw()
    {
        // Arrange: a target, a source of one page, and a disposed source
        using var target = PdfDocument.Create();
        using var source = PdfDocument.Create();
        source.AddPage(PdfPageSize.Letter);
        var disposed = PdfDocument.Create();
        disposed.Dispose();

        // Act / Assert: each is refused and the target is unchanged
        Assert.Throws<ArgumentNullException>(() => target.ImportPages(null!, [0]));
        Assert.Throws<ArgumentNullException>(() => target.ImportPages(source, null!));
        Assert.Throws<ArgumentException>(() => target.ImportPages(target, [0]));
        Assert.Throws<ArgumentOutOfRangeException>(() => target.ImportPages(source, [1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => target.ImportPages(source, [0], new PdfImportOptions { InsertIndex = 1 }));
        Assert.Throws<ObjectDisposedException>(() => target.ImportPages(disposed, [0]));
        Assert.Throws<ArgumentNullException>(() => target.AppendDocument(null!));
        Assert.Equal(0, target.PageCount);
    }

    /// <summary>
    ///     Proves that a created form XObject reports its values, belongs to the document, and is added to it when
    ///     its content is finished.
    /// </summary>
    [Fact]
    public void PdfDocument_CreateFormXObject_Values_AddedWhenFinished()
    {
        // Arrange: a document
        using var document = PdfDocument.Create();
        var group = new PdfTransparencyGroup { IsKnockout = true };

        // Act: create forms with and without the optional values, and finish one
        var form = document.CreateFormXObject(new PdfRectangle(0, 0, 40, 30), PdfMatrix.Scaling(0.5, 0.5), group);
        var plain = document.CreateFormXObject(new PdfRectangle(0, 0, 1, 1));
        form.BeginContent().Rectangle(0, 0, 40, 30).Fill().Finish();

        // Assert: the values, the defaults, and the form stream in the document
        Assert.Equal(new PdfRectangle(0, 0, 40, 30), form.BoundingBox);
        Assert.Equal(PdfMatrix.Scaling(0.5, 0.5), form.Matrix);
        Assert.Same(group, form.Group);
        Assert.Equal(PdfMatrix.Identity, plain.Matrix);
        Assert.Null(plain.Group);
        var stream = Assert.IsType<PdfStream>(document.GetObject(form.Reference!.Id));
        Assert.Equal(new PdfName("Form"), stream.Dictionary["Subtype"]);
        Assert.Null(plain.Reference);
    }

    /// <summary>
    ///     Proves that a form XObject cannot be created after the document is disposed.
    /// </summary>
    [Fact]
    public void PdfDocument_CreateFormXObject_Disposed_ThrowsObjectDisposedException()
    {
        // Arrange: a disposed document
        var document = PdfDocument.Create();
        document.Dispose();

        // Act / Assert: refused
        Assert.Throws<ObjectDisposedException>(() => document.CreateFormXObject(new PdfRectangle(0, 0, 1, 1)));
    }

    /// <summary>
    ///     Proves that the same font, image, and graphics state used on two pages, also after the page list is
    ///     rebuilt by a structural edit, are one object each in the document.
    /// </summary>
    [Fact]
    public void PdfDocument_ResourceReuse_SameResourcesOnPages_OneObjectEach()
    {
        // Arrange: a document with one page, and the resources to share
        using var document = PdfDocument.Create();
        var image = PdfImage.FromPixels([10, 20, 30], 1, 1, PdfPixelFormat.Rgb24);
        var state = new PdfExtGState { StrokeAlpha = 0.5 };
        var first = document.AddPage(PdfPageSize.A4);
        Draw(first);

        // Act: add a second page (which rebuilds the page list) and draw the same resources on it
        var second = document.AddPage(PdfPageSize.A4);
        Draw(second);

        // Assert: both pages refer to the same objects
        foreach (var category in new[] { "Font", "XObject", "ExtGState" })
        {
            var firstEntries = Assert.IsType<PdfDictionary>(first.Resources[category]);
            var secondEntries = Assert.IsType<PdfDictionary>(second.Resources[category]);
            Assert.Equal(firstEntries.Values, secondEntries.Values);
        }

        // Draws the shared resources on a page
        void Draw(PdfPage page) => page.BeginContent()
            .SetGraphicsState(state)
            .DrawImage(image, 0, 0, 10, 10)
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).ShowText("x").EndText()
            .Finish();
    }

    /// <summary>
    ///     Proves that registering a new resource or finishing content after the document is disposed throws
    ///     <see cref="ObjectDisposedException"/>.
    /// </summary>
    [Fact]
    public void PdfDocument_ResourceReuse_DisposedDocument_ThrowsObjectDisposedException()
    {
        // Arrange: builders of a page, then the document disposed
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A5);
        var registering = page.BeginContent();
        var finishing = page.BeginContent().Rectangle(0, 0, 1, 1).Fill();
        document.Dispose(); // disposing twice is harmless; the declaration's disposal covers a failure before this line

        // Act / Assert: a new font cannot be added and the content cannot be stored
        Assert.Throws<ObjectDisposedException>(() => registering.SetFont(PdfStandardFont.Courier, 10));
        Assert.Throws<ObjectDisposedException>(finishing.Finish);
        Assert.False(finishing.IsFinished);
    }

    /// <summary>
    ///     Proves that a full save completes an embedded font's objects before writing them: the font program
    ///     placeholder becomes the subset of the glyphs shown.
    /// </summary>
    [Fact]
    public void PdfDocument_Save_EmbeddedFont_CompletesFontObjects()
    {
        // Arrange: a created document showing A with the synthetic font
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A5);
        page.BeginContent().BeginText().SetFont(PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build()), 12).ShowText("A").EndText().Finish();
        var fontFile = FontFileReference(document, page);
        var before = Assert.IsType<PdfStream>(document.GetObject(fontFile.Id));

        // Act: save and reopen
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the placeholder was empty; the document now holds, and the file contains, the subset
        Assert.Equal(0, before.EncodedData.Length);
        var completed = SfntTestReader.Parse(Assert.IsType<PdfStream>(document.GetObject(fontFile.Id)).GetDecodedData(document));
        Assert.True(completed.GetGlyphLengths()[SyntheticFontBuilder.AGlyph] > 0);
        var written = SfntTestReader.Parse(saved.Resolve<PdfStream>(FontFileReference(saved, saved.Pages[0]))!.GetDecodedData(saved));
        Assert.Equal(SyntheticFontBuilder.AGlyph + 1, written.GlyphCount);
    }

    /// <summary>
    ///     Proves that saving again after more text was drawn rewrites the font's objects under the same object
    ///     numbers with a larger subset and a new tag, also in successive incremental updates.
    /// </summary>
    [Fact]
    public void PdfDocument_Save_MoreTextAfterSave_SameObjectsLargerSubset()
    {
        // Arrange: an opened file with the synthetic font's A drawn on its page
        using var document = PdfDocument.Open(SimpleFile());
        var font = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        var page = document.Pages[0];
        page.BeginContent().BeginText().SetFont(font, 12).ShowText("A").EndText().Finish();
        var incremental = new PdfSaveOptions { Mode = PdfSaveMode.Incremental };

        // Act: save incrementally, draw V on the same page, and save incrementally again
        using var first = PdfDocument.Open(document.ToArray(incremental));
        document.Pages[0].BeginContent().BeginText().SetFont(font, 12).ShowText("V").EndText().Finish();
        using var second = PdfDocument.Open(document.ToArray(incremental));

        // Assert: both updates write the font under the same numbers; the second subset adds V and has a new name
        var firstFile = FontFileReference(first, first.Pages[0]);
        Assert.Equal(firstFile, FontFileReference(second, second.Pages[0]));
        var firstProgram = SfntTestReader.Parse(first.Resolve<PdfStream>(firstFile)!.GetDecodedData(first));
        var secondProgram = SfntTestReader.Parse(second.Resolve<PdfStream>(firstFile)!.GetDecodedData(second));
        Assert.Equal(SyntheticFontBuilder.AGlyph + 1, firstProgram.GlyphCount);
        Assert.Equal(SyntheticFontBuilder.VGlyph + 1, secondProgram.GlyphCount);
        Assert.True(secondProgram.GetGlyphLengths()[SyntheticFontBuilder.VGlyph] > 0);
        Assert.NotEqual(FontName(first), FontName(second));
    }

    /// <summary>
    ///     Proves that a refused incremental save leaves an embedded font's placeholders as they were.
    /// </summary>
    [Fact]
    public void PdfDocument_Save_IncrementalRefused_FontsNotCompleted()
    {
        // Arrange: a created document, which cannot be updated incrementally, showing text in an embedded font
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A5);
        page.BeginContent().BeginText().SetFont(PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build()), 12).ShowText("A").EndText().Finish();

        // Act: request an incremental save
        Assert.Throws<InvalidOperationException>(() => document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

        // Assert: the font program is still the empty placeholder
        Assert.Equal(0, Assert.IsType<PdfStream>(document.GetObject(FontFileReference(document, page).Id)).EncodedData.Length);
    }

    /// <summary>
    ///     Proves that importing pages that show text in an embedded font first completes the source's font, so the
    ///     copies hold the subset rather than the placeholder.
    /// </summary>
    [Fact]
    public void PdfDocument_ImportPages_SourceWithEmbeddedFont_CopiesCompletedFont()
    {
        // Arrange: a source page showing A and V in the synthetic font, never saved
        using var source = PdfDocument.Create();
        var page = source.AddPage(PdfPageSize.A5);
        page.BeginContent().BeginText().SetFont(PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build()), 12).ShowText("AV").EndText().Finish();
        using var target = PdfDocument.Create();

        // Act: import the page and save the target
        target.ImportPages(source, [0]);
        using var saved = PdfDocument.Open(target.ToArray());

        // Assert: the copied font program is the completed subset
        var program = SfntTestReader.Parse(saved.Resolve<PdfStream>(FontFileReference(saved, saved.Pages[0]))!.GetDecodedData(saved));
        Assert.Equal(SyntheticFontBuilder.VGlyph + 1, program.GlyphCount);
        Assert.True(program.GetGlyphLengths()[SyntheticFontBuilder.AGlyph] > 0);
    }

    /// <summary>
    ///     Proves that the catalog's metadata stream is read as text, whether stored plainly or Flate-compressed.
    /// </summary>
    /// <param name="compressed">Whether the stream is Flate-compressed.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PdfDocument_GetXmpMetadata_PlainAndFlateStreams_ReturnsText(bool compressed)
    {
        // Arrange: a file whose catalog names an XMP stream
        var xml = Encoding.UTF8.GetBytes(XmpPacket("Gr\u00FC\u00DFe"));
        var data = compressed ? TestEncoders.ZlibCompress(xml) : xml;
        var file = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Metadata 4 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Stream(4, compressed ? "/Type /Metadata /Subtype /XML /Filter /FlateDecode" : "/Type /Metadata /Subtype /XML", data)
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(file);

        // Act: read the metadata
        var text = document.GetXmpMetadata();

        // Assert: the decoded text, unchanged
        Assert.Equal(XmpPacket("Gr\u00FC\u00DFe"), text);
    }

    /// <summary>
    ///     Proves that the byte order marks XMP allows select the encoding and are not part of the text.
    /// </summary>
    /// <param name="encodingName">The encoding of the stored bytes.</param>
    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16BE")]
    [InlineData("utf-16")]
    [InlineData("utf-32BE")]
    [InlineData("utf-32")]
    public void PdfDocument_GetXmpMetadata_ByteOrderMarks_Decoded(string encodingName)
    {
        // Arrange: metadata stored with the encoding's byte order mark
        Encoding encoding = encodingName switch
        {
            "utf-16BE" => new UnicodeEncoding(bigEndian: true, byteOrderMark: true),
            "utf-16" => new UnicodeEncoding(bigEndian: false, byteOrderMark: true),
            "utf-32BE" => new UTF32Encoding(bigEndian: true, byteOrderMark: true),
            "utf-32" => new UTF32Encoding(bigEndian: false, byteOrderMark: true),
            _ => new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
        };
        var xml = XmpPacket("€uro");
        using var document = PdfDocument.Create();
        document.Catalog[PdfNames.Metadata] = document.AddObject(PdfStream.Create([.. encoding.GetPreamble(), .. encoding.GetBytes(xml)]));

        // Act: read the metadata
        var text = document.GetXmpMetadata();

        // Assert: the text without the byte order mark
        Assert.Equal(xml, text);
    }

    /// <summary>
    ///     Proves that a document without a metadata stream reports none.
    /// </summary>
    [Fact]
    public void PdfDocument_GetXmpMetadata_MissingOrNotStream_ReturnsNull()
    {
        // Arrange: a created document, and one whose /Metadata is a dictionary
        using var missing = PdfDocument.Create();
        using var notStream = PdfDocument.Create();
        notStream.Catalog[PdfNames.Metadata] = new PdfDictionary();

        // Act / Assert: no text and no XML document for either
        Assert.Null(missing.GetXmpMetadata());
        Assert.Null(missing.GetXmpMetadataDocument());
        Assert.Null(notStream.GetXmpMetadata());
        Assert.Null(notStream.GetXmpMetadataDocument());
    }

    /// <summary>
    ///     Proves that well-formed metadata parses into an XML document with its packet wrapper.
    /// </summary>
    [Fact]
    public void PdfDocument_GetXmpMetadataDocument_WellFormed_Parsed()
    {
        // Arrange: a document with an XMP packet
        using var document = PdfDocument.Create();
        document.SetXmpMetadata(XmpPacket("Report"));

        // Act: parse the metadata
        var xml = document.GetXmpMetadataDocument();

        // Assert: the packet instructions and the title element
        Assert.NotNull(xml);
        Assert.Equal(2, xml.Nodes().OfType<XProcessingInstruction>().Count());
        XNamespace dc = "http://purl.org/dc/elements/1.1/";
        Assert.Equal("Report", xml.Descendants(dc + "title").Single().Value);
    }

    /// <summary>
    ///     Proves that malformed metadata, and metadata with a document type definition, are refused when parsed.
    /// </summary>
    /// <param name="xml">The stored text.</param>
    [Theory]
    [InlineData("<x:xmpmeta xmlns:x=\"adobe:ns:meta/\">")]
    [InlineData("<!DOCTYPE x [<!ENTITY a \"b\">]><x>&a;</x>")]
    public void PdfDocument_GetXmpMetadataDocument_MalformedOrDtd_ThrowsPdfFormatException(string xml)
    {
        // Arrange: a document whose metadata stream holds the text
        using var document = PdfDocument.Create();
        document.Catalog[PdfNames.Metadata] = document.AddObject(PdfStream.Create(Encoding.UTF8.GetBytes(xml)));

        // Act / Assert: the text reads, the document does not
        Assert.Equal(xml, document.GetXmpMetadata());
        Assert.Throws<PdfFormatException>(() => document.GetXmpMetadataDocument());
    }

    /// <summary>
    ///     Proves that set metadata is written as an uncompressed metadata stream that survives saving and reopening.
    /// </summary>
    [Fact]
    public void PdfDocument_SetXmpMetadata_SaveAndReopen_UncompressedStream()
    {
        // Arrange: a created document with a page and metadata
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        var xml = XmpPacket("Gr\u00F6\u00DFe");
        document.SetXmpMetadata(xml);

        // Act: save with stream compression on, and reopen
        var bytes = document.ToArray(new PdfSaveOptions { CompressStreams = true });
        using var saved = PdfDocument.Open(bytes);

        // Assert: the UTF-8 text is in the file as is; the stream is typed and unfiltered; the text reads back
        Assert.True(bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(xml)) >= 0);
        var stream = saved.Resolve<PdfStream>(saved.Catalog.Get(PdfNames.Metadata))!;
        Assert.Equal(new PdfName("Metadata"), stream.Dictionary.Get(PdfNames.Type));
        Assert.Equal(new PdfName("XML"), stream.Dictionary.Get(PdfNames.Subtype));
        Assert.False(stream.Dictionary.ContainsKey(PdfNames.Filter));
        Assert.Equal(xml, saved.GetXmpMetadata());
    }

    /// <summary>
    ///     Proves that setting metadata again replaces it, and that a full save keeps only the current stream.
    /// </summary>
    [Fact]
    public void PdfDocument_SetXmpMetadata_Replaced_OnlyCurrentStreamSaved()
    {
        // Arrange: metadata set twice
        using var document = PdfDocument.Create();
        document.SetXmpMetadata(XmpPacket("First"));
        document.SetXmpMetadata(XmpPacket("Second"));

        // Act: save and reopen
        var bytes = document.ToArray();
        using var saved = PdfDocument.Open(bytes);

        // Assert: the second text, and the first is gone from the file
        Assert.Equal(XmpPacket("Second"), saved.GetXmpMetadata());
        Assert.True(bytes.AsSpan().IndexOf("First"u8) < 0);
    }

    /// <summary>
    ///     Proves that metadata set on an opened document is written by an incremental update.
    /// </summary>
    [Fact]
    public void PdfDocument_SetXmpMetadata_IncrementalSave_NewRevisionHasMetadata()
    {
        // Arrange: a saved file with metadata, reopened and given new metadata
        byte[] original;
        using (var created = PdfDocument.Create())
        {
            created.AddPage(PdfPageSize.Letter);
            created.SetXmpMetadata(XmpPacket("Old"));
            original = created.ToArray();
        }

        using var document = PdfDocument.Open(original);
        document.SetXmpMetadata(XmpPacket("New"));

        // Act: save incrementally and reopen
        var updated = document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var saved = PdfDocument.Open(updated);

        // Assert: the original bytes are kept, a revision is added, and the new metadata is read
        Assert.True(updated.AsSpan().StartsWith(original));
        Assert.Equal(2, saved.Revisions.Count);
        Assert.Equal(XmpPacket("New"), saved.GetXmpMetadata());
    }

    /// <summary>
    ///     Proves that metadata built as an XML document is written without a declaration and reads back.
    /// </summary>
    [Fact]
    public void PdfDocument_SetXmpMetadata_XDocument_Written()
    {
        // Arrange: an XML document parsed from a packet
        using var document = PdfDocument.Create();
        var xml = XDocument.Parse(XmpPacket("Parsed"), LoadOptions.PreserveWhitespace);

        // Act: set it and read the text and document back
        document.SetXmpMetadata(xml);
        var text = document.GetXmpMetadata()!;
        var parsed = document.GetXmpMetadataDocument()!;

        // Assert: no declaration; the same content
        Assert.DoesNotContain("<?xml ", text, StringComparison.Ordinal);
        Assert.StartsWith("<?xpacket begin=", text, StringComparison.Ordinal);
        Assert.True(XNode.DeepEquals(xml.Root, parsed.Root));
    }

    /// <summary>
    ///     Proves that invalid arguments are refused and leave the document unchanged.
    /// </summary>
    [Fact]
    public void PdfDocument_SetXmpMetadata_InvalidArguments_Refused()
    {
        // Arrange: a document without metadata
        using var document = PdfDocument.Create();

        // Act / Assert: null text and documents, malformed text, a DTD, and an unwritable document are refused
        Assert.Throws<ArgumentNullException>(() => document.SetXmpMetadata((string)null!));
        Assert.Throws<ArgumentNullException>(() => document.SetXmpMetadata((XDocument)null!));
        Assert.Throws<ArgumentException>(() => document.SetXmpMetadata("<open>"));
        Assert.Throws<ArgumentException>(() => document.SetXmpMetadata("<!DOCTYPE x><x/>"));
        Assert.Throws<ArgumentException>(() => document.SetXmpMetadata(new XDocument(new XDocumentType("x", null, null, "<!ENTITY e 'v'>"), new XElement("x"))));
        Assert.Throws<ArgumentException>(() => document.SetXmpMetadata(new XDocument(new XElement("x", "\u0001"))));
        Assert.False(document.Catalog.ContainsKey(PdfNames.Metadata));
    }

    /// <summary>
    ///     Proves that removed metadata is absent after saving and reopening, and that removing absent metadata does
    ///     nothing.
    /// </summary>
    [Fact]
    public void PdfDocument_RemoveXmpMetadata_SaveAndReopen_Absent()
    {
        // Arrange: a document with metadata
        using var document = PdfDocument.Create();
        document.SetXmpMetadata(XmpPacket("Gone"));

        // Act: remove it twice, save, and reopen
        document.RemoveXmpMetadata();
        document.RemoveXmpMetadata();
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: no metadata
        Assert.Null(document.GetXmpMetadata());
        Assert.Null(saved.GetXmpMetadata());
    }

    /// <summary>
    ///     Proves that the metadata members refuse a disposed document.
    /// </summary>
    [Fact]
    public void PdfDocument_XmpMetadata_Disposed_ThrowObjectDisposedException()
    {
        // Arrange: a disposed document
        var document = PdfDocument.Create();
        document.Dispose();

        // Act / Assert: every member refuses
        Assert.Throws<ObjectDisposedException>(() => document.GetXmpMetadata());
        Assert.Throws<ObjectDisposedException>(() => document.GetXmpMetadataDocument());
        Assert.Throws<ObjectDisposedException>(() => document.SetXmpMetadata("<x/>"));
        Assert.Throws<ObjectDisposedException>(() => document.SetXmpMetadata(new XDocument(new XElement("x"))));
        Assert.Throws<ObjectDisposedException>(() => document.RemoveXmpMetadata());
    }

    /// <summary>
    ///     Proves that named destinations are found by name in /Dests and by string in the name tree, each also in
    ///     the other place, and that other values are not names.
    /// </summary>
    [Fact]
    public void PdfDocument_FindNamedDestination_NameAndStringForms_BothPlaces()
    {
        // Arrange: "old" only in /Dests, "new" only in the name tree
        using var document = PdfDocument.Create();
        var oldValue = new PdfArray([new PdfInteger(0), new PdfName("Fit")]);
        var newValue = new PdfArray([new PdfInteger(0), new PdfName("FitB")]);
        document.Catalog["Dests"] = new PdfDictionary { ["old"] = oldValue };
        document.Catalog["Names"] = new PdfDictionary
        {
            ["Dests"] = new PdfDictionary { ["Names"] = new PdfArray([PdfString.FromText("new"), newValue]) },
        };

        // Act / Assert: both forms find both names; unknown names and other values find nothing
        Assert.Same(oldValue, document.FindNamedDestination(new PdfName("old")));
        Assert.Same(oldValue, document.FindNamedDestination(PdfString.FromText("old")));
        Assert.Same(newValue, document.FindNamedDestination(PdfString.FromText("new")));
        Assert.Same(newValue, document.FindNamedDestination(new PdfName("new")));
        Assert.Null(document.FindNamedDestination(new PdfName("none")));
        Assert.Null(document.FindNamedDestination(new PdfInteger(1)));
    }

    /// <summary>
    ///     Proves that the structure builder is created on first access without adding anything to the document,
    ///     and that a full save of a document with a begun structure writes the structure it was given.
    /// </summary>
    [Fact]
    public void PdfDocument_StructureBuilder_FirstAccessAndSave_AddsNothingUntilElementBegun()
    {
        // Arrange: a new document with its builder
        using var document = PdfDocument.Create();
        var builder = document.StructureBuilder;

        // Assert before any element: nothing was added, and the same builder is returned
        Assert.Same(builder, document.StructureBuilder);
        Assert.False(builder.IsStarted);
        Assert.False(document.Catalog.ContainsKey("StructTreeRoot"));
        Assert.False(document.Catalog.ContainsKey("MarkInfo"));

        // Act: begin and end an element, then save
        builder.BeginElement(PdfStandardStructureType.Document).End();
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the saved file carries the structure tree root with its completed parent tree
        var root = Assert.IsType<PdfDictionary>(saved.Resolve(saved.Catalog["StructTreeRoot"]));
        Assert.True(root.ContainsKey("ParentTree"));
    }

    /// <summary>
    ///     Proves that a full or incremental save is refused while a structure element is open, and that an
    ///     incremental save completes the structure once it has ended.
    /// </summary>
    [Fact]
    public void PdfDocument_Save_StructureElementOpen_RefusedThenIncrementalSaveCompletesStructure()
    {
        // Arrange: an opened existing document with an open structure element
        using var document = PdfDocument.Open(SimpleFile());
        var element = document.StructureBuilder.BeginElement(PdfStandardStructureType.Document);
        var incremental = new PdfSaveOptions { Mode = PdfSaveMode.Incremental };

        // Act and assert: both modes refuse; after the element ends the incremental save works
        Assert.Throws<InvalidOperationException>(() => document.ToArray());
        Assert.Throws<InvalidOperationException>(() => document.ToArray(incremental));
        element.End();
        using var updated = PdfDocument.Open(document.ToArray(incremental));

        // Assert: the structure was written, including its parent tree
        var root = Assert.IsType<PdfDictionary>(updated.Resolve(updated.Catalog["StructTreeRoot"]));
        Assert.True(root.ContainsKey("ParentTree"));
    }

    /// <summary>
    ///     Proves that saving a document with structure twice reuses the structure tree objects, so the file does
    ///     not grow.
    /// </summary>
    [Fact]
    public void PdfDocument_Save_StructureSavedTwice_DoesNotGrowFile()
    {
        // Arrange: a document with one tagged-structure element
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        document.StructureBuilder.BeginElement(PdfStandardStructureType.Document).End();

        // Act: save three times
        _ = document.ToArray();
        var second = document.ToArray().Length;
        var third = document.ToArray().Length;

        // Assert: the size is stable
        Assert.Equal(second, third);
    }

    /// <summary>
    ///     Proves that a full save completes the structure it was given with the bookkeeping entries: the parent tree,
    ///     the next key, the page's structure parents and tab order, and the catalog's language.
    /// </summary>
    [Fact]
    public void PdfDocument_Save_TaggedPage_WritesBookkeepingEntries()
    {
        // Arrange: a document with the language de-DE and one tagged page with an identified paragraph
        using var document = PdfDocument.Create();
        document.Language = "de-DE";
        var page = document.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        using var element = document.StructureBuilder.BeginElement(PdfStandardStructureType.P);
        element.Id = "p1";
        using (content.Tag(element))
        {
            content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Text").EndText();
        }

        content.Finish();
        element.End();

        // Act: save and open the result
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the saved file has the parent tree with the paragraph, the next key, the identifier tree, the page
        // entries, and the language
        var root = Assert.IsType<PdfDictionary>(saved.Resolve(saved.Catalog["StructTreeRoot"]));
        var parentTree = Assert.IsType<PdfDictionary>(saved.Resolve(root["ParentTree"]));
        var numbers = Assert.IsType<PdfArray>(parentTree["Nums"]);
        Assert.Equal(0L, Assert.IsType<PdfInteger>(numbers[0]).Value);
        Assert.Single(Assert.IsType<PdfArray>(numbers[1]));
        Assert.Equal(1L, Assert.IsType<PdfInteger>(root["ParentTreeNextKey"]).Value);
        Assert.True(root.ContainsKey("IDTree"));
        var savedPage = saved.Pages[0].Dictionary;
        Assert.Equal(0L, Assert.IsType<PdfInteger>(savedPage["StructParents"]).Value);
        Assert.Equal("S", Assert.IsType<PdfName>(savedPage["Tabs"]).Value);
        Assert.Equal("de-DE", ((PdfString)saved.Catalog["Lang"]).ToText());
    }

    /// <summary>
    ///     Proves that saving a document with a larger structure repeatedly keeps the same parent tree and identifier
    ///     tree objects and the same file size.
    /// </summary>
    [Fact]
    public void PdfDocument_Save_TaggedPagesSavedTwice_ReusesTreeObjects()
    {
        // Arrange: 40 identified tagged pages, so both trees have several nodes
        using var document = PdfDocument.Create();
        using var root = document.StructureBuilder.BeginElement(PdfStandardStructureType.Document);
        for (var index = 0; index < 40; index++)
        {
            var content = document.AddPage(PdfPageSize.A4).BeginContent();
            using var element = root.BeginChild(PdfStandardStructureType.P);
            element.Id = "id-" + index;
            using (content.Tag(element))
            {
                content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Text").EndText();
            }

            content.Finish();
        }

        root.End();
        PdfObject TreeRoot(string key) =>
            Assert.IsType<PdfDictionary>(document.Resolve(document.Catalog["StructTreeRoot"]))[key];

        // Act: save twice and once more
        _ = document.ToArray();
        var parentTree = TreeRoot("ParentTree");
        var idTree = TreeRoot("IDTree");
        var size = document.ToArray().Length;
        _ = document.ToArray();

        // Assert: the roots are the same objects, and the file does not grow
        Assert.Equal(parentTree, TreeRoot("ParentTree"));
        Assert.Equal(idTree, TreeRoot("IDTree"));
        Assert.Equal(size, document.ToArray().Length);
    }

    /// <summary>
    ///     Proves that page indexes are found by page dictionary and follow page edits.
    /// </summary>
    [Fact]
    public void PdfDocument_FindPageIndex_AfterPageEdit_FollowsNewOrder()
    {
        // Arrange: three pages
        using var document = PdfDocument.Create();
        for (var index = 0; index < 3; index++)
        {
            document.AddPage(PdfPageSize.Letter);
        }

        var last = document.Pages[2].Dictionary;
        var before = document.FindPageIndex(last);

        // Act: move the last page to the front
        document.MovePage(2, 0);
        var after = document.FindPageIndex(last);

        // Assert: the index follows the edit; an unknown dictionary is not a page
        Assert.Equal(2, before);
        Assert.Equal(0, after);
        Assert.Null(document.FindPageIndex([]));
    }

    /// <summary>
    ///     Proves that a damaged page tree does not make <see cref="PdfDocument.Pages"/> throw: the pages that can be
    ///     read are returned and what was skipped is in <see cref="PdfDocument.Issues"/>.
    /// </summary>
    [Fact]
    public void PdfDocument_Pages_DamagedTree_DoesNotThrowAndRecordsIssues()
    {
        // Arrange: a tree whose kids are a page, a dangling reference, the root again (a cycle), and a second page
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 9 0 R 2 0 R 4 0 R] /Count 3 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Object(4, "<< /Type /Page /Parent 2 0 R >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(data);

        // Act: read the pages and the issues
        var pages = document.Pages;
        var issues = document.Issues;

        // Assert: both pages are found; the skipped kid and the cycle are reported, in tree order
        Assert.Equal(2, pages.Count);
        Assert.Equal(2, document.PageCount);
        Assert.Equal(
            [PdfIssueKind.PageTreeCycle, PdfIssueKind.SkippedPageTreeNode],
            issues.Select(issue => issue.Kind));
        Assert.Equal(new PdfObjectId(2, 0), issues[0].ObjectId);
        Assert.Equal(1, issues[1].Count);
    }

    /// <summary>
    ///     Proves that a document whose catalog has no page tree has no pages instead of throwing, and reports a page
    ///     access failure.
    /// </summary>
    [Fact]
    public void PdfDocument_Pages_MissingPageTree_EmptyAndRecordsPageAccessFailure()
    {
        // Arrange: a catalog without /Pages
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(data);

        // Act: read the pages and the issues
        var count = document.PageCount;
        var issues = document.Issues;

        // Assert: no pages, the failure, and the loss of every page
        Assert.Equal(0, count);
        Assert.Equal(PdfIssueKind.PageAccessFailure, Assert.Single(issues, item => item.Kind == PdfIssueKind.PageAccessFailure).Kind);
        Assert.Single(issues, item => item.Code == PdfErrorCodes.PagesNoneRecoverable);
        Assert.Null(document.DeclaredPageCount);
    }

    /// <summary>
    ///     Proves that a clean document has no issues.
    /// </summary>
    [Fact]
    public void PdfDocument_Issues_CleanDocument_Empty()
    {
        // Arrange: a well-formed one-page document
        using var document = PdfDocument.Open(SimpleFile());

        // Act: read the issues and validate the pages
        var issues = document.Issues;
        var validated = document.ValidatePages();

        // Assert: nothing to report
        Assert.Empty(issues);
        Assert.Empty(validated);
    }

    /// <summary>
    ///     Proves that an object a repaired file defines twice is reported with its identity and both offsets.
    /// </summary>
    [Fact]
    public void PdfDocument_Issues_RepairedWithReplacedObject_ReportsReplacedObject()
    {
        // Arrange: no cross-reference data, and object 3 defined twice
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>")
            .Object(3, "(old)");
        var earlier = builder.ObjectOffsets[3];
        builder.Object(3, "(new)");
        var later = builder.ObjectOffsets[3];
        using var document = PdfDocument.Open(builder.Build());

        // Act: read the issues
        var issues = document.Issues;

        // Assert: one replaced-object issue naming the object and the offsets of both definitions
        Assert.True(document.IsRepaired);
        var issue = Assert.Single(issues);
        Assert.Equal(PdfIssueKind.ReplacedObject, issue.Kind);
        Assert.Equal(new PdfObjectId(3, 0), issue.ObjectId);
        Assert.Equal(earlier.ToString(CultureInfo.InvariantCulture), issue.Context["earlierOffset"]);
        Assert.Equal(later.ToString(CultureInfo.InvariantCulture), issue.Context["laterOffset"]);
    }

    /// <summary>
    ///     Proves that trailers naming the same root but disagreeing on <c>/Encrypt</c> are reported, with the
    ///     setting of the deciding trailer.
    /// </summary>
    [Fact]
    public void PdfDocument_Issues_TrailersDisagreeOnEncrypt_ReportsConflictingTrailers()
    {
        // Arrange: no cross-reference data; the first trailer names /Encrypt and the newest does not
        var data = PdfTestFileBuilder.Latin1(
            "%PDF-1.7\n" +
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n" +
            "2 0 obj\n<< /Type /Pages /Kids [] /Count 0 >>\nendobj\n" +
            "5 0 obj\n<< /Filter /Standard /V 1 /R 2 /O <0102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f20> " +
            "/U <b9317c04dee95da5dad9f8e94606bdb3bc98edca8855406d46702300303a3cee> /P -4 >>\nendobj\n" +
            "trailer\n<< /Size 6 /Root 1 0 R /Encrypt 5 0 R >>\n" +
            "trailer\n<< /Size 6 /Root 1 0 R >>\n");
        using var document = PdfDocument.Open(data);

        // Act: read the issues
        var issues = document.Issues;

        // Assert: one warning that says the encryption setting was ignored
        var issue = Assert.Single(issues);
        Assert.Equal(PdfIssueKind.ConflictingTrailers, issue.Kind);
        Assert.Equal(PdfIssueSeverity.Warning, issue.Severity);
        Assert.Equal("ignored", issue.Context["encrypt"]);
        Assert.False(document.IsEncrypted);
    }

    /// <summary>
    ///     Proves that replacements beyond the number recorded individually are summarized with a count.
    /// </summary>
    [Fact]
    public void PdfDocument_Issues_ManyReplacedObjects_SummarizesBeyondTheCap()
    {
        // Arrange: object 3 defined 150 times, 149 replacements
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [] /Count 0 >>");
        for (var index = 0; index < 150; index++)
        {
            builder.Object(3, "(v)");
        }

        using var document = PdfDocument.Open(builder.Build());

        // Act: read the issues
        var issues = document.Issues;

        // Assert: 100 individual issues and a summary of the other 49
        Assert.Equal(101, issues.Count);
        Assert.All(issues, issue => Assert.Equal(PdfIssueKind.ReplacedObject, issue.Kind));
        Assert.Equal(49, issues[^1].Count);
        Assert.Null(issues[^1].ObjectId);
    }

    /// <summary>
    ///     Proves that <see cref="PdfDocument.ValidatePages"/> reports dangling and non-stream <c>/Contents</c> entries
    ///     with the page, and that <see cref="PdfDocument.Issues"/> does not before the check.
    /// </summary>
    [Fact]
    public void PdfDocument_ValidatePages_DanglingAndNonStreamContents_RecordsInvalidPageContents()
    {
        // Arrange: page 0 lists a stream, a dangling reference, and a dictionary; page 1 has a dangling /Contents
        using var document = PdfDocument.Open(DamagedContentsFile());
        var before = document.Issues;

        // Act: validate the pages
        var issues = document.ValidatePages();

        // Assert: nothing before; three issues after, naming the page, the object, and the entry
        Assert.Empty(before);
        Assert.Equal(3, issues.Count);
        Assert.All(issues, issue => Assert.Equal(PdfIssueKind.InvalidPageContents, issue.Kind));
        Assert.Equal([0, 0, 1], issues.Select(issue => issue.PageIndex));
        Assert.Equal([new PdfObjectId(9, 0), new PdfObjectId(6, 0), new PdfObjectId(10, 0)], issues.Select(issue => issue.ObjectId));
        Assert.Equal(["1", "2", "0"], issues.Select(issue => issue.Context["entry"]));
        Assert.Equal(issues.Count, document.Issues.Count);
    }

    /// <summary>
    ///     Proves that validating the pages again returns the same issues and does not add any.
    /// </summary>
    [Fact]
    public void PdfDocument_ValidatePages_Idempotent()
    {
        // Arrange: a document with damaged content entries
        using var document = PdfDocument.Open(DamagedContentsFile());

        // Act: validate twice
        var first = document.ValidatePages();
        var second = document.ValidatePages();

        // Assert: the same issues, and the document reports them once
        Assert.Equal(first, second);
        Assert.Equal(3, document.Issues.Count);
    }

    /// <summary>
    ///     Proves that the page content check records at most the cap of issues and then one that says so.
    /// </summary>
    [Fact]
    public void PdfDocument_ValidatePages_ManyDamagedEntries_CappedWithLimitIssue()
    {
        // Arrange: one page whose /Contents lists 1005 dangling references
        var references = string.Join(' ', Enumerable.Repeat("99 0 R", 1005));
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, $"<< /Type /Page /Parent 2 0 R /Contents [{references}] >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(data);

        // Act: validate the pages
        var issues = document.ValidatePages();

        // Assert: 1000 content issues and the limit issue last
        Assert.Equal(1001, issues.Count);
        Assert.Equal(PdfIssueKind.InvalidPageContents, issues[999].Kind);
        Assert.Equal(PdfIssueKind.IssueLimitReached, issues[^1].Kind);
        Assert.Equal("PageContentIssues", issues[^1].LimitName);
    }

    /// <summary>
    ///     Proves that every source of an <c>Open</c> overload that takes options validates the pages when asked to,
    ///     so that the issues are available at once.
    /// </summary>
    /// <param name="source">The kind of source: path, array, memory, or stream.</param>
    [Theory]
    [InlineData("path")]
    [InlineData("array")]
    [InlineData("memory")]
    [InlineData("stream")]
    public void PdfDocument_Open_ValidatePagesOption_IssuesAvailable(string source)
    {
        // Arrange: a document with damaged content entries, and the options that validate
        var data = DamagedContentsFile();
        var options = new PdfOpenOptions { ValidatePages = true };
        using var workspace = ScratchDirectory.Create("pdfkit-test-");
        workspace.Scope.WriteFile("document.pdf", data);
        using var stream = new MemoryStream(data);

        // Act: open it from the source
        using var document = source switch
        {
            "path" => PdfDocument.Open(workspace.PathOf("document.pdf"), null, options),
            "array" => PdfDocument.Open(data, null, options),
            "memory" => PdfDocument.Open(new ReadOnlyMemory<byte>(data), null, options),
            _ => PdfDocument.Open(stream, null, options),
        };

        // Assert: the content issues are there without calling ValidatePages
        Assert.Equal(3, document.Issues.Count(issue => issue.Kind == PdfIssueKind.InvalidPageContents));
    }

    /// <summary>
    ///     Proves that options that do not ask for validation, and null options (the defaults), leave the content check
    ///     to the caller.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_DefaultOptionsOrNull_NoValidation()
    {
        // Arrange: a document with damaged content entries
        var data = DamagedContentsFile();
        using var stream = new MemoryStream(data);

        // Act: open with default options, and with null options
        using var explicitDefault = PdfDocument.Open(data, null, new PdfOpenOptions());
        using var fromNull = PdfDocument.Open(data, null, null);
        using var fromStream = PdfDocument.Open(stream, null, null);

        // Assert: no content issues until validated
        Assert.Empty(explicitDefault.Issues);
        Assert.Empty(fromNull.Issues);
        Assert.Empty(fromStream.Issues);
    }

    /// <summary>
    ///     Proves that the call shapes from before the options record (a path, bytes, memory, or stream, with or without
    ///     a null password, and the method groups) still compile and bind after the options became an optional
    ///     parameter of the same methods; the test is as much about compiling as about running.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_PreOptionsCallShapes_StillBind()
    {
        // Arrange: a document and the argument shapes that predate the options
        var data = SimpleFile();
        using var workspace = ScratchDirectory.Create("pdfkit-test-");
        workspace.Scope.WriteFile("document.pdf", data);
        var path = workspace.PathOf("document.pdf");
        using var stream = new MemoryStream(data);
        using var streamOnly = new MemoryStream(data);
        using var streamNamed = new MemoryStream(data);
        using var streamForGroup = new MemoryStream(data);

        // Act: the shapes that could have become ambiguous with a null or default argument
        using var fromPath = PdfDocument.Open(path, null);
        using var fromPathOnly = PdfDocument.Open(path);
        using var fromPathNamed = PdfDocument.Open(path, password: null);
        using var fromArray = PdfDocument.Open(data, null);
        using var fromMemory = PdfDocument.Open(new ReadOnlyMemory<byte>(data), null);
        using var fromStream = PdfDocument.Open(stream, null);
        using var fromStreamOnly = PdfDocument.Open(streamOnly);
        using var fromStreamNamed = PdfDocument.Open(streamNamed, password: null);
        Func<Stream, string?, PdfDocument> streamGroup = (source, password) => PdfDocument.Open(source, password);
        Func<string, string?, PdfDocument> pathGroup = (source, password) => PdfDocument.Open(source, password);

        // Assert: all of them opened the document, and the delegates over the password shapes work
        Assert.All(
            new[] { fromPath, fromPathOnly, fromPathNamed, fromArray, fromMemory, fromStream, fromStreamOnly, fromStreamNamed },
            document => Assert.Equal(1, document.PageCount));
        using var viaStreamGroup = streamGroup(streamForGroup, null);
        using var viaPathGroup = pathGroup(path, null);
        Assert.Equal(1, viaStreamGroup.PageCount);
        Assert.Equal(1, viaPathGroup.PageCount);
    }

    /// <summary>
    ///     Proves that the shared-buffer option behaves as asked: set, it reads the visible buffer in place; unset or
    ///     default, it copies; and it can be combined with page validation.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_ShareMemoryStreamBufferOption_SharesOnlyWhenSet()
    {
        // Arrange: two growable streams (visible buffers) holding the marker file
        using var sharedStream = new MemoryStream();
        sharedStream.Write(MarkerFile());
        sharedStream.Position = 0;
        using var copiedStream = new MemoryStream();
        copiedStream.Write(MarkerFile());
        copiedStream.Position = 0;
        var defaults = new PdfOpenOptions();

        // Act: open one with the option and one with the default options, then change both buffers
        using var shared = PdfDocument.Open(sharedStream, null, new PdfOpenOptions { ShareMemoryStreamBuffer = true, ValidatePages = true });
        using var copied = PdfDocument.Open(copiedStream, null, defaults);
        Assert.True(sharedStream.TryGetBuffer(out var sharedSegment));
        Assert.True(copiedStream.TryGetBuffer(out var copiedSegment));
        "BBBB"u8.CopyTo(sharedSegment.AsSpan()[sharedSegment.AsSpan().IndexOf("AAAA"u8)..]);
        "BBBB"u8.CopyTo(copiedSegment.AsSpan()[copiedSegment.AsSpan().IndexOf("AAAA"u8)..]);

        // Assert: only the shared document sees the change, the default is off, and the stream was left at its start
        Assert.False(defaults.ShareMemoryStreamBuffer);
        Assert.Equal("BBBB", Assert.IsType<PdfString>(shared.Resolve(shared.Catalog["Marker"])).ToText());
        Assert.Equal("AAAA", Assert.IsType<PdfString>(copied.Resolve(copied.Catalog["Marker"])).ToText());
        Assert.Equal(0, sharedStream.Position);
        Assert.True(sharedStream.CanRead);
    }

    /// <summary>
    ///     Proves that the default limits of the options are the limits of the library, that setting one leaves the
    ///     others, and that options with different limits are different values.
    /// </summary>
    [Fact]
    public void PdfOpenOptions_Limits_Defaults_AreTheLibraryLimits()
    {
        // Arrange / Act: the default options, and the options with one limit set
        var defaults = new PdfOpenOptions();
        var changed = defaults with { MaxParsedValues = 1000 };

        // Assert: the documented defaults
        Assert.Equal(16_777_216L, defaults.MaxParsedValues);
        Assert.Equal(536_870_912L, defaults.MaxObjectStreamCacheBytes);
        Assert.Equal(4_294_967_296L, defaults.MaxDecodedObjectStreamBytes);
        Assert.Equal(536_870_912L, defaults.MaxObjectStreamBytes);
        Assert.Equal(8_388_608, defaults.MaxCrossReferenceEntries);

        // Assert: one limit changed, the rest as they were, and the records differ
        Assert.Equal(1000L, changed.MaxParsedValues);
        Assert.Equal(defaults.MaxObjectStreamCacheBytes, changed.MaxObjectStreamCacheBytes);
        Assert.NotEqual(defaults, changed);
        Assert.Equal(defaults, new PdfOpenOptions());
    }

    /// <summary>
    ///     Proves that each limit is validated when it is set: the smallest and the largest documented values are
    ///     accepted, and one below the smallest or above the largest throws.
    /// </summary>
    /// <param name="limit">The name of the limit.</param>
    /// <param name="minimum">The smallest documented value.</param>
    /// <param name="maximum">The largest documented value.</param>
    [Theory]
    [InlineData("MaxParsedValues", 1L, 1_073_741_824L)]
    [InlineData("MaxObjectStreamCacheBytes", 0L, 17_179_869_184L)]
    [InlineData("MaxDecodedObjectStreamBytes", 0L, 274_877_906_944L)]
    [InlineData("MaxObjectStreamBytes", 1L, 2_000_000_000L)]
    [InlineData("MaxCrossReferenceEntries", 1L, 67_108_864L)]
    public void PdfOpenOptions_Limits_OutOfRange_ThrowsArgumentOutOfRangeException(string limit, long minimum, long maximum)
    {
        // Arrange / Act: set the boundaries of the range
        var atMinimum = WithLimit(limit, minimum);
        var atMaximum = WithLimit(limit, maximum);

        // Assert: the boundaries are accepted, and the values beyond them are refused
        Assert.NotNull(atMinimum);
        Assert.NotNull(atMaximum);
        Assert.Throws<ArgumentOutOfRangeException>(() => WithLimit(limit, minimum - 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => WithLimit(limit, maximum + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => WithLimit(limit, long.MinValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => WithLimit(limit, long.MaxValue));
    }

    /// <summary>
    ///     Proves that the limit on parsed values chosen in the options reaches the object store through every
    ///     overload: a document whose catalog holds 1000 numbers does not open under a limit of 500, opens under a
    ///     limit of 5000 and under the default, and the failure is reported as malformed input.
    /// </summary>
    /// <param name="source">The kind of source: path, array, memory, or stream.</param>
    [Theory]
    [InlineData("path")]
    [InlineData("array")]
    [InlineData("memory")]
    [InlineData("stream")]
    public void PdfDocument_Open_ParsedValueLimit_HostChoosesWhatOpens(string source)
    {
        // Arrange: a document with a large catalog entry, and a source for each overload
        var data = LargeCatalogFile(1000);
        using var workspace = ScratchDirectory.Create("pdfkit-test-");
        workspace.Scope.WriteFile("document.pdf", data);
        PdfDocument Open(PdfOpenOptions options)
        {
            using var stream = new MemoryStream(data);
            return source switch
            {
                "path" => PdfDocument.Open(workspace.PathOf("document.pdf"), null, options),
                "array" => PdfDocument.Open(data, null, options),
                "memory" => PdfDocument.Open(new ReadOnlyMemory<byte>(data), null, options),
                _ => PdfDocument.Open(stream, null, options),
            };
        }

        // Act / Assert: the lower limit refuses the document, the higher limit and the default open it
        Assert.Throws<PdfFormatException>(() => Open(new PdfOpenOptions { MaxParsedValues = 500 }));
        using var raised = Open(new PdfOpenOptions { MaxParsedValues = 5000 });
        using var defaults = Open(new PdfOpenOptions());
        Assert.Equal(1, raised.PageCount);
        Assert.Equal(1000, Assert.IsType<PdfArray>(raised.Catalog["Big"]).Count);
        Assert.Equal(1, defaults.PageCount);
    }

    /// <summary>
    ///     Proves that the object stream limits chosen in the options apply: a document whose catalog is in an object
    ///     stream does not open when the limit on one object stream or on all decodes is too small, and opens, reading
    ///     the same pages, with the defaults and with no cache.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_ObjectStreamLimits_HostChoosesWhatOpens()
    {
        // Arrange: a document whose catalog, page tree, and page are in one object stream
        var data = ObjectStreamFile();

        // Act: open with the defaults, with no cache, and with limits that are too small
        using var defaults = PdfDocument.Open(data, null, new PdfOpenOptions());
        using var uncached = PdfDocument.Open(data, null, new PdfOpenOptions { MaxObjectStreamCacheBytes = 0 });
        var streamTooSmall = Assert.Throws<PdfFormatException>(() => PdfDocument.Open(data, null, new PdfOpenOptions { MaxObjectStreamBytes = 10 }));
        var decodesTooSmall = Assert.Throws<PdfFormatException>(() => PdfDocument.Open(data, null, new PdfOpenOptions { MaxDecodedObjectStreamBytes = 0 }));

        // Assert: the defaults and the uncached document read the page, and the small limits refuse the document
        Assert.Equal(1, defaults.PageCount);
        Assert.Equal(1, uncached.PageCount);
        Assert.NotNull(streamTooSmall);
        Assert.NotNull(decodesTooSmall);
    }

    /// <summary>
    ///     Proves that the limit on the entries of a cross-reference section chosen in the options applies: a table
    ///     that defines more entries than the limit is rebuilt by repair, which the document reports, and a limit equal
    ///     to the entries, or the default, reads the table.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_CrossReferenceEntryLimit_RepairsWhenExceeded()
    {
        // Arrange: a well-formed file whose table has four entries (the free head and three objects)
        var data = SimpleFile();

        // Act: open with a limit below, at, and above the number of entries
        using var below = PdfDocument.Open(data, null, new PdfOpenOptions { MaxCrossReferenceEntries = 3 });
        using var at = PdfDocument.Open(data, null, new PdfOpenOptions { MaxCrossReferenceEntries = 4 });
        using var defaults = PdfDocument.Open(data, null, new PdfOpenOptions());

        // Assert: only the document that exceeds the limit is repaired, and all of them read the page
        Assert.True(below.IsRepaired);
        Assert.False(at.IsRepaired);
        Assert.False(defaults.IsRepaired);
        Assert.Equal([1, 1, 1], new[] { below.PageCount, at.PageCount, defaults.PageCount });
    }

    /// <summary>
    ///     Sets one limit of the options by name.
    /// </summary>
    /// <param name="limit">The name of the limit.</param>
    /// <param name="value">The value.</param>
    /// <returns>The options.</returns>
    private static PdfOpenOptions WithLimit(string limit, long value) => limit switch
    {
        "MaxParsedValues" => new PdfOpenOptions { MaxParsedValues = value },
        "MaxObjectStreamCacheBytes" => new PdfOpenOptions { MaxObjectStreamCacheBytes = value },
        "MaxDecodedObjectStreamBytes" => new PdfOpenOptions { MaxDecodedObjectStreamBytes = value },
        "MaxObjectStreamBytes" => new PdfOpenOptions { MaxObjectStreamBytes = value },
        _ => new PdfOpenOptions { MaxCrossReferenceEntries = (int)Math.Clamp(value, int.MinValue, int.MaxValue) },
    };

    /// <summary>
    ///     Builds a one-page file whose catalog holds an array of numbers.
    /// </summary>
    /// <param name="count">The number of numbers.</param>
    /// <returns>The file bytes.</returns>
    private static byte[] LargeCatalogFile(int count) =>
        new PdfTestFileBuilder()
            .Object(1, $"<< /Type /Catalog /Pages 2 0 R /Big [{string.Join(' ', Enumerable.Range(0, count))}] >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .ClassicXref("/Root 1 0 R")
            .Build();

    /// <summary>
    ///     Builds a one-page file whose catalog, page tree, and page are in one object stream.
    /// </summary>
    /// <returns>The file bytes.</returns>
    private static byte[] ObjectStreamFile() =>
        new PdfTestFileBuilder()
            .ObjectStream(
                5,
                (1, "<< /Type /Catalog /Pages 2 0 R >>"),
                (2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>"),
                (3, "<< /Type /Page /Parent 2 0 R >>"))
            .StreamXref(6, "/Root 1 0 R")
            .Build();

    /// <summary>
    ///     Proves that replacing an object discards the page tree issues and the content check, so that the tree is
    ///     walked again.
    /// </summary>
    [Fact]
    public void PdfDocument_Issues_AfterSetObject_WalkedAgain()
    {
        // Arrange: an intact document whose content has been checked
        using var document = PdfDocument.Open(SimpleFile());
        var before = document.ValidatePages();

        // Act: replace the page tree root with one that lists a dangling kid and a page
        document.SetObject(
            new PdfObjectId(2, 0),
            new PdfDictionary
            {
                [PdfNames.Type] = PdfNames.Pages,
                [PdfNames.Kids] = new PdfArray([new PdfReference(99, 0), new PdfReference(3, 0)]),
            });
        var after = document.Issues;

        // Assert: clean before; the skipped kid is reported afterwards
        Assert.Empty(before);
        Assert.Equal(PdfIssueKind.SkippedPageTreeNode, Assert.Single(after).Kind);
        Assert.Equal(1, document.PageCount);
    }

    /// <summary>
    ///     Proves that after a structural page edit the issues are found by walking the tree again.
    /// </summary>
    [Fact]
    public void PdfDocument_Issues_AfterPageEdit_WalksTreeAgain()
    {
        // Arrange: a new document with one page added
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.Letter);

        // Act: read the issues after the edit
        var issues = document.Issues;

        // Assert: the edited tree is clean
        Assert.Empty(issues);
        Assert.Equal(1, document.PageCount);
    }

    /// <summary>
    ///     Proves that a small valid file cut to 256 bytes, which keeps the page tree but loses every page, opens with
    ///     no pages and an <see cref="PdfIssueSeverity.Error"/> issue with the code <c>pages.none-recoverable</c>, with
    ///     the declared count of the tree, and that <see cref="PdfOpenOptions.ValidatePages"/> gives the same.
    /// </summary>
    [Fact]
    public void PdfDocument_Issues_TruncatedFileLosesEveryPage_ReportsNoneRecoverable()
    {
        // Arrange: a valid file whose page tree is at the start and whose only page is last, cut to 256 bytes
        var padding = new string(' ', 400);
        var file = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Stream(4, string.Empty, Encoding.ASCII.GetBytes(padding))
            .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] /Contents 4 0 R >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using (var intact = PdfDocument.Open(file))
        {
            Assert.Equal(1, intact.PageCount);
            Assert.Empty(intact.Issues);
        }

        // Act: open the cut file, plainly and with page validation
        var cut = file[..256];
        using var document = PdfDocument.Open(cut);
        using var validated = PdfDocument.Open(cut, null, new PdfOpenOptions { ValidatePages = true });

        // Assert: repaired, no page, and the loss is an Error next to the warning about the skipped kid
        Assert.True(document.IsRepaired);
        Assert.Empty(document.Pages);
        Assert.Equal(1, document.DeclaredPageCount);
        var issue = Assert.Single(document.Issues, item => item.Code == PdfErrorCodes.PagesNoneRecoverable);
        Assert.Equal(PdfIssueKind.PagesNotRecoverable, issue.Kind);
        Assert.Equal(PdfIssueSeverity.Error, issue.Severity);
        Assert.Equal(new PdfObjectId(2, 0), issue.ObjectId);
        Assert.Equal(1, issue.Count);
        Assert.Equal("1", issue.Context["declaredCount"]);
        Assert.Equal("1", issue.Context["kidCount"]);
        Assert.Contains(document.Issues, item => item.Kind == PdfIssueKind.SkippedPageTreeNode);
        Assert.Contains(validated.Issues, item => item.Code == PdfErrorCodes.PagesNoneRecoverable);
        Assert.Empty(validated.Pages);
    }

    /// <summary>
    ///     Proves that a text file cut before its page tree object (the catalog is readable but its <c>/Pages</c> entry
    ///     leads nowhere) opens with no pages and the <c>pages.none-recoverable</c> error next to the more specific
    ///     <c>page.access-failure</c>, and that the declared count is null because <c>/Count</c> cannot be read.
    /// </summary>
    [Fact]
    public void PdfDocument_Issues_FileCutBeforePageTree_ReportsNoneRecoverableWithNullDeclaredCount()
    {
        // Arrange: a text file cut just before the page tree object
        var file = SimpleTextFile();
        var cut = file[..IndexOf(file, "2 0 obj")];

        // Act
        using var document = PdfDocument.Open(cut);

        // Assert: no pages, both codes, no declared count
        Assert.Empty(document.Pages);
        Assert.Null(document.DeclaredPageCount);
        Assert.Contains(document.Issues, item => item.Code == PdfErrorCodes.PageAccessFailure);
        var issue = Assert.Single(document.Issues, item => item.Code == PdfErrorCodes.PagesNoneRecoverable);
        Assert.Equal(PdfIssueSeverity.Error, issue.Severity);
        Assert.Null(issue.Count);
    }

    /// <summary>
    ///     Proves that the page tree issues are never silent about a zero-page outcome: for every length a text file
    ///     is cut to, a document that opens with no pages has the <c>pages.none-recoverable</c> error, and the declared
    ///     count is null whenever the tree root cannot be read.
    /// </summary>
    [Fact]
    public void PdfDocument_Issues_EveryCutOfTextFile_ZeroPagesAlwaysReportNoneRecoverable()
    {
        // Arrange
        var file = SimpleTextFile();
        var opened = 0;
        var noPages = 0;

        // Act / Assert: cut the file at every length
        for (var length = 0; length < file.Length; length++)
        {
            PdfDocument document;
            try
            {
                document = PdfDocument.Open(file.AsMemory(..length));
            }
            catch (PdfException)
            {
                continue;
            }

            using (document)
            {
                opened++;
                if (document.Pages.Count > 0)
                {
                    Assert.DoesNotContain(document.Issues, item => item.Code == PdfErrorCodes.PagesNoneRecoverable);
                    continue;
                }

                noPages++;
                var lost = Assert.Single(document.Issues, item => item.Code == PdfErrorCodes.PagesNoneRecoverable);
                Assert.Equal(PdfIssueSeverity.Error, lost.Severity);
                if (document.Issues.Any(item => item.Code == PdfErrorCodes.PageAccessFailure))
                {
                    Assert.Null(document.DeclaredPageCount);
                }
            }
        }

        // The sweep reaches the zero-page outcome, and the intact file keeps its page
        Assert.True(opened > 0);
        Assert.True(noPages > 0);
    }

    /// <summary>
    ///     Proves that every issue message of the representative damaged documents reads cleanly: it starts with a
    ///     capital letter, ends with a period, has no doubled spaces and no placeholder that was not replaced, and
    ///     does not say a phrase of three or more words twice.
    /// </summary>
    [Fact]
    public void PdfDocument_Issues_DamagedDocuments_MessagesReadCleanly()
    {
        // Arrange: the text file cut at every length, files with damaged contents, a missing page tree, and a repaired
        // file that defines an object twice
        var messages = new List<string>();
        var file = SimpleTextFile();
        var files = new List<byte[]>
        {
            DamagedContentsFile(),
            new PdfTestFileBuilder().Object(1, "<< /Type /Catalog >>").ClassicXref("/Root 1 0 R").Build(),
            new PdfTestFileBuilder()
                .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
                .Object(2, "<< /Type /Pages /Kids [9 0 R] /Count 3 >>")
                .ClassicXref("/Root 1 0 R")
                .Build(),
            Encoding.Latin1.GetBytes(
                "%PDF-1.7\n1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n" +
                "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n" +
                "3 0 obj\n<< /Type /Page /Parent 2 0 R >>\nendobj\n" +
                "3 0 obj\n<< /Type /Page /Parent 2 0 R /Rotate 90 >>\nendobj\n"),
        };
        for (var length = 0; length < file.Length; length += 3)
        {
            files.Add(file[..length]);
        }

        // Act: collect the messages of every file that opens
        foreach (var bytes in files)
        {
            PdfDocument document;
            try
            {
                document = PdfDocument.Open(bytes);
            }
            catch (PdfException)
            {
                continue;
            }

            using (document)
            {
                messages.AddRange(document.ValidatePages().Select(issue => issue.Message));
            }
        }

        // Assert: the page loss and the access failure are among them, and every message reads cleanly
        Assert.Contains(messages, message => message.StartsWith("No page could be recovered", StringComparison.Ordinal));
        IssueMessageAssert.AllReadCleanly(messages);
    }

    /// <summary>
    ///     Proves that a document that is empty on purpose (a page tree with a count of zero or none and no kids) has
    ///     no <c>pages.none-recoverable</c> issue, and that a count without readable kids does.
    /// </summary>
    /// <param name="treeEntries">The entries of the page tree root.</param>
    /// <param name="expectedCount">The expected declared count.</param>
    /// <param name="expectedIssue">Whether the issue is expected.</param>
    [Theory]
    [InlineData("/Kids [] /Count 0", 0, false)]
    [InlineData("/Kids []", null, false)]
    [InlineData("/Count 0", 0, false)]
    [InlineData("/Kids [] /Count 3", 3, true)]
    [InlineData("/Kids [9 0 R] /Count 0", 0, true)]
    [InlineData("/Kids [9 0 R]", null, true)]
    [InlineData("/Kids [9 0 R] /Count -1", null, true)]
    [InlineData("/Kids [9 0 R] /Count 1.5", null, true)]
    [InlineData("/Kids [9 0 R] /Count (x)", null, true)]
    [InlineData("/Kids [9 0 R] /Count 99999999999", null, true)]
    [InlineData("/Kids [2 0 R] /Count 1", 1, true)]
    [InlineData("/Count -1", null, true)]
    [InlineData("/Kids [] /Count (x)", null, true)]
    [InlineData("/Kids [] /Count 8 0 R", null, true)]
    [InlineData("/Kids [] /Count null", null, false)]
    public void PdfDocument_Issues_EmptyOrUnrecoverableTree_ReportsOnlyLostPages(string treeEntries, int? expectedCount, bool expectedIssue)
    {
        // Arrange: a document whose page tree has no readable page
        var file = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, $"<< /Type /Pages {treeEntries} >>")
            .ClassicXref("/Root 1 0 R")
            .Build();

        // Act
        using var document = PdfDocument.Open(file);

        // Assert
        Assert.Empty(document.Pages);
        Assert.Equal(expectedCount, document.DeclaredPageCount);
        Assert.Equal(expectedIssue, document.Issues.Any(issue => issue.Code == PdfErrorCodes.PagesNoneRecoverable));
        if (expectedIssue)
        {
            Assert.Equal(PdfIssueSeverity.Error, document.Issues.Single(issue => issue.Code == PdfErrorCodes.PagesNoneRecoverable).Severity);
        }
    }

    /// <summary>
    ///     Proves that a document that has pages reports its declared count and no lost-page issue, that a new
    ///     document declares zero, and that the declared count follows an edit of the page tree.
    /// </summary>
    [Fact]
    public void PdfDocument_DeclaredPageCount_IntactAndEditedDocuments_FollowsRoot()
    {
        // Arrange and act: an intact file, and a new document that gains two pages
        using var intact = PdfDocument.Open(SimpleFile());
        using var created = PdfDocument.Create();
        var empty = created.DeclaredPageCount;
        created.AddPage(PdfPageSize.Letter);
        created.AddPage(PdfPageSize.Letter);

        // Assert
        Assert.Equal(intact.PageCount, intact.DeclaredPageCount);
        Assert.DoesNotContain(intact.Issues, issue => issue.Code == PdfErrorCodes.PagesNoneRecoverable);
        Assert.Equal(0, empty);
        Assert.Equal(2, created.DeclaredPageCount);
        Assert.Empty(created.Issues);
    }

    /// <summary>
    ///     Proves that the declared count refuses use after disposal, and never throws for a catalog without a page
    ///     tree.
    /// </summary>
    [Fact]
    public void PdfDocument_DeclaredPageCount_DisposedOrNoPageTree_ThrowsOrIsNull()
    {
        // Arrange: a document whose catalog has no page tree, and a disposed document
        var file = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var noTree = PdfDocument.Open(file);
        var disposed = PdfDocument.Open(SimpleFile());
        disposed.Dispose();

        // Act / Assert
        Assert.Null(noTree.DeclaredPageCount);
        Assert.Contains(noTree.Issues, issue => issue.Code == PdfErrorCodes.PagesNoneRecoverable);
        Assert.Throws<ObjectDisposedException>(() => disposed.DeclaredPageCount);
    }

    /// <summary>
    ///     Proves that the issue members refuse use after disposal.
    /// </summary>
    [Fact]
    public void PdfDocument_Issues_Disposed_ThrowsObjectDisposedException()
    {
        // Arrange: a disposed document
        var document = PdfDocument.Open(SimpleFile());
        document.Dispose();

        // Act / Assert: both members refuse
        Assert.Throws<ObjectDisposedException>(() => document.Issues);
        Assert.Throws<ObjectDisposedException>(() => document.ValidatePages());
    }

    /// <summary>
    ///     Proves that every extraction issue kind has the explicit numeric value that is never renumbered or reused.
    /// </summary>
    [Fact]
    public void PdfIssueKind_DocumentKinds_HaveExplicitValues()
    {
        // Assert: the values of the kinds added for document-level issues
        Assert.Equal(11, (int)PdfIssueKind.PageTreeCycle);
        Assert.Equal(12, (int)PdfIssueKind.SkippedPageTreeNode);
        Assert.Equal(13, (int)PdfIssueKind.InvalidPageContents);
        Assert.Equal(14, (int)PdfIssueKind.ReplacedObject);
        Assert.Equal(15, (int)PdfIssueKind.PageAccessFailure);
        Assert.Equal(23, (int)PdfIssueKind.ConflictingTrailers);
        Assert.Equal(26, (int)PdfIssueKind.PagesNotRecoverable);
        Assert.Equal(27, (int)PdfIssueKind.JavaScriptDefect);
        Assert.Equal(28, (int)PdfIssueKind.FileStructureRepaired);
        Assert.Equal("format.structure-repaired", PdfErrorCodes.FormatStructureRepaired);
        Assert.Equal(PdfErrorCodes.FormatStructureRepaired, new PdfIssue(PdfIssueKind.FileStructureRepaired, PdfIssueSeverity.Warning, "x").Code);
        Assert.Equal(29, (int)PdfIssueKind.EncryptionUnreadable);
        Assert.Equal("encryption.unreadable", PdfErrorCodes.EncryptionUnreadable);
        Assert.Equal(PdfErrorCodes.EncryptionUnreadable, new PdfIssue(PdfIssueKind.EncryptionUnreadable, PdfIssueSeverity.Error, "x").Code);
        Assert.Equal("javascript.defect", PdfErrorCodes.JavaScriptDefect);
        Assert.Equal(PdfErrorCodes.JavaScriptDefect, new PdfIssue(PdfIssueKind.JavaScriptDefect, PdfIssueSeverity.Warning, "x").Code);
    }

    /// <summary>
    ///     Builds a two-page file whose first page lists a stream, a dangling reference, and a dictionary in
    ///     <c>/Contents</c>, and whose second page has a dangling <c>/Contents</c>.
    /// </summary>
    /// <returns>The file bytes.</returns>
    private static byte[] DamagedContentsFile() =>
        new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents [5 0 R 9 0 R 6 0 R] >>")
            .Object(4, "<< /Type /Page /Parent 2 0 R /Contents 10 0 R >>")
            .Stream(5, string.Empty, Encoding.ASCII.GetBytes("q Q"))
            .Object(6, "<< /Not /AStream >>")
            .ClassicXref("/Root 1 0 R")
            .Build();

    /// <summary>
    ///     Builds an XMP packet with a Dublin Core title, wrapped in the packet processing instructions.
    /// </summary>
    /// <param name="title">The title.</param>
    /// <returns>The XML text.</returns>
    private static string XmpPacket(string title) =>
        "<?xpacket begin=\"\uFEFF\"?>\n" +
        "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
        "<rdf:Description rdf:about=\"\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\">" +
        $"<dc:title>{title}</dc:title></rdf:Description></rdf:RDF></x:xmpmeta>\n" +
        "<?xpacket end=\"w\"?>";

    /// <summary>
    ///     Follows a page's single Type0 font to the reference of its font program.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <returns>The reference to the <c>/FontFile2</c> stream.</returns>
    private static PdfReference FontFileReference(PdfDocument document, PdfPage page)
    {
        var fonts = document.Resolve<PdfDictionary>(page.Resources["Font"])!;
        var type0 = document.Resolve<PdfDictionary>(Assert.Single(fonts).Value)!;
        var cidFont = document.Resolve<PdfDictionary>(document.Resolve<PdfArray>(type0["DescendantFonts"])![0])!;
        var descriptor = document.Resolve<PdfDictionary>(cidFont["FontDescriptor"])!;
        return Assert.IsType<PdfReference>(descriptor["FontFile2"]);
    }

    /// <summary>
    ///     Gets the <c>/BaseFont</c> of the single font of a document's first page.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The font name.</returns>
    private static string FontName(PdfDocument document)
    {
        var fonts = document.Resolve<PdfDictionary>(document.Pages[0].Resources["Font"])!;
        return Assert.IsType<PdfName>(document.Resolve<PdfDictionary>(Assert.Single(fonts).Value)!["BaseFont"]).Value;
    }

    /// <summary>
    ///     Builds a well-formed single-page file whose page shows a line of text, with the page tree after the catalog
    ///     and before the page.
    /// </summary>
    /// <returns>The file bytes.</returns>
    private static byte[] SimpleTextFile() =>
        new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>")
            .Stream(4, string.Empty, Encoding.ASCII.GetBytes("BT /F1 12 Tf 72 720 Td (Hello) Tj ET"))
            .Object(5, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>")
            .ClassicXref("/Root 1 0 R")
            .Build();

    /// <summary>
    ///     Finds the first offset of an ASCII text in file bytes.
    /// </summary>
    /// <param name="file">The file bytes.</param>
    /// <param name="text">The text to find; must occur in the file.</param>
    /// <returns>The offset of the first occurrence.</returns>
    private static int IndexOf(byte[] file, string text)
    {
        var offset = file.AsSpan().IndexOf(Encoding.ASCII.GetBytes(text));
        Assert.True(offset >= 0);
        return offset;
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

    /// <summary>
    ///     Builds a one-page file whose catalog names a separate string object <c>(AAAA)</c> that is only read when
    ///     the catalog entry is resolved.
    /// </summary>
    /// <returns>The file data.</returns>
    private static byte[] MarkerFile() =>
        new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Marker 4 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Object(4, "(AAAA)")
            .ClassicXref("/Root 1 0 R")
            .Build();

    /// <summary>
    ///     Builds a classic file that holds object number <see cref="int.MaxValue"/> and declares the matching
    ///     <c>/Size</c>.
    /// </summary>
    /// <remarks>
    ///     Written by hand because the test file builder lists every number up to the highest in the first
    ///     table, which is not practical at the largest integer.
    /// </remarks>
    /// <returns>The file bytes.</returns>
    private static byte[] MaximumObjectNumberFile()
    {
        // The header and the three objects, recording where each starts
        var text = new StringBuilder("%PDF-1.7\n");
        var offsets = new List<int>();
        foreach (var (number, body) in new[]
                 {
                     (1, "<< /Type /Catalog /Pages 2 0 R >>"),
                     (2, "<< /Type /Pages /Kids [] /Count 0 >>"),
                     (int.MaxValue, "<< /Note 1 >>"),
                 })
        {
            offsets.Add(text.Length);
            text.Append(CultureInfo.InvariantCulture, $"{number} 0 obj\n{body}\nendobj\n");
        }

        // A table with two subsections: 0 to 2, and the largest number on its own
        var xref = text.Length;
        text.Append("xref\n0 3\n0000000000 65535 f \n");
        text.Append(CultureInfo.InvariantCulture, $"{offsets[0]:D10} 00000 n \n{offsets[1]:D10} 00000 n \n");
        text.Append(CultureInfo.InvariantCulture, $"{int.MaxValue} 1\n{offsets[2]:D10} 00000 n \n");
        text.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {int.MaxValue + 1L} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(text.ToString());
    }

    /// <summary>
    ///     Proves that the options records share one default instance each with the documented values, and refuse a
    ///     value outside its range when it is set.
    /// </summary>
    [Fact]
    public void PdfOptions_Defaults_AreSharedInstancesWithDocumentedValuesAndValidateWhenSet()
    {
        // Assert: the defaults are shared instances with the documented values
        Assert.Same(PdfOpenOptions.Default, PdfOpenOptions.Default);
        Assert.False(PdfOpenOptions.Default.ValidatePages);
        Assert.Equal((PdfSaveMode.Full, PdfCrossReferenceFormat.Table, true), (PdfSaveOptions.Default.Mode, PdfSaveOptions.Default.CrossReferenceFormat, PdfSaveOptions.Default.CompressStreams));
        Assert.Null(PdfEmbeddedFileOptions.Default.MediaType);
        Assert.Null(PdfImportOptions.Default.InsertIndex);
        Assert.Equal((256, 1_048_576), (PdfStructureReadOptions.Default.MaxDepth, PdfStructureReadOptions.Default.MaxNodes));
        Assert.Equal(0.9, PdfLogicalReadingOptions.Default.MinimumCoverage);

        // Assert: a value outside its range is refused when it is set
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfImportOptions { InsertIndex = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfImportOptions { StructureWrapper = (PdfStandardStructureType)9999 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfEmbeddedFileOptions { Relationship = (PdfAssociatedFileRelationship)99 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfStructureReadOptions { MaxDepth = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfStructureReadOptions { MaxNodes = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfLogicalReadingOptions { MinimumCoverage = 1.5 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfLogicalReadingOptions { MaxTextLength = -1 });
    }

    /// <summary>
    ///     Proves that setting the document language writes the catalog's <c>/Lang</c> as a text string, that it reads
    ///     back, that null removes it, and that a disposed document refuses the change.
    /// </summary>
    [Fact]
    public void PdfDocument_Language_Set_WritesAndRemovesCatalogEntry()
    {
        // Arrange: a new document without a language
        using var document = PdfDocument.Create();
        Assert.Null(document.Language);

        // Act: set the language, then remove it
        document.Language = "de-DE";
        var written = ((PdfString)document.Catalog["Lang"]).ToText();
        var readBack = document.Language;
        document.Language = null;

        // Assert: the entry is written and read back, and null removes it
        Assert.Equal(("de-DE", "de-DE"), (written, readBack));
        Assert.Null(document.Language);
        Assert.False(document.Catalog.ContainsKey("Lang"));
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => document.Language = "en");
    }

    /// <summary>
    ///     Proves that a document whose <c>/Encrypt</c> cannot be read opens with its pages, reports the problem as an
    ///     error issue, and says what it cannot do: the stream that needs decryption fails with the unreadable-encryption
    ///     code and is reported by the page check, the string stays as stored, the document is encrypted without details.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_EncryptUnreadable_ReportsPagesAndIssue()
    {
        // Arrange and act: open a document with a dangling /Encrypt and check its pages
        using var document = PdfDocument.Open(DecodingTestFiles.UnreadableEncryptDocument("99 0 R"));
        var contentIssues = document.ValidatePages();

        // Assert: the page and its size are available, and the issue is an error with its code and reason
        Assert.Equal(1, document.PageCount);
        Assert.Equal(new PdfRectangle(0, 0, 200, 50), document.Pages[0].MediaBox);
        var issue = Assert.Single(document.Issues, item => item.Kind == PdfIssueKind.EncryptionUnreadable);
        Assert.Equal(PdfIssueSeverity.Error, issue.Severity);
        Assert.Equal(PdfErrorCodes.EncryptionUnreadable, issue.Code);
        Assert.False(string.IsNullOrEmpty(issue.Context["reason"]));

        // Assert: the document is encrypted without details; the stream cannot be read and is reported, the string is raw
        Assert.True(document.IsEncrypted);
        Assert.Null(document.Encryption);
        var failure = Assert.Throws<PdfFormatException>(() => document.Pages[0].GetContentData());
        Assert.Equal(PdfErrorCodes.EncryptionUnreadable, failure.Code);
        Assert.Contains(contentIssues, item => item.Kind == PdfIssueKind.InvalidPageContents);
        Assert.Equal("Secret Title", Assert.IsType<PdfString>(Assert.IsType<PdfDictionary>(document.Resolve(document.Trailer["Info"]))["Title"]).ToText());
    }

    /// <summary>
    ///     Proves that a document whose encryption dictionary cannot be read is never written: no save mode or option
    ///     (not even removing the encryption) writes the ciphertext strings back as if they were plain text.
    /// </summary>
    /// <param name="mode">The save mode.</param>
    /// <param name="removeEncryption">Whether the options ask for a decrypted copy.</param>
    [Theory]
    [InlineData(PdfSaveMode.Full, false)]
    [InlineData(PdfSaveMode.Full, true)]
    [InlineData(PdfSaveMode.Incremental, false)]
    public void PdfDocument_Save_EncryptUnreadable_IsRefused(PdfSaveMode mode, bool removeEncryption)
    {
        // Arrange: an opened document with an unreadable encryption dictionary
        using var document = PdfDocument.Open(DecodingTestFiles.UnreadableEncryptDocument("99 0 R"));

        // Act / Assert: the save is refused with the encryption code, whatever the options
        var exception = Assert.Throws<PdfUnsupportedFeatureException>(
            () => document.ToArray(new PdfSaveOptions { Mode = mode, RemoveEncryption = removeEncryption }));
        Assert.Equal(PdfErrorCodes.EncryptionUnsupportedWrite, exception.Code);
    }

    /// <summary>
    ///     Proves that a document that only encrypts its embedded files with the authorization event <c>/EFOpen</c> (the
    ///     shape of the pdf.js file <c>auth-event-ef-open.pdf</c>) opens without a password, with its page and content
    ///     readable and the credential reported as not authenticated, while a wrong password is still refused.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_EfOpenWithoutPassword_OpensAndReportsNotAuthenticated()
    {
        // Arrange: the document with an EFOpen crypt filter, strings and streams in the clear
        var encryptor = PdfTestEncryptor.CreateAes256(6, "user", "owner", "Identity", "Identity", "StdCF", "EFOpen");
        var data = DecodingTestFiles.EmbeddedFileEncryptedDocument(encryptor, "secret contents"u8.ToArray());

        // Act: open without a password
        using var document = PdfDocument.Open(data);

        // Assert: the page and its content are readable, and the document says that nothing was authenticated
        Assert.Equal(1, document.PageCount);
        Assert.Equal(DecodingTestFiles.ContentText, Encoding.ASCII.GetString(document.Pages[0].GetContentData()));
        Assert.True(document.IsEncrypted);
        Assert.Equal(PdfEncryptionCredential.NotAuthenticated, document.Encryption!.Credential);
        Assert.Equal(PdfCryptMethod.None, document.Encryption.StreamMethod);
        Assert.Equal(PdfCryptMethod.AesV3, document.Encryption.EmbeddedFileMethod);

        // Assert: a password that is given and wrong is an error, not a deferral
        Assert.Throws<PdfPasswordException>(() => PdfDocument.Open(data, "wrong"));
    }

    /// <summary>
    ///     Proves that a version 4 RC4 document with a 40-bit key whose catalog and page tree are in an encrypted object
    ///     stream (the shape of the pdf.js files <c>issue19484_1.pdf</c> and <c>issue19484_2.pdf</c>) opens with the user
    ///     password, with one page and readable content. It fails when the short file key is not padded to 16 bytes.
    /// </summary>
    /// <param name="keyBits">The crypt filter key length in bits.</param>
    [Theory]
    [InlineData(40)]
    [InlineData(48)]
    public void PdfDocument_Open_Version4Rc4ShortKeyObjectStream_ReadsPageAndContent(int keyBits)
    {
        // Arrange: the encrypted object stream document of a short-key V4 RC4 encryption
        var encryptor = PdfTestEncryptor.CreateVersion4("V2", "user", "owner", keyBits: keyBits);
        var data = DecodingTestFiles.EncryptedObjectStreamDocument(encryptor);

        // Act: open it with the user password
        using var document = PdfDocument.Open(data, "user");

        // Assert: the page tree in the encrypted object stream and the encrypted content are read
        Assert.Equal(1, document.PageCount);
        Assert.Equal(DecodingTestFiles.ContentText, Encoding.ASCII.GetString(document.Pages[0].GetContentData()));
        Assert.True(document.IsEncrypted);
        Assert.Equal(keyBits, document.Encryption!.KeyLengthBits);
    }

    /// <summary>
    ///     Proves that a document whose cross-reference stream, object stream, and page content use the Brotli filter
    ///     opens, and the page content decodes (the shape of the pdf.js file <c>Brotli-Prototype-FileA.pdf</c>).
    /// </summary>
    /// <param name="withCrossReference">Whether the file has its cross-reference stream (otherwise it is repaired).</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PdfDocument_Open_BrotliStreams_ReadsPageAndContent(bool withCrossReference)
    {
        // Arrange: a document made of Brotli streams only
        var data = withCrossReference ? DecodingTestFiles.BrotliDocument() : DecodingTestFiles.BrotliDocumentWithoutXref();

        // Act: open it and read the page content
        using var document = PdfDocument.Open(data);

        // Assert: the page and its decoded content are available, and the file is as sound as a Flate one
        Assert.Equal(1, document.PageCount);
        Assert.Equal(DecodingTestFiles.ContentText, Encoding.ASCII.GetString(document.Pages[0].GetContentData()));
        Assert.Equal(withCrossReference, !document.IsRepaired);
    }

    /// <summary>
    ///     Proves that a page content stream that is damaged Brotli data yields the part decoded, as damaged Flate data
    ///     does, without failing the document.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_BrotliContentDamaged_ReadsPrefixWithoutFailing()
    {
        // Arrange: the content stream is a Brotli stream cut in half
        var original = new byte[20_000];
        new Random(3).NextBytes(original);
        var encoded = TestEncoders.BrotliCompress(original);
        using var document = PdfDocument.Open(DecodingTestFiles.BrotliContentPage(encoded[..(encoded.Length / 2)]));

        // Act: read the content
        var content = document.Pages[0].GetContentData();

        // Assert: a prefix of the original is returned
        Assert.NotEmpty(content);
        Assert.True(content.Length < original.Length);
        Assert.Equal(original[..content.Length], content);
    }

    /// <summary>
    ///     Proves that a Brotli page content stream that expands beyond the limit of the read is refused with the
    ///     decoded-size code, as a Flate one is.
    /// </summary>
    [Fact]
    public void PdfDocument_Open_BrotliContentBeyondLimit_ThrowsLimitError()
    {
        // Arrange: 4 MiB of zeros compress to a few bytes
        using var document = PdfDocument.Open(DecodingTestFiles.BrotliContentPage(TestEncoders.BrotliCompress(new byte[4 * 1024 * 1024])));

        // Act / Assert: reading the content with a 1 MiB limit is refused
        var exception = Assert.Throws<PdfFormatException>(() => document.Pages[0].GetContentData(1024 * 1024));
        Assert.Equal(PdfErrorCodes.LimitDecodedSize, exception.Code);
    }
}
