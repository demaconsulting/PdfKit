### CmapTable

#### Verification Approach

The `CmapTable` unit is verified with unit tests in `Fonts/CmapTableTests.cs`. Each test places a synthetic `cmap`
table, built with the `SyntheticFontBuilder` test support class or byte by byte, into the synthetic TrueType font and
reads the face with *SfntReader*, a documented dependency, so the subtables under test are exactly the bytes the test
built. No mocking is used.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Format 4 (delta and glyph ID array) and format 12 subtables map their code points.
- The subtable is chosen by the documented priority, and symbol fonts fall back to U+F000 plus the code.
- Unmapped code points, code points outside Unicode, and glyph IDs beyond the font give 0.
- Malformed subtables are skipped without an exception, and the group limit is enforced at 65,536.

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
