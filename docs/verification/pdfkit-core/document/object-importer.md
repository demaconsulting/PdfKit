### ObjectImporter

#### Verification Approach

The `ObjectImporter` unit is verified with unit tests in `Document/ObjectImporterTests.cs`. The source document is a
page tree built in memory in a `TestObjectResolver`, with its page list from the real `PageTree`; the target is the
`TrackingTestResolver` double, whose real `ChangeTracker` receives the copies. `PageEditor`, which makes inherited
attributes the page's own, is a documented dependency and is used as is; nothing is mocked.

The source has three pages under a root that defines the media box, resources, and rotation; its font and a helper
object refer to each other; its first page has a hexadecimal content stream, structure and bead entries, a link to
the second page, a GoTo link to the third page, a widget of a form field, and references to the root and to a page
object outside the tree.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Imported pages are new objects without parent, structure, and bead entries, with their inherited attributes, and
  resolvable copied resources; the source is unchanged.
- A link to an imported page leads to its copy; a link to another page is removed; a widget loses its field parent;
  references to the page tree and to stray pages become null.
- Cycles are copied once; too deeply nested values are refused.
- Separate imports with one mapping share copies of common objects but copy annotations again.
- Streams keep their encoded data and filter, without the length.
- Streams lose their crypt filters and the decode parameters that belong to them, keep their data and other filters,
  and still decode; the source streams are unchanged.
- A signature field that holds a signature, directly or by inheritance, is copied without its value and appearance; an
  unsigned signature field is copied as it is.
- After a run, the mappings of the imported pages and annotations are available, values of document-level features are
  copied with the same mapping (references shared with the copied pages), and a field node is copied without its kids
  and parent.

#### Test Scenarios

**ObjectImporter_Import_Pages_DeepCopiesWithInheritedAttributes**: pages 10 and 12 are copied; the first copy has no
`/Parent`, `/StructParents`, or `/B`, has rotation 90, a media box, and resources whose font resolves to Helvetica,
while the source page keeps its entries. This scenario is tested by
`ObjectImporter_Import_Pages_DeepCopiesWithInheritedAttributes`.

**ObjectImporter_Import_PageReferences_RemappedOrRemoved**: with page 11 not imported, its link is removed; the GoTo
link's destination is the copy of page 12; the widget has no `/Parent` or `/StructParent` and its `/P` is the copy of
page 10; references to the root and to a stray page are null. This scenario is tested by
`ObjectImporter_Import_PageReferences_RemappedOrRemoved`.

**ObjectImporter_Import_CyclicReferences_CopiedOnce** (boundary): the copied font's helper refers back to the copied
font. This scenario is tested by `ObjectImporter_Import_CyclicReferences_CopiedOnce`.

**ObjectImporter_Import_SeparateCallsWithSharedMapping_CopiesSharedObjectsOnce**: page 10, then pages 11 and 10,
imported with one mapping, share one copy of the resources, while the second copy of page 10 has its own annotations.
This scenario is tested by `ObjectImporter_Import_SeparateCallsWithSharedMapping_CopiesSharedObjectsOnce`.

**ObjectImporter_Import_ContentStream_KeepsEncodedDataWithoutLength**: the copied content stream shares the encoded
data, keeps its filter, has no `/Length`, and decodes to the original text. This scenario is tested by
`ObjectImporter_Import_ContentStream_KeepsEncodedDataWithoutLength`.

**ObjectImporter_Import_CryptFilteredStreams_CopiesWithoutCryptFilters**: a page whose contents are a stream filtered
by a lone `/Crypt` with `<</Name /StdCF>>` and a stream filtered by `[/Crypt /FlateDecode]` with `[<<>> null]` is
imported; the first copy has no `/Filter` or `/DecodeParms`, the second has `[/FlateDecode]` and no `/DecodeParms`,
both share the source's encoded data and decode to the content, and the source streams still name their crypt
filters. This scenario is tested by `ObjectImporter_Import_CryptFilteredStreams_CopiesWithoutCryptFilters`.

**ObjectImporter_Import_IndirectCryptFilterEntries_CopiesWithoutCryptFilters**: a page whose contents are a stream
with `/Filter R` (naming `/Crypt`) and `/DecodeParms R` (`<</Name /StdCF>>`), a stream with `/Filter R`
(`[/Crypt /FlateDecode]`) and `/DecodeParms R` (`[<</Name /StdCF>> null]`), and a stream with `/Filter R` naming
`/FlateDecode` is imported; the first copy has no `/Filter` or `/DecodeParms`, the second has a direct
`[/FlateDecode]` and no `/DecodeParms`, the third keeps its filter as a reference to a copy of `/FlateDecode`, all
decode to the content, the target tracker holds only the page, the three streams, and the Flate filter copy (no copy
of the removed entries' objects), and the source streams still name their indirect entries. This scenario is tested
by `ObjectImporter_Import_IndirectCryptFilterEntries_CopiesWithoutCryptFilters`.

**ObjectImporter_Import_TooDeepValue_ThrowsInvalidOperationException** (error path): a page holding arrays nested 70
deep is refused. This scenario is tested by `ObjectImporter_Import_TooDeepValue_ThrowsInvalidOperationException`.

**ObjectImporter_Import_SignedSignatureField_DropsValueAndAppearance**: a page whose widget is a signature field with a
value and an appearance is imported; the copy of the widget has neither `/V` nor `/AP`, keeps its other entries, and
the source widget is unchanged. This scenario is tested by
`ObjectImporter_Import_SignedSignatureField_DropsValueAndAppearance`.

**ObjectImporter_Import_SignatureFieldWithInheritedValue_DropsValueAndAppearance**: a signature widget that gets its
type and value from its parent field is imported; the copy has no `/V` or `/AP` of its own either. This scenario is
tested by `ObjectImporter_Import_SignatureFieldWithInheritedValue_DropsValueAndAppearance`.

**ObjectImporter_Import_UnsignedSignatureField_KeepsValueAndAppearance** (boundary): a signature widget without a value
keeps its appearance, and a widget of another field type keeps its value, in the copy. This scenario is tested by
`ObjectImporter_Import_UnsignedSignatureField_KeepsValueAndAppearance`.

**ObjectImporter_Run_ImportedPagesAndAnnotations_MapSourceToCopies**: after a run of an importer created with `Create`,
`ImportedPages` maps each imported source page to the reference of its copy and `ImportedAnnotations` maps each source
annotation of those pages to its copy. This scenario is tested by
`ObjectImporter_Run_ImportedPagesAndAnnotations_MapSourceToCopies`.

**ObjectImporter_CopyValue_Reference_CopiesWithSharedMapping**: a reference to a source object that an imported page
also uses is copied with `CopyValue` to the copy the page uses, and a reference to a new object is copied once. This
scenario is tested by `ObjectImporter_CopyValue_Reference_CopiesWithSharedMapping`.

**ObjectImporter_CopyFieldNode_NonTerminalField_CopiesWithoutKidsAndParent**: a non-terminal field copied with
`CopyFieldNode` keeps its other entries (shared fonts mapped like page resources) but has neither `/Kids` nor
`/Parent`. This scenario is tested by `ObjectImporter_CopyFieldNode_NonTerminalField_CopiesWithoutKidsAndParent`.
