using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfPage unit: <see cref="PdfPage"/>, <see cref="PdfRectangle"/>, and
///     <see cref="PdfQuadrilateral"/>.
/// </summary>
/// <remarks>
///     Pages are constructed directly with objects supplied by the in-memory <see cref="TestObjectResolver"/>, so
///     the content access is tested without the page tree, the parser, or the object store.
/// </remarks>
public class PdfPageTests
{
    /// <summary>
    ///     Proves that the page exposes the values it was created with.
    /// </summary>
    [Fact]
    public void PdfPage_Constructor_Values_AreExposed()
    {
        // Arrange: a page dictionary, geometry, and resources
        var dictionary = new PdfDictionary { [PdfNames.Type] = PdfNames.Page };
        var resources = new PdfDictionary();
        var mediaBox = new PdfRectangle(0, 0, 200, 100);
        var cropBox = new PdfRectangle(10, 10, 190, 90);

        // Act: create the page
        var page = new PdfPage(new TestObjectResolver(), 2, new PdfObjectId(7, 0), dictionary, mediaBox, cropBox, 270, resources);

        // Assert: every value, and the diagnostic text
        Assert.Equal(2, page.Index);
        Assert.Equal(new PdfObjectId(7, 0), page.ObjectId);
        Assert.Same(dictionary, page.Dictionary);
        Assert.Equal(mediaBox, page.MediaBox);
        Assert.Equal(cropBox, page.CropBox);
        Assert.Equal(270, page.Rotation);
        Assert.Same(resources, page.Resources);
        Assert.Equal("page 3 [0 0 200 100] rotated 270", page.ToString());
    }

    /// <summary>
    ///     Proves that a read result keeps the issues it was created with: changing the source list afterwards does
    ///     not change <see cref="PdfReadResult{TValue, TIssue}.Issues"/>, and a null list gives no issues.
    /// </summary>
    [Fact]
    public void PdfPage_ReadContentStreams_IssuesListChangedAfterwards_ResultKeepsSnapshot()
    {
        // Arrange: a mutable issue list with one issue
        var source = new List<PdfIssue> { new(PdfIssueKind.InvalidPageContents, PdfIssueSeverity.Warning, "first") };

        // Act: create the result, then change the source list
        var result = new PdfReadResult<int, PdfIssue>(1, source);
        source.Add(new PdfIssue(PdfIssueKind.InvalidPageContents, PdfIssueSeverity.Warning, "second"));
        source.RemoveAt(0);
        var empty = new PdfReadResult<int, PdfIssue>(2, null!);

        // Assert: the result still holds the first issue only, and is not backed by the caller's list
        Assert.Equal("first", Assert.Single(result.Issues).Message);
        Assert.False(result.Issues is List<PdfIssue>);
        Assert.Empty(empty.Issues);
    }

    /// <summary>
    ///     Proves that a single content stream, direct or indirect, is returned.
    /// </summary>
    [Fact]
    public void PdfPage_GetContentStreams_SingleStream_ReturnsStream()
    {
        // Arrange: a page whose /Contents refers to one stream
        var resolver = new TestObjectResolver();
        var stream = Stream("0 0 m");
        var page = CreatePage(resolver, resolver.Add(4, stream));

        // Act: get the content streams
        var streams = page.GetContentStreams();

        // Assert: the one stream
        Assert.Same(stream, Assert.Single(streams));
    }

    /// <summary>
    ///     Proves that an array of content streams, itself indirect, is returned in order with non-streams skipped.
    /// </summary>
    [Fact]
    public void PdfPage_GetContentStreams_ArrayOfStreams_ReturnsStreamsInOrder()
    {
        // Arrange: an indirect array holding two stream references, a number, and a dangling reference
        var resolver = new TestObjectResolver();
        var first = Stream("q");
        var second = Stream("Q");
        var array = new PdfArray([resolver.Add(4, first), new PdfInteger(1), new PdfReference(99, 0), resolver.Add(5, second)]);
        var page = CreatePage(resolver, resolver.Add(6, array));

        // Act: get the content streams
        var streams = page.GetContentStreams();

        // Assert: the two streams in order
        Assert.Equal([first, second], streams);
    }

    /// <summary>
    ///     Proves that the overload with issues reports the entries it skips: dangling references, values that are not
    ///     streams, and entries that cannot be loaded; and that the content is still the streams that could be read.
    /// </summary>
    [Fact]
    public void PdfPage_GetContentStreams_WithIssues_ReportsDanglingEntries()
    {
        // Arrange: an array with a stream, a dangling reference, a number, a direct null, an entry that cannot be
        // loaded (a reference cycle), and a second stream
        var resolver = new TestObjectResolver();
        var first = Stream("q");
        var second = Stream("Q");
        resolver.Add(30, new PdfReference(31, 0));
        resolver.Add(31, new PdfReference(30, 0));
        var array = new PdfArray(
        [
            resolver.Add(4, first),
            new PdfReference(99, 0),
            new PdfInteger(1),
            PdfNull.Instance,
            new PdfReference(30, 0),
            resolver.Add(5, second),
        ]);
        var page = CreatePage(resolver, resolver.Add(6, array));

        // Act: get the content streams and the issues
        var (streams, issues) = page.ReadContentStreams();

        // Assert: the two streams, and one warning per skipped entry with its position and, for references, its object
        Assert.Equal([first, second], streams);
        Assert.Equal(4, issues.Count);
        Assert.All(issues, issue =>
        {
            Assert.Equal(PdfIssueKind.InvalidPageContents, issue.Kind);
            Assert.Equal(PdfIssueSeverity.Warning, issue.Severity);
            Assert.Equal(0, issue.PageIndex);
        });
        Assert.Equal(["1", "2", "3", "4"], issues.Select(issue => issue.Context["entry"]));
        Assert.Equal([new PdfObjectId(99, 0), null, null, new PdfObjectId(30, 0)], issues.Select(issue => issue.ObjectId));
        Assert.Contains("missing object", issues[0].Message, StringComparison.Ordinal);
        Assert.Contains("not a stream", issues[1].Message, StringComparison.Ordinal);
        Assert.Contains("cannot be loaded", issues[3].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a <c>/Contents</c> value that is a single dangling reference, a single non-stream value, or an
    ///     array reference that cannot be loaded is reported, and that a missing or null <c>/Contents</c> is not.
    /// </summary>
    [Fact]
    public void PdfPage_GetContentStreams_SingleInvalidContents_ReportedUnlessBlank()
    {
        // Arrange: pages whose /Contents is a dangling reference, a dictionary, a reference that cannot be loaded, a direct
        // null, and absent
        var resolver = new TestObjectResolver();
        resolver.Add(30, new PdfReference(31, 0));
        resolver.Add(31, new PdfReference(30, 0));
        var dangling = CreatePage(resolver, new PdfReference(99, 0));
        var dictionary = CreatePage(resolver, new PdfDictionary());
        var failing = CreatePage(resolver, new PdfReference(30, 0));
        var directNull = CreatePage(resolver, PdfNull.Instance);
        var absent = CreatePage(resolver, null);

        // Act: get the issues of each
        var danglingIssues = dangling.ReadContentStreams().Issues;
        var dictionaryIssues = dictionary.ReadContentStreams().Issues;
        var failingIssues = failing.ReadContentStreams().Issues;
        var nullIssues = directNull.ReadContentStreams().Issues;
        var absentIssues = absent.ReadContentStreams().Issues;

        // Assert: one issue each for the first three, entry 0; none for a blank page
        Assert.Contains("missing object", Assert.Single(danglingIssues).Message, StringComparison.Ordinal);
        Assert.Equal(new PdfObjectId(99, 0), danglingIssues[0].ObjectId);
        Assert.Equal("0", danglingIssues[0].Context["entry"]);
        Assert.Contains("not a stream", Assert.Single(dictionaryIssues).Message, StringComparison.Ordinal);
        Assert.Contains("cannot be loaded", Assert.Single(failingIssues).Message, StringComparison.Ordinal);
        Assert.Empty(nullIssues);
        Assert.Empty(absentIssues);
    }

    /// <summary>
    ///     Proves that the overload without issues still skips entries silently and still throws for an entry that
    ///     cannot be loaded, as in the first release.
    /// </summary>
    [Fact]
    public void PdfPage_GetContentStreams_WithoutIssues_KeepsSilentSkippingAndThrowsOnLoadFailure()
    {
        // Arrange: a page whose array has a dangling entry, and one whose /Contents cannot be loaded
        var resolver = new TestObjectResolver();
        resolver.Add(30, new PdfReference(31, 0));
        resolver.Add(31, new PdfReference(30, 0));
        var skipping = CreatePage(resolver, new PdfArray([new PdfReference(99, 0), new PdfInteger(1)]));
        var failing = CreatePage(resolver, new PdfReference(30, 0));

        // Act / Assert: the first yields nothing without a failure; the second throws
        Assert.Empty(skipping.GetContentStreams());
        Assert.Throws<PdfFormatException>(() => failing.GetContentStreams());
    }

    /// <summary>
    ///     Proves that a page without contents has no content streams and empty content data.
    /// </summary>
    [Fact]
    public void PdfPage_GetContentData_NoContents_ReturnsEmpty()
    {
        // Arrange: a page without /Contents
        var page = CreatePage(new TestObjectResolver(), null);

        // Act: get the streams and the data
        var streams = page.GetContentStreams();
        var data = page.GetContentData();

        // Assert: nothing
        Assert.Empty(streams);
        Assert.Empty(data);
    }

    /// <summary>
    ///     Proves that the content streams are decoded and joined with a line feed between consecutive parts.
    /// </summary>
    [Fact]
    public void PdfPage_GetContentData_SeveralStreams_DecodesAndJoinsParts()
    {
        // Arrange: a plain part, an ASCIIHex-encoded part, an empty part, and a final plain part
        var resolver = new TestObjectResolver();
        var encoded = new PdfStream(
            new PdfDictionary { [PdfNames.Filter] = new PdfName("ASCIIHexDecode") },
            Encoding.ASCII.GetBytes("3130203230207265>"));
        var array = new PdfArray([Stream("1 0 0 1 0 0 cm"), encoded, Stream(string.Empty), Stream("f")]);
        var page = CreatePage(resolver, array);

        // Act: get the content data
        var text = Encoding.ASCII.GetString(page.GetContentData());

        // Assert: the decoded parts separated by line feeds
        Assert.Equal("1 0 0 1 0 0 cm\n10 20 re\n\nf", text);
    }

    /// <summary>
    ///     Proves that the joined content is limited, separators included, and that decoding stops at the limit
    ///     before the later parts are decoded.
    /// </summary>
    [Fact]
    public void PdfPage_GetContentData_ContentBeyondLimit_ThrowsPdfFormatException()
    {
        // Arrange: one Flate stream of 1000 zero bytes named ten times, and plain parts of three bytes each
        var resolver = new TestObjectResolver();
        var bomb = new PdfStream(
            new PdfDictionary { [PdfNames.Filter] = new PdfName("FlateDecode") },
            TestEncoders.ZlibCompress(new byte[1000]));
        var reference = resolver.Add(4, bomb);
        var repeated = CreatePage(resolver, new PdfArray(Enumerable.Repeat<PdfObject>(reference, 10)));
        var unknown = new PdfStream(new PdfDictionary { [PdfNames.Filter] = new PdfName("Unknown") }, new byte[1]);
        var stopping = CreatePage(resolver, new PdfArray([reference, reference, reference, unknown]));
        var plain = CreatePage(resolver, new PdfArray([Stream("abc"), Stream("def")]));

        // Act: join the content at and just below each limit
        var exact = repeated.GetContentData(10_009);
        var plainExact = plain.GetContentData(7);

        // Assert: the content fits exactly at the limit and is refused one byte below it, including unfiltered
        // parts; a part beyond the limit is never decoded, so its unknown filter is not reported
        Assert.Equal(10_009, exact.Length);
        Assert.Equal("abc\ndef", Encoding.ASCII.GetString(plainExact));
        Assert.Throws<PdfFormatException>(() => repeated.GetContentData(10_008));
        Assert.Throws<PdfFormatException>(() => plain.GetContentData(6));
        Assert.Throws<PdfFormatException>(() => stopping.GetContentData(2_500));
        Assert.Throws<ArgumentOutOfRangeException>(() => plain.GetContentData(-1));
    }

    /// <summary>
    ///     Proves that refusing a Flate bomb through the public content method allocates about the limit once, not a
    ///     multiple of it, and that content within the limit is still returned.
    /// </summary>
    [Fact]
    public void PdfPage_GetContentData_BombBeyondLimit_AllocatesNearLimit()
    {
        // Arrange: a stream inflating to 32 MiB of zeros, and one inflating to 2 MiB, with a limit of 8 MiB
        const int limit = 8 * 1024 * 1024;
        var resolver = new TestObjectResolver();
        var flate = new PdfName("FlateDecode");
        var bomb = CreatePage(resolver, resolver.Add(4, new PdfStream(new PdfDictionary { [PdfNames.Filter] = flate }, TestEncoders.ZlibCompress(new byte[32 * 1024 * 1024]))));
        var small = CreatePage(resolver, resolver.Add(5, new PdfStream(new PdfDictionary { [PdfNames.Filter] = flate }, TestEncoders.ZlibCompress(new byte[2 * 1024 * 1024]))));

        // Act: refuse the bomb, then read the small content, measuring the bytes this thread allocates
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Throws<PdfFormatException>(() => bomb.GetContentData(limit));
        var refused = GC.GetAllocatedBytesForCurrentThread() - before;
        var content = small.GetContentData(limit);

        // Assert: the refusal costs well under the two times the limit that a doubling buffer allocates
        Assert.True(refused < (limit * 3L / 2) + (256 * 1024), $"Allocated {refused} bytes for a limit of {limit}.");
        Assert.Equal(2 * 1024 * 1024, content.Length);
    }

    /// <summary>
    ///     Proves that the public content methods refuse a Flate bomb beyond an explicit limit without inflating it,
    ///     and accept the same page with a larger limit.
    /// </summary>
    [Fact]
    public void PdfPage_GetContentOperations_BombBeyondExplicitLimit_ThrowsPdfFormatException()
    {
        // Arrange: a page whose one content stream inflates to 8 MiB of spaces followed by an operator
        var content = new byte[8 * 1024 * 1024];
        Array.Fill(content, (byte)' ');
        content[^3] = (byte)'q';
        content[^1] = (byte)'Q';
        var resolver = new TestObjectResolver();
        var bomb = new PdfStream(
            new PdfDictionary { [PdfNames.Filter] = new PdfName("FlateDecode") },
            TestEncoders.ZlibCompress(content));
        var page = CreatePage(resolver, resolver.Add(4, bomb));

        // Act: read the content with a limit below its size, and with a limit above it
        var tooLarge = Assert.Throws<PdfFormatException>(() => page.GetContentData(1024 * 1024));
        var tooLargeOperations = Assert.Throws<PdfFormatException>(() => page.GetContentOperations(1024 * 1024));
        var tooLargeWithIssues = Assert.Throws<PdfFormatException>(() => page.GetContentOperations(1024 * 1024));
        var (operations, issues) = page.ReadContentOperations(16 * 1024 * 1024);

        // Assert: the low limit is named in the error, and the larger one reads the two operators
        Assert.Contains("1048576", tooLarge.Message, StringComparison.Ordinal);
        Assert.Contains("1048576", tooLargeOperations.Message, StringComparison.Ordinal);
        Assert.Contains("1048576", tooLargeWithIssues.Message, StringComparison.Ordinal);
        Assert.Equal(["q", "Q"], operations.Select(operation => operation.Operator));
        Assert.Empty(issues);
        Assert.Throws<ArgumentOutOfRangeException>(() => page.GetContentOperations(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => page.GetContentOperations(-1));
    }

    /// <summary>
    ///     Proves that the parameterless content methods use the 64 MiB limit of the interpreter's default, not the
    ///     512 MiB limit of one decoded stream.
    /// </summary>
    [Fact]
    public void PdfPage_GetContentData_DefaultLimit_Is64MiBLikeTheInterpreter()
    {
        // Arrange: a Flate stream of 64 MiB of spaces (the limit exactly), and one of 64 MiB plus one byte
        var atLimit = new byte[64 * 1024 * 1024];
        Array.Fill(atLimit, (byte)' ');
        var beyond = new byte[atLimit.Length + 1];
        Array.Fill(beyond, (byte)' ');
        var resolver = new TestObjectResolver();
        var flate = new PdfName("FlateDecode");
        var exactPage = CreatePage(resolver, resolver.Add(4, new PdfStream(new PdfDictionary { [PdfNames.Filter] = flate }, TestEncoders.ZlibCompress(atLimit))));
        var beyondPage = CreatePage(resolver, resolver.Add(5, new PdfStream(new PdfDictionary { [PdfNames.Filter] = flate }, TestEncoders.ZlibCompress(beyond))));

        // Act: read both with the defaults
        var exact = exactPage.GetContentData();

        // Assert: the content at the limit is returned and the content beyond it is refused, by both methods
        Assert.Equal(atLimit.Length, exact.Length);
        Assert.Equal(PdfInterpreterOptions.Default.MaxContentBytes, exact.Length);
        Assert.Throws<PdfFormatException>(() => beyondPage.GetContentData());
        Assert.Throws<PdfFormatException>(() => beyondPage.GetContentOperations());
    }

    /// <summary>
    ///     Proves that the content methods fail with the resolver's error, such as a disposed document.
    /// </summary>
    [Fact]
    public void PdfPage_GetContentData_ResolverDisposed_ThrowsObjectDisposedException()
    {
        // Arrange: a page whose resolver refuses every request, as a disposed document does
        var box = new PdfRectangle(0, 0, 100, 100);
        var dictionary = new PdfDictionary { [PdfNames.Contents] = new PdfReference(4, 0) };
        var page = new PdfPage(new DisposedResolver(), 0, null, dictionary, box, box, 0, []);

        // Act / Assert: the geometry stays readable, the content methods refuse
        Assert.Equal(box, page.MediaBox);
        Assert.Throws<ObjectDisposedException>(() => page.GetContentStreams());
        Assert.Throws<ObjectDisposedException>(() => page.GetContentData());
    }

    /// <summary>
    ///     Proves that a rectangle is normalized so that its width and height are never negative.
    /// </summary>
    [Fact]
    public void PdfRectangle_Constructor_ReversedCorners_Normalizes()
    {
        // Act: create a rectangle from the upper-right and lower-left corners
        var rectangle = new PdfRectangle(300, 400, -10, 20.5);

        // Assert: ordered coordinates and positive size
        Assert.Equal(-10, rectangle.Left);
        Assert.Equal(20.5, rectangle.Bottom);
        Assert.Equal(300, rectangle.Right);
        Assert.Equal(400, rectangle.Top);
        Assert.Equal(310, rectangle.Width);
        Assert.Equal(379.5, rectangle.Height);
        Assert.Equal(new PdfRectangle(-10, 20.5, 300, 400), rectangle);
        Assert.Equal("[-10 20.5 300 400]", rectangle.ToString());
    }

    /// <summary>
    ///     Proves that a coordinate that is not finite is rejected.
    /// </summary>
    /// <param name="value">The invalid coordinate.</param>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void PdfRectangle_Constructor_NonFiniteCoordinate_ThrowsArgumentOutOfRangeException(double value)
    {
        // Act / Assert: each position is checked
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfRectangle(value, 0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfRectangle(0, value, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfRectangle(0, 0, value, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfRectangle(0, 0, 1, value));
    }

    /// <summary>
    ///     Proves that a rectangle is read from an array of four numbers, through references, and that other
    ///     values are rejected.
    /// </summary>
    [Fact]
    public void PdfRectangle_TryRead_Values_AcceptsOnlyFourNumbers()
    {
        // Arrange: a valid indirect array with an indirect real, and invalid values
        var resolver = new TestObjectResolver();
        var valid = resolver.Add(1, new PdfArray(
            [new PdfInteger(0), resolver.Add(2, new PdfReal(0.5)), new PdfInteger(612), new PdfInteger(792)]));
        var three = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(1)]);
        var name = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(1), new PdfName("One")]);

        // Act: read each value
        var readValid = PdfRectangle.TryRead(valid, resolver, out var rectangle);
        var readThree = PdfRectangle.TryRead(three, resolver, out _);
        var readName = PdfRectangle.TryRead(name, resolver, out _);
        var readNull = PdfRectangle.TryRead(null, resolver, out _);

        // Assert: only the array of four numbers is a rectangle
        Assert.True(readValid);
        Assert.Equal(new PdfRectangle(0, 0.5, 612, 792), rectangle);
        Assert.False(readThree);
        Assert.False(readName);
        Assert.False(readNull);
    }

    /// <summary>
    ///     Proves that the overlap of two rectangles is computed, and that rectangles without a common region have
    ///     none.
    /// </summary>
    [Fact]
    public void PdfRectangle_Intersect_Rectangles_ReturnsOverlap()
    {
        // Arrange: a base rectangle, an overlapping one, a touching one, and a distant one
        var area = new PdfRectangle(0, 0, 100, 100);

        // Act: intersect them
        var overlap = area.Intersect(new PdfRectangle(50, -50, 150, 50));
        var touching = area.Intersect(new PdfRectangle(100, 0, 200, 100));
        var distant = area.Intersect(new PdfRectangle(500, 500, 600, 600));

        // Assert: only the overlapping pair has a region in common
        Assert.Equal(new PdfRectangle(50, 0, 100, 50), overlap);
        Assert.Null(touching);
        Assert.Null(distant);
    }

    /// <summary>
    ///     Proves that setting the media box writes the page's own entry, with whole coordinates as integers, and
    ///     limits the crop box to the new media box.
    /// </summary>
    [Fact]
    public void PdfPage_MediaBox_Set_WritesEntryAndLimitsCropBox()
    {
        // Arrange: a Letter page with a crop box inset by 10
        var dictionary = new PdfDictionary();
        var page = new PdfPage(new TestObjectResolver(), 0, null, dictionary, new PdfRectangle(0, 0, 612, 792), new PdfRectangle(10, 10, 602, 782), 0, [], null, new PdfRectangle(10, 10, 602, 782));

        // Act: shrink the media box to a box with a fractional edge
        page.MediaBox = new PdfRectangle(0, 0, 300, 400.5);

        // Assert: the entry, the new media box, and the crop box limited to it
        var entry = Assert.IsType<PdfArray>(dictionary[PdfNames.MediaBox]);
        Assert.IsType<PdfInteger>(entry[2]);
        Assert.Equal(400.5, Assert.IsType<PdfReal>(entry[3]).Value);
        Assert.Equal(new PdfRectangle(0, 0, 300, 400.5), page.MediaBox);
        Assert.Equal(new PdfRectangle(10, 10, 300, 400.5), page.CropBox);
    }

    /// <summary>
    ///     Proves that setting the crop box writes the entry as given and reports it limited to the media box.
    /// </summary>
    [Fact]
    public void PdfPage_CropBox_Set_WritesEntryLimitedToMediaBox()
    {
        // Arrange: a page of 200 by 100
        var dictionary = new PdfDictionary();
        var box = new PdfRectangle(0, 0, 200, 100);
        var page = new PdfPage(new TestObjectResolver(), 0, null, dictionary, box, box, 0, []);

        // Act: set a crop box reaching beyond the media box
        page.CropBox = new PdfRectangle(50, 50, 300, 300);

        // Assert: written as given, reported limited
        Assert.Equal(new PdfInteger(300).Value, Assert.IsType<PdfInteger>(Assert.IsType<PdfArray>(dictionary[PdfNames.CropBox])[2]).Value);
        Assert.Equal(new PdfRectangle(50, 50, 200, 100), page.CropBox);
    }

    /// <summary>
    ///     Proves that setting the rotation writes the normalized value and refuses values that are not multiples
    ///     of 90.
    /// </summary>
    /// <param name="value">The rotation set.</param>
    /// <param name="expected">The normalized rotation.</param>
    [Theory]
    [InlineData(-90, 270)]
    [InlineData(450, 90)]
    [InlineData(0, 0)]
    [InlineData(-720, 0)]
    public void PdfPage_Rotation_Set_WritesNormalizedValue(int value, int expected)
    {
        // Arrange: a page without rotation
        var page = CreatePage(new TestObjectResolver(), null);

        // Act: set the rotation
        page.Rotation = value;

        // Assert: the normalized value in the property and the entry
        Assert.Equal(expected, page.Rotation);
        Assert.Equal(expected, Assert.IsType<PdfInteger>(page.Dictionary[PdfNames.Rotate]).Value);
        Assert.Throws<ArgumentOutOfRangeException>(() => page.Rotation = 45);
    }

    /// <summary>
    ///     Proves that setting the content replaces it with a new unfiltered stream object.
    /// </summary>
    [Fact]
    public void PdfPage_SetContent_ExistingContent_ReplacedByNewStream()
    {
        // Arrange: a page with content, owned by a tracking resolver
        var resolver = new TrackingTestResolver();
        var page = CreateTrackedPage(resolver, resolver.Add(4, Stream("old")));

        // Act: set new content
        page.SetContent("0 0 m 10 10 l S"u8);

        // Assert: a reference to a new object holding the content
        var reference = Assert.IsType<PdfReference>(page.Dictionary[PdfNames.Contents]);
        Assert.Equal(1000, reference.Id.Number);
        Assert.Equal("0 0 m 10 10 l S", Encoding.ASCII.GetString(page.GetContentData()));
    }

    /// <summary>
    ///     Proves that appended content follows the existing content for every form of <c>/Contents</c>.
    /// </summary>
    /// <param name="form">The form of the existing content.</param>
    [Theory]
    [InlineData("none")]
    [InlineData("reference")]
    [InlineData("direct-stream")]
    [InlineData("direct-array")]
    [InlineData("indirect-array")]
    public void PdfPage_AppendContent_ContentForms_JoinsAfterExisting(string form)
    {
        // Arrange: a page whose content has the given form
        var resolver = new TrackingTestResolver();
        PdfObject? contents = form switch
        {
            "reference" => resolver.Add(4, Stream("A")),
            "direct-stream" => Stream("A"),
            "direct-array" => new PdfArray([resolver.Add(4, Stream("A"))]),
            "indirect-array" => resolver.Add(5, new PdfArray([resolver.Add(4, Stream("A"))])),
            _ => null,
        };
        var page = CreateTrackedPage(resolver, contents);

        // Act: append content
        page.AppendContent("B"u8);

        // Assert: the joined content, and every part an indirect stream
        var expected = form == "none" ? "B" : "A\nB";
        Assert.Equal(expected, Encoding.ASCII.GetString(page.GetContentData()));
        Assert.All(ContentEntries(resolver, page), part => Assert.IsType<PdfReference>(part));
    }

    /// <summary>
    ///     Proves that the content methods of a page that does not belong to a document are refused.
    /// </summary>
    [Fact]
    public void PdfPage_SetContent_NoDocument_ThrowsInvalidOperationException()
    {
        // Arrange: a page without a tracker
        var page = CreatePage(new TestObjectResolver(), null);

        // Act / Assert: both content methods are refused
        Assert.Throws<InvalidOperationException>(() => page.SetContent("q Q"u8));
        Assert.Throws<InvalidOperationException>(() => page.AppendContent("q Q"u8));
    }

    /// <summary>
    ///     Proves that the content operations of a page are parsed from its joined content, so an operation split
    ///     over two content streams is one operation and the indexes run across the streams.
    /// </summary>
    [Fact]
    public void PdfPage_GetContentOperations_TwoContentParts_IndexedAcrossParts()
    {
        // Arrange: a page whose cm operands are in the first stream and its operator in the second
        var resolver = new TestObjectResolver();
        var page = CreatePage(resolver, new PdfArray([Stream("q 1 0 0 1 5 5"), resolver.Add(4, Stream("cm 0 0 m Q"))]));

        // Act: get the operations
        var (operations, issues) = page.ReadContentOperations();

        // Assert: four operations in content order, cm with its six operands, and no issues
        Assert.Equal(["q", "cm", "m", "Q"], operations.Select(operation => operation.Operator));
        Assert.Equal(6, operations[1].Operands.Count);
        Assert.Empty(issues);
        Assert.Empty(CreatePage(resolver, null).GetContentOperations());
    }

    /// <summary>
    ///     Proves that malformed content is parsed around its defects, which are reported with offsets into the
    ///     joined content.
    /// </summary>
    [Fact]
    public void PdfPage_GetContentOperations_MalformedContent_ReportsIssues()
    {
        // Arrange: a page whose second stream holds a stray parenthesis
        var resolver = new TestObjectResolver();
        var page = CreatePage(resolver, new PdfArray([Stream("q"), Stream("1 ) w Q")]));

        // Act: get the operations with and without the issues
        var (operations, issues) = page.ReadContentOperations();
        var plain = page.GetContentOperations();

        // Assert: every operation is read, and the issue is at offset 4 of "q\n1 ) w Q"
        Assert.Equal(["q", "w", "Q"], operations.Select(operation => operation.Operator));
        Assert.Equal(3, plain.Count);
        var issue = Assert.Single(issues);
        Assert.Equal(PdfContentIssueKind.SyntaxError, issue.Kind);
        Assert.Equal(4, issue.Offset);
    }

    /// <summary>
    ///     Proves that content operations replace the page's content as one new stream holding their serialized
    ///     bytes.
    /// </summary>
    [Fact]
    public void PdfPage_SetContent_Operations_StoredAsSerializedStream()
    {
        // Arrange: a page with content, owned by a tracking resolver, and the edited operations
        var resolver = new TrackingTestResolver();
        var page = CreateTrackedPage(resolver, resolver.Add(4, Stream("q 0 0 m Q")));
        var operations = page.GetContentOperations().ToList();
        operations.RemoveAt(1);
        operations.Insert(1, new PdfContentOperation("re", new PdfInteger(0), new PdfInteger(0), new PdfReal(10.5), new PdfInteger(5)));

        // Act: store the operations
        page.SetContent(operations);

        // Assert: a reference to a new object holding the serialized operations
        var reference = Assert.IsType<PdfReference>(page.Dictionary[PdfNames.Contents]);
        Assert.Equal(1000, reference.Id.Number);
        Assert.Equal("q\n0 0 10.5 5 re\nQ\n", Encoding.ASCII.GetString(page.GetContentData()));
    }

    /// <summary>
    ///     Proves that storing content operations is refused for a page outside a document and for a null list,
    ///     leaving the page unchanged.
    /// </summary>
    [Fact]
    public void PdfPage_SetContent_OperationsNoDocument_ThrowsInvalidOperationException()
    {
        // Arrange: a page without a tracker, and a tracked page
        var page = CreatePage(new TestObjectResolver(), null);
        var resolver = new TrackingTestResolver();
        var tracked = CreateTrackedPage(resolver, null);

        // Act / Assert: refused, and nothing is stored
        Assert.Throws<InvalidOperationException>(() => page.SetContent([new PdfContentOperation("q")]));
        Assert.Throws<ArgumentNullException>(() => tracked.SetContent((IEnumerable<PdfContentOperation>)null!));
        Assert.Throws<ArgumentException>(() => tracked.SetContent(new PdfContentOperation[] { null! }));
        Assert.False(tracked.Dictionary.ContainsKey(PdfNames.Contents));
    }

    /// <summary>
    ///     Proves that the standard paper sizes have their documented dimensions.
    /// </summary>
    [Fact]
    public void PdfPageSize_StandardSizes_HaveDocumentedDimensions()
    {
        // Act / Assert: every size, portrait, from the origin
        Assert.Equal(new PdfRectangle(0, 0, 612, 792), PdfPageSize.Letter);
        Assert.Equal(new PdfRectangle(0, 0, 612, 1008), PdfPageSize.Legal);
        Assert.Equal(new PdfRectangle(0, 0, 841.89, 1190.55), PdfPageSize.A3);
        Assert.Equal(new PdfRectangle(0, 0, 595.28, 841.89), PdfPageSize.A4);
        Assert.Equal(new PdfRectangle(0, 0, 419.53, 595.28), PdfPageSize.A5);
    }

    /// <summary>
    ///     Proves that content appended with a builder to a page with content wraps the existing content in q and
    ///     Q, and that a blank page simply gets the content.
    /// </summary>
    [Fact]
    public void PdfPage_BeginContent_Append_WrapsExistingContentInSaveRestore()
    {
        // Arrange: a page with content and a blank page
        var resolver = new TrackingTestResolver();
        var page = CreateBuildablePage(resolver, resolver.Add(4, Stream("1 0 0 1 9 9 cm")));
        var blank = CreateBuildablePage(resolver, null);

        // Act: append a rectangle to both
        page.BeginContent().Rectangle(0, 0, 1, 1).Fill().Finish();
        blank.BeginContent(PdfContentPlacement.Append).Rectangle(0, 0, 1, 1).Fill().Finish();

        // Assert: the existing content in q … Q, then the new content in its own q … Q; the blank page has only the
        // new content
        Assert.Equal("q\n\n1 0 0 1 9 9 cm\nQ\nq\n0 0 1 1 re\nf\nQ\n", Encoding.ASCII.GetString(page.GetContentData()));
        Assert.Equal("0 0 1 1 re\nf\n", Encoding.ASCII.GetString(blank.GetContentData()));
    }

    /// <summary>
    ///     Proves that many appends to a page wrap its existing content once, so the q nesting never exceeds one
    ///     level, and that a blank page's first content is wrapped by the second append.
    /// </summary>
    [Fact]
    public void PdfPage_BeginContent_ManyAppends_NestOneLevel()
    {
        // Arrange: a page whose content changes the graphics state, and a blank page
        var resolver = new TrackingTestResolver();
        var page = CreateBuildablePage(resolver, resolver.Add(4, Stream("5 w")));
        var blank = CreateBuildablePage(resolver, null);

        // Act: append 30 rectangles to the page, and two to the blank page
        for (var index = 0; index < 30; index++)
        {
            page.BeginContent().Rectangle(index, 0, 1, 1).Fill().Finish();
        }

        blank.BeginContent().Rectangle(0, 0, 1, 1).Fill().Finish();
        blank.BeginContent().Rectangle(2, 0, 1, 1).Fill().Finish();

        // Assert: the existing content wrapped once, every appended part isolated, and one level of nesting
        var content = Encoding.ASCII.GetString(page.GetContentData());
        Assert.StartsWith("q\n\n5 w\nQ\nq\n0 0 1 1 re\nf\nQ\n\nq\n1 0 1 1 re\nf\nQ\n", content, StringComparison.Ordinal);
        Assert.Equal((1, 0), QNesting(content));
        Assert.Equal(
            "q\n\n0 0 1 1 re\nf\n\nQ\nq\n2 0 1 1 re\nf\nQ\n",
            Encoding.ASCII.GetString(blank.GetContentData()));
    }

    /// <summary>
    ///     Proves that content appended as raw bytes after built content ends the isolation, so the next built
    ///     content wraps the existing content again.
    /// </summary>
    [Fact]
    public void PdfPage_BeginContent_AppendAfterRawContent_WrapsAgain()
    {
        // Arrange: a page whose content changes the graphics state
        var resolver = new TrackingTestResolver();
        var page = CreateBuildablePage(resolver, resolver.Add(4, Stream("5 w")));

        // Act: build twice, append raw bytes that change the state, then build again
        page.BeginContent().Rectangle(0, 0, 1, 1).Fill().Finish();
        page.BeginContent().MoveTo(0, 0).LineTo(5, 5).Stroke().Finish();
        page.AppendContent("1 0 0 rg"u8);
        page.BeginContent().Rectangle(0, 0, 2, 2).Fill().Finish();

        // Assert: the second build only isolates itself; the third wraps everything before it once more
        Assert.Equal(
            "q\n\nq\n\n5 w\nQ\nq\n0 0 1 1 re\nf\nQ\n\nq\n0 0 m\n5 5 l\nS\nQ\n\n1 0 0 rg\nQ\nq\n0 0 2 2 re\nf\nQ\n",
            Encoding.ASCII.GetString(page.GetContentData()));
    }

    /// <summary>
    ///     Proves that content built with the replace placement replaces the page's content.
    /// </summary>
    [Fact]
    public void PdfPage_BeginContent_Replace_ReplacesExistingContent()
    {
        // Arrange: a page with content
        var resolver = new TrackingTestResolver();
        var page = CreateBuildablePage(resolver, resolver.Add(4, Stream("old")));

        // Act: replace it
        page.BeginContent(PdfContentPlacement.Replace).MoveTo(0, 0).LineTo(5, 5).Stroke().Finish();

        // Assert: only the new content
        Assert.Equal("0 0 m\n5 5 l\nS\n", Encoding.ASCII.GetString(page.GetContentData()));
    }

    /// <summary>
    ///     Proves that a builder is refused for a page outside a document and for an undefined placement.
    /// </summary>
    [Fact]
    public void PdfPage_BeginContent_NoDocumentOrUndefinedPlacement_Throws()
    {
        // Arrange: a page without a tracker, and a page of a document
        var detached = CreatePage(new TestObjectResolver(), null);
        var page = CreateBuildablePage(new TrackingTestResolver(), null);

        // Act / Assert: no document, and an undefined placement
        Assert.Throws<InvalidOperationException>(() => detached.BeginContent());
        Assert.Throws<ArgumentOutOfRangeException>(() => page.BeginContent((PdfContentPlacement)5));
    }

    /// <summary>
    ///     Proves that registering a resource on a page that inherits its resources copies them into the page's own
    ///     dictionary, leaving the inherited dictionary unchanged.
    /// </summary>
    [Fact]
    public void PdfPage_BeginContent_InheritedResources_CopiedIntoPage()
    {
        // Arrange: a page that inherits resources holding /F1 and a procedure set
        var resolver = new TrackingTestResolver();
        var inheritedFonts = new PdfDictionary { ["F1"] = resolver.Add(7, new PdfDictionary()) };
        var inherited = new PdfDictionary
        {
            ["Font"] = resolver.Add(8, inheritedFonts),
            ["ProcSet"] = new PdfArray([new PdfName("PDF")]),
        };
        var page = CreateBuildablePage(resolver, null, inherited);

        // Act: use a font on the page
        page.BeginContent().SetFont(PdfStandardFont.Helvetica, 10).Finish();

        // Assert: the page's own direct dictionary holds /F1 and /F2; the inherited fonts are unchanged
        var own = Assert.IsType<PdfDictionary>(page.Dictionary[PdfNames.Resources]);
        Assert.Same(own, page.Resources);
        var ownFonts = Assert.IsType<PdfDictionary>(own["Font"]);
        Assert.Equal(["F1", "F2"], ownFonts.Keys.Select(key => key.Value));
        Assert.Single(inheritedFonts);
        Assert.Same(inherited["ProcSet"], own["ProcSet"]);
    }

    /// <summary>
    ///     Proves that a page without resources gets its empty dictionary attached on first registration, and that a
    ///     page's own indirect dictionary is copied into a direct dictionary of the page, leaving it unchanged.
    /// </summary>
    [Fact]
    public void PdfPage_BeginContent_DetachedAndIndirectResources_BecomeDirect()
    {
        // Arrange: a page without resources, and a page whose own /Resources is an indirect dictionary
        var resolver = new TrackingTestResolver();
        var detached = CreateBuildablePage(resolver, null);
        var shared = new PdfDictionary();
        var indirect = CreateBuildablePage(resolver, null, shared);
        indirect.Dictionary[PdfNames.Resources] = resolver.Add(9, shared);

        // Act: use a graphics state on both
        var state = new PdfExtGState { FillAlpha = 0.5 };
        detached.BeginContent().SetGraphicsState(state).Finish();
        indirect.BeginContent().SetGraphicsState(state).Finish();

        // Assert: the detached dictionary is now the page's entry; the indirect one is replaced by a direct copy
        Assert.Same(detached.Resources, detached.Dictionary[PdfNames.Resources]);
        Assert.True(detached.Resources.ContainsKey("ExtGState"));
        Assert.Same(indirect.Resources, indirect.Dictionary[PdfNames.Resources]);
        Assert.True(indirect.Resources.ContainsKey("ExtGState"));
        Assert.Empty(shared);
    }

    /// <summary>
    ///     Proves that registering resources on one of two pages that share an indirect <c>/Resources</c> dictionary,
    ///     or a page whose direct dictionary names a shared indirect <c>/Font</c> dictionary, leaves the shared
    ///     dictionaries and the other page unchanged.
    /// </summary>
    [Fact]
    public void PdfPage_BeginContent_SharedIndirectResources_OtherPageUnchanged()
    {
        // Arrange: two pages sharing an indirect /Resources whose /Font is indirect too, and a third page with a
        // direct /Resources naming the same indirect /Font
        var resolver = new TrackingTestResolver();
        var sharedFonts = new PdfDictionary { ["F1"] = resolver.Add(7, new PdfDictionary()) };
        var sharedFontsReference = resolver.Add(8, sharedFonts);
        var sharedResources = new PdfDictionary { ["Font"] = sharedFontsReference };
        var sharedResourcesReference = resolver.Add(9, sharedResources);
        var first = CreateBuildablePage(resolver, null, sharedResources);
        first.Dictionary[PdfNames.Resources] = sharedResourcesReference;
        var second = CreateBuildablePage(resolver, null, sharedResources);
        second.Dictionary[PdfNames.Resources] = sharedResourcesReference;
        var directResources = new PdfDictionary { ["Font"] = sharedFontsReference };
        var third = CreateBuildablePage(resolver, null, directResources);
        third.Dictionary[PdfNames.Resources] = directResources;

        // Act: use a font and a graphics state on the first page, and a font on the third
        first.BeginContent()
            .SetGraphicsState(new PdfExtGState { FillAlpha = 0.5 })
            .SetFont(PdfStandardFont.Helvetica, 10)
            .Finish();
        third.BeginContent().SetFont(PdfStandardFont.Courier, 10).Finish();

        // Assert: the first page has a direct copy with /F1, /F2, and the state; the third keeps its direct
        // dictionary with a direct /Font copy; the shared dictionaries and the second page are unchanged
        var firstFonts = Assert.IsType<PdfDictionary>(first.Resources["Font"]);
        Assert.Equal(["F1", "F2"], firstFonts.Keys.Select(key => key.Value));
        Assert.True(first.Resources.ContainsKey("ExtGState"));
        Assert.Same(directResources, third.Dictionary[PdfNames.Resources]);
        Assert.Equal(["F1", "F2"], Assert.IsType<PdfDictionary>(directResources["Font"]).Keys.Select(key => key.Value));
        Assert.Equal(["Font"], sharedResources.Keys.Select(key => key.Value));
        Assert.Same(sharedFontsReference, sharedResources["Font"]);
        Assert.Equal(["F1"], sharedFonts.Keys.Select(key => key.Value));
        Assert.Same(sharedResourcesReference, second.Dictionary[PdfNames.Resources]);
    }

    /// <summary>
    ///     Proves that prepended content precedes the existing content for every form of <c>/Contents</c>.
    /// </summary>
    /// <param name="form">The form of the existing content.</param>
    [Theory]
    [InlineData("none")]
    [InlineData("reference")]
    [InlineData("direct-stream")]
    [InlineData("direct-array")]
    [InlineData("indirect-array")]
    public void PdfPage_PrependContent_ContentForms_JoinsBeforeExisting(string form)
    {
        // Arrange: a page whose content has the given form
        var resolver = new TrackingTestResolver();
        PdfObject? contents = form switch
        {
            "reference" => resolver.Add(4, Stream("A")),
            "direct-stream" => Stream("A"),
            "direct-array" => new PdfArray([resolver.Add(4, Stream("A"))]),
            "indirect-array" => resolver.Add(5, new PdfArray([resolver.Add(4, Stream("A"))])),
            _ => null,
        };
        var page = CreateTrackedPage(resolver, contents);

        // Act: prepend content
        page.PrependContent("B"u8);

        // Assert: the joined content, and every part an indirect stream
        var expected = form == "none" ? "B" : "B\nA";
        Assert.Equal(expected, Encoding.ASCII.GetString(page.GetContentData()));
        Assert.All(ContentEntries(resolver, page), part => Assert.IsType<PdfReference>(part));
    }

    /// <summary>
    ///     Proves that appending to a page whose indirect <c>/Contents</c> array is shared with another page gives
    ///     the page its own copy, leaving the shared array and the other page unchanged.
    /// </summary>
    [Fact]
    public void PdfPage_AppendContent_SharedContentsArray_OtherPageUnchanged()
    {
        // Arrange: two pages whose /Contents name the same indirect array
        var resolver = new TrackingTestResolver();
        var shared = new PdfArray([resolver.Add(4, Stream("A"))]);
        var contents = resolver.Add(5, shared);
        var page = CreateTrackedPage(resolver, contents);
        var other = CreateTrackedPage(resolver, contents);

        // Act: append to the first page
        page.AppendContent("B"u8);

        // Assert: the first page has a new direct array; the shared array and the other page are unchanged
        Assert.Equal("A\nB", Encoding.ASCII.GetString(page.GetContentData()));
        Assert.NotSame(shared, Assert.IsType<PdfArray>(page.Dictionary[PdfNames.Contents]));
        Assert.Single(shared);
        Assert.Same(contents, other.Dictionary[PdfNames.Contents]);
        Assert.Equal("A", Encoding.ASCII.GetString(other.GetContentData()));
    }

    /// <summary>
    ///     Proves that prepending to, and building content on, a page whose indirect <c>/Contents</c> array is shared
    ///     with another page leaves the shared array and the other page unchanged.
    /// </summary>
    [Fact]
    public void PdfPage_PrependContent_SharedContentsArray_OtherPageUnchanged()
    {
        // Arrange: two buildable pages whose /Contents name the same indirect array
        var resolver = new TrackingTestResolver();
        var shared = new PdfArray([resolver.Add(4, Stream("A"))]);
        var contents = resolver.Add(5, shared);
        var page = CreateTrackedPage(resolver, contents);
        var built = CreateBuildablePage(resolver, contents);
        var other = CreateTrackedPage(resolver, contents);

        // Act: prepend to the first page, and append built content (which prepends q) to the second
        page.PrependContent("B"u8);
        built.BeginContent().Rectangle(0, 0, 1, 1).Fill().Finish();

        // Assert: each page has its own content; the shared array and the third page are unchanged
        Assert.Equal("B\nA", Encoding.ASCII.GetString(page.GetContentData()));
        Assert.Equal("q\n\nA\nQ\nq\n0 0 1 1 re\nf\nQ\n", Encoding.ASCII.GetString(built.GetContentData()));
        Assert.Single(shared);
        Assert.Equal("A", Encoding.ASCII.GetString(other.GetContentData()));
    }

    /// <summary>
    ///     Measures the q nesting of content: the deepest level reached and the level at the end.
    /// </summary>
    /// <param name="content">The content-stream text.</param>
    /// <returns>The deepest level and the final level.</returns>
    private static (int Deepest, int Final) QNesting(string content)
    {
        var level = 0;
        var deepest = 0;
        foreach (var token in content.Split(['\n', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            level += token switch { "q" => 1, "Q" => -1, _ => 0 };
            deepest = Math.Max(deepest, level);
        }

        return (deepest, level);
    }

    /// <summary>
    ///     Creates a page with the given content and inherited resources that belongs to a tracking resolver and a
    ///     resource cache, so that content can be built on it.
    /// </summary>
    /// <param name="resolver">The resolver that supplies and receives the page's objects.</param>
    /// <param name="contents">The <c>/Contents</c> value, or <see langword="null"/> for none.</param>
    /// <param name="resources">The effective (inherited) resources, or <see langword="null"/> for a new empty dictionary.</param>
    /// <returns>The page.</returns>
    private static PdfPage CreateBuildablePage(TrackingTestResolver resolver, PdfObject? contents, PdfDictionary? resources = null)
    {
        var dictionary = new PdfDictionary { [PdfNames.Type] = PdfNames.Page };
        if (contents is not null)
        {
            dictionary[PdfNames.Contents] = contents;
        }

        var box = new PdfRectangle(0, 0, 612, 792);
        return new PdfPage(resolver, 0, null, dictionary, box, box, 0, resources ?? [])
        {
            Tracker = resolver.Tracker,
            ResourceCache = new DemaConsulting.PdfKit.Content.DocumentResourceCache(resolver.Tracker.Add, resolver),
        };
    }

    /// <summary>
    ///     Creates a page with the given <c>/Contents</c> entry that belongs to a tracking resolver.
    /// </summary>
    /// <param name="resolver">The resolver that supplies and receives the page's objects.</param>
    /// <param name="contents">The <c>/Contents</c> value, or <see langword="null"/> for none.</param>
    /// <returns>The page.</returns>
    private static PdfPage CreateTrackedPage(TrackingTestResolver resolver, PdfObject? contents)
    {
        var dictionary = new PdfDictionary { [PdfNames.Type] = PdfNames.Page };
        if (contents is not null)
        {
            dictionary[PdfNames.Contents] = contents;
        }

        var box = new PdfRectangle(0, 0, 612, 792);
        return new PdfPage(resolver, 0, null, dictionary, box, box, 0, []) { Tracker = resolver.Tracker };
    }

    /// <summary>
    ///     Lists the parts of a page's <c>/Contents</c> as written: the value itself, or the items of its array.
    /// </summary>
    /// <param name="resolver">The resolver.</param>
    /// <param name="page">The page.</param>
    /// <returns>The parts.</returns>
    private static PdfArray ContentEntries(TrackingTestResolver resolver, PdfPage page)
    {
        var contents = page.Dictionary[PdfNames.Contents];
        return resolver.Resolve(contents) is PdfArray array ? array : [contents];
    }

    /// <summary>
    ///     Creates an unfiltered stream holding text.
    /// </summary>
    /// <param name="text">The ASCII text.</param>
    /// <returns>The stream.</returns>
    private static PdfStream Stream(string text) => new([], Encoding.ASCII.GetBytes(text));

    /// <summary>
    ///     Creates a page with the given <c>/Contents</c> entry.
    /// </summary>
    /// <param name="resolver">The resolver that supplies the page's objects.</param>
    /// <param name="contents">The <c>/Contents</c> value, or <see langword="null"/> for none.</param>
    /// <returns>The page.</returns>
    private static PdfPage CreatePage(TestObjectResolver resolver, PdfObject? contents)
    {
        var dictionary = new PdfDictionary { [PdfNames.Type] = PdfNames.Page };
        if (contents is not null)
        {
            dictionary[PdfNames.Contents] = contents;
        }

        var box = new PdfRectangle(0, 0, 612, 792);
        return new PdfPage(resolver, 0, null, dictionary, box, box, 0, []);
    }

    /// <summary>
    ///     Proves that a quadrilateral keeps the corners of a transformed rectangle in its own orientation and gives
    ///     their axis-aligned bounds.
    /// </summary>
    [Fact]
    public void PdfQuadrilateral_FromRectangle_RotatedCornersAndBounds()
    {
        // Arrange: a 4 by 2 rectangle at (1, 1) and a quarter turn moved by (10, 0)
        var rectangle = new PdfRectangle(1, 1, 5, 3);
        var transform = PdfMatrix.Rotation(90).Multiply(PdfMatrix.Translation(10, 0));

        // Act: transform it
        var quad = PdfQuadrilateral.FromRectangle(rectangle, transform);

        // Assert: (x, y) becomes (10 - y, x); the corners keep their names; the bounds contain all four
        Assert.Equal(new PdfPoint(9.0, 1.0), quad.BottomLeft);
        Assert.Equal(new PdfPoint(9.0, 5.0), quad.BottomRight);
        Assert.Equal(new PdfPoint(7.0, 5.0), quad.TopRight);
        Assert.Equal(new PdfPoint(7.0, 1.0), quad.TopLeft);
        Assert.Equal(new PdfRectangle(7, 1, 9, 5), quad.GetBounds());
        Assert.Equal("[(9, 1) (9, 5) (7, 5) (7, 1)]", quad.ToString());
    }

    /// <summary>
    ///     Proves that a quadrilateral refuses corners that are not finite numbers.
    /// </summary>
    [Fact]
    public void PdfQuadrilateral_NonFiniteCorners_ThrowArgumentOutOfRangeException()
    {
        // Arrange: a finite corner and a transformation that overflows
        var origin = (0.0, 0.0);
        var huge = new PdfMatrix(1e300, 0, 0, 1e300, 0, 0);

        // Act / Assert: a NaN corner and an overflowing transformation are refused; the internal form reports it
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfQuadrilateral(origin, origin, (double.NaN, 0.0), origin));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfQuadrilateral.FromRectangle(new PdfRectangle(0, 0, 1e300, 1e300), huge));
        Assert.False(PdfQuadrilateral.TryCreate(huge, 0, 0, 1e300, 1e300, out var quad));
        Assert.Equal(default, quad);
    }

    /// <summary>
    ///     Proves that the display transformation of each rotation with an offset crop box is the documented matrix,
    ///     maps the crop box to the top-left-origin display rectangle of the displayed size, and puts the corner the
    ///     viewer shows at the top left at the origin.
    /// </summary>
    /// <param name="rotation">The page rotation.</param>
    /// <param name="a">The expected matrix element a.</param>
    /// <param name="b">The expected matrix element b.</param>
    /// <param name="c">The expected matrix element c.</param>
    /// <param name="d">The expected matrix element d.</param>
    /// <param name="e">The expected matrix element e.</param>
    /// <param name="f">The expected matrix element f.</param>
    /// <param name="topLeftX">The page-space x of the corner displayed at the top left.</param>
    /// <param name="topLeftY">The page-space y of the corner displayed at the top left.</param>
    [Theory]
    [InlineData(0, 1, 0, 0, -1, -10, 320, 10, 320)]
    [InlineData(90, 0, 1, 1, 0, -20, -10, 10, 20)]
    [InlineData(180, -1, 0, 0, 1, 110, -20, 110, 20)]
    [InlineData(270, 0, -1, -1, 0, 320, 110, 110, 320)]
    public void PdfPage_DisplayTransform_Rotations_CropBoxToTopLeftOrigin(
        int rotation, double a, double b, double c, double d, double e, double f, double topLeftX, double topLeftY)
    {
        // Arrange: a 100 by 300 crop box at (10, 20) inside a larger media box, rotated
        var crop = new PdfRectangle(10, 20, 110, 320);
        var page = new PdfPage(new TestObjectResolver(), 0, null, [], new PdfRectangle(0, 0, 500, 500), crop, rotation, []);

        // Act: read the transformation, the displayed size, and the crop box and its corner in display space
        var transform = page.DisplayTransform;
        var displayed = page.ToDisplay(crop);
        var origin = page.ToDisplay(topLeftX, topLeftY);

        // Assert: the documented matrix; quarter turns swap the displayed width and height
        Assert.Equal(new PdfMatrix(a, b, c, d, e, f), transform);
        var swapped = rotation is 90 or 270;
        Assert.Equal(swapped ? 300 : 100, page.DisplayWidth);
        Assert.Equal(swapped ? 100 : 300, page.DisplayHeight);
        Assert.Equal(new PdfDisplayRectangle(0, 0, page.DisplayWidth, page.DisplayHeight), displayed);
        Assert.Equal(new PdfPoint(0.0, 0.0), origin);
    }

    /// <summary>
    ///     Proves that a point near the top of an unrotated page maps near the top of the display, and that a page-space
    ///     quadrilateral maps to the bounds of its transformed corners.
    /// </summary>
    [Fact]
    public void PdfPage_ToDisplay_PointAndQuadrilateral_YDownBounds()
    {
        // Arrange: an unrotated Letter page and a glyph-sized quadrilateral rotated a quarter turn at (100, 700)
        var box = new PdfRectangle(0, 0, 612, 792);
        var page = new PdfPage(new TestObjectResolver(), 0, null, [], box, box, 0, []);
        var quad = PdfQuadrilateral.FromRectangle(new PdfRectangle(0, 0, 10, 20), PdfMatrix.Rotation(90).Multiply(PdfMatrix.Translation(100, 700)));

        // Act: map a point and the quadrilateral
        var point = page.ToDisplay(72, 720);
        var bounds = page.ToDisplay(quad);

        // Assert: y is measured down from the top; the quadrilateral spans x 80 to 100 and page y 700 to 710
        Assert.Equal(new PdfPoint(72.0, 72.0), point);
        Assert.Equal(new PdfDisplayRectangle(80, 82, 20, 10), bounds);
        Assert.Equal(100, bounds.Right);
        Assert.Equal(92, bounds.Bottom);
    }

    /// <summary>
    ///     Proves that a page's display transformation follows edits of its crop box and rotation.
    /// </summary>
    [Fact]
    public void PdfPage_DisplayTransform_EditedGeometry_Recomputed()
    {
        // Arrange: an unrotated page
        var box = new PdfRectangle(0, 0, 200, 100);
        var page = new PdfPage(new TestObjectResolver(), 0, null, [], box, box, 0, []);

        // Act: crop and rotate it
        page.CropBox = new PdfRectangle(50, 0, 150, 100);
        page.Rotation = 90;

        // Assert: the transformation uses the new crop box and rotation
        Assert.Equal(new PdfMatrix(0, 1, 1, 0, 0, -50), page.DisplayTransform);
        Assert.Equal(new PdfPoint(0.0, 0.0), page.ToDisplay(50, 0));
    }

    /// <summary>
    ///     Proves that <see cref="PdfPage.UserUnit"/> is the page's positive number, 1 when it is missing, not a number,
    ///     not positive, or not finite, and that it is not inherited from the page tree.
    /// </summary>
    /// <param name="entry">The page dictionary text of the <c>/UserUnit</c> entry, or empty for none.</param>
    /// <param name="expected">The expected value.</param>
    [Theory]
    [InlineData("", 1.0)]
    [InlineData("/UserUnit 2.5", 2.5)]
    [InlineData("/UserUnit 3", 3.0)]
    [InlineData("/UserUnit 0", 1.0)]
    [InlineData("/UserUnit -2", 1.0)]
    [InlineData("/UserUnit /Big", 1.0)]
    [InlineData("/UserUnit 7 0 R", 4.0)]
    [InlineData("/UserUnit 8 0 R", 1.0)]
    public void PdfPage_UserUnit_ValuesAndDefault(string entry, double expected)
    {
        // Arrange: a document whose page has the entry, where object 7 is the number 4 and object 8 is a reference
        // cycle, and whose page tree node has a /UserUnit of its own, which the page does not inherit
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /UserUnit 9 >>")
            .Object(3, $"<< /Type /Page /Parent 2 0 R {entry} >>")
            .Object(7, "4")
            .Object(8, "8 0 R")
            .ClassicXref("/Root 1 0 R")
            .Build();
        var document = PdfDocument.Open(data);
        var page = document.Pages[0];

        // Act: dispose the document, to prove the value is captured with the page
        document.Dispose();

        // Assert: the effective value
        Assert.Equal(expected, page.UserUnit);
    }

    /// <summary>
    ///     Proves that the display transformation stays in default user space units for a page with a
    ///     <c>/UserUnit</c>, and that the scaled variant multiplies every display coordinate by it.
    /// </summary>
    [Fact]
    public void PdfPage_GetDisplayTransform_ApplyUserUnit_Scales()
    {
        // Arrange: a rotated page with a crop box offset and a user unit of 2
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 500 500] /CropBox [10 20 110 320] /Rotate 90 /UserUnit 2 >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(data);
        var page = document.Pages[0];

        // Act: read both variants
        var plain = page.GetDisplayTransform(applyUserUnit: false);
        var scaled = page.GetDisplayTransform(applyUserUnit: true);

        // Assert: the property and the unscaled variant are the default-unit matrix; the scaled one doubles the display
        Assert.Equal(new PdfMatrix(0, 1, 1, 0, -20, -10), page.DisplayTransform);
        Assert.Equal(page.DisplayTransform, plain);
        Assert.Equal(new PdfMatrix(0, 2, 2, 0, -40, -20), scaled);
        Assert.Equal(new PdfPoint(0.0, 0.0), page.ToDisplay(10, 20));
        Assert.Equal(new PdfPoint(600.0, 200.0), scaled.Transform(110, 320));
        Assert.Equal(300, page.DisplayWidth);
    }

    /// <summary>
    ///     Proves that a page without <c>/UserUnit</c> has the same scaled and unscaled display transformation.
    /// </summary>
    [Fact]
    public void PdfPage_GetDisplayTransform_NoUserUnit_SameBothWays()
    {
        // Arrange: a page without /UserUnit
        var box = new PdfRectangle(0, 0, 200, 100);
        var page = new PdfPage(new TestObjectResolver(), 0, null, [], box, box, 270, []);

        // Act / Assert: both variants are equal
        Assert.Equal(1.0, page.UserUnit);
        Assert.Equal(page.GetDisplayTransform(false), page.GetDisplayTransform(true));
    }

    /// <summary>
    ///     Proves that a display rectangle keeps its values, computes its far edges, and refuses values that are not
    ///     finite and negative sizes.
    /// </summary>
    [Fact]
    public void PdfDisplayRectangle_Values_ValidatedAndExposed()
    {
        // Arrange / Act: a valid rectangle
        var rectangle = new PdfDisplayRectangle(1.5, 2, 3, 4);

        // Assert: the values, the far edges, and the diagnostic text; invalid values are refused
        Assert.Equal((1.5, 2.0, 3.0, 4.0), (rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height));
        Assert.Equal((4.5, 6.0), (rectangle.Right, rectangle.Bottom));
        Assert.Equal("{1.5 2 3 4}", rectangle.ToString());
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfDisplayRectangle(double.NaN, 0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfDisplayRectangle(0, double.PositiveInfinity, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfDisplayRectangle(0, 0, -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfDisplayRectangle(0, 0, 1, double.NaN));
        Assert.False(PdfDisplayRectangle.TryCreate(PdfMatrix.Identity, new PdfQuadrilateral((-1e308, 0), (1e308, 0), (1e308, 1), (-1e308, 1)), out _));
    }

    /// <summary>
    ///     Proves that a page lists the annotations of its <c>/Annots</c> array, in order, with their display rectangles,
    ///     and reports the entries it skips.
    /// </summary>
    [Fact]
    public void PdfPage_GetAnnotations_AnnotsArray_ListedWithIssues()
    {
        // Arrange: a page rotated 90 with an indirect link, a direct note, and a number in /Annots
        var resolver = new TestObjectResolver();
        var link = resolver.Add(4, new PdfDictionary { [PdfNames.Subtype] = new PdfName("Link"), ["Rect"] = Numbers(10, 20, 30, 40) });
        var note = new PdfDictionary { [PdfNames.Subtype] = new PdfName("Text"), ["Rect"] = Numbers(50, 60, 70, 80) };
        var dictionary = new PdfDictionary { [PdfNames.Annots] = new PdfArray([link, note, new PdfInteger(3)]) };
        var box = new PdfRectangle(0, 0, 200, 100);
        var page = new PdfPage(resolver, 0, null, dictionary, box, box, 90, []);

        // Act: read the annotations, with and without the issues
        var (annotations, issues) = page.ReadAnnotations();
        var again = page.GetAnnotations();

        // Assert: the two annotations by type and position, rotated into display space; the number is reported
        Assert.Equal(2, annotations.Count);
        Assert.IsType<PdfLinkAnnotation>(annotations[0]);
        Assert.Equal(new PdfObjectId(4, 0), annotations[0].ObjectId);
        Assert.Equal(new PdfDisplayRectangle(20, 10, 20, 20), annotations[0].DisplayRectangle);
        Assert.Equal(1, annotations[1].Index);
        Assert.Equal("2", Assert.Single(issues).Context["annotationIndex"]);
        Assert.Equal(2, again.Count);
        Assert.NotSame(annotations, again);
    }

    /// <summary>
    ///     Proves that a page without <c>/Annots</c> has no annotations and no issues.
    /// </summary>
    [Fact]
    public void PdfPage_GetAnnotations_NoAnnots_Empty()
    {
        // Arrange: a blank page
        var box = new PdfRectangle(0, 0, 200, 100);
        var page = new PdfPage(new TestObjectResolver(), 0, null, [], box, box, 0, []);

        // Act: read the annotations
        var (annotations, issues) = page.ReadAnnotations();

        // Assert: none
        Assert.Empty(annotations);
        Assert.Empty(issues);
    }

    /// <summary>
    ///     Proves that reading annotations through a disposed document's resolver throws
    ///     <see cref="ObjectDisposedException"/>.
    /// </summary>
    [Fact]
    public void PdfPage_GetAnnotations_Disposed_ThrowsObjectDisposedException()
    {
        // Arrange: a page whose resolver refuses every request
        var box = new PdfRectangle(0, 0, 200, 100);
        var page = new PdfPage(new DisposedResolver(), 0, null, [], box, box, 0, []);

        // Act / Assert: refused
        Assert.Throws<ObjectDisposedException>(() => page.GetAnnotations());
    }

    /// <summary>
    ///     Creates an array of integers.
    /// </summary>
    /// <param name="values">The values.</param>
    /// <returns>The array.</returns>
    private static PdfArray Numbers(params int[] values) => [.. values.Select(value => (PdfObject)new PdfInteger(value))];

    /// <summary>
    ///     Proves that the page label is the page's decimal number for a page without a document, comes from the
    ///     document's labels otherwise, and is the decimal number again for a page that has left the document.
    /// </summary>
    [Fact]
    public void PdfPage_Label_DocumentLabels_FromDocumentOrDecimal()
    {
        // Arrange: a page without a document, and a document with Roman then decimal labels
        var standalone = new PdfPage(new TestObjectResolver(), 2, null, [], new PdfRectangle(0, 0, 10, 10), new PdfRectangle(0, 0, 10, 10), 0, []);
        using var document = PageLabelTestFile.Open(3, PageLabelTestFile.Labels("0 << /S /r >> 1 << /S /D /P (p) >>"));
        using var plain = PageLabelTestFile.Open(2, string.Empty);
        var last = document.Pages[2];

        // Act: read the labels, then remove the last page, which no longer has a place in the document
        var labels = document.Pages.Select(page => page.Label).ToArray();
        document.RemovePage(2);

        // Assert: the default for a page without a document, the document's labels, the default without labels
        Assert.Equal("3", standalone.Label);
        Assert.Equal(["i", "p1", "p2"], labels);
        Assert.Equal(["1", "2"], plain.Pages.Select(page => page.Label).ToArray());
        Assert.Equal("3", last.Label);
    }

    /// <summary>
    ///     A resolver that behaves like a disposed document: every request throws.
    /// </summary>
    private sealed class DisposedResolver : IPdfObjectResolver
    {
        /// <inheritdoc />
        public PdfObject GetObject(PdfObjectId id) => throw new ObjectDisposedException(nameof(PdfDocument));

        /// <inheritdoc />
        public PdfObject Resolve(PdfObject? value) => throw new ObjectDisposedException(nameof(PdfDocument));
    }
}
