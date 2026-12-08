### PageEditor

#### Verification Approach

The `PageEditor` unit is verified with unit tests in `Document/PageEditorTests.cs`. Page trees are built in memory in
the `TrackingTestResolver` double, whose table holds the existing objects and whose real `ChangeTracker` holds the new
ones, as a document does. The page lists are produced by the real `PageTree` unit, a documented dependency, which is
also used to read the edited tree back; nothing is mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Inserted pages take the requested positions under the neighbor's parent, or the root of an empty tree, with their
  parent set and the counts updated.
- Removing the only page of an intermediate node prunes the node; removing the only page leaves an empty root.
- A page moved into another subtree keeps its effective media box, crop box, rotation, and resources (a reference
  stays a reference); a page moved within its parent gains no entries.
- Pages under a node that crops or rotates get their media box as crop box and no rotation.
- Correct counts are left unmodified and wrong ones rewritten.
- Positions outside the page list and pages or parents that are not indirect objects are refused before anything
  changes.

#### Test Scenarios

**PageEditor_InsertAt_Positions_InsertsInOrder**: new pages inserted at 0, 2, and 4 of a growing two-page tree take
those positions under the root, which counts five pages. This scenario is tested by
`PageEditor_InsertAt_Positions_InsertsInOrder`.

**PageEditor_InsertAt_EmptyTree_AddsToRoot** (boundary): a root without a kids array receives the page, which gets
empty resources and the root as parent. This scenario is tested by `PageEditor_InsertAt_EmptyTree_AddsToRoot`.

**PageEditor_InsertAt_ParentWithCropBoxAndRotation_AppliesDefaults**: a page appended under a root that crops and
rotates is neither cropped nor rotated, while the existing page keeps its rotation. This scenario is tested by
`PageEditor_InsertAt_ParentWithCropBoxAndRotation_AppliesDefaults`.

**PageEditor_FindInsertionPoint_InvalidPlaces_Throw** (error path): positions -1 and 3 of a two-page tree, and the
position of a page in a direct node, are refused. This scenario is tested by
`PageEditor_FindInsertionPoint_InvalidPlaces_Throw`.

**PageEditor_Remove_LastPageOfNode_PrunesNodeAndUpdatesCounts**: removing the only page of node 3 removes the node and
leaves a root counting two pages. This scenario is tested by
`PageEditor_Remove_LastPageOfNode_PrunesNodeAndUpdatesCounts`.

**PageEditor_Remove_OnlyPage_LeavesEmptyRoot** (boundary): removing the only page leaves an empty root with count 0,
and a further removal is refused. This scenario is tested by `PageEditor_Remove_OnlyPage_LeavesEmptyRoot`.

**PageEditor_Move_ToOtherSubtree_MaterializesInheritedAttributes**: page 10 moved from node 2 to node 3 keeps its
media box, crop box, rotation, and the same resources by reference, has node 3 as parent, and both nodes' counts are
updated. This scenario is tested by `PageEditor_Move_ToOtherSubtree_MaterializesInheritedAttributes`.

**PageEditor_Move_WithinParent_ReordersWithoutMaterializing**: the last page moved to the front of the same node is
reordered and still inherits its media box. This scenario is tested by
`PageEditor_Move_WithinParent_ReordersWithoutMaterializing`.

**PageEditor_Move_InvalidMoves_Throw** (error path): a move to the same position changes nothing; positions outside
the list and a direct page are refused. This scenario is tested by `PageEditor_Move_InvalidMoves_Throw`.

**PageEditor_UpdateCounts_CorrectAndWrongCounts_RewritesOnlyWrongOnes** (boundary): a node with a correct count stays
unmodified and a root with count 99 is corrected to 3. This scenario is tested by
`PageEditor_UpdateCounts_CorrectAndWrongCounts_RewritesOnlyWrongOnes`.
