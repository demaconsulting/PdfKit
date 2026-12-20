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
for names, and one set of bounds. The unit is additive: no member of an earlier release changes.

The unit also embeds files: `PdfEmbeddedFileBuilder` (obtained from `PdfDocument.EmbeddedFileBuilder`) writes
document-level attachments into the catalog's `/Names /EmbeddedFiles` name tree, each with its embedded file stream
(compressed, with `/Params` size, dates, and MD5 checksum) and file specification, and, when a relationship is given,
the PDF/A-3 associated file entries (`/AFRelationship` and the `/AF` array of the catalog or a page). It is the
counterpart of the reader: what it writes is what the reader lists, so the properties of `PdfEmbeddedFile` read back as
given.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfEmbeddedFiles.cs` (the collection, the bounds, the
lookup, and the text helpers), `PdfEmbeddedFiles.Reader.cs` (the bounded reader of the name tree, the annotations, the
associated files, and the file specifications), `PdfEmbeddedFile.cs` (one file and its lazy data),
`PdfEmbeddedFileSources.cs` (the flags), `PdfPortfolio.cs` (the portfolio description and `PdfPortfolioField`),
`PdfEmbeddedFileBuilder.cs` (the writer), `PdfEmbeddedFileOptions.cs` (the descriptive entries and the association), and
`PdfAssociatedFileRelationship.cs` (the enumeration). `PdfDocument.EmbeddedFiles.cs` (the lazy property and the builder
property) belongs to the `PdfDocument` unit. The issue kind `EmbeddedFileDefect`, its factory
(`IssueFactory.CreateEmbeddedFileDefect`), and the shared `IssueLog` belong to the `Foundation` folder, which holds the
issue model, the full-tree read `NameTreeReader.ReadAll` to the `NameTreeReader` unit, and the tree writing
(`NameTreeEditor`, `TreeNodePool`) to the `TreeWriter` unit.

#### Data Model

- **PdfEmbeddedFiles** (public sealed partial class implementing `IReadOnlyList<PdfEmbeddedFile>`, private constructors,
  created by `Read`): the list, `Count`, the indexer, `Find`, `Portfolio`, `IsTruncated`, and `Issues` (a snapshot of
  the log). Private state: the document (the resolver), the files by embedded file stream (compared by reference), the
  `IssueLog`, and a flag that the file limit was reached. The list is complete when the constructor returns,
  so the snapshot is immutable apart from the log and thread-safe.
- **PdfEmbeddedFile** (public sealed class, internal constructor): `Source`, `Name`, `TreeName`, `PageIndex`,
  `Annotation`, `ObjectId`, `FileSpecification`, `Stream`, `Description`, `MediaType`, `Relationship`, `Size`,
  `EncodedSize`, `CreationDate`, `ModificationDate`, `CheckSum`, `CollectionItem`, `GetBytes()`, `GetBytes(long)`,
  `OpenRead()`, `VerifyCheckSum()`, and `ToString()`. `Source`, `TreeName`, `PageIndex`, and `Annotation` have internal
  setters because a file reached in a second place gains them; the reader sets them before the snapshot is returned.
- **PdfEmbeddedFileSources** (public `[Flags]` enumeration): `None` (0), `NameTree` (1), `Annotation` (2), and
  `Associated` (4).
- **PdfPortfolio** (public sealed class, internal `Read`): `Dictionary`, `InitialDocument`, `View`, `Schema`, and
  `SortKeys`. **PdfPortfolioField** (public sealed record): `Key`, `Name`, `FieldType`, `Order`, `IsVisible`,
  `IsEditable`.
- Bounds (internal constants): the name tree limits of `NameTreeReader` (32 levels, 1,048,576 entries), 10,000 files,
  1,000,000 page annotation entries scanned, 1,000 entries per `/AF` array, 4,096 characters per name or key, 65,536
  characters per description or collection value, 1,000 portfolio schema fields, 100 portfolio sort keys, 100 collection
  item entries per file, 1,024 bytes of checksum, and 100 defect issues (in `IssueLog`).
- **PdfEmbeddedFileBuilder** (public sealed class, internal constructor, created by `PdfDocument.EmbeddedFileBuilder`):
  `Count`, `Names` (the names added through the builder, unordered), `Contains(fileName)`, and
  `Add(fileName, data, options)`, which returns the reference of the file specification. Internally: the document, the
  `NameTreeEditor` that writes the tree, a dictionary of the file specifications added, by name (ordinal), and a changed
  flag.
- **PdfEmbeddedFileOptions** (public sealed class with init-only properties): `MediaType`, `Description`,
  `CreationDate`, `ModificationDate`, `Relationship` (`PdfAssociatedFileRelationship?`), and `AssociatedPage`
  (`PdfPage?`).
- **PdfAssociatedFileRelationship** (public enumeration): `Source`, `Data`, `Alternative`, `Supplement`,
  `EncryptedPayload`, `FormData`, `Schema`, and `Unspecified`; the member name is the name that is written.

Invariants: a file appears once in the list (identified by its embedded file stream); `Source` is never `None`; a listed
file has a stream; the list is in the documented order. For the builder: every name added is unique among the document's
attachments and valid for the reader's bounds, every file has a stream whose `/Params /Size` is the length of its
uncompressed data, and a file with a relationship is in exactly one `/AF` array.

#### Key Methods

**Add(fileName, data, options)** (builder): checks the name (`RequireName`: not null, 1 to 4,096 characters, no control
characters) and the options (`RequireOptions`: a media type of the form `type/subtype` of printable ASCII token
characters (at most 255) with no other delimiters, a description of at most 65,536 characters, a defined relationship, a
page association only with a relationship and only for a page of the document); requires that the name is not an
attachment already (`Contains`: this builder's names, or a lookup in the document's name tree with
`NameTreeReader.Find`, which does not write the pending files first, so adding many files stays linear); enforces the
reader's bounds of 10,000 files (the document's own count, taken once when the first file is added by reading the
embedded files the document already lists, plus the files this builder added; each added file has a stream of its own,
so it always counts once, and the check comes before any object is created) and of 1,000 entries in an associated files
array; then writes, in this order, the
embedded file stream, the file specification, the association, and the registration, and returns the reference of the
specification.

*The stream* (`CreateStream`): `/Type /EmbeddedFile`; `/Subtype` as a name from the media type when given (the name
serializer writes the slash as `#2F`); `/Params` with `/Size` (the uncompressed length), `/CreationDate` and `/ModDate`
(`PdfDate.Format`) when given, and `/CheckSum`, the MD5 digest of the uncompressed bytes as a 16-byte hexadecimal string
(omitted only when the platform has no MD5); the data compressed with `FlateDecode` (`PdfStream.Create`); added to the
document as an object of its own. *The specification* (`CreateSpecification`): `/Type /Filespec`; `/F`, the name in
ASCII (a character outside printable ASCII becomes an underscore); `/UF`, the name as a text string; `/EF` with `/F` and
`/UF` both naming the stream; `/Desc` as a text string when given; `/AFRelationship` as the name of the relationship
when given.

*The association* (`FindAssociatedFiles`): when a relationship is given, the file specification is appended to the
`/AF` array of the page (`AssociatedPage`) or of the catalog; an existing array (direct or indirect) is extended in
place and a missing one is created. The `/AF` entry is written at once, and the snapshot of `EmbeddedFiles` is
discarded.

**Complete()** (builder, internal; called by every save and by `PdfDocument.EmbeddedFiles`): does nothing unless files
were added since the last write. Otherwise it has the `NameTreeEditor` merge the file specifications, keyed by the name
as a text string (`PdfString.FromText`, the encoding the reader decodes with `ToText`), into the `/Names /EmbeddedFiles`
tree, which writes a single node for up to 32 files and a balanced tree beyond that, reusing the objects of earlier
writes and keeping the attachments the document has; then discards the snapshot. The pending state is cleared only after
the merge succeeded, so a failed merge leaves the added files pending and the next call retries it.

**EnsureAssociated(modified)** (builder, internal; called by `PdfDocument` when PDF/A output is enabled, see the
`PdfAOutput` unit): for each file added through the builder, a file specification without `/AFRelationship` gets
`Unspecified` and is added to the catalog's `/AF` array, and its embedded file stream gets `/Subtype
application/octet-stream` when it has none and a `/Params /ModDate` when it has none. Repeated calls change nothing.

**Contains(fileName)**: true when the builder holds the name or the document's name tree has it.
**Read(catalog, document)** (internal): constructs the snapshot. In order: the portfolio from `/Collection`
(`PdfPortfolio.Read`); `ReadNameTree`; `ReadPages`, which also yields the pages' `/AF` arrays; the catalog's `/AF`; then
each page's `/AF` in page order. This gives the documented order: tree files, annotation files in page order, catalog
`/AF`, page `/AF`.

**ReadNameTree**: resolves `/Names` then takes the raw `/EmbeddedFiles` root and reads every pair with
`NameTreeReader.ReadAll` (keys are strings or names, values unresolved). The read reports why it ended early as a
`Cutoffs` (the entry budget, the depth limit, or both): the entry budget is a `LimitReached` issue named
`EmbeddedFileEntries` (limit value 1,048,576), a branch below the depth limit one named `EmbeddedFileTreeDepth` (limit
value 32). For each pair, the key is decoded (a string through `PdfString.ToText`, a name by its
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
`EmbeddedFileDefect` naming the file ("no embedded file stream (external or broken)"). When the document was opened
without a password because only its embedded files are encrypted (`PdfEncryptionCredential.NotAuthenticated`, the
`/AuthEvent /EFOpen` case) and the specification has a non-empty `/EF` dictionary, the stream cannot be loaded (the
handler refuses it with a password exception, which `NameTreeReader.TryResolve` swallows), so the skip message says that
the file is encrypted and needs the password, and the `EmbeddedFileDefect` issue carries the finer code
`encryption.password-required` (`IssueLog.AddDefect(message, code)`): the file is not listed, and its contents are never
returned as ciphertext. The stream's identity is the key
for the duplicate check: a file already listed only gains the new flag, the page index when it had none, the annotation
when it had none, and the tree key when it had none. Otherwise, when 10,000 files are listed, a `LimitReached` issue
named `EmbeddedFiles` is recorded and the file is not added; else the descriptive entries are read and the file added.
Nothing is decoded.

**Descriptive entries**: `Name` is the decoded name or the tree key. `Description` is `/Desc` as text. `MediaType` is
the stream's `/Subtype` name (the name object holds the decoded value, so an escaped slash reads as `/` in
`application/pdf`). `Relationship` is the `/AFRelationship` name. From the stream's `/Params`: `Size` when a
non-negative integer; `CreationDate` and `ModificationDate` through `PdfDate.TryParse`; `CheckSum` from the string's
bytes (at most 1,024) as lowercase hexadecimal digits. An entry that is present but invalid reads as absent with one
`EmbeddedFileDefect`. `CollectionItem` renders the entries of `/CI` as text: a string, a name, a number, or a nested
item dictionary (`/P` prefix and `/D` data) at one level.

**Data**: `GetBytes(maxBytes = null)` is `PdfStream.DecodeToArray(resolver, limit)` with 512 MiB for null, else the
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

Malformed data never throws: entries that cannot be used are skipped and reported as `PdfIssue` values of kind
`EmbeddedFileDefect` (a specification without an embedded stream, an external file name, a repeated tree key, an invalid
date, size, or checksum, a cut name or description, a damaged portfolio field, or unreadable pages), and every limit
that cuts the read short is reported as `LimitReached` with the `LimitName` `EmbeddedFileEntries`,
`EmbeddedFileTreeDepth`, `EmbeddedFiles`,
`EmbeddedFileAnnotationScan`, `EmbeddedFileAssociated`, or `PortfolioSchemaFields`, with `IsTruncated` set.
`NameTreeReader.TryResolve` turns `PdfException` into absence; `ObjectDisposedException` propagates
(`PdfDocument.EmbeddedFiles` throws it once the document is disposed, and the data methods once the document is disposed
and the decoding needs it). A `PdfException` while loading the catalog gives an empty snapshot with one issue. The data
methods throw `PdfFormatException` for malformed filters or data and for output over the limit,
`PdfUnsupportedFeatureException` for an unknown or image filter, and `ArgumentOutOfRangeException` for an invalid limit.
Each distinct message is recorded once; at most 100 defects are kept, followed by one that says later ones are not
recorded, while limit issues are always kept. Messages that quote a name cut it at 80 characters and replace control
characters, because the name is untrusted.

The builder throws before it changes anything it cannot undo: `ArgumentNullException` for a null name,
`ArgumentException` for an invalid or already used name, a media type that is not `type/subtype`, a description that is
too long, a page association without a relationship, and a page of another document (an undefined relationship is
refused earlier, with `ArgumentOutOfRangeException`, when the `PdfEmbeddedFileOptions` value is initialized),
`InvalidOperationException` beyond 10,000 files or 1,000 entries of an `/AF` array, or when no object number is left,
`ObjectDisposedException` through the document, and `PdfFormatException` when the catalog cannot be loaded. A failed
`Add` leaves the document as it was (an `/AF` array created for the file is the only exception, and an empty array is
harmless).

**Security.** The name is untrusted text: it can hold separators, `..`, drive letters, device names, and control
characters, and the library never uses it as a path or writes any file. Listing decodes nothing, so a decompression bomb
costs nothing until a caller asks for the bytes, and then costs at most the limit the caller chose. Cycles and shared
nodes end at the second visit, and every scan is bounded. A file whose data is damaged is still listed.

**Approximations (the contract).** Only the descriptive entries named above are read: a file specification's other
entries (volume, thumbnail, related files `/RF`, collection item with deeper nesting) are not interpreted; external
files are reported and not listed; the snapshot does not follow later edits of the document; a file specification in an
annotation whose annotation object cannot be listed is listed without its `Annotation`; `/AF` entries that are not
embedded (the `/F` name only) are reported; file attachment annotations are not a separate annotation subclass. The
builder writes document-level attachments and associated files only (not file attachment annotations, collection items,
or external files); it does not change the PDF version (associated files are a PDF 2.0 feature that PDF/A-3 uses on a
PDF 1.7 base); it does not require the media type or the modification date that PDF/A-3 asks of an embedded file
stream, and it writes `/F` in ASCII with underscores for other characters, the full name being in `/UF`.

#### Dependencies

- **NameTreeReader** — `ReadAll` of the embedded files name tree and the shared tolerant resolution, and `Find` for the
  builder's duplicate check; **TreeWriter** unit — `NameTreeEditor` and `TreeNodePool` for the written name tree.
- **PdfForm** — the shared `ReadEntry` helper (a tolerant, resolved entry read).
- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfStream` (decoding),
  `PdfInteger`, `PdfBoolean`, `PdfReference`, `PdfObjectId`, `IPdfObjectResolver`; **PdfException** — the damage it
  tolerates; **PdfDate** — the dates.
- **PdfPage** and **PdfAnnotation** — the pages' dictionaries (for the page association too), the annotation objects;
  **PdfDocument** — `Pages`, `Catalog`, `AddObject`, and the tracker's `Set` (through the pool).
- **PdfStream** (*Objects* subsystem) — creating the compressed embedded file stream;
  `System.Security.Cryptography.MD5` (part of .NET) — the checksum.
- **PdfIssue**, `PdfIssueKind`, `IssueFactory`, and `IssueLog` (the `Foundation` folder, which holds the issue model
  and its shared construction).

#### Callers

- **PdfDocument** — `EmbeddedFiles` reads it on first access, and `EmbeddedFileBuilder` creates the builder that every
  save completes.
- Applications — list the files, read their properties, and extract their data; embed files, such as the sources of a
  generated document.
