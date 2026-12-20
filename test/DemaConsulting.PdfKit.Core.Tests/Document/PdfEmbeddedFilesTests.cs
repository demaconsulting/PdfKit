using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfEmbeddedFiles unit: the embedded files snapshot, its file objects, and the portfolio
///     description.
/// </summary>
/// <remarks>
///     Each test writes a whole PDF file in PDF syntax with <see cref="EmbeddedFileTestFile"/> and reads it through
///     <see cref="PdfDocument.EmbeddedFiles"/>, so every entry that affects a result is visible in the test.
/// </remarks>
public class PdfEmbeddedFilesTests
{
    /// <summary>
    ///     The MD5 digest of <c>hello world</c> as hexadecimal digits in PDF syntax (an independent constant).
    /// </summary>
    private const string HelloDigest = "<5EB63BBBE01EEED093CB22BB8F5ACDC3>";

    /// <summary>
    ///     Proves that the files of a name tree are listed in tree order, with their keys, whether the tree is flat or
    ///     has kids.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_NameTree_FlatAndKids_ListedInOrder()
    {
        // Arrange: a root with two leaves holding three files, and a flat tree with one
        using var document = EmbeddedFileTestFile.Open(
            "/Names << /EmbeddedFiles 10 0 R >>",
            [
                "<< /Kids [11 0 R 12 0 R] >>",
                "<< /Limits [(a.txt) (b.txt)] /Names [(a.txt) 13 0 R (b.txt) 14 0 R] >>",
                "<< /Names [(c.txt) 15 0 R] >>",
                EmbeddedFileTestFile.Spec("(a.txt)", 20),
                EmbeddedFileTestFile.Spec("(b.txt)", 21),
                EmbeddedFileTestFile.Spec("(c.txt)", 22),
            ],
            more: builder => AddStreams(builder, 20, "A", "B", "C"));
        using var flat = EmbeddedFileTestFile.Open(
            "/Names << /EmbeddedFiles << /Names [(only.txt) 10 0 R] >> >>",
            [EmbeddedFileTestFile.Spec("(only.txt)", 20)],
            more: builder => AddStreams(builder, 20, "X"));

        // Act: read the lists
        var files = document.EmbeddedFiles;
        var flatFiles = flat.EmbeddedFiles;

        // Assert: tree order, names, keys, sources, and stream identifiers
        Assert.Equal(["a.txt", "b.txt", "c.txt"], files.Select(file => file.Name).ToArray());
        Assert.Equal(["a.txt", "b.txt", "c.txt"], files.Select(file => file.TreeName).ToArray());
        Assert.All(files, file => Assert.Equal(PdfEmbeddedFileSources.NameTree, file.Source));
        Assert.Equal(new PdfObjectId(21, 0), files[1].ObjectId);
        Assert.Equal(3, files.Count);
        Assert.Same(files[2], files.Find("c.txt"));
        Assert.Null(files.Find("missing.txt"));
        Assert.Throws<ArgumentNullException>(() => files.Find(null!));
        Assert.Empty(files.Issues);
        Assert.False(files.IsTruncated);
        Assert.Null(files.Portfolio);
        Assert.Equal("only.txt", Assert.Single(flatFiles).Name);
    }

    /// <summary>
    ///     Proves that a name tree nested deeper than the fixed depth limit of the reader is reported as that depth
    ///     limit (its own limit name and value), not as the 1,048,576 entry limit.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_NameTree_DeeperThanLimit_ReportsDepthLimitNotEntryLimit()
    {
        // Arrange: a chain of single-kid nodes (objects 10 up), the leaf with a file 33 levels below the root
        var levels = NameTreeReader.MaxDepth + 1;
        var objects = Enumerable.Range(0, levels).Select(level => $"<< /Kids [{11 + level} 0 R] >>")
            .Append($"<< /Names [(deep.txt) {11 + levels} 0 R] >>")
            .Append(EmbeddedFileTestFile.Spec("(deep.txt)", 60))
            .ToArray();
        using var document = EmbeddedFileTestFile.Open(
            "/Names << /EmbeddedFiles 10 0 R >>",
            objects,
            more: builder => AddStreams(builder, 60, "D"));

        // Act: read the list
        var files = document.EmbeddedFiles;

        // Assert: one depth limit issue, no entry limit issue, the cut reported as truncation, and the deep file unlisted
        var issue = Assert.Single(files.Issues);
        Assert.Equal((PdfIssueKind.LimitReached, "EmbeddedFileTreeDepth", (long?)NameTreeReader.MaxDepth), (issue.Kind, issue.LimitName, issue.LimitValue));
        Assert.Contains("32 levels", issue.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("1048576", issue.Message, StringComparison.Ordinal);
        Assert.True(files.IsTruncated);
        Assert.Empty(files);
    }

    /// <summary>
    ///     Proves that the Unicode name is preferred over the plain name and is decoded from UTF-16, that the plain name
    ///     is used without it, and that the tree key is the name of last resort.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_Names_UfPreferredOverF_Decoded()
    {
        // Arrange: three files in a tree: both names, only /F, and neither
        using var document = EmbeddedFileTestFile.Open(
            "/Names << /EmbeddedFiles << /Names [(k1) 11 0 R (k2) 12 0 R (k3) 13 0 R] >> >>",
            [
                "null",
                $"<< /Type /Filespec /F (plain.txt) /UF {EmbeddedFileTestFile.Utf16("R\u00E9sum\u00E9.txt")} /EF << /F 20 0 R >> >>",
                "<< /Type /Filespec /F (only-f.txt) /EF << /F 21 0 R >> >>",
                "<< /Type /Filespec /EF << /F 22 0 R >> >>",
            ],
            more: builder => AddStreams(builder, 20, "A", "B", "C"));

        // Act: read the names
        var files = document.EmbeddedFiles;

        // Assert: the decoded Unicode name, the plain name, and the key
        Assert.Equal(["R\u00E9sum\u00E9.txt", "only-f.txt", "k3"], files.Select(file => file.Name).ToArray());
        Assert.Equal(["k1", "k2", "k3"], files.Select(file => file.TreeName).ToArray());
    }

    /// <summary>
    ///     Proves that a file attachment annotation is listed with its page and annotation object, and that other
    ///     annotations are ignored.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_Annotations_FileAttachment_PageAndAnnotation()
    {
        // Arrange: a text annotation and a file attachment on the second page of two
        using var document = EmbeddedFileTestFile.Open(
            string.Empty,
            [
                "<< /Type /Annot /Subtype /Text /Rect [0 0 10 10] >>",
                "<< /Type /Annot /Subtype /FileAttachment /Rect [10 10 20 20] /Name /Paperclip /FS 12 0 R >>",
                EmbeddedFileTestFile.Spec("(att.bin)", 20, "/Desc (An attachment)"),
            ],
            ["", "/Annots [10 0 R 11 0 R]"],
            builder => AddStreams(builder, 20, "attached"));

        // Act: read the files and the page's annotations
        var files = document.EmbeddedFiles;
        var annotations = document.Pages[1].GetAnnotations();

        // Assert: one file from the annotation, tied to page index 1 and the annotation's dictionary
        var file = Assert.Single(files);
        Assert.Equal(PdfEmbeddedFileSources.Annotation, file.Source);
        Assert.Equal(1, file.PageIndex);
        Assert.Null(file.TreeName);
        Assert.Same(annotations[1].Dictionary, file.Annotation!.Dictionary);
        Assert.Equal("att.bin", file.Name);
        Assert.Equal("An attachment", file.Description);
        Assert.Equal("attached", Encoding.ASCII.GetString(file.GetBytes()));
    }

    /// <summary>
    ///     Proves that a file listed in the name tree and the catalog's associated files is listed once with both
    ///     sources, and that a page's associated file is listed with its page.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_Associated_CatalogAndPage_ListedOnce()
    {
        // Arrange: an invoice in the name tree and the catalog's /AF, and a page file in the page's /AF
        using var document = EmbeddedFileTestFile.Open(
            "/Names << /EmbeddedFiles 10 0 R >> /AF [11 0 R]",
            [
                "<< /Names [(inv.xml) 11 0 R] >>",
                EmbeddedFileTestFile.Spec("(inv.xml)", 20, "/AFRelationship /Data"),
                EmbeddedFileTestFile.Spec("(page.csv)", 21, "/AFRelationship /Supplement"),
            ],
            ["/AF [12 0 R]"],
            builder => AddStreams(builder, 20, "<xml/>", "a,b"));

        // Act: read the files
        var files = document.EmbeddedFiles;

        // Assert: two files; the first has both places and no page, the second is the page's
        Assert.Equal(2, files.Count);
        Assert.Equal(PdfEmbeddedFileSources.NameTree | PdfEmbeddedFileSources.Associated, files[0].Source);
        Assert.Null(files[0].PageIndex);
        Assert.Equal("Data", files[0].Relationship);
        Assert.Equal(PdfEmbeddedFileSources.Associated, files[1].Source);
        Assert.Equal(0, files[1].PageIndex);
        Assert.Equal("Supplement", files[1].Relationship);
        Assert.Equal("page.csv", files[1].Name);
    }

    /// <summary>
    ///     Proves that the descriptive entries are read: the description, media type, relationship, size, dates,
    ///     checksum, and collection item.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_Properties_DescSizeDatesChecksumMediaRelationship()
    {
        // Arrange: a file with every descriptive entry and a collection item of several value kinds
        using var document = EmbeddedFileTestFile.Open(
            "/AF [10 0 R]",
            [
                EmbeddedFileTestFile.Spec(
                    "(a.pdf)",
                    20,
                    "/Desc (An invoice) /AFRelationship /Source /CI << /Type /CollectionItem /Title (Hello) /Count 3 /Kind /Doc /Sub << /D (x) /P (pre-) >> >>"),
            ],
            more: builder => EmbeddedFileTestFile.Stream(
                builder,
                20,
                EmbeddedFileTestFile.Bytes("hello world"),
                $"/Subtype /application{EmbeddedFileTestFile.EscapedSlash}pdf /Params << /Size 11 /CreationDate (D:20240102030405Z) /ModDate (D:20250607080910+02'00') /CheckSum {HelloDigest} >>"));

        // Act: read the file
        var file = Assert.Single(document.EmbeddedFiles);

        // Assert: each property
        Assert.Equal("An invoice", file.Description);
        Assert.Equal("application/pdf", file.MediaType);
        Assert.Equal("Source", file.Relationship);
        Assert.Equal(11, file.Size);
        Assert.Equal(11, file.EncodedSize);
        Assert.Equal(new DateTimeOffset(2024, 1, 2, 3, 4, 5, TimeSpan.Zero), file.CreationDate);
        Assert.Equal(new DateTimeOffset(2025, 6, 7, 8, 9, 10, TimeSpan.FromHours(2)), file.ModificationDate);
        Assert.Equal("5eb63bbbe01eeed093cb22bb8f5acdc3", file.CheckSum);
        Assert.Equal("a.pdf (11 bytes)", file.ToString());
        Assert.Equal(
            new Dictionary<string, string> { ["Title"] = "Hello", ["Count"] = "3", ["Kind"] = "Doc", ["Sub"] = "pre-x" },
            file.CollectionItem.ToDictionary(pair => pair.Key, pair => pair.Value));
        Assert.IsType<PdfDictionary>(file.FileSpecification.Get("EF"));
        Assert.Empty(document.EmbeddedFiles.Issues);
    }

    /// <summary>
    ///     Proves that the data of a file stored with <c>FlateDecode</c> is decoded, and that every call decodes afresh
    ///     into a new array.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_GetBytes_FlateDecoded()
    {
        // Arrange: a compressible file stored with FlateDecode
        var data = EmbeddedFileTestFile.Bytes(string.Concat(Enumerable.Repeat("0123456789", 100)));
        using var document = OpenOneFile(data, flate: true);
        var file = Assert.Single(document.EmbeddedFiles);

        // Act: decode twice
        var first = file.GetBytes();
        var second = file.GetBytes();

        // Assert: the original bytes, stored smaller, in separate arrays
        Assert.Equal(data, first);
        Assert.Equal(data, second);
        Assert.NotSame(first, second);
        Assert.True(file.EncodedSize < data.Length);
    }

    /// <summary>
    ///     Proves that a caller's size limit is honored: a file that decodes to more bytes is refused, and an invalid
    ///     limit is rejected.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_GetBytes_MaxBytesExceeded_Throws()
    {
        // Arrange: a file that decodes to 1,000 bytes
        var data = EmbeddedFileTestFile.Bytes(new string('x', 1_000));
        using var document = OpenOneFile(data, flate: true);
        var file = Assert.Single(document.EmbeddedFiles);

        // Act and assert: a limit below the size throws, a limit above it succeeds, and invalid limits are rejected
        Assert.Throws<PdfFormatException>(() => file.GetBytes(100));
        Assert.Equal(data, file.GetBytes(2_000));
        Assert.Throws<ArgumentOutOfRangeException>(() => file.GetBytes(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => file.GetBytes(long.MaxValue));
    }

    /// <summary>
    ///     Proves that the stream a file opens is read-only and holds the decoded bytes.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_OpenRead_ReadsDecodedBytes()
    {
        // Arrange: a compressed file
        var data = EmbeddedFileTestFile.Bytes("stream me, stream me");
        using var document = OpenOneFile(data, flate: true);
        var file = Assert.Single(document.EmbeddedFiles);

        // Act: open and read it
        using var stream = file.OpenRead();
        using var reader = new MemoryStream();
        stream.CopyTo(reader);

        // Assert: read-only, seekable, and the decoded bytes
        Assert.True(stream.CanRead);
        Assert.False(stream.CanWrite);
        Assert.True(stream.CanSeek);
        Assert.Equal(data, reader.ToArray());
    }

    /// <summary>
    ///     Proves that the checksum is verified when it is an MD5 digest: it matches the right data, differs for other
    ///     data, and is not verified when absent or of another length.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_VerifyCheckSum_MatchesAndMismatches()
    {
        // Arrange: matching data, other data, no checksum, and a four-byte checksum
        using var document = EmbeddedFileTestFile.Open(
            "/AF [10 0 R 11 0 R 12 0 R 13 0 R]",
            [
                EmbeddedFileTestFile.Spec("(good)", 20),
                EmbeddedFileTestFile.Spec("(bad)", 21),
                EmbeddedFileTestFile.Spec("(none)", 22),
                EmbeddedFileTestFile.Spec("(short)", 23),
            ],
            more: builder =>
            {
                EmbeddedFileTestFile.Stream(builder, 20, EmbeddedFileTestFile.Bytes("hello world"), $"/Params << /CheckSum {HelloDigest} >>");
                EmbeddedFileTestFile.Stream(builder, 21, EmbeddedFileTestFile.Bytes("hello there"), $"/Params << /CheckSum {HelloDigest} >>");
                EmbeddedFileTestFile.Stream(builder, 22, EmbeddedFileTestFile.Bytes("hello world"));
                EmbeddedFileTestFile.Stream(builder, 23, EmbeddedFileTestFile.Bytes("hello world"), "/Params << /CheckSum <5EB63BBB> >>");
            });

        // Act: verify each file
        var results = document.EmbeddedFiles.Select(file => file.VerifyCheckSum()).ToArray();

        // Assert: true, false, and null for the two that cannot be verified
        Assert.Equal(new bool?[] { true, false, null, null }, results);
    }

    /// <summary>
    ///     Proves that the portfolio description is read: the initial document, the view, the schema fields in their
    ///     order, and the sort keys; and that a damaged field is reported.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_Portfolio_SchemaAndViewRead()
    {
        // Arrange: a collection with three fields (two ordered), a field that is not a dictionary, and a sort
        using var document = EmbeddedFileTestFile.Open(
            "/Collection << /D (b.txt) /View /T /Schema << /Type /CollectionSchema /Size << /Subtype /Size /N (Bytes) /O 2 >> " +
            "/Title << /Subtype /S /N (Title) /O 1 /E true >> /Hidden << /Subtype /S /N (X) /V false >> /Broken 5 >> " +
            "/Sort << /S [/Title /Size] /A true >> >>",
            []);
        using var plain = EmbeddedFileTestFile.Open("/Collection << >>", []);

        // Act: read the portfolios
        var portfolio = document.EmbeddedFiles.Portfolio!;
        var defaults = plain.EmbeddedFiles.Portfolio!;

        // Assert: presence, the entries, and the schema in order
        Assert.Equal(("b.txt", "T"), (portfolio.InitialDocument, portfolio.View));
        Assert.Equal(
            [
                new PdfPortfolioField("Title", "Title", "S", 1, true, true),
                new PdfPortfolioField("Size", "Bytes", "Size", 2, true, false),
                new PdfPortfolioField("Hidden", "X", "S", null, false, false),
            ],
            portfolio.Schema);
        Assert.Equal(["Title", "Size"], portfolio.SortKeys);
        Assert.Same(document.Catalog.Get<PdfDictionary>("Collection"), portfolio.Dictionary);
        Assert.Equal(PdfIssueKind.EmbeddedFileDefect, Assert.Single(document.EmbeddedFiles.Issues).Kind);

        // Assert: a bare collection has the defaults
        Assert.Equal((null, "D"), (defaults.InitialDocument, defaults.View));
        Assert.Empty(defaults.Schema);
        Assert.Empty(defaults.SortKeys);
        Assert.Empty(plain.EmbeddedFiles.Issues);
    }

    /// <summary>
    ///     Proves that a specification without an embedded stream (an external file name, no <c>/EF</c>, or a broken
    ///     <c>/EF</c>) is skipped and reported while a good file is still listed.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_NoEmbeddedStream_SkippedWithIssue()
    {
        // Arrange: a specification without /EF, a string, a broken /EF, and a good file
        using var document = EmbeddedFileTestFile.Open(
            "/Names << /EmbeddedFiles << /Names [(ext) 11 0 R (str) (C:\\\\x.txt) (broken) 12 0 R (good) 13 0 R] >> >>",
            [
                "null",
                "<< /Type /Filespec /F (ext.txt) >>",
                "<< /Type /Filespec /F (broken.txt) /EF << /F 99 0 R >> >>",
                EmbeddedFileTestFile.Spec("(good.txt)", 20),
            ],
            more: builder => AddStreams(builder, 20, "ok"));

        // Act: read the files
        var files = document.EmbeddedFiles;

        // Assert: only the good file, and three defects that say why
        Assert.Equal("good.txt", Assert.Single(files).Name);
        Assert.Equal(3, files.Issues.Count);
        Assert.All(files.Issues, issue => Assert.Equal(PdfIssueKind.EmbeddedFileDefect, issue.Kind));
        Assert.Contains(files.Issues, issue => issue.Message.Contains("external file", StringComparison.Ordinal));
        Assert.Equal(2, files.Issues.Count(issue => issue.Message.Contains("no embedded file stream", StringComparison.Ordinal)));
        Assert.False(files.IsTruncated);
    }

    /// <summary>
    ///     Proves that a name tree whose kids form a cycle is read once and the reading ends.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_NameTreeCycle_Terminates()
    {
        // Arrange: a root whose kids list the root again and a leaf twice
        using var document = EmbeddedFileTestFile.Open(
            "/Names << /EmbeddedFiles 10 0 R >>",
            [
                "<< /Kids [10 0 R 11 0 R 11 0 R] >>",
                "<< /Kids [10 0 R] /Names [(a) 12 0 R] >>",
                EmbeddedFileTestFile.Spec("(a.txt)", 20),
            ],
            more: builder => AddStreams(builder, 20, "A"));

        // Act: read the files
        var files = document.EmbeddedFiles;

        // Assert: the file once, with nothing reported
        Assert.Equal("a.txt", Assert.Single(files).Name);
        Assert.Empty(files.Issues);
    }

    /// <summary>
    ///     Proves that an associated files array longer than the limit is cut and reported as a limit, with the
    ///     snapshot marked truncated.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_TooManyEntries_Truncated_LimitIssue()
    {
        // Arrange: an /AF array that lists one file 1,001 times
        var entries = string.Join(' ', Enumerable.Repeat("10 0 R", PdfEmbeddedFiles.MaxAssociatedEntries + 1));
        using var document = EmbeddedFileTestFile.Open(
            $"/AF [{entries}]",
            [EmbeddedFileTestFile.Spec("(a.txt)", 20)],
            more: builder => AddStreams(builder, 20, "A"));

        // Act: read the files
        var files = document.EmbeddedFiles;

        // Assert: the one file, and the limit
        Assert.Single(files);
        Assert.True(files.IsTruncated);
        var issue = Assert.Single(files.Issues);
        Assert.Equal((PdfIssueKind.LimitReached, "EmbeddedFileAssociated", 1000L), (issue.Kind, issue.LimitName, issue.LimitValue));
    }

    /// <summary>
    ///     Proves that no more than 10,000 files are listed, and that the limit is reported.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_TooManyFiles_ListedUpToLimit()
    {
        // Arrange: a name tree of 10,001 distinct files
        const int Total = PdfEmbeddedFiles.MaxFiles + 1;
        var pairs = string.Join(' ', Enumerable.Range(0, Total).Select(index => $"(f{index}) {100 + index} 0 R"));
        using var document = EmbeddedFileTestFile.Open(
            "/Names << /EmbeddedFiles 10 0 R >>",
            [$"<< /Names [{pairs}] >>"],
            more: builder =>
            {
                for (var index = 0; index < Total; index++)
                {
                    builder.Object(100 + index, EmbeddedFileTestFile.Spec($"(f{index})", 20_000 + index));
                    EmbeddedFileTestFile.Stream(builder, 20_000 + index, [1]);
                }
            });

        // Act: read the files
        var files = document.EmbeddedFiles;

        // Assert: the first 10,000, and the limit
        Assert.Equal(PdfEmbeddedFiles.MaxFiles, files.Count);
        Assert.True(files.IsTruncated);
        var issue = Assert.Single(files.Issues);
        Assert.Equal(("EmbeddedFiles", (long)PdfEmbeddedFiles.MaxFiles), (issue.LimitName, issue.LimitValue));
    }

    /// <summary>
    ///     Proves that a date that cannot be parsed, a size that is not a non-negative integer, and a checksum that is
    ///     not a string read as absent and are reported.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_DamagedParams_WarnsAndNull()
    {
        // Arrange: a file with damaged parameters
        using var document = EmbeddedFileTestFile.Open(
            "/AF [10 0 R]",
            [EmbeddedFileTestFile.Spec("(a.txt)", 20)],
            more: builder => EmbeddedFileTestFile.Stream(
                builder,
                20,
                EmbeddedFileTestFile.Bytes("a"),
                "/Params << /CreationDate (garbage) /ModDate 5 /Size -3 /CheckSum 7 >>"));

        // Act: read the file
        var files = document.EmbeddedFiles;
        var file = Assert.Single(files);

        // Assert: the properties are absent and each damage is reported once
        Assert.Equal((null, null, null, null), (file.CreationDate, file.ModificationDate, file.Size, file.CheckSum));
        Assert.Equal(4, files.Issues.Count);
        Assert.All(files.Issues, issue => Assert.Equal(PdfIssueKind.EmbeddedFileDefect, issue.Kind));
        Assert.Null(file.VerifyCheckSum());
    }

    /// <summary>
    ///     Proves that a name tree key that occurs twice lists both files and reports the repeat, and that a name longer
    ///     than the limit is cut and reported.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_DuplicateKeysAndLongNames_ReportedAndCut()
    {
        // Arrange: the key "a" twice with different files, and a file whose name is 5,000 characters long
        var longName = new string('n', 5_000);
        using var document = EmbeddedFileTestFile.Open(
            "/Names << /EmbeddedFiles << /Names [(a) 10 0 R (a) 11 0 R] >> >> /AF [12 0 R]",
            [
                EmbeddedFileTestFile.Spec("(one)", 20),
                EmbeddedFileTestFile.Spec("(two)", 21),
                EmbeddedFileTestFile.Spec($"({longName})", 22),
            ],
            more: builder => AddStreams(builder, 20, "1", "2", "3"));

        // Act: read the files
        var files = document.EmbeddedFiles;

        // Assert: both files with the shared key, the cut name, and the two reports
        Assert.Equal(["one", "two"], files.Take(2).Select(file => file.Name).ToArray());
        Assert.Equal(["a", "a"], files.Take(2).Select(file => file.TreeName).ToArray());
        Assert.Equal(PdfEmbeddedFiles.MaxNameLength, files[2].Name!.Length);
        Assert.Equal(2, files.Issues.Count);
        Assert.Contains(files.Issues, issue => issue.Message.Contains("occur more than once", StringComparison.Ordinal));
        Assert.Contains(files.Issues, issue => issue.Message.Contains("is longer than", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the search of page annotations for file attachments stops at the limit and reports it.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_AnnotationScanBeyondLimit_StoppedAndReported()
    {
        // Arrange: a page that lists one more junk annotation entry than the limit before a file attachment
        var junk = string.Join(' ', Enumerable.Repeat("null", PdfEmbeddedFiles.MaxAnnotationScanEntries));
        using var document = EmbeddedFileTestFile.Open(
            string.Empty,
            [
                "<< /Type /Annot /Subtype /FileAttachment /Rect [0 0 10 10] /FS 11 0 R >>",
                EmbeddedFileTestFile.Spec("(late.txt)", 20),
            ],
            [$"/Annots [{junk} 10 0 R]"],
            builder => AddStreams(builder, 20, "A"));

        // Act: read the files
        var files = document.EmbeddedFiles;

        // Assert: the attachment was not reached, and the limit is reported
        Assert.Empty(files);
        Assert.True(files.IsTruncated);
        var issue = Assert.Single(files.Issues);
        Assert.Equal(("EmbeddedFileAnnotationScan", (long)PdfEmbeddedFiles.MaxAnnotationScanEntries), (issue.LimitName, issue.LimitValue));
    }

    /// <summary>
    ///     Proves that a portfolio schema of more fields than the limit is cut and reported as a limit, and that a
    ///     schema field key and a sort key longer than the name limit are cut and reported.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_PortfolioBounds_FieldsAndKeysCutAndReported()
    {
        // Arrange: a schema of 1,001 fields; and a schema field key and a sort key of 5,000 characters
        var fields = string.Join(' ', Enumerable.Range(0, PdfPortfolio.MaxSchemaFields + 1).Select(index => $"/f{index} << /Subtype /S >>"));
        var longKey = new string('k', 5_000);
        using var many = EmbeddedFileTestFile.Open($"/Collection << /Schema << {fields} >> >>", []);
        using var lengthy = EmbeddedFileTestFile.Open($"/Collection << /Schema << /{longKey} << /Subtype /S >> >> /Sort << /S /{longKey} >> >>", []);

        // Act: read the portfolios
        var manyPortfolio = many.EmbeddedFiles.Portfolio!;
        var longPortfolio = lengthy.EmbeddedFiles.Portfolio!;

        // Assert: the fields are cut at the limit with the limit named
        Assert.Equal(PdfPortfolio.MaxSchemaFields, manyPortfolio.Schema.Count);
        Assert.True(many.EmbeddedFiles.IsTruncated);
        var issue = Assert.Single(many.EmbeddedFiles.Issues);
        Assert.Equal(("PortfolioSchemaFields", (long)PdfPortfolio.MaxSchemaFields), (issue.LimitName, issue.LimitValue));

        // Assert: the keys are cut to the name limit, and the cut is reported
        Assert.Equal(PdfEmbeddedFiles.MaxNameLength, Assert.Single(longPortfolio.Schema).Key.Length);
        Assert.Equal(PdfEmbeddedFiles.MaxNameLength, Assert.Single(longPortfolio.SortKeys).Length);
        Assert.Contains(lengthy.EmbeddedFiles.Issues, item => item.Message.Contains("is longer than", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a collection item of more entries than the limit is cut and reported.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_CollectionItemBeyondLimit_CutAndReported()
    {
        // Arrange: a file whose collection item has one more entry than the limit
        var entries = string.Join(' ', Enumerable.Range(0, PdfEmbeddedFiles.MaxCollectionItemEntries + 1).Select(index => $"/c{index} (v{index})"));
        using var document = EmbeddedFileTestFile.Open(
            "/AF [10 0 R]",
            [EmbeddedFileTestFile.Spec("(a.txt)", 20, $"/CI << {entries} >>")],
            more: builder => AddStreams(builder, 20, "A"));

        // Act: read the file
        var files = document.EmbeddedFiles;
        var file = Assert.Single(files);

        // Assert: the entries are cut at the limit, and the cut is reported once
        Assert.Equal(PdfEmbeddedFiles.MaxCollectionItemEntries, file.CollectionItem.Count);
        var issue = Assert.Single(files.Issues);
        Assert.Equal(PdfIssueKind.EmbeddedFileDefect, issue.Kind);
        Assert.Contains("more than 100 entries", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a document without embedded files has an empty list, no portfolio, and no issues.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_NoNames_Empty()
    {
        // Arrange: a document that embeds nothing
        using var document = EmbeddedFileTestFile.Open(string.Empty, []);

        // Act: read the files
        var files = document.EmbeddedFiles;

        // Assert: empty, and enumerable
        Assert.Empty(files);
        Assert.Null(files.Portfolio);
        Assert.Empty(files.Issues);
        Assert.False(files.IsTruncated);
        Assert.Empty(files.Cast<object>());
        Assert.Throws<ArgumentOutOfRangeException>(() => files[0]);
    }

    /// <summary>
    ///     Proves that the snapshot is read once and the same instance is returned afterwards.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_Cached_SameInstance()
    {
        // Arrange: a document with one file
        using var document = OpenOneFile(EmbeddedFileTestFile.Bytes("x"), flate: false);

        // Act: read twice
        var first = document.EmbeddedFiles;
        var second = document.EmbeddedFiles;

        // Assert: the same snapshot, with the same file
        Assert.Same(first, second);
        Assert.Same(first[0], second[0]);
    }

    /// <summary>
    ///     Proves that the data of a file in an encrypted document is the decrypted data, and its name is decrypted too.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_EncryptedDocument_BytesDecrypted()
    {
        // Arrange: an RC4 encrypted document whose file specification and stream are encrypted
        var encryptor = PdfTestEncryptor.CreateRc4(3, 128, "user", "owner");
        var name = PdfTestEncryptor.Hex(encryptor.EncryptString(11, 0, Encoding.ASCII.GetBytes("secret.txt")));
        var bytes = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /AF [11 0 R] >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Object(6, encryptor.EncryptDictionaryText)
            .Object(11, $"<< /Type /Filespec /UF {name} /EF << /F 12 0 R >> >>")
            .Stream(12, "/Type /EmbeddedFile", encryptor.EncryptStream(12, 0, Encoding.ASCII.GetBytes("top secret")))
            .ClassicXref("/Root 1 0 R /Encrypt 6 0 R " + PdfTestEncryptor.TrailerId)
            .Build();
        using var document = PdfDocument.Open(bytes, "user");

        // Act: read the file
        var file = Assert.Single(document.EmbeddedFiles);

        // Assert: the decrypted name and bytes
        Assert.Equal("secret.txt", file.Name);
        Assert.Equal("top secret", Encoding.ASCII.GetString(file.GetBytes()));
    }

    /// <summary>
    ///     Proves that a document whose embedded file is encrypted with a crypt filter of the authorization event
    ///     <c>/EFOpen</c>, opened without a password, lists no file and reports it as locked with the code that asks for
    ///     the password; the contents of the file are never returned as ciphertext or garbage.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_Files_EfOpenWithoutPassword_ListsNoFilesAndReportsLocked()
    {
        // Arrange and act: open the document without a password, and read its embedded files
        var encryptor = PdfTestEncryptor.CreateAes256(6, "user", "owner", "Identity", "Identity", "StdCF", "EFOpen");
        using var document = PdfDocument.Open(DecodingTestFiles.EmbeddedFileEncryptedDocument(encryptor, "secret contents"u8.ToArray()));
        var files = document.EmbeddedFiles;

        // Assert: the file is not listed, and the issue says that it is locked, with the code of the password
        Assert.Empty(files);
        var issue = Assert.Single(files.Issues);
        Assert.Equal(PdfIssueKind.EmbeddedFileDefect, issue.Kind);
        Assert.Equal(PdfErrorCodes.EncryptionPasswordRequired, issue.Code);
        Assert.Contains("opened without a password", issue.Message, StringComparison.Ordinal);
        Assert.Equal(PdfEncryptionCredential.NotAuthenticated, document.Encryption!.Credential);
    }

    /// <summary>
    ///     Proves that a file specification of a locked document whose <c>/EF</c> entry is a dangling reference is not
    ///     reported as locked: only a file whose stream needs the password asks for it, and the other keeps its own
    ///     (general) issue.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_Files_EfOpenWithDanglingEntry_ReportsLockedOnlyForTheEncryptedFile()
    {
        // Arrange: an EFOpen document with an encrypted file (object 8) and a specification whose /EF names no object
        var encryptor = PdfTestEncryptor.CreateAes256(6, "user", "owner", "Identity", "Identity", "StdCF", "EFOpen");
        var bytes = new PdfTestFileBuilder("%PDF-2.0\n%\u00E2\u00E3\u00CF\u00D3\n")
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Names << /EmbeddedFiles << /Names [(a.txt) 7 0 R (b.txt) 10 0 R] >> >> >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 50] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Object(7, "<< /Type /Filespec /F (a.txt) /UF (a.txt) /EF << /F 8 0 R >> >>")
            .Stream(
                8,
                "/Type /EmbeddedFile /Filter [/Crypt] /DecodeParms [<< /Type /CryptFilterDecodeParms /Name /StdCF >>]",
                encryptor.EncryptStream(8, 0, "secret"u8.ToArray(), "StdCF"))
            .Object(9, encryptor.EncryptDictionaryText)
            .Object(10, "<< /Type /Filespec /F (b.txt) /UF (b.txt) /EF << /F 99 0 R >> >>")
            .ClassicXref("/Root 1 0 R /Encrypt 9 0 R " + PdfTestEncryptor.TrailerId)
            .Build();
        using var document = PdfDocument.Open(bytes);

        // Act: read the embedded files
        var files = document.EmbeddedFiles;

        // Assert: nothing is listed, and only the encrypted file is reported as needing the password
        Assert.Empty(files);
        Assert.Equal(PdfEncryptionCredential.NotAuthenticated, document.Encryption!.Credential);
        Assert.Equal(2, files.Issues.Count);
        var locked = Assert.Single(files.Issues, issue => issue.Code == PdfErrorCodes.EncryptionPasswordRequired);
        Assert.Contains("a.txt", locked.Message, StringComparison.Ordinal);
        var other = Assert.Single(files.Issues, issue => issue.Code != PdfErrorCodes.EncryptionPasswordRequired);
        Assert.Contains("b.txt", other.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the same document opened with the password lists the file and returns its plain bytes.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFiles_Files_EfOpenWithPassword_ReadsPlainBytes()
    {
        // Arrange and act: open the document with the user password
        var encryptor = PdfTestEncryptor.CreateAes256(6, "user", "owner", "Identity", "Identity", "StdCF", "EFOpen");
        using var document = PdfDocument.Open(DecodingTestFiles.EmbeddedFileEncryptedDocument(encryptor, "secret contents"u8.ToArray()), "user");

        // Assert: the file is listed with no issue and its bytes are the plain contents
        var file = Assert.Single(document.EmbeddedFiles);
        Assert.Equal("note.txt", file.Name);
        Assert.Equal("secret contents", Encoding.ASCII.GetString(file.GetBytes()));
        Assert.Empty(document.EmbeddedFiles.Issues);
        Assert.Equal(PdfEncryptionCredential.UserPassword, document.Encryption!.Credential);
    }

    /// <summary>
    ///     Adds consecutive embedded file streams from a number.
    /// </summary>
    /// <param name="builder">The builder.</param>
    /// <param name="first">The number of the first stream.</param>
    /// <param name="contents">The content of each stream.</param>
    private static void AddStreams(PdfTestFileBuilder builder, int first, params string[] contents)
    {
        for (var index = 0; index < contents.Length; index++)
        {
            EmbeddedFileTestFile.Stream(builder, first + index, EmbeddedFileTestFile.Bytes(contents[index]));
        }
    }

    /// <summary>
    ///     Opens a document with one file in the catalog's associated files.
    /// </summary>
    /// <param name="data">The file's bytes.</param>
    /// <param name="flate">Whether the data is stored compressed.</param>
    /// <returns>The document; the caller disposes it.</returns>
    private static PdfDocument OpenOneFile(byte[] data, bool flate) =>
        EmbeddedFileTestFile.Open(
            "/AF [10 0 R]",
            [EmbeddedFileTestFile.Spec("(a.bin)", 20)],
            more: builder => EmbeddedFileTestFile.Stream(builder, 20, data, flate: flate));
}
