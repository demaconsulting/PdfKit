### ResourceRegistry

![Content Structure](ContentView.svg)

#### Purpose

The `ResourceRegistry` unit gives the resources that content uses their objects and names. `ResourceRegistry` names a
resource reference in the resource dictionary of one page or form, uniquely per category and without overwriting
existing names; `DocumentResourceCache` adds each font, image, graphics state, shading, and shading pattern to a
document once, so that every page and form of the document shares the same object, draws the transparency group of each
soft mask and the cell of each tiling pattern once per document, and completes the document's fonts when the document
asks for its final objects. `StreamContentTarget` is the content target for a content stream that is neither a page nor
a form of the caller (the group of a soft mask and the cell of a tiling pattern).

Source files: `src/DemaConsulting.PdfKit.Core/Content/ResourceRegistry.cs`, `Content/DocumentResourceCache.cs`, and
`Content/StreamContentTarget.cs`.

#### Data Model

`ResourceRegistry` (internal sealed class) holds the target `Resources` dictionary, the resolver, and per category
used so far a private `Category` record: the category subdictionary (edited in place) and a
`Dictionary<PdfReference, PdfName>` of the names of the references it holds. The static category names are
`FontCategory` (`/Font`), `XObjectCategory` (`/XObject`), `ExtGStateCategory` (`/ExtGState`), `PatternCategory`
(`/Pattern`, name prefix `P`), and `ShadingCategory` (`/Shading`, name prefix `Sh`).

`DocumentResourceCache` (internal sealed class) holds the document's `AddObject` callback (wrapped, see below), an
optional discard callback, the resolver, and eight
dictionaries: `PdfFont` → `PdfFontResource`, `PdfImage` → `PdfReference`, `PdfSoftMaskDefinition` → `PdfReference`
(the mask's group form), and `PdfShading` → `PdfReference` keyed by reference identity, `PdfExtGState` → `PdfReference`
keyed by value (record equality), (`PdfShading`, `PdfMatrix`) → `PdfReference` for shading patterns (shading by
identity, matrix by value), `PdfTilingPattern` → the drawn cell (its resources and content bytes) by identity, and
(`PdfTilingPattern`, `PdfMatrix`) → `PdfReference` for the pattern streams. A list keeps the font resources in the order
they were created, the order in which they are completed, and sets of the soft masks and tiling patterns whose group or
cell is being drawn guard against one that uses itself. A journal (a list of undo actions) and a depth counter make the
drawing of a callback a transaction: while a transaction is open, the wrapped `AddObject` records the discard of each
object it adds, and every insertion into one of the dictionaries (and into the font order) records its removal.

`StreamContentTarget` (internal sealed class, an `IContentTarget`) holds a `Resources` dictionary of its own, its
registry, and the delegate that builds the stream from the resources and the content bytes. Its `Owner` is the target
itself, which is neither a page nor a form, so the builder neither tags nor guards untagged drawing in it.

#### Key Methods

**ResourceRegistry.GetName(category, prefix, reference)**: on the first use of a category, resolves its entry; a
dictionary (direct, or followed through a reference) is used in place, anything else is replaced by a new direct
dictionary; the references it already holds are indexed (the first name of a reference wins). A reference already
indexed returns its name; otherwise the first `{prefix}{n}` (n = 1, 2, …) that the live category dictionary does not
contain is added for the reference and returned. A second registry over the same dictionary indexes the names the
first added, so a page keeps one name per resource across builders.

**DocumentResourceCache.GetFont(font)**: `font.CreateResource(AddObject)` on first use, cached per instance and
appended to the completion order.

**DocumentResourceCache.CompleteFonts(setObject)**: calls `PdfFontResource.Complete(setObject)` on every cached font
resource once, in the order the fonts were first used, so saved output is deterministic. The document passes its
change tracker's `Set` as the callback, before every save and before its pages are imported elsewhere; resources of
fonts that embed nothing do nothing.

**DocumentResourceCache.GetImage(image)**: `image.AddTo(AddObject)` on first use, cached per instance.

**DocumentResourceCache.GetGraphicsState(state)**: on first use of a state (by value), builds the `/SMask` entry of its
soft mask, if any (`PdfSoftMaskDefinition.CreateEntry`, with the group reference from `GetSoftMaskGroup`), and adds
`state.ToDictionary(softMask)` through `AddObject`; later uses return the same reference.

**DocumentResourceCache.GetShading(shading)** and **GetShadingPattern(shading, matrix)**: on first use add
`shading.ToDictionary()` (cached per instance), respectively `<</Type /Pattern /PatternType 2 /Shading ref [/Matrix
…]>>` (cached per shading instance and matrix; the matrix is left out for the identity, and the shading is added through
`GetShading`, so patterns of different matrices share it), through `AddObject`; later uses return the same reference.

**DocumentResourceCache.GetTilingPattern(pattern, matrix)**: returns the cached stream of a pattern instance and matrix;
otherwise draws the cell on first use of the pattern (marks it in progress, and a pattern that is already in progress
throws `InvalidOperationException`; runs the drawing as a transaction: creates a `PdfContentBuilder` on a
`StreamContentTarget` whose delegate keeps the
resources and the content bytes; runs the pattern's callback; finishes the builder when the callback did not; clears the
in-progress mark in a `finally`), keeps the drawn cell per pattern instance, and adds
`pattern.CreateStream(resources, content, matrix)` through `AddObject`, so patterns of different matrices share the
cell. A failure of the callback is rolled back (see *Transactions*) and leaves no object and no cache entry behind.

**DocumentResourceCache.GetSoftMaskGroup(mask)**: returns the cached group form of a mask instance; on first use marks
the mask in progress (a mask that is already in progress throws `InvalidOperationException`), runs the drawing as a
transaction (creates a
`PdfContentBuilder` on a `StreamContentTarget` whose delegate adds `mask.CreateGroupForm(resources, content)` through
`AddObject`, runs the mask's callback, finishes the builder when the callback did not, caches the reference), and clears
the in-progress mark in a `finally`. The clearing mask has no group and is refused with `ArgumentException`.

**Transactions (`RunTransaction`)**: the drawing of a pattern cell or a mask group is a transaction. The wrapped
`AddObject` and the private `Remember` (which stores a cache entry) append an undo action to the journal while the depth
counter is above 0: the discard of the new reference, and the removal of the entry (the font also leaves the completion
order). When the body succeeds the entries stay for the enclosing transaction, if any, and the journal is cleared when
the outermost transaction ends; when the body throws, the entries above the transaction's mark are undone from the
newest to the oldest and the original exception is rethrown. Nested callbacks follow from that: an inner failure that
the outer callback catches rolls back the inner part only, an outer failure rolls back everything the outer callback
added (inner successes included), and the refusal of a cycle is just another failure. The document passes
`reference => tracker.Discard(reference.Id)` as the discard callback (`ChangeTracker.Discard`, which never throws); a
cache without one (the default, used by tests) rolls back the cache entries only. What a rollback cannot undo, and the
documents state: the object numbers the failed attempt used (the tracker does not rewind them, so a gap remains, which a
full save does not write and an incremental save does not need), glyphs the callback showed with a font that was already
in the document (they stay in its subset), and objects that the callback added to the document directly and not through
its builder.

**StreamContentTarget.GetResources / WriteContent**: the registry over the target's own resources, and the call of the
delegate with those resources (always written, empty when nothing is used, so the stream inherits no resource names)
and the content bytes.

#### Error Handling

Null arguments throw `ArgumentNullException` and an empty prefix `ArgumentException`. Whatever the callback or the
resolver throws (`ObjectDisposedException` for a disposed document) propagates; nothing is cached for a failed add, so a
later call tries again. The same holds for a soft mask: an exception of its callback, a builder left in a state that
cannot be finished, or a mask that uses itself propagates and every object and cache entry the callback added (nested
callbacks included) is rolled back, which leaves the document as before the call except for the object numbers, the
glyphs of a font that was already in the document, and the objects the callback added itself; a tiling pattern behaves
the same way. A damaged category value is replaced rather than reported, as damage tolerance. Not thread-safe.

#### Dependencies

- **PdfFont** and **PdfFontResource** (Fonts subsystem) — `CreateResource` and `Complete`.
- **PdfImage** (Images subsystem) — `AddTo`.
- **PdfExtGState** — `ToDictionary`.
- **PdfSoftMaskDefinition** — `CreateEntry`, `CreateGroupForm`, and `Draw`.
- **PdfShading** — `ToDictionary`.
- **PdfTilingPattern** — `Draw` and `CreateStream`.
- **PdfContentBuilder** — the builder that draws a mask group or a pattern cell on a `StreamContentTarget`.
- **PdfDictionary**, **PdfName**, **PdfReference**, **PdfObject**, and **IPdfObjectResolver** (Objects subsystem).
- **ChangeTracker** (Document subsystem), through the discard callback the document passes: `Discard`.

#### Callers

- **PdfContentBuilder** — names fonts, images, forms, graphics states, patterns, and shadings, and gets their objects
  from the cache.
- **PdfFormXObject** — its target creates a registry over the form's resources and adds the form through the cache.
- **PdfPage** and **PdfDocument** (Document subsystem) — the page target creates a registry over the page's own
  resources; the document creates the cache, hands it to its pages and forms, and calls `CompleteFonts` before saving
  and before its pages are imported.
