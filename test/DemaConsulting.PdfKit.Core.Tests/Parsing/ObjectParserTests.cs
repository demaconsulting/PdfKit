using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit.Core.Tests.Parsing;

/// <summary>
///     Unit tests for the <see cref="ObjectParser"/> class.
/// </summary>
/// <remarks>
///     The parser is exercised over literal PDF text through a real <see cref="Lexer"/> (its documented
///     dependency) and, for indirect stream lengths, the in-memory <see cref="TestObjectResolver"/> double.
/// </remarks>
public class ObjectParserTests
{
    /// <summary>
    ///     Proves that every scalar object type is parsed into the matching object-model type.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseObject_ScalarObjects_ReturnsObjectTypes()
    {
        // Arrange: an array holding one object of each scalar type
        var parser = CreateParser("[true false null 12 -3.5 (text) <414243> /Name]");

        // Act: parse the array
        var array = Assert.IsType<PdfArray>(parser.ParseObject());

        // Assert: each element has the right type and value
        Assert.Same(PdfBoolean.True, array[0]);
        Assert.Same(PdfBoolean.False, array[1]);
        Assert.Same(PdfNull.Instance, array[2]);
        Assert.Equal(12L, Assert.IsType<PdfInteger>(array[3]).Value);
        Assert.Equal(-3.5, Assert.IsType<PdfReal>(array[4]).Value);
        Assert.Equal("text", Assert.IsType<PdfString>(array[5]).ToText());
        Assert.Equal("ABC", Assert.IsType<PdfString>(array[6]).ToText());
        Assert.Equal(new PdfName("Name"), array[7]);
    }

    /// <summary>
    ///     Proves that a string remembers whether it was written as a literal or a hexadecimal string.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseObject_StringForms_RecordsFormat()
    {
        // Arrange: the same text in both forms
        var parser = CreateParser("[(AB) <4142>]");

        // Act: parse the array
        var array = Assert.IsType<PdfArray>(parser.ParseObject());

        // Assert: equal bytes, different forms
        Assert.Equal(PdfStringFormat.Literal, Assert.IsType<PdfString>(array[0]).Format);
        Assert.Equal(PdfStringFormat.Hexadecimal, Assert.IsType<PdfString>(array[1]).Format);
        Assert.Equal(((PdfString)array[0]).Bytes.ToArray(), ((PdfString)array[1]).Bytes.ToArray());
    }

    /// <summary>
    ///     Proves that nested arrays and dictionaries are parsed with their structure and key order.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseObject_NestedArraysAndDictionaries_ReturnsStructure()
    {
        // Arrange: a dictionary holding an array that holds a dictionary
        var parser = CreateParser("<< /Type /Example /Kids [ << /A 1 >> [ ] ] /Last true >>");

        // Act: parse the dictionary
        var dictionary = Assert.IsType<PdfDictionary>(parser.ParseObject());

        // Assert: keys in order and nested values
        Assert.Equal(["Type", "Kids", "Last"], dictionary.Keys.Select(key => key.Value));
        var kids = Assert.IsType<PdfArray>(dictionary["Kids"]);
        Assert.Equal(1L, Assert.IsType<PdfInteger>(Assert.IsType<PdfDictionary>(kids[0])["A"]).Value);
        Assert.Empty(Assert.IsType<PdfArray>(kids[1]));
    }

    /// <summary>
    ///     Proves that <c>n g R</c> is parsed as a reference while plain integers stay integers.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseObject_Reference_ReturnsReference()
    {
        // Arrange: a reference followed by two integers and a reference split over lines
        var parser = CreateParser("[12 0 R 4 5\n7\n2\nR]");

        // Act: parse the array
        var array = Assert.IsType<PdfArray>(parser.ParseObject());

        // Assert: reference, integer, integer, reference
        Assert.Equal(new PdfReference(12, 0), array[0]);
        Assert.Equal(4L, Assert.IsType<PdfInteger>(array[1]).Value);
        Assert.Equal(5L, Assert.IsType<PdfInteger>(array[2]).Value);
        Assert.Equal(new PdfReference(7, 2), array[3]);
    }

    /// <summary>
    ///     Proves that a reference with out-of-range numbers is read as null.
    /// </summary>
    /// <param name="text">The reference text.</param>
    [Theory]
    [InlineData("-1 0 R")]
    [InlineData("1 70000 R")]
    [InlineData("99999999999 0 R")]
    public void ObjectParser_ParseObject_OutOfRangeReference_ReturnsNull(string text)
    {
        // Arrange: a parser over the invalid reference
        var parser = CreateParser(text);

        // Act: parse the object
        var value = parser.ParseObject();

        // Assert: the null object, with the whole reference consumed
        Assert.Same(PdfNull.Instance, value);
        Assert.Equal(TokenKind.EndOfInput, parser.Lexer.NextToken().Kind);
    }

    /// <summary>
    ///     Proves that a dictionary key directly followed by the end of the dictionary has the null value.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseObject_DictionaryKeyWithoutValue_ReadsNull()
    {
        // Arrange: a dictionary whose last key has no value
        var parser = CreateParser("<< /A 1 /B >>");

        // Act: parse the dictionary
        var dictionary = Assert.IsType<PdfDictionary>(parser.ParseObject());

        // Assert: B is present with the null value
        Assert.Same(PdfNull.Instance, dictionary["B"]);
        Assert.Equal(2, dictionary.Count);
    }

    /// <summary>
    ///     Proves that a duplicate dictionary key keeps the last value.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseObject_DuplicateKey_KeepsLastValue()
    {
        // Arrange: a dictionary with A twice
        var parser = CreateParser("<< /A 1 /A 2 >>");

        // Act: parse the dictionary
        var dictionary = Assert.IsType<PdfDictionary>(parser.ParseObject());

        // Assert: one entry with the last value
        Assert.Single(dictionary);
        Assert.Equal(2L, Assert.IsType<PdfInteger>(dictionary["A"]).Value);
    }

    /// <summary>
    ///     Proves that nesting up to the limit is accepted.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseObject_NestingAtLimit_Succeeds()
    {
        // Arrange: arrays nested exactly to the limit
        var depth = ObjectParser.MaxNestingDepth;
        var parser = CreateParser(new string('[', depth) + new string(']', depth));

        // Act: parse the arrays
        var value = parser.ParseObject();

        // Assert: the outermost array holds the next one
        Assert.Single(Assert.IsType<PdfArray>(value));
    }

    /// <summary>
    ///     Proves that nesting beyond the limit, including hostile depths, is reported without exhausting the stack.
    /// </summary>
    /// <param name="depth">The nesting depth.</param>
    [Theory]
    [InlineData(ObjectParser.MaxNestingDepth + 1)]
    [InlineData(100_000)]
    public void ObjectParser_ParseObject_NestingBeyondLimit_ThrowsPdfFormatException(int depth)
    {
        // Arrange: dictionaries inside arrays nested beyond the limit
        var text = string.Concat(Enumerable.Repeat("[<</A ", (depth / 2) + 1));
        var parser = CreateParser(text);

        // Act: parse the object
        var exception = Assert.Throws<PdfFormatException>(() => parser.ParseObject());

        // Assert: the offset of the container that went too deep
        Assert.NotNull(exception.Offset);
    }

    /// <summary>
    ///     Proves that invalid syntax is reported as malformed input.
    /// </summary>
    /// <param name="text">The invalid text.</param>
    [Theory]
    [InlineData("[1 2")]
    [InlineData("<< /A 1")]
    [InlineData("<< 1 2 >>")]
    [InlineData("[1 obj]")]
    [InlineData("]")]
    [InlineData("")]
    public void ObjectParser_ParseObject_InvalidSyntax_ThrowsPdfFormatException(string text)
    {
        // Arrange: a parser over the invalid text
        var parser = CreateParser(text);

        // Act / Assert: parsing reports malformed input
        Assert.Throws<PdfFormatException>(() => parser.ParseObject());
    }

    /// <summary>
    ///     Proves that an indirect object is parsed with its identity, value, and extent.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseIndirectObject_Object_ReturnsIdValueAndExtent()
    {
        // Arrange: an indirect dictionary after some whitespace, followed by more data
        const string text = "  12 3 obj\n<< /Type /Catalog >>\nendobj\n13 0 obj";
        var parser = CreateParser(text);

        // Act: parse the object
        var parsed = parser.ParseIndirectObject(12);

        // Assert: identity, value, header offset, and end after endobj
        Assert.Equal(new PdfObjectId(12, 3), parsed.Id);
        Assert.Equal(PdfName.Catalog, Assert.IsType<PdfDictionary>(parsed.Value)[PdfName.Type]);
        Assert.Equal(2, parsed.Offset);
        Assert.Equal(text.IndexOf("\n13", StringComparison.Ordinal), parsed.EndOffset);
        Assert.False(parsed.IsStreamLengthRepaired);
    }

    /// <summary>
    ///     Proves that a missing endobj keyword and an empty body are tolerated.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseIndirectObject_MissingEndobjAndEmptyBody_AreTolerated()
    {
        // Arrange: an object without endobj followed by an empty object
        var parser = CreateParser("1 0 obj 42\n2 0 obj endobj");

        // Act: parse both objects
        var first = parser.ParseIndirectObject();
        var second = parser.ParseIndirectObject();

        // Assert: the integer, then the null object
        Assert.Equal(42L, Assert.IsType<PdfInteger>(first.Value).Value);
        Assert.Equal(new PdfObjectId(2, 0), second.Id);
        Assert.Same(PdfNull.Instance, second.Value);
    }

    /// <summary>
    ///     Proves that a header for another object number is reported before the body is parsed.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseIndirectObject_WrongNumber_ThrowsPdfFormatException()
    {
        // Arrange: object 5 where object 6 is expected, with an invalid body
        var parser = CreateParser("  5 0 obj )");

        // Act: parse expecting object 6
        var exception = Assert.Throws<PdfFormatException>(() => parser.ParseIndirectObject(6));

        // Assert: the header offset is reported
        Assert.Equal(2, exception.Offset);
    }

    /// <summary>
    ///     Proves that a missing or invalid object header is reported.
    /// </summary>
    /// <param name="text">The text without a valid header.</param>
    [Theory]
    [InlineData("xref")]
    [InlineData("1 0 R")]
    [InlineData("-1 0 obj null endobj")]
    [InlineData("1 65536 obj null endobj")]
    [InlineData("1.0 0 obj null endobj")]
    public void ObjectParser_ParseIndirectObject_InvalidHeader_ThrowsPdfFormatException(string text)
    {
        // Arrange: a parser over the text
        var parser = CreateParser(text);

        // Act / Assert: the missing header is reported at offset 0
        Assert.Equal(0, Assert.Throws<PdfFormatException>(() => parser.ParseIndirectObject()).Offset);
    }

    /// <summary>
    ///     Proves that stream data is delimited by a correct direct length, even when the data contains the
    ///     endstream keyword.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseIndirectObject_StreamWithDirectLength_ReturnsData()
    {
        // Arrange: stream data that itself contains "endstream"
        const string data = "abc endstream def";
        var parser = CreateParser($"4 0 obj\n<< /Length {data.Length} >>\nstream\n{data}\nendstream\nendobj\n");

        // Act: parse the object
        var parsed = parser.ParseIndirectObject();

        // Assert: the whole data, not repaired, and endobj consumed
        var stream = Assert.IsType<PdfStream>(parsed.Value);
        Assert.Equal(data, Encoding.Latin1.GetString(stream.EncodedData.Span));
        Assert.False(parsed.IsStreamLengthRepaired);
        Assert.Equal(TokenKind.EndOfInput, parser.Lexer.NextToken().Kind);
    }

    /// <summary>
    ///     Proves that an indirect length is resolved through the resolver.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseIndirectObject_StreamWithIndirectLength_ResolvesLength()
    {
        // Arrange: a stream whose length is object 9, holding data that contains "endstream"
        const string data = "x endstream y";
        var resolver = new TestObjectResolver();
        resolver.Add(9, new PdfInteger(data.Length));
        var parser = CreateParser($"4 0 obj << /Length 9 0 R >> stream\r\n{data}\r\nendstream endobj", resolver);

        // Act: parse the object
        var parsed = parser.ParseIndirectObject();

        // Assert: the length was looked up and the whole data returned
        Assert.Equal(data, Encoding.Latin1.GetString(Assert.IsType<PdfStream>(parsed.Value).EncodedData.Span));
        Assert.Equal(1, resolver.GetObjectCalls);
        Assert.False(parsed.IsStreamLengthRepaired);
    }

    /// <summary>
    ///     Proves that the end-of-line marker after the stream keyword is skipped in every tolerated form.
    /// </summary>
    /// <param name="marker">The text between the stream keyword and the data.</param>
    [Theory]
    [InlineData("\r\n")]
    [InlineData("\n")]
    [InlineData("\r")]
    [InlineData("  \r\n")]
    public void ObjectParser_ParseIndirectObject_StreamEndOfLineForms_SkipsMarker(string marker)
    {
        // Arrange: a stream whose data starts right after the marker
        var parser = CreateParser($"1 0 obj << /Length 4 >> stream{marker}DATA\nendstream endobj");

        // Act: parse the object
        var stream = Assert.IsType<PdfStream>(parser.ParseIndirectObject().Value);

        // Assert: the data excludes the marker
        Assert.Equal("DATA", Encoding.Latin1.GetString(stream.EncodedData.Span));
    }

    /// <summary>
    ///     Proves that a wrong or missing length is replaced by searching for endstream.
    /// </summary>
    /// <param name="length">The length entry text; empty to omit it.</param>
    [Theory]
    [InlineData("/Length 999")]
    [InlineData("/Length 3")]
    [InlineData("/Length -4")]
    [InlineData("/Length (x)")]
    [InlineData("")]
    public void ObjectParser_ParseIndirectObject_WrongLength_FindsEndstream(string length)
    {
        // Arrange: a stream with a bad length and a CR LF before endstream
        var parser = CreateParser($"1 0 obj << {length} >> stream\nHello, world\r\nendstream\nendobj\n2 0 obj");

        // Act: parse the object
        var parsed = parser.ParseIndirectObject();

        // Assert: the data up to the end-of-line marker, flagged as repaired, and endobj consumed
        Assert.Equal("Hello, world", Encoding.Latin1.GetString(Assert.IsType<PdfStream>(parsed.Value).EncodedData.Span));
        Assert.True(parsed.IsStreamLengthRepaired);
        Assert.Equal(2L, parser.Lexer.NextToken().IntegerValue);
    }

    /// <summary>
    ///     Proves that an indirect length that cannot be resolved falls back to searching for endstream.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseIndirectObject_UnresolvableLength_FindsEndstream()
    {
        // Arrange: lengths that need a resolver, that are missing, and that are cyclic
        const string text = "1 0 obj << /Length 7 0 R >> stream\nabc\nendstream endobj";
        var cyclic = new TestObjectResolver();
        cyclic.Add(7, new PdfReference(7, 0));

        // Act: parse without a resolver, with an empty table, and with a cycle
        var withoutResolver = CreateParser(text).ParseIndirectObject();
        var missing = CreateParser(text, new TestObjectResolver()).ParseIndirectObject();
        var cycle = CreateParser(text, cyclic).ParseIndirectObject();

        // Assert: every case finds the data by searching
        Assert.All(
            new[] { withoutResolver, missing, cycle },
            parsed =>
            {
                Assert.True(parsed.IsStreamLengthRepaired);
                Assert.Equal("abc", Encoding.Latin1.GetString(Assert.IsType<PdfStream>(parsed.Value).EncodedData.Span));
            });
    }

    /// <summary>
    ///     Proves that a stream without an endstream keyword is reported.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseIndirectObject_StreamWithoutEndstream_ThrowsPdfFormatException()
    {
        // Arrange: a truncated stream
        var parser = CreateParser("1 0 obj << /Length 100 >> stream\ntruncated data");

        // Act: parse the object
        var exception = Assert.Throws<PdfFormatException>(() => parser.ParseIndirectObject());

        // Assert: the offset of the data is reported
        Assert.Equal(33, exception.Offset);
    }

    /// <summary>
    ///     Creates a parser over ISO 8859-1 text.
    /// </summary>
    /// <param name="text">The PDF text.</param>
    /// <param name="resolver">The resolver for indirect lengths, or <see langword="null"/>.</param>
    /// <returns>The parser.</returns>
    private static ObjectParser CreateParser(string text, IPdfObjectResolver? resolver = null) =>
        new(new Lexer(Encoding.Latin1.GetBytes(text)), resolver);
}
