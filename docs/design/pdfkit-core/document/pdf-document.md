### PdfDocument

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfDocument` unit is the public entry point of PDF reading. It opens a document from a stream, a file, a byte
array, or read-only memory, and exposes the document's versions, trailer, catalog, objects, pages, document
information, and revisions. It also contains `PdfRevision`, the public description of one revision of the file.
The open pattern was ported from the CanvasNet reader (same owner, MIT); the memory overloads, the versions, the
revisions, and the public object access are new.

Source files: `src/DemaConsulting.PdfKit.Core/Document/PdfDocument.cs` and `Document/PdfRevision.cs`.

#### Data Model

`PdfDocument` is a sealed class that implements `IPdfObjectResolver` and `IDisposable`. It holds:

- the `ObjectStore`, set to null by `Dispose`;
- the header version and the effective version, computed when the document is opened;
- the revisions, built from the store's cross-reference sections when the document is opened;
- the page list and the document information, built on first access and cached.

`PdfRevision` is an immutable sealed class with an internal constructor: `Index` (0 for the original file),
`CrossReferenceOffset`, `IsCrossReferenceStream`, `HybridStreamOffset` (nullable), `EndOffset` (just past the `%%EOF`
line, or -1), and `Trailer`. Offsets are physical positions in the data, including bytes before the header.

#### Key Methods

**Open(Stream, password)**: checks that the stream is readable, copies it from its current position to its end into a
memory buffer, and opens the buffer. The stream is never closed.

**Open(string path, password)**: reads the file with `File.ReadAllBytes`, which closes it, and opens the bytes.

**Open(byte[], password)** and **Open(ReadOnlyMemory&lt;byte&gt;, password)**: open the data without copying.

1. Find the `%PDF-` header with `CrossReferenceReader.FindHeaderOffset` (first 1024 bytes) and parse the `major.minor`
   version after it.
2. Open the `ObjectStore`, which finds the catalog (see *ObjectStore*).
3. Read the catalog's `/Version` name; the effective version is the later of the two. The entry is optional and
   advisory, so a `/Version` that refers to an object that cannot be loaded (`PdfFormatException` or
   `PdfUnsupportedFeatureException`) is treated like a missing or invalid one rather than failing the open.
4. Map each cross-reference section, oldest first, to a `PdfRevision`.

Unexpected .NET exceptions from these steps are wrapped in `PdfFormatException`.

**Pages**: on first access, `PageTree.Build(catalog, this)`; cached. **PageCount** is `Pages.Count`.

**Info**: on first access, resolves the trailer's `/Info` (an empty dictionary when it is not a dictionary) and
creates `PdfDocumentInfo`; cached.

**GetObject(id)** delegates to the store. **Resolve(value)** follows references with the shared
`PdfReference.ResolveChain`, which detects cycles; **Resolve&lt;T&gt;(value)** returns the result when it is a `T`.

**Dispose()**: drops the store, the page list, and the information. Every member then throws
`ObjectDisposedException`, because each one checks the store first.

#### Error Handling

- `ArgumentNullException` and `ArgumentException` for a null stream, path, or array, an empty path, or an unreadable
  stream.
- `IOException` (including `FileNotFoundException`) and `UnauthorizedAccessException` propagate from the file system.
- `PdfFormatException` for a missing header or version, or when no catalog is found; and from lazy members when an
  object cannot be read or the page tree has no root or is too deep.
- `PdfPasswordException` and `PdfUnsupportedFeatureException` propagate from the security handler.
- `ObjectDisposedException` from every member after `Dispose`.

The class is not thread-safe: object loading updates shared caches.

#### Dependencies

- **ObjectStore** — objects, trailer, catalog, sections, encryption, and repair state.
- **PageTree**, **PdfPage**, and **PdfDocumentInfo** — the page list and document information.
- **CrossReferenceReader** — `FindHeaderOffset`.
- **PdfObject**, **PdfDictionary**, and **PdfName** — the values it reads and returns.
- **PdfException** — `PdfFormatException`.

#### Callers

Applications, and the later PdfKit steps that modify, extract from, and sign documents.
