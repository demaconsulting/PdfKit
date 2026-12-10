### StructureBookkeeper

#### Verification Approach

The internal `StructureBookkeeper` unit is verified with unit tests in `StructureWriting/StructureBookkeeperTests.cs`.
The bookkeeper is tested on its own, with in-memory callbacks that add and replace objects by number, so no document
is involved. Reuse is proven with a tree of 100 entries, enough for more than one level.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Keys are handed out from the start key, once per owner, and shared by owners that are the same object; annotations
  take keys from the same counter.
- The parent tree holds the existing entries as they were, the annotation entries, and an array of elements for each
  owner, in key order.
- Annotation keys and page entries added after the others take the next keys; a removed key or owner leaves no pair in
  the parent tree.
- Writing the tree again replaces the objects of the first write in the same places and adds none.

#### Test Scenarios

**StructureBookkeeper_GetOrAdd_OwnersGetSequentialKeysOnce** (boundary): a bookkeeper that starts at key 5 gives two
owners keys 5 and 6, gives the first owner the same entry again, finds it, finds nothing for an unknown owner, lists
the owners in order, and then hands out key 7 to an annotation, leaving 8 as the next key. This scenario is tested by
`StructureBookkeeper_GetOrAdd_OwnersGetSequentialKeysOnce`.

**StructureBookkeeper_KeyAllocation_AtInt64Boundary_RefusedWithoutChange** (boundary, error path): a bookkeeper starting
at `Int64.MaxValue − 1` hands out that key once and then refuses owners and annotations with
`InvalidOperationException`, recording nothing and leaving `NextKey` at `Int64.MaxValue`; one over a tree that already
uses `Int64.MaxValue` refuses from the start. This scenario is tested by
`StructureBookkeeper_KeyAllocation_AtInt64Boundary_RefusedWithoutChange`.

**StructureBookkeeper_WriteParentTree_ExistingAnnotationAndOwnerEntries**: an existing entry at key 2, an owner with
two elements, and an annotation are written as one leaf root whose pairs are in key order: the existing value as it
was, the owner's array of two elements, and the annotation's element. This scenario is tested by
`StructureBookkeeper_WriteParentTree_ExistingAnnotationAndOwnerEntries`.

**StructureBookkeeper_WriteParentTree_WrittenAgain_ReusesObjects** (boundary): a tree of 100 annotation entries, which
takes five node objects, written twice gives the same root and adds no object the second time. This scenario is
tested by `StructureBookkeeper_WriteParentTree_WrittenAgain_ReusesObjects`.

**StructureBookkeeper_AddPageEntry_RecordsElementsUnderNewKey**: an imported page's elements (one of them null) recorded
with `AddPageEntry` get the next key from the same counter as owners and annotations, and the written parent tree holds
an array of the elements at that key. This scenario is tested by
`StructureBookkeeper_AddPageEntry_RecordsElementsUnderNewKey`.

**StructureBookkeeper_RemoveKeyAndOwner_DropEntriesAndNumbering**: after `RemoveKey` the written tree has no pair for
that key, and after `RemoveOwner` the owner is no longer found or listed and has no pair; the other keys and owners
are unchanged. This scenario is tested by `StructureBookkeeper_RemoveKeyAndOwner_DropEntriesAndNumbering`.
