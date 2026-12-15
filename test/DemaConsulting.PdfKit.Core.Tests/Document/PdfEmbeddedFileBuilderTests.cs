using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the embedded file writing members of the PdfEmbeddedFiles unit: <see cref="PdfEmbeddedFileBuilder"/>,
///     <see cref="PdfEmbeddedFileOptions"/>, and <see cref="PdfAssociatedFileRelationship"/>.
/// </summary>
/// <remarks>
///     Every test embeds files through the builder and checks the result with the independent embedded files reader of
///     the same or a reopened document, with an MD5 digest computed here, and with the raw dictionaries for the entries
///     the reader does not expose.
/// </remarks>
public class PdfEmbeddedFileBuilderTests
{
    /// <summary>
    ///     Finds an embedded file of a document by its name.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="name">The name.</param>
    /// <returns>The file.</returns>
    private static PdfEmbeddedFile FileNamed(PdfDocument document, string name) =>
        Assert.Single(document.EmbeddedFiles, file => file.Name == name);

    /// <summary>
    ///     Proves that attachments round-trip with every entry: name, media type, description, size, dates, checksum,
    ///     data, relationship, and the places they are listed (the name tree, the catalog's associated files, and a page's
    ///     associated files), and that the raw entries follow the standard.
    /// </summary>
    [Fact]
    [SuppressMessage("Major Code Smell", "S4790:Using weak hashing algorithms is security-sensitive",
        Justification = "The test computes the MD5 checksum that ISO 32000-2 §7.11.4 defines for embedded files.")]
    public void PdfEmbeddedFileBuilder_Add_Attachments_RoundTripEveryEntry()
    {
        // Arrange: two pages, a Markdown source (catalog AF), a plain attachment, and a Unicode-named file (page AF)
        using var document = AnnotationTestFile.CreateDocument(2);
        var source = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("# Guide\n\nSome text for the guide.\n", 200)));
        var binary = Enumerable.Range(0, 1000).Select(index => (byte)(index * 31 % 251)).ToArray();
        var created = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(2));
        var modified = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);
        var markdown = document.EmbeddedFileBuilder.Add("guide.md", source, new PdfEmbeddedFileOptions
        {
            MediaType = "text/markdown",
            Description = "Markdown source",
            CreationDate = created,
            ModificationDate = modified,
            Relationship = PdfAssociatedFileRelationship.Source,
        });
        document.EmbeddedFileBuilder.Add("data.bin", binary);
        document.EmbeddedFileBuilder.Add("Café-概要.txt", "text"u8.ToArray(), new PdfEmbeddedFileOptions
        {
            Relationship = PdfAssociatedFileRelationship.Supplement,
            AssociatedPage = document.Pages[1],
        });

        // Act: save and reopen
        var bytes = document.ToArray();
        using var reopened = PdfDocument.Open(bytes);
        var guide = FileNamed(reopened, "guide.md");
        var plain = FileNamed(reopened, "data.bin");
        var unicode = FileNamed(reopened, "Café-概要.txt");
        var specification = Assert.IsType<PdfDictionary>(document.GetObject(markdown.Id));

        // Assert: the descriptive entries of the Markdown source
        Assert.Equal("text/markdown", guide.MediaType);
        Assert.Equal("Markdown source", guide.Description);
        Assert.Equal("Source", guide.Relationship);
        Assert.Equal((long)source.Length, guide.Size);
        Assert.Equal(created, guide.CreationDate);
        Assert.Equal(modified, guide.ModificationDate);
        Assert.Equal(Convert.ToHexString(MD5.HashData(source)).ToLowerInvariant(), guide.CheckSum);
        Assert.True(guide.VerifyCheckSum());
        Assert.Equal(source, guide.GetBytes());
        Assert.True(guide.EncodedSize < source.Length);
        Assert.Equal(PdfEmbeddedFileSources.NameTree | PdfEmbeddedFileSources.Associated, guide.Source);
        Assert.Equal("guide.md", guide.TreeName);
        Assert.Null(guide.PageIndex);

        // Assert: the plain attachment and the page association
        Assert.Null(plain.MediaType);
        Assert.Null(plain.Description);
        Assert.Null(plain.Relationship);
        Assert.Equal(binary, plain.GetBytes());
        Assert.Equal(PdfEmbeddedFileSources.NameTree, plain.Source);
        Assert.Equal(1000L, plain.Size);
        Assert.Null(plain.CreationDate);
        Assert.Equal("Supplement", unicode.Relationship);
        Assert.Equal(1, unicode.PageIndex);
        Assert.Equal(PdfEmbeddedFileSources.NameTree | PdfEmbeddedFileSources.Associated, unicode.Source);
        Assert.Equal("text"u8.ToArray(), unicode.GetBytes());

        // Assert: the raw entries of the specification, the stream, and the associated files arrays
        Assert.Equal("Filespec", ((PdfName)specification[PdfNames.Type]).Value);
        Assert.Equal("guide.md", Assert.IsType<PdfString>(specification["F"]).ToText());
        Assert.Equal("Caf_-__.txt", Assert.IsType<PdfString>(unicode.FileSpecification["F"]).ToText());
        Assert.Equal("Café-概要.txt", Assert.IsType<PdfString>(unicode.FileSpecification["UF"]).ToText());
        Assert.Equal("EmbeddedFile", ((PdfName)guide.Stream.Dictionary[PdfNames.Type]).Value);
        Assert.Equal("FlateDecode", ((PdfName)guide.Stream.Dictionary[PdfNames.Filter]).Value);
        Assert.Same(guide.Stream, Assert.IsType<PdfStream>(reopened.Resolve(((PdfDictionary)guide.FileSpecification["EF"])["UF"])));
        Assert.Single(Assert.IsType<PdfArray>(reopened.Resolve(reopened.Catalog["AF"])));
        Assert.Single(Assert.IsType<PdfArray>(reopened.Resolve(reopened.Pages[1].Dictionary["AF"])));
        Assert.False(reopened.Pages[0].Dictionary.ContainsKey("AF"));
        Assert.True(bytes.AsSpan().IndexOf("text#2F"u8) >= 0);
        Assert.Empty(reopened.EmbeddedFiles.Issues);
    }

    /// <summary>
    ///     Proves that the embedded files of the document include the files that were just added, before any save, with
    ///     a new snapshot after each change, and that saving again reuses the objects of the name tree.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFileBuilder_Complete_ReadBeforeSave_ListsFilesAndSavesReuseTreeObjects()
    {
        // Arrange: a document with a few files and a snapshot read before any save
        using var document = AnnotationTestFile.CreateDocument(1);
        for (var index = 0; index < 40; index++)
        {
            document.EmbeddedFileBuilder.Add($"file-{index:D2}.txt", Encoding.ASCII.GetBytes($"content {index}"));
        }

        var first = document.EmbeddedFiles;
        var firstSize = document.ToArray().Length;
        var next = document.AddObject(PdfNull.Instance).Id.Number;

        // Act: add one more file (the tree has the same number of nodes), read, and save again
        document.EmbeddedFileBuilder.Add("file-40.txt", "content 40"u8.ToArray());
        var second = document.EmbeddedFiles;
        var secondSize = document.ToArray().Length;
        var afterTree = document.AddObject(PdfNull.Instance).Id.Number;

        // Assert: the snapshots, the listing, and the objects (only the new file's two objects and the probes are new)
        Assert.Equal(40, first.Count);
        Assert.Equal(41, second.Count);
        Assert.NotSame(first, second);
        Assert.Same(second, document.EmbeddedFiles);
        Assert.Equal(next + 3, afterTree);
        Assert.True(secondSize > firstSize);
        Assert.Equal("content 40", Encoding.ASCII.GetString(second.Single(file => file.Name == "file-40.txt").GetBytes()));
        Assert.Equal(41, document.EmbeddedFileBuilder.Count);
        Assert.Contains("file-07.txt", document.EmbeddedFileBuilder.Names);
    }

    /// <summary>
    ///     Proves that a merge that fails (here, an existing name tree nested deeper than the reader follows) keeps the
    ///     added files pending, so that the next save writes them once the cause is removed.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFileBuilder_Complete_FailedMerge_RetriedByNextSave()
    {
        // Arrange: a file added, and an existing attachment tree that is too deep to merge
        using var document = AnnotationTestFile.CreateDocument(1);
        document.EmbeddedFileBuilder.Add("pending.txt", "kept"u8.ToArray());
        document.Catalog["Names"] = new PdfDictionary { ["EmbeddedFiles"] = new PdfDictionary { ["Names"] = OversizedTree.Pairs() } };

        // Act: the save fails, then the cause is removed and the save is repeated
        Assert.Throws<InvalidOperationException>(() => document.ToArray());
        ((PdfDictionary)document.Catalog["Names"]).Remove("EmbeddedFiles");
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert: the pending file was not lost
        Assert.Equal("kept", Encoding.ASCII.GetString(Assert.Single(reopened.EmbeddedFiles, file => file.Name == "pending.txt").GetBytes()));
    }

    /// <summary>
    ///     Proves that more files than fit one node are written as a balanced tree, and that every file is found again
    ///     with its data.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFileBuilder_Add_ManyFiles_BalancedTreeAllListed()
    {
        // Arrange: 70 files, which needs a root of kids over leaves of at most 32 files
        using var document = AnnotationTestFile.CreateDocument(1);
        for (var index = 0; index < 70; index++)
        {
            document.EmbeddedFileBuilder.Add($"f{index:D3}", new[] { (byte)index, (byte)(index + 1) });
        }

        // Act: save and reopen
        using var reopened = PdfDocument.Open(document.ToArray());
        var names = Assert.IsType<PdfDictionary>(reopened.Resolve(reopened.Catalog["Names"]));
        var root = Assert.IsType<PdfDictionary>(reopened.Resolve(names["EmbeddedFiles"]));

        // Assert: a tree with kids, every file listed with its data, and nothing reported
        Assert.True(root.ContainsKey("Kids"));
        Assert.Equal(70, reopened.EmbeddedFiles.Count);
        Assert.Equal([(byte)69, (byte)70], FileNamed(reopened, "f069").GetBytes());
        Assert.Empty(reopened.EmbeddedFiles.Issues);
    }

    /// <summary>
    ///     Proves that files are merged with the attachments and the associated files the document already has, in a full
    ///     save and in an incremental update that keeps the original bytes, and that an existing associated files array is
    ///     extended.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFileBuilder_Complete_ExistingAttachments_MergedInFullAndIncrementalSaves()
    {
        // Arrange: a saved document with one associated attachment
        using var source = AnnotationTestFile.CreateDocument(1);
        source.EmbeddedFileBuilder.Add("old.txt", "old"u8.ToArray(), new PdfEmbeddedFileOptions { Relationship = PdfAssociatedFileRelationship.Data });
        var original = source.ToArray();

        // Act: add an associated and a plain attachment, in a full save and in an incremental update
        byte[] Update(PdfSaveOptions? options)
        {
            using var copy = PdfDocument.Open(original);
            copy.EmbeddedFileBuilder.Add("new.xml", "<a/>"u8.ToArray(), new PdfEmbeddedFileOptions
            {
                MediaType = "application/xml",
                Relationship = PdfAssociatedFileRelationship.Schema,
            });
            copy.EmbeddedFileBuilder.Add("plain.txt", "plain"u8.ToArray());
            return copy.ToArray(options);
        }

        var full = Update(null);
        var incremental = Update(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });

        // Assert: all three attachments with their data, and two entries in the catalog's associated files
        foreach (var bytes in new[] { full, incremental })
        {
            using var reopened = PdfDocument.Open(bytes);
            Assert.Equal(["new.xml", "old.txt", "plain.txt"], reopened.EmbeddedFiles.Select(file => file.Name).Order(StringComparer.Ordinal));
            Assert.Equal("Data", FileNamed(reopened, "old.txt").Relationship);
            Assert.Equal("application/xml", FileNamed(reopened, "new.xml").MediaType);
            Assert.Equal("Schema", FileNamed(reopened, "new.xml").Relationship);
            Assert.Equal(2, Assert.IsType<PdfArray>(reopened.Resolve(reopened.Catalog["AF"])).Count);
            Assert.Equal("old"u8.ToArray(), FileNamed(reopened, "old.txt").GetBytes());
            Assert.Empty(reopened.EmbeddedFiles.Issues);
        }

        Assert.True(incremental.AsSpan(0, original.Length).SequenceEqual(original));
    }

    /// <summary>
    ///     Proves that a file cannot be added once the document, counting the attachments it already has, embeds as many
    ///     files as the reader lists, and that the refused file creates no objects.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFileBuilder_Add_ExistingFilesAtLimit_Refused()
    {
        // Arrange: a saved document that embeds exactly the most files the reader lists
        using var source = AnnotationTestFile.CreateDocument(1);
        for (var index = 0; index < PdfEmbeddedFiles.MaxFiles; index++)
        {
            source.EmbeddedFileBuilder.Add($"f{index:D5}", default);
        }

        using var document = PdfDocument.Open(source.ToArray());
        var next = document.AddObject(PdfNull.Instance).Id.Number;

        // Act: try to add one more file through a new builder
        var exception = Assert.Throws<InvalidOperationException>(() => document.EmbeddedFileBuilder.Add("one-too-many", default));
        var after = document.AddObject(PdfNull.Instance).Id.Number;

        // Assert: refused before any stream or specification was created, and nothing was added
        Assert.Contains(PdfEmbeddedFiles.MaxFiles.ToString(System.Globalization.CultureInfo.InvariantCulture), exception.Message);
        Assert.Equal(next + 1, after);
        Assert.Equal(0, document.EmbeddedFileBuilder.Count);
        Assert.Equal(PdfEmbeddedFiles.MaxFiles, document.EmbeddedFiles.Count);
    }

    /// <summary>
    ///     Proves that a file is accepted while the attachments the document already has leave room, counted together
    ///     with the files this builder adds, and that repeated saves list each file once.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFileBuilder_Add_ExistingFilesBelowLimit_CountedWithAddedFiles()
    {
        // Arrange: a saved document that embeds the most files minus two
        using var source = AnnotationTestFile.CreateDocument(1);
        for (var index = 0; index < PdfEmbeddedFiles.MaxFiles - 2; index++)
        {
            source.EmbeddedFileBuilder.Add($"f{index:D5}", default);
        }

        using var document = PdfDocument.Open(source.ToArray());

        // Act: add two files with a save between them, and then a third one
        document.EmbeddedFileBuilder.Add("a", default);
        document.ToArray();
        document.EmbeddedFileBuilder.Add("b", default);
        Assert.Throws<InvalidOperationException>(() => document.EmbeddedFileBuilder.Add("c", default));
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert: the limit is reached exactly, with every file listed once and nothing truncated
        Assert.Equal(PdfEmbeddedFiles.MaxFiles, reopened.EmbeddedFiles.Count);
        Assert.Empty(reopened.EmbeddedFiles.Issues);
        Assert.Equal(2, reopened.EmbeddedFiles.Count(file => file.Name is "a" or "b"));
    }

    /// <summary>
    ///     Proves that files added between saves are each written once to the name tree, in a full save and in an
    ///     incremental update.
    /// </summary>
    /// <param name="incremental"><see langword="true"/> to save incrementally.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PdfEmbeddedFileBuilder_Complete_SavedRepeatedly_EachFileListedOnce(bool incremental)
    {
        // Arrange: a saved document with an attachment
        using var source = AnnotationTestFile.CreateDocument(1);
        source.EmbeddedFileBuilder.Add("old.txt", "old"u8.ToArray());
        using var document = PdfDocument.Open(source.ToArray());
        var options = incremental ? new PdfSaveOptions { Mode = PdfSaveMode.Incremental } : null;

        // Act: add a file and save, then add another and save again
        document.EmbeddedFileBuilder.Add("one.txt", "1"u8.ToArray());
        document.ToArray(options);
        document.EmbeddedFileBuilder.Add("two.txt", "2"u8.ToArray());
        using var reopened = PdfDocument.Open(document.ToArray(options));

        // Assert: three attachments, each once
        Assert.Equal(["old.txt", "one.txt", "two.txt"], reopened.EmbeddedFiles.Select(file => file.Name).Order(StringComparer.Ordinal));
        Assert.Empty(reopened.EmbeddedFiles.Issues);
    }

    /// <summary>
    ///     Proves that empty data and data that does not compress round-trip with the right size and checksum.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFileBuilder_Add_EmptyAndIncompressibleData_RoundTrip()
    {
        // Arrange: an empty file and 300 KiB of pseudo-random bytes
        using var document = AnnotationTestFile.CreateDocument(1);
        var random = new byte[300 * 1024];
        new Random(42).NextBytes(random);

        // Act: embed both and reopen
        document.EmbeddedFileBuilder.Add("empty", ReadOnlyMemory<byte>.Empty);
        document.EmbeddedFileBuilder.Add("random.bin", random);
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert: sizes, data, and checksums
        var empty = FileNamed(reopened, "empty");
        var large = FileNamed(reopened, "random.bin");
        Assert.Equal(0L, empty.Size);
        Assert.Empty(empty.GetBytes());
        Assert.True(empty.VerifyCheckSum());
        Assert.Equal((long)random.Length, large.Size);
        Assert.Equal(random, large.GetBytes());
        Assert.True(large.VerifyCheckSum());
    }

    /// <summary>
    ///     Proves that the builder refuses invalid names and options and a name that is already an attachment, and
    ///     changes nothing when it does.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFileBuilder_Add_InvalidArguments_Throw()
    {
        // Arrange: a document with one attachment, a saved copy of it, and a page of another document
        using var document = AnnotationTestFile.CreateDocument(1);
        using var other = AnnotationTestFile.CreateDocument(1);
        var builder = document.EmbeddedFileBuilder;
        builder.Add("known.txt", "k"u8.ToArray());
        using var reopened = PdfDocument.Open(document.ToArray());
        ReadOnlyMemory<byte> data = "x"u8.ToArray();

        // Act and assert: each invalid call
        Assert.Throws<ArgumentException>(() => builder.Add("known.txt", data));
        Assert.Throws<ArgumentException>(() => reopened.EmbeddedFileBuilder.Add("known.txt", data));
        Assert.True(reopened.EmbeddedFileBuilder.Contains("known.txt"));
        Assert.False(builder.Contains("unknown"));
        Assert.Throws<ArgumentNullException>(() => builder.Add(null!, data));
        Assert.Throws<ArgumentNullException>(() => builder.Contains(null!));
        Assert.Throws<ArgumentException>(() => builder.Add(string.Empty, data));
        Assert.Throws<ArgumentException>(() => builder.Add("bad\nname", data));
        Assert.Throws<ArgumentException>(() => builder.Add(new string('n', PdfEmbeddedFiles.MaxNameLength + 1), data));
        foreach (var mediaType in new[] { "text", "/plain", "text/", "text/plain/x", "text/pl ain", "text/pl;ain", "t\u00EBxt/plain" })
        {
            Assert.Throws<ArgumentException>(() => builder.Add("m.txt", data, new PdfEmbeddedFileOptions { MediaType = mediaType }));
        }

        Assert.Throws<ArgumentException>(() => builder.Add("d.txt", data, new PdfEmbeddedFileOptions { Description = new string('d', PdfEmbeddedFiles.MaxDescriptionLength + 1) }));
        Assert.Throws<ArgumentException>(() => builder.Add("r.txt", data, new PdfEmbeddedFileOptions { Relationship = (PdfAssociatedFileRelationship)99 }));
        Assert.Throws<ArgumentException>(() => builder.Add("p.txt", data, new PdfEmbeddedFileOptions { AssociatedPage = document.Pages[0] }));
        Assert.Throws<ArgumentException>(() => builder.Add("f.txt", data, new PdfEmbeddedFileOptions
        {
            Relationship = PdfAssociatedFileRelationship.Data,
            AssociatedPage = other.Pages[0],
        }));
        Assert.Equal(1, builder.Count);
        Assert.False(document.Catalog.ContainsKey("AF"));
        Assert.Throws<ObjectDisposedException>(() =>
        {
            var disposed = AnnotationTestFile.CreateDocument(1);
            disposed.Dispose();
            _ = disposed.EmbeddedFileBuilder;
        });
    }

    /// <summary>
    ///     Proves that a builder that embedded no files writes no names dictionary and no associated files, and that every
    ///     relationship is written as the name of the standard.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFileBuilder_Add_Relationships_WrittenAsStandardNames()
    {
        // Arrange: an unused builder in one document, and one file for each relationship in another
        using var unused = AnnotationTestFile.CreateDocument(1);
        _ = unused.EmbeddedFileBuilder;
        using var document = AnnotationTestFile.CreateDocument(1);
        var relationships = Enum.GetValues<PdfAssociatedFileRelationship>();
        foreach (var relationship in relationships)
        {
            document.EmbeddedFileBuilder.Add(relationship.ToString(), "x"u8.ToArray(), new PdfEmbeddedFileOptions { Relationship = relationship });
        }

        // Act: save both
        using var reopenedUnused = PdfDocument.Open(unused.ToArray());
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert: nothing for the unused builder, and each relationship read back as its name
        Assert.False(reopenedUnused.Catalog.ContainsKey("Names"));
        Assert.False(reopenedUnused.Catalog.ContainsKey("AF"));
        Assert.Equal(
            ["Alternative", "Data", "EncryptedPayload", "FormData", "Schema", "Source", "Supplement", "Unspecified"],
            reopened.EmbeddedFiles.Select(file => file.Relationship!).Order(StringComparer.Ordinal));
        Assert.Equal(relationships.Length, Assert.IsType<PdfArray>(reopened.Resolve(reopened.Catalog["AF"])).Count);
    }
}
