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
        Assert.Equal(PdfName.Catalog, store.Catalog[PdfName.Type]);
        Assert.Equal("three", Assert.IsType<PdfString>(value).ToText());
        Assert.Single(store.Sections);
        Assert.False(store.IsRepaired);
        Assert.False(store.IsEncrypted);
        Assert.Equal(new PdfReference(1, 0), store.Trailer[PdfName.Root]);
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
        Assert.Equal(new PdfName("Example"), Assert.IsType<PdfDictionary>(dictionary)[PdfName.Type]);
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
        var uncached = ObjectStore.Open(data, null, maxObjectStreamCacheBytes: 0);

        // Act: load every compressed object from both stores
        var numbers = new[] { 3, 4, 6 };
        var cachedTexts = numbers.Select(number => Text(cached.GetObject(new PdfObjectId(number, 0)))).ToList();
        var uncachedTexts = numbers.Select(number => Text(uncached.GetObject(new PdfObjectId(number, 0)))).ToList();

        // Assert: the same objects either way; only the default budget keeps the decoded streams
        Assert.Equal(["three", "four", "six"], cachedTexts);
        Assert.Equal(cachedTexts, uncachedTexts);
        Assert.True(cached.CachedObjectStreamBytes > 0);
        Assert.Equal(0, uncached.CachedObjectStreamBytes);
        Assert.Throws<ArgumentOutOfRangeException>(() => ObjectStore.Open(data, null, maxObjectStreamCacheBytes: -1));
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
        Assert.Equal(PdfName.Catalog, store.Catalog[PdfName.Type]);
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
        Assert.Equal(PdfName.Catalog, store.Catalog[PdfName.Type]);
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
        var pages = Assert.IsType<PdfDictionary>(store.Resolve(store.Catalog[PdfName.Pages]));
        var page = store.Resolve(Assert.IsType<PdfArray>(store.Resolve(pages[PdfName.Kids]))[0]);

        // Assert: the compressed page
        Assert.True(store.IsRepaired);
        Assert.Equal(PdfName.Page, Assert.IsType<PdfDictionary>(page)[PdfName.Type]);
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
        Assert.Equal("Secret Title", Assert.IsType<PdfString>(dictionary[PdfName.Title]).ToText());
        Assert.Equal(
            ((PdfString)encryptor.EncryptDictionary["O"]).Bytes.ToArray(),
            Assert.IsType<PdfString>(encrypt["O"]).Bytes.ToArray());
        Assert.Equal("inside object stream", compressed.ToText());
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
