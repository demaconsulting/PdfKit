## LayoutGeometry

### Verification Approach

`LayoutGeometry` is verified with unit tests in `LayoutGeometryTests.cs`. Letter projection is tested on real letters:
each test builds a one-page document with the PdfKitCore content builder and standard fonts, saves it, opens it again,
and extracts its letters with the PdfKitCore text extractor, all documented dependencies, so nothing is mocked. Frames,
sanitizing, the grid, the statistics, and the font statistics are tested with values stated directly, including glyphs
built from frame values with the test factory.

### Test Environment

N/A - standard test environment; the synthetic pages are built in memory.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A cancelled token, given before or while letters are projected, ends the projection with `OperationCanceledException`.
- Frame conversions round-trip, quarter-turned frames are exact, and directions within the tolerance share a frame.
- Letter directions follow the display advance (rotation only for a zero advance), with upright letters in display
  coordinates.
- Font style and name, text classes, and artifact sequences and subtypes are reported as specified.
- Hostile values are bounded, and grid queries return intersecting items in insertion order within the candidate
  limit.
- Statistics and font statistics give the specified values and ignore unusable values.
- A glyph is monospace by the descriptor flag, a Courier standard font, or a name mark (and not for a Monotype name);
  another font is promoted only by enough varied letters of one width; the monospace fraction of a group counts the
  glyphs the way the bold fraction does.

### Test Scenarios

**TextFrame_ToFrame_AnyAngle_RoundTripsToDisplay**: a display point is converted into frames of 0, 30, 90, 180, 270,
and 333.3 degrees and back; the result equals the point to nine decimal places. This scenario is tested by
`TextFrame_ToFrame_AnyAngle_RoundTripsToDisplay`.

**TextFrame_ToFrame_QuarterTurn_ExactAxes**: the frame of −90 degrees normalizes to 270, and the display point
(10, 20) converts exactly to (−20, 10). This scenario is tested by `TextFrame_ToFrame_QuarterTurn_ExactAxes`.

**TextFrame_FromDirection_WithinTolerance_SharesFrame**: 0.3 and 359.7 degrees give frame 0, 89.6 gives 90, 1.6 gives 2,
8 with a 5-degree tolerance gives 10, NaN gives 0, and a zero or infinite tolerance throws. This scenario is tested by
`TextFrame_FromDirection_WithinTolerance_SharesFrame`.

**LayoutGlyph_From_UprightText_FrameEqualsDisplay**: "Hi" in 10-point Helvetica at (72, 700) projects to frame 0 with
`U0` 72, baseline 92 (display), size 10, font Helvetica, the source letter and its display bounds, content indexes 0
and 1, and abutting boxes. This scenario is tested by `LayoutGlyph_From_UprightText_FrameEqualsDisplay`.

**LayoutGlyph_From_RotatedText_DirectionFromAdvance**: a word drawn upright, up the page, down the page, upside down,
and rotated 30 degrees counterclockwise gives frames 0, 270, 90, 180, and 330, with letters abutting along the frame and
sharing one baseline. This scenario is tested by `LayoutGlyph_From_RotatedText_DirectionFromAdvance`.

**LayoutGlyph_ResolveDirection_ZeroAdvance_UsesRotation**: a zero or tiny advance takes the rotation (90, 180); a usable
advance gives 0, 270, or 90 whatever the rotation. This scenario is tested by
`LayoutGlyph_ResolveDirection_ZeroAdvance_UsesRotation`.

**LayoutGlyph_IsBoldFont_DescriptorAndName_DecidesStyle**: weight 700, the ForceBold flag, and the names Arial-BoldMT
and Futura-Demi are bold, weight 400 and no name are not; the italic flag, an italic angle of −12, and the names
Times-Italic and Helvetica-Oblique are italic, a plain descriptor is not. This scenario is tested by
`LayoutGlyph_IsBoldFont_DescriptorAndName_DecidesStyle`.

**LayoutGlyph_From_StandardFontStyles_StyleFromName**: letters in Helvetica-Bold, Times-Italic, and Helvetica report
their names and bold, italic, and regular style. This scenario is tested by
`LayoutGlyph_From_StandardFontStyles_StyleFromName`.

**LayoutGlyph_StripSubsetTag_TaggedName_RemovesTag**: `ABCDEF+Arial` becomes `Arial`; lowercase and five-letter tags
and untagged names are kept; null gives an empty name. This scenario is tested by
`LayoutGlyph_StripSubsetTag_TaggedName_RemovesTag`.

**LayoutGlyph_Project_ArtifactLetters_SequenceAndSubtype**: a body letter is no artifact; the two letters of a footer
artifact (one inside a nested artifact) share sequence 0 and subtype Footer; a later artifact without subtype is
sequence 1 with no subtype. This scenario is tested by `LayoutGlyph_Project_ArtifactLetters_SequenceAndSubtype`.

**LayoutGlyph_Create_HostileValues_Sanitized**: NaN coordinates become 0, infinite and ±10¹² coordinates are bounded to
±10,000,000, a reversed box is reordered, a NaN size falls back to the box height, a size of 10⁹ is bounded to 100,000,
and a zero size with a zero box becomes 0.1. This scenario is tested by `LayoutGlyph_Create_HostileValues_Sanitized`.

**LayoutGlyph_Create_HostileDisplayBounds_Bounded**: display bounds of 10³⁰⁰ points are bounded to ±10,000,000 on every
edge with a finite area, and ordinary bounds are kept. This scenario is tested by
`LayoutGlyph_Create_HostileDisplayBounds_Bounded`.

**LayoutGlyph_Create_TextClasses_SpacesAndMarks**: a space and a no-break space are whitespace; U+0301 is a combining
mark; a ligature, an empty text, and an unmapped glyph are neither. This scenario is tested by
`LayoutGlyph_Create_TextClasses_SpacesAndMarks`.

**SpatialGrid_Query_OverlappingBoxes_InsertionOrder**: of four boxes, the query returns the two overlapping and the one
touching it in insertion order, not the distant one. This scenario is tested by
`SpatialGrid_Query_OverlappingBoxes_InsertionOrder`.

**SpatialGrid_Query_AllAtOnePoint_CappedCandidates**: with 10,000 items at one point, a query returns exactly the first
64 items, and the first 3 with a limit of 3. This scenario is tested by
`SpatialGrid_Query_AllAtOnePoint_CappedCandidates`.

**SpatialGrid_Query_LimitReached_ReportsTruncation**: with 200 items at one point, a query with the default limit
returns 64 items and reports truncation, a query with a limit of 201 returns all 200 and reports none, and a query on
one far item reports none. This scenario is tested by `SpatialGrid_Query_LimitReached_ReportsTruncation`.

**SpatialGrid_Query_HugeBoxes_FoundWithBoundedCells**: an item two million units wide is found by a small query inside
it, and a query over everything finds the huge item and two sparse items in insertion order. This scenario is tested
by `SpatialGrid_Query_HugeBoxes_FoundWithBoundedCells`.

**SpatialGrid_Constructor_InvalidArguments_Throws**: zero, negative, and NaN cell sizes and a candidate limit of 0
throw. This scenario is tested by `SpatialGrid_Constructor_InvalidArguments_Throws`.

**LayoutGeometry_Median_OddEvenAndEmpty_MiddleValue**: the medians of {3, 1, 2}, {4, 1, 3, 2}, {3, NaN, 1, 2}, and {}
are 2, 2.5, 2, and 0. This scenario is tested by `LayoutGeometry_Median_OddEvenAndEmpty_MiddleValue`.

**LayoutGeometry_WeightedMode_RoundedValues_HeaviestOrSmallest**: 10.04 and 9.96 round together and outweigh 12; equal
weights give the smaller value; zero and non-finite weights and values are ignored; no sample gives 0. This scenario is
tested by `LayoutGeometry_WeightedMode_RoundedValues_HeaviestOrSmallest`.

**LayoutGeometry_BodySize_HiddenFiller_VisibleLettersDecide**: the blocks of a page with 12 point visible lines and 4
point hidden filler give the body size 12 in any order and for a lazy sequence, and for the visible blocks alone. This
scenario is tested by `LayoutGeometry_BodySize_HiddenFiller_VisibleLettersDecide`.

**LayoutGeometry_BodySize_NothingVisible_AllLettersOrZero**: the blocks of a hidden-only page give 4 (all letters), no
block gives 0, and a null sequence throws `ArgumentNullException`. This scenario is tested by
`LayoutGeometry_BodySize_NothingVisible_AllLettersOrZero`.

**LayoutGeometry_TwoMeans_TwoClusters_ClusterMeans**: {0.1, 0.62, 0.12, 0.08, 0.6} splits into means 0.1 and 0.61; one
value gives it twice; none gives zeros. This scenario is tested by `LayoutGeometry_TwoMeans_TwoClusters_ClusterMeans`.

**LayoutGeometry_OverlapAndUnion_IntervalsAndRectangles**: overlapping, touching, and disjoint intervals give 5, 0, and
0; the union of two rectangles bounds both and of none is empty; an option value of 0 throws naming the option. This
scenario is tested by `LayoutGeometry_OverlapAndUnion_IntervalsAndRectangles`.

**PdfFontStatistics_From_MixedGlyphs_DominantValues**: three 10-point Helvetica glyphs (one bold), a 14-point italic
Times glyph, and a Courier space give Helvetica, 10, mean 11, ratios 0.25, and four letters; a space alone is counted;
no glyph gives the empty statistics. This scenario is tested by `PdfFontStatistics_From_MixedGlyphs_DominantValues`.

**PdfFontStatistics_From_MonospaceGlyphs_RatioAndFlag**: three monospace glyphs, a proportional glyph, and a monospace
space give a ratio of 0.75 and a monospace group; the proportional glyph alone gives 0; a record built with the
published positional constructor has a ratio of 0 and differs from one with another ratio. This scenario is tested by
`PdfFontStatistics_From_MonospaceGlyphs_RatioAndFlag`.

**LayoutGlyph_IsMonospaceFont_DescriptorStandardAndName_DecidesMonospace**: a font under a plain name is monospace with
the FixedPitch descriptor flag and not without; Courier-BoldOblique, a tagged Consolas-Bold, a name with a space
(Lucida Console), and DejaVuSansMono are monospace; MonotypeSorts, Helvetica, and a plain name are not; a null font
throws. This scenario is tested by `LayoutGlyph_IsMonospaceFont_DescriptorStandardAndName_DecidesMonospace`.

**LayoutGlyph_Project_UniformWidthFont_PromotedOnlyWithEvidence**: a font whose characters all advance 600 units is
monospace for a text of 27 letters with narrow and wide characters, including its spaces; Helvetica with the same text,
the font with a letter 8 percent wider, the font with a short text of 6 letters, a text without a narrow character, and
a text without a wide character are not. This scenario is tested by
`LayoutGlyph_Project_UniformWidthFont_PromotedOnlyWithEvidence`.

**LayoutGlyph_Project_CancelledToken_ThrowsOperationCanceled**: 3,000 letters are projected with a cancelled token
(throws), and with a list that cancels a source at its 1,500th read (throws at the next check, so at most 2,048 letters
were read, not all 3,000); a token that is not cancelled projects all 3,000. This scenario is tested by
`LayoutGlyph_Project_CancelledToken_ThrowsOperationCanceled`.

**LayoutGeometry_SortPolling_CancelledWhileSorting_ThrowsOperationCanceled**: 5,000 numbers in descending order are
sorted with a comparison that cancels a source at its 100th call; the sort throws `OperationCanceledException` itself
(not the exception the list wraps it in) within about 1,024 comparisons; with a token that is not cancelled the list is
in ascending order; the loop poll throws at steps 0 and 256 and not at step 1. This scenario is tested by
`LayoutGeometry_SortPolling_CancelledWhileSorting_ThrowsOperationCanceled`.
