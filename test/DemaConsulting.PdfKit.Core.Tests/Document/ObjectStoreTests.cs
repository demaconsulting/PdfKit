using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the ObjectStore unit: <see cref="ObjectStore"/>.
/// </summary>
/// <remarks>
///     The store is the integration point of the parsing and security units, so it is tested over real file bytes
///     built with the independent <see cref="PdfTestFileBuilder"/> and encrypted with the independent
///     <see cref="PdfTestEncryptor"/>; nothing is mocked. Files whose cross-reference entries must be crafted by
///     hand end with a cross-reference stream written by <see cref="FinishWithStreamXref"/>.
/// </remarks>
public class ObjectStoreTests
{
    /// <summary>
    ///     A minimal catalog.
    /// </summary>
    private const string Catalog = "<< /Type /Catalog /Pages 2 0 R >>";

    /// <summary>
    ///     A minimal page tree root without pages.
    /// </summary>
    private const string Pages = "<< /Type /Pages /Kids [] /Count 0 >>";

    /// <summary>
    ///     The data of every stream in the chains built by <see cref="BuildLengthChain"/>.
    /// </summary>
    private static readonly byte[] ChainContent = "q Q"u8.ToArray();

    /// <summary>
    ///     Proves that a well-formed file opens from its cross-reference data and loads its objects.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_ClassicFile_FindsCatalogAndLoadsObjects()
    {
        // Arrange: a catalog, a page tree, and a string object
        var data = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .Object(3, "(three)")
            .ClassicXref("/Root 1 0 R")
            .Build();

        // Act: open the store and load the string
        var store = ObjectStore.Open(data, null);
        var value = store.GetObject(new PdfObjectId(3, 0));

        // Assert: the catalog, the object, one section, no repair, no encryption
        Assert.Equal(PdfNames.Catalog, store.Catalog[PdfNames.Type]);
        Assert.Equal("three", Assert.IsType<PdfString>(value).ToText());
        Assert.Single(store.Sections);
        Assert.False(store.IsRepaired);
        Assert.False(store.IsEncrypted);
        Assert.Equal(new PdfReference(1, 0), store.Trailer[PdfNames.Root]);
    }

    /// <summary>
    ///     Proves that a repaired file with a replaced object reports an internal repair note.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_RepairedFileWithReplacedObject_ReportsRepairNote()
    {
        // Arrange: no cross-reference data, and object 3 defined twice
        var data = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .Object(3, "(old)")
            .Object(3, "(new)")
            .Build();

        // Act: open the store, which repairs the file
        var store = ObjectStore.Open(data, null);

        // Assert: the later definition wins and one note says so
        Assert.True(store.IsRepaired);
        Assert.Equal("new", Assert.IsType<PdfString>(store.GetObject(new PdfObjectId(3, 0))).ToText());
        Assert.Contains("Object 3", Assert.Single(store.RepairNotes), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the replacement of a repaired file is also available in structured form, with the object and
    ///     both offsets.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_RepairedFileWithReplacedObject_ExposesStructuredReplacement()
    {
        // Arrange: no cross-reference data, and object 3 defined twice
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .Object(3, "(old)");
        var earlier = builder.ObjectOffsets[3];
        builder.Object(3, "(new)");

        // Act: open the store, which repairs the file
        var store = ObjectStore.Open(builder.Build(), null);

        // Assert: one structured replacement and nothing beyond the cap
        var replacement = Assert.Single(store.RepairReplacements);
        Assert.Equal(new PdfObjectId(3, 0), replacement.Id);
        Assert.Equal(earlier, replacement.EarlierOffset);
        Assert.Equal(builder.ObjectOffsets[3], replacement.LaterOffset);
        Assert.Equal(0, store.UnrecordedReplacements);
    }

    /// <summary>
    ///     Proves that a trailer whose <c>/Root</c> is a dictionary without a page tree (the shape of the pdf.js file
    ///     <c>issue9418.pdf</c>, where it is an information-like dictionary) is replaced by the catalog with a page tree
    ///     that the scan finds, and that the fallback is recorded.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_RootWithoutPages_UsesCatalogWithPagesFromScan()
    {
        // Arrange: a sound table whose root is object 1, while the catalog is object 2
        var data = LenientOpeningTestFiles.RootIsNotTheCatalog();

        // Act: open the store
        var store = ObjectStore.Open(data, null);

        // Assert: the catalog is object 2 and is the trailer's root, and the declared root is recorded
        Assert.True(store.IsRepaired);
        Assert.Equal(PdfNames.Catalog, store.Catalog[PdfNames.Type]);
        Assert.Equal(new PdfReference(2, 0), store.Trailer[PdfNames.Root]);
        Assert.Same(store.Catalog, store.GetObject(new PdfObjectId(2, 0)));
        Assert.False(store.CatalogIsSynthetic);
        var fallback = Assert.IsType<ObjectStore.RootFallbackInfo>(store.RootFallback);
        Assert.Equal(("catalog", "1 0 R", new PdfObjectId(2, 0)), (fallback.Fallback, fallback.DeclaredRoot, fallback.Chosen));
    }

    /// <summary>
    ///     Proves that a trailer naming generation 1 of the catalog, when the file has only generation 0 of it, is reported
    ///     as a fallback: the declared root is not the object chosen, although the object numbers agree.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_RootNamesOtherGenerationOfCatalog_RecordsFallback()
    {
        // Arrange: no cross-reference data; the trailer says 1 1 R, while the catalog is 1 0 obj
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 10 10] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Raw("trailer\n<< /Root 1 1 R >>\n")
            .Build();

        // Act: open the store
        var store = ObjectStore.Open(data, null);

        // Assert: the catalog is 1 0, and the declared 1 1 R is recorded as replaced
        Assert.Equal(new PdfReference(1, 0), store.Trailer[PdfNames.Root]);
        var fallback = Assert.IsType<ObjectStore.RootFallbackInfo>(store.RootFallback);
        Assert.Equal(("catalog", "1 1 R", new PdfObjectId(1, 0)), (fallback.Fallback, fallback.DeclaredRoot, fallback.Chosen));
    }

    /// <summary>
    ///     Proves that a file with no catalog at all, only the top of a page tree, gets a catalog made for it.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_RootWithoutPages_UsesTopLevelPagesNode()
    {
        // Arrange: a sound table whose root is object 1; the only page tree is object 3, which has no /Parent
        var data = LenientOpeningTestFiles.OnlyThePageTreeTop();

        // Act: open the store
        var store = ObjectStore.Open(data, null);

        // Assert: a made catalog names the page tree, and the fallback says so
        Assert.True(store.CatalogIsSynthetic);
        Assert.Equal(PdfNames.Catalog, store.Catalog[PdfNames.Type]);
        Assert.Equal(new PdfReference(3, 0), store.Catalog[PdfNames.Pages]);
        var fallback = Assert.IsType<ObjectStore.RootFallbackInfo>(store.RootFallback);
        Assert.Equal(("page-tree-root", "1 0 R", new PdfObjectId(3, 0)), (fallback.Fallback, fallback.DeclaredRoot, fallback.Chosen));
    }

    /// <summary>
    ///     Proves that a root without a page tree stays the root, with the table read from the file, when nothing better
    ///     exists, so that documents with a catalog without pages behave as before.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_RootWithoutPagesAndNoAlternative_KeepsRoot()
    {
        // Arrange: a catalog without /Pages and nothing else that could be a catalog or a page tree
        var data = LenientOpeningTestFiles.CatalogWithoutPagesAndNoAlternative();

        // Act: open the store
        var store = ObjectStore.Open(data, null);

        // Assert: the table of the file is used, the root is kept, and no fallback is recorded
        Assert.False(store.IsRepaired);
        Assert.Single(store.Sections);
        Assert.Equal(new PdfReference(1, 0), store.Trailer[PdfNames.Root]);
        Assert.Equal(PdfNames.Catalog, store.Catalog[PdfNames.Type]);
        Assert.False(store.RootHasPages);
        Assert.Null(store.RootFallback);
        Assert.False(store.CatalogIsSynthetic);
    }

    /// <summary>
    ///     Proves that the same holds for a file whose table has to be rebuilt: the root stays and nothing is recorded.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_RepairedRootWithoutPagesAndNoAlternative_KeepsRoot()
    {
        // Arrange: no cross-reference data, a catalog without /Pages, and a trailer that names it
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog >>")
            .Object(2, "(a string)")
            .Raw("trailer\n<< /Root 1 0 R >>\n")
            .Build();

        // Act: open the store
        var store = ObjectStore.Open(data, null);

        // Assert: the root is the catalog, with no fallback
        Assert.True(store.IsRepaired);
        Assert.Equal(new PdfReference(1, 0), store.Trailer[PdfNames.Root]);
        Assert.Null(store.RootFallback);
        Assert.False(store.CatalogIsSynthetic);
    }

    /// <summary>
    ///     Proves that a catalog stored in an object stream is found when the trailer names another dictionary.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_RootInObjectStream_FallsBackToCompressedCatalog()
    {
        // Arrange: the root is object 1; the catalog with the page tree is object 2, inside an object stream
        var data = LenientOpeningTestFiles.CompressedCatalog();

        // Act: open the store
        var store = ObjectStore.Open(data, null);

        // Assert: the compressed catalog is the root, and the fallback is recorded
        Assert.Equal(new PdfReference(2, 0), store.Trailer[PdfNames.Root]);
        Assert.Equal(PdfNames.Catalog, store.Catalog[PdfNames.Type]);
        Assert.Equal(new PdfReference(3, 0), store.Catalog[PdfNames.Pages]);
        Assert.Equal("catalog", Assert.IsType<ObjectStore.RootFallbackInfo>(store.RootFallback).Fallback);
    }

    /// <summary>
    ///     Proves that the top of a page tree stored in an object stream is found when there is no catalog.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_RootInObjectStream_FallsBackToCompressedPageTreeTop()
    {
        // Arrange: the root is object 1; the only page tree is object 3, inside an object stream
        var data = LenientOpeningTestFiles.CompressedPageTreeTop();

        // Act: open the store
        var store = ObjectStore.Open(data, null);

        // Assert: a made catalog names the compressed page tree
        Assert.True(store.CatalogIsSynthetic);
        Assert.Equal(new PdfReference(3, 0), store.Catalog[PdfNames.Pages]);
        Assert.Equal("page-tree-root", Assert.IsType<ObjectStore.RootFallbackInfo>(store.RootFallback).Fallback);
    }

    /// <summary>
    ///     Proves that a file with no cross-reference data and a Brotli object stream opens through the repair scan, which
    ///     decodes the object stream to find the catalog, the page tree, and the page.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_BrotliObjectStream_RepairedFile_OpensOnePage()
    {
        // Arrange: no cross-reference table; the catalog, page tree, and page are in a Brotli object stream
        var data = DecodingTestFiles.BrotliDocumentWithoutXref();

        // Act: open the store
        var store = ObjectStore.Open(data, null);

        // Assert: the store was rebuilt and the objects of the Brotli stream are readable
        Assert.True(store.IsRepaired);
        Assert.Equal(PdfNames.Catalog, store.Catalog[PdfNames.Type]);
        Assert.Equal(PdfNames.Pages, Assert.IsType<PdfDictionary>(store.GetObject(new PdfObjectId(2, 0)))[PdfNames.Type]);
    }

    /// <summary>
    ///     Proves that a trailer whose <c>/Encrypt</c> does not lead to a readable encryption dictionary (a dangling
    ///     reference, a number, a string object, a dictionary without its password entries, and a file whose cross-reference
    ///     data is damaged and whose dictionary object cannot be parsed, the shape of the pdf.js file
    ///     <c>PDFBOX-4352-0.pdf</c>) opens, reporting the document as encrypted without encryption details.
    /// </summary>
    /// <param name="scenario">The scenario, for the failure message.</param>
    /// <param name="data">The file bytes.</param>
    [Theory]
    [MemberData(nameof(UnreadableEncryptionFiles))]
    public void ObjectStore_Open_EncryptNotReadable_OpensWithUnreadableEncryption(string scenario, byte[] data)
    {
        // Act: open the store (without this leniency every one of these throws PdfFormatException)
        var store = ObjectStore.Open(data, null);

        // Assert: the document is encrypted with a recorded reason, no details, and a readable structure
        Assert.True(store.IsEncrypted, scenario);
        Assert.True(store.IsEncryptionUnreadable, scenario);
        Assert.NotEmpty(store.EncryptionProblem!);
        Assert.Null(store.Encryption);
        Assert.Equal(PdfNames.Catalog, store.Catalog[PdfNames.Type]);
        Assert.Equal(PdfNames.Pages, Assert.IsType<PdfDictionary>(store.GetObject(new PdfObjectId(2, 0)))[PdfNames.Type]);
    }

    /// <summary>
    ///     Gets the files of <see cref="ObjectStore_Open_EncryptNotReadable_OpensWithUnreadableEncryption"/>.
    /// </summary>
    public static TheoryData<string, byte[]> UnreadableEncryptionFiles =>
        new()
        {
            { "dangling reference", DecodingTestFiles.UnreadableEncryptDocument("99 0 R") },
            { "a number", DecodingTestFiles.UnreadableEncryptDocument("42") },
            { "a string object", DecodingTestFiles.UnreadableEncryptDocument("6 0 R") },
            { "a dictionary without password entries", DecodingTestFiles.UnreadableEncryptDocument("6 0 R", "<< /Filter /Standard /V 1 /R 2 >>") },
            { "an object the repair scan cannot parse", DecodingTestFiles.DamagedEncryptDictionaryWithoutXref() },
        };

    /// <summary>
    ///     Proves that nothing is passed off as decrypted while the encryption dictionary is unreadable: a stream is
    ///     refused with the unreadable-encryption code (and keeps failing), a string is returned as stored, and a
    ///     cross-reference stream, which is never encrypted, still loads.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_EncryptUnreadable_StreamThrowsAndStringsStayRaw()
    {
        // Arrange: a file with a plain content stream (object 4) and a string (object 5), and a dangling /Encrypt
        var store = ObjectStore.Open(DecodingTestFiles.UnreadableEncryptDocument("99 0 R"), null);
        var xrefStore = ObjectStore.Open(DecodingTestFiles.UnreadableEncryptWithXrefStream(), null);

        // Act: load the stream twice, the string, and the cross-reference stream
        var first = Assert.Throws<PdfFormatException>(() => store.GetObject(new PdfObjectId(4, 0)));
        var second = Assert.Throws<PdfFormatException>(() => store.GetObject(new PdfObjectId(4, 0)));
        var info = Assert.IsType<PdfDictionary>(store.GetObject(new PdfObjectId(5, 0)));
        var xref = xrefStore.GetObject(new PdfObjectId(7, 0));

        // Assert: the stream is refused each time with the code, the string is as stored, and the cross-reference stream loads
        Assert.Equal(PdfErrorCodes.EncryptionUnreadable, first.Code);
        Assert.Equal(PdfErrorCodes.EncryptionUnreadable, second.Code);
        Assert.Equal("Secret Title", Assert.IsType<PdfString>(info["Title"]).ToText());
        Assert.Equal(PdfNames.XRef, Assert.IsType<PdfStream>(xref).Dictionary[PdfNames.Type]);
    }

    /// <summary>
    ///     Proves that the leniency is not too broad: a wrong password for an encryption dictionary that can be read and a
    ///     security handler that is not supported still fail to open the document.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_ReadableEncryptionProblems_StillThrow()
    {
        // Arrange: a readable RC4 document, and a file whose /Encrypt names the public-key handler
        var encrypted = BuildEncryptedFile(PdfTestEncryptor.CreateRc4(3, 128, "user", "owner"));
        var publicKey = DecodingTestFiles.UnreadableEncryptDocument("6 0 R", "<< /Filter /Adobe.PubSec /V 4 /SubFilter /adbe.pkcs7.s5 >>");

        // Act / Assert: the wrong password and the unsupported handler are still exceptions
        Assert.Throws<PdfPasswordException>(() => ObjectStore.Open(encrypted, "wrong"));
        Assert.Throws<PdfUnsupportedFeatureException>(() => ObjectStore.Open(publicKey, null));
    }

    /// <summary>
    ///     Proves that a trailer root that is a direct dictionary naming a page tree is usable as it is, with no fallback
    ///     (the shape of the pdf.js file <c>issue9105_other.pdf</c>).
    /// </summary>
    [Fact]
    public void ObjectStore_Open_DirectRootDictionaryWithPages_IsKeptWithoutFallback()
    {
        // Arrange: a trailer whose /Root is a direct dictionary
        var data = LenientOpeningTestFiles.DirectRootDictionary();

        // Act: open the store
        var store = ObjectStore.Open(data, null);

        // Assert: the direct dictionary is the catalog, and nothing was replaced
        Assert.True(store.IsRepaired);
        Assert.Equal(new PdfReference(1, 0), store.Catalog[PdfNames.Pages]);
        Assert.Null(store.RootFallback);
        Assert.False(store.CatalogIsSynthetic);
    }

    /// <summary>
    ///     Proves that a file with a wrong page count and generation numbers that are out of range opens through the
    ///     repair scan, resolves the page that is written <c>3 18446744073709551616 obj</c> from the reference <c>3 0 R</c>,
    ///     and reports both clamps.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_OverflowingGenerationWithBadCount_ResolvesKidAndReportsClamp()
    {
        // Arrange: the shape of the pdf.js file poppler-85140-0.pdf
        var data = LenientOpeningTestFiles.BadCountAndOverflowingGeneration();

        // Act: open the store and load the page through its reference
        var store = ObjectStore.Open(data, null);
        var page = store.GetObject(new PdfObjectId(3, 0));

        // Assert: the page is found and both objects are reported with the generation as written
        Assert.True(store.IsRepaired);
        Assert.Equal(PdfNames.Page, Assert.IsType<PdfDictionary>(page)[PdfNames.Type]);
        Assert.Equal(
            ["18446744073709551616", "233245"],
            store.ClampedGenerations.Select(clamp => clamp.WrittenGeneration));
    }

    /// <summary>
    ///     Proves that a table that is read from the file notes a generation clamp when the object is loaded, once, and
    ///     that the count that tells a cached issue list to refresh changes with it.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_ClampedGenerationInSoundTable_NotesClampLazily()
    {
        // Arrange: a sound table, and an object that the catalog does not lead to, written with generation 70000
        var store = ObjectStore.Open(LenientOpeningTestFiles.ClampedGenerationInSoundTable(), null);
        var before = store.ClampedGenerationStamp;

        // Act: load the object twice, as a first and a repeated load
        var first = store.GetObject(new PdfObjectId(4, 0));
        var stampAfter = store.ClampedGenerationStamp;
        var second = store.GetObject(new PdfObjectId(4, 0));

        // Assert: the table was not repaired, the object loads as generation 0, and one clamp was noted once
        Assert.False(store.IsRepaired);
        Assert.Equal("four", Assert.IsType<PdfString>(first).ToText());
        Assert.Same(first, second);
        Assert.Equal(before + 1, stampAfter);
        Assert.Equal(stampAfter, store.ClampedGenerationStamp);
        var clamp = Assert.Single(store.ClampedGenerations);
        Assert.Equal(new PdfObjectId(4, 0), clamp.Id);
        Assert.Equal("70000", clamp.WrittenGeneration);
    }

    /// <summary>
    ///     Proves that an object is loaded once and the same instance is returned afterwards.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_RepeatedCalls_ReturnsCachedInstance()
    {
        // Arrange: a file with a dictionary object
        var data = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .Object(3, "<< /Key 1 >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        var store = ObjectStore.Open(data, null);

        // Act: load the object twice and change it in between
        var first = Assert.IsType<PdfDictionary>(store.GetObject(new PdfObjectId(3, 0)));
        first["Changed"] = PdfBoolean.True;
        var second = store.GetObject(new PdfObjectId(3, 0));

        // Assert: the same instance, with the change
        Assert.Same(first, second);
        Assert.True(first.ContainsKey("Changed"));
    }

    /// <summary>
    ///     Proves that free and missing object numbers and stale generations resolve to the null object.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_FreeMissingOrStaleGeneration_ReturnsNull()
    {
        // Arrange: a file with objects 1 to 3
        var data = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .Object(3, "(three)")
            .ClassicXref("/Root 1 0 R")
            .Build();
        var store = ObjectStore.Open(data, null);

        // Act: load the free head, a number beyond the table, and object 3 with the wrong generation
        var free = store.GetObject(new PdfObjectId(0, 65535));
        var missing = store.GetObject(new PdfObjectId(50, 0));
        var stale = store.GetObject(new PdfObjectId(3, 1));

        // Assert: all are the null object
        Assert.Same(PdfNull.Instance, free);
        Assert.Same(PdfNull.Instance, missing);
        Assert.Same(PdfNull.Instance, stale);
    }

    /// <summary>
    ///     Proves that objects stored in an object stream are loaded from the decoded stream.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_CompressedObjects_LoadsFromObjectStream()
    {
        // Arrange: a dictionary and a string compressed into object stream 5
        var data = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ObjectStream(5, (3, "<< /Type /Example >>"), (4, "(compressed)"))
            .StreamXref(6, "/Root 1 0 R")
            .Build();
        var store = ObjectStore.Open(data, null);

        // Act: load both compressed objects
        var dictionary = store.GetObject(new PdfObjectId(3, 0));
        var text = store.GetObject(new PdfObjectId(4, 0));

        // Assert: both objects
        Assert.Equal(new PdfName("Example"), Assert.IsType<PdfDictionary>(dictionary)[PdfNames.Type]);
        Assert.Equal("compressed", Assert.IsType<PdfString>(text).ToText());
    }

    /// <summary>
    ///     Proves that an object missing from its object stream is found in the stream that one extends.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_ObjectInExtendedStream_FollowsExtends()
    {
        // Arrange: object 3 lives in stream 5, but its entry names stream 7, which extends stream 5
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ObjectStream(5, (3, "(found by extends)"))
            .ObjectStream(7, "/Extends 5 0 R", (8, "(other)"));
        var data = FinishWithStreamXref(
            builder,
            9,
            "/Root 1 0 R",
            InUse(builder, 1),
            InUse(builder, 2),
            (3, 2, 7, 0),
            InUse(builder, 5),
            InUse(builder, 7));
        var store = ObjectStore.Open(data, null);

        // Act: load object 3
        var value = store.GetObject(new PdfObjectId(3, 0));

        // Assert: the object from the extended stream
        Assert.Equal("found by extends", Assert.IsType<PdfString>(value).ToText());
    }

    /// <summary>
    ///     Proves that an object whose entry points at the wrong offset is found by scanning the file.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_WrongOffset_FallsBackToScan()
    {
        // Arrange: the entry of object 3 points into the header
        var data = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .Object(3, "(three)")
            .ClassicXref("/Root 1 0 R", new PdfTestXrefOptions { OffsetOverrides = new Dictionary<int, long> { [3] = 2 } })
            .Build();
        var store = ObjectStore.Open(data, null);
        var repairedBefore = store.IsRepaired;

        // Act: load object 3
        var value = store.GetObject(new PdfObjectId(3, 0));

        // Assert: the object was found and the store now reports a repair
        Assert.False(repairedBefore);
        Assert.Equal("three", Assert.IsType<PdfString>(value).ToText());
        Assert.True(store.IsRepaired);
    }

    /// <summary>
    ///     Proves that when a readable but wrong cross-reference table needs per-object repair while the store is
    ///     opened, a later trailer for the same root without <c>/Encrypt</c> is preferred over the table's trailer.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_WrongOffsetsAndLaterTrailerWithoutEncrypt_UsesScanWithoutEncryption()
    {
        // Arrange: the issue's file: the table's trailer names /Encrypt, a bare trailer for the same root follows
        const string objects =
            "%PDF-1.7\n" +
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n" +
            "2 0 obj\n<< /Type /Pages /Kids [] /Count 0 >>\nendobj\n" +
            "5 0 obj\n<< /Filter /Standard /V 1 /R 2 /O <2055C756C72E1AD702608E8196ACAD447AD32D17CFF583235F6DD15FED7DAB67> " +
            "/U <ADDF9B12364980BC9F7B53B24C9C804C6078666D88B05B9F78C94907DCF0AEBD> /P -3904 >>\nendobj\n";
        var data = PdfTestFileBuilder.Latin1(
            objects +
            "xref\n0 6\n0000000000 65535 f \n0000000058 00000 n \n0000000058 00000 n \n0000000058 00000 n \n" +
            "0000000058 00000 n \n0000000058 00000 n \n" +
            "trailer\n<< /Size 6 /Root 1 0 R /Encrypt 5 0 R /ID [<C0C1C2C3C4C5C6C7C8C9CACBCCCDCECF> <C0C1C2C3C4C5C6C7C8C9CACBCCCDCECF>] >>\n" +
            $"startxref\n{objects.Length}\n%%EOF\n" +
            "trailer\n<< /Size 6 /Root 1 0 R >>\n");
        // Act: open the store
        var store = ObjectStore.Open(data, null);

        // Assert: repaired and plain, with the disagreement recorded
        Assert.True(store.IsRepaired);
        Assert.False(store.IsEncrypted);
        Assert.True(store.HasConflictingEncrypt);
        Assert.False(store.Trailer.ContainsKey(PdfNames.Encrypt));
    }

    /// <summary>
    ///     Proves that when the table's offsets are wrong, a scan whose trailer for the same root names another
    ///     encryption dictionary (not merely none) overrules the table's, and the disagreement is recorded.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_WrongOffsetsAndLaterTrailerWithOtherEncrypt_UsesScanEncryption()
    {
        // Arrange: the table's trailer names encryption dictionary 5, a later trailer for the root names 6
        var data = BuildWrongOffsetFile(
            "/Encrypt 5 0 R",
            "trailer\n<< /Size 7 /Root 1 0 R /Encrypt 6 0 R /ID [<C0C1C2C3C4C5C6C7C8C9CACBCCCDCECF> <C0C1C2C3C4C5C6C7C8C9CACBCCCDCECF>] >>\n",
            3);

        // Act: open the store
        var store = ObjectStore.Open(data, null);

        // Assert: repaired, encrypted with the scan's dictionary, and the disagreement recorded
        Assert.True(store.IsRepaired);
        Assert.True(store.IsEncrypted);
        Assert.Equal(6, Assert.IsType<PdfReference>(store.Trailer.Get(PdfNames.Encrypt)).Id.Number);
        Assert.True(store.HasConflictingEncrypt);
    }

    /// <summary>
    ///     Proves that the encryption is chosen before any object is decrypted: when the catalog and the
    ///     encryption dictionary load at their offsets and only a later object has a wrong offset, a later trailer
    ///     without <c>/Encrypt</c> still decides, so the object recovered by the scan is not decrypted into garbage.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_WrongOffsetOfLaterObjectAndLaterTrailerWithoutEncrypt_ReadsRecoveredObjectPlain()
    {
        // Arrange: only object 3 has a wrong offset, and a bare trailer for the same root follows
        var data = BuildWrongOffsetFile("/Encrypt 5 0 R", "trailer\n<< /Size 7 /Root 1 0 R >>\n", 3);

        // Act: open the store, then load the object with the wrong offset
        var store = ObjectStore.Open(data, null);
        var page = store.GetObject(new PdfObjectId(3, 0));

        // Assert: plain, the recovered object intact, and the disagreement recorded
        Assert.False(store.IsEncrypted);
        Assert.True(store.HasConflictingEncrypt);
        Assert.Equal(new PdfName("Page"), Assert.IsType<PdfDictionary>(page).Get(PdfNames.Type));
    }

    /// <summary>
    ///     Proves that when the table's offsets are wrong and the scan decides the same encryption, the file's table
    ///     stays in use, and an older trailer without <c>/Encrypt</c> is still recorded as a disagreement.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_WrongOffsetsAndOlderTrailerWithoutEncrypt_KeepsTableAndRecordsConflict()
    {
        // Arrange: a bare trailer for the root comes first, then the table's trailer and a final one with /Encrypt
        var encrypt = "/Encrypt 5 0 R /ID [<C0C1C2C3C4C5C6C7C8C9CACBCCCDCECF> <C0C1C2C3C4C5C6C7C8C9CACBCCCDCECF>]";
        var data = BuildWrongOffsetFile(
            "/Encrypt 5 0 R",
            $"trailer\n<< /Size 7 /Root 1 0 R {encrypt} >>\n",
            3,
            "trailer\n<< /Size 7 /Root 1 0 R >>\n");

        // Act: open the store
        var store = ObjectStore.Open(data, null);

        // Assert: still encrypted with the table's dictionary, and the disagreement recorded
        Assert.True(store.IsEncrypted);
        Assert.Equal(5, Assert.IsType<PdfReference>(store.Trailer.Get(PdfNames.Encrypt)).Id.Number);
        Assert.True(store.HasConflictingEncrypt);
    }

    /// <summary>
    ///     Proves that a well-formed encrypted file is opened with its own table and reports no disagreement.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_EncryptedFileWithCorrectOffsets_KeepsTableWithoutConflict()
    {
        // Arrange: the same file with every offset correct and a bare trailer after it
        var data = BuildWrongOffsetFile("/Encrypt 5 0 R", "trailer\n<< /Size 7 /Root 1 0 R >>\n", 0);

        // Act: open the store
        var store = ObjectStore.Open(data, null);

        // Assert: encrypted, not repaired, and no disagreement is looked for
        Assert.True(store.IsEncrypted);
        Assert.False(store.IsRepaired);
        Assert.False(store.HasConflictingEncrypt);
    }

    /// <summary>
    ///     Proves that an object that cannot be parsed at its entry or anywhere else is reported.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_DamagedObject_ThrowsPdfFormatException()
    {
        // Arrange: object 3 is an unterminated dictionary at its correct offset
        var data = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .Object(3, "<< /Key [1 2")
            .ClassicXref("/Root 1 0 R")
            .Build();
        var store = ObjectStore.Open(data, null);

        // Act / Assert: loading the object is reported as malformed
        Assert.Throws<PdfFormatException>(() => store.GetObject(new PdfObjectId(3, 0)));
    }

    /// <summary>
    ///     Proves that an object whose load failed fails again at once, keeping the first error as the cause, and
    ///     that an object stream that cannot be opened is remembered the same way.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_FailedLoads_FailAgainWithFirstError()
    {
        // Arrange: a damaged object 3, and objects 6 and 7 inside object stream 5, whose header is invalid
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .Object(3, "<< /Key [1 2")
            .Stream(5, "/Type /ObjStm /N 2 /First 8", Encoding.ASCII.GetBytes("no pairs(six) (seven)"));
        var data = FinishWithStreamXref(
            builder,
            9,
            "/Root 1 0 R",
            InUse(builder, 1),
            InUse(builder, 2),
            InUse(builder, 3),
            InUse(builder, 5),
            (6, 2, 5, 0),
            (7, 2, 5, 1));
        var store = ObjectStore.Open(data, null);

        // Act: load each failing object twice, and the second object of the broken object stream
        var first = Assert.Throws<PdfFormatException>(() => store.GetObject(new PdfObjectId(3, 0)));
        var again = Assert.Throws<PdfFormatException>(() => store.GetObject(new PdfObjectId(3, 0)));
        var streamFirst = Assert.Throws<PdfFormatException>(() => store.GetObject(new PdfObjectId(6, 0)));
        var streamAgain = Assert.Throws<PdfFormatException>(() => store.GetObject(new PdfObjectId(7, 0)));

        // Assert: the repeated requests carry the first errors as their causes
        Assert.Same(first, again.InnerException);
        Assert.Same(streamFirst, streamAgain.InnerException);
    }

    /// <summary>
    ///     Proves that an object stream entry naming an object that is not a stream is remembered, so every later
    ///     request carries the first failure as its cause.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_ObjectStreamIsNotAStream_FailsAgainWithFirstError()
    {
        // Arrange: objects 6 and 7 are listed in "object stream" 5, which is a plain string object
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .Object(5, "(not a stream)");
        var data = FinishWithStreamXref(
            builder,
            9,
            "/Root 1 0 R",
            InUse(builder, 1),
            InUse(builder, 2),
            InUse(builder, 5),
            (6, 2, 5, 0),
            (7, 2, 5, 1));
        var store = ObjectStore.Open(data, null);

        // Act: load both compressed objects
        var first = Assert.Throws<PdfFormatException>(() => store.GetObject(new PdfObjectId(6, 0)));
        var again = Assert.Throws<PdfFormatException>(() => store.GetObject(new PdfObjectId(7, 0)));

        // Assert: the repeated request carries the first error as its cause
        Assert.Same(first, again.InnerException);
    }

    /// <summary>
    ///     Proves that a long chain of streams, each with its <c>/Length</c> referring to the next stream, is read
    ///     without exhausting the stack: loads nested deeper than the limit are refused, so the parser finds the
    ///     end of those streams by searching for <c>endstream</c>.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact(Timeout = 30_000)]
    public async Task ObjectStore_GetObject_IndirectLengthChainBeyondLimit_FallsBackWithoutStackOverflow()
    {
        // Arrange: 5000 streams, stream n with /Length n+1 0 R, the last with a direct length
        const int first = 3;
        const int count = 5000;
        const int last = first + count - 1;
        var content = Encoding.ASCII.GetBytes("q Q");
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages);
        for (var number = first; number <= last; number++)
        {
            var length = number == last ? null : string.Create(CultureInfo.InvariantCulture, $"{number + 1} 0 R");
            builder.Stream(number, string.Empty, content, length);
        }

        var data = builder.ClassicXref("/Root 1 0 R").Build();
        var store = ObjectStore.Open(data, null);

        // Act: load the head of the chain on a worker, so a hang fails the test, then every other stream
        var head = await Task.Run(() => store.GetObject(new PdfObjectId(first, 0)), TestContext.Current.CancellationToken);
        var all = Enumerable.Range(first, count).Select(number => store.GetObject(new PdfObjectId(number, 0))).ToList();

        // Assert: every stream is read with its own data
        Assert.Equal(content, Assert.IsType<PdfStream>(head).EncodedData.ToArray());
        Assert.All(all, value => Assert.Equal(content, Assert.IsType<PdfStream>(value).EncodedData.ToArray()));
    }

    /// <summary>
    ///     Proves that a chain of streams whose <c>/Length</c> refers to the next stream, with every
    ///     cross-reference offset wrong so that each load falls back to a scan of the file, is read on a thread
    ///     with a 256 KB stack.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_LengthChainWithWrongOffsetsOnSmallStack_ReadsEveryStream()
    {
        // Arrange: 5000 chained streams whose cross-reference offsets are all 3 bytes too far
        const int count = 5000;
        var data = BuildLengthChain(count, offsetError: 3);
        List<PdfObject> values = [];

        // Act: open the store and load every stream, head first, on a small-stack thread
        var failure = StackTestRunner.RunOnSmallStack(() =>
        {
            var store = ObjectStore.Open(data, null);
            values.AddRange(Enumerable.Range(3, count).Select(number => store.GetObject(new PdfObjectId(number, 0))));
        });

        // Assert: no failure, and every stream is read with its own data
        Assert.Null(failure);
        Assert.Equal(count, values.Count);
        Assert.All(values, value => Assert.Equal(ChainContent, Assert.IsType<PdfStream>(value).EncodedData.ToArray()));
    }

    /// <summary>
    ///     Proves that a chain of object streams whose <c>/N</c> refers to an object in the next object stream
    ///     reports the objects it cannot reach with PDF exceptions only, on a thread with a 256 KB stack.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_CountChainOnSmallStack_ReportsOnlyPdfExceptions()
    {
        // Arrange: 1000 object streams, each holding one object and counting its objects with the next one
        const int count = 1000;
        var data = BuildCountChain(count, throughExtends: false);
        var results = new List<bool>();

        // Act: load every object of the chain, head first, on a small-stack thread
        var failure = StackTestRunner.RunOnSmallStack(() => results.AddRange(LoadEach(data, 3, count)));

        // Assert: no other exception escaped; the head is beyond the limits and the tail loads
        Assert.Null(failure);
        Assert.Equal(count, results.Count);
        Assert.False(results[0]);
        Assert.True(results[^1]);
    }

    /// <summary>
    ///     Proves that a chain of object streams whose <c>/N</c> refers to the next stream, and whose objects are
    ///     only found by following <c>/Extends</c>, reports the objects it cannot reach with PDF exceptions only,
    ///     on a thread with a 256 KB stack.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_ExtendsAndCountChainOnSmallStack_ReportsOnlyPdfExceptions()
    {
        // Arrange: 1000 object streams, each counting its objects with the next one and extending it
        const int count = 1000;
        var data = BuildCountChain(count, throughExtends: true);
        var results = new List<bool>();

        // Act: load every object of the chain, head first, on a small-stack thread
        var failure = StackTestRunner.RunOnSmallStack(() => results.AddRange(LoadEach(data, 3, count)));

        // Assert: no other exception escaped; the head is beyond the limits and the tail loads
        Assert.Null(failure);
        Assert.Equal(count, results.Count);
        Assert.False(results[0]);
        Assert.True(results[^1]);
    }

    /// <summary>
    ///     Proves that a load is refused with a <see cref="PdfFormatException"/> when the calling thread's stack is
    ///     nearly exhausted, and that the refusal is not remembered: the same object loads on a normal stack.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_StackNearlyExhausted_RefusesWithoutRemembering()
    {
        // Arrange: a file with a string object
        var data = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .Object(3, "(three)")
            .ClassicXref("/Root 1 0 R")
            .Build();
        var store = ObjectStore.Open(data, null);

        // Act: load the object with the stack nearly exhausted, then again normally
        var refusal = StackTestRunner.RunWithStackExhausted(() => store.GetObject(new PdfObjectId(3, 0)));
        var value = store.GetObject(new PdfObjectId(3, 0));

        // Assert: the first load was refused, the second loaded the object
        Assert.IsType<PdfFormatException>(refusal);
        Assert.Equal("three", Text(value));
    }

    /// <summary>
    ///     Proves that an object whose load failed only because a nested load was refused is not remembered: it
    ///     loads when requested less deeply, and the head of the chain loads once the rest is cached.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_ObjectInsideRefusedChain_LoadsWhenRequestedLessDeeply()
    {
        // Arrange: 40 object streams, each counting its objects with an object of the next, deeper than the limit
        const int count = 40;
        var store = ObjectStore.Open(BuildCountChain(count, throughExtends: false), null);

        // Act: load the head (refused deep inside), then an object in the middle, then the head again
        var head = Assert.Throws<PdfFormatException>(() => store.GetObject(new PdfObjectId(3, 0)));
        var middle = store.GetObject(new PdfObjectId(3 + 20, 0));
        var headAgain = store.GetObject(new PdfObjectId(3, 0));

        // Assert: the head failed at first; the middle object and then the head itself loaded
        Assert.NotNull(head);
        Assert.Equal(1, Assert.IsType<PdfInteger>(middle).Value);
        Assert.Equal(1, Assert.IsType<PdfInteger>(headAgain).Value);
    }

    /// <summary>
    ///     Proves that the values parsed for a document are limited: an object that would exceed the budget is
    ///     reported as malformed and its values are returned, so smaller objects still load, and the objects
    ///     loaded together cannot exceed the budget either.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_ParsedValuesBeyondBudget_ThrowsPdfFormatException()
    {
        // Arrange: a compressed array of 2000 values, a small compressed array, and three direct arrays of 400
        // values, opened with a budget of 1000 values
        var zeros = (int count) => "[" + string.Join(' ', Enumerable.Repeat("0", count)) + "]";
        var data = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ObjectStream(5, (3, zeros(2000)), (4, "[1 2 3]"))
            .Object(6, zeros(400))
            .Object(7, zeros(400))
            .Object(8, zeros(400))
            .StreamXref(9, "/Root 1 0 R")
            .Build();
        var store = OpenWithLimits(data, parsedValues: 1000);

        // Act: load the large array, the small one, and the three direct arrays in turn
        var large = Assert.Throws<PdfFormatException>(() => store.GetObject(new PdfObjectId(3, 0)));
        var small = store.GetObject(new PdfObjectId(4, 0));
        var sixth = store.GetObject(new PdfObjectId(6, 0));
        var seventh = store.GetObject(new PdfObjectId(7, 0));
        var eighth = Assert.Throws<PdfFormatException>(() => store.GetObject(new PdfObjectId(8, 0)));

        // Assert: the large array and the third direct array exceed the budget, which is never exceeded
        Assert.Contains("resource limit", large.Message, StringComparison.Ordinal);
        Assert.Equal(3, Assert.IsType<PdfArray>(small).Count);
        Assert.Equal(400, Assert.IsType<PdfArray>(sixth).Count);
        Assert.Equal(400, Assert.IsType<PdfArray>(seventh).Count);
        Assert.NotNull(eighth);
        Assert.InRange(store.ParsedValues, 2 * 401, 1000);
        Assert.Throws<ArgumentOutOfRangeException>(
            () => OpenWithLimits(data, parsedValues: -1));
    }

    /// <summary>
    ///     Proves that object streams are kept in the cache only within the cache budget, and that objects in
    ///     streams beyond the budget are still loaded.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_ObjectStreamsBeyondCacheBudget_LoadsWithoutCaching()
    {
        // Arrange: two object streams, opened once with the default budget and once with no budget
        var data = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ObjectStream(5, (3, "(three)"), (4, "(four)"))
            .ObjectStream(7, (6, "(six)"))
            .StreamXref(8, "/Root 1 0 R")
            .Build();
        var cached = ObjectStore.Open(data, null);
        var uncached = OpenWithLimits(data, cacheBytes: 0);

        // Act: load every compressed object from both stores
        var numbers = new[] { 3, 4, 6 };
        var cachedTexts = numbers.Select(number => Text(cached.GetObject(new PdfObjectId(number, 0)))).ToList();
        var uncachedTexts = numbers.Select(number => Text(uncached.GetObject(new PdfObjectId(number, 0)))).ToList();

        // Assert: the same objects either way; only the default budget keeps the decoded streams, and a stream
        // that is not kept is decoded again for each object, which counts against the decode limit
        Assert.Equal(["three", "four", "six"], cachedTexts);
        Assert.Equal(cachedTexts, uncachedTexts);
        Assert.True(cached.CachedObjectStreamBytes > 0);
        Assert.Equal(cached.CachedObjectStreamBytes, cached.DecodedObjectStreamBytes);
        Assert.Equal(0, uncached.CachedObjectStreamBytes);
        Assert.True(uncached.DecodedObjectStreamBytes > cached.DecodedObjectStreamBytes);
        Assert.Throws<ArgumentOutOfRangeException>(() => OpenWithLimits(data, cacheBytes: -1));
    }

    /// <summary>
    ///     Proves that the limits of a document are given to the store as a set: the limit on one object stream's
    ///     decoded size refuses a stream beyond it, the limit on the entries of a cross-reference section makes the
    ///     table be rebuilt by repair, and a negative limit is refused.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_LimitsSet_StreamSizeAndSectionEntriesApply()
    {
        // Arrange: a file with one object stream of three integer objects and a cross-reference stream
        var data = BuildIntegerObjectStreams(streams: 1, perStream: 3);
        var streamSize = MeasureObjectStreams(data, streams: 1)[0];
        var defaults = ObjectStore.Limits.Default;

        // Act: open with the defaults, with a stream limit one byte below the stream, with a stream limit equal to
        // it, and with an entry limit below the number of entries
        var normal = ObjectStore.Open(data, null, defaults);
        var tooSmall = ObjectStore.Open(data, null, defaults with { StreamBytes = streamSize - 1 });
        var exact = ObjectStore.Open(data, null, defaults with { StreamBytes = streamSize });
        var repaired = ObjectStore.Open(data, null, defaults with { SectionEntries = 2 });

        // Assert: the defaults are the documented limits and the stream limit decides which objects load
        Assert.Equal((536_870_912L, 4_294_967_296L, 16_777_216L, 536_870_912L, 8_388_608), (defaults.CacheBytes, defaults.TotalDecodeBytes, defaults.ParsedValueLimit, defaults.StreamBytes, defaults.SectionEntries));
        Assert.Equal(30, Integer(normal.GetObject(new PdfObjectId(3, 0))));
        Assert.Throws<PdfFormatException>(() => tooSmall.GetObject(new PdfObjectId(3, 0)));
        Assert.Equal(30, Integer(exact.GetObject(new PdfObjectId(3, 0))));

        // Assert: too many entries are repaired, which still finds the compressed objects
        Assert.False(normal.IsRepaired);
        Assert.True(repaired.IsRepaired);
        Assert.Equal(30, Integer(repaired.GetObject(new PdfObjectId(3, 0))));
        Assert.Throws<ArgumentOutOfRangeException>(() => ObjectStore.Open(data, null, defaults with { StreamBytes = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ObjectStore.Open(data, null, defaults with { SectionEntries = -1 }));
    }

    /// <summary>
    ///     Proves that the cache keeps the most recently used object stream, evicting the least recently used one
    ///     and returning its header entries to the value budget, so the objects of one stream read in sequence
    ///     decode it once.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_ObjectStreamsBeyondCacheBudget_KeepsMostRecentlyUsedStream()
    {
        // Arrange: stream A and stream B with 3 objects each, a cache that holds only one of them, and a decode
        // limit that allows exactly one decode of each, so any further decode would be refused; a store with the
        // default limits loads the same objects for reference
        var data = BuildIntegerObjectStreams(streams: 2, perStream: 3);
        var sizes = MeasureObjectStreams(data, streams: 2);
        var store = OpenWithLimits(data, cacheBytes: sizes.Max(), decodedBytes: sizes.Sum());
        var reference = ObjectStore.Open(data, null);
        var numbers = new[] { 3, 13, 14, 15 };

        // Act: load an object of A, then every object of B, from both stores
        var values = numbers.Select(number => Integer(store.GetObject(new PdfObjectId(number, 0)))).ToList();
        foreach (var number in numbers)
        {
            reference.GetObject(new PdfObjectId(number, 0));
        }

        // Assert: every object loads with one decode of each stream; B replaced A in the cache, and A's header
        // entries (3 entries of 2 units) were returned to the value budget, which the reference store still holds
        Assert.Equal([30L, 130L, 140L, 150L], values);
        Assert.True(sizes.Sum() > sizes.Max());
        Assert.Equal(sizes[1], store.CachedObjectStreamBytes);
        Assert.Equal(sizes.Sum(), store.DecodedObjectStreamBytes);
        Assert.Equal(sizes.Sum(), reference.CachedObjectStreamBytes);
        Assert.Equal(reference.ParsedValues - 6, store.ParsedValues);
    }

    /// <summary>
    ///     Proves that a document whose objects alternate between object streams that do not fit in the cache
    ///     together stops decoding once the decode limit is reached, reporting the loads that need a further decode
    ///     as malformed input while objects of the cached stream still load.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_AlternatingObjectStreamsBeyondDecodeLimit_ThrowsPdfFormatException()
    {
        // Arrange: two object streams, a cache that holds only one of them, and a decode limit of two decodes of
        // each stream
        var data = BuildIntegerObjectStreams(streams: 2, perStream: 5);
        var sizes = MeasureObjectStreams(data, streams: 2);
        var store = OpenWithLimits(data, cacheBytes: sizes.Max(), decodedBytes: 2 * sizes.Sum());

        // Act: alternate between the streams, then load another object of the stream cached last, and repeat the
        // refused request
        int[] numbers = [3, 13, 4, 14];
        var loaded = numbers
            .Select(number => Integer(store.GetObject(new PdfObjectId(number, 0))))
            .ToList();
        var refused = Assert.Throws<PdfFormatException>(() => store.GetObject(new PdfObjectId(5, 0)));
        var cachedStill = Integer(store.GetObject(new PdfObjectId(15, 0)));
        var repeated = Assert.Throws<PdfFormatException>(() => store.GetObject(new PdfObjectId(5, 0)));

        // Assert: four decodes reached the limit; the fifth is refused as a resource limit, once and for all,
        // without decoding, while the cached stream still serves its objects
        Assert.Equal([30L, 130L, 40L, 140L], loaded);
        Assert.Contains("resource limit", refused.Message, StringComparison.Ordinal);
        Assert.Equal(150L, cachedStill);
        Assert.Same(refused, repeated.InnerException);
        Assert.Equal(2 * sizes.Sum(), store.DecodedObjectStreamBytes);
        Assert.Throws<ArgumentOutOfRangeException>(() => OpenWithLimits(data, decodedBytes: -1));
    }

    /// <summary>
    ///     Proves that a well-formed document with more object streams than the cache holds loads every object
    ///     when read stream by stream, decoding each stream once.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_ManyObjectStreamsWithSmallCache_LoadsEveryObject()
    {
        // Arrange: nine object streams of seven objects, a cache that holds about two streams, and a decode limit
        // of exactly one decode of each stream
        var data = BuildIntegerObjectStreams(streams: 9, perStream: 7);
        var sizes = MeasureObjectStreams(data, streams: 9);
        var store = OpenWithLimits(data, cacheBytes: 2 * sizes.Max(), decodedBytes: sizes.Sum());

        // Act: load every object in file order
        var numbers = Enumerable.Range(0, 9).SelectMany(stream => Enumerable.Range(stream * 10 + 3, 7)).ToList();
        var values = numbers.Select(number => Integer(store.GetObject(new PdfObjectId(number, 0)))).ToList();

        // Assert: every object has its value, each stream was decoded once, and the cache stayed in its budget
        Assert.Equal(numbers.Select(number => number * 10L), values);
        Assert.Equal(sizes.Sum(), store.DecodedObjectStreamBytes);
        Assert.InRange(store.CachedObjectStreamBytes, sizes[8], 2 * sizes.Max());
    }

    /// <summary>
    ///     Proves that a stream whose length refers to the stream itself is read by searching for the end marker.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_LengthReferringToStream_FindsEndOfStream()
    {
        // Arrange: stream 3 with /Length 3 0 R
        var content = Encoding.ASCII.GetBytes("BT /F1 12 Tf ET");
        var data = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .Stream(3, string.Empty, content, length: "3 0 R")
            .ClassicXref("/Root 1 0 R")
            .Build();
        var store = ObjectStore.Open(data, null);

        // Act: load the stream
        var stream = Assert.IsType<PdfStream>(store.GetObject(new PdfObjectId(3, 0)));

        // Assert: the data up to endstream
        Assert.Equal(content, stream.EncodedData.ToArray());
    }

    /// <summary>
    ///     Proves that an object stream that would contain itself is reported instead of recursing.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact(Timeout = 10_000)]
    public async Task ObjectStore_GetObject_ObjectStreamContainingItself_ThrowsPdfFormatException()
    {
        // Arrange: the entry of object 5 says it is compressed inside object stream 5
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages);
        var data = FinishWithStreamXref(builder, 9, "/Root 1 0 R", InUse(builder, 1), InUse(builder, 2), (5, 2, 5, 0));
        var store = ObjectStore.Open(data, null);

        // Act / Assert: loading object 5 is reported
        await Assert.ThrowsAsync<PdfFormatException>(
            () => Task.Run(() => store.GetObject(new PdfObjectId(5, 0)), TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that a file without usable cross-reference data is opened from a scan of its objects.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_MissingCrossReference_RebuildsTable()
    {
        // Arrange: a file whose startxref and %%EOF are missing
        var data = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .Object(3, "(three)")
            .ClassicXref("/Root 1 0 R", new PdfTestXrefOptions { OmitStartXref = true })
            .Build();

        // Act: open the store and load an object
        var store = ObjectStore.Open(data, null);
        var value = store.GetObject(new PdfObjectId(3, 0));

        // Assert: repaired, without sections, and the objects are found
        Assert.True(store.IsRepaired);
        Assert.Empty(store.Sections);
        Assert.Equal(PdfNames.Catalog, store.Catalog[PdfNames.Type]);
        Assert.Equal("three", Assert.IsType<PdfString>(value).ToText());
    }

    /// <summary>
    ///     Proves that cross-reference data that does not lead to a catalog is replaced by a scan of the file.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_RootWithoutCatalog_RebuildsTable()
    {
        // Arrange: a readable table whose trailer names a missing object as the root
        var data = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ClassicXref("/Root 9 0 R")
            .Build();

        // Act: open the store
        var store = ObjectStore.Open(data, null);

        // Assert: the catalog found by the scan
        Assert.True(store.IsRepaired);
        Assert.Equal(PdfNames.Catalog, store.Catalog[PdfNames.Type]);
    }

    /// <summary>
    ///     Proves that a repaired file finds the objects stored inside object streams.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_RepairedFileWithObjectStream_FindsCompressedObjects()
    {
        // Arrange: the fixture whose page dictionary is compressed and which has no cross-reference data
        var data = FixtureLoader.Load("object-stream-linear-scan-fallback.pdf");

        // Act: open the store and follow the catalog to the first page
        var store = ObjectStore.Open(data, null);
        var pages = Assert.IsType<PdfDictionary>(store.Resolve(store.Catalog[PdfNames.Pages]));
        var page = store.Resolve(Assert.IsType<PdfArray>(store.Resolve(pages[PdfNames.Kids]))[0]);

        // Assert: the compressed page
        Assert.True(store.IsRepaired);
        Assert.Equal(PdfNames.Page, Assert.IsType<PdfDictionary>(page)[PdfNames.Type]);
    }

    /// <summary>
    ///     Proves that data without objects or without a catalog is reported as malformed.
    /// </summary>
    /// <param name="text">The file text.</param>
    [Theory]
    [InlineData("%PDF-1.7\nnothing here\n%%EOF\n")]
    [InlineData("%PDF-1.7\n1 0 obj\n42\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF\n")]
    public void ObjectStore_Open_NoCatalog_ThrowsPdfFormatException(string text)
    {
        // Arrange: the file bytes
        var data = Encoding.ASCII.GetBytes(text);

        // Act / Assert: opening is refused
        Assert.Throws<PdfFormatException>(() => ObjectStore.Open(data, null));
    }

    /// <summary>
    ///     Proves that the strings and streams of an encrypted file are decrypted, that the encryption dictionary
    ///     stays in the clear, and that objects inside an encrypted object stream are decrypted only once.
    /// </summary>
    [Fact]
    public void ObjectStore_GetObject_EncryptedFile_DecryptsEachObjectOnce()
    {
        // Arrange: an RC4-128 file with an encrypted stream, string, and object stream
        var encryptor = PdfTestEncryptor.CreateRc4(3, 128, "user", "owner");
        var data = BuildEncryptedFile(encryptor);

        // Act: open with the user password and load the objects
        var store = ObjectStore.Open(data, "user");
        var stream = Assert.IsType<PdfStream>(store.GetObject(new PdfObjectId(4, 0)));
        var dictionary = Assert.IsType<PdfDictionary>(store.GetObject(new PdfObjectId(5, 0)));
        var encrypt = Assert.IsType<PdfDictionary>(store.GetObject(new PdfObjectId(6, 0)));
        var compressed = Assert.IsType<PdfString>(store.GetObject(new PdfObjectId(8, 0)));

        // Assert: plain text everywhere, and the encryption dictionary as written
        Assert.True(store.IsEncrypted);
        Assert.Equal("0 0 m 10 10 l S", Encoding.ASCII.GetString(stream.GetDecodedData(store)));
        Assert.Equal("Secret Title", Assert.IsType<PdfString>(dictionary[PdfNames.Title]).ToText());
        Assert.Equal(
            ((PdfString)encryptor.EncryptDictionary["O"]).Bytes.ToArray(),
            Assert.IsType<PdfString>(encrypt["O"]).Bytes.ToArray());
        Assert.Equal("inside object stream", compressed.ToText());
    }

    /// <summary>
    ///     Proves that the store reports the encryption details and the credential for an encrypted file, and
    ///     none for a plain file.
    /// </summary>
    [Fact]
    public void ObjectStore_Encryption_EncryptedAndPlainFiles_ReportsDetailsOrNull()
    {
        // Arrange: an RC4-128 file, and a plain file
        var data = BuildEncryptedFile(PdfTestEncryptor.CreateRc4(3, 128, "user", "owner"));
        var plain = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .ClassicXref("/Root 1 0 R")
            .Build();

        // Act: open the encrypted file with the user password and with the owner password, and the plain file
        var user = ObjectStore.Open(data, "user").Encryption;
        var owner = ObjectStore.Open(data, "owner").Encryption;
        var none = ObjectStore.Open(plain, null).Encryption;

        // Assert: the details name the cipher and the credential; the plain file has none
        Assert.NotNull(user);
        Assert.Equal(PdfEncryptionAlgorithm.Rc4, user.Algorithm);
        Assert.Equal(128, user.KeyLengthBits);
        Assert.Equal(PdfEncryptionCredential.UserPassword, user.Credential);
        Assert.Equal(PdfEncryptionCredential.OwnerPassword, owner!.Credential);
        Assert.Null(none);
    }
    /// <summary>
    ///     Proves that the store reports each loaded object with its identity, unmodified even when decryption
    ///     rewrote its strings, and that an edit made afterwards is visible on the reported instance.
    /// </summary>
    [Fact]
    public void ObjectStore_LoadedObjects_DecryptedObjects_ReportedUnmodified()
    {
        // Arrange: an encrypted file whose dictionary 5 holds an encrypted string
        var data = BuildEncryptedFile(PdfTestEncryptor.CreateRc4(3, 128, "user", "owner"));
        var store = ObjectStore.Open(data, "user");
        var dictionary = Assert.IsType<PdfDictionary>(store.GetObject(new PdfObjectId(5, 0)));

        // Act: list the loaded objects before and after an edit
        var loaded = store.LoadedObjects;
        var cleanBefore = loaded.All(item => !ChangeTracker.IsModified(item.Value));
        dictionary[PdfNames.Author] = new PdfString("Editor"u8.ToArray(), PdfStringFormat.Literal);

        // Assert: the dictionary is reported as loaded, clean after loading, and modified after the edit
        Assert.Contains(loaded, item => item.Key == new PdfObjectId(5, 0) && ReferenceEquals(item.Value, dictionary));
        Assert.True(cleanBefore);
        Assert.True(ChangeTracker.IsModified(dictionary));
    }

    /// <summary>
    ///     Proves that the store reports the original file data, the highest object number, and the offset base.
    /// </summary>
    [Fact]
    public void ObjectStore_Data_OpenedFile_ReportsOriginalBytesAndNumbering()
    {
        // Arrange: a file with objects 1, 2, and 7
        var data = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .Object(7, "(seven)")
            .ClassicXref("/Root 1 0 R")
            .Build();

        // Act: open the store
        var store = ObjectStore.Open(data, null);

        // Assert: the bytes are the input, the highest number is 7, and offsets need no correction
        Assert.Equal(data, store.Data.ToArray());
        Assert.Equal(7, store.HighestObjectNumber);
        Assert.Equal(0, store.OffsetBase);
    }

    /// <summary>
    ///     Proves that an encrypted file refuses a wrong password.
    /// </summary>
    [Fact]
    public void ObjectStore_Open_WrongPassword_ThrowsPdfPasswordException()
    {
        // Arrange: an encrypted file
        var data = BuildEncryptedFile(PdfTestEncryptor.CreateRc4(3, 128, "user", "owner"));

        // Act / Assert: a wrong password is refused
        Assert.Throws<PdfPasswordException>(() => ObjectStore.Open(data, "wrong"));
    }

    /// <summary>
    ///     Proves which exceptions are classified as unexpected parsing failures to be reported as malformed input.
    /// </summary>
    [Fact]
    public void ObjectStore_IsUnexpectedFailure_ExceptionKinds_ClassifiesFailures()
    {
        // Act / Assert: internal failures are unexpected; PDF exceptions and disposal are not
        Assert.True(ObjectStore.IsUnexpectedFailure(new ArgumentException("bad argument")));
        Assert.True(ObjectStore.IsUnexpectedFailure(new IndexOutOfRangeException()));
        Assert.True(ObjectStore.IsUnexpectedFailure(new InvalidCastException()));
        Assert.True(ObjectStore.IsUnexpectedFailure(new OverflowException()));
        Assert.True(ObjectStore.IsUnexpectedFailure(new InvalidOperationException()));
        Assert.False(ObjectStore.IsUnexpectedFailure(new PdfFormatException("damaged")));
        Assert.False(ObjectStore.IsUnexpectedFailure(new ObjectDisposedException("document")));
        Assert.False(ObjectStore.IsUnexpectedFailure(new OutOfMemoryException()));
    }

    /// <summary>
    ///     Builds a file whose encryption dictionaries (5 and 6) are stored in the clear, whose page (3) is a plain
    ///     dictionary, and whose cross-reference table may give a wrong offset for one object; the table's trailer
    ///     names <c>/Encrypt</c>.
    /// </summary>
    /// <param name="tableTrailerEntries">The entries of the table's trailer after <c>/Root</c>.</param>
    /// <param name="finalTrailer">The bare trailer text after <c>%%EOF</c>.</param>
    /// <param name="wrongObject">The object number given a wrong offset, or 0 for none.</param>
    /// <param name="olderTrailer">The text between the objects and the table, or empty.</param>
    /// <returns>The file bytes.</returns>
    private static byte[] BuildWrongOffsetFile(
        string tableTrailerEntries,
        string finalTrailer,
        int wrongObject,
        string olderTrailer = "")
    {
        const string encryption =
            "<< /Filter /Standard /V 1 /R 2 /O <2055C756C72E1AD702608E8196ACAD447AD32D17CFF583235F6DD15FED7DAB67> " +
            "/U <ADDF9B12364980BC9F7B53B24C9C804C6078666D88B05B9F78C94907DCF0AEBD> /P -3904 >>";
        var objects = new StringBuilder("%PDF-1.7\n");
        var offsets = new Dictionary<int, int>();
        foreach (var (number, body) in new[]
                 {
                     (1, "<< /Type /Catalog /Pages 2 0 R >>"),
                     (2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>"),
                     (3, "<< /Type /Page /Parent 2 0 R >>"),
                     (5, encryption),
                     (6, encryption),
                 })
        {
            offsets[number] = objects.Length;
            objects.Append(CultureInfo.InvariantCulture, $"{number} 0 obj\n{body}\nendobj\n");
        }

        objects.Append(olderTrailer);
        var xref = new StringBuilder("xref\n0 7\n0000000000 65535 f \n");
        foreach (var number in new[] { 1, 2, 3, 4, 5, 6 })
        {
            if (number == 4)
            {
                xref.Append("0000000000 00000 f \n");
                continue;
            }

            var offset = number == wrongObject ? 5 : offsets[number];
            xref.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        }

        var text = objects.ToString() + xref +
            $"trailer\n<< /Size 7 /Root 1 0 R {tableTrailerEntries} /ID [<C0C1C2C3C4C5C6C7C8C9CACBCCCDCECF> <C0C1C2C3C4C5C6C7C8C9CACBCCCDCECF>] >>\n" +
            $"startxref\n{objects.Length}\n%%EOF\n" + finalTrailer;
        return PdfTestFileBuilder.Latin1(text);
    }

    /// <summary>
    ///     Builds an encrypted file: catalog, page tree, an encrypted content stream (4), a dictionary with an
    ///     encrypted string (5), the encryption dictionary (6), and an encrypted object stream (7) holding a plain
    ///     string (8), located by a cross-reference stream.
    /// </summary>
    /// <param name="encryptor">The independent test encryptor.</param>
    /// <returns>The file bytes.</returns>
    private static byte[] BuildEncryptedFile(PdfTestEncryptor encryptor)
    {
        // The object stream data is compressed first and then encrypted as one stream
        const string objectStreamBody = "8 0 (inside object stream)";
        var objectStreamData = encryptor.EncryptStream(7, 0, TestEncoders.ZlibCompress(Encoding.ASCII.GetBytes(objectStreamBody)));
        var title = PdfTestEncryptor.Hex(encryptor.EncryptString(5, 0, Encoding.ASCII.GetBytes("Secret Title")));
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages)
            .Stream(4, string.Empty, encryptor.EncryptStream(4, 0, Encoding.ASCII.GetBytes("0 0 m 10 10 l S")))
            .Object(5, $"<< /Title {title} >>")
            .Object(6, encryptor.EncryptDictionaryText)
            .Stream(7, "/Type /ObjStm /N 1 /First 4 /Filter /FlateDecode", objectStreamData);
        return FinishWithStreamXref(
            builder,
            9,
            "/Root 1 0 R /Encrypt 6 0 R " + PdfTestEncryptor.TrailerId,
            InUse(builder, 1),
            InUse(builder, 2),
            InUse(builder, 4),
            InUse(builder, 5),
            InUse(builder, 6),
            InUse(builder, 7),
            (8, 2, 7, 0));
    }

    /// <summary>
    ///     Creates the cross-reference row of an object the builder wrote directly.
    /// </summary>
    /// <param name="builder">The builder that wrote the object.</param>
    /// <param name="number">The object number.</param>
    /// <returns>The row: number, type 1, offset, generation 0.</returns>
    private static (int Number, int Type, long Field2, int Field3) InUse(PdfTestFileBuilder builder, int number) =>
        (number, 1, builder.ObjectOffsets[number], 0);

    /// <summary>
    ///     Gets the text of a loaded string object.
    /// </summary>
    /// <param name="value">The loaded object, which must be a string.</param>
    /// <returns>The string's text.</returns>
    private static string Text(PdfObject value) => Assert.IsType<PdfString>(value).ToText();

    /// <summary>
    ///     Gets the value of a loaded integer object.
    /// </summary>
    /// <param name="value">The loaded object, which must be an integer.</param>
    /// <returns>The integer's value.</returns>
    private static long Integer(PdfObject value) => Assert.IsType<PdfInteger>(value).Value;

    /// <summary>
    ///     Opens a store with chosen resource limits, the others at their defaults.
    /// </summary>
    /// <param name="data">The file bytes.</param>
    /// <param name="cacheBytes">The object stream cache budget.</param>
    /// <param name="decodedBytes">The limit on the total decoded size of object stream decodes.</param>
    /// <param name="parsedValues">The parsed-value budget.</param>
    /// <returns>The store.</returns>
    private static ObjectStore OpenWithLimits(
        byte[] data,
        long cacheBytes = ObjectStore.MaxObjectStreamCacheBytes,
        long decodedBytes = ObjectStore.MaxDecodedObjectStreamBytes,
        long parsedValues = ObjectStore.MaxParsedValues) =>
        ObjectStore.Open(data, null, cacheBytes, decodedBytes, parsedValues);

    /// <summary>
    ///     Builds a file with object streams of integer objects: stream <c>100 + s</c> holds objects
    ///     <c>s * 10 + 3</c> to <c>s * 10 + 2 + perStream</c>, and each object's value is ten times its number.
    /// </summary>
    /// <param name="streams">The number of object streams; at most 9.</param>
    /// <param name="perStream">The number of objects in each stream; at most 7.</param>
    /// <returns>The file bytes.</returns>
    private static byte[] BuildIntegerObjectStreams(int streams, int perStream)
    {
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages);
        for (var stream = 0; stream < streams; stream++)
        {
            var objects = Enumerable.Range(stream * 10 + 3, perStream)
                .Select(number => (number, (number * 10).ToString(CultureInfo.InvariantCulture)))
                .ToArray();
            builder.ObjectStream(100 + stream, objects);
        }

        return builder.StreamXref(100 + streams, "/Root 1 0 R").Build();
    }

    /// <summary>
    ///     Measures the decoded size of each object stream of a file built by
    ///     <see cref="BuildIntegerObjectStreams"/>, by loading one object of each with the default limits.
    /// </summary>
    /// <param name="data">The file bytes.</param>
    /// <param name="streams">The number of object streams.</param>
    /// <returns>The decoded size of each stream, in stream order.</returns>
    private static long[] MeasureObjectStreams(byte[] data, int streams)
    {
        var store = ObjectStore.Open(data, null);
        var sizes = new long[streams];
        for (var stream = 0; stream < streams; stream++)
        {
            var before = store.CachedObjectStreamBytes;
            store.GetObject(new PdfObjectId(stream * 10 + 3, 0));
            sizes[stream] = store.CachedObjectStreamBytes - before;
        }

        return sizes;
    }

    /// <summary>
    ///     Builds a file with a chain of streams, each with its <c>/Length</c> referring to the next stream, the
    ///     last with a direct length; every stream holds <see cref="ChainContent"/>.
    /// </summary>
    /// <param name="count">The number of streams, numbered from 3.</param>
    /// <param name="offsetError">The number of bytes added to every stream's cross-reference offset.</param>
    /// <returns>The file bytes.</returns>
    private static byte[] BuildLengthChain(int count, int offsetError)
    {
        // Write the chain: stream n has /Length n+1 0 R
        const int first = 3;
        var last = first + count - 1;
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages);
        for (var number = first; number <= last; number++)
        {
            var length = number == last ? null : string.Create(CultureInfo.InvariantCulture, $"{number + 1} 0 R");
            builder.Stream(number, string.Empty, ChainContent, length);
        }

        // Shift the cross-reference offsets of the streams
        var overrides = Enumerable.Range(first, count).ToDictionary(number => number, number => builder.ObjectOffsets[number] + offsetError);
        return builder.ClassicXref("/Root 1 0 R", new PdfTestXrefOptions { OffsetOverrides = overrides }).Build();
    }

    /// <summary>
    ///     Builds a file with a chain of uncompressed object streams, each counting its objects (<c>/N</c>) with
    ///     an object of the next stream, so loading one object needs every later stream.
    /// </summary>
    /// <remarks>
    ///     Objects 3 to 3 + <paramref name="count"/> - 1 are the integer 1, each the <c>/N</c> of the stream
    ///     before it. Without <paramref name="throughExtends"/>, object 3 + k lives in stream k as its entry says,
    ///     and the last stream has a direct <c>/N</c>. With it, the entry of object 3 + k names stream k, but the
    ///     object lives in stream k + 1, which stream k extends; the chain then has one more stream, and the
    ///     <c>/N</c> of the second-to-last stream is a direct object.
    /// </remarks>
    /// <param name="count">The number of objects in the chain.</param>
    /// <param name="throughExtends">Whether each object is found only by following <c>/Extends</c>.</param>
    /// <returns>The file bytes.</returns>
    private static byte[] BuildCountChain(int count, bool throughExtends)
    {
        // Number the objects 3.., the object streams after them, and a spare number for the first stream
        const int firstObject = 3;
        var streams = throughExtends ? count + 1 : count;
        var firstStream = firstObject + count + 1;
        var spare = firstStream + streams;
        var builder = new PdfTestFileBuilder()
            .Object(1, Catalog)
            .Object(2, Pages);

        // Write the streams; stream k holds object k, or object k - 1 through /Extends (the spare number in
        // the first stream); its /N is the next object, or direct at the end of the chain
        for (var k = 0; k < streams; k++)
        {
            var held = firstObject + k;
            if (throughExtends)
            {
                held = k == 0 ? spare : firstObject + k - 1;
            }

            var next = firstObject + k + 1;
            var hasNext = throughExtends ? k < count : k < count - 1;
            var countEntry = hasNext ? string.Create(CultureInfo.InvariantCulture, $"{next} 0 R") : "1";
            var extends = throughExtends && k < streams - 1
                ? string.Create(CultureInfo.InvariantCulture, $" /Extends {firstStream + k + 1} 0 R")
                : string.Empty;
            var header = string.Create(CultureInfo.InvariantCulture, $"{held} 0 ");
            builder.Stream(
                firstStream + k,
                string.Create(CultureInfo.InvariantCulture, $"/Type /ObjStm /N {countEntry} /First {header.Length}{extends}"),
                Encoding.ASCII.GetBytes(header + "1"));
        }

        // Through /Extends, the last object of the chain is a direct object
        if (throughExtends)
        {
            builder.Object(firstObject + count, "1");
        }

        // List the objects as compressed in stream k at index 0, and every direct object
        var rows = new List<(int Number, int Type, long Field2, int Field3)> { InUse(builder, 1), InUse(builder, 2) };
        rows.AddRange(Enumerable.Range(0, count).Select(k => (firstObject + k, 2, (long)(firstStream + k), 0)));
        if (throughExtends)
        {
            rows.Add(InUse(builder, firstObject + count));
        }

        rows.AddRange(Enumerable.Range(0, streams).Select(k => InUse(builder, firstStream + k)));
        return FinishWithStreamXref(builder, spare + 1, "/Root 1 0 R", [.. rows]);
    }

    /// <summary>
    ///     Opens a file and loads a range of objects in order, recording which loaded.
    /// </summary>
    /// <param name="data">The file bytes.</param>
    /// <param name="first">The first object number.</param>
    /// <param name="count">The number of objects.</param>
    /// <returns>For each object, whether it loaded (<see langword="false"/> when it threw a PDF exception).</returns>
    private static List<bool> LoadEach(byte[] data, int first, int count)
    {
        var store = ObjectStore.Open(data, null);
        var results = new List<bool>();
        for (var number = first; number < first + count; number++)
        {
            try
            {
                store.GetObject(new PdfObjectId(number, 0));
                results.Add(true);
            }
            catch (PdfException)
            {
                results.Add(false);
            }
        }

        return results;
    }

    /// <summary>
    ///     Ends a file with an uncompressed cross-reference stream holding exactly the given rows.
    /// </summary>
    /// <remarks>
    ///     Unlike <see cref="PdfTestFileBuilder.StreamXref"/>, the rows are written as given, so tests can describe
    ///     compressed objects at any stream and index. Each row is its own one-entry subsection.
    /// </remarks>
    /// <param name="builder">The builder holding the objects.</param>
    /// <param name="number">The object number of the cross-reference stream.</param>
    /// <param name="trailerEntries">Trailer entries such as <c>/Root 1 0 R</c>.</param>
    /// <param name="rows">The rows in ascending object number order: number, type, second field, third field.</param>
    /// <returns>The file bytes.</returns>
    private static byte[] FinishWithStreamXref(
        PdfTestFileBuilder builder,
        int number,
        string trailerEntries,
        params (int Number, int Type, long Field2, int Field3)[] rows)
    {
        // Encode each row with field widths 1, 4, and 2
        var data = new byte[rows.Length * 7];
        for (var index = 0; index < rows.Length; index++)
        {
            var row = data.AsSpan(index * 7, 7);
            row[0] = (byte)rows[index].Type;
            BinaryPrimitives.WriteUInt32BigEndian(row[1..5], (uint)rows[index].Field2);
            BinaryPrimitives.WriteUInt16BigEndian(row[5..7], (ushort)rows[index].Field3);
        }

        // Write the stream and the end of the revision
        var offset = builder.Position;
        var subsections = string.Join(' ', rows.Select(row => string.Create(CultureInfo.InvariantCulture, $"{row.Number} 1")));
        var size = Math.Max(number, rows.Max(row => row.Number)) + 1;
        return builder
            .Raw(string.Create(
                CultureInfo.InvariantCulture,
                $"{number} 0 obj\n<< /Type /XRef /Size {size} /W [1 4 2] /Index [{subsections}] {trailerEntries} /Length {data.Length} >>\nstream\n"))
            .Raw(data)
            .Raw(string.Create(CultureInfo.InvariantCulture, $"\nendstream\nendobj\nstartxref\n{offset}\n%%EOF\n"))
            .Build();
    }
}
