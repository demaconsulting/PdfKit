using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Content;

/// <summary>
///     Unit tests for the PdfContentParser unit: <see cref="PdfContentParser"/>, <see cref="PdfContentIssue"/>, and
///     <see cref="PdfContentIssueKind"/>.
/// </summary>
/// <remarks>
///     The lexer, the object parser, the content operation, and the object model are documented dependencies used as
///     they are. Content is written as ISO 8859-1 text, one character per byte, so binary bytes can be placed
///     exactly; operations are compared through <see cref="ContentOperationText"/>.
/// </remarks>
public class PdfContentParserTests
{
    /// <summary>
    ///     Proves that numbers, strings, names, arrays, dictionaries, and the operand keywords are operands of the
    ///     operator that follows them.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_EveryOperandKind_ParsedAsObjects()
    {
        // Arrange: one operation with every kind of operand
        var content = Bytes("1 -2.5 (lit) <48> /Name [1 (a) /b] <</K 1>> true false null X");

        // Act: parse it
        var (operations, issues) = PdfContentParser.ParseWithIssues(content);

        // Assert: one operation whose operands have the expected types and values, and no issues
        var operation = Assert.Single(operations);
        Assert.Equal("X", operation.Operator);
        Assert.Equal(
            "X int:1 real:-2.5000000000 lit:6C6974 hex:48 name:4E616D65 [int:1 lit:61 name:62] <<name:4B int:1>> true false null",
            ContentOperationText.Describe(operation));
        Assert.Empty(issues);
    }

    /// <summary>
    ///     Proves that every keyword other than the operand keywords ends an operation, including the quote
    ///     operators, <c>T*</c>, the braces, and operators ISO 32000-2 does not define.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_OperatorTokens_EachEndsOperation()
    {
        // Arrange: operators of several families, the quote operators, braces, and an unknown operator
        var content = Bytes("q 1 0 0 1 0 0 cm BT T* (a) ' 1 2 (b) \" ET { } Q undefined\n");

        // Act: parse it
        var operations = PdfContentParser.Parse(content);

        // Assert: every operator in order, each with the operands before it
        Assert.Equal(
            ["q", "cm", "BT", "T*", "'", "\"", "ET", "{", "}", "Q", "undefined"],
            operations.Select(operation => operation.Operator));
        Assert.Equal([0, 6, 0, 0, 1, 3, 0, 0, 0, 0, 0], operations.Select(operation => operation.Operands.Count));
        Assert.All(operations, operation => Assert.False(operation.IsInlineImage));
    }

    /// <summary>
    ///     Proves that each operation records the offset of its first token: its first operand, or its operator.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_Offsets_FirstTokenOfOperation()
    {
        // Arrange: operations with and without operands, separated by comments and white space
        var content = Bytes("q\n  10 20 m % comment\nQ");

        // Act: parse it
        var operations = PdfContentParser.Parse(content);

        // Assert: the offsets of q, 10, and Q
        Assert.Equal([0, 4, 22], operations.Select(operation => operation.Offset));
    }

    /// <summary>
    ///     Proves that content is read lazily: nothing is read before enumeration, and issues appear as the
    ///     operations that follow them are read.
    /// </summary>
    [Fact]
    public void PdfContentParser_ReadOperations_Enumerated_YieldsLazilyWithIssues()
    {
        // Arrange: two operations with a stray bracket between them
        var parser = new PdfContentParser(Bytes("q ] Q"));

        // Act: start reading, then read one operation at a time
        using var enumerator = parser.ReadOperations().GetEnumerator();
        var issuesBefore = parser.Issues.Count;
        Assert.True(enumerator.MoveNext());
        var first = enumerator.Current.Operator;
        var issuesAfterFirst = parser.Issues.Count;
        Assert.True(enumerator.MoveNext());
        var second = enumerator.Current.Operator;
        var issuesAfterSecond = parser.Issues.Count;
        var more = enumerator.MoveNext();

        // Assert: the issue is recorded only when the operation after it is read
        Assert.Equal(0, issuesBefore);
        Assert.Equal("q", first);
        Assert.Equal(0, issuesAfterFirst);
        Assert.Equal("Q", second);
        Assert.Equal(1, issuesAfterSecond);
        Assert.False(more);
    }

    /// <summary>
    ///     Proves that the operations of a parser can be read only once.
    /// </summary>
    [Fact]
    public void PdfContentParser_ReadOperations_SecondRead_ThrowsInvalidOperationException()
    {
        // Arrange: a parser whose operations were read, and a sequence enumerated once
        var parser = new PdfContentParser(Bytes("q Q"));
        var sequence = parser.ReadOperations();
        var count = sequence.Count();

        // Act / Assert: a second request and a second enumeration are refused
        Assert.Equal(2, count);
        Assert.Throws<InvalidOperationException>(() => parser.ReadOperations());
        Assert.Throws<InvalidOperationException>(() => sequence.Count());
    }

    /// <summary>
    ///     Proves that a content stream, such as a form XObject, is decoded through its filters and parsed.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_FilteredStream_DecodedAndParsed()
    {
        // Arrange: a Flate-encoded content stream
        var stream = PdfStream.Create("0 0 10 10 re f"u8, [PdfNames.FlateDecode]);

        // Act: parse it
        var operations = PdfContentParser.Parse(stream, null);

        // Assert: the decoded operations; a null stream is refused
        Assert.Equal(["re int:0 int:0 int:10 int:10", "f"], ContentOperationText.Describe(operations));
        Assert.Throws<ArgumentNullException>(() => PdfContentParser.Parse(null!, null));
    }

    /// <summary>
    ///     Proves that a content stream is refused when it decodes beyond an explicit limit.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_StreamBeyondExplicitLimit_ThrowsPdfFormatException()
    {
        // Arrange: a Flate-encoded content stream of 100,000 spaces
        var stream = PdfStream.Create(new byte[100_000].Select(_ => (byte)' ').ToArray(), [PdfNames.FlateDecode]);

        // Act: parse it with a limit below its size, and with one above it
        var exception = Assert.Throws<PdfFormatException>(() => PdfContentParser.Parse(stream, null, 1_000));
        var operations = PdfContentParser.Parse(stream, null, 100_000);

        // Assert: the limit is named in the error, the larger limit reads the blank content, and bad limits are refused
        Assert.Contains("1000", exception.Message, StringComparison.Ordinal);
        Assert.Empty(operations);
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfContentParser.Parse(stream, null, -1));
        Assert.Throws<ArgumentNullException>(() => PdfContentParser.Parse(null!, null, 1_000));
    }

    /// <summary>
    ///     Proves that an inline image is one operation with its parameters as written and its data, and that
    ///     parsing continues after <c>EI</c>.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_InlineImage_OneOperationWithParametersAndData()
    {
        // Arrange: an abbreviated inline image between other operations
        var content = Bytes("q BI /W 2 /H 1 /CS /RGB /BPC 8 /F [/AHx] ID 000000FFFFFF>\nEI Q");

        // Act: parse it
        var (operations, issues) = PdfContentParser.ParseWithIssues(content);

        // Assert: q, the image with abbreviated parameters and its ASCII data, and Q
        Assert.Equal(3, operations.Count);
        var image = operations[1];
        Assert.True(image.IsInlineImage);
        Assert.Equal("BI", image.Operator);
        Assert.Empty(image.Operands);
        Assert.Equal(2, image.Offset);
        Assert.Equal(
            "<<name:57 int:2 name:48 int:1 name:4353 name:524742 name:425043 int:8 name:46 [name:414878]>>",
            ContentOperationText.Describe(image.InlineImageParameters!));
        Assert.Equal("000000FFFFFF>", Encoding.ASCII.GetString(image.InlineImageData.Span));
        Assert.Equal("Q", operations[2].Operator);
        Assert.Empty(issues);
    }

    /// <summary>
    ///     Proves that a declared length ends the data even when the data holds <c>EI</c> that would pass the scan.
    /// </summary>
    /// <param name="key">The length key, abbreviated or full.</param>
    [Theory]
    [InlineData("L")]
    [InlineData("Length")]
    public void PdfContentParser_Parse_InlineImageWithLength_EndsAtLength(string key)
    {
        // Arrange: Flate-filtered data (no computable length) holding " EI " followed by printable bytes
        var content = Bytes($"BI /W 8 /H 1 /BPC 8 /CS /G /F /Fl /{key} 8 ID ab EI cd\nEI\nQ");

        // Act: parse it
        var operations = PdfContentParser.Parse(content);

        // Assert: the data is exactly the declared eight bytes, and Q follows
        Assert.Equal("ab EI cd", Latin1(operations[0].InlineImageData));
        Assert.Equal("Q", operations[1].Operator);
    }

    /// <summary>
    ///     Proves that the length computed from the parameters of unfiltered images ends the data even when the
    ///     data holds <c>EI</c> that would pass the scan.
    /// </summary>
    /// <param name="parameters">The image parameters.</param>
    /// <param name="data">The data, whose length the parameters determine.</param>
    [Theory]
    [InlineData("/W 4 /H 2 /CS /G /BPC 8", "1 EI 2 3")]
    [InlineData("/W 1 /H 2 /CS /DeviceRGB /BitsPerComponent 8", "1 EI 2")]
    [InlineData("/W 2 /H 1 /CS /CMYK /BPC 8", "1 EI 2 3")]
    [InlineData("/W 9 /H 4 /IM true", "1 EI 2 3")]
    [InlineData("/W 6 /H 1 /CS [/I /RGB 1 <000000FFFFFF>] /BPC 8", "1 EI 2")]
    [InlineData("/W 3 /H 2 /CS /G /BPC 16 /F []", "1 EI 2 3 4 5")]
    public void PdfContentParser_Parse_InlineImageComputedLength_EndsAtLength(string parameters, string data)
    {
        // Arrange: an unfiltered image whose data holds " EI " followed by printable bytes
        var content = Bytes($"BI {parameters} ID {data}\nEI Q");

        // Act: parse it
        var operations = PdfContentParser.Parse(content);

        // Assert: the data is exactly the computed length, and Q follows
        Assert.Equal(data, Latin1(operations[0].InlineImageData));
        Assert.Equal("Q", operations[1].Operator);
    }

    /// <summary>
    ///     Proves that the scan skips an <c>EI</c> inside binary data, which is not followed by content, and ends the
    ///     data at the true <c>EI</c> without the end of line before it.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_InlineImageEiInBinaryData_SkipsFalseCandidate()
    {
        // Arrange: Flate-filtered data holding " EI " followed by binary bytes, then CR LF and the true EI
        var data = "x\u009C EI \u0001\u00FF\u0080\u0000 EI\u0002 \u0003";
        var content = Bytes($"BI /W 1 /H 1 /F /Fl ID {data}\r\nEI\n1 0 0 rg");

        // Act: parse it
        var (operations, issues) = PdfContentParser.ParseWithIssues(content);

        // Assert: the whole binary data, then rg
        Assert.Equal(data, Latin1(operations[0].InlineImageData));
        Assert.Equal("rg", operations[1].Operator);
        Assert.Empty(issues);
    }

    /// <summary>
    ///     Proves that DCT-encoded data ends only after the JPEG end marker, even where an earlier <c>EI</c> is
    ///     followed by content, and that <c>EI</c> may follow the marker directly.
    /// </summary>
    /// <param name="separator">The bytes between the JPEG end marker and <c>EI</c>.</param>
    [Theory]
    [InlineData("\n")]
    [InlineData("")]
    public void PdfContentParser_Parse_InlineImageDct_EndsAfterJpegMarker(string separator)
    {
        // Arrange: JPEG data holding a line feed, EI, and 64 bytes of printable digits before its end marker
        var digits = string.Join(' ', Enumerable.Range(10, 30));
        var data = $"\u00FF\u00D8\u00FF\u00E0\nEI {digits}\u00FF\u00D9";
        var content = Bytes($"BI /W 1 /H 1 /CS /RGB /BPC 8 /F /DCT ID {data}{separator}EI Q");

        // Act: parse it
        var operations = PdfContentParser.Parse(content);

        // Assert: the data runs to the end marker, and Q follows
        Assert.Equal(data, Latin1(operations[0].InlineImageData));
        Assert.Equal("Q", operations[1].Operator);
    }

    /// <summary>
    ///     Proves that DCT-encoded data without an end marker still ends at an <c>EI</c> the plain scan accepts.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_InlineImageDctWithoutMarker_EndsAtPlainCandidate()
    {
        // Arrange: truncated JPEG data followed by EI
        var content = Bytes("BI /W 1 /H 1 /F /DCTDecode ID \u00FF\u00D8\u00FF\nEI Q");

        // Act: parse it
        var operations = PdfContentParser.Parse(content);

        // Assert: the truncated data, and Q follows
        Assert.Equal("\u00FF\u00D8\u00FF", Latin1(operations[0].InlineImageData));
        Assert.Equal("Q", operations[1].Operator);
    }

    /// <summary>
    ///     Proves that ASCII-encoded data may end with the filter's end marker directly before <c>EI</c>.
    /// </summary>
    /// <param name="filter">The filter name.</param>
    /// <param name="data">The data, ending with the end marker.</param>
    [Theory]
    [InlineData("/AHx", "41>")]
    [InlineData("/ASCIIHexDecode", "41 42>")]
    [InlineData("/A85", "9jqo^~>")]
    [InlineData("[/ASCII85Decode /Fl]", "9jqo^~>")]
    public void PdfContentParser_Parse_InlineImageAsciiFilters_EndAtEndMarker(string filter, string data)
    {
        // Arrange: ASCII data directly followed by EI
        var content = Bytes($"BI /W 1 /H 1 /CS /G /BPC 8 /F {filter} ID {data}EI Q");

        // Act: parse it
        var operations = PdfContentParser.Parse(content);

        // Assert: the data with its end marker, and Q follows
        Assert.Equal(data, Latin1(operations[0].InlineImageData));
        Assert.Equal("Q", operations[1].Operator);
    }

    /// <summary>
    ///     Proves that the line feed of a CR LF after <c>ID</c> is not data when the data length is known.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_InlineImageCrLfAfterId_LineFeedNotData()
    {
        // Arrange: CR LF after ID and two bytes of data
        var content = Bytes("BI /W 2 /H 1 /CS /G /BPC 8 ID\r\nAB\nEI Q");

        // Act: parse it
        var operations = PdfContentParser.Parse(content);

        // Assert: the two data bytes
        Assert.Equal("AB", Latin1(operations[0].InlineImageData));
        Assert.Equal("Q", operations[1].Operator);
    }

    /// <summary>
    ///     Proves that inline image data without an end is the rest of the content, with an issue.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_InlineImageMissingEi_RestIsDataWithIssue()
    {
        // Arrange: an operation, then an image whose data never ends
        var content = Bytes("q BI /W 1 /H 1 /F /Fl ID \u0001\u0002 EIx \u0003");

        // Act: parse it
        var (operations, issues) = PdfContentParser.ParseWithIssues(content);

        // Assert: the image holds the rest, and the issue names it
        Assert.Equal(2, operations.Count);
        Assert.Equal("\u0001\u0002 EIx \u0003", Latin1(operations[1].InlineImageData));
        var issue = Assert.Single(issues);
        Assert.Equal(PdfContentIssueKind.InlineImageEndNotFound, issue.Kind);
        Assert.Equal(2, issue.Offset);
        Assert.Equal(1, issue.OperationIndex);
    }

    /// <summary>
    ///     Proves that an inline image without <c>ID</c> is dropped, that an operator among its parameters drops it
    ///     and is read as an operator, and that malformed parameters are skipped.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_InlineImageMalformedParameters_DroppedOrSkipped()
    {
        // Arrange: operands before BI, a key that is not a name, a stray bracket as a value, an operator before
        // ID, and an image whose content ends before ID
        var interrupted = Bytes("1 2 BI 5 [6] /W ] /H 1 Q BI /W 1");
        var skipped = Bytes("BI 5 /W 1 /H << 1 >> /BPC 8 ID \u0001\nEI");

        // Act: parse both
        var (first, firstIssues) = PdfContentParser.ParseWithIssues(interrupted);
        var (second, secondIssues) = PdfContentParser.ParseWithIssues(skipped);

        // Assert: the interrupted images are dropped and Q is read; the other image keeps its valid parameters
        Assert.Equal(["Q"], ContentOperationText.Describe(first));
        Assert.Equal(
            [
                PdfContentIssueKind.OperandsWithoutOperator,
                PdfContentIssueKind.UnexpectedToken,
                PdfContentIssueKind.UnexpectedToken,
                PdfContentIssueKind.UnexpectedToken,
                PdfContentIssueKind.SyntaxError,
                PdfContentIssueKind.SyntaxError,
            ],
            firstIssues.Select(issue => issue.Kind));
        var image = Assert.Single(second);
        Assert.Equal("<<name:57 int:1 name:425043 int:8>>", ContentOperationText.Describe(image.InlineImageParameters!));
        Assert.Equal(
            [
                PdfContentIssueKind.UnexpectedToken,
                PdfContentIssueKind.SyntaxError,
                PdfContentIssueKind.UnexpectedToken,
                PdfContentIssueKind.UnexpectedToken,
            ],
            secondIssues.Select(issue => issue.Kind));
    }

    /// <summary>
    ///     Proves that stray closing delimiters are skipped and the operands around them kept.
    /// </summary>
    /// <param name="stray">The stray delimiter.</param>
    /// <param name="kind">The expected issue kind.</param>
    [Theory]
    [InlineData(")", PdfContentIssueKind.SyntaxError)]
    [InlineData(">", PdfContentIssueKind.SyntaxError)]
    [InlineData("]", PdfContentIssueKind.UnexpectedToken)]
    [InlineData(">>", PdfContentIssueKind.UnexpectedToken)]
    public void PdfContentParser_Parse_StrayDelimiter_SkippedOperandsKept(string stray, PdfContentIssueKind kind)
    {
        // Arrange: a stray delimiter between two operands
        var content = Bytes($"1 {stray} 2 m");

        // Act: parse it
        var (operations, issues) = PdfContentParser.ParseWithIssues(content);

        // Assert: both operands reach the operator, and the delimiter is reported at its offset
        Assert.Equal(["m int:1 int:2"], ContentOperationText.Describe(operations));
        var issue = Assert.Single(issues);
        Assert.Equal(kind, issue.Kind);
        Assert.Equal(2, issue.Offset);
        Assert.Equal(-1, issue.OperationIndex);
    }

    /// <summary>
    ///     Proves that a hexadecimal string holding another character skips its opening delimiter, and that a
    ///     number too large to represent skips its bytes.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_MalformedTokens_SkippedAndReported()
    {
        // Arrange: a bad hexadecimal string, and a number of 400 digits with a fraction
        var badHex = Bytes("<4!> 1 w");
        var hugeNumber = Bytes(new string('9', 400) + ".5 2 w");

        // Act: parse both
        var (hexOperations, hexIssues) = PdfContentParser.ParseWithIssues(badHex);
        var (numberOperations, numberIssues) = PdfContentParser.ParseWithIssues(hugeNumber);

        // Assert: the bad character is reported and the content after it read; the number is skipped whole
        Assert.Equal("w int:1", ContentOperationText.Describe(hexOperations[^1]));
        Assert.Equal(PdfContentIssueKind.SyntaxError, hexIssues[0].Kind);
        Assert.Equal(2, hexIssues[0].Offset);
        Assert.Equal(["w int:2"], ContentOperationText.Describe(numberOperations));
        Assert.Equal(PdfContentIssueKind.SyntaxError, Assert.Single(numberIssues).Kind);
    }

    /// <summary>
    ///     Proves that an unterminated string ends parsing and drops the operands read before it.
    /// </summary>
    /// <param name="unterminated">The unterminated string.</param>
    [Theory]
    [InlineData("(abc Q")]
    [InlineData("<41 4")]
    public void PdfContentParser_Parse_UnterminatedString_EndsParsing(string unterminated)
    {
        // Arrange: an operation, an operand, and an unterminated string (the literal one holding an operator)
        var content = Bytes($"q 1 {unterminated}");

        // Act: parse it
        var (operations, issues) = PdfContentParser.ParseWithIssues(content);

        // Assert: only q; the string is reported, then the dropped operand
        Assert.Equal(["q"], ContentOperationText.Describe(operations));
        Assert.Equal([PdfContentIssueKind.SyntaxError, PdfContentIssueKind.OperandsWithoutOperator], issues.Select(issue => issue.Kind));
        Assert.Equal(4, issues[0].Offset);
    }

    /// <summary>
    ///     Proves that a malformed array or dictionary is skipped up to its opening delimiter and its contents read
    ///     as plain tokens.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_MalformedContainers_ContentsReadAsTokens()
    {
        // Arrange: an array cut by an operator, a dictionary with a number as key, and an unterminated array
        var content = Bytes("[(a) 1 Tj << 1 2 >> BDC [3");

        // Act: parse it
        var (operations, issues) = PdfContentParser.ParseWithIssues(content);

        // Assert: the contents became operands; every defect is reported
        Assert.Equal(["Tj lit:61 int:1", "BDC int:1 int:2"], ContentOperationText.Describe(operations));
        Assert.Equal(
            [
                PdfContentIssueKind.SyntaxError,
                PdfContentIssueKind.SyntaxError,
                PdfContentIssueKind.UnexpectedToken,
                PdfContentIssueKind.SyntaxError,
                PdfContentIssueKind.OperandsWithoutOperator,
            ],
            issues.Select(issue => issue.Kind));
    }

    /// <summary>
    ///     Proves that arrays nest at most 64 levels: a deeper array is skipped up to its opening delimiter.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_NestingBeyondLimit_OuterLevelSkipped()
    {
        // Arrange: 65 nested arrays and 64 nested arrays
        var tooDeep = Bytes(new string('[', 65) + new string(']', 65) + " x");
        var deepest = Bytes(new string('[', 64) + new string(']', 64) + " x");

        // Act: parse both
        var (tooDeepOperations, tooDeepIssues) = PdfContentParser.ParseWithIssues(tooDeep);
        var (deepestOperations, deepestIssues) = PdfContentParser.ParseWithIssues(deepest);

        // Assert: the outermost level is dropped with its closing bracket; 64 levels are accepted
        Assert.Single(Assert.Single(tooDeepOperations).Operands);
        Assert.Equal([PdfContentIssueKind.SyntaxError, PdfContentIssueKind.UnexpectedToken], tooDeepIssues.Select(issue => issue.Kind));
        Assert.Single(Assert.Single(deepestOperations).Operands);
        Assert.Empty(deepestIssues);
    }

    /// <summary>
    ///     Proves that content made only of array openers is read in bounded time and memory: the parser stops
    ///     attempting arrays after a fixed number of failures instead of throwing an exception through the nesting
    ///     limit for every opener (found by fuzzing: 100,000 openers allocated about 2 GiB).
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_ManyOpenersWithoutClosers_AllocationBounded()
    {
        // Arrange: 100,000 array openers followed by an operator
        var content = Bytes(new string('[', 100_000) + " x");
        var before = GC.GetAllocatedBytesForCurrentThread();

        // Act: parse it
        var (operations, issues) = PdfContentParser.ParseWithIssues(content);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // Assert: the operator is still read, the limit is reported, and the work stayed small (the unbounded
        // version allocated about 2 GiB)
        Assert.Equal("x", Assert.Single(operations).Operator);
        Assert.Contains(issues, issue => issue.Message.Contains("more than 512 arrays or dictionaries", StringComparison.OrdinalIgnoreCase));
        Assert.True(allocated < 256L * 1024 * 1024, $"Parsing allocated {allocated / 1024 / 1024} MiB.");
    }

    /// <summary>
    ///     Proves that content made of nested array openers followed by many numbers costs no more than the same
    ///     numbers after one opener: the containers that were open where the first read failed are not read again,
    ///     since each of them fails the same way (found by the device color scan: 60 openers and 3 million numbers
    ///     took about 40 seconds, because every opener read all the numbers again).
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_NestedOpenersThenManyNumbers_WorkDoesNotGrowWithNesting()
    {
        // Arrange: 4,000 numbers after 1 and after 60 openers; one warm-up parse keeps start-up allocation out of the figures
        var shallow = Bytes("[ " + string.Concat(Enumerable.Repeat("1 ", 4_000)));
        var deep = Bytes(string.Concat(Enumerable.Repeat("[ ", 60)) + string.Concat(Enumerable.Repeat("1 ", 4_000)));
        _ = PdfContentParser.ParseWithIssues(shallow);

        // Act: parse both, measuring the allocation (a deterministic stand-in for the work) and the containers read
        var before = GC.GetAllocatedBytesForCurrentThread();
        _ = PdfContentParser.ParseWithIssues(shallow);
        var shallowAllocated = GC.GetAllocatedBytesForCurrentThread() - before;
        var parser = new PdfContentParser(deep);
        before = GC.GetAllocatedBytesForCurrentThread();
        var operations = parser.ReadOperations().ToList();
        var deepAllocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // Assert: the numbers were read as an array once (60 times before the fix), the failure is reported for each
        // opener as before, and the allocation is about that of the shallow content (60 times as much before the fix)
        Assert.Empty(operations);
        Assert.Equal(1, parser.ContainerReads);
        Assert.Equal(61, parser.Issues.Count);
        Assert.All(parser.Issues.Take(60), issue => Assert.Equal("Unterminated array. The array is skipped up to its opening delimiter.", issue.Message));
        Assert.True(deepAllocated < shallowAllocated * 3, $"Nested openers allocated {deepAllocated} bytes, one opener {shallowAllocated}.");
    }

    /// <summary>
    ///     Proves that the failure of an array does not make the containers read after it, or the containers closed
    ///     between the openers, cost more than their own size: closed containers are read once.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_ClosedContainersBetweenOpeners_EachReadOnce()
    {
        // Arrange: 30 openers, each followed by a closed array, then 1,000 numbers and no closers
        var content = Bytes(string.Concat(Enumerable.Repeat("[ [1 2] ", 30)) + string.Concat(Enumerable.Repeat("3 ", 1_000)));
        var parser = new PdfContentParser(content);

        // Act
        var operations = parser.ReadOperations().ToList();

        // Assert: one failed read, then each closed array once (before the fix, every opener read everything again)
        Assert.Empty(operations);
        Assert.Equal(31, parser.ContainerReads);
        Assert.Equal(31, parser.Issues.Count);
    }

    /// <summary>
    ///     Proves that the operations and issues for nested containers that fail are those of the reading that retried
    ///     every opener: the same operands, the same messages and offsets, in the same order, whatever makes the
    ///     containers fail (an operator, the end of the content, a key that is not a name, an unterminated string, or
    ///     the nesting limit).
    /// </summary>
    /// <param name="content">The content.</param>
    /// <param name="expectedOperations">The operations, described and joined by " | ".</param>
    /// <param name="expectedIssues">The issues, one per line.</param>
    [Theory]
    [MemberData(nameof(NestedFailureCases))]
    public void PdfContentParser_Parse_NestedContainersThatFail_SameOperationsAndIssues(string content, string expectedOperations, string expectedIssues)
    {
        // Arrange and act: read the content lazily and as a list
        var (operations, issues) = PdfContentParser.ParseWithIssues(Bytes(content));
        var parser = new PdfContentParser(Bytes(content));
        var lazy = parser.ReadOperations().ToList();

        // Assert: both ways agree with what the reading of every opener on its own produced
        Assert.Equal(expectedOperations, string.Join(" | ", ContentOperationText.Describe(operations)));
        Assert.Equal(expectedIssues, string.Join("\n", issues.Select(DescribeIssue)));
        Assert.Equal(expectedOperations, string.Join(" | ", ContentOperationText.Describe(lazy)));
        Assert.Equal(expectedIssues, string.Join("\n", parser.Issues.Select(DescribeIssue)));
    }

    /// <summary>
    ///     Gets the cases of <see cref="PdfContentParser_Parse_NestedContainersThatFail_SameOperationsAndIssues"/>, with
    ///     the results of the version that read every opener on its own.
    /// </summary>
    public static TheoryData<string, string, string> NestedFailureCases
    {
        get
        {
            const string keyword = "Unexpected keyword '{0}' where an object was expected. The array is skipped up to its opening delimiter.";
            const string unterminated = "Unterminated array. The array is skipped up to its opening delimiter.";
            const string nesting = "Arrays and dictionaries are nested more than 64 levels deep. The array is skipped up to its opening delimiter.";
            const string dropped = "operand(s) at the end of the content have no operator; they are dropped.";
            var tj = string.Format(System.Globalization.CultureInfo.InvariantCulture, keyword, "Tj");
            var x = string.Format(System.Globalization.CultureInfo.InvariantCulture, keyword, "x");
            const string notName = "Dictionary key must be a name, not 5. The {0} is skipped up to its opening delimiter.";
            var keyArray = string.Format(System.Globalization.CultureInfo.InvariantCulture, notName, "array");
            var keyDictionary = string.Format(System.Globalization.CultureInfo.InvariantCulture, notName, "dictionary");
            return new TheoryData<string, string, string>
            {
                // An operator cuts three nested arrays
                { "[[[ 1 2 Tj 3 x", "Tj int:1 int:2 | x int:3", Lines(Err(8, tj), Err(8, tj), Err(8, tj)) },

                // The content ends inside three nested arrays
                { "[[[ 1 2 3", string.Empty, Lines(Err(2, unterminated), Err(2, unterminated), Err(2, unterminated), (4, $"3 {dropped}", "OperandsWithoutOperator")) },

                // An array, a dictionary, and an array cut by an operator
                { "[ << /A [ 1 2 x", "x name:41 int:1 int:2", Lines(Err(14, x), Err(14, x.Replace("array", "dictionary", StringComparison.Ordinal)), Err(14, x)) },

                // Closed arrays among the openers are read as operands once the openers have failed
                {
                    "[[[ [1 2] 3 [4 5",
                    string.Empty,
                    Lines(Err(12, unterminated), Err(12, unterminated), Err(12, unterminated), Err(12, unterminated), (4, $"4 {dropped}", "OperandsWithoutOperator"))
                },

                // A key that is not a name fails a dictionary and the containers around it
                {
                    "[ << /A [ [ 1 2 ] [ << 5 6 >> ] ] 9 >> 7 8 Tj",
                    "Tj name:41 [int:1 int:2] int:5 int:6 int:9 int:7 int:8",
                    Lines(
                        Err(23, keyArray),
                        Err(23, keyDictionary),
                        Err(23, keyArray),
                        Err(23, keyArray),
                        Err(23, keyDictionary),
                        (27, "Unexpected '>>' outside an array or dictionary; it is skipped.", "UnexpectedToken"),
                        (30, "Unexpected ']' outside an array or dictionary; it is skipped.", "UnexpectedToken"),
                        (32, "Unexpected ']' outside an array or dictionary; it is skipped.", "UnexpectedToken"),
                        (36, "Unexpected '>>' outside an array or dictionary; it is skipped.", "UnexpectedToken"))
                },

                // An unterminated string ends the content
                {
                    "[ [ 1 0 R ] [ 2 ] 3 ( s",
                    string.Empty,
                    Lines(
                        Err(20, "Unterminated literal string. The array is skipped up to its opening delimiter."),
                        Err(20, "Unterminated literal string. The rest of the content is ignored."),
                        (2, $"3 {dropped}", "OperandsWithoutOperator"))
                },

                // 66 nested arrays: the two outermost fail on the nesting limit, which a nested array does not, then the
                // arrays around the operator fail
                {
                    new string('[', 66) + " 1 2 " + new string(']', 3) + " x",
                    "x [[[int:1 int:2]]]",
                    Lines([Err(64, nesting), Err(65, nesting), .. Enumerable.Repeat(Err(75, x), 61)])
                },

                // 64 nested arrays, all of them cut by an operator
                { new string('[', 64) + " 1 2 x", "x int:1 int:2", Lines([.. Enumerable.Repeat(Err(69, x), 64)]) },

                // A stray closer after nested arrays that close
                { "[ [ [ 1 2 ] 5 ] ] ] Tj", "Tj [[[int:1 int:2] int:5]]", Lines((18, "Unexpected ']' outside an array or dictionary; it is skipped.", "UnexpectedToken")) },
            };
        }
    }

    /// <summary>
    ///     Formats issues as the expected results of the nested failure cases are written.
    /// </summary>
    /// <param name="issue">The issue.</param>
    /// <returns>The kind, offset, and message.</returns>
    private static string DescribeIssue(PdfContentIssue issue) => $"{issue.Kind}@{issue.Offset}: {issue.Message}";

    /// <summary>
    ///     Writes expected issues, one per line.
    /// </summary>
    /// <param name="issues">The offset, message, and kind of each issue.</param>
    /// <returns>The lines.</returns>
    private static string Lines(params (int Offset, string Message, string Kind)[] issues) =>
        string.Join("\n", issues.Select(issue => $"{issue.Kind}@{issue.Offset}: {issue.Message}"));

    /// <summary>
    ///     Describes an expected syntax error.
    /// </summary>
    /// <param name="offset">The offset.</param>
    /// <param name="message">The message.</param>
    /// <returns>The offset, message, and the kind <c>SyntaxError</c>.</returns>
    private static (int Offset, string Message, string Kind) Err(int offset, string message) => (offset, message, "SyntaxError");

    /// <summary>
    ///     Proves that an operator longer than 64 bytes is skipped with its operands, and one of 64 bytes accepted.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_LongOperator_SkippedWithOperands()
    {
        // Arrange: a 65-byte operator with operands, then a 64-byte operator
        var tooLong = new string('a', 65);
        var longest = new string('b', 64);
        var content = Bytes($"1 2 {tooLong} 3 {longest}");

        // Act: parse it
        var (operations, issues) = PdfContentParser.ParseWithIssues(content);

        // Assert: only the 64-byte operator with its own operand
        Assert.Equal([$"{longest} int:3"], ContentOperationText.Describe(operations));
        var issue = Assert.Single(issues);
        Assert.Equal(PdfContentIssueKind.OperatorTooLong, issue.Kind);
        Assert.Equal(4, issue.Offset);
    }

    /// <summary>
    ///     Proves that a very long run of regular bytes is reported with its true length and skipped, and that the
    ///     content after it is still read.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_VeryLongOperator_ReportsTrueLength()
    {
        // Arrange: a one-megabyte run of letters between two operators
        var run = new string('x', 1024 * 1024);
        var content = Bytes($"q {run} Q");

        // Act: parse it
        var (operations, issues) = PdfContentParser.ParseWithIssues(content);

        // Assert: the operators around the run, and one issue naming the true length
        Assert.Equal(["q", "Q"], ContentOperationText.Describe(operations));
        var issue = Assert.Single(issues);
        Assert.Equal(PdfContentIssueKind.OperatorTooLong, issue.Kind);
        Assert.Contains("1048576 bytes", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that more than 4,096 operands before one operator drop the oldest, reported once.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_TooManyOperands_OldestDropped()
    {
        // Arrange: q, then 4,100 operands before one operator
        var content = Bytes("q " + string.Join(' ', Enumerable.Range(0, 4100)) + " op");

        // Act: parse it
        var (operations, issues) = PdfContentParser.ParseWithIssues(content);

        // Assert: the newest 4,096 operands, and one issue naming the operation
        var operation = operations[1];
        Assert.Equal(4096, operation.Operands.Count);
        Assert.Equal(4, Assert.IsType<PdfInteger>(operation.Operands[0]).Value);
        Assert.Equal(4099, Assert.IsType<PdfInteger>(operation.Operands[^1]).Value);
        var issue = Assert.Single(issues);
        Assert.Equal(PdfContentIssueKind.TooManyOperands, issue.Kind);
        Assert.Equal(1, issue.OperationIndex);
    }

    /// <summary>
    ///     Proves that operands at the end of the content are dropped with an issue at the first of them.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_TrailingOperands_DroppedWithIssue()
    {
        // Arrange: an operation followed by operands without an operator
        var content = Bytes("q 1 2");

        // Act: parse it
        var (operations, issues) = PdfContentParser.ParseWithIssues(content);

        // Assert: only q, and the issue describes the dropped operands
        Assert.Equal(["q"], ContentOperationText.Describe(operations));
        var issue = Assert.Single(issues);
        Assert.Equal(PdfContentIssueKind.OperandsWithoutOperator, issue.Kind);
        Assert.Equal(2, issue.Offset);
        Assert.Equal(-1, issue.OperationIndex);
        Assert.Contains("dropped", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that at most 1,000 issues are recorded.
    /// </summary>
    [Fact]
    public void PdfContentParser_Parse_ManyDefects_IssuesCapped()
    {
        // Arrange: 1,500 stray brackets and one operation
        var content = Bytes(new string(']', 1500) + " q");

        // Act: parse it
        var (operations, issues) = PdfContentParser.ParseWithIssues(content);

        // Assert: the operation, and the first 1,000 issues
        Assert.Single(operations);
        Assert.Equal(1000, issues.Count);
    }

    /// <summary>
    ///     Proves that the value budget bounds a parsed list, throwing when exceeded also inside an array, while a
    ///     lazy reader holds only the operation being read.
    /// </summary>
    [Fact]
    public void PdfContentParser_ReadAll_BudgetExceeded_ThrowsPdfFormatException()
    {
        // Arrange: 30 operations of two operands each (four units per operation), and one array of 60 numbers
        var many = Bytes(string.Concat(Enumerable.Repeat("1 2 m\n", 30)));
        var array = Bytes("[" + string.Join(' ', Enumerable.Range(0, 60)) + "] TJ");

        // Act / Assert: a list of all operations exceeds a budget of 50 units, a lazy read does not
        Assert.Throws<PdfFormatException>(() => new PdfContentParser(many, 50).ReadAll());
        Assert.Throws<PdfFormatException>(() => new PdfContentParser(array, 50).ReadAll());
        Assert.Equal(30, new PdfContentParser(many, 50).ReadOperations().Count());
    }

    /// <summary>
    ///     Proves that the parser's issues carry no interpretation context, which only interpretation adds: the font,
    ///     the font's resource name, and the limit name and value are null on a parser issue, and are optional members
    ///     that a copy can set.
    /// </summary>
    [Fact]
    public void PdfContentIssue_ContextProperties_NullFromParserAndSettableOnCopies()
    {
        // Arrange: parse content with a stray parenthesis
        var issues = PdfContentParser.ParseWithIssues(Bytes("1 w ) 2 w")).Issues;
        var parsed = Assert.Single(issues);

        // Act: copy the issue with interpretation context
        var limited = parsed with { LimitName = "MaxOperations", LimitValue = 5, FontResourceName = new PdfName("F1") };

        // Assert: the parser's issue has none of it; the copy carries the context and keeps the rest
        Assert.Null(parsed.Font);
        Assert.Null(parsed.FontResourceName);
        Assert.Null(parsed.LimitName);
        Assert.Null(parsed.LimitValue);
        Assert.Equal(("MaxOperations", 5L, new PdfName("F1")), (limited.LimitName, limited.LimitValue, limited.FontResourceName));
        Assert.Equal((parsed.Kind, parsed.Message, parsed.Offset), (limited.Kind, limited.Message, limited.Offset));
    }

    /// <summary>
    ///     Gets the bytes of content written as text, one byte per character.
    /// </summary>
    /// <param name="text">The content text; characters up to U+00FF.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Bytes(string text) => Encoding.Latin1.GetBytes(text);

    /// <summary>
    ///     Gets data as text, one character per byte.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <returns>The text.</returns>
    private static string Latin1(ReadOnlyMemory<byte> data) => Encoding.Latin1.GetString(data.Span);
}
