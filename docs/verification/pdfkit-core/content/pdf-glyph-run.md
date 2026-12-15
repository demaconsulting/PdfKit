### PdfGlyphRun

#### Verification Approach

The `PdfGlyphRun` unit, with its offsets (`PdfPoint` values) and internal layout segments, is verified with unit tests
in `Content/PdfGlyphRunTests.cs`. The unit has no dependencies: each test creates runs directly, reads what they report
and the text each glyph carries, and lays them out with font widths given by the test, so no font is involved. The
expected adjustments are computed by hand in each test from the documented layout rule.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A run reports the glyph IDs, text, clusters, advances, and offsets it was created with, as copies the caller cannot
  change.
- Every invalid glyph ID, position, list length, text, and cluster combination is refused with the documented argument
  exception, and a 256-unit cluster text is accepted; a text with an unpaired surrogate is refused with or without
  clusters, while surrogate pairs are accepted.
- Each cluster's text is on the first glyph of the cluster in run order for one to one, ligature, decomposition, many
  to many, and right-to-left runs.
- The layout writes adjustments only where a glyph's position differs from where the previous width leaves the text
  position, ends at the sum of the advances, and splits segments where the vertical offset changes.

#### Test Scenarios

**PdfGlyphRun_Constructor_GlyphIdsOnly_ReportsGlyphsWithoutText**: a run of the glyph IDs 0, 7, and 65535 reports them,
a count of 3, no text, clusters, advances, or offsets, and no glyph texts. This scenario is tested by
`PdfGlyphRun_Constructor_GlyphIdsOnly_ReportsGlyphsWithoutText`.

**PdfGlyphRun_Constructor_ListsCopied_LaterChangesIgnored** (boundary): changing the caller's glyph, cluster, advance,
and offset lists after the run is created does not change what the run reports, and its glyph list is not an array the
caller could change. This scenario is tested by `PdfGlyphRun_Constructor_ListsCopied_LaterChangesIgnored`.

**PdfGlyphRun_Constructor_InvalidArguments_Throw** (error path): null glyph IDs, glyph IDs −1 and 65536, NaN and
infinite positions, lists of the wrong length, clusters without text, a text without glyphs, a text with a different
scalar count, a cluster outside the text, a cluster splitting a surrogate pair, clusters in no order, clusters not
starting at 0, and a 257-unit cluster text are refused; a 256-unit cluster text is accepted. This scenario is tested by
`PdfGlyphRun_Constructor_InvalidArguments_Throw`.

**PdfGlyphRun_Constructor_UnpairedSurrogate_ThrowsArgumentException** (error path): a lone high surrogate at the end, a
lone low surrogate at the start, and a high surrogate followed by a letter are refused with an `ArgumentException`
naming the text, in cluster texts and in texts without clusters; a surrogate pair in a cluster text is accepted
unchanged. This scenario is tested by `PdfGlyphRun_Constructor_UnpairedSurrogate_ThrowsArgumentException`.

**PdfGlyphRun_GetGlyphTexts_TextWithoutClusters_OneScalarPerGlyph**: a letter, an emoji (a surrogate pair), and a
letter give each glyph one scalar value. This scenario is tested by
`PdfGlyphRun_GetGlyphTexts_TextWithoutClusters_OneScalarPerGlyph`.

**PdfGlyphRun_GetGlyphTexts_LigatureDecompositionAndManyToMany_TextOnFirstGlyphOfCluster**: "ffi" on one glyph, "Ä" on
the first of two glyphs, "ab" on the first of two glyphs, and an emoji on its glyph, with no text on the second glyphs.
This scenario is tested by `PdfGlyphRun_GetGlyphTexts_LigatureDecompositionAndManyToMany_TextOnFirstGlyphOfCluster`.

**PdfGlyphRun_GetGlyphTexts_RightToLeft_TextOnFirstGlyphInRunOrder**: a right-to-left run with the clusters 1, 1, 0
gives the two-character cluster's text to the first glyph and the remaining character to the last. This scenario is
tested by `PdfGlyphRun_GetGlyphTexts_RightToLeft_TextOnFirstGlyphInRunOrder`.

**PdfGlyphRun_Layout_DefaultAdvances_GlyphsOnly**: three glyphs without advances or offsets lay out as one segment on
the baseline holding only the glyphs. This scenario is tested by `PdfGlyphRun_Layout_DefaultAdvances_GlyphsOnly`.

**PdfGlyphRun_Layout_AdvancesAndXOffsets_AdjustmentsAndEndAdjustment**: glyphs of width 500 that advance 520 and 480,
the second moved 10 right, lay out as glyph, −30, glyph, 30. This scenario is tested by
`PdfGlyphRun_Layout_AdvancesAndXOffsets_AdjustmentsAndEndAdjustment`.

**PdfGlyphRun_Layout_YOffsets_SplitIntoSegments**: A, a zero-advance mark moved −450 and up 120, and V lay out as three
segments at 0, 120, and 0, with 450 before the mark and −150 before V. This scenario is tested by
`PdfGlyphRun_Layout_YOffsets_SplitIntoSegments`.

**PdfGlyphRun_Layout_EmptyRunOrWrongWidthCount_NoSegmentsOrThrows** (boundary and error path): an empty run lays out as
no segments, and a width count that differs from the glyph count is refused. This scenario is tested by
`PdfGlyphRun_Layout_EmptyRunOrWrongWidthCount_NoSegmentsOrThrows`.

**PdfPoint_Values_CoordinatesAndEquality**: an offset (a `PdfPoint`) reports its coordinates and equals an offset with
the same coordinates, and the default is no displacement. This scenario is tested by
`PdfPoint_Values_CoordinatesAndEquality`.
