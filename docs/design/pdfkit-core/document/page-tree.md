### PageTree

![Document Structure](DocumentView.svg)

#### Purpose

The `PageTree` unit walks a document's page tree (ISO 32000-2 §7.7.3) and produces its pages in document order, each
with the effective values of the inheritable attributes `/Resources`, `/MediaBox`, `/CropBox`, and `/Rotate`. Ported
from the CanvasNet reader (same owner, MIT) and extended with crop box inheritance, tolerant handling of damaged trees,
and the public `PdfPage`.

Source file: `src/DemaConsulting.PdfKit.Core/Document/PageTree.cs`.

#### Data Model

A static class with the constants `MaxDepth` (64) and `DefaultMediaBox` (US Letter, 612 by 792 points). Each call keeps
its state in a private `Walk` object: the resolver, the set of visited node dictionaries (by reference identity,
which also catches cycles through references because the document returns one instance per object), and the pages
found, and the path of `/Pages` nodes from the root to the node being visited. The inherited attributes travel down
the recursion in an immutable record: resources, media box, crop box (each null when not yet defined), and rotation.

`PageTreeNode` is an immutable record of a node dictionary and its object identifier (null for a direct node). Each
page receives a copy of the path as its `Ancestors`, root first.

#### Key Methods

**Build(catalog, resolver)**: returns the pages.

1. Resolve the catalog's `/Pages`; it must be a dictionary.
2. Visit the root at depth 0 with nothing inherited.

**Visit(node, id, parent, depth)**:

1. Return when the node was visited before; throw when the depth exceeds `MaxDepth`, and refuse (with
   `PdfFormatException.EnsureSufficientStack`) when the stack space left on the calling thread runs low, so the
   recursion cannot overflow the stack of a thread of any size.
2. Apply the node's own attributes over the parent's: a `/Resources` dictionary, a valid `/MediaBox` or `/CropBox`
   (an array of four numbers, read with `PdfRectangle.TryRead`), and a numeric `/Rotate`. Invalid values are ignored.
3. Classify the node: `/Type /Pages`, or no `/Page` type and a `/Kids` array, is a node; anything else is a page.
4. For a page, default the media box to US Letter, limit the crop box to its overlap with the media box (the media box
   when there is none), default the resources to a new empty dictionary, and add a `PdfPage` with the next index, a
   copy of the path as its ancestors, and the crop box before limiting.
5. For a node, push it on the path, visit each kid that resolves to a dictionary at depth + 1, passing the kid's
   identifier when it is a reference, and pop it.

**FindRoot(catalog, resolver)**: resolves the catalog's `/Pages` to the root `PageTreeNode`, with its identifier when
it is a reference; used by page editing.

**Rotation**: a number that is a whole multiple of 90 is normalized into 0 to 270 (so -90 becomes 270 and 450 becomes
90); any other number reads as 0, as other readers do; a non-number keeps the inherited value.

#### Error Handling

`PdfFormatException` is thrown when the catalog has no `/Pages` dictionary or the tree is deeper than `MaxDepth` (or,
as a refusal, than the stack allows), and
propagates from the resolver when a node cannot be loaded. Everything else is tolerated: invalid attributes, kids that
are not dictionaries, a `/Pages` node without `/Kids`, and nodes reached twice, which are skipped so that a cycle ends
and no page appears twice. `/Count` is not used. `ArgumentNullException` is thrown for null arguments.

#### Dependencies

- **PdfPage** — `PdfPage` and `PdfRectangle`.
- **PdfDictionary**, **PdfArray**, **PdfName**, and **PdfObject** — the tree nodes.
- **PdfException** — `PdfFormatException`.

#### Callers

- **PdfDocument** — builds the page list on first access.
- **PageEditor** — finds the root, and walks the tree again to rewrite counts after an edit.
