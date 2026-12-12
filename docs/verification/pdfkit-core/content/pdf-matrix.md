### PdfMatrix

#### Verification Approach

The `PdfMatrix` unit is verified with unit tests in `Content/PdfMatrixTests.cs`. The unit has no dependencies; the
expected elements and points are computed by hand in each test.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The identity, translation, and scaling matrices have their documented elements; quarter-turn rotations are exact and
  other angles use sine and cosine.
- The product applies the first matrix first; points transform as documented.
- Elements and angles that are not finite are refused.
- The inverse undoes the matrix; a matrix without an inverse (flattening, or a determinant that underflows) reports
  none.

#### Test Scenarios

**PdfMatrix_Factories_CreateDocumentedMatrices**: `Identity`, `Translation(5, −7)`, and `Scaling(2, 3)` equal their
element lists. This scenario is tested by `PdfMatrix_Factories_CreateDocumentedMatrices`.

**PdfMatrix_Rotation_Angles_ExactForQuarterTurns** (boundary): 90°, 180°, −90°, and 720° give exact elements; 30°
gives cos 30° and sin 30° within 12 decimal places. This scenario is tested by
`PdfMatrix_Rotation_Angles_ExactForQuarterTurns`.

**PdfMatrix_MultiplyAndTransform_Points_AppliedInOrder**: scaling by 2 then translating by (10, 20) is
`[2 0 0 2 10 20]` and maps (3, 4) to (16, 28); `[1 2 3 4 5 6]` maps (1, 1) to (9, 12). This scenario is tested by
`PdfMatrix_MultiplyAndTransform_Points_AppliedInOrder`.

**PdfMatrix_Constructor_NonFiniteElement_ThrowsArgumentOutOfRangeException** (error path): NaN and both infinities are
refused as an element, a rotation angle, and a translation. This scenario is tested by
`PdfMatrix_Constructor_NonFiniteElement_ThrowsArgumentOutOfRangeException`.

**PdfMatrix_ToString_Elements_InvariantText**: a translation by (2.5, −3) formats as `[1 0 0 1 2.5 -3]`. This scenario
is tested by `PdfMatrix_ToString_Elements_InvariantText`.

**PdfMatrix_TryInvert_InvertibleAndSingularMatrices**: a quarter turn with a mirror and a move (as a rotated page's
display transformation) inverts, and transforming a point by the matrix and then by the inverse gives the point; the
flattening matrix `[1 2 2 4 0 0]` has none and gives the identity; a matrix of 1e-200 scales (a determinant that rounds
to zero) has none. This scenario is tested by `PdfMatrix_TryInvert_InvertibleAndSingularMatrices`.
