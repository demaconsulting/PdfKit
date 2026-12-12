using DemaConsulting.PdfKit.Fonts;
using static DemaConsulting.PdfKit.Core.Tests.TestSupport.SyntheticFontBuilder;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the CmapTable unit.
/// </summary>
/// <remarks>
///     Each test puts a synthetic <c>cmap</c> table into the synthetic TrueType font and reads the face with
///     <see cref="SfntReader"/>, a documented dependency of the unit, so the subtables under test are exactly the
///     bytes the test built. Nothing is mocked.
/// </remarks>
public class CmapTableTests
{
    /// <summary>
    ///     The subtable kinds in descending priority: platform, encoding, and format.
    /// </summary>
    private static readonly (int PlatformId, int EncodingId, int Format)[] PriorityOrder =
        [(3, 10, 12), (0, 4, 12), (3, 1, 4), (0, 3, 4), (0, 5, 4), (3, 0, 4)];

    /// <summary>
    ///     Proves that a format 4 subtable maps code points through segment deltas.
    /// </summary>
    [Fact]
    public void CmapTable_GetGlyphId_Format4Delta_MapsCodePoints()
    {
        // Arrange: the synthetic font with only its format 4 subtable
        var cmap = Read(CmapFormat4(3, 1, [(0x20, SpaceGlyph), (0x41, AGlyph), (0xC4, ADieresisGlyph)]));

        // Act / Assert: each mapped character finds its glyph
        Assert.True(cmap.HasMappings);
        Assert.Equal(SpaceGlyph, cmap.GetGlyphId(0x20));
        Assert.Equal(AGlyph, cmap.GetGlyphId(0x41));
        Assert.Equal(ADieresisGlyph, cmap.GetGlyphId(0xC4));
    }

    /// <summary>
    ///     Proves that a format 4 subtable maps code points through its glyph ID array, adding the segment delta.
    /// </summary>
    [Fact]
    public void CmapTable_GetGlyphId_Format4RangeOffset_MapsCodePoints()
    {
        // Arrange: segment U+0041..U+0043 indexes the glyph ID array [4, 0, 6] with delta 1; then the terminator
        var subtable = new List<byte>();
        WriteUInt16(subtable, 4);
        WriteUInt16(subtable, 16 + 2 * 8 + 6);
        WriteUInt16(subtable, 0);
        WriteUInt16(subtable, 4);
        subtable.AddRange(new byte[6]);
        WriteUInt16(subtable, 0x43);
        WriteUInt16(subtable, 0xFFFF);
        WriteUInt16(subtable, 0);
        WriteUInt16(subtable, 0x41);
        WriteUInt16(subtable, 0xFFFF);
        WriteInt16(subtable, 1);
        WriteInt16(subtable, 1);
        WriteUInt16(subtable, 4);
        WriteUInt16(subtable, 0);
        WriteUInt16(subtable, 4);
        WriteUInt16(subtable, 0);
        WriteUInt16(subtable, 6);
        var cmap = Read(Cmap((3, 1, [.. subtable])));

        // Act / Assert: array entries plus the delta, and an array entry of 0 stays unmapped
        Assert.Equal(5, cmap.GetGlyphId(0x41));
        Assert.Equal(0, cmap.GetGlyphId(0x42));
        Assert.Equal(7, cmap.GetGlyphId(0x43));
        Assert.Equal(0, cmap.GetGlyphId(0x44));
    }

    /// <summary>
    ///     Proves that a format 12 subtable maps code points beyond the Basic Multilingual Plane and whole groups.
    /// </summary>
    [Fact]
    public void CmapTable_GetGlyphId_Format12_MapsSupplementaryCodePoints()
    {
        // Arrange: a group of three supplementary code points and the synthetic font's two subtables
        var groups = Read(CmapFormat12(3, 10, [(0x41, 0x41, 1), (0x10000, 0x10002, 3)]));
        var font = Read(null);

        // Act / Assert: consecutive glyphs for the group, and the smile through the format 12 subtable
        int[] codePoints = [0x41, 0x10000, 0x10001, 0x10002, 0x10003];
        Assert.Equal([1, 3, 4, 5, 0], codePoints.Select(groups.GetGlyphId));
        Assert.Equal(SmileGlyph, font.GetGlyphId(0x1F600));
        Assert.Equal(AGlyph, font.GetGlyphId(0x41));
    }

    /// <summary>
    ///     Proves that of several subtables the one with the highest priority is used, whatever the record order.
    /// </summary>
    [Fact]
    public void CmapTable_Read_SeveralSubtables_PrefersHighestPriority()
    {
        for (var index = 0; index < PriorityOrder.Length - 1; index++)
        {
            // Arrange: the lower-priority kind first, mapping A to glyph index + 2; the higher one maps A to index + 1
            var cmap = Read(Cmap(Subtable(PriorityOrder[index + 1], index + 2), Subtable(PriorityOrder[index], index + 1)));

            // Act / Assert: the higher-priority subtable wins
            Assert.Equal(index + 1, cmap.GetGlyphId(0x41));
        }
    }

    /// <summary>
    ///     Proves that a Windows Symbol subtable finds a plain 8-bit code at U+F000 plus the code.
    /// </summary>
    [Fact]
    public void CmapTable_GetGlyphId_SymbolSubtable_FallsBackToPrivateUseArea()
    {
        // Arrange: a symbol subtable mapping U+F041 to glyph 3 and U+0042 directly to glyph 2
        var cmap = Read(CmapFormat4(3, 0, [(0x42, 2), (0xF041, 3), (0xF01F, 4)]));

        // Act / Assert: direct mappings, the fallback for 8-bit codes, and no fallback below U+0020
        Assert.Equal(3, cmap.GetGlyphId(0x41));
        Assert.Equal(3, cmap.GetGlyphId(0xF041));
        Assert.Equal(2, cmap.GetGlyphId(0x42));
        Assert.Equal(0, cmap.GetGlyphId(0x1F));
    }

    /// <summary>
    ///     Proves that unmapped code points, code points outside Unicode, and glyph IDs beyond the font map to 0.
    /// </summary>
    [Fact]
    public void CmapTable_GetGlyphId_UnmappedOrOutOfRange_ReturnsNotdef()
    {
        // Arrange: a mapping of C to glyph 50, which the nine-glyph font does not have
        var cmap = Read(Cmap(
            (3, 1, Format4Subtable([(0x41, 1), (0x43, 50)])),
            (3, 10, Format12Subtable([(0x41, 0x41, 1), (0x43, 0x43, 50)]))));

        // Act / Assert: B is unmapped, negative and too-large code points are rejected, and C has no valid glyph
        Assert.Equal(1, cmap.GetGlyphId(0x41));
        Assert.Equal(0, cmap.GetGlyphId(0x42));
        Assert.Equal(0, cmap.GetGlyphId(0x43));
        Assert.Equal(0, cmap.GetGlyphId(-1));
        Assert.Equal(0, cmap.GetGlyphId(0x110000));
    }

    /// <summary>
    ///     Proves that a malformed subtable is skipped in favor of the next usable candidate.
    /// </summary>
    /// <param name="scenario">The defect of the preferred format 12 or format 4 subtable.</param>
    [Theory]
    [InlineData("Format12Unordered")]
    [InlineData("Format12Overlapping")]
    [InlineData("Format12BeyondUnicode")]
    [InlineData("Format12StartAfterEnd")]
    [InlineData("Format12LengthBeyondTable")]
    [InlineData("Format12GroupsBeyondLength")]
    [InlineData("Format4OddSegmentCount")]
    [InlineData("Format4NoTerminator")]
    [InlineData("Format4Overlapping")]
    [InlineData("Format4ArraysBeyondLength")]
    [InlineData("SubtableOffsetBeyondTable")]
    public void CmapTable_Read_MalformedSubtable_SkipsToNextCandidate(string scenario)
    {
        // Arrange: the damaged preferred subtable, then a valid (0, 3) format 4 subtable mapping A to glyph 2
        var damaged = BuildDamaged(scenario);
        var table = Cmap(damaged, (0, 3, Format4Subtable([(0x41, 2)])));
        if (scenario == "SubtableOffsetBeyondTable")
        {
            PatchUInt32(table, 8, 60000);
        }

        // Act: read the table
        var cmap = Read(table);

        // Assert: the valid fallback subtable is used
        Assert.Equal(2, cmap.GetGlyphId(0x41));
    }

    /// <summary>
    ///     Proves that a format 12 subtable stating more than 65,536 groups is skipped, and one at the limit is used.
    /// </summary>
    [Fact]
    public void CmapTable_Read_TooManyGroups_SkipsSubtable()
    {
        // Arrange: subtables with 65,536 and 65,537 ordered groups, each followed by a fallback mapping A to 2
        static (uint, uint, uint)[] Groups(int count) =>
            [.. Enumerable.Range(0, count).Select(index => ((uint)(2 * index + 0x41), (uint)(2 * index + 0x41), 1u))];
        var atLimit = Read(Cmap((3, 10, Format12Subtable(Groups(CmapTable.MaxFormat12Groups))), (3, 1, Format4Subtable([(0x41, 2)]))));
        var overLimit = Read(Cmap((3, 10, Format12Subtable(Groups(CmapTable.MaxFormat12Groups + 1))), (3, 1, Format4Subtable([(0x41, 2)]))));

        // Act / Assert: the subtable at the limit maps A to 1; over the limit the fallback maps A to 2
        Assert.Equal(1, atLimit.GetGlyphId(0x41));
        Assert.Equal(2, overLimit.GetGlyphId(0x41));
    }

    /// <summary>
    ///     Proves that a table without a usable Unicode subtable maps nothing and does not throw.
    /// </summary>
    [Fact]
    public void CmapTable_Read_NoUsableSubtable_MapsNothing()
    {
        // Arrange: a Macintosh format 6 subtable only, a truncated table, and records beyond the table
        var macintosh = Read(Cmap((1, 0, [0, 6, 0, 12, 0, 0, 0, 0x41, 0, 1, 0, 1])));
        var truncated = Read([0, 0]);
        var records = Read([0, 0, 0, 9, 0, 3, 0, 1]);

        // Act / Assert: no mappings at all
        foreach (var cmap in new[] { macintosh, truncated, records })
        {
            Assert.False(cmap.HasMappings);
            Assert.Equal(0, cmap.GetGlyphId(0x41));
        }
    }

    /// <summary>
    ///     Proves that a null face is rejected.
    /// </summary>
    [Fact]
    public void CmapTable_Read_NullFace_ThrowsArgumentNullException()
    {
        // Act / Assert: null face
        Assert.Throws<ArgumentNullException>(() => CmapTable.Read(null!));
    }

    /// <summary>
    ///     Reads the character map of the synthetic font with a replaced <c>cmap</c> table.
    /// </summary>
    /// <param name="cmap">The table to use, or <see langword="null"/> for the font's own table.</param>
    /// <returns>The character map.</returns>
    private static CmapTable Read(byte[]? cmap)
    {
        var builder = Font();
        if (cmap is not null)
        {
            builder.AddTable("cmap", cmap);
        }

        return CmapTable.Read(SfntReader.ReadFace(builder.Build(), 0));
    }

    /// <summary>
    ///     Builds an encoding record of a subtable kind that maps A to a glyph.
    /// </summary>
    /// <param name="kind">The platform, encoding, and format.</param>
    /// <param name="glyphId">The glyph of A.</param>
    /// <returns>The record with its subtable.</returns>
    private static (int, int, byte[]) Subtable((int PlatformId, int EncodingId, int Format) kind, int glyphId) =>
        (kind.PlatformId, kind.EncodingId, kind.Format == 12
            ? Format12Subtable([(0x41, 0x41, (uint)glyphId)])
            : Format4Subtable([(0x41, glyphId)]));

    /// <summary>
    ///     Builds a damaged preferred subtable mapping A to glyph 1.
    /// </summary>
    /// <param name="scenario">The defect.</param>
    /// <returns>The encoding record with the damaged subtable.</returns>
    private static (int, int, byte[]) BuildDamaged(string scenario)
    {
        switch (scenario)
        {
            case "Format12Unordered":
                return (3, 10, Format12Subtable([(0x50, 0x50, 1), (0x41, 0x41, 1)]));
            case "Format12Overlapping":
                return (3, 10, Format12Subtable([(0x41, 0x45, 1), (0x45, 0x46, 1)]));
            case "Format12BeyondUnicode":
                return (3, 10, Format12Subtable([(0x41, 0x110000, 1)]));
            case "Format12StartAfterEnd":
                return (3, 10, Format12Subtable([(0x42, 0x41, 1)]));
            case "Format12LengthBeyondTable":
                var long12 = Format12Subtable([(0x41, 0x41, 1)]);
                PatchUInt32(long12, 4, 60000);
                return (3, 10, long12);
            case "Format12GroupsBeyondLength":
                var shortGroups = Format12Subtable([(0x41, 0x41, 1)]);
                PatchUInt32(shortGroups, 4, 20);
                return (3, 10, shortGroups);
            case "Format4OddSegmentCount":
                var odd = Format4Subtable([(0x41, 1)]);
                PatchUInt16(odd, 6, 3);
                return (3, 1, odd);
            case "Format4NoTerminator":
                var noTerminator = Format4Subtable([(0x41, 1)]);
                PatchUInt16(noTerminator, 16, 0xFFFE);
                return (3, 1, noTerminator);
            case "Format4Overlapping":
                var overlapping = Format4Subtable([(0x41, 1), (0x42, 1)]);
                PatchUInt16(overlapping, 14 + 6 + 2 + 2, 0x41);
                return (3, 1, overlapping);
            case "Format4ArraysBeyondLength":
                var shortLength = Format4Subtable([(0x41, 1)]);
                PatchUInt16(shortLength, 2, 20);
                return (3, 1, shortLength);
            default:
                return (3, 10, Format12Subtable([(0x41, 0x41, 1)]));
        }
    }

    /// <summary>
    ///     Reads one exact subtable of a raw <c>cmap</c> table.
    /// </summary>
    /// <param name="cmap">The <c>cmap</c> table bytes.</param>
    /// <param name="platformId">The platform ID.</param>
    /// <param name="encodingId">The encoding ID.</param>
    /// <param name="glyphCount">The glyph count.</param>
    /// <returns>The table.</returns>
    private static CmapTable ExactSubtable(byte[] cmap, int platformId, int encodingId, int glyphCount = 1000) =>
        CmapTable.ReadSubtable(cmap, new SfntTable(0, cmap.Length), platformId, encodingId, glyphCount);

    /// <summary>
    ///     Proves that a (3, 0) symbol subtable read exactly maps its codes as they are, without the U+F000 retry, so
    ///     a caller can try the code ranges itself.
    /// </summary>
    [Fact]
    public void CmapTable_ReadSubtable_SymbolSubtable_MapsRawCodes()
    {
        // Arrange: a (3, 0) format 4 subtable mapping 0xF041 and a (3, 1) subtable mapping U+0041
        var cmap = Cmap((3, 1, Format4Subtable([(0x41, 2)])), (3, 0, Format4Subtable([(0xF041, 5)])));

        // Act: read the symbol subtable and the Unicode subtable exactly
        var symbol = ExactSubtable(cmap, 3, 0);
        var unicode = ExactSubtable(cmap, 3, 1);

        // Assert: raw codes only, no retry at U+F000 plus the code
        Assert.True(symbol.HasMappings);
        Assert.Equal(5, symbol.GetGlyphId(0xF041));
        Assert.Equal(0, symbol.GetGlyphId(0x41));
        Assert.Equal(2, unicode.GetGlyphId(0x41));
    }

    /// <summary>
    ///     Proves that the (1, 0) Macintosh subtable is read in formats 0, 4, and 6 and maps single-byte codes.
    /// </summary>
    [Fact]
    public void CmapTable_ReadSubtable_MacintoshFormats_MapByteCodes()
    {
        // Arrange: one (1, 0) subtable of each byte-code format
        var format0 = Cmap((1, 0, Format0Subtable([(0x41, 3), (0x80, 7)])));
        var format4 = CmapFormat4(1, 0, [(0x41, 4)]);
        var format6 = Cmap((1, 0, Format6Subtable(0x40, 9, 8, 0, 6)));

        // Act: read each exactly
        var table0 = ExactSubtable(format0, 1, 0);
        var table4 = ExactSubtable(format4, 1, 0);
        var table6 = ExactSubtable(format6, 1, 0);

        // Assert: each maps its codes; codes outside the format 6 run and unmapped bytes give glyph 0
        Assert.Equal((3, 7, 0), (table0.GetGlyphId(0x41), table0.GetGlyphId(0x80), table0.GetGlyphId(0x42)));
        Assert.Equal(4, table4.GetGlyphId(0x41));
        Assert.Equal((9, 8, 0, 6, 0, 0), (table6.GetGlyphId(0x40), table6.GetGlyphId(0x41), table6.GetGlyphId(0x42),
            table6.GetGlyphId(0x43), table6.GetGlyphId(0x44), table6.GetGlyphId(0x3F)));
    }

    /// <summary>
    ///     Proves that an exact read finds nothing for absent IDs and for truncated format 0 and format 6 subtables,
    ///     and honors the glyph count.
    /// </summary>
    [Fact]
    public void CmapTable_ReadSubtable_AbsentOrMalformed_MapsNothing()
    {
        // Arrange: a truncated format 0 subtable, a format 6 subtable whose count passes its length, and a good one
        var shortFormat0 = Format0Subtable([(0x41, 3)]);
        PatchUInt16(shortFormat0, 2, 100);
        var longFormat6 = Format6Subtable(0x41, 3);
        PatchUInt16(longFormat6, 8, 500);
        var good = Cmap((1, 0, Format0Subtable([(0x41, 3)])));

        // Act / Assert: nothing is mapped, and a glyph beyond the glyph count is unmapped
        Assert.False(ExactSubtable(Cmap((1, 0, shortFormat0)), 1, 0).HasMappings);
        Assert.False(ExactSubtable(Cmap((1, 0, longFormat6)), 1, 0).HasMappings);
        Assert.False(ExactSubtable(good, 3, 0).HasMappings);
        Assert.False(ExactSubtable([0, 0], 1, 0).HasMappings);
        Assert.Equal(0, ExactSubtable(good, 1, 0, glyphCount: 3).GetGlyphId(0x41));
        Assert.Throws<ArgumentNullException>(() => CmapTable.ReadSubtable(null!, new SfntTable(0, 0), 1, 0, 1));
    }

    /// <summary>
    ///     Proves that the Unicode selection of a raw table leaves out the (3, 0) symbol subtable that the face
    ///     selection uses last.
    /// </summary>
    [Fact]
    public void CmapTable_ReadUnicode_SymbolOnly_MapsNothing()
    {
        // Arrange: a table with only a symbol subtable, and one with a symbol and a Unicode subtable
        var symbolOnly = CmapFormat4(3, 0, [(0xF041, 5)]);
        var both = Cmap((3, 0, Format4Subtable([(0xF041, 5)])), (0, 3, Format4Subtable([(0x41, 2)])));

        // Act: select the Unicode subtable of each, and of the symbol-only face
        var none = CmapTable.ReadUnicode(symbolOnly, new SfntTable(0, symbolOnly.Length), 10);
        var unicode = CmapTable.ReadUnicode(both, new SfntTable(0, both.Length), 10);
        var face = Read(symbolOnly);

        // Assert: the raw Unicode selection skips the symbol subtable; the face selection keeps it with the retry
        Assert.False(none.HasMappings);
        Assert.Equal(2, unicode.GetGlyphId(0x41));
        Assert.Equal(5, face.GetGlyphId(0x41));
    }

    /// <summary>
    ///     Proves that a glyph maps back to the lowest code that selects it, in every format, and that glyph 0 and
    ///     unmapped glyphs have no code.
    /// </summary>
    [Fact]
    public void CmapTable_TryGetCode_ReverseMap_LowestCode()
    {
        // Arrange: tables of each format where glyph 2 is reached by two codes
        var format4 = ExactSubtable(CmapFormat4(3, 1, [(0x41, 2), (0x61, 2), (0x42, 3)]), 3, 1);
        var format12 = ExactSubtable(CmapFormat12(3, 10, [(0x30, 0x30, 2), (0x1F600, 0x1F601, 2)]), 3, 10);
        var format0 = ExactSubtable(Cmap((1, 0, Format0Subtable([(0x90, 2), (0x50, 2)]))), 1, 0);
        var format6 = ExactSubtable(Cmap((1, 0, Format6Subtable(0x20, 0, 2, 2))), 1, 0);

        // Act / Assert: the lowest code of glyph 2 in each; glyph 0 and an unmapped glyph have none
        Assert.True(format4.TryGetCode(2, out var code4));
        Assert.True(format12.TryGetCode(2, out var code12));
        Assert.True(format0.TryGetCode(2, out var code0));
        Assert.True(format6.TryGetCode(2, out var code6));
        Assert.Equal((0x41, 0x30, 0x50, 0x21), (code4, code12, code0, code6));
        Assert.True(format12.TryGetCode(3, out var supplementary));
        Assert.Equal(0x1F601, supplementary);
        Assert.False(format4.TryGetCode(0, out _));
        Assert.False(format4.TryGetCode(9, out _));
        Assert.False(ExactSubtable([0, 0], 3, 1).TryGetCode(2, out _));
    }
}
