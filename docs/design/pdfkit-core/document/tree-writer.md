### TreeWriter

![Document Structure](DocumentView.svg)

#### Purpose

The internal `TreeWriter` unit writes the key and value pairs of a PDF number tree or name tree (ISO 32000-2 §7.9.6 and
§7.9.7) as a balanced tree of small nodes, such as the parent tree and the ID tree of a tagged document. It is the
writing counterpart of `NumberTreeReader` and `NameTreeReader`. A single node holding every pair would be one huge
array that every save rewrites and that a reader cannot search cheaply, and a chain of nodes would be deeper than the
32 levels the readers follow; a balanced tree keeps every node small and the depth logarithmic. New in PdfKit.

Source file: `src/DemaConsulting.PdfKit.Core/Document/TreeWriter.cs`.

#### Data Model

A static class without state. The constant `NodeSize` = 32 is the largest number of pairs in a leaf node and of kids
in an intermediate or root node. The keys of the entries are the `PdfName` values `Nums` (number tree leaves), `Names`
(name tree leaves), and `Limits`. Two private records carry the work: `TreePair` (a key as a `PdfInteger` or a
`PdfString`, and its value) and `TreeNode` (the reference of a written node and the lowest and highest keys below it).
The writer does not store nodes: each one is handed to a callback that stores it as an indirect object and returns
its reference, so that the caller decides how objects are numbered.

#### Key Methods

**WriteNumberTree(pairs, addNode)**: refuses a null list or callback (`ArgumentNullException`) and keys that are not
strictly ascending (`ArgumentException`), checking all keys before any node is written, then writes the pairs with
`Nums` as the leaf entry and integer keys. **WriteNameTree(pairs, addNode)**: the same for byte-array keys, which must
be in strictly ascending byte order (compared as unsigned bytes), written as string keys under `Names`. Both return the
reference of the root.

**Write(pairs, leafKey, addNode)** (private): the single implementation.

1. A tree of at most `NodeSize` pairs, an empty tree included, is one root node holding the flattened pairs under the
   leaf key, an empty array when there are none, and no limits (a root has none).
2. A larger tree is written bottom up. The pairs are split into leaf nodes of `NodeSize` pairs, the last one smaller,
   each with `/Limits` holding its lowest and highest key; the leaves are the first level.
3. While a level holds more than `NodeSize` nodes, its nodes are grouped `NodeSize` at a time under intermediate nodes
   with `/Kids` and `/Limits` that span their group, which form the next level.
4. When at most `NodeSize` nodes remain, they become the `/Kids` of the root, which has no `/Limits`.

The nodes are produced in a fixed order, leaves first, then each level above, the root last, so that a caller that
writes the same tree again reuses the same objects when the shape of the tree has not changed. Every node except the
root holds at most `NodeSize` pairs or kids, and the depth grows with the logarithm of the number of pairs to the base
`NodeSize`: 1,024 pairs need two levels (a root over 32 leaves) and 1,025 need three, far below the depth that
`NumberTreeReader` follows. **Flatten(pairs, start, count)** (private) writes a run of pairs as the alternating key and
value array of a leaf.

#### Error Handling

`ArgumentNullException` for a null list or callback, and `ArgumentException` for keys that are repeated or not in
ascending order, both before the first node is written. Exceptions of the callback propagate. Stateless and
thread-safe; the callback is called on the calling thread.

#### Dependencies

- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfInteger`, `PdfReference`, and
  `PdfObject`, the values of the nodes it builds and the values it carries.

#### Callers

- **StructureBookkeeper** and **PdfStructureBuilder** (StructureWriting subsystem) — write the parent tree (a number
  tree) and the ID tree (a name tree) of a tagged document at every save.
