### PdfPage

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfPage` unit represents one page of a document: its dictionary, its effective geometry, its resources, and its
content, and lets applications set the geometry, replace or append content, load the content as an editable list of
content operations and store the edited list, and build content with a content builder. It also contains `PdfPoint`, the
two-coordinate value that the page's geometry types and the glyph geometry share, `PdfRectangle`, the normalized
rectangle used for the media box and crop box, `PdfQuadrilateral`, a page-space rectangle after a transformation that
keeps its corners in their own order (the outline of a rotated glyph or placed image), `PdfDisplayRectangle`, a
rectangle in the page's top-left-origin display space, and `PdfPageSize`, the common paper sizes. The page also gives
its display transformation, which maps page space to the space of the page as a viewer shows it, lists its annotations
(read by the *PdfAnnotation* unit), and adds link annotations that open a URI or go to a page of the document, which a
tagged document attaches to the structure of its link text, and review annotations (notes, free text, and text markups
with replies, review states, and popups), whose entries and appearance streams the *ReviewAnnotationWriter* unit builds.
The content concatenation logic was extracted from the
CanvasNet content-stream reader (same owner, MIT).

Source files: `src/DemaConsulting.PdfKit.Core/Document/PdfPage.cs`, `Document/PdfPage.Links.cs`,
`Document/PdfPage.Review.cs`,
`Foundation/PdfPoint.cs`, `Foundation/PdfRectangle.cs`, `Foundation/PdfQuadrilateral.cs`,
`Foundation/PdfDisplayRectangle.cs`,
`Document/PdfPageSize.cs`, and `Document/PageContentTarget.cs`. The geometry types are in the `Foundation` folder
because every layer uses them; they are part of this unit.

#### Data Model

`PdfPage` is a sealed class with an internal constructor, created by `PageTree`. It holds the resolver (the owning
document), the immutable properties `Index`, `ObjectId` (null for a page written directly inside `/Kids`),
`Dictionary`, and `Resources`, and the settable effective `MediaBox`, `CropBox`, and `Rotation`, kept in fields. It
also keeps the crop box declared for the page before it was limited to the media box (null when none), the internal
`Ancestors` (the `PageTreeNode` path from the root to the parent, recorded by `PageTree`), and the internal `Tracker`,
the owning document's `ChangeTracker`, set by `PdfDocument` when it builds the page list (null for a page outside a
document), the internal `ResourceCache`, the owning document's `DocumentResourceCache`, set with the tracker, and the
internal `Document`, the owning `PdfDocument`, set with them, through which annotations resolve destinations.
`Resources` has a private setter: it starts as the effective (possibly inherited or detached) dictionary and becomes
the page's own dictionary once `EnsureOwnResources` has run. `UserUnit` is read once, when the page is created, from
the page dictionary's own `/UserUnit` (a positive finite number; anything else, a value that cannot be loaded, or a
resolver that is already disposed gives 1.0; it is not inheritable), so that it stays readable after the document is
disposed. The internal `Resolver` property exposes the resolver to
content interpretation, which follows the references of the page's resources. Invariant: `CropBox` is the declared
crop box limited to `MediaBox`, or `MediaBox`. The link members, in the partial file `PdfPage.Links.cs`, add one
constant, `PrintFlag` (4, bit 3 of an annotation's `/F`), and no state. The review members, in the partial file
`PdfPage.Review.cs`, add three static colors, the defaults of a note and a highlight (yellow), an underline (green), and
a strikeout and a squiggly underline (red), and no state.

`PageContentTarget` is an internal sealed class implementing `IContentTarget` (Content subsystem) for one builder: it
holds the page, the placement, the cache, and the `ResourceRegistry` over the page's own resources, created on first
use. A static `ConditionalWeakTable<PdfStream, object>` (`IsolatedEnds`) remembers, by object identity and without
keeping them alive, the content parts it appended that end their page in the default graphics state; the table is
thread-safe and needs no cleanup.

`PdfPageSize` is a static class with the read-only `PdfRectangle` properties `Letter` (612 × 792), `Legal`
(612 × 1008), `A3` (841.89 × 1190.55), `A4` (595.28 × 841.89), and `A5` (419.53 × 595.28), all at the origin.

`PdfRectangle` is a readonly record struct with `Left`, `Bottom`, `Right`, and `Top`, normalized on construction so
that `Left` ≤ `Right` and `Bottom` ≤ `Top`, and the derived `Width` and `Height`. It has value equality.
`PdfRectangle.FromSize(x, y, width, height)` creates the rectangle of a corner and a size: the corner is (`x`, `y`) and
a negative size extends the rectangle the other way, so the result equals the rectangle of the two opposite corners
(`x`, `y`) and (`x + width`, `y + height`); a value that is not finite throws `ArgumentOutOfRangeException` that names
the parameter.

`PdfPoint` is a public readonly record struct of two `double` values, `X` and `Y`, in the space of the member that
returns it (page space in points, display space, or glyph space units for the offsets of a glyph run). It has value
equality, deconstructs as a positional record, and converts implicitly from and to the tuple `(double X, double Y)`,
so code that builds or names the tuple keeps working (there are no named conversion methods). `ToString`
returns `(X, Y)` with the invariant culture. Nothing is checked: the members that accept a point say what they
require. The default value is the origin.

`PdfQuadrilateral` is a readonly record struct with the corners `BottomLeft`, `BottomRight`, `TopRight`, and `TopLeft`
(`PdfPoint`; the constructor accepts tuples through the implicit conversion), named after the rectangle they come from,
before the transformation. It has value equality.
Invariant: every coordinate is finite.

`PdfDisplayRectangle` is a readonly record struct with `X` and `Y` (the top-left corner in display space, y growing
downward), `Width`, and `Height`, and the derived `Right` and `Bottom`. It has value equality. Invariant: every value is
finite and the size is not negative.

#### Key Methods

**GetContentStreams()**: reads `/Contents` with the internal `ReadContentParts(problems, tolerateLoadFailures)`: a
stream gives one entry, an array gives each element that resolves to a stream, and anything else gives none. Returns a
new read-only list. Without a problem list the skipping is silent and an entry that cannot be loaded throws, exactly as
before.

**ReadContentStreams()**: the same list, returned as a `PdfReadResult` with a list of `InvalidPageContents` issues for
the entries it skips and tolerating entries that cannot be loaded. For `/Contents` itself and each array element: a
stream is kept; a resolved null is a *missing object* issue when the entry was a reference (a dangling reference), and a
blank page (no issue) when `/Contents` is absent or a direct null; any other value is a *not a stream* issue; a
`PdfException` from resolving is a *cannot be loaded* issue. Each issue has the page's index (`PageIndex`), the
reference's identity (`ObjectId`) when the entry is a reference, the position of the entry in the array (context key
`entry`, 0 for a single value), and a message that names them. `PdfDocument.ValidatePages` and the interpreter use the
same reader.

**GetContentData(budget, problems)** (internal): the budgeted decode used by the interpreter; with a problem list it
records the dangling and non-stream entries the same way (an entry that cannot be loaded still throws, which the
interpreter reports as unreadable page content).

**GetContentData(maxBytes = null)** (public): the limit is `MaxContentBytes` when null, 64 MiB
(`PdfStream.DefaultMaxDecodedBytes`, the one constant that is also the default of
`PdfInterpreterOptions.MaxContentBytes`, and the default limit of `PdfStream.GetDecodedData()` and
`PdfContentParser.Parse(stream, resolver)`). It decodes the content streams one at a time and joins the parts with a
line feed between consecutive parts (ISO 32000-2 §7.8.2 allows the division at any token boundary, so a separator keeps
tokens apart). A `maxBytes` that is negative or larger than `Array.MaxLength` is refused with
`ArgumentOutOfRangeException`. Each part is decoded with `PdfStream.DecodeCompletely(resolver, room)`, where the room is
the limit less the parts and separators already kept, so no filter produces more than the page can still accept; an
unfiltered part, which no filter limits, is checked against the room as well. As soon as the room is negative or a part
does not fit, `PdfFormatException` ("The page content is larger than the limit of *n* bytes") is thrown, no partial
content is returned, and later parts are not decoded; the interpreter, which charges a shared budget instead, skips the
stream and reports an `UnreadableContent` issue naming `MaxContentBytes`. A page that names one decompression bomb many
times therefore holds at most the limit in decoded parts, plus the joined array of the same size, instead of one copy
per reference. Returns a new array; empty for a blank page. The internal **GetContentData(budget)** decodes the parts
the same way with `PdfStream.DecodeCompletely(resolver, budget)`, charging every filter's output to a
`FilterPipeline.DecodeBudget` (the content interpreter's run budget) and limiting the joined size to the budget's limit;
content held in one stream is returned as decoded, without the copy that joining needs. (The two methods are told apart
by type: `long?` against `DecodeBudget`, which only the assembly sees.)

Peak memory while reading content is about two to three times the limit: the parts kept (up to the limit), the joined
array (up to the limit), and the growing output buffer of the filter decoding the current part, which may be
reallocated as it grows. A hostile page that names a 64 MiB decompression bomb 40 times peaked at about 1.3 to 1.6 GB
of working set before it was refused; the decoded data the page keeps never exceeds the limit.

**MediaBox (set)**: writes `/MediaBox` with `PdfRectangle.ToPdfArray`, stores the value, and recomputes the crop box
as the declared crop box limited to the new media box.

**CropBox (set)**: writes `/CropBox` as given, stores it as the declared crop box, and reports it limited to the media
box (the media box when they do not overlap), as `PageTree` does when reading.

**Rotation (set)**: refuses values that are not multiples of 90 (`ArgumentOutOfRangeException`), normalizes into 0 to
270, and writes `/Rotate` as an integer.

**ReadContentOperations(maxBytes = null)**:
`PdfContentParser.Parse(GetContentData(maxBytes))` (for the read form, `ParseWithIssues`, which returns the operations
and the issues as a `PdfReadResult`), with `MaxContentBytes` (64 MiB) for the forms without a limit. A joined content
beyond the limit throws `PdfFormatException` with the code `limit.decoded-size`. Parsing the joined content (rather than
each stream) makes an operation split over two streams one operation and gives every operation one index in the page's
content as a whole, which is the index later layers (interpretation, extraction) report for an operation. Malformed
content does not throw; the issues carry offsets into the joined content. Every call parses afresh and returns a new
list the caller owns.

**SetContent(bytes)**: requires the tracker (`InvalidOperationException` otherwise), adds `PdfStream.Create(bytes)`
as a new object (unfiltered; a save compresses it), and sets `/Contents` to its reference.

**SetContent(operations)**: refuses a null list (`ArgumentNullException`), requires the tracker, serializes the
operations with `PdfContentOperation.Serialize` (the content builder's syntax), and stores the bytes with
`SetContent(bytes)`. Serialization happens before anything is stored, so a null operation (`ArgumentException`) or an
operand that cannot be written (`InvalidOperationException`) leaves the page unchanged.

**AppendContent(bytes)**: `AddContentPart(bytes, atStart: false)`. Readers join the parts with white space, so the new
bytes follow the old ones.

**PrependContent(bytes)** (internal): `AddContentPart(bytes, atStart: true)`, used to open the `q` that isolates
existing content.

**AddContentPart(bytes, atStart)** (internal): the single implementation of both. It requires the tracker, adds
`PdfStream.Create(bytes)` as a new object, and places its reference by the form of `/Contents`:

- A direct array belongs to this page alone and gains the reference in place (at index 0 or at the end).
- An array that is an object of its own (the resolved target of a reference) may be shared by several pages, and
  changing it would change all of them, so it is copied shallowly into a new direct array that gains the reference
  and becomes the page's `/Contents`; the shared array and the other pages are left unchanged.
- A referenced stream becomes `[new old]` or `[old new]`; a direct stream, which cannot be saved inside an array, is
  first added as an object of its own.
- No content (or a non-stream) becomes the new reference.

It returns the new `PdfStream`, the instance the tracker holds, so `PageContentTarget` can recognize the part later.

**BeginContent(placement)**: refuses an undefined placement (`ArgumentOutOfRangeException`) and a page without a
tracker or cache (`InvalidOperationException`), then returns a `PdfContentBuilder` over a new `PageContentTarget`.

**EnsureOwnResources()** (internal): any indirect dictionary may be shared by other pages, and finding out whether it
is would mean visiting every page, so the page always makes its resources private before the first registration. A
direct `/Resources` entry of the page is used in place; any other dictionary (an indirect entry, an inherited
dictionary, or the detached empty dictionary) is copied shallowly into a new direct dictionary set as the page's
`/Resources`. Each category subdictionary (such as `/Font`) that is indirect, or that came with a copied dictionary, is
replaced by a shallow direct copy. Only the page dictionary changes, so an incremental save writes no shared object,
and later calls find direct dictionaries and use them in place. `Resources` then returns the dictionary.

**PageContentTarget.GetResources()**: `new ResourceRegistry(page.EnsureOwnResources(), cache.Resolver)` on first use.

**PageContentTarget.WriteContent(content)**: `Replace` calls `SetContent`. `Append` works as follows:

1. On a page without content streams, it calls `AppendContent(content)`, unchanged.
2. When the page's last content stream is in `IsolatedEnds`, everything before it already ends in the default
   graphics state, so it only adds the part `q\n` + content + `Q\n`.
3. Otherwise it calls `PrependContent(q\n)` and adds the part `Q\nq\n` + content + `Q\n`, so the existing content
   (assumed balanced) runs inside `q`/`Q` and the new content starts from the default graphics state.

In both of the last two cases the part is added with `AddContentPart` and recorded in `IsolatedEnds`. A line feed is
inserted before the closing `Q` when the content does not end with one (builder content always does).

The design bounds the `q` nesting that appends add. Wrapping the existing content on every append would nest one level
deeper each time, and PDF 1.7 Annex C lists 28 levels as a reader limit, so a page stamped repeatedly could become
unreadable. Isolating every appended part as well lets later appends leave the content before them alone: any number
of appends in one session adds one level. A raw `AppendContent` or `SetContent` in between makes the last part
unknown, so the next append wraps again, which is always correct. The parts are recognized by object identity rather
than by their bytes, because bytes cannot prove that the content before them is balanced and isolated. A document
opened again from a file therefore wraps its content once more on its first append, so each editing session adds at
most one level.

**DisplayTransform**: computed on each read from the current crop box `(llx, lly, urx, ury)` and rotation, so it
follows edits of either. Display space is the page as a viewer shows it: origin at the top-left corner of the visible
(cropped, rotated) page, x to the right, y downward, in default user space units (`/UserUnit` is not applied; it is the
unscaled variant of `GetDisplayTransform`). With the
row-vector convention `[x y 1] × [a b c d e f]`:

| `/Rotate` | Display X | Display Y | Matrix `[a b c d e f]` | Display size |
| --- | --- | --- | --- | --- |
| 0 | x − llx | ury − y | `[1 0 0 −1 −llx ury]` | w × h |
| 90 | y − lly | x − llx | `[0 1 1 0 −lly −llx]` | h × w |
| 180 | urx − x | y − lly | `[−1 0 0 1 urx −lly]` | w × h |
| 270 | ury − y | urx − x | `[0 −1 −1 0 ury urx]` | h × w |

`/Rotate` turns the page clockwise for display, so for 90 the crop box's lower-left corner is displayed at the top left,
for 180 its lower-right corner, and for 270 its upper-right corner. **DisplayWidth** and **DisplayHeight** are the crop
box's width and height, swapped for 90 and 270.

**UserUnit** and **GetDisplayTransform(applyUserUnit)**: ISO 32000-2 §14.11.2 defines `/UserUnit` as the size of one
default user space unit in 1/72 inch; it changes the physical size of the page only. `DisplayTransform`, `ToDisplay`,
`DisplayWidth`, and `DisplayHeight` deliberately stay in default units (scaling pixels is a rendering policy, and
changing them would silently change every consumer of a page that has a user unit); the physical size of the displayed
page is the display size × `UserUnit` × 1/72 inch. `GetDisplayTransform(true)` returns `DisplayTransform` multiplied by
the scaling `(UserUnit, UserUnit)`, so every display coordinate is scaled; `GetDisplayTransform(false)` is
`DisplayTransform`. A page without `/UserUnit` has the same matrix both ways.

**ToDisplay(x, y)**: the point mapped by `DisplayTransform`, as a `PdfPoint`. **ToDisplay(quadrilateral)** (a
`PdfRectangle` converts implicitly): the corners mapped by `DisplayTransform` and the smallest `PdfDisplayRectangle`
that contains them (the exact image of a rectangle, because the transformation only swaps and mirrors axes);
`ArgumentOutOfRangeException` when a mapped value is not finite.

**Label**: without an owning `Document`, the decimal one-based page number (`Index + 1`); otherwise
`Document.GetPageLabel(Index)` at each read (nothing is cached on the page). An `ArgumentOutOfRangeException` from the
document, which means the page has left the document, gives the decimal page number; `ObjectDisposedException` and
`PdfFormatException` propagate.

**GetAnnotations()** and **ReadAnnotations()**: delegate to `PdfAnnotation.ReadPage(this)` (see
*PdfAnnotation*), which reads `/Annots` through the page's resolver, places each rectangle with `DisplayTransform`, and
resolves link destinations through `Document`; each call reads afresh.

**AddLinkAnnotation(rectangle, uri, contents, quadPoints)**: refuses a null `Uri` (`ArgumentNullException`) and one
whose `OriginalString` is empty or has a character outside the printable ASCII range (`ArgumentException`), builds the
action `<< /S /URI /URI (...) >>` with the string as ASCII bytes, and passes it to `AddLink` as the annotation's `/A`.

**AddLinkAnnotation(rectangle, destination, contents, quadPoints)**: refuses a null `PdfDestinationTarget`
(`ArgumentNullException`) and an explicit destination whose page is not a page of the same document or has no object
identifier (`ArgumentException`, from `PdfDestinationTarget.ToObject`). The action is `<< /S /GoTo /D … >>` with the
destination written by `ToObject`: the explicit array of a page destination (`PdfDestinationTarget.Fit`, `Position`,
and the other factories, whose coordinates are checked to be finite when the destination is created), or the name as a
text string (`PdfDestinationTarget.Named`, which checks the name and encodes it with `EncodeName`, how `PdfDestination`
decodes it). A name is not checked against the registered names, so a link may be added before its destination. It is
passed to `AddLink`. The two methods differ in the type of their first parameter, so a call never matches both; they
carry a justified suppression of the analyzer rules RS0026 and RS0027.

**AddLink(rectangle, actionKey, action, contents, quadPoints)** (private): the single implementation of both. It
requires the tracker (`InvalidOperationException` for a page without a document) and builds the annotation dictionary
`/Type /Annot /Subtype /Link /Rect /Border [0 0 0] /F 4` with the action, the `/Contents` text (`PdfString.FromText`)
when given, and, when `quadPoints` is not null or empty, `/QuadPoints` with the corners of each quadrilateral in the
order top left, top right, bottom left, bottom right, which is the order viewers write. The annotation is added as a
new indirect object, and its reference is appended to the page's `/Annots` array, in place when `/Annots` is an array
or resolves to one (so an indirect array of the page is updated, not copied), else a new direct array replaces the
entry. The reference is returned so that the caller can add it to a structure element
(`PdfStructureElementBuilder.AddAnnotation`). The append is `AppendAnnotation(annotation, out index)` (internal), which
the review members share: it adds the dictionary through the tracker, appends the reference as described, and gives the
position of the annotation in `/Annots`.

**AddTextAnnotation(rectangle, contents, options)**: replaces a null `options` with the defaults and checks the options
that depend on one another (`PdfTextAnnotationOptions.Validate`: a state needs the annotation it replies to and a state
of its model, a model needs a state, and `PdfMarkupAnnotationOptions.Validate`: a group needs its target), requires a
rectangle with an area (`RequireArea`) and the page's document and tracker (`RequireReviewDocument`), and has a
*ReviewAnnotationWriter* create the common markup entries with the flags print, no zoom, and no rotate (print and hidden
for a state change) and the default color yellow. It adds `/Name` (the icon), `/Open`, and for a state change `/State`
and `/StateModel` as text strings, draws the icon appearance (`ReviewAppearance.CreateIcon`), has the writer add the
annotation with its appearance and popup, and returns the typed snapshot `PdfAnnotation.ReadAdded` reads from the new
entries of `/Annots`, cast to `PdfTextAnnotation`.

**AddFreeTextAnnotation(rectangle, contents, options)**: refuses a null text, checks the markup options and the
rectangle as for a note, and writes the common entries with the print flag and no default color (the color of the
options is the background), `/IT /FreeText`, `/Q` (the justification), `/DA` (`/F1 size Tf` and the text color with
`g`, `rg`, or `k`, from `GetDefaultAppearance`; the appearance form names its font `F1` because it uses one), and
`/BS` with the border width. The appearance is drawn by `FreeTextAppearance.Create`. It returns a
`PdfFreeTextAnnotation`.

**AddHighlightAnnotation**, **AddUnderlineAnnotation**, **AddStrikeOutAnnotation**, and **AddSquigglyAnnotation**
(quadPoints, contents, options): each calls `AddTextMarkup` with its subtype and default color. **AddTextMarkup**
(private) refuses null quadrilaterals and an empty list (`ArgumentException`), takes the bounds of the quadrilaterals as
the rectangle (`GetBounds`, which must have an area), writes the common entries with the print flag, `/QuadPoints`
(four points of each quadrilateral in the order top left, top right, bottom left, bottom right), and the appearance of
`ReviewAppearance.CreateMarkup`, and returns the `PdfTextMarkupAnnotation`.

A document that is to conform to PDF/UA adds the returned annotation to an `Annot` structure element; one that is to
conform to PDF/A uses an embedded font for free text. Both are the caller's, as the checkers verify.

**PdfDisplayRectangle(x, y, width, height)**: throws `ArgumentOutOfRangeException` for a value that is not finite or a
negative size. **FromPoints** (internal): the bounds of four points. **TryCreate(transform, quadrilateral, out
rectangle)** (internal): the bounds of a quadrilateral mapped by a transformation, refusing (false) any value or size
that is not finite, for extraction, which maps outlines computed from untrusted numbers.

**PdfRectangle(left, bottom, right, top)**: orders each pair of coordinates; throws `ArgumentOutOfRangeException` for
a coordinate that is not finite.

**PdfRectangle.ToPdfArray()** (internal): `[left bottom right top]`, with whole coordinates (below 10^15 in
magnitude) as integers and others as reals.

**PdfRectangle.TryRead(value, resolver, out rectangle)** (internal): accepts an array of exactly four numbers, each
possibly indirect.

**PdfRectangle.Intersect(other)** (internal): the overlap, or null when the rectangles share no region.

**PdfQuadrilateral(bottomLeft, bottomRight, topRight, topLeft)**: keeps the corners; throws
`ArgumentOutOfRangeException` for a coordinate that is not finite. **FromRectangle(rectangle, transform)**: the
rectangle's corners transformed; throws `ArgumentOutOfRangeException` when a result is not finite.
**TryCreate(transform, left, bottom, right, top, out quadrilateral)** (internal): the same from the edges without
throwing, for content interpretation, which computes outlines from untrusted numbers. **GetBounds()**: the
axis-aligned `PdfRectangle` of the four corners.

#### Error Handling

- `ObjectDisposedException` from the content methods once the document is disposed (the resolver refuses).
- `PdfFormatException` when a content stream cannot be loaded or decoded, the joined content would exceed the content
  limit (64 MiB by default, or the `maxBytes` the caller gave), or its operations exceed the parser's value budget;
  `PdfUnsupportedFeatureException` for an unknown or image filter. Malformed content operators never throw; they are
  returned as parser issues.
- `ArgumentNullException` for null constructor arguments and `ArgumentOutOfRangeException` for non-finite
  coordinates (of rectangles, quadrilaterals, and display rectangles, and of mapped display-space values), negative
  display rectangle sizes, and rotations that are not multiples of 90.
- `InvalidOperationException` from the content methods (including `BeginContent`) of a page without a tracker;
  `ObjectDisposedException` from them after the document is disposed (the tracker is closed), and from a builder's
  registration or `Finish`; `ArgumentOutOfRangeException` from `BeginContent` for an undefined placement.
- `ArgumentNullException`, `ArgumentException`, and `ArgumentOutOfRangeException` from `AddLinkAnnotation` for a null
  URI or destination, an empty or non-ASCII URI, and a destination page of another document, all before anything is
  added (a coordinate that is not finite and a bad name are refused when the `PdfDestinationTarget` is created);
  `InvalidOperationException` for a page without a tracker; `ObjectDisposedException` after the document is disposed
  (the tracker is closed). `PdfDestinationTarget.Named` throws `ArgumentNullException` and `ArgumentException` for a
  null, empty, or too long name, before anything is added.
- `ArgumentNullException`, `ArgumentException`, and `ArgumentOutOfRangeException` from the review members for a null
  text or list, no quadrilateral or one without an area, a rectangle without an area, an annotation to reply to that is
  not an indirect annotation of the page (an annotation of another page or document is refused: `IsOwnedBy` compares the
  document, because object numbers are scoped to one), a group without a target, and a state that is not a state of its
  model or has no annotation to reply to; the values of the options are refused when the options are created
  (`ArgumentOutOfRangeException`, `ArgumentNullException`). All are raised before anything is added.
  `InvalidOperationException` for a page without a document; `ObjectDisposedException` after the document is disposed.

A page from before a structural edit of its document is out of date (its index and inherited values describe the old
tree); the document's page list is rebuilt after every such edit. The dictionaries the page returns are the
document's own mutable objects. Not thread-safe.

#### Dependencies

- **PdfStream** — decoding, `MaxDecodedBytes` (the value of the content limit), and `Create` for new content.
- **ChangeTracker** — adds the new content streams, the new link annotations, and the review annotations to the
  document.
- **PdfContentParser** and **PdfContentOperation** (Content subsystem) — parse the joined content into operations and
  serialize edited operations.
- **PdfContentBuilder**, **ResourceRegistry** (with `DocumentResourceCache`), and the `IContentTarget` contract
  (Content subsystem) — the builder `BeginContent` returns and the registry of the page's resources.
- **PdfDictionary**, **PdfArray**, **PdfName**, and **PdfObject** — `/Contents`, rectangle arrays, `/Rotate`, and the
  link annotations (`PdfString` for the URI and the description, `PdfInteger` and `PdfReal` for the flags and
  coordinates, `PdfReference` for the destination and the result).
- **PdfMatrix** (Content subsystem) — the transformation of `PdfQuadrilateral.FromRectangle` and the display
  transformation.
- **PdfException** — `PdfFormatException`.
- **PdfAnnotation** — reads the page's annotations (`GetAnnotations`, `ReadAnnotations`); skipped entries are reported
  as `AnnotationDefect` issues. `ReadAdded` gives the typed snapshot of an annotation just added.
- **ReviewAnnotationWriter** unit — the annotation dictionaries, popups, and appearance streams of the review members,
  with the options records.
- **PdfDocument** — the owning document (`Document`) passed to the annotation reader and compared with a link
  target's document.
- **PdfTextExtractor** (Extraction subsystem) — owns `PdfIssue`, its kinds and severities, and the issue
  context helper used for the invalid-contents issues.

#### Callers

- **PageTree** — creates the pages and reads rectangles.
- **PdfDocument** — returns the pages, sets their tracker, resource cache, and document, and creates rectangles for new
  pages; applications use them.
- **PdfAnnotation** — reads the page's dictionary, resolver, document, and display transformation, and so reads back
  the link annotations the page wrote.
- **PdfStructureElementBuilder** (StructureWriting subsystem) — receives the reference `AddLinkAnnotation` returns, or
  the annotation a review member returns, to attach it to the structure element of its text; applications call the
  `Add...Annotation` members.
- **PdfContentBuilder** (Content subsystem) — through `PageContentTarget`, registers resources and stores content.
- **PdfFont** and **PdfFormXObject** (Fonts and Content subsystems) — use `PdfRectangle` for bounding boxes.
- **PageEditor** and **ObjectImporter** — read the pages' dictionaries and ancestors, and write rectangles.
- **PdfContentInterpreter** (Interpretation subsystem) — runs a page's operations with its resources, crop box, and
  resolver (`Resolver`), reads its content through the budgeted `GetContentData(budget, problems)` so that dangling and
  non-stream `/Contents` entries are reported as unreadable content, and creates `PdfQuadrilateral` outlines of glyphs
  and images; **PdfContentDevice** and
  **PdfPath** carry rectangles and quadrilaterals in their events and bounds.
- **PdfTextExtractor** and **PdfImageExtractor** (Extraction subsystem) — map letters and images to display space with
  `DisplayTransform` and `PdfDisplayRectangle`, and read the page's resources and resolver.
