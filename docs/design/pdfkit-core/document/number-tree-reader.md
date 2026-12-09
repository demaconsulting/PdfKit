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
1,048,576 (nodes and pairs read per tree). The result is a read-only map from the integer key (`long`) to the value as
written (references unresolved, so a value is loaded only when it is looked up).

#### Key Methods

**ReadAll(root, resolver, out isTruncated)** and **ReadAll(root, resolver, maxNodes, out isTruncated)**: the first
passes `MaxNodes`; the second lets callers impose their own budget (the structure tree passes its node limit) and lets
tests prove the bound with small budgets.

1. Resolve the root tolerantly (with `NameTreeReader.TryResolve`); anything but a dictionary means there is no tree
   and gives an empty map.
2. Walk depth first in kid order with an explicit stack. Each node is read once (a reference-identity set) and costs
   one unit of the budget. Its `/Nums` pairs are read in order, each costing one unit: a key that resolves to an
   integer is added unless already present (the first value wins); other keys and an odd last element are skipped.
   Its `/Kids` are pushed in reverse order when the node is above `MaxDepth`; kids that are not dictionaries are
   skipped. `/Limits` is not used, so wrong limits cannot hide a key.
3. When the budget is spent the read stops and `isTruncated` is set; the map holds what was read.

#### Error Handling

Never throws for malformed trees: nodes and keys that cannot be loaded are absent, repeated nodes and cycles are read
once, and the depth and budget limits end the read. A null resolver throws `ArgumentNullException` and a budget below 1
throws `ArgumentOutOfRangeException`; `ObjectDisposedException` from the resolver propagates. Stateless and
thread-safe for a resolver that is safe on the calling thread.

#### Dependencies

- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfInteger`, `IPdfObjectResolver`.
- **NameTreeReader** — the tolerant resolution shared by the readers of document structure.

#### Callers

- **PdfStructureTree** (Structure subsystem) — reads the `/ParentTree` once, on the first reverse lookup, with its
  node limit as the budget.
