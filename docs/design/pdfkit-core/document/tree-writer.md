### TreeWriter

![Document Structure](DocumentView.svg)

#### Purpose

The internal `TreeWriter` unit writes the key and value pairs of a PDF number tree or name tree (ISO 32000-2 §7.9.6 and
§7.9.7) as a balanced tree of small nodes, such as the parent tree and the ID tree of a tagged document. It is the
writing counterpart of `NumberTreeReader` and `NameTreeReader`. A single node holding every pair would be one huge
array that every save rewrites and that a reader cannot search cheaply, and a chain of nodes would be deeper than the
32 levels the readers follow; a balanced tree keeps every node small and the depth logarithmic. New in PdfKit.

Two companion internal classes serve the writers of the catalog's name trees (`/Names /Dests` and
`/Names /EmbeddedFiles`). `TreeNodePool` is the node callback that reuses the objects of an earlier write, so that
saving a document again does not leave a tree per save behind. `NameTreeEditor` merges new entries into one of the name
trees of the catalog: it reads the existing tree, replaces the entries with the same key, writes the merged tree with
`TreeWriter`, and points the names dictionary at the new root.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `TreeWriter.cs`, `TreeNodePool.cs`, and
`NameTreeEditor.cs`.

#### Data Model

A static class without state. The constant `NodeSize` = 32 is the largest number of pairs in a leaf node and of kids
in an intermediate or root node. The keys of the entries are the `PdfName` values `Nums` (number tree leaves), `Names`
(name tree leaves), and `Limits`. Two private records carry the work: `TreePair` (a key as a `PdfInteger` or a
`PdfString`, and its value) and `TreeNode` (the reference of a written node and the lowest and highest keys below it).
The writer does not store nodes: each one is handed to a callback that stores it as an indirect object and returns
its reference, so that the caller decides how objects are numbered.

**TreeNodePool** (internal sealed class; constructor takes the callbacks that add an indirect object and replace one):
holds the identities of the objects it has added (`Ids`, `Count`) and the number used by the write in progress.
**Begin()** starts a write; **Node(node)** stores the node in the next pooled object (replacing it) or, when the pool
has none left, adds an object and remembers it, and returns its reference; **Retire()** replaces the pooled objects the
write did not use with the null object.

**NameTreeEditor** (internal sealed class; constructor takes the document, the key of the tree in the names dictionary,
and a pool). It keeps no other state.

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

**NameTreeEditor.Write(additions)**: refuses a null list (`ArgumentNullException`); resolves the catalog's `/Names`
dictionary, creating it as a direct dictionary of the catalog when there is none; reads the existing tree with
`NameTreeReader.ReadAll` (an existing tree that is truncated by the reader's bound is refused with
`InvalidOperationException`, because merging would lose entries); puts its pairs, then the additions, into a sorted
dictionary ordered by unsigned byte comparison of the keys, so that an addition replaces an existing entry with the same
key; then calls `pool.Begin()`, writes the merged pairs with `WriteNameTree` and `pool.Node`, stores the new root as the
tree's entry in the names dictionary, and calls `pool.Retire()`. The other entries of the names dictionary, and the
catalog's legacy `/Dests` dictionary, are untouched. Values are kept as the reader returns them (references stay
references, direct values stay direct).

#### Error Handling

`ArgumentNullException` for a null list or callback, and `ArgumentException` for keys that are repeated or not in
ascending order, both before the first node is written. Exceptions of the callback propagate. Stateless and
thread-safe; the callback is called on the calling thread.

#### Dependencies

- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfInteger`, `PdfReference`, and
  `PdfObject`, the values of the nodes it builds and the values it carries.
- **NameTreeReader** — the editor reads the existing tree with it; **PdfDocument** — the editor reads and changes its
  catalog, and the pool adds and replaces its objects through callbacks.

#### Callers

- **StructureBookkeeper** and **PdfStructureBuilder** (StructureWriting subsystem) — write the parent tree (a number
  tree) and the ID tree (a name tree) of a tagged document at every save.
- **PdfNamedDestinationBuilder** — writes the `/Names /Dests` name tree through `NameTreeEditor` and `TreeNodePool`.
