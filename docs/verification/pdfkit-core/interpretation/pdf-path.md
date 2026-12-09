### PdfPath

#### Verification Approach

The `PdfPath` unit is verified with unit tests in `Interpretation/PdfPathTests.cs`. Paths are built with the internal
`PathBuilder` under hand-chosen transformations, so every expected page-space point is written out in the test. The
matrix and rectangle types are documented dependencies used as they are; nothing is mocked.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Moves, lines, curves, and closes are transformed as they are added, with the implied control points of `v` and `y`.
- Rectangles are one closed segment with their corners in operand order.
- Invalid segments and points out of range are refused without changing the path.
- Bounds include every point; segments refuse indexes their kind does not use.

#### Test Scenarios

**PathBuilder_Segments_TransformedWithImpliedControlPoints**: `m l c v y h` under a scaling by 2 and a translation by
(100, 50) give the expected kinds and points, `v` starting at the current point and `y` ending at its control point.
This scenario is tested by `PathBuilder_Segments_TransformedWithImpliedControlPoints`.

**PathBuilder_Rectangle_FourCornersAndCurrentPoint**: a rectangle rotated by 90 degrees gives its four corners in order;
a line follows from its first corner; closing adds one close. This scenario is tested by
`PathBuilder_Rectangle_FourCornersAndCurrentPoint`.

**PathBuilder_InvalidSegments_Refused** (error path, boundary): lines, curves, and closes without a current point or
subpath, and points that transform to infinity, are refused; closing a rectangle adds nothing; clearing ends the path.
This scenario is tested by `PathBuilder_InvalidSegments_Refused`.

**PdfPath_GetBounds_AllPointsIncluded**: a curve whose control points stick out gives bounds (-3, 0) to (10, 20); an
empty path has none; null segments are refused. This scenario is tested by `PdfPath_GetBounds_AllPointsIncluded`.

**PdfPathSegment_GetPoint_OutOfRange_ThrowsArgumentOutOfRangeException** (error path): a line gives its point at index
0 and refuses indexes 1 and -1. This scenario is tested by
`PdfPathSegment_GetPoint_OutOfRange_ThrowsArgumentOutOfRangeException`.
