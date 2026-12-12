### PdfEmbeddedFiles

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfEmbeddedFiles` unit reads the files embedded in a document (ISO 32000-2 §7.11 file specifications, §7.11.4
embedded file streams, §12.5.6.15 file attachment annotations, §14.13 associated files, and §7.11.6 collections) into a
snapshot: the attachments of the catalog's name tree, the files of file attachment annotations, the associated files
(`/AF`) of the catalog and the pages, and the portfolio description. An attachment carries what the page does not: the
structured data of a hybrid invoice, the sources of a report, the files of a portfolio. An application that reviews,
converts, or archives documents needs to list them, to describe them, and to extract their data safely, from damaged
and hostile files without the read failing or growing without bound, and without the library ever writing a file. The
unit exists so that every consumer shares one reading of the several places a file can be reached, one decoding rule
for names, and one set of bounds. New in PdfKit after `0.1.0-beta.1`, and additive: nothing in the beta API changes.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfEmbeddedFiles.cs` (the collection, the bounds, the
lookup, and the text helpers), `PdfEmbeddedFiles.Reader.cs` (the bounded reader of the name tree, the annotations, the
associated files, and the file specifications), `PdfEmbeddedFile.cs` (one file and its lazy data),
`PdfEmbeddedFileSource.cs` (the flags), and `PdfPortfolio.cs` (the portfolio description and `PdfPortfolioField`).
`PdfDocument.EmbeddedFiles.cs` (the lazy property) belongs to the `PdfDocument` unit. The issue kind
`EmbeddedFileDefect`, its factory in `ExtractionIssueMapper`, and the shared `ExtractionIssueLog` belong to the
Extraction subsystem, which owns the issue model, and the full-tree read `NameTreeReader.ReadAll` to the
`NameTreeReader` unit.

#### Data Model

- **PdfEmbeddedFiles** (public sealed partial class implementing `IReadOnlyList<PdfEmbeddedFile>`, private constructors,
  created by `Read`): the list, `Count`, the indexer, `Find`, `Portfolio`, `IsTruncated`, and `Issues` (a snapshot of
  the log). Private state: the document (the resolver), the files by embedded file stream (compared by reference), the
  `ExtractionIssueLog`, and a flag that the file limit was reached. The list is complete when the constructor returns,
  so the snapshot is immutable apart from the log and thread-safe.
- **PdfEmbeddedFile** (public sealed class, internal constructor): `Source`, `Name`, `TreeName`, `PageIndex`,
  `Annotation`, `ObjectId`, `FileSpecification`, `Stream`, `Description`, `MediaType`, `Relationship`, `Size`,
  `EncodedSize`, `Created`, `Modified`, `CheckSum`, `CollectionItem`, `GetBytes()`, `GetBytes(long)`, `OpenRead()`,
  `VerifyCheckSum()`, and `ToString()`. `Source`, `TreeName`, `PageIndex`, and `Annotation` have internal setters
  because a file reached in a second place gains them; the reader sets them before the snapshot is returned.
- **PdfEmbeddedFileSource** (public `[Flags]` enumeration): `None` (0), `NameTree` (1), `Annotation` (2), and
  `Associated` (4).
- **PdfPortfolio** (public sealed class, internal `Read`): `Dictionary`, `InitialDocument`, `View`, `Schema`, and
  `SortKeys`. **PdfPortfolioField** (public sealed record): `Key`, `Name`, `FieldType`, `Order`, `IsVisible`,
  `IsEditable`.
- Bounds (internal constants): the name tree limits of `NameTreeReader` (32 levels, 1,048,576 entries), 10,000 files,
  1,000,000 page annotation entries scanned, 1,000 entries per `/AF` array, 4,096 characters per name or key, 65,536
  characters per description or collection value, 1,000 portfolio schema fields, 100 portfolio sort keys, 100 collection
  item entries per file, 1,024 bytes of checksum, and 100 defect issues (in `ExtractionIssueLog`).

Invariants: a file appears once in the list (identified by its embedded file stream); `Source` is never `None`; a listed
file has a stream; the list is in the documented order.

#### Key Methods

**Read(catalog, document)** (internal): constructs the snapshot. In order: the portfolio from `/Collection`
(`PdfPortfolio.Read`); `ReadNameTree`; `ReadPages`, which also yields the pages' `/AF` arrays; the catalog's `/AF`; then
each page's `/AF` in page order. This gives the documented order: tree files, annotation files in page order, catalog
`/AF`, page `/AF`.

**ReadNameTree**: resolves `/Names` then takes the raw `/EmbeddedFiles` root and reads every pair with
`NameTreeReader.ReadAll` (keys are strings or names, values unresolved). A truncated read is a `LimitReached` issue
named `EmbeddedFileEntries`. For each pair, the key is decoded (a string through `PdfString.ToText`, a name by its
value) and cut at 4,096 characters, a repeated key is counted (one `EmbeddedFileDefect` for the document, each file
still listed), and the value goes to `AddFileSpecification`. Reading stops once the file limit is reached.

**ReadPages and ScanAnnotations**: one pass over `PdfDocument.Pages` (a `PdfException` while listing the pages is one
`EmbeddedFileDefect` and ends the search of pages). For each page whose `/Annots` resolves to an array, the raw entries
are looked at, each charged to the 1,000,000 entry budget, keeping the dictionaries whose `/Subtype` is
`FileAttachment`; only a page with a hit lists `PdfPage.GetAnnotations()` (so a document of many pages without
attachments pays only the scan) and maps annotation objects by dictionary identity (the document yields one instance per
object) to give each file its `Annotation`. The file specification is the annotation's `/FS`, and the page index the
page's. A spent budget is a `LimitReached` issue named `EmbeddedFileAnnotationScan` and ends the annotation scan, while
the pages' `/AF` arrays are still collected.

**ReadAssociated**: reads at most 1,000 entries of an `/AF` array (more is a `LimitReached` issue named
`EmbeddedFileAssociated`); each goes to `AddFileSpecification` with the `Associated` flag and, for a page's array, the
page index.

**AddFileSpecification**: resolves the value tolerantly. A string (an external file name) and anything that is not a
dictionary are skipped with an `EmbeddedFileDefect`. The name is read (`/UF`, else `/F`, each only when a string,
decoded with `PdfString.ToText`, cut at 4,096 characters). The embedded file stream is the first of the `/EF` entries
`/UF`, `/F`, and then up to 16 further entries that resolves to a stream; a specification without one is skipped with an
`EmbeddedFileDefect` naming the file ("no embedded file stream (external or broken)"). The stream's identity is the key
for the duplicate check: a file already listed only gains the new flag, the page index when it had none, the annotation
when it had none, and the tree key when it had none. Otherwise, when 10,000 files are listed, a `LimitReached` issue
named `EmbeddedFiles` is recorded and the file is not added; else the descriptive entries are read and the file added.
Nothing is decoded.

**Descriptive entries**: `Name` is the decoded name or the tree key. `Description` is `/Desc` as text. `MediaType` is
the stream's `/Subtype` name (the name object holds the decoded value, so an escaped slash reads as `/` in
`application/pdf`). `Relationship` is the `/AFRelationship` name. From the stream's `/Params`: `Size` when a
non-negative integer; `Created` and `Modified` through `PdfDate.TryParse`; `CheckSum` from the string's bytes (at most
1,024) as lowercase hexadecimal digits. An entry that is present but invalid reads as absent with one
`EmbeddedFileDefect`. `CollectionItem` renders the entries of `/CI` as text: a string, a name, a number, or a nested
item dictionary (`/P` prefix and `/D` data) at one level.

**Data**: `GetBytes()` is `PdfStream.DecodeToArray(resolver, 512 MiB)` and `GetBytes(maxBytes)` the same with the
caller's limit after checking it is between zero and `Array.MaxLength`; the filter pipeline enforces the limit on the
output of each filter, so a hostile stream is refused while it decodes. Every call decodes afresh and returns a new
array. `OpenRead` wraps the decoded array in a non-writable `MemoryStream`. `VerifyCheckSum` decodes with the default
limit and compares `MD5.HashData` with the checksum when it is 16 bytes, answering null when there is none, when it is
another length, or when the platform has no MD5. In an encrypted document the object store has already decrypted the
stream; a file with the relationship `EncryptedPayload` is returned as stored (its own encryption is the application's
business).

**PdfPortfolio.Read**: `InitialDocument` from `/D`, `View` from `/View` (`D` when absent), the schema from `/Schema`
(each entry other than `/Type` is a field dictionary keyed by its key: `/N` the name, `/Subtype` the type, `/O` the
order, `/V` visible unless false, `/E` editable only when true; a value that is not a dictionary is an
`EmbeddedFileDefect`), ordered with the fields that have an order first, stable; the sort keys from `/Sort /S` (a name
or an array of names). More than 1,000 schema fields is a `LimitReached` issue named `PortfolioSchemaFields`. A schema
field key and a sort key are cut at 4,096 characters like other names and keys, with one `EmbeddedFileDefect`.

**Find(name)**: ordinal comparison against `Name` or `TreeName`, the first in list order.

#### Error Handling

Malformed data never throws: entries that cannot be used are skipped and reported as `PdfExtractionIssue` values of kind
`EmbeddedFileDefect` (a specification without an embedded stream, an external file name, a repeated tree key, an invalid
date, size, or checksum, a cut name or description, a damaged portfolio field, or unreadable pages), and every limit
that cuts the read short is reported as `LimitReached` with the `LimitName` `EmbeddedFileEntries`, `EmbeddedFiles`,
`EmbeddedFileAnnotationScan`, `EmbeddedFileAssociated`, or `PortfolioSchemaFields`, with `IsTruncated` set.
`NameTreeReader.TryResolve` turns `PdfException` into absence; `ObjectDisposedException` propagates
(`PdfDocument.EmbeddedFiles` throws it once the document is disposed, and the data methods once the document is disposed
and the decoding needs it). A `PdfException` while loading the catalog gives an empty snapshot with one issue. The data
methods throw `PdfFormatException` for malformed filters or data and for output over the limit,
`PdfUnsupportedFeatureException` for an unknown or image filter, and `ArgumentOutOfRangeException` for an invalid limit.
Each distinct message is recorded once; at most 100 defects are kept, followed by one that says later ones are not
recorded, while limit issues are always kept. Messages that quote a name cut it at 80 characters and replace control
characters, because the name is untrusted.

**Security.** The name is untrusted text: it can hold separators, `..`, drive letters, device names, and control
characters, and the library never uses it as a path or writes any file. Listing decodes nothing, so a decompression bomb
costs nothing until a caller asks for the bytes, and then costs at most the limit the caller chose. Cycles and shared
nodes end at the second visit, and every scan is bounded. A file whose data is damaged is still listed.

**Approximations (the contract).** Only the descriptive entries named above are read: a file specification's other
entries (volume, thumbnail, related files `/RF`, collection item with deeper nesting) are not interpreted; external
files are reported and not listed; the snapshot does not follow later edits of the document; a file specification in an
annotation whose annotation object cannot be listed is listed without its `Annotation`; `/AF` entries that are not
embedded (the `/F` name only) are reported; file attachment annotations are not a separate annotation subclass.

#### Dependencies

- **NameTreeReader** — `ReadAll` of the embedded files name tree and the shared tolerant resolution.
- **PdfForm** — the shared `ReadEntry` helper (a tolerant, resolved entry read).
- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfStream` (decoding),
  `PdfInteger`, `PdfBoolean`, `PdfReference`, `PdfObjectId`, `IPdfObjectResolver`; **PdfException** — the damage it
  tolerates; **PdfDate** — the dates.
- **PdfPage** and **PdfAnnotation** — the pages' dictionaries, the annotation objects; **PdfDocument** — `Pages`.
- **PdfExtractionIssue**, `PdfExtractionIssueKind`, `ExtractionIssueMapper`, and `ExtractionIssueLog` (Extraction
  subsystem, which owns the issue type, a deliberate exception to the usual direction of dependencies, as for
  `PdfDocument.Issues` and `PdfForm`).

#### Callers

- **PdfDocument** — `EmbeddedFiles` reads it on first access.
- Applications — list the files, read their properties, and extract their data.
