### PdfPageLabels

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfPageLabels` unit reads the page labels of a document (ISO 32000-2 §12.4.2) into a snapshot and answers the two
questions readers ask of it: what is the label of a page, and which page has a label. Printed page numbers rarely
equal the position of a page in the file: front matter is numbered with Roman numerals, the body restarts at 1, an
appendix has a prefix such as `A-`. Citations, tables of contents, and review tools must speak the labels readers see,
and must read damaged and hostile label trees without failing or growing without bound. The unit exists so that every
consumer shares one numbering and one set of bounds.

The unit also writes page labels: `PdfDocument.SetPageLabels` takes the ranges (the same `PdfPageLabelRange` records the
reader returns), checks them against the rules the reader applies, and writes the catalog's `/PageLabels` number tree,
so that what is written reads back as equal ranges; `RemovePageLabels` removes the entry.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfPageLabels.cs` (the snapshot, the lookups, and the number
formatting), `PdfPageLabels.Reader.cs` (the reader of the number tree), `PdfPageLabels.Writer.cs` (the checks of the
ranges and their conversion to the pairs of the tree), `PdfPageLabelRange.cs` (the record), and
`PdfPageLabelStyle.cs` (the enumeration). `PdfDocument.PageLabels.cs` (the lazy property, the document-level lookups,
and `SetPageLabels` and `RemovePageLabels`) belongs to the `PdfDocument` unit, and `PdfPage.Label` to the `PdfPage`
unit. The issue kind `MetadataDefect`, its factory (`IssueFactory.CreateMetadataDefect`), and the shared `IssueLog`
belong to the `Foundation` folder, which holds the issue model, the full-tree read `NumberTreeReader.ReadAll` to the
`NumberTreeReader` unit, and the tree writing (`TreeWriter`, `TreeNodePool`) to the `TreeWriter` unit.

#### Data Model

- **PdfPageLabels** (public sealed partial class implementing `IReadOnlyList<PdfPageLabelRange>`, private constructor,
  created by `Read` or `CreateAbsent`): the list, `Count`, the indexer, `IsPresent` (false for the labels of a document
  without a page label tree, which has no ranges and no issues), `GetLabel`, `TryGetPageIndex`, `IsTruncated`, and
  `Issues` (a
  snapshot of the log). Private state: the document (which gives the page count), the ranges ordered by start page, the
  `IssueLog`, and the lazily built reverse lookup with the page count it was built for, guarded by a lock. The
  ranges are complete when the constructor returns, so the snapshot is immutable apart from the log and the cache, and
  thread-safe.
- **PdfPageLabelRange** (public sealed record): `StartPageIndex`, `Style`, `Prefix` (null when none), and `FirstNumber`.
- **PdfPageLabelStyle** (public enumeration): `None` (0), `DecimalArabic` (1), `UpperRoman` (2), `LowerRoman` (3),
  `UpperLetters` (4), and `LowerLetters` (5), for an absent `/S` and for `/S` values `D`, `R`, `r`, `A`, and `a`.
- Bounds (internal constants): the number tree limits of `NumberTreeReader` (32 levels, 1,048,576 entries), 100,000
  ranges, 1,024 characters per prefix, and 1,024 characters per Roman or letter numeral (a larger one is written in
  decimal digits), and 100 defect issues (in `IssueLog`).

Invariants: the ranges are ordered by start page, every start page is in `0` to `int.MaxValue`, and every first number
is at least 1.

#### Key Methods

**Read(catalog, document)** (internal): returns the absent snapshot of **CreateAbsent(document)** (`IsPresent` false, no
ranges) when the catalog has no `/PageLabels` dictionary; otherwise reads every pair of the tree with
`NumberTreeReader.ReadAll` (the read reports why it ended early as a `Cutoffs`: the entry budget is a `LimitReached`
issue named `PageLabelEntries` with limit value 1,048,576, a branch below the depth limit one named `PageLabelTreeDepth`
with limit value 32), orders the pairs by key, and reads one range for each. A negative key or one beyond `int.MaxValue`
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

**Document level**: `PdfDocument.PageLabels` caches the snapshot (never null: without a tree it is a snapshot with
`IsPresent` false); `GetPageLabel` and
`TryGetPageIndex` use it, and without one give the decimal page number and accept only a canonical decimal page number
within the page count (no sign, no leading zeros). `PdfPage.Label` asks its document at each read and falls back to the
decimal page number when the page has no document or has left it.

**ValidateRanges(ranges)** (internal, writer): refuses a null list (`ArgumentNullException`); copies the ranges and
refuses an empty list or one with more than 100,000 ranges, and a null range (`ArgumentException`); checks each range
with `RequireValid` against the one before it; and requires the first range to start at page index 0
(`ArgumentException`), so that every page has a label. **RequireValid** requires a start page that is not negative and
is greater than the previous range's (`ArgumentException`), a defined style, a first number of at least 1 that is not
too large for its style (`IsTooLong`, the reader's numeral limit), both `ArgumentOutOfRangeException`, and a prefix of
at most 1,024 characters (`ArgumentException`). These are the rules the reader applies, so that every accepted list
reads back as equal ranges (an empty prefix reads back as none).

**ToTreePairs(ranges)** (internal, writer): one pair for each range, keyed by its start page index, whose value is the
page label dictionary: `/S` with the name `D`, `R`, `r`, `A`, or `a` for the style (absent for `None`), `/P` with the
prefix as a text string when it is not empty, and `/St` with the first number when it is not 1.

**SetPageLabels(ranges)** (`PdfDocument`): validates the ranges, then writes them with `TreeWriter.WriteNumberTree`,
whose nodes are stored through a `TreeNodePool` that the document keeps (so a second call reuses the objects of the
first and empties those it no longer needs), points the catalog's `/PageLabels` at the new root, and discards the cached
snapshot (`_pageLabels`, `_pageLabelsRead`), so `PageLabels`, `GetPageLabel`, `TryGetPageIndex`, and `PdfPage.Label`
reflect the labels at once. Nothing is changed when validation fails. **RemovePageLabels()** removes the entry (a no-op
when there is none) and discards the snapshot. Both throw `ObjectDisposedException` when the document is disposed.

#### Error Handling

Malformed data never throws: entries that cannot be used are skipped or read as absent and reported as `PdfIssue` values
of kind `MetadataDefect` (a bad key or value, an unknown style, a bad first number or prefix, a cut prefix, a first
range that does not start at the first page, a first number too large for its style), and every limit that cuts the read
short is reported as `LimitReached` with the `LimitName` `PageLabelEntries`, `PageLabelTreeDepth`, or `PageLabelRanges`,
with `IsTruncated` set. `NameTreeReader.TryResolve` turns `PdfException` into absence; `ObjectDisposedException`
propagates. The lookups throw `ArgumentOutOfRangeException` for an index outside the pages, `ArgumentNullException` for
a null label, `PdfFormatException` when the page tree cannot be read, and `ObjectDisposedException` when the document is
disposed. A `PdfException` while loading the catalog gives the absent snapshot (`PageLabels.IsPresent` is false). Each
distinct message is recorded once; at most 100 defects are kept, followed by one that says later ones are not recorded,
while limit issues are always kept.

The writer throws before anything changes: `ArgumentNullException` for a null list, `ArgumentException` for an empty
list, a null range, a first range that does not start at page 0, start pages that are not strictly ascending, and a
prefix that is too long, and `ArgumentOutOfRangeException` for a first number below 1 or too large for its style and an
undefined style. `InvalidOperationException` when no object number is left for a node, and `PdfFormatException` when the
catalog cannot be loaded.

**Approximations (the contract).** The snapshot does not follow later edits of the document, in particular not the
insertion or removal of pages: the label of a page is computed from the stored ranges and the page count at the time of
the call; `SetPageLabels` and `RemovePageLabels` discard it. Keys at or beyond the page count are kept and unused, and
the writer does not check the start pages against the page count, so labels can be set before the pages are added.
Labels are not checked for uniqueness. A number with a Roman or letter style that is too large is written in decimal
digits, a deliberate departure from the standard's numerals for the sake of the bound; the writer refuses such a first
number.

#### Dependencies

- **NumberTreeReader** — `ReadAll` of the `/PageLabels` tree; **NameTreeReader** — the shared tolerant resolution.
  **TreeWriter** unit — `WriteNumberTree` and `TreeNodePool` for the written tree.
- **PdfForm** — the shared `ReadEntry` helper; **PdfEmbeddedFiles** — the shared `Truncate` text helper.
- **Objects subsystem** — `PdfDictionary`, `PdfName`, `PdfString`, `PdfInteger`, `IPdfObjectResolver`;
  **PdfException** — the damage it tolerates; **PdfDocument** — the page count.
- **PdfIssue**, `PdfIssueKind`, `IssueFactory`, and `IssueLog` (the `Foundation` folder, which holds the issue model
  and its shared construction).

#### Callers

- **PdfDocument** — `PageLabels`, `GetPageLabel`, `TryGetPageIndex`, `SetPageLabels`, and `RemovePageLabels`;
  **PdfPage** — `Label`.
- Applications — label pages and find pages by label, and write the labels of a generated document.
