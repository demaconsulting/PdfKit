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
    ///     Proves that the glyph list's multi-character entries are read as text, the first of duplicate names kept,
    ///     and that the embedded Adobe Glyph List holds its sequence entries.
    /// </summary>
    [Fact]
    public void StandardEncodings_ParseGlyphListSequences_MultiCharacterEntries_ReadAsText()
    {
        // Arrange: a small glyph list with single-character, sequence, and duplicate entries
        const string text = "# comment\nA;0041\nsequence;05D3 05B2\nsequence;0041 0042\nwide;0041 1F600\n";

        // Act: parse it, and read the embedded list's sequences
        var sequences = StandardEncodings.ParseGlyphListSequences(text);
        var embedded = StandardEncodings.AdobeGlyphListSequences;

        // Assert: only the sequences, the first duplicate kept, supplementary characters as surrogate pairs
        Assert.Equal(2, sequences.Count);
        Assert.Equal("\u05D3\u05B2", sequences["sequence"]);
        Assert.Equal("A\U0001F600", sequences["wide"]);
        Assert.Equal("\u05D3\u05B2", embedded["dalethatafpatah"]);
        Assert.Equal(81, embedded.Count);
        Assert.Throws<PdfFormatException>(() => StandardEncodings.ParseGlyphListSequences("bad;D800 0041"));
    }

    /// <summary>
    ///     Proves that StandardEncoding holds the 149 codes of the Helvetica AFM file, with the Adobe standard glyph
    ///     names where they differ from the other encodings.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="glyphName">The glyph name StandardEncoding gives it.</param>
    [Theory]
    [InlineData(0x27, "quoteright")]
    [InlineData(0x60, "quoteleft")]
    [InlineData(0xA4, "fraction")]
    [InlineData(0xAE, "fi")]
    [InlineData(0xE1, "AE")]
    [InlineData(0xFB, "germandbls")]
    public void StandardEncodings_Standard_KnownCodes_FollowAdobeStandardEncoding(int code, string glyphName)
    {
        // Act: read StandardEncoding
        var encoding = StandardEncodings.Standard;

        // Assert: the code's glyph name, and 149 defined codes in all
        Assert.Equal(glyphName, encoding.GetGlyphName(code));
        Assert.Equal(149, Enumerable.Range(0, 256).Count(index => encoding.GetGlyphName(index) is not null));
        Assert.Null(encoding.GetGlyphName(0x80));
    }

    /// <summary>
    ///     Proves spot codes of MacRomanEncoding from ISO 32000-2 Annex D, including the second space and the Symbol
    ///     characters of Mac OS Roman, and that the Apple logo code is undefined.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="glyphName">The glyph name, or null for an undefined code.</param>
    [Theory]
    [InlineData(0x27, "quotesingle")]
    [InlineData(0x80, "Adieresis")]
    [InlineData(0xA5, "bullet")]
    [InlineData(0xAD, "notequal")]
    [InlineData(0xCA, "space")]
    [InlineData(0xDB, "currency")]
    [InlineData(0xDE, "fi")]
    [InlineData(0xFF, "caron")]
    [InlineData(0xF0, null)]
    [InlineData(0x7F, null)]
    public void StandardEncodings_MacRoman_SpotCodes_FollowAnnexD(int code, string? glyphName)
    {
        // Act / Assert: the code's glyph name
        Assert.Equal(glyphName, StandardEncodings.MacRoman.GetGlyphName(code));
    }

    /// <summary>
    ///     Proves spot codes of MacExpertEncoding from ISO 32000-2 Annex D.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="glyphName">The glyph name, or null for an undefined code.</param>
    [Theory]
    [InlineData(0x21, "exclamsmall")]
    [InlineData(0x44, "Ethsmall")]
    [InlineData(0x56, "ff")]
    [InlineData(0x61, "Asmall")]
    [InlineData(0xCF, "OEsmall")]
    [InlineData(0xFB, "Ringsmall")]
    [InlineData(0x40, null)]
    public void StandardEncodings_MacExpert_SpotCodes_FollowAnnexD(int code, string? glyphName)
    {
        // Act / Assert: the code's glyph name
        Assert.Equal(glyphName, StandardEncodings.MacExpert.GetGlyphName(code));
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
    ///     Proves that every embedded font data file decompresses to exactly the bytes of the imported third-party
    ///     file, by comparing its SHA-256 checksum with the one recorded in <c>Fonts/thirdparty/README.md</c>.
    /// </summary>
    /// <param name="fileName">The file name.</param>
    /// <param name="sha256">The checksum recorded when the file was imported.</param>
    [Theory]
    [InlineData("Courier.afm", "31D72ADAD79910126B22A5579EC9E179EEE86674ECEBE3FCFF6F76916193AF0E")]
    [InlineData("Courier-Bold.afm", "B080C323E07CD956770B4988FE61C5213099ECF567DFB00860CBF50AB1D7E2C1")]
    [InlineData("Courier-BoldOblique.afm", "CE0EB54286C3DD853D5017C25E6BE684135A14A9E8FB18FCB18D1BD91A607CBC")]
    [InlineData("Courier-Oblique.afm", "BD1426E63D6C4D4378862713D4F71567D3FD0D34D41E11337CF5EA514CD56611")]
    [InlineData("Helvetica.afm", "DB772F2830FB6D000907791D8D26A12524D96943A9A739E520EE855C6B25C96F")]
    [InlineData("Helvetica-Bold.afm", "8B697881C8EE617A177F6F2E2BBC88570B9FD2B9F0E89ECFC0F5507878F988FC")]
    [InlineData("Helvetica-BoldOblique.afm", "526E4EEAA2B5D435CBB7CBA3FF42285A473CE132AA1CADDB39B48A52CC10AAF6")]
    [InlineData("Helvetica-Oblique.afm", "8556038366F9DA4AAD6D5782CE68AFDB96D6D7261DA64652F8B5E519110DD91B")]
    [InlineData("Symbol.afm", "3F951AA17AF8CB4AA1E1288C6B9BAA8A30D3E990EBDBE8CF9A3D5ACABCB9F771")]
    [InlineData("Times-Bold.afm", "7104E6AF62C53F029013FB0641A81E31C98589C8F27B5EA6289B25B092C74321")]
    [InlineData("Times-BoldItalic.afm", "A7358E772726E91AA87015A001563926AD33DC5A7B2EEA9680B34CC78ABA385C")]
    [InlineData("Times-Italic.afm", "6CAE69B92329193FD85082F0C89AD7A318DF8FB5C939D7EFE5343F88AB09473C")]
    [InlineData("Times-Roman.afm", "86136B527A5ACEE0C3283D56A6B68FC6A3D60982EB3BB0FB6CC54E83ECC8D77A")]
    [InlineData("ZapfDingbats.afm", "66E3A6B7D19C2A87E374EABC92A84F86D00884EC242F6AD3253999C408C56A40")]
    [InlineData("MustRead.html", "B226BFC00E1B8B8A80C7B3CFBBC322D13B4B0401F94CDEAFDD93B2210AD802EB")]
    [InlineData("glyphlist.txt", "A3B2F61CED9F3644CC0D4ECDE5C59DF34CA286C689D9484A43A710A81C466789")]
    [InlineData("zapfdingbats.txt", "F6394E3CB8A447E84A1DAD75D4BAAF2AA7F45DC104FAF369F4720E1A774EF2DC")]
    public void FontDataResources_ReadBytes_EveryFile_MatchesProvenanceChecksum(string fileName, string sha256)
    {
        // Act: decompress the file and hash it
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(FontDataResources.ReadBytes(fileName)));

        // Assert: byte for byte the imported file
        Assert.Equal(sha256, hash);
    }

    /// <summary>
    ///     Proves that every font data file is embedded as gzip data, smaller than the file it restores.
    /// </summary>
    [Fact]
    public void FontDataResources_Resources_EveryFile_StoredCompressed()
    {
        // Arrange: the library's font data resources
        var assembly = typeof(FontDataResources).Assembly;
        var names = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(FontDataResources.ResourcePrefix, StringComparison.Ordinal))
            .ToList();

        // Act / Assert: 17 files, each named with the gzip suffix, starting with the gzip signature, and smaller
        // than its content
        Assert.Equal(17, names.Count);
        Assert.All(names, name =>
        {
            Assert.EndsWith(FontDataResources.ResourceSuffix, name, StringComparison.Ordinal);
            using var stream = assembly.GetManifestResourceStream(name)!;
            var header = new byte[2];
            stream.ReadExactly(header);
            Assert.Equal([0x1F, 0x8B], header);
            var fileName = name[FontDataResources.ResourcePrefix.Length..^FontDataResources.ResourceSuffix.Length];
            Assert.True(stream.Length < FontDataResources.ReadBytes(fileName).Length, name);
        });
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
