### PageFeatureEditor

#### Verification Approach

The `PageFeatureEditor` unit is verified with unit tests in `Document/PageFeatureEditorTests.cs`. The unit works on
whole documents (a source, a target, the importer's copies), so the tests build real documents in memory: blank pages
with an outline tree, a two-page form (a text field, a radio group with a widget on each page, and another field or a
signature field), and a tagged document with a `Document` element and one `P` per page. They import and remove pages
through the public members of `PdfDocument`, save the result, and read it back with `PdfDocument.Open` and the
*Structure* subsystem's tree reader, which is how a consumer sees it. `ObjectImporter`, `PdfStructureBuilder`,
`StructureBookkeeper`, `PageEditor`, and the *Writing* subsystem are documented dependencies and are used as they
are; nothing is mocked.

#### Test Environment

N/A - standard test environment; every document is created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Outline items that lead to imported pages are appended after the target's own items with explicit destinations to the
  page copies, optionally under one new titled item; items that lead to other pages are dropped unless they have kept
  descendants, which keeps them as plain items; named destinations and GoTo actions are resolved, other actions are
  kept; with the option off nothing is imported.
- Form fields whose widgets are on imported pages come with their parent fields and only their imported kids; a name
  that the target uses is renamed with a numeric suffix, and a field without a default appearance takes the source's
  when the target's differs; a signature field is imported empty; with the option off the widgets belong to no field.
- The structure of imported pages becomes elements of the target's tree (under a wrapper when asked), pruned of other
  pages' subtrees, with parent tree keys that do not collide with the target's, so the pages read back as usable; role
  map and class map conflicts are resolved; no tree is created when the option is off or nothing is tagged.
- The document information and XMP metadata of the source are taken only when asked and the target has none.
- A removed page takes its outline items (an item with kept kids stays plain), its widgets, and the fields left
  empty, and its structure content (pruning emptied elements, dropping its parent tree keys) with it, and the other
  pages stay usable; moving a page changes nothing in the structure.
- The default options import features but not the document information, and null options are refused.
- An outline nested deeper than the limit is imported to the limit instead of exhausting the stack, and an import with
  structure into a target whose structure tree cannot be appended to is refused, while the same import without
  structure works.

#### Test Scenarios

**PageFeatureEditor_Import_Outlines_KeepsItemsOfImportedPages**: items that lead to imported pages are appended with
explicit destinations to the page copies, an item that leads elsewhere is dropped, and the links and counts are
right. This scenario is tested by `PageFeatureEditor_Import_Outlines_KeepsItemsOfImportedPages`.

**PageFeatureEditor_Import_Outlines_ParentOfKeptKidsStaysPlain**: an item whose destination is not imported stays as a
plain item without a destination when it has kept descendants. This scenario is tested by
`PageFeatureEditor_Import_Outlines_ParentOfKeptKidsStaysPlain`.

**PageFeatureEditor_Import_Outlines_NamedAndActionDestinationsResolved**: a named destination and a GoTo action are
resolved to explicit destinations, and an action that is not GoTo is kept. This scenario is tested by
`PageFeatureEditor_Import_Outlines_NamedAndActionDestinationsResolved`.

**PageFeatureEditor_Import_Outlines_AppendedAfterOwnItemsUnderTitle**: imported items follow the target's own items
and are grouped under one new item with a title when `OutlineTitle` is set. This scenario is tested by
`PageFeatureEditor_Import_Outlines_AppendedAfterOwnItemsUnderTitle`.

**PageFeatureEditor_Import_Outlines_OptionOff_NothingImported** (boundary): with `ImportOutlines` off the target has no
outline. This scenario is tested by `PageFeatureEditor_Import_Outlines_OptionOff_NothingImported`.

**PageFeatureEditor_Import_Forms_BringsFieldsWithParentsAndImportedKids**: fields whose widgets are on imported pages
come with their parent fields and only the kids that were imported, and fields of other pages stay behind. This
scenario is tested by `PageFeatureEditor_Import_Forms_BringsFieldsWithParentsAndImportedKids`.

**PageFeatureEditor_Import_Forms_NameCollision_RenamedWithSuffix**: a field whose name the target's form already uses
is renamed with a numeric suffix, and the default appearance of the source is given to a field that has none when the
target's differs. This scenario is tested by `PageFeatureEditor_Import_Forms_NameCollision_RenamedWithSuffix`.

**PageFeatureEditor_Import_Forms_SamePageTwice_EachCopyHasOwnWidgetsAndFields** (boundary): a page listed twice in one
import has widgets of its own in each copy, each referring to its own page, with distinct fields (the second set
renamed). This scenario is tested by `PageFeatureEditor_Import_Forms_SamePageTwice_EachCopyHasOwnWidgetsAndFields`.

**PageFeatureEditor_Import_Forms_SignedSignatureField_ImportedEmpty**: a signature field is imported empty, without
its value and appearance. This scenario is tested by
`PageFeatureEditor_Import_Forms_SignedSignatureField_ImportedEmpty`.

**PageFeatureEditor_Import_Forms_OptionOff_NoFieldsImported** (boundary): with `ImportFormFields` off the widgets stay
on their pages but belong to no field. This scenario is tested by
`PageFeatureEditor_Import_Forms_OptionOff_NoFieldsImported`.

**PageFeatureEditor_Import_Structure_ImportedPagesUsableUnderWrapper**: the structure of the imported pages becomes
elements of the target's tree under a wrapper, subtrees of other pages are pruned, and the pages read back as usable.
This scenario is tested by `PageFeatureEditor_Import_Structure_ImportedPagesUsableUnderWrapper`.

**PageFeatureEditor_Import_Structure_AppendsToExistingTreeWithAnnotations**: structure is appended to a tagged target
without losing its own, with keys that do not collide, and the annotation of an imported page keeps its element. This
scenario is tested by `PageFeatureEditor_Import_Structure_AppendsToExistingTreeWithAnnotations`.

**PageFeatureEditor_Import_Structure_RoleMapAndClassConflicts_Resolved**: a custom type the target maps differently is
given the standard type the source resolves it to, other entries are added to the role map, and a class the target
defines is renamed. This scenario is tested by `PageFeatureEditor_Import_Structure_RoleMapAndClassConflicts_Resolved`.

**PageFeatureEditor_Import_Structure_OptionOffOrNothingTagged_NoTreeCreated** (boundary): the structure of a source is
left out when the option is off, and when it has none for the imported pages. This scenario is tested by
`PageFeatureEditor_Import_Structure_OptionOffOrNothingTagged_NoTreeCreated`.

**PageFeatureEditor_Import_Info_CopiedOnlyWhenRequestedAndTargetHasNone**: the document information and XMP metadata
of the source are taken only when the option is on and the target has none. This scenario is tested by
`PageFeatureEditor_Import_Info_CopiedOnlyWhenRequestedAndTargetHasNone`.

**PageFeatureEditor_RemovePage_Outlines_DropsItemsOfRemovedPage**: removing a page drops the outline items that lead to
it, fixing the links and counts. This scenario is tested by
`PageFeatureEditor_RemovePage_Outlines_DropsItemsOfRemovedPage`.

**PageFeatureEditor_RemovePage_Outlines_ParentWithKeptKidsStaysPlain**: a parent item whose own page is removed stays as
a plain item while it has kept kids. This scenario is tested by
`PageFeatureEditor_RemovePage_Outlines_ParentWithKeptKidsStaysPlain`.

**PageFeatureEditor_RemovePage_Forms_RemovesFieldsOfRemovedPage**: removing a page takes its widgets out of their
fields, and fields and parents left without widgets out of the form, while fields with other widgets stay. This
scenario is tested by `PageFeatureEditor_RemovePage_Forms_RemovesFieldsOfRemovedPage`.

**PageFeatureEditor_RemovePage_Structure_PrunesEmptiedElementsAndKeepsOthersUsable**: removing a page removes its
structure content, prunes the elements left empty, drops the parent tree keys, and leaves the other pages usable;
moving a page changes nothing in the structure. This scenario is tested by
`PageFeatureEditor_RemovePage_Structure_PrunesEmptiedElementsAndKeepsOthersUsable`.

**PageFeatureEditor_Options_Defaults_ImportFeaturesButNotInfo**: the default options import outlines, form fields,
and structure but not the document information, and the options are immutable values with a shared default instance.
This scenario is tested by `PageFeatureEditor_Options_Defaults_ImportFeaturesButNotInfo`.

**PageFeatureEditor_Import_NullOptions_UsesDefaults** (boundary): a null options argument means the default options for
`ImportPages` and `AppendDocument`. This scenario is tested by `PageFeatureEditor_Import_NullOptions_UsesDefaults`.

**PageFeatureEditor_Import_Outlines_VeryDeepOutline_DepthBounded** (boundary): a chain of 80 nested outline items that
all lead to the imported page is imported to a depth of 64 items, without an exception. This scenario is tested by
`PageFeatureEditor_Import_Outlines_VeryDeepOutline_DepthBounded`.

**PageFeatureEditor_Import_Structure_UnmergeableTargetTree_RefusedUnlessOff** (error path): a target whose structure
tree root is a direct dictionary refuses an import of tagged pages with `InvalidOperationException`, and the same
import with `ImportStructure` off adds the page. This scenario is tested by
`PageFeatureEditor_Import_Structure_UnmergeableTargetTree_RefusedUnlessOff`.
