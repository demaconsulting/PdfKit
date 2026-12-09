### PdfStructureAttribute

#### Verification Approach

The `PdfStructureAttribute` unit is verified with unit tests in `Structure/PdfStructureAttributeTests.cs`. Attributes
are created by reading hand-written tagged documents (`TaggedTestFile`) with `PdfStructureTree`, their only producer;
documents are opened with the *Document* subsystem. Nothing is mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Own attribute objects are read from dictionaries, streams, and arrays with revisions, with owners and namespaces.
- Classes follow the own attributes, are shared between elements, and drop revision numbers from the class names.
- Own attributes take precedence over class attributes; classes are searched in order.
- The typed table, list, and layout attributes give their values and defaults; malformed values use the defaults with
  one issue per element.

#### Test Scenarios

**PdfStructureAttribute_Read_DictionaryStreamAndArrayWithRevisions**: a `/Layout` dictionary, a `/Table` stream
(`/RowSpan 2`), and an array of a `/List` object with revision 3 and an `/NSO` object with its namespace. This scenario
is tested by `PdfStructureAttribute_Read_DictionaryStreamAndArrayWithRevisions`.

**PdfStructureAttribute_Read_ClassMap_ExpandedAfterOwn**: own attributes, then class `Cell`, then class `Wide`'s two
objects; an unknown class contributes nothing; the second element shares the class object; revision 0 for classes.
This scenario is tested by `PdfStructureAttribute_Read_ClassMap_ExpandedAfterOwn`.

**PdfStructureAttribute_GetAttribute_OwnTakesPrecedenceOverClass**: own `/RowSpan 4` over class `/RowSpan 2`, the
first class's `/ColSpan 5` over the second's `/ColSpan 9`, nothing for another owner; null arguments are refused. This
scenario is tested by `PdfStructureAttribute_GetAttribute_OwnTakesPrecedenceOverClass`.

**PdfStructureAttribute_Table_RowSpanColSpanHeadersScopeSummary**: a summary, scope `/Both`, spans 2 by 3 with headers
`h1` and `h2`, and the defaults of a bare cell. This scenario is tested by
`PdfStructureAttribute_Table_RowSpanColSpanHeadersScopeSummary`.

**PdfStructureAttribute_ListAndLayout_NumberingPlacementBBox**: `/Decimal` numbering, `/Block` placement with a
bounding box, and the defaults `/None` and `/Inline`. This scenario is tested by
`PdfStructureAttribute_ListAndLayout_NumberingPlacementBBox`.

**PdfStructureAttribute_Read_DamagedEntries_DefaultsAndIssue** (error path): a junk `/A` entry and a string class entry
are skipped and reported; spans of 0 and a string, a header that is not a string, an invalid scope, a numeric summary,
numbering, and placement, and a two-number box use the defaults (the valid header kept) with one issue naming them
all. This scenario is tested by `PdfStructureAttribute_Read_DamagedEntries_DefaultsAndIssue`.
