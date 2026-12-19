### NameTreeReader

![Document Structure](DocumentView.svg)

#### Purpose

The internal `NameTreeReader` unit looks a key up in a PDF name tree (ISO 32000-2 §7.9.6), the structure that holds the
named destinations of a document and its embedded files, and reads every key and value pair of a tree. It tolerates the
damage found in real files (missing or wrong `/Limits`, shared nodes, cycles, damaged objects, name keys instead of
string keys) and bounds the work a hostile tree can cause. It also provides the tolerant resolution shared by the
readers of document structure. New in PdfKit.

Source file: `src/DemaConsulting.PdfKit.Core/Document/NameTreeReader.cs`.

#### Data Model

A static class without state. Constants: `MaxDepth` = 32 (levels below the root that are followed) and `MaxNodes` =
1,048,576 (tree entries examined per lookup over both passes: the root, each `/Kids` entry, and each `/Names` pair). A
private `SearchBudget` counts the examined entries against the limit across the passes of one lookup. The internal
nested `KidsFrame` (a `/Kids` array, the depth of its kids, and the index of the next entry) is one level of a lazy
walk, shared with `NumberTreeReader`; a walk holds at most `MaxDepth` frames however long the arrays are.

#### Key Methods

**Find(root, key, resolver)** and **Find(root, key, resolver, maxNodes)**: the first passes `MaxNodes`; the second
lets tests prove the bound with small budgets.

1. Resolve the root tolerantly; anything but a dictionary means there is no tree.
2. Pass 1 (guided): the root costs one unit and its `/Names` pairs are compared with the key as bytes (string or name
   keys, an odd last element ignored), each pair charged one unit **before** its key is resolved, so many distinct
   leaves sharing one huge `/Names` array pay for every pair they scan, and a budget spent during a scan ends the scan
   and the search. Then depth first in kid order with an explicit stack of lazy kids frames: each `/Kids` entry is
   charged one unit **before** it is resolved (so repeated references, entries that are not dictionaries, and kids
   excluded by their limits all cost their unit, and a huge `/Kids` array is never materialized); an entry that
   resolves to a node not yet visited in this pass (a reference-identity set) is skipped when its `/Limits` are an
   array of two string or name keys that exclude the key (a byte-wise ordinal comparison), otherwise its `/Names` pairs
   are compared with the key (charged as above) and, when it is above `MaxDepth`, a frame for its `/Kids` is pushed so
   its kids are searched next. A node at `MaxDepth` is searched for its own pairs only, and is not marked as visited, so
   a shorter path to it later in `/Kids` still searches its kids: the answer does not depend on the order of the kids
   (the budget bounds any repeated visit). Kids without valid limits are always searched.
3. Pass 2 (only when pass 1 found nothing and excluded some kid): the same search without the limits, so wrong limits
   cannot hide a key.
4. Both passes stop when the shared budget is spent, whether on a kid entry or on a pair, and the lookup then finds
   nothing; the value found is returned resolved.

**TryResolve(value, resolver)**: resolves a value and returns `null` instead of throwing a `PdfException`; used here
and by `PdfAnnotation`, `PdfAction`, `PdfDestination`, and `PdfDocument`'s destination lookups.

**ReadAll(root, resolver, out cutoff)** and **ReadAll(root, resolver, maxNodes, out cutoff)** (added after
`0.1.0-beta.1`): reads every pair of the tree for callers that list entries (the embedded files), the name-keyed sibling
of `NumberTreeReader.ReadAll` with the same walk: the `/Limits` are ignored, the root costs one unit, each `/Kids` entry
and each `/Names` pair is charged one unit before it is resolved, the walk uses the lazy kids frames to at most
`MaxDepth` levels, a node is read once (a reference-identity set), and a spent budget stops the read with
`Cutoffs.Entries` set. A node at `MaxDepth` with a non-empty `/Kids` array is not read from that position (neither its
pairs nor its kids) and is not marked as read, so a shorter path to it later in `/Kids` still reads it in full, whatever
the order of the kids; the node counts as `Cutoffs.Depth` only when no path read it in the end (the read goes on with
the rest of the tree). `Cutoffs` is a set of flags (`None`, `Depth`, `Entries`), so a caller reports the entry limit and
the depth limit with their own limit values; both can be set by one read. The result is a list in tree order of resolved
keys (a string or a name; other keys and an odd last element are skipped) and unresolved values; a key that occurs twice
is kept twice, because the caller decides what a repeat means.

#### Error Handling

Never throws for malformed trees: nodes, keys, and values that cannot be loaded are absent, cycles and repeated nodes
are visited once, and the depth and entry limits end the search or the read. Null arguments throw
`ArgumentNullException` and a budget below 1 throws `ArgumentOutOfRangeException`; `ObjectDisposedException` from the
resolver propagates. Stateless and thread-safe for a resolver that is safe on the calling thread.

#### Dependencies

- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `IPdfObjectResolver`.
- **PdfException** — the damage it tolerates.

#### Callers

- **PdfDocument** — `FindNamedDestination` searches the `/Names /Dests` tree; the destination lookups resolve
  tolerantly.
- **PdfEmbeddedFiles** — `ReadAll` of the `/Names /EmbeddedFiles` tree.
- **PdfAnnotation** and **PdfAction** — tolerant resolution.
- **NumberTreeReader** — tolerant resolution and the lazy kids frame.
