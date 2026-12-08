using System.Text;
using DemaConsulting.PdfKit.Fonts;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the StandardEncodings unit (StandardEncodings, StandardEncoding, and FontDataResources).
/// </summary>
/// <remarks>
///     WinAnsiEncoding is checked against the .NET Windows-1252 code page, an independent implementation of the same
///     character set; the built-in encodings are checked with small hand-written glyph name tables.
/// </remarks>
public class StandardEncodingsTests
{
    /// <summary>
    ///     The codes WinAnsiEncoding leaves undefined from 0x20 upward.
    /// </summary>
    private static readonly int[] UndefinedWinAnsiCodes = [0x7F, 0x81, 0x8D, 0x8F, 0x90, 0x9D];

    /// <summary>
    ///     Proves that every defined WinAnsiEncoding code is the code of the same character in Windows-1252.
    /// </summary>
    [Fact]
    public void StandardEncodings_WinAnsi_DefinedCodes_MatchWindows1252()
    {
        // Arrange: the .NET Windows-1252 code page as an independent oracle
        var windows1252 = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;
        var encoding = StandardEncodings.WinAnsi;

        // Act / Assert: each code from 0x20 that is not undefined maps back from its Windows-1252 character
        var defined = 0;
        for (var code = 0x20; code <= 0xFF; code++)
        {
            if (UndefinedWinAnsiCodes.Contains(code))
            {
                continue;
            }

            var character = windows1252.GetString([(byte)code])[0];
            Assert.True(encoding.TryGetCode(character, out var mapped), $"U+{(int)character:X4} is not mapped");
            Assert.Equal(code, mapped);
            Assert.NotNull(encoding.GetGlyphName(code));
            defined++;
        }

        // Assert: 95 ASCII, 27 Windows-1252, and 96 Latin-1 codes
        Assert.Equal(218, defined);
    }

    /// <summary>
    ///     Proves that the WinAnsiEncoding glyph names follow ISO 32000-2 Annex D where they differ from the
    ///     Adobe standard encoding, including the second codes of the space and hyphen glyphs.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="glyphName">The glyph name Annex D gives it.</param>
    [Theory]
    [InlineData(0x27, "quotesingle")]
    [InlineData(0x60, "grave")]
    [InlineData(0x80, "Euro")]
    [InlineData(0x93, "quotedblleft")]
    [InlineData(0x97, "emdash")]
    [InlineData(0x9F, "Ydieresis")]
    [InlineData(0xA0, "space")]
    [InlineData(0xAD, "hyphen")]
    [InlineData(0xE9, "eacute")]
    public void StandardEncodings_WinAnsi_GlyphNames_FollowAnnexD(int code, string glyphName)
    {
        // Act: look up the glyph name
        var name = StandardEncodings.WinAnsi.GetGlyphName(code);

        // Assert: the Annex D name
        Assert.Equal(glyphName, name);
    }

    /// <summary>
    ///     Proves that the undefined codes and the control characters have no glyph and no character encodes to
    ///     them.
    /// </summary>
    [Fact]
    public void StandardEncodings_WinAnsi_UndefinedCodes_AreNotMapped()
    {
        // Arrange: WinAnsiEncoding
        var encoding = StandardEncodings.WinAnsi;

        // Act / Assert: undefined codes have no glyph name, and their Unicode values do not encode
        foreach (var code in UndefinedWinAnsiCodes.Append(0x0A).Append(0x1F))
        {
            Assert.Null(encoding.GetGlyphName(code));
            Assert.False(encoding.TryGetCode(code, out _));
        }

        Assert.Null(encoding.GetGlyphName(-1));
        Assert.Null(encoding.GetGlyphName(256));
        Assert.False(encoding.TryGetCode(0x4E2D, out _));
    }

    /// <summary>
    ///     Proves that the Symbol encoding maps glyph names through the Adobe Glyph List and adds the Greek aliases.
    /// </summary>
    [Fact]
    public void StandardEncodings_CreateSymbol_GlyphListAndGreekAliases_MapToCodes()
    {
        // Arrange: Symbol's codes of five Greek glyphs
        var codeNames = new Dictionary<int, string>
        {
            [0x41] = "Alpha",
            [0x44] = "Delta",
            [0x57] = "Omega",
            [0x61] = "alpha",
            [0x6D] = "mu",
        };

        // Act: build the encoding
        var encoding = StandardEncodings.CreateSymbol(codeNames);

        // Assert: the Adobe Glyph List values and the Greek aliases reach the same codes
        Assert.Equal(0x41, Code(encoding, 0x0391));
        Assert.Equal(0x61, Code(encoding, 0x03B1));
        Assert.Equal(0x44, Code(encoding, 0x2206));
        Assert.Equal(0x44, Code(encoding, 0x0394));
        Assert.Equal(0x57, Code(encoding, 0x2126));
        Assert.Equal(0x57, Code(encoding, 0x03A9));
        Assert.Equal(0x6D, Code(encoding, 0x00B5));
        Assert.Equal(0x6D, Code(encoding, 0x03BC));
        Assert.Equal("Delta", encoding.GetGlyphName(0x44));
        Assert.False(encoding.TryGetCode('A', out _));
    }

    /// <summary>
    ///     Proves that the ZapfDingbats encoding maps dingbat names through the Zapf Dingbats list and the space
    ///     through the Adobe Glyph List.
    /// </summary>
    [Fact]
    public void StandardEncodings_CreateZapfDingbats_DingbatsAndSpace_MapToCodes()
    {
        // Arrange: ZapfDingbats' codes of the space and the first two dingbats
        var codeNames = new Dictionary<int, string> { [0x20] = "space", [0x21] = "a1", [0x22] = "a2" };

        // Act: build the encoding
        var encoding = StandardEncodings.CreateZapfDingbats(codeNames);

        // Assert: the space and the scissors dingbats encode
        Assert.Equal(0x20, Code(encoding, ' '));
        Assert.Equal(0x21, Code(encoding, 0x2701));
        Assert.Equal(0x22, Code(encoding, 0x2702));
    }

    /// <summary>
    ///     Proves that a character shown by two codes encodes to the lower code and that an alias of an unencoded
    ///     glyph is ignored.
    /// </summary>
    [Fact]
    public void StandardEncodings_CreateBuiltIn_DuplicateCharacterAndUnencodedAlias_LowestCodeWins()
    {
        // Arrange: the same glyph at two codes, a code outside the range, and an alias of a missing glyph
        var codeNames = new Dictionary<int, string> { [0x50] = "x", [0x40] = "x", [300] = "y" };

        // Act: build an encoding that maps every glyph to U+0078
        var encoding = StandardEncodings.CreateBuiltIn(codeNames, _ => 'x', [(0x2715, "missing")]);

        // Assert: the lower code wins, and the alias adds nothing
        Assert.Equal(0x40, Code(encoding, 'x'));
        Assert.False(encoding.TryGetCode(0x2715, out _));
    }

    /// <summary>
    ///     Proves that the glyph list parser skips comments, blank lines, and multi-character entries, and keeps
    ///     the first of duplicate names.
    /// </summary>
    [Fact]
    public void StandardEncodings_ParseGlyphList_CommentsSequencesAndDuplicates_KeepsSingleCharacters()
    {
        // Arrange: a small glyph list in the Adobe Glyph List format
        const string text = "# comment\n\nA;0041\r\nsequence;05D3 05B2\nA;0042\nEuro;20AC\n";

        // Act: parse it
        var glyphList = StandardEncodings.ParseGlyphList(text);

        // Assert: two single-character entries, the first A kept
        Assert.Equal(2, glyphList.Count);
        Assert.Equal(0x41, glyphList["A"]);
        Assert.Equal(0x20AC, glyphList["Euro"]);
    }

    /// <summary>
    ///     Proves that a malformed glyph list line is reported as malformed input.
    /// </summary>
    /// <param name="line">The malformed line.</param>
    [Theory]
    [InlineData("A0041")]
    [InlineData("A;00G1")]
    [InlineData(";0041")]
    [InlineData("A;")]
    public void StandardEncodings_ParseGlyphList_MalformedLine_ThrowsPdfFormatException(string line)
    {
        // Act / Assert: the line is rejected
        Assert.Throws<PdfFormatException>(() => StandardEncodings.ParseGlyphList("A;0041\n" + line));
    }

    /// <summary>
    ///     Proves that the embedded Adobe Glyph List and Zapf Dingbats list are read with their known entries.
    /// </summary>
    [Fact]
    public void StandardEncodings_GlyphLists_EmbeddedData_HoldKnownEntries()
    {
        // Act: read both embedded lists
        var adobe = StandardEncodings.AdobeGlyphList;
        var zapf = StandardEncodings.ZapfDingbatsGlyphList;

        // Assert: known entries and plausible sizes
        Assert.Equal(0x41, adobe["A"]);
        Assert.Equal(0x20AC, adobe["Euro"]);
        Assert.Equal(0x2206, adobe["Delta"]);
        Assert.True(adobe.Count > 4000);
        Assert.Equal(0x2701, zapf["a1"]);
        Assert.Equal(201, zapf.Count);
    }

    /// <summary>
    ///     Proves that Adobe's notice is embedded and read with its license paragraph.
    /// </summary>
    [Fact]
    public void FontDataResources_ReadText_AdobeNotice_ReturnsLicenseParagraph()
    {
        // Act: read the notice
        var notice = FontDataResources.ReadText(FontDataResources.AdobeNoticeFileName);

        // Assert: the paragraph that permits redistribution with the notice
        Assert.Contains("the AFM files are not distributed without this file", notice, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the AFM file of every standard font is embedded.
    /// </summary>
    /// <param name="fileName">The AFM file name.</param>
    [Theory]
    [InlineData("Helvetica.afm")]
    [InlineData("Helvetica-Bold.afm")]
    [InlineData("Helvetica-Oblique.afm")]
    [InlineData("Helvetica-BoldOblique.afm")]
    [InlineData("Times-Roman.afm")]
    [InlineData("Times-Bold.afm")]
    [InlineData("Times-Italic.afm")]
    [InlineData("Times-BoldItalic.afm")]
    [InlineData("Courier.afm")]
    [InlineData("Courier-Bold.afm")]
    [InlineData("Courier-Oblique.afm")]
    [InlineData("Courier-BoldOblique.afm")]
    [InlineData("Symbol.afm")]
    [InlineData("ZapfDingbats.afm")]
    public void FontDataResources_ReadText_EveryAfmFile_IsEmbedded(string fileName)
    {
        // Act: read the file
        var text = FontDataResources.ReadText(fileName);

        // Assert: an AFM file with Adobe's copyright retained
        Assert.StartsWith("StartFontMetrics 4.1", text, StringComparison.Ordinal);
        Assert.Contains("Adobe Systems Incorporated", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that asking for a file that is not embedded fails with an explanation.
    /// </summary>
    [Fact]
    public void FontDataResources_ReadText_UnknownFile_ThrowsInvalidOperationException()
    {
        // Act / Assert: no such resource
        Assert.Throws<InvalidOperationException>(() => FontDataResources.ReadText("Missing.afm"));
    }

    /// <summary>
    ///     Gets the code of a character, failing the test when the encoding does not cover it.
    /// </summary>
    /// <param name="encoding">The encoding.</param>
    /// <param name="codePoint">The Unicode scalar value.</param>
    /// <returns>The code.</returns>
    private static int Code(StandardEncoding encoding, int codePoint)
    {
        Assert.True(encoding.TryGetCode(codePoint, out var code), $"U+{codePoint:X4} is not mapped");
        return code;
    }
}
