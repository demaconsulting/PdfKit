### PageFeatureEditor

![Document Structure](DocumentView.svg)

#### Purpose

The `PageFeatureEditor` unit carries the document-level features that belong to pages when pages are imported into a
document, and removes them again when a page is removed: the outline items that lead to the pages, the form fields
whose widgets are on them, the logical structure of their tagged content, and the document information. The
`ObjectImporter` copies the pages and everything they draw; the features are not objects a page reaches (a page refers
to its widgets and its structure only by back references that the importer leaves out), so this unit finds them from
the source's catalog, keeps what leads to the imported pages, and joins it to the target's own outline, form, and
structure tree. New in PdfKit.

Source files: `src/DemaConsulting.PdfKit.Core/Document/PageFeatureEditor.cs`,
`src/DemaConsulting.PdfKit.Core/Document/PageFeatureEditor.Forms.cs`,
`src/DemaConsulting.PdfKit.Core/Document/PageFeatureEditor.Structure.cs`, and
`src/DemaConsulting.PdfKit.Core/Document/PageFeatureEditor.Removal.cs`.

#### Data Model

An internal sealed partial class, split by feature over four files, used for one import call (one instance, used
once) or, for removal, through a static method. An import instance holds:

- the source and the target `PdfDocument`, the `ObjectImporter` that copied the pages (its `ImportedPages` and
  `ImportedAnnotations` map source pages and annotations to their copies, and its `CopyValue` and `CopyFieldNode` copy
  the values features carry, so that fonts, resources, and actions are shared with the copied pages), the pages of
  the target after the import, and the `PdfImportOptions`;
- the bounds of every walk: at most 1,000,000 outline items or structure elements per operation, an outline depth of
  64 and a structure depth of 256, with the elements already visited so that a cycle is read once;
- for forms, the field nodes already created for the source's fields (by source dictionary identity), so a parent
  field shared by several widgets is created once;
- for structure, an in-memory model of the source elements that stay (`StructureNode` with its kids: nodes,
  marked-content references, and object references), the marked-content identifiers written per target page, the
  annotation elements written, and the results of retyping and class renaming.

#### Key Methods

**Import(source, target, importer, targetPages, options)**: runs the imports the options ask for, in this order:
information, outlines, form fields, structure. Each feature reads the source's catalog and leaves the target
unchanged when the source has nothing that leads to an imported page.

**ImportInfo**: with `CopyDocumentInfo`, a target with none of title, author, subject, and keywords takes the
source's title, author, subject, keywords, creator, and creation date (never the producer or modification date), and
the XMP packet when it has none; a packet that cannot be read or written is not carried.

**ImportOutlines**: walks the source outline (siblings through `/First` and `/Next`, kids recursively). `Classify`
decides each item by its destination, read from a direct `/Dest` or the `/D` of a `GoTo` action, and a named
destination resolved through the source's `/Dests` and `/Names` trees:

- a destination that leads to an imported page keeps the item, with an explicit `/Dest` array written for the copy of
  the page (the first copy when a page is imported more than once);
- a destination that leads to a page that was not imported, or cannot be resolved, drops the item unless it has kept
  descendants, in which case it is kept as a plain item without a destination;
- an item with no page destination of its own (no destination, or an action that is not `GoTo`) is kept as it is.

Kept items are copied (their other values with `CopyValue`) and linked with `/First`, `/Last`, `/Next`, `/Prev`,
`/Parent`, and `/Count` fixed; `/SE` is dropped. The new items are appended after the target's own root items, under
one new item titled `OutlineTitle` when it is set; the outline root is created when the target has none, and the
root's `/Count` is updated. Nothing is created when no item is kept.

**ImportForms**: finds the fields whose widgets are on imported pages from the annotations of every page copy (so a
page imported twice brings its fields twice, the second set being renamed as below; a widget is a field of its own,
or the kid of a field), creates the parent fields with `CopyFieldNode` (only the imported kids are
linked, so a field of other pages stays behind), and adds the top-level fields to the target's `/AcroForm /Fields`,
creating the form when the target has none. A field's `/T` that the target's form already uses is renamed with the
suffix `_2`, `_3`, and so on, until no top-level name is shared; fields of separate import calls are distinct fields.
The form's `/DR` is merged into the target's (an entry the target has wins); a top-level field without its own `/DA`
or `/Q` takes the source form's when it differs from the target's; the form-level `/DA` and `/Q` are copied when the
target form had no fields; `/NeedAppearances` is OR-ed. A signature field is imported empty: the importer drops its
`/V` and `/AP` (see *ObjectImporter*). The calculation order, JavaScript that names other fields, and XFA data are not
carried. With `ImportFormFields` off, the widgets stay on their pages but belong to no field.

**ImportStructure**: reduces the source structure tree (bounded, in logical order) to a model of the elements that
refer to imported content (marked-content references and object references to imported annotations) and the elements
that lead to them; subtrees that refer only to pages that were not imported, and elements left empty, are pruned
before any target object is created. When the model is not empty, `PdfStructureBuilder.OpenForEditing` opens the
target's tree (creating it, and marking the document tagged with `/MarkInfo`, when the target has none), and the model
is written as new elements that are kids of the root, or of one new element of the `StructureWrapper` type. An element
copy keeps the source's attributes but not `/ID` or `/Ref`; its `/Pg` and its object references point to the page and
annotation copies. `AssignParentTreeKeys` gives each imported page a new `/StructParents` key through
`StructureBookkeeper.AddPageEntry` (the element of each MCID), and each annotation a new `/StructParent` key through
`AddAnnotation`, and notes the page with `PdfStructureBuilder.NotePage` so that its tab order follows the structure.
`Retype` merges the role maps (the target's entry wins; an imported element whose custom type the target maps
differently gets the standard type the source's role map resolves it to) and `MapClass` merges the class maps by name
(an imported class that the target defines is renamed `Name_2`, `Name_3`, and so on); the catalog's `/Lang` is copied
when the target has none. Marked content inside form XObjects is not carried, and a page imported twice is tagged only
in its first copy.

**RemovePage(document, page, pageId)**: removes the features of a page that leaves a document: the outline items
whose destination is the page are dropped by the same rule as in an import (an item with kept descendants stays as a
plain item), with the links and counts fixed; the widgets of the page leave their fields, and a field or parent left
without widgets leaves the form; the structure content that refers to the page is removed, elements left empty are
pruned, and the parent tree keys of the page and of its annotations are dropped (the bookkeeping forgets the page).
Named destinations and link annotations of other pages are not edited. A structure tree that cannot be opened for
editing is left unchanged. `MovePage` needs no feature change, because a moved page keeps its identity.

#### Error Handling

`PdfFormatException` (or `PdfUnsupportedFeatureException`) propagates when a source or target object cannot be read.
`InvalidOperationException` is thrown when a value is nested too deeply to copy, or when the target's structure tree
cannot be appended to (the caller then imports with `ImportStructure` off); removal does not throw when the
structure tree cannot be opened for editing and leaves it unchanged. Every walk is bounded by item counts, depths,
and visited sets, so damaged
documents cannot loop or exhaust memory: items beyond a bound are dropped. The source is never changed. Not
thread-safe.

#### Dependencies

- **ObjectImporter** — the mappings of pages and annotations, `CopyValue`, and `CopyFieldNode`.
- **PdfImportOptions** — the choices of the import.
- **PdfDocument**, **PdfPage**, and **PdfDocumentInfo** — the documents, their catalogs, pages, information, XMP
  metadata, and the named destination lookup (`FindNamedDestination`, which reads the source's `/Dests` and `/Names`).
- **StructureRoleMap** (*Structure* subsystem) — the chain of a role map and the test for a standard type, to retype
  imported elements.
- **PdfStructureBuilder** and **StructureBookkeeper** (*StructureWriting* subsystem) — `OpenForEditing`, `GetMap`,
  `AddElementObject`, `NotePage`, `AddPageEntry`, `AddAnnotation`, `RemoveKey`, and `RemoveOwner`.
- **PdfStandardStructureType** — the standard type of the structure wrapper.
- **PdfDictionary**, **PdfArray**, **PdfReference**, **PdfName**, **PdfString**, and **PdfObject** — the values.

#### Callers

- **PdfDocument** — `ImportPages` and `AppendDocument` call `Import`; `RemovePage` calls `RemovePage`.
