using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Filters;
using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the PdfDocumentFont unit (PdfDocumentFont, its kinds, descriptor, program, and character code
///     types).
/// </summary>
/// <remarks>
///     Fonts are loaded from hand-built font dictionaries through the in-memory <see cref="TestObjectResolver"/>, so
///     every entry and its expected effect is visible in the test. The CMap parser, simple-font encodings, standard
///     encodings, and standard fonts are documented dependencies and are used for real.
/// </remarks>
[Collection(PredefinedCMapRegistry.CollectionName)]
public class PdfDocumentFontTests
{
    /// <summary>
    ///     A ToUnicode CMap program mapping codes 0x41 and 0x42 to text, wrapped in the usual boilerplate.
    /// </summary>
    private const string SimpleToUnicode =
        "/CIDInit /ProcSet findresource begin 12 dict begin begincmap\n" +
        "1 begincodespacerange <00> <FF> endcodespacerange\n" +
        "2 beginbfchar <41> <0058> <42> <00660066> endbfchar\n" +
        "endcmap CMapName currentdict /CMap defineresource pop end end";

    /// <summary>
    ///     Creates an unfiltered stream holding text.
    /// </summary>
    /// <param name="text">The stream data; each character one byte.</param>
    /// <param name="dictionary">The stream dictionary, or null for an empty one.</param>
    /// <returns>The stream.</returns>
    private static PdfStream TextStream(string text, PdfDictionary? dictionary = null) =>
        new(dictionary ?? [], Encoding.Latin1.GetBytes(text));

    /// <summary>
    ///     Creates an array of integers.
    /// </summary>
    /// <param name="values">The integers.</param>
    /// <returns>The array.</returns>
    private static PdfArray Integers(params long[] values) => [.. values.Select(value => (PdfObject)new PdfInteger(value))];

    /// <summary>
    ///     Creates a simple font dictionary.
    /// </summary>
    /// <param name="subtype">The font subtype.</param>
    /// <param name="baseFont">The base font name, or null for none.</param>
    /// <returns>The dictionary.</returns>
    private static PdfDictionary SimpleFont(string subtype, string? baseFont)
    {
        var dictionary = new PdfDictionary { ["Type"] = new PdfName("Font"), ["Subtype"] = new PdfName(subtype) };
        if (baseFont is not null)
        {
            dictionary["BaseFont"] = new PdfName(baseFont);
        }

        return dictionary;
    }

    /// <summary>
    ///     Creates a composite font dictionary over a CIDFont.
    /// </summary>
    /// <param name="encoding">The /Encoding value.</param>
    /// <param name="cidFont">The descendant CIDFont dictionary.</param>
    /// <returns>The Type0 font dictionary.</returns>
    private static PdfDictionary CompositeFont(PdfObject encoding, PdfDictionary cidFont) => new()
    {
        ["Type"] = new PdfName("Font"),
        ["Subtype"] = new PdfName("Type0"),
        ["BaseFont"] = new PdfName("ABCDEF+Test"),
        ["Encoding"] = encoding,
        ["DescendantFonts"] = new PdfArray([cidFont]),
    };

    /// <summary>
    ///     Creates a CIDFont dictionary.
    /// </summary>
    /// <param name="subtype">The CIDFont subtype.</param>
    /// <returns>The dictionary.</returns>
    private static PdfDictionary CidFont(string subtype) => new()
    {
        ["Type"] = new PdfName("Font"),
        ["Subtype"] = new PdfName(subtype),
        ["BaseFont"] = new PdfName("ABCDEF+Test"),
    };

    /// <summary>
    ///     Proves that each font subtype, and each descendant CIDFont subtype of a Type0 font, yields its kind.
    /// </summary>
    /// <param name="subtype">The font subtype.</param>
    /// <param name="cidSubtype">The descendant's subtype for a Type0 font, or null.</param>
    /// <param name="expected">The expected kind.</param>
    [Theory]
    [InlineData("Type1", null, PdfDocumentFontKind.Type1)]
    [InlineData("MMType1", null, PdfDocumentFontKind.MMType1)]
    [InlineData("TrueType", null, PdfDocumentFontKind.TrueType)]
    [InlineData("Type3", null, PdfDocumentFontKind.Type3)]
    [InlineData("Type0", "CIDFontType0", PdfDocumentFontKind.Type0CidFontType0)]
    [InlineData("Type0", "CIDFontType2", PdfDocumentFontKind.Type0CidFontType2)]
    [InlineData("Type0", "CIDFontType9", PdfDocumentFontKind.Unknown)]
    [InlineData("OpenType", null, PdfDocumentFontKind.Unknown)]
    public void PdfDocumentFont_Load_Subtypes_YieldKinds(string subtype, string? cidSubtype, PdfDocumentFontKind expected)
    {
        // Arrange: a font dictionary of the subtype
        var dictionary = cidSubtype is null
            ? SimpleFont(subtype, "Font")
            : CompositeFont(new PdfName("Identity-H"), CidFont(cidSubtype));

        // Act: load the font
        var font = PdfDocumentFont.Load(dictionary, new TestObjectResolver());

        // Assert: its kind, whether it is composite, and a warning for the unknown subtypes
        Assert.Equal(expected, font.Kind);
        Assert.Equal(subtype == "Type0", font.IsComposite);
        if (expected == PdfDocumentFontKind.Unknown)
        {
            Assert.NotEmpty(font.Issues);
        }

        Assert.Same(dictionary, font.Dictionary);
    }

    /// <summary>
    ///     Proves that a simple font reads one-byte codes, and that a Type0 font reads codes by its CMap: two bytes
    ///     for Identity-H, and one or two for an embedded CMap with mixed codespace ranges.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_ReadCodes_SimpleIdentityAndEmbeddedCMap()
    {
        // Arrange: a simple font, an Identity-H font, and a font with an embedded mixed-length CMap
        var resolver = new TestObjectResolver();
        var simple = PdfDocumentFont.Load(SimpleFont("Type1", "Helvetica"), resolver);
        var identity = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-H"), CidFont("CIDFontType2")), resolver);
        var cmap = TextStream("2 begincodespacerange <00> <7F> <8000> <FFFF> endcodespacerange 1 begincidrange <8000> <80FF> 500 endcidrange");
        var embedded = PdfDocumentFont.Load(CompositeFont(cmap, CidFont("CIDFontType0")), resolver);

        // Act: split strings into codes
        var simpleCodes = simple.ReadCodes([0x41, 0x00, 0xFF]);
        var identityCodes = identity.ReadCodes([0x00, 0x41, 0x12, 0x34, 0x56]);
        var embeddedCodes = embedded.ReadCodes([0x41, 0x80, 0x05, 0x42]);

        // Assert: the codes and lengths, a trailing odd byte as a one-byte code, and no code from no bytes
        Assert.Equal(new PdfCharacterCode[] { new(0x41, 1), new(0, 1), new(0xFF, 1) }, simpleCodes);
        Assert.Equal(new PdfCharacterCode[] { new(0x41, 2), new(0x1234, 2), new(0x56, 1) }, identityCodes);
        Assert.Equal(new PdfCharacterCode[] { new(0x41, 1), new(0x8005, 2), new(0x42, 1) }, embeddedCodes);
        Assert.Equal(505, embedded.GetCid(0x8005));
        Assert.Throws<ArgumentException>(() => simple.ReadCode([], out _));
        Assert.Empty(simple.ReadCodes([]));
    }

    /// <summary>
    ///     Proves that the ToUnicode CMap comes before the encoding, that codes it lacks fall back to the encoding's
    ///     glyph names, and that composite fonts without a ToUnicode CMap have no text.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetUnicode_ToUnicodeFirstThenEncoding()
    {
        // Arrange: a WinAnsi font whose ToUnicode CMap remaps A and B, and an Identity-H font without one
        var resolver = new TestObjectResolver();
        var dictionary = SimpleFont("TrueType", "Test");
        dictionary["Encoding"] = new PdfName("WinAnsiEncoding");
        dictionary["ToUnicode"] = resolver.Add(1, TextStream(SimpleToUnicode));
        var font = PdfDocumentFont.Load(dictionary, resolver);
        var composite = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-H"), CidFont("CIDFontType2")), resolver);

        // Act / Assert: the ToUnicode texts (one a ligature), the encoding's texts, and nothing for the composite
        Assert.Equal("X", font.GetUnicode(0x41));
        Assert.Equal("ff", font.GetUnicode(0x42));
        Assert.Equal("C", font.GetUnicode(0x43));
        Assert.Equal("\u20AC", font.GetUnicode(0x80));
        Assert.Equal("C", font.GetGlyphName(0x43));
        Assert.Null(composite.GetUnicode(0x0043));
        Assert.Null(composite.GetGlyphName(0x0043));
        Assert.Empty(font.Issues);
    }

    /// <summary>
    ///     Proves that a ToUnicode CMap with an empty destination gives its code no text and no fallback is used, and
    ///     that a CMap of only empty destinations is still honored rather than ignored.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetUnicode_EmptyToUnicodeDestination_SuppressesFallbacks()
    {
        // Arrange: WinAnsi fonts (code 0x41 is A by encoding) whose ToUnicode CMaps give 0x41 no text, one also mapping 0x42
        var resolver = new TestObjectResolver();
        var mixed = SimpleFont("TrueType", "Test");
        mixed["Encoding"] = new PdfName("WinAnsiEncoding");
        mixed["ToUnicode"] = resolver.Add(1, TextStream("1 beginbfchar <41> <> endbfchar 1 beginbfchar <42> <0058> endbfchar"));
        var onlyEmpty = SimpleFont("TrueType", "Test");
        onlyEmpty["Encoding"] = new PdfName("WinAnsiEncoding");
        onlyEmpty["ToUnicode"] = resolver.Add(2, TextStream("1 beginbfchar <41> <> endbfchar"));

        // Act
        var mixedFont = PdfDocumentFont.Load(mixed, resolver);
        var emptyFont = PdfDocumentFont.Load(onlyEmpty, resolver);

        // Assert: the suppressed code has no text, other codes still follow the CMap and then the encoding
        Assert.Null(mixedFont.GetUnicode(0x41));
        Assert.Equal("X", mixedFont.GetUnicode(0x42));
        Assert.Equal("C", mixedFont.GetUnicode(0x43));
        Assert.Null(emptyFont.GetUnicode(0x41));
        Assert.Equal("B", emptyFont.GetUnicode(0x42));
        Assert.Empty(emptyFont.Issues);

        // Assert: the map with a real mapping is a usable text source; the one of only empty destinations still
        // suppresses the fallbacks above but is not usable, because it maps nothing to text
        Assert.True(mixedFont.HasToUnicode);
        Assert.False(emptyFont.HasToUnicode);
    }

    /// <summary>
    ///     Proves that the reason codes of a font are unmapped is described for each kind of font: a simple font without
    ///     ToUnicode, a simple font whose ToUnicode lacks codes, a CID font without ToUnicode, and a CID font whose
    ///     predefined CMap is not available (named with its character collection).
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetUnmappedReason_Variants()
    {
        // Arrange: no provider of predefined CMaps is registered (the CJK package is not referenced), so the fonts of
        // the unavailable variants suggest it; the unavailable CMap's CIDFont names its character collection
        PdfPredefinedCMaps.Reset();
        var resolver = new TestObjectResolver();
        var simple = PdfDocumentFont.Load(SimpleFont("Type1", "Test"), resolver);
        var mapped = SimpleFont("Type1", "Test");
        mapped["ToUnicode"] = resolver.Add(1, TextStream(SimpleToUnicode));
        var withMap = PdfDocumentFont.Load(mapped, resolver);
        var identity = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-H"), CidFont("CIDFontType2")), resolver);
        var japan = CidFont("CIDFontType0");
        japan["CIDSystemInfo"] = new PdfDictionary
        {
            ["Registry"] = new PdfString("Adobe"u8.ToArray()),
            ["Ordering"] = new PdfString("Japan1"u8.ToArray()),
        };
        var unavailable = PdfDocumentFont.Load(CompositeFont(new PdfName("UniJIS-UCS2-H"), japan), resolver);
        var unnamed = PdfDocumentFont.Load(CompositeFont(new PdfName("UniKS-UCS2-H"), CidFont("CIDFontType0")), resolver);

        // Act / Assert: each reason is a stable sentence fragment that the issue message embeds
        Assert.Equal("no ToUnicode map, and the encoding gives no text for these codes", simple.GetUnmappedReason());
        Assert.Equal("the ToUnicode map has no entry for these codes, and the encoding gives no text for them", withMap.GetUnmappedReason());
        Assert.Equal("CID font without ToUnicode", identity.GetUnmappedReason());
        Assert.Equal(
            "CID font without ToUnicode; predefined CMap UniJIS-UCS2-H (character collection Adobe-Japan1) is not available; reference DemaConsulting.PdfKit.CJK",
            unavailable.GetUnmappedReason());
        Assert.Equal(
            "CID font without ToUnicode; predefined CMap UniKS-UCS2-H is not available; reference DemaConsulting.PdfKit.CJK",
            unnamed.GetUnmappedReason());
        Assert.NotEmpty(PdfDocumentFont.Fallback.GetUnmappedReason());
    }

    /// <summary>
    ///     Proves that a ToUnicode CMap stream naming a parent stream through /UseCMap inherits its mappings, and that
    ///     a cyclic /UseCMap chain is cut with a warning.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetUnicode_UseCMapParentAndCycle()
    {
        // Arrange: a ToUnicode stream using a parent stream, and a pair of streams using each other
        var resolver = new TestObjectResolver();
        var parentRef = resolver.Add(1, TextStream("1 beginbfchar <0043> <0063> endbfchar"));
        var child = TextStream("1 beginbfchar <0041> <0041> endbfchar", new PdfDictionary { ["UseCMap"] = parentRef });
        var withParent = SimpleFont("Type1", "Test");
        withParent["ToUnicode"] = child;
        var cycleA = new PdfDictionary();
        var cycleB = new PdfDictionary();
        var streamA = TextStream("1 beginbfchar <01> <0031> endbfchar", cycleA);
        var streamB = TextStream("1 beginbfchar <02> <0032> endbfchar", cycleB);
        cycleA["UseCMap"] = streamB;
        cycleB["UseCMap"] = streamA;
        var cyclic = SimpleFont("Type1", "Test");
        cyclic["ToUnicode"] = streamA;

        // Act: load both fonts
        var font = PdfDocumentFont.Load(withParent, resolver);
        var cycleFont = PdfDocumentFont.Load(cyclic, resolver);

        // Assert: the child's and the parent's mappings, and the cycle cut after one level with a warning
        Assert.Equal(("A", "c"), (font.GetUnicode(0x41), font.GetUnicode(0x43)));
        Assert.Equal(("1", "2"), (cycleFont.GetUnicode(1), cycleFont.GetUnicode(2)));
        Assert.Contains(cycleFont.Issues, issue => issue.Message.Contains("usecmap", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the glyph-name producer conventions decode only fonts without a ToUnicode CMap.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetUnicode_ProducerConventionsWithoutToUnicodeOnly()
    {
        // Arrange: two fonts naming code 1 g41, one with a ToUnicode CMap that does not map it
        var resolver = new TestObjectResolver();
        var encoding = new PdfDictionary { ["Differences"] = new PdfArray([new PdfInteger(1), new PdfName("g41")]) };
        var plain = SimpleFont("Type1", "Test");
        plain["Encoding"] = encoding;
        var mapped = SimpleFont("Type1", "Test");
        mapped["Encoding"] = encoding;
        mapped["ToUnicode"] = TextStream(SimpleToUnicode);

        // Act: load both fonts
        var plainFont = PdfDocumentFont.Load(plain, resolver);
        var mappedFont = PdfDocumentFont.Load(mapped, resolver);

        // Assert: g41 is A only for the font without a ToUnicode CMap
        Assert.Equal("A", plainFont.GetUnicode(1));
        Assert.Null(mappedFont.GetUnicode(1));
    }

    /// <summary>
    ///     Proves the default base encodings: StandardEncoding for Type 1, WinAnsiEncoding for nonsymbolic
    ///     TrueType, the AFM encodings of Symbol and ZapfDingbats, and none for other symbolic fonts.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetUnicode_DefaultBaseEncodings()
    {
        // Arrange: fonts without /Encoding of each kind
        var resolver = new TestObjectResolver();
        var type1 = PdfDocumentFont.Load(SimpleFont("Type1", "Helvetica"), resolver);
        var trueType = PdfDocumentFont.Load(SimpleFont("TrueType", "Verdana"), resolver);
        var symbol = PdfDocumentFont.Load(SimpleFont("Type1", "Symbol"), resolver);
        var dingbats = PdfDocumentFont.Load(SimpleFont("Type1", "ZapfDingbats"), resolver);
        var symbolicDictionary = SimpleFont("TrueType", "Wingdings");
        symbolicDictionary["FontDescriptor"] = new PdfDictionary { ["Flags"] = new PdfInteger(4) };
        var symbolic = PdfDocumentFont.Load(symbolicDictionary, resolver);

        // Act / Assert: the right single quotation mark at 0x27 in StandardEncoding, the apostrophe in WinAnsiEncoding
        Assert.Equal("\u2019", type1.GetUnicode(0x27));
        Assert.Equal("'", trueType.GetUnicode(0x27));

        // Act / Assert: Symbol's alpha, ZapfDingbats's scissors, and nothing for the symbolic TrueType font
        Assert.Equal("\u03B1", symbol.GetUnicode(0x61));
        Assert.Equal("\u2701", dingbats.GetUnicode(0x21));
        Assert.True(symbol.IsSymbolic);
        Assert.True(symbolic.IsSymbolic);
        Assert.Null(symbolic.GetUnicode(0x41));
    }

    /// <summary>
    ///     Proves the CIDs of composite fonts: Identity, embedded CMaps with unmatched codes at CID 0, and no CIDs
    ///     for an unsupported predefined CMap (with a warning) or a simple font.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetCid_IdentityEmbeddedAndUnsupported()
    {
        // Arrange: Identity-V, an embedded CMap, an unsupported CJK CMap, and a simple font
        var resolver = new TestObjectResolver();
        var vertical = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-V"), CidFont("CIDFontType0")), resolver);
        var cmap = TextStream("1 begincodespacerange <0000> <00FF> endcodespacerange 1 begincidchar <0010> 77 endcidchar");
        var embedded = PdfDocumentFont.Load(CompositeFont(cmap, CidFont("CIDFontType2")), resolver);
        var cjk = PdfDocumentFont.Load(CompositeFont(new PdfName("UniGB-UCS2-H"), CidFont("CIDFontType0")), resolver);
        var simple = PdfDocumentFont.Load(SimpleFont("Type1", "Helvetica"), resolver);

        // Act / Assert: the CIDs, the writing modes, and the warning for the unsupported CMap
        Assert.Equal(0x1234, vertical.GetCid(0x1234));
        Assert.True(vertical.IsVertical);
        Assert.Equal((77, 0), (embedded.GetCid(0x0010), embedded.GetCid(0x0011)));
        Assert.False(embedded.IsVertical);
        Assert.Null(cjk.GetCid(0x1234));
        Assert.Equal(2, cjk.ReadCodes([0x12, 0x34]).Single().Length);
        Assert.Contains(cjk.Issues, issue => issue.Message.Contains("UniGB-UCS2-H", StringComparison.Ordinal) && issue.Code == PdfErrorCodes.FontCMapUnavailable);
        Assert.Null(simple.GetCid(0x41));
    }

    /// <summary>
    ///     Proves the glyph IDs: a CIDToGIDMap stream (with CIDs past its end at glyph 0), Identity, the CID for
    ///     CIDFontType0 fonts, and none for simple fonts.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetGlyphId_CidToGidMapIdentityAndSimple()
    {
        // Arrange: a CIDToGIDMap stream mapping CIDs 0-2 to glyphs 0, 7, 0x0102, and fonts without a map
        var resolver = new TestObjectResolver();
        var mappedCidFont = CidFont("CIDFontType2");
        mappedCidFont["CIDToGIDMap"] = new PdfStream([], new byte[] { 0, 0, 0, 7, 1, 2, 9 });
        var mapped = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-H"), mappedCidFont), resolver);
        var identityCidFont = CidFont("CIDFontType2");
        identityCidFont["CIDToGIDMap"] = new PdfName("Identity");
        var identity = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-H"), identityCidFont), resolver);
        var cff = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-H"), CidFont("CIDFontType0")), resolver);
        var simple = PdfDocumentFont.Load(SimpleFont("TrueType", "Test"), resolver);

        // Act / Assert: mapped glyphs, glyph 0 past the end, identity glyphs, and none for the simple font
        Assert.Equal((7, 0x0102, 0), (mapped.GetGlyphId(1), mapped.GetGlyphId(2), mapped.GetGlyphId(3)));
        Assert.Equal(300, identity.GetGlyphId(300));
        Assert.Equal(300, cff.GetGlyphId(300));
        Assert.Null(simple.GetGlyphId(0x41));
    }

    /// <summary>
    ///     Proves the simple-font width rules: /Widths from /FirstChar to /LastChar, the descriptor's /MissingWidth
    ///     elsewhere, and a warning for entries that are not numbers.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetWidth_SimpleWidthsAndMissingWidth()
    {
        // Arrange: widths for codes 65-67 (the third not a number, the fourth past /LastChar) and a missing width
        var resolver = new TestObjectResolver();
        var dictionary = SimpleFont("TrueType", "Test");
        dictionary["FirstChar"] = new PdfInteger(65);
        dictionary["LastChar"] = new PdfInteger(67);
        dictionary["Widths"] = new PdfArray([new PdfInteger(500), resolver.Add(1, new PdfReal(250.5)), new PdfName("bad"), new PdfInteger(900)]);
        dictionary["FontDescriptor"] = new PdfDictionary { ["MissingWidth"] = new PdfInteger(333), ["Flags"] = new PdfInteger(32) };

        // Act: load the font
        var font = PdfDocumentFont.Load(dictionary, resolver);

        // Assert: the stated widths, the missing width elsewhere, and the warning
        Assert.Equal(0.5, font.GetWidth(65), 10);
        Assert.Equal(0.2505, font.GetWidth(66), 10);
        Assert.Equal(0.333, font.GetWidth(67), 10);
        Assert.Equal(0.333, font.GetWidth(68), 10);
        Assert.Equal(0.333, font.GetWidth(10), 10);
        Assert.Single(font.Issues);
    }

    /// <summary>
    ///     Proves that a standard font, or an alias of one, without /Widths takes its AFM widths by glyph name, and
    ///     that a font that is neither has width 0.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetWidth_StandardFontAfmFallback()
    {
        // Arrange: Helvetica, a subset-tagged alias of Helvetica-Bold with WinAnsi, and an unknown font
        var resolver = new TestObjectResolver();
        var helvetica = PdfDocumentFont.Load(SimpleFont("Type1", "Helvetica"), resolver);
        var aliasDictionary = SimpleFont("TrueType", "ABCDEF+Arial,Bold");
        aliasDictionary["Encoding"] = new PdfName("WinAnsiEncoding");
        var alias = PdfDocumentFont.Load(aliasDictionary, resolver);
        var unknown = PdfDocumentFont.Load(SimpleFont("Type1", "Unknown"), resolver);

        // Act / Assert: Helvetica A (667), Helvetica-Bold Euro (556) at its WinAnsi code, and 0 for the unknown font
        Assert.Equal(PdfStandardFontName.Helvetica, helvetica.StandardFont);
        Assert.Equal(0.667, helvetica.GetWidth(0x41), 10);
        Assert.Equal(PdfStandardFontName.HelveticaBold, alias.StandardFont);
        Assert.Equal(0.556, alias.GetWidth(0x80), 10);
        Assert.Null(unknown.StandardFont);
        Assert.Equal(0.0, unknown.GetWidth(0x41));
    }

    /// <summary>
    ///     Proves the composite width rules: /W in both forms, /DW for other CIDs, the default 1000 without /DW, and
    ///     a warning for malformed /W entries.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetWidth_CompositeWAndDw()
    {
        // Arrange: /W with an individual list and a range, a malformed trailer, and /DW 600
        var resolver = new TestObjectResolver();
        var cidFont = CidFont("CIDFontType2");
        cidFont["DW"] = new PdfInteger(600);
        cidFont["W"] = new PdfArray([
            new PdfInteger(10), Integers(100, 200), new PdfInteger(20), new PdfInteger(29), new PdfInteger(300),
            new PdfName("bad")]);
        var font = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-H"), cidFont), resolver);
        var noDw = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-H"), CidFont("CIDFontType2")), resolver);

        // Act / Assert: the listed widths, the range, the default, and the warning
        Assert.Equal((0.1, 0.2), (font.GetWidth(10), font.GetWidth(11)));
        Assert.Equal((0.3, 0.3), (font.GetWidth(20), font.GetWidth(29)));
        Assert.Equal(0.6, font.GetWidth(30), 10);
        Assert.Single(font.Issues);
        Assert.Equal(1.0, noDw.GetWidth(5), 10);
    }

    /// <summary>
    ///     Proves the vertical metrics: /W2 entries in both forms, /DW2 for other CIDs with the horizontal origin at
    ///     half the width, and the default [880 −1000].
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetVerticalMetrics_W2AndDw2()
    {
        // Arrange: a vertical font with /W2 entries and /DW2, and one without vertical metrics
        var resolver = new TestObjectResolver();
        var cidFont = CidFont("CIDFontType0");
        cidFont["W"] = new PdfArray([new PdfInteger(5), Integers(800)]);
        cidFont["W2"] = new PdfArray([
            new PdfInteger(1), Integers(-900, 400, 800), new PdfInteger(2), new PdfInteger(3), new PdfInteger(-700),
            new PdfInteger(250), new PdfInteger(850)]);
        cidFont["DW2"] = Integers(900, -1100);
        var font = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-V"), cidFont), resolver);
        var defaults = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-V"), CidFont("CIDFontType0")), resolver);

        // Act / Assert: the listed, ranged, and default metrics
        Assert.Equal((-0.9, 0.4, 0.8), font.GetVerticalMetrics(1));
        Assert.Equal((-0.7, 0.25, 0.85), font.GetVerticalMetrics(3));
        Assert.Equal((-1.1, 0.4, 0.9), font.GetVerticalMetrics(5));
        Assert.Equal((-1.0, 0.5, 0.88), defaults.GetVerticalMetrics(7));
        Assert.True(font.IsVertical);
    }

    /// <summary>
    ///     Proves that the font descriptor's entries and flags are read, and that malformed entries take defaults.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_Descriptor_ReadsEntriesAndFlags()
    {
        // Arrange: a descriptor with every entry, a symbolic-italic-serif flag set, and a malformed bounding box
        var resolver = new TestObjectResolver();
        var descriptorDictionary = new PdfDictionary
        {
            ["FontName"] = new PdfName("ABCDEF+Test"),
            ["FontFamily"] = PdfString.FromText("Test Family"),
            ["Flags"] = new PdfInteger(4 | 2 | 64 | 1),
            ["FontBBox"] = Integers(-100, -200, 1000, 900),
            ["ItalicAngle"] = new PdfReal(-12.5),
            ["Ascent"] = new PdfInteger(800),
            ["Descent"] = new PdfInteger(-200),
            ["CapHeight"] = new PdfInteger(700),
            ["XHeight"] = new PdfInteger(500),
            ["StemV"] = new PdfInteger(80),
            ["FontWeight"] = new PdfInteger(700),
        };
        var dictionary = SimpleFont("Type1", "ABCDEF+Test");
        dictionary["FontDescriptor"] = resolver.Add(1, descriptorDictionary);
        var malformed = SimpleFont("Type1", "Test");
        malformed["FontDescriptor"] = new PdfDictionary { ["FontBBox"] = Integers(1, 2, 3), ["Ascent"] = new PdfName("x") };

        // Act: load both fonts
        var descriptor = PdfDocumentFont.Load(dictionary, resolver).Descriptor!;
        var defaults = PdfDocumentFont.Load(malformed, resolver).Descriptor!;

        // Assert: every entry and flag
        Assert.Equal(("ABCDEF+Test", "Test Family", 71), (descriptor.FontName, descriptor.FontFamily, descriptor.Flags));
        Assert.Equal(new PdfRectangle(-100, -200, 1000, 900), descriptor.FontBoundingBox);
        Assert.Equal((-12.5, 800.0, -200.0), (descriptor.ItalicAngle, descriptor.Ascent, descriptor.Descent));
        Assert.Equal((700.0, 500.0, 80.0, 0.0), (descriptor.CapHeight, descriptor.XHeight, descriptor.StemV, descriptor.MissingWidth));
        Assert.Equal(700.0, descriptor.FontWeight);
        Assert.True(descriptor.IsSymbolic && descriptor.IsSerif && descriptor.IsItalic && descriptor.IsFixedPitch);
        Assert.False(descriptor.IsNonsymbolic);
        Assert.Same(descriptorDictionary, descriptor.Dictionary);

        // Assert: the malformed entries take their defaults
        Assert.Null(defaults.FontBoundingBox);
        Assert.Equal(0.0, defaults.Ascent);
        Assert.Null(defaults.FontWeight);
        Assert.Null(defaults.FontName);
    }

    /// <summary>
    ///     Proves that the embedded font program is found in /FontFile, /FontFile2, or /FontFile3 with its subtype,
    ///     and that its data is decoded through the stream's filters.
    /// </summary>
    /// <param name="key">The font descriptor key.</param>
    /// <param name="subtype">The /FontFile3 subtype, or null.</param>
    /// <param name="expected">The expected program kind.</param>
    [Theory]
    [InlineData("FontFile", null, PdfFontProgramKind.Type1)]
    [InlineData("FontFile2", null, PdfFontProgramKind.TrueType)]
    [InlineData("FontFile3", "Type1C", PdfFontProgramKind.Type1C)]
    [InlineData("FontFile3", "CIDFontType0C", PdfFontProgramKind.CidFontType0C)]
    [InlineData("FontFile3", "OpenType", PdfFontProgramKind.OpenType)]
    [InlineData("FontFile3", "Other", PdfFontProgramKind.Unknown)]
    public void PdfDocumentFont_Program_FontFileEntries(string key, string? subtype, PdfFontProgramKind expected)
    {
        // Arrange: a Flate-compressed program stream under the key
        var resolver = new TestObjectResolver();
        var streamDictionary = new PdfDictionary();
        if (subtype is not null)
        {
            streamDictionary["Subtype"] = new PdfName(subtype);
        }

        var program = PdfStream.Create("font program"u8, [PdfNames.FlateDecode], streamDictionary);
        var dictionary = SimpleFont("TrueType", "Test");
        dictionary["FontDescriptor"] = new PdfDictionary { [key] = resolver.Add(1, program) };

        // Act: load the font and read its program
        var font = PdfDocumentFont.Load(dictionary, resolver);

        // Assert: the program's kind, stream, and decoded data
        Assert.Equal(expected, font.Program!.Kind);
        Assert.Same(program, font.Program.Stream);
        Assert.Equal("font program"u8.ToArray(), font.Program.GetData());
        Assert.Equal("font program"u8.ToArray(), font.Program.GetData(resolver));
    }

    /// <summary>
    ///     Proves that a Type 3 font reads its font matrix, glyph procedures by glyph name, resources, and bounding
    ///     box, and scales its widths by the font matrix.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_Type3_MatrixCharProcsResourcesAndWidths()
    {
        // Arrange: a Type 3 font with a 1/10 matrix, one glyph procedure, widths, resources, and a bounding box
        var resolver = new TestObjectResolver();
        var glyph = TextStream("10 0 0 0 10 10 d1 0 0 10 10 re f");
        var resources = new PdfDictionary();
        var dictionary = SimpleFont("Type3", null);
        dictionary["FontMatrix"] = new PdfArray([new PdfReal(0.1), new PdfInteger(0), new PdfInteger(0), new PdfReal(0.1), new PdfInteger(0), new PdfInteger(0)]);
        dictionary["CharProcs"] = new PdfDictionary { ["square"] = resolver.Add(1, glyph) };
        dictionary["Encoding"] = new PdfDictionary { ["Differences"] = new PdfArray([new PdfInteger(65), new PdfName("square")]) };
        dictionary["FirstChar"] = new PdfInteger(65);
        dictionary["LastChar"] = new PdfInteger(65);
        dictionary["Widths"] = Integers(10);
        dictionary["Resources"] = resources;
        dictionary["FontBBox"] = Integers(0, 0, 10, 10);

        // Act: load the font
        var font = PdfDocumentFont.Load(dictionary, resolver);

        // Assert: the matrix, the glyph procedure of A only, the resources, the box, and the width 10 × 0.1
        Assert.Equal(new PdfMatrix(0.1, 0, 0, 0.1, 0, 0), font.FontMatrix);
        Assert.Same(glyph, font.GetType3CharProc(0x41));
        Assert.Null(font.GetType3CharProc(0x42));
        Assert.Same(resources, font.Type3Resources);
        Assert.Equal(new PdfRectangle(0, 0, 10, 10), font.Type3BoundingBox);
        Assert.Equal(1.0, font.GetWidth(0x41), 10);
        Assert.Equal(string.Empty, font.BaseFontName);
        Assert.Empty(font.Issues);
    }

    /// <summary>
    ///     Proves that a Type 3 font with a singular or malformed font matrix uses the default matrix with a warning,
    ///     and that fonts of other types always have the default matrix and no glyph procedures.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_Type3_InvalidMatrix_DefaultWithWarning()
    {
        // Arrange: a Type 3 font with a singular matrix and no glyph procedures
        var dictionary = SimpleFont("Type3", null);
        dictionary["FontMatrix"] = Integers(0, 0, 0, 0, 0, 0);

        // Act: load it and a Type 1 font
        var font = PdfDocumentFont.Load(dictionary, new TestObjectResolver());
        var type1 = PdfDocumentFont.Load(SimpleFont("Type1", "Helvetica"), new TestObjectResolver());

        // Assert: the default matrix with warnings for the matrix and the missing glyph procedures
        Assert.Equal(new PdfMatrix(0.001, 0, 0, 0.001, 0, 0), font.FontMatrix);
        Assert.Equal(2, font.Issues.Count);
        Assert.Equal(new PdfMatrix(0.001, 0, 0, 0.001, 0, 0), type1.FontMatrix);
        Assert.Null(type1.GetType3CharProc(0x41));
    }

    /// <summary>
    ///     Proves that the fallback font is a one-byte Helvetica font with StandardEncoding and AFM widths.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_Fallback_HelveticaStandardEncoding()
    {
        // Act: get the fallback font twice
        var font = PdfDocumentFont.Fallback;

        // Assert: the same instance, Helvetica, StandardEncoding text, and AFM widths
        Assert.Same(font, PdfDocumentFont.Fallback);
        Assert.Equal((PdfDocumentFontKind.Type1, "Helvetica", PdfStandardFontName.Helvetica), (font.Kind, font.BaseFontName, font.StandardFont));
        Assert.Equal("\u2019", font.GetUnicode(0x27));
        Assert.Equal(0.278, font.GetWidth(0x20), 10);
        Assert.Equal(1, font.ReadCodes([0x41, 0x42])[1].Length);
        Assert.Empty(font.Issues);
        Assert.Equal("Type1 Helvetica", font.ToString());
    }

    /// <summary>
    ///     Proves that malformed entries never make loading fail: a ToUnicode entry that is not a stream, a ToUnicode
    ///     CMap that maps nothing, a missing descendant CIDFont, an unusable /Encoding, a reference cycle, and a
    ///     CIDToGIDMap of the wrong type are each described in the warnings.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_Load_MalformedEntries_RecordedAsWarnings()
    {
        // Arrange: a reference cycle, and fonts with each kind of malformed entry
        var resolver = new TestObjectResolver();
        resolver.Add(1, new PdfReference(2, 0));
        resolver.Add(2, new PdfReference(1, 0));
        var simple = SimpleFont("Type1", "Test");
        simple["ToUnicode"] = new PdfName("Identity-H");
        simple["Widths"] = new PdfReference(1, 0);
        simple["FontDescriptor"] = new PdfInteger(5);
        var emptyMap = SimpleFont("Type1", "Test");
        emptyMap["ToUnicode"] = TextStream("garbage");
        var noDescendant = SimpleFont("Type0", "Test");
        noDescendant["Encoding"] = new PdfInteger(1);
        var badMapCidFont = CidFont("CIDFontType2");
        badMapCidFont["CIDToGIDMap"] = new PdfInteger(3);
        var badMap = CompositeFont(new PdfName("Identity-H"), badMapCidFont);

        // Act: load the fonts
        var simpleFont = PdfDocumentFont.Load(simple, resolver);
        var emptyMapFont = PdfDocumentFont.Load(emptyMap, resolver);
        var noDescendantFont = PdfDocumentFont.Load(noDescendant, resolver);
        var badMapFont = PdfDocumentFont.Load(badMap, resolver);

        // Assert: each font still decodes, and each defect is described
        Assert.Equal(3, simpleFont.Issues.Count);
        Assert.Equal("A", simpleFont.GetUnicode(0x41));
        Assert.Single(emptyMapFont.Issues);
        Assert.Equal(2, noDescendantFont.Issues.Count);
        Assert.Equal((PdfDocumentFontKind.Unknown, 0x0102), (noDescendantFont.Kind, noDescendantFont.ReadCode([1, 2], out _)));
        Assert.Equal(1.0, noDescendantFont.GetWidth(0x0102), 10);
        Assert.Single(badMapFont.Issues);
        Assert.Equal(5, badMapFont.GetGlyphId(5));
    }

    /// <summary>
    ///     Proves that loading refuses null arguments.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_Load_NullArguments_Throw()
    {
        // Act / Assert: each argument is required
        Assert.Throws<ArgumentNullException>(() => PdfDocumentFont.Load(null!, new TestObjectResolver()));
        Assert.Throws<ArgumentNullException>(() => PdfDocumentFont.Load([], null!));
    }

    /// <summary>
    ///     The descriptor flags of a symbolic font.
    /// </summary>
    private const int SymbolicFlags = 4;

    /// <summary>
    ///     The descriptor flags of a nonsymbolic font.
    /// </summary>
    private const int NonsymbolicFlags = 32;

    /// <summary>
    ///     The cleartext of a Type 1 program whose built-in encoding names codes 65 and 66 alpha and beta.
    /// </summary>
    private const string Type1Cleartext =
        "%!PS-AdobeFont-1.0: Custom\n/FontName /Custom def\n/FontMatrix [0.002 0 0 0.002 0 0] readonly def\n" +
        "/Encoding 256 array\n0 1 255 {1 index exch /.notdef put} for\ndup 65 /alpha put\ndup 66 /beta put\n" +
        "readonly def\ncurrentdict end\n" + "currentfile eexec\n";

    /// <summary>
    ///     Gives a font (or CIDFont) dictionary a font descriptor with flags and an embedded program stream.
    /// </summary>
    /// <param name="owner">The font or CIDFont dictionary.</param>
    /// <param name="key">The program key: FontFile, FontFile2, or FontFile3.</param>
    /// <param name="data">The program bytes.</param>
    /// <param name="subtype">The /FontFile3 subtype, or null.</param>
    /// <param name="flags">The descriptor flags.</param>
    /// <returns>The owner dictionary.</returns>
    private static PdfDictionary WithProgram(PdfDictionary owner, string key, byte[] data, string? subtype = null, int flags = NonsymbolicFlags)
    {
        var streamDictionary = new PdfDictionary();
        if (subtype is not null)
        {
            streamDictionary["Subtype"] = new PdfName(subtype);
        }

        owner["FontDescriptor"] = new PdfDictionary
        {
            ["Type"] = new PdfName("FontDescriptor"),
            ["Flags"] = new PdfInteger(flags),
            [key] = new PdfStream(streamDictionary, data),
        };
        return owner;
    }

    /// <summary>
    ///     Proves that a Type 1 font embedding a program uses the program's built-in encoding as its base, symbolic
    ///     or not, under any Differences, and reports the program's font matrix but no glyph IDs.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetUnicode_Type1ProgramBuiltInEncoding_IsBase()
    {
        // Arrange: a symbolic font without /Encoding, and a nonsymbolic one whose Differences rename code 66
        var resolver = new TestObjectResolver();
        var program = Encoding.Latin1.GetBytes(Type1Cleartext + "binary");
        var plain = WithProgram(SimpleFont("Type1", "ABCDEF+Custom"), "FontFile", program, flags: SymbolicFlags);
        var differences = WithProgram(SimpleFont("Type1", "ABCDEF+Custom"), "FontFile", program);
        differences["Encoding"] = new PdfDictionary { ["Differences"] = new PdfArray([new PdfInteger(66), new PdfName("B")]) };

        // Act: load both
        var plainFont = PdfDocumentFont.Load(plain, resolver);
        var differencesFont = PdfDocumentFont.Load(differences, resolver);

        // Assert: the built-in names and text, the Differences over them, the program matrix, and no glyph IDs
        Assert.Equal(("alpha", "\u03B1", "beta"), (plainFont.GetGlyphName(65), plainFont.GetUnicode(65), plainFont.GetGlyphName(66)));
        Assert.Null(plainFont.GetGlyphName(67));
        Assert.Equal(("alpha", "B"), (differencesFont.GetGlyphName(65), differencesFont.GetUnicode(66)));
        Assert.Equal(new PdfMatrix(0.002, 0, 0, 0.002, 0, 0), plainFont.ProgramFontMatrix);
        Assert.Equal(new PdfMatrix(0.001, 0, 0, 0.001, 0, 0), plainFont.FontMatrix);
        Assert.Null(plainFont.GetGlyphId(65));
        Assert.Empty(plainFont.Issues);
    }

    /// <summary>
    ///     Proves that a simple font with a CFF program uses its built-in encoding as the base and selects glyphs by
    ///     charset name, with .notdef for names the program lacks.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetGlyphId_Type1CProgram_SelectsGlyphsByName()
    {
        // Arrange: a CFF program with glyphs A and B at built-in codes 0x61 and 0x62; one font without /Encoding,
        // one with WinAnsiEncoding
        var resolver = new TestObjectResolver();
        var cff = SyntheticFontBuilder.CffProgram(
            3,
            charset: SyntheticFontBuilder.CffCharsetFormat0(34, 35),
            encoding: SyntheticFontBuilder.CffEncodingFormat0([0x61, 0x62]));
        var builtIn = PdfDocumentFont.Load(WithProgram(SimpleFont("Type1", "Test"), "FontFile3", cff, "Type1C"), resolver);
        var winAnsiDictionary = WithProgram(SimpleFont("Type1", "Test"), "FontFile3", cff, "Type1C");
        winAnsiDictionary["Encoding"] = new PdfName("WinAnsiEncoding");
        var winAnsi = PdfDocumentFont.Load(winAnsiDictionary, resolver);

        // Act / Assert: built-in codes select A and B; WinAnsi names select by charset name; others are .notdef
        Assert.Equal(("A", 1, "A"), (builtIn.GetGlyphName(0x61), builtIn.GetGlyphId(0x61), builtIn.GetUnicode(0x61)));
        Assert.Equal((2, 0), (builtIn.GetGlyphId(0x62), builtIn.GetGlyphId(0x41)));
        Assert.Equal((1, 2, 0), (winAnsi.GetGlyphId(0x41), winAnsi.GetGlyphId(0x42), winAnsi.GetGlyphId(0x43)));
        Assert.Equal(new PdfMatrix(0.001, 0, 0, 0.001, 0, 0), builtIn.ProgramFontMatrix);
        Assert.Empty(builtIn.Issues);
    }

    /// <summary>
    ///     Proves that the reader of a font program is chosen from its data, not from the descriptor entry or subtype: an
    ///     OpenType font with CFF outlines declared <c>/Type1C</c> or <c>/CIDFontType0C</c>, a bare CFF program declared
    ///     <c>/OpenType</c> or in <c>/FontFile2</c>, a TrueType font declared <c>/Type1C</c>, and a program with no known
    ///     subtype are all read, with a warning that names the disagreement and the format of the data reported.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_Load_WronglyLabeledPrograms_ReadByTheirData()
    {
        // Arrange: a bare CFF program with glyphs A and B, the same inside an OpenType wrapper, and a TrueType program
        var resolver = new TestObjectResolver();
        var cff = SyntheticFontBuilder.CffProgram(3, charset: SyntheticFontBuilder.CffCharsetFormat0(34, 35));
        var otto = new SyntheticFontBuilder().WithSfntVersion(0x4F54544F).AddTable("CFF ", cff).Build();
        var trueType = SyntheticFontBuilder.Font().Build();

        PdfDocumentFont Load(string key, byte[] data, string? subtype)
        {
            var dictionary = WithProgram(SimpleFont(key == "FontFile2" ? "TrueType" : "Type1", "Test"), key, data, subtype);
            dictionary["Encoding"] = new PdfName("WinAnsiEncoding");
            return PdfDocumentFont.Load(dictionary, resolver);
        }

        // Act: load each combination
        var ottoAsType1C = Load("FontFile3", otto, "Type1C");
        var ottoAsCid = Load("FontFile3", otto, "CIDFontType0C");
        var cffAsOpenType = Load("FontFile3", cff, "OpenType");
        var cffAsTrueType = Load("FontFile2", cff, null);
        var trueTypeAsType1C = Load("FontFile3", trueType, "Type1C");
        var noSubtype = Load("FontFile3", cff, null);
        var correct = Load("FontFile3", cff, "Type1C");

        // Assert: the CFF glyphs are found by name whatever the label, and the data's format is reported
        foreach (var font in new[] { ottoAsType1C, ottoAsCid, cffAsOpenType, cffAsTrueType, noSubtype, correct })
        {
            Assert.Equal((1, 2), (font.GetGlyphId(0x41), font.GetGlyphId(0x42)));
        }

        Assert.Equal(SyntheticFontBuilder.AGlyph, trueTypeAsType1C.GetGlyphId(0x41));
        Assert.Equal(
            (PdfFontProgramKind.OpenType, PdfFontProgramKind.OpenType, PdfFontProgramKind.Type1C, PdfFontProgramKind.Type1C, PdfFontProgramKind.TrueType),
            (ottoAsType1C.DetectedProgramKind!.Value, ottoAsCid.DetectedProgramKind!.Value, cffAsOpenType.DetectedProgramKind!.Value, cffAsTrueType.DetectedProgramKind!.Value, trueTypeAsType1C.DetectedProgramKind!.Value));

        // Assert: a warning for every disagreement, none for the right label, and none that reports the wrong version
        Assert.Contains("declared as a bare CFF program but its data is an OpenType font", Assert.Single(ottoAsType1C.Issues).Message, StringComparison.Ordinal);
        Assert.Contains("declared as an OpenType font but its data is a bare CFF program", Assert.Single(cffAsOpenType.Issues).Message, StringComparison.Ordinal);
        Assert.Contains("declared as a TrueType font but its data is a bare CFF program", Assert.Single(cffAsTrueType.Issues).Message, StringComparison.Ordinal);
        Assert.Contains("declared as a bare CFF program but its data is a TrueType font", Assert.Single(trueTypeAsType1C.Issues).Message, StringComparison.Ordinal);
        Assert.Contains("/Subtype is missing or not recognized, but its data is a bare CFF program", Assert.Single(noSubtype.Issues).Message, StringComparison.Ordinal);
        Assert.Empty(correct.Issues);
        Assert.Equal(PdfFontProgramKind.Type1C, correct.DetectedProgramKind);
        Assert.DoesNotContain(ottoAsType1C.Issues, issue => issue.Message.Contains("major version", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves how a font program is recognized from its first bytes: <c>OTTO</c>, the TrueType versions, Type 1
    ///     (<c>%!</c> and the PFB marker), and a CFF header; data that starts like none keeps the declared format and is
    ///     reported as unrecognized.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_Load_ProgramSignatures_RecognizedFromData()
    {
        // Arrange: the signatures, a CFF header with a header size beyond the data, CFF2, and garbage
        byte[] pfb = [0x80, 0x01, 0x10, 0x00, 0x00, 0x00];
        byte[][] programs =
        [
            "OTTO...."u8.ToArray(), [0, 1, 0, 0, 0, 0], "true...."u8.ToArray(), "%!PS-AdobeFont-1.0"u8.ToArray(), pfb,
            [1, 0, 4, 1, 0], [1, 0, 9, 1], [2, 0, 5, 1, 0], "garbage )))"u8.ToArray(), [],
        ];

        // Act: recognize each
        var kinds = programs.Select(data => PdfFontProgram.Detect(data)).ToArray();

        // Assert: OpenType, TrueType twice, Type 1 twice, CFF, and nothing for the rest
        Assert.Equal(
            [PdfFontProgramKind.OpenType, PdfFontProgramKind.TrueType, PdfFontProgramKind.TrueType, PdfFontProgramKind.Type1, PdfFontProgramKind.Type1, PdfFontProgramKind.Type1C, null, null, null, null],
            kinds);
        Assert.True(PdfFontProgram.IsSameFormat(PdfFontProgramKind.CidFontType0C, PdfFontProgramKind.Type1C));
        Assert.False(PdfFontProgram.IsSameFormat(PdfFontProgramKind.TrueType, PdfFontProgramKind.OpenType));
    }

    /// <summary>
    ///     Proves the simple TrueType glyph selection of ISO 32000-2 §9.6.5.4: nonsymbolic fonts by glyph name
    ///     through the (3, 1) subtable (Differences included) or through Mac OS Roman codes and the (1, 0) subtable;
    ///     symbolic fonts by byte through the (3, 0) subtable under 0xF000 or the (1, 0) subtable; and a symbolic font
    ///     with only a Unicode subtable by the code itself.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetGlyphId_SimpleTrueType_Iso32000Rules()
    {
        // Arrange: the synthetic font with its Unicode subtables, and variants with other character maps
        var resolver = new TestObjectResolver();
        var unicodeProgram = SyntheticFontBuilder.Font().Build();
        var symbolProgram = SyntheticFontBuilder.Font().AddTable("cmap", SyntheticFontBuilder.CmapFormat4(3, 0, [(0xF041, SyntheticFontBuilder.VGlyph)])).Build();
        var macProgram = SyntheticFontBuilder.Font()
            .AddTable("cmap", SyntheticFontBuilder.Cmap((1, 0, SyntheticFontBuilder.Format0Subtable([(0x41, 2), (0x80, SyntheticFontBuilder.ADieresisGlyph)]))))
            .Build();
        var nonsymbolic = PdfDocumentFont.Load(WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", unicodeProgram), resolver);
        var differencesDictionary = WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", unicodeProgram);
        differencesDictionary["Encoding"] = new PdfDictionary { ["Differences"] = new PdfArray([new PdfInteger(0x41), new PdfName("B")]) };
        var differences = PdfDocumentFont.Load(differencesDictionary, resolver);
        var symbol = PdfDocumentFont.Load(WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", symbolProgram, flags: SymbolicFlags), resolver);
        var macSymbolic = PdfDocumentFont.Load(WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", macProgram, flags: SymbolicFlags), resolver);
        var macNonsymbolic = PdfDocumentFont.Load(WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", macProgram), resolver);
        var unicodeSymbolic = PdfDocumentFont.Load(WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", unicodeProgram, flags: SymbolicFlags), resolver);

        // Act / Assert: the glyph of each code by each rule
        Assert.Equal(
            (SyntheticFontBuilder.AGlyph, SyntheticFontBuilder.ADieresisGlyph, 0),
            (nonsymbolic.GetGlyphId(0x41), nonsymbolic.GetGlyphId(0xC4), nonsymbolic.GetGlyphId(0x43)));
        Assert.Equal(SyntheticFontBuilder.BGlyph, differences.GetGlyphId(0x41));
        Assert.Equal((SyntheticFontBuilder.VGlyph, 0), (symbol.GetGlyphId(0x41), symbol.GetGlyphId(0x42)));
        Assert.Equal(2, macSymbolic.GetGlyphId(0x41));
        Assert.Equal(SyntheticFontBuilder.ADieresisGlyph, macNonsymbolic.GetGlyphId(0xC4));
        Assert.Equal(SyntheticFontBuilder.ZGlyph, unicodeSymbolic.GetGlyphId(0x5A));
        Assert.Null(PdfDocumentFont.Load(SimpleFont("TrueType", "Test"), resolver).GetGlyphId(0x41));
    }

    /// <summary>
    ///     Proves that a nonsymbolic TrueType font whose encoding names a character its character map lacks selects glyph
    ///     0 instead of the glyph the code's own value would select: code 0xE0 is U+2021 in MacRomanEncoding, and a font
    ///     whose only subtable is (3, 1) mapping U+00E0 draws nothing for it, while WinAnsiEncoding (and the default)
    ///     draw the glyph; a (1, 0) subtable maps the code through Mac OS Roman, and a name without a Unicode value still
    ///     falls back to the code.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetGlyphId_MacRomanCodeTheCmapLacks_GlyphZero()
    {
        // Arrange: a font whose (3, 1) subtable maps only U+00E0 and U+0041, and one that adds a (1, 0) subtable
        var resolver = new TestObjectResolver();
        var unicodeOnly = SyntheticFontBuilder.Font().AddTable(
            "cmap",
            SyntheticFontBuilder.Cmap((3, 1, SyntheticFontBuilder.Format4Subtable([(0x41, SyntheticFontBuilder.BGlyph), (0xE0, SyntheticFontBuilder.AGlyph)])))).Build();
        var withMac = SyntheticFontBuilder.Font().AddTable(
            "cmap",
            SyntheticFontBuilder.Cmap(
                (3, 1, SyntheticFontBuilder.Format4Subtable([(0xE0, SyntheticFontBuilder.AGlyph)])),
                (1, 0, SyntheticFontBuilder.Format0Subtable([(0xE0, SyntheticFontBuilder.VGlyph)])))).Build();

        PdfDocumentFont Load(byte[] program, PdfObject? encoding)
        {
            var dictionary = WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", program);
            if (encoding is not null)
            {
                dictionary["Encoding"] = encoding;
            }

            return PdfDocumentFont.Load(dictionary, resolver);
        }

        var differences = new PdfDictionary { ["Differences"] = new PdfArray([new PdfInteger(0xE0), new PdfName("g23")]) };

        // Act: the glyph of code 0xE0 under each encoding and program
        var macRoman = Load(unicodeOnly, new PdfName("MacRomanEncoding"));
        var winAnsi = Load(unicodeOnly, new PdfName("WinAnsiEncoding"));
        var byDefault = Load(unicodeOnly, null);
        var macRomanWithMac = Load(withMac, new PdfName("MacRomanEncoding"));
        var unnamed = Load(unicodeOnly, differences);

        // Assert: nothing for the MacRoman dagger the font lacks, though it has U+00E0; the glyph where the encoding says
        // U+00E0, through the (1, 0) subtable when there is one; and the code itself for a name without a Unicode value
        Assert.Equal(0, macRoman.GetGlyphId(0xE0));
        Assert.Equal(SyntheticFontBuilder.BGlyph, macRoman.GetGlyphId(0x41));
        Assert.Equal(SyntheticFontBuilder.AGlyph, winAnsi.GetGlyphId(0xE0));
        Assert.Equal(SyntheticFontBuilder.AGlyph, byDefault.GetGlyphId(0xE0));
        Assert.Equal(SyntheticFontBuilder.VGlyph, macRomanWithMac.GetGlyphId(0xE0));
        Assert.Equal(SyntheticFontBuilder.AGlyph, unnamed.GetGlyphId(0xE0));
    }

    /// <summary>
    ///     Proves that a symbolic TrueType font whose encoding names a character its character map lacks still selects the
    ///     glyph its code's own value selects, since producers mark Latin fonts symbolic.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetGlyphId_SymbolicMacRomanCodeTheCmapLacks_CodeAsUnicode()
    {
        // Arrange: a symbolic font with MacRomanEncoding whose (3, 1) subtable maps only U+00E0
        var program = SyntheticFontBuilder.Font().AddTable(
            "cmap",
            SyntheticFontBuilder.Cmap((3, 1, SyntheticFontBuilder.Format4Subtable([(0xE0, SyntheticFontBuilder.AGlyph)])))).Build();
        var dictionary = WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", program, flags: SymbolicFlags);
        dictionary["Encoding"] = new PdfName("MacRomanEncoding");

        // Act / Assert: the code's value selects the glyph, as before
        Assert.Equal(SyntheticFontBuilder.AGlyph, PdfDocumentFont.Load(dictionary, new TestObjectResolver()).GetGlyphId(0xE0));
    }

    /// <summary>
    ///     Proves that a symbolic TrueType code without a glyph name gets the Unicode text the program's (3, 1)
    ///     subtable gives its glyph, and none when only the symbol subtable maps the glyph.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetUnicode_SymbolicTrueType_ReverseUnicodeMap()
    {
        // Arrange: (3, 0) maps 0xF041 to glyph V; one program also maps U+0056 to V through (3, 1)
        var resolver = new TestObjectResolver();
        var symbolOnly = SyntheticFontBuilder.Font().AddTable("cmap", SyntheticFontBuilder.CmapFormat4(3, 0, [(0xF041, SyntheticFontBuilder.VGlyph)])).Build();
        var both = SyntheticFontBuilder.Font().AddTable("cmap", SyntheticFontBuilder.Cmap(
            (3, 0, SyntheticFontBuilder.Format4Subtable([(0xF041, SyntheticFontBuilder.VGlyph)])),
            (3, 1, SyntheticFontBuilder.Format4Subtable([(0x56, SyntheticFontBuilder.VGlyph)])))).Build();

        // Act: load both as symbolic fonts
        var symbolFont = PdfDocumentFont.Load(WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", symbolOnly, flags: SymbolicFlags), resolver);
        var bothFont = PdfDocumentFont.Load(WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", both, flags: SymbolicFlags), resolver);

        // Assert: text only through the Unicode subtable
        Assert.Null(symbolFont.GetUnicode(0x41));
        Assert.Equal("V", bothFont.GetUnicode(0x41));
        Assert.Equal(SyntheticFontBuilder.VGlyph, bothFont.GetGlyphId(0x41));
    }

    /// <summary>
    ///     Proves that a CIDFontType0 font maps CIDs to glyphs through the charset of its CID-keyed CFF program, bare
    ///     or inside an OpenType program, with glyph 0 for CIDs the charset lacks.
    /// </summary>
    /// <param name="subtype">The /FontFile3 subtype.</param>
    [Theory]
    [InlineData("CIDFontType0C")]
    [InlineData("OpenType")]
    public void PdfDocumentFont_GetGlyphId_CidKeyedCff_CharsetMapsCids(string subtype)
    {
        // Arrange: glyphs 1-3 have CIDs 100-102
        var cff = SyntheticFontBuilder.CffProgram(4, charset: SyntheticFontBuilder.CffCharsetRanges(2, (100, 2)), cidKeyed: true);
        var program = subtype == "OpenType"
            ? new SyntheticFontBuilder().WithSfntVersion(0x4F54544F).AddTable("CFF ", cff).Build()
            : cff;
        var cidFont = WithProgram(CidFont("CIDFontType0"), "FontFile3", program, subtype);
        var font = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-H"), cidFont), new TestObjectResolver());

        // Act: read the glyphs of CIDs 101, 102, and 5
        var glyphs = (font.GetGlyphId(101), font.GetGlyphId(102), font.GetGlyphId(5));

        // Assert: the charset's glyphs, glyph 0 for the missing CID, and no names
        Assert.Equal((2, 3, 0), glyphs);
        Assert.Null(font.GetGlyphName(101));
        Assert.Null(font.GetUnicode(101));
        Assert.Empty(font.Issues);
    }

    /// <summary>
    ///     Proves that a CIDFontType0 font with a name-keyed CFF program uses CIDs as glyph IDs within the glyph count,
    ///     and gets glyph names and their Unicode text from the charset when it has no ToUnicode CMap.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetUnicode_NameKeyedCffComposite_GlyphNames()
    {
        // Arrange: glyphs 1 and 2 named A and uni20AC
        var cff = SyntheticFontBuilder.CffProgram(3, charset: SyntheticFontBuilder.CffCharsetFormat0(34, 391), strings: ["uni20AC"]);
        var cidFont = WithProgram(CidFont("CIDFontType0"), "FontFile3", cff, "CIDFontType0C");
        var font = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-H"), cidFont), new TestObjectResolver());

        // Act / Assert: names and text by CID, and glyph 0 beyond the glyph count
        Assert.Equal(("A", "A", 1), (font.GetGlyphName(1), font.GetUnicode(1), font.GetGlyphId(1)));
        Assert.Equal(("uni20AC", "\u20AC"), (font.GetGlyphName(2), font.GetUnicode(2)));
        Assert.Equal(0, font.GetGlyphId(7));
        Assert.Null(font.GetUnicode(7));
    }

    /// <summary>
    ///     Proves that malformed or truncated embedded programs of every kind never make loading fail: each defect
    ///     is a warning and glyph lookups give no glyph or glyph 0.
    /// </summary>
    /// <param name="key">The font descriptor key.</param>
    /// <param name="subtype">The /FontFile3 subtype, or null.</param>
    [Theory]
    [InlineData("FontFile", null)]
    [InlineData("FontFile2", null)]
    [InlineData("FontFile3", "Type1C")]
    [InlineData("FontFile3", "CIDFontType0C")]
    [InlineData("FontFile3", "OpenType")]
    [InlineData("FontFile3", "Other")]
    public void PdfDocumentFont_Load_MalformedPrograms_NeverThrow(string key, string? subtype)
    {
        // Arrange: garbage, truncated real programs, and an undecodable stream
        var resolver = new TestObjectResolver();
        var programs = new List<byte[]> { "garbage )))"u8.ToArray(), Array.Empty<byte>() };
        var cff = SyntheticFontBuilder.CffProgram(3, charset: SyntheticFontBuilder.CffCharsetFormat0(34, 35));
        var trueType = SyntheticFontBuilder.Font().Build();
        programs.AddRange(Enumerable.Range(1, 12).Select(step => cff[..(cff.Length * step / 13)]));
        programs.AddRange(Enumerable.Range(1, 12).Select(step => trueType[..(trueType.Length * step / 13)]));
        var badStream = WithProgram(SimpleFont(key == "FontFile2" ? "TrueType" : "Type1", "Test"), key, [1, 2, 3], subtype);
        var badDescriptor = (PdfDictionary)badStream["FontDescriptor"];
        ((PdfStream)badDescriptor[key]).Dictionary["Filter"] = new PdfName("NoSuchFilter");

        // Act / Assert: every program loads; lookups never throw
        foreach (var data in programs)
        {
            var simple = PdfDocumentFont.Load(WithProgram(SimpleFont(key == "FontFile2" ? "TrueType" : "Type1", "Test"), key, data, subtype), resolver);
            var composite = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-H"), WithProgram(CidFont("CIDFontType0"), key, data, subtype)), resolver);
            _ = (simple.GetGlyphId(0x41), simple.GetUnicode(0x41), simple.GetGlyphName(0x41), composite.GetGlyphId(1), composite.GetUnicode(1));
        }

        var bad = PdfDocumentFont.Load(badStream, resolver);
        Assert.Contains(bad.Issues, issue => issue.Message.StartsWith("The font program could not be read", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Creates a Flate-compressed stream.
    /// </summary>
    /// <param name="data">The decoded data.</param>
    /// <returns>The stream.</returns>
    private static PdfStream FlateStream(byte[] data) =>
        new(new PdfDictionary { ["Filter"] = new PdfName("FlateDecode") }, TestEncoders.ZlibCompress(data, System.IO.Compression.CompressionLevel.Fastest));

    /// <summary>
    ///     Proves that each font stream is decoded within its size limit — 16 MiB for a CMap, 64 MiB for a program,
    ///     1 MiB for a CIDToGIDMap — and that a font whose stream decodes beyond it loads without that stream, with a
    ///     warning, while a stream at its limit is read.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_Load_FontStreamsBeyondLimits_IgnoredWithWarnings()
    {
        // Arrange: a TrueType font whose ToUnicode CMap decodes to just over 16 MiB and whose program to just over
        // 64 MiB; CIDFontType2 fonts whose CIDToGIDMap decodes to just over 1 MiB and to exactly 1 MiB
        var resolver = new TestObjectResolver();
        var simple = WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", []);
        ((PdfDictionary)simple["FontDescriptor"])["FontFile2"] = FlateStream(new byte[PdfDocumentFont.MaxProgramBytes + 1]);
        simple["ToUnicode"] = FlateStream(Encoding.Latin1.GetBytes(SimpleToUnicode + new string(' ', (int)PdfDocumentFont.MaxCMapBytes)));
        var overMap = CidFont("CIDFontType2");
        overMap["CIDToGIDMap"] = FlateStream(new byte[PdfDocumentFont.MaxCidToGidMapBytes + 2]);
        var atMap = CidFont("CIDFontType2");
        atMap["CIDToGIDMap"] = FlateStream(new byte[PdfDocumentFont.MaxCidToGidMapBytes]);

        // Act: load the fonts
        var simpleFont = PdfDocumentFont.Load(simple, resolver);
        var overFont = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-H"), overMap), resolver);
        var atFont = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-H"), atMap), resolver);

        // Assert: the CMap and program are ignored with warnings; the code still decodes through the encoding, and
        // the program cannot be fetched beyond its limit
        Assert.Contains(simpleFont.Issues, issue => issue.Message.StartsWith("The ToUnicode CMap could not be read", StringComparison.Ordinal));
        Assert.Contains(simpleFont.Issues, issue => issue.Message.StartsWith("The font program could not be read", StringComparison.Ordinal));
        Assert.Equal("A", simpleFont.GetUnicode(0x41));
        Assert.Throws<PdfFormatException>(() => simpleFont.Program!.GetData());

        // Assert: the map beyond its limit is ignored (Identity used), the one at its limit is read (all glyph 0)
        Assert.Contains(overFont.Issues, issue => issue.Message.StartsWith("The CIDToGIDMap could not be read", StringComparison.Ordinal));
        Assert.Equal(5, overFont.GetGlyphId(5));
        Assert.Empty(atFont.Issues);
        Assert.Equal(0, atFont.GetGlyphId(5));
    }

    /// <summary>
    ///     Proves that fonts loaded with one stream cache decode a shared font stream once, charging its decoded bytes
    ///     to the budget once; that a font whose stream exceeds what the budget has left loads without it, with a
    ///     warning, the refusal counted; and that a new budget reads the refused stream.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_Load_SharedStreams_ReadOnceWithinBudget()
    {
        // Arrange: a ToUnicode CMap mapping code 0x41 to X, padded to 100,000 bytes, shared by three fonts; a
        // fourth font with its own copy; a budget of 150,000 bytes
        var resolver = new TestObjectResolver();
        var data = Encoding.Latin1.GetBytes(SimpleToUnicode.PadRight(100_000));
        var shared = FlateStream(data);
        var budget = new FilterPipeline.DecodeBudget(150_000);
        var streams = new PdfDocumentFont.StreamCache(budget);
        var own = SimpleFont("Type1", "Test");
        own["ToUnicode"] = FlateStream(data);

        // Act: load the three sharing fonts, then the fourth
        var fonts = Enumerable.Range(0, 3).Select(_ =>
        {
            var dictionary = SimpleFont("Type1", "Test");
            dictionary["ToUnicode"] = shared;
            return PdfDocumentFont.Load(dictionary, resolver, streams);
        }).ToList();
        var used = budget.Used;
        var limited = PdfDocumentFont.Load(own, resolver, streams);

        // Assert: the shared CMap maps every sharing font, its bytes charged once
        Assert.All(fonts, font => Assert.Equal("X", font.GetUnicode(0x41)));
        Assert.Equal(data.Length, used);

        // Assert: the fourth CMap does not fit what is left; the font decodes through its encoding, with a warning
        Assert.Equal("A", limited.GetUnicode(0x41));
        Assert.Contains(limited.Issues, issue => issue.Message.Contains("font data limit", StringComparison.Ordinal));
        Assert.Equal(1, streams.BudgetRefusals);

        // Act / Assert: with a new budget, the refused stream is read
        streams.Budget = new FilterPipeline.DecodeBudget(150_000);
        Assert.Equal("X", PdfDocumentFont.Load(own, resolver, streams).GetUnicode(0x41));
    }

    /// <summary>
    ///     Proves that a simple TrueType font without /Widths takes each code's width from the advance of its glyph in
    ///     the embedded program, scaled from the program's units per em, that codes selecting no glyph have none, and
    ///     that /Widths, when present, still decides.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetWidth_TrueTypeWithoutWidths_ProgramAdvances()
    {
        // Arrange: Open Sans embedded in a TrueType font without /Widths, and in one with /Widths for code 0x41 only
        // the expected widths from the program's own tables
        var resolver = new TestObjectResolver();
        var program = FontFixtures.OpenSans();
        var face = SfntReader.ReadFace(program, 0);
        var unicode = CmapTable.Read(face);
        double Expected(char character) => face.GetAdvanceWidth(unicode.GetGlyphId(character)) / (double)face.UnitsPerEm;
        var withWidths = WithProgram(SimpleFont("TrueType", "ABCDEF+OpenSans"), "FontFile2", program);
        withWidths["FirstChar"] = new PdfInteger(0x41);
        withWidths["LastChar"] = new PdfInteger(0x41);
        withWidths["Widths"] = Integers(700);

        // Act: load both fonts
        var font = PdfDocumentFont.Load(WithProgram(SimpleFont("TrueType", "ABCDEF+OpenSans"), "FontFile2", program), resolver);
        var stated = PdfDocumentFont.Load(withWidths, resolver);

        // Assert: letters take their program advances, which differ by letter; a code without a glyph has none
        Assert.True(Expected('W') > Expected('i'));
        Assert.Equal(Expected('A'), font.GetWidth(0x41), 10);
        Assert.Equal(Expected('W'), font.GetWidth(0x57), 10);
        Assert.Equal(Expected('i'), font.GetWidth(0x69), 10);
        Assert.Equal(0.0, font.GetWidth(0x01));
        Assert.Empty(font.Issues);

        // Assert: /Widths decides where present, and codes outside it do not use the program
        Assert.Equal(0.7, stated.GetWidth(0x41), 10);
        Assert.Equal(0.0, stated.GetWidth(0x42));
    }

    /// <summary>
    ///     An empty ToUnicode CMap, as the producer of pdf.js issue1350.pdf wrote it: a codespace range and no mappings.
    /// </summary>
    private const string EmptyToUnicode =
        "/CIDInit /ProcSet findresource begin 12 dict begin begincmap\n" +
        "1 begincodespacerange <00> <ff> endcodespacerange\n0 beginbfchar endbfchar\n" +
        "endcmap CMapName currentdict /CMap defineresource pop end end";

    /// <summary>
    ///     A ToUnicode CMap that maps code 0x41 to X and gives code 0x5A an explicitly empty destination.
    /// </summary>
    private const string PartialToUnicode =
        "/CIDInit /ProcSet findresource begin 12 dict begin begincmap\n" +
        "1 begincodespacerange <00> <FF> endcodespacerange\n" +
        "2 beginbfchar <41> <0058> <5A> <> endbfchar\n" +
        "endcmap CMapName currentdict /CMap defineresource pop end end";

    /// <summary>
    ///     Builds a TrueType program whose only character map is a (1, 0) format 0 subtable and whose <c>post</c>
    ///     table is version 2.0 with standard Macintosh names, like the fonts of pdf.js issue1350.pdf: codes 0x20, 0x41,
    ///     0x42, 0x56, 0x5A, and 0x7E select the glyphs space, A, B, V, Z, and a glyph with the stored name uni263A.
    /// </summary>
    /// <returns>The program.</returns>
    private static byte[] MacRomanPostProgram() =>
        SyntheticFontBuilder.Font()
            .AddTable("cmap", SyntheticFontBuilder.Cmap((1, 0, SyntheticFontBuilder.Format0Subtable(
                [(0x20, SyntheticFontBuilder.SpaceGlyph), (0x41, SyntheticFontBuilder.AGlyph), (0x42, SyntheticFontBuilder.BGlyph),
                    (0x56, SyntheticFontBuilder.VGlyph), (0x5A, SyntheticFontBuilder.ZGlyph), (0x7E, SyntheticFontBuilder.SmileGlyph)]))))
            .AddTable("post", SyntheticFontBuilder.PostFormat2([0, 36, 37, 57, 98, 142, 258, 61, 3], "uni263A"))
            .Build();

    /// <summary>
    ///     Proves the fallback of issue #84: a symbolic simple TrueType font with no /Encoding and an empty ToUnicode CMap
    ///     takes the Unicode text and the glyph name of each code from the embedded program (code to glyph through the
    ///     (1, 0) subtable, glyph to name through the <c>post</c> table's standard Macintosh and stored names, name to
    ///     text through the Adobe Glyph List); the empty CMap is still reported, and a /BaseFont hex string with a byte
    ///     order mark and embedded NULs is decoded as the font name and reported.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetUnicode_SymbolicTrueTypeWithoutEncoding_PostNamesThroughMacRomanCmap()
    {
        // Arrange: the font of issue1350.pdf in miniature
        var resolver = new TestObjectResolver();
        var dictionary = WithProgram(SimpleFont("TrueType", null), "FontFile2", MacRomanPostProgram(), flags: SymbolicFlags);
        byte[] baseFont = [0xFE, 0xFF, .. Encoding.BigEndianUnicode.GetBytes("ABCDEF\0+Arial-Bold\0MT")];
        dictionary["BaseFont"] = new PdfString(baseFont, PdfStringFormat.Hexadecimal);
        dictionary["ToUnicode"] = resolver.Add(1, TextStream(EmptyToUnicode));

        // Act
        var font = PdfDocumentFont.Load(dictionary, resolver);

        // Assert: text and names for every code the (1, 0) subtable maps; nothing for the others
        Assert.Equal(["A", "V", " ", "\u263A"], new[] { 0x41, 0x56, 0x20, 0x7E }.Select(font.GetUnicode));
        Assert.Equal(["A", "V", "space", "uni263A"], new[] { 0x41, 0x56, 0x20, 0x7E }.Select(font.GetGlyphName));
        Assert.Null(font.GetUnicode(0x99));
        Assert.Null(font.GetGlyphName(0x99));
        Assert.False(font.HasToUnicode);

        // Assert: the name of the string /BaseFont, and both defects reported
        Assert.Equal("ABCDEF+Arial-BoldMT", font.BaseFontName);
        Assert.Contains(font.Issues, issue => issue.Message == "The ToUnicode CMap maps no codes; it is ignored.");
        Assert.Contains(font.Issues, issue => issue.Message == "The /BaseFont entry is a string, not a name; its text is used as the font name.");
    }

    /// <summary>
    ///     Proves that a symbolic TrueType font whose only character map is the (3, 0) subtable under 0xF000 takes its
    ///     text and glyph names from the <c>post</c> table.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetUnicode_SymbolicTrueTypeSymbolCmap_PostNames()
    {
        // Arrange: codes 0x41 and 0x56 map under 0xF000 to the glyphs A and V, which the post table names A and V
        var program = SyntheticFontBuilder.Font()
            .AddTable("cmap", SyntheticFontBuilder.CmapFormat4(3, 0, [(0xF041, SyntheticFontBuilder.AGlyph), (0xF056, SyntheticFontBuilder.VGlyph)]))
            .AddTable("post", SyntheticFontBuilder.PostFormat2([0, 36, 37, 57]))
            .Build();

        // Act
        var font = PdfDocumentFont.Load(WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", program, flags: SymbolicFlags), new TestObjectResolver());

        // Assert: the glyphs, names, and text of the mapped codes, none for an unmapped code
        Assert.Equal([1, 3, 0], new[] { 0x41, 0x56, 0x42 }.Select(code => font.GetGlyphId(code)!.Value));
        Assert.Equal(["A", "V"], new[] { 0x41, 0x56 }.Select(font.GetUnicode));
        Assert.Equal(["A", "V"], new[] { 0x41, 0x56 }.Select(font.GetGlyphName));
        Assert.Null(font.GetUnicode(0x42));
    }

    /// <summary>
    ///     Proves that a version 1.0 <c>post</c> table names glyphs by their IDs in the standard Macintosh order.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetUnicode_SymbolicTrueTypePostFormat1_StandardNamesByGlyphId()
    {
        // Arrange: code 0x30 selects glyph 4, which a version 1.0 table names "exclam"
        var program = SyntheticFontBuilder.Font()
            .AddTable("cmap", SyntheticFontBuilder.Cmap((1, 0, SyntheticFontBuilder.Format0Subtable([(0x30, SyntheticFontBuilder.ADieresisGlyph)]))))
            .AddTable("post", SyntheticFontBuilder.PostFormat1())
            .Build();

        // Act
        var font = PdfDocumentFont.Load(WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", program, flags: SymbolicFlags), new TestObjectResolver());

        // Assert
        Assert.Equal(("!", "exclam"), (font.GetUnicode(0x30), font.GetGlyphName(0x30)));
    }

    /// <summary>
    ///     Proves the precedence of the Unicode sources: a ToUnicode CMap overrides only the codes it maps; a code it
    ///     maps to an empty destination has no text and no name-derived fallback; every other code falls back to the
    ///     encoding, the program's character map, and its glyph names. The glyph names are not affected.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetUnicode_PartialToUnicode_OverridesOnlyItsCodes()
    {
        // Arrange: a symbolic font whose CMap maps 0x41 to X and 0x5A to nothing
        var resolver = new TestObjectResolver();
        var dictionary = WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", MacRomanPostProgram(), flags: SymbolicFlags);
        dictionary["ToUnicode"] = resolver.Add(1, TextStream(PartialToUnicode));

        // Act
        var font = PdfDocumentFont.Load(dictionary, resolver);

        // Assert: the CMap wins for the code it maps; the empty destination gives no text; other codes use the program
        Assert.True(font.HasToUnicode);
        Assert.Equal("X", font.GetUnicode(0x41));
        Assert.Null(font.GetUnicode(0x5A));
        Assert.Equal(["V", "B", "\u263A"], new[] { 0x56, 0x42, 0x7E }.Select(font.GetUnicode));
        Assert.Equal(["A", "Z"], new[] { 0x41, 0x5A }.Select(font.GetGlyphName));
        Assert.Empty(font.Issues);
    }

    /// <summary>
    ///     Proves that a nonsymbolic TrueType font without /Encoding keeps the WinAnsiEncoding names for the codes it
    ///     defines, and takes text and names from the program only for codes WinAnsiEncoding leaves undefined.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetUnicode_NonsymbolicTrueTypeWithoutEncoding_EncodingFirstThenProgram()
    {
        // Arrange: code 0x41 (A in WinAnsiEncoding) and code 0x01 (undefined there) both select glyphs through (1, 0)
        var program = SyntheticFontBuilder.Font()
            .AddTable("cmap", SyntheticFontBuilder.Cmap((1, 0, SyntheticFontBuilder.Format0Subtable(
                [(0x41, SyntheticFontBuilder.BGlyph), (0x01, SyntheticFontBuilder.SmileGlyph)]))))
            .AddTable("post", SyntheticFontBuilder.PostFormat2([0, 36, 37, 57, 98, 142, 258], "uni263A"))
            .Build();

        // Act
        var font = PdfDocumentFont.Load(WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", program), new TestObjectResolver());

        // Assert: the encoding decides code 0x41 (not the post name B of its glyph); the program decides code 0x01
        Assert.Equal(("A", "A"), (font.GetUnicode(0x41), font.GetGlyphName(0x41)));
        Assert.Equal(("\u263A", "uni263A"), (font.GetUnicode(0x01), font.GetGlyphName(0x01)));
    }

    /// <summary>
    ///     Proves that the reason for unmapped codes names only the sources the font has: the encoding, plus the
    ///     character map and glyph names of an embedded TrueType program.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetUnmappedReason_TrueTypeProgram_NamesConsultedSources()
    {
        // Arrange: symbolic fonts with a program that has a character map and post names, and one without post names
        var resolver = new TestObjectResolver();
        var named = PdfDocumentFont.Load(WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", MacRomanPostProgram(), flags: SymbolicFlags), resolver);
        var unnamedProgram = SyntheticFontBuilder.Font().AddTable("post", SyntheticFontBuilder.Post(0)).Build();
        var unnamed = PdfDocumentFont.Load(WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", unnamedProgram, flags: SymbolicFlags), resolver);

        // Act / Assert
        Assert.Equal(
            "no ToUnicode map, and the encoding, and the character map and glyph names of the font program, give no text for these codes",
            named.GetUnmappedReason());
        Assert.Equal(
            "no ToUnicode map, and the encoding and the character map of the font program give no text for these codes",
            unnamed.GetUnmappedReason());
    }

    /// <summary>
    ///     Proves that a /BaseFont string is decoded as a text string (UTF-16BE with a byte order mark, or
    ///     PDFDocEncoding) with NULs removed, that a decoded standard font name still identifies the standard font, that
    ///     a string with no usable text falls back to the font descriptor's /FontName (or no name), and that each case
    ///     is reported.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_Load_BaseFontString_DecodedWithFallback()
    {
        // Arrange: a PDFDocEncoding string, a string of NULs with a descriptor name, and one without a descriptor
        var resolver = new TestObjectResolver();
        var literal = SimpleFont("Type1", null);
        literal["BaseFont"] = new PdfString("Helvetica"u8.ToArray());
        var blank = WithProgram(SimpleFont("TrueType", null), "FontFile2", MacRomanPostProgram(), flags: SymbolicFlags);
        blank["BaseFont"] = new PdfString(new byte[] { 0xFE, 0xFF, 0, 0, 0, 0 }, PdfStringFormat.Hexadecimal);
        ((PdfDictionary)blank["FontDescriptor"])["FontName"] = new PdfName("ABCDEF+Descriptor-Name");
        var empty = SimpleFont("Type1", null);
        empty["BaseFont"] = new PdfString(Array.Empty<byte>());

        // Act
        var literalFont = PdfDocumentFont.Load(literal, resolver);
        var blankFont = PdfDocumentFont.Load(blank, resolver);
        var emptyFont = PdfDocumentFont.Load(empty, resolver);

        // Assert: the decoded string names the font, and the standard font
        Assert.Equal(("Helvetica", PdfStandardFontName.Helvetica), (literalFont.BaseFontName, literalFont.StandardFont));
        Assert.Contains(literalFont.Issues, issue => issue.Message.StartsWith("The /BaseFont entry is a string, not a name", StringComparison.Ordinal));

        // Assert: the descriptor's name replaces a string without text; with no descriptor the name stays empty
        Assert.Equal("ABCDEF+Descriptor-Name", blankFont.BaseFontName);
        Assert.Contains(blankFont.Issues, issue => issue.Message.StartsWith("The /BaseFont entry is a string that holds no usable text", StringComparison.Ordinal));
        Assert.Equal(string.Empty, emptyFont.BaseFontName);
        Assert.Contains(emptyFont.Issues, issue => issue.Message.StartsWith("The /BaseFont entry is a string that holds no usable text", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a descriptor name that replaces an unusable /BaseFont string identifies the standard font too, so
    ///     that the widths come from its AFM metrics.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_Load_BaseFontStringDescriptorNameIsStandardFont_UsesAfmWidths()
    {
        // Arrange: a Type 1 font without widths whose /BaseFont string is empty and whose descriptor names Helvetica
        var dictionary = SimpleFont("Type1", null);
        dictionary["BaseFont"] = new PdfString(Array.Empty<byte>());
        dictionary["FontDescriptor"] = new PdfDictionary
        {
            ["Type"] = new PdfName("FontDescriptor"),
            ["FontName"] = new PdfName("Helvetica"),
            ["Flags"] = new PdfInteger(NonsymbolicFlags),
        };

        // Act
        var font = PdfDocumentFont.Load(dictionary, new TestObjectResolver());

        // Assert: the name, the standard font, and the Helvetica AFM width of A (667)
        Assert.Equal(("Helvetica", PdfStandardFontName.Helvetica), (font.BaseFontName, font.StandardFont));
        Assert.Equal(0.667, font.GetWidth(0x41), 10);
    }

    /// <summary>
    ///     Proves that the reason for unmapped codes does not claim the glyph names of a program were consulted when the
    ///     program has no character map to select glyphs with.
    /// </summary>
    [Fact]
    public void PdfDocumentFont_GetUnmappedReason_PostNamesWithoutCmap_NamesNoProgramSources()
    {
        // Arrange: a program with post names but no cmap table
        var program = SyntheticFontBuilder.Font()
            .RemoveTable("cmap")
            .AddTable("post", SyntheticFontBuilder.PostFormat2([0, 36, 37, 57]))
            .Build();

        // Act
        var font = PdfDocumentFont.Load(WithProgram(SimpleFont("TrueType", "Test"), "FontFile2", program, flags: SymbolicFlags), new TestObjectResolver());

        // Assert: no code selects a glyph, no name is given, and the reason names only the encoding
        Assert.Null(font.GetUnicode(0x41));
        Assert.Null(font.GetGlyphName(0x41));
        Assert.Equal("no ToUnicode map, and the encoding gives no text for these codes", font.GetUnmappedReason());
    }
}
