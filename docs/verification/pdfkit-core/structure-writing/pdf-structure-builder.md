### PdfStructureBuilder

#### Verification Approach

The `PdfStructureBuilder` unit is verified with unit tests in `StructureWriting/PdfStructureBuilderTests.cs`. The
builder is tested through a real document, which is its documented dependency: it adds its objects to the document and
completes them when the document is saved. Pages, content builders, form XObjects, and the object model are used as
they are, and the written entries are asserted on the document's catalog, root, and page dictionaries; the
reader-level proof is in the subsystem tests. Existing trees are built by saving a tagged document and opening it
again, or by writing the catalog entries by hand; nothing is mocked.

#### Test Environment

N/A - standard test environment; all documents are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The first element creates the root and marks the document as tagged; every standard type is written under its own
  name; elements are kids of their explicit parents in order; invalid arguments are refused without adding anything.
- A type of the caller's own is mapped in the role map once, and a conflicting mapping is refused; classes are defined
  once and usable by elements.
- A save writes the parent tree, next key, page keys, ID tree, tab order, and title preference, and not the
  preference or the tab order when they are switched off; the language the caller set is kept; a document version below
  1.4 is raised to 1.4; a save with an open element is refused; saving twice reuses
  the tree objects and leaves the file the same size.
- Identifiers are unique, can be changed and removed, and only those in use are in the ID tree.
- Untagged drawing is allowed, recorded once per content builder, or refused before it is written, as set.
- An existing tree is appended to with its kids, parent tree entries, and role map kept and the keys continued; what
  cannot be merged is refused.
- The PDF/UA identification and the title are written into new and existing metadata, keeping other properties.
- A tagged form must be finished and painted exactly once, directly on a page.
- The import support opens a new or existing tree for editing and reports its root, kids, and bookkeeping; creates and
  reuses the role map and class map; adds element objects to the document; and gives a noted page its tab order at the
  next save.

#### Test Scenarios

**PdfStructureBuilder_BeginElement_FirstElement_CreatesRootAndMarksDocument**: a new document has no structure tree
root and a builder that is not started; after the first `Document` element is begun the root has `/Type`, a `/K` array
with the element, the catalog's `/MarkInfo` has `/Marked true`, the element has `/Type /StructElem`, `/S /Document` and
the root as `/P`, is open, and counts as one open element. This scenario is tested by
`PdfStructureBuilder_BeginElement_FirstElement_CreatesRootAndMarksDocument`.

**PdfStructureBuilder_BeginElement_StandardType_WritesTypeName**: for every standard structure type, the element's `/S`
equals the member name and its standard type is the type. This scenario is tested by
`PdfStructureBuilder_BeginElement_StandardType_WritesTypeName`.

**PdfStructureBuilder_BeginElement_ExplicitParent_AddsKidsInOrder**: a table with two rows begun through the builder
and through the table gives the table `/K` with both rows in order and each row's `/P` the table; ending the table
while a row is open is refused, and everything can be ended once the rows have. This scenario is tested by
`PdfStructureBuilder_BeginElement_ExplicitParent_AddsKidsInOrder`.

**PdfStructureBuilder_BeginElement_InvalidArguments_Refused** (error path): an undefined type, an undefined mapped
type, an ended parent, a parent of another document, an empty and a null custom name, and a custom name that is a
standard type are refused, and no element stays open. This scenario is tested by
`PdfStructureBuilder_BeginElement_InvalidArguments_Refused`.

**PdfStructureBuilder_BeginElement_CustomType_AddsRoleMapEntry**: two `Callout` elements mapped to `Div` give one role
map entry, the type `Callout` and the standard type `Div`; mapping `Callout` to `P` is refused and adds no element. This
scenario is tested by `PdfStructureBuilder_BeginElement_CustomType_AddsRoleMapEntry`.

**PdfStructureBuilder_DefineClass_ClassMapEntry_UsableByElements**: a class `Wide` with owner `Table` and `/ColSpan 2`
is in the class map and named by an element's `/C`; a second definition, an undefined class, a class added twice, an
empty name, and null arguments are refused; a second class makes `/C` an array of both names. This scenario is tested
by `PdfStructureBuilder_DefineClass_ClassMapEntry_UsableByElements`.

**PdfStructureBuilder_DefineClass_AttributeNamedOwner_DoesNotOverwriteOwner** (boundary): a class defined with owner
`Table` and attributes holding `/O /Layout` and `/Scope /Row` has `/O /Table` and keeps `/Scope`. This scenario is
tested by `PdfStructureBuilder_DefineClass_AttributeNamedOwner_DoesNotOverwriteOwner`.

**PdfStructureBuilder_Complete_Save_WritesBookkeepingEntries**: a document with language `de-DE` and one tagged,
identified paragraph on a page, saved: the parent tree's `/Nums` has key 0 with the paragraph, `/ParentTreeNextKey` is
1, the root has an `/IDTree`, the page has `/StructParents 0` and `/Tabs /S`, and the catalog keeps the language and
`/DisplayDocTitle true`. This scenario is tested by `PdfStructureBuilder_Complete_Save_WritesBookkeepingEntries`.

**PdfStructureBuilder_Complete_OldVersion_RaisedToTaggedPdfVersion** (boundary): a created document set to version 1.3
with one tagged paragraph, saved in full, has version 1.4 and a `%PDF-1.4` header; a document set to 2.0 keeps 2.0; an
opened 1.3 document that gets structure and is saved incrementally has the catalog `/Version /1.4`. This scenario is
tested by `PdfStructureBuilder_Complete_OldVersion_RaisedToTaggedPdfVersion`.

**PdfStructureBuilder_Complete_OptionsOff_WritesNeitherPreferenceNorTabs** (boundary): with the title preference and the
tab order switched off and the language set and removed, a saved tagged page has no `/ViewerPreferences`, no `/Lang`,
and no `/Tabs`. This scenario is tested by `PdfStructureBuilder_Complete_OptionsOff_WritesNeitherPreferenceNorTabs`.

**PdfStructureBuilder_DisplayDocumentTitle_ViewerPreferencesApi_SeesBuilderValueAndExplicitFalseIsReplaced** (boundary):
a tagged document whose caller set `DisplayDocTitle` false and `HideToolbar` true through the viewer preferences reads
`DisplayDocTitle` true after a save (the builder's value replaces the explicit false) and keeps `HideToolbar`; a
document with `DisplayDocumentTitle` off keeps the caller's false; a document that set nothing has the dictionary
present with the title true after the save; turning the option off and saving again gives the first document its earlier
false back with `HideToolbar` kept. This scenario is tested by
`PdfStructureBuilder_DisplayDocumentTitle_ViewerPreferencesApi_SeesBuilderValueAndExplicitFalseIsReplaced`.

**PdfStructureBuilder_Complete_OpenElement_SaveRefused** (error path): saving a document with an open element is
refused; after the element ends the save gives bytes. This scenario is tested by
`PdfStructureBuilder_Complete_OpenElement_SaveRefused`.

**PdfStructureBuilder_Complete_SavedTwice_ReusesTreeObjects**: 40 identified tagged pages, so that both trees have
several nodes, saved repeatedly: the parent tree and ID tree roots are the same objects and the file does not grow.
This scenario is tested by `PdfStructureBuilder_Complete_SavedTwice_ReusesTreeObjects`.

**PdfStructureBuilder_RegisterId_Identifiers_UniqueAndInIdTree**: giving a second element an identifier already in use
is refused; changing the first element's identifier frees the old one for the second, which then clears it; the ID tree
of the saved document holds only the first element's remaining identifier, and the cleared element has no `/ID`. This
scenario is tested by `PdfStructureBuilder_RegisterId_Identifiers_UniqueAndInIdTree`.

**PdfStructureBuilder_IdTree_NonAsciiIdentifier_FoundByStringThroughTreeReader** (boundary): an element with the
identifier `café-中` and one with `plain` are saved and opened again; the structure tree reader finds the first by the
string and by the bytes of its own `/ID`, finds `plain`, and does not find the prefix `café`. This scenario is tested by
`PdfStructureBuilder_IdTree_NonAsciiIdentifier_FoundByStringThroughTreeReader`.

**PdfStructureBuilder_UntaggedContent_Handling_AllowReportThrow** (boundary): the default is `Allow` and an undefined
value is refused; drawing text outside a tag is not recorded under `Allow`; under `Report` two drawings on one content
builder record one issue of kind `UntaggedContent` for page 0; under `Throw` showing text on a new content builder is
refused. This scenario is tested by `PdfStructureBuilder_UntaggedContent_Handling_AllowReportThrow`.

**PdfStructureBuilder_BeginElement_ExistingTree_AppendsOrRefuses**: a saved tagged document with a custom `Callout`
element and an identifier, opened again, gets a new page with a `Note2` element mapped to `Note`: the root has two
kids, the role map both mappings, `/ParentTreeNextKey` is 2, and the new page has `/StructParents 1`; a new identifier
(an ID tree exists), a conflicting role for `Callout`, and tagging the original page are refused. This scenario is
tested by `PdfStructureBuilder_BeginElement_ExistingTree_AppendsOrRefuses`.

**PdfStructureBuilder_Tag_ParentTreeAtLargestKey_RefusedWithoutChange** (boundary, error path): in a document whose
parent tree has an entry at `Int64.MaxValue`, tagging content on a new page is refused with
`InvalidOperationException`, the page gets no `/StructParents`, and the element gets no kid. This scenario is tested by
`PdfStructureBuilder_Tag_ParentTreeAtLargestKey_RefusedWithoutChange`.

**PdfStructureBuilder_BeginElement_UnmergeableRoot_Refused** (error path): a catalog whose structure tree root is a
direct dictionary refuses a new element; a root whose single kid is an element reference becomes a two-entry array with
that kid first when an element is appended. This scenario is tested by
`PdfStructureBuilder_BeginElement_UnmergeableRoot_Refused`.

**PdfStructureBuilder_EnablePdfUa_WritesIdentificationAndTitle**: enabling PDF/UA on a document whose XMP metadata has
another property and an old title gives the identification `pdfuaid:part` 1 and the new title, no old title, the other
property kept, and the information dictionary's title the same; a document without metadata gets a new packet with the
title; an empty title is refused. This scenario is tested by
`PdfStructureBuilder_EnablePdfUa_WritesIdentificationAndTitle`.

**PdfStructureBuilder_TaggedForm_PaintingRules_Enforced** (error path): a form tagged for a paragraph is refused at save
while not finished, and again while not painted; painting it on a page works, painting it a second time is refused, the
save then gives bytes, and painting it inside another form is refused. This scenario is tested by
`PdfStructureBuilder_TaggedForm_PaintingRules_Enforced`.

**PdfStructureBuilder_OpenForEditing_NewAndExistingTree_ReturnsRootKidsAndBookkeeper**: on a document without a
structure tree, `OpenForEditing` creates the root, marks the document as tagged, and returns the root reference, its
empty kids array, and a bookkeeper; on a tagged document that was saved and opened again, it returns the existing
root with its kids and a bookkeeper that continues the parent tree keys. This scenario is tested by
`PdfStructureBuilder_OpenForEditing_NewAndExistingTree_ReturnsRootKidsAndBookkeeper`.

**PdfStructureBuilder_GetMap_CreatesAndReusesMap**: `GetMap` creates the role map of the root when it is missing and
returns the same dictionary on the next call, and does the same for the class map. This scenario is tested by
`PdfStructureBuilder_GetMap_CreatesAndReusesMap`.

**PdfStructureBuilder_AddElementObject_AddsObjectToDocument**: an element dictionary passed to `AddElementObject` is
added to the document and resolves through the returned reference. This scenario is tested by
`PdfStructureBuilder_AddElementObject_AddsObjectToDocument`.

**PdfStructureBuilder_NotePage_PageGetsTabOrderAtSave**: a page noted with `NotePage` gets `/Tabs /S` when the document
is saved, like a page that has tagged content. This scenario is tested by
`PdfStructureBuilder_NotePage_PageGetsTabOrderAtSave`.
