using DemaConsulting.PdfKit.Fonts;
using static DemaConsulting.PdfKit.Core.Tests.TestSupport.SyntheticFontBuilder;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the CffFontReader unit (<see cref="CffFontReader"/> and <see cref="CffStandardStrings"/>).
/// </summary>
/// <remarks>
///     The programs are built byte by byte with <see cref="TestSupport.SyntheticFontBuilder.CffProgram"/> and its
///     charset, encoding, and real-number helpers, so every SID, CID, code, and offset is visible in the test. The
///     standard encodings are a documented dependency and are used for real; nothing is mocked.
/// </remarks>
public class CffFontReaderTests
{
    /// <summary>The SID of <c>space</c>.</summary>
    private const int SpaceSid = 1;

    /// <summary>The SID of <c>A</c>.</summary>
    private const int ASid = 34;

    /// <summary>The SID of <c>B</c>.</summary>
    private const int BSid = 35;

    /// <summary>The SID of <c>a</c>.</summary>
    private const int LowerASid = 66;

    /// <summary>
    ///     Reads a program, failing the test when it is unusable.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="warnings">Receives the warnings.</param>
    /// <returns>The program.</returns>
    private static CffFontReader ReadUsable(byte[] data, List<string>? warnings = null)
    {
        var program = CffFontReader.Read(data, warnings ?? []);
        Assert.NotNull(program);
        return program;
    }

    /// <summary>
    ///     Proves that the standard strings are indexed by SID: SID 0 is <c>.notdef</c>, SID 390 is <c>Semibold</c>,
    ///     and SIDs outside 0 to 390 are not standard strings.
    /// </summary>
    [Fact]
    public void CffFontReader_StandardStrings_IndexedBySid()
    {
        // Act / Assert: spot values across the table and both ends
        Assert.Equal(391, CffStandardStrings.Count);
        Assert.Equal(".notdef", CffStandardStrings.Get(0));
        Assert.Equal("A", CffStandardStrings.Get(ASid));
        Assert.Equal("a", CffStandardStrings.Get(LowerASid));
        Assert.Equal("zcaron", CffStandardStrings.Get(228));
        Assert.Equal("Semibold", CffStandardStrings.Get(390));
        Assert.Null(CffStandardStrings.Get(391));
        Assert.Null(CffStandardStrings.Get(-1));
    }

    /// <summary>
    ///     Proves that a program without charset and encoding entries uses the ISOAdobe charset (glyph i has SID i)
    ///     and the Standard encoding, whose codes select glyphs by name, and reports its name and glyph count.
    /// </summary>
    [Fact]
    public void CffFontReader_Read_PredefinedCharsetAndStandardEncoding_MapsByName()
    {
        // Arrange: four glyphs, named by the ISOAdobe charset after SIDs 0 to 3
        var data = CffProgram(4, fontName: "ABCDEF+Test");

        // Act: read the program
        var program = ReadUsable(data);

        // Assert: name, count, the charset names, and the Standard encoding over them
        Assert.Equal(("ABCDEF+Test", 4, false, true), (program.FontName, program.GlyphCount, program.IsCidKeyed, program.HasCharset));
        Assert.Equal(("space", "quotedbl", null), (program.GetGlyphName(1), program.GetGlyphName(3), program.GetGlyphName(4)));
        Assert.Equal(2, program.GetGlyphId("exclam"));
        Assert.Null(program.GetGlyphId("A"));
        Assert.Equal((1, 2, 0), (program.GetBuiltInGlyphId(0x20), program.GetBuiltInGlyphId(0x21), program.GetBuiltInGlyphId(0x41)));
        Assert.Equal("A", program.BuiltInEncoding!.GetGlyphName(0x41));
        Assert.Null(program.FontMatrix);
    }

    /// <summary>
    ///     Proves that charsets in formats 0, 1, and 2 name glyphs by standard strings and by String INDEX entries
    ///     (SIDs from 391).
    /// </summary>
    /// <param name="format">The charset format.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CffFontReader_Read_CustomCharsetFormats_NameGlyphs(int format)
    {
        // Arrange: glyphs 1-2 are A and B; glyphs 3-4 are the custom strings "alpha" and "beta" (SIDs 391 and 392)
        var charset = format == 0
            ? CffCharsetFormat0(ASid, BSid, 391, 392)
            : CffCharsetRanges(format, (ASid, 1), (391, 1));
        var data = CffProgram(5, charset: charset, strings: ["alpha", "beta"]);

        // Act: read the program
        var program = ReadUsable(data);

        // Assert: every glyph's name and the reverse lookup
        Assert.Equal(
            (".notdef", "A", "B", "alpha", "beta"),
            (program.GetGlyphName(0), program.GetGlyphName(1), program.GetGlyphName(2), program.GetGlyphName(3), program.GetGlyphName(4)));
        Assert.Equal((2, 4), (program.GetGlyphId("B"), program.GetGlyphId("beta")));
    }

    /// <summary>
    ///     Proves that a custom format 0 encoding gives codes to glyphs from GID 1 and that its supplements give
    ///     further codes to glyphs named by SID.
    /// </summary>
    [Fact]
    public void CffFontReader_Read_EncodingFormat0WithSupplements_MapsCodes()
    {
        // Arrange: glyphs A and B at codes 0x61 and 0x62, and a supplement code 0x41 for B
        var data = CffProgram(
            3,
            charset: CffCharsetFormat0(ASid, BSid),
            encoding: CffEncodingFormat0([0x61, 0x62], [(0x41, BSid)]));

        // Act: read the program
        var program = ReadUsable(data);

        // Assert: the encoded glyphs and names; other codes select nothing
        Assert.Equal((1, 2, 2, 0), (program.GetBuiltInGlyphId(0x61), program.GetBuiltInGlyphId(0x62), program.GetBuiltInGlyphId(0x41), program.GetBuiltInGlyphId(0x20)));
        var encoding = program.BuiltInEncoding!;
        Assert.Equal(("A", "B", "B", null), (encoding.GetGlyphName(0x61), encoding.GetGlyphName(0x62), encoding.GetGlyphName(0x41), encoding.GetGlyphName(0x20)));
    }

    /// <summary>
    ///     Proves that a custom format 1 encoding gives consecutive codes of each range to consecutive glyphs.
    /// </summary>
    [Fact]
    public void CffFontReader_Read_EncodingFormat1_MapsRanges()
    {
        // Arrange: three glyphs named a, b, c; codes 0x30-0x31 for glyphs 1-2 and 0x40 for glyph 3
        var data = CffProgram(
            4,
            charset: CffCharsetRanges(1, (LowerASid, 2)),
            encoding: CffEncodingFormat1([(0x30, 1), (0x40, 0)]));

        // Act: read the program
        var program = ReadUsable(data);

        // Assert: each range's codes select its glyphs
        Assert.Equal((1, 2, 3, 0), (program.GetBuiltInGlyphId(0x30), program.GetBuiltInGlyphId(0x31), program.GetBuiltInGlyphId(0x40), program.GetBuiltInGlyphId(0x32)));
        Assert.Equal("c", program.BuiltInEncoding!.GetGlyphName(0x40));
    }

    /// <summary>
    ///     Proves that the predefined Expert and ExpertSubset charsets and the predefined Expert encoding are
    ///     reported as unsupported, leaving the names or the encoding unknown.
    /// </summary>
    [Fact]
    public void CffFontReader_Read_ExpertCharsetAndEncoding_Unsupported()
    {
        // Arrange: a program with the Expert charset, and one with the Expert encoding
        var charsetWarnings = new List<string>();
        var encodingWarnings = new List<string>();

        // Act: read both
        var expertCharset = ReadUsable(CffProgram(3, charsetId: 1), charsetWarnings);
        var expertSubset = ReadUsable(CffProgram(3, charsetId: 2));
        var expertEncoding = ReadUsable(CffProgram(3, encodingId: 1), encodingWarnings);

        // Assert: no names, no built-in encoding, and a warning for each
        Assert.False(expertCharset.HasCharset);
        Assert.False(expertSubset.HasCharset);
        Assert.Null(expertCharset.GetGlyphName(1));
        Assert.Contains(charsetWarnings, warning => warning.Contains("Expert", StringComparison.Ordinal));
        Assert.Null(expertEncoding.BuiltInEncoding);
        Assert.Equal(0, expertEncoding.GetBuiltInGlyphId(0x20));
        Assert.Contains(encodingWarnings, warning => warning.Contains("Expert", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a CID-keyed program (ROS first in its Top DICT) maps CIDs to glyphs through its charset, giving
    ///     glyph 0 for CIDs it lacks, and has no glyph names or encoding.
    /// </summary>
    /// <param name="format">The charset format.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void CffFontReader_Read_CidKeyed_MapsCidsThroughCharset(int format)
    {
        // Arrange: glyphs 1-3 have CIDs 100-102
        var charset = format == 0 ? CffCharsetFormat0(100, 101, 102) : CffCharsetRanges(2, (100, 2));
        var data = CffProgram(4, charset: charset, cidKeyed: true);

        // Act: read the program
        var program = ReadUsable(data);

        // Assert: CIDs to glyphs, glyph 0 for others, and no names or encoding
        Assert.True(program.IsCidKeyed);
        Assert.Equal((1, 2, 3, 0, 0), (program.GetGlyphIdForCid(100), program.GetGlyphIdForCid(101), program.GetGlyphIdForCid(102), program.GetGlyphIdForCid(5), program.GetGlyphIdForCid(0)));
        Assert.Null(program.GetGlyphName(1));
        Assert.Null(program.GetGlyphId("A"));
        Assert.Null(program.BuiltInEncoding);
    }

    /// <summary>
    ///     Proves that the Top DICT's font matrix is read from real-number operands, including exponents and signs.
    /// </summary>
    [Fact]
    public void CffFontReader_Read_FontMatrix_ReadsRealNumbers()
    {
        // Arrange: a matrix [0.0005 0 -0.25 1E-3 12.5 0]
        var data = CffProgram(2, fontMatrix: CffReals("0.0005", "0", "-0.25", "1E-3", "12.5", "0"));

        // Act: read the program
        var program = ReadUsable(data);

        // Assert: the six numbers
        Assert.Equal(new[] { 0.0005, 0, -0.25, 0.001, 12.5, 0 }, program.FontMatrix);
    }

    /// <summary>
    ///     Proves that a matrix that is not six numbers, a charset or encoding outside the program, and an unknown
    ///     charset format leave those parts unknown with warnings, while the rest of the program stays usable.
    /// </summary>
    [Fact]
    public void CffFontReader_Read_MalformedParts_IgnoredWithWarnings()
    {
        // Arrange: a five-number matrix, and offsets past the end of the program
        var warnings = new List<string>();
        var shortMatrix = CffProgram(2, fontMatrix: CffReals("1", "0", "0", "1", "0"));
        var outsideCharset = CffProgram(3, charsetId: 60_000);
        var outsideEncoding = CffProgram(3, encodingId: 60_000);
        var unknownFormat = CffProgram(3, charset: [7, 0, 34]);

        // Act: read each
        var matrix = ReadUsable(shortMatrix, warnings);
        var charset = ReadUsable(outsideCharset, warnings);
        var encoding = ReadUsable(outsideEncoding, warnings);
        var format = ReadUsable(unknownFormat, warnings);

        // Assert: the damaged parts are unknown, one warning each
        Assert.Null(matrix.FontMatrix);
        Assert.False(charset.HasCharset);
        Assert.Null(encoding.BuiltInEncoding);
        Assert.True(encoding.HasCharset);
        Assert.False(format.HasCharset);
        Assert.Equal(4, warnings.Count);
    }

    /// <summary>
    ///     Proves that a CharStrings INDEX cut short after its count makes the glyph count unusable (0, with a
    ///     warning) and maps nothing, rather than trusting the count.
    /// </summary>
    [Fact]
    public void CffFontReader_Read_TruncatedCharStringsIndex_GlyphCountZeroWithWarning()
    {
        // Arrange: a program whose last glyph program is cut off
        var truncated = CffProgram(3)[..^1];
        var warnings = new List<string>();

        // Act: read it
        var program = ReadUsable(truncated, warnings);

        // Assert: no glyphs and no charset, with a warning about the INDEX
        Assert.Equal(0, program.GlyphCount);
        Assert.False(program.HasCharset);
        Assert.Contains(warnings, warning => warning.Contains("CharStrings", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a glyph whose charstring is only the end operator is empty, that a glyph outside the font and a
    ///     program whose CharStrings INDEX cannot be read have no empty glyph, and that the answer is repeatable (the
    ///     INDEX is read once).
    /// </summary>
    [Fact]
    public void CffFontReader_IsCharStringEmpty_EndOnlyCharstrings_EmptyOthersNot()
    {
        // Arrange: three glyphs whose charstrings are the end operator, and a program with a truncated INDEX
        var program = ReadUsable(CffProgram(3));
        var truncated = ReadUsable(CffProgram(3)[..^1]);

        // Act / Assert: every glyph of the font is empty, asked twice; glyphs outside the font and a damaged INDEX are not
        Assert.True(program.IsCharStringEmpty(0));
        Assert.True(program.IsCharStringEmpty(2));
        Assert.True(program.IsCharStringEmpty(2));
        Assert.False(program.IsCharStringEmpty(3));
        Assert.False(program.IsCharStringEmpty(-1));
        Assert.False(truncated.IsCharStringEmpty(0));
    }

    /// <summary>
    ///     Proves that a CharStrings INDEX that cannot be read when first needed (the program bytes were damaged after
    ///     the structure was validated) is parsed once and remembered as failed: many glyph queries, also from several
    ///     threads, give the same answers without exceptions and without parsing again.
    /// </summary>
    [Fact]
    public void CffFontReader_IsCharStringEmpty_MalformedIndex_ParsedOnce()
    {
        // Arrange: two programs of three empty glyphs; the bytes of one are damaged after the read (its CharStrings
        // INDEX gets an invalid offset size) while its glyph count is already known
        var damagedBytes = CffProgram(3);
        var damaged = ReadUsable(damagedBytes);
        var index = damagedBytes.AsSpan().IndexOf(new byte[] { 0, 3, 1, 1, 2, 3, 4, 0x0E, 0x0E, 0x0E });
        Assert.True(index > 0);
        damagedBytes[index + 2] = 9;
        var sound = ReadUsable(CffProgram(3));
        Assert.Equal(3, damaged.GlyphCount);

        // Act: query every glyph many times, from several threads
        Parallel.For(0, 64, glyph =>
        {
            Assert.False(damaged.IsCharStringEmpty(glyph % 4));
            Assert.Equal(glyph % 4 < 3, sound.IsCharStringEmpty(glyph % 4));
        });

        // Assert: each INDEX was parsed once, the damaged one included, and later queries do not parse again
        Assert.Equal(1, damaged.CharStringParseCount);
        Assert.Equal(1, sound.CharStringParseCount);
        Assert.False(damaged.IsCharStringEmpty(0));
        Assert.Equal(1, damaged.CharStringParseCount);
    }

    /// <summary>
    ///     Proves that programs whose header, INDEXes, or Top DICT are unusable are reported as unusable with a
    ///     warning, and that no prefix of a valid program makes the reader throw.
    /// </summary>
    [Fact]
    public void CffFontReader_Read_HostilePrograms_NeverThrow()
    {
        // Arrange: a CFF2 header, decreasing INDEX offsets, a reserved DICT byte, and a valid program to truncate
        var valid = CffProgram(4, charset: CffCharsetFormat0(ASid, BSid, SpaceSid), encoding: CffEncodingFormat0([1, 2, 3]));
        var cff2 = (byte[])valid.Clone();
        cff2[0] = 2;
        var decreasing = (byte[])valid.Clone();
        decreasing[8] = 0;
        var reserved = CffProgram(2, fontMatrix: [255]);

        // Act / Assert: each unusable program is null with a warning
        foreach (var data in new[] { cff2, decreasing, reserved, Array.Empty<byte>() })
        {
            var warnings = new List<string>();
            Assert.Null(CffFontReader.Read(data, warnings));
            Assert.Single(warnings);
        }

        // Act / Assert: every truncation of the valid program reads or fails without throwing
        for (var length = 0; length < valid.Length; length++)
        {
            _ = CffFontReader.Read(valid.AsMemory(0, length), []);
        }

        Assert.Throws<ArgumentNullException>(() => CffFontReader.Read(valid, null!));
    }

    /// <summary>
    ///     Proves the bounds: a Top DICT operator with more than 48 operands keeps 48, and a font name longer than
    ///     255 bytes is cut to 255.
    /// </summary>
    [Fact]
    public void CffFontReader_Read_Limits_OperandsAndNamesBounded()
    {
        // Arrange: a FontMatrix entry with 60 operands, and a 300-character font name
        var operands = Enumerable.Repeat((byte)139, 60).ToArray();
        var data = CffProgram(2, fontMatrix: operands, fontName: new string('N', 300));
        var warnings = new List<string>();

        // Act: read the program
        var program = ReadUsable(data, warnings);

        // Assert: the oversized matrix is rejected (48 operands are not six numbers) and the name is cut
        Assert.Null(program.FontMatrix);
        Assert.Equal(255, program.FontName!.Length);
        Assert.Single(warnings);
    }
}
