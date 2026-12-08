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
        Assert.Equal(new PdfName("DeviceGray"), ContentWriter.GetColorSpaceName(PdfColorSpace.DeviceGray));
        Assert.Equal(new PdfName("DeviceRGB"), ContentWriter.GetColorSpaceName(PdfColorSpace.DeviceRgb));
        Assert.Equal(new PdfName("DeviceCMYK"), ContentWriter.GetColorSpaceName(PdfColorSpace.DeviceCmyk));
        Assert.Throws<ArgumentOutOfRangeException>(() => ContentWriter.GetColorSpaceName((PdfColorSpace)9));
    }
}
