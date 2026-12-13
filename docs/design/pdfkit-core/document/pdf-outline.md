### PdfOutline

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfOutline` unit reads the outline (bookmarks) of a document (ISO 32000-2 §12.3.3) into a snapshot: a tree of
items, each with a title, a level, a resolved destination, an action, an open state, a color, and a text style. The
outline is the author's own table of contents, so for an untagged document it is the best available evidence of
headings: the title is the heading, the level its depth, and the destination its page. The tree is a linked structure
of references that a damaged or hostile file can make cyclic, very long, or very deep, so the unit exists to give every
consumer one reading with one set of bounds instead of raw `Catalog` objects. The unit is additive: no member of
an earlier release changes.

The unit also writes outlines: `PdfOutlineBuilder` (obtained from `PdfDocument.OutlineBuilder`) and the items it hands
out (`PdfOutlineItemBuilder`) build a hierarchy of titled items, each with a destination, an open state, and optionally
a color and bold or italic style, and write it as the catalog's `/Outlines` tree when the document is saved, so that
what the reader reads is what the builder wrote. The builder is the counterpart of the snapshot, and its limits are the
reader's limits, so a written outline is always read in full.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfOutline.cs` (the snapshot collection),
`PdfOutline.Reader.cs` (the reader of the tree), `PdfOutlineItem.cs` (the item and the walk),
`PdfOutlineItemStyles.cs` (the enumeration), `PdfOutlineBuilder.cs` (the writer of the tree), and
`PdfOutlineItemBuilder.cs` (an item being built). `PdfDocument.Outline.cs` (the lazy property and the builder property)
belongs to the `PdfDocument` unit. The issue kind `MetadataDefect`, its factory in `ExtractionIssueMapper`, and the
shared `ExtractionIssueLog` belong to the Extraction subsystem, which owns the issue model; `PdfAction`,
`PdfDestination`, and the destination writer `PdfDestinationTarget` belong to the `PdfAction` unit and are reused
unchanged.

#### Data Model

- **PdfOutline** (public sealed partial class implementing `IReadOnlyList<PdfOutlineItem>`, private constructor,
  created by `Read`): the list of top-level items, `Count`, the indexer, `TotalCount` (the items at every level),
  `Descendants()` (every item, pre-order), `IsTruncated`, and `Issues` (a snapshot of the log). The items are complete
  when `Read` returns, so the snapshot is immutable apart from the log.
- **PdfOutlineItem** (public sealed class, internal constructor): `Title`, `Level`, `Children`, `Destination`
  (`PdfDestination?`), `Action` (`PdfAction?`), `IsOpen`, `Color` (`IReadOnlyList<double>?`), `Style`
  (`PdfOutlineItemStyles`) with `IsBold` and `IsItalic`, `PageIndex` (`Destination?.PageIndex`), `Dictionary` (the
  document's own mutable dictionary), and `Descendants()` (the items below it, pre-order).
- **PdfOutlineItemStyles** (public `[Flags]` enumeration): `None` (0), `Italic` (1), and `Bold` (2); undefined bits are
  dropped.
- Bounds (internal constants): 100,000 items, 64 levels, 4,096 characters per title, and 100 defect issues (in
  `ExtractionIssueLog`).
- **PdfOutlineBuilder** (public sealed class, internal constructor, created by `PdfDocument.OutlineBuilder`): `Items`
  (the top-level `PdfOutlineItemBuilder` objects), `Count` (the items at every level), `ReplaceExisting`, and
  `Add(title, destination, isOpen, style)`. Internally it holds the document and the two callbacks that add and replace
  indirect objects, a changed flag, the root object it created, and the state of the outline the document had before the
  first write.
- **PdfOutlineItemBuilder** (public sealed class, internal constructor): `Title`, `Destination`
  (`PdfDestinationTarget`), `Level`, `Children`, `IsOpen`, `Style`, `Color` (`PdfColor?`, RGB only), `Add(...)` for a
  child, and the internal reference of the object the item is written to.

Invariants: every item appears once in the tree (the reader tracks the dictionaries it has met by identity), the level
of a child is its parent's plus one and is below 64, and `TotalCount` equals the number of items reached by
`Descendants()`. For the builder: an item's level is its parent's plus one and below 64, the builder never holds more
than 100,000 items, every item has a destination whose page belongs to the document, and the written `/Count` of an
item with children is its number of visible descendants, negative when the item is closed.

#### Key Methods

**Read(catalog, document)** (internal): returns an outline without items when the catalog has no `/Outlines` entry; an
entry that is not a dictionary is one `MetadataDefect` and also gives no items. Otherwise it marks the root as met and
reads the list that starts at its `/First`.

**ReadList(first, level)** (the reader): follows `/Next` from the first item. For each link: a link that does not
resolve to a dictionary is a `MetadataDefect` and ends the list; a dictionary that was met before (a cycle, or an item
listed under two parents) is a `MetadataDefect` and ends the list; when 100,000 items are kept the next one is a
`LimitReached` issue named `OutlineItems` and ends the whole read. Otherwise the item is counted and read with
`ReadItem`, in document order, so that an item is numbered before its children.

**ReadItem(dictionary, level)**: reads the children first when `/First` is present and the level below is under 64
(else a `LimitReached` issue named `OutlineDepth` and no children), then the values. The action is read with
`PdfAction.Read` and the destination with `PdfDestination.Read` for `/Dest`; when there is no `/Dest`, the destination
is the one of a `PdfGoToAction`. The title is a `PdfString` decoded with `ToText` and cut at 4,096 characters
(`PdfEmbeddedFiles.Truncate`, reported); a missing or wrongly typed title is a `MetadataDefect` and empty. `/Count` is
open when it is a positive integer. `/C` is the color when it is an array of three numbers, else null. `/F` keeps its
bits 1 and 2 when it is an integer.

**Descendants** (`PdfOutlineItem.Enumerate`): a depth-first pre-order walk with an explicit stack of the lists being
walked and the position in each, so it needs no recursion however deep the tree is (it is at most 64 levels).

**Document level**: `PdfDocument.Outline` throws `ObjectDisposedException` when disposed, and otherwise completes the
outline builder (when one was obtained), then reads and caches the snapshot under a lock, so concurrent first accesses
share one instance; a `PdfException` while loading the catalog gives an outline without items. It is never null.
Completing the builder discards the cached snapshot, so a snapshot read afterwards includes the written items.

**Add(title, destination, isOpen, style)** (builder, and the same on an item): checks the title (not null, at most 4,096
characters), the destination (not null, and its page belongs to the document, `PdfDestinationTarget.Validate`), the
style (defined bits only), the level (below 64), and the item count (below 100,000), then creates the item, attaches
it, and marks the builder changed. Nothing is written yet.

**Complete()** (builder, internal; called by every save and by `PdfDocument.Outline`): does nothing unless something
changed. The first time it takes the state of the document's existing outline (`ReadExisting`): the root dictionary, its
reference (a direct root is given an object of its own), the last top-level item found by following `/First` and `/Next`
once per item, and the root's visible count (`/Count`, else the number of top-level items). It then writes either a
fresh outline (`WriteFresh`: when `ReplaceExisting` is set or the document had none) or an appended one
(`WriteAppended`).

**WriteLevel(siblings, parent, before)**: every item has been given an object (`AssignReferences`, iterative, reusing
the objects of an earlier write), so each item's dictionary can name its neighbors. For each sibling it writes `/Title`
(`PdfString.FromText`: PDFDocEncoding when every character fits, else UTF-16BE with a byte order mark), `/Parent`,
`/Prev` and `/Next`, `/Dest` (`PdfDestinationTarget.ToObject`), `/C` when a color is set, `/F` when a style is set, and,
for an item with children, `/First`, `/Last`, and `/Count`. The recursion returns the number of items the parent shows
when it is open — each sibling plus, for an open sibling, the items below it — so `/Count` is that number for an open
item and its negative for a closed one, and the recursion depth is at most the 64 levels the builder allows.

**WriteFresh**: stores the root (`/Type /Outlines`, `/First`, `/Last`, and `/Count` of the visible items) in the object
the builder created for it and points the catalog's `/Outlines` at it; with no items it removes the entry when an
existing outline is being replaced (or the builder wrote one earlier) and otherwise writes nothing.

**WriteAppended**: writes the items with the existing last top-level item as the first new item's `/Prev`, sets that
item's `/Next` to the first new item (or the root's `/First` when the outline had no items), the root's `/Last`, and the
root's `/Count` to the existing count plus the visible new items. A later write with no items restores the existing
entries. The existing items are edited in place, so an incremental save writes exactly the changed objects.

Repeated completion is idempotent. The builder holds every item ever added and the `ExistingOutline` snapshot is taken
once, before the first write, so each later write rewrites all of the builder's items (the objects are reused) after the
same original tail, sets the tail's `/Next` and the root's `/First`, `/Last`, and `/Count` again from the snapshot plus
the visible count of the builder's items, and never links an item twice or leaves one outside the chain; items added to
an item that was already written are written with it. The regression tests save repeatedly, in full and incremental
mode, and walk the `/Next` chain.

#### Error Handling

Malformed data never throws: links that cannot be used end their list and are reported as `PdfExtractionIssue` values of
kind `MetadataDefect`, entries of the wrong type read as absent, and every limit that cuts the read short is reported as
`LimitReached` with the `LimitName` `OutlineItems` or `OutlineDepth` and `IsTruncated` set, keeping the items read
before it. `NameTreeReader.TryResolve` turns `PdfException` into absence; `ObjectDisposedException` propagates. Each
distinct message is recorded once; at most 100 defects are kept, followed by one that says later ones are not recorded,
while limit issues are always kept.

The builder throws for invalid input before anything changes: `ArgumentNullException` for a missing title or
destination, `ArgumentException` for a title longer than 4,096 characters or a destination whose page is not a page of
the document, `ArgumentOutOfRangeException` for a style with an undefined bit, `ArgumentException` for a color that is
not RGB, and `InvalidOperationException` for a 65th level or the 100,001st item. `Complete` can throw
`InvalidOperationException` when no object number is left.

**Approximations (the contract).** The snapshot does not follow later edits of the document, except that completing the
builder discards it. `/Last`, `/Prev`, and `/Parent` are not used by the reader, so an outline whose forward links are
damaged is read as far as they lead. A destination is resolved once, when the outline is read, against the pages at that
time. `/SE` (structure element) and the `/Count` of an item are not interpreted beyond the open state. The builder's
`IsOpen` has an effect only for an item with children (the `/Count` entry exists only for them), so a childless item
reads back as closed. `ReplaceExisting` must be set before the first write; later changes only affect how the builder's
own outline is rewritten. An existing outline whose items are direct objects, or whose list is broken before its end, is
appended after the last item that could be reached by reference.

#### Dependencies

- **NameTreeReader** — the shared tolerant resolution; **PdfForm** — the shared `ReadEntry` helper;
  **PdfEmbeddedFiles** — the shared `Truncate` text helper.
- **PdfAction** and **PdfDestination** — the action and destination readers, shared with link annotations.
  **PdfDestinationTarget** (the `PdfAction` unit) — the destination writer the builder uses.
- **PdfDocument** — the builder adds and replaces objects through it (the callbacks) and reads and edits its catalog;
  **PdfColor** — the title color; **PdfOutlineItemStyles** — the style.
- **Objects subsystem** — `PdfDictionary`, `PdfName`, `PdfString`, `PdfInteger`, `PdfNumber`, `PdfArray`,
  `IPdfObjectResolver`; **PdfException** — the damage it tolerates; **PdfDocument** — resolves references, destinations,
  and pages.
- **PdfExtractionIssue**, `PdfExtractionIssueKind`, `ExtractionIssueMapper`, and `ExtractionIssueLog` (Extraction
  subsystem, which owns the issue type, a deliberate exception to the usual direction of dependencies, as for
  `PdfPageLabels`).

#### Callers

- **PdfDocument** — `Outline` and `OutlineBuilder`; the save methods call the builder's `Complete`; the `info` command
  of the tool — the outline summary.
- Applications — read the table of contents, the headings of untagged documents, and their pages; write the bookmarks
  of a generated document.
