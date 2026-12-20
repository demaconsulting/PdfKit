### SfntReader

#### Verification Approach

The `SfntReader` unit (`SfntReader`, `SfntFace`, `SfntKernTable`, `SfntGposKerning`, and `SfntPostNames`) is verified
with unit tests in `Fonts/SfntReaderTests.cs` and `Fonts/SfntGposKerningTests.cs`. The inputs are synthetic fonts and
GPOS tables from the `SyntheticFontBuilder` test support class, so every reported value can be checked against the table
it was built from, and every malformed or unsupported variant is produced by building or patching specific bytes,
without a third-party font; one test compares the GPOS kerning of the Source Sans 3 fixture with values from the
fontTools library. The unit has no dependencies beyond the exception types, so no mocking is used.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- TrueType (`0x00010000` and `true`) and CFF (`OTTO`) fonts and every face of version 1 and 2 collections are read.
- Every header, metric, `OS/2`, and `post` value is read as written; values a table version lacks are absent.
- The PostScript name is sanitized, truncated to 120 characters, and falls back as specified.
- Kerning pairs come from the GPOS `kern` feature (PairPos formats 1 and 2, also through Extension lookups) when the
  face has a usable one, else only from horizontal format 0 subtables of version 0 `kern` tables, never both, bounded by
  the subtable (the last one by the table); a GPOS subtable with unsorted or overlapping format 2 ranges is skipped; a
  malformed GPOS table never throws and leaves the face on its `kern` table.
- Every structural defect is a `PdfFormatException` with an offset inside the data; every unsupported format is a
  `PdfUnsupportedFeatureException`.
- The lenient directory read keeps the tables present in an embedded subset without requiring any, cuts or drops
  tables that leave the data, keeps the first of a repeated tag, and returns null for data that is not an sfnt font,
  never throwing for malformed data.
- The `post` glyph names of version 1.0 and 2.0 tables (the 258 standard Macintosh names and stored names) are read,
  and other versions and damaged tables give no names without throwing.

#### Test Scenarios

**SfntReader_ReadFace_TrueTypeFont_ReadsTablesAndValues**: the synthetic TrueType font's outline kind, glyph count,
units per em, bounding box, `indexToLocFormat`, `hhea` values, advances, name, and table map are read, and advance
widths outside the font are rejected. This scenario is tested by
`SfntReader_ReadFace_TrueTypeFont_ReadsTablesAndValues`.

**SfntReader_ReadFace_CffFont_ReportsCffOutlines**: the synthetic CFF font, with a version 0.5 `maxp` table, is
reported as CFF with its glyph count and name. This scenario is tested by
`SfntReader_ReadFace_CffFont_ReportsCffOutlines`.

**SfntReader_ReadFace_AppleTrueTypeVersion_Accepted**: the `true` sfnt version is read as TrueType. This scenario is
tested by `SfntReader_ReadFace_AppleTrueTypeVersion_Accepted`.

**SfntReader_GetFaceCount_SingleAndCollection_ReportsFaces**: a single font has one face and a three-face collection
three. This scenario is tested by `SfntReader_GetFaceCount_SingleAndCollection_ReportsFaces`.

**SfntReader_ReadFace_CollectionFace_ReadsSelectedFace**: both faces of a TrueType and CFF collection are read with
their own names, outlines, and glyph counts. This scenario is tested by
`SfntReader_ReadFace_CollectionFace_ReadsSelectedFace`.

**SfntReader_ReadFace_CollectionVersion2_Accepted** (boundary): a version 2.0 collection header is accepted. This
scenario is tested by `SfntReader_ReadFace_CollectionVersion2_Accepted`.

**SfntReader_ReadFace_FaceIndexOutOfRange_ThrowsArgumentOutOfRangeException** (error path): index 1 of a single font,
index 2 of a two-face collection, and a negative index are rejected. This scenario is tested by
`SfntReader_ReadFace_FaceIndexOutOfRange_ThrowsArgumentOutOfRangeException`.

**SfntReader_ReadFace_ShortHorizontalMetrics_RepeatsLastAdvance** (boundary): with three full metrics for nine glyphs,
glyphs 3 to 8 take the third advance. This scenario is tested by
`SfntReader_ReadFace_ShortHorizontalMetrics_RepeatsLastAdvance`.

**SfntReader_ReadFace_Os2Version4_ReadsPermissionsAndMetrics**: every `OS/2` value, including the embedding
permissions 0x0108, is read as written. This scenario is tested by
`SfntReader_ReadFace_Os2Version4_ReadsPermissionsAndMetrics`.

**SfntReader_ReadFace_Os2Version0_LeavesHeightsAbsent** (boundary): a version 0 table has typographic metrics but no
heights, and a face without `OS/2` has no `OS/2` values. This scenario is tested by
`SfntReader_ReadFace_Os2Version0_LeavesHeightsAbsent`.

**SfntReader_ReadFace_PostTable_ReadsItalicAngleAndUnderline**: the italic angle −12.5, fixed pitch, and underline
values are read, and a face without `post` gets zeros. This scenario is tested by
`SfntReader_ReadFace_PostTable_ReadsItalicAngleAndUnderline`.

**SfntReader_ReadFace_PostScriptName_Sanitized**: spaces, delimiters, and non-ASCII characters are removed, and a
200-character name is truncated to 120. This scenario is tested by `SfntReader_ReadFace_PostScriptName_Sanitized`.

**SfntReader_ReadFace_NoPostScriptName_FallsBack** (boundary): a full name only, an unusable PostScript name, a
Macintosh record only, no `name` table, and a truncated `name` table give the full name, the Macintosh name, or
`EmbeddedFont`. This scenario is tested by `SfntReader_ReadFace_NoPostScriptName_FallsBack`.

**SfntReader_ReadFace_SeveralNameRecords_PrefersWindowsEnglish**: of Macintosh, Unicode, Windows German, and Windows
English records the Windows English one wins, and a record outside the table is skipped. This scenario is tested by
`SfntReader_ReadFace_SeveralNameRecords_PrefersWindowsEnglish`.

**SfntReader_ReadFace_MalformedData_ThrowsPdfFormatException** (error path): 31 damaged variants (short data, an
unknown signature, an empty or truncated directory, a table outside the data, overlapping or duplicate tables, missing
`hhea` or `cmap`, `glyf` without `loca`, a truncated or invalid `head`, units per em of 8 or 20000, an
`indexToLocFormat` of 2, no glyphs, 0 or too many horizontal metrics, a short `hmtx`, `OS/2`, or `post`, a bad CFF
header, INDEX, offsets, or DICT byte, a truncated, missing, or empty CharStrings INDEX, and an invalid collection
version, face count, or face offset) are each reported
with an offset inside the data. This scenario is tested by `SfntReader_ReadFace_MalformedData_ThrowsPdfFormatException`.

**SfntReader_GetFaceCount_MalformedData_ThrowsPdfFormatException** (error path): short data, an unknown signature,
and a collection without faces are rejected. This scenario is tested by
`SfntReader_GetFaceCount_MalformedData_ThrowsPdfFormatException`.

**SfntReader_ReadFace_UnsupportedFormat_ThrowsPdfUnsupportedFeatureException** (error path): a `CFF2` font, CFF2 data
in a `CFF ` table, a CID-keyed CFF font, a bitmap-only font, WOFF, WOFF2, and an sfnt-wrapped Type 1 font are
reported as unsupported. This scenario is tested by
`SfntReader_ReadFace_UnsupportedFormat_ThrowsPdfUnsupportedFeatureException`.

**SfntReader_ReadFace_NullData_ThrowsArgumentNullException** (error path): null data is rejected. This scenario is
tested by `SfntReader_ReadFace_NullData_ThrowsArgumentNullException`.

**SfntKernTable_Read_Format0Pairs_ReportsAdjustments**: the pairs A V and V A are reported, other pairs and IDs outside
16 bits give 0, and a font without `kern` gets the empty table. This scenario is tested by
`SfntKernTable_Read_Format0Pairs_ReportsAdjustments`.

**SfntKernTable_Read_UnsortedAndDuplicatePairs_SortedFirstWins** (boundary): unsorted pairs are found and the first of
duplicate pairs wins. This scenario is tested by `SfntKernTable_Read_UnsortedAndDuplicatePairs_SortedFirstWins`.

**SfntKernTable_Read_UnsupportedSubtables_ReportsNoKerning**: vertical, minimum, cross-stream, and format 2 subtables
give no kerning. This scenario is tested by `SfntKernTable_Read_UnsupportedSubtables_ReportsNoKerning`.

**SfntKernTable_Read_AppleOrDamagedTable_ReportsNoKerning** (error path): an Apple version 1 table, a table cut inside
the format 0 header, and an empty table give no kerning. This scenario is tested by
`SfntKernTable_Read_AppleOrDamagedTable_ReportsNoKerning`.

**SfntKernTable_Read_PairCountBeyondTable_BoundedByTableLength** (boundary): a stated count of 60000 with two pairs
present reads two pairs. This scenario is tested by `SfntKernTable_Read_PairCountBeyondTable_BoundedByTableLength`.

**SfntKernTable_Read_StatedCountBeyondSubtableLength_BoundedBySubtable** (boundary, error path): a first subtable that
holds one pair but states three, followed by a second subtable, gives only the first subtable's pair; the second
subtable's bytes are not read as pairs. This scenario is tested by
`SfntKernTable_Read_StatedCountBeyondSubtableLength_BoundedBySubtable`.

**SfntKernTable_Read_FirstSubtableVertical_UsesSecondSubtable**: a horizontal subtable after a vertical one is used.
This scenario is tested by `SfntKernTable_Read_FirstSubtableVertical_UsesSecondSubtable`.

**SfntGposKerning_Read_PairPosFormat1_ReportsAdjustments**: a format 1 subtable gives its pair adjustments with glyph
array and range coverage, with a placement value before the advance, and with a second value record; unlisted pairs,
uncovered glyphs, and IDs outside 16 bits give 0. This scenario is tested by
`SfntGposKerning_Read_PairPosFormat1_ReportsAdjustments`.

**SfntGposKerning_Read_PairPosFormat2_ReportsClassAdjustments**: a format 2 subtable with format 1 and format 2
ClassDefs gives each class pair's value, class 0 for glyphs a ClassDef does not list, and 0 for a covered glyph whose
class pair is 0. This scenario is tested by `SfntGposKerning_Read_PairPosFormat2_ReportsClassAdjustments`.

**SfntGposKerning_Read_ExtensionLookup_ReportsAdjustments**: subtables wrapped in Extension lookups (type 9) give the
same adjustments as direct ones. This scenario is tested by `SfntGposKerning_Read_ExtensionLookup_ReportsAdjustments`.

**SfntGposKerning_Read_SeveralSubtablesAndLookups_FirstSubtableWinsLookupsAdd**: in one lookup the first subtable that
holds the pair decides and a later subtable serves the pairs the earlier lacks; the values of two lookups add up. This
scenario is tested by `SfntGposKerning_Read_SeveralSubtablesAndLookups_FirstSubtableWinsLookupsAdd`.

**SfntGposKerning_Read_ScriptFeatureAndLookupSelection_OnlyKernOfDefaultScriptOrLatn**: the `kern` feature of `DFLT` or
`latn` is read; another script, another feature, and a contextual lookup give no kerning. This scenario is tested by
`SfntGposKerning_Read_ScriptFeatureAndLookupSelection_OnlyKernOfDefaultScriptOrLatn`.

**SfntGposKerning_Read_MissingOrWrongVersion_ReportsNoKerning** (error path): an empty table, one shorter than the
header, and an unknown major version give no kerning. This scenario is tested by
`SfntGposKerning_Read_MissingOrWrongVersion_ReportsNoKerning`.

**SfntGposKerning_Read_TruncatedOrCorruptedTable_NeverThrows** (error path): a valid table cut at every length, and with
each byte set to 0x00, 0x7F, and 0xFF in turn, is read and queried without an exception. This scenario is tested by
`SfntGposKerning_Read_TruncatedOrCorruptedTable_NeverThrows`.

**SfntGposKerning_Read_LimitsAndCountsBeyondTable_Bounded** (boundary): 64 lookups and 1024 subtables are accepted and
one more of each gives no kerning; a class matrix of 65535 by 65535 classes is skipped; a pair set that states 65535
records but holds one reads that one. This scenario is tested by
`SfntGposKerning_Read_LimitsAndCountsBeyondTable_Bounded`.

**SfntGposKerning_Read_UnorderedOrOverlappingRanges_SubtableSkipped** (error path): a PairPos subtable whose format 2
Coverage ranges, or format 2 ClassDef ranges, are written out of order or overlap is skipped (no kerning), while the
same subtable with its ranges in order kerns. This scenario is tested by
`SfntGposKerning_Read_UnorderedOrOverlappingRanges_SubtableSkipped`.

**SfntFace_GetKerning_GposAndKernTable_GposTakesPrecedence**: with both tables only the GPOS adjustments apply; the
`kern` table serves a face without GPOS, with GPOS but no `kern` feature, or with a damaged GPOS table; the GPOS table
is parsed once. This scenario is tested by `SfntFace_GetKerning_GposAndKernTable_GposTakesPrecedence`.

**SfntFace_GposKerning_ConcurrentUse_ParsedOnceAndConsistent**: 64 parallel queries share one parsed instance and see
the same value. This scenario is tested by `SfntFace_GposKerning_ConcurrentUse_ParsedOnceAndConsistent`.

**SfntFace_GetKerning_SourceSansGpos_MatchesReferenceValues**: Source Sans 3, which has a GPOS kern lookup of Extension
subtables (format 1 and 2) and no `kern` table, gives the values the fontTools library reports for A V, V A, T o, and
T y. This scenario is tested by `SfntFace_GetKerning_SourceSansGpos_MatchesReferenceValues`.

**SfntReader_TryReadTableDirectory_SubsetWithoutTables_ReadsPresentTables**: a subset with only `cmap`, `loca`, and an
empty `glyf` (no `maxp`, `name`, `OS/2`, or `post`) gives those three tables at their positions and no glyph count, and
the strict face read refuses it; a directory with `maxp` gives its glyph count. This scenario is tested by
`SfntReader_TryReadTableDirectory_SubsetWithoutTables_ReadsPresentTables`.

**SfntReader_TryReadTableDirectory_DamagedDirectory_KeepsUsableTables** (boundary, error path): a last table running
past the data is cut at its end, a table starting beyond the data is dropped, the first of two `cmap` records wins, a
table count larger than the directory keeps every real table, and the first face of a collection is read with its
glyph count. This scenario is tested by `SfntReader_TryReadTableDirectory_DamagedDirectory_KeepsUsableTables`.

**SfntReader_TryReadTableDirectory_NotAnSfntFont_ReturnsNull** (error path): data shorter than an offset table, a Type 1
program, a WOFF font, a collection without faces, and a collection whose face lies outside the data have no directory;
null data is rejected. This scenario is tested by `SfntReader_TryReadTableDirectory_NotAnSfntFont_ReturnsNull`.

**SfntReader_PostNames_MacintoshNames_Complete**: the 258 standard Macintosh glyph names are all present and distinct,
the names at indices 0, 3, 21, 36, 68, 98, 186, 192, 215, and 257 are as in the standard order, and indices 258 and −1
have no standard name. This scenario is tested by `SfntReader_PostNames_MacintoshNames_Complete`.

**SfntReader_PostNames_Format1_StandardNamesByGlyphId**: a version 1.0 `post` table names glyph 3 `space`, glyph 21
`two`, and glyph 257 `dcroat`, and glyph 258 and negative glyph IDs have no name. This scenario is tested by
`SfntReader_PostNames_Format1_StandardNamesByGlyphId`.

**SfntReader_PostNames_Format2_StandardAndStoredNames**: a version 2.0 table gives standard names through indices below
258 and stored names through the others, and an index with no stored name, an empty stored name, and a glyph beyond the
table have no name. This scenario is tested by `SfntReader_PostNames_Format2_StandardAndStoredNames`.

**SfntReader_PostNames_UnusableTables_NoNames** (boundary, error path): a version 3.0 table, a table shorter than its
header, a version 2.0 table too short for its glyph count, and a null font are rejected or give no names, and a stored
name cut off by the end of the table keeps the names before it. This scenario is tested by
`SfntReader_PostNames_UnusableTables_NoNames`.
