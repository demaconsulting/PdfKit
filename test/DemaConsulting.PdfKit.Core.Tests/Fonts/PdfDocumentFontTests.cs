using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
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
    private static PdfArray Integers(params long[] values) => new(values.Select(value => (PdfObject)new PdfInteger(value)));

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
            Assert.NotEmpty(font.Warnings);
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
        Assert.Empty(font.Warnings);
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
        Assert.Contains(cycleFont.Warnings, warning => warning.Contains("usecmap", StringComparison.Ordinal));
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
        Assert.Contains(cjk.Warnings, warning => warning.Contains("UniGB-UCS2-H", StringComparison.Ordinal));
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
        Assert.Single(font.Warnings);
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
        Assert.Single(font.Warnings);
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

        var program = PdfStream.Create("font program"u8, [PdfName.FlateDecode], streamDictionary);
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
        Assert.Empty(font.Warnings);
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
        Assert.Equal(2, font.Warnings.Count);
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
        Assert.Empty(font.Warnings);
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
        Assert.Equal(3, simpleFont.Warnings.Count);
        Assert.Equal("A", simpleFont.GetUnicode(0x41));
        Assert.Single(emptyMapFont.Warnings);
        Assert.Equal(2, noDescendantFont.Warnings.Count);
        Assert.Equal((PdfDocumentFontKind.Unknown, 0x0102), (noDescendantFont.Kind, noDescendantFont.ReadCode([1, 2], out _)));
        Assert.Equal(1.0, noDescendantFont.GetWidth(0x0102), 10);
        Assert.Single(badMapFont.Warnings);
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
}
