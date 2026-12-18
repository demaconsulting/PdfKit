### PdfViewerPreferences

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfViewerPreferences` unit gives typed, nullable, writable access to the document's viewer settings: the catalog's
`/ViewerPreferences` dictionary (how a viewer presents the document window and how its print dialog starts), together
with the catalog's `/PageLayout` and `/PageMode`. Publishing guidelines commonly require the title to be displayed
instead of the file name, or the document to open with the bookmarks shown; before the unit, the title setting was
visible only indirectly as `PdfUaIssueKind.DisplayTitleNotSet` of a full PDF/UA check, and nothing read or set the other
entries.

The unit is catalog-level and cheap, so it follows the precedent of the cached catalog read models (never null, with
`IsPresent` and `Issues`) and of the typed settable wrappers (`PdfDocumentInfo`, `PdfDocument.Language`), and it is
reached through properties of `PdfDocument` (`ViewerPreferences`, `PageLayout`, and `PageMode`).

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfViewerPreferences.cs` (the live view, its documentation,
the getters, the setters, and `Issues`), `PdfViewerPreferences.Entries.cs` (the name tables, the rules that decide
whether a stored value is usable, and the parsers), `PdfDocument.ViewerPreferences.cs` (the three document members),
and the enumerations and the record it uses, one per file: `PdfPageLayout.cs`, `PdfPageMode.cs`,
`PdfNonFullScreenPageMode.cs`, `PdfReadingDirection.cs`, `PdfPageBox.cs`, `PdfPrintScaling.cs`, `PdfDuplexMode.cs`, and
`PdfPageRange.cs`.

#### Data Model

- **PdfViewerPreferences** (public sealed partial class, internal constructor, created once per document by
  `PdfDocument.ViewerPreferences`): holds only the owning document. It keeps no values: **every property reads the
  catalog when it is called** (a *live view*), and every setter writes the dictionary. Not thread-safe, like the
  document.
- The properties: the booleans `HideToolbar`, `HideMenubar`, `HideWindowUI`, `FitWindow`, `CenterWindow`,
  `DisplayDocTitle`, and `PickTrayByPdfSize` (`/PickTrayByPDFSize`) as `bool?`; `NonFullScreenPageMode`, `Direction`,
  `ViewArea`, `ViewClip`, `PrintArea`, `PrintClip`, `PrintScaling`, and `Duplex` as nullable enumerations; `NumCopies`
  as `int?`; `EnforcePrintScaling` as `bool?` (the `/Enforce` array contains `/PrintScaling`); `GetPrintPageRanges()`
  and `SetPrintPageRanges(...)` for `/PrintPageRange` (a method pair, because the ranges are built into a new list on
  every call); `IsPresent`, `Dictionary` (the live dictionary or null), and `Issues`.
- **The enumerations** `PdfPageLayout`, `PdfPageMode`, `PdfNonFullScreenPageMode`, `PdfReadingDirection`, `PdfPageBox`,
  `PdfPrintScaling`, and `PdfDuplexMode`, each value documented with its PDF name and the PDF version that introduced
  it, and the record `PdfPageRange(FirstPageIndex, LastPageIndex)` (zero-based, inclusive; the file stores one-based
  pairs).
- **NameMap&lt;T&gt;** (internal nested class): the two-way table between an enumeration's values and PDF names; `Parse`
  gives null for an unknown name, `ToName` refuses a value that is not a defined member.
- **Rules** (private static table): for each entry, its key, a test that a resolved value is usable, and a description
  of what is expected; `Issues` and the getters share the parsers behind it, so what is reported as unusable is exactly
  what reads as null.

**Null versus defaulted.** Every viewer preference is nullable: null means *the file does not say* (missing, wrong type,
or unknown), because several defaults are application-defined (the duplex mode, the number of copies, the page ranges,
and the print scaling start from the print dialog's own state) and because the check `DisplayDocTitle == true` must tell
"the author chose false" from "nobody said". `PdfDocument.PageLayout` and `PageMode` are **not nullable** and default to
`SinglePage` and `UseNone`: the specification fixes those defaults, every viewer applies them, and an absent entry
carries nothing a consumer acts on, so `PageMode == PdfPageMode.UseOutlines` needs no null handling. An unknown or
malformed layout or mode also reads as the default, silently (a property cannot carry issues, and the raw entry stays
visible in `Catalog`). Setting writes the explicit name, even for the default, so that what is set is stored and reads
back.

#### Key Methods

**Reading** (every getter): refuses a disposed document with `ObjectDisposedException`; finds the catalog and resolves
`/ViewerPreferences` (a `PdfException` while loading the catalog or the entry reads as no dictionary); resolves the
entry; the PDF null object counts as absent; and parses it with the parser of the entry. Wrong type, unknown name, a
`/NumCopies` below 1 or not a whole number (a real such as `3.0` is accepted), or malformed page ranges give null. Each
getter is a dictionary lookup, so reading is cheap and never changes the document.

**The page ranges.** `/PrintPageRange` is an array of integer pairs of one-based page numbers. It is usable when it is
an array of an even length of at most 10,000 pairs (a bound so that a hostile array cannot make each read expensive, a
shape bound that costs nothing to refuse and so is malformed data), each number is an integer from 1 to `int.MaxValue`
(an indirect integer is resolved), and each pair does not run backwards. An empty array is a valid value with no ranges.
`GetPrintPageRanges()` returns a new list each call. `SetPrintPageRanges` checks everything first (not empty, no null
range, a first index of at least 0, a last index not before the first, at most 10,000 ranges), so a refusal changes
nothing, and writes the pairs in the given order with a `long` conversion so that the largest index does not overflow;
null removes the entry.

**Issues**: a snapshot worked out on each call: one `MetadataDefect` warning per entry that is present and not usable
(message names the entry and what is expected), in the order of the rules, one issue when the catalog's entry is not a
dictionary, and one when the catalog or the entry cannot be loaded. An absent entry and the PDF null object are no
problem. Unknown keys are ignored (vendor extensions are legitimate).

**Writing** (every setter): validates the value first (an enumeration that is not a defined member and a number of
copies below 1 throw `ArgumentOutOfRangeException`), then `Write`: finds the dictionary in the catalog; for a value,
creates a direct dictionary in the catalog when there is none or the entry is not a dictionary, and sets the entry in
the existing dictionary, direct or indirect, in place; for null, removes the entry and removes `/ViewerPreferences` from
the catalog when the dictionary becomes empty, and never creates the dictionary. Because the dictionary is edited in
place and every mutator sets the modification flag the change tracker reads, a full save and an incremental save both
write the change (the changed catalog for a direct dictionary, the changed object for an indirect one). The unit does
not change the document's version for an entry that a later PDF version introduced (`/PrintScaling` is 1.6, `/Enforce`
is 2.0): the caller owns it, as for `PdfDocument.Version`.

**Enforce.** `EnforcePrintScaling` reads whether the `/Enforce` array contains `/PrintScaling` (null when the entry is
not an array). Setting true adds the name once (creating the array when needed), setting false removes it and keeps an
empty array so that false reads back, and setting null removes it and removes the array when it is left empty; other
names in the array are always kept.

**PdfDocument.ViewerPreferences** (property): refuses a disposed document and returns the one instance, created on first
access. **PdfDocument.PageLayout and PdfDocument.PageMode** (properties): read the catalog entry live through
`NameMap.Parse` and give the default for everything that does not parse (including a `PdfException`); the setter refuses
a disposed document, converts the value with `NameMap.ToName` (an undefined value throws `ArgumentOutOfRangeException`
before the catalog is touched), and writes the explicit name.

**The PDF/UA structure builder (the contract).** `PdfStructureBuilder` keeps writing
`/ViewerPreferences /DisplayDocTitle true` raw when it completes, with ownership and exact restore of an earlier raw
value and removal of a dictionary it created and left empty (see the design of the *PdfStructureBuilder* unit). Because
`PdfViewerPreferences` is a live view, the value is seen through `DisplayDocTitle` as soon as the builder has written
it, which happens before every save. An explicit `false` set through this unit before completion is replaced by `true`
at completion unless `PdfStructureBuilder.DisplayDocumentTitle` is false; turning the option off afterwards restores the
earlier value or removes the dictionary the builder created. `PdfUaChecker` reads `DisplayTitleNotSet` through
`document.ViewerPreferences.DisplayDocTitle is not true`, so null, false, and a malformed value all give the issue, as
they did before.

#### Error Handling

Reading never throws for damaged data: it gives null (or the layout and mode default) and `Issues` records what was
ignored. Caller mistakes throw BCL exceptions: `ObjectDisposedException` for a disposed document (every member of the
object, including one taken earlier), `ArgumentOutOfRangeException` for an enumeration value that is not a member and a
number of copies below 1, and `ArgumentException` for page ranges that cannot be written. A setter that cannot load the
catalog throws the `PdfFormatException` of `PdfDocument.Catalog`.

#### Dependencies

- **PdfDocument** (same subsystem) — the catalog, `Resolve`, and `ThrowIfDisposed`.
- **Objects subsystem** — `PdfDictionary` (edited in place), `PdfArray`, `PdfName`, `PdfBoolean`, `PdfInteger`,
  `PdfNumber`, and `PdfNull`.
- **PdfIssue** and the issue factory — the `MetadataDefect` warnings; **PdfException** — the damage it tolerates.

#### Callers

- Applications and the FileAssert checks `display-title: true` and `page-mode: bookmarks` — read the settings without a
  PDF/UA check; publishing tools — set the opening view and the print defaults, in a full save or an incremental update.
- `PdfUaChecker` — reads the title display preference through `PdfDocument.ViewerPreferences`.
- The `pdfkit info` command — reports the page layout, the page mode, and the title display setting.
