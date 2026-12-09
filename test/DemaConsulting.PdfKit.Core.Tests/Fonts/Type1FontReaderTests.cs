using System.Text;
using DemaConsulting.PdfKit.Fonts;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the Type1FontReader unit (<see cref="Type1FontReader"/> and <see cref="Type1FontInfo"/>).
/// </summary>
/// <remarks>
///     The programs are PostScript cleartext written in the tests, followed by stand-in encrypted bytes, so every
///     definition the reader must find (or skip) is visible. The PDF lexer and the standard encodings are documented
///     dependencies and are used for real; nothing is mocked.
/// </remarks>
public class Type1FontReaderTests
{
    /// <summary>
    ///     The cleartext of a font with StandardEncoding.
    /// </summary>
    private const string StandardProgram =
        "%!PS-AdobeFont-1.0: Test 001.000\n" +
        "%%CreationDate: (not a string) 2024\n" +
        "11 dict begin\n" +
        "/FontInfo 8 dict dup begin /FullName (Test (Regular)) readonly def end readonly def\n" +
        "/FontName /ABCDEF+Test def\n" +
        "/PaintType 0 def\n" +
        "/FontMatrix [0.001 0 0 0.001 0 0] readonly def\n" +
        "/Encoding StandardEncoding def\n" +
        "/FontBBox {-100 -200 1000 900} readonly def\n" +
        "currentdict end\n" +
        "currentfile eexec\n";

    /// <summary>
    ///     The cleartext of a font with an encoding array.
    /// </summary>
    private const string ArrayProgram =
        "%!FontType1-1.0: Custom\n" +
        "/FontName /Custom def\n" +
        "/FontMatrix {0.002 0 0.0005 0.002 0 0} readonly def\n" +
        "/Encoding 256 array\n" +
        "0 1 255 {1 index exch /.notdef put} for\n" +
        "dup 65 /alpha put\n" +
        "dup 66 /beta put\n" +
        "dup 32 /.notdef put\n" +
        "dup 300 /ignored put\n" +
        "readonly def\n" +
        "currentdict end\n" +
        "currentfile eexec\n";

    /// <summary>
    ///     Builds a program: cleartext followed by stand-in encrypted bytes that hold definitions which must not be
    ///     read.
    /// </summary>
    /// <param name="cleartext">The cleartext.</param>
    /// <returns>The program bytes.</returns>
    private static byte[] Program(string cleartext) =>
        [.. Encoding.Latin1.GetBytes(cleartext), .. Encoding.Latin1.GetBytes("/Encoding StandardEncoding def /FontName /Hidden def"), 0x80, 0xFF, 0x29];

    /// <summary>
    ///     Proves that a program naming StandardEncoding has that encoding, and that its font name and font matrix
    ///     are read while other definitions, comments, and strings are skipped.
    /// </summary>
    [Fact]
    public void Type1FontReader_Read_StandardEncoding_ReadsNameMatrixAndEncoding()
    {
        // Arrange: the StandardEncoding program
        var data = Program(StandardProgram);

        // Act: read its cleartext
        var info = Type1FontReader.Read(data, null);

        // Assert: the encoding, name, and matrix, with no warnings
        Assert.Same(StandardEncodings.Standard, info.Encoding);
        Assert.True(info.UsesStandardEncoding);
        Assert.Equal("ABCDEF+Test", info.FontName);
        Assert.Equal(new[] { 0.001, 0, 0, 0.001, 0, 0 }, info.FontMatrix);
        Assert.Empty(info.Warnings);
    }

    /// <summary>
    ///     Proves that an encoding array takes the codes its <c>dup code /name put</c> entries name, that
    ///     <c>.notdef</c> entries and codes outside 0 to 255 leave codes undefined, and that a procedure font matrix
    ///     is read.
    /// </summary>
    [Fact]
    public void Type1FontReader_Read_EncodingArray_ReadsPutEntries()
    {
        // Arrange: the encoding array program
        var data = Program(ArrayProgram);

        // Act: read its cleartext
        var info = Type1FontReader.Read(data, null);

        // Assert: the named codes and nothing else
        var encoding = info.Encoding!;
        Assert.False(info.UsesStandardEncoding);
        Assert.Equal(("alpha", "beta", null, null), (encoding.GetGlyphName(65), encoding.GetGlyphName(66), encoding.GetGlyphName(32), encoding.GetGlyphName(67)));
        Assert.Equal(new[] { 0.002, 0, 0.0005, 0.002, 0, 0 }, info.FontMatrix);
        Assert.Equal("Custom", info.FontName);
    }

    /// <summary>
    ///     Proves that the cleartext ends at <c>/Length1</c> when it is stated, at the <c>eexec</c> keyword in any
    ///     case, and that an out-of-range <c>/Length1</c> is ignored with a warning.
    /// </summary>
    [Fact]
    public void Type1FontReader_Read_CleartextBounds_Length1AndEexec()
    {
        // Arrange: Length1 ending before /Encoding, and a Length1 beyond the data
        var data = Program(StandardProgram);
        var beforeEncoding = StandardProgram.IndexOf("/Encoding", StringComparison.Ordinal);

        // Act: read with each Length1
        var cut = Type1FontReader.Read(data, beforeEncoding);
        var beyond = Type1FontReader.Read(data, data.Length + 1);
        var exact = Type1FontReader.Read(data, StandardProgram.Length);

        // Assert: the cut cleartext has no encoding; the definitions after eexec are never read
        Assert.Null(cut.Encoding);
        Assert.Equal("ABCDEF+Test", cut.FontName);
        Assert.Single(beyond.Warnings);
        Assert.Equal("ABCDEF+Test", beyond.FontName);
        Assert.Same(StandardEncodings.Standard, exact.Encoding);
    }

    /// <summary>
    ///     Proves that the ASCII segment of a PFB file is read as the cleartext.
    /// </summary>
    [Fact]
    public void Type1FontReader_Read_PfbSegments_ReadsAsciiSegment()
    {
        // Arrange: a PFB ASCII segment holding the array program, then a binary segment
        var text = Encoding.Latin1.GetBytes(ArrayProgram);
        var length = BitConverter.GetBytes((uint)text.Length);
        if (!BitConverter.IsLittleEndian)
        {
            Array.Reverse(length);
        }

        byte[] data = [0x80, 0x01, .. length, .. text, 0x80, 0x02, 4, 0, 0, 0, 1, 2, 3, 4, 0x80, 0x03];

        // Act: read the program, with a Length1 that applies to the PDF form only
        var info = Type1FontReader.Read(data, 3);

        // Assert: the segment's definitions
        Assert.Equal("beta", info.Encoding!.GetGlyphName(66));
        Assert.Equal("Custom", info.FontName);
    }

    /// <summary>
    ///     Proves that malformed definitions are ignored with warnings: a matrix of five numbers, an encoding that is
    ///     neither StandardEncoding nor an array, an array naming no codes, and a program without cleartext.
    /// </summary>
    /// <param name="cleartext">The cleartext.</param>
    /// <param name="expectEncoding">Whether an encoding is still found.</param>
    [Theory]
    [InlineData("/FontMatrix [1 0 0 1 0] readonly def /Encoding StandardEncoding def", true)]
    [InlineData("/FontMatrix 5 def", false)]
    [InlineData("/Encoding ISOLatin1Encoding def", false)]
    [InlineData("/Encoding 256 array 0 1 255 {1 index exch /.notdef put} for readonly def", false)]
    [InlineData("/Encoding 256 array dup 65 /A put", true)]
    [InlineData("eexec /Encoding StandardEncoding def", false)]
    public void Type1FontReader_Read_MalformedDefinitions_IgnoredWithWarnings(string cleartext, bool expectEncoding)
    {
        // Arrange: the program
        var data = Encoding.Latin1.GetBytes(cleartext);

        // Act: read it
        var info = Type1FontReader.Read(data, null);

        // Assert: the encoding as expected, and the defect described
        Assert.Equal(expectEncoding, info.Encoding is not null);
        Assert.Null(info.FontMatrix);
        if (!cleartext.EndsWith("/A put", StringComparison.Ordinal))
        {
            Assert.NotEmpty(info.Warnings);
        }
    }

    /// <summary>
    ///     Proves that lexical errors are skipped one byte at a time, that reading stops after 100 of them and at an
    ///     unterminated string, and that no prefix of a valid program makes the reader throw.
    /// </summary>
    [Fact]
    public void Type1FontReader_Read_HostileData_NeverThrows()
    {
        // Arrange: stray closing parentheses before a definition, many more of them, and an unterminated string
        var fewErrors = Encoding.Latin1.GetBytes(") ) > /FontName /Survivor def");
        var manyErrors = Encoding.Latin1.GetBytes(new string(')', 500) + " /FontName /Unreached def");
        var unterminated = Encoding.Latin1.GetBytes("/FontName /First def (never closed /Encoding StandardEncoding def");
        var valid = Program(ArrayProgram);

        // Act: read each
        var few = Type1FontReader.Read(fewErrors, null);
        var many = Type1FontReader.Read(manyErrors, null);
        var cut = Type1FontReader.Read(unterminated, null);

        // Assert: the definition after a few errors is read; too many errors and the open string stop reading
        Assert.Equal("Survivor", few.FontName);
        Assert.Null(many.FontName);
        Assert.Contains(many.Warnings, warning => warning.Contains("too many", StringComparison.Ordinal));
        Assert.Equal("First", cut.FontName);
        Assert.Null(cut.Encoding);
        for (var length = 0; length <= valid.Length; length++)
        {
            _ = Type1FontReader.Read(valid[..length], length);
        }

        Assert.Throws<ArgumentNullException>(() => Type1FontReader.Read(null!, null));
    }

    /// <summary>
    ///     Proves that only the first 1 MiB of a long cleartext is read, with a warning.
    /// </summary>
    [Fact]
    public void Type1FontReader_Read_LongCleartext_Bounded()
    {
        // Arrange: 1 MiB of comment lines, then the font name
        const string line = "% padding comment line to fill the cleartext\n";
        var padding = string.Concat(Enumerable.Repeat(line, (Type1FontReader.MaxCleartextLength / line.Length) + 1));
        var data = Encoding.Latin1.GetBytes("/FontMatrix [0.001 0 0 0.001 0 0] def\n" + padding + "/FontName /Late def");

        // Act: read it
        var info = Type1FontReader.Read(data, null);

        // Assert: the late definition is beyond the bound
        Assert.NotNull(info.FontMatrix);
        Assert.Null(info.FontName);
        Assert.Contains(info.Warnings, warning => warning.Contains("1 MiB", StringComparison.Ordinal));
    }
}
