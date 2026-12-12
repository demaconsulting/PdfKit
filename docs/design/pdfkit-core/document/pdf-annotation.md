### PdfAnnotation

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfAnnotation` unit reads the annotations of a page (ISO 32000-2 §12.5) into typed, read-only snapshots: links,
text markup (highlight, underline, squiggly, strikeout), popups, and every other type generically. It gives each
annotation's rectangle in page space and in the page's display space, its common and markup entries, the
quadrilaterals of links and text markup in a known orientation, and the popup and reply relationships among the
annotations of the page, and it reports the entries it cannot read instead of failing. It exists so that conversion,
indexing, and review tools can place notes, highlights, and links next to the extracted text without interpreting
annotation dictionaries themselves. New in PdfKit.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfAnnotation.cs` (the base class, the internal page
reader, and the internal `AnnotationSource`), `PdfLinkAnnotation.cs`, `PdfTextMarkupAnnotation.cs`,
`PdfPopupAnnotation.cs`, `PdfAnnotationFlag.cs`, and `PdfAnnotationIssue.cs`.

#### Data Model

- **PdfAnnotation** (public class, internal constructor): `Subtype` (`PdfName?`), `Dictionary`, `ObjectId`
  (`PdfObjectId?`, when the `/Annots` entry is a reference), `Index` (position in `/Annots`), `Rectangle`
  (`PdfRectangle`, normalized), `DisplayRectangle` (`PdfDisplayRectangle`), `Contents`, `Name` (`/NM`), `ModifiedText`
  (`/M` as written) and `Modified` (`DateTimeOffset?` from `PdfDate.TryParse`), `Flags` (`PdfAnnotationFlag`),
  `IsMarkup`, `Title` (`/T`), `Subject` (`/Subj`), `PopupId`, `InReplyToId` (`/IRT`), `ReplyType` (`/RT`), and the
  linked `Popup` (`PdfPopupAnnotation?`) and `InReplyTo` (`PdfAnnotation?`), set once when the page is read. All values
  are read when the instance is created; only `Dictionary` is live (the document's own mutable object).
- **PdfLinkAnnotation**: `Action` (`PdfAction?`), `Destination` (`PdfDestination?`), `QuadPoints`.
- **PdfTextMarkupAnnotation**: `QuadPoints` (`IReadOnlyList<PdfQuadrilateral>`).
- **PdfPopupAnnotation**: `ParentId`, `Parent` (linked), `IsOpen` (`/Open`).
- **PdfAnnotationFlag** (`[Flags]` enum): `None`, `Invisible`, `Hidden`, `Print`, `NoZoom`, `NoRotate`, `NoView`,
  `ReadOnly`, `Locked`, `ToggleNoView`, `LockedContents` (bits 1 to 10 of ISO 32000-2 Table 167); undefined bits are
  kept.
- **PdfAnnotationIssue** (record): `Index` (position in `/Annots`, -1 for the array itself), `ObjectId`, `Message`.
- **AnnotationSource** (internal record struct): the dictionary, identifier, index, validated rectangles, resolver, and
  owning document that the constructors read from, with tolerant `Resolve(key)` and `ReadText(key)` helpers.

Invariants: every listed annotation has a rectangle of four finite numbers with a finite display image; `Index` values
increase in list order; `Popup`, `InReplyTo`, and `Parent` are never the annotation itself.

#### Key Methods

**ReadPage(page, out issues)** (internal, called by `PdfPage.GetAnnotations`):

1. Resolve `/Annots` tolerantly. A value that cannot be loaded, or that is neither an array nor null, gives no
   annotations and one issue at index -1; an absent value gives none and no issue.
2. For each entry, in order: resolve it (a reference keeps its identifier); require a dictionary; read `/Rect` with
   `PdfRectangle.TryRead`; map it with the page's `DisplayTransform` through `PdfQuadrilateral.TryCreate` and
   `PdfDisplayRectangle.TryCreate`. A failed step, or a `PdfException` while loading, skips the entry with an issue
   that names the reason.
3. Choose the class by `/Subtype`: `Link`, `Popup`, the four text markup subtypes, or the base class for every other
   (or a missing) subtype; the constructors read their entries through `AnnotationSource`, where every entry that is
   missing, of the wrong type, or cannot be loaded reads as absent.
4. Link relationships: map the annotations with identifiers by identifier (first wins), then set `Popup` (only when the
   target is a popup), `InReplyTo`, and each popup's `Parent`, never to the annotation itself.

**ReadQuadPoints(source)** (private protected, used by links and text markup): reads groups of eight numbers, skipping
a group with a non-number and a trailing partial group. Each group's four points are oriented: the first two give the
text direction; the other two are paired with them in the same direction (forward in the "Z" order most producers
write, backward in the standard's counterclockwise order); the pair to the left of the text direction is the top edge.
The corners are then `BottomLeft`, `BottomRight`, `TopRight`, `TopLeft`. When the first two points coincide, the
points are taken as written.

**ReadFlags**: an integer from `int.MinValue` to `uint.MaxValue` is taken bit for bit; anything else is `None`.

**OptionalContent and IsOptionalContentVisible**: the annotation keeps its `/OC` entry as stored (the reference, not the
dictionary) and its owning document (the source's document, else its resolver when that is a `PdfDocument`).
`IsOptionalContentVisible(context)` evaluates the entry with `PdfDocument.OptionalContent.IsVisible`; an annotation
without an entry, without a document, or in a document without optional content is visible. Only the annotation's own
entry is considered: optional content inside its appearance stream is not evaluated.

#### Error Handling

Malformed data never throws: entries that cannot be used are skipped and reported as `PdfAnnotationIssue`, other
defects read as absent values. Tolerant resolution (`NameTreeReader.TryResolve`) turns `PdfException` into absence;
`ObjectDisposedException` from the document propagates, so reading the annotations of a disposed document throws it.
The snapshots are immutable after the page reader sets the relationships and are thread-safe; reading is not
thread-safe, like the document.

#### Dependencies

- **PdfPage** — the page's dictionary, resolver, owning document, and display transformation.
- **PdfRectangle**, **PdfQuadrilateral**, **PdfDisplayRectangle**, **PdfMatrix** — rectangles and their display image.
- **PdfAction** — the actions and destinations of links.
- **PdfDocument** — passed to `PdfAction` and `PdfDestination` to resolve destinations.
- **NameTreeReader** — the shared tolerant resolution.
- **PdfDate** — the modification date.
- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfNumber`, `PdfInteger`,
  `PdfBoolean`, `PdfReference`, `PdfObjectId`, `IPdfObjectResolver`; **PdfException** — the damage it tolerates.

#### Callers

- **PdfPage** — `GetAnnotations` delegates to `ReadPage`.
- Applications — read the annotations and their targets.
