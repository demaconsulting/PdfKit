## Objects

### Verification Approach

The `Objects` subsystem is verified with integration tests in `Objects/ObjectsSubsystemTests.cs`. Each test builds a
small object graph from several units of the subsystem (dictionaries holding arrays, names, strings, streams, and
references) and asserts on the behavior of the graph as a whole: type discrimination, key matching, text decoding,
reference navigation, editing, and stream data.

The only test double is `TestObjectResolver` (`TestSupport/TestObjectResolver.cs`), an in-memory implementation of
`IPdfObjectResolver` that stands in for a document at the subsystem boundary. It follows references with its own
loop, independent of the production chain-following code, so it cannot hide a defect there; the cycle scenario calls
the production `PdfReference.ResolveChain` directly.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
- Every basic PDF object type and references are recognized as distinct types within one graph.
- Names created from bytes match entries stored under predefined names.
- The same text in each text-string encoding decodes identically.
- References in nested containers resolve to typed targets, and a reference cycle is reported as
  `PdfFormatException`.
- Edits to nested containers are visible through the graph and dictionary order is preserved.

### Test Scenarios

**ObjectsSubsystem_ObjectGraph_AllTypes_RepresentedDistinctly**: a dictionary holds one value of each object type
plus a reference; classifying the values by concrete type yields exactly the names of their keys. This scenario is
tested by `ObjectsSubsystem_ObjectGraph_AllTypes_RepresentedDistinctly`.

**ObjectsSubsystem_DictionaryLookup_ParsedNameBytes_MatchesPredefinedName**: a page dictionary built with predefined
names is read with names created from bytes; the type and rotation are found. This scenario is tested by
`ObjectsSubsystem_DictionaryLookup_ParsedNameBytes_MatchesPredefinedName`.

**ObjectsSubsystem_TextStrings_AllEncodings_DecodeToSameText**: "Café €" is stored in PDFDocEncoding, UTF-16BE, and
UTF-8; all three decode to the same text. This scenario is tested by
`ObjectsSubsystem_TextStrings_AllEncodings_DecodeToSameText`.

**ObjectsSubsystem_ReferenceResolution_NestedReferences_ResolveToTypedTargets**: a catalog refers to a page tree node
whose kids array refers to a page; walking the typed accessors with a resolver reaches the page. This scenario is
tested by `ObjectsSubsystem_ReferenceResolution_NestedReferences_ResolveToTypedTargets`.

**ObjectsSubsystem_ReferenceResolution_Cycle_ThrowsPdfFormatException** (error path): two objects refer to each
other; resolving either reports `PdfFormatException`. This scenario is tested by
`ObjectsSubsystem_ReferenceResolution_Cycle_ThrowsPdfFormatException`.

**ObjectsSubsystem_Editing_NestedContainers_ChangesVisibleThroughGraph**: a nested media box array and resources
dictionary are edited and a top-level value is replaced; every edit is visible and the key order is unchanged. This
scenario is tested by `ObjectsSubsystem_Editing_NestedContainers_ChangesVisibleThroughGraph`.

**ObjectsSubsystem_StreamData_StoredInGraph_RetainsDictionaryAndData**: a content stream is reached from a page
through a reference; its dictionary and data arrive together. This scenario is tested by
`ObjectsSubsystem_StreamData_StoredInGraph_RetainsDictionaryAndData`.
