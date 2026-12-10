using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Content;

/// <summary>
///     Unit tests for the <see cref="PdfContentOperation"/> class.
/// </summary>
/// <remarks>
///     The content writer and the object model are documented dependencies used as they are; the expected bytes of
///     serialized operations are written out in the tests.
/// </remarks>
public class PdfContentOperationTests
{
    /// <summary>
    ///     Proves that an operation exposes its operator and a read-only copy of its operands, and that operators
    ///     of producer extensions and the braces are accepted.
    /// </summary>
    [Fact]
    public void PdfContentOperation_Constructor_ValidOperands_ExposesCopy()
    {
        // Arrange: a mutable operand list
        var operands = new List<PdfObject> { new PdfInteger(10), new PdfReal(20.5) };

        // Act: create operations, then change the list
        var operation = new PdfContentOperation("m", [.. operands]);
        operands.Clear();
        var noOperands = new PdfContentOperation("q");
        var extension = new PdfContentOperation("x:Custom-op_1");
        var brace = new PdfContentOperation("{");

        // Assert: the operands kept their values and cannot be changed through the operation
        Assert.Equal("m", operation.Operator);
        Assert.Equal("m int:10 real:20.5000000000", ContentOperationText.Describe(operation));
        Assert.IsType<IReadOnlyList<PdfObject>>(operation.Operands, exactMatch: false);
        Assert.Throws<NotSupportedException>(() => ((IList<PdfObject>)operation.Operands).Add(PdfNull.Instance));
        Assert.Equal(-1, operation.Offset);
        Assert.False(operation.IsInlineImage);
        Assert.Null(operation.InlineImageParameters);
        Assert.True(operation.InlineImageData.IsEmpty);
        Assert.Empty(noOperands.Operands);
        Assert.Equal("x:Custom-op_1", extension.Operator);
        Assert.Equal("{", brace.Operator);
    }

    /// <summary>
    ///     Proves that operators that would not read back as the same operator are refused.
    /// </summary>
    /// <param name="text">The operator.</param>
    [Theory]
    [InlineData("")]
    [InlineData("a b")]
    [InlineData("a/b")]
    [InlineData("a(b")]
    [InlineData("1x")]
    [InlineData("-x")]
    [InlineData(".x")]
    [InlineData("true")]
    [InlineData("null")]
    [InlineData("caf\u00E9")]
    [InlineData("BI")]
    [InlineData("ID")]
    [InlineData("EI")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void PdfContentOperation_Constructor_InvalidOperator_ThrowsArgumentException(string text)
    {
        // Act / Assert: the operator is refused
        Assert.Throws<ArgumentException>(() => new PdfContentOperation(text));
    }

    /// <summary>
    ///     Proves that a null operator, null operands, indirect objects, and too many operands are refused, and that an
    ///     array operand is one operand.
    /// </summary>
    [Fact]
    public void PdfContentOperation_Constructor_InvalidOperands_ThrowsArgumentException()
    {
        // Arrange: operands that cannot be written inline
        var reference = new PdfReference(1, 0);
        var nested = new PdfArray([new PdfDictionary { ["A"] = reference }]);
        var stream = new PdfStream(new PdfDictionary(), Array.Empty<byte>());
        var tooMany = Enumerable.Repeat<PdfObject>(new PdfInteger(0), 4097).ToArray();

        // Act / Assert: each is refused; 4,096 operands are accepted
        Assert.Throws<ArgumentNullException>(() => new PdfContentOperation(null!));
        Assert.Throws<ArgumentException>(() => new PdfContentOperation("m", new PdfInteger(1), null!));
        Assert.Throws<ArgumentException>(() => new PdfContentOperation("Do", reference));
        Assert.Throws<ArgumentException>(() => new PdfContentOperation("TJ", nested));
        Assert.Throws<ArgumentException>(() => new PdfContentOperation("x", stream));
        Assert.Throws<ArgumentException>(() => new PdfContentOperation("x", [.. tooMany]));
        Assert.Equal(4096, new PdfContentOperation("x", [.. tooMany.Skip(1)]).Operands.Count);
        Assert.Single(new PdfContentOperation("TJ", new PdfArray([new PdfInteger(1), new PdfInteger(2)])).Operands);
    }

    /// <summary>
    ///     Proves that an inline image keeps its parameters as given and a copy of its data.
    /// </summary>
    [Fact]
    public void PdfContentOperation_CreateInlineImage_Values_ExposedAndDataCopied()
    {
        // Arrange: abbreviated parameters and a data buffer
        var parameters = new PdfDictionary { ["W"] = new PdfInteger(1), ["H"] = new PdfInteger(1), ["CS"] = new PdfName("G") };
        var data = new byte[] { 0x80 };

        // Act: create the image, then change the buffer
        var image = PdfContentOperation.CreateInlineImage(parameters, data);
        data[0] = 0;

        // Assert: the image operation with the same dictionary and the original data
        Assert.True(image.IsInlineImage);
        Assert.Equal("BI", image.Operator);
        Assert.Empty(image.Operands);
        Assert.Same(parameters, image.InlineImageParameters);
        Assert.Equal(new byte[] { 0x80 }, image.InlineImageData.ToArray());
        Assert.Equal(-1, image.Offset);
    }

    /// <summary>
    ///     Proves that inline image parameters must be given and hold only direct objects.
    /// </summary>
    [Fact]
    public void PdfContentOperation_CreateInlineImage_InvalidParameters_Throws()
    {
        // Arrange: parameters that refer to an object
        var parameters = new PdfDictionary { ["DP"] = new PdfReference(4, 0) };

        // Act / Assert: refused
        Assert.Throws<ArgumentNullException>(() => PdfContentOperation.CreateInlineImage(null!, Array.Empty<byte>()));
        Assert.Throws<ArgumentException>(() => PdfContentOperation.CreateInlineImage(parameters, Array.Empty<byte>()));
    }

    /// <summary>
    ///     Proves that abbreviated keys, color space names, and filter names are expanded, other values kept.
    /// </summary>
    [Fact]
    public void PdfContentOperation_GetExpandedInlineImageParameters_Abbreviations_Expanded()
    {
        // Arrange: every abbreviated key, an indexed color space, a filter array, and an unknown key
        var parameters = new PdfDictionary
        {
            ["BPC"] = new PdfInteger(8),
            ["CS"] = new PdfArray([new PdfName("I"), new PdfName("RGB"), new PdfInteger(1), new PdfString(new byte[6])]),
            ["D"] = new PdfArray([new PdfInteger(1), new PdfInteger(0)]),
            ["DP"] = new PdfDictionary { ["Predictor"] = new PdfInteger(15) },
            ["F"] = new PdfArray([new PdfName("AHx"), new PdfName("A85"), new PdfName("LZW"), new PdfName("Fl"), new PdfName("RL"), new PdfName("CCF"), new PdfName("DCT")]),
            ["H"] = new PdfInteger(2),
            ["IM"] = PdfBoolean.False,
            ["I"] = PdfBoolean.True,
            ["W"] = new PdfInteger(3),
            ["L"] = new PdfInteger(12),
            ["Custom"] = new PdfName("G"),
        };
        var image = PdfContentOperation.CreateInlineImage(parameters, Array.Empty<byte>());
        var single = PdfContentOperation.CreateInlineImage(
            new PdfDictionary { ["ColorSpace"] = new PdfName("CMYK"), ["Filter"] = new PdfName("Fl") },
            Array.Empty<byte>());

        // Act: expand them
        var expanded = image.GetExpandedInlineImageParameters();
        var singleExpanded = single.GetExpandedInlineImageParameters();

        // Assert: full keys and names; the written parameters are unchanged
        Assert.Equal(
            ["BitsPerComponent", "ColorSpace", "Decode", "DecodeParms", "Filter", "Height", "ImageMask", "Interpolate", "Width", "Length", "Custom"],
            expanded.Keys.Select(key => key.Value));
        var colorSpace = Assert.IsType<PdfArray>(expanded["ColorSpace"]);
        Assert.Equal(["Indexed", "DeviceRGB"], colorSpace.Take(2).Select(item => ((PdfName)item).Value));
        Assert.Equal(
            ["ASCIIHexDecode", "ASCII85Decode", "LZWDecode", "FlateDecode", "RunLengthDecode", "CCITTFaxDecode", "DCTDecode"],
            Assert.IsType<PdfArray>(expanded["Filter"]).Select(item => ((PdfName)item).Value));
        Assert.Same(parameters["DP"], expanded["DecodeParms"]);
        Assert.Equal(new PdfName("G"), expanded["Custom"]);
        Assert.Equal(new PdfName("I"), Assert.IsType<PdfArray>(parameters["CS"])[0]);
        Assert.Equal(new PdfName("DeviceCMYK"), singleExpanded["ColorSpace"]);
        Assert.Equal(new PdfName("FlateDecode"), singleExpanded["Filter"]);
    }

    /// <summary>
    ///     Proves that expanding the parameters of an operation that is not an inline image is refused.
    /// </summary>
    [Fact]
    public void PdfContentOperation_GetExpandedInlineImageParameters_NotInlineImage_ThrowsInvalidOperationException()
    {
        // Arrange: a plain operation
        var operation = new PdfContentOperation("q");

        // Act / Assert: refused
        Assert.Throws<InvalidOperationException>(() => operation.GetExpandedInlineImageParameters());
    }

    /// <summary>
    ///     Proves that operations are written in the content builder's syntax: one per line, integers as written,
    ///     reals with their decimal point, object syntax for other operands, and inline images with <c>EI</c> on a
    ///     line of its own.
    /// </summary>
    [Fact]
    public void PdfContentOperation_Serialize_Operations_BuilderSyntax()
    {
        // Arrange: operations with every kind of operand, and an inline image
        var operations = new[]
        {
            new PdfContentOperation("q"),
            new PdfContentOperation("cm", new PdfInteger(1), new PdfReal(0), new PdfReal(0.5), new PdfInteger(-1), new PdfReal(72), new PdfReal(1.0 / 3)),
            new PdfContentOperation(
                "TJ",
                new PdfArray([new PdfString("A"u8.ToArray()), new PdfInteger(-120), new PdfString(new byte[] { 0x01 }, PdfStringFormat.Hexadecimal)])),
            new PdfContentOperation("BDC", new PdfName("Span"), new PdfDictionary { ["ActualText"] = new PdfString("a)"u8.ToArray()) }),
            new PdfContentOperation("x", PdfBoolean.True, PdfNull.Instance),
            PdfContentOperation.CreateInlineImage(
                new PdfDictionary { ["W"] = new PdfInteger(1), ["H"] = new PdfInteger(1), ["CS"] = new PdfName("G"), ["BPC"] = new PdfInteger(8) },
                new byte[] { 0x45, 0x49 }),
            new PdfContentOperation("Q"),
        };

        // Act: serialize them
        var text = Encoding.Latin1.GetString(PdfContentOperation.Serialize(operations));

        // Assert: the exact syntax
        Assert.Equal(
            "q\n1 0.0 0.5 -1 72.0 0.3333333333 cm\n[(A) -120 <01>] TJ\n/Span <</ActualText (a\\))>> BDC\ntrue null x\n" +
            "BI\n/W 1\n/H 1\n/CS /G\n/BPC 8\nID EI\nEI\nQ\n",
            text);
        Assert.Empty(PdfContentOperation.Serialize([]));
    }

    /// <summary>
    ///     Proves that serializing a null list or a list holding null, and operands that cannot be written, is
    ///     refused.
    /// </summary>
    [Fact]
    public void PdfContentOperation_Serialize_InvalidOperations_Throws()
    {
        // Arrange: an operation whose name operand holds a NUL byte
        var unwritable = new PdfContentOperation("Tf", PdfName.FromBytes([0x41, 0x00]), new PdfInteger(12));

        // Act / Assert: each is refused
        Assert.Throws<ArgumentNullException>(() => PdfContentOperation.Serialize(null!));
        Assert.Throws<ArgumentException>(() => PdfContentOperation.Serialize([new PdfContentOperation("q"), null!]));
        Assert.Throws<InvalidOperationException>(() => PdfContentOperation.Serialize([unwritable]));
    }

    /// <summary>
    ///     Proves that the text of an operation is its content syntax, with inline image data summarized and
    ///     unwritable operands described without throwing.
    /// </summary>
    [Fact]
    public void PdfContentOperation_ToString_Operations_ContentSyntax()
    {
        // Arrange: a plain operation, an inline image, and an operation that cannot be written
        var plain = new PdfContentOperation("re", new PdfInteger(0), new PdfInteger(0), new PdfReal(10.5), new PdfInteger(20));
        var image = PdfContentOperation.CreateInlineImage(
            new PdfDictionary { ["W"] = new PdfInteger(2), ["H"] = new PdfInteger(2) },
            new byte[4]);
        var unwritable = new PdfContentOperation("Tf", PdfName.FromBytes([0x00]));

        // Act / Assert: the texts
        Assert.Equal("0 0 10.5 20 re", plain.ToString());
        Assert.Equal("BI /W 2 /H 2 ID (4 bytes) EI", image.ToString());
        Assert.Equal("Tf (operands cannot be written)", unwritable.ToString());
    }
}
