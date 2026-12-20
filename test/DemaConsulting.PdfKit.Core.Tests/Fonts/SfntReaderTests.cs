using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Fonts;
using static DemaConsulting.PdfKit.Core.Tests.TestSupport.SyntheticFontBuilder;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the SfntReader unit (<see cref="SfntReader"/>, <see cref="SfntFace"/>, and
///     <see cref="SfntKernTable"/>).
/// </summary>
/// <remarks>
///     The inputs are synthetic fonts from <see cref="SyntheticFontBuilder"/>, so every value the reader reports can be
///     checked against the table it was built from, and every malformed or unsupported variant can be produced
///     without a third-party font. The unit has no dependencies beyond the exception types, so nothing is mocked.
/// </remarks>
public class SfntReaderTests
{
    /// <summary>
    ///     The table order of <see cref="SyntheticFontBuilder.Font"/>, used to find directory records to damage.
    /// </summary>
    private static readonly string[] FontTableOrder =
        ["head", "hhea", "maxp", "OS/2", "hmtx", "cmap", "cvt ", "fpgm", "prep", "loca", "glyf", "name", "post", "kern"];

    /// <summary>
    ///     Proves that a TrueType font's tables and values are read.
    /// </summary>
    [Fact]
    public void SfntReader_ReadFace_TrueTypeFont_ReadsTablesAndValues()
    {
        // Arrange: the synthetic TrueType font
        var data = Font().Build();

        // Act: read its only face
        var face = SfntReader.ReadFace(data, 0);

        // Assert: outline kind, header, metrics, advances, name, and table map
        Assert.False(face.IsCff);
        Assert.Same(data, face.Data);
        Assert.Equal(9, face.GlyphCount);
        Assert.Equal(1000, face.UnitsPerEm);
        Assert.Equal((0, -100, 900, 850), (face.XMin, face.YMin, face.XMax, face.YMax));
        Assert.Equal(0, face.IndexToLocFormat);
        Assert.Equal((800, -200, 0), (face.Ascender, face.Descender, face.LineGap));
        Assert.Equal(9, face.NumberOfHMetrics);
        Assert.Equal(FontAdvances, Enumerable.Range(0, 9).Select(face.GetAdvanceWidth));
        Assert.Equal("Synthetic-Regular", face.PostScriptName);
        Assert.Equal(FontTableOrder.Order(StringComparer.Ordinal), face.Tables.Keys.Order(StringComparer.Ordinal));
        Assert.Equal([0, 10, 0, 20], face.GetTableSpan("cvt ").ToArray());
        Assert.True(face.GetTableSpan("CFF ").IsEmpty);
        Assert.Throws<ArgumentOutOfRangeException>(() => face.GetAdvanceWidth(9));
        Assert.Throws<ArgumentOutOfRangeException>(() => face.GetAdvanceWidth(-1));
    }

    /// <summary>
    ///     Proves that an OpenType font with CFF outlines is read and reported as CFF.
    /// </summary>
    [Fact]
    public void SfntReader_ReadFace_CffFont_ReportsCffOutlines()
    {
        // Act: read the synthetic CFF font
        var face = SfntReader.ReadFace(CffFont().Build(), 0);

        // Assert: CFF outlines with the glyph count of the version 0.5 maxp table
        Assert.True(face.IsCff);
        Assert.Equal(3, face.GlyphCount);
        Assert.Equal("SyntheticCff-Regular", face.PostScriptName);
        Assert.Equal(620, face.GetAdvanceWidth(2));
    }

    /// <summary>
    ///     Proves that Apple's <c>true</c> sfnt version is accepted for TrueType outlines.
    /// </summary>
    [Fact]
    public void SfntReader_ReadFace_AppleTrueTypeVersion_Accepted()
    {
        // Act: read a font whose offset table starts with 'true'
        var face = SfntReader.ReadFace(Font().WithSfntVersion(SfntReader.AppleTrueTypeVersion).Build(), 0);

        // Assert: read as TrueType
        Assert.False(face.IsCff);
        Assert.Equal(9, face.GlyphCount);
    }

    /// <summary>
    ///     Proves that the face count is 1 for a single font and the stated count for a collection.
    /// </summary>
    [Fact]
    public void SfntReader_GetFaceCount_SingleAndCollection_ReportsFaces()
    {
        // Arrange: a single font and a three-face collection
        var single = Font().Build();
        var collection = Ttc([single, CffFont().Build(), single]);

        // Act / Assert: one face and three faces
        Assert.Equal(1, SfntReader.GetFaceCount(single));
        Assert.Equal(3, SfntReader.GetFaceCount(collection));
    }

    /// <summary>
    ///     Proves that each face of a collection is read from its own offset.
    /// </summary>
    [Fact]
    public void SfntReader_ReadFace_CollectionFace_ReadsSelectedFace()
    {
        // Arrange: a collection of a TrueType face and a CFF face
        var collection = Ttc([Font(postScriptName: "First-Face").Build(), CffFont().Build()]);

        // Act: read both faces
        var first = SfntReader.ReadFace(collection, 0);
        var second = SfntReader.ReadFace(collection, 1);

        // Assert: each face has its own name, outlines, and glyph count
        Assert.Equal(("First-Face", false, 9), (first.PostScriptName, first.IsCff, first.GlyphCount));
        Assert.Equal(("SyntheticCff-Regular", true, 3), (second.PostScriptName, second.IsCff, second.GlyphCount));
    }

    /// <summary>
    ///     Proves that a version 2 collection header is accepted.
    /// </summary>
    [Fact]
    public void SfntReader_ReadFace_CollectionVersion2_Accepted()
    {
        // Arrange: a collection whose header states version 2.0
        var collection = Ttc([Font().Build()]);
        PatchUInt16(collection, 4, 2);

        // Act: read the face
        var face = SfntReader.ReadFace(collection, 0);

        // Assert: the face is read
        Assert.Equal("Synthetic-Regular", face.PostScriptName);
    }

    /// <summary>
    ///     Proves that a face index outside the font or collection is rejected.
    /// </summary>
    [Fact]
    public void SfntReader_ReadFace_FaceIndexOutOfRange_ThrowsArgumentOutOfRangeException()
    {
        // Arrange: a single font and a two-face collection
        var single = Font().Build();
        var collection = Ttc([single, single]);

        // Act / Assert: index 1 of a single font, index 2 of the collection, and a negative index
        Assert.Throws<ArgumentOutOfRangeException>(() => SfntReader.ReadFace(single, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => SfntReader.ReadFace(collection, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => SfntReader.ReadFace(single, -1));
    }

    /// <summary>
    ///     Proves that glyphs after the full horizontal metrics take the last full advance.
    /// </summary>
    [Fact]
    public void SfntReader_ReadFace_ShortHorizontalMetrics_RepeatsLastAdvance()
    {
        // Arrange: nine glyphs with three full metrics and six bearing-only entries
        var data = Font()
            .AddTable("hhea", Hhea(800, -200, 0, 3))
            .AddTable("hmtx", Hmtx([500, 600, 620], tailBearingCount: 6))
            .Build();

        // Act: read the face
        var face = SfntReader.ReadFace(data, 0);

        // Assert: glyphs 3 to 8 repeat the advance of glyph 2
        Assert.Equal(3, face.NumberOfHMetrics);
        Assert.Equal([500, 600, 620, 620, 620, 620, 620, 620, 620], Enumerable.Range(0, 9).Select(face.GetAdvanceWidth));
    }

    /// <summary>
    ///     Proves that an OS/2 version 4 table's embedding permissions, style, and metrics are read.
    /// </summary>
    [Fact]
    public void SfntReader_ReadFace_Os2Version4_ReadsPermissionsAndMetrics()
    {
        // Arrange: an OS/2 table with distinct values
        var data = Font()
            .AddTable("OS/2", Os2(700, 0x0081, 0x0108, 4, 780, -220, 90, 480, 690, 0x0105))
            .Build();

        // Act: read the face
        var os2 = SfntReader.ReadFace(data, 0).Os2;

        // Assert: every value as written
        Assert.Equal(new SfntOs2(4, 0x0108, 700, 0x0081, 0x0105, 780, -220, 90, 480, 690), os2);
    }

    /// <summary>
    ///     Proves that an OS/2 version 0 table has no heights and a face without OS/2 has no OS/2 values.
    /// </summary>
    [Fact]
    public void SfntReader_ReadFace_Os2Version0_LeavesHeightsAbsent()
    {
        // Act: read a face with a version 0 table and a face without the table
        var version0 = SfntReader.ReadFace(Font().AddTable("OS/2", Os2(version: 0)).Build(), 0).Os2;
        var absent = SfntReader.ReadFace(Font().RemoveTable("OS/2").Build(), 0).Os2;

        // Assert: typographic metrics but no heights; no values at all without the table
        Assert.NotNull(version0);
        Assert.Equal((750, -250, 100), (version0.TypoAscender, version0.TypoDescender, version0.TypoLineGap));
        Assert.Null(version0.XHeight);
        Assert.Null(version0.CapHeight);
        Assert.Null(absent);
    }

    /// <summary>
    ///     Proves that the post table's italic angle, fixed pitch flag, and underline values are read.
    /// </summary>
    [Fact]
    public void SfntReader_ReadFace_PostTable_ReadsItalicAngleAndUnderline()
    {
        // Act: read a monospaced italic face, and a face without a post table
        var italic = SfntReader.ReadFace(Font().AddTable("post", Post(1, -12.5, -150, 60)).Build(), 0);
        var absent = SfntReader.ReadFace(Font().RemoveTable("post").Build(), 0);

        // Assert: the values as written, and zeros without the table
        Assert.Equal((-12.5, true, -150, 60), (italic.ItalicAngle, italic.IsFixedPitch, italic.UnderlinePosition, italic.UnderlineThickness));
        Assert.Equal((0.0, false, 0, 0), (absent.ItalicAngle, absent.IsFixedPitch, absent.UnderlinePosition, absent.UnderlineThickness));
    }

    /// <summary>
    ///     Proves that the PostScript name is reduced to PDF-safe characters and truncated to 120 characters.
    /// </summary>
    [Fact]
    public void SfntReader_ReadFace_PostScriptName_Sanitized()
    {
        // Act: read names with spaces, delimiters, and non-ASCII characters, and a very long name
        var unsafeName = SfntReader.ReadFace(Font(postScriptName: "My Font(Bold)/[Sans]%{Mono}<Wide>\u00E9").Build(), 0);
        var longName = SfntReader.ReadFace(Font(postScriptName: new string('N', 200)).Build(), 0);

        // Assert: only printable ASCII without delimiters remains, at most 120 characters
        Assert.Equal("MyFontBoldSansMonoWide", unsafeName.PostScriptName);
        Assert.Equal(new string('N', SfntReader.MaxNameLength), longName.PostScriptName);
    }

    /// <summary>
    ///     Proves that a face without a usable PostScript name falls back to its full name and then to a fixed name.
    /// </summary>
    /// <param name="scenario">The name table variant.</param>
    /// <param name="expected">The expected name.</param>
    [Theory]
    [InlineData("FullNameOnly", "SyntheticFull")]
    [InlineData("UnsafePostScriptName", "SyntheticFull")]
    [InlineData("MacintoshOnly", "MacName")]
    [InlineData("NoNameTable", "EmbeddedFont")]
    [InlineData("TruncatedNameTable", "EmbeddedFont")]
    public void SfntReader_ReadFace_NoPostScriptName_FallsBack(string scenario, string expected)
    {
        // Arrange: a font with the name table variant
        var builder = Font();
        _ = scenario switch
        {
            "FullNameOnly" => builder.AddTable("name", Name([new NameRecord(3, 1, 0x409, 4, "Synthetic Full")])),
            "UnsafePostScriptName" => builder.AddTable("name", Name([
                new NameRecord(3, 1, 0x409, 6, "\u00E9\u00E8 /()"),
                new NameRecord(3, 1, 0x409, 4, "Synthetic Full"),
            ])),
            "MacintoshOnly" => builder.AddTable("name", Name([new NameRecord(1, 0, 0, 6, "Mac\u00A9Name")])),
            "NoNameTable" => builder.RemoveTable("name"),
            _ => builder.AddTable("name", [0, 0, 0]),
        };

        // Act: read the face
        var face = SfntReader.ReadFace(builder.Build(), 0);

        // Assert: the fallback name
        Assert.Equal(expected, face.PostScriptName);
    }

    /// <summary>
    ///     Proves that the Windows English record is preferred over other records of the same name ID.
    /// </summary>
    [Fact]
    public void SfntReader_ReadFace_SeveralNameRecords_PrefersWindowsEnglish()
    {
        // Arrange: Macintosh, Unicode, Windows German, and Windows English records, and one outside the table
        var name = Name([
            new NameRecord(1, 0, 0, 6, "MacName"),
            new NameRecord(0, 3, 0, 6, "UnicodeName"),
            new NameRecord(3, 1, 0x407, 6, "GermanName"),
            new NameRecord(3, 1, 0x409, 6, "EnglishName"),
            new NameRecord(3, 1, 0x409, 6, "Broken"),
        ]);
        PatchUInt16(name, 6 + 4 * 12 + 10, 60000);

        // Act: read the face
        var face = SfntReader.ReadFace(Font().AddTable("name", name).Build(), 0);

        // Assert: the Windows English name wins and the broken record is skipped
        Assert.Equal("EnglishName", face.PostScriptName);
    }

    /// <summary>
    ///     Proves that malformed font data is rejected with a format exception stating the offset of the defect.
    /// </summary>
    /// <param name="scenario">The defect to build.</param>
    [Theory]
    [InlineData("TooShort")]
    [InlineData("UnknownSignature")]
    [InlineData("EmptyDirectory")]
    [InlineData("TruncatedDirectory")]
    [InlineData("TableOutsideData")]
    [InlineData("OverlappingTables")]
    [InlineData("DuplicateTable")]
    [InlineData("MissingHhea")]
    [InlineData("MissingCmap")]
    [InlineData("GlyfWithoutLoca")]
    [InlineData("TruncatedHead")]
    [InlineData("BadMagicNumber")]
    [InlineData("UnitsPerEmTooSmall")]
    [InlineData("UnitsPerEmTooLarge")]
    [InlineData("BadIndexToLocFormat")]
    [InlineData("NoGlyphs")]
    [InlineData("NoHorizontalMetrics")]
    [InlineData("TooManyHorizontalMetrics")]
    [InlineData("TruncatedHmtx")]
    [InlineData("TruncatedOs2")]
    [InlineData("TruncatedPost")]
    [InlineData("BadCffHeader")]
    [InlineData("TruncatedCffIndex")]
    [InlineData("BadCffOffsets")]
    [InlineData("ReservedCffDictByte")]
    [InlineData("CffCharStringsTruncated")]
    [InlineData("CffCharStringsMissing")]
    [InlineData("CffCharStringsEmpty")]
    [InlineData("CollectionVersion3")]
    [InlineData("CollectionWithoutFaces")]
    [InlineData("CollectionFaceOutsideData")]
    public void SfntReader_ReadFace_MalformedData_ThrowsPdfFormatException(string scenario)
    {
        // Arrange: the damaged font
        var data = BuildMalformed(scenario);

        // Act: read face 0
        var exception = Assert.Throws<PdfFormatException>(() => SfntReader.ReadFace(data, 0));

        // Assert: the message names font data and the offset locates the defect inside the data
        Assert.Contains("font data", exception.Message, StringComparison.Ordinal);
        Assert.NotNull(exception.Offset);
        Assert.InRange(exception.Offset.Value, 0, data.Length);
    }

    /// <summary>
    ///     Proves that the face count of data that is not a font or collection is rejected.
    /// </summary>
    [Fact]
    public void SfntReader_GetFaceCount_MalformedData_ThrowsPdfFormatException()
    {
        // Act / Assert: short data, an unknown signature, and a collection without faces
        Assert.Throws<PdfFormatException>(() => SfntReader.GetFaceCount(new byte[4]));
        Assert.Throws<PdfFormatException>(() => SfntReader.GetFaceCount(BuildMalformed("UnknownSignature")));
        Assert.Throws<PdfFormatException>(() => SfntReader.GetFaceCount(BuildMalformed("CollectionWithoutFaces")));
    }

    /// <summary>
    ///     Proves that well-formed fonts PdfKit cannot embed are rejected as unsupported.
    /// </summary>
    /// <param name="scenario">The unsupported font kind.</param>
    [Theory]
    [InlineData("Cff2Outlines")]
    [InlineData("Cff2DataInCffTable")]
    [InlineData("CidKeyedCff")]
    [InlineData("BitmapOnly")]
    [InlineData("Woff")]
    [InlineData("Woff2")]
    [InlineData("Type1")]
    public void SfntReader_ReadFace_UnsupportedFormat_ThrowsPdfUnsupportedFeatureException(string scenario)
    {
        // Arrange: the unsupported font
        var data = scenario switch
        {
            "Cff2Outlines" => Font().RemoveTable("glyf").RemoveTable("loca").AddTable("CFF2", [2, 0, 5, 0, 0]).Build(),
            "Cff2DataInCffTable" => CffFont().AddTable("CFF ", Cff(3, majorVersion: 2)).Build(),
            "CidKeyedCff" => CffFont(includeRos: true).Build(),
            "BitmapOnly" => Font().RemoveTable("glyf").RemoveTable("loca").AddTable("CBDT", [0, 3, 0, 0]).Build(),
            "Woff" => Font().WithSfntVersion(0x774F4646).Build(),
            "Woff2" => Font().WithSfntVersion(0x774F4632).Build(),
            _ => Font().WithSfntVersion(0x74797031).Build(),
        };

        // Act / Assert: the feature is reported as unsupported, not as damage
        Assert.Throws<PdfUnsupportedFeatureException>(() => SfntReader.ReadFace(data, 0));
    }

    /// <summary>
    ///     Proves that null data is rejected.
    /// </summary>
    [Fact]
    public void SfntReader_ReadFace_NullData_ThrowsArgumentNullException()
    {
        // Act / Assert: null data
        Assert.Throws<ArgumentNullException>(() => SfntReader.ReadFace(null!, 0));
    }

    /// <summary>
    ///     Proves that the pairs of a horizontal format 0 kern subtable are reported.
    /// </summary>
    [Fact]
    public void SfntKernTable_Read_Format0Pairs_ReportsAdjustments()
    {
        // Act: read the synthetic font's kerning
        var kerning = SfntReader.ReadFace(Font().Build(), 0).Kerning;

        // Assert: the two pairs, no kerning elsewhere, and none for IDs outside 16 bits
        Assert.Equal(2, kerning.PairCount);
        Assert.Equal(KernAV, kerning.GetKerning(AGlyph, VGlyph));
        Assert.Equal(KernVA, kerning.GetKerning(VGlyph, AGlyph));
        Assert.Equal(0, kerning.GetKerning(AGlyph, BGlyph));
        Assert.Equal(0, kerning.GetKerning(-1, VGlyph));
        Assert.Equal(0, kerning.GetKerning(AGlyph, 70000));
        Assert.Same(SfntKernTable.Empty, SfntReader.ReadFace(Font(includeKern: false).Build(), 0).Kerning);
    }

    /// <summary>
    ///     Proves that unsorted pairs are sorted and the first of duplicate pairs wins.
    /// </summary>
    [Fact]
    public void SfntKernTable_Read_UnsortedAndDuplicatePairs_SortedFirstWins()
    {
        // Act: read pairs in descending order with a duplicate
        var kerning = SfntKernTable.Read(KernFormat0([(5, 6, -30), (1, 2, -10), (5, 6, -99), (3, 4, -20)]));

        // Assert: three distinct pairs, the duplicate keeps its first value
        Assert.Equal(3, kerning.PairCount);
        Assert.Equal((-10, -20, -30), (kerning.GetKerning(1, 2), kerning.GetKerning(3, 4), kerning.GetKerning(5, 6)));
    }

    /// <summary>
    ///     Proves that subtables and table versions other than horizontal format 0 pair adjustments are ignored.
    /// </summary>
    /// <param name="coverage">The coverage field of the only subtable.</param>
    [Theory]
    [InlineData(0x0000)]
    [InlineData(0x0003)]
    [InlineData(0x0005)]
    [InlineData(0x0201)]
    public void SfntKernTable_Read_UnsupportedSubtables_ReportsNoKerning(int coverage)
    {
        // Act: read a vertical, minimum, cross-stream, or format 2 subtable
        var kerning = SfntKernTable.Read(KernFormat0([(1, 2, -10)], coverage));

        // Assert: no kerning
        Assert.Equal(0, kerning.PairCount);
    }

    /// <summary>
    ///     Proves that Apple's version 1 table and damaged tables yield no kerning instead of an error.
    /// </summary>
    [Fact]
    public void SfntKernTable_Read_AppleOrDamagedTable_ReportsNoKerning()
    {
        // Arrange: an Apple version 1 header, a table cut inside the format 0 header, and an empty table
        byte[] apple = [0, 1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 20, 0, 0];
        var truncated = KernFormat0([(1, 2, -10)])[..12];

        // Act / Assert: each yields the empty table
        Assert.Same(SfntKernTable.Empty, SfntKernTable.Read(apple));
        Assert.Same(SfntKernTable.Empty, SfntKernTable.Read(truncated));
        Assert.Same(SfntKernTable.Empty, SfntKernTable.Read([]));
    }

    /// <summary>
    ///     Proves that a stated pair count beyond the table is bounded by the bytes present.
    /// </summary>
    [Fact]
    public void SfntKernTable_Read_PairCountBeyondTable_BoundedByTableLength()
    {
        // Arrange: two pairs, but a stated count of 60000
        var table = KernFormat0([(1, 2, -10), (3, 4, -20)]);
        PatchUInt16(table, 10, 60000);

        // Act: read the table
        var kerning = SfntKernTable.Read(table);

        // Assert: only the two pairs present are read
        Assert.Equal(2, kerning.PairCount);
        Assert.Equal(-20, kerning.GetKerning(3, 4));
    }

    /// <summary>
    ///     Proves that a later horizontal subtable is used when the first subtable is not usable.
    /// </summary>
    [Fact]
    public void SfntKernTable_Read_FirstSubtableVertical_UsesSecondSubtable()
    {
        // Arrange: a vertical subtable followed by a horizontal one
        var vertical = KernFormat0([(1, 2, -10)], 0x0000)[4..];
        var horizontal = KernFormat0([(1, 2, -40)])[4..];
        byte[] table = [0, 0, 0, 2, .. vertical, .. horizontal];

        // Act: read the table
        var kerning = SfntKernTable.Read(table);

        // Assert: the horizontal pair
        Assert.Equal(-40, kerning.GetKerning(1, 2));
    }

    /// <summary>
    ///     Proves that the pairs of a subtable that another one follows are bounded by its declared length, so the
    ///     bytes of the next subtable are never read as kerning pairs.
    /// </summary>
    [Fact]
    public void SfntKernTable_Read_StatedCountBeyondSubtableLength_BoundedBySubtable()
    {
        // Arrange: a first subtable that holds one pair but states three, followed by a second subtable
        var first = KernFormat0([(1, 2, -10)])[4..];
        PatchUInt16(first, 6, 3);
        var second = KernFormat0([(7, 8, -50), (9, 10, -60)])[4..];
        byte[] table = [0, 0, 0, 2, .. first, .. second];

        // Act: read the table
        var kerning = SfntKernTable.Read(table);

        // Assert: only the first subtable's own pair
        Assert.Equal(1, kerning.PairCount);
        Assert.Equal(-10, kerning.GetKerning(1, 2));
        Assert.Equal(0, kerning.GetKerning(7, 8));
        Assert.Equal(0, kerning.GetKerning(9, 10));
    }

    /// <summary>
    ///     Builds a malformed font for <see cref="SfntReader_ReadFace_MalformedData_ThrowsPdfFormatException"/>.
    /// </summary>
    /// <param name="scenario">The defect.</param>
    /// <returns>The damaged font data.</returns>
    private static byte[] BuildMalformed(string scenario)
    {
        var data = Font().Build();
        switch (scenario)
        {
            case "TooShort":
                return data[..8];
            case "UnknownSignature":
                return Font().WithSfntVersion(0x12345678).Build();
            case "EmptyDirectory":
                PatchUInt16(data, 4, 0);
                return data;
            case "TruncatedDirectory":
                return data[..40];
            case "TableOutsideData":
                PatchUInt32(data, Record("glyf") + 12, 0x7FFFFFFF);
                return data;
            case "OverlappingTables":
                PatchUInt32(data, Record("hhea") + 8, ReadUInt32(data, Record("head") + 8) + 4);
                return data;
            case "DuplicateTable":
                "head"u8.CopyTo(data.AsSpan(Record("cvt ")));
                return data;
            case "MissingHhea":
                return Font().RemoveTable("hhea").Build();
            case "MissingCmap":
                return Font().RemoveTable("cmap").Build();
            case "GlyfWithoutLoca":
                return Font().RemoveTable("loca").Build();
            case "TruncatedHead":
                return Font().AddTable("head", Head(1000, 0)[..40]).Build();
            case "BadMagicNumber":
                PatchUInt32(data, (int)ReadUInt32(data, Record("head") + 8) + 12, 0x12345678);
                return data;
            case "UnitsPerEmTooSmall":
                return Font().AddTable("head", Head(8, 0)).Build();
            case "UnitsPerEmTooLarge":
                return Font().AddTable("head", Head(20000, 0)).Build();
            case "BadIndexToLocFormat":
                return Font().AddTable("head", Head(1000, 2)).Build();
            case "NoGlyphs":
                return Font().AddTable("maxp", Maxp(0)).Build();
            case "NoHorizontalMetrics":
                return Font().AddTable("hhea", Hhea(800, -200, 0, 0)).Build();
            case "TooManyHorizontalMetrics":
                return Font().AddTable("hhea", Hhea(800, -200, 0, 10)).Build();
            case "TruncatedHmtx":
                return Font().AddTable("hmtx", Hmtx([500, 600])).Build();
            case "TruncatedOs2":
                return Font().AddTable("OS/2", Os2()[..40]).Build();
            case "TruncatedPost":
                return Font().AddTable("post", Post(0)[..20]).Build();
            case "BadCffHeader":
                return CffFont().AddTable("CFF ", [1, 0, 2, 4]).Build();
            case "TruncatedCffIndex":
                return CffFont().AddTable("CFF ", [1, 0, 4, 4, 0, 5, 1]).Build();
            case "BadCffOffsets":
                return CffFont().AddTable("CFF ", [1, 0, 4, 4, 0, 1, 1, 1, 200, 0x41]).Build();
            case "ReservedCffDictByte":
                return CffFont().AddTable("CFF ", [1, 0, 4, 4, 0, 0, 0, 1, 1, 1, 2, 255]).Build();
            case "CffCharStringsTruncated":
                return CffFont().AddTable("CFF ", Cff(3)[..^1]).Build();
            case "CffCharStringsEmpty":
                return CffFont().AddTable("CFF ", Cff(0)).Build();
            case "CffCharStringsMissing":
                {
                    // The Top DICT's CharStrings operator (17) is the byte after its 5-byte offset operand, at 28
                    var cff = Cff(3);
                    cff[28] = 0;
                    return CffFont().AddTable("CFF ", cff).Build();
                }
            case "CollectionVersion3":
                var version3 = Ttc([data]);
                PatchUInt16(version3, 4, 3);
                return version3;
            case "CollectionWithoutFaces":
                var empty = Ttc([data]);
                PatchUInt32(empty, 8, 0);
                return empty;
            default:
                var outside = Ttc([data]);
                PatchUInt32(outside, 12, (uint)outside.Length);
                return outside;
        }
    }

    /// <summary>
    ///     Gets the position of a table's directory record in <see cref="SyntheticFontBuilder.Font"/>.
    /// </summary>
    /// <param name="tag">The table tag.</param>
    /// <returns>The byte position of the record.</returns>
    private static int Record(string tag) => 12 + 16 * Array.IndexOf(FontTableOrder, tag);

    /// <summary>
    ///     Proves that the lenient directory read of an embedded subset font keeps the tables that are present,
    ///     requires none of the tables a face needs, and reads the glyph count when <c>maxp</c> is present.
    /// </summary>
    [Fact]
    public void SfntReader_TryReadTableDirectory_SubsetWithoutTables_ReadsPresentTables()
    {
        // Arrange: a subset with only cmap, loca, and glyf, and the same with maxp; neither has name, OS/2, or post
        var withoutMaxp = new SyntheticFontBuilder()
            .AddTable("cmap", CmapFormat4(3, 0, [(0xF041, 1)]))
            .AddTable("loca", [0, 0, 0, 0])
            .AddTable("glyf", [])
            .Build();
        var withMaxp = new SyntheticFontBuilder().AddTable("maxp", Maxp(7)).AddTable("cmap", CmapFormat4(3, 1, [])).Build();

        // Act: read both directories leniently
        var subset = SfntReader.TryReadTableDirectory(withoutMaxp);
        var counted = SfntReader.TryReadTableDirectory(withMaxp);

        // Assert: the present tables at their positions, and the glyph count only with maxp
        Assert.NotNull(subset);
        Assert.Equal(["cmap", "glyf", "loca"], subset.Tables.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(ReadUInt32(withoutMaxp, 12 + 8), (uint)subset.Tables["cmap"].Offset);
        Assert.Null(subset.GlyphCount);
        Assert.Same(withoutMaxp, subset.Data);
        Assert.Equal(7, counted!.GlyphCount);
        Assert.Throws<PdfFormatException>(() => SfntReader.ReadFace(withoutMaxp, 0));
    }

    /// <summary>
    ///     Proves that the lenient directory read cuts tables at the end of the data, drops tables starting outside
    ///     it, keeps the first of a repeated tag, keeps the records a truncated directory still holds, and reads the
    ///     first face of a collection.
    /// </summary>
    [Fact]
    public void SfntReader_TryReadTableDirectory_DamagedDirectory_KeepsUsableTables()
    {
        // Arrange: the synthetic font with its last table running past the end, one table moved outside the data,
        // and a duplicated tag; and the intact font claiming more records than its data holds
        var data = Font().Build();
        var cutLength = data.Length - (int)ReadUInt32(data, Record("kern") + 8);
        PatchUInt32(data, Record("kern") + 12, 100_000);
        PatchUInt32(data, Record("name") + 8, (uint)data.Length + 10);
        "cmap"u8.CopyTo(data.AsSpan(Record("post")));
        var truncated = Font().Build();
        PatchUInt16(truncated, 4, 0xFFFF);

        // Act: read the damaged font, its truncated directory, and a collection of the intact font
        var damaged = SfntReader.TryReadTableDirectory(data);
        var partial = SfntReader.TryReadTableDirectory(truncated);
        var collection = SfntReader.TryReadTableDirectory(Ttc([Font().Build()]));

        // Assert: the cut table ends at the data's end, the outside table is gone, the first cmap record wins
        Assert.NotNull(damaged);
        Assert.Equal(cutLength, damaged.Tables["kern"].Length);
        Assert.False(damaged.Tables.ContainsKey("name"));
        Assert.Equal(ReadUInt32(data, Record("cmap") + 8), (uint)damaged.Tables["cmap"].Offset);
        Assert.All(FontTableOrder, tag => Assert.Equal(ReadUInt32(truncated, Record(tag) + 8), (uint)partial!.Tables[tag].Offset));
        Assert.Equal(SyntheticFontBuilder.FontAdvances.Count, collection!.GlyphCount);
    }

    /// <summary>
    ///     Proves that data that is not a TrueType or OpenType font or collection has no directory, without throwing.
    /// </summary>
    /// <param name="kind">The kind of data.</param>
    [Theory]
    [InlineData("Short")]
    [InlineData("Type1")]
    [InlineData("Woff")]
    [InlineData("CollectionWithoutFaces")]
    [InlineData("CollectionFaceOutside")]
    public void SfntReader_TryReadTableDirectory_NotAnSfntFont_ReturnsNull(string kind)
    {
        // Arrange: data of the kind
        var data = kind switch
        {
            "Short" => new byte[] { 0, 1, 0, 0 },
            "Type1" => "%!PS-AdobeFont-1.0: Test"u8.ToArray(),
            "Woff" => new SyntheticFontBuilder().WithSfntVersion(0x774F4646).AddTable("cmap", [0, 0]).Build(),
            "CollectionWithoutFaces" => PatchedCollection(8, 0),
            _ => PatchedCollection(12, 100_000),
        };

        // Act / Assert: no directory
        Assert.Null(SfntReader.TryReadTableDirectory(data));
        Assert.Throws<ArgumentNullException>(() => SfntReader.TryReadTableDirectory(null!));
    }

    /// <summary>
    ///     Proves that the 258 standard Macintosh glyph names are all present and distinct, in the order of the Apple
    ///     TrueType Reference Manual, and that indices beyond them have no standard name.
    /// </summary>
    [Fact]
    public void SfntReader_PostNames_MacintoshNames_Complete()
    {
        // Arrange / Act: every standard name
        var names = Enumerable.Range(0, SfntPostNames.MacintoshGlyphCount).Select(SfntPostNames.GetMacintoshName).ToList();

        // Assert: 258 distinct names, with the anchors of the standard order
        Assert.All(names, name => Assert.False(string.IsNullOrEmpty(name)));
        Assert.Equal(SfntPostNames.MacintoshGlyphCount, names.Distinct().Count());
        Assert.Equal(
            (".notdef", "space", "two", "A", "a", "Adieresis", "ydieresis", "fi", "dotlessi", "dcroat"),
            (names[0], names[3], names[21], names[36], names[68], names[98], names[186], names[192], names[215], names[257]));
        Assert.Null(SfntPostNames.GetMacintoshName(258));
        Assert.Null(SfntPostNames.GetMacintoshName(-1));
    }

    /// <summary>
    ///     Proves that a version 1.0 table names glyphs by their IDs in the standard order, and none beyond it.
    /// </summary>
    [Fact]
    public void SfntReader_PostNames_Format1_StandardNamesByGlyphId()
    {
        // Arrange: a font with a version 1.0 post table
        var font = Font().AddTable("post", PostFormat1()).Build();
        var directory = SfntReader.TryReadTableDirectory(font)!;

        // Act
        var names = SfntPostNames.Read(font, directory.Tables["post"]);

        // Assert
        Assert.NotNull(names);
        Assert.Equal(("space", "two", "dcroat"), (names.GetName(3), names.GetName(21), names.GetName(257)));
        Assert.Null(names.GetName(258));
        Assert.Null(names.GetName(-1));
    }

    /// <summary>
    ///     Proves that a version 2.0 table names glyphs through standard indices and through names stored in the table,
    ///     and that an index with no stored name, an empty stored name, and a glyph beyond the table have none.
    /// </summary>
    [Fact]
    public void SfntReader_PostNames_Format2_StandardAndStoredNames()
    {
        // Arrange: glyph 0 .notdef, glyph 1 "two" (index 21), glyph 2 the first stored name, glyph 3 an index with no
        // stored name, glyph 4 an empty stored name, glyph 5 the second stored name
        var font = Font().AddTable("post", PostFormat2([0, 21, 258, 300, 259, 260], "custom", string.Empty, "uni263A")).Build();
        var directory = SfntReader.TryReadTableDirectory(font)!;

        // Act
        var names = SfntPostNames.Read(font, directory.Tables["post"]);

        // Assert
        Assert.NotNull(names);
        Assert.Equal((".notdef", "two", "custom"), (names.GetName(0), names.GetName(1), names.GetName(2)));
        Assert.Null(names.GetName(3));
        Assert.Null(names.GetName(4));
        Assert.Equal("uni263A", names.GetName(5));
        Assert.Null(names.GetName(6));
    }

    /// <summary>
    ///     Proves that tables without usable names give no names: version 3.0, a table shorter than its header, a
    ///     version 2.0 table too short for its glyph count, and a stored name cut off by the end of the table, which
    ///     keeps the names before it.
    /// </summary>
    [Fact]
    public void SfntReader_PostNames_UnusableTables_NoNames()
    {
        // Arrange: a version 3.0 table, a short table, a table whose glyph count exceeds its data, and a cut-off name
        var version3 = Font().Build();
        var short32 = new byte[20];
        var tooShort = PostFormat2([0, 1, 2]);
        var cutOff = PostFormat2([258, 259], "ab", "cdef");
        var cutOffFont = Font().AddTable("post", cutOff[..^2]).Build();
        var tooShortFont = Font().AddTable("post", tooShort[..^2]).Build();

        // Act
        var directory3 = SfntReader.TryReadTableDirectory(version3)!;
        var tooShortNames = SfntPostNames.Read(tooShortFont, SfntReader.TryReadTableDirectory(tooShortFont)!.Tables["post"]);
        var cutOffNames = SfntPostNames.Read(cutOffFont, SfntReader.TryReadTableDirectory(cutOffFont)!.Tables["post"]);

        // Assert
        Assert.Null(SfntPostNames.Read(version3, directory3.Tables["post"]));
        Assert.Null(SfntPostNames.Read(short32, new SfntTable(0, short32.Length)));
        Assert.Null(tooShortNames);
        Assert.NotNull(cutOffNames);
        Assert.Equal("ab", cutOffNames.GetName(0));
        Assert.Null(cutOffNames.GetName(1));
        Assert.Throws<ArgumentNullException>(() => SfntPostNames.Read(null!, new SfntTable(0, 0)));
    }

    /// <summary>
    ///     Builds a collection of the synthetic font with one 32-bit header value replaced.
    /// </summary>
    /// <param name="offset">The position of the value.</param>
    /// <param name="value">The new value.</param>
    /// <returns>The collection bytes.</returns>
    private static byte[] PatchedCollection(int offset, uint value)
    {
        var collection = Ttc([Font().Build()]);
        PatchUInt32(collection, offset, value);
        return collection;
    }

    /// <summary>
    ///     Reads a big-endian 32-bit value from test data.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <param name="offset">The position.</param>
    /// <returns>The value.</returns>
    private static uint ReadUInt32(byte[] data, int offset) =>
        System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset));
}
