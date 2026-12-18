### TrueTypeSubsetter

#### Verification Approach

The `TrueTypeSubsetter` unit (`TrueTypeSubsetter`, `GlyfTable`, and `SfntWriter`) is verified with unit tests in
`Fonts/TrueTypeSubsetterTests.cs`. The inputs are synthetic fonts from the `SyntheticFontBuilder` test support class,
read with *SfntReader*, a documented dependency. Every font program the unit writes is checked with the independent
`SfntTestReader` test support class, which shares no code with the library: it reads the directory, checks every
table checksum and the whole-file checksum, and reads the glyph count, `loca` offsets, glyphs, and metrics. No mocking
is used.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A subset holds the unchanged outlines of the used glyphs, glyph 0, and their components at their original IDs, all
  other glyphs empty, and a glyph count of the highest kept ID plus one; the same glyph set gives the same bytes.
- A subset holds exactly the documented tables, adjusted to the new glyph count, with the right `loca` format.
- Every program written has a sorted directory, correct binary search fields, aligned tables, and valid checksums.
- Whole faces are extracted unchanged except for `DSIG`.
- Every glyph data defect is a `PdfFormatException`; invalid arguments are argument errors.

#### Test Scenarios

**TrueTypeSubsetter_Subset_UsedGlyphs_KeepsOnlyThoseOutlines**: a subset of A and V keeps glyphs 0, 1, and 3 with
their original bytes and empties B. This scenario is tested by
`TrueTypeSubsetter_Subset_UsedGlyphs_KeepsOnlyThoseOutlines`.

**TrueTypeSubsetter_Subset_CompositeGlyph_KeepsComponents**: a subset of A dieresis keeps A and the dieresis. This
scenario is tested by `TrueTypeSubsetter_Subset_CompositeGlyph_KeepsComponents`.

**TrueTypeSubsetter_Subset_NestedComposite_KeepsComponentsTransitively**: a composite of a composite keeps every
glyph below it. This scenario is tested by `TrueTypeSubsetter_Subset_NestedComposite_KeepsComponentsTransitively`.

**TrueTypeSubsetter_Subset_HighestGlyph_TruncatesGlyphCount** (boundary): an empty glyph set gives one glyph, and the
last glyph (used twice) gives the full count. This scenario is tested by
`TrueTypeSubsetter_Subset_HighestGlyph_TruncatesGlyphCount`.

**TrueTypeSubsetter_Subset_FontTables_KeepsRequiredAndHintingTables**: the subset has exactly the twelve documented
tables, unchanged copies of `OS/2`, `cvt `, `fpgm`, `prep`, and `name`, full metrics, and a version 3.0 `post` table
with the header values of the source's version 2 table. This scenario is tested by
`TrueTypeSubsetter_Subset_FontTables_KeepsRequiredAndHintingTables`.

**TrueTypeSubsetter_Subset_ShortHorizontalMetrics_WritesFullMetrics** (boundary): a glyph after the source's full
metrics gets the last advance and its own bearing. This scenario is tested by
`TrueTypeSubsetter_Subset_ShortHorizontalMetrics_WritesFullMetrics`.

**TrueTypeSubsetter_Subset_LargeNameTable_Dropped** (boundary): a `name` table above 64 KB is left out. This scenario
is tested by `TrueTypeSubsetter_Subset_LargeNameTable_Dropped`.

**TrueTypeSubsetter_Subset_SmallGlyphData_WritesShortLoca**: a subset of a long-`loca` font gets a short `loca`. This
scenario is tested by `TrueTypeSubsetter_Subset_SmallGlyphData_WritesShortLoca`.

**TrueTypeSubsetter_Subset_LargeGlyphData_WritesLongLoca** (boundary): 140,012 bytes of glyph data get a long `loca`
that locates both large glyphs. This scenario is tested by `TrueTypeSubsetter_Subset_LargeGlyphData_WritesLongLoca`.

**TrueTypeSubsetter_Subset_Output_ValidFontProgram**: a subset of twelve tables has the TrueType version, sorted tags,
`searchRange` 128, `entrySelector` 3, `rangeShift` 64, aligned tables, and valid checksums. This scenario is tested by
`TrueTypeSubsetter_Subset_Output_ValidFontProgram`.

**TrueTypeSubsetter_Subset_SameGlyphs_IdenticalOutput**: the same glyph set in a different order and with a duplicate
gives identical bytes. This scenario is tested by `TrueTypeSubsetter_Subset_SameGlyphs_IdenticalOutput`.

**TrueTypeSubsetter_Subset_InvalidArguments_Throw** (error path): glyph IDs 9 and −1 of a nine-glyph font, a CFF face,
a foreign glyph table, and null arguments are rejected. This scenario is tested by
`TrueTypeSubsetter_Subset_InvalidArguments_Throw`.

**TrueTypeSubsetter_ExtractFace_CollectionFace_RebasesTables**: the second face of a collection is extracted into a
valid standalone program with the face's tables unchanged and its name readable. This scenario is tested by
`TrueTypeSubsetter_ExtractFace_CollectionFace_RebasesTables`.

**TrueTypeSubsetter_ExtractFace_CffFont_KeepsEveryTableButSignature**: a CFF face is extracted as an `OTTO` program
with its unchanged `CFF ` table and without `DSIG`. This scenario is tested by
`TrueTypeSubsetter_ExtractFace_CffFont_KeepsEveryTableButSignature`.

**TrueTypeSubsetter_ExtractFace_NonAsciiTableTag_TableLeftOut** (error path): a table whose tag has a byte above 0x7F,
which the reader accepts, is left out of the extracted program instead of making the writer throw. This scenario is
tested by `TrueTypeSubsetter_ExtractFace_NonAsciiTableTag_TableLeftOut`.

**GlyfTable_Read_CompositeGlyphs_ReadsComponents**: components with every transformation kind and a nested composite
are read in order, with glyph ranges, tops, and range errors. This scenario is tested by
`GlyfTable_Read_CompositeGlyphs_ReadsComponents`.

**GlyfTable_Read_MalformedGlyphData_ThrowsPdfFormatException** (error path): a short, decreasing, or overlong `loca`
table, a glyph shorter than its header, a component outside the font, truncated component records, arguments, or
transformations, and simple glyphs with truncated end points, decreasing end points, truncated instructions, flags, or
coordinates, or repeated flags that describe more points than the contours end at are rejected with an offset. This
scenario is tested by `GlyfTable_Read_MalformedGlyphData_ThrowsPdfFormatException`.

**GlyfTable_Read_SimpleGlyphWithRepeatedAndShortCoordinates_Accepted** (boundary): a simple glyph with a repeated flag,
one-byte positive coordinates, and repeated coordinates is accepted whole (28 bytes), and the same glyph cut by two
bytes is rejected. This scenario is tested by `GlyfTable_Read_SimpleGlyphWithRepeatedAndShortCoordinates_Accepted`.

**GlyfTable_Read_CompositeCycle_ThrowsPdfFormatException** (error path): two composites referring to each other and a
composite referring to itself are cycles. This scenario is tested by
`GlyfTable_Read_CompositeCycle_ThrowsPdfFormatException`.

**GlyfTable_Read_CompositeTooDeep_ThrowsPdfFormatException** (boundary): a chain 16 deep is read and a chain 17 deep is
rejected. This scenario is tested by `GlyfTable_Read_CompositeTooDeep_ThrowsPdfFormatException`.

**GlyfTable_Read_CffFace_ThrowsArgumentException** (error path): a CFF face and a null face are rejected. This scenario
is tested by `GlyfTable_Read_CffFace_ThrowsArgumentException`.

**SfntWriter_Write_Tables_ValidDirectoryAndChecksums**: three unsorted tables, one of odd length, are written sorted
with `searchRange` 32, `entrySelector` 1, `rangeShift` 16, aligned, with valid checksums, and the input `head` is not
changed. This scenario is tested by `SfntWriter_Write_Tables_ValidDirectoryAndChecksums`.

**SfntWriter_Write_CffTable_UsesOttoVersion**: a program with a `CFF ` table has the `OTTO` version. This scenario is
tested by `SfntWriter_Write_CffTable_UsesOttoVersion`.

**SfntWriter_Write_InvalidTables_Throw** (error path): no tables, a three-character or non-ASCII tag, a repeated tag, a
short `head`, and null input are rejected. This scenario is tested by `SfntWriter_Write_InvalidTables_Throw`.

**SfntWriter_Checksum_TrailingBytes_PaddedWithZeros** (boundary): five bytes sum as two zero-padded words, and no
bytes sum to 0. This scenario is tested by `SfntWriter_Checksum_TrailingBytes_PaddedWithZeros`.
