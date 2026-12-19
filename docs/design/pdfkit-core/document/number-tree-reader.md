### NumberTreeReader

![Document Structure](DocumentView.svg)

#### Purpose

The internal `NumberTreeReader` unit reads the key and value pairs of a PDF number tree (ISO 32000-2 §7.9.7), the
integer-keyed sibling of the name tree, such as the structure parent tree of a tagged document and the page labels. It
reads the whole tree once into a map rather than searching it key by key, because its caller looks up many keys (one per
page, form XObject, and annotation): a key-by-key search of a tree with wrong `/Limits` costs the whole tree for every
key, one read costs it once. It tolerates the damage found in real files and bounds the work a hostile tree can cause.
New in PdfKit.

Source file: `src/DemaConsulting.PdfKit.Core/Document/NumberTreeReader.cs`.

#### Data Model

A static class without state. Constants: `MaxDepth` = 32 (levels below the root that are followed) and `MaxNodes` =
1,048,576 (tree entries read per tree: the root, each `/Kids` entry, and each pair). The walk holds one
`NameTreeReader.KidsFrame` per level (a `/Kids` array, the depth of its kids, and the index of the next entry), so at
most `MaxDepth` frames however long the arrays are. The result is a read-only map from the integer key (`long`) to the
value as written (references unresolved, so a value is loaded only when it is looked up).

#### Key Methods

**ReadAll(root, resolver, out cutoff)** and **ReadAll(root, resolver, maxNodes, out cutoff)**: the first
passes `MaxNodes`; the second lets callers impose their own budget (the structure tree passes its node limit) and lets
tests prove the bound with small budgets. `cutoff` is the `NameTreeReader.Cutoffs` set of flags that says why a read
ended early (`Entries`: the budget; `Depth`: a branch below `MaxDepth`).

1. Resolve the root tolerantly (with `NameTreeReader.TryResolve`); anything but a dictionary means there is no tree
   and gives an empty map.
2. Charge the root one unit and read its own `/Nums` pairs, then walk depth first in kid order with an explicit stack
   of lazy kids frames. Each `/Kids` entry is charged one unit **before** it is resolved, so repeated references and
   entries that are not dictionaries cost their unit too and a huge `/Kids` array is never materialized. An entry that
   resolves to a node not yet read (a reference-identity set) has its `/Nums` pairs read in order, each costing one
   unit: a key that resolves to an integer is added unless already present (the first value wins); other keys and an
   odd last element are skipped. When the node is above `MaxDepth` a frame for its `/Kids` is pushed, so its kids are
   read next. A node at `MaxDepth` with a non-empty `/Kids` array is not read from that position and is not marked as
   read, so a shorter path to it later in `/Kids` still reads it in full, whatever the order of the kids; it counts as
   `Cutoffs.Depth` only when no path read it in the end (the read goes on with the rest of the tree). `/Limits` is not
   used, so wrong limits cannot hide a key.
3. When the budget is spent the read stops and `Cutoffs.Entries` is set; the map holds what was read.

#### Error Handling

Never throws for malformed trees: nodes and keys that cannot be loaded are absent, repeated nodes and cycles are read
once, and the depth and budget limits end the read. A null resolver throws `ArgumentNullException` and a budget below 1
throws `ArgumentOutOfRangeException`; `ObjectDisposedException` from the resolver propagates. Stateless and
thread-safe for a resolver that is safe on the calling thread.

#### Dependencies

- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfInteger`, `IPdfObjectResolver`.
- **NameTreeReader** — the tolerant resolution and the lazy kids frame (`KidsFrame`) shared by the readers of document
  structure.

#### Callers

- **PdfStructureTree** (Structure subsystem) — reads the `/ParentTree` once, together with the tree, with its
  node limit as the budget.
- **PdfPageLabels** — reads the `/PageLabels` tree once with the default budget.
