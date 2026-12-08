### PdfDocument

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfDocument` unit is the public entry point of the library. It opens a document from a stream, a file, a byte
array, or read-only memory, or creates an empty one, and exposes the document's versions, trailer, catalog, objects,
pages, document information, and revisions. It adds and replaces objects, sets the version, adds, inserts, removes,
moves, and imports pages, and saves the document in full or as an incremental update by assembling the input of the
*Writing* subsystem. It also contains `PdfRevision`,
the public description of one revision of the file. The open pattern was ported from the CanvasNet reader (same
owner, MIT); the memory overloads, the versions, the revisions, the public object access, creating, editing, and
saving are new.

Source files: `src/DemaConsulting.PdfKit.Core/Document/PdfDocument.cs` (opening, reading, creating, versions),
`Document/PdfDocument.Editing.cs` (adding and replacing objects, page operations, and import),
`Document/PdfDocument.Saving.cs` (saving), and `Document/PdfRevision.cs`. The three `PdfDocument` files are one partial
class.

#### Data Model

`PdfDocument` is a sealed partial class that implements `IPdfObjectResolver` and `IDisposable`. It holds:

- the `ObjectStore` of an opened document, null for a created document and after `Dispose`;
- a disposed flag, which every member checks (a created document has no store, so the store cannot signal disposal);
- the trailer and the catalog found when the document was opened or created;
- the `ChangeTracker`, which holds the added and replaced objects and allocates numbers for new objects, starting at
  the larger of the trailer's `/Size` and the highest table number plus one;
- the header version and the effective version, computed when the document is opened and changed by the `Version`
  setter (a created document starts at 1.7 for both);
- the revisions, built from the store's cross-reference sections when the document is opened (none when created);
- the page list and the document information, built on first access and cached; `SetObject` discards both, and
  every page operation replaces the page list with the one rebuilt after the edit;
- the import mappings: a `ConditionalWeakTable` from each source document instance to the mapping of its objects to
  their copies in this document, so that later imports from the same source reuse the copies without keeping the
  source alive;
- the internal `ResourceCache`, a `DocumentResourceCache` (Content subsystem) created on first access with
  `AddObject` as its callback and the document as its resolver, shared by every page and form of the document.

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

**Create()**: creates a tracker numbering from 1, adds the catalog (object 1, `/Type /Catalog`) and the page tree
root (object 2, `/Type /Pages /Kids [] /Count 0`), points the catalog's `/Pages` at the root, and builds a trailer
with `/Root 1 0 R`. No `/Info` is added until information is set.

**Catalog**: the dictionary the trailer's `/Root` resolves to, so that a replaced catalog is seen; the catalog found
when opening or creating when `/Root` no longer leads to a dictionary.

**Pages**: on first access, `PageTree.Build(Catalog, this)`, with the tracker and the resource cache set on every page
so that its content methods can add objects and its content builders share resources; cached (every rebuilt page list
gets the same tracker and cache). **PageCount** is `Pages.Count`.

**InsertPage(index, mediaBox)** and **AddPage(mediaBox)** (at the end): find the insertion point with
`PageEditor.FindInsertionPoint` first, so a refused insertion adds no object; add a new page dictionary
(`/Type /Page`, `/MediaBox` from `PdfRectangle.ToPdfArray`) with the tracker; insert it with `PageEditor.InsertAt`;
then rebuild the page list with `PageEditor.UpdateCounts` and return the page at `index`.

**RemovePage(index)** and **MovePage(fromIndex, toIndex)**: delegate to `PageEditor.Remove` and `PageEditor.Move` and
rebuild the page list.

**ImportPages(source, indexes, insertIndex)**: checks the arguments (null, the same document, disposal through the
source's `Pages`, each source index, and the insertion point) before copying anything; returns an empty list for no
indexes. It then completes the source's embedded fonts (`CompleteEmbeddedFonts` of the source), so that the copies
hold font programs rather than placeholders, gets or creates the mapping for the source, calls `ObjectImporter.Import`
with the chosen source pages, inserts the copies with `PageEditor.InsertAt`, rebuilds the page list, and returns the
new pages. Text the source shows with an embedded font after its pages were imported does not reach the copies already
made of that font, because later imports reuse those copies.
**ImportPages(source, indexes)** inserts at the end and **AppendDocument(source)** imports every source page in order.

**CreateFormXObject(boundingBox, matrix, group)**: checks disposal and returns a new `PdfFormXObject` bound to the
resource cache, with the identity matrix when none is given. Nothing is added to the document until the form's content
is finished.

**Info**: on first access, resolves the trailer's `/Info`. A dictionary that is an object of the document (the
entry is a reference) is passed to `PdfDocumentInfo` as is. Otherwise the dictionary is passed with an attach action,
`AttachInformation`, that adds it with `AddObject` and sets the trailer's `/Info` to the reference, which
`PdfDocumentInfo` calls before its first change, made through a property or directly to its `Dictionary`: a new empty
dictionary when there is none, or the dictionary held directly in the trailer, with its entries. Promoting a direct
dictionary is needed because an incremental save writes only objects, so an edit of a direct dictionary would
otherwise be lost. Reading therefore never changes the document. Every instance also receives `ThrowIfDisposed` as
its `ensureOpen` action, so an instance obtained before `Dispose` refuses later changes.

**Version (set)**: accepts 1.0 to 1.7 and 2.0 with major and minor parts only. For a created document it also sets
the header version. For an opened document, a version later than the header version is written to the catalog's
`/Version` as a name (ISO 32000-2 §7.7.2), so that an incremental update carries it; otherwise an existing catalog
`/Version` is removed.

**GetObject(id)** asks the tracker first and then the store (the null object for a created document).
**Resolve(value)** follows references with the shared `PdfReference.ResolveChain`, which detects cycles;
**Resolve&lt;T&gt;(value)** returns the result when it is a `T`.

**AddObject(value)** and **SetObject(id, value)** delegate to the tracker; `SetObject` also discards the cached page
list and information, which may contain the replaced object. `AddObject` throws `InvalidOperationException` when the
tracker has no number left below `int.MaxValue`.

**Save(Stream, options)**: checks the stream (not null, writable, and at position 0 when seekable) and the options
(`PdfSaveOptions.Validate`), then:

- for a full save, completes the embedded fonts and calls `DocumentWriter.Write` with `FullSaveInput(this, trailer,
  version, IsEncrypted)`, so the writer resolves objects through the overlay and the store;
- for an incremental save, refuses a created document and a repaired document (`InvalidOperationException`) and an
  encrypted document (`PdfUnsupportedFeatureException`), then completes the embedded fonts, so a refused save leaves
  them as they were and the completed objects are among the changes collected next, and calls `IncrementalWriter.Write`
  with
  `IncrementalSaveInput(store data, newest section offset and kind, store offset base, trailer, previous size,
  tracker.CollectChanges(store.LoadedObjects), this)`, so the writer follows a changed stream's indirect filter
  entries through the overlay and the store. The previous size (`PreviousSize`, a `long`) is the larger of the
  trailer's `/Size`, clamped to `int.MaxValue + 1`, and the highest table number plus one, and at least 1; computing
  it as a `long` keeps a file that uses object number `int.MaxValue` from wrapping to a negative number. The same value
  seeds the tracker, which stores it clamped to `int.MaxValue` (no number left). A hybrid file's newest section is
  classic, so the update is a classic section.

A seekable stream not at position 0 is refused because every offset the file records, and every position the result
reports, counts from the first byte written; for a stream already holding other data they would not match the
stream, and an incremental update cannot shift them because the original bytes keep their own offsets. A
non-seekable stream is written as it is.

**CompleteEmbeddedFonts()** (private): calls `DocumentResourceCache.CompleteFonts` with the tracker's `Set` when the
resource cache exists. Embedded fonts reserved their objects when first used, so completion fills in the same objects
on every save: their dictionaries in place and their font program and ToUnicode streams by replacement under the same
identities. A save after more text was drawn therefore writes a larger subset under the same object numbers, and the
objects of an incremental update stay consistent.

Apart from the completed font objects, the document in memory is not changed by saving and is not rebased after
saving; its revisions keep describing the opened file.

**Save(string path, options)** saves to a memory buffer first and then writes the file with `FileMode.Create`, so a
failed save leaves an existing file untouched and the document's own source file can be overwritten.
**ToArray(options)** saves to a memory buffer and returns its bytes.

**Dispose()**: sets the disposed flag, closes the tracker, and drops the store, the page list, and the information.
Every member then throws `ObjectDisposedException`.

#### Error Handling

- `ArgumentNullException` and `ArgumentException` for a null stream, path, or array, an empty path, or an unreadable
  stream.
- `IOException` (including `FileNotFoundException`) and `UnauthorizedAccessException` propagate from the file system.
- `PdfFormatException` for a missing header or version, or when no catalog is found; and from lazy members when an
  object cannot be read or the page tree has no root or is too deep.
- `PdfPasswordException` and `PdfUnsupportedFeatureException` propagate from the security handler.
- `ArgumentOutOfRangeException` for a version that is not a PDF version, for object number 0, and for page positions
  outside the page lists; `ArgumentNullException` for null values; `ArgumentException` for importing from the same
  document; `PdfUnsupportedFeatureException` for page edits that need a direct page tree node to be referred to.
- On save: `ArgumentException` for an unwritable stream, a seekable stream not at position 0, an empty path, or
  invalid options; `InvalidOperationException` for an incremental save of a created or repaired document, for an
  incremental update that would need an object number or `/Size` past `int.MaxValue`, and for objects that cannot be
  written;
  `PdfUnsupportedFeatureException` for encrypted documents (incremental, or full without `RemoveEncryption`);
  `PdfFormatException` for objects that cannot be read; `IOException` from the stream or file.
- `ObjectDisposedException` from every member after `Dispose` (`CreateFormXObject` included), from the setters of a
  `PdfDocumentInfo` obtained before it, and, through `AddObject` and the closed tracker, from content builders that
  register a new resource or finish after it.
- `InvalidOperationException` from `AddObject` when no object number below `int.MaxValue` is left.

The class is not thread-safe: object loading updates shared caches.

#### Dependencies

- **ObjectStore** — objects, trailer, catalog, sections, original data, loaded objects, offset base, encryption, and
  repair state.
- **ChangeTracker** — added and replaced objects, number allocation, the changes of an incremental save, and the
  replacement of completed font streams.
- **PageTree**, **PdfPage**, and **PdfDocumentInfo** — the page list and document information.
- **PageEditor** and **ObjectImporter** — page operations and page import.
- **PdfFormXObject**, **ResourceRegistry** (`DocumentResourceCache`), **PdfMatrix**, and **PdfTransparencyGroup**
  (*Content* subsystem) — form XObjects and the per-document resource cache, through which the embedded fonts are
  completed.
- **CrossReferenceReader** — `FindHeaderOffset`.
- **DocumentWriter** and **IncrementalWriter** (*Writing* subsystem) — the two save operations, with their inputs
  `FullSaveInput` and `IncrementalSaveInput`.
- **PdfSaveOptions** and **PdfSaveResult** (*Writing* subsystem) — the public save options and result.
- **PdfObject**, **PdfDictionary**, **PdfArray**, **PdfInteger**, and **PdfName** — the values it reads, creates, and
  returns.
- **PdfException** — `PdfFormatException` and `PdfUnsupportedFeatureException`.

#### Callers

Applications, and the later PdfKit steps that extract content from and sign documents.
