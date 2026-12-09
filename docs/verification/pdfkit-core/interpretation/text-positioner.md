### TextPositioner

#### Verification Approach

The `TextPositioner` unit is verified with unit tests in `Interpretation/TextPositionerTests.cs`. Every expected value
is computed by hand from the formulas of ISO 32000-2 §9.4.3 and §9.4.4 and written out in the test. The graphics state
record and the matrix type are documented dependencies used as they are; nothing is mocked.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- `Tm`, `Td`, glyph advances, and `BT` change the text and line matrices as ISO 32000-2 §9.4.2 defines.
- Horizontal and vertical displacements, `TJ` adjustments, and the text rendering matrix match the formulas.
- Results that are not finite are refused without throwing and without changing the matrices.

#### Test Scenarios

**TextPositioner_MoveLine_FromLineMatrix_TextAndLineMatricesUpdated**: from a text matrix scaled by 2 at (10, 20), a
move by (5, -3), an advance by 7, and a move by (0, -10) give the expected text and line matrices; `BT` resets both.
This scenario is tested by `TextPositioner_MoveLine_FromLineMatrix_TextAndLineMatricesUpdated`.

**TextPositioner_GetGlyphDisplacement_Horizontal_SpacingAndScalingApplied**: a 0.5 wide glyph at 12 points with `Tc` 1,
`Tw` 2, and `Tz` 50 moves 3.5, or 4.5 with word spacing. This scenario is tested by
`TextPositioner_GetGlyphDisplacement_Horizontal_SpacingAndScalingApplied`.

**TextPositioner_GetGlyphDisplacement_Vertical_MovesDownWithoutScaling**: w1 = -1 at 10 points with `Tc` 1 and `Tw` 3
moves -9, or -6 with word spacing, unscaled. This scenario is tested by
`TextPositioner_GetGlyphDisplacement_Vertical_MovesDownWithoutScaling`.

**TextPositioner_GetAdjustment_TjNumbers_SubtractedInThousandths**: 500 and -250 at 10 points and 200 % move -10 and 5
horizontally; 500 moves -5 vertically. This scenario is tested by
`TextPositioner_GetAdjustment_TjNumbers_SubtractedInThousandths`.

**TextPositioner_TryGetRenderingMatrix_RiseScalingAndCtm_Combined**: size 10, scaling 50 %, rise 3, Tm at (100, 200),
and a CTM scaled by 2 give `[10 0 0 20 200 406]`. This scenario is tested by
`TextPositioner_TryGetRenderingMatrix_RiseScalingAndCtm_Combined`.

**TextPositioner_OutOfRange_RefusedAndUnchanged** (error path, boundary): moves, advances, products, constructions,
and rendering matrices that overflow or hold NaN are refused, the matrices are unchanged, and the identity is returned.
This scenario is tested by `TextPositioner_OutOfRange_RefusedAndUnchanged`.
