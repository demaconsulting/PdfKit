using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Fonts;
using static DemaConsulting.PdfKit.Core.Tests.TestSupport.SyntheticFontBuilder;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the TrueTypeSubsetter unit (<see cref="TrueTypeSubsetter"/>, <see cref="GlyfTable"/>, and
///     <see cref="SfntWriter"/>).
/// </summary>
/// <remarks>
///     The inputs are synthetic fonts read with <see cref="SfntReader"/>, a documented dependency of the unit. Every
///     font program the unit writes is checked with the independent <see cref="SfntTestReader"/>, so the subsetter is
///     never verified with its own code. Nothing is mocked.
/// </remarks>
public class TrueTypeSubsetterTests
{
    /// <summary>
    ///     Proves that a subset keeps the outlines of the used glyphs and .notdef at their IDs and empties the others.
    /// </summary>
    [Fact]
    public void TrueTypeSubsetter_Subset_UsedGlyphs_KeepsOnlyThoseOutlines()
    {
        // Arrange: the synthetic font and an independent view of it
        var data = Font().Build();
        var original = SfntTestReader.Parse(data);

        // Act: subset A and V
        var subset = SfntTestReader.Parse(Subset(data, AGlyph, VGlyph));

        // Assert: glyphs 0, 1, and 3 hold their original bytes; glyph 2 (B) is empty
        Assert.Equal(4, subset.GlyphCount);
        Assert.Equal([true, true, false, true], subset.GetGlyphLengths().Select(length => length > 0));
        foreach (var glyph in new[] { NotdefGlyph, AGlyph, VGlyph })
        {
            Assert.Equal(original.GetGlyph(glyph), subset.GetGlyph(glyph)[..original.GetGlyph(glyph).Length]);
        }
    }

    /// <summary>
    ///     Proves that a used composite glyph keeps the glyphs it is built from.
    /// </summary>
    [Fact]
    public void TrueTypeSubsetter_Subset_CompositeGlyph_KeepsComponents()
    {
        // Act: subset only Ä, a composite of A and the dieresis
        var subset = SfntTestReader.Parse(Subset(Font().Build(), ADieresisGlyph));

        // Assert: .notdef, A, Ä, and the dieresis are kept; B and V are empty
        Assert.Equal(6, subset.GlyphCount);
        Assert.Equal([true, true, false, false, true, true], subset.GetGlyphLengths().Select(length => length > 0));
    }

    /// <summary>
    ///     Proves that the components of nested composite glyphs are kept transitively.
    /// </summary>
    [Fact]
    public void TrueTypeSubsetter_Subset_NestedComposite_KeepsComponentsTransitively()
    {
        // Arrange: glyph 4 is built from glyph 3, which is built from glyphs 1 and 2
        var simple = FillerGlyph(12);
        var data = GlyphFont([
            simple, simple, simple,
            CompositeGlyph([new CompositeComponent(1, 0, 0), new CompositeComponent(2, 0, 0)]),
            CompositeGlyph([new CompositeComponent(3, 10, 10)]),
            simple,
        ]).Build();

        // Act: subset glyph 4
        var subset = SfntTestReader.Parse(Subset(data, 4));

        // Assert: every glyph below 5 is kept, and the glyph count ends at 4
        Assert.Equal(5, subset.GlyphCount);
        Assert.All(subset.GetGlyphLengths(), length => Assert.True(length > 0));
    }

    /// <summary>
    ///     Proves that the glyph count of a subset is the highest kept glyph ID plus one.
    /// </summary>
    [Fact]
    public void TrueTypeSubsetter_Subset_HighestGlyph_TruncatesGlyphCount()
    {
        // Arrange: the synthetic font
        var data = Font().Build();

        // Act: subset no glyphs, and the last glyph twice
        var empty = SfntTestReader.Parse(Subset(data));
        var last = SfntTestReader.Parse(Subset(data, SpaceGlyph, SpaceGlyph));

        // Assert: only .notdef, or all nine glyph slots with the empty space glyph last
        Assert.Equal(1, empty.GlyphCount);
        Assert.Equal(9, last.GlyphCount);
        Assert.Equal(1, last.GetGlyphLengths().Count(length => length > 0));
    }

    /// <summary>
    ///     Proves that a subset holds the required, hinting, and identification tables, adjusted to the subset, and
    ///     no character map or kerning.
    /// </summary>
    [Fact]
    public void TrueTypeSubsetter_Subset_FontTables_KeepsRequiredAndHintingTables()
    {
        // Arrange: the synthetic font with a version 2 post table
        var data = Font().AddTable("post", [0, 2, 0, 0, .. Post(1, -10, -120, 40)[4..], 0, 0]).Build();
        var original = SfntTestReader.Parse(data);

        // Act: subset A
        var subset = SfntTestReader.Parse(Subset(data, AGlyph));

        // Assert: the table set, unchanged copies, full metrics, and a version 3.0 post table with the header values
        string[] expected = ["OS/2", "cvt ", "fpgm", "glyf", "head", "hhea", "hmtx", "loca", "maxp", "name", "post", "prep"];
        Assert.Equal(expected, subset.DirectoryTags);
        foreach (var tag in new[] { "OS/2", "cvt ", "fpgm", "prep", "name" })
        {
            Assert.Equal(original.GetTable(tag), subset.GetTable(tag));
        }

        Assert.Equal(2, subset.NumberOfHMetrics);
        Assert.Equal(original.GetTable("hmtx")[..8], subset.GetTable("hmtx"));
        Assert.Equal([0, 3, 0, 0, .. original.GetTable("post")[4..16], .. new byte[16]], subset.GetTable("post"));
        Assert.Equal(2, subset.GlyphCount);
    }

    /// <summary>
    ///     Proves that metrics of glyphs after the full horizontal metrics are expanded with their bearings.
    /// </summary>
    [Fact]
    public void TrueTypeSubsetter_Subset_ShortHorizontalMetrics_WritesFullMetrics()
    {
        // Arrange: three full metrics, then bearings of 30 to 80 for glyphs 3 to 8
        var data = Font().AddTable("hhea", Hhea(800, -200, 0, 3)).AddTable("hmtx", Hmtx([500, 600, 620], 6)).Build();

        // Act: subset the space (glyph 8)
        var subset = SfntTestReader.Parse(Subset(data, SpaceGlyph));

        // Assert: nine full metrics; glyph 8 has the last advance and its own bearing
        Assert.Equal(9, subset.NumberOfHMetrics);
        Assert.Equal(620, subset.GetAdvanceWidth(8));
        Assert.Equal([0, 80], subset.GetTable("hmtx")[34..36]);
    }

    /// <summary>
    ///     Proves that a name table larger than 64 KB is left out of a subset.
    /// </summary>
    [Fact]
    public void TrueTypeSubsetter_Subset_LargeNameTable_Dropped()
    {
        // Arrange: a name table with a 70,000-byte string
        var name = Name([new NameRecord(3, 1, 0x409, 6, "Big"), new NameRecord(3, 1, 0x409, 5, new string('v', 35000))]);
        var data = Font().AddTable("name", name).Build();

        // Act: subset A
        var subset = SfntTestReader.Parse(Subset(data, AGlyph));

        // Assert: no name table
        Assert.False(subset.Tables.ContainsKey("name"));
    }

    /// <summary>
    ///     Proves that a subset whose glyph data fits short offsets gets a short loca table.
    /// </summary>
    [Fact]
    public void TrueTypeSubsetter_Subset_SmallGlyphData_WritesShortLoca()
    {
        // Act: subset a font that uses a long loca table
        var subset = SfntTestReader.Parse(Subset(Font(longLoca: true).Build(), AGlyph, BGlyph));

        // Assert: short offsets
        Assert.Equal(0, subset.IndexToLocFormat);
        Assert.Equal(2 * (subset.GlyphCount + 1), subset.GetTable("loca").Length);
        Assert.Equal([true, true, true], subset.GetGlyphLengths().Select(length => length > 0));
    }

    /// <summary>
    ///     Proves that a subset whose glyph data exceeds short offsets gets a long loca table.
    /// </summary>
    [Fact]
    public void TrueTypeSubsetter_Subset_LargeGlyphData_WritesLongLoca()
    {
        // Arrange: two glyphs of 70,000 bytes each
        var data = GlyphFont([FillerGlyph(12), FillerGlyph(70000), FillerGlyph(70000)], longLoca: true).Build();

        // Act: subset both large glyphs
        var subset = SfntTestReader.Parse(Subset(data, 1, 2));

        // Assert: long offsets that locate both glyphs
        Assert.Equal(1, subset.IndexToLocFormat);
        Assert.Equal([12, 70000, 70000], subset.GetGlyphLengths());
    }

    /// <summary>
    ///     Proves that a subset is a valid font program: sorted directory, binary search fields, aligned tables, and
    ///     balanced checksums.
    /// </summary>
    [Fact]
    public void TrueTypeSubsetter_Subset_Output_ValidFontProgram()
    {
        // Act: subset several glyphs
        var subset = SfntTestReader.Parse(Subset(Font().Build(), AGlyph, ADieresisGlyph, SmileGlyph));

        // Assert: the structure readers check
        Assert.Equal(0x00010000u, subset.SfntVersion);
        Assert.Equal(subset.DirectoryTags.Order(StringComparer.Ordinal), subset.DirectoryTags);
        Assert.Equal((128, 3, 64), (subset.SearchRange, subset.EntrySelector, subset.RangeShift));
        Assert.True(subset.TablesAlignedAndInRange());
        Assert.True(subset.TableChecksumsValid());
        Assert.True(subset.FileChecksumValid());
    }

    /// <summary>
    ///     Proves that the same glyph set always produces the same subset.
    /// </summary>
    [Fact]
    public void TrueTypeSubsetter_Subset_SameGlyphs_IdenticalOutput()
    {
        // Arrange: the synthetic font
        var data = Font().Build();

        // Act: subset the same set in two orders
        var first = Subset(data, VGlyph, AGlyph);
        var second = Subset(data, AGlyph, VGlyph, AGlyph);

        // Assert: identical bytes
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that invalid subset arguments are rejected.
    /// </summary>
    [Fact]
    public void TrueTypeSubsetter_Subset_InvalidArguments_Throw()
    {
        // Arrange: a TrueType face, its glyph table, a CFF face, and the glyph table of another face
        var face = SfntReader.ReadFace(Font().Build(), 0);
        var glyf = GlyfTable.Read(face);
        var cff = SfntReader.ReadFace(CffFont().Build(), 0);
        var otherGlyf = GlyfTable.Read(SfntReader.ReadFace(GlyphFont([FillerGlyph(12)]).Build(), 0));

        // Act / Assert: glyph IDs outside the font, CFF faces, foreign glyph tables, and nulls
        Assert.Throws<ArgumentOutOfRangeException>(() => TrueTypeSubsetter.Subset(face, glyf, [9]));
        Assert.Throws<ArgumentOutOfRangeException>(() => TrueTypeSubsetter.Subset(face, glyf, [-1]));
        Assert.Throws<ArgumentException>(() => TrueTypeSubsetter.Subset(cff, glyf, [1]));
        Assert.Throws<ArgumentException>(() => TrueTypeSubsetter.Subset(face, otherGlyf, [1]));
        Assert.Throws<ArgumentNullException>(() => TrueTypeSubsetter.Subset(null!, glyf, [1]));
        Assert.Throws<ArgumentNullException>(() => TrueTypeSubsetter.Subset(face, null!, [1]));
        Assert.Throws<ArgumentNullException>(() => TrueTypeSubsetter.Subset(face, glyf, null!));
    }

    /// <summary>
    ///     Proves that a face of a collection is extracted into a standalone program with every table unchanged.
    /// </summary>
    [Fact]
    public void TrueTypeSubsetter_ExtractFace_CollectionFace_RebasesTables()
    {
        // Arrange: a collection whose second face is a distinct font
        var second = Font(postScriptName: "Second-Face").Build();
        var collection = Ttc([Font().Build(), second]);

        // Act: extract the second face
        var extracted = TrueTypeSubsetter.ExtractFace(SfntReader.ReadFace(collection, 1));

        // Assert: a valid standalone program holding the second face's tables, readable as that face
        var reader = SfntTestReader.Parse(extracted);
        var original = SfntTestReader.Parse(second);
        Assert.True(reader.TableChecksumsValid());
        Assert.True(reader.FileChecksumValid());
        Assert.Equal(original.Tables.Keys.Order(StringComparer.Ordinal), reader.DirectoryTags);
        Assert.All(reader.DirectoryTags.Where(tag => tag != "head"), tag => Assert.Equal(original.GetTable(tag), reader.GetTable(tag)));
        Assert.Equal("Second-Face", SfntReader.ReadFace(extracted, 0).PostScriptName);
    }

    /// <summary>
    ///     Proves that a CFF face is extracted with every table except its digital signature.
    /// </summary>
    [Fact]
    public void TrueTypeSubsetter_ExtractFace_CffFont_KeepsEveryTableButSignature()
    {
        // Arrange: the synthetic CFF font with a signature table
        var data = CffFont().AddTable("DSIG", [0, 0, 0, 1, 0, 0, 0, 0]).Build();

        // Act: extract the face
        var reader = SfntTestReader.Parse(TrueTypeSubsetter.ExtractFace(SfntReader.ReadFace(data, 0)));

        // Assert: an OTTO program with the CFF table and without DSIG
        Assert.Equal(0x4F54544Fu, reader.SfntVersion);
        Assert.Equal(["CFF ", "OS/2", "cmap", "head", "hhea", "hmtx", "maxp", "name", "post"], reader.DirectoryTags);
        Assert.Equal(SfntTestReader.Parse(data).GetTable("CFF "), reader.GetTable("CFF "));
        Assert.Throws<ArgumentNullException>(() => TrueTypeSubsetter.ExtractFace(null!));
    }

    /// <summary>
    ///     Proves that a table whose tag has a byte above 0x7F, which the reader accepts, is left out of the extracted
    ///     program instead of making the writer throw (found by fuzzing: saving a document with such a font threw
    ///     ArgumentException).
    /// </summary>
    [Fact]
    public void TrueTypeSubsetter_ExtractFace_NonAsciiTableTag_TableLeftOut()
    {
        // Arrange: a font with a table that has a non-ASCII tag
        var data = CffFont().AddTable("\u00C3xyz", [1, 2, 3, 4]).Build();
        var face = SfntReader.ReadFace(data, 0);

        // Act: extract the face
        var reader = SfntTestReader.Parse(TrueTypeSubsetter.ExtractFace(face));

        // Assert: the face has the table, and the program has every other table
        Assert.Contains("\u00C3xyz", face.Tables.Keys);
        Assert.Equal(["CFF ", "OS/2", "cmap", "head", "hhea", "hmtx", "maxp", "name", "post"], reader.DirectoryTags);
    }

    /// <summary>
    ///     Proves that the glyph ranges, components, and tops of glyphs are read, including nested composites and
    ///     every transformation kind.
    /// </summary>
    [Fact]
    public void GlyfTable_Read_CompositeGlyphs_ReadsComponents()
    {
        // Arrange: components with no scale, a scale, x and y scales, and a 2 by 2 matrix, and a nested composite
        var data = GlyphFont([
            FillerGlyph(12, 650),
            FillerGlyph(12, 700),
            [],
            CompositeGlyph([
                new CompositeComponent(1, 0, 0),
                new CompositeComponent(0, 0, 0, 0x0008),
                new CompositeComponent(1, 0, 0, 0x0040),
                new CompositeComponent(0, 0, 0, 0x0080),
                new CompositeComponent(1, 5, 5),
            ]),
            CompositeGlyph([new CompositeComponent(3, 0, 0)]),
        ]).Build();

        // Act: read the glyph table
        var glyf = GlyfTable.Read(SfntReader.ReadFace(data, 0));

        // Assert: components in order, empty lists for simple and empty glyphs, ranges, and tops
        Assert.Equal(5, glyf.GlyphCount);
        Assert.Equal([1, 0, 1, 0, 1], glyf.GetComponents(3));
        Assert.Equal([3], glyf.GetComponents(4));
        Assert.Empty(glyf.GetComponents(0));
        Assert.Empty(glyf.GetComponents(2));
        Assert.Equal((12, 12), glyf.GetGlyphRange(1));
        Assert.Equal((24, 0), glyf.GetGlyphRange(2));
        Assert.True(glyf.TryGetYMax(1, out var yMax));
        Assert.Equal(700, yMax);
        Assert.False(glyf.TryGetYMax(2, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => glyf.GetComponents(5));
        Assert.Throws<ArgumentOutOfRangeException>(() => glyf.GetGlyphRange(-1));
    }

    /// <summary>
    ///     Proves that malformed glyph locations and glyph data are rejected.
    /// </summary>
    /// <param name="scenario">The defect.</param>
    [Theory]
    [InlineData("LocaTooShort")]
    [InlineData("LocaDecreasing")]
    [InlineData("LocaPastGlyf")]
    [InlineData("GlyphShorterThanHeader")]
    [InlineData("ComponentOutOfRange")]
    [InlineData("ComponentRecordTruncated")]
    [InlineData("ComponentArgumentsTruncated")]
    [InlineData("ComponentTransformationTruncated")]
    [InlineData("SimpleEndPointsTruncated")]
    [InlineData("SimpleEndPointsDecrease")]
    [InlineData("SimpleInstructionsTruncated")]
    [InlineData("SimpleFlagsTruncated")]
    [InlineData("SimpleCoordinatesTruncated")]
    [InlineData("SimpleFlagsOverrunContours")]
    public void GlyfTable_Read_MalformedGlyphData_ThrowsPdfFormatException(string scenario)
    {
        // Arrange: the damaged font
        var simple = FillerGlyph(12);
        var composite = CompositeGlyph([new CompositeComponent(1, 0, 0)]);
        var triangle = SimpleGlyph([(0, 0, true), (100, 0, true), (50, 80, true)]);
        var twoContours = SimpleGlyph([(0, 0, true), (10, 0, true)], [(20, 0, true), (30, 0, true)]);
        var builder = scenario switch
        {
            "LocaTooShort" => GlyphFont([simple, simple, composite]).AddTable("loca", [0, 0, 0, 6, 0, 12]),
            "LocaDecreasing" => GlyphFont([simple, simple, composite]).AddTable("loca", [0, 0, 0, 6, 0, 3, 0, 20]),
            "LocaPastGlyf" => GlyphFont([simple, simple, composite]).AddTable("loca", [0, 0, 0, 6, 0, 12, 0, 200]),
            "GlyphShorterThanHeader" => GlyphFont([simple, [0, 1, 0, 0], simple]),
            "ComponentOutOfRange" => GlyphFont([simple, simple, CompositeGlyph([new CompositeComponent(3, 0, 0)])]),
            "ComponentRecordTruncated" => GlyphFont([simple, simple, composite[..12]]),
            "ComponentArgumentsTruncated" => GlyphFont([simple, simple, composite[..16]]),
            "SimpleEndPointsTruncated" => GlyphFont([simple, triangle[..12]]),
            "SimpleEndPointsDecrease" => GlyphFont([simple, PatchedCopy(twoContours, 10, 9)]),
            "SimpleInstructionsTruncated" => GlyphFont([simple, PatchedCopy(triangle, 12, 100)]),
            "SimpleFlagsTruncated" => GlyphFont([simple, triangle[..16]]),
            "SimpleCoordinatesTruncated" => GlyphFont([simple, triangle[..20]]),
            "SimpleFlagsOverrunContours" => GlyphFont([simple, PatchedCopy(PatchedCopy(triangle, 10, 1), 14, 0x0905)]),
            _ => GlyphFont([simple, simple, CompositeGlyph([new CompositeComponent(1, 0, 0, 0x0080)])[..20]]),
        };
        var face = SfntReader.ReadFace(builder.Build(), 0);

        // Act / Assert: the defect is reported as malformed font data
        var exception = Assert.Throws<PdfFormatException>(() => GlyfTable.Read(face));
        Assert.NotNull(exception.Offset);
    }

    /// <summary>
    ///     Proves that a simple glyph using repeated flags, one-byte coordinates, and repeated coordinates is
    ///     accepted, and that cutting its last coordinate bytes is rejected.
    /// </summary>
    [Fact]
    public void GlyfTable_Read_SimpleGlyphWithRepeatedAndShortCoordinates_Accepted()
    {
        // Arrange: four points in one contour: two on-curve points with word coordinates (a repeated flag), one with
        // positive one-byte coordinates, and one repeating both coordinates: 10 + 2 + 2 + 4 flag bytes + 10 coordinate bytes
        var glyph = new byte[28];
        PatchUInt16(glyph, 0, 1);
        PatchUInt16(glyph, 10, 3);
        byte[] flags = [0x09, 0x01, 0x36, 0x30];
        flags.CopyTo(glyph, 14);
        var simple = FillerGlyph(12);

        // Act: read the table
        var table = GlyfTable.Read(SfntReader.ReadFace(GlyphFont([simple, glyph]).Build(), 0));
        var truncated = SfntReader.ReadFace(GlyphFont([simple, glyph[..26]]).Build(), 0);

        // Assert: the glyph is accepted whole, and the cut one is not
        Assert.Equal((12, 28), table.GetGlyphRange(1));
        Assert.Throws<PdfFormatException>(() => GlyfTable.Read(truncated));
    }

    /// <summary>
    ///     Copies a glyph and overwrites one big-endian 16-bit value.
    /// </summary>
    /// <param name="glyph">The glyph.</param>
    /// <param name="offset">The position of the value.</param>
    /// <param name="value">The new value.</param>
    /// <returns>The patched copy.</returns>
    private static byte[] PatchedCopy(byte[] glyph, int offset, int value)
    {
        var copy = (byte[])glyph.Clone();
        PatchUInt16(copy, offset, value);
        return copy;
    }

    /// <summary>
    ///     Proves that composite glyphs referring to each other, or to themselves, are rejected.
    /// </summary>
    [Fact]
    public void GlyfTable_Read_CompositeCycle_ThrowsPdfFormatException()
    {
        // Arrange: glyphs 1 and 2 refer to each other; glyph 1 of the second font refers to itself
        var mutual = GlyphFont([
            FillerGlyph(12),
            CompositeGlyph([new CompositeComponent(2, 0, 0)]),
            CompositeGlyph([new CompositeComponent(1, 0, 0)]),
        ]).Build();
        var self = GlyphFont([FillerGlyph(12), CompositeGlyph([new CompositeComponent(1, 0, 0)])]).Build();

        // Act / Assert: both are cycles
        Assert.Contains("cycle", Assert.Throws<PdfFormatException>(() => GlyfTable.Read(SfntReader.ReadFace(mutual, 0))).Message, StringComparison.Ordinal);
        Assert.Contains("cycle", Assert.Throws<PdfFormatException>(() => GlyfTable.Read(SfntReader.ReadFace(self, 0))).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that composite glyphs nested 16 deep are accepted and 17 deep are rejected.
    /// </summary>
    [Fact]
    public void GlyfTable_Read_CompositeTooDeep_ThrowsPdfFormatException()
    {
        // Arrange: chains in which each composite refers to the glyph before it, ending at a simple glyph 1
        static byte[] Chain(int depth) =>
            GlyphFont([
                FillerGlyph(12),
                FillerGlyph(12),
                .. Enumerable.Range(2, depth).Select(glyph => CompositeGlyph([new CompositeComponent(glyph - 1, 0, 0)])),
            ]).Build();

        // Act / Assert: depth 16 reads; depth 17 is too deep
        Assert.Equal(18, GlyfTable.Read(SfntReader.ReadFace(Chain(GlyfTable.MaxCompositeDepth), 0)).GlyphCount);
        var exception = Assert.Throws<PdfFormatException>(() => GlyfTable.Read(SfntReader.ReadFace(Chain(GlyfTable.MaxCompositeDepth + 1), 0)));
        Assert.Contains("nested too deeply", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the glyph table of a face without TrueType outlines is rejected.
    /// </summary>
    [Fact]
    public void GlyfTable_Read_CffFace_ThrowsArgumentException()
    {
        // Act / Assert: a CFF face, and null
        Assert.Throws<ArgumentException>(() => GlyfTable.Read(SfntReader.ReadFace(CffFont().Build(), 0)));
        Assert.Throws<ArgumentNullException>(() => GlyfTable.Read(null!));
    }

    /// <summary>
    ///     Proves that tables are written with a sorted directory, the binary search fields, 4-byte alignment, valid
    ///     checksums, and a balanced checksum adjustment, without changing the input.
    /// </summary>
    [Fact]
    public void SfntWriter_Write_Tables_ValidDirectoryAndChecksums()
    {
        // Arrange: three tables in unsorted order, one of odd length
        var head = Head(1000, 0);
        var copy = (byte[])head.Clone();
        PatchUInt32(head, 8, 0x12345678);

        // Act: write them
        var output = SfntWriter.Write([("zzzz", [1, 2, 3]), ("head", head), ("abcd", [9, 8, 7, 6, 5])]);

        // Assert: TrueType version, sorted tags, search fields for 3 tables, alignment, and checksums
        var reader = SfntTestReader.Parse(output);
        Assert.Equal(0x00010000u, reader.SfntVersion);
        Assert.Equal(["abcd", "head", "zzzz"], reader.DirectoryTags);
        Assert.Equal((32, 1, 16), (reader.SearchRange, reader.EntrySelector, reader.RangeShift));
        Assert.True(reader.TablesAlignedAndInRange());
        Assert.True(reader.TableChecksumsValid());
        Assert.True(reader.FileChecksumValid());
        Assert.Equal([1, 2, 3], reader.GetTable("zzzz"));
        Assert.Equal(0x12345678u, System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(head.AsSpan(8)));
        Assert.Equal(copy[12..], head[12..]);
    }

    /// <summary>
    ///     Proves that a program with a CFF table gets the OTTO version.
    /// </summary>
    [Fact]
    public void SfntWriter_Write_CffTable_UsesOttoVersion()
    {
        // Act: write a CFF table and a header
        var reader = SfntTestReader.Parse(SfntWriter.Write([("CFF ", [1, 0, 4, 4]), ("head", Head(1000, 0))]));

        // Assert: OTTO
        Assert.Equal(0x4F54544Fu, reader.SfntVersion);
        Assert.True(reader.FileChecksumValid());
    }

    /// <summary>
    ///     Proves that invalid tables are rejected.
    /// </summary>
    [Fact]
    public void SfntWriter_Write_InvalidTables_Throw()
    {
        // Act / Assert: no tables, a three-character tag, a non-ASCII tag, a repeated tag, a short head, and nulls
        Assert.Throws<ArgumentException>(() => SfntWriter.Write([]));
        Assert.Throws<ArgumentException>(() => SfntWriter.Write([("abc", [1])]));
        Assert.Throws<ArgumentException>(() => SfntWriter.Write([("ab\u00E9d", [1])]));
        Assert.Throws<ArgumentException>(() => SfntWriter.Write([("abcd", [1]), ("abcd", [2])]));
        Assert.Throws<ArgumentException>(() => SfntWriter.Write([("head", new byte[8])]));
        Assert.Throws<ArgumentNullException>(() => SfntWriter.Write([("abcd", null!)]));
        Assert.Throws<ArgumentNullException>(() => SfntWriter.Write(null!));
    }

    /// <summary>
    ///     Proves that the checksum pads trailing bytes with zeros.
    /// </summary>
    [Fact]
    public void SfntWriter_Checksum_TrailingBytes_PaddedWithZeros()
    {
        // Act / Assert: 0x00010002 + 0x03000000, and the empty sum
        Assert.Equal(0x03010002u, SfntWriter.Checksum([0, 1, 0, 2, 3]));
        Assert.Equal(0u, SfntWriter.Checksum([]));
    }

    /// <summary>
    ///     Reads a font and subsets it.
    /// </summary>
    /// <param name="data">The font data.</param>
    /// <param name="glyphIds">The used glyph IDs.</param>
    /// <returns>The subset font program.</returns>
    private static byte[] Subset(byte[] data, params int[] glyphIds)
    {
        var face = SfntReader.ReadFace(data, 0);
        return TrueTypeSubsetter.Subset(face, GlyfTable.Read(face), glyphIds);
    }
}
