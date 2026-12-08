### PdfDictionary

#### Verification Approach

The `PdfDictionary` unit is verified with unit tests in `Objects/PdfDictionaryTests.cs`. Keys and values are real
object-model instances (`PdfName` is a documented dependency). The typed accessor is tested against
`TestObjectResolver`, an in-memory `IPdfObjectResolver` test double whose lookup counter proves that an absent entry
is never resolved.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Entries are readable through every lookup form, and absence is reported as documented by each form.
- Entries enumerate in insertion order; replacing a value keeps its position, and removal keeps the order of others.
- Null keys and values are rejected on every write path.
- The typed accessor returns matching values, returns null for other types, absent entries, and null-valued entries,
  and follows references only with a resolver.
- Every operation that changes the entries sets the modification flag; reads and operations that change nothing do
  not.

#### Test Scenarios

**PdfDictionary_Add_NewKey_StoresValue**: entries added by name and by text are readable by every lookup form. This
scenario is tested by `PdfDictionary_Add_NewKey_StoresValue`.

**PdfDictionary_ContainsKey_ParsedName_MatchesTextKey**: an entry keyed by a name built from bytes is found by text
and by predefined name. This scenario is tested by `PdfDictionary_ContainsKey_ParsedName_MatchesTextKey`.

**PdfDictionary_Add_DuplicateKey_ThrowsArgumentException** (error path): adding a duplicate throws and leaves the
original value. This scenario is tested by `PdfDictionary_Add_DuplicateKey_ThrowsArgumentException`.

**PdfDictionary_Lookup_MissingKey_ReportsAbsence** (error path): the indexer throws `KeyNotFoundException`, while
`Get`, `TryGetValue`, and `ContainsKey` report absence. This scenario is tested by
`PdfDictionary_Lookup_MissingKey_ReportsAbsence`.

**PdfDictionary_Enumerate_ReplacedValue_KeepsInsertionOrder**: after replacing a middle value and adding a key, the
entries, keys, and values follow insertion order. This scenario is tested by
`PdfDictionary_Enumerate_ReplacedValue_KeepsInsertionOrder`.

**PdfDictionary_Remove_MiddleKey_KeepsOrderOfOthers**: removing the middle entry keeps the others in order, and
removing a missing key reports false. This scenario is tested by `PdfDictionary_Remove_MiddleKey_KeepsOrderOfOthers`.

**PdfDictionary_Clear_NonEmpty_RemovesAllEntries**: clearing removes all entries and a new entry starts a fresh
order. This scenario is tested by `PdfDictionary_Clear_NonEmpty_RemovesAllEntries`.

**PdfDictionary_NullKeyOrValue_AnyPath_ThrowsArgumentNullException** (error path): `Add` and both indexers reject null
keys and values. This scenario is tested by `PdfDictionary_NullKeyOrValue_AnyPath_ThrowsArgumentNullException`.

**PdfDictionary_Get_NullValuedEntry_TreatedAsAbsentForSpecificType** (boundary): an entry holding the PDF null object
exists, but typed access as a dictionary returns null. This scenario is tested by
`PdfDictionary_Get_NullValuedEntry_TreatedAsAbsentForSpecificType`.

**PdfDictionary_Get_TypedAccess_ReturnsMatchingTypeOnly**: an integer entry is returned as a number and as an integer
but not as a name; a missing key returns null. This scenario is tested by
`PdfDictionary_Get_TypedAccess_ReturnsMatchingTypeOnly`.

**PdfDictionary_Get_ReferenceValue_FollowsOnlyWithResolver**: a reference value reaches its target only with a
resolver, and a missing entry causes no lookup. This scenario is tested by
`PdfDictionary_Get_ReferenceValue_FollowsOnlyWithResolver`.

**PdfDictionary_CollectionInterface_KeyValuePairs_BehaveAsCollection**: through the generic collection interface,
only exact key-value pairs are contained and removed, copying follows insertion order, and a too-small destination
is rejected. This scenario is tested by `PdfDictionary_CollectionInterface_KeyValuePairs_BehaveAsCollection`.

**PdfDictionary_ToString_SelfContainingDictionary_ReturnsCount** (boundary): a dictionary that contains itself formats
as its entry count without endless recursion. This scenario is tested by
`PdfDictionary_ToString_SelfContainingDictionary_ReturnsCount`.

**PdfDictionary_ModificationFlag_EachMutator_SetsFlag**: for each of both `Add` overloads, both indexer setters
(adding and replacing), both `Remove` overloads, clear, and the collection-interface add and remove, a dictionary
marked unmodified becomes modified. This scenario is tested by `PdfDictionary_ModificationFlag_EachMutator_SetsFlag`.

**PdfDictionary_ModificationFlag_ReadsAndNoOpChanges_LeaveFlagClear** (boundary): a new dictionary with an entry
starts modified; after marking it unmodified, reads, removing an absent key or a pair with a different value, and
clearing an empty dictionary leave the flag clear. This scenario is tested by
`PdfDictionary_ModificationFlag_ReadsAndNoOpChanges_LeaveFlagClear`.

**PdfDictionary_Indexer_SameReference_LeavesFlagClear** (boundary): assigning the value an entry already holds through
both indexers leaves the flag of an unmodified dictionary clear, while an equal but different instance sets it and is
stored. This scenario is tested by `PdfDictionary_Indexer_SameReference_LeavesFlagClear`.

**PdfDictionary_Changing_RealChanges_InvokedBeforeChange** (error path): the change handler is not called for a read,
removing an absent key, assigning the same instance, or a duplicate `Add`, and is called once before each of `Add`, a
new-key and a replacing indexer set, `Remove`, and `Clear`, seeing the entries as they were; a handler that throws
refuses each of these changes and leaves the entries and the clear flag unchanged. This scenario is tested by
`PdfDictionary_Changing_RealChanges_InvokedBeforeChange`.
