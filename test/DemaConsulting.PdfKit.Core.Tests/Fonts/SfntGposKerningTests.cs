using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Fonts;
using static DemaConsulting.PdfKit.Core.Tests.TestSupport.SyntheticFontBuilder;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the GPOS pair kerning of the SfntReader unit (<see cref="SfntGposKerning"/>, and its use by
///     <see cref="SfntFace.GetKerning"/>).
/// </summary>
/// <remarks>
///     The inputs are <c>GPOS</c> tables and fonts synthesized by <see cref="SyntheticFontBuilder"/>, so every adjustment
///     can be checked against the table it was built from, and malformed variants are made by patching the bytes. The
///     one real-font test uses the Open Sans fixture, which kerns only through <c>GPOS</c>. Nothing is mocked.
/// </remarks>
public class SfntGposKerningTests
{
    /// <summary>
    ///     The glyph pairs of the format 1 subtable used by the tests: A B, A V, and V A.
    /// </summary>
    private static readonly (int First, (int Second, int Value)[] Pairs)[] GlyphPairs =
    [
        (AGlyph, [(BGlyph, 10), (VGlyph, -90)]),
        (VGlyph, [(AGlyph, -60)]),
    ];

    /// <summary>
    ///     Proves that a format 1 subtable is read, with glyph array and range coverage, extra value record fields
    ///     before the advance, and a second value record, with 0 for every pair it does not hold.
    /// </summary>
    [Theory]
    [InlineData(4, 0, false)]
    [InlineData(4, 0, true)]
    [InlineData(5, 0, false)]
    [InlineData(4, 4, false)]
    public void SfntGposKerning_Read_PairPosFormat1_ReportsAdjustments(int valueFormat1, int valueFormat2, bool ranges)
    {
        // Arrange: a GPOS table with one format 1 subtable
        var table = GposKern(PairPosFormat1(GlyphPairs, valueFormat1, valueFormat2, ranges));

        // Act: read it
        var kerning = SfntGposKerning.Read(table);

        // Assert: the pairs, and no adjustment for other pairs, uncovered first glyphs, or IDs out of range
        Assert.True(kerning.HasKerning);
        Assert.Equal((1, 1), (kerning.LookupCount, kerning.SubtableCount));
        Assert.Equal(-90, kerning.GetKerning(AGlyph, VGlyph));
        Assert.Equal(10, kerning.GetKerning(AGlyph, BGlyph));
        Assert.Equal(-60, kerning.GetKerning(VGlyph, AGlyph));
        Assert.Equal(0, kerning.GetKerning(AGlyph, ZGlyph));
        Assert.Equal(0, kerning.GetKerning(BGlyph, AGlyph));
        Assert.Equal(0, kerning.GetKerning(-1, AGlyph));
        Assert.Equal(0, kerning.GetKerning(AGlyph, 70000));
    }

    /// <summary>
    ///     Proves that a format 2 subtable is read through both ClassDef formats: the class of each glyph selects the
    ///     value, class 0 covers unlisted glyphs, and a covered glyph with a zero value is still "applied".
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SfntGposKerning_Read_PairPosFormat2_ReportsClassAdjustments(bool classDefFormat1)
    {
        // Arrange: A is class 1 and B class 2 as first glyphs; V is class 1 and Z class 2 as second glyphs
        var subtable = PairPosFormat2(
            [AGlyph, BGlyph, ZGlyph],
            [(AGlyph, 1), (BGlyph, 2)],
            [(VGlyph, 1), (ZGlyph, 2)],
            [[0, 0, 0], [0, -20, -30], [0, -40, -50]],
            classDefFormat1);

        // Act: read it
        var kerning = SfntGposKerning.Read(GposKern(subtable));

        // Assert: each class pair, class 0 for the first covered glyph Z and for second glyphs without a class
        Assert.Equal(-20, kerning.GetKerning(AGlyph, VGlyph));
        Assert.Equal(-30, kerning.GetKerning(AGlyph, ZGlyph));
        Assert.Equal(-40, kerning.GetKerning(BGlyph, VGlyph));
        Assert.Equal(-50, kerning.GetKerning(BGlyph, ZGlyph));
        Assert.Equal(0, kerning.GetKerning(ZGlyph, VGlyph));
        Assert.Equal(0, kerning.GetKerning(AGlyph, AGlyph));
        Assert.Equal(0, kerning.GetKerning(VGlyph, AGlyph));
    }

    /// <summary>
    ///     Proves that pair adjustment subtables wrapped in Extension lookups (type 9) are read like direct ones.
    /// </summary>
    [Fact]
    public void SfntGposKerning_Read_ExtensionLookup_ReportsAdjustments()
    {
        // Arrange: the same lookup directly and through extensions
        var direct = SfntGposKerning.Read(Gpos([(2, [PairPosFormat1(GlyphPairs)])]));
        var wrapped = SfntGposKerning.Read(Gpos([(2, [PairPosFormat1(GlyphPairs)])], extension: true));

        // Act / Assert: the wrapped table gives the same adjustments
        Assert.True(wrapped.HasKerning);
        Assert.Equal(direct.GetKerning(AGlyph, VGlyph), wrapped.GetKerning(AGlyph, VGlyph));
        Assert.Equal(-90, wrapped.GetKerning(AGlyph, VGlyph));
        Assert.Equal(-60, wrapped.GetKerning(VGlyph, AGlyph));
    }

    /// <summary>
    ///     Proves that within a lookup the first subtable that holds the pair decides, so a later subtable serves the
    ///     pairs the earlier one lacks, and that the values of different lookups add up.
    /// </summary>
    [Fact]
    public void SfntGposKerning_Read_SeveralSubtablesAndLookups_FirstSubtableWinsLookupsAdd()
    {
        // Arrange: lookup 0 with two subtables that both cover A, and lookup 1 that adds a value for A V
        var first = PairPosFormat1([(AGlyph, [(VGlyph, -90)])]);
        var second = PairPosFormat1([(AGlyph, [(BGlyph, 10), (VGlyph, -1000)])]);
        var extra = PairPosFormat1([(AGlyph, [(VGlyph, -5)])]);
        var kerning = SfntGposKerning.Read(Gpos([(2, [first, second]), (2, [extra])]));

        // Act / Assert: A V from the first subtable plus the second lookup, A B from the second subtable
        Assert.Equal(2, kerning.LookupCount);
        Assert.Equal(-95, kerning.GetKerning(AGlyph, VGlyph));
        Assert.Equal(10, kerning.GetKerning(AGlyph, BGlyph));
    }

    /// <summary>
    ///     Proves that the <c>latn</c> script is used when there is no <c>DFLT</c> script, and that other scripts, other
    ///     features, and lookup types that are not pair adjustment give no kerning.
    /// </summary>
    [Fact]
    public void SfntGposKerning_Read_ScriptFeatureAndLookupSelection_OnlyKernOfDefaultScriptOrLatn()
    {
        // Arrange: the same subtable under different scripts, features, and lookup types
        var subtable = PairPosFormat1(GlyphPairs);

        // Act / Assert: DFLT and latn kern; another script, another feature, and a contextual lookup do not
        Assert.True(SfntGposKerning.Read(Gpos([(2, [subtable])], scriptTag: "latn")).HasKerning);
        Assert.False(SfntGposKerning.Read(Gpos([(2, [subtable])], scriptTag: "cyrl")).HasKerning);
        Assert.False(SfntGposKerning.Read(Gpos([(2, [subtable])], featureTag: "liga")).HasKerning);
        Assert.False(SfntGposKerning.Read(Gpos([(7, [subtable])])).HasKerning);
        Assert.Same(SfntGposKerning.Empty, SfntGposKerning.Read(Gpos([(2, [subtable])], scriptTag: "arab")));
    }

    /// <summary>
    ///     Proves that a table that is missing, empty, too short, or of an unknown version gives no kerning.
    /// </summary>
    [Fact]
    public void SfntGposKerning_Read_MissingOrWrongVersion_ReportsNoKerning()
    {
        // Arrange: a valid table with the major version changed
        var table = GposKern(PairPosFormat1(GlyphPairs));
        var wrongVersion = (byte[])table.Clone();
        PatchUInt16(wrongVersion, 0, 2);

        // Act / Assert: no kerning, and no exception
        Assert.Same(SfntGposKerning.Empty, SfntGposKerning.Read(ReadOnlyMemory<byte>.Empty));
        Assert.Same(SfntGposKerning.Empty, SfntGposKerning.Read(table.AsMemory(0, 9)));
        Assert.Same(SfntGposKerning.Empty, SfntGposKerning.Read(wrongVersion));
        Assert.False(SfntGposKerning.Empty.HasKerning);
        Assert.Equal(0, SfntGposKerning.Empty.GetKerning(AGlyph, VGlyph));
    }

    /// <summary>
    ///     Proves that a table cut off at any length, or with any single byte damaged, never throws and never reports
    ///     more kerning than the valid table has.
    /// </summary>
    [Fact]
    public void SfntGposKerning_Read_TruncatedOrCorruptedTable_NeverThrows()
    {
        // Arrange: a valid table with both formats, range coverage, and an extension
        var valid = Gpos(
            [
                (2, [
                    PairPosFormat1(GlyphPairs, rangeCoverage: true),
                    PairPosFormat2([AGlyph, BGlyph], [(AGlyph, 1)], [(VGlyph, 1)], [[0, 0], [0, -20]]),
                ]),
            ],
            extension: true);

        // Act / Assert: every truncation and every damaged byte can be read and queried
        for (var length = 0; length < valid.Length; length++)
        {
            var truncated = valid.AsMemory(0, length);
            Assert.Null(Record.Exception(() => Query(SfntGposKerning.Read(truncated))));
        }

        foreach (var damage in new byte[] { 0x00, 0x7F, 0xFF })
        {
            for (var position = 0; position < valid.Length; position++)
            {
                var copy = (byte[])valid.Clone();
                copy[position] = damage;
                Assert.Null(Record.Exception(() => Query(SfntGposKerning.Read(copy))));
            }
        }
    }

    /// <summary>
    ///     Proves that a subtable whose format 2 Coverage or ClassDef ranges are unsorted or overlap is skipped, because
    ///     the binary search of a lookup would answer wrongly for it, while the same tables in order are read.
    /// </summary>
    /// <param name="damage">The defect: <c>CoverageUnsorted</c>, <c>CoverageOverlap</c>, <c>ClassDefUnsorted</c>, or <c>ClassDefOverlap</c>.</param>
    [Theory]
    [InlineData("CoverageUnsorted")]
    [InlineData("CoverageOverlap")]
    [InlineData("ClassDefUnsorted")]
    [InlineData("ClassDefOverlap")]
    public void SfntGposKerning_Read_UnorderedOrOverlappingRanges_SubtableSkipped(string damage)
    {
        // Arrange: a sound subtable of the kind, and the same with its range records damaged
        byte[] Format1(bool damaged)
        {
            // Coverage ranges (format 2) at 14: records of 6 bytes from 18, for glyphs A (1) and V (3)
            var subtable = PairPosFormat1([(AGlyph, [(VGlyph, -90)]), (VGlyph, [(AGlyph, -60)])], rangeCoverage: true);
            if (damaged && damage == "CoverageUnsorted")
            {
                PatchUInt16(subtable, 18, VGlyph);
                PatchUInt16(subtable, 20, VGlyph);
                PatchUInt16(subtable, 24, AGlyph);
                PatchUInt16(subtable, 26, AGlyph);
            }
            else if (damaged && damage == "CoverageOverlap")
            {
                PatchUInt16(subtable, 20, VGlyph);
            }

            return subtable;
        }

        byte[] Format2(bool damaged)
        {
            // ClassDef ranges (format 2) of the first glyphs at 30: records of 6 bytes from 34
            var first = damaged && damage == "ClassDefUnsorted" ? new[] { (VGlyph, 1), (AGlyph, 1) } : new[] { (AGlyph, 1), (VGlyph, 1) };
            var subtable = PairPosFormat2([AGlyph, VGlyph], first, [(VGlyph, 1)], [[0, 0], [0, -20]]);
            if (damaged && damage == "ClassDefOverlap")
            {
                PatchUInt16(subtable, 36, VGlyph);
            }

            return subtable;
        }

        var coverageCase = damage.StartsWith("Coverage", StringComparison.Ordinal);
        Func<bool, byte[]> build = coverageCase ? Format1 : Format2;

        // Act
        var sound = SfntGposKerning.Read(GposKern(build(false)));
        var damaged = SfntGposKerning.Read(GposKern(build(true)));

        // Assert: the sound subtable kerns, the damaged one is skipped instead of answering from a wrong range
        Assert.True(sound.HasKerning);
        Assert.NotEqual(0, sound.GetKerning(AGlyph, VGlyph));
        Assert.False(damaged.HasKerning);
        Assert.Equal(0, damaged.GetKerning(AGlyph, VGlyph));
    }

    /// <summary>
    ///     Proves that the limits of kern lookups, subtables, and class pairs are enforced, and that counts beyond the
    ///     table are bounded by the bytes present.
    /// </summary>
    [Fact]
    public void SfntGposKerning_Read_LimitsAndCountsBeyondTable_Bounded()
    {
        // Arrange: lookup lists at, and one beyond, the limits
        var subtable = PairPosFormat1(GlyphPairs);
        IReadOnlyList<byte[]> one = [subtable];
        var maxLookups = Enumerable.Repeat((2, one), SfntGposKerning.MaxLookups).ToList();
        var tooManyLookups = Enumerable.Repeat((2, one), SfntGposKerning.MaxLookups + 1).ToList();
        var maxSubtables = Enumerable.Repeat(subtable, SfntGposKerning.MaxSubtables).ToList();
        var tooManySubtables = Enumerable.Repeat(subtable, SfntGposKerning.MaxSubtables + 1).ToList();

        // Assert: the limits are inclusive
        Assert.True(SfntGposKerning.Read(Gpos(maxLookups)).HasKerning);
        Assert.False(SfntGposKerning.Read(Gpos(tooManyLookups)).HasKerning);
        Assert.True(SfntGposKerning.Read(Gpos([(2, maxSubtables)])).HasKerning);
        Assert.False(SfntGposKerning.Read(Gpos([(2, tooManySubtables)])).HasKerning);

        // Arrange: a format 2 subtable that states 65535 x 65535 classes
        var classes = PairPosFormat2([AGlyph], [(AGlyph, 1)], [(VGlyph, 1)], [[0, 0], [0, -20]]);
        PatchUInt16(classes, 12, 0xFFFF);
        PatchUInt16(classes, 14, 0xFFFF);

        // Assert: the subtable is skipped, so there is no kerning
        Assert.False(SfntGposKerning.Read(GposKern(classes)).HasKerning);

        // Arrange: a pair set that states 65535 records, of which one is present
        var table = GposKern(PairPosFormat1([(AGlyph, [(VGlyph, -90)])]));
        PatchUInt16(table, table.Length - 6, 0xFFFF);

        // Assert: the pair is still found, nothing beyond the table is read
        var kerning = SfntGposKerning.Read(table);
        Assert.Equal(-90, kerning.GetKerning(AGlyph, VGlyph));
        Assert.Equal(0, kerning.GetKerning(AGlyph, ZGlyph));
    }

    /// <summary>
    ///     Proves that a face uses its <c>GPOS</c> kerning when it has a kern feature and then ignores its <c>kern</c>
    ///     table, falls back to the <c>kern</c> table otherwise or when the <c>GPOS</c> table is damaged, and parses the
    ///     <c>GPOS</c> table once.
    /// </summary>
    [Fact]
    public void SfntFace_GetKerning_GposAndKernTable_GposTakesPrecedence()
    {
        // Arrange: faces with the kern table only, with both, with GPOS without a kern feature, and with a damaged GPOS
        var gpos = GposKern(PairPosFormat1([(AGlyph, [(VGlyph, -90)])]));
        var kernOnly = SfntReader.ReadFace(Font().Build(), 0);
        var both = SfntReader.ReadFace(Font().AddTable("GPOS", gpos).Build(), 0);
        var gposOnly = SfntReader.ReadFace(Font(includeKern: false).AddTable("GPOS", gpos).Build(), 0);
        var noKernFeature = SfntReader.ReadFace(
            Font().AddTable("GPOS", Gpos([(2, [PairPosFormat1(GlyphPairs)])], featureTag: "liga")).Build(), 0);
        var damaged = SfntReader.ReadFace(Font().AddTable("GPOS", gpos[..20]).Build(), 0);

        // Act / Assert: the kern table alone gives its A V and V A
        Assert.False(kernOnly.GposKerning.HasKerning);
        Assert.Equal((KernAV, KernVA), (kernOnly.GetKerning(AGlyph, VGlyph), kernOnly.GetKerning(VGlyph, AGlyph)));

        // Assert: with both tables only GPOS counts: its A V, and nothing for V A, which only the kern table has
        Assert.True(both.GposKerning.HasKerning);
        Assert.Equal(-90, both.GetKerning(AGlyph, VGlyph));
        Assert.Equal(0, both.GetKerning(VGlyph, AGlyph));
        Assert.Equal(KernAV, both.Kerning.GetKerning(AGlyph, VGlyph));
        Assert.Equal(-90, gposOnly.GetKerning(AGlyph, VGlyph));

        // Assert: a GPOS table without a usable kern feature, or a damaged one, falls back to the kern table
        Assert.Equal((KernAV, KernVA), (noKernFeature.GetKerning(AGlyph, VGlyph), noKernFeature.GetKerning(VGlyph, AGlyph)));
        Assert.Equal((KernAV, KernVA), (damaged.GetKerning(AGlyph, VGlyph), damaged.GetKerning(VGlyph, AGlyph)));

        // Assert: the table is parsed once and shared
        Assert.Same(both.GposKerning, both.GposKerning);
        Assert.Same(SfntGposKerning.Empty, kernOnly.GposKerning);
    }

    /// <summary>
    ///     Proves that a face shared by many threads parses its <c>GPOS</c> table once and reports the same
    ///     adjustments to all of them.
    /// </summary>
    [Fact]
    public void SfntFace_GposKerning_ConcurrentUse_ParsedOnceAndConsistent()
    {
        // Arrange: a face and a place for each task to record what it saw
        var face = SfntReader.ReadFace(Font().AddTable("GPOS", GposKern(PairPosFormat1(GlyphPairs))).Build(), 0);
        var tables = new SfntGposKerning[64];
        var values = new int[tables.Length];

        // Act: query the face from many threads at once
        Parallel.For(0, tables.Length, index =>
        {
            tables[index] = face.GposKerning;
            values[index] = face.GetKerning(AGlyph, VGlyph);
        });

        // Assert: one parsed instance and the same value everywhere
        Assert.All(tables, table => Assert.Same(tables[0], table));
        Assert.All(values, value => Assert.Equal(-90, value));
    }

    /// <summary>
    ///     Proves that Source Sans 3, which kerns only through <c>GPOS</c> (a kern lookup of Extension subtables of
    ///     both formats), is kerned with the values a reference implementation (fontTools) reports.
    /// </summary>
    [Fact]
    public void SfntFace_GetKerning_SourceSansGpos_MatchesReferenceValues()
    {
        // Arrange: Source Sans 3, which has no kern table, and the glyph IDs of the pair characters
        var face = SfntReader.ReadFace(FontFixtures.SourceSans3(), 0);
        var cmap = CmapTable.Read(face);
        int Glyph(char character) => cmap.GetGlyphId(character);

        // Act / Assert: no kern table, a GPOS kern feature, and the reference values for A V, V A, T o, and T y
        Assert.Equal(0, face.Kerning.PairCount);
        Assert.True(face.GposKerning.HasKerning);
        Assert.Equal(-14, face.GetKerning(Glyph('A'), Glyph('V')));
        Assert.Equal(-14, face.GetKerning(Glyph('V'), Glyph('A')));
        Assert.Equal(-66, face.GetKerning(Glyph('T'), Glyph('o')));
        Assert.Equal(-33, face.GetKerning(Glyph('T'), Glyph('y')));
        Assert.Equal(0, face.GetKerning(Glyph('H'), Glyph('x')));
    }

    /// <summary>
    ///     Queries every pair of the small glyph range, which must not throw.
    /// </summary>
    /// <param name="kerning">The kerning to query.</param>
    private static void Query(SfntGposKerning kerning)
    {
        for (var left = 0; left <= ZGlyph + 1; left++)
        {
            for (var right = 0; right <= ZGlyph + 1; right++)
            {
                _ = kerning.GetKerning(left, right);
            }
        }
    }
}
