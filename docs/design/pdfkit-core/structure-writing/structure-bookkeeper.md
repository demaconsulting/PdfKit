### StructureBookkeeper

![StructureWriting Structure](StructureWritingView.svg)

#### Purpose

The internal `StructureBookkeeper` unit keeps the numbers that tie tagged content to its structure elements: a parent
tree key for every page, form XObject, and annotation that has structure, the marked-content identifiers (MCIDs) handed
out per page and form, and the parent tree written from them. MCIDs are unique only within one content stream (ISO
32000-2 §14.7.4.4), so each page and each form counts from 0 on its own. The unit keeps the keys collision free by
starting its one counter after the keys of a parent tree that already exists, and it writes the parent tree again at
every save without leaving the nodes of earlier saves behind. New in PdfKit.

Source file: `src/DemaConsulting.PdfKit.Core/StructureWriting/StructureBookkeeper.cs`.

#### Data Model

A sealed class created by `PdfStructureBuilder` with the pairs of the document's existing parent tree (or none) and
the first key to hand out; not thread-safe. State: the fixed entries (the existing pairs and the annotation entries,
by key), the owners (pages and forms) by identity of their key object and in the order they got a key, the next key
(`NextKey`, written as `/ParentTreeNextKey`; it never exceeds `Int64.MaxValue`, and from there on `GetOrAdd` and
`AddAnnotation` throw `InvalidOperationException` before recording anything instead of wrapping), and a pool of the
identities of the node objects written so far.

Each owner has a `ContentOwnerEntry`: the owner (a page or a form), its parent tree key, the references of the elements
of its MCIDs (the position in the list is the MCID), the marked-content reference dictionaries of a form that still
need the form's stream and page, and the page a form is painted on (null for a page and for a form not yet painted).

#### Key Methods

**GetOrAdd(ownerKey, owner)**: returns the entry of a page (keyed by its dictionary) or of a form, giving it the next
key the first time and none again. **Find(ownerKey)** returns the entry or null. **Owners** lists the owners in the
order they got their keys.

**AddAnnotation(element)**: records the element of an annotation under the next key and returns the key for the
annotation's `/StructParent`.

**AddPageEntry(elements)**: records the elements of the marked content of an imported page (the element of each MCID,
null for an MCID no element uses) under the next key and returns the key for the page's `/StructParents`. Like
`AddAnnotation`, it throws `InvalidOperationException` before recording anything when no key is left.

**RemoveKey(key)**: drops the fixed entry of a key, for a page or annotation that left the document.
**RemoveOwner(ownerKey)**: forgets a page or form the bookkeeper numbered, with its entry in the parent tree and its
place in the owner order.

**WriteParentTree(add, set)**: builds the pairs from the fixed entries and, for every owner, the array of the elements
of its MCIDs, and writes them as a balanced number tree with `TreeWriter`, in key order. The nodes come in a fixed
order: the object of an earlier write at the same position is replaced through `set`, and only the nodes beyond the
pool are added through `add`. The tree only grows, so no node of an earlier write is left over and saving a document
again does not enlarge the file. Returns the reference to the root of the tree.

#### Error Handling

Throws nothing of its own: the builder checks its arguments, and the callbacks propagate their exceptions. A key is
handed out only once, so an owner or annotation never gets two parent tree keys.

#### Dependencies

- **Objects subsystem** — `PdfObject`, `PdfArray`, `PdfDictionary`, `PdfReference`, and `PdfObjectId`.
- **TreeWriter** (Document subsystem) — writes the balanced number tree.
- **Document subsystem** — `PdfPage` is the page a form is painted on.

#### Callers

- **PdfStructureBuilder** — creates the bookkeeper (from the existing parent tree when the document has one), asks it
  for MCID keys and annotation keys, and writes the parent tree from `Complete` at every save.
- **PageFeatureEditor** (Document subsystem) — through the builder, asks for page and annotation keys of imported
  pages (`AddPageEntry`, `AddAnnotation`) and drops the keys and owners of removed pages (`RemoveKey`, `RemoveOwner`).
