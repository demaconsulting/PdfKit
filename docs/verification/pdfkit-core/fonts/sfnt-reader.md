### SfntReader

#### Verification Approach

The `SfntReader` unit (`SfntReader`, `SfntFace`, and `SfntKernTable`) is verified with unit tests in
`Fonts/SfntReaderTests.cs`. The inputs are synthetic fonts from the `SyntheticFontBuilder` test support class, so
every reported value can be checked against the table it was built from, and every malformed or unsupported variant is
produced by building or patching specific bytes, without a third-party font. The unit has no dependencies beyond the
exception types, so no mocking is used.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- TrueType (`0x00010000` and `true`) and CFF (`OTTO`) fonts and every face of version 1 and 2 collections are read.
- Every header, metric, `OS/2`, and `post` value is read as written; values a table version lacks are absent.
- The PostScript name is sanitized, truncated to 120 characters, and falls back as specified.
- Kerning pairs come only from horizontal format 0 subtables of version 0 tables, bounded by the table.
- Every structural defect is a `PdfFormatException` with an offset inside the data; every unsupported format is a
  `PdfUnsupportedFeatureException`.
- The lenient directory read keeps the tables present in an embedded subset without requiring any, cuts or drops
  tables that leave the data, keeps the first of a repeated tag, and returns null for data that is not an sfnt font,
  never throwing for malformed data.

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

**SfntKernTable_Read_FirstSubtableVertical_UsesSecondSubtable**: a horizontal subtable after a vertical one is used.
This scenario is tested by `SfntKernTable_Read_FirstSubtableVertical_UsesSecondSubtable`.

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
