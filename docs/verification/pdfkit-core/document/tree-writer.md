### TreeWriter

#### Verification Approach

The internal `TreeWriter` unit is verified with unit tests in `Document/TreeWriterTests.cs`. The trees are written into
the in-memory `TestObjectResolver` through the node callback, and read back with the independent `NumberTreeReader`
and `NameTreeReader` (documented dependencies of the tests, verified by their own scenarios) and by looking at the node
dictionaries, so the writer is tested without a document. The callback of the argument checks counts its calls rather
than storing nodes. The name tree editor and the node pool are verified in `Document/NameTreeEditorTests.cs` over the
catalog of a created document, whose name tree is read back with `NameTreeReader`.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A tree of at most 32 pairs is a single root with its pairs and no limits, and a tree without pairs is a root with an
  empty array.
- A larger tree is balanced: leaves with limits and no more than 32 pairs under a root with at most 32 kids and no
  limits, with intermediate levels from 1,025 pairs on, and the reader returns every pair.
- A name tree of 100 names is found name by name by the reader, and an absent name is not found.
- Keys that are repeated or out of order and null arguments are refused before any node is written.
- The name tree editor creates, merges into, and replaces entries of a catalog name tree in key order, keeps the other
  trees, reuses its node objects when it writes again, and refuses a missing list.

#### Test Scenarios

**TreeWriter_WriteNumberTree_SmallTree_IsSingleRootWithoutLimits** (boundary): three pairs give one root with `/Nums`
of six elements and neither `/Limits` nor `/Kids`; no pairs give a root that is the first object written, with an empty
array. This scenario is tested by `TreeWriter_WriteNumberTree_SmallTree_IsSingleRootWithoutLimits`.

**TreeWriter_WriteNumberTree_LargeTree_IsBalancedAndReadable** (boundary): 33, 1,024, 1,025, and 5,000 pairs are read
back completely and untruncated, the last value is right, the root has `/Kids` (one to 32) and no `/Limits`, following
the first kid down reaches a leaf after two levels for 33 and 1,024 pairs and three levels for 1,025 and 5,000, every
node below the root has two `/Limits`, and a leaf holds between one and 32 pairs. This scenario is tested by
`TreeWriter_WriteNumberTree_LargeTree_IsBalancedAndReadable`.

**TreeWriter_WriteNameTree_ManyNames_FoundByReader**: 100 names in byte order are written, and the names with indexes
0, 31, 32, and 99 are found with their values by the name tree reader, while a name that was not written is not found.
This scenario is tested by `TreeWriter_WriteNameTree_ManyNames_FoundByReader`.

**TreeWriter_Write_InvalidArguments_Refused** (error path): number keys in descending order and repeated, name keys out
of order, a null list for both kinds, and a null callback for a number tree are refused with `ArgumentException` or
`ArgumentNullException`, and the callback was never called. This scenario is tested by
`TreeWriter_Write_InvalidArguments_Refused`.

**NameTreeEditor_Write_NoNamesDictionary_CreatesTreeInKeyOrder**: entries written out of order into a document without
a names dictionary are read back by the name tree reader in ascending key order. This scenario is tested by
`NameTreeEditor_Write_NoNamesDictionary_CreatesTreeInKeyOrder`.

**NameTreeEditor_Write_ExistingTree_MergesReplacesAndKeepsOtherTrees**: a tree with the keys `a` and `c` gets `b` and a
new value for `c`; the result has `a`, `b`, and the new `c`, the `/EmbeddedFiles` entry of the names dictionary is still
there, and a null list is refused with `ArgumentNullException`. This scenario is tested by
`NameTreeEditor_Write_ExistingTree_MergesReplacesAndKeepsOtherTrees`.

**NameTreeEditor_Write_WrittenAgain_ReusesAndRetiresNodeObjects**: 100 entries are written as five nodes, an addition
reuses the same five objects (the next object number does not move), and after the tree is replaced by a single entry
the first pooled object holds the root and the other four are null objects. This scenario is tested by
`NameTreeEditor_Write_WrittenAgain_ReusesAndRetiresNodeObjects`.
