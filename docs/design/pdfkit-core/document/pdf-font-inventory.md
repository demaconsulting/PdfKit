### PdfFontInventory

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfFontInventory` unit answers one question cheaply: which fonts does this document use, and are their font
programs embedded? Release pipelines and print vendors assert "all fonts are embedded" (consistent rendering on any
machine) on documents that make no PDF/A or PDF/UA claim. Before the unit, the only signal was the indirect
`FontNotEmbedded` issue of `PdfAChecker` and `PdfUaChecker`, which needs a full conformance check against a standard.
The inventory lists each distinct font once, with its name, kind, embedding, subset and standard 14 state, and the pages
that use it, and gives the common assertion as `AllEmbedded`.

The unit is a static read, not a property of the document: the walk visits every page's resources, forms, patterns,
annotation appearances, and Type 3 fonts, so it is not constant time, and a cached value would go stale after an edit.
`PdfStructureTree.Read` is the precedent for the shape (a static `Read` with an options record of `Max*` limits whose
`LimitName` equals the option name, and a cancellation token).

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfFontInventory.cs` (the snapshot, `AllEmbedded`, and
`Read`), `PdfFontInventory.Reader.cs` (the walk and the classification), `PdfFontInventoryItem.cs` (the read view of one
font), and `PdfFontInventoryOptions.cs` (the limits). The issue kind `FontDefect`, its factory
(`IssueFactory.CreateFontDefect`), and the shared `IssueLog` belong to the `Foundation` folder;
`PdfDocument.CompleteEmbeddedFonts` (made internal for this unit) belongs to the `PdfDocument` unit; the font file test
`PdfFontProgram.Find`, the standard font table, and `PdfDocumentFont.StripSubsetTag` belong to the `Fonts` subsystem.

#### Data Model

- **PdfFontInventory** (public sealed partial class implementing `IReadOnlyList<PdfFontInventoryItem>`, private
  constructor, created by `Read`): the list, `Count`, the indexer, `AllEmbedded`, `IsTruncated`, and `Issues` (a
  snapshot of the log taken when the read ends, so the snapshot never grows). Immutable; each item's `Dictionary` is the
  document's own object.
- **PdfFontInventoryItem** (public sealed class, internal init): `Name` (the `/BaseFont` as stored, subset tag included;
  empty when there is none), `Kind` (the existing `PdfDocumentFontKind`), `IsEmbedded`, `IsSubset`, `IsStandard14`,
  `ObjectId` (null for a direct dictionary), `Dictionary`, and `PageIndexes` (ascending).
- **PdfFontInventoryOptions** (public sealed record): `MaxFonts` (10,000) and `MaxNodes` (1,048,576), each at least 1,
  validated in the `init` accessor, and `Default`.
- Private walker state (nested in the partial class): the font records in discovery order with a reference-identity
  index; a memo from each resource dictionary (by identity) to its node, which holds the indexes of the fonts it lists
  and the resource dictionaries it leads to; and a memo from each walked root to the indexes of the fonts reachable from
  it.

Embedding rules: a font is embedded when its descriptor (for a composite font, the first descendant CIDFont's) has a
`/FontFile`, `/FontFile2`, or `/FontFile3` that resolves to a stream, which is `PdfFontProgram.Find` and equals
`PdfDocumentFont.Program != null`; only the presence of the stream is tested. A Type 3 font is embedded (its glyphs are
content streams in the font). A standard 14 font without a font file is not embedded; `IsStandard14` is reported
separately so a caller can apply its own policy. A font with no readable subtype has the kind `Unknown` and is
classified by its own descriptor.

#### Key Methods

**Read(document, options, cancellationToken)**: refuses a null document, takes the default options for null, polls the
token, reads `document.Pages` (which refuses a disposed document), calls `CompleteEmbeddedFonts` (so an unsaved created
document that uses an embedded font reports it as embedded, as the saved file does; it is idempotent and changes no
object identity), and runs the walker.

**Walker.Run**: for each page in order, polls the token and collects the page. The records are frozen into items at the
end, each with its page list.

**CollectPage**: the roots of a page are its resource dictionary (`PdfPage.Resources`, inherited attributes already
applied) and the resource dictionaries of the appearance streams of its annotations (the raw `/Annots` array; each
annotation's `/AP` entries `/N`, `/R`, and `/D`, each a stream or a dictionary of state streams). For each distinct root
the closure is obtained and the page index is appended once to each font of it (a font record remembers the last page
added, which keeps the list ascending and free of duplicates, because pages are processed in order).

**GetClosure(root)**: an iterative depth-first walk with an explicit stack and a visited set (so a form that uses itself
ends its branch), collecting the font indexes of each node in discovery order. The closure of a root is memoized, so
thousands of pages that share their resources cost one walk; a closure cut short by the budget is not memoized.

**GetNode(resources)**: reads one resource dictionary once, in a fixed order: the `/Font` entries; the `/XObject`
entries that are streams with `/Subtype /Form` (their `/Resources` become children); the `/Pattern` entries that are
streams (tiling patterns; their `/Resources` become children, and a shading pattern, a dictionary, has none); and the
`/ExtGState` entries (the font of a `/Font [font size]` entry, and the `/Resources` of the `/SMask` `/G` group form).
The resources of a Type 3 font are a child wherever the font is listed.

**AddFont and Classify**: a font entry that does not resolve to a dictionary is a `FontDefect` and is skipped. Fonts are
deduplicated by the identity of the resolved dictionary (the document caches its objects), so two names, two pages, or
two forms that reach one font object give one item; the object identifier is the one of the first reference seen.
`Classify` reads only the subtype, the name, the descendant, and the descriptor: it never loads widths, encodings,
ToUnicode maps, or font programs, which is why the inventory is cheap compared with `PdfDocumentFont.Load`. The
composite descendant is found as `PdfDocumentFont` finds it (a one-element array, or a bare dictionary). The subset
test is `PdfDocumentFont.StripSubsetTag`, and the standard 14 test is `PdfStandardFont.TryGetByName` on the name without
its tag, for simple Type 1, MMType1, and TrueType fonts only, as `PdfDocumentFont.StandardFont`.

**Spend**: the node budget. One node is spent for each resource dictionary entered by a closure walk, each font,
XObject, pattern, or graphics state entry read from a resource dictionary (once per dictionary), each annotation and
appearance stream examined, and each page-to-font link recorded (the size of the page indexes). When the budget is
spent, the walk stops, keeps what it has, reports one `LimitReached` issue named `MaxNodes`, and the snapshot is
truncated. The token is polled every 256 nodes.

**Limit of fonts**: a font beyond `MaxFonts` is not listed; one `LimitReached` issue named `MaxFonts` is reported, the
snapshot is truncated, and the walk continues so that the listed fonts keep their pages.

#### Error Handling

Malformed data never throws. `NameTreeReader.TryResolve` turns a `PdfException` while resolving a value into absence. A
resource entry that is not a font dictionary, a `/Font` category that is not a dictionary, an unknown font or CIDFont
subtype, a composite font without a descendant, a font descriptor that is not a dictionary, and a font file entry that
cannot be loaded are `PdfIssue` values of kind `FontDefect` (warnings); the font is still listed when it is a
dictionary, with the kind `Unknown` or as not embedded. Each distinct message is recorded once, at most 100 defects are
kept followed by one that says later ones are not recorded, and limit issues are always kept (`IssueLog`). Caller
mistakes throw: `ArgumentNullException` for a null document, `ObjectDisposedException` for a disposed document,
`ArgumentOutOfRangeException` for an option below 1, and `OperationCanceledException` when the token is cancelled (never
swallowed, no partial result).

**Approximations (the contract).** The walk is static and never interprets a content stream, so it reaches the fonts the
resources of the pages list: a font that only a content stream names but the resources do not list (a defect the content
interpreter reports) is not seen, and a font that the resources list but no operator selects is listed. It does not read
the default resources (`/AcroForm /DR`) or the default appearance (`/DA`) of a form field that has no appearance
stream, nor fonts in objects no page reaches. A form XObject or pattern without its own `/Resources` contributes nothing
(a form without resources uses the page's, which are walked already). `PdfAChecker` scans every object reachable from
the catalog, and `PdfUaChecker` checks the fonts of the letters actually shown, so the inventory and the checkers
legitimately differ in scope; where a font is page-reachable the inventory's `IsEmbedded` equals
`PdfDocumentFont.Program != null`, which is what `PdfAChecker` tests, and a test proves the agreement. The checkers
are not refactored onto the inventory: `PdfAChecker` also needs the ToUnicode state, which needs `PdfDocumentFont.Load`.

#### Dependencies

- **Fonts subsystem** — `PdfFontProgram.Find` (the font file test), `PdfStandardFont.TryGetByName` (the standard 14
  names and aliases), `PdfDocumentFont.StripSubsetTag`, and the enumeration `PdfDocumentFontKind`.
- **NameTreeReader** — the shared tolerant resolution (`TryResolve`).
- **PdfPage** and **PdfDocument** — the pages, their effective resources and raw dictionaries, the resolver, and
  `CompleteEmbeddedFonts`.
- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfStream`, `PdfName`, `PdfReference`, `PdfObjectId`;
  **PdfException** — the damage it tolerates.
- **PdfIssue**, `PdfIssueKind`, `IssueFactory`, and `IssueLog` (the `Foundation` folder).

#### Callers

- Applications and the FileAssert `fonts-embedded` check — assert that every font is embedded, and list the fonts that
  are not with their pages.
