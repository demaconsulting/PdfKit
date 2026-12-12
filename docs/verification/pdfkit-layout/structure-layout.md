## StructureLayout

### Verification Approach

`StructureLayout` is verified with unit tests in `StructureLayoutTests.cs`. Tagged pages are built with the PdfKitCore
content builder (marked content with MCIDs, artifacts, and drawn images) and an adapted structure builder that adds the
structure elements through the PdfKitCore object model; they are saved, reopened, and read with
`PdfLogicalStructure.Read` with artifacts included, the unit's documented PdfKitCore dependency. Grouping, figure
detection, and ordering come from the real geometric units of PdfKitLayout, also documented dependencies. Nothing is
mocked.

### Test Environment

N/A - standard test environment; the tagged pages are built in memory.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A cancelled token, given before or while the unit runs, ends it with `OperationCanceledException`; the structure
  layout also knows the pages of each indirect element and reports the letter limit.
- Paragraph-like elements give one block in logical line order; containers give blocks per run of their own text; a
  cell holding paragraphs gives the paragraphs.
- Figures carry their image, alternate description, text, and letters; images under other elements become figures;
  images are left out when not included.
- Items carry standard types (role-mapped), heading levels, and elements, follow the logical order, and hold only the
  content of their page.
- Missed content is appended in geometric order; artifacts become decorations or missed content; the letter limit
  keeps the first letters in content order and flags the page.
- Results are deterministic, and invalid arguments are rejected.
- Tables and lists become regions that group the page's items by their structure elements, with the setting off none
  are built, and tables nested deeper than the limit stay plain content (the system tests of the library verify rows,
  spans, headers, pages, and nesting through the analyzer).

### Test Scenarios

**StructureLayout_Layout_ParagraphWithInlineSpan_OneBlockInLogicalOrder**: a `P` whose text is drawn below the text of
its `Span` child gives one `P` block reading "Logical start" then "comes after". This scenario is tested by
`StructureLayout_Layout_ParagraphWithInlineSpan_OneBlockInLogicalOrder`.

**StructureLayout_Layout_CellWithParagraphs_ParagraphBlocks**: a `TD` holding two `P` elements gives two `P` blocks.
This scenario is tested by `StructureLayout_Layout_CellWithParagraphs_ParagraphBlocks`.

**StructureLayout_Layout_ContainerText_RunsWithContainerType**: a `Div` with text, a child `P`, and more text gives
`Div`, `P`, `Div` blocks. This scenario is tested by `StructureLayout_Layout_ContainerText_RunsWithContainerType`.

**StructureLayout_Layout_FiguresAndImages_FiguresWithDescriptions**: a `Figure` with an image, a label, and an
alternate description gives a figure with all three, its four letters, and the image bounds; an icon inside a `P`
gives a `P` figure after the block with the same element; without images the figure keeps only its label. This
scenario is tested by `StructureLayout_Layout_FiguresAndImages_FiguresWithDescriptions`.

**StructureLayout_Layout_ImagesInSeparateFigures_DistinctPageWideKeys**: two `Figure` elements that each hold one image
and share a slot (no letters) give two figures with distinct content keys, ranks 0 and 1 in drawing order. This scenario
is tested by `StructureLayout_Layout_ImagesInSeparateFigures_DistinctPageWideKeys`.

**StructureLayout_Layout_Types_StandardTypeHeadingLevelAndElement**: a custom type role-mapped to `H2` gives `H2`,
heading level 2, and the element of type `Heading`; an unknown type keeps its own type and is a container. This
scenario is tested by `StructureLayout_Layout_Types_StandardTypeHeadingLevelAndElement`.

**StructureLayout_Layout_ContentDrawnBackwards_LogicalOrder**: three paragraphs listed A, B, C and drawn C, B, A are
read A, B, C with content indexes 2, 1, 0. This scenario is tested by
`StructureLayout_Layout_ContentDrawnBackwards_LogicalOrder`.

**StructureLayout_Layout_UnreferencedContent_AppendedInGeometricOrder**: untagged text in two columns (drawn right
first) and an untagged image under the left column follow the tagged paragraph as left column, image, right column,
without structure types. This scenario is tested by
`StructureLayout_Layout_UnreferencedContent_AppendedInGeometricOrder`.

**StructureLayout_Layout_Artifacts_DecorationsOrMissedContent**: a header artifact is a header decoration when
artifacts are honored and a block after the body otherwise. This scenario is tested by
`StructureLayout_Layout_Artifacts_DecorationsOrMissedContent`.

**StructureLayout_Layout_ElementAcrossPages_ContentOfEachPage**: a `P` continued from page one to page two gives its
first part on page one and its second part (before the page's heading) on page two, with the same element. This
scenario is tested by `StructureLayout_Layout_ElementAcrossPages_ContentOfEachPage`.

**StructureLayout_Layout_LetterLimit_FirstLettersKeptAndFlagged**: with a limit of 12 letters, the first 12 letters in
content order are kept ("ba" of the paragraph listed first and the whole other paragraph) and the page is truncated.
This scenario is tested by `StructureLayout_Layout_LetterLimit_FirstLettersKeptAndFlagged`.

**StructureLayout_InContentOrder_ShuffledLetters_ContentOrder**: shuffled letters with a duplicate are put back into
extraction order, each once; location paths compare element by element, a prefix first. This scenario is tested by
`StructureLayout_InContentOrder_ShuffledLetters_ContentOrder`.

**StructureLayout_InContentOrder_CancelledToken_ThrowsOperationCanceled**: a large list of letters is put in content
order with a cancelled token (throws), and with a list that cancels a source at its 300th letter (throws after about
512 letters, long before the end). This scenario is tested by
`StructureLayout_InContentOrder_CancelledToken_ThrowsOperationCanceled`.

**StructureLayout_Layout_SamePageTwice_IdenticalItems**: laying out the tagged article twice gives identical items and
decorations. This scenario is tested by `StructureLayout_Layout_SamePageTwice_IdenticalItems`.

**StructureLayout_Layout_InvalidArguments_Throws**: null roots, root entries, settings, page, or logical page throw
`ArgumentNullException`; the logical page of another page throws `ArgumentException`; an empty page gives no items.
This scenario is tested by `StructureLayout_Layout_InvalidArguments_Throws`.

**StructureLayout_Layout_CancelledToken_ThrowsOperationCanceled**: a cancelled token makes the constructor and `Layout`
throw `OperationCanceledException`; a list of roots that cancels a source at its first read makes the constructor throw;
a token that is not cancelled lays the page out. This scenario is tested by
`StructureLayout_Layout_CancelledToken_ThrowsOperationCanceled`.

**StructureLayout_PagesOf_ElementObjects_PagesWithContent**: in a two-page document each of two elements reports its own
page, an element without content and an unknown object report none, and a letter limit of 5 marks the first page as
truncated with `IsLetterLimitReached`. This scenario is tested by
`StructureLayout_PagesOf_ElementObjects_PagesWithContent`.

**StructureLayout_Layout_Regions_TableAndListGroupItems_OffBySetting**: a table of one row with two cells and a list of
one item with a label and a body give a table region (one row of the cells "Left" and "Right") and a list region (one
item with label "1." and body "Item") whose first items are 0 and 2; with the setting off no region is built and the
items are the same. This scenario is tested by `StructureLayout_Layout_Regions_TableAndListGroupItems_OffBySetting`.

**StructureLayout_Layout_Regions_DeepTableNesting_CutAtLimit**: tables nested twelve levels deep in table cells give
regions nested exactly the documented eight levels, below which the text is plain content, and the text is still one
item. This scenario is tested by `StructureLayout_Layout_Regions_DeepTableNesting_CutAtLimit`.

**StructureLayout_Layout_Regions_TableWithEmptyRow_RowCountAndIndexExclude** (boundary): a table of three rows whose
middle row has a cell without any content reports two rows with the indexes 0 and 1 and a row count of 2. This scenario
is tested by `StructureLayout_Layout_Regions_TableWithEmptyRow_RowCountAndIndexExclude`.

**StructureLayout_Layout_Regions_TableSpansHeadersAndSections_GridAndFlags**: a table with a head row of two header
cells, a body cell that spans two rows by its attributes, and a cell that spans two columns gives four rows of two
columns in their sections with the head row flagged, the next row's cell pushed to column 1 by the tall cell, and the
spans reported. This scenario is tested by `StructureLayout_Layout_Regions_TableSpansHeadersAndSections_GridAndFlags`.

**StructureLayout_Layout_Regions_TableAcrossPages_RowIndexesInWholeTable**: a table with two rows on the first page and
one on the second is reported on each page with that page's rows numbered 0 and 1 and 2, a row count of 3 on both, the
same structure element, and the page range 0 to 1. This scenario is tested by
`StructureLayout_Layout_Regions_TableAcrossPages_RowIndexesInWholeTable`.

**StructureLayout_Layout_Regions_NestedList_LabelsBodiesAndNestedRegion**: a list of two items with labels and bodies,
the second holding a nested list of one item in its body, gives the two items with their label and body texts and the
nested list as a region of the second item, whose text is not part of that item's body. This scenario is tested by
`StructureLayout_Layout_Regions_NestedList_LabelsBodiesAndNestedRegion`.
