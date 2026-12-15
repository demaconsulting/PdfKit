using DemaConsulting.PdfKit.CJK;

namespace DemaConsulting.PdfKit.CJK.Tests;

/// <summary>
///     System tests of the PdfKitCjk system: CJK text that Core could not decode without the package is extracted from
///     synthetic documents that name a predefined CMap and carry no ToUnicode map.
/// </summary>
public partial class PdfKitCjkTests
{
    /// <summary>
    ///     Text with every kind of Japanese character: kanji, hiragana, katakana, and Latin letters and digits.
    /// </summary>
    private const string Japanese = "日本語のテキストABC123";

    /// <summary>
    ///     Simplified Chinese text.
    /// </summary>
    private const string SimplifiedChinese = "中文简体字符";

    /// <summary>
    ///     Traditional Chinese text.
    /// </summary>
    private const string TraditionalChinese = "漢字繁體字元";

    /// <summary>
    ///     Korean text.
    /// </summary>
    private const string Korean = "한국어 텍스트";

    /// <summary>
    ///     Proves that Japanese text in every predefined Japanese encoding extracts as the original Unicode text, for
    ///     CIDFontType0 and CIDFontType2 fonts, including a vertical CMap that uses its horizontal one.
    /// </summary>
    /// <param name="cmap">The predefined CMap's name.</param>
    /// <param name="encoding">The encoding of the shown bytes.</param>
    /// <param name="subtype">The CIDFont subtype.</param>
    [Theory]
    [InlineData("90ms-RKSJ-H", "932", "CIDFontType0")]
    [InlineData("90ms-RKSJ-H", "932", "CIDFontType2")]
    [InlineData("90ms-RKSJ-V", "932", "CIDFontType0")]
    [InlineData("90msp-RKSJ-H", "932", "CIDFontType2")]
    [InlineData("EUC-H", "51932", "CIDFontType0")]
    [InlineData("UniJIS-UCS2-H", "utf16be", "CIDFontType0")]
    [InlineData("UniJIS-UCS2-V", "utf16be", "CIDFontType2")]
    [InlineData("UniJIS-UTF16-H", "utf16be", "CIDFontType0")]
    [InlineData("UniJIS-UTF16-V", "utf16be", "CIDFontType2")]
    public void PdfKitCjk_ExtractText_Japanese_ExtractsUnicode(string cmap, string encoding, string subtype) =>
        AssertExtracts(cmap, "Japan1", subtype, encoding, Japanese);

    /// <summary>
    ///     Proves that Simplified Chinese text in the predefined GB encodings extracts as the original Unicode text.
    /// </summary>
    /// <param name="cmap">The predefined CMap's name.</param>
    /// <param name="encoding">The encoding of the shown bytes.</param>
    /// <param name="subtype">The CIDFont subtype.</param>
    [Theory]
    [InlineData("GB-EUC-H", "51936", "CIDFontType0")]
    [InlineData("GBpc-EUC-H", "51936", "CIDFontType2")]
    [InlineData("GBK-EUC-H", "936", "CIDFontType0")]
    [InlineData("GBKp-EUC-H", "936", "CIDFontType2")]
    [InlineData("GBK2K-H", "936", "CIDFontType0")]
    [InlineData("UniGB-UCS2-H", "utf16be", "CIDFontType0")]
    [InlineData("UniGB-UTF16-V", "utf16be", "CIDFontType2")]
    public void PdfKitCjk_ExtractText_SimplifiedChinese_ExtractsUnicode(string cmap, string encoding, string subtype) =>
        AssertExtracts(cmap, "GB1", subtype, encoding, SimplifiedChinese);

    /// <summary>
    ///     Proves that Traditional Chinese text in the predefined Big Five and Unicode encodings extracts as the original
    ///     Unicode text.
    /// </summary>
    /// <param name="cmap">The predefined CMap's name.</param>
    /// <param name="encoding">The encoding of the shown bytes.</param>
    /// <param name="subtype">The CIDFont subtype.</param>
    [Theory]
    [InlineData("B5pc-H", "950", "CIDFontType0")]
    [InlineData("ETen-B5-H", "950", "CIDFontType2")]
    [InlineData("ETenms-B5-V", "950", "CIDFontType0")]
    [InlineData("HKscs-B5-H", "950", "CIDFontType0")]
    [InlineData("UniCNS-UCS2-H", "utf16be", "CIDFontType0")]
    [InlineData("UniCNS-UTF16-H", "utf16be", "CIDFontType2")]
    public void PdfKitCjk_ExtractText_TraditionalChinese_ExtractsUnicode(string cmap, string encoding, string subtype) =>
        AssertExtracts(cmap, "CNS1", subtype, encoding, TraditionalChinese);

    /// <summary>
    ///     Proves that Korean text in the predefined KS C 5601, UHC, and Unicode encodings extracts as the original
    ///     Unicode text.
    /// </summary>
    /// <param name="cmap">The predefined CMap's name.</param>
    /// <param name="encoding">The encoding of the shown bytes.</param>
    /// <param name="subtype">The CIDFont subtype.</param>
    [Theory]
    [InlineData("KSC-EUC-H", "51949", "CIDFontType0")]
    [InlineData("KSCms-UHC-H", "949", "CIDFontType2")]
    [InlineData("KSCms-UHC-HW-H", "949", "CIDFontType0")]
    [InlineData("UniKS-UCS2-H", "utf16be", "CIDFontType0")]
    [InlineData("UniKS-UTF16-V", "utf16be", "CIDFontType2")]
    public void PdfKitCjk_ExtractText_Korean_ExtractsUnicode(string cmap, string encoding, string subtype) =>
        AssertExtracts(cmap, "Korea1", subtype, encoding, Korean);

    /// <summary>
    ///     Proves that a font with Identity-H encoding that belongs to an Adobe CJK character collection, whose codes
    ///     are therefore the collection's CIDs, extracts its text through the collection's CID to Unicode map.
    /// </summary>
    [Fact]
    public void PdfKitCjk_ExtractText_IdentityEncodingInAdobeCollection_UsesCidToUnicodeMap()
    {
        // Arrange: CIDs 843 and 845 of Adobe-Japan1 are the hiragana A and I, shown as two-byte Identity codes
        using var document = CjkTestFile.Open("/Identity-H", "Japan1", "CIDFontType0", [0x03, 0x4B, 0x03, 0x4D]);

        // Act: extract the text
        var text = CjkTestFile.Extract(document);

        // Assert: the hiragana A and I come out, and nothing is reported as unmapped
        Assert.Equal("あい", text.Text);
        Assert.Equal(0, text.Statistics.UnmappedGlyphCount);
    }

    /// <summary>
    ///     Proves that the font of a CJK predefined CMap reports no unmapped glyphs and no issues, so the loss that
    ///     Core reports without the package is gone, and that the letters have CIDs.
    /// </summary>
    [Fact]
    public void PdfKitCjk_ExtractText_PackageReferenced_ReportsNothingUnmapped()
    {
        // Arrange: the Japanese text in UniJIS-UCS2-H
        using var document = CjkTestFile.Open(
            "/UniJIS-UCS2-H", "Japan1", "CIDFontType0", CjkTestFile.Encode("utf16be", Japanese));

        // Act: extract the text
        var text = CjkTestFile.Extract(document);

        // Assert: every glyph is mapped, with its CID, and the page reports no issue
        Assert.Equal(0, text.Statistics.UnmappedGlyphCount);
        Assert.All(text.Letters, letter => Assert.True(letter.HasUnicode));
        Assert.All(text.Letters, letter => Assert.NotNull(letter.Cid));
        Assert.Empty(text.Issues);
    }

    /// <summary>
    ///     Proves that registering the package explicitly, as a trimmed application does, makes the CMaps available.
    /// </summary>
    [Fact]
    public void PdfKitCjk_Register_ExplicitRegistration_DecodesText()
    {
        // Arrange: a registry in the state of a new process, with the package registered explicitly
        PdfPredefinedCMaps.Reset();
        PdfKitCjk.Register();

        // Act: extract Korean text through a predefined CMap
        using var document = CjkTestFile.Open(
            "/KSCms-UHC-H", "Korea1", "CIDFontType2", CjkTestFile.Encode("949", Korean));
        var text = CjkTestFile.Extract(document);

        // Assert: the text is decoded, and the explicit registration is what made the provider available
        Assert.Equal(Korean, text.Text);
        Assert.True(PdfPredefinedCMaps.Unregister(PdfKitCjk.Provider));
        PdfKitCjk.Register();
    }

    /// <summary>
    ///     Proves that referencing the package is enough: without any registration, Core finds the package by itself
    ///     the first time a predefined CMap is needed.
    /// </summary>
    [Fact]
    public void PdfKitCjk_ExtractText_NoRegistration_PackageIsDiscovered()
    {
        // Arrange: a registry in the state of a new process, nothing registered
        PdfPredefinedCMaps.Reset();
        Assert.False(PdfPredefinedCMaps.Unregister(PdfKitCjk.Provider));

        // Act: extract Chinese text through a predefined CMap
        using var document = CjkTestFile.Open(
            "/GBK-EUC-H", "GB1", "CIDFontType0", CjkTestFile.Encode("936", SimplifiedChinese));
        var text = CjkTestFile.Extract(document);

        // Assert: the text is decoded, and the provider was registered by the discovery
        Assert.Equal(SimplifiedChinese, text.Text);
        Assert.True(PdfPredefinedCMaps.Unregister(PdfKitCjk.Provider));
        PdfKitCjk.Register();
    }

    /// <summary>
    ///     Proves that a predefined CMap the package does not carry is still reported as not available, without
    ///     suggesting the package that is already referenced.
    /// </summary>
    [Fact]
    public void PdfKitCjk_ExtractText_UnknownPredefinedCMap_ReportsNotAvailable()
    {
        // Arrange: a font that names a CMap neither Core nor the package has
        PdfKitCjk.Register();
        using var document = CjkTestFile.Open(
            "/UniJIS2004-UTF16-H", "Japan1", "CIDFontType0", CjkTestFile.Encode("utf16be", "日本"));

        // Act: extract the text
        var text = CjkTestFile.Extract(document);

        // Assert: the glyphs are unmapped, and the reason names the CMap without suggesting the package
        Assert.Equal(2, text.Statistics.UnmappedGlyphCount);
        var issue = Assert.Single(text.Issues, issue => issue.Kind == PdfIssueKind.UnmappedGlyphs);
        Assert.Contains("predefined CMap UniJIS2004-UTF16-H (character collection Adobe-Japan1) is not available", issue.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("reference", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves, through the public provider a consumer registers, that the data the package serves for every CMap it
    ///     lists is byte for byte the imported Adobe file recorded with its SHA-256 checksum, and that the two license
    ///     files, the provenance README, and the checksum list accompany the data.
    /// </summary>
    [Fact]
    public void PdfKitCjk_Data_ServedCMaps_MatchRecordedChecksumsWithLicensesAccompanying()
    {
        // Arrange: the recorded checksums of the imported files
        var folder = CjkTestFile.FindThirdPartyFolder();
        var checksums = File.ReadAllLines(Path.Join(folder, "SHA256SUMS"))
            .Select(line => line.Split("  ", 2))
            .ToDictionary(parts => parts[1], parts => parts[0], StringComparer.Ordinal);

        // Act: ask the package's provider for every CMap it lists
        var served = PdfKitCjk.CMapNames.ToDictionary(
            name => name,
            name => PdfKitCjk.Provider.TryGetCMap(name, out var data) ? data.ToArray() : null,
            StringComparer.Ordinal);

        // Assert: each is served, and its checksum is the recorded one of the file imported under that name
        Assert.Equal(PdfKitCjk.CMapNames.Count, served.Count);
        foreach (var (name, bytes) in served)
        {
            Assert.NotNull(bytes);
            var key = Path.GetRelativePath(folder, Directory.GetFiles(folder, name, SearchOption.AllDirectories).Single()).Replace('\\', '/');
            Assert.Equal(checksums[key], Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant());
        }

        // Assert: the license of each source, the provenance, and the checksums are there, and the checksums list the licenses
        Assert.True(File.Exists(Path.Join(folder, "README.md")));
        Assert.Contains("adobe-cmap-resources/LICENSE.md", checksums.Keys);
        Assert.Contains("adobe-mapping-resources-pdf/LICENSE.txt", checksums.Keys);
        Assert.All(checksums.Keys, key => Assert.True(File.Exists(Path.Join(folder, key)), key));
    }

    /// <summary>
    ///     Extracts the text of a document that shows text in an encoding and checks it is the original text.
    /// </summary>
    /// <param name="cmap">The predefined CMap's name.</param>
    /// <param name="ordering">The ordering of the CIDFont's character collection.</param>
    /// <param name="subtype">The CIDFont subtype.</param>
    /// <param name="encoding">The encoding of the shown bytes.</param>
    /// <param name="expected">The text.</param>
    private static void AssertExtracts(string cmap, string ordering, string subtype, string encoding, string expected)
    {
        // Arrange: a document showing the text in the CMap's encoding with a font that has no ToUnicode map
        using var document = CjkTestFile.Open($"/{cmap}", ordering, subtype, CjkTestFile.Encode(encoding, expected));

        // Act: extract the text of the page
        var text = CjkTestFile.Extract(document);

        // Assert: the original text comes back with nothing unmapped
        Assert.Equal(expected, text.Text);
        Assert.Equal(0, text.Statistics.UnmappedGlyphCount);
    }
}
