using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Content;

/// <summary>
///     Unit tests for the scan mode of the PdfContentParser unit: the lean reader (<c>TryReadScan</c>) that the device
///     color scan of the PDF/A checker uses instead of the interpreter.
/// </summary>
/// <remarks>
///     <para>
///         The scan mode reads the same syntax as <see cref="PdfContentParser.ReadOperations"/>, so the tests compare the
///         two on one corpus of valid and damaged content (the same operators, the same issues), and check what only the
///         scan mode has: the operators it tells apart, the operand rules that make an operation count, the names, the
///         inline image parameters, the budget, and the exclusion of the two modes. Content is written as ISO 8859-1 text,
///         one character per byte.
///     </para>
/// </remarks>
public class PdfContentParserScanTests
{
    /// <summary>
    ///     Content that the two modes must read the same way, valid and damaged: the operators and the kinds of the issues
    ///     are compared.
    /// </summary>
    public static readonly TheoryData<string> Corpus =
    [
        "q 1 0 0 1 72 600 cm 0 0 0 1 k 0 0 100 50 re f Q",
        "BT /F1 12 Tf 72 700 Td [(Hello) -20 (World)] TJ ET",
        "BT /F1 12 Tf (a\\(b\\)c) Tj <48656C6C6F> Tj ET",
        "/DeviceCMYK cs 0 0 0 1 sc /P0 scn /Sh0 sh /Im0 Do",
        "BI /W 1 /H 1 /CS /RGB /BPC 8 ID \0\0\0 EI Q",
        "BI /W 1 /H 1 /CS /G /BPC 8 ID \0 EI 0 g",
        "BI /W 1 /H 1 /F /AHx ID 00> EI q",
        "% a comment\n0 0 0 1 k % another\n",
        "[1 2 3] 0 d << /A (x) /B [1 2] >> BDC EMC",
        "q ] Q",
        "q >> Q",
        "q ) Q",
        "q > Q",
        "q <zz> Q",
        "q ( unterminated Q",
        "q <00 Q",
        "1 2 3",
        "1 2 3 q",
        "[ 1 2 q",
        "<< /A 1 q",
        "[ << ] >> q",
        "[[[[ q",
        "<<<<<< q",
        "BI /W 1 /H 1 /CS /CMYK 0 0 0 1 k q",
        "BI /W 1 /H 1 /CS /CMYK",
        "BI ID EI q",
        "{ 0 0 0 1 k } q",
        "true false null 0 0 0 1 k",
        "--5 +.5 -.5 . - 1 k",
        "0 0 0 1k 0 0 0 1/Cs0 cs",
        "[1 0 R (a)] TJ",
        "[(a) R] TJ",
        "<< /A 1 0 R /B (x) >> BDC",
        "<< 1 2 >> BDC",
        "<< /A >> BDC",
        "<< /A /B /C >> BDC",
        "BT /F1 12 Tf [(a) [(b)] << /K (c) >>] TJ ET",
    ];

    /// <summary>
    ///     Reads content as ISO 8859-1, one byte per character.
    /// </summary>
    /// <param name="text">The content.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Bytes(string text) => Encoding.Latin1.GetBytes(text);

    /// <summary>
    ///     Reads all operations of content in scan mode.
    /// </summary>
    /// <param name="text">The content.</param>
    /// <param name="parser">Receives the parser, for its issues.</param>
    /// <returns>The operations.</returns>
    private static List<PdfContentParser.ScanOperation> Scan(string text, out PdfContentParser parser)
    {
        parser = new PdfContentParser(Bytes(text));
        var operations = new List<PdfContentParser.ScanOperation>();
        while (parser.TryReadScan(out var operation))
        {
            operations.Add(operation);
        }

        return operations;
    }

    /// <summary>
    ///     Proves that the scan mode reads one operation for every operator and records the same issues as the mode that
    ///     builds operations, over valid and damaged content (stray delimiters, unterminated strings and containers,
    ///     operands without an operator, inline images without data, references, and dictionaries whose keys are not
    ///     names).
    /// </summary>
    /// <param name="content">The content.</param>
    [Theory]
    [MemberData(nameof(Corpus))]
    public void PdfContentParser_TryReadScan_Corpus_SameOperationsAndIssuesAsReadOperations(string content)
    {
        // Arrange
        var reference = new PdfContentParser(Bytes(content));

        // Act
        var expected = reference.ReadOperations().ToList();
        var scanned = Scan(content, out var scan);

        // Assert: one operation per operator, and the issues of the two modes have the same kinds in the same order
        Assert.Equal(expected.Count, scanned.Count);
        Assert.Equal(reference.Issues.Select(issue => issue.Kind), scan.Issues.Select(issue => issue.Kind));
    }

    /// <summary>
    ///     Proves that the scan mode tells apart the operators of interest, and reports the others as plain operations:
    ///     the flat colors, the color space and pattern operators, shading, and the drawing of an XObject when their
    ///     operands match the signature; the font (the name of the first operand of <c>Tf</c>, whatever follows, or no name
    ///     when the first operand is not a name or there is none); the saving and restoring of the graphics state; and
    ///     the text showing operators whatever their operands, as veraPDF treats them.
    /// </summary>
    /// <param name="content">The operation.</param>
    /// <param name="expected">The name of the operator it is reported as (<c>ScanOperator</c> is internal).</param>
    /// <param name="name">The name the operation uses, or null.</param>
    [Theory]
    [InlineData("1 0 0 rg", "FlatRgb", null)]
    [InlineData("1 0 0 RG", "FlatRgb", null)]
    [InlineData("9 8 1 0 0 rg", "FlatRgb", null)]
    [InlineData("1 0 rg", "Other", null)]
    [InlineData("1 0 /X rg", "Other", null)]
    [InlineData("0 0 0 1 k", "FlatCmyk", null)]
    [InlineData("0 0 0 1 K", "FlatCmyk", null)]
    [InlineData("0 0 1 k", "Other", null)]
    [InlineData("0 0 /X 1 k", "Other", null)]
    [InlineData("0.5 g", "Other", null)]
    [InlineData("/Cs0 cs", "ColorSpace", "Cs0")]
    [InlineData("/Cs0 CS", "ColorSpace", "Cs0")]
    [InlineData("1 2 /Cs0 cs", "ColorSpace", "Cs0")]
    [InlineData("cs", "Other", null)]
    [InlineData("1 cs", "Other", null)]
    [InlineData("/Cs0 1 cs", "Other", null)]
    [InlineData("/P0 scn", "PatternColor", "P0")]
    [InlineData("/P0 SCN", "PatternColor", "P0")]
    [InlineData("0.5 0.5 /P0 scn", "PatternColor", "P0")]
    [InlineData("/X 0.5 /P0 scn", "Other", null)]
    [InlineData("/P0 /P1 scn", "Other", null)]
    [InlineData("0.5 scn", "Other", null)]
    [InlineData("/P0 sc", "Other", null)]
    [InlineData("/Sh0 sh", "Shading", "Sh0")]
    [InlineData("sh", "Other", null)]
    [InlineData("/Im0 Do", "XObject", "Im0")]
    [InlineData("Do", "Other", null)]
    [InlineData("/F1 12 Tf", "SelectFont", "F1")]
    [InlineData("/F1 Tf", "SelectFont", "F1")]
    [InlineData("/F1 /F2 Tf", "SelectFont", "F1")]
    [InlineData("/F1 12 13 Tf", "SelectFont", "F1")]
    [InlineData("/F1 12 Tf Tf", "SelectFont", null)]
    [InlineData("12 Tf", "SelectFont", null)]
    [InlineData("5 /F1 12 Tf", "SelectFont", null)]
    [InlineData("[] /F1 12 Tf", "SelectFont", null)]
    [InlineData("Tf", "SelectFont", null)]
    [InlineData("q", "Save", null)]
    [InlineData("Q", "Restore", null)]
    [InlineData("(a) Tj", "ShowText", null)]
    [InlineData("<61> Tj", "ShowText", null)]
    [InlineData("() Tj", "ShowText", null)]
    [InlineData("<> Tj", "ShowText", null)]
    [InlineData("(\\\n) Tj", "ShowText", null)]
    [InlineData("(\\\r\n) Tj", "ShowText", null)]
    [InlineData("(\\() Tj", "ShowText", null)]
    [InlineData("((a)) Tj", "ShowText", null)]
    [InlineData("1 Tj", "ShowText", null)]
    [InlineData("Tj", "ShowText", null)]
    [InlineData("(a) '", "ShowText", null)]
    [InlineData("1 2 (a) \"", "ShowText", null)]
    [InlineData("2 (a) \"", "ShowText", null)]
    [InlineData("[(a) -20] TJ", "ShowText", null)]
    [InlineData("[-20 (a)] TJ", "ShowText", null)]
    [InlineData("[] TJ", "ShowText", null)]
    [InlineData("[() -20] TJ", "ShowText", null)]
    [InlineData("[[(a)]] TJ", "ShowText", null)]
    [InlineData("[<< /K (a) >>] TJ", "ShowText", null)]
    [InlineData("[1 0 R (a)] TJ", "ShowText", null)]
    [InlineData("(a) TJ", "ShowText", null)]
    [InlineData("0 0 0 1 k % remark\n", "FlatCmyk", null)]
    [InlineData("/Cs#30 cs", "ColorSpace", "Cs0")]
    [InlineData("/Cs#2F0 cs", "ColorSpace", "Cs/0")]
    [InlineData("foo", "Other", null)]
    public void PdfContentParser_TryReadScan_Operation_ToldApartByOperatorAndOperands(string content, string expected, string? name)
    {
        // Arrange and act
        var operations = Scan(content, out _);

        // Assert: the last operation is the one that is told apart; the name is the name operand it uses
        var operation = operations[^1];
        Assert.Equal(expected, operation.Operator.ToString());
        Assert.Equal(name, operation.Name?.Value);
    }

    /// <summary>
    ///     Proves that a name operand of more than 255 characters makes its operation a plain one, the limit of the
    ///     interpreter for the name of a resource, and one of 255 does not.
    /// </summary>
    [Fact]
    public void PdfContentParser_TryReadScan_LongName_OperationIsSkipped()
    {
        // Arrange and act
        var longName = Scan($"/{new string('A', 256)} cs", out _);
        var limitName = Scan($"/{new string('A', 255)} cs", out _);
        var longFont = Scan($"/{new string('A', 256)} 12 Tf", out _);

        // Assert: a font with a name that is too long is a font selection that names none
        Assert.Equal(PdfContentParser.ScanOperator.Other, Assert.Single(longName).Operator);
        Assert.Equal(PdfContentParser.ScanOperator.ColorSpace, Assert.Single(limitName).Operator);
        var font = Assert.Single(longFont);
        Assert.Equal(PdfContentParser.ScanOperator.SelectFont, font.Operator);
        Assert.Null(font.Name);
    }

    /// <summary>
    ///     Proves that an inline image is one operation with its parameters expanded (abbreviated keys and color space
    ///     names are full), and that the data, which may hold anything, is not read as content.
    /// </summary>
    [Fact]
    public void PdfContentParser_TryReadScan_InlineImage_OneOperationWithExpandedParameters()
    {
        // Arrange: an image whose data holds bytes that look like content, then an operator
        const string content = "BI /W 1 /H 1 /CS /CMYK /BPC 8 ID 0 0 0 1 k EI q";

        // Act
        var operations = Scan(content, out var parser);

        // Assert: the image with its parameters, then the operator after it, and no issue
        Assert.Equal(2, operations.Count);
        Assert.Equal(PdfContentParser.ScanOperator.InlineImage, operations[0].Operator);
        Assert.Equal("DeviceCMYK", Assert.IsType<PdfName>(operations[0].Image!.Get("ColorSpace")).Value);
        Assert.Equal(1, Assert.IsType<PdfInteger>(operations[0].Image!.Get("Width")).Value);
        Assert.Equal(PdfContentParser.ScanOperator.Save, operations[1].Operator);
        Assert.Empty(parser.Issues);
    }

    /// <summary>
    ///     Proves that operands are dropped as the other mode drops them (operands without an operator at the end, before an
    ///     inline image, and before an operator that is too long), with the issue, and that reading goes on.
    /// </summary>
    [Fact]
    public void PdfContentParser_TryReadScan_OperandsWithoutOperator_DroppedWithIssue()
    {
        // Arrange: operands before an inline image, before a long operator, and at the end
        var longOperator = new string('A', 70);
        var content = $"1 2 BI /W 1 /H 1 /CS /G /BPC 8 ID \0 EI 3 4 {longOperator} q 5 6";

        // Act
        var operations = Scan(content, out var parser);

        // Assert: the inline image and q remain, and the other operands are reported or dropped
        Assert.Equal([PdfContentParser.ScanOperator.InlineImage, PdfContentParser.ScanOperator.Save], operations.Select(operation => operation.Operator));
        Assert.Equal(
            [PdfContentIssueKind.OperandsWithoutOperator, PdfContentIssueKind.OperatorTooLong, PdfContentIssueKind.OperandsWithoutOperator],
            parser.Issues.Select(issue => issue.Kind));
    }

    /// <summary>
    ///     Proves that an array or dictionary that is not valid is skipped up to its opening delimiter and its contents are
    ///     read as plain tokens, as the other mode does: the operators inside a dictionary that is not valid are
    ///     operations, and the operator after a valid dictionary or array uses nothing of it.
    /// </summary>
    [Fact]
    public void PdfContentParser_TryReadScan_InvalidContainer_ContentsReadAsPlainTokens()
    {
        // Arrange: a dictionary whose key is not a name, holding an operator and a name operation, then a valid array
        const string content = "<< 1 2 /Cs0 cs >> [1 2] q";

        // Act
        var operations = Scan(content, out var parser);

        // Assert: the color space operation inside the damaged dictionary is read, and so is q
        Assert.Equal(
            [PdfContentParser.ScanOperator.ColorSpace, PdfContentParser.ScanOperator.Save],
            operations.Select(operation => operation.Operator));
        Assert.Contains(parser.Issues, issue => issue.Kind == PdfContentIssueKind.SyntaxError);
        Assert.Contains(parser.Issues, issue => issue.Kind == PdfContentIssueKind.UnexpectedToken);
    }

    /// <summary>
    ///     Proves that nested array openers followed by many numbers are read once in scan mode: the containers that were
    ///     open where skipping or reading the first one failed are neither skipped nor read again, since each of them fails
    ///     the same way; and that the issues are those of the mode that builds operations (60 openers and 3 million
    ///     numbers took about 45 seconds, because every opener read all the numbers again).
    /// </summary>
    [Fact]
    public void PdfContentParser_TryReadScan_NestedOpenersThenManyNumbers_ReadOnce()
    {
        // Arrange: 60 openers and 4,000 numbers
        var content = string.Concat(Enumerable.Repeat("[ ", 60)) + string.Concat(Enumerable.Repeat("1 ", 4_000));
        var reference = new PdfContentParser(Bytes(content));
        var expected = reference.ReadOperations().ToList();

        // Act
        var operations = Scan(content, out var parser);

        // Assert: one skip and one read of the container (60 each before the fix), and the same issues as the other mode
        Assert.Equal(expected.Count, operations.Count);
        Assert.Equal(1, parser.SimpleContainerSkips);
        Assert.Equal(1, parser.ContainerReads);
        Assert.Equal(
            reference.Issues.Select(issue => (issue.Kind, issue.Offset, issue.Message)),
            parser.Issues.Select(issue => (issue.Kind, issue.Offset, issue.Message)));
    }

    /// <summary>
    ///     Proves that closed containers between the openers are read once in scan mode, and that the openers that fail
    ///     are not read again after the first of them has failed.
    /// </summary>
    [Fact]
    public void PdfContentParser_TryReadScan_ClosedContainersBetweenOpeners_EachReadOnce()
    {
        // Arrange: 30 openers, each followed by an array with a reference, then 1,000 numbers
        var content = string.Concat(Enumerable.Repeat("[ [1 0 R] ", 30)) + string.Concat(Enumerable.Repeat("3 ", 1_000));
        var reference = new PdfContentParser(Bytes(content));
        var expected = reference.ReadOperations().ToList();

        // Act
        var operations = Scan(content, out var parser);

        // Assert: the first opener fails once and each closed array is read once (the openers read everything again
        // before the fix), with the issues of the other mode
        Assert.Equal(expected.Count, operations.Count);
        Assert.Equal(31, parser.ContainerReads);
        Assert.Equal(reference.Issues.Select(issue => issue.Message), parser.Issues.Select(issue => issue.Message));
    }

    /// <summary>
    ///     Proves that containers nested deeper than 64 levels are handled as the other mode handles them (skipped up to
    ///     the opening delimiter, then read as plain tokens), without a stack overflow, and that 64 levels are read.
    /// </summary>
    [Fact]
    public void PdfContentParser_TryReadScan_DeepNesting_SameAsReadOperations()
    {
        // Arrange: 64 levels, which are valid, and 65 levels, which are not
        var valid = new string('[', 64) + new string(']', 64) + " q";
        var invalid = new string('[', 65) + new string(']', 65) + " q";
        var reference = new PdfContentParser(Bytes(invalid));

        // Act
        var validOperations = Scan(valid, out var validParser);
        var invalidOperations = Scan(invalid, out var invalidParser);
        var expected = reference.ReadOperations().ToList();

        // Assert
        Assert.Single(validOperations);
        Assert.Empty(validParser.Issues);
        Assert.Equal(expected.Count, invalidOperations.Count);
        Assert.Equal(reference.Issues.Select(issue => issue.Kind), invalidParser.Issues.Select(issue => issue.Kind));
    }

    /// <summary>
    ///     Proves that a very large number of operands before one operator is read without keeping them, and that only
    ///     the operands the signature takes count.
    /// </summary>
    [Fact]
    public void PdfContentParser_TryReadScan_ManyOperands_ReadWithoutKeepingThem()
    {
        // Arrange: 10,000 numbers and then a flat color, which needs only the last four
        var content = string.Concat(Enumerable.Repeat("1 ", 10_000)) + "0 0 0 1 k";

        // Act
        var operations = Scan(content, out _);

        // Assert
        Assert.Equal(PdfContentParser.ScanOperator.FlatCmyk, Assert.Single(operations).Operator);
    }

    /// <summary>
    ///     Proves that the scan is charged to the value budget: content that needs more units than the budget has throws
    ///     as the other mode does, and the parser reports that the limit was exceeded.
    /// </summary>
    [Fact]
    public void PdfContentParser_TryReadScan_ValueBudget_ExceededThrowsAndIsReported()
    {
        // Arrange: 30 operations of three numbers each, against a budget of 50 units
        var parser = new PdfContentParser(Bytes(string.Concat(Enumerable.Repeat("1 2 3 rg ", 30))), 50);

        // Act and assert
        Assert.Throws<PdfFormatException>(() => ReadAll(parser));
        Assert.True(parser.IsValueLimitExceeded);
        Assert.True(parser.ValuesUsed <= 50);
    }

    /// <summary>
    ///     Reads the scan operations of a parser to the end.
    /// </summary>
    /// <param name="parser">The parser.</param>
    /// <returns>The number of operations read.</returns>
    private static int ReadAll(PdfContentParser parser)
    {
        var count = 0;
        while (parser.TryReadScan(out _))
        {
            count++;
        }

        return count;
    }

    /// <summary>
    ///     Proves that the scan mode and the mode that builds operations exclude each other for one parser, in either order.
    /// </summary>
    [Fact]
    public void PdfContentParser_TryReadScan_AfterReadOperations_ThrowsInvalidOperationException()
    {
        // Arrange
        var scanFirst = new PdfContentParser(Bytes("q Q"));
        var readFirst = new PdfContentParser(Bytes("q Q"));
        Assert.True(scanFirst.TryReadScan(out _));
        _ = readFirst.ReadOperations();

        // Act and assert
        Assert.Throws<InvalidOperationException>(() => scanFirst.ReadOperations());
        Assert.Throws<InvalidOperationException>(() => readFirst.TryReadScan(out _));
    }

    /// <summary>
    ///     Proves that the scan ends at the end of the content and keeps returning that, also after an unterminated string,
    ///     which ends parsing.
    /// </summary>
    [Fact]
    public void PdfContentParser_TryReadScan_EndOfContent_KeepsReturningFalse()
    {
        // Arrange
        var parser = new PdfContentParser(Bytes("q (never ends"));

        // Act
        var first = parser.TryReadScan(out var operation);
        var second = parser.TryReadScan(out _);
        var third = parser.TryReadScan(out _);

        // Assert
        Assert.True(first);
        Assert.Equal(PdfContentParser.ScanOperator.Save, operation.Operator);
        Assert.False(second);
        Assert.False(third);
    }
}
