### PdfDocument

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfDocument` unit is the public entry point of the library. It opens a document from a stream, a file, a byte
array, or read-only memory, or creates an empty one, and exposes the document's versions, trailer, catalog, objects,
pages, document information, and revisions. It adds and replaces objects, sets the version, adds, inserts, removes,
moves, and imports pages, and saves the document in full or as an incremental update by assembling the input of the
*Writing* subsystem. It reads, writes, and removes the document's XMP metadata stream, and finds pages and named
destinations for the annotation readers. It gives the builder of tagged PDF structure and completes the structure it
wrote every time the document is saved. It reports the damage it tolerates (a damaged page tree, page content entries
that are not streams, objects a repaired file defines twice) as `PdfIssue` values in `Issues`, with
`ValidatePages` and the `Open` overloads that take `PdfOpenOptions`. It also contains `PdfRevision`,
the public description of one revision of the file. `PdfRevision` and the members that expose the trailer, the catalog,
and the objects (`Trailer`, `Catalog`, `GetObject`, `AddObject`, and `SetObject`) are the documented low-level access to
the object graph; they are ordinary public API with a written contract (see *Low-Level Object Access* in the PdfKitCore
system design). The open pattern was ported from the CanvasNet reader (same
owner, MIT); the memory overloads, the versions, the revisions, the public object access, creating, editing, and
saving are new.

Source files: `src/DemaConsulting.PdfKit.Core/Document/PdfDocument.cs` (opening, reading, creating, versions),
`Document/PdfDocument.Editing.cs` (adding and replacing objects, page operations, and import with its options),
`Document/PdfDocument.Saving.cs` (saving), `Document/PdfDocument.Metadata.cs` (XMP metadata),
`Document/PdfDocument.Destinations.cs` (page and named destination lookups), `Document/PdfDocument.Structure.cs` (the
structure builder and its completion at save), `Document/PdfDocument.Issues.cs` (document-level issues, `ValidatePages`,
and the `Open` overloads with options), `Document/PdfOpenOptions.cs`, and `Document/PdfRevision.cs`,
`Document/PdfDocument.EmbeddedFiles.cs` (the embedded files member), and `Document/PdfDocument.PageLabels.cs` (the page
labels members), `Document/PdfDocument.Outline.cs` (the outline member), `Document/PdfDocument.Linearization.cs`
(the linearization member), and `Document/PdfDocument.ViewerPreferences.cs` (the viewer preferences, page layout, and
page mode members). The `PdfDocument` files are one partial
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
- the document issues: the page tree issues found by the tolerant walk that built the page list (null after a page
  operation replaced the list without a tolerant walk, so that they are found again on demand), and the content issues
  recorded by `ValidatePages` (null until the pages are validated); `SetObject` and every page operation discard
  both, and `Dispose` clears them;
- the import mappings: a `ConditionalWeakTable` from each source document instance to the mapping of its objects to
  their copies in this document, so that later imports from the same source reuse the copies without keeping the
  source alive;
- the internal `ResourceCache`, a `DocumentResourceCache` (Content subsystem) created on first access with
  `AddObject` as its callback, the document as its resolver, and a discard callback that removes an object through the
  change tracker (`ChangeTracker.Discard`), shared by every page and form of the document;
- the page index map: a dictionary from each page dictionary (by reference identity) to its index, built on first use
  for one page list and rebuilt when the page list is replaced;
- the structure builder, a `PdfStructureBuilder` (StructureWriting subsystem) created on first access of
  `StructureBuilder` with the document, `AddObject`, and the tracker's `Set` as its callbacks, and null until then.

`PdfRevision` is an immutable sealed class with an internal constructor: `Index` (0 for the original file),
`CrossReferenceOffset`, `IsCrossReferenceStream`, `HybridStreamOffset` (nullable), `EndOffset` (just past the `%%EOF`
line, or -1), `Trailer`, `DefinedObjects` (the identities the section, including a hybrid stream, marks in use, sorted
by object number; compressed entries have generation 0; object 0 is never listed), and `FreedObjectNumbers` (the
numbers other than 0 the section marks free, sorted). Offsets are physical positions in the data, including bytes
before the header. The two lists let signature verification tell which objects an update after a signature wrote.

#### Key Methods

**Open(Stream, password)**: checks that the stream is readable, copies it from its current position to its end into a
memory buffer, and opens the buffer. The stream is never closed.

**Open(Stream, password, options)** with `ShareMemoryStreamBuffer`: an opt-in. With the option false (or null options)
it copies the stream as above. With the option true and a readable `MemoryStream` whose `TryGetBuffer` succeeds, it
opens a `ReadOnlyMemory<byte>` over the stream's buffer from its current position to its length, without copying, and
leaves the stream's position alone. Ownership: the caller must not write to the stream, change its length, or otherwise
modify its buffer while the document is in use (the same rule as `Open(ReadOnlyMemory<byte>)`), and may close the
stream; the document never does. Any other stream, or a `MemoryStream` with a hidden buffer (created over a byte array
without `publiclyVisible`), is copied as usual.

**Open(string path, password)**: reads the file with `File.ReadAllBytes`, which closes it, and opens the bytes.

**Open(ReadOnlyMemory&lt;byte&gt;, password, options)** (a `byte[]` converts): opens the data without copying.

1. Find the `%PDF-` header with `CrossReferenceReader.FindHeaderOffset` (first 1024 bytes) and parse the `major.minor`
   version after it (`ReadHeader`). A missing marker, or a marker without a valid `major.minor` (`%PDF-1.`, `%PDF-1`,
   `%PDF-x.y`), does not stop the open: the header version is assumed to be 1.4 (`AssumedVersion`; pdf.js leaves the
   version unset, so 1.4 is this library's choice, not pdf.js behavior), the problem is kept (`HeaderProblem.Missing` or
   `InvalidVersion`, with the header text of at most 16 characters), and `Issues` reports it. `HasValidHeader` is the
   internal read-only property the PDF/A checker uses.
2. Open the `ObjectStore`, which finds the catalog (see *ObjectStore*). For a file with **no header**, the open is
   accepted only when the store opens and its catalog's `/Pages` leads to a dictionary (`ObjectStore.RootHasPages`);
   otherwise, and when the store cannot open for a reason that is not a password, an unsupported feature, or a spent
   limit, the open fails with the existing `PdfFormatException` "The data has no %PDF- header; it is not a PDF file."
   (so empty data, random bytes, and other file formats are still refused). A file with a header (valid or not) keeps
   the messages of the object store.
3. Read the catalog's `/Version` name; the effective version is the later of the two. The entry is optional and
   advisory, so a `/Version` that refers to an object that cannot be loaded (`PdfFormatException` or
   `PdfUnsupportedFeatureException`) is treated like a missing or invalid one rather than failing the open.
4. Map each cross-reference section, oldest first, to a `PdfRevision`, splitting the section's entries into the
   in-use and compressed identities (`DefinedObjects`) and the free numbers (`FreedObjectNumbers`).

Unexpected .NET exceptions from these steps are wrapped in `PdfFormatException`.

**Create()**: creates a tracker numbering from 1, adds the catalog (object 1, `/Type /Catalog`) and the page tree
root (object 2, `/Type /Pages /Kids [] /Count 0`), points the catalog's `/Pages` at the root, and builds a trailer
with `/Root 1 0 R`. No `/Info` is added until information is set.

**Catalog**: the dictionary the trailer's `/Root` resolves to, so that a replaced catalog is seen; the catalog found
when opening or creating when `/Root` no longer leads to a dictionary. When the object store made a catalog for the top
of a page tree (`CatalogIsSynthetic`), the constructor adds it to the document's tracker as a new object and names it in
the trailer's `/Root` (as `Create()` does for its catalog), so that `Catalog` resolves it and a save writes it; only
this case is promoted, a direct `/Root` dictionary keeps its behavior.

**Pages**: on first access, the tolerant `PageTree.Build(Catalog, this, issues)`, with the tracker, the resource cache,
and the document set on every page so that its content methods can add objects, its content builders share resources,
and its annotations resolve destinations; cached (every rebuilt page list gets the same tracker, cache, and document).
It keeps the issues of the walk and never throws for a damaged tree: a missing or unreadable page tree gives no pages
and a `PageAccessFailure` issue (a catalog that cannot be read at all is caught as a `PdfException` and reported the
same way). The strict walk stays for page editing, so a structural edit of a damaged tree still throws. **PageCount** is
`Pages.Count`. **DeclaredPageCount** is the root's `/Count` (`PageTree.ReadDeclaredCount`) read on first access and kept
until an edit discards the page list; null when absent, invalid, or unreadable, and so null whenever the root itself
cannot be read. When the tolerant walk recovers no page, it adds a `PagesNotRecoverable` error issue (code
`pages.none-recoverable`) unless the document is empty on purpose (a readable root whose count is zero, absent, or null,
and no kids; a `/Count` that is present but invalid or unreadable counts as lost pages): that holds whether the root
declared a count above zero or listed kids, or the page access failed (a catalog without a readable `/Pages` root, an
exception during the walk, or a catalog that cannot be read at all, where `WalkPageTree` adds the issue itself with
`PageTree.CreateNotRecoverableIssue`); there is no option that turns this into an exception.

**Issues**: builds the page list first (so the tree issues are complete; after a page operation the tree is walked again
for them), then returns a new list holding the tree issues, the content issues of `ValidatePages` when it has run, and
the repair issues. The open-time issues come first: one `FileStructureRepaired` warning when the header is missing (code
`format.header-missing`) or has no valid version (`format.header-version-invalid`), with `Context` keys `assumedVersion`
(`1.4`) and, when there is header text, `header`. The repair issues continue with one `ConflictingTrailers` warning when
the repair scan found trailers for the same root that disagree on `/Encrypt` (`Context` key `encrypt` is `applied` or
`ignored`, by whether the document is read as encrypted), and continue with the object store's structured replacements:
one `ReplacedObject` issue per recorded replacement (`ObjectId` of the object, `Context` keys `earlierOffset` and
`laterOffset`), and one issue with `Count` for the replacements beyond the recording cap of 100 (the same cap as the
string repair notes, which stay unchanged). The open-time issues also include one `FileStructureRepaired` warning with
the code `format.generation-clamped` for each object whose out-of-range generation number was read as 0 (`ObjectId` with
generation 0, `Context` keys `writtenGeneration` and `offset`; one summary issue with `Count` beyond the first 100),
and, when the store used another root than the trailer declared (`ObjectStore.RootFallback`), one
`FileStructureRepaired` warning with the code `format.root-fallback` (`ObjectId` the catalog or page tree top chosen,
`Context` keys `fallback` (`catalog` or `page-tree-root`) and `declaredRoot`). When the store could not read the
trailer's encryption dictionary (`ObjectStore.EncryptionProblem`), the open-time issues end with one
`EncryptionUnreadable` issue of severity `Error`, with the code `encryption.unreadable` and the `Context` key `reason`.
A file whose table is sound reports a
clamp only once the object has been loaded, so the cached list carries the store's `ClampedGenerationStamp` and is built
again when it has changed. A created document has no store and so no repair issues.

**ValidatePages()**: for every page, reads the `/Contents` entries with `PdfPage.ReadContentStreams()` and
keeps the `InvalidPageContents` issues, at most 1000 and then one `IssueLimitReached` issue (limit name
`PageContentIssues`); it does not decode any content. The result is cached, so calling it again returns the same issues
(idempotent), and `Issues` includes them afterwards; `SetObject` and page operations discard the result. It returns
`Issues`.

**Open(string, password, options)**, **Open(ReadOnlyMemory&lt;byte&gt;, ...)**, and **Open(Stream, ...)**: the three
methods have the same optional tail, `password` and `options`; a `byte[]` converts implicitly to the memory form (a null
array is then empty data, which is a `PdfFormatException`). Null options mean `PdfOpenOptions.Default`. Each opens the
data with the limits of the options (see below), and when `PdfOpenOptions.ValidatePages` is set calls `ValidatePages`
before returning, so `Issues` is complete at once. The `Stream` method also honors
`PdfOpenOptions.ShareMemoryStreamBuffer` (see above); the others ignore it, since they already read their data without a
further copy. The three carry a justified suppression of the analyzer rules RS0026 and RS0027, because the sources
differ in the type of their first parameter and a call can never match two of them.

**Resource limits (`PdfOpenOptions`).** The record holds the document-level object-model limits, each an `init` property
whose setter validates the documented range and throws `ArgumentOutOfRangeException`; the defaults are the values of the
library, so the default options and options that set none behave as before. `MaxParsedValues` (16,777,216
units; 1 to 1,073,741,824), `MaxObjectStreamCacheBytes` (512 MiB; 0 to 16 GiB), `MaxDecodedObjectStreamBytes` (4 GiB; 0
to 256 GiB), `MaxObjectStreamBytes` (512 MiB; 1 to 2,000,000,000), and `MaxCrossReferenceEntries` (8,388,608; 1 to
67,108,864). The maximums are what the library can honor safely: the decoded data of one stream is held in one array,
and the budgets stay bounded so that a mistaken value cannot ask for unbounded memory. Internally every `Open`
ends in the private `OpenWithLimits(data, password, limits)`, so the path, memory, and stream methods apply the limits
alike;
`CopyToMemory` is the stream copy of `Open(Stream)`. The nesting depth of arrays and dictionaries (64), the depth of
nested loads (32), and the limits of the individual readers (forms, optional content, structure, and so on) stay fixed:
they bound the stack or are not document-level, and the content limits are chosen per call. A limit that is exceeded is
the store's `PdfFormatException`, except an entry limit, which makes the store repair the table.

**InsertPage(index, mediaBox)** and **AddPage(mediaBox)** (at the end): find the insertion point with
`PageEditor.FindInsertionPoint` first, so a refused insertion adds no object; add a new page dictionary
(`/Type /Page`, `/MediaBox` from `PdfRectangle.ToPdfArray`) with the tracker; insert it with `PageEditor.InsertAt`;
then rebuild the page list with `PageEditor.UpdateCounts` and return the page at `index`.

**RemovePage(index)** and **MovePage(fromIndex, toIndex)**: delegate to `PageEditor.Remove` and `PageEditor.Move` and
rebuild the page list. `RemovePage` first calls `PageFeatureEditor.RemovePage` for the page, so that the outline items
that lead to it, its widgets in the form, and the structure content that refers to it leave the document with it (see
*PageFeatureEditor*); `MovePage` needs no such change, because the page keeps its identity.

**ImportPages(source, indexes, options)**: checks the arguments (null, the same document, disposal through the source's
`Pages`, each source index, and the insertion point, which is `PdfImportOptions.InsertIndex` or the end) before copying
anything; returns an empty list for no indexes. It then completes the source's embedded fonts (`CompleteEmbeddedFonts`
of the source), so that the copies hold font programs rather than placeholders, gets or creates the mapping for the
source, creates an `ObjectImporter` and runs it with the chosen source pages, inserts the copies with
`PageEditor.InsertAt`, rebuilds the page list, calls `PageFeatureEditor.Import` with the importer, the new page list,
and the options (`PdfImportOptions.Default` when the options are null) to bring the outline items, form fields,
structure, and (when asked) document information of the pages, and returns the new pages. Text the source shows with an
embedded font after its pages were imported does not reach the copies already made of that font, because later imports
reuse those copies. **AppendDocument(source, options)** imports every source page in order at the end (it ignores
`PdfImportOptions.InsertIndex`). Null options mean `PdfImportOptions.Default` for both methods.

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
(`PdfSaveOptions.Default` when null, `PdfSaveOptions.Validate` for the combinations), then refuses a document whose
encryption dictionary could not be read (`ObjectStore.IsEncryptionUnreadable`) with a
`PdfUnsupportedFeatureException` that has the code `encryption.unsupported-write`, in both modes and whatever the
options (`RemoveEncryption` included), because the strings of such a document may still be ciphertext and a write would
turn them into plain-looking data; then:

- for a full save, completes the embedded fonts and the structure and calls `DocumentWriter.Write` with
  `FullSaveInput(this, trailer,
  version, IsEncrypted)`, so the writer resolves objects through the overlay and the store;
- for an incremental save, refuses a created document and a repaired document (`InvalidOperationException`) and an
  encrypted document (`PdfUnsupportedFeatureException`), then completes the embedded fonts and the structure, so a
  refused save leaves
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

**StructureBuilder**: after the disposal check, creates the `PdfStructureBuilder` on first access (with the document,
`AddObject`, and the tracker's `Set`) and sets it as the `Structure` of the resource cache, so that content builders
and forms reach it to tag content; the same instance is returned afterwards. Nothing is added to the document until an
element is begun.

**CompleteCatalogWriters()** (private, in `PdfDocument.Saving.cs`): first completes the PDF/A entries when
`EnablePdfA` was called (the `PdfAOutput` unit: information defaults, synchronized XMP metadata, output intent, and
`PdfEmbeddedFileBuilder.EnsureAssociated`), then calls `Complete` of each catalog builder that exists
(the outline builder, the named destination builder, and the embedded file builder) and does nothing for builders
the document never asked for, so a document that never used them saves exactly as before. It runs after
`CompleteEmbeddedFonts` and before `CompleteStructure` in every full save and in every incremental save that passes its
refusals, before the changes are collected, so the objects the builders wrote and the catalog entries they changed are
among them. Each builder's `Complete` does nothing unless something changed since it last wrote, and reuses the objects
of its earlier writes.

**NamedDestinationBuilder** (property, in `PdfDocument.Destinations.cs`): throws `ObjectDisposedException` when
disposed; creates the `PdfNamedDestinationBuilder` on first access, with a `NameTreeEditor` for the `Dests` tree and a
`TreeNodePool` over `AddObject` and the tracker's `Set`, and returns the same instance afterwards.
**FindNamedDestination** (internal) first calls the builder's `Complete`, so names registered so far are found by the
links, outline items, and actions that read destinations; **HasNamedDestinationInTree(key)** (internal) looks a key up
in the `/Names /Dests` tree only, without writing pending names, for the builder's duplicate check.

**OutlineBuilder** (property, in `PdfDocument.Outline.cs`): throws `ObjectDisposedException` when disposed; creates the
`PdfOutlineBuilder` on first access with the document, `AddObject`, and the tracker's `Set`, and returns the same
instance afterwards. **Outline** completes the builder before it reads the snapshot, and the builder's `Complete` calls
`InvalidateOutline` (internal) to discard the cached snapshot, so the next read sees the written outline.

**CompleteStructure()** (private, in `PdfDocument.Structure.cs`): calls `PdfStructureBuilder.Complete` when the
builder exists, and does nothing otherwise, so a document that never asked for the builder saves exactly as before. It
runs after `CompleteEmbeddedFonts` in every full save and in every incremental save that passes its refusals, before
the changes are collected, so the completed objects (the parent tree, the ID tree, the structure tree root entries, the
catalog and page entries, and the references of tagged forms) are among them. `Complete` throws
`InvalidOperationException` while an element is open or a tagged form is not finished or not painted exactly once
directly on a page; the save then fails before anything is written. The objects it creates are numbered once and set
again on later saves through the tracker, so saving a document twice writes the same objects and does not grow the
file. The structure builder is the owner of these rules (see *PdfStructureBuilder*).

Apart from the completed font objects, the document in memory is not changed by saving and is not rebased after
saving; its revisions keep describing the opened file.

**Save(string path, options)** saves to a memory buffer first and then writes the file with `FileMode.Create`, so a
failed save leaves an existing file untouched and the document's own source file can be overwritten.
**ToArray(options)** saves to a memory buffer and returns its bytes.

**Dispose()**: sets the disposed flag, closes the tracker, and drops the store, the page list, and the information.
Every member then throws `ObjectDisposedException`.

**GetXmpMetadata()**: resolves the catalog's `/Metadata`; anything but a stream is no metadata. The stream is decoded
through all its filters (`GetDecodedData`) and the bytes decoded as text: UTF-32BE (`00 00 FE FF`), UTF-32LE
(`FF FE 00 00`, checked before UTF-16LE, whose mark it starts with), UTF-16BE (`FE FF`), UTF-16LE (`FF FE`), UTF-8 with
its mark, otherwise UTF-8 (invalid sequences become U+FFFD); the mark is dropped. The text is returned as stored.

**GetXmpMetadataDocument()**: parses that text with an `XmlReader` with `DtdProcessing.Prohibit` and no resolver,
loading the `XDocument` with whitespace preserved; an `XmlException` becomes `PdfFormatException`.

**SetXmpMetadata(xml)**: parses the text the same way to check it (`XmlException` becomes `ArgumentException`), then
encodes it as UTF-8 without a byte order mark. **SetXmpMetadata(XDocument)** refuses a document that has a document
type (`ArgumentException`, the same rule as the text), then writes the document with an `XmlWriter`
that omits the declaration and keeps whitespace (writer failures become `ArgumentException`). Both create a stream with
`PdfStream.Create` (no filters) and a dictionary `/Type /Metadata /Subtype /XML`, add it with `AddObject`, and set the
catalog's `/Metadata` to the reference. Saving never compresses streams of type `/Metadata` (`ObjectSerializer`), so
the text stays readable in the file; the catalog edit is found by incremental saves, and full saves drop the replaced
stream when nothing else refers to it. **RemoveXmpMetadata()** removes the catalog's entry when present. The custom XMP
property members (`FindXmpProperty`, `GetXmpProperties`, and `SetXmpProperty`) are designed by the `PdfXmpProperties`
unit; they use `GetXmpMetadataDocument` and `SetXmpMetadata(XDocument)`, so a `SetXmpMetadata` call replaces the custom
properties as it replaces the rest of the packet.

**FindPageIndex(pageDictionary)** (internal): builds the page index map for the current `Pages` list when it is missing
or was built for another list (the first page wins for a dictionary listed twice), then looks the dictionary up by
reference identity, which works whether the destination wrote the page as a reference or directly, because loaded
objects are cached instances.

**FindNamedDestination(name)** (internal): takes the bytes of a name or string (anything else finds nothing). A name is
looked up first in the catalog's `/Dests` dictionary (by a name with the same bytes) and then in the `/Names /Dests`
name tree with `NameTreeReader.Find`; a string in the reverse order. Entries are resolved tolerantly and the null object
is not a value.

**OptionalContent** (property, in `PdfDocument.OptionalContent.cs`): throws `ObjectDisposedException` when disposed; on
first access reads the catalog with `PdfOptionalContent.Read` and caches the result; it is never null: when the catalog
has no `/OCProperties` dictionary, or a `PdfException` happens while loading the catalog, the result is the absent
snapshot of `PdfOptionalContent.CreateAbsent` (`IsPresent` false, no groups, no issues, everything visible);
`Dispose` clears it. The snapshot does not follow later edits of
the catalog. The interpreter and the extractors reach it through the page's resolver, which is the document.

**Form** (property, in `PdfDocument.Form.cs`): throws `ObjectDisposedException` when disposed; on first access reads the
catalog with `PdfForm.Read` and caches the result; it is never null: without an `/AcroForm` dictionary, or when a
`PdfException` happens while loading the catalog, the result is the absent form of `PdfForm.CreateAbsent` (`IsPresent`
false, no fields, no issues). The snapshot does not follow later edits of the catalog.

**EmbeddedFiles** (property, in `PdfDocument.EmbeddedFiles.cs`): throws `ObjectDisposedException` when disposed; on
first access reads the catalog with `PdfEmbeddedFiles.Read` and caches the result; a `PdfException` while loading the
catalog gives an empty snapshot with one `EmbeddedFileDefect` issue (never null). The snapshot does not follow later
edits of the document (except that completing the embedded file builder discards it).

**EmbeddedFileBuilder** (property, in `PdfDocument.EmbeddedFiles.cs`): throws `ObjectDisposedException` when disposed;
creates the `PdfEmbeddedFileBuilder` on first access, with a `NameTreeEditor` for the `EmbeddedFiles` tree and a
`TreeNodePool` over `AddObject` and the tracker's `Set`, and returns the same instance afterwards. **EmbeddedFiles**
completes the builder before it reads the snapshot, and the builder discards the cached snapshot
(`InvalidateEmbeddedFiles`, internal) when a file is added and when the tree is written, so the next read lists the
files added so far. **HasEmbeddedFileInTree(key)** (internal) looks a key up in the `/Names /EmbeddedFiles` tree only,
without writing the pending files, for the builder's duplicate check.

**PageLabels** (property, in `PdfDocument.PageLabels.cs`): throws `ObjectDisposedException` when disposed; on first
access reads the catalog with `PdfPageLabels.Read` and caches the result; it is never null: when the catalog has no
`/PageLabels` dictionary, or a `PdfException` happens while loading the catalog, the result is the absent snapshot of
`PdfPageLabels.CreateAbsent` (`IsPresent` false, no ranges, no issues). **GetPageLabel(pageIndex)** and
**TryGetPageIndex(label, out pageIndex)** use the ranges when the snapshot is present; otherwise the label is the
decimal one-based page number and only a canonical decimal page number within `PageCount` is found; an index outside the
pages is an `ArgumentOutOfRangeException`, a null label an `ArgumentNullException`.

**SetPageLabels(ranges)** and **RemovePageLabels()** (in `PdfDocument.PageLabels.cs`): both throw
`ObjectDisposedException` when disposed. `SetPageLabels` validates the ranges with `PdfPageLabels.ValidateRanges`,
writes the number tree with `TreeWriter.WriteNumberTree` through a `TreeNodePool` the document keeps over `AddObject`
and the tracker's `Set` (so a later call reuses the objects), sets the catalog's `/PageLabels` to the new root, and
discards the cached snapshot, so the labels show at once; nothing changes when validation fails. `RemovePageLabels`
removes the catalog entry when there is one and discards the snapshot.

**Outline** (property, in `PdfDocument.Outline.cs`): throws `ObjectDisposedException` when disposed; under a lock, on
first access reads the catalog with `PdfOutline.Read` and caches the result, so concurrent first accesses share one
instance; the result is never null (an outline without items when the catalog has no `/Outlines` dictionary), and a
`PdfException` while loading the catalog gives an outline without items.

**Language** (property, in `PdfDocument.Metadata.cs`): throws `ObjectDisposedException` when disposed; resolves the
catalog's `/Lang` and returns its text (`PdfString.ToText`) when it is a non-empty string; absent, empty, or non-string
values and a `PdfException` while loading the catalog give null. The value is read on each call and not checked to be a
language tag.

**Linearization** (property, in `PdfDocument.Linearization.cs`): throws `ObjectDisposedException` when disposed; returns
null for a created document (no store); otherwise calls `PdfLinearization.Read` with the object store and the revisions
on first access and caches the result, a null result included (`_linearization`, `_linearizationRead`). The value
describes the file as it was opened and does not change when the document is edited or saved in memory. The rule is in
the design of the *PdfLinearization* unit.

**ViewerPreferences, PageLayout, and PageMode** (properties, in `PdfDocument.ViewerPreferences.cs`): `ViewerPreferences`
refuses a disposed document with `ObjectDisposedException` and returns the one `PdfViewerPreferences` instance, created
on first access (`_viewerPreferences`); the object is a live view of the catalog's `/ViewerPreferences` dictionary, so
nothing is cached about its values and it is never null. `PageLayout` and `PageMode` read the catalog's entry on each
call through the name tables of `PdfViewerPreferences` (`PageLayoutNames` and `PageModeNames`) and give `SinglePage` and
`UseNone` for a missing entry, a value that is not a name, an unknown name, and a `PdfException` while loading the
catalog; the setters refuse a disposed document, convert the value with the table (`ArgumentOutOfRangeException` for a
value that is not a member, before the catalog is touched), and write the explicit name into the catalog, so a full and
an incremental save both write it. The rules are in the design of the *PdfViewerPreferences* unit.

**GetXmpInfo()** (in `PdfDocument.Metadata.cs`): throws `ObjectDisposedException` when disposed; returns null when the
catalog's `/Metadata` is not a stream; otherwise decodes the stream with `GetDecodedData`, decodes the text as
`GetXmpMetadata` does, parses it with `ParseXml`, and gives the result to `PdfXmpInfo.Read`. A `PdfException` or an
`XmlException` becomes `PdfXmpInfo.CreateUnreadable`, so unreadable metadata never throws; each call reads afresh.

#### Error Handling

- `ArgumentNullException` and `ArgumentException` for a null stream, path, or array, an empty path, or an unreadable
  stream.
- `IOException` (including `FileNotFoundException`) and `UnauthorizedAccessException` propagate from the file system.
- `PdfFormatException` for a missing header or version, or when no catalog is found; and from lazy members when an
  object cannot be read (a damaged page tree is no longer one of these: `Pages` records it in `Issues`).
- `PdfPasswordException` and `PdfUnsupportedFeatureException` propagate from the security handler.
- `ArgumentOutOfRangeException` for a version that is not a PDF version, for object number 0, and for page positions
  outside the page lists; `ArgumentNullException` for null values; `ArgumentException` for importing from the same
  document; `PdfUnsupportedFeatureException` for page edits that need a direct page tree node to be referred to.
- `InvalidOperationException` from an import with structure when the target's structure tree cannot be appended to
  (the caller imports with `ImportStructure` off), or when a copied value is nested too deeply; the pages are already
  inserted then, with what the earlier steps of the import added.
- On save: `ArgumentException` for an unwritable stream, a seekable stream not at position 0, an empty path, or
  invalid options; `InvalidOperationException` for an incremental save of a created or repaired document, for an
  incremental update that would need an object number or `/Size` past `int.MaxValue`, and for objects that cannot be
  written;
  `PdfUnsupportedFeatureException` for encrypted documents (incremental, or full with neither `RemoveEncryption` nor
  `Encryption`) and for `Encryption` on a PDF/A document (`encryption.pdfa-forbidden`, checked first in `Save`);
  `PdfFormatException` for objects that cannot be read; `IOException` from the stream or file. A save also throws the
  `InvalidOperationException` of `PdfStructureBuilder.Complete` for a structure with an open element or a tagged form
  that is not finished or not painted exactly once directly on a page.
- `ObjectDisposedException` from every member after `Dispose` (`CreateFormXObject` included), from the setters of a
  `PdfDocumentInfo` obtained before it, and, through `AddObject` and the closed tracker, from content builders that
  register a new resource or finish after it.
- `InvalidOperationException` from `AddObject` when no object number below `int.MaxValue` is left.
- XMP metadata: `PdfFormatException` and `PdfUnsupportedFeatureException` from decoding the stream,
  `PdfFormatException` for metadata that is not well-formed XML or has a document type definition when parsed;
  `ArgumentNullException` and `ArgumentException` for null, malformed, or unwritable XML when set, with the document
  unchanged.
- The destination lookups throw only what `Pages` and `Catalog` throw; their callers treat `PdfException` as an
  unresolved destination.
- `Issues` and `ValidatePages` throw `ObjectDisposedException` after `Dispose` and otherwise never throw for damage;
  a null `options` argument of `Open` is the defaults.

The class is not thread-safe: object loading updates shared caches.

#### Dependencies

- **ObjectStore** — objects, trailer, catalog, sections, original data, loaded objects, offset base, encryption (and
  its public `PdfEncryptionInfo`, which `Encryption` returns after the disposal check), and repair state.
- **ChangeTracker** — added and replaced objects, number allocation, the changes of an incremental save, and the
  replacement of completed font streams.
- **PageTree**, **PdfPage**, and **PdfDocumentInfo** — the page list (built with the tolerant walk) and document
  information.
- **PdfTextExtractor** (*Extraction* subsystem) — owns `PdfIssue`, its kinds, severities, and the issue
  context helper, which the document-level issues use.
- **PageEditor**, **ObjectImporter**, and **PageFeatureEditor** — page operations, page import, and the outline items,
  form fields, structure, and information that go with imported and removed pages.
- **PdfImportOptions** — the choices of an import.
- **PdfFormXObject**, **ResourceRegistry** (`DocumentResourceCache`), **PdfMatrix**, and **PdfTransparencyGroup**
  (*Content* subsystem) — form XObjects and the per-document resource cache, through which the embedded fonts are
  completed.
- **CrossReferenceReader** — `FindHeaderOffset`.
- **NameTreeReader** — the `/Names /Dests` lookup and tolerant resolution.
- **PdfOutline** — the outline snapshot `Outline` reads (it reports its defects as `MetadataDefect` issues of its own)
  and the `PdfOutlineBuilder` that `OutlineBuilder` creates and every save completes.
- **PdfPageLabels** and **PdfXmpInfo** — the page label snapshot `PageLabels` reads (and the ranges `SetPageLabels`
  checks and converts) and the typed XMP view `GetXmpInfo` creates (both report their defects as `MetadataDefect` issues
  of their own).
- **PdfLinearization** — the linearization `Linearization` reads from the object store and the revisions, which reports
  no issues.
- **PdfViewerPreferences** — the live typed view `ViewerPreferences` returns, and the name tables `PageLayout` and
  `PageMode` read and write the catalog's layout and mode names with.
- **PdfStream** (*Objects* subsystem) — decoding and creating the metadata stream; `System.Xml` and `System.Xml.Linq`
  (part of .NET) — parsing and writing XML.
- **DocumentWriter** and **IncrementalWriter** (*Writing* subsystem) — the two save operations, with their inputs
  `FullSaveInput` and `IncrementalSaveInput`.
- **PdfSaveOptions** and **PdfSaveResult** (*Writing* subsystem) — the public save options and result.
- **PdfStructureBuilder** (*StructureWriting* subsystem) — the builder `StructureBuilder` returns and the completion
  (`Complete`) every save runs; it calls back into the document (`AddObject`, the tracker's `Set`, `Catalog`,
  `Resolve`, and `GetObject`).
- **PdfObject**, **PdfDictionary**, **PdfArray**, **PdfInteger**, and **PdfName** — the values it reads, creates, and
  returns.
- **PdfException** — `PdfFormatException` and `PdfUnsupportedFeatureException`.

#### Callers

- Applications, and the later PdfKit steps that extract content from and sign documents.
- **PdfAction** (`PdfDestination`) — `FindPageIndex` and `FindNamedDestination`.
- **PdfStructureBuilder** (*StructureWriting* subsystem) — reads the catalog, the pages, and the objects of the
  document and adds and replaces objects through it.
