### PageEditor

![Document Structure](DocumentView.svg)

#### Purpose

The `PageEditor` unit inserts, removes, and moves pages in a document's page tree (ISO 32000-2 §7.7.3), keeps the
tree's `/Count` entries correct, prunes nodes left empty, and keeps each moved or inserted page's effective
attributes, so that structural edits leave a valid tree in which every page looks as before. New in PdfKit.

Source file: `src/DemaConsulting.PdfKit.Core/Document/PageEditor.cs`.

#### Data Model

An internal static class without state. `InheritableKeys` lists `/Resources`, `/MediaBox`, `/CropBox`, and
`/Rotate`. `InsertionPoint` is an immutable record of where inserted pages go: the ancestors of the inserted pages
(root first, the last is their parent), the parent's identifier, and the position in the parent's kids.

#### Key Methods

**FindInsertionPoint(catalog, resolver, pages, index)**: checks 0 ≤ `index` ≤ page count. For an empty tree, the point
is the end of the root's kids (an empty `/Kids` array is created when missing). Otherwise the neighbor is the page at
`index`, or the last page when appending; the point is the neighbor's position in its parent's kids, plus one when
appending. The parent must be an indirect object. Nothing is changed, so a refused insertion leaves no trace.

**InsertAt(point, pages, resolver, applyDefaults)**: for each page in order, sets `/Parent` to the parent, applies the
defaults of the new position when requested, and inserts the reference into the parent's kids.

**Defaults of a new position**: a page without `/MediaBox` gets US Letter and one without `/Resources` an empty
dictionary (what a reader would use, made explicit); a page without `/CropBox` gets a copy of its media box, and one
without `/Rotate` gets 0, only when one of the new ancestors defines a valid value that the page would otherwise
inherit.

**Remove(pages, index, resolver)**: checks the index, removes the page from its parent's kids (found by reference
identity of the resolved kid), and walks up the ancestors removing each node left without kids from its own parent,
stopping below the root.

**Move(pages, fromIndex, toIndex, resolver)**: checks both indexes (equal indexes change nothing) and that the page is
indirect. The neighbor is the page at `toIndex` among the remaining pages (the last one when moving to the end); its
parent is checked to be indirect before anything changes. The page is then removed (with pruning), its position among
the parent's now current kids is found, and, when the parent changes, `Materialize` gives the page its own inherited
attributes before it is inserted with the defaults of its new position. Within the same parent no entry is added.

**Materialize(page, ancestors, resolver, copy)**: for each inheritable key the page does not define, copies the value
of the nearest ancestor whose value is valid (a dictionary for resources, a rectangle, a number for rotation): a
reference stays a reference, a direct container is copied so the page and the ancestor do not share it. The
`ObjectImporter` passes its own copier, which maps the values into the target document.

**UpdateCounts(catalog, resolver)**: walks the tree again with `PageTree.Build`, counts the pages below every node from
the pages' ancestors (the root counts all pages, even none), and writes `/Count` only where the existing value is not
an integer equal to the count, so unchanged nodes stay unmodified for incremental saves. Returns the new page list.

#### Error Handling

`ArgumentOutOfRangeException` for positions outside the page list; `PdfUnsupportedFeatureException` when the page to
move or the receiving parent is not an indirect object, or the root of the tree is itself a page;
`InvalidOperationException` when a page is not among its parent's kids (the page list is out of date) or a direct
value is too deeply nested to copy; `PdfFormatException` propagates from the page tree walk. Positions and the
receiving parent are checked before the tree is changed. Not thread-safe.

#### Dependencies

- **PageTree** — the page list, its ancestry (`PageTreeNode`), the root, and the default media box.
- **PdfPage** — the pages' dictionaries and ancestors, and `PdfRectangle` for validity checks and arrays.
- **PdfDictionary**, **PdfArray**, **PdfReference**, **PdfInteger**, **PdfName**, and **PdfObject** — the tree nodes.
- **ObjectParser** — the `MaxNestingDepth` bound for copying direct values.
- **PdfException** — `PdfUnsupportedFeatureException`.

#### Callers

- **PdfDocument** — `AddPage`, `InsertPage`, `RemovePage`, `MovePage`, and `ImportPages`.
- **ObjectImporter** — `Materialize` for imported pages.
