### PdfStructureTree

#### Verification Approach

The `PdfStructureTree` unit is verified with unit tests in `Structure/PdfStructureTreeTests.cs`. Tagged documents are
written by hand with the `TaggedTestFile` helper, so every structure entry is visible in the test, and opened with the
*Document* subsystem; the reverse lookups of letters use the *Extraction* subsystem's text extractor. These are the
unit's documented dependencies. Hostile trees (10,000 levels deep) are small hand-written files; the node budget is
proven with small limits through the options.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Untagged documents read as an empty, unusable tree; the mark information flags are read.
- Elements are read in order with parents, positions, and depths, from arrays and single kids, and enumerated in tree
  order.
- Identifiers are found through the ID tree; page, form, annotation, and letter content through the parent tree;
  missing or malformed parent trees give nothing; a parent tree cut by the node limit is reported.
- The usability verdict holds for good, suspect, empty, and truncated trees.
- Cycles, shared elements, deep nesting, node budgets, and damaged kids are cut, skipped, and reported with their kind.
- Invalid arguments and a disposed document are refused.
- A cancelled token stops the read with `OperationCanceledException`.

#### Test Scenarios

**PdfStructureTree_Read_UntaggedDocument_NotPresentNotUsable**: a document without structure reads as not present,
not tagged, not usable, without elements or issues; lookups find nothing; `/P` is still standard. This scenario is
tested by `PdfStructureTree_Read_UntaggedDocument_NotPresentNotUsable`.

**PdfStructureTree_Read_MarkInfo_FlagsRead**: all three flags true are read and the document is tagged; a `/Marked`
string reads as false. This scenario is tested by `PdfStructureTree_Read_MarkInfo_FlagsRead`.

**PdfStructureTree_Read_NestedElements_KidsInOrder**: `Document [H1, P [MCID, Span], P]` gives the kids in order with
parents, positions, depths, five elements, four content references, the next parent tree key, the tree order, and the
description `/Document (Document) 101 0 R`. This scenario is tested by
`PdfStructureTree_Read_NestedElements_KidsInOrder`.

**PdfStructureTree_Read_SingleKidNotArray_Read**: single kids written as a reference, a direct dictionary, and an
integer are read. This scenario is tested by `PdfStructureTree_Read_SingleKidNotArray_Read`.

**PdfStructureTree_FindById_IdTree_FindsElement**: identifiers in an ID tree with kids are found as text and bytes; an
unknown one is not. This scenario is tested by `PdfStructureTree_FindById_IdTree_FindsElement`. Non-ASCII identifiers
written by the structure builder are found by the string, which
`PdfStructureBuilder_IdTree_NonAsciiIdentifier_FoundByStringThroughTreeReader` verifies together with the builder.

**PdfStructureTree_FindElement_ParentTree_PageFormAndAnnotation**: page MCIDs 0 and 1, a form's MCID 0, an annotation,
and the first and last extracted letters find their elements; an MCID beyond the array and a negative one find
nothing. This scenario is tested by `PdfStructureTree_FindElement_ParentTree_PageFormAndAnnotation`.

**PdfStructureTree_FindElement_MissingParentTree_ReturnsNull** (error path): without a parent tree, and with an
element where an array is expected and an array where an element is expected, nothing is found. This scenario is
tested by `PdfStructureTree_FindElement_MissingParentTree_ReturnsNull`.

**PdfStructureTree_FindElement_ParentTreeOverNodeLimit_Reported** (boundary): a parent tree of 1,003 pairs read with
a limit of 9 nodes (exactly the tree's kids, so the tree is not truncated) still answers the page's lookups, and one
node limit issue naming the parent tree is already among the issues after the read, and stays the one issue when the
lookups run; with the
default limit nothing is reported. This scenario is tested by
`PdfStructureTree_FindElement_ParentTreeOverNodeLimit_Reported`.

**PdfStructureTree_FindElement_ParentTreeOverDepthLimit_ReportedAsDepthLimit** (boundary): a parent tree whose leaf lies
33 levels below the root, read with the default limits, gives one issue of source `ParentTreeDepthExceeded` (a
`LimitReached` issue named `ParentTreeDepth` with the value 32 and the code `limit.nesting-depth`) that does not
mention entries, and the leaf's pair is not read. This scenario is tested by
`PdfStructureTree_FindElement_ParentTreeOverDepthLimit_ReportedAsDepthLimit`.

**PdfStructureTree_IsUsable_SuspectsNoReferencesTruncated_False**: a good tree is usable; with `/Suspects true`,
without content references, or read with one node it is not. This scenario is tested by
`PdfStructureTree_IsUsable_SuspectsNoReferencesTruncated_False`.

**PdfStructureTree_Read_CyclicElement_ReportedAndTerminates** (error path): a `Div` listing its parent and itself gives
two cycle issues and three elements. This scenario is tested by
`PdfStructureTree_Read_CyclicElement_ReportedAndTerminates`.

**PdfStructureTree_Read_SharedElement_ListedOnce** (error path): a `P` listed by two `Div`s is read under the first
with one issue naming it. This scenario is tested by `PdfStructureTree_Read_SharedElement_ListedOnce`.

**PdfStructureTree_Read_DeepNesting_DepthLimitTruncates** (boundary): 10,000 nested elements read as 256 (and as 3
with a limit of 3), one depth issue, truncated. This scenario is tested by
`PdfStructureTree_Read_DeepNesting_DepthLimitTruncates`.

**PdfStructureTree_Read_NodeLimit_Truncates** (boundary): four nodes read three elements and one MCID with one limit
issue; the default read has eleven elements and ten references; the defaults are 1,048,576 and 256. This scenario is
tested by `PdfStructureTree_Read_NodeLimit_Truncates`.

**PdfStructureTree_Read_DamagedKids_SkippedAndReported** (error path): a string, a negative MCID, an MCR without MCID,
an MCR with a `/Stm` that is not a stream, an OBJR without object, an unknown dictionary, and an object that cannot be
loaded are seven invalid kids (the last also unresolved); a `StructElem` without `/S` is read as `/NonStruct`; an MCR
with a `/Pg` that is not a page gives two page issues; the last good MCID is read. This scenario is tested by
`PdfStructureTree_Read_DamagedKids_SkippedAndReported`.

**PdfStructureTree_Read_InvalidArguments_Throw** (error path): null arguments, limits of 0, and a disposed document
throw the documented exceptions. This scenario is tested by `PdfStructureTree_Read_InvalidArguments_Throw`.

**PdfStructureTree_Read_PreCancelledToken_Throws** (error path): with a token that is already cancelled, `Read` throws
`OperationCanceledException`, and with a token that is not cancelled it reads the tree. This scenario is tested by
`PdfStructureTree_Read_PreCancelledToken_Throws`.
