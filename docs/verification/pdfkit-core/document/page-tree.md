### PageTree

#### Verification Approach

The `PageTree` unit is verified with unit tests in `Document/PageTreeTests.cs`. Page trees are built in memory and
their indirect objects supplied by the `TestObjectResolver` double, so the walk is tested without the parser or the
object store. `PdfPage` and `PdfRectangle`, which the walk creates, are real.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Pages come out in document order with their positions and identifiers, including untyped and direct nodes.
- Each inheritable attribute comes from the nearest ancestor; defaults apply when none defines it; the crop box is
  limited to the media box.
- Rotations are normalized, and invalid rotations read as 0.
- Each page records its ancestors with their identifiers (null for a direct node) and the crop box before limiting.
- Invalid attributes and kids are ignored; cycles and repeated kids end the walk without repeating pages.
- A tree at the depth limit is walked; a deeper tree, a missing root, and null arguments are refused.
- A tree within the limit is refused when the stack is nearly exhausted.
- The tolerant walk never throws for a damaged tree: it reports revisited nodes, skipped kids (once per parent, with
  counts), pruned branches (depth and stack), and a missing root or one that cannot be loaded, caps its issues, reads
  an intact tree
  exactly like the strict walk, and rejects null arguments.

#### Test Scenarios

**PageTree_Build_NestedTree_ListsPagesInDocumentOrder**: four pages across two levels are listed in order with their
object numbers. This scenario is tested by `PageTree_Build_NestedTree_ListsPagesInDocumentOrder`.

**PageTree_Build_InheritableAttributes_UsesNearestAncestor**: media box and rotation from the inner node, crop box and
resources from the root unless the page overrides them. This scenario is tested by
`PageTree_Build_InheritableAttributes_UsesNearestAncestor`.

**PageTree_Build_NoAttributes_UsesDefaults** (boundary): US Letter, the media box as crop box, rotation 0, and empty
resources. This scenario is tested by `PageTree_Build_NoAttributes_UsesDefaults`.

**PageTree_Build_CropBoxBeyondMediaBox_LimitsToMediaBox** (boundary): an overlapping crop box is cut to the overlap,
and a crop box outside the media box is replaced by it. This scenario is tested by
`PageTree_Build_CropBoxBeyondMediaBox_LimitsToMediaBox`.

**PageTree_Build_RotationValues_NormalizesRotation** (boundary): 0, 90, -90, 450, -720, 45, 90.5, and 10^12 give 0,
90, 270, 90, 0, 0, 0, and 0. This scenario is tested by `PageTree_Build_RotationValues_NormalizesRotation`.

**PageTree_Build_InvalidAttributes_UsesInheritedValues** (error path): a three-number media box, a crop box with a
name, a name rotation, and array resources fall back to the root's values. This scenario is tested by
`PageTree_Build_InvalidAttributes_UsesInheritedValues`.

**PageTree_Build_UntypedAndDirectNodes_ClassifiedByKids**: untyped nodes with kids are walked, an untyped direct
dictionary without kids is a page without an identifier. This scenario is tested by
`PageTree_Build_UntypedAndDirectNodes_ClassifiedByKids`.

**PageTree_Build_InvalidKids_AreSkipped** (error path): a number, a dangling reference, null, and a node whose `/Kids`
is a name contribute no pages. This scenario is tested by `PageTree_Build_InvalidKids_AreSkipped`.

**PageTree_Build_CycleAndRepeatedKids_VisitsEachNodeOnce** (error path): a node listing itself, its parent, and a page
already listed gives the page once, within the timeout. This scenario is tested by
`PageTree_Build_CycleAndRepeatedKids_VisitsEachNodeOnce`.

**PageTree_Build_DepthAtLimit_ListsPage** (boundary): a page 64 levels below the root is found. This scenario is
tested by `PageTree_Build_DepthAtLimit_ListsPage`.

**PageTree_Build_DepthBeyondLimit_ThrowsPdfFormatException** (error path): a page 65 levels below the root is
refused. This scenario is tested by `PageTree_Build_DepthBeyondLimit_ThrowsPdfFormatException`.

**PageTree_Build_StackNearlyExhausted_ThrowsPdfFormatException** (boundary): a two-level tree walked with the stack
nearly exhausted is refused with a `PdfFormatException` marked as a refusal. This scenario is tested by
`PageTree_Build_StackNearlyExhausted_ThrowsPdfFormatException`.

**PageTree_Build_MissingRoot_ThrowsPdfFormatException** (error path): a catalog without `/Pages` and one whose
`/Pages` is a number are refused. This scenario is tested by `PageTree_Build_MissingRoot_ThrowsPdfFormatException`.

**PageTree_Build_NullArgument_ThrowsArgumentNullException** (error path): both arguments are required. This scenario
is tested by `PageTree_Build_NullArgument_ThrowsArgumentNullException`.

**PageTree_Build_NestedTree_RecordsAncestry**: a page under the root records the root; a page under node 20 and a
direct node records all three with identifiers 1, 20, and null; after its media box shrinks to 100 by 100, the
inherited root crop box is limited to the new media box. This scenario is tested by
`PageTree_Build_NestedTree_RecordsAncestry`.

**PageTree_BuildTolerant_Cycle_RecordsPageTreeCycle** (error path): a node listing itself, the root, and a page
already listed gives the page once and three `PageTreeCycle` issues naming the repeated nodes and, for the first, the
enclosing node, within the timeout. This scenario is tested by `PageTree_BuildTolerant_Cycle_RecordsPageTreeCycle`.

**PageTree_BuildTolerant_NonDictionaryKid_RecordsSkippedNode** (error path): a number, a dangling reference, and a null
kid give one `SkippedPageTreeNode` issue for the root with `Count` 3 and the context counts; a node whose `/Kids` is a
name is not an issue. This scenario is tested by `PageTree_BuildTolerant_NonDictionaryKid_RecordsSkippedNode`.

**PageTree_BuildTolerant_LoadFailureKid_RecordsSkippedNode** (error path): a kid that leads into a reference cycle is
counted as failing to load and the next page is still found. This scenario is tested by
`PageTree_BuildTolerant_LoadFailureKid_RecordsSkippedNode`.

**PageTree_BuildTolerant_UnreadableAttribute_KeepsPageWithInheritedValue** (error path): a page whose `/MediaBox`,
`/CropBox`, `/Rotate`, and `/Resources` lead into a reference cycle is kept with the root's values and gives four
`PageAccessFailure` issues, while the strict walk still throws. This scenario is tested by
`PageTree_BuildTolerant_UnreadableAttribute_KeepsPageWithInheritedValue`.

**PageTree_BuildTolerant_DepthBeyondLimit_PrunesAndRecordsLimit** (boundary): a page 65 levels below the root is not
listed and one `LimitReached` issue names `PageTreeDepth` and 64. This scenario is tested by
`PageTree_BuildTolerant_DepthBeyondLimit_PrunesAndRecordsLimit`.

**PageTree_BuildTolerant_StackNearlyExhausted_PrunesAndRecordsLimit** (boundary): a two-level tree walked with the
stack nearly exhausted is pruned at the root with the limit recorded and nothing thrown. This scenario is tested by
`PageTree_BuildTolerant_StackNearlyExhausted_PrunesAndRecordsLimit`.

**PageTree_BuildTolerant_MissingRoot_RecordsPageAccessFailure** (error path): a catalog without `/Pages`, one whose
`/Pages` is a number, and one whose `/Pages` cannot be loaded each give no pages, one `PageAccessFailure` error, and
the `PagesNotRecoverable` error with no count. This scenario is tested by
`PageTree_BuildTolerant_MissingRoot_RecordsPageAccessFailure`.

**PageTree_BuildTolerant_DamagedTrees_MessagesReadCleanly**: the issue messages of a catalog without a root, a root that
cannot be loaded, a tree with a cycle, skipped kids, an unreadable attribute, a depth beyond the limit, and more issues
than the cap all start with a capital letter, end with a period, have no doubled space and no placeholder left in them,
and repeat no phrase of three words. This scenario is tested by
`PageTree_BuildTolerant_DamagedTrees_MessagesReadCleanly`.

**PageTree_BuildTolerant_ManyIssues_CappedWithLimitIssue** (boundary): a page listed 151 times gives 100 cycle issues
and an `IssueLimitReached` issue naming `PageTreeIssues`. This scenario is tested by
`PageTree_BuildTolerant_ManyIssues_CappedWithLimitIssue`.

**PageTree_BuildTolerant_ManyIssuesAndNoPage_StillRecordsPagesNotRecoverable** (boundary, error path): an empty node
listed 150 times gives 100 cycle issues, the `IssueLimitReached` issue, and then, last, the `PagesNotRecoverable` error,
which the cap does not drop. This scenario is tested by
`PageTree_BuildTolerant_ManyIssuesAndNoPage_StillRecordsPagesNotRecoverable`.

**PageTree_ReadDeclaredCount_ValidAndInvalidEntries_ReturnsCountOrNull** (boundary, error path): counts of 5, 0, and an
indirect 7 are returned; an absent entry, -1, 1.5, `long.MaxValue`, and a reference cycle give null; a null root is an
`ArgumentNullException`. This scenario is tested by
`PageTree_ReadDeclaredCount_ValidAndInvalidEntries_ReturnsCountOrNull`.

**PageTree_BuildTolerant_IntactTree_SamePagesAndNoIssues**: an intact nested tree gives the same pages as the strict
walk and no issues. This scenario is tested by `PageTree_BuildTolerant_IntactTree_SamePagesAndNoIssues`.

**PageTree_BuildTolerant_NullArgument_ThrowsArgumentNullException** (error path): the catalog, the resolver, and the
issue list are required. This scenario is tested by `PageTree_BuildTolerant_NullArgument_ThrowsArgumentNullException`.
