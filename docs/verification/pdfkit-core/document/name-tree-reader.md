### NameTreeReader

#### Verification Approach

The internal `NameTreeReader` unit is verified with unit tests in `Document/NameTreeReaderTests.cs`. Trees are built
from object-model dictionaries over the in-memory `TestObjectResolver`, which also produces objects that cannot be
loaded (a reference to itself); no document is involved. The node budget is proven through the internal overload
with a small limit rather than a tree of a million nodes.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Keys are found in leaf roots and in kids selected by their limits, with string and name keys and indirect values.
- Wrong limits do not hide a key; damaged kids and values are skipped.
- Cycles end, leaves deeper than 32 levels are ignored, and the entry budget stops the search.
- Every kid entry and every `/Names` pair is charged to the budget before it is read, repeated references and leaves
  sharing one huge `/Names` array included, so neither a huge `/Kids` array nor a shared huge `/Names` array can be
  searched beyond the budget.

#### Test Scenarios

**NameTreeReader_Find_LeafRoot_FindsValues**: string, name, and indirect values in a root, a missing key, and an odd
last element. This scenario is tested by `NameTreeReader_Find_LeafRoot_FindsValues`.

**NameTreeReader_Find_KidsWithLimits_DescendsIntoMatchingKid**: a key in the second of two limited kids. This scenario
is tested by `NameTreeReader_Find_KidsWithLimits_DescendsIntoMatchingKid`.

**NameTreeReader_Find_WrongLimits_FallsBackToFullSearch** (error path): a key in a kid whose limits exclude it. This
scenario is tested by `NameTreeReader_Find_WrongLimits_FallsBackToFullSearch`.

**NameTreeReader_Find_Cycle_Terminates** (error path): kids that list the root and a shared kid. This scenario is
tested by `NameTreeReader_Find_Cycle_Terminates`.

**NameTreeReader_Find_DepthLimit_DeeperLeavesIgnored** (boundary): a leaf 32 levels down is found, 33 is not. This
scenario is tested by `NameTreeReader_Find_DepthLimit_DeeperLeavesIgnored`.

**NameTreeReader_Find_NodeBudget_StopsSearch** (boundary): in a tree of nine entries (the root, four kid entries, and
four pairs, the key in the last pair), a budget of eight misses the key, a budget of nine finds it, the default is
1,048,576, and a zero budget is refused. This scenario is tested by `NameTreeReader_Find_NodeBudget_StopsSearch`.

**NameTreeReader_Find_ManyDuplicateKids_BudgetStopsSearch** (boundary): a root whose `/Kids` lists one leaf without the
key 10,000 times and then a leaf holding it; a budget of 100 completes without finding the key, while the default
budget finds it; the test asserts results, never timing or memory. This scenario is tested by
`NameTreeReader_Find_ManyDuplicateKids_BudgetStopsSearch`.

**NameTreeReader_Find_LeavesSharingHugeNames_BudgetStopsSearch** (boundary): a root whose `/Kids` lists 100 distinct
leaves sharing one indirect `/Names` array of 1,000 pairs without the key, and then a leaf holding it; a budget of
10,000 (enough for every kid entry, not for every pair scanned) completes without finding the key, while the default
budget finds it; the test asserts results, never timing or memory. This scenario is tested by
`NameTreeReader_Find_LeavesSharingHugeNames_BudgetStopsSearch`.

**NameTreeReader_Find_DamagedNodes_Skipped** (error path): a cyclic kid and value, a missing root, a root that is not a
dictionary, and a null key. This scenario is tested by `NameTreeReader_Find_DamagedNodes_Skipped`.
