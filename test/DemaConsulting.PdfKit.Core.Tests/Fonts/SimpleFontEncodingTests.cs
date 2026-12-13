using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the SimpleFontEncoding unit (SimpleFontEncoding and GlyphNames).
/// </summary>
/// <remarks>
///     The encodings are built from hand-made <c>/Encoding</c> values with the in-memory
///     <see cref="TestObjectResolver"/>; the base encodings and glyph lists come from the StandardEncodings unit, a
///     documented dependency. Expected characters are taken from ISO 32000-2 Annex D and the Adobe Glyph List.
/// </remarks>
public class SimpleFontEncodingTests
{
    /// <summary>
    ///     Builds an encoding with no default base, ZapfDingbats names, or producer conventions.
    /// </summary>
    /// <param name="encoding">The <c>/Encoding</c> value.</param>
    /// <param name="warnings">Receives the warnings.</param>
    /// <param name="defaultBase">The default base encoding.</param>
    /// <returns>The encoding.</returns>
    private static SimpleFontEncoding Create(PdfObject? encoding, List<string> warnings, StandardEncoding? defaultBase = null) =>
        SimpleFontEncoding.Create(encoding, new TestObjectResolver(), defaultBase, zapfDingbats: false, producerConventions: false, warnings);

    /// <summary>
    ///     Proves that each base encoding name selects its encoding: a spot code of StandardEncoding,
    ///     MacRomanEncoding, MacExpertEncoding, WinAnsiEncoding, and PDFDocEncoding decodes to its glyph and text.
    /// </summary>
    /// <param name="encodingName">The base encoding name.</param>
    /// <param name="code">The code.</param>
    /// <param name="glyphName">The glyph name Annex D gives the code.</param>
    /// <param name="text">The text of the glyph.</param>
    [Theory]
    [InlineData("StandardEncoding", 0x27, "quoteright", "\u2019")]
    [InlineData("StandardEncoding", 0xAE, "fi", "\uFB01")]
    [InlineData("MacRomanEncoding", 0x80, "Adieresis", "\u00C4")]
    [InlineData("MacRomanEncoding", 0xDB, "currency", "\u00A4")]
    [InlineData("MacExpertEncoding", 0x56, "ff", "\uFB00")]
    [InlineData("WinAnsiEncoding", 0x80, "Euro", "\u20AC")]
    [InlineData("WinAnsiEncoding", 0x41, "A", "A")]
    [InlineData("PDFDocEncoding", 0xA0, "Euro", "\u20AC")]
    [InlineData("PDFDocEncoding", 0x18, "breve", "\u02D8")]
    public void SimpleFontEncoding_Create_BaseEncodingName_SelectsEncoding(string encodingName, int code, string glyphName, string text)
    {
        // Arrange: an /Encoding naming the base encoding
        var warnings = new List<string>();

        // Act: build the encoding
        var encoding = Create(new PdfName(encodingName), warnings);

        // Assert: the code's glyph name and text, and the base encoding recorded
        Assert.Equal(glyphName, encoding.GetGlyphName(code));
        Assert.Equal(text, encoding.GetUnicode(code));
        Assert.Equal(encodingName, encoding.BaseEncodingName);
        Assert.Empty(warnings);
    }

    /// <summary>
    ///     Proves that /Differences renames codes over /BaseEncoding, an integer restarting the code count, and that
    ///     glyph names of every form decode to text.
    /// </summary>
    [Fact]
    public void SimpleFontEncoding_Create_Differences_RenameCodesOverBase()
    {
        // Arrange: WinAnsi with differences at 65-67 and 200-202, with a referenced name
        var resolver = new TestObjectResolver();
        var reference = resolver.Add(1, new PdfName("uni20AC"));
        var dictionary = new PdfDictionary
        {
            ["BaseEncoding"] = new PdfName("WinAnsiEncoding"),
            ["Differences"] = new PdfArray([
                new PdfInteger(65), new PdfName("Alpha"), new PdfName("f_f_i"), reference,
                new PdfInteger(200), new PdfName("a.sc"), new PdfName("u1F600"), new PdfName("unknownglyph")]),
        };
        var warnings = new List<string>();

        // Act: build the encoding
        var encoding = SimpleFontEncoding.Create(dictionary, resolver, null, false, false, warnings);

        // Assert: renamed codes, untouched codes, and the texts of every glyph-name form
        Assert.Equal(("Alpha", "\u0391"), (encoding.GetGlyphName(65), encoding.GetUnicode(65)));
        Assert.Equal("ffi", encoding.GetUnicode(66));
        Assert.Equal("\u20AC", encoding.GetUnicode(67));
        Assert.Equal("D", encoding.GetUnicode(68));
        Assert.Equal("a", encoding.GetUnicode(200));
        Assert.Equal("\U0001F600", encoding.GetUnicode(201));
        Assert.Equal(("unknownglyph", null), (encoding.GetGlyphName(202), encoding.GetUnicode(202)));
        Assert.True(encoding.HasDifferences);
        Assert.Empty(warnings);
    }

    /// <summary>
    ///     Proves that a /Differences glyph name longer than the limit is ignored with a warning, leaving the code its
    ///     base name, while the codes after it are still counted and named.
    /// </summary>
    [Fact]
    public void SimpleFontEncoding_Create_LongGlyphName_IgnoredWithWarning()
    {
        // Arrange: WinAnsi with a 256-character name at 65 and a 255-character name at 66
        var tooLong = new string('g', SimpleFontEncoding.MaxGlyphNameLength + 1);
        var atLimit = new string('h', SimpleFontEncoding.MaxGlyphNameLength);
        var dictionary = new PdfDictionary
        {
            ["BaseEncoding"] = new PdfName("WinAnsiEncoding"),
            ["Differences"] = new PdfArray([new PdfInteger(65), new PdfName(tooLong), new PdfName(atLimit)]),
        };
        var warnings = new List<string>();

        // Act: build the encoding
        var encoding = Create(dictionary, warnings);

        // Assert: code 65 keeps its base name, code 66 takes the name at the limit, and one warning names the limit
        Assert.Equal("A", encoding.GetGlyphName(65));
        Assert.Equal(atLimit, encoding.GetGlyphName(66));
        Assert.Contains("255", Assert.Single(warnings), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that without an explicit base the caller's default is used, both for an absent /Encoding and for a
    ///     dictionary without /BaseEncoding, and that no default leaves codes undefined.
    /// </summary>
    [Fact]
    public void SimpleFontEncoding_Create_NoExplicitBase_UsesDefault()
    {
        // Arrange: no /Encoding, a dictionary with only differences, and no default at all
        var warnings = new List<string>();
        var differencesOnly = new PdfDictionary { ["Differences"] = new PdfArray([new PdfInteger(66), new PdfName("Beta")]) };

        // Act: build the three encodings
        var absent = Create(null, warnings, StandardEncodings.Standard);
        var overDefault = Create(differencesOnly, warnings, StandardEncodings.Standard);
        var noBase = Create(null, warnings);

        // Assert: StandardEncoding's right single quotation mark at 0x27, the difference over it, and nothing without a default
        Assert.Equal(("quoteright", "BuiltIn"), (absent.GetGlyphName(0x27), absent.BaseEncodingName));
        Assert.Equal(("A", "\u0392"), (overDefault.GetUnicode(65), overDefault.GetUnicode(66)));
        Assert.Null(noBase.GetGlyphName(0x41));
        Assert.Null(noBase.BaseEncodingName);
        Assert.Empty(warnings);
    }

    /// <summary>
    ///     Proves that an unknown base encoding name, a non-name non-dictionary /Encoding, a name before any code,
    ///     codes outside 0 to 255, and elements of other types are reported and otherwise ignored.
    /// </summary>
    [Fact]
    public void SimpleFontEncoding_Create_MalformedEncoding_WarnsAndFallsBack()
    {
        // Arrange: an unknown base, and differences with a leading name, an out-of-range code, and a real number
        var dictionary = new PdfDictionary
        {
            ["BaseEncoding"] = new PdfName("NoSuchEncoding"),
            ["Differences"] = new PdfArray([
                new PdfName("lost"), new PdfInteger(255), new PdfName("ydieresis"), new PdfName("beyond"),
                new PdfReal(3.5), new PdfInteger(-4), new PdfName("negative")]),
        };
        var warnings = new List<string>();
        var integerWarnings = new List<string>();

        // Act: build the encodings
        var encoding = Create(dictionary, warnings, StandardEncodings.WinAnsi);
        var integerEncoding = Create(new PdfInteger(3), integerWarnings, StandardEncodings.WinAnsi);

        // Assert: the default base, the in-range difference, and one warning per kind of defect
        Assert.Equal("A", encoding.GetUnicode(0x41));
        Assert.Equal("\u00FF", encoding.GetUnicode(255));
        Assert.Null(encoding.GetGlyphName(256));
        Assert.Equal(3, warnings.Count);
        Assert.Equal("A", integerEncoding.GetUnicode(0x41));
        Assert.Single(integerWarnings);
    }

    /// <summary>
    ///     Proves the Adobe Glyph List algorithm: suffixes after a period are dropped, underscores join components,
    ///     multi-character entries, uniXXXX groups, and uXXXX[XX] names map, and invalid forms map to nothing.
    /// </summary>
    /// <param name="glyphName">The glyph name.</param>
    /// <param name="expected">The expected text, or null.</param>
    [Theory]
    [InlineData("A", "A")]
    [InlineData("Adieresis", "\u00C4")]
    [InlineData("a.sc", "a")]
    [InlineData("f_f_i", "ffi")]
    [InlineData("_f__i_", "fi")]
    [InlineData("__", null)]
    [InlineData("T_h.liga", "Th")]
    [InlineData("dalethatafpatah", "\u05D3\u05B2")]
    [InlineData("uni0041", "A")]
    [InlineData("uni00410042", "AB")]
    [InlineData("uni0066_uni0069", "fi")]
    [InlineData("u1F600", "\U0001F600")]
    [InlineData("u0041", "A")]
    [InlineData("uni004", null)]
    [InlineData("uni0061a", null)]
    [InlineData("uni00e9", null)]
    [InlineData("uniD800", null)]
    [InlineData("uD800", null)]
    [InlineData("u110000", null)]
    [InlineData(".notdef", null)]
    [InlineData("g41", null)]
    public void GlyphNames_ToUnicode_AdobeGlyphListAlgorithm(string glyphName, string? expected)
    {
        // Act: decode the name without producer conventions
        var text = GlyphNames.ToUnicode(glyphName, zapfDingbats: false, producerConventions: false);

        // Assert: the text the Adobe Glyph List Specification gives
        Assert.Equal(expected, text);
    }

    /// <summary>
    ///     Proves that mapping a single-component glyph name (the case of nearly every name of a font program, which
    ///     a new interpreter maps when it loads a font) does not allocate the delegates and iterators of a LINQ
    ///     chain: a regression test for the allocation each new interpreter paid for them.
    /// </summary>
    [Fact]
    public void GlyphNames_ToUnicode_SingleComponentName_AllocatesOnlyTheResult()
    {
        // Arrange: warm up the glyph list so that its one-time construction is not measured
        const int calls = 1000;
        GlyphNames.ToUnicode("A", zapfDingbats: false, producerConventions: false);

        // Act: map the name many times, measuring the bytes this thread allocates
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < calls; i++)
        {
            GlyphNames.ToUnicode("A", zapfDingbats: false, producerConventions: false);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // Assert: no more than the result string (at most 64 bytes) per call
        Assert.True(allocated < calls * 64L, $"Allocated {allocated} bytes for {calls} calls.");
    }

    /// <summary>
    ///     Proves the producer conventions gXX and cDD (decimal), applied only when allowed, for characters from 0x20
    ///     to 0xFF, and not to longer glyph-index names.
    /// </summary>
    /// <param name="glyphName">The glyph name.</param>
    /// <param name="expected">The expected text with the conventions, or null.</param>
    [Theory]
    [InlineData("g41", "A")]
    [InlineData("G4a", "J")]
    [InlineData("c65", "A")]
    [InlineData("C097", "a")]
    [InlineData("cid66", "B")]
    [InlineData("g1F", null)]
    [InlineData("c300", null)]
    [InlineData("g1234", null)]
    [InlineData("c6", null)]
    public void GlyphNames_ToUnicode_ProducerConventions(string glyphName, string? expected)
    {
        // Act: decode with and without the conventions
        var allowed = GlyphNames.ToUnicode(glyphName, zapfDingbats: false, producerConventions: true);
        var refused = GlyphNames.ToUnicode(glyphName, zapfDingbats: false, producerConventions: false);

        // Assert: only the allowed decoding uses the conventions
        Assert.Equal(expected, allowed);
        Assert.Null(refused);
    }

    /// <summary>
    ///     Proves that ZapfDingbats glyph names map through the ITC Zapf Dingbats Glyph List only for that font.
    /// </summary>
    [Fact]
    public void GlyphNames_ToUnicode_ZapfDingbatsNames_OnlyForZapfDingbats()
    {
        // Act / Assert: a1 is the scissors in ZapfDingbats and nothing elsewhere; space is in both
        Assert.Equal("\u2701", GlyphNames.ToUnicode("a1", zapfDingbats: true, producerConventions: false));
        Assert.Null(GlyphNames.ToUnicode("a1", zapfDingbats: false, producerConventions: false));
        Assert.Equal(" ", GlyphNames.ToUnicode("space", zapfDingbats: true, producerConventions: false));
    }

    /// <summary>
    ///     Proves that the Unicode space names the Adobe Glyph List lacks map to their characters, that the list's own
    ///     names are unchanged, and that the name written for such a character stays the uniXXXX form.
    /// </summary>
    /// <param name="glyphName">The glyph name.</param>
    /// <param name="expected">The expected text.</param>
    [Theory]
    [InlineData("thinspace", "\u2009")]
    [InlineData("hairspace", "\u200A")]
    [InlineData("sixperemspace", "\u2006")]
    [InlineData("figurespace", "\u2007")]
    [InlineData("punctuationspace", "\u2008")]
    [InlineData("emspace", "\u2003")]
    [InlineData("narrownobreakspace", "\u202F")]
    [InlineData("thinspace.alt", "\u2009")]
    [InlineData("enspace", "\u2002")]
    [InlineData("space", " ")]
    public void GlyphNames_ToUnicode_SupplementalSpaceNames_MapToUnicode(string glyphName, string expected)
    {
        // Act: decode the name, and name the thin space back
        var text = GlyphNames.ToUnicode(glyphName, zapfDingbats: false, producerConventions: false);

        // Assert: the character, and an unchanged reverse name
        Assert.Equal(expected, text);
        Assert.Equal("uni2009", GlyphNames.GetName(0x2009));
    }

    /// <summary>
    ///     Proves that a character's glyph name is its first Adobe Glyph List name, or a uniXXXX / uXXXXX name.
    /// </summary>
    [Fact]
    public void GlyphNames_GetName_AdobeGlyphListOrUniName()
    {
        // Act / Assert: listed characters, a BMP character the list lacks, and a supplementary character
        Assert.Equal("A", GlyphNames.GetName('A'));
        Assert.Equal("Euro", GlyphNames.GetName(0x20AC));
        Assert.Equal("uni4E2D", GlyphNames.GetName(0x4E2D));
        Assert.Equal("u1F600", GlyphNames.GetName(0x1F600));
    }
}
