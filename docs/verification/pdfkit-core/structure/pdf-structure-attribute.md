### PdfStructureAttribute

#### Verification Approach

The `PdfStructureAttribute` unit is verified with unit tests in `Structure/PdfStructureAttributeTests.cs`. Attributes
are created by reading hand-written tagged documents (`TaggedTestFile`) with `PdfStructureTree`, their only producer;
documents are opened with the *Document* subsystem. Nothing is mocked. The hostile classes are small hand-written
files (1,000 classes sharing one array of 10,000 references to one attribute object with 10,000 extra keys, and one
class named 100,000 times); the test asserts results, never timing.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Own attribute objects are read from dictionaries, streams, and arrays with revisions, with owners and namespaces.
- Classes follow the own attributes, are shared between elements, and drop revision numbers from the class names.
- Class attribute objects count against the node limit, a class named again adds its attribute objects once, and
  attribute objects with many keys do not multiply the class index.
- Header cell identifier entries of `/Headers` count against the node limit (once per array object); a cut list is
  kept and the cut is reported as a node limit issue with the tree truncated.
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

**PdfStructureAttribute_Read_HostileSharedClasses_Bounded** (boundary): an element naming 1,000 classes that share one
array of 10,000 references to one attribute object with 10,000 extra keys is cut by the default node limit (truncated,
a node limit issue, the following element not read), yet keeps the first class's `/RowSpan 2` and finds a key beyond
the standard ones; a class used by no element is read on request after the walk; an element naming a class of 10
attribute objects 100,000 times keeps the 100,000 names but lists the 10 objects once. This scenario is tested by
`PdfStructureAttribute_Read_HostileSharedClasses_Bounded`.

**PdfStructureAttribute_Read_LongHeaders_ChargedToNodeLimit** (boundary): a table cell whose `/Headers` names 100
header cells, followed by a paragraph, read with a node limit of 10 keeps the first 8 identifiers (the cell and its
attribute object cost 2), is truncated with one node limit issue, and does not read the paragraph; the default limit
reads all 100 identifiers and both elements untruncated. This scenario is tested by
`PdfStructureAttribute_Read_LongHeaders_ChargedToNodeLimit`.
