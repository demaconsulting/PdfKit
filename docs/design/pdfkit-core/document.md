## Document

![Document Structure](DocumentView.svg)

### Overview

The `Document` subsystem is the public face of PDF reading. It opens a PDF file, finds and decrypts its objects on
demand, and presents the document as consumers think of it: a version, a trailer and catalog, a list of pages with
their geometry, resources, and content, the document information, and the revisions of the file. Everything else in
the library serves it: the `Parsing` subsystem reads the cross-reference data and the objects, the `Filters` subsystem
decodes streams, the `Security` subsystem decrypts encrypted documents, and the `Objects` subsystem is the vocabulary
in which all of them exchange values.

The subsystem lives in the `Document/` source folder but uses the root `DemaConsulting.PdfKit` namespace, so that a
consumer needs a single `using` directive for the common types. It contains six units:

- **PdfDocument** — the public entry point: the `Open` overloads, versions, trailer, catalog, revisions, object
  access, and the lazily built page list and document information. `PdfRevision` belongs to this unit.
- **ObjectStore** — the internal engine that reads or rebuilds the cross-reference table, sets up decryption, and
  loads, decrypts, and caches indirect objects.
- **PageTree** — the internal walk of the page tree that produces the pages with their inherited attributes.
- **PdfPage** — one page: dictionary, geometry, resources, and content streams. `PdfRectangle` belongs to this unit.
- **PdfDocumentInfo** — the document information dictionary with decoded text and parsed dates.
- **PdfDate** — the parser for PDF date strings.

Not covered here: modifying or writing documents, interpreting content streams (text extraction and rendering), and
signatures, which are later steps; the object model, revisions, and stable object instances are already shaped for
them.

### Interfaces

**PdfDocument.Open**: opens a document.

- *Type*: Public static methods, `Open(Stream stream, string? password = null)`,
  `Open(string path, string? password = null)`, `Open(byte[] data, string? password = null)`, and
  `Open(ReadOnlyMemory<byte> data, string? password = null)`.
- *Role*: Provider, consumed by applications.
- *Contract*: The stream is read from its current position to its end and never closed; the file is read whole and
  closed before returning; an array or memory is used without copying and must not be modified while the document is
  in use. The password may be the user or owner password; null is the empty password.
- *Constraints*: `ArgumentNullException` and `ArgumentException` for invalid arguments; `IOException` and
  `UnauthorizedAccessException` from the file system; `PdfFormatException` when the data has no header or no catalog
  can be found; `PdfPasswordException` for a wrong or missing password; `PdfUnsupportedFeatureException` for
  unsupported encryption.

**PdfDocument members**: the opened document.

- *Type*: Public instance members: `HeaderVersion`, `Version`, `Trailer`, `Catalog`, `Info`, `Pages`, `PageCount`,
  `Revisions`, `IsEncrypted`, `IsRepaired`, `GetObject(PdfObjectId)`, `Resolve(PdfObject?)`,
  `Resolve<T>(PdfObject?)`, and `Dispose()`. `PdfDocument` implements `IPdfObjectResolver` and `IDisposable`.
- *Role*: Provider, consumed by applications and by later PdfKit steps.
- *Contract*: Objects are loaded on first access and the same instance is returned every time; missing objects are
  `PdfNull.Instance`. The page list and information are built on first access. After `Dispose` every member throws
  `ObjectDisposedException`.
- *Constraints*: Not thread-safe. Lazy access throws `PdfFormatException` (or `PdfUnsupportedFeatureException`) when
  an object it needs cannot be read.

**PdfPage, PdfRectangle, PdfDocumentInfo, PdfDate, and PdfRevision**: the values the document reports.

- *Type*: Public classes and structs with internal constructors (except `PdfRectangle` and the static `PdfDate`).
- *Role*: Provider, consumed by applications.
- *Contract*: `PdfPage` exposes `Index`, `ObjectId`, `Dictionary`, `MediaBox`, `CropBox`, `Rotation`, `Resources`,
  `GetContentStreams()`, and `GetContentData()`; `PdfDocumentInfo` exposes the six text entries, the two dates, and
  the dictionary; `PdfDate.TryParse` parses a date string; `PdfRevision` exposes `Index`, `CrossReferenceOffset`,
  `IsCrossReferenceStream`, `HybridStreamOffset`, `EndOffset`, and `Trailer`.
- *Constraints*: Page content methods throw `ObjectDisposedException` once the document is disposed.

**Parsing, Filters, and Security subsystems** (consumed): `CrossReferenceReader.Read`, `FindHeaderOffset`,
`CrossReferenceRepair.Scan` and `AddObjectStreams`, `Lexer`, `ObjectParser.ParseIndirectObject`,
`ObjectStreamReader`, `StandardSecurityHandler.FromTrailer` and `DecryptObject`, and, through `PdfStream`, the filter
pipeline. **Objects subsystem** (consumed): the object model and `IPdfObjectResolver`.

### Design

Opening a document follows the sequence below; the `ObjectStore` does most of the work.

1. `PdfDocument` checks the `%PDF-` header in the first 1024 bytes and reads the header version, rejecting data that
   is not a PDF file before any further work.
2. `ObjectStore` reads the cross-reference data with `CrossReferenceReader`. When that fails, the table is rebuilt by
   `CrossReferenceRepair.Scan`.
3. `StandardSecurityHandler.FromTrailer` authenticates the password when the trailer names an encryption dictionary.
   Objects loaded meanwhile are read without decryption, so the cache is then cleared except for the encryption
   dictionary, which is stored in the clear. A rebuilt table then learns the compressed objects by opening the object
   streams it found (decrypted), and the cache is cleared again.
4. The trailer's `/Root` must lead to a dictionary. If it does not, or loading it fails, a table read from the
   cross-reference data is abandoned and steps 3 and 4 are repeated with a rebuilt table; if that fails too, the file
   is reported as malformed.
5. `PdfDocument` reads the catalog's `/Version` and builds the revisions from the cross-reference sections.

Loading an object (`ObjectStore.GetObject`) looks it up in the cache, then in the table. Free and unknown numbers,
and generations that differ from the entry, are the null object. An object in the file body is parsed at its offset
and decrypted with its identifier; when the offset does not hold the object, the file is scanned once and the object
is parsed where the scan found it, which marks the document as repaired. An object in an object stream is parsed from
the cached reader of its container, which was loaded (and decrypted) through the same path, following `/Extends` when
the object is not in the named stream. A set of the numbers being loaded detects an object needed while it is itself
loading; the parser turns that into a search for `endstream` when it happens for a stream's `/Length`. Any unexpected
.NET exception from the parsing code is wrapped in `PdfFormatException`.

The page list is built on first access by `PageTree`, which walks the tree recursively in kid order, carrying the
inheritable attributes down. Pages are created with the document as their resolver, so their content is loaded
through the cache and refused after disposal. The information is read on first access from the trailer's `/Info`.

Robustness limits: the page tree is walked to a depth of 64 below the root and each node is visited once; reference
chains, `/Prev` chains, and `/Extends` chains are followed with visited sets; object loads nest at most 32 deep, every
recursive walk refuses to go deeper when the stack space left on the calling thread runs low, and loads that failed
because of damage are remembered; the joined content of a page and the cached object streams are each limited to
512 MiB (the object stream cache evicting the least recently used stream), the object stream decodes of a document to
4 GiB in total, and the parsed objects of a document to 16 Mi units of about 50 bytes; nesting and decoded sizes are
limited by the Parsing and Filters subsystems. Damage is tolerated where the intent is clear: junk before the header,
broken or missing cross-reference data, wrong offsets, wrong stream lengths, invalid page
attributes, invalid kids, cycles in the page tree, a missing media box (US Letter), and invalid information entries
(null).

The following diagram shows how an object is loaded:

```mermaid
flowchart TD
    A[GetObject id] --> B{Cached?}
    B -- yes --> C[Return cached instance]
    B -- no --> D{Table entry}
    D -- free / missing / stale generation --> E[Null object]
    D -- in use --> F[Parse at offset]
    F -- fails --> G[Parse where the scan found it]
    F --> H[Decrypt with object id]
    G --> H
    D -- compressed --> I[Object stream reader of container]
    I --> J[Parse from decoded data]
    H --> K[Cache and return]
    J --> K
```
