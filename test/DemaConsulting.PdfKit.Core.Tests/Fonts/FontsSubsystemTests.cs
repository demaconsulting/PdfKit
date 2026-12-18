using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Filters;
using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Subsystem tests for the Fonts subsystem.
/// </summary>
/// <remarks>
///     Each test drives the subsystem through its interface (the standard fonts as <see cref="PdfFont"/> and the
///     font dictionary they add to a document) with the real units and embedded data; nothing is mocked. The
///     object model is a documented dependency. The embedded-font tests drive the font program units (reading,
///     character maps, subsetting, and ToUnicode maps) together on the real OFL font fixtures, checking the programs
///     written with the independent <see cref="SfntTestReader"/> and <see cref="ToUnicodeTestParser"/>.
/// </remarks>
[Collection(PredefinedCMapRegistry.CollectionName)]
public class FontsSubsystemTests
{
    /// <summary>
    ///     Proves that all 14 standard fonts load from the embedded data with their PostScript names and metrics.
    /// </summary>
    [Fact]
    public void FontsSubsystem_StandardFonts_All14_LoadNamesAndMetrics()
    {
        // Act / Assert: every font has its AFM font name and plausible metrics and widths
        foreach (var font in Enum.GetValues<PdfStandardFontName>().Select(name => (PdfFont)PdfStandardFont.Get(name)))
        {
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
    ///     Proves that the pair adjustments and per-character advances of a standard font and an embedded font are the
    ///     adjustments the measured width includes.
    /// </summary>
    [Fact]
    public void FontsSubsystem_KerningLookup_PairsAndAdvances_MatchMeasuredWidth()
    {
        // Arrange: Helvetica, whose AFM kerns A V by -70 and V A by -80, and the synthetic font whose kern table kerns A V
        PdfFont helvetica = PdfStandardFont.Helvetica;
        var synthetic = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());

        // Act: look up the pairs and measure the advances of "AVA" at 12 points
        var pair = helvetica.GetKerning('A', 'V', 12);
        var advances = helvetica.GetAdvances("AVA", 12, kerning: true);
        var embeddedAdvances = synthetic.GetAdvances("AV", 10, kerning: true);

        // Assert: -70 × 12 / 1000, the glyph widths with each pair adjustment added to the first glyph's advance, and
        // sums equal to the measured widths
        Assert.Equal(-0.84, pair, 10);
        Assert.Equal([(667 - 70) * 12 / 1000.0, (667 - 80) * 12 / 1000.0, 667 * 12 / 1000.0], advances);
        Assert.Equal(helvetica.MeasureWidth("AVA", 12, kerning: true), advances.Sum(), 10);
        Assert.Equal((600 + SyntheticFontBuilder.KernAV) * 10 / 1000.0, embeddedAdvances[0], 10);
        Assert.Equal(synthetic.MeasureWidth("AV", 10, kerning: true), embeddedAdvances.Sum(), 10);
        Assert.Equal(SyntheticFontBuilder.KernAV * 10 / 1000.0, synthetic.GetGlyphKerning(SyntheticFontBuilder.AGlyph, SyntheticFontBuilder.VGlyph, 10), 10);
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

    /// <summary>
    ///     Proves that real TrueType and OpenType fonts are read with their names, outlines, and embedding
    ///     permissions.
    /// </summary>
    [Fact]
    public void FontsSubsystem_EmbeddedFontLoading_OpenSansAndSourceSans3_ReadNamesAndOutlines()
    {
        // Act: read the two real fonts
        var openSans = SfntReader.ReadFace(FontFixtures.OpenSans(), 0);
        var sourceSans = SfntReader.ReadFace(FontFixtures.SourceSans3(), 0);

        // Assert: names, outline formats, glyph counts, units per em, and unrestricted embedding
        Assert.Equal((FontFixtures.OpenSansName, false, 1140, 2048), (openSans.PostScriptName, openSans.IsCff, openSans.GlyphCount, openSans.UnitsPerEm));
        Assert.Equal((FontFixtures.SourceSans3Name, true, 2478, 1000), (sourceSans.PostScriptName, sourceSans.IsCff, sourceSans.GlyphCount, sourceSans.UnitsPerEm));
        Assert.Equal(0, openSans.Os2!.EmbeddingPermissions);
        Assert.Equal(0, sourceSans.Os2!.EmbeddingPermissions);
    }

    /// <summary>
    ///     Proves that each face of a real two-face collection is read as the font it was assembled from.
    /// </summary>
    [Fact]
    public void FontsSubsystem_FontCollections_TwoFaceCollection_ReadsEachFace()
    {
        // Arrange: the collection of Open Sans and Source Sans 3
        var collection = FontFixtures.Collection();

        // Act: count and read the faces
        var count = SfntReader.GetFaceCount(collection);
        var first = SfntReader.ReadFace(collection, 0);
        var second = SfntReader.ReadFace(collection, 1);

        // Assert: two faces with the names and advances of the standalone fonts
        Assert.Equal(2, count);
        Assert.Equal(FontFixtures.OpenSansName, first.PostScriptName);
        Assert.Equal(FontFixtures.SourceSans3Name, second.PostScriptName);
        Assert.Equal(1295, first.GetAdvanceWidth(36));
        Assert.Equal(544, second.GetAdvanceWidth(2));
    }

    /// <summary>
    ///     Proves that the font-wide metrics and glyph advances of a real font are read as the font states them.
    /// </summary>
    [Fact]
    public void FontsSubsystem_EmbeddedMetrics_OpenSans_ReadsFontMetrics()
    {
        // Act: read Open Sans
        var face = SfntReader.ReadFace(FontFixtures.OpenSans(), 0);

        // Assert: the values fontTools reports for the fixture, in font units
        Assert.Equal((-1124, -557, 2460, 2146), (face.XMin, face.YMin, face.XMax, face.YMax));
        Assert.Equal((2189, -600, 0), (face.Ascender, face.Descender, face.LineGap));
        Assert.Equal(new SfntOs2(4, 0, 400, 0x01C0, 0, 2189, -600, 0, 1096, 1462), face.Os2);
        Assert.Equal((0.0, false, -100, 50), (face.ItalicAngle, face.IsFixedPitch, face.UnderlinePosition, face.UnderlineThickness));
        Assert.Equal(1229, face.GetAdvanceWidth(0));
        Assert.Equal(1295, face.GetAdvanceWidth(36));
    }

    /// <summary>
    ///     Proves that text maps to the glyphs of real fonts through their character maps, and characters a font
    ///     lacks map to .notdef.
    /// </summary>
    [Fact]
    public void FontsSubsystem_CharacterMap_OpenSans_MapsTextToGlyphs()
    {
        // Arrange: the character maps of both real fonts
        var openSans = CmapTable.Read(SfntReader.ReadFace(FontFixtures.OpenSans(), 0));
        var sourceSans = CmapTable.Read(SfntReader.ReadFace(FontFixtures.SourceSans3(), 0));

        // Act / Assert: A, H, x, e acute, euro, and A dieresis; a supplementary character Open Sans lacks
        Assert.Equal([36, 43, 91, 171, 539, 134], "AHx\u00E9\u20AC\u00C4".Select(character => openSans.GetGlyphId(character)));
        Assert.Equal(0, openSans.GetGlyphId(0x1F600));
        Assert.Equal([2, 2118], "A\u20AC".Select(character => sourceSans.GetGlyphId(character)));
    }

    /// <summary>
    ///     Proves that kerning pairs are reported from a font's kern table, and fonts without one are not kerned.
    /// </summary>
    [Fact]
    public void FontsSubsystem_EmbeddedKerning_KernTable_ReportsPairAdjustments()
    {
        // Act: read the synthetic font's kern table and Open Sans, which has none
        var kerned = SfntReader.ReadFace(SyntheticFontBuilder.Font().Build(), 0).Kerning;
        var plain = SfntReader.ReadFace(FontFixtures.OpenSans(), 0).Kerning;

        // Assert: the synthetic pairs, and no pairs for Open Sans
        Assert.Equal(SyntheticFontBuilder.KernAV, kerned.GetKerning(SyntheticFontBuilder.AGlyph, SyntheticFontBuilder.VGlyph));
        Assert.Equal(0, plain.PairCount);
        Assert.Equal(0, plain.GetKerning(36, 57));
    }

    /// <summary>
    ///     Proves that an embedded font's GPOS kern feature takes precedence over its kern table, which is used only
    ///     when there is no GPOS kerning, and that Source Sans 3 is kerned through GPOS alone.
    /// </summary>
    [Fact]
    public void FontsSubsystem_EmbeddedKerning_GposAndKernTable_GposTakesPrecedence()
    {
        // Arrange: the synthetic font with its kern table (A V -80), and with a GPOS kern feature (A V -90) added
        var gpos = SyntheticFontBuilder.GposKern(
            SyntheticFontBuilder.PairPosFormat1([(SyntheticFontBuilder.AGlyph, [(SyntheticFontBuilder.VGlyph, -90)])]));
        var kernOnly = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        var both = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().AddTable("GPOS", gpos).Build());
        var sourceSans = PdfEmbeddedFont.Load(FontFixtures.SourceSans3());

        // Act / Assert: the kern table alone, GPOS instead of it, and a GPOS-only font kerned from its kern feature
        Assert.Equal(SyntheticFontBuilder.KernAV * 10 / 1000.0, kernOnly.MeasureWidth("AV", 10, kerning: true) - kernOnly.MeasureWidth("AV", 10), 10);
        Assert.Equal(-90 * 10 / 1000.0, both.MeasureWidth("AV", 10, kerning: true) - both.MeasureWidth("AV", 10), 10);
        Assert.Equal(-66 * 10 / 1000.0, sourceSans.MeasureWidth("To", 10, kerning: true) - sourceSans.MeasureWidth("To", 10), 10);
    }

    /// <summary>
    ///     Proves that a subset of a real TrueType font is a valid font program that holds only the glyphs shown and
    ///     their components, at their original glyph IDs.
    /// </summary>
    [Fact]
    public void FontsSubsystem_Subsetting_OpenSans_KeepsUsedGlyphsAndComponents()
    {
        // Arrange: Open Sans and the glyphs of "A\u00C4" (A dieresis is a composite of A and the dieresis, glyph 106)
        var data = FontFixtures.OpenSans();
        var face = SfntReader.ReadFace(data, 0);
        var cmap = CmapTable.Read(face);
        var used = "A\u00C4".Select(character => cmap.GetGlyphId(character)).ToList();

        // Act: subset the font
        var subset = TrueTypeSubsetter.Subset(face, GlyfTable.Read(face), used);

        // Assert: a small valid program whose kept glyphs hold the original outlines and whose others are empty (the
        // .notdef glyph of Open Sans is itself empty, so it has no data to keep)
        var reader = SfntTestReader.Parse(subset);
        var original = SfntTestReader.Parse(data);
        Assert.True(reader.TableChecksumsValid());
        Assert.True(reader.FileChecksumValid());
        Assert.Equal(135, reader.GlyphCount);
        var kept = Enumerable.Range(0, reader.GlyphCount).Where(glyph => reader.GetGlyphLengths()[glyph] > 0);
        Assert.Equal([36, 106, 134], kept);
        Assert.Equal(original.GetGlyph(134), reader.GetGlyph(134)[..original.GetGlyph(134).Length]);
        Assert.True(subset.Length * 10 < data.Length, $"The subset has {subset.Length} of {data.Length} bytes.");
        Assert.False(reader.Tables.ContainsKey("cmap"));
    }

    /// <summary>
    ///     Proves that a subset of a real CFF font is a CID-keyed program, read back by the library as one, that holds
    ///     the charstrings of the glyphs shown (and the components of the accented one) at their original glyph IDs.
    /// </summary>
    [Fact]
    public void FontsSubsystem_Subsetting_SourceSans3_KeepsUsedCharStringsAtStableIds()
    {
        // Arrange: Source Sans 3 and the glyphs of "A\u00C4"
        var data = FontFixtures.SourceSans3();
        var face = SfntReader.ReadFace(data, 0);
        var cmap = CmapTable.Read(face);
        var used = "A\u00C4".Select(character => cmap.GetGlyphId(character)).ToList();
        var whole = SfntTestReader.Parse(data).GetTable("CFF ");

        // Act: subset the CFF table and read it back with the library's reader
        var program = CffSubsetter.Subset(whole, used, "ABCDEF+" + FontFixtures.SourceSans3Name);
        var reader = CffFontReader.Read(program, new List<string>());

        // Assert: a CID-keyed program of the highest used glyph plus one, with CIDs equal to glyph IDs
        Assert.NotNull(reader);
        Assert.True(reader.IsCidKeyed);
        Assert.Equal(used.Max() + 1, reader.GlyphCount);
        Assert.All(used, glyph => Assert.Equal(glyph, reader.GetGlyphIdForCid(glyph)));

        // Assert: the used glyphs have the original charstrings, and the program is a fraction of the table
        var original = CffTestReader.Parse(whole);
        var subset = CffTestReader.Parse(program);
        Assert.All(used, glyph => Assert.Equal(original.CharStrings[glyph], subset.CharStrings[glyph]));
        Assert.True(program.Length * 10 < whole.Length, $"The subset has {program.Length} of {whole.Length} bytes.");
    }

    /// <summary>
    ///     Proves that both faces of a real collection are extracted into standalone font programs.
    /// </summary>
    [Fact]
    public void FontsSubsystem_WholeEmbedding_CollectionFaces_StandaloneFontPrograms()
    {
        // Arrange: the collection
        var collection = FontFixtures.Collection();

        // Act: extract both faces
        var trueType = TrueTypeSubsetter.ExtractFace(SfntReader.ReadFace(collection, 0));
        var cff = TrueTypeSubsetter.ExtractFace(SfntReader.ReadFace(collection, 1));

        // Assert: valid programs that read back as the original fonts, the CFF one without its signature
        var trueTypeReader = SfntTestReader.Parse(trueType);
        var cffReader = SfntTestReader.Parse(cff);
        Assert.True(trueTypeReader.FileChecksumValid());
        Assert.True(cffReader.FileChecksumValid());
        Assert.Equal(SfntTestReader.Parse(FontFixtures.OpenSans()).GetTable("glyf"), trueTypeReader.GetTable("glyf"));
        Assert.Equal(SfntTestReader.Parse(FontFixtures.SourceSans3()).GetTable("CFF "), cffReader.GetTable("CFF "));
        Assert.False(cffReader.Tables.ContainsKey("DSIG"));
        Assert.Equal((FontFixtures.OpenSansName, 1140), (SfntReader.ReadFace(trueType, 0).PostScriptName, SfntReader.ReadFace(trueType, 0).GlyphCount));
        Assert.True(SfntReader.ReadFace(cff, 0).IsCff);
    }

    /// <summary>
    ///     Proves that a ToUnicode CMap maps the glyph IDs of text shown with a real font back to the text, and a
    ///     glyph that shows no text of its own to no text.
    /// </summary>
    [Fact]
    public void FontsSubsystem_ToUnicode_GlyphTexts_MapBackToText()
    {
        // Arrange: the glyphs of a text in Open Sans, each with the character it shows, plus a ligature glyph and a
        // combining ring glyph that shows no text of its own (the second glyph of a cluster)
        const string text = "H\u00E9 \u20AC";
        var cmap = CmapTable.Read(SfntReader.ReadFace(FontFixtures.OpenSans(), 0));
        var glyphs = text.Select(character => cmap.GetGlyphId(character)).ToList();
        var map = glyphs.Zip(text).DistinctBy(pair => pair.First).ToDictionary(pair => pair.First, pair => pair.Second.ToString());
        map[1000] = "ffi";
        var ring = cmap.GetGlyphId(0x030A);

        // Act: write the CMap and parse it with the independent parser
        var parsed = ToUnicodeTestParser.Parse(ToUnicodeCMapWriter.Write(map, [ring]));

        // Assert: the glyph sequence maps back to the text, the ligature to its three characters, and the ring to
        // nothing, so the glyphs with the ring still extract as the text
        Assert.Equal(text, string.Concat(glyphs.Select(glyph => parsed[glyph])));
        Assert.Equal("ffi", parsed[1000]);
        Assert.Equal(text, string.Concat(glyphs.Append(ring).Select(glyph => parsed[glyph])));
    }

    /// <summary>
    ///     Proves that damaged real fonts and unsupported fonts are rejected with the documented exceptions.
    /// </summary>
    [Fact]
    public void FontsSubsystem_MalformedFonts_DamagedOrUnsupported_Rejected()
    {
        // Arrange: a truncated Open Sans, an Open Sans whose head magic number is damaged, a CID-keyed CFF font, and
        // a font whose composite glyph refers to itself
        var truncated = FontFixtures.OpenSans()[..1000];
        var damaged = FontFixtures.OpenSans();
        damaged[SfntTestReader.Parse(damaged).Tables["head"].Offset + 12] ^= 0xFF;
        var cidKeyed = SyntheticFontBuilder.CffFont(includeRos: true).Build();
        var cyclic = SyntheticFontBuilder.GlyphFont([
            SyntheticFontBuilder.FillerGlyph(12),
            SyntheticFontBuilder.CompositeGlyph([new SyntheticFontBuilder.CompositeComponent(1, 0, 0)]),
        ]).Build();
        var truncatedCharStrings = SyntheticFontBuilder.CffFont().AddTable("CFF ", SyntheticFontBuilder.Cff(3)[..^1]).Build();
        var truncatedOutline = SyntheticFontBuilder.GlyphFont([
            SyntheticFontBuilder.FillerGlyph(12),
            SyntheticFontBuilder.SimpleGlyph([(0, 0, true), (100, 0, true), (50, 80, true)])[..16],
        ]).Build();

        // Act / Assert: damage is a format error and unsupported outlines are an unsupported feature
        Assert.Throws<PdfFormatException>(() => SfntReader.ReadFace(truncated, 0));
        Assert.Throws<PdfFormatException>(() => SfntReader.ReadFace(damaged, 0));
        Assert.Throws<PdfUnsupportedFeatureException>(() => SfntReader.ReadFace(cidKeyed, 0));
        Assert.Throws<PdfFormatException>(() => GlyfTable.Read(SfntReader.ReadFace(cyclic, 0)));
        Assert.Throws<PdfFormatException>(() => PdfEmbeddedFont.Load(truncatedCharStrings));
        Assert.Throws<PdfFormatException>(() => PdfEmbeddedFont.Load(truncatedOutline));
    }

    /// <summary>
    ///     Proves that an embedded font adds a Type0 composite font with its descendant, descriptor, font program,
    ///     and ToUnicode map to a document, and completes them with a subset, widths, and text for the glyphs shown.
    /// </summary>
    [Fact]
    public void FontsSubsystem_CompositeFontDictionary_OpenSans_AddsAndCompletesType0Font()
    {
        // Arrange: Open Sans and a collector standing in for a document
        PdfFont font = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        var objects = new TestImageCollector();

        // Act: add the font, record the glyphs of a text, and complete the font
        var resource = font.CreateResource(objects.Add);
        resource.RecordUse(font.MapText("H\u00E9", PdfUnmappableCharacterHandling.Substitute));
        resource.Complete((id, value) => objects.Objects[id.Number - 1] = value);

        // Assert: five objects linked as a Type0 font over a CIDFontType2 with an identity CID-to-GID map
        Assert.Equal(5, objects.Objects.Count);
        var type0 = Assert.IsType<PdfDictionary>(objects.Objects[resource.Reference.Id.Number - 1]);
        Assert.Equal((new PdfName("Type0"), new PdfName("Identity-H")), (type0["Subtype"], type0["Encoding"]));
        var cidFont = Assert.IsType<PdfDictionary>(objects.Objects[1]);
        Assert.Equal((new PdfName("CIDFontType2"), new PdfName("Identity")), (cidFont["Subtype"], cidFont["CIDToGIDMap"]));
        Assert.Equal(new[] { 0L, 43, 171 }, Assert.IsType<PdfArray>(cidFont["W"]).OfType<PdfInteger>().Select(item => item.Value));

        // Assert: the subset program and the ToUnicode map of H (43) and é (171)
        var descriptor = Assert.IsType<PdfDictionary>(objects.Objects[2]);
        var program = SfntTestReader.Parse(TestImageCollector.Inflate(objects.GetStream(descriptor["FontFile2"])));
        Assert.Equal(172, program.GlyphCount);
        var map = ToUnicodeTestParser.Parse(TestImageCollector.Inflate(objects.GetStream(type0["ToUnicode"])));
        Assert.Equal(new Dictionary<int, string> { [0] = string.Empty, [43] = "H", [171] = "\u00E9" }, map);
    }

    /// <summary>
    ///     Proves that embedding permissions refuse restricted and bitmap-only fonts with the license exception, and
    ///     that a font forbidding subsetting is embedded whole.
    /// </summary>
    [Fact]
    public void FontsSubsystem_EmbeddingPermissions_FsTypeVariants_RefusedOrEmbeddedWhole()
    {
        // Act / Assert: restricted and bitmap-only fonts are refused, with their permissions
        Assert.Equal(0x0002, Assert.Throws<PdfFontLicenseException>(() => PdfEmbeddedFont.Load(SyntheticFontBuilder.Font(fsType: 0x0002).Build())).EmbeddingPermissions);
        Assert.Equal(0x0200, Assert.Throws<PdfFontLicenseException>(() => PdfEmbeddedFont.Load(SyntheticFontBuilder.Font(fsType: 0x0200).Build())).EmbeddingPermissions);

        // Act: embed a font that forbids subsetting and show one glyph
        var whole = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font(fsType: 0x0104).Build());
        var objects = new TestImageCollector();
        var resource = whole.CreateResource(objects.Add);
        resource.RecordUse(whole.MapText("A", PdfUnmappableCharacterHandling.Substitute));
        resource.Complete((id, value) => objects.Objects[id.Number - 1] = value);

        // Assert: the program holds every glyph of the face and the name has no subset tag
        var program = SfntTestReader.Parse(TestImageCollector.Inflate(Assert.IsType<PdfStream>(objects.Objects[3])));
        Assert.Equal(9, program.GlyphCount);
        Assert.Equal(new PdfName("Synthetic-Regular"), Assert.IsType<PdfDictionary>(objects.Objects[0])["BaseFont"]);
    }

    /// <summary>
    ///     Proves that text shown with an embedded font is encoded as two-byte glyph IDs that address the same glyphs
    ///     in the subset, so content written before the subset stays valid.
    /// </summary>
    [Fact]
    public void FontsSubsystem_GlyphIdentifiers_OpenSans_CodesAddressSubsetGlyphs()
    {
        // Arrange: Open Sans and the original font program
        var data = FontFixtures.OpenSans();
        var font = PdfEmbeddedFont.Load(data);
        var original = SfntTestReader.Parse(data);

        // Act: encode Ä and €, then subset the font for them through its resource
        var codes = font.Encode("\u00C4\u20AC", PdfUnmappableCharacterHandling.Throw);
        var objects = new TestImageCollector();
        var resource = font.CreateResource(objects.Add);
        resource.RecordUse(font.MapText("\u00C4\u20AC", PdfUnmappableCharacterHandling.Throw));
        resource.Complete((id, value) => objects.Objects[id.Number - 1] = value);
        var subset = SfntTestReader.Parse(TestImageCollector.Inflate(Assert.IsType<PdfStream>(objects.Objects[3])));

        // Assert: the codes are the glyph IDs 134 and 539, whose outlines the subset holds at the same IDs
        Assert.Equal([0, 134, 2, 27], codes);
        foreach (var glyph in new[] { 134, 539 })
        {
            Assert.Equal(original.GetGlyph(glyph), subset.GetGlyph(glyph)[..original.GetGlyph(glyph).Length]);
            Assert.Equal(original.GetAdvanceWidth(glyph), subset.GetAdvanceWidth(glyph));
        }
    }

    /// <summary>
    ///     Writes a font's dictionary (and, for embedded fonts, its completed objects) into an in-memory document
    ///     after recording a text's glyphs, and loads it back as a decoded font.
    /// </summary>
    /// <param name="font">The font to write.</param>
    /// <param name="text">The text whose glyphs are shown.</param>
    /// <param name="resolver">The in-memory document receiving the objects.</param>
    /// <returns>The decoded font.</returns>
    private static PdfDocumentFont WriteAndDecode(PdfFont font, string text, TestObjectResolver resolver)
    {
        var next = 0;
        var resource = font.CreateResource(value => resolver.Add(++next, value));
        resource.RecordUse(font.MapText(text, PdfUnmappableCharacterHandling.Substitute));
        resource.Complete((id, value) => resolver.Add(id.Number, value));
        return PdfDocumentFont.Load(Assert.IsType<PdfDictionary>(resolver.Resolve(resource.Reference)), resolver);
    }

    /// <summary>
    ///     Decodes a string shown with a decoded font into text, code by code.
    /// </summary>
    /// <param name="font">The decoded font.</param>
    /// <param name="bytes">The string bytes.</param>
    /// <returns>The text, with U+FFFD for codes without text.</returns>
    private static string DecodeText(PdfDocumentFont font, byte[] bytes) =>
        string.Concat(font.ReadCodes(bytes).Select(code => font.GetUnicode(code.CharacterCode) ?? Rune.ReplacementChar.ToString()));

    /// <summary>
    ///     Proves that the fonts the library writes are split into codes by their type: one byte for standard
    ///     fonts and two bytes for embedded composite fonts.
    /// </summary>
    [Fact]
    public void FontsSubsystem_CharacterCodes_WrittenFonts_SplitByFontType()
    {
        // Arrange: Helvetica and Open Sans written to an in-memory document
        var helvetica = WriteAndDecode(PdfStandardFont.Helvetica, "Hi", new TestObjectResolver());
        PdfFont openSansFont = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        var openSans = WriteAndDecode(openSansFont, "Hi", new TestObjectResolver());

        // Act: split the encoded text into codes
        var helveticaCodes = helvetica.ReadCodes(PdfStandardFont.Helvetica.Encode("Hi"));
        var openSansCodes = openSans.ReadCodes(openSansFont.Encode("Hi"));

        // Assert: one-byte codes for the standard font, two-byte glyph IDs for the embedded font
        Assert.Equal(new PdfCharacterCode[] { new('H', 1), new('i', 1) }, helveticaCodes);
        Assert.Equal(new PdfCharacterCode[] { new(43, 2), new(76, 2) }, openSansCodes);
        Assert.False(helvetica.IsComposite);
        Assert.True(openSans.IsComposite);
    }

    /// <summary>
    ///     Proves that text written with a standard text font, Symbol, and an embedded font with its ToUnicode map
    ///     decodes back to the same text.
    /// </summary>
    [Fact]
    public void FontsSubsystem_DecodeUnicode_WrittenFonts_TextRoundTrips()
    {
        // Arrange: three fonts written to an in-memory document and the text each shows
        const string latin = "H\u00E9llo \u20AC\u2019";
        const string greek = "\u03B1\u03B2\u2211";
        const string mixed = "fi\u00C4\u20AC\U0001F600";
        PdfFont openSansFont = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        var helvetica = WriteAndDecode(PdfStandardFont.Helvetica, latin, new TestObjectResolver());
        var symbol = WriteAndDecode(PdfStandardFont.Symbol, greek, new TestObjectResolver());
        var openSans = WriteAndDecode(openSansFont, mixed, new TestObjectResolver());

        // Act: decode the encoded texts
        var latinText = DecodeText(helvetica, PdfStandardFont.Helvetica.Encode(latin));
        var greekText = DecodeText(symbol, PdfStandardFont.Symbol.Encode(greek));
        var mixedText = DecodeText(openSans, openSansFont.Encode("fi\u00C4\u20AC"));

        // Assert: the same texts back
        Assert.Equal(latin, latinText);
        Assert.Equal(greek, greekText);
        Assert.Equal("fi\u00C4\u20AC", mixedText);
    }

    /// <summary>
    ///     Proves that the codes of an embedded composite font map to CIDs and glyph IDs equal to the glyph IDs the
    ///     library wrote, and that standard fonts have neither.
    /// </summary>
    [Fact]
    public void FontsSubsystem_Cids_EmbeddedFont_CidsAndGlyphIdsAreGlyphIds()
    {
        // Arrange: Open Sans written to an in-memory document
        var source = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        var font = WriteAndDecode(source, "A\u20AC", new TestObjectResolver());
        var helvetica = WriteAndDecode(PdfStandardFont.Helvetica, "A", new TestObjectResolver());

        // Act: map the codes of A and €
        Assert.True(source.TryGetGlyphId('A', out var glyphA));
        Assert.True(source.TryGetGlyphId(0x20AC, out var glyphEuro));

        // Assert: CID and glyph ID equal the glyph ID; the standard font has no CIDs or glyph IDs
        Assert.Equal((glyphA, glyphA), (font.GetCid(glyphA), font.GetGlyphId(glyphA)));
        Assert.Equal((glyphEuro, glyphEuro), (font.GetCid(glyphEuro), font.GetGlyphId(glyphEuro)));
        Assert.Equal(PdfDocumentFontKind.Type0CidFontType2, font.Kind);
        Assert.Null(helvetica.GetCid('A'));
        Assert.Null(helvetica.GetGlyphId('A'));
    }

    /// <summary>
    ///     Proves that the decoded widths of written fonts equal the widths the library measures with: the AFM widths
    ///     of a standard font without /Widths and the /W widths of an embedded font.
    /// </summary>
    [Fact]
    public void FontsSubsystem_Widths_WrittenFonts_MatchMeasuredWidths()
    {
        // Arrange: Times-Roman and Open Sans written to an in-memory document
        var source = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        var font = WriteAndDecode(source, "Wi", new TestObjectResolver());
        var times = WriteAndDecode(PdfStandardFont.TimesRoman, "Wi", new TestObjectResolver());
        Assert.True(source.TryGetGlyphId('W', out var glyphW));

        // Act / Assert: each decoded width at size 1 equals the measured width at 1000 points / 1000
        Assert.Equal(PdfStandardFont.TimesRoman.MeasureWidth("W", 1000) / 1000, times.GetWidth('W'), 10);
        Assert.Equal(PdfStandardFont.TimesRoman.MeasureWidth("\u00E9", 1000) / 1000, times.GetWidth(0xE9), 10);
        Assert.Equal(source.GetAdvanceWidth(glyphW) / 1000, font.GetWidth(glyphW), 3);
        Assert.Equal(1.0, font.GetWidth(1), 10);
    }

    /// <summary>
    ///     Proves that a simple TrueType font embedding a program but stating no /Widths takes the widths the library
    ///     measures the program's glyphs with.
    /// </summary>
    [Fact]
    public void FontsSubsystem_Widths_TrueTypeWithoutWidths_ProgramAdvances()
    {
        // Arrange: Open Sans embedded whole in a WinAnsi TrueType font dictionary without /Widths
        var source = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        var dictionary = new PdfDictionary
        {
            ["Type"] = new PdfName("Font"),
            ["Subtype"] = new PdfName("TrueType"),
            ["BaseFont"] = new PdfName(FontFixtures.OpenSansName),
            ["Encoding"] = new PdfName("WinAnsiEncoding"),
            ["FontDescriptor"] = new PdfDictionary
            {
                ["Type"] = new PdfName("FontDescriptor"),
                ["Flags"] = new PdfInteger(32),
                ["FontFile2"] = new PdfStream([], FontFixtures.OpenSans()),
            },
        };
        Assert.True(source.TryGetGlyphId('W', out var glyphW));
        Assert.True(source.TryGetGlyphId('i', out var glyphI));

        // Act: load the font
        var font = PdfDocumentFont.Load(dictionary, new TestObjectResolver());

        // Assert: each width at size 1 equals the measured advance (in whole glyph space units) / 1000
        Assert.Equal(source.GetAdvanceWidth(glyphW) / 1000, font.GetWidth('W'), 3);
        Assert.Equal(source.GetAdvanceWidth(glyphI) / 1000, font.GetWidth('i'), 3);
        Assert.True(font.GetWidth('W') > font.GetWidth('i'));
    }

    /// <summary>
    ///     Proves that the descriptor and the embedded program of a written embedded font are reported: the
    ///     subset-tagged name, metrics, and the TrueType program, which is a valid font.
    /// </summary>
    [Fact]
    public void FontsSubsystem_FontDetails_EmbeddedFont_DescriptorAndProgram()
    {
        // Arrange: Open Sans written to an in-memory document
        var source = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        var font = WriteAndDecode(source, "Hi", new TestObjectResolver());

        // Act: read the descriptor and the program
        var descriptor = font.Descriptor!;
        var program = SfntTestReader.Parse(font.Program!.GetData());

        // Assert: the tagged name, the metrics, and a TrueType program holding the glyphs at their IDs
        Assert.EndsWith("+" + FontFixtures.OpenSansName, font.BaseFontName, StringComparison.Ordinal);
        Assert.Equal(font.BaseFontName, descriptor.FontName);
        Assert.Equal(source.Metrics.Ascent, descriptor.Ascent, 0);
        Assert.Equal(PdfFontProgramKind.TrueType, font.Program.Kind);
        Assert.True(program.GlyphCount > 76);
        Assert.Null(font.StandardFont);
        Assert.Empty(font.Issues);
    }

    /// <summary>
    ///     Proves that a damaged font still decodes: a ToUnicode stream with corrupt compressed data, a /Widths entry
    ///     of the wrong type, and an unknown encoding name are reported, and text decodes through the encoding.
    /// </summary>
    [Fact]
    public void FontsSubsystem_TolerantDecoding_DamagedFont_DecodesWithWarnings()
    {
        // Arrange: a TrueType font whose ToUnicode stream is not valid Flate data
        var resolver = new TestObjectResolver();
        var toUnicode = new PdfStream(new PdfDictionary { ["Filter"] = PdfNames.FlateDecode }, new byte[] { 1, 2, 3, 4 });
        var dictionary = new PdfDictionary
        {
            ["Type"] = new PdfName("Font"),
            ["Subtype"] = new PdfName("TrueType"),
            ["BaseFont"] = new PdfName("Damaged"),
            ["Encoding"] = new PdfName("NoSuchEncoding"),
            ["ToUnicode"] = resolver.Add(1, toUnicode),
            ["Widths"] = new PdfName("bad"),
        };

        // Act: load the font
        var font = PdfDocumentFont.Load(dictionary, resolver);

        // Assert: the text still decodes through the default encoding, and the defects are described
        Assert.Equal("Hi", DecodeText(font, "Hi"u8.ToArray()));
        Assert.NotEmpty(font.Issues);
        Assert.Equal(0.0, font.GetWidth('H'));
    }

    /// <summary>
    ///     Proves that hostile font streams are bounded while the font still decodes: a compressed ToUnicode CMap whose
    ///     block holds a million operands that form no entry keeps its mappings around them, a compressed program
    ///     beyond its 64 MiB limit is ignored with a warning, and fonts sharing streams through one cache decode them
    ///     once, the fonts with their own copies beyond the budget loading without them.
    /// </summary>
    [Fact]
    public void FontsSubsystem_TolerantDecoding_HostileFontStreams_Bounded()
    {
        // Arrange: a ToUnicode CMap mapping A and B around 1,000,000 integer operands, and a program of 64 MiB + 1
        var resolver = new TestObjectResolver();
        var cmap = Encoding.Latin1.GetBytes(
            "/CIDInit /ProcSet findresource begin 12 dict begin begincmap 1 begincodespacerange <00> <FF> endcodespacerange " +
            $"2 beginbfchar <41> <0058> {string.Concat(Enumerable.Repeat("0 ", 1_000_000))}<42> <0059> endbfchar endcmap end end");
        var flate = new PdfDictionary { ["Filter"] = PdfNames.FlateDecode };
        var toUnicode = resolver.Add(1, new PdfStream(flate, TestEncoders.ZlibCompress(cmap)));
        var program = new PdfStream(new PdfDictionary { ["Filter"] = PdfNames.FlateDecode }, TestEncoders.ZlibCompress(new byte[(64 * 1024 * 1024) + 1]));
        PdfDictionary Font() => new()
        {
            ["Type"] = new PdfName("Font"),
            ["Subtype"] = new PdfName("TrueType"),
            ["BaseFont"] = new PdfName("Hostile"),
            ["ToUnicode"] = toUnicode,
        };
        var hostile = Font();
        hostile["FontDescriptor"] = new PdfDictionary { ["Type"] = new PdfName("FontDescriptor"), ["Flags"] = new PdfInteger(32), ["FontFile2"] = program };
        var budget = new FilterPipeline.DecodeBudget(cmap.Length + 100);
        var streams = new PdfDocumentFont.StreamCache(budget);
        var copy = Font();
        copy["ToUnicode"] = new PdfStream(flate, TestEncoders.ZlibCompress(cmap));

        // Act: load the font alone, then 20 fonts sharing its streams and one with its own copy through one cache
        var font = PdfDocumentFont.Load(hostile, resolver);
        var sharing = Enumerable.Range(0, 20).Select(_ => PdfDocumentFont.Load(Font(), resolver, streams)).ToList();
        var own = PdfDocumentFont.Load(copy, resolver, streams);

        // Assert: the mappings around the flood are kept and the flood reported; the oversized program is not read
        Assert.Equal("XY", DecodeText(font, "AB"u8.ToArray()));
        Assert.Contains(font.Issues, issue => issue.Message.StartsWith("CMap: A bfchar mapping is not", StringComparison.Ordinal));
        Assert.Null(font.GetGlyphId(0x41));
        Assert.Throws<PdfFormatException>(() => font.Program!.GetData());

        // Assert: the sharing fonts all decode within a budget that holds the CMap once; the copy does not fit and
        // decodes through the encoding
        Assert.All(sharing, shared => Assert.Equal("XY", DecodeText(shared, "AB"u8.ToArray())));
        Assert.Equal("AB", DecodeText(own, "AB"u8.ToArray()));
        Assert.Equal(1, streams.BudgetRefusals);
    }

    /// <summary>
    ///     Proves that fonts embedding Type 1 and CFF programs decode their codes through the programs' built-in
    ///     encodings when the font dictionaries name none.
    /// </summary>
    [Fact]
    public void FontsSubsystem_EmbeddedEncodings_ProgramsGiveBaseEncodings()
    {
        // Arrange: a Type 1 program naming codes 0x31-0x32 "H" and "i", and a CFF program encoding them at 0x31-0x32
        var resolver = new TestObjectResolver();
        var type1 = Encoding.Latin1.GetBytes(
            "%!PS-AdobeFont-1.0: T\n/Encoding 256 array\ndup 49 /H put\ndup 50 /i put\nreadonly def\n" + "currentfile eexec\n");
        var cff = SyntheticFontBuilder.CffProgram(
            3,
            charset: SyntheticFontBuilder.CffCharsetFormat0(41, 74),
            encoding: SyntheticFontBuilder.CffEncodingFormat1([(0x31, 1)]));
        var type1Font = PdfDocumentFont.Load(EmbeddingFont("Type1", "FontFile", type1, null, 4), resolver);
        var cffFont = PdfDocumentFont.Load(EmbeddingFont("Type1", "FontFile3", cff, "Type1C", 4), resolver);

        // Act: decode the same codes with both
        var type1Text = DecodeText(type1Font, [0x31, 0x32]);
        var cffText = DecodeText(cffFont, [0x31, 0x32]);

        // Assert: both programs' encodings give the text
        Assert.Equal("Hi", type1Text);
        Assert.Equal("Hi", cffText);
        Assert.Equal((1, 2), (cffFont.GetGlyphId(0x31), cffFont.GetGlyphId(0x32)));
    }

    /// <summary>
    ///     Proves that simple fonts embedding the real Open Sans (TrueType) and Source Sans 3 (OpenType CFF) programs
    ///     select, for each code, the glyph the program's character map gives the code's character.
    /// </summary>
    [Fact]
    public void FontsSubsystem_GlyphIds_OpenSansAndSourceSans3_SelectCmapGlyphs()
    {
        // Arrange: Open Sans as a nonsymbolic WinAnsi TrueType font, Source Sans 3 as a WinAnsi Type 1 font with an\n        // OpenType program
        var resolver = new TestObjectResolver();
        var openSansData = FontFixtures.OpenSans();
        var sourceSansData = FontFixtures.SourceSans3();
        var openSansDictionary = EmbeddingFont("TrueType", "FontFile2", openSansData, null, 32);
        openSansDictionary["Encoding"] = new PdfName("WinAnsiEncoding");
        var openSans = PdfDocumentFont.Load(openSansDictionary, resolver);
        var sourceSansDictionary = EmbeddingFont("Type1", "FontFile3", sourceSansData, "OpenType", 32);
        sourceSansDictionary["Encoding"] = new PdfName("WinAnsiEncoding");
        var sourceSans = PdfDocumentFont.Load(sourceSansDictionary, resolver);
        var openSansCmap = CmapTable.Read(SfntReader.ReadFace(openSansData, 0));
        var sourceSansCmap = CmapTable.Read(SfntReader.ReadFace(sourceSansData, 0));

        // Act / Assert: every character of the text selects the character map's glyph, including WinAnsi 0xE9 (é)
        foreach (var character in "Hello, World\u00E9")
        {
            var code = character == '\u00E9' ? 0xE9 : character;
            Assert.Equal(openSansCmap.GetGlyphId(character), openSans.GetGlyphId(code));
            Assert.Equal(sourceSansCmap.GetGlyphId(character), sourceSans.GetGlyphId(code));
            Assert.NotEqual(0, openSans.GetGlyphId(code));
        }

        Assert.Empty(openSans.Issues);
        Assert.Empty(sourceSans.Issues);
    }

    /// <summary>
    ///     Proves that the structure of the embedded programs of the real Open Sans (TrueType) and Source Sans 3
    ///     (OpenType CFF) tells the glyph of the space, which draws nothing, from the glyphs of letters, which do.
    /// </summary>
    [Fact]
    public void FontsSubsystem_EmptyOutlines_OpenSansAndSourceSans3_SpaceIsEmptyLettersAreNot()
    {
        // Arrange: Open Sans as a WinAnsi TrueType font and Source Sans 3 as a WinAnsi Type 1 font with an OpenType program
        var resolver = new TestObjectResolver();
        var openSansDictionary = EmbeddingFont("TrueType", "FontFile2", FontFixtures.OpenSans(), null, 32);
        openSansDictionary["Encoding"] = new PdfName("WinAnsiEncoding");
        var openSans = PdfDocumentFont.Load(openSansDictionary, resolver);
        var sourceSansDictionary = EmbeddingFont("Type1", "FontFile3", FontFixtures.SourceSans3(), "OpenType", 32);
        sourceSansDictionary["Encoding"] = new PdfName("WinAnsiEncoding");
        var sourceSans = PdfDocumentFont.Load(sourceSansDictionary, resolver);

        // Act / Assert: the space is empty in both; letters and the glyph of a missing code are not reported empty
        foreach (var font in new[] { openSans, sourceSans })
        {
            Assert.True(font.IsGlyphOutlineEmpty(font.GetGlyphId(' ') ?? -1));
            Assert.False(font.IsGlyphOutlineEmpty(font.GetGlyphId('W') ?? -1));
            Assert.False(font.IsGlyphOutlineEmpty(font.GetGlyphId('i') ?? -1));
            Assert.False(font.IsGlyphOutlineEmpty(-1));
            Assert.False(font.IsGlyphOutlineEmpty(1_000_000));
        }

        // Assert: a font without an embedded program has no glyph to tell
        Assert.False(PdfDocumentFont.Load(
            new PdfDictionary { ["Type"] = new PdfName("Font"), ["Subtype"] = new PdfName("Type1"), ["BaseFont"] = new PdfName("Helvetica") },
            resolver).IsGlyphOutlineEmpty(1));
    }

    /// <summary>
    ///     Creates a simple font dictionary with a font descriptor embedding a program.
    /// </summary>
    /// <param name="subtype">The font subtype.</param>
    /// <param name="key">The program key.</param>
    /// <param name="data">The program bytes.</param>
    /// <param name="programSubtype">The /FontFile3 subtype, or null.</param>
    /// <param name="flags">The descriptor flags.</param>
    /// <returns>The font dictionary.</returns>
    private static PdfDictionary EmbeddingFont(string subtype, string key, byte[] data, string? programSubtype, int flags)
    {
        var streamDictionary = new PdfDictionary();
        if (programSubtype is not null)
        {
            streamDictionary["Subtype"] = new PdfName(programSubtype);
        }

        return new PdfDictionary
        {
            ["Type"] = new PdfName("Font"),
            ["Subtype"] = new PdfName(subtype),
            ["BaseFont"] = new PdfName("ABCDEF+Embedded"),
            ["FontDescriptor"] = new PdfDictionary
            {
                ["Type"] = new PdfName("FontDescriptor"),
                ["Flags"] = new PdfInteger(flags),
                [key] = new PdfStream(streamDictionary, data),
            },
        };
    }

    /// <summary>
    ///     Proves that a composite font that names a predefined CMap and belongs to an Adobe CJK character collection
    ///     is decoded through the CMaps a registered provider supplies: its codes map to CIDs and, without ToUnicode,
    ///     to the text of the collection's CID to Unicode map.
    /// </summary>
    [Fact]
    public void FontsSubsystem_PredefinedCMaps_ProviderSuppliesCjkCMaps_DecodesCodesCidsAndText()
    {
        // Arrange: a provider with a Shift-JIS style CMap (two-byte codes 8140 to 8142 map to CIDs 633 to 635) and the
        // Adobe-Japan1 CID to Unicode map (CIDs 633 to 635 are the ideographs of one, two, and three), and a font
        PdfPredefinedCMaps.Reset();
        var provider = new TestCMapProvider
        {
            ["TestSJIS-H"] = "begincmap\n1 begincodespacerange <8140> <81FF> endcodespacerange\n1 begincidrange <8140> <8142> 633 endcidrange\nendcmap",
            ["Adobe-Japan1-UCS2"] = "begincmap\n1 begincodespacerange <0000> <FFFF> endcodespacerange\n1 beginbfchar <0279> <4E00> <027A> <4E8C> <027B> <4E09> endbfchar\nendcmap",
        };
        PdfPredefinedCMaps.Register(provider);
        var font = PdfDocumentFont.Load(
            new PdfDictionary
            {
                ["Type"] = new PdfName("Font"),
                ["Subtype"] = new PdfName("Type0"),
                ["Encoding"] = new PdfName("TestSJIS-H"),
                ["DescendantFonts"] = new PdfArray(
                [
                    new PdfDictionary
                    {
                        ["Subtype"] = new PdfName("CIDFontType0"),
                        ["CIDSystemInfo"] = new PdfDictionary
                        {
                            ["Registry"] = new PdfString("Adobe"u8.ToArray()),
                            ["Ordering"] = new PdfString("Japan1"u8.ToArray()),
                        },
                    },
                ]),
            },
            new TestObjectResolver());

        // Act: split a string of three codes and decode each
        var codes = font.ReadCodes([0x81, 0x40, 0x81, 0x41, 0x81, 0x42]);
        var cids = codes.Select(code => font.GetCid(code.CharacterCode)).ToArray();
        var text = string.Concat(codes.Select(code => font.GetUnicode(code.CharacterCode)));

        // Assert: two-byte codes, their CIDs, and the text of those CIDs
        Assert.Equal(3, codes.Count);
        Assert.Equal([633, 634, 635], cids);
        Assert.Equal("\u4E00\u4E8C\u4E09", text);
        Assert.Empty(font.Issues);

        // Cleanup
        PdfPredefinedCMaps.Reset();
    }
}
