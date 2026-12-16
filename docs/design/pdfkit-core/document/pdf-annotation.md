### PdfAnnotation

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfAnnotation` unit reads the annotations of a page (ISO 32000-2 §12.5) into typed, read-only snapshots: links,
text markup (highlight, underline, squiggly, strikeout), popups, text notes (sticky notes and review state changes),
free text, and every other type generically. It gives each
annotation's rectangle in page space and in the page's display space, its common and markup entries, the
quadrilaterals of links and text markup in a known orientation, and the popup and reply relationships among the
annotations of the page, resolves the review state of an annotation from the state-change replies that refer to it,
and it reports the entries it cannot read instead of failing. It exists so that conversion,
indexing, and review tools can place notes, highlights, and links next to the extracted text without interpreting
annotation dictionaries themselves. New in PdfKit. It also selects the appearance stream an annotation shows and maps it
into the annotation's rectangle (ISO 32000-2 §12.5.5), so that the text of widgets, free text, and stamps — which is in
their appearance streams, not in the page content — can be rendered or extracted where a viewer draws it.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfAnnotation.cs` (the base class, the internal page
reader, and the internal `AnnotationSource`), `PdfAnnotation.Appearance.cs` (the appearance selection and mapping),
`PdfAnnotation.Review.cs` (the replies and the review state), `PdfAnnotation.Added.cs` (the snapshot of an annotation
the page has just added), `PdfAnnotationReviewState.cs`,
`PdfAppearance.cs`, `PdfAppearanceKind.cs`, `PdfLinkAnnotation.cs`, `PdfTextMarkupAnnotation.cs`,
`PdfPopupAnnotation.cs`, `PdfTextAnnotation.cs`, `PdfFreeTextAnnotation.cs`, `PdfTextJustification.cs`,
and `PdfAnnotationFlags.cs`. The defects found while reading are `PdfIssue` values created by
`IssueFactory.CreateAnnotationEntryDefect` (the entries of `/Annots` that cannot be read) and by the internal
`PdfAnnotation.CreateDefect` (the defect of an appearance).

#### Data Model

- **PdfAnnotation** (public class, internal constructor): `Subtype` (`PdfName?`), `Dictionary`, `ObjectId`
  (`PdfObjectId?`, when the `/Annots` entry is a reference), `Index` (position in `/Annots`), `Rectangle`
  (`PdfRectangle`, normalized), `DisplayRectangle` (`PdfDisplayRectangle`), `Contents`, `Name` (`/NM`),
  `RawModificationDate` (`/M` as written) and `ModificationDate` (`DateTimeOffset?` from `PdfDate.TryParse`), `Flags`
  (`PdfAnnotationFlags`), `IsMarkup`, `Title` (`/T`), `Subject` (`/Subj`), `PopupId`, `InReplyToId` (`/IRT`),
  `ReplyType` (`/RT`), `RawCreationDate` (`/CreationDate` as written) and `CreationDate` (`DateTimeOffset?` from
  `PdfDate.TryParse`), and the linked `Popup` (`PdfPopupAnnotation?`), `InReplyTo` (`PdfAnnotation?`), and `Replies`
  (`IReadOnlyList<PdfAnnotation>`, the inverse of `InReplyTo`, in `/Annots` order), set once when the page is read, and
  `GetReviewState()`. All values are read when the instance is created; only `Dictionary` is live (the document's own
  mutable object).
- **PdfLinkAnnotation**: `Action` (`PdfAction?`), `Destination` (`PdfDestination?`), `QuadPoints`.
- **PdfTextMarkupAnnotation**: `QuadPoints` (`IReadOnlyList<PdfQuadrilateral>`).
- **PdfPopupAnnotation**: `ParentId`, `Parent` (linked), `IsOpen` (`/Open`).
- **PdfTextAnnotation**: `IsOpen` (`/Open`, false by default), `Icon` (`/Name`, `Note` by default), `State` (`/State`),
  and `StateModel` (`/StateModel`; with a state and no model, `Marked` for `Marked` and `Unmarked` and otherwise
  `Review`, as ISO 32000-2 §12.5.6.4 implies).
- **PdfFreeTextAnnotation**: `DefaultAppearance` (`/DA`), `RichText` (`/RC` as a string, or a stream decoded to at most
  4 MiB as UTF-8 or as UTF-16 with a byte order mark), `Intent` (`/IT`), and `Justification` (`PdfTextJustification`
  from `/Q`: `Left` by default and for an out-of-range value, `Center`, `Right`).
- **PdfAnnotationReviewState** (public sealed class, internal constructor): `ReviewState`, `ReviewAuthor`, `ReviewTime`,
  `IsMarked` (`bool?`), `MarkedAuthor`, `MarkedTime`, `Author` and `ChangeTime` (of the most recent change of either
  model), `HasState`, and the constants `None`, `Accepted`, `Rejected`, `Cancelled`, and `Completed`. Immutable.
- **PdfAnnotationFlags** (`[Flags]` enum): `None`, `Invisible`, `Hidden`, `Print`, `NoZoom`, `NoRotate`, `NoView`,
  `ReadOnly`, `Locked`, `ToggleNoView`, `LockedContents` (bits 1 to 10 of ISO 32000-2 Table 167); undefined bits are
  kept.
- **Annotation issues** are `PdfIssue` values (no type of their own): kind `AnnotationDefect`, code `annotation.defect`,
  severity warning, `PageIndex` the page, `ObjectId` the entry when it is a reference, and the context entry
  `annotationIndex` (the position in `/Annots`; absent for the array itself) and, for an entry that is a dictionary with
  a `/Subtype` name, `annotationSubtype` (the name without the slash, which lets a caller tell a skipped comment from a
  skipped link). An appearance defect is an
  `AnnotationAppearance` issue with the annotation's `ObjectId` and `annotationIndex`, and no page index.
- **PdfAppearance** (public sealed class, internal constructor): `Stream` and `StreamId` (the appearance form XObject),
  `Kind` and `IsFallback` (the kind the stream was taken from, and whether it stands in for a missing rollover or
  down), `State` (the state name, null for a single stream), `BBox`, `Matrix`, `Rectangle`, `FitMatrix` (the matrix `A`
  of the standard's algorithm), `FormToPageMatrix` (`Matrix` followed by `FitMatrix`), and `TransformedBox` (the
  `BBox` corners after `Matrix`, as a `PdfQuadrilateral`). An immutable snapshot.
- **PdfAppearanceKind** (enum): `Normal` (`/N`), `Rollover` (`/R`), `Down` (`/D`).
- **AnnotationSource** (internal record struct): the dictionary, identifier, index, validated rectangles, resolver, and
  owning document that the constructors read from, with tolerant `Resolve(key)` and `ReadText(key)` helpers.

Invariants: every listed annotation has a rectangle of four finite numbers with a finite display image; `Index` values
increase in list order; `Popup`, `InReplyTo`, and `Parent` are never the annotation itself.

#### Key Methods

**ReadPage(page)** (internal, called by `PdfPage.GetAnnotations` and `PdfPage.ReadAnnotations`; returns a
`PdfReadResult` of the annotations and the issues):

1. Resolve `/Annots` tolerantly. A value that cannot be loaded, or that is neither an array nor null, gives no
   annotations and one issue without an `annotationIndex`; an absent value gives none and no issue.
2. For each entry, in order: resolve it (a reference keeps its identifier); require a dictionary; read `/Rect` with
   `PdfRectangle.TryRead`; map it with the page's `DisplayTransform` through `PdfQuadrilateral.TryCreate` and
   `PdfDisplayRectangle.TryCreate`. A failed step, or a `PdfException` while loading, skips the entry with an issue
   that names the reason.
3. Choose the class by `/Subtype`: `Link`, `Popup`, `Text`, `FreeText`, the four text markup subtypes, or the base class
   for every other
   (or a missing) subtype; the constructors read their entries through `AnnotationSource`, where every entry that is
   missing, of the wrong type, or cannot be loaded reads as absent.
4. Link relationships: map the annotations with identifiers by identifier (first wins), then set `Popup` (only when the
   target is a popup), `InReplyTo`, and each popup's `Parent`, never to the annotation itself. Then group the
   annotations that have an `InReplyTo` by it, once for the page (linear in the number of annotations), and set each
   target's `Replies` in `/Annots` order.

**GetReviewState()** (public, `PdfAnnotation.Review.cs`): scans `Replies` once. A reply that is a `PdfTextAnnotation`
with a `State` is a candidate of its `StateModel`: `Review` or `Marked`; other models are ignored. Candidates are
visited in `/Annots` order and the candidate replaces the current latest of its model unless both have a date and the
candidate's is earlier; the date of a change is its `/M`, else its `/CreationDate`. So the later date wins, and a
missing or equal date falls back to the later position. The result keeps the state as written (`Accepted`, `Rejected`,
`Cancelled`, `Completed`, `None`, or any other text); `IsMarked` is true for `Marked`, false for `Unmarked`, and null
for another text. `Author` and `ChangeTime` are those of the later of the two changes (the review change when only one
has a date, or on a tie). An annotation without such replies gets the shared empty state (`HasState` false). The cost is
the number of replies, so resolving every annotation of a page is linear.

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

**ReadAppearance(kind)** (public, `PdfAnnotation.Appearance.cs`; returns a `PdfReadResult` of the appearance and the
issue that tells why an existing appearance is unusable; `GetAppearance(kind)` discards the issue; both share a private
`SelectAppearance(kind, out problem)`):

1. Refuse a kind that is not defined. Resolve `/AP` tolerantly; no dictionary means no appearance and no problem.
2. Select the stream of the requested kind (`/N`, `/R`, `/D`): an entry that is a stream is the appearance; an entry
   that is a dictionary of states is indexed by the annotation's `/AS` name (a name without a stream gives a problem,
   except `Off`, which is how a check box is drawn as nothing); without `/AS` the state the field value of the
   annotation's widget names (found through `PdfForm.FindWidgetByDictionary`, the field's `ButtonState`) is tried, then
   `Off`, and otherwise there is a problem. A requested rollover or down appearance that cannot be selected is replaced
   by the normal one (`IsFallback`); the problem of the requested kind is kept when the normal one cannot be selected
   either.
3. Fit the stream (Algorithm 8.1): read `/BBox` with `PdfRectangle.TryRead` (a missing or invalid box is a problem) and
   `/Matrix` with the interpreter's own reader (the identity unless six numbers, so the helper and the interpreter
   always agree); transform the box corners by the matrix (`PdfQuadrilateral.TryCreate`, which refuses non-finite
   results) and take the upright bounds `B`; require `B` and the annotation's `/Rect` to have a finite, positive width
   and height; compute the scale `Rect/B` and the translations, giving the fit matrix `A = translate(-B) × scale ×
   translate(Rect)`; and the form-to-page matrix is the form's matrix followed by `A`. Every product goes through
   `TextPositioner.TryCreate` and `TryMultiply`, which refuse non-finite elements, so an overflow is a problem, never an
   exception or an infinite matrix.
4. A consumer draws the form by running the stream with `PdfContentInterpreter.RunForm(stream, resolver, FitMatrix)`:
   the interpreter applies the form's own `/Matrix` before the initial transformation, which is exactly the product of
   step 3. `NoRotate` and `NoZoom` are not applied: they anchor an annotation in a viewer, which has no meaning in page
   space.

`problem` is null when an appearance is returned and when the annotation has no `/AP` entry for the kind (a normal one
to fall back to included); otherwise it describes the defect, so that an audit can tell a damaged appearance from an
annotation that shows nothing.

**Text under the annotation** (`PdfTextMarkupAnnotation.GetMarkedLetters`/`GetMarkedText`,
`PdfLinkAnnotation.GetLinkLetters`/`GetLinkText`). Both choose the regions the annotation covers: its `QuadPoints`, or,
when there are none, its `/Rect` as a quadrilateral. `PdfRegionGeometry.SelectUnder` hands them to
`PdfPageText.GetLettersIn` with the overlap rule (default Center; see *PdfTextExtractor*) and drops the letters that
have a `SourceAnnotation`, which are annotation appearances and not the page's own text, so quoting a highlight is the
same whether or not the page was extracted with annotations. The text is joined as `PdfPageText.GetTextIn` does. A null
text or an undefined rule throws.

**ReadAdded(page, added, inReplyTo)** (internal, in `PdfAnnotation.Added.cs`; called by the review members of
`PdfPage`): reads the one or two entries of `/Annots` that were just appended (the annotation and its popup) with
`ReadEntry`, so the typed class for the subtype is chosen as for a page read, sets `InReplyTo` to the annotation the
caller gave and `Popup` to the new popup (with `SetParent`), and throws `InvalidOperationException` when an entry cannot
be read. It does not touch the `Replies` of the annotation replied to; see *ReviewAnnotationWriter*.

#### Error Handling

Malformed data never throws: entries that cannot be used are skipped and reported as `AnnotationDefect` issues, other
defects read as absent values. Tolerant resolution (`NameTreeReader.TryResolve`) turns `PdfException` into absence;
`ObjectDisposedException` from the document propagates, so reading the annotations of a disposed document throws it.
The snapshots are immutable after the page reader sets the relationships and are thread-safe; reading is not
thread-safe, like the document. `GetAppearance` never throws for malformed data (a stream that cannot be loaded or a
geometry that overflows is a problem); it throws `ArgumentOutOfRangeException` for an undefined kind and
`ObjectDisposedException` for a disposed document.

#### Dependencies

- **PdfPage** — the page's dictionary, resolver, owning document, and display transformation.
- **PdfRectangle**, **PdfQuadrilateral**, **PdfDisplayRectangle**, **PdfMatrix** — rectangles and their display image;
  the appearance geometry.
- **PdfAction** — the actions and destinations of links.
- **PdfDocument** — passed to `PdfAction` and `PdfDestination` to resolve destinations; gives the form of a widget.
- **PdfForm** — `FindWidgetByDictionary` and the field's button state, for the state of a widget without `/AS`.
- **PdfContentInterpreter** — its form matrix reader, shared so that the helper and the interpreter read `/Matrix`
  alike.
- **PdfTextExtractor** (`PdfPageText`, `PdfLetter`, `PdfRegionGeometry`) — the letters under the annotation and their
  joined text.
- **TextPositioner** — the overflow-refusing matrix construction and product.
- **NameTreeReader** — the shared tolerant resolution.
- **PdfDate** — the modification and creation dates.
- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfNumber`, `PdfInteger`,
  `PdfBoolean`, `PdfReference`, `PdfStream`, `PdfObjectId`, `IPdfObjectResolver`; **PdfException** — the damage it
  tolerates.

#### Callers

- **PdfPage** — `GetAnnotations` delegates to `ReadPage`; the review members call `ReadAdded`.
- **PdfTextExtractor** — runs `GetAppearance` for each annotation whose text is extracted.
- Applications — read the annotations and their targets; renderers and converters place appearance streams.
