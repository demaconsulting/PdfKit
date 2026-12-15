using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;
using static DemaConsulting.PdfKit.Core.Tests.TestSupport.SyntheticFontBuilder;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the PdfEmbeddedFont unit (PdfEmbeddedFont, PdfFontOutlineFormat, and EmbeddedFontResource).
/// </summary>
/// <remarks>
///     The fonts are synthetic fonts from <see cref="SyntheticFontBuilder"/>, whose glyphs, widths, kerning pairs,
///     and metrics are known, and the real OFL fixtures where a real font matters. The documented dependencies (the
///     sfnt reader, character map, subsetter, and ToUnicode writer units and the object model) are used as they are.
///     A <see cref="TestImageCollector"/> stands in for a document's objects; font programs are inflated with the
///     .NET decompressor and checked with the independent <see cref="SfntTestReader"/> and
///     <see cref="ToUnicodeTestParser"/>.
/// </remarks>
public partial class PdfEmbeddedFontTests
{
    /// <summary>
    ///     Proves that the four load overloads read the same font, that the stream is left open, and that the font
    ///     keeps its own copy of the bytes.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Load_BytesSpanStreamAndPath_LoadSameFont()
    {
        // Arrange: a synthetic font written to a temporary file and held in a stream
        var data = Font().Build();
        using var workspace = ScratchDirectory.Create("pdfkit-test-");
        workspace.Scope.WriteFile("font.ttf", data);
        var path = workspace.PathOf("font.ttf");
        using var stream = new MemoryStream(data);

        // Act: load through each overload, then overwrite the array the first font was loaded from
        var fromBytes = PdfEmbeddedFont.Load(data);
        var fromSpan = PdfEmbeddedFont.Load(data.AsSpan());
        var fromStream = PdfEmbeddedFont.Load(stream);
        var fromPath = PdfEmbeddedFont.Load(path);
        Array.Clear(data);

        // Assert: every font is the same face, the stream is open, and the first font still writes a subset
        foreach (var font in new[] { fromBytes, fromSpan, fromStream, fromPath })
        {
            Assert.Equal("Synthetic-Regular", font.BaseFontName);
            Assert.Equal(9, font.GlyphCount);
            Assert.Equal([0, 1], font.Encode("A"));
        }

        Assert.True(stream.CanRead);
        var (_, objects) = Complete(fromBytes, "A");
        var program = SfntTestReader.Parse(TestImageCollector.Inflate(Assert.IsType<PdfStream>(objects[3])));
        Assert.True(program.FileChecksumValid());
    }

    /// <summary>
    ///     Proves that invalid arguments to the load overloads throw the documented argument exceptions.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Load_InvalidArguments_Throw()
    {
        // Arrange: a valid font and a disposed (unreadable) stream
        var data = Font().Build();
        var closed = new MemoryStream(data);
        closed.Dispose();
        using var workspace = ScratchDirectory.Create("pdfkit-test-");

        // Act / Assert: null input (a null array is an empty span, which is malformed data), an unreadable stream, an empty path, and face indexes out of range
        Assert.Throws<PdfFormatException>(() => PdfEmbeddedFont.Load((byte[])null!));
        Assert.Throws<ArgumentNullException>(() => PdfEmbeddedFont.Load((Stream)null!));
        Assert.Throws<ArgumentNullException>(() => PdfEmbeddedFont.Load((string)null!));
        Assert.Throws<ArgumentException>(() => PdfEmbeddedFont.Load(string.Empty));
        Assert.Throws<ArgumentException>(() => PdfEmbeddedFont.Load(closed));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfEmbeddedFont.Load(data, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfEmbeddedFont.Load(data, 1));
        Assert.Throws<FileNotFoundException>(() => PdfEmbeddedFont.Load(workspace.PathOf("missing.ttf")));
    }

    /// <summary>
    ///     Proves that the faces of a collection are counted and each is loaded by index.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Load_CollectionFaceIndex_LoadsSelectedFace()
    {
        // Arrange: a two-face collection of Open Sans and Source Sans 3
        var collection = FontFixtures.Collection();

        // Act: count the faces and load each one
        var count = PdfEmbeddedFont.GetFaceCount(collection);
        var first = PdfEmbeddedFont.Load(collection, 0);
        var second = PdfEmbeddedFont.Load(collection, 1);

        // Assert: two faces, each with its own name and outlines; a single font counts as one face
        Assert.Equal(2, count);
        Assert.Equal(1, PdfEmbeddedFont.GetFaceCount(Font().Build()));
        Assert.Equal((FontFixtures.OpenSansName, PdfFontOutlineFormat.TrueType), (first.BaseFontName, first.OutlineFormat));
        Assert.Equal((FontFixtures.SourceSans3Name, PdfFontOutlineFormat.Cff), (second.BaseFontName, second.OutlineFormat));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfEmbeddedFont.Load(collection, 2));
    }

    /// <summary>
    ///     Proves that the font reports its name, outline format, glyph count, units per em, weight, and whether it
    ///     is subset.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Properties_SyntheticFonts_ReportFaceValues()
    {
        // Arrange: a TrueType font of weight 700 and a CFF font
        var trueType = PdfEmbeddedFont.Load(Font(postScriptName: "Bold-Font").AddTable("OS/2", Os2(usWeightClass: 700)).Build());
        var cff = PdfEmbeddedFont.Load(CffFont().Build());

        // Act / Assert: the values of each face
        Assert.Equal("Bold-Font", trueType.BaseFontName);
        Assert.Equal("Bold-Font", trueType.ToString());
        Assert.Equal(PdfFontOutlineFormat.TrueType, trueType.OutlineFormat);
        Assert.Equal(9, trueType.GlyphCount);
        Assert.Equal(1000, trueType.UnitsPerEm);
        Assert.Equal(700, trueType.Weight);
        Assert.True(trueType.IsSubsettable);
        Assert.Equal("SyntheticCff-Regular", cff.BaseFontName);
        Assert.Equal(PdfFontOutlineFormat.Cff, cff.OutlineFormat);
        Assert.Equal(3, cff.GlyphCount);
        Assert.True(cff.IsSubsettable);
    }

    /// <summary>
    ///     Proves that the metrics come from hhea by default and from the OS/2 typographic values when the font sets
    ///     USE_TYPO_METRICS, scaled to glyph space, with the bounding box, heights, and post values.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Metrics_TypoMetricsFlag_UsesTypoOrHheaValues()
    {
        // Arrange: the synthetic font without and with USE_TYPO_METRICS, and at 2000 units per em
        var hhea = PdfEmbeddedFont.Load(Font().Build());
        var typo = PdfEmbeddedFont.Load(Font().AddTable("OS/2", Os2(fsSelection: 0x00C0)).Build());
        var doubled = PdfEmbeddedFont.Load(Font().AddTable("head", Head(2000, 0, xMin: 0, yMin: -100, xMax: 900, yMax: 850)).Build());

        // Act / Assert: hhea line metrics, OS/2 heights, head box, and post underline values
        var metrics = hhea.Metrics;
        Assert.Equal((800.0, -200.0, 700.0, 500.0), (metrics.Ascent, metrics.Descent, metrics.CapHeight, metrics.XHeight));
        Assert.Equal(new PdfRectangle(0, -100, 900, 850), metrics.BoundingBox);
        Assert.Equal((0.0, false, -100.0, 50.0), (metrics.ItalicAngle, metrics.IsFixedPitch, metrics.UnderlinePosition, metrics.UnderlineThickness));
        Assert.Equal((750.0, -250.0), (typo.Metrics.Ascent, typo.Metrics.Descent));
        Assert.Equal((400.0, -100.0, 350.0), (doubled.Metrics.Ascent, doubled.Metrics.Descent, doubled.Metrics.CapHeight));
        Assert.Equal(30.0, hhea.GetLineHeight(30));
    }

    /// <summary>
    ///     Proves that a font whose OS/2 table does not state its heights is measured from the glyphs of H and x,
    ///     and that a font without OS/2 falls back to the ascent, an x-height of 0, and weight 400.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Metrics_HeightsNotStated_MeasuredOrDefaulted()
    {
        // Arrange: OS/2 version 1 with H mapped to B (top 700) and x to the smile glyph (top 800); and no OS/2
        var measured = PdfEmbeddedFont.Load(Font()
            .AddTable("OS/2", Os2(version: 1))
            .AddTable("cmap", CmapFormat4(3, 1, [(0x48, BGlyph), (0x78, SmileGlyph)]))
            .Build());
        var defaulted = PdfEmbeddedFont.Load(Font().RemoveTable("OS/2").Build());

        // Act / Assert: the measured heights, and the fallbacks
        Assert.Equal((700.0, 800.0), (measured.Metrics.CapHeight, measured.Metrics.XHeight));
        Assert.Equal((800.0, 0.0), (defaulted.Metrics.CapHeight, defaulted.Metrics.XHeight));
        Assert.Equal(400, defaulted.Weight);
        Assert.True(defaulted.IsSubsettable);
    }

    /// <summary>
    ///     Proves that fonts whose embedding permissions forbid embedding are refused with the license exception,
    ///     which reports the permissions.
    /// </summary>
    /// <param name="fsType">The embedding permissions.</param>
    [Theory]
    [InlineData(0x0002)]
    [InlineData(0x0102)]
    [InlineData(0x0200)]
    [InlineData(0x0208)]
    public void PdfEmbeddedFont_Load_ForbiddenEmbedding_ThrowsLicenseException(int fsType)
    {
        // Arrange: a font with the permissions
        var data = Font(fsType: fsType).Build();

        // Act: load it
        var exception = Assert.Throws<PdfFontLicenseException>(() => PdfEmbeddedFont.Load(data));

        // Assert: the permissions and the font name are reported
        Assert.Equal(fsType, exception.EmbeddingPermissions);
        Assert.Contains("Synthetic-Regular", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that fonts whose embedding permissions allow embedding load, and that the No subsetting bit makes
    ///     the font embedded whole.
    /// </summary>
    /// <param name="fsType">The embedding permissions.</param>
    /// <param name="subsettable">Whether the font is expected to be subset.</param>
    [Theory]
    [InlineData(0x0000, true)]
    [InlineData(0x0004, true)]
    [InlineData(0x0006, true)]
    [InlineData(0x0008, true)]
    [InlineData(0x000A, true)]
    [InlineData(0x0100, false)]
    [InlineData(0x0104, false)]
    public void PdfEmbeddedFont_Load_PermittedEmbedding_Loads(int fsType, bool subsettable)
    {
        // Act: load a font with the permissions
        var font = PdfEmbeddedFont.Load(Font(fsType: fsType).Build());

        // Assert: it loads, subset or whole as the permissions say
        Assert.Equal(subsettable, font.IsSubsettable);
    }

    /// <summary>
    ///     Proves that text is encoded through the character map into two-byte glyph IDs, a surrogate pair as one
    ///     character, and that coverage is reported per character.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Encode_BmpAndSurrogatePair_WritesGlyphIds()
    {
        // Arrange: the synthetic font
        var font = PdfEmbeddedFont.Load(Font().Build());

        // Act: encode A, V, Ä, and the emoji outside the Basic Multilingual Plane
        var codes = font.Encode("AV\u00C4\U0001F600", PdfUnmappableCharacterHandling.Throw);

        // Assert: big-endian glyph IDs, and per-character coverage
        Assert.Equal([0, AGlyph, 0, VGlyph, 0, ADieresisGlyph, 0, SmileGlyph], codes);
        Assert.True(font.CanEncode("AV \U0001F600"));
        Assert.False(font.CanEncode("Aq"));
        Assert.True(font.TryGetGlyphId(0x1F600, out var smile));
        Assert.Equal(SmileGlyph, smile);
        Assert.False(font.TryGetGlyphId('q', out var missing));
        Assert.Equal(0, missing);
        Assert.False(font.TryGetGlyphId(0xD800, out _));
        Assert.False(font.TryGetGlyphId(-1, out _));
        Assert.False(font.TryGetGlyphId(0x110000, out _));
    }

    /// <summary>
    ///     Proves that characters the font lacks, and unpaired surrogates, become .notdef or are rejected.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Encode_Unmappable_NotdefOrThrow()
    {
        // Arrange: the synthetic font
        var font = PdfEmbeddedFont.Load(Font().Build());

        // Act: encode with substitution
        var codes = font.Encode("Aq\uD800");

        // Assert: glyph 0 for each unmappable character, or an exception naming the character
        Assert.Equal([0, AGlyph, 0, 0, 0, 0], codes);
        var exception = Assert.Throws<ArgumentException>(() => font.Encode("Aq", PdfUnmappableCharacterHandling.Throw));
        Assert.Contains("U+0071", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that advance widths are scaled to glyph space and rounded to whole units, halves away from zero, and
    ///     that measuring uses the rounded widths.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_GetAdvanceWidth_NonThousandUnitsPerEm_RoundsScaledAdvance()
    {
        // Arrange: 2048 units per em with A advancing 128 units (exactly 62.5) and B 620 units (302.73…)
        var font = PdfEmbeddedFont.Load(Font()
            .AddTable("head", Head(2048, 0))
            .AddTable("hmtx", Hmtx([500, 128, 620, 580, 600, 300, 900, 550, 250]))
            .Build());

        // Act / Assert: the rounded widths, the measured text, and the out-of-range glyph IDs
        Assert.Equal(63, font.GetAdvanceWidth(AGlyph));
        Assert.Equal(303, font.GetAdvanceWidth(BGlyph));
        Assert.Equal(1.098, font.MeasureWidth("AB", 3.0), 10);
        Assert.Throws<ArgumentOutOfRangeException>(() => font.GetAdvanceWidth(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => font.GetAdvanceWidth(9));
    }

    /// <summary>
    ///     Proves that kerning comes from the kern table, scaled to glyph space, and that a font without one is not
    ///     kerned.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_MeasureWidth_KernTable_AppliesPairAdjustments()
    {
        // Arrange: the synthetic font with and without its kern table, and at 2000 units per em
        var kerned = PdfEmbeddedFont.Load(Font().Build());
        var plain = PdfEmbeddedFont.Load(Font(includeKern: false).Build());
        var doubled = PdfEmbeddedFont.Load(Font().AddTable("head", Head(2000, 0)).Build());

        // Act / Assert: A V A is narrower by both pair adjustments when kerned
        Assert.Equal((600 + 580 + 600) / 100.0, kerned.MeasureWidth("AVA", 10), 10);
        Assert.Equal((600 + 580 + 600 + KernAV + KernVA) / 100.0, kerned.MeasureWidth("AVA", 10, kerning: true), 10);
        Assert.Equal((600 + 580 + 600) / 100.0, plain.MeasureWidth("AVA", 10, kerning: true), 10);
        Assert.Equal((300 + 290 + KernAV / 2.0) / 100.0, doubled.MeasureWidth("AV", 10, kerning: true), 10);
    }

    /// <summary>
    ///     Proves that the pair adjustment by glyph ID equals the adjustment of the characters that map to the glyphs,
    ///     scales with the font size, and rejects glyph IDs outside the font and a non-finite size.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_GetGlyphKerning_GlyphPair_MatchesCharacterPair()
    {
        // Arrange: the synthetic font with its kern table and at 2000 units per em
        var font = PdfEmbeddedFont.Load(Font().Build());
        var doubled = PdfEmbeddedFont.Load(Font().AddTable("head", Head(2000, 0)).Build());

        // Act / Assert: the table value scaled by the size, the same as by character, nothing for a pair not kerned
        Assert.Equal(KernAV * 10 / 1000.0, font.GetGlyphKerning(AGlyph, VGlyph, 10), 10);
        Assert.Equal(font.GetKerning('A', 'V', 10), font.GetGlyphKerning(AGlyph, VGlyph, 10));
        Assert.Equal(KernAV / 2.0 * 10 / 1000.0, doubled.GetGlyphKerning(AGlyph, VGlyph, 10), 10);
        Assert.Equal(0.0, font.GetGlyphKerning(AGlyph, BGlyph, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => font.GetGlyphKerning(-1, VGlyph, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => font.GetGlyphKerning(AGlyph, 9, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => font.GetGlyphKerning(AGlyph, VGlyph, double.NaN));
    }

    /// <summary>
    ///     Proves that kerning comes from the GPOS kern feature (format 1 and format 2 pairs) in preference to the kern
    ///     table, scaled to glyph space, and is only applied on request.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_MeasureWidth_GposKern_AppliesPairAdjustmentsInsteadOfKernTable()
    {
        // Arrange: the synthetic font whose kern table kerns A V and V A, with a GPOS table that kerns A V (format 1)
        // and V B (format 2), and the same font at 2000 units per em
        var gpos = GposKern(
            PairPosFormat1([(AGlyph, [(VGlyph, -90)])]),
            PairPosFormat2([VGlyph], [(VGlyph, 1)], [(BGlyph, 1)], [[0, 0], [0, -40]]));
        var font = PdfEmbeddedFont.Load(Font().AddTable("GPOS", gpos).Build());
        var doubled = PdfEmbeddedFont.Load(Font().AddTable("GPOS", gpos).AddTable("head", Head(2000, 0)).Build());

        // Act / Assert: the GPOS pairs only when kerning is requested; V A has no GPOS pair, so the kern table's
        // value for it is not used
        Assert.Equal((600 + 580 + 620) / 100.0, font.MeasureWidth("AVB", 10), 10);
        Assert.Equal((600 + 580 + 620 - 90 - 40) / 100.0, font.MeasureWidth("AVB", 10, kerning: true), 10);
        Assert.Equal((580 + 600) / 100.0, font.MeasureWidth("VA", 10, kerning: true), 10);
        Assert.Equal((300 + 290 - 90 / 2.0) / 100.0, doubled.MeasureWidth("AV", 10, kerning: true), 10);
    }

    /// <summary>
    ///     Proves that the resource adds the Type0 font, the CIDFontType2 descendant, the descriptor, and the two
    ///     streams, and that completion writes the subset, names, widths, and ToUnicode map.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Complete_TrueType_WritesCompositeFontAndSubset()
    {
        // Arrange / Act: show A and Ä (a composite of A and the dieresis), then complete
        var font = PdfEmbeddedFont.Load(Font().Build());
        var (reference, objects) = Complete(font, "A\u00C4");

        // Assert: the Type0 font refers to the other objects and has the subset name
        Assert.Equal(1, reference.Id.Number);
        var type0 = Assert.IsType<PdfDictionary>(objects[0]);
        Assert.Equal(new PdfName("Type0"), type0["Subtype"]);
        Assert.Equal(new PdfName("Identity-H"), type0["Encoding"]);
        Assert.Equal(new PdfReference(2, 0), Assert.Single(Assert.IsType<PdfArray>(type0["DescendantFonts"])));
        Assert.Equal(new PdfReference(5, 0), type0["ToUnicode"]);
        var name = Assert.IsType<PdfName>(type0["BaseFont"]).Value;
        Assert.Matches(SubsetName(), name);
        Assert.EndsWith("+Synthetic-Regular", name, StringComparison.Ordinal);

        // Assert: the CIDFont uses Adobe-Identity-0, an identity CID-to-GID map, and the widths of 0, 1, and 4
        var cidFont = Assert.IsType<PdfDictionary>(objects[1]);
        Assert.Equal(new PdfName("CIDFontType2"), cidFont["Subtype"]);
        Assert.Equal(new PdfName(name), cidFont["BaseFont"]);
        Assert.Equal(new PdfName("Identity"), cidFont["CIDToGIDMap"]);
        Assert.Equal(new PdfReference(3, 0), cidFont["FontDescriptor"]);
        var info = Assert.IsType<PdfDictionary>(cidFont["CIDSystemInfo"]);
        Assert.Equal(("Adobe", "Identity", 0L), (((PdfString)info["Registry"]).ToText(), ((PdfString)info["Ordering"]).ToText(), ((PdfInteger)info["Supplement"]).Value));
        Assert.Equal("[0 [500 600] 4 [600]]", FormatWidths(cidFont["W"]));

        // Assert: the descriptor's values in whole glyph space units, with the TrueType program
        var descriptor = Assert.IsType<PdfDictionary>(objects[2]);
        Assert.Equal(new PdfName(name), descriptor["FontName"]);
        Assert.Equal(4, TestImageCollector.GetInteger(descriptor, "Flags"));
        Assert.Equal([0, -100, 900, 850], TestImageCollector.GetIntegers(descriptor["FontBBox"]));
        Assert.Equal((800L, -200L, 700L, 500L, 96L), (
            TestImageCollector.GetInteger(descriptor, "Ascent"), TestImageCollector.GetInteger(descriptor, "Descent"),
            TestImageCollector.GetInteger(descriptor, "CapHeight"), TestImageCollector.GetInteger(descriptor, "XHeight"),
            TestImageCollector.GetInteger(descriptor, "StemV")));
        Assert.Equal(new PdfReference(4, 0), descriptor["FontFile2"]);

        // Assert: the program is a valid subset with .notdef, A, Ä, and its dieresis component, and Length1
        var file = Assert.IsType<PdfStream>(objects[3]);
        var data = TestImageCollector.Inflate(file);
        Assert.Equal(data.Length, TestImageCollector.GetInteger(file.Dictionary, "Length1"));
        var program = SfntTestReader.Parse(data);
        Assert.True(program.TableChecksumsValid() && program.FileChecksumValid());
        Assert.Equal(DieresisGlyph + 1, program.GlyphCount);
        Assert.Equal([true, true, false, false, true, true], program.GetGlyphLengths().Select(length => length > 0));
        Assert.False(program.Tables.ContainsKey("cmap"));

        // Assert: the ToUnicode map gives the text of the two glyphs shown, and no text to .notdef
        var map = ToUnicodeTestParser.Parse(TestImageCollector.Inflate(Assert.IsType<PdfStream>(objects[4])));
        Assert.Equal(new Dictionary<int, string> { [0] = string.Empty, [AGlyph] = "A", [ADieresisGlyph] = "\u00C4" }, map);
    }

    /// <summary>
    ///     Proves that the widths of used glyphs are written compactly: runs of equal widths as ranges and other
    ///     consecutive glyphs as lists.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Complete_WidthRuns_CompactWidthArray()
    {
        // Arrange: glyphs 0 to 3 all 500 units wide
        var font = PdfEmbeddedFont.Load(Font().AddTable("hmtx", Hmtx([500, 500, 500, 500, 600, 300, 900, 550, 250])).Build());

        // Act: show every mapped glyph (all but the dieresis component, glyph 5)
        var (_, objects) = Complete(font, "A B V Z\u00C4\U0001F600");

        // Assert: one range for 0 to 3, then the lists of 4 and of 6 to 8
        Assert.Equal("[0 3 500 4 [600] 6 [900 550 250]]", FormatWidths(Assert.IsType<PdfDictionary>(objects[1])["W"]));
    }

    /// <summary>
    ///     Proves that equal glyph sets get equal subset names and different sets different names.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Complete_GlyphSets_DeterministicTags()
    {
        // Arrange: the synthetic font
        var font = PdfEmbeddedFont.Load(Font().Build());

        // Act: complete three resources, two for the same glyphs in a different order
        var first = BaseFont(Complete(font, "AB").Objects);
        var same = BaseFont(Complete(font, "BAB").Objects);
        var other = BaseFont(Complete(font, "AV").Objects);

        // Assert: equal sets share the tag; another set has another tag
        Assert.Equal(first, same);
        Assert.NotEqual(first, other);
        Assert.Equal(EmbeddedFontResource.CreateTag([0, 1, 2]), first[..6]);
    }

    /// <summary>
    ///     Proves that the first text recorded for a glyph is kept, and that glyphs without text are mapped to no
    ///     text.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Complete_ConflictingTexts_FirstTextKept()
    {
        // Arrange: a resource of the synthetic font
        var font = PdfEmbeddedFont.Load(Font().Build());
        var collector = new TestImageCollector();
        var resource = font.CreateResource(collector.Add);

        // Act: record A with two texts, the .notdef substitute, and a glyph with no text, then complete
        resource.RecordUse([font.GetGlyph(AGlyph, "A"), font.GetGlyph(AGlyph, "X"), font.GetGlyph(BGlyph, null)]);
        resource.RecordUse(font.MapText("q", PdfUnmappableCharacterHandling.Substitute));
        resource.RecordUse([font.GetGlyph(VGlyph, new string('v', 257)), font.GetGlyph(ZGlyph, string.Empty)]);
        resource.Complete((id, value) => collector.Objects[id.Number - 1] = value);

        // Assert: A is mapped to its first text; B, V, Z, and .notdef to no text, and all are still in the widths
        var map = ToUnicodeTestParser.Parse(TestImageCollector.Inflate(collector.GetStream(new PdfReference(5, 0))));
        Assert.Equal(
            new Dictionary<int, string>
            {
                [0] = string.Empty,
                [AGlyph] = "A",
                [BGlyph] = string.Empty,
                [VGlyph] = string.Empty,
                [ZGlyph] = string.Empty,
            },
            map);
        Assert.Equal("[0 [500 600 620 580] 7 [550]]", FormatWidths(Assert.IsType<PdfDictionary>(collector.Objects[1])["W"]));
    }

    /// <summary>
    ///     Proves that a glyph mapped to no text at one completion gets its text at the next completion once a text
    ///     is recorded for it.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Complete_TextRecordedLater_EmptyMappingReplaced()
    {
        // Arrange: a resource with the dieresis shown without a text (the second glyph of a cluster), completed once
        var font = PdfEmbeddedFont.Load(Font().Build());
        var collector = new TestImageCollector();
        var resource = font.CreateResource(collector.Add);
        resource.RecordUse([font.GetGlyph(AGlyph, "A\u0308"), font.GetGlyph(DieresisGlyph, null)]);
        resource.Complete((id, value) => collector.Objects[id.Number - 1] = value);
        var before = ToUnicodeTestParser.Parse(TestImageCollector.Inflate(collector.GetStream(new PdfReference(5, 0))));

        // Act: record the dieresis with a text of its own, then complete again
        resource.RecordUse([font.GetGlyph(DieresisGlyph, "\u0308")]);
        resource.Complete((id, value) => collector.Objects[id.Number - 1] = value);
        var after = ToUnicodeTestParser.Parse(TestImageCollector.Inflate(collector.GetStream(new PdfReference(5, 0))));

        // Assert: no text for the dieresis at first, its own text afterwards
        Assert.Equal(new Dictionary<int, string> { [0] = string.Empty, [AGlyph] = "A\u0308", [DieresisGlyph] = string.Empty }, before);
        Assert.Equal(new Dictionary<int, string> { [0] = string.Empty, [AGlyph] = "A\u0308", [DieresisGlyph] = "\u0308" }, after);
    }

    /// <summary>
    ///     Proves that completion only replaces the streams when glyphs or texts were recorded since the last one,
    ///     always under the same object identities.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Complete_Repeated_RewritesOnlyAfterNewGlyphs()
    {
        // Arrange: a resource with A recorded and completed once
        var font = PdfEmbeddedFont.Load(Font().Build());
        var collector = new TestImageCollector();
        var resource = font.CreateResource(collector.Add);
        var replaced = new List<PdfObjectId>();
        void Set(PdfObjectId id, PdfObject value)
        {
            replaced.Add(id);
            collector.Objects[id.Number - 1] = value;
        }

        resource.RecordUse(font.MapText("A", PdfUnmappableCharacterHandling.Substitute));
        resource.Complete(Set);
        var firstName = BaseFont(collector.Objects);

        // Act: complete again without new glyphs, record a glyph seen before, then a new glyph
        resource.Complete(Set);
        var afterNothing = replaced.Count;
        resource.RecordUse(font.MapText("A", PdfUnmappableCharacterHandling.Substitute));
        resource.Complete(Set);
        var afterRepeat = replaced.Count;
        resource.RecordUse(font.MapText("V", PdfUnmappableCharacterHandling.Substitute));
        resource.Complete(Set);

        // Assert: only the last completion rewrote the two streams, under the same identities, with a new name
        Assert.Equal((2, 2), (afterNothing, afterRepeat));
        Assert.Equal([new PdfObjectId(4, 0), new PdfObjectId(5, 0), new PdfObjectId(4, 0), new PdfObjectId(5, 0)], replaced);
        Assert.Equal(5, collector.Objects.Count);
        Assert.NotEqual(firstName, BaseFont(collector.Objects));
        Assert.Throws<ArgumentNullException>(() => resource.Complete(null!));
    }

    /// <summary>
    ///     Proves that a CFF font is embedded as a CID-keyed subset in a bare CFF program of subtype CIDFontType0C,
    ///     with a CIDFontType0 descendant, no CID-to-GID map, a subset tag, and the CMap name in the Type0 font name.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Complete_Cff_EmbedsCidKeyedSubset()
    {
        // Arrange / Act: show A with the synthetic CFF font
        var font = PdfEmbeddedFont.Load(CffFont().Build());
        var (_, objects) = Complete(font, "A");

        // Assert: the tagged names and the descendant type
        var name = Assert.IsType<PdfName>(Assert.IsType<PdfDictionary>(objects[1])["BaseFont"]).Value;
        Assert.Matches(SubsetName(), name);
        Assert.EndsWith("+SyntheticCff-Regular", name, StringComparison.Ordinal);
        Assert.Equal(name + "-Identity-H", BaseFont(objects));
        var cidFont = Assert.IsType<PdfDictionary>(objects[1]);
        Assert.Equal(new PdfName("CIDFontType0"), cidFont["Subtype"]);
        Assert.False(cidFont.ContainsKey("CIDToGIDMap"));

        // Assert: a bare CID-keyed CFF program in /FontFile3 of subtype CIDFontType0C, with .notdef and A
        var descriptor = Assert.IsType<PdfDictionary>(objects[2]);
        Assert.False(descriptor.ContainsKey("FontFile2"));
        Assert.Equal(new PdfName(name), descriptor["FontName"]);
        Assert.Equal(new PdfReference(4, 0), descriptor["FontFile3"]);
        var file = Assert.IsType<PdfStream>(objects[3]);
        Assert.Equal(new PdfName("CIDFontType0C"), file.Dictionary["Subtype"]);
        var program = CffTestReader.Parse(TestImageCollector.Inflate(file));
        Assert.True(program.IsCidKeyed);
        Assert.Equal(name, program.Name);
        Assert.Equal(2, program.CharStrings.Length);
    }

    /// <summary>
    ///     Proves that a CFF font whose license forbids subsetting is embedded whole as an OpenType font program with
    ///     a CIDFontType0 descendant, no CID-to-GID map, no subset tag, and the CMap name in the Type0 font name.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Complete_CffNoSubsettingFlag_EmbedsWholeOpenTypeProgram()
    {
        // Arrange / Act: show A with the synthetic CFF font marked fsType bit 8
        var data = CffFont().AddTable("OS/2", Os2(fsType: 0x0100)).Build();
        var font = PdfEmbeddedFont.Load(data);
        Assert.False(font.IsSubsettable);
        var (_, objects) = Complete(font, "A");

        // Assert: the names and the descendant type
        Assert.Equal("SyntheticCff-Regular-Identity-H", BaseFont(objects));
        var cidFont = Assert.IsType<PdfDictionary>(objects[1]);
        Assert.Equal(new PdfName("CIDFontType0"), cidFont["Subtype"]);
        Assert.Equal(new PdfName("SyntheticCff-Regular"), cidFont["BaseFont"]);
        Assert.False(cidFont.ContainsKey("CIDToGIDMap"));

        // Assert: the whole face as /FontFile3 of subtype OpenType, with its CFF table unchanged
        var descriptor = Assert.IsType<PdfDictionary>(objects[2]);
        Assert.False(descriptor.ContainsKey("FontFile2"));
        Assert.Equal(new PdfReference(4, 0), descriptor["FontFile3"]);
        var file = Assert.IsType<PdfStream>(objects[3]);
        Assert.Equal(new PdfName("OpenType"), file.Dictionary["Subtype"]);
        var program = SfntTestReader.Parse(TestImageCollector.Inflate(file));
        Assert.Equal(0x4F54544Fu, program.SfntVersion);
        Assert.Equal(Cff(3), program.GetTable("CFF "));
        Assert.True(program.Tables.ContainsKey("cmap"));
    }

    /// <summary>
    ///     Proves that a CFF font whose charstrings cannot be subset safely (here a reserved operator, which the font
    ///     loader does not check) is embedded whole when the document is saved, instead of failing the save.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Complete_CffWithDamagedCharString_FallsBackToWholeFace()
    {
        // Arrange: the glyph of A holds a reserved operator
        var cff = CffTestBuilder.Build([[CffTestBuilder.EndChar], [0, CffTestBuilder.EndChar], [CffTestBuilder.EndChar]]);
        var font = PdfEmbeddedFont.Load(CffFont().AddTable("CFF ", cff).Build());
        Assert.True(font.IsSubsettable);

        // Act: show A and complete
        var (_, objects) = Complete(font, "A");

        // Assert: the untagged name and the whole face as an OpenType program with its CFF table unchanged
        Assert.Equal("SyntheticCff-Regular-Identity-H", BaseFont(objects));
        var file = Assert.IsType<PdfStream>(objects[3]);
        Assert.Equal(new PdfName("OpenType"), file.Dictionary["Subtype"]);
        Assert.Equal(cff, SfntTestReader.Parse(TestImageCollector.Inflate(file)).GetTable("CFF "));
    }

    /// <summary>
    ///     Proves that a CFF font with a truncated glyph (a charstring that runs out of data without <c>endchar</c>)
    ///     is embedded whole when the document is saved, instead of copying the malformed glyph into a subset.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Complete_CffWithTruncatedCharString_FallsBackToWholeFace()
    {
        // Arrange: the glyph of A is a move without endchar
        var cff = CffTestBuilder.Build([[CffTestBuilder.EndChar], [139, 139, CffTestBuilder.RMoveTo], [CffTestBuilder.EndChar]]);
        var font = PdfEmbeddedFont.Load(CffFont().AddTable("CFF ", cff).Build());

        // Act: show A and complete
        var (_, objects) = Complete(font, "A");

        // Assert: the untagged name and the whole face with its CFF table unchanged
        Assert.Equal("SyntheticCff-Regular-Identity-H", BaseFont(objects));
        var file = Assert.IsType<PdfStream>(objects[3]);
        Assert.Equal(cff, SfntTestReader.Parse(TestImageCollector.Inflate(file)).GetTable("CFF "));
    }

    /// <summary>
    ///     Proves that a TrueType font whose license forbids subsetting is embedded whole without a subset tag.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Complete_NoSubsettingFlag_EmbedsWholeFace()
    {
        // Arrange / Act: show A with a font that sets fsType bit 8
        var font = PdfEmbeddedFont.Load(Font(fsType: 0x0100).Build());
        var (_, objects) = Complete(font, "A");

        // Assert: the plain name, a CIDFontType2, and every glyph and table of the face
        Assert.Equal("Synthetic-Regular", BaseFont(objects));
        Assert.Equal(new PdfName("CIDFontType2"), Assert.IsType<PdfDictionary>(objects[1])["Subtype"]);
        var program = SfntTestReader.Parse(TestImageCollector.Inflate(Assert.IsType<PdfStream>(objects[3])));
        Assert.Equal(9, program.GlyphCount);
        Assert.True(program.Tables.ContainsKey("cmap"));
        Assert.True(program.FileChecksumValid());
    }

    /// <summary>
    ///     Proves that the descriptor flags mark fixed-pitch, serif, and italic fonts.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_CreateResource_StyleValues_SetDescriptorFlags()
    {
        // Arrange: a fixed-pitch italic font of a serif class, and a font italic only by its OS/2 selection
        var styled = PdfEmbeddedFont.Load(Font()
            .AddTable("post", Post(1, italicAngle: -12))
            .AddTable("OS/2", Os2(familyClass: 0x0105))
            .Build());
        var selected = PdfEmbeddedFont.Load(Font().AddTable("OS/2", Os2(fsSelection: 0x0001)).Build());

        // Act: add each font's objects
        var styledObjects = new TestImageCollector();
        styled.CreateResource(styledObjects.Add);
        var selectedObjects = new TestImageCollector();
        selected.CreateResource(selectedObjects.Add);

        // Assert: FixedPitch, Serif, Symbolic, and Italic; Symbolic and Italic; and the italic angle
        var descriptor = Assert.IsType<PdfDictionary>(styledObjects.Objects[2]);
        Assert.Equal(1 + 2 + 4 + 64, TestImageCollector.GetInteger(descriptor, "Flags"));
        Assert.Equal(-12.0, Assert.IsType<PdfReal>(descriptor["ItalicAngle"]).Value);
        Assert.Equal(4 + 64, TestImageCollector.GetInteger(Assert.IsType<PdfDictionary>(selectedObjects.Objects[2]), "Flags"));
        Assert.Throws<ArgumentNullException>(() => styled.CreateResource(null!));
    }

    /// <summary>
    ///     Proves that malformed fonts, including damaged composite glyphs, are rejected with PdfFormatException
    ///     when loaded, and fonts PdfKit cannot embed with PdfUnsupportedFeatureException.
    /// </summary>
    [Fact]
    public void PdfEmbeddedFont_Load_MalformedOrUnsupported_ThrowsPdfExceptions()
    {
        // Arrange: a truncated font, a self-referencing composite glyph, CFF2, CID-keyed CFF, and WOFF
        var data = Font().Build();
        var cycle = GlyphFont([FillerGlyph(12), CompositeGlyph([new CompositeComponent(1, 0, 0)])]).Build();
        var truncatedCharStrings = CffFont().AddTable("CFF ", Cff(3)[..^1]).Build();
        var truncatedOutline = GlyphFont([FillerGlyph(12), SimpleGlyph([(0, 0, true), (100, 0, true), (50, 80, true)])[..16]]).Build();

        // Act / Assert: the documented exception for each
        Assert.Throws<PdfFormatException>(() => PdfEmbeddedFont.Load(data.AsSpan(0, 40)));
        Assert.Throws<PdfFormatException>(() => PdfEmbeddedFont.Load(cycle));
        Assert.Throws<PdfFormatException>(() => PdfEmbeddedFont.Load(truncatedCharStrings));
        Assert.Throws<PdfFormatException>(() => PdfEmbeddedFont.Load(truncatedOutline));
        Assert.Throws<PdfUnsupportedFeatureException>(() => PdfEmbeddedFont.Load(CffFont().AddTable("CFF ", Cff(3, majorVersion: 2)).Build()));
        Assert.Throws<PdfUnsupportedFeatureException>(() => PdfEmbeddedFont.Load(CffFont(includeRos: true).Build()));
        Assert.Throws<PdfUnsupportedFeatureException>(() => PdfEmbeddedFont.Load(Font().WithSfntVersion(0x774F4646).Build()));
        Assert.Throws<PdfFormatException>(() => PdfEmbeddedFont.GetFaceCount([1, 2, 3, 4]));
    }

    /// <summary>
    ///     Creates the resource of a font, records the glyphs of a text, and completes it.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="text">The text shown.</param>
    /// <returns>The reference to the Type0 font and the objects, object number n at index n − 1.</returns>
    private static (PdfReference Reference, List<PdfObject> Objects) Complete(PdfEmbeddedFont font, string text)
    {
        var collector = new TestImageCollector();
        var resource = font.CreateResource(collector.Add);
        resource.RecordUse(font.MapText(text, PdfUnmappableCharacterHandling.Substitute));
        resource.Complete((id, value) => collector.Objects[id.Number - 1] = value);
        return (resource.Reference, collector.Objects);
    }

    /// <summary>
    ///     Formats a <c>/W</c> array of integers and nested integer arrays as PDF syntax, for comparison.
    /// </summary>
    /// <param name="value">The array.</param>
    /// <returns>The text, for example <c>[0 [500 600]]</c>.</returns>
    internal static string FormatWidths(PdfObject value) => value switch
    {
        PdfArray array => "[" + string.Join(" ", array.Select(FormatWidths)) + "]",
        PdfInteger integer => integer.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
        _ => throw new InvalidOperationException("A /W array holds only integers and arrays of integers."),
    };

    /// <summary>
    ///     Gets the <c>/BaseFont</c> of the Type0 font, the first object.
    /// </summary>
    /// <param name="objects">The objects.</param>
    /// <returns>The font name.</returns>
    private static string BaseFont(List<PdfObject> objects) =>
        Assert.IsType<PdfName>(Assert.IsType<PdfDictionary>(objects[0])["BaseFont"]).Value;

    /// <summary>
    ///     Matches a subset font name: six uppercase letters, a plus sign, and the PostScript name.
    /// </summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex("^[A-Z]{6}\\+")]
    private static partial Regex SubsetName();
}
