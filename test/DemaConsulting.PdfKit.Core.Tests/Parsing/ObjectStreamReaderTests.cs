using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit.Core.Tests.Parsing;

/// <summary>
///     Unit tests for the <see cref="ObjectStreamReader"/> class.
/// </summary>
/// <remarks>
///     Object streams are built in memory from literal header and body text, compressed by the independent
///     encoders in <see cref="TestEncoders"/> where a filter is wanted. The documented dependencies (filter
///     pipeline, lexer, object parser) are real; indirect parameters use the <see cref="TestObjectResolver"/>
///     double.
/// </remarks>
public class ObjectStreamReaderTests
{
    /// <summary>
    ///     Proves that the objects of a compressed object stream are read by index.
    /// </summary>
    [Fact]
    public void ObjectStreamReader_ReadObject_ByIndex_ReturnsObjects()
    {
        // Arrange: a Flate-compressed stream holding a dictionary, an integer, and an array
        var stream = CreateStream("11 0 12 29 13 32 ", "<< /Type /Page /Rotate 90 >> 42 [1 2 R]", compress: true);
        var reader = new ObjectStreamReader(new PdfObjectId(10, 0), stream);

        // Act: read each object
        var page = reader.ReadObject(0);
        var integer = reader.ReadObject(1);
        var array = reader.ReadObject(2);

        // Assert: the header and the parsed objects
        Assert.Equal(3, reader.Count);
        Assert.Equal([11, 12, 13], Enumerable.Range(0, 3).Select(reader.GetObjectNumber));
        Assert.Equal(PdfNames.Page, Assert.IsType<PdfDictionary>(page)[PdfNames.Type]);
        Assert.Equal(42L, Assert.IsType<PdfInteger>(integer).Value);
        Assert.Equal(new PdfReference(1, 2), Assert.Single(Assert.IsType<PdfArray>(array)));
    }

    /// <summary>
    ///     Proves that an entry whose number does not match the expected object is looked up by number.
    /// </summary>
    [Fact]
    public void ObjectStreamReader_ReadObject_IndexNamesOtherObject_FindsByNumber()
    {
        // Arrange: a stream holding objects 5 and 6
        var reader = new ObjectStreamReader(new PdfObjectId(4, 0), CreateStream("5 0 6 2 ", "50 60"));

        // Act: ask for object 6 at the index of object 5, and for object 5 at its own index
        var six = reader.ReadObject(0, 6);
        var five = reader.ReadObject(0, 5);

        // Assert: each request finds its own object
        Assert.Equal(60L, Assert.IsType<PdfInteger>(six).Value);
        Assert.Equal(50L, Assert.IsType<PdfInteger>(five).Value);
        Assert.True(reader.TryFindIndex(6, out var index));
        Assert.Equal(1, index);
        Assert.False(reader.TryFindIndex(7, out _));
    }

    /// <summary>
    ///     Proves that asking for an object that is not in the stream, or an index out of range, is reported.
    /// </summary>
    [Fact]
    public void ObjectStreamReader_ReadObject_ObjectNotInStream_ThrowsPdfFormatException()
    {
        // Arrange: a stream holding only object 5
        var reader = new ObjectStreamReader(new PdfObjectId(4, 0), CreateStream("5 0 ", "50"));

        // Act / Assert: object 9 and index 3 are reported as malformed references
        Assert.Throws<PdfFormatException>(() => reader.ReadObject(0, 9));
        Assert.Throws<PdfFormatException>(() => reader.ReadObject(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => reader.GetObjectNumber(1));
    }

    /// <summary>
    ///     Proves that an object is found in a stream named by <c>/Extends</c>.
    /// </summary>
    [Fact]
    public void ObjectStreamReader_ReadObjectFromChain_ObjectInExtendedStream_ReturnsObject()
    {
        // Arrange: stream 20 extends stream 21, which holds object 7
        var first = new ObjectStreamReader(new PdfObjectId(20, 0), CreateStream("5 0 ", "50", extraEntries: "/Extends 21 0 R"));
        var second = new ObjectStreamReader(new PdfObjectId(21, 0), CreateStream("7 0 ", "(seven)"));

        // Act: search the chain for object 7
        var value = ObjectStreamReader.ReadObjectFromChain(first, 7, id => id.Number == 21 ? second : null);

        // Assert: the object from the extended stream
        Assert.Equal(new PdfReference(21, 0), first.Extends);
        Assert.Equal("seven", Assert.IsType<PdfString>(value).ToText());
    }

    /// <summary>
    ///     Proves that a cyclic <c>/Extends</c> chain, or a chain that ends without the object, is reported.
    /// </summary>
    [Fact(Timeout = 10_000)]
    public async Task ObjectStreamReader_ReadObjectFromChain_CyclicOrExhaustedChain_ThrowsPdfFormatException()
    {
        // Arrange: streams 30 and 31 extend each other; stream 32 extends nothing
        var a = new ObjectStreamReader(new PdfObjectId(30, 0), CreateStream("5 0 ", "50", extraEntries: "/Extends 31 0 R"));
        var b = new ObjectStreamReader(new PdfObjectId(31, 0), CreateStream("6 0 ", "60", extraEntries: "/Extends 30 0 R"));
        var c = new ObjectStreamReader(new PdfObjectId(32, 0), CreateStream("6 0 ", "60"));
        ObjectStreamReader Open(PdfObjectId id) => id.Number == 30 ? a : b;

        // Act: search for an object in neither chain
        var cyclic = await Task.Run(
            () => Assert.Throws<PdfFormatException>(() => ObjectStreamReader.ReadObjectFromChain(a, 99, Open)),
            TestContext.Current.CancellationToken);
        var exhausted = Assert.Throws<PdfFormatException>(() => ObjectStreamReader.ReadObjectFromChain(c, 99, Open));

        // Assert: both are reported
        Assert.Contains("cyclic", cyclic.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("cyclic", exhausted.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that indirect <c>/N</c> and <c>/First</c> values are resolved.
    /// </summary>
    [Fact]
    public void ObjectStreamReader_Constructor_IndirectParameters_UsesResolver()
    {
        // Arrange: /N and /First as references to objects 8 and 9
        var resolver = new TestObjectResolver();
        resolver.Add(8, new PdfInteger(1));
        resolver.Add(9, new PdfInteger(4));
        var dictionary = new PdfDictionary
        {
            { PdfNames.Type, PdfNames.ObjStm },
            { PdfNames.N, new PdfReference(8, 0) },
            { PdfNames.First, new PdfReference(9, 0) },
        };
        var stream = new PdfStream(dictionary, Encoding.ASCII.GetBytes("5 0 true"));

        // Act: open the stream with the resolver
        var reader = new ObjectStreamReader(new PdfObjectId(4, 0), stream, resolver);

        // Assert: the object is read
        Assert.Same(PdfBoolean.True, reader.ReadObject(0));
    }

    /// <summary>
    ///     Proves that a stream that is not a valid object stream is reported.
    /// </summary>
    /// <param name="entries">The dictionary entries, replacing the valid ones.</param>
    /// <param name="data">The stream data.</param>
    [Theory]
    [InlineData("/Type /XRef /N 1 /First 4", "5 0 50")]
    [InlineData("/Type /ObjStm /First 4", "5 0 50")]
    [InlineData("/Type /ObjStm /N -1 /First 4", "5 0 50")]
    [InlineData("/Type /ObjStm /N 1 /First 99", "5 0 50")]
    [InlineData("/Type /ObjStm /N 1 /First (4)", "5 0 50")]
    [InlineData("/Type /ObjStm /N 2 /First 4", "5 0 50 60")]
    [InlineData("/Type /ObjStm /N 1 /First 4", "x 0 50")]
    [InlineData("/Type /ObjStm /N 1 /First 4 /Filter /DCTDecode", "5 0 50")]
    [InlineData("/Type /ObjStm /N 1 /First 4 /N 2 0 R", "5 0 50")]
    public void ObjectStreamReader_Constructor_InvalidStream_ThrowsPdfFormatException(string entries, string data)
    {
        // Arrange: the stream with the entries parsed from text
        var dictionary = Assert.IsType<PdfDictionary>(new ObjectParser(new Lexer(Encoding.ASCII.GetBytes($"<< {entries} >>"))).ParseObject());
        var stream = new PdfStream(dictionary, Encoding.ASCII.GetBytes(data));

        // Act / Assert: opening reports malformed input
        Assert.Throws<PdfFormatException>(() => new ObjectStreamReader(new PdfObjectId(4, 0), stream));
    }

    /// <summary>
    ///     Proves that an entry whose offset lies outside the data, or whose object is malformed, is reported
    ///     when it is read.
    /// </summary>
    [Fact]
    public void ObjectStreamReader_ReadObject_BadEntry_ThrowsPdfFormatException()
    {
        // Arrange: object 5 far outside the data, object 6 malformed, object 7 valid
        var reader = new ObjectStreamReader(new PdfObjectId(4, 0), CreateStream("5 99 6 0 7 2 ", ") 70"));

        // Act / Assert: the bad entries are reported, the good one is read
        Assert.Throws<PdfFormatException>(() => reader.ReadObject(0));
        Assert.Throws<PdfFormatException>(() => reader.ReadObject(1));
        Assert.Equal(70L, Assert.IsType<PdfInteger>(reader.ReadObject(2)).Value);
    }

    /// <summary>
    ///     Proves that decoded data beyond the limit is refused.
    /// </summary>
    [Fact]
    public void ObjectStreamReader_Constructor_DecodedBeyondLimit_ThrowsPdfFormatException()
    {
        // Arrange: a compressed stream of about 10,000 bytes
        var stream = CreateStream("5 0 ", "(" + new string('a', 10_000) + ")", compress: true);

        // Act / Assert: a 1,000-byte limit refuses it
        Assert.Throws<PdfFormatException>(() => new ObjectStreamReader(new PdfObjectId(4, 0), stream, maxDecodedBytes: 1_000));
    }

    /// <summary>
    ///     Proves that unfiltered data beyond the limit is refused too, although no filter decodes it.
    /// </summary>
    [Fact]
    public void ObjectStreamReader_Constructor_UnfilteredBeyondLimit_ThrowsPdfFormatException()
    {
        // Arrange: an uncompressed stream of about 10,000 bytes
        var stream = CreateStream("5 0 ", "(" + new string('a', 10_000) + ")");

        // Act / Assert: a 1,000-byte limit refuses it
        Assert.Throws<PdfFormatException>(() => new ObjectStreamReader(new PdfObjectId(4, 0), stream, maxDecodedBytes: 1_000));
    }

    /// <summary>
    ///     Proves that a stream declaring more header entries than the value budget has room for is refused, and
    ///     that the objects read from a stream are charged to the budget.
    /// </summary>
    [Fact]
    public void ObjectStreamReader_ValueBudget_HeaderOrObjectBeyondBudget_ThrowsPdfFormatException()
    {
        // Arrange: a stream of three objects (six header values) and a stream holding a 10-value array
        var three = CreateStream("5 0 6 2 7 4 ", "50 60 70");
        var array = CreateStream("5 0 ", "[1 2 3 4 5 6 7 8 9]");
        var reader = new ObjectStreamReader(new PdfObjectId(8, 0), array, budget: new ObjectParser.ValueBudget(9));

        // Act / Assert: a budget of 5 refuses the header, 6 accepts it, and the 10-value array exceeds 9
        Assert.Throws<PdfFormatException>(
            () => new ObjectStreamReader(new PdfObjectId(4, 0), three, budget: new ObjectParser.ValueBudget(5)));
        Assert.Equal(3, new ObjectStreamReader(new PdfObjectId(4, 0), three, budget: new ObjectParser.ValueBudget(6)).Count);
        Assert.Throws<PdfFormatException>(() => reader.ReadObject(0));
    }

    /// <summary>
    ///     Creates an object stream from header and body text.
    /// </summary>
    /// <param name="header">The header pairs, with a trailing space.</param>
    /// <param name="bodies">The object bodies.</param>
    /// <param name="compress">Whether to Flate-compress the data.</param>
    /// <param name="extraEntries">Extra dictionary entries such as <c>/Extends 9 0 R</c>.</param>
    /// <returns>The stream.</returns>
    private static PdfStream CreateStream(string header, string bodies, bool compress = false, string extraEntries = "")
    {
        var count = header.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length / 2;
        var data = Encoding.ASCII.GetBytes(header + bodies);
        var text = $"<< /Type /ObjStm /N {count} /First {header.Length} {extraEntries} {(compress ? "/Filter /FlateDecode" : string.Empty)} >>";
        var dictionary = Assert.IsType<PdfDictionary>(new ObjectParser(new Lexer(Encoding.ASCII.GetBytes(text))).ParseObject());
        return new PdfStream(dictionary, compress ? TestEncoders.ZlibCompress(data) : data);
    }
}
