using System.Text;
using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the PdfStandardFont unit (PdfStandardFont and PdfStandardFontName).
/// </summary>
/// <remarks>
///     Widths are checked against values copied from the Adobe AFM files and against the Helvetica and Helvetica-Bold
///     width tables that ReviewCenter (same owner) maintains independently of this library; the WinAnsi character set
///     is checked against the .NET Windows-1252 code page.
/// </remarks>
public class PdfStandardFontTests
{
    /// <summary>
    ///     ReviewCenter's Helvetica widths of the characters 32 to 126 (Helvetica-Oblique has the same widths).
    /// </summary>
    private static readonly int[] ReviewCenterHelveticaWidths =
    [
        278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
        1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778,
        667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
        333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
        556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584,
    ];

    /// <summary>
    ///     ReviewCenter's Helvetica-Bold widths of the characters 32 to 126.
    /// </summary>
    private static readonly int[] ReviewCenterHelveticaBoldWidths =
    [
        278, 333, 474, 556, 556, 889, 722, 238, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 333, 333, 584, 584, 584, 611,
        975, 722, 722, 722, 722, 667, 611, 778, 722, 278, 556, 722, 611, 833, 722, 778,
        667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 333, 278, 333, 584, 556,
        333, 556, 611, 556, 611, 556, 333, 611, 611, 278, 278, 556, 278, 889, 611, 611,
        611, 611, 389, 556, 333, 611, 556, 778, 556, 556, 500, 389, 280, 389, 584,
    ];

    /// <summary>
    ///     Gets every standard font name with its PostScript name.
    /// </summary>
    public static TheoryData<PdfStandardFontName, string> FontNames => new()
    {
        { PdfStandardFontName.Helvetica, "Helvetica" },
        { PdfStandardFontName.HelveticaBold, "Helvetica-Bold" },
        { PdfStandardFontName.HelveticaOblique, "Helvetica-Oblique" },
        { PdfStandardFontName.HelveticaBoldOblique, "Helvetica-BoldOblique" },
        { PdfStandardFontName.TimesRoman, "Times-Roman" },
        { PdfStandardFontName.TimesBold, "Times-Bold" },
        { PdfStandardFontName.TimesItalic, "Times-Italic" },
        { PdfStandardFontName.TimesBoldItalic, "Times-BoldItalic" },
        { PdfStandardFontName.Courier, "Courier" },
        { PdfStandardFontName.CourierBold, "Courier-Bold" },
        { PdfStandardFontName.CourierOblique, "Courier-Oblique" },
        { PdfStandardFontName.CourierBoldOblique, "Courier-BoldOblique" },
        { PdfStandardFontName.Symbol, "Symbol" },
        { PdfStandardFontName.ZapfDingbats, "ZapfDingbats" },
    };

    /// <summary>
    ///     Gets the 12 text fonts, which use WinAnsiEncoding.
    /// </summary>
    public static TheoryData<PdfStandardFontName> TextFonts => new(
        Enum.GetValues<PdfStandardFontName>()
            .Where(name => name is not (PdfStandardFontName.Symbol or PdfStandardFontName.ZapfDingbats)));

    /// <summary>
    ///     Proves that every standard font has its single instance, its name, and its PostScript name.
    /// </summary>
    /// <param name="name">The standard font.</param>
    /// <param name="baseFontName">Its PostScript name.</param>
    [Theory]
    [MemberData(nameof(FontNames))]
    public void PdfStandardFont_Get_EveryFont_ReturnsSingleInstanceWithNames(PdfStandardFontName name, string baseFontName)
    {
        // Act: get the font twice
        var font = PdfStandardFont.Get(name);
        var again = PdfStandardFont.Get(name);

        // Assert: the same instance, with its names
        Assert.Same(font, again);
        Assert.Equal(name, font.Name);
        Assert.Equal(baseFontName, font.BaseFontName);
    }

    /// <summary>
    ///     Proves that the static properties return the instances <see cref="PdfStandardFont.Get"/> returns.
    /// </summary>
    [Fact]
    public void PdfStandardFont_Properties_EveryFont_MatchesGet()
    {
        // Arrange: the 14 properties in enumeration order
        PdfStandardFont[] properties =
        [
            PdfStandardFont.Helvetica, PdfStandardFont.HelveticaBold, PdfStandardFont.HelveticaOblique,
            PdfStandardFont.HelveticaBoldOblique, PdfStandardFont.TimesRoman, PdfStandardFont.TimesBold,
            PdfStandardFont.TimesItalic, PdfStandardFont.TimesBoldItalic, PdfStandardFont.Courier,
            PdfStandardFont.CourierBold, PdfStandardFont.CourierOblique, PdfStandardFont.CourierBoldOblique,
            PdfStandardFont.Symbol, PdfStandardFont.ZapfDingbats,
        ];

        // Act / Assert: each property is the instance of its name
        var names = Enum.GetValues<PdfStandardFontName>();
        Assert.Equal(names.Length, properties.Length);
        for (var index = 0; index < names.Length; index++)
        {
            Assert.Same(PdfStandardFont.Get(names[index]), properties[index]);
        }
    }

    /// <summary>
    ///     Proves that an undefined font name is rejected.
    /// </summary>
    [Fact]
    public void PdfStandardFont_Get_UndefinedName_ThrowsArgumentOutOfRangeException()
    {
        // Act / Assert: no font has the value 14
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfStandardFont.Get((PdfStandardFontName)14));
    }

    /// <summary>
    ///     Proves that the 14 PostScript names and the common aliases (family names with comma or hyphen styles and
    ///     MT or PS suffixes) find their standard fonts.
    /// </summary>
    /// <param name="name">The font name.</param>
    /// <param name="expected">The standard font it refers to.</param>
    [Theory]
    [InlineData("Helvetica", PdfStandardFontName.Helvetica)]
    [InlineData("Times-BoldItalic", PdfStandardFontName.TimesBoldItalic)]
    [InlineData("ZapfDingbats", PdfStandardFontName.ZapfDingbats)]
    [InlineData("Arial", PdfStandardFontName.Helvetica)]
    [InlineData("ArialMT", PdfStandardFontName.Helvetica)]
    [InlineData("Arial,Bold", PdfStandardFontName.HelveticaBold)]
    [InlineData("Arial-BoldMT", PdfStandardFontName.HelveticaBold)]
    [InlineData("Arial-ItalicMT", PdfStandardFontName.HelveticaOblique)]
    [InlineData("Arial,BoldItalic", PdfStandardFontName.HelveticaBoldOblique)]
    [InlineData("Helvetica,Italic", PdfStandardFontName.HelveticaOblique)]
    [InlineData("TimesNewRoman", PdfStandardFontName.TimesRoman)]
    [InlineData("TimesNewRomanPSMT", PdfStandardFontName.TimesRoman)]
    [InlineData("TimesNewRomanPS-BoldMT", PdfStandardFontName.TimesBold)]
    [InlineData("Times New Roman,Italic", PdfStandardFontName.TimesItalic)]
    [InlineData("Times", PdfStandardFontName.TimesRoman)]
    [InlineData("CourierNew", PdfStandardFontName.Courier)]
    [InlineData("CourierNewPS-BoldItalicMT", PdfStandardFontName.CourierBoldOblique)]
    [InlineData("courier,bold", PdfStandardFontName.CourierBold)]
    [InlineData("Symbol,Bold", PdfStandardFontName.Symbol)]
    [InlineData("Dingbats", PdfStandardFontName.ZapfDingbats)]
    public void PdfStandardFont_TryGetByName_NamesAndAliases_FindFont(string name, PdfStandardFontName expected)
    {
        // Act: look the name up
        var found = PdfStandardFont.TryGetByName(name, out var font);

        // Assert: the standard font it refers to
        Assert.True(found);
        Assert.Equal(expected, font!.Name);
    }

    /// <summary>
    ///     Proves that names of other fonts, unknown styles, and subset-tagged names are not standard fonts, and that
    ///     a null name is refused.
    /// </summary>
    /// <param name="name">The font name.</param>
    [Theory]
    [InlineData("Verdana")]
    [InlineData("Arial-Black")]
    [InlineData("Helvetica-Narrow")]
    [InlineData("ABCDEF+Helvetica")]
    [InlineData("")]
    public void PdfStandardFont_TryGetByName_OtherNames_NotFound(string name)
    {
        // Act / Assert: no standard font
        Assert.False(PdfStandardFont.TryGetByName(name, out var font));
        Assert.Null(font);
        Assert.Throws<ArgumentNullException>(() => PdfStandardFont.TryGetByName(null!, out _));
    }

    /// <summary>
    ///     Proves that glyph widths are found by glyph name, including glyphs WinAnsiEncoding does not reach, and
    ///     that the built-in encodings are StandardEncoding for text fonts and the AFM encodings for symbolic fonts.
    /// </summary>
    [Fact]
    public void PdfStandardFont_TryGetGlyphWidth_ByNameAndBuiltInEncodings()
    {
        // Act: look up widths by name
        var found = PdfStandardFont.Helvetica.TryGetGlyphWidth("A", out var width);
        var turkish = PdfStandardFont.TimesRoman.TryGetGlyphWidth("dotlessi", out var turkishWidth);
        var missing = PdfStandardFont.Helvetica.TryGetGlyphWidth("nosuchglyph", out var missingWidth);

        // Assert: the AFM widths, and nothing for an unknown glyph
        Assert.Equal((true, 667.0), (found, width));
        Assert.Equal((true, 278.0), (turkish, turkishWidth));
        Assert.Equal((false, 0.0), (missing, missingWidth));

        // Assert: StandardEncoding's right single quotation mark for the text fonts, the AFM glyphs for Symbol and ZapfDingbats
        Assert.Equal("quoteright", PdfStandardFont.Courier.GetBuiltInEncoding().GetGlyphName(0x27));
        Assert.Equal("alpha", PdfStandardFont.Symbol.GetBuiltInEncoding().GetGlyphName(0x61));
        Assert.Equal("a1", PdfStandardFont.ZapfDingbats.GetBuiltInEncoding().GetGlyphName(0x21));
    }

    /// <summary>
    ///     Proves that Helvetica reports the metrics of its AFM file.
    /// </summary>
    [Fact]
    public void PdfStandardFont_Metrics_Helvetica_MatchAfmValues()
    {
        // Act: read the metrics
        var metrics = PdfStandardFont.Helvetica.Metrics;

        // Assert: the AFM values
        Assert.Equal(718, metrics.Ascent);
        Assert.Equal(-207, metrics.Descent);
        Assert.Equal(718, metrics.CapHeight);
        Assert.Equal(523, metrics.XHeight);
        Assert.Equal(new PdfRectangle(-166, -225, 1000, 931), metrics.BoundingBox);
        Assert.Equal(0, metrics.ItalicAngle);
        Assert.False(metrics.IsFixedPitch);
        Assert.Equal(-100, metrics.UnderlinePosition);
        Assert.Equal(50, metrics.UnderlineThickness);
    }

    /// <summary>
    ///     Proves that Times-Roman and Courier report the metrics of their AFM files.
    /// </summary>
    [Fact]
    public void PdfStandardFont_Metrics_TimesAndCourier_MatchAfmValues()
    {
        // Act: read both fonts' metrics
        var times = PdfStandardFont.TimesRoman.Metrics;
        var courier = PdfStandardFont.Courier.Metrics;

        // Assert: the AFM values
        Assert.Equal(683, times.Ascent);
        Assert.Equal(-217, times.Descent);
        Assert.Equal(662, times.CapHeight);
        Assert.Equal(450, times.XHeight);
        Assert.Equal(629, courier.Ascent);
        Assert.Equal(-157, courier.Descent);
        Assert.True(courier.IsFixedPitch);
        Assert.Equal(new PdfRectangle(-23, -250, 715, 805), courier.BoundingBox);
    }

    /// <summary>
    ///     Proves that the metrics Symbol and ZapfDingbats do not state are derived from their bounding boxes.
    /// </summary>
    [Fact]
    public void PdfStandardFont_Metrics_SymbolicFonts_DerivedFromBoundingBox()
    {
        // Act: read both fonts' metrics
        var symbol = PdfStandardFont.Symbol.Metrics;
        var dingbats = PdfStandardFont.ZapfDingbats.Metrics;

        // Assert: ascent and descent from the box, cap height from the ascent, x-height 0
        Assert.Equal(1010, symbol.Ascent);
        Assert.Equal(-293, symbol.Descent);
        Assert.Equal(1010, symbol.CapHeight);
        Assert.Equal(0, symbol.XHeight);
        Assert.Equal(820, dingbats.Ascent);
        Assert.Equal(-143, dingbats.Descent);
    }

    /// <summary>
    ///     Proves that the Helvetica, Helvetica-Oblique, and Helvetica-Bold widths of the characters 32 to 126 match
    ///     ReviewCenter's independent tables, including the WinAnsi apostrophe (191) where the AFM code 39 is the
    ///     right quote (222).
    /// </summary>
    [Fact]
    public void PdfStandardFont_MeasureWidth_HelveticaAsciiRange_MatchesReviewCenterTables()
    {
        // Act / Assert: every printable ASCII character at 1000 points measures its width
        for (var code = 32; code <= 126; code++)
        {
            var text = ((char)code).ToString();
            Assert.Equal(ReviewCenterHelveticaWidths[code - 32], PdfStandardFont.Helvetica.MeasureWidth(text, 1000), 10);
            Assert.Equal(ReviewCenterHelveticaWidths[code - 32], PdfStandardFont.HelveticaOblique.MeasureWidth(text, 1000), 10);
            Assert.Equal(ReviewCenterHelveticaBoldWidths[code - 32], PdfStandardFont.HelveticaBold.MeasureWidth(text, 1000), 10);
        }
    }

    /// <summary>
    ///     Proves that widths are looked up by glyph name: the apostrophe and right quote differ, and the euro sign,
    ///     which the AFM file leaves unencoded, has its width.
    /// </summary>
    [Fact]
    public void PdfStandardFont_MeasureWidth_GlyphNameLookup_UsesWinAnsiGlyphs()
    {
        // Arrange: Helvetica
        var font = PdfStandardFont.Helvetica;

        // Act / Assert: apostrophe 191, right quote 222, Euro 556, A 667, H 722, space 278 and non-breaking space 278
        Assert.Equal(191, font.MeasureWidth("'", 1000), 10);
        Assert.Equal(222, font.MeasureWidth("\u2019", 1000), 10);
        Assert.Equal(556, font.MeasureWidth("\u20AC", 1000), 10);
        Assert.Equal(667, font.MeasureWidth("A", 1000), 10);
        Assert.Equal(722, font.MeasureWidth("H", 1000), 10);
        Assert.Equal(278, font.MeasureWidth(" ", 1000), 10);
        Assert.Equal(278, font.MeasureWidth("\u00A0", 1000), 10);
    }

    /// <summary>
    ///     Proves that the AFM kerning pairs are applied by code, and that Courier, which has none, is not kerned.
    /// </summary>
    [Fact]
    public void PdfStandardFont_MeasureWidth_KerningPairs_FollowAfm()
    {
        // Act: measure "AV" and "To" with and without kerning
        var helvetica = PdfStandardFont.Helvetica.MeasureWidth("AV", 1000, kerning: true);
        var helveticaTo = PdfStandardFont.Helvetica.MeasureWidth("To", 1000, kerning: true);
        var times = PdfStandardFont.TimesRoman.MeasureWidth("AV", 1000, kerning: true);
        var courierKerned = PdfStandardFont.Courier.MeasureWidth("AV", 1000, kerning: true);
        var courierPlain = PdfStandardFont.Courier.MeasureWidth("AV", 1000);

        // Assert: 667 + 667 − 70, 611 + 556 − 120, 722 + 722 − 135, and Courier unchanged at 1200
        Assert.Equal(1264, helvetica, 10);
        Assert.Equal(1047, helveticaTo, 10);
        Assert.Equal(1309, times, 10);
        Assert.Equal(1200, courierKerned, 10);
        Assert.Equal(courierPlain, courierKerned, 10);
    }

    /// <summary>
    ///     Proves that a glyph at two codes is kerned at both: the space (0x20) and the non-breaking space (0xA0).
    /// </summary>
    [Fact]
    public void PdfStandardFont_MeasureWidth_GlyphAtTwoCodes_KernedAtBoth()
    {
        // Arrange: Helvetica, which kerns "space T" by -50
        var font = PdfStandardFont.Helvetica;

        // Act: measure both spaces before T with kerning
        var space = font.MeasureWidth(" T", 1000, kerning: true);
        var nonBreaking = font.MeasureWidth("\u00A0T", 1000, kerning: true);

        // Assert: 278 + 611 − 50 for both
        Assert.Equal(839, space, 10);
        Assert.Equal(839, nonBreaking, 10);
    }

    /// <summary>
    ///     Proves that every text font can encode every character of the WinAnsi character set, with a positive width.
    /// </summary>
    /// <param name="name">The text font.</param>
    [Theory]
    [MemberData(nameof(TextFonts))]
    public void PdfStandardFont_CanEncode_TextFonts_CoverWindows1252(PdfStandardFontName name)
    {
        // Arrange: the font and the Windows-1252 code page as an independent oracle
        var font = PdfStandardFont.Get(name);
        var windows1252 = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

        // Act / Assert: every defined character from 0x20 encodes to its own code
        for (var code = 0x20; code <= 0xFF; code++)
        {
            if (code is 0x7F or 0x81 or 0x8D or 0x8F or 0x90 or 0x9D)
            {
                continue;
            }

            var text = windows1252.GetString([(byte)code]);
            Assert.True(font.CanEncode(text), $"{font.BaseFontName} cannot encode 0x{code:X2}");
            Assert.Equal([(byte)code], font.Encode(text, PdfUnmappableCharacterHandling.Throw));
            Assert.True(font.MeasureWidth(text, 1000) > 0, $"{font.BaseFontName} has no width at 0x{code:X2}");
        }
    }

    /// <summary>
    ///     Proves that typical non-ASCII text encodes to its WinAnsi codes.
    /// </summary>
    [Fact]
    public void PdfStandardFont_Encode_WinAnsiCharacters_ReturnsCodes()
    {
        // Act: encode the euro sign, a left double quote, an em dash, and e acute
        var codes = PdfStandardFont.TimesRoman.Encode("\u20AC\u201C\u2014\u00E9");

        // Assert: their WinAnsi codes
        Assert.Equal([0x80, 0x93, 0x97, 0xE9], codes);
    }

    /// <summary>
    ///     Proves that a text font substitutes the question mark for characters outside WinAnsi, or rejects them.
    /// </summary>
    [Fact]
    public void PdfStandardFont_Encode_UnmappableCharacters_SubstituteQuestionMarkOrThrow()
    {
        // Arrange: Helvetica and text with a CJK character and an emoji
        var font = PdfStandardFont.Helvetica;
        const string text = "a\u4E2Db\U0001F600";

        // Act: encode with substitution, then with rejection
        var codes = font.Encode(text);
        var exception = Assert.Throws<ArgumentException>(() => font.Encode(text, PdfUnmappableCharacterHandling.Throw));

        // Assert: one question mark per character (the emoji is one character), and the first one is named
        Assert.Equal([0x61, 0x3F, 0x62, 0x3F], codes);
        Assert.Contains("U+4E2D", exception.Message, StringComparison.Ordinal);
        Assert.Contains("index 1", exception.Message, StringComparison.Ordinal);
        Assert.False(font.CanEncode(text));
    }

    /// <summary>
    ///     Proves that Symbol encodes Greek letters, including the Greek forms of Delta, Omega, and mu, and the
    ///     Adobe Glyph List forms of the same glyphs.
    /// </summary>
    [Fact]
    public void PdfStandardFont_Encode_SymbolGreek_ReturnsBuiltInCodes()
    {
        // Act: encode alpha, beta, Greek Delta, Omega, and mu, then the increment, ohm, and micro signs
        var greek = PdfStandardFont.Symbol.Encode("\u03B1\u03B2\u0394\u03A9\u03BC", PdfUnmappableCharacterHandling.Throw);
        var signs = PdfStandardFont.Symbol.Encode("\u2206\u2126\u00B5", PdfUnmappableCharacterHandling.Throw);

        // Assert: Symbol's built-in codes
        Assert.Equal([0x61, 0x62, 0x44, 0x57, 0x6D], greek);
        Assert.Equal([0x44, 0x57, 0x6D], signs);
        Assert.Equal(631, PdfStandardFont.Symbol.MeasureWidth("\u03B1", 1000), 10);
        Assert.Equal([0x3F], PdfStandardFont.Symbol.Encode("A"));
    }

    /// <summary>
    ///     Proves that ZapfDingbats encodes its dingbats and substitutes the space, as it has no question mark.
    /// </summary>
    [Fact]
    public void PdfStandardFont_Encode_ZapfDingbats_MapsDingbatsAndSubstitutesSpace()
    {
        // Act: encode the first two scissors and the last dingbat, then a letter
        var dingbats = PdfStandardFont.ZapfDingbats.Encode("\u2701\u2702\u27BE", PdfUnmappableCharacterHandling.Throw);
        var letter = PdfStandardFont.ZapfDingbats.Encode("A");

        // Assert: the built-in codes, and the space for the letter
        Assert.Equal([0x21, 0x22, 0xFE], dingbats);
        Assert.Equal([0x20], letter);
        Assert.Equal(974, PdfStandardFont.ZapfDingbats.MeasureWidth("\u2701", 1000), 10);
    }

    /// <summary>
    ///     Proves that a text font's dictionary names the font and WinAnsiEncoding and is added through the callback.
    /// </summary>
    [Fact]
    public void PdfStandardFont_CreateResource_TextFont_AddsWinAnsiType1Dictionary()
    {
        // Arrange: a callback that records the added object
        var added = new List<PdfObject>();
        var reference = new PdfReference(12, 0);

        // Act: create the resource of Helvetica-Bold
        var resource = PdfStandardFont.HelveticaBold.CreateResource(value =>
        {
            added.Add(value);
            return reference;
        });

        // Assert: one Type1 font dictionary with the encoding, referred to by the resource
        var dictionary = Assert.IsType<PdfDictionary>(Assert.Single(added));
        Assert.Equal(new PdfName("Font"), dictionary["Type"]);
        Assert.Equal(new PdfName("Type1"), dictionary["Subtype"]);
        Assert.Equal(new PdfName("Helvetica-Bold"), dictionary["BaseFont"]);
        Assert.Equal(new PdfName("WinAnsiEncoding"), dictionary["Encoding"]);
        Assert.Equal(4, dictionary.Count);
        Assert.Same(reference, resource.Reference);
    }

    /// <summary>
    ///     Proves that the symbolic fonts' dictionaries name no encoding, so readers use the built-in encodings.
    /// </summary>
    [Fact]
    public void PdfStandardFont_CreateResource_SymbolicFonts_OmitEncoding()
    {
        // Arrange: a callback that records the added objects
        var added = new List<PdfObject>();
        PdfReference Add(PdfObject value)
        {
            added.Add(value);
            return new PdfReference(added.Count, 0);
        }

        // Act: create the resources of Symbol and ZapfDingbats
        PdfStandardFont.Symbol.CreateResource(Add);
        PdfStandardFont.ZapfDingbats.CreateResource(Add);

        // Assert: no /Encoding entry in either
        Assert.Equal(2, added.Count);
        Assert.All(added, value => Assert.False(Assert.IsType<PdfDictionary>(value).ContainsKey("Encoding")));
        Assert.Equal(new PdfName("ZapfDingbats"), ((PdfDictionary)added[1])["BaseFont"]);
    }

    /// <summary>
    ///     Proves that creating a resource requires the callback.
    /// </summary>
    [Fact]
    public void PdfStandardFont_CreateResource_NullCallback_ThrowsArgumentNullException()
    {
        // Act / Assert: the callback is required
        Assert.Throws<ArgumentNullException>(() => PdfStandardFont.Courier.CreateResource(null!));
    }

    /// <summary>
    ///     Proves that whole metric values become font units and that fractions, values beyond the short range,
    ///     and non-numbers are reported as corrupt data.
    /// </summary>
    [Fact]
    public void PdfStandardFont_ToFontUnits_WholeAndInvalidValues_ConvertOrThrow()
    {
        // Act / Assert: whole values, including the limits of the range, convert exactly
        Assert.Equal(667, PdfStandardFont.ToFontUnits(667.0));
        Assert.Equal(-120, PdfStandardFont.ToFontUnits(-120.0));
        Assert.Equal(short.MaxValue, PdfStandardFont.ToFontUnits(32767.0));
        Assert.Equal(short.MinValue, PdfStandardFont.ToFontUnits(-32768.0));

        // Act / Assert: anything else is corrupt data
        Assert.Throws<PdfFormatException>(() => PdfStandardFont.ToFontUnits(667.5));
        Assert.Throws<PdfFormatException>(() => PdfStandardFont.ToFontUnits(32768.0));
        Assert.Throws<PdfFormatException>(() => PdfStandardFont.ToFontUnits(-32769.0));
        Assert.Throws<PdfFormatException>(() => PdfStandardFont.ToFontUnits(double.NaN));
    }
}
