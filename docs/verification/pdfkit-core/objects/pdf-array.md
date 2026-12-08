### PdfArray

#### Verification Approach

The `PdfArray` unit is verified with unit tests in `Objects/PdfArrayTests.cs`. Elements are real object-model
instances. The typed accessor is tested against `TestObjectResolver`, an in-memory `IPdfObjectResolver` test double,
which is the documented boundary of the unit.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The list operations keep the element order and reflect every change.
- Every path that adds an element rejects null.
- The typed accessor returns matching elements, returns null for other types and bad indexes, and follows references
  only with a resolver.
- Every operation that changes the elements sets the modification flag; reads and operations that change nothing do
  not.

#### Test Scenarios

**PdfArray_Add_Elements_PreservesOrder**: three elements added with a collection initializer keep their order. This
scenario is tested by `PdfArray_Add_Elements_PreservesOrder`.

**PdfArray_Constructor_Sequence_CopiesElements**: clearing the source list after construction does not change the
array. This scenario is tested by `PdfArray_Constructor_Sequence_CopiesElements`.

**PdfArray_Mutation_InsertReplaceRemove_UpdatesElements**: insert, replace, remove, contains, and index lookups
reflect each change. This scenario is tested by `PdfArray_Mutation_InsertReplaceRemove_UpdatesElements`.

**PdfArray_Mutation_RemoveAtClearCopyTo_UpdatesElements**: remove by index, copy at an offset, and clear behave as
list operations. This scenario is tested by `PdfArray_Mutation_RemoveAtClearCopyTo_UpdatesElements`.

**PdfArray_NullElement_AnyPath_ThrowsArgumentNullException** (error path): add, insert, set, and the sequence
constructor reject null and leave the array unchanged. This scenario is tested by
`PdfArray_NullElement_AnyPath_ThrowsArgumentNullException`.

**PdfArray_Get_MatchingType_ReturnsElement**: a real is returned as a number. This scenario is tested by
`PdfArray_Get_MatchingType_ReturnsElement`.

**PdfArray_Get_OtherTypeOrOutOfRange_ReturnsNull** (boundary): a wrong type, index -1, and an index equal to the count
return null. This scenario is tested by `PdfArray_Get_OtherTypeOrOutOfRange_ReturnsNull`.

**PdfArray_Get_ReferenceElement_FollowsOnlyWithResolver**: a reference element reaches its dictionary target only
when a resolver is given. This scenario is tested by `PdfArray_Get_ReferenceElement_FollowsOnlyWithResolver`.

**PdfArray_ToString_SelfContainingArray_ReturnsCount** (boundary): an array that contains itself formats as its
element count without endless recursion. This scenario is tested by
`PdfArray_ToString_SelfContainingArray_ReturnsCount`.

**PdfArray_ModificationFlag_EachMutator_SetsFlag**: for each of add, insert, indexer set, remove, remove at, clear,
and the collection-interface add and remove, an array marked unmodified becomes modified. This scenario is tested by
`PdfArray_ModificationFlag_EachMutator_SetsFlag`.

**PdfArray_ModificationFlag_ReadsAndNoOpChanges_LeaveFlagClear** (boundary): a new array with an element starts
modified; after marking it unmodified, reads, removing an absent element, and clearing an empty array leave the flag
clear. This scenario is tested by `PdfArray_ModificationFlag_ReadsAndNoOpChanges_LeaveFlagClear`.

**PdfArray_Indexer_SameReference_LeavesFlagClear** (boundary): assigning the element an index already holds leaves the
flag of an unmodified array clear, while an equal but different instance sets it and is stored; an index past the end is
still refused with `ArgumentOutOfRangeException`. This scenario is tested by
`PdfArray_Indexer_SameReference_LeavesFlagClear`.
