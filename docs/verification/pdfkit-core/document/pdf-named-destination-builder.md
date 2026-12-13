### PdfNamedDestinationBuilder

#### Verification Approach

The `PdfNamedDestinationBuilder` unit is verified with unit tests in `Document/PdfNamedDestinationBuilderTests.cs`. Each
test creates a document with `PdfDocument.Create` (through the `AnnotationTestFile` helper), registers names through the
public builder, and checks the result with the independent readers of a reopened document: link annotations read with
`PdfPage.GetAnnotations` (which resolve named destinations through the document's name tree), the outline reader, and
the raw name tree dictionaries for the shape of the tree. The merge tests save a file, reopen it, and register further
names in a full save and in an incremental update. The link method is verified in `Document/PdfPageLinkTests.cs` with
the `PdfPage` unit. The tree writing itself is verified with the `TreeWriter` unit. Nothing is mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Registered names, including one that needs UTF-16, are found by links and outline items with the page and view they
  were registered with, before and after saving, and are written in ascending byte order.
- More names than fit one node are written as a balanced tree of nodes of at most 32 names with limits, and every name
  is found again.
- Names are merged with those of a saved file in a full save and in an incremental update that keeps the original bytes,
  a replaced name takes its new destination, and the other entries of the names dictionary survive.
- Saving again after more names were registered adds no node objects.
- Duplicate names, empty, missing, and too long names, named destinations used as values, and pages of other documents
  are refused; a builder without names writes nothing.

#### Test Scenarios

**PdfNamedDestinationBuilder_Add_FewNames_ResolvedByLinksAndOutlineAfterRoundTrip**: a link is added before its name is
registered; three names (one with a UTF-16 name) are registered out of order; the link resolves to page 2 with the
registered position and magnification both in the same document and after saving, an outline item with the UTF-16 name
resolves to page 3 with a fit-width view, and the three keys are in ascending byte order. This scenario is tested by
`PdfNamedDestinationBuilder_Add_FewNames_ResolvedByLinksAndOutlineAfterRoundTrip`.

**PdfNamedDestinationBuilder_Add_ManyNames_BalancedTreeAllFound** (boundary): 1,100 names give a root of kids without
limits, an intermediate node and a leaf with limits, a leaf of 32 names, and every name found by the document's lookup,
while an absent name is not found. This scenario is tested by
`PdfNamedDestinationBuilder_Add_ManyNames_BalancedTreeAllFound`.

**PdfNamedDestinationBuilder_Complete_ExistingNames_MergedInFullAndIncrementalSaves**: a saved file with the names
`alpha` and `beta` and a `/JavaScript` entry gets `gamma` and a replacement of `beta`, in a full save and in an
incremental update; both results resolve the three names to pages `0 1 1`, keep the other entry, and the update starts
with the original bytes. This scenario is tested by
`PdfNamedDestinationBuilder_Complete_ExistingNames_MergedInFullAndIncrementalSaves`.

**PdfNamedDestinationBuilder_Complete_SavedAgain_ReusesTreeObjects**: 100 names are saved, one more is registered and
the document is saved again; the next object number moved only by the probe object, so no node was added, and the new
name is found in the second file. This scenario is tested by
`PdfNamedDestinationBuilder_Complete_SavedAgain_ReusesTreeObjects`.

**PdfNamedDestinationBuilder_Complete_SavedRepeatedly_EachNameListedOnce**: a name is registered in a saved document and
saved, then a second name is registered, the first replaced with `Set`, and the document saved again, in a full and an
incremental variant; the name tree has three keys (six array entries), and the names resolve to pages `0 1 0`. This
scenario is tested by `PdfNamedDestinationBuilder_Complete_SavedRepeatedly_EachNameListedOnce`.

**PdfNamedDestinationBuilder_Add_InvalidArguments_Throw** (error path): a name registered twice (also when it is in the
document's tree), a null, empty, and 4,097-character name, a null destination, a named destination as a value, and a
page of another document are refused; `Set` replaces; the builder of a disposed document throws
`ObjectDisposedException`. This scenario is tested by `PdfNamedDestinationBuilder_Add_InvalidArguments_Throw`.

**PdfNamedDestinationBuilder_Complete_NoNames_WritesNothing** (boundary): a builder that is obtained and never used, a
lookup, and a save leave the catalog without a names dictionary. This scenario is tested by
`PdfNamedDestinationBuilder_Complete_NoNames_WritesNothing`.

**PdfNamedDestinationBuilder_Complete_FailedMerge_RetriedByNextSave** (error path): a name is registered over an
existing tree with more pairs than the reader follows; the save throws `InvalidOperationException`, and after the tree
is removed the next save writes the name. This scenario is tested by
`PdfNamedDestinationBuilder_Complete_FailedMerge_RetriedByNextSave`.

**PdfNamedDestinationBuilder_Set_DisposedDocument_Throws** (error path): `Set` on a builder of a disposed document
throws `ObjectDisposedException` and registers nothing. This scenario is tested by
`PdfNamedDestinationBuilder_Set_DisposedDocument_Throws`.
