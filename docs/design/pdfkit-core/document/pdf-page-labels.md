### PdfPageLabels

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfPageLabels` unit reads the page labels of a document (ISO 32000-2 §12.4.2) into a snapshot and answers the two
questions readers ask of it: what is the label of a page, and which page has a label. Printed page numbers rarely
equal the position of a page in the file: front matter is numbered with Roman numerals, the body restarts at 1, an
appendix has a prefix such as `A-`. Citations, tables of contents, and review tools must speak the labels readers see,
and must read damaged and hostile label trees without failing or growing without bound. The unit exists so that every
consumer shares one numbering and one set of bounds. New in PdfKit after `0.1.0-beta.1`, and additive: nothing in the
beta API changes.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfPageLabels.cs` (the snapshot, the lookups, and the number
formatting), `PdfPageLabels.Reader.cs` (the reader of the number tree), `PdfPageLabelRange.cs` (the record), and
`PdfPageLabelStyle.cs` (the enumeration). `PdfDocument.PageLabels.cs` (the lazy property and the document-level
lookups) belongs to the `PdfDocument` unit, and `PdfPage.Label` to the `PdfPage` unit. The issue kind `MetadataDefect`,
its factory in `ExtractionIssueMapper`, and the shared `ExtractionIssueLog` belong to the Extraction subsystem, which
owns the issue model, and the full-tree read `NumberTreeReader.ReadAll` to the `NumberTreeReader` unit.

#### Data Model

- **PdfPageLabels** (public sealed partial class implementing `IReadOnlyList<PdfPageLabelRange>`, private constructor,
  created by `Read`): the list, `Count`, the indexer, `GetLabel`, `TryGetPageIndex`, `IsTruncated`, and `Issues` (a
  snapshot of the log). Private state: the document (which gives the page count), the ranges ordered by start page, the
  `ExtractionIssueLog`, and the lazily built reverse lookup with the page count it was built for, guarded by a lock. The
  ranges are complete when the constructor returns, so the snapshot is immutable apart from the log and the cache.
- **PdfPageLabelRange** (public sealed record): `StartPageIndex`, `Style`, `Prefix` (null when none), and `FirstNumber`.
- **PdfPageLabelStyle** (public enumeration): `None` (0), `DecimalArabic` (1), `UpperRoman` (2), `LowerRoman` (3),
  `UpperLetters` (4), and `LowerLetters` (5), for an absent `/S` and for `/S` values `D`, `R`, `r`, `A`, and `a`.
- Bounds (internal constants): the number tree limits of `NumberTreeReader` (32 levels, 1,048,576 entries), 100,000
  ranges, 1,024 characters per prefix, and 1,024 characters per Roman or letter numeral (a larger one is written in
  decimal digits), and 100 defect issues (in `ExtractionIssueLog`).

Invariants: the ranges are ordered by start page, every start page is in `0` to `int.MaxValue`, and every first number
is at least 1.

#### Key Methods

**Read(catalog, document)** (internal): returns null when the catalog has no `/PageLabels` dictionary; otherwise reads
every pair of the tree with `NumberTreeReader.ReadAll` (a truncated read is a `LimitReached` issue named
`PageLabelEntries`), orders the pairs by key, and reads one range for each. A negative key or one beyond `int.MaxValue`
and a value that is not a dictionary are skipped with a `MetadataDefect`. When 100,000 ranges are kept, the next one is
a `LimitReached` issue named `PageLabelRanges` and the read ends, so the ranges with the lowest start pages are kept. A
first range that does not start at page index 0 is one `MetadataDefect`, because the earlier pages then have the default
label.

**ReadRange**: `/S` is a name `D`, `R`, `r`, `A`, or `a`; another name, or a value that is not a name, is a
`MetadataDefect` and the style is `None`. `/P` is decoded with `PdfString.ToText`, cut at 1,024 characters (reported),
and an empty prefix is none; a value that is not a string is a `MetadataDefect`. `/St` is an integer from 1 to
`int.MaxValue`, else a `MetadataDefect` and 1. A first number whose Roman or letter form would exceed the numeral limit
is reported once for the range.

**GetLabel(pageIndex)**: refuses an index outside `0` to the page count minus 1, then finds the last range that starts
at or before the page with a binary search. A page before the first range has the default label, its decimal one-based
page number. Otherwise the label is the prefix followed by the page's number, `FirstNumber + (pageIndex - start)`,
computed in `long` arithmetic and written by `FormatNumber`: decimal digits; Roman numerals from the hundreds, tens, and
units tables with `M` repeated for each thousand; letters, where the number `n` is the letter `(n - 1) mod 26` repeated
`(n - 1) / 26 + 1` times. A Roman number of 1,010,000 or more and a letters number above 26,624 would exceed the
numeral limit and are written in decimal digits. A range without a style has the prefix alone as the label.

**TryGetPageIndex(label)**: builds, under the lock, a dictionary from label to the first page index that has it by
labeling every page of the current page count, and rebuilds it when the page count has changed; the comparison is
ordinal.

**Document level**: `PdfDocument.PageLabels` caches the snapshot (null without a tree); `GetPageLabel` and
`TryGetPageIndex` use it, and without one give the decimal page number and accept only a canonical decimal page number
within the page count (no sign, no leading zeros). `PdfPage.Label` asks its document at each read and falls back to the
decimal page number when the page has no document or has left it.

#### Error Handling

Malformed data never throws: entries that cannot be used are skipped or read as absent and reported as
`PdfExtractionIssue` values of kind `MetadataDefect` (a bad key or value, an unknown style, a bad first number or
prefix, a cut prefix, a first range that does not start at the first page, a first number too large for its style), and
every limit that cuts the read short is reported as `LimitReached` with the `LimitName` `PageLabelEntries` or
`PageLabelRanges`, with `IsTruncated` set. `NameTreeReader.TryResolve` turns `PdfException` into absence;
`ObjectDisposedException` propagates. The lookups throw `ArgumentOutOfRangeException` for an index outside the pages,
`ArgumentNullException` for a null label, `PdfFormatException` when the page tree cannot be read, and
`ObjectDisposedException` when the document is disposed. A `PdfException` while loading the catalog gives no snapshot
(`PageLabels` is null). Each distinct message is recorded once; at most 100 defects are kept, followed by one that says
later ones are not recorded, while limit issues are always kept.

**Approximations (the contract).** The snapshot does not follow later edits of the document, in particular not the
insertion or removal of pages: the label of a page is computed from the stored ranges and the page count at the time of
the call. Keys at or beyond the page count are kept and unused. Labels are not checked for uniqueness. A number with a
Roman or letter style that is too large is written in decimal digits, a deliberate departure from the standard's
numerals for the sake of the bound.

#### Dependencies

- **NumberTreeReader** — `ReadAll` of the `/PageLabels` tree; **NameTreeReader** — the shared tolerant resolution.
- **PdfForm** — the shared `ReadEntry` helper; **PdfEmbeddedFiles** — the shared `Truncate` text helper.
- **Objects subsystem** — `PdfDictionary`, `PdfName`, `PdfString`, `PdfInteger`, `IPdfObjectResolver`;
  **PdfException** — the damage it tolerates; **PdfDocument** — the page count.
- **PdfExtractionIssue**, `PdfExtractionIssueKind`, `ExtractionIssueMapper`, and `ExtractionIssueLog` (Extraction
  subsystem, which owns the issue type, a deliberate exception to the usual direction of dependencies, as for
  `PdfForm` and `PdfEmbeddedFiles`).

#### Callers

- **PdfDocument** — `PageLabels`, `GetPageLabel`, and `TryGetPageIndex`; **PdfPage** — `Label`.
- Applications — label pages and find pages by label.
