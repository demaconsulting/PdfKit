### PdfTilingPattern

#### Verification Approach

The `PdfTilingPattern` unit (with `PdfTilingPatternOptions`) is verified with unit tests in
`Content/PdfTilingPatternTests.cs`. Patterns are used through a `PdfContentBuilder` over a `RecordingContentTarget`,
which stands in for a page and whose resource cache adds the pattern streams (and whatever the cell uses) to a
`TestImageCollector`, so the tests inspect the stream dictionary, the decoded cell content, and the resource dictionary
of the cell; real documents are used only where tagging needs a structure builder. `PdfContentBuilder`,
`DocumentResourceCache`, `StreamContentTarget`, `ResourceRegistry`, `PdfShading`, `PdfImage`, and the standard fonts are
documented dependencies used as they are; nothing is mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A colored pattern is a stream with `/PatternType 1`, `/PaintType 1`, `/TilingType 1`, the bounding box, the steps (the
  size of the cell by default), the content of the cell, and a `/Resources` dictionary that is present even when empty.
- `/Matrix` is absent for the identity and otherwise the pattern's own matrix followed by the matrix of the use.
- Fonts, images, shadings, and nested patterns that the cell uses are registered in the pattern's resources and not in
  those of the target.
- The cell is drawn once per document however many matrices and targets use the pattern, again for another document,
  with one stream per matrix; a cell that finishes its own builder is accepted.
- A cell that uses its own pattern (also through another pattern), that leaves a state that cannot be finished, that
  throws, or that tags its content is refused with the documented exception and nothing is written; what such a cell
  added before it failed (objects and cache entries, nested ones included) is discarded, so the document is as before
  the call except for the unused object numbers.
- Invalid arguments are refused with the documented exception types.

#### Test Scenarios

**PdfTilingPattern_Colored_WritesType1StreamWithCellContentBboxStepsAndResources**: a pattern whose cell fills a red
rectangle is the only object, named `/P1` in the target's `/Pattern` resources, with the type, paint type, and tiling
type 1, the bounding box, the steps of the cell size, and the decoded cell content. This scenario is tested by
`PdfTilingPattern_Colored_WritesType1StreamWithCellContentBboxStepsAndResources`.

**PdfTilingPattern_Colored_Steps_DefaultToCellSizeAndTakeOptions**: the steps default to the width and height of the
cell, and the options replace them, in the properties and in the stream. This scenario is tested by
`PdfTilingPattern_Colored_Steps_DefaultToCellSizeAndTakeOptions`.

**PdfTilingPattern_Colored_Matrix_WrittenWhenNotIdentityAndConcatenated**: no `/Matrix` for the identity, the pattern's
scaling when it has one, and the scaling followed by a translation when the pattern is used with a matrix. This scenario
is tested by `PdfTilingPattern_Colored_Matrix_WrittenWhenNotIdentityAndConcatenated`.

**PdfTilingPattern_Colored_CellUsesResources_RegisteredInPatternResources**: a cell with an image, text, a gradient, and
a nested pattern has all four categories in its own resources, the target has only the pattern, and the cell content
names the nested pattern. This scenario is tested by
`PdfTilingPattern_Colored_CellUsesResources_RegisteredInPatternResources`.

**PdfTilingPattern_Colored_CellUsesNoResources_WritesEmptyResources**: a cell that uses nothing still has an empty
`/Resources`. This scenario is tested by `PdfTilingPattern_Colored_CellUsesNoResources_WritesEmptyResources`.

**PdfTilingPattern_Colored_InvalidArguments_Throw** (error path): a null callback and a cell with no width or height
(also the default rectangle) are refused. This scenario is tested by `PdfTilingPattern_Colored_InvalidArguments_Throw`.

**PdfTilingPatternOptions_Steps_InvalidValues_ThrowArgumentOutOfRangeException** (error path): a step of zero, below
zero, NaN, or infinity is refused on init for both steps, null is accepted, and the defaults are no steps and the
identity. This scenario is tested by `PdfTilingPatternOptions_Steps_InvalidValues_ThrowArgumentOutOfRangeException`.

**PdfTilingPatternOptions_Equality_ValueBased**: equal options are equal and options that differ in a step or the matrix
are not. This scenario is tested by `PdfTilingPatternOptions_Equality_ValueBased`.

**PdfTilingPattern_DrawCallback_SameMatrixTwiceAndOtherMatrix_OneCallAndOneStreamPerMatrix**: fill and stroke with the
same pattern and matrix name one stream, another matrix adds a second stream, the callback ran once, and both streams
have the same content and the same resource dictionary. This scenario is tested by
`PdfTilingPattern_DrawCallback_SameMatrixTwiceAndOtherMatrix_OneCallAndOneStreamPerMatrix`.

**PdfTilingPattern_DrawCallback_SamePatternInTwoDocuments_DrawnPerDocument**: the same pattern in two documents (two
caches) is drawn into each. This scenario is tested by
`PdfTilingPattern_DrawCallback_SamePatternInTwoDocuments_DrawnPerDocument`.

**PdfTilingPattern_DrawCallback_UsesOwnPattern_ThrowsInvalidOperationException** (error path): a cell that fills with
its own pattern, and two patterns that fill with each other, are refused every time and nothing is written or cached (a
cell that drew something first leaves nothing live either).
This scenario is tested by `PdfTilingPattern_DrawCallback_UsesOwnPattern_ThrowsInvalidOperationException`.

**PdfTilingPattern_DrawCallback_FinishesBuilder_IsAccepted**: a callback that calls `Finish` itself yields the pattern
with the content it drew. This scenario is tested by `PdfTilingPattern_DrawCallback_FinishesBuilder_IsAccepted`.

**PdfTilingPattern_DrawCallback_LeavesStateOpenOrThrows_PropagatesAndWritesNothing** (error path): a callback that
leaves a saved state open is refused, and a callback that throws propagates its exception; the builder stays usable and
no object or resource is added. This scenario is tested by
`PdfTilingPattern_DrawCallback_LeavesStateOpenOrThrows_PropagatesAndWritesNothing`.

**PdfTilingPattern_DrawCallback_DrawsThenThrows_DiscardsWhatItAdded** (error path): a cell that draws an image and a
shading and then throws propagates its exception, and every object it added is discarded (the numbers stay used), no
pattern resource is registered, and the builder still draws. This scenario is tested by
`PdfTilingPattern_DrawCallback_DrawsThenThrows_DiscardsWhatItAdded`.

**PdfTilingPattern_DrawCallback_TagInsideCallback_ThrowsInvalidOperationException** (error path): a cell that calls
`Tag` on a document with a structure builder is refused. This scenario is tested by
`PdfTilingPattern_DrawCallback_TagInsideCallback_ThrowsInvalidOperationException`.
