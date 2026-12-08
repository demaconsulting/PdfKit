using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Subsystem tests for the Fonts subsystem.
/// </summary>
/// <remarks>
///     Each test drives the subsystem through its interface (the standard fonts as <see cref="PdfFont"/> and the
///     font dictionary they add to a document) with the real units and embedded data; nothing is mocked. The
///     object model is a documented dependency.
/// </remarks>
public class FontsSubsystemTests
{
    /// <summary>
    ///     Proves that all 14 standard fonts load from the embedded data with their PostScript names and metrics.
    /// </summary>
    [Fact]
    public void FontsSubsystem_StandardFonts_All14_LoadNamesAndMetrics()
    {
        // Act / Assert: every font has its AFM font name and plausible metrics and widths
        foreach (var name in Enum.GetValues<PdfStandardFontName>())
        {
            PdfFont font = PdfStandardFont.Get(name);
            var afm = AfmParser.Parse(FontDataResources.ReadText(font.BaseFontName + ".afm"));
            Assert.Equal(afm.FontName, font.BaseFontName);
            Assert.True(font.Metrics.Ascent > 0);
            Assert.True(font.Metrics.Descent < 0);
            Assert.True(font.Metrics.BoundingBox.Width > 0);
            Assert.True(font.MeasureWidth(" ", 1000) > 0);
        }
    }

    /// <summary>
    ///     Proves that the metrics and widths of Helvetica match its Adobe font metrics.
    /// </summary>
    [Fact]
    public void FontsSubsystem_Metrics_Helvetica_MatchAdobeMetrics()
    {
        // Arrange: Helvetica as a font
        PdfFont font = PdfStandardFont.Helvetica;

        // Act / Assert: the AFM global values and the widths of A, H, and space at 1000 points
        Assert.Equal(718, font.Metrics.CapHeight);
        Assert.Equal(523, font.Metrics.XHeight);
        Assert.Equal(718, font.Metrics.Ascent);
        Assert.Equal(-207, font.Metrics.Descent);
        Assert.Equal(667, font.MeasureWidth("A", 1000), 10);
        Assert.Equal(722, font.MeasureWidth("H", 1000), 10);
        Assert.Equal(278, font.MeasureWidth(" ", 1000), 10);
    }

    /// <summary>
    ///     Proves that text is encoded with WinAnsiEncoding for the text fonts and the built-in encodings for Symbol
    ///     and ZapfDingbats.
    /// </summary>
    [Fact]
    public void FontsSubsystem_Encoding_TextAndSymbolicFonts_UseTheirEncodings()
    {
        // Act: encode text for each kind of font
        var winAnsi = PdfStandardFont.CourierBold.Encode("Caf\u00E9 \u20AC5", PdfUnmappableCharacterHandling.Throw);
        var symbol = PdfStandardFont.Symbol.Encode("\u03C0\u2264\u221E", PdfUnmappableCharacterHandling.Throw);
        var dingbats = PdfStandardFont.ZapfDingbats.Encode("\u2713\u2714", PdfUnmappableCharacterHandling.Throw);

        // Assert: WinAnsi codes, Symbol's pi, less-or-equal, and infinity, and ZapfDingbats' check marks
        Assert.Equal([0x43, 0x61, 0x66, 0xE9, 0x20, 0x80, 0x35], winAnsi);
        Assert.Equal([0x70, 0xA3, 0xA5], symbol);
        Assert.Equal([0x33, 0x34], dingbats);
    }

    /// <summary>
    ///     Proves that characters the font cannot encode are substituted or rejected as the caller chooses.
    /// </summary>
    [Fact]
    public void FontsSubsystem_UnmappableCharacters_SubstituteOrReject()
    {
        // Arrange: Hebrew text, which no standard font covers
        const string text = "\u05E9\u05DC\u05D5\u05DD";

        // Act: encode it with substitution for a text font and ZapfDingbats
        var helvetica = PdfStandardFont.Helvetica.Encode(text);
        var dingbats = PdfStandardFont.ZapfDingbats.Encode(text);

        // Assert: question marks, spaces, and a rejection naming the first character
        Assert.Equal([0x3F, 0x3F, 0x3F, 0x3F], helvetica);
        Assert.Equal([0x20, 0x20, 0x20, 0x20], dingbats);
        Assert.False(PdfStandardFont.TimesRoman.CanEncode(text));
        var exception = Assert.Throws<ArgumentException>(
            () => PdfStandardFont.TimesRoman.Encode(text, PdfUnmappableCharacterHandling.Throw));
        Assert.Contains("U+05E9", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that text is measured at a font size with and without kerning, and that the line height follows
    ///     the ascent and descent.
    /// </summary>
    [Fact]
    public void FontsSubsystem_Measurement_KerningAndLineHeight_ScaleWithFontSize()
    {
        // Arrange: Helvetica at 12 points
        PdfFont font = PdfStandardFont.Helvetica;

        // Act: measure "AV" both ways and the line height
        var plain = font.MeasureWidth("AV", 12);
        var kerned = font.MeasureWidth("AV", 12, kerning: true);
        var lineHeight = font.GetLineHeight(12);

        // Assert: (667 + 667) × 12 / 1000, 70 units closer with kerning, and (718 + 207) × 12 / 1000
        Assert.Equal(16.008, plain, 10);
        Assert.Equal(15.168, kerned, 10);
        Assert.Equal(11.1, lineHeight, 10);
    }

    /// <summary>
    ///     Proves that each standard font adds a Type1 font dictionary naming it, with WinAnsiEncoding for the text
    ///     fonts only, and returns the reference the document assigned.
    /// </summary>
    [Fact]
    public void FontsSubsystem_FontDictionary_EachFont_AddsType1Dictionary()
    {
        // Arrange: a document-like collector of added objects
        var added = new List<PdfObject>();
        PdfReference Add(PdfObject value)
        {
            added.Add(value);
            return new PdfReference(added.Count, 0);
        }

        // Act / Assert: one dictionary per font, as its resource refers to it
        foreach (var name in Enum.GetValues<PdfStandardFontName>())
        {
            PdfFont font = PdfStandardFont.Get(name);
            var resource = font.CreateResource(Add);
            var dictionary = Assert.IsType<PdfDictionary>(added[^1]);
            Assert.Equal(new PdfReference(added.Count, 0), resource.Reference);
            Assert.Equal(new PdfName("Type1"), dictionary["Subtype"]);
            Assert.Equal(new PdfName(font.BaseFontName), dictionary["BaseFont"]);
            Assert.Equal(
                name is not (PdfStandardFontName.Symbol or PdfStandardFontName.ZapfDingbats),
                dictionary.ContainsKey("Encoding"));
        }

        Assert.Equal(14, added.Count);
    }

    /// <summary>
    ///     Proves that Adobe's notice is embedded together with the font metrics it must accompany.
    /// </summary>
    [Fact]
    public void FontsSubsystem_Notices_AdobeNoticeEmbeddedWithMetrics()
    {
        // Act: read the notice and the glyph list headers
        var notice = FontDataResources.ReadText(FontDataResources.AdobeNoticeFileName);
        var glyphList = FontDataResources.ReadText(FontDataResources.GlyphListFileName);
        var zapf = FontDataResources.ReadText(FontDataResources.ZapfDingbatsGlyphListFileName);

        // Assert: the notice paragraph and the BSD license headers are present
        Assert.Contains("14 PostScript(R) AFM files it accompanies", notice, StringComparison.Ordinal);
        Assert.Contains("Redistribution and use in source and binary forms", glyphList, StringComparison.Ordinal);
        Assert.Contains("Redistribution and use in source and binary forms", zapf, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the font data is stored compressed to at most a third of its size and restored unmodified,
    ///     and that a font loads its metrics from it.
    /// </summary>
    [Fact]
    public void FontsSubsystem_FontData_StoredCompressed_RestoredUnmodified()
    {
        // Arrange: the embedded font data resources
        var assembly = typeof(FontDataResources).Assembly;
        var names = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(FontDataResources.ResourcePrefix, StringComparison.Ordinal))
            .ToList();

        // Act: measure the stored and the restored size of every file, and hash the Times-Roman metrics
        long stored = 0;
        long restored = 0;
        foreach (var name in names)
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            stored += stream.Length;
            var fileName = name[FontDataResources.ResourcePrefix.Length..^FontDataResources.ResourceSuffix.Length];
            restored += FontDataResources.ReadBytes(fileName).Length;
        }

        var hash = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(FontDataResources.ReadBytes("Times-Roman.afm")));

        // Assert: at most a third of the size, the checksum recorded at import, and the font's metrics from it
        Assert.True(stored * 3 <= restored, $"The font data is stored in {stored} of {restored} bytes.");
        Assert.Equal("86136B527A5ACEE0C3283D56A6B68FC6A3D60982EB3BB0FB6CC54E83ECC8D77A", hash);
        Assert.Equal(683, PdfStandardFont.TimesRoman.Metrics.Ascent);
    }
}
