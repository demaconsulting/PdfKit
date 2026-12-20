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
    ///     Proves that nested containers are refused, as a refusal, when the calling thread's stack is nearly
    ///     exhausted, even within the nesting limit.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseObject_StackNearlyExhausted_ThrowsPdfFormatException()
    {
        // Arrange: two nested arrays, well within the nesting limit
        var parser = CreateParser("[[1]]");

        // Act: parse with the stack nearly exhausted
        var failure = StackTestRunner.RunWithStackExhausted(() => parser.ParseObject());

        // Assert: refused as malformed input, marked as a refusal
        Assert.True(Assert.IsType<PdfFormatException>(failure).IsRefusal);
    }

    /// <summary>
    ///     Proves that every parsed value is charged to the value budget by its approximate memory (names, keys,
    ///     and strings cost more than numbers), that parsers sharing a budget are limited together, and that a
    ///     parse beyond the budget is reported as malformed input.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseObject_ValuesBeyondBudget_ThrowsPdfFormatException()
    {
        // Arrange: a budget of 19 units shared by two parsers, and an 11-value array for a private budget
        var budget = new ObjectParser.ValueBudget(19);
        var dictionary = new ObjectParser(new Lexer(Encoding.ASCII.GetBytes("<< /A 1 /B [/Name (text)] >>")), budget: budget);
        var array = new ObjectParser(new Lexer(Encoding.ASCII.GetBytes("[4 5 6]")), budget: budget);
        var limited = new ObjectParser(
            new Lexer(Encoding.ASCII.GetBytes("[1 2 3 4 5 6 7 8 9 10]")),
            budget: new ObjectParser.ValueBudget(10));

        // Act: parse the dictionary (1 for itself, 4 per key, 1 for the integer, 1 for the array, 3 for the name,
        // 2 for the string: 16 units), then the 4-unit array
        dictionary.ParseObject();
        var used = budget.Used;
        var shared = Assert.Throws<PdfFormatException>(() => array.ParseObject());
        var own = Assert.Throws<PdfFormatException>(() => limited.ParseObject());

        // Assert: 16 units charged; the second parse and the 11-value array exceed their budgets, reported as the
        // library's resource limit
        Assert.Equal(16L, used);
        Assert.NotNull(shared.Offset);
        Assert.Contains("resource limit", shared.Message, StringComparison.Ordinal);
        Assert.NotNull(own.Offset);
        Assert.Equal(ObjectParser.MaxParsedValues, new ObjectParser.ValueBudget(ObjectParser.MaxParsedValues).Remaining);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ObjectParser.ValueBudget(-1));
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
        Assert.Equal(PdfNames.Catalog, Assert.IsType<PdfDictionary>(parsed.Value)[PdfNames.Type]);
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
    ///     Proves that the lenient option reads a generation number that is out of range as 0 and reports the text as
    ///     written, while the strict default still rejects the header.
    /// </summary>
    /// <param name="text">The object with the out-of-range generation.</param>
    /// <param name="written">The generation as written.</param>
    [Theory]
    [InlineData("3 65536 obj\nnull\nendobj", "65536")]
    [InlineData("3 233245 obj\nnull\nendobj", "233245")]
    [InlineData("3 18446744073709551616 obj\n<< /A 1 >>\nendobj", "18446744073709551616")]
    public void ObjectParser_ParseIndirectObject_LenientGeneration_ClampsToZero(string text, string written)
    {
        // Act: parse leniently and strictly
        var parsed = CreateParser(text).ParseIndirectObject(3, lenientGeneration: true);
        var strict = Assert.Throws<PdfFormatException>(() => CreateParser(text).ParseIndirectObject(3));

        // Assert: generation 0 with the text as written, and the strict parse reports the header at offset 0
        Assert.Equal(new PdfObjectId(3, 0), parsed.Id);
        Assert.True(parsed.IsGenerationClamped);
        Assert.Equal(written, parsed.WrittenGeneration);
        Assert.Equal(0, strict.Offset);
    }

    /// <summary>
    ///     Proves that the lenient option leaves a generation that is in range as written, and still rejects a
    ///     generation that is not a run of digits or is longer than the lenient limit.
    /// </summary>
    /// <param name="text">The object with a malformed generation.</param>
    [Theory]
    [InlineData("3 1.5 obj null endobj")]
    [InlineData("3 -1 obj null endobj")]
    [InlineData("3 +70000 obj null endobj")]
    [InlineData("3 70000.5 obj null endobj")]
    [InlineData("3 1234567890123456789012345 obj null endobj")]
    public void ObjectParser_ParseIndirectObject_LenientGenerationNotDigits_ThrowsPdfFormatException(string text)
    {
        // Arrange: a parser over the text
        var parser = CreateParser(text);

        // Act / Assert: the header is still rejected
        Assert.Throws<PdfFormatException>(() => parser.ParseIndirectObject(lenientGeneration: true));
    }

    /// <summary>
    ///     Proves that a generation that is in range is read as written by the lenient option.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseIndirectObject_LenientGenerationInRange_IsNotClamped()
    {
        // Arrange: the largest valid generation
        var parser = CreateParser("3 65535 obj null endobj");

        // Act: parse leniently
        var parsed = parser.ParseIndirectObject(3, lenientGeneration: true);

        // Assert: read as written
        Assert.Equal(new PdfObjectId(3, 65535), parsed.Id);
        Assert.False(parsed.IsGenerationClamped);
        Assert.Null(parsed.WrittenGeneration);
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
    }

    /// <summary>
    ///     Proves that a comment between the declared-length data and <c>endstream</c> still delimits the data by length.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseIndirectObject_CommentBeforeEndstream_UsesDeclaredLength()
    {
        // Arrange: the data contains "endstream" and a comment follows it; only the length can delimit it
        const string data = "abc endstream def";
        var parser = CreateParser($"4 0 obj\n<< /Length {data.Length} >>\nstream\n{data}\n% a comment\nendstream\nendobj\n");

        // Act: parse the object
        var parsed = parser.ParseIndirectObject();

        // Assert: the data is exactly the declared bytes and was not repaired
        Assert.Equal(data, Encoding.Latin1.GetString(Assert.IsType<PdfStream>(parsed.Value).EncodedData.Span));
        Assert.False(parsed.IsStreamLengthRepaired);
    }

    /// <summary>
    ///     Proves that when the length is unusable, an <c>endstream</c> inside the data is skipped in favor of the
    ///     one followed by <c>endobj</c>.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseIndirectObject_EndstreamInsidePayload_PrefersEndstreamBeforeEndobj()
    {
        // Arrange: a payload holding "endstream" followed by a decoy string, with a wrong length
        const string data = "abc endstream (3 0 obj) def";
        var parser = CreateParser($"4 0 obj\n<< /Length 1 >>\nstream\n{data}\nendstream\nendobj\n5 0 obj");

        // Act: parse the object
        var parsed = parser.ParseIndirectObject();

        // Assert: the whole payload, flagged as repaired, and the next object is untouched
        Assert.Equal(data, Encoding.Latin1.GetString(Assert.IsType<PdfStream>(parsed.Value).EncodedData.Span));
        Assert.True(parsed.IsStreamLengthRepaired);
        Assert.Equal(5L, parser.Lexer.NextToken().IntegerValue);
    }

    /// <summary>
    ///     Proves that the tail of a longer word ending in <c>endstream</c> does not end the stream, while an
    ///     <c>endstream</c> glued to the data of a malformed stream still does when no other candidate exists.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseIndirectObject_WordEndingInEndstream_NotTakenAsKeyword()
    {
        // Arrange: a payload whose longer word ending in "endstream" is followed by "endobj", with a wrong length
        // and a malformed stream whose only endstream is glued to its data
        const string data = "abc not" + "endstream\nendobj\ndef";
        var parser = CreateParser($"4 0 obj\n<< /Length 1 >>\nstream\n{data}\nendstream\nendobj\n5 0 obj");
        var glued = CreateParser("6 0 obj\n<< /Length 1 >>\nstream\nDATA" + "endstream\nendobj\n7 0 obj");

        // Act: parse both objects
        var parsed = parser.ParseIndirectObject();
        var gluedParsed = glued.ParseIndirectObject();

        // Assert: the whole payload, the next object untouched; and the glued data without the keyword
        Assert.Equal(data, Encoding.Latin1.GetString(Assert.IsType<PdfStream>(parsed.Value).EncodedData.Span));
        Assert.Equal(5L, parser.Lexer.NextToken().IntegerValue);
        Assert.Equal("DATA", Encoding.Latin1.GetString(Assert.IsType<PdfStream>(gluedParsed.Value).EncodedData.Span));
        Assert.Equal(7L, glued.Lexer.NextToken().IntegerValue);
    }

    /// <summary>
    ///     Proves that a stream whose own <c>endobj</c> is missing does not swallow the next object.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseIndirectObject_MissingEndobjBeforeNextObject_KeepsFirstEndstream()
    {
        // Arrange: no usable length, no endobj, and a following object with its own stream
        var parser = CreateParser(
            "4 0 obj\n<< /Length 1 >>\nstream\nfirst\nendstream\n5 0 obj\n<< >>\nstream\nsecond\nendstream\nendobj\n");

        // Act: parse the first object
        var parsed = parser.ParseIndirectObject();

        // Assert: only the first stream's data, and the next header is next
        Assert.Equal("first", Encoding.Latin1.GetString(Assert.IsType<PdfStream>(parsed.Value).EncodedData.Span));
        Assert.Equal(5L, parser.Lexer.NextToken().IntegerValue);
    }

    /// <summary>
    ///     Proves that a false <c>endstream</c> followed by a decoy object inside the payload does not end a stream
    ///     whose length cannot be used, whether it is indirect or direct.
    /// </summary>
    /// <param name="length">The length entry text.</param>
    [Theory]
    [InlineData("/Length 6 0 R")]
    [InlineData("/Length 9999")]
    public void ObjectParser_ParseIndirectObject_FalseEndstreamBeforeDecoyObject_TakesEndstreamBeforeEndobj(string length)
    {
        // Arrange: a payload with a false endstream and a decoy object definition, then the real endstream
        const string data = "X\nendstream\n3 0 obj\n<< /Bogus (decoy) >>\nendobj\nY";
        var parser = CreateParser($"4 0 obj\n<< {length} >>\nstream\n{data}\nendstream\nendobj\n5 0 obj");

        // Act: parse the object
        var parsed = parser.ParseIndirectObject();

        // Assert: the whole payload, flagged as repaired, and the next object is untouched
        Assert.Equal(data, Encoding.Latin1.GetString(Assert.IsType<PdfStream>(parsed.Value).EncodedData.Span));
        Assert.True(parsed.IsStreamLengthRepaired);
        Assert.Equal(5L, parser.Lexer.NextToken().IntegerValue);
    }

    /// <summary>
    ///     Proves that the text <c>stream</c> in a decoy object after a false <c>endstream</c> (in a string, or
    ///     following text that looks like a dictionary end inside a string) is not taken for a stream object, so
    ///     the real <c>endstream</c> still ends the payload.
    /// </summary>
    /// <param name="decoy">The decoy object body.</param>
    [Theory]
    [InlineData("<< /Bogus (stream) >>")]
    [InlineData("<< /Bogus (>> stream\n) >>")]
    [InlineData("<< /Bogus 1 >> (stream)")]
    public void ObjectParser_ParseIndirectObject_FalseEndstreamBeforeDecoyStreamKeyword_TakesEndstreamBeforeEndobj(string decoy)
    {
        // Arrange: a payload with a false endstream, then a plain decoy object containing the word stream
        var data = $"X\nendstream\n3 0 obj\n{decoy}\nendobj\nY";
        var parser = CreateParser($"4 0 obj\n<< /Length 9999 >>\nstream\n{data}\nendstream\nendobj\n5 0 obj");

        // Act: parse the object
        var parsed = parser.ParseIndirectObject();

        // Assert: the whole payload, flagged as repaired, and the next object is untouched
        Assert.Equal(data, Encoding.Latin1.GetString(Assert.IsType<PdfStream>(parsed.Value).EncodedData.Span));
        Assert.True(parsed.IsStreamLengthRepaired);
        Assert.Equal(5L, parser.Lexer.NextToken().IntegerValue);
    }

    /// <summary>
    ///     Proves that a real <c>endstream</c> glued to the data after a false <c>endstream</c> (with or without a
    ///     decoy object between) ends a stream whose length cannot be used, so the next object is not swallowed.
    /// </summary>
    /// <param name="between">The text between the false <c>endstream</c> and the glued data.</param>
    [Theory]
    [InlineData("7 0 obj\n<< /Bogus (decoy) >>\nendobj\n")]
    [InlineData("")]
    public void ObjectParser_ParseIndirectObject_GluedEndstreamAfterFalseEndstream_EndsBeforeNextObject(string between)
    {
        // Arrange: a false endstream, optional decoy object, a glued real endstream, then an object with a stream
        var data = $"XXXXX\nendstream\n{between}YYYY";
        var parser = CreateParser(
            $"4 0 obj\n<< /Length 9999 /Length 9999 >>\nstream\n{data}endstream\nendobj\n" +
            "5 0 obj\n<< /Length 16 >>\nstream\n10 10 40 40 re f\nendstream\nendobj\n");

        // Act: parse the first object
        var parsed = parser.ParseIndirectObject();

        // Assert: the whole payload up to the glued keyword, repaired, and the next header is next
        Assert.Equal(data, Encoding.Latin1.GetString(Assert.IsType<PdfStream>(parsed.Value).EncodedData.Span));
        Assert.True(parsed.IsStreamLengthRepaired);
        Assert.Equal(5L, parser.Lexer.NextToken().IntegerValue);
    }

    /// <summary>
    ///     Proves that a glued <c>endstream</c> followed by <c>endobj</c> inside the payload is not taken when no
    ///     stream object follows it before the real <c>endstream</c>.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseIndirectObject_GluedEndstreamInsidePayload_KeepsRealEndstream()
    {
        // Arrange: a payload with a glued "endstream endobj" text, then plain text, then the real endstream
        const string data = "abc not" + "endstream\nendobj\ndef";
        var parser = CreateParser(
            $"4 0 obj\n<< /Length 9999 >>\nstream\n{data}\nendstream\nendobj\n5 0 obj\n<< /Length 1 >>\nstream\nx\nendstream\nendobj\n");

        // Act: parse the first object
        var parsed = parser.ParseIndirectObject();

        // Assert: the whole payload, and the next header is next
        Assert.Equal(data, Encoding.Latin1.GetString(Assert.IsType<PdfStream>(parsed.Value).EncodedData.Span));
        Assert.Equal(5L, parser.Lexer.NextToken().IntegerValue);
    }

    /// <summary>
    ///     Proves that a stream whose own <c>endobj</c> is missing keeps its first <c>endstream</c> when a plain
    ///     object and then a genuine stream object follow it.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseIndirectObject_MissingEndobjBeforePlainThenStreamObject_KeepsFirstEndstream()
    {
        // Arrange: no usable length, no endobj, a plain object, and an object with its own stream
        var parser = CreateParser(
            "4 0 obj\n<< /Length 1 >>\nstream\nfirst\nendstream\n5 0 obj\n(x)\nendobj\n" +
            "6 0 obj\n<< >>\nstream\nsecond\nendstream\nendobj\n");

        // Act: parse the first object
        var parsed = parser.ParseIndirectObject();

        // Assert: only the first stream's data, and the next header is next
        Assert.Equal("first", Encoding.Latin1.GetString(Assert.IsType<PdfStream>(parsed.Value).EncodedData.Span));
        Assert.Equal(5L, parser.Lexer.NextToken().IntegerValue);
    }

    /// <summary>
    ///     Proves that a stream whose own <c>endobj</c> is missing keeps its first <c>endstream</c> when a plain
    ///     object, not a stream, follows and no <c>endstream</c> is followed by <c>endobj</c>.
    /// </summary>
    [Fact]
    public void ObjectParser_ParseIndirectObject_MissingEndobjBeforePlainObject_KeepsFirstEndstream()
    {
        // Arrange: no usable length, no endobj, and a plain object after the stream
        var parser = CreateParser("4 0 obj\n<< /Length 1 >>\nstream\nfirst\nendstream\n5 0 obj\n(x)\nendobj\n");

        // Act: parse the first object
        var parsed = parser.ParseIndirectObject();

        // Assert: only the first stream's data, and the next header is next
        Assert.Equal("first", Encoding.Latin1.GetString(Assert.IsType<PdfStream>(parsed.Value).EncodedData.Span));
        Assert.Equal(5L, parser.Lexer.NextToken().IntegerValue);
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
