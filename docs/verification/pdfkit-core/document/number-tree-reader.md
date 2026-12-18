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
- Cycles end, leaves deeper than 32 levels are ignored and reported as truncation, and the budget stops the read and
  reports it.
- Every kid entry is charged to the budget before it is read, repeated references and entries that are not
  dictionaries included, so a huge `/Kids` array cannot be walked beyond the budget.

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

**NumberTreeReader_ReadAll_DepthLimit_DeeperLeavesIgnored** (boundary): a leaf 32 levels down is read without
truncation, a leaf 33 levels down is not read and truncation is reported. This
scenario is tested by `NumberTreeReader_ReadAll_DepthLimit_DeeperLeavesIgnored`.

**NumberTreeReader_ReadAll_SharedNodeAtDepthLimit_ReadWhateverTheKidOrder** (boundary): a node holding its pair in a
kid, met at the depth limit through a path of 31 single-kid nodes and also as a direct kid of the root, in both orders
of the root's kids, gives the pair and no cutoff either way. This scenario is tested by
`NumberTreeReader_ReadAll_SharedNodeAtDepthLimit_ReadWhateverTheKidOrder`.

**NumberTreeReader_ReadAll_DepthAndBudget_BothReasonsReported** (boundary): a read that meets a node cut off at the
depth limit and then spends its budget inside a later leaf reports both the depth and the entry cutoff and keeps the
pair read before the budget ended. This scenario is tested by
`NumberTreeReader_ReadAll_DepthAndBudget_BothReasonsReported`.

**NumberTreeReader_ReadAll_NodeBudget_StopsAndReportsTruncation** (boundary): a tree of seven entries (the root, two
kid entries, and four pairs) read with a budget of six gives three pairs and reports truncation, a budget of seven reads
it all, the default is 1,048,576,
and a zero budget is refused. This scenario is tested by
`NumberTreeReader_ReadAll_NodeBudget_StopsAndReportsTruncation`.

**NumberTreeReader_ReadAll_ManyDuplicateKids_BudgetStopsAndReportsTruncation** (boundary): a root whose `/Kids` lists
one leaf 10,000 times, then 10,000 integers, then a leaf with key 2, read with a budget of 100 completes with key 1 only
and reports truncation, while the default budget reads keys 1 and 2 untruncated; the test asserts results, never timing
or memory. This scenario is tested by `NumberTreeReader_ReadAll_ManyDuplicateKids_BudgetStopsAndReportsTruncation`.

**NumberTreeReader_ReadAll_DamagedNodes_Skipped** (error path): a kid and a key that cannot be loaded and a kid that is
not a dictionary are skipped, a missing root and a root that is not a dictionary give no pairs, and a null resolver is
refused. This scenario is tested by `NumberTreeReader_ReadAll_DamagedNodes_Skipped`.
