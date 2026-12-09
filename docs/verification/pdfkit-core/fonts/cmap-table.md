### CmapTable

#### Verification Approach

The `CmapTable` unit is verified with unit tests in `Fonts/CmapTableTests.cs`. Each test places a synthetic `cmap`
table, built with the `SyntheticFontBuilder` test support class or byte by byte, into the synthetic TrueType font and
reads the face with *SfntReader*, a documented dependency, so the subtables under test are exactly the bytes the test
built. The exact-subtable, raw Unicode, and reverse-lookup tests read a synthetic `cmap` table directly from its raw
position. No mocking is used.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Format 4 (delta and glyph ID array) and format 12 subtables map their code points.
- The subtable is chosen by the documented priority, and symbol fonts fall back to U+F000 plus the code.
- Unmapped code points, code points outside Unicode, and glyph IDs beyond the font give 0.
- Malformed subtables are skipped without an exception, and the group limit is enforced at 65,536.
- One exact subtable is read by platform and encoding ID in formats 0, 4, and 6 (and 12), mapping raw codes without
  the symbol retry; the raw Unicode selection leaves out (3, 0); a glyph maps back to its lowest code.

#### Test Scenarios

**CmapTable_GetGlyphId_Format4Delta_MapsCodePoints**: the space, A, and A dieresis map through segment deltas. This
scenario is tested by `CmapTable_GetGlyphId_Format4Delta_MapsCodePoints`.

**CmapTable_GetGlyphId_Format4RangeOffset_MapsCodePoints**: a segment indexing the glyph ID array `[4, 0, 6]` with
delta 1 maps U+0041 to 5 and U+0043 to 7, and keeps the zero entry unmapped. This scenario is tested by
`CmapTable_GetGlyphId_Format4RangeOffset_MapsCodePoints`.

**CmapTable_GetGlyphId_Format12_MapsSupplementaryCodePoints**: a group of three supplementary code points maps to
consecutive glyphs, and U+1F600 maps through the synthetic font's format 12 subtable. This scenario is tested by
`CmapTable_GetGlyphId_Format12_MapsSupplementaryCodePoints`.

**CmapTable_Read_SeveralSubtables_PrefersHighestPriority**: for each adjacent pair of the six subtable kinds, written
in reverse order, the higher-priority subtable wins. This scenario is tested by
`CmapTable_Read_SeveralSubtables_PrefersHighestPriority`.

**CmapTable_GetGlyphId_SymbolSubtable_FallsBackToPrivateUseArea** (boundary): U+0041 finds the glyph at U+F041, a direct
mapping wins, and U+001F gets no fallback. This scenario is tested by
`CmapTable_GetGlyphId_SymbolSubtable_FallsBackToPrivateUseArea`.

**CmapTable_GetGlyphId_UnmappedOrOutOfRange_ReturnsNotdef** (boundary): an unmapped character, −1, U+110000, and a
mapping to glyph 50 of a nine-glyph font give 0. This scenario is tested by
`CmapTable_GetGlyphId_UnmappedOrOutOfRange_ReturnsNotdef`.

**CmapTable_Read_MalformedSubtable_SkipsToNextCandidate** (error path): eleven damaged preferred subtables (format 12
unordered, overlapping, beyond U+10FFFF, start after end, declared length beyond the table, or groups beyond the
declared length; format 4 with an odd segment count, no terminator, overlapping segments, or arrays beyond its
length; and a subtable offset beyond the table) fall back to the valid format 4 subtable. This scenario is tested by
`CmapTable_Read_MalformedSubtable_SkipsToNextCandidate`.

**CmapTable_Read_TooManyGroups_SkipsSubtable** (boundary): 65,536 groups are used and 65,537 groups are skipped. This
scenario is tested by `CmapTable_Read_TooManyGroups_SkipsSubtable`.

**CmapTable_Read_NoUsableSubtable_MapsNothing** (error path): a Macintosh format 6 subtable only, a truncated table,
and encoding records beyond the table map nothing. This scenario is tested by
`CmapTable_Read_NoUsableSubtable_MapsNothing`.

**CmapTable_Read_NullFace_ThrowsArgumentNullException** (error path): a null face is rejected. This scenario is tested
by `CmapTable_Read_NullFace_ThrowsArgumentNullException`.

**CmapTable_ReadSubtable_SymbolSubtable_MapsRawCodes**: the (3, 0) subtable read exactly maps 0xF041 to glyph 5 and
0x41 to nothing (no retry), and the (3, 1) subtable of the same table maps U+0041. This scenario is tested by
`CmapTable_ReadSubtable_SymbolSubtable_MapsRawCodes`.

**CmapTable_ReadSubtable_MacintoshFormats_MapByteCodes**: (1, 0) subtables in format 0 (0x41 → 3, 0x80 → 7), format 4,
and format 6 (codes 0x40 to 0x43 → 9, 8, 0, 6; codes outside the run → 0) map single-byte codes. This scenario is
tested by `CmapTable_ReadSubtable_MacintoshFormats_MapByteCodes`.

**CmapTable_ReadSubtable_AbsentOrMalformed_MapsNothing** (boundary, error path): a format 0 subtable with a short
declared length, a format 6 subtable whose count passes its length, absent IDs, and a two-byte table map nothing; a
glyph at the glyph count is unmapped; null data is rejected. This scenario is tested by
`CmapTable_ReadSubtable_AbsentOrMalformed_MapsNothing`.

**CmapTable_ReadUnicode_SymbolOnly_MapsNothing**: the raw Unicode selection finds nothing in a symbol-only table and
the (0, 3) subtable beside a symbol subtable, while the face selection keeps the symbol subtable with its retry. This
scenario is tested by `CmapTable_ReadUnicode_SymbolOnly_MapsNothing`.

**CmapTable_TryGetCode_ReverseMap_LowestCode** (boundary): glyph 2, reached by two codes in each of formats 4, 12, 0,
and 6, maps back to the lower code (0x41, 0x30, 0x50, 0x21); a supplementary code point maps back; glyph 0, an unmapped
glyph, and an empty table have no code. This scenario is tested by `CmapTable_TryGetCode_ReverseMap_LowestCode`.
