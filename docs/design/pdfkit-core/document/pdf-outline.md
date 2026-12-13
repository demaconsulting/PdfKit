### PdfOutline

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfOutline` unit reads the outline (bookmarks) of a document (ISO 32000-2 §12.3.3) into a snapshot: a tree of
items, each with a title, a level, a resolved destination, an action, an open state, a color, and a text style. The
outline is the author's own table of contents, so for an untagged document it is the best available evidence of
headings: the title is the heading, the level its depth, and the destination its page. The tree is a linked structure
of references that a damaged or hostile file can make cyclic, very long, or very deep, so the unit exists to give every
consumer one reading with one set of bounds instead of raw `Catalog` objects. New in PdfKit after `0.1.0-beta.1`, and
additive: nothing in the beta API changes.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfOutline.cs` (the snapshot collection),
`PdfOutline.Reader.cs` (the reader of the tree), `PdfOutlineItem.cs` (the item and the walk), and
`PdfOutlineItemStyles.cs` (the enumeration). `PdfDocument.Outline.cs` (the lazy property) belongs to the `PdfDocument`
unit. The issue kind `MetadataDefect`, its factory in `ExtractionIssueMapper`, and the shared `ExtractionIssueLog`
belong to the Extraction subsystem, which owns the issue model; `PdfAction` and `PdfDestination` belong to the
`PdfAction` unit and are reused unchanged.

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

Invariants: every item appears once in the tree (the reader tracks the dictionaries it has met by identity), the level
of a child is its parent's plus one and is below 64, and `TotalCount` equals the number of items reached by
`Descendants()`.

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

**Document level**: `PdfDocument.Outline` throws `ObjectDisposedException` when disposed, and otherwise reads and caches
the snapshot under a lock, so concurrent first accesses share one instance; a `PdfException` while loading the catalog
gives an outline without items. It is never null.

#### Error Handling

Malformed data never throws: links that cannot be used end their list and are reported as `PdfExtractionIssue` values of
kind `MetadataDefect`, entries of the wrong type read as absent, and every limit that cuts the read short is reported as
`LimitReached` with the `LimitName` `OutlineItems` or `OutlineDepth` and `IsTruncated` set, keeping the items read
before it. `NameTreeReader.TryResolve` turns `PdfException` into absence; `ObjectDisposedException` propagates. Each
distinct message is recorded once; at most 100 defects are kept, followed by one that says later ones are not recorded,
while limit issues are always kept.

**Approximations (the contract).** The snapshot does not follow later edits of the document. `/Last`, `/Prev`, and
`/Parent` are not used, so an outline whose forward links are damaged is read as far as they lead. A destination is
resolved once, when the outline is read, against the pages at that time. `/SE` (structure element) and the
`/Count` of an item are not interpreted beyond the open state.

#### Dependencies

- **NameTreeReader** — the shared tolerant resolution; **PdfForm** — the shared `ReadEntry` helper;
  **PdfEmbeddedFiles** — the shared `Truncate` text helper.
- **PdfAction** and **PdfDestination** — the action and destination readers, shared with link annotations.
- **Objects subsystem** — `PdfDictionary`, `PdfName`, `PdfString`, `PdfInteger`, `PdfNumber`, `PdfArray`,
  `IPdfObjectResolver`; **PdfException** — the damage it tolerates; **PdfDocument** — resolves references, destinations,
  and pages.
- **PdfExtractionIssue**, `PdfExtractionIssueKind`, `ExtractionIssueMapper`, and `ExtractionIssueLog` (Extraction
  subsystem, which owns the issue type, a deliberate exception to the usual direction of dependencies, as for
  `PdfPageLabels`).

#### Callers

- **PdfDocument** — `Outline`; the `info` command of the tool — the outline summary.
- Applications — read the table of contents, the headings of untagged documents, and their pages.
