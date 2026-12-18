### PdfLinearization

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfLinearization` unit answers one question cheaply and safely: is this document linearized ("fast web view"), and
does the linearization still hold? Documents published for web download are often required to be linearized, and a file
stops being a fast web view as soon as it is changed after the producer that linearized it wrote it. Before the unit, a
consumer could only read the first bytes of the file, and nothing told whether a later incremental update had made the
claim stale. The unit reports the parameters the producer recorded and a validity verdict with the reasons exposed
separately.

The unit is a property of the document (`PdfDocument.Linearization`), not a static `Read`, because the work is constant:
it parses one object near the start of the file and compares values the document already has (the file length, the
revisions, and the repair state). Its value is "scalar or value-like", so null (not an empty value) means "not
linearized", as for `PdfDocument.Encryption`. It describes the file as it was opened, like `Revisions`, so it is read on
first access, cached, and never changes when the document is edited or saved in memory.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfLinearization.cs` (the record and its documentation),
`PdfLinearization.Reader.cs` (the internal reader and the validity rule), and `PdfDocument.Linearization.cs` (the
property and its cache fields).

#### Data Model

- **PdfLinearization** (public sealed partial record, internal constructor and `internal init` properties, created only
  by the reader): `Version` (`/Linearized`), `FileLength` (`/L`), `FirstPageObjectNumber` (`/O`), `FirstPageIndex`
  (`/P`, 0 by default), `PageCount` (`/N`), `HasHintStream` (`/H` is an array of two or four integers),
  `HasMatchingFileLength`, `HasLaterRevisions`, and `IsValid`. Immutable.
- Cache fields of `PdfDocument`: `_linearization` and `_linearizationRead`, under the usual single-threaded contract of
  the document's lazily read members.

#### Key Methods

**PdfLinearization.Read(store, revisions)** (internal static): finds the `%PDF-` header with
`CrossReferenceReader.FindHeaderOffset` (junk before it is tolerated), reads three tokens with a `Lexer` started at the
header (the lexer skips the header line and any comment lines, so the tokens are the object number, the generation, and
the keyword `obj`), and parses the dictionary with `ObjectParser.ParseObject`, with no resolver, so only direct values
count. The result is null unless the dictionary has a numeric `/Linearized` and direct integer `/L` (at least 0), `/O`
(at least 1, at most `int.MaxValue`), and `/N` (0 to `int.MaxValue`). `/P` is read when it is an integer in range and is
otherwise 0. The dictionary holds no strings, so no decryption is needed and an encrypted file reads like a plain one.

**The validity rule (the contract).** `IsValid` is true exactly when all of these hold:

1. the document was not repaired (`ObjectStore.IsRepaired` is false);
2. `HasMatchingFileLength`: `/L` equals the length of the whole file data as opened, including any bytes before the
   header and after the last end-of-file marker, so one byte added by a transfer breaks it, as it does in viewers;
3. the file has exactly two cross-reference sections (`HasLaterRevisions`, which is `Revisions.Count > 2`, is false and
   the count is not below two): the first-page section and the main section, which is what the cross-reference reader
   finds when it follows `/Prev` from the last `startxref` of a linearized file;
4. the newest section starts before the oldest
   (`Revisions[1].CrossReferenceOffset < Revisions[0].CrossReferenceOffset`): the first-page section is near the start
   of the file and the main section at its end.

A PdfKit incremental save of a linearized file appends a third section and changes the length, so the saved file reads
`HasLaterRevisions` true, `HasMatchingFileLength` false, and `IsValid` false; a full save writes a new file without a
parameter dictionary, so the saved file reads as not linearized (null). The library never writes a linearized file.

**What the verdict does not check (the contract).** The hint tables, the offsets `/E` (end of the first page) and `/T`
(first entry of the main table), the page count against the page tree, and the order and placement of the objects are
not verified; a producer that wrote wrong hints is not detected. `IsValid` is the structural test the library can make
without interpreting the hint streams. `HasMatchingFileLength` and `HasLaterRevisions` are exposed separately so that a
caller can report why a document is not a fast web view.

**PdfDocument.Linearization** (property): refuses a disposed document with `ObjectDisposedException`, returns null for a
created document (it has no file), otherwise reads once with the document's object store and revisions and caches the
result, including a null result.

#### Error Handling

Reading never throws for malformed data: a first object that cannot be lexed or parsed (`PdfException`), is not a
dictionary, or lacks a usable parameter reads as not linearized, and no issue is reported, because "not linearized" is a
valid answer about a file and not damage. The one caller mistake is a disposed document (`ObjectDisposedException`).
The internal reader refuses a null store or revision list with `ArgumentNullException`.

#### Dependencies

- **ObjectStore** — the file data, the repair state (`IsRepaired`), and (through `PdfDocument`) the revisions.
- **CrossReferenceReader** — `FindHeaderOffset`; **Lexer** and **ObjectParser** — the first object.
- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfInteger`, `PdfNumber`, and `PdfName`; **PdfException** — the
  damage it tolerates.
- **PdfRevision** (part of the `PdfDocument` unit) — the cross-reference offsets and the count.

#### Callers

- Applications and the FileAssert `linearized` check — assert that a published document is a valid fast web view, and
  report why it is not.
- `PdfDocument.Linearization` is the only caller of the reader.
