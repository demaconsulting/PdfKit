using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfPage unit: <see cref="PdfPage"/> and <see cref="PdfRectangle"/>.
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
        var dictionary = new PdfDictionary { [PdfName.Type] = PdfName.Page };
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
            new PdfDictionary { [PdfName.Filter] = new PdfName("ASCIIHexDecode") },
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
            new PdfDictionary { [PdfName.Filter] = new PdfName("FlateDecode") },
            TestEncoders.ZlibCompress(new byte[1000]));
        var reference = resolver.Add(4, bomb);
        var repeated = CreatePage(resolver, new PdfArray(Enumerable.Repeat<PdfObject>(reference, 10)));
        var unknown = new PdfStream(new PdfDictionary { [PdfName.Filter] = new PdfName("Unknown") }, new byte[1]);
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
    ///     Proves that the content methods fail with the resolver's error, such as a disposed document.
    /// </summary>
    [Fact]
    public void PdfPage_GetContentData_ResolverDisposed_ThrowsObjectDisposedException()
    {
        // Arrange: a page whose resolver refuses every request, as a disposed document does
        var box = new PdfRectangle(0, 0, 100, 100);
        var dictionary = new PdfDictionary { [PdfName.Contents] = new PdfReference(4, 0) };
        var page = new PdfPage(new DisposedResolver(), 0, null, dictionary, box, box, 0, new PdfDictionary());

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
    ///     Creates an unfiltered stream holding text.
    /// </summary>
    /// <param name="text">The ASCII text.</param>
    /// <returns>The stream.</returns>
    private static PdfStream Stream(string text) => new(new PdfDictionary(), Encoding.ASCII.GetBytes(text));

    /// <summary>
    ///     Creates a page with the given <c>/Contents</c> entry.
    /// </summary>
    /// <param name="resolver">The resolver that supplies the page's objects.</param>
    /// <param name="contents">The <c>/Contents</c> value, or <see langword="null"/> for none.</param>
    /// <returns>The page.</returns>
    private static PdfPage CreatePage(TestObjectResolver resolver, PdfObject? contents)
    {
        var dictionary = new PdfDictionary { [PdfName.Type] = PdfName.Page };
        if (contents is not null)
        {
            dictionary[PdfName.Contents] = contents;
        }

        var box = new PdfRectangle(0, 0, 612, 792);
        return new PdfPage(resolver, 0, null, dictionary, box, box, 0, new PdfDictionary());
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
