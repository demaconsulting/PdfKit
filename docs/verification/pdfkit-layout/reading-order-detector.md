## ReadingOrderDetector

### Verification Approach

`ReadingOrderDetector` is verified with unit tests in `ReadingOrderDetectorTests.cs`. Reading order is tested on
synthetic pages built with the PdfKitCore content builder — text and real images drawn with `DrawImage` — saved,
reopened, extracted with the PdfKitCore text and image extractors, segmented into blocks by the BlockSegmenter unit,
and turned into figures by the FigureDetector unit, all documented dependencies. Interval relations, cycles, the item
limit, and the reading frame are also tested on regions and glyphs stated directly. Nothing is mocked.

### Test Environment

N/A - standard test environment; the synthetic pages are built in memory.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A cancelled token, given before or while items are ordered, ends the ordering with `OperationCanceledException`.
- Every pair of intervals gets exactly one of the thirteen relations, inverse-consistent.
- Single-, two-, and three-column pages and banded pages with full-width titles, paragraphs, and figures are read in
  the expected order whatever the content order; images are read by their position among the text.
- Content order breaks ties only; cycles complete deterministically; pages beyond the item limit are ordered
  approximately and flagged; rotated pages are read in their text frame.
- Invalid options are rejected naming the option.

### Test Scenarios

**IntervalRelations_Of_AllThirteenCases_ExactlyOne**: one pair per relation with a tolerance of 1 gives that relation,
and the swapped pair its inverse; the thirteen cases cover thirteen distinct relations. This scenario is tested by
`IntervalRelations_Of_AllThirteenCases_ExactlyOne`.

**IntervalRelations_Of_ManyPairs_InverseConsistent**: 5000 pairs on a coarse grid with tolerances from 0 to 1.5 are
inverse-consistent; NaN ends and tolerance and reversed ends are handled; the before and apart predicates hold as
specified. This scenario is tested by `IntervalRelations_Of_ManyPairs_InverseConsistent`.

**ReadingOrderDetector_Order_SingleColumn_TopToBottom**: three paragraphs drawn bottom first are read top to bottom with
reading indexes 0 to 2 and content indexes 2 to 0, not approximate. This scenario is tested by
`ReadingOrderDetector_Order_SingleColumn_TopToBottom`.

**ReadingOrderDetector_Order_TwoColumns_ColumnByColumn**: two columns of two paragraphs, the right column drawn first,
are read A1, A2, B1, B2. This scenario is tested by `ReadingOrderDetector_Order_TwoColumns_ColumnByColumn`.

**ReadingOrderDetector_Order_ThreeColumns_ColumnByColumn**: three columns of two paragraphs drawn row by row are read
column by column. This scenario is tested by `ReadingOrderDetector_Order_ThreeColumns_ColumnByColumn`.

**ReadingOrderDetector_Order_TitleColumnsAndFullWidthMiddle_BandsInOrder**: a title, two columns, a full-width middle
paragraph, and two more columns drawn in a scrambled order are read title, A1, B1, middle, A2, B2. This scenario is
tested by `ReadingOrderDetector_Order_TitleColumnsAndFullWidthMiddle_BandsInOrder`.

**ReadingOrderDetector_Order_SameLayoutDifferentContentOrder_SameOrder**: the banded page drawn in two content orders
gives the same reading order. This scenario is tested by
`ReadingOrderDetector_Order_SameLayoutDifferentContentOrder_SameOrder`.

**ReadingOrderDetector_Order_UnrelatedItems_ContentOrderBreaksTies**: two equal regions are read in content order. This
scenario is tested by `ReadingOrderDetector_Order_UnrelatedItems_ContentOrderBreaksTies`.

**ReadingOrderDetector_Order_CycleOfFour_CompletesDeterministically**: four regions whose relations form the cycle A, B,
C, D are read A, B, C, D in both input orders. This scenario is tested by
`ReadingOrderDetector_Order_CycleOfFour_CompletesDeterministically`.

**ReadingOrderDetector_Order_ManyItems_ApproximateAndFlagged**: four regions in two rows with a limit of two items are
read by rows, each left to right, numbered, and flagged approximate. This scenario is tested by
`ReadingOrderDetector_Order_ManyItems_ApproximateAndFlagged`.

**ReadingOrderDetector_Order_RotatedPage_ReadsInTextFrame**: two paragraphs of text running down the page have a
reading frame of 90 degrees and are read in their line progression, the first paragraph (rightmost) first. This
scenario is tested by `ReadingOrderDetector_Order_RotatedPage_ReadsInTextFrame`.

**ReadingOrderDetector_Order_ImageBetweenParagraphs_FigureBetween**: an image between two paragraphs, drawn last, is
read between them as a figure item. This scenario is tested by
`ReadingOrderDetector_Order_ImageBetweenParagraphs_FigureBetween`.

**ReadingOrderDetector_Order_ImageInSecondColumn_ReadWithItsColumn**: an image at the top of the right column, drawn
last, is read after the left column and before the paragraph below it. This scenario is tested by
`ReadingOrderDetector_Order_ImageInSecondColumn_ReadWithItsColumn`.

**ReadingOrderDetector_Order_FullWidthFigureBetweenColumnBands_SeparatesBands**: a full-width image between two bands
of two columns, drawn between the bands with the lower band first, is read after the upper band and before the lower
band. This scenario is tested by `ReadingOrderDetector_Order_FullWidthFigureBetweenColumnBands_SeparatesBands`.

**ReadingOrderDetector_Order_LabelOnFigure_NoCycleContentOrder**: a label drawn on an image between two paragraphs is
read right after the figure, the paragraphs around them in place. This scenario is tested by
`ReadingOrderDetector_Order_LabelOnFigure_NoCycleContentOrder`.

**ReadingOrderDetector_Order_DecorativeAndBackgroundImages_Ignored**: a full-page background and two bullets beside two
columns give no figure and the columns are read left first. This scenario is tested by
`ReadingOrderDetector_Order_DecorativeAndBackgroundImages_Ignored`.

**ReadingOrderDetector_Order_InvalidOptions_Throws**: a tolerance of 0 and a graph item limit of 0 throw naming the
option; null arguments and entries throw; no items give an empty order. This scenario is tested by
`ReadingOrderDetector_Order_InvalidOptions_Throws`.

**ReadingOrderDetector_Order_CancelledToken_ThrowsOperationCanceled**: three separate blocks are ordered with a
cancelled token (throws), and with a list that cancels a source at its second read (throws); a token that is not
cancelled reads them top to bottom and not approximately. This scenario is tested by
`ReadingOrderDetector_Order_CancelledToken_ThrowsOperationCanceled`.

**ReadingOrderDetector_Order_ApproximatePath_CancelledWhileSorting**: 2,000 regions at one place are ordered
approximately (item limit 2) with a cancelled token (throws), and with a list that cancels a source after the items are
measured, so during the sort (throws the cancellation itself, soon after); a token that is not cancelled gives the
approximate order by content key. This scenario is tested by
`ReadingOrderDetector_Order_ApproximatePath_CancelledWhileSorting`.
