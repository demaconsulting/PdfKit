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

**Build(catalog, resolver, issues)** (tolerant): the walk `PdfDocument.Pages` uses. The strict `Build` and `FindRoot`
stay as they are, because page editing must not rewrite a tree it cannot walk. The `Walk` object gets the issue list
(null for the strict walk) and differs in these places:

1. A node reached a second time is skipped and reported as `PageTreeCycle` (object identifier, and `parent`, the
   enclosing node, in the context).
2. A kid that is not a dictionary, including a reference to a missing object, and a kid (or a node below it) that
   cannot be loaded (`PdfException`, with the path restored to the parent) are skipped; one `SkippedPageTreeNode` issue
   per parent node carries `Count` of its skipped kids, and the context keys `notDictionary`, `loadFailed`, and
   `firstKidIndex`. Aggregating per parent keeps a node with a million garbage kids from producing a million issues.
3. A node deeper than `MaxDepth`, or one the stack space left cannot hold
   (`RuntimeHelpers.TryEnsureSufficientExecutionStack`), prunes its branch and reports `LimitReached` with the limit
   name `PageTreeDepth` and the value 64, instead of throwing.
4. A catalog without a `/Pages` dictionary, or a root that cannot be loaded, gives no pages and one
   `PageAccessFailure` issue (and the terminal error of rule 7).
5. At most `MaxIssues` (100) issues are recorded, then one `IssueLimitReached` issue with the limit name
   `PageTreeIssues`; later ones are dropped, except the terminal error of rule 7, which is always recorded.
6. An inheritable attribute (`/Resources`, `/MediaBox`, `/CropBox`, `/Rotate`) of a node that cannot be loaded
   (`PdfException`) is read as absent, so the page keeps the inherited or default value instead of being dropped by
   the per-kid handling of rule 2; one `PageAccessFailure` warning per attribute names the entry and the node.
7. When the walk recovers no page, one `PagesNotRecoverable` error is recorded last (directly, outside the cap of
   rule 5, so that it is never dropped after the issue limit) if the page access failed (rule 4, an exception that
   ended the walk, or a branch pruned by rule 3), or the root declares a `/Count` above zero (`ReadDeclaredCount`), or
   any node listed kids (counted as entries of every `/Kids` array visited): `ObjectId` of the root when it is known,
   `Count` the declared count (null when absent or when the root cannot be read), and the context keys `declaredCount`
   and `kidCount`. A readable tree with an empty `/Kids` and a count of zero or none is an empty document and records
   nothing. `CreateNotRecoverableIssue` builds the issue for the document too, for a catalog that cannot be read.
8. Messages that quote the message of an exception drop its final period (`IssueFactory.Cause`), so that the issue
   message is one sentence, and no message repeats a phrase of its own text.

**ReadDeclaredCount(root, resolver)**: the root's `/Count` when it resolves to an integer from 0 to `int.MaxValue`;
null when it is absent, of another type, negative, too large, or cannot be loaded (`PdfException`). `/Count` is
otherwise never used to read the tree.

**Rotation**: a number that is a whole multiple of 90 is normalized into 0 to 270 (so -90 becomes 270 and 450 becomes
90); any other number reads as 0, as other readers do; a non-number keeps the inherited value.

#### Error Handling

The strict `Build` throws `PdfFormatException` when the catalog has no `/Pages` dictionary or the tree is deeper than
`MaxDepth` (or, as a refusal, than the stack allows), and
propagates from the resolver when a node cannot be loaded. Everything else is tolerated: invalid attributes, kids that
are not dictionaries, a `/Pages` node without `/Kids`, and nodes reached twice, which are skipped so that a cycle ends
and no page appears twice. `/Count` is not used. `ArgumentNullException` is thrown for null arguments.

The tolerant `Build` never throws for a damaged tree; it records the damage as `PdfIssue` values as described above
(`PageTreeCycle`, `SkippedPageTreeNode`, `LimitReached`, `PageAccessFailure`, `PagesNotRecoverable`) and returns the
pages it could read. `ArgumentNullException` is thrown for null arguments, including the issue list.

#### Dependencies

- **PdfPage** — `PdfPage` and `PdfRectangle`.
- **PdfDictionary**, **PdfArray**, **PdfName**, and **PdfObject** — the tree nodes.
- **PdfException** — `PdfFormatException`.
- **PdfTextExtractor** — owns `PdfIssue` and its kinds, which the tolerant walk records.

#### Callers

- **PdfDocument** — builds the page list on first access with the tolerant walk and keeps its issues.
- **PageEditor** — finds the root, and walks the tree again (strictly) to rewrite counts after an edit.
