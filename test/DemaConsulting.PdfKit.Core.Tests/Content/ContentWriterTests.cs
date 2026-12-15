using System.Text;
using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Content;

/// <summary>
///     Unit tests for the <see cref="ContentWriter"/> class.
/// </summary>
/// <remarks>
///     The object serializer is a documented dependency used as it is; the expected bytes are written out in each
///     test.
/// </remarks>
public class ContentWriterTests
{
    /// <summary>
    ///     Proves that numbers are written in plain invariant decimal, whole values as integers, rounded to ten
    ///     decimal places.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="expected">The expected text.</param>
    [Theory]
    [InlineData(72.0, "72")]
    [InlineData(0.5, "0.5")]
    [InlineData(-3.0, "-3")]
    [InlineData(-0.0, "0")]
    [InlineData(1.0 / 3.0, "0.3333333333")]
    [InlineData(1E-7, "0.0000001")]
    [InlineData(1E-11, "0")]
    [InlineData(1E+20, "100000000000000000000.0")]
    [InlineData(612.5, "612.5")]
    public void ContentWriter_FormatNumber_Values_PlainInvariantDecimal(double value, string expected)
    {
        // Act: format the value
        var text = ContentWriter.FormatNumber(value);

        // Assert: the expected text
        Assert.Equal(expected, text);
    }

    /// <summary>
    ///     Proves that whole values are written as integers only within the 32-bit integer range that readers accept
    ///     for integers, and as reals beyond it.
    /// </summary>
    [Fact]
    public void ContentWriter_FormatNumber_WholeValuesBeyondIntegerRange_WrittenAsReals()
    {
        // Act: format the limits of the range and the whole values just beyond them
        var largest = ContentWriter.FormatNumber(int.MaxValue);
        var smallest = ContentWriter.FormatNumber(int.MinValue);
        var aboveLargest = ContentWriter.FormatNumber(2147483648.0);
        var belowSmallest = ContentWriter.FormatNumber(-2147483649.0);
        var writer = new ContentWriter();
        writer.Numbers(3E+9, 7);

        // Assert: integer tokens inside the range, reals with a decimal point outside it
        Assert.Equal("2147483647", largest);
        Assert.Equal("-2147483648", smallest);
        Assert.Equal("2147483648.0", aboveLargest);
        Assert.Equal("-2147483649.0", belowSmallest);
        Assert.Equal("3000000000.0 7", Encoding.ASCII.GetString(writer.ToArray()));
    }

    /// <summary>
    ///     Proves that numbers that are not finite are refused.
    /// </summary>
    [Fact]
    public void ContentWriter_FormatNumber_NonFinite_ThrowsArgumentOutOfRangeException()
    {
        // Act / Assert: NaN and infinity cannot be written
        Assert.Throws<ArgumentOutOfRangeException>(() => ContentWriter.FormatNumber(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ContentWriter().Number(double.PositiveInfinity));
    }

    /// <summary>
    ///     Proves that the formatting does not depend on the current culture.
    /// </summary>
    [Fact]
    public void ContentWriter_FormatNumber_GermanCulture_UsesDecimalPoint()
    {
        // Arrange: a culture with a decimal comma
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
        try
        {
            // Act: format a fraction
            var text = ContentWriter.FormatNumber(1.5);

            // Assert: a decimal point
            Assert.Equal("1.5", text);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }

    /// <summary>
    ///     Proves that operands are separated by single spaces, operators end their line, and arrays have no inner
    ///     padding.
    /// </summary>
    [Fact]
    public void ContentWriter_Tokens_OperandsArraysAndOperators_WrittenDeterministically()
    {
        // Arrange: a writer
        var writer = new ContentWriter();

        // Act: write operands of every kind and two operators
        writer.Name(new PdfName("F1"));
        writer.Integer(12);
        writer.Operator("Tf");
        writer.BeginArray();
        writer.String("A(b)\\"u8);
        writer.Number(-70);
        writer.String([0x80, 0x0A]);
        writer.EndArray();
        writer.Matrix(new PdfMatrix(1, 0, 0, 1, 0.25, 0));
        writer.Value(new PdfDictionary { ["MCID"] = new PdfInteger(1) });
        writer.Raw("<00>"u8);
        writer.Operator("X");

        // Assert: the exact bytes, with escaped string delimiters and line feed
        var expected = "/F1 12 Tf\n[(A\\(b\\)\\\\) -70 (\u0080\\n)] 1 0 0 1 0.25 0 <</MCID 1>> <00> X\n";
        Assert.Equal(expected, Encoding.Latin1.GetString(writer.ToArray()));
        Assert.Equal(expected.Length, writer.Length);
    }

    /// <summary>
    ///     Proves that names are escaped as in object syntax and that the color space names are the PDF names.
    /// </summary>
    [Fact]
    public void ContentWriter_NamesAndColorSpaces_UseObjectSyntax()
    {
        // Arrange: a writer
        var writer = new ContentWriter();

        // Act: write a name with a space and a delimiter
        writer.Name(new PdfName("A B/C"));
        writer.Operator("BMC");

        // Assert: #XX escapes, and the three color space names
        Assert.Equal("/A#20B#2FC BMC\n", Encoding.ASCII.GetString(writer.ToArray()));
        Assert.Equal(new PdfName("DeviceGray"), ContentWriter.GetColorSpaceName(PdfDeviceColorSpace.DeviceGray));
        Assert.Equal(new PdfName("DeviceRGB"), ContentWriter.GetColorSpaceName(PdfDeviceColorSpace.DeviceRgb));
        Assert.Equal(new PdfName("DeviceCMYK"), ContentWriter.GetColorSpaceName(PdfDeviceColorSpace.DeviceCmyk));
        Assert.Throws<ArgumentOutOfRangeException>(() => ContentWriter.GetColorSpaceName((PdfDeviceColorSpace)9));
    }

    /// <summary>
    ///     Proves that a content operation is written as its operands and operator on one line, after a previous
    ///     operation, with integers and reals kept apart and an operator read from content written byte for byte.
    /// </summary>
    [Fact]
    public void ContentWriter_Operation_OperandsAndOperator_WrittenOnOneLine()
    {
        // Arrange: a writer that has written an operator, a built operation, and a parsed operation whose operator
        // holds a byte above 127
        var writer = new ContentWriter();
        writer.Operator("q");
        var built = new PdfContentOperation("Td", new PdfInteger(72), new PdfReal(700));
        var parsed = new PdfContentOperation("o\u00E9", new PdfObject[] { new PdfInteger(1) }, 0);

        // Act: write both operations
        writer.Operation(built);
        writer.Operation(parsed);

        // Assert: one line per operation; the real keeps its decimal point; the operator byte is unchanged
        Assert.Equal("q\n72 700.0 Td\n1 o\u00E9\n", Encoding.Latin1.GetString(writer.ToArray()));
    }

    /// <summary>
    ///     Proves that an inline image is written as BI, one parameter per line, ID, one space, the data unchanged,
    ///     and EI on a line of its own.
    /// </summary>
    [Fact]
    public void ContentWriter_InlineImage_ParametersAndData_WrittenWithEi()
    {
        // Arrange: a writer and an image whose data begins with white space and holds binary bytes
        var writer = new ContentWriter();
        var image = PdfContentOperation.CreateInlineImage(
            new PdfDictionary { ["W"] = new PdfInteger(3), ["H"] = new PdfInteger(1), ["D"] = new PdfArray([new PdfInteger(1), new PdfInteger(0)]) },
            new byte[] { 0x20, 0x00, 0xFF });

        // Act: write the image as an operation, then an operator, then an image without parameters
        writer.Operation(image);
        writer.Operator("Q");
        writer.InlineImage([], []);

        // Assert: the exact bytes
        Assert.Equal(
            "BI\n/W 3\n/H 1\n/D [1 0]\nID  \u0000\u00FF\nEI\nQ\nBI\nID \nEI\n",
            Encoding.Latin1.GetString(writer.ToArray()));
    }

    /// <summary>
    ///     Proves that inline image data survives a write and a parse, including data that ends in a carriage return
    ///     (which a line feed before EI would turn into a stripped CR LF end of line).
    /// </summary>
    /// <param name="data">The image data.</param>
    [Theory]
    [InlineData(new byte[] { 1, 2, 0x0D })]
    [InlineData(new byte[] { 0x0D })]
    [InlineData(new byte[] { 0x0D, 0x0A, 0x0D })]
    [InlineData(new byte[] { 1, 2, 0x0A })]
    [InlineData(new byte[] { 1, 2, 3 })]
    public void ContentWriter_InlineImage_DataEndingInEndOfLineByte_RoundTrips(byte[] data)
    {
        // Arrange: an inline image followed by an operator
        var writer = new ContentWriter();
        var parameters = new PdfDictionary { ["W"] = new PdfInteger(data.Length), ["H"] = new PdfInteger(1), ["BPC"] = new PdfInteger(8) };
        writer.InlineImage(parameters, data);
        writer.Operator("Q");

        // Act: parse what was written
        var (operations, issues) = PdfContentParser.ParseWithIssues(writer.ToArray());

        // Assert: the data is unchanged, with no issue, and the next operator follows
        Assert.Empty(issues);
        Assert.Equal(2, operations.Count);
        Assert.Equal(data, operations[0].InlineImageData.ToArray());
        Assert.Equal("Q", operations[1].Operator);
    }

    /// <summary>
    ///     Proves that an operation or inline image with an operand that cannot be written leaves the output
    ///     unchanged.
    /// </summary>
    [Fact]
    public void ContentWriter_Operation_UnwritableOperand_WritesNothing()
    {
        // Arrange: a writer with content, an operation whose second operand is a name with a NUL byte, and image
        // parameters with such a name
        var writer = new ContentWriter();
        writer.Operator("q");
        var operation = new PdfContentOperation("x", new PdfInteger(1), PdfName.FromBytes([0x00]));
        var parameters = new PdfDictionary { ["W"] = new PdfInteger(1), ["CS"] = PdfName.FromBytes([0x00]) };

        // Act / Assert: both are refused, and only the first operator was written
        Assert.Throws<InvalidOperationException>(() => writer.Operation(operation));
        Assert.Throws<InvalidOperationException>(() => writer.InlineImage(parameters, [1]));
        Assert.Throws<ArgumentNullException>(() => writer.Operation(null!));
        Assert.Equal("q\n", Encoding.ASCII.GetString(writer.ToArray()));
    }
}
