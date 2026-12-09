### NumberTreeReader

#### Verification Approach

The internal `NumberTreeReader` unit is verified with unit tests in `Document/NumberTreeReaderTests.cs`. Trees are built
from object-model dictionaries over the in-memory `TestObjectResolver`, which also produces objects that cannot be
loaded (a reference to itself); no document is involved. The budget is proven through the overload with a small limit
rather than a tree of a million nodes.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The pairs of leaf roots and of every kid are read in kid order, values as written, the first value of a repeated key
  kept, keys that are not integers skipped.
- Wrong limits do not hide a key; damaged kids and keys are skipped.
- Cycles end, leaves deeper than 32 levels are ignored, and the budget stops the read and reports it.

#### Test Scenarios

**NumberTreeReader_ReadAll_LeafRoot_ReadsPairs**: a root with a direct pair, a pair with an indirect key and value, a
name key, and an odd last element gives keys 0 and 7, the indirect value kept as a reference. This scenario is tested by
`NumberTreeReader_ReadAll_LeafRoot_ReadsPairs`.

**NumberTreeReader_ReadAll_Kids_ReadsEveryLeafInKidOrder**: two indirect leaves give keys 0, 1, and 5, key 1 with the
first leaf's value. This scenario is tested by `NumberTreeReader_ReadAll_Kids_ReadsEveryLeafInKidOrder`.

**NumberTreeReader_ReadAll_WrongLimits_KeysStillRead** (error path): key 100 in a kid whose limits claim 0 to 1 is read.
This scenario is tested by `NumberTreeReader_ReadAll_WrongLimits_KeysStillRead`.

**NumberTreeReader_ReadAll_Cycle_Terminates** (error path): kids that list the root and a leaf twice give the leaf's one
key, untruncated. This scenario is tested by `NumberTreeReader_ReadAll_Cycle_Terminates`.

**NumberTreeReader_ReadAll_DepthLimit_DeeperLeavesIgnored** (boundary): a leaf 32 levels down is read, 33 is not. This
scenario is tested by `NumberTreeReader_ReadAll_DepthLimit_DeeperLeavesIgnored`.

**NumberTreeReader_ReadAll_NodeBudget_StopsAndReportsTruncation** (boundary): a tree of three nodes and four pairs read
with a budget of six gives three pairs and reports truncation, a budget of seven reads it all, the default is 1,048,576,
and a zero budget is refused. This scenario is tested by
`NumberTreeReader_ReadAll_NodeBudget_StopsAndReportsTruncation`.

**NumberTreeReader_ReadAll_DamagedNodes_Skipped** (error path): a kid and a key that cannot be loaded and a kid that is
not a dictionary are skipped, a missing root and a root that is not a dictionary give no pairs, and a null resolver is
refused. This scenario is tested by `NumberTreeReader_ReadAll_DamagedNodes_Skipped`.
