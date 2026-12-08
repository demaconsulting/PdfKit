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
