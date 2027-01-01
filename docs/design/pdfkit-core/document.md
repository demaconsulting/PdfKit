## Document

![Document Structure](DocumentView.svg)

### Overview

The `Document` subsystem is the public face of the library. It opens a PDF file, or creates an empty document, finds and
decrypts its objects on demand, and presents the document as consumers think of it: a version, a trailer and catalog, a
list of pages with their geometry, resources, and content, the document information, and the revisions of the file. It
records the objects the caller adds and replaces, finds the loaded objects the caller edited, edits the page list and
imports pages from other documents, saves the document in full or as an incremental update, reads and writes the XMP
metadata, lists each page's annotations with their links resolved in the document, adds link annotations to pages, reads
the optional content (layers) of the document and evaluates whether content in a layer is visible, reads the interactive
form (fields, values, and widgets) of the document, reads the files embedded in the document (attachments, file
attachment annotations, and associated files), reads the page labels, the language, and a typed view of the XMP metadata
of the document, and completes the structure of a tagged document whenever it is saved. Everything else in the library
serves it: the `Parsing` subsystem reads the cross-reference data and the objects, the `Filters` subsystem decodes and
encodes streams, the `Security` subsystem decrypts encrypted documents and builds the encryption of a saved one, the
`Writing` subsystem writes the saved file, and the `Objects` subsystem is the vocabulary in which all of them exchange
values.

The subsystem lives in the `Document/` source folder but uses the root `DemaConsulting.PdfKit` namespace, so that a
consumer needs a single `using` directive for the common types. It contains twenty-three units:

- **PdfDocument** — the public entry point: the `Open` overloads, `Create`, versions, trailer, catalog, revisions,
  object access, adding and replacing objects, saving, the lazily built page list and document information, the XMP
  metadata, the page and named destination lookups used by annotations, and the builder of tagged structure with its
  completion at every save. `PdfRevision` belongs to this unit.
- **ObjectStore** — the internal engine that reads or rebuilds the cross-reference table, sets up decryption, and
  loads, decrypts, and caches indirect objects, clearing their modification flags as they are cached.
- **ChangeTracker** — the internal record of added and replaced objects, the allocator of new object numbers, and
  the detector of loaded objects that were edited in place.
- **PageTree** — the internal walk of the page tree that produces the pages with their inherited attributes and their
  ancestry.
- **PdfPage** — one page: dictionary, settable geometry, resources, and content streams that can be replaced or appended
  to, read and stored as an editable list of content operations, or built with a content builder. `PdfRectangle`,
  `PdfQuadrilateral` (a transformed rectangle with its corners), `PdfDisplayRectangle` (a rectangle in the page's
  top-left-origin display space), `PdfPageSize`, and the internal `PageContentTarget` belong to this unit; the page also
  gives its display transformation for its crop box and rotation, and adds link annotations to a URI or to a page.
- **PageEditor** — the internal page tree editing: insertion, removal with pruning, moves with materialized inherited
  attributes, and count maintenance.
- **ObjectImporter** — the internal deep copy of pages and the objects they use from another document, whose mappings
  of the imported pages and annotations serve the next unit.
- **PageFeatureEditor** — the internal import of the outline items, form fields, structure, and information that
  belong to imported pages, and their removal with a removed page.
- **PdfImportOptions** — the public, immutable choices of which of those features an import carries.
- **PdfDocumentInfo** — the document information dictionary with decoded text and parsed dates, and setters that
  write them.
- **PdfDate** — the parser and formatter of PDF date strings.
- **PdfAnnotation** — the typed, read-only annotations of a page (`PdfAnnotation`, `PdfLinkAnnotation`,
  `PdfTextMarkupAnnotation`, `PdfPopupAnnotation`, `PdfTextAnnotation`, `PdfFreeTextAnnotation`), the review state of an
  annotation (`PdfAnnotationReviewState`), their flags (`PdfAnnotationFlags`), the defects found reading them
  (`PdfIssue` of kind `AnnotationDefect`), and the appearance an annotation shows (`PdfAppearance`,
  `PdfAppearanceKind`): the selected appearance stream mapped into the annotation's rectangle.
- **PdfOptionalContent** — the optional content (layers) of a document (`PdfOptionalContent`,
  `PdfOptionalContentGroup`, `PdfOptionalContentUsage`, `PdfOptionalContentConfiguration`,
  `PdfOptionalContentOrderItem`, `PdfOptionalContentAutoState`), the context of an evaluation
  (`PdfOptionalContentContext`, `PdfOptionalContentEvent`, `PdfOptionalContentBaseState`), and the evaluation of
  whether content that names a group, a membership dictionary, or a visibility expression is visible. The document
  (`PdfDocument.OptionalContent`) and annotations (`PdfAnnotation.IsOptionalContentVisible`) give it to consumers; the
  interpreter and the extractors use it to find hidden content.
- **PdfForm** — the interactive form (AcroForm) of a document (`PdfForm`, `PdfFormField`, `PdfFormWidget`,
  `PdfFormChoiceOption`, `PdfFormFieldType`, `PdfFormFieldFlags`): the field tree with inherited attributes, the values
  of text, choice, and button fields, and the widgets with their pages. The document (`PdfDocument.Form`) gives it to
  consumers.
- **PdfEmbeddedFiles** — the files embedded in a document (`PdfEmbeddedFiles`, `PdfEmbeddedFile`,
  `PdfEmbeddedFileSources`, `PdfPortfolio`, `PdfPortfolioField`): the name-tree attachments, file attachment
  annotations, and associated files, each with its name, descriptive entries, and lazily decoded data, and the portfolio
  description. The document (`PdfDocument.EmbeddedFiles`) gives it to consumers. The unit also embeds files
  (`PdfEmbeddedFileBuilder`, `PdfEmbeddedFileOptions`, `PdfAssociatedFileRelationship`), given by
  `PdfDocument.EmbeddedFileBuilder` and completed when the document is saved.
- **PdfPageLabels** — the page labels of a document (`PdfPageLabels`, `PdfPageLabelRange`, `PdfPageLabelStyle`): the
  ranges of the page label number tree, the label of each page, and the page of a label. The document
  (`PdfDocument.PageLabels`, `GetPageLabel`, and `TryGetPageIndex`) and the page (`PdfPage.Label`) give it to
  consumers, and `PdfDocument.SetPageLabels` and `RemovePageLabels` write and remove the labels.
- **PdfOutline** — the outline (bookmarks) of a document (`PdfOutline`, `PdfOutlineItem`, `PdfOutlineItemStyles`): the
  tree of items with their titles, levels, resolved destinations, actions, open state, color, and style, read within
  fixed bounds. The document (`PdfDocument.Outline`) gives it to consumers. The unit also writes outlines
  (`PdfOutlineBuilder`, `PdfOutlineItemBuilder`), given by `PdfDocument.OutlineBuilder` and completed when the document
  is saved.
- **PdfFontInventory** — the fonts the pages of a document use (`PdfFontInventory`, `PdfFontInventoryItem`,
  `PdfFontInventoryOptions`): a static, cheap walk of the resources that lists each distinct font once with its name,
  kind, whether its font program is embedded, whether it is a subset or a standard 14 font, and the pages that use it,
  within fixed bounds. `PdfFontInventory.Read` gives it to consumers.
- **PdfJavaScriptInventory** — the JavaScript a document carries (`PdfJavaScriptInventory`, `PdfJavaScript`,
  `PdfJavaScriptLocation`, `PdfJavaScriptInventoryOptions`): a static read of the catalog's name tree, open action, and
  additional actions, of the additional actions of pages, of the actions of annotations, and of the additional actions
  of form fields, following action chains, that lists each script with its location, trigger, page, field name, and
  bounded source, within fixed bounds, without running anything. `PdfJavaScriptInventory.Read` gives it to consumers.
- **PdfLinearization** — whether the document's file is linearized (fast web view) and whether that still holds
  (`PdfLinearization`): the parameters of the linearization parameter dictionary (file length, first page, page count,
  hint stream) read from the first object of the file, and a validity verdict (not repaired, the recorded length matches
  the file, exactly the two cross-reference sections of a linearized file in their order), cheap enough to be a
  property. `PdfDocument.Linearization` gives it to consumers.
- **PdfViewerPreferences** — the viewer settings of a document: the live, typed, writable view of the catalog's
  `/ViewerPreferences` dictionary (`PdfViewerPreferences`, with the enumerations `PdfNonFullScreenPageMode`,
  `PdfReadingDirection`, `PdfPageBox`, `PdfPrintScaling`, and `PdfDuplexMode` and the record `PdfPageRange`), and the
  catalog's page layout and page mode (`PdfPageLayout` and `PdfPageMode`), read without throwing (a value the file does
  not state, or states wrongly, is null, with a warning) and written into the catalog so that full and incremental saves
  keep the change. `PdfDocument.ViewerPreferences`, `PageLayout`, and `PageMode` give it to consumers.
- **PdfXmpInfo** — the typed view of the XMP metadata of a document (`PdfXmpInfo`, `PdfAIdentification`): the Dublin
  Core, XMP Basic, and PDF schema properties and the PDF/A and PDF/UA identification, read from either RDF form without
  throwing. The document (`PdfDocument.GetXmpInfo`) gives it to consumers.
- **PdfXmpProperties** — custom text properties of the XMP metadata in a namespace the caller names
  (`PdfDocument.FindXmpProperty`, `GetXmpProperties`, and `SetXmpProperty`): read exactly, set as one simple text
  element, and removed, each written property declared in a PDF/A extension schema description so that the packet stays
  valid in either order with the PDF/A output and the PDF/UA schema.
- **PdfAOutput** — PDF/A-3 output (`PdfAConformance`, `PdfIccProfiles`, and `PdfDocument.EnablePdfA`,
  `PdfDocument.PdfA`): the identification, the extension schema description of the PDF/UA identification, the XMP
  properties kept equal to the information dictionary, a `GTS_PDFA1` output intent with an sRGB profile generated in
  code, and the associated files, written at once and before every save.
- **PdfAChecker** — the checker of common problems against the PDF/A level a document claims or a level the caller names
  (`PdfAChecker`, `PdfAIssue`, `PdfAIssueKind`; PDF/A-1 to PDF/A-4 in this version): identification, output
  intent,
  metadata, fonts, forbidden content, encryption, and embedded files, with a claim of a part that is not checked
  reported as such.
- **PdfAProfile** — the internal per-level data (`PdfAProfile`): what each PDF/A level requires and allows, and the
  mapping of a claimed identification to a profile; the rule set of `PdfAChecker` reads it.
- **PdfAction** — the actions of links (`PdfAction`, `PdfUriAction`, `PdfGoToAction`, `PdfRemoteGoToAction`,
  `PdfLaunchAction`, `PdfNamedAction`) and destinations (`PdfDestination`, `PdfDestinationKind`), and the description of
  a destination to write (`PdfDestinationTarget`).
- **NameTreeReader** — the internal, bounded, cycle-safe lookup of a key in a name tree, the read of all its pairs
  (used for the embedded files), and the tolerant resolution shared by the readers of document structure.
- **NumberTreeReader** — the internal, bounded, cycle-safe read of all key and value pairs of a number tree, used by the
  `Structure` subsystem for the parent tree of tagged documents and for the page labels.
- **TreeWriter** — the internal writer of number trees and name trees as balanced trees of small nodes, used by the
  `StructureWriting` subsystem for the parent tree and the ID tree of tagged documents, and, with its name tree editor
  and node pool, by the writers of the catalog's name trees.
- **PdfNamedDestinationBuilder** — registers named destinations (`PdfDocument.NamedDestinationBuilder`) and writes them
  into the catalog's `/Names /Dests` name tree, merged with the names the document has; links that lead to a name are
  added by `PdfPage.AddLinkAnnotation` with `PdfDestinationTarget.Named`.
- **ReviewAnnotationWriter** — writes the review annotations `PdfPage` adds (notes and review-state changes, free text,
  and highlight, underline, strikeout, and squiggly markups): the annotation dictionaries with their common markup
  entries, replies, and popups, the generated appearance streams, the wrapping of free text, and the options records
  (`PdfMarkupAnnotationOptions`, `PdfTextAnnotationOptions`, `PdfFreeTextAnnotationOptions`).

Not covered here: the syntax of the saved file, which is the `Writing` subsystem's; the syntax of content operations,
which is the `Content` subsystem's; interpreting content streams and extracting text and images, which are the
`Interpretation` and `Extraction` subsystems' (they use the page, not the other way round, except that `PdfDocument` and
`PdfPage` depend on the `Extraction` subsystem's `PdfTextExtractor` unit, which owns `PdfIssue`, to report
document and page damage); the meaning of XMP
properties (the metadata is exchanged as XML text or an XML document, without schema modeling); writing annotations
other than links; the logical structure of a tagged document, which is the `StructureWriting` subsystem's (the document
only gives its builder and completes it at save, and imports and removes the structure of whole pages with the
builder's help);
and signatures, a later step. The object model, revisions, stable object
instances, and the positions reported by saves are already shaped for them.

### Interfaces

**PdfDocument.Open**: opens a document.

- *Type*: Public static methods, `Open(Stream stream, string? password = null, PdfOpenOptions? options = null)`,
  `Open(string path, string? password = null, PdfOpenOptions? options = null)`, and
  `Open(ReadOnlyMemory<byte> data, string? password = null, PdfOpenOptions? options = null)` (a `byte[]` converts
  implicitly). The password stays a parameter of its own, not part of the options.
- *Role*: Provider, consumed by applications.
- *Contract*: The stream is read from its current position to its end and never closed; the file is read whole and
  closed before returning; an array or memory is used without copying and must not be modified while the document is
  in use. The password may be the user or owner password; null is the empty password. With
  `PdfOpenOptions.ValidatePages` the pages are checked (`ValidatePages()`) before the document is returned; with
  `PdfOpenOptions.ShareMemoryStreamBuffer` a stream overload reads a `MemoryStream`'s visible buffer in place.
- *Constraints*: `ArgumentNullException` and `ArgumentException` for invalid arguments; `IOException` and
  `UnauthorizedAccessException` from the file system; `PdfFormatException` when the data has no header or no catalog
  can be found; `PdfPasswordException` for a wrong or missing password; `PdfUnsupportedFeatureException` for
  unsupported encryption.

**PdfDocument.Create**: creates an empty document.

- *Type*: Public static method `Create()`.
- *Role*: Provider, consumed by applications.
- *Contract*: Returns a version 1.7 document whose catalog (object 1) names an empty page tree root (object 2), with
  no information dictionary and no revisions; it can only be saved in full.
- *Constraints*: None.

**PdfDocument members**: the opened or created document.

- *Type*: Public instance members: `HeaderVersion`, `Version` (get and set), `Info`, `Pages`,
  `PageCount`, `Revisions`, `IsEncrypted`, `Encryption` (the `PdfEncryptionInfo` of the Security subsystem; null when
  not encrypted or created; refused after disposal), `IsRepaired`, `Resolve(PdfObject?)`,
  `Resolve<T>(PdfObject?)`, `AddPage(PdfRectangle)`,
  `InsertPage(int, PdfRectangle)`, `RemovePage(int)`, `MovePage(int, int)`,
  `ImportPages(PdfDocument, IEnumerable<int>, PdfImportOptions?)` and
  `AppendDocument(PdfDocument, PdfImportOptions?)` (the options are optional; `PdfImportOptions.InsertIndex` gives the
  position of the first imported page, and `AppendDocument` always appends and ignores it),
  `CreateFormXObject(PdfRectangle, PdfMatrix?, PdfTransparencyGroup?)`,
  `Save(Stream, PdfSaveOptions?)`, `Save(string, PdfSaveOptions?)`,
  `ToArray(PdfSaveOptions?)`, `GetXmpMetadata()`, `GetXmpMetadataDocument()`, `SetXmpMetadata(string)`,
  `SetXmpMetadata(XDocument)`, `RemoveXmpMetadata()`, `StructureBuilder`, `Issues`, `ValidatePages()`, and `Dispose()`,
  and the low-level members `Trailer`, `Catalog`, `GetObject(PdfObjectId)`, `AddObject(PdfObject)`, and
  `SetObject(PdfObjectId, PdfObject)`, which give documented access to the object graph.
  `PdfDocument` implements `IPdfObjectResolver` and `IDisposable`.
- *Role*: Provider, consumed by applications and by later PdfKit steps.
- *Contract*: Objects are loaded on first access and the same instance is returned every time; added and replaced
  objects take precedence over the file's; missing objects are `PdfNull.Instance`. The page list and information are
  built on first access and rebuilt after every page operation, which makes earlier `PdfPage` instances out of date.
  Page operations keep counts and effective attributes; imports copy shared objects once per source document, and
  bring the outline items, form fields, and structure of the imported pages as `PdfImportOptions` asks (by default
  all three, not the document information); a removed page takes its outline items, widgets, and structure content
  with it. Edits
  to loaded objects are found when saving. A full save writes the reachable objects
  renumbered; an incremental save writes the original bytes, then the changed objects; neither changes the document
  in memory. After `Dispose` every member throws `ObjectDisposedException`. `StructureBuilder` creates the builder of
  tagged structure on first access; every save then completes the structure it wrote, and refuses (with
  `InvalidOperationException`) while an element is open or a tagged form is not finished or painted.
- *Constraints*: Not thread-safe. Lazy access throws `PdfFormatException` (or `PdfUnsupportedFeatureException`) when an
  object it needs cannot be read. Saving refuses incremental saves of created and repaired documents
  (`InvalidOperationException`) and encrypted documents, full saves of encrypted documents with neither
  `RemoveEncryption` nor `Encryption`, and a save with `Encryption` of a PDF/A document
  (`PdfUnsupportedFeatureException`).

**Document-level issues**: what the document tolerated.

- *Type*: Public members `PdfDocument.Issues` and `PdfDocument.ValidatePages()` (both of type
  `IReadOnlyList<PdfIssue>`), `PdfPage.ReadContentStreams()` (a `PdfReadResult` of the streams and the issues), and the
  record `PdfOpenOptions` with `ValidatePages`; the issue kinds `PageTreeCycle`, `SkippedPageTreeNode`,
  `InvalidPageContents`, `ReplacedObject`, `ConflictingTrailers`, `FileStructureRepaired`, `EncryptionUnreadable`,
  `PageAccessFailure`, and
  `PagesNotRecoverable`, and `LimitReached` with the limit names `PageTreeDepth` (the extraction subsystem owns the type
  and its kinds).
- *Role*: Provider, consumed by applications and by the extraction and tool layers.
- *Contract*: `Pages` never throws for a damaged tree; the tolerant walk records the cycle, skipped kids, pruned
  branches, and a missing root, and `Issues` lists them with the content issues of `ValidatePages` (when it has run),
  one `FileStructureRepaired` issue for a missing or invalid header, a generation number read as 0, or a trailer root
  replaced by a catalog or a page tree top that has pages, one `EncryptionUnreadable` error issue when the trailer's
  `/Encrypt` cannot be read (the document then opens without decryption; see *PdfDocument* and *ObjectStore*), one
  `ConflictingTrailers` issue when the trailers of a repaired file disagree on `/Encrypt`, and one `ReplacedObject`
  issue per object a repaired file defines twice. A clean document has none.
- *Constraints*: `ObjectDisposedException` after disposal; the issue counts are capped (100 tree issues, 1000 content
  issues, 100 recorded replacements) and a final issue says so.

**PdfPage, PdfPoint, PdfRectangle, PdfQuadrilateral, PdfDisplayRectangle, PdfDocumentInfo, PdfDate, and PdfRevision**:
the values the document reports.

- *Type*: Public classes and structs with internal constructors (except `PdfPoint`, `PdfRectangle`, `PdfQuadrilateral`,
  `PdfDisplayRectangle`, and the static `PdfDate`).
- *Role*: Provider, consumed by applications.
- *Contract*: `PdfPage` exposes `Index`, `ObjectId`, `Dictionary`, `MediaBox`, `CropBox`, `Rotation` (the three
  settable), `Resources`, `GetContentStreams()`, `GetContentData(long? maxBytes = null)` (64 MiB limit by default),
  `GetContentOperations(long? maxBytes = null)`, `ReadContentOperations(long? maxBytes)` (the operations, as an
  `IReadOnlyList<PdfContentOperation>`, with the `PdfContentIssue` values), `SetContent(ReadOnlySpan<byte>)`,
  `SetContent(IEnumerable<PdfContentOperation>)`, `AppendContent(ReadOnlySpan<byte>)`, and
  `BeginContent(PdfContentPlacement)`, `DisplayTransform`, `DisplayWidth`, `DisplayHeight`, `ToDisplay` (a `PdfPoint`, a
  `PdfRectangle`, or a `PdfQuadrilateral`), `GetAnnotations()` (and `ReadAnnotations()`, with the `PdfIssue` values of
  the skipped entries), and `AddLinkAnnotation` (to a URI, or to a page of the document, with optional description and
  quadrilateral areas); `PdfDisplayRectangle` exposes `X`, `Y`, `Width`, `Height`, `Right`, and `Bottom`; `PdfPageSize`
  provides `Letter`, `Legal`, `A3`, `A4`, and `A5`; `PdfPoint` has `X` and `Y` and converts implicitly from and to the
  tuple `(double X, double Y)`; `PdfRectangle.FromSize` creates a rectangle from a corner and a size; `PdfQuadrilateral`
  exposes its four corners (`PdfPoint` values), `FromRectangle`, and `GetBounds`; `PdfDocumentInfo` exposes the six text
  entries, the two dates, and `Trapped` (a `PdfTrapped?`), settable, the dictionary, `FindText`, `GetCustomEntries`, and
  `SetCustomEntry`; `PdfDate.TryParse` parses and `PdfDate.Format` writes a date string; `PdfRevision` exposes `Index`,
  `CrossReferenceOffset`, `IsCrossReferenceStream`, `HybridStreamOffset`, `EndOffset`, and `Trailer`.
- *Constraints*: Page content methods throw `ObjectDisposedException` once the document is disposed; malformed
  content operators are reported as issues, never thrown. `AddLinkAnnotation` refuses a null or non-ASCII URI, a
  target of another document, and a coordinate that is not finite, before adding anything.

**PdfAnnotation, PdfAction, PdfDestination, and their companions**: the annotations of a page and their targets.

- *Type*: Public classes with internal constructors (`PdfAnnotation` and its subclasses `PdfLinkAnnotation`,
  `PdfTextMarkupAnnotation`, `PdfPopupAnnotation`, `PdfTextAnnotation`, `PdfFreeTextAnnotation`; `PdfAction` and its
  subclasses `PdfUriAction`, `PdfGoToAction`, `PdfRemoteGoToAction`, `PdfLaunchAction`, `PdfNamedAction`; the sealed
  `PdfDestination`), the enumerations `PdfAnnotationFlags` and `PdfDestinationKind`, and the issues that
  `PdfPage.ReadAnnotations` reports as `PdfIssue` values.
- *Role*: Provider, consumed by applications.
- *Contract*: Immutable snapshots taken when `GetAnnotations` runs: common, markup, and type-specific entries;
  rectangles in page and display space; QuadPoints oriented along the text; popup and reply relationships among the
  page's annotations; link actions by type and destinations resolved to page indexes, named destinations included;
  remote and launch targets as written. `Dictionary` members are the document's live objects. `GetAppearance(kind)` (and
  `ReadAppearance(kind)`, which also returns why a damaged appearance is unusable) selects the normal, rollover, or down
  appearance stream (a stream, or the state `/AS` names, the form field's value, or `Off`) and maps it into the
  rectangle as ISO 32000-2 §12.5.5 specifies: the `PdfAppearance` gives the stream, the state, the `FitMatrix` to run it
  with (`PdfContentInterpreter.RunForm`), and the `FormToPageMatrix`.
- *Constraints*: Never throw for malformed data (skipped entries are reported, other defects read as absent; an
  appearance that cannot be used is null with a reason); `ArgumentOutOfRangeException` for an undefined appearance kind;
  `ObjectDisposedException` once the document is disposed.

**PdfOptionalContent and its companions**: the optional content (layers) of a document.

- *Type*: The sealed public class `PdfOptionalContent` (created only by `PdfDocument.OptionalContent`), the classes
  `PdfOptionalContentGroup`, `PdfOptionalContentUsage`, and `PdfOptionalContentConfiguration`, the records
  `PdfOptionalContentContext`, `PdfOptionalContentOrderItem`, and `PdfOptionalContentAutoState`, and the enumerations
  `PdfOptionalContentEvent` and `PdfOptionalContentBaseState`; `PdfAnnotation` gains `OptionalContent` and
  `IsOptionalContentVisible`.
- *Role*: Provider, consumed by applications, the interpreter, and the extractors.
- *Contract*: A snapshot of `/OCProperties` read on first access (`IsPresent`, `Groups`, `DefaultConfiguration`,
  `AlternateConfigurations`, `Issues`); `PdfDocument.OptionalContent` is never null: without `/OCProperties` the
  snapshot is not present (`IsPresent` is false), has no groups and no issues, and shows everything; `FindGroup` finds a
  group by reference or dictionary instance; `IsOn` gives the
  state of a group in a context; `IsVisible` evaluates what the `/OC` entry of content holds (a group or a membership
  dictionary with a policy or a visibility expression) in a `PdfOptionalContentContext` (configuration, intent, event,
  automatic states). `PdfOptionalContentContext.Default` is viewing and `ForPrint` is printing.
- *Constraints*: Never throw for malformed data; damaged, unknown, and over-bound optional content is visible and
  reported in `Issues`; `ObjectDisposedException` once the document is disposed; snapshot-safe, not immutable (`Issues`
  may grow after the first read).

**PdfForm and its companions**: the interactive form (AcroForm) of a document.

- *Type*: The sealed public classes `PdfForm` (created only by `PdfDocument.Form`), `PdfFormField`, and
  `PdfFormWidget`, the record struct `PdfFormChoiceOption`, and the enumerations `PdfFormFieldType` and
  `PdfFormFieldFlags`.
- *Role*: Provider, consumed by applications.
- *Contract*: A snapshot of `/AcroForm` read on first access (`PdfDocument.Form` is never null: without `/AcroForm` the
  form is not present, `IsPresent` is false, and it has no fields and no issues): every field node depth first with its
  walked parent, children, and full name, its type and flags, the attributes it inherits (`/FT`, `/Ff`, `/V`, `/DV`,
  `/DA`, `/Q`, `/Opt`, `/MaxLen`), its value as text, its selected export and display values and options (choice fields,
  including multiple selection), its checked state and export value (check boxes and radio buttons, with `/Opt`
  indexes), and its widgets with page index, rectangle, display rectangle, flags, captions, on-state, and annotation;
  the form's `/NeedAppearances`, `/DA`, `/Q`, `/DR`, and `/SigFlags`; `FindField` by full name and `FindWidget` by
  object.
- *Constraints*: Never throw for malformed data; the walk is iterative and visits each node once, bounded in depth
  (64), fields (10,000), widgets per field (1,000), entries (200,000), options (10,000), and value length (1 MiB);
  defects are `FormDefect` issues and limits `LimitReached` issues in `Issues`, with `IsTruncated`;
  `ObjectDisposedException` once the document is disposed; snapshot-safe, not immutable (`Issues` may grow after the
  first read).

**PdfEmbeddedFiles and its companions**: the files embedded in a document.

- *Type*: The sealed public classes `PdfEmbeddedFiles` (created only by `PdfDocument.EmbeddedFiles`),
  `PdfEmbeddedFile`, and `PdfPortfolio`, the record `PdfPortfolioField`, and the flags enumeration
  `PdfEmbeddedFileSources`; and for writing the sealed public classes `PdfEmbeddedFileBuilder` (created only by
  `PdfDocument.EmbeddedFileBuilder`) and `PdfEmbeddedFileOptions` and the enumeration `PdfAssociatedFileRelationship`.
- *Role*: Provider, consumed by applications.
- *Contract*: A snapshot read on first access: the files of the catalog's `/Names /EmbeddedFiles` name tree, of file
  attachment annotations (with page index and annotation), and of the `/AF` arrays of the catalog and the pages, each
  listed once with the places it was found; each file's name (`/UF`, `/F`, or the tree key), description, media type,
  relationship, stated size, stored size, dates, checksum, and collection item; the data decoded only on request
  (`GetBytes(long? maxBytes = null)`, `OpenRead`) with the output of each filter limited, and `VerifyCheckSum`; the
  portfolio (`/Collection`) with its initial document, view, schema, and sort; `Find` by name.
- *Constraints*: Never throw for malformed data and never decode data while listing; the walks are iterative and
  visit each node once, bounded by the name tree limits, 10,000 files, 1,000,000 annotation entries, 1,000 entries per
  `/AF` array, and fixed name and description lengths; defects are `EmbeddedFileDefect` issues and limits
  `LimitReached` issues in `Issues`, with `IsTruncated`; the library never writes a file and the name is untrusted text;
  `ObjectDisposedException` once the document is disposed.

**PdfOutline and its companions**: the outline (bookmarks) of a document.

- *Type*: The sealed public classes `PdfOutline` (created only by `PdfDocument.Outline`, a read-only list of the
  top-level items) and `PdfOutlineItem`, and the enumeration `PdfOutlineItemStyles`; and for writing the sealed public
  classes `PdfOutlineBuilder` (created only by `PdfDocument.OutlineBuilder`) and `PdfOutlineItemBuilder`.
- *Role*: Provider, consumed by applications.
- *Contract*: A snapshot read on first access, under a lock, and cached (never null; without items when the catalog has
  no `/Outlines` dictionary) of the tree of items: each has its title (a PDF text string), level (0 for the top level),
  children, destination (its `/Dest` or that of a go-to action, resolved to a page index), action, open state, color,
  and style, and `Descendants()` walks the items depth first in pre-order. The builder writes what it holds when the
  document is saved or its outline is read: appended after an existing outline, or replacing it when asked.
- *Constraints*: Never throw for malformed data; each item is read once (a cycle or a shared item ends its list), at
  most 100,000 items, 64 levels, and 4,096 characters of title are kept; defects are `MetadataDefect` issues and limits
  `LimitReached` issues (`OutlineItems`, `OutlineDepth`) in `Issues`, with `IsTruncated`; `ObjectDisposedException` once
  the document is disposed.

**PdfPageLabels and its companions**: the page labels of a document.

- *Type*: The sealed public class `PdfPageLabels` (created only by `PdfDocument.PageLabels`), the record
  `PdfPageLabelRange`, and the enumeration `PdfPageLabelStyle`, with `PdfDocument.GetPageLabel`,
  `PdfDocument.TryGetPageIndex`, and `PdfPage.Label`.
- *Role*: Provider, consumed by applications.
- *Contract*: A snapshot read on first access of the ranges ordered by start page (`PdfDocument.PageLabels` is never
  null: without a `/PageLabels` number tree it is not present, `IsPresent` is false, and it has no ranges and no
  issues); the label of each page (decimal, Roman, or letter number from the range's first number, after its prefix; the
  decimal page number before the first range and without labels, so `GetPageLabel` and `PdfPage.Label` never return
  null); the first page that has a label (ordinal comparison).
- *Constraints*: Never throw for malformed data; the tree is read with the number tree limits, at most 100,000 ranges
  and 1,024 characters of prefix are kept, and a Roman or letter numeral longer than 1,024 characters is written in
  decimal digits; defects are `MetadataDefect` issues and limits `LimitReached` issues in `Issues`, with `IsTruncated`;
  `ObjectDisposedException` once the document is disposed.

**PdfFontInventory and its companions**: the fonts the pages of a document use.

- *Type*: The sealed public classes `PdfFontInventory` (created only by the static `PdfFontInventory.Read`, a read-only
  list of the fonts) and `PdfFontInventoryItem`, and the record `PdfFontInventoryOptions`.
- *Role*: Provider, consumed by applications.
- *Contract*: A fresh, immutable snapshot of every distinct font reachable from the pages' resources, in the order the
  walk first finds it, each with its name, kind, whether its font program is embedded (a font file stream in the
  descriptor, a composite font's descendant's descriptor, or a Type 3 font; a standard 14 font without a font file is
  not embedded), whether it is a subset or a standard 14 font, and the ascending indexes of the pages that use it;
  `AllEmbedded` is true when every listed font is embedded. The walk reads dictionaries only and never interprets
  content; a font that only a content stream names, the form's default resources, and objects no page reaches are not
  reached.
- *Constraints*: Never throw for malformed data and never decode a font program; the walk is iterative, reads each
  resource dictionary once, and is bounded by `MaxFonts` (10,000) and `MaxNodes` (1,048,576); defects are `FontDefect`
  issues and limits `LimitReached` issues (`MaxFonts`, `MaxNodes`) in `Issues`, with `IsTruncated`; a cancelled token
  throws `OperationCanceledException`; `ObjectDisposedException` once the document is disposed.

**PdfJavaScriptInventory and its companions**: the JavaScript a document carries.

- *Type*: The sealed public classes `PdfJavaScriptInventory` (created only by the static `PdfJavaScriptInventory.Read`,
  a read-only list of the scripts) and `PdfJavaScript`, the enumeration `PdfJavaScriptLocation`, and the record
  `PdfJavaScriptInventoryOptions`.
- *Role*: Provider, consumed by applications.
- *Contract*: A fresh, immutable snapshot of every JavaScript action the catalog (name tree, open action, additional
  actions), the pages (additional actions), the annotations the pages list (action and additional actions, any subtype),
  and the form fields (additional actions) carry, each followed along `/Next`, in the order the read meets them, each
  with its location, trigger, page index, field name, and source text decoded as a text string and cut at a limit. A
  field merged with a widget that a page lists is listed once, as an annotation. Only JavaScript is listed, and nothing
  is run. `Count > 0` is conclusive; the assertion "no JavaScript" is `IsEmpty && !IsTruncated`. XFA scripts, scripts
  in embedded files and rich media, and objects nothing reaches are not covered.
- *Constraints*: Never throw for malformed data; the read is iterative, follows each chain with a visited set, and is
  bounded by `MaxScripts` (1,000), `MaxSourceLength` (32,768 characters), and `MaxNodes` (1,048,576); defects are
  `JavaScriptDefect` issues (code `javascript.defect`) and limits `LimitReached` issues (`MaxScripts`,
  `MaxSourceLength`, `MaxNodes`, and the limits of the form and the name tree) in `Issues`, with `IsTruncated`; a script
  with no readable source is still listed; a cancelled token throws `OperationCanceledException`;
  `ObjectDisposedException` once the document is disposed.

**PdfLinearization**: the linearization (fast web view) of a document's file.

- *Type*: The sealed public record `PdfLinearization` (created only by `PdfDocument.Linearization`).
- *Role*: Provider, consumed by applications.
- *Contract*: `PdfDocument.Linearization` is null unless the first indirect object of the file is a dictionary with a
  numeric `/Linearized` entry and integer `/L`, `/O`, and `/N` entries; then it gives the version, file length, first
  page object number, first page index (`/P`, default 0), page count, and whether the hint stream is recorded, and
  `HasMatchingFileLength`, `HasLaterRevisions`, and `IsValid`. `IsValid` is true when the document was not repaired,
  the recorded length equals the length of the whole file, the file has exactly two cross-reference sections, and the
  first-page section starts before the main section; it does not verify the hint tables or the offsets `/E` and `/T`.
  A PdfKit incremental save of a linearized file is a later revision with a changed length (not valid); a full save is
  not linearized. The value describes the file as it was opened.
- *Constraints*: Never throws for malformed data (a first object that cannot be read is not linearized) and reports no
  issues; constant work (one object); cached after the first access; `ObjectDisposedException` once the document is
  disposed.

**PdfViewerPreferences and its companions**: the viewer settings of a document.

- *Type*: The sealed public class `PdfViewerPreferences` (created once per document by
  `PdfDocument.ViewerPreferences`), the enumerations `PdfPageLayout`, `PdfPageMode`, `PdfNonFullScreenPageMode`,
  `PdfReadingDirection`, `PdfPageBox`, `PdfPrintScaling`, and `PdfDuplexMode`, and the record `PdfPageRange`.
- *Role*: Provider and editor, consumed by applications and by `PdfUaChecker`.
- *Contract*: `PdfDocument.ViewerPreferences` is never null and is a *live view*: every property reads the catalog's
  `/ViewerPreferences` dictionary when called and every setter writes it (a direct dictionary is created when there is
  none; an existing direct or indirect dictionary is edited in place, so full and incremental saves both write the
  change; null removes the entry and an emptied dictionary and never creates one). Every viewer preference is nullable:
  null means the file does not say (missing, the wrong type, or an unknown value), and an unusable entry is also one
  `MetadataDefect` warning in `Issues` that names it, so `DisplayDocTitle == true` is the title-display check.
  `PdfDocument.PageLayout` and `PageMode` are not nullable and read `SinglePage` and `UseNone` for a missing or unusable
  entry; setting writes the explicit name. `GetPrintPageRanges` and `SetPrintPageRanges` convert between the file's
  one-based pairs and zero-based inclusive `PdfPageRange` values (at most 10,000 pairs). The structure builder writes
  the title display preference when it completes, and it is seen through this view; an explicit `false` set earlier is
  replaced by `true` unless `PdfStructureBuilder.DisplayDocumentTitle` is false.
- *Constraints*: Reading never throws for damaged data; setters refuse an enumeration value that is not a member and a
  number of copies below 1 (`ArgumentOutOfRangeException`) and unwritable page ranges (`ArgumentException`); every
  member throws `ObjectDisposedException` once the document is disposed; not thread-safe; the caller owns the document's
  version for an entry that a later PDF version introduced.

**PdfXmpProperties**: custom XMP properties of a document.

- *Type*: The members `FindXmpProperty`, `GetXmpProperties`, and `SetXmpProperty` of the sealed public class
  `PdfDocument` (the part `PdfDocument.XmpProperties.cs`) and the internal static `XmpPropertyEditor`.
- *Role*: Provider, consumed by applications.
- *Contract*: A property of a namespace is read as the exact text stored (attribute, simple element, or the default or
  first item of an `rdf:Alt`, `rdf:Seq`, or `rdf:Bag`); `SetXmpProperty` writes it as one simple text element and
  declares it (value type `Text`, category `external`, a description) in the extension schema description of its
  namespace, whether or not the document is PDF/A, and a null value removes both; equal writes change nothing.
- *Constraints*: Reading never throws for the content of a document (missing, unreadable, or hostile metadata gives null
  or empty; at most 1,000 descriptions are read); writing to a packet that cannot be read throws `PdfFormatException`
  and changes nothing; reserved namespaces and prefixes, names that are not XML names, and values XML cannot hold
  exactly (including a carriage return) are refused; a namespace name is an identifier that is never fetched or used
  for a security decision. Properties are written before signing: a later write is a later revision that the signature
  does not cover.

**PdfXmpInfo and its companions**: the typed XMP metadata of a document.

- *Type*: The sealed public class `PdfXmpInfo` (created only by `PdfDocument.GetXmpInfo`) and the record
  `PdfAIdentification`, with `PdfDocument.Language`.
- *Role*: Provider, consumed by applications.
- *Contract*: The Dublin Core title, description, rights, creators, subjects, languages, and date, the XMP Basic creator
  tool and dates, the PDF producer and keywords, and the PDF/A and PDF/UA identification, from attributes or child
  elements of any `rdf:Description`; null (or an empty list) for what the metadata does not have; the catalog's `/Lang`
  as text or null; null from `GetXmpInfo` only when the catalog has no metadata stream.
- *Constraints*: Never throw for unreadable, malformed, or hostile metadata (an information that is not well-formed
  and carries the reason in `Issues`); document type definitions are refused and no resolver is used; at most 1,000
  descriptions, 1,000 items per property, and 65,536 characters per value are read; defects are `MetadataDefect` issues
  and the description limit a `LimitReached` issue.

**PdfAOutput and PdfAChecker**: PDF/A-3 output and the checker of PDF/A levels.

- *Type*: `PdfDocument.EnablePdfA(PdfAConformance)` and `PdfDocument.PdfA`, the enumeration `PdfAConformance` (`A3a`,
  `A3b`, `A3u`, and the levels `A1a`, `A1b`, `A2a`, `A2b`, `A2u`, `A4`, `A4e`, `A4f` that are checked, not written), the
  static class `PdfIccProfiles` (`SRgb`, `SRgbName`), the static class `PdfAChecker` with
  `Check(PdfDocument, PdfAConformance?)`, the record `PdfAIssue`, the enumeration `PdfAIssueKind`, and
  `PdfAIdentification.TryGetConformance`.
- *Role*: Provider, consumed by applications that produce or receive archival documents.
- *Contract*: `EnablePdfA` writes the identification (`pdfaid:part` 3 and `pdfaid:conformance`), the extension schema
  description of the PDF/UA identification when used, the XMP properties of the information dictionary, a `GTS_PDFA1`
  output intent with the generated sRGB profile, and the associated file entries of the embedded files, at once and
  before every save; `PdfAChecker.Check` returns the common problems found against the level the document claims or the
  level that is named (empty when none was found, which does not mean conformance), and reports a claim of a part that
  this version does not check as `UnsupportedConformance`, so that an empty result is never a document that was not
  checked.
- *Constraints*: `EnablePdfA` refuses every level that is not a PDF/A-3 level; an undefined level is refused by both; an
  encrypted document cannot be saved without removing or replacing the encryption, and PDF/A output cannot be
  encrypted; the checker never throws for damaged metadata, objects, or attachments; additive except for the
  `Check` signature.

**System.Xml and System.Xml.Linq** (consumed, part of .NET): `XmlReader` with prohibited DTD processing and no
resolver, `XmlWriter`, and `XDocument` for the XMP metadata.

**Parsing, Filters, and Security subsystems** (consumed): `CrossReferenceReader.Read`, `FindHeaderOffset`,
`CrossReferenceRepair.Scan` and `AddObjectStreams`, `Lexer`, `ObjectParser.ParseIndirectObject`, `ObjectStreamReader`,
`StandardSecurityHandler.FromTrailer` and `DecryptObject`, through `PdfStream`, the filter pipeline, and
`FilterPipeline.TryRemoveCryptFilters` for the streams `ObjectImporter` copies. **Writing subsystem** (consumed):
`DocumentWriter.Write` with `FullSaveInput`, `IncrementalWriter.Write` with `IncrementalSaveInput`, `PdfSaveOptions`,
and `PdfSaveResult`. **Content subsystem** (consumed): `PdfContentBuilder` with the `IContentTarget` contract,
`ResourceRegistry`, `DocumentResourceCache`, `PdfFormXObject`, `PdfMatrix`, `PdfTransparencyGroup`,
`PdfContentParser.Parse`, and `PdfContentOperation.Serialize`.
**StructureWriting subsystem** (consumed): `PdfStructureBuilder`, created by `PdfDocument.StructureBuilder` and
completed by every save (`Complete`), and `PdfStructureElementBuilder.AddAnnotation`, which takes the reference
`PdfPage.AddLinkAnnotation` returns, and the internal `OpenForEditing`, `GetMap`, `AddElementObject`, and `NotePage` of
the builder and `AddPageEntry`, `RemoveKey`, and `RemoveOwner` of its `StructureBookkeeper`, with which
`PageFeatureEditor` imports and removes the structure of pages. The subsystem in turn consumes the document's objects,
pages, and `TreeWriter` (internal), which writes the number tree and name tree of the structure.
**Objects subsystem** (consumed): the object model, `IPdfObjectResolver`, the containers'
modification flags, `PdfString.FromText`, and `PdfStream.Create`.

### Design

Opening a document follows the sequence below; the `ObjectStore` does most of the work.

1. `PdfDocument` checks the `%PDF-` header in the first 1024 bytes and reads the header version. A missing header or a
   header without a valid version is tolerated (version assumed to be 1.4, reported as a `FileStructureRepaired` issue);
   data with no header is accepted only when its objects lead to a catalog with a page tree, and is otherwise rejected
   as not a PDF file.
2. `ObjectStore` reads the cross-reference data with `CrossReferenceReader`. When that fails, the table is rebuilt by
   `CrossReferenceRepair.Scan`.
3. `StandardSecurityHandler.FromTrailer` authenticates the password when the trailer names an encryption dictionary.
   Objects loaded meanwhile are read without decryption, so the cache is then cleared except for the encryption
   dictionary, which is stored in the clear. A rebuilt table then learns the compressed objects by opening the object
   streams it found (decrypted), and the cache is cleared again.
4. The trailer's `/Root` must lead to a dictionary. If it does not, or loading it fails, a table read from the
   cross-reference data is abandoned and steps 3 and 4 are repeated with a rebuilt table; if that fails too, the file
   is reported as malformed. A root that leads to a dictionary whose `/Pages` does not lead to a dictionary is also
   given a chance: the file is scanned, and the rebuilt table's catalog is used when its root has a page tree (see
   *ObjectStore*), otherwise the table read from the file stays, so that a document whose catalog has no pages behaves
   as before.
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
inheritable attributes down; the document uses the tolerant walk, which never throws for a damaged tree and records
what it skipped, so that `Issues` can report it (see *PageTree*). Pages are created with the document as their
resolver, so their content is loaded
through the cache and refused after disposal. The information is read on first access from the trailer's `/Info`;
when there is none, an empty dictionary is attached to the document (as a new object named by the trailer) only when
it is first changed, through a property or directly in `Info.Dictionary`, so reading never changes the document. A
dictionary held directly in the trailer is attached
the same way, with its entries, so that an incremental save, which writes objects and not trailer edits alone,
carries the change; a full save writes a direct `/Info` as an object even when it is not edited.

Editing and saving work as follows:

1. **Loading is not editing.** The `ObjectStore` calls `ChangeTracker.MarkUnmodified` on every object just before it
   caches it, after decryption (which rewrites strings in place), clearing the modification flag of each array and
   dictionary in the object's direct value, stream dictionaries included.
2. **Edits set flags.** Every mutator of `PdfArray` and `PdfDictionary` sets the container's flag, so edits nested at
   any depth of a loaded object are recorded without parent pointers. Stream data is immutable; a stream is changed by
   replacing it.
3. **Added and replaced objects** go into the `ChangeTracker` overlay. `GetObject` consults the overlay first, so a
   replacement hides the file's object of the same number. New numbers start past the larger of the trailer's
   `/Size` and the highest table number, so no revision's number is ever reused.
4. **Full save.** `PdfDocument` passes itself as the resolver, with its trailer and version, to `DocumentWriter`,
   which writes the objects reachable from `/Root` and `/Info`, renumbered densely; unreachable objects are dropped.
5. **Incremental save.** After the refusals (created, repaired, encrypted), `PdfDocument` asks the tracker for the
   changes: every overlay object, plus every loaded object (`ObjectStore.LoadedObjects`) whose direct value has a
   flagged container. It passes them with the original bytes, the newest section's physical offset and kind, the
   table's offset base, the trailer, the previous size, and itself as the resolver to `IncrementalWriter`, which
   writes a section of the same kind (classic for a hybrid file). Without changes the output is the original file.
6. **Version.** Raising the version of an opened document writes the catalog's `/Version`, which marks the catalog
   as changed, so an incremental save carries the new version.

The document in memory is not rebased after a save: its revisions and loaded objects keep describing the opened
file, and its flags stay set, so a second incremental save writes an update of the same original again.

Pages are edited as follows:

1. **Ancestry.** `PageTree` records for each page the `/Pages` nodes from the root to its parent, so an edit can reach
   the parent and the ancestors the page inherits from. `PdfDocument` gives each page of its list the tracker, so
   `SetContent` and `AppendContent` add their new stream objects to the document.
2. **Structure.** `PageEditor` inserts into the parent of the neighboring page (or the root of an empty tree), removes
   a page and prunes nodes left without kids (never the root), and moves a page by removing and inserting it. The
   receiving parent must be an indirect object, because pages refer to it with `/Parent`; positions and parents are
   checked before anything changes.
3. **Appearance.** A page that changes parent first receives its inherited `/Resources`, `/MediaBox`, `/CropBox`, and
   `/Rotate` as entries of its own (references stay references), and pages placed under a new parent get explicit
   defaults where they have no value, so no page changes size, rotation, or resources.
4. **Counts.** After each edit the tree is walked again and `/Count` is written only where it changed, so incremental
   saves carry only the nodes that really changed; the new page list replaces the old one.
5. **Import.** `ObjectImporter` copies the chosen pages of another document with every object they reach, numbering
   each copy before copying it (which ends cycles) and keeping the mapping per source document in the target, so
   shared fonts and images are copied once across imports. References to source pages that are not imported, and to
   the source's page tree, become null; `/Parent`, structure parents, and beads are not copied; link annotations to
   pages that were not imported are removed; inherited attributes are made the page's own. Copied streams keep their
   (already decrypted) data but lose their `/Crypt` filters and the decode parameters that belong to them, including
   filters given as indirect references (whose objects are then not copied), so pages imported from an encrypted
   document name no crypt filter the target does not define. A signature field that holds a signature is copied
   empty. The copies are then inserted with `PageEditor`.
6. **Page features.** After the pages are inserted, `PageFeatureEditor` brings what belongs to them beyond their own
   objects, as `PdfImportOptions` asks (outlines, form fields, and structure by default; the document information
   only on request). The outline items of the source that lead to imported pages are appended to the target's outline
   with explicit destinations to the page copies (an item that leads to a page that was not imported is dropped unless
   it has kept descendants); the form fields whose widgets are on imported pages join the target's form, renamed
   when the name is taken; the structure elements that refer to the imported pages' content become new elements of the
   target's structure tree, whose parent tree keys come from the `StructureBookkeeper` of the target's
   `PdfStructureBuilder`. A removed page takes the same features with it: its outline items, widgets, and structure
   content leave the document, and the elements, fields, and items they leave empty are pruned.
7. **Content building.** `PdfDocument` creates one `DocumentResourceCache` on first use, with its `AddObject` as the
   callback, and gives it to every page of each page list (with the tracker) and to every form it creates, so a font,
   image, or graphics state is one object per document across pages, page list rebuilds, and forms.
   `PdfPage.BeginContent` returns a `PdfContentBuilder` over a `PageContentTarget`. Before the first resource is
   registered, the target calls `PdfPage.EnsureOwnResources`: the page's own `/Resources` (direct or indirect) is used
   in place, while inherited (or absent) resources are copied, with their category dictionaries, into a new direct
   dictionary of the page, so other pages that inherit them are not changed. On `Finish` the target replaces the content
   (`SetContent`) or appends it; appending to a page with content first prepends a `q` stream (`PrependContent`) and
   then appends `Q` followed by the new content, so the new content starts from the default graphics state. The new
   content is itself wrapped in `q` and `Q`, so a later append in the same session adds only its own wrapped part and
   the nesting stays at one level (see *PdfPage*). `CreateFormXObject` returns a `PdfFormXObject` bound to the cache.
8. **Content operations.** `PdfPage.GetContentOperations` parses the page's joined content (all `/Contents` parts
   decoded and joined, as `GetContentData` returns them) with `PdfContentParser`, so the index of an operation is its
   position in the page's content as a whole. `PdfPage.SetContent(operations)` serializes an edited list with
   `PdfContentOperation.Serialize` and stores it like raw content, in one new stream that replaces every part.
9. **Font completion.** Embedded fonts reserve their objects when first used but write their font programs, widths,
   and ToUnicode maps only when the glyphs shown are known. `PdfDocument` therefore calls
   `DocumentResourceCache.CompleteFonts` with `ChangeTracker.Set` before every full save, before every incremental save
   that passes its checks (before the changes are collected), and on the source document before pages are imported
   from it. The completed streams replace the reserved objects under the same identities, so repeated saves keep the
   object numbers and an incremental update writes the completed objects with the other changes.

Metadata and annotations work as follows:

1. **XMP metadata.** `PdfDocument` reads the catalog's `/Metadata` stream through all its filters and decodes it as
   UTF-8 or the UTF-16 or UTF-32 encoding its byte order mark names; parsing uses an `XmlReader` that prohibits DTDs and
   resolves nothing. Setting metadata checks the XML, adds a new unfiltered `/Type /Metadata /Subtype /XML` stream
   (UTF-8, no byte order mark) with `AddObject`, and points the catalog at it; the writer never compresses metadata
   streams, the catalog edit is found by incremental saves, and full saves drop the superseded stream. Removing deletes
   the catalog entry.
2. **Annotations.** `PdfDocument` gives each page of its page list the document itself. `PdfPage.GetAnnotations` lets
   `PdfAnnotation` read `/Annots`: each entry must be a dictionary with a valid `/Rect` whose display image (through the
   page's `DisplayTransform`) is finite, or it is skipped with an `AnnotationDefect` issue; the subtype selects the
   class; every other entry is resolved tolerantly (`NameTreeReader.TryResolve`) and reads as absent when damaged.
   Popup, parent, and reply references are then linked among the page's annotations by object identifier. The appearance
   of an annotation (`PdfAnnotation.GetAppearance`) is selected and mapped on demand, not when the page is read: the
   `/AP` entry for the kind, the state, and the geometry of the standard's algorithm are described in the design of
   `PdfAnnotation`; a widget without `/AS` finds its field through `PdfForm`.
3. **Links.** `PdfLinkAnnotation` reads `/A` with `PdfAction` and `/Dest` with `PdfDestination`. A destination page is
   found with `PdfDocument.FindPageIndex` (a map from page dictionary identity to index, rebuilt with the page list); a
   named destination with `PdfDocument.FindNamedDestination`, which looks in the catalog's `/Dests` dictionary and the
   `/Names /Dests` name tree (`NameTreeReader`), in the order the name's form suggests and then the other.
4. **Link annotations.** `PdfPage.AddLinkAnnotation` adds a link (a URI action or a go-to action naming a page of the
   same document) as a new indirect object through the tracker and appends its reference to the page's `/Annots`
   array, in place when the array is indirect, so that an incremental save carries the annotation and the array; the
   returned reference is what a structure element's `AddAnnotation` takes.
5. **Optional content.** `PdfDocument.OptionalContent` reads the catalog's `/OCProperties` once, on first access, into a
   `PdfOptionalContent` snapshot (never null: a snapshot that is not present, with `IsPresent` false and everything
   visible, when the catalog has no such dictionary). The interpreter and the extractors take
   it from the document their run's resolver is; an annotation takes it from its owning document. The rules and the
   bounds are in the design of `PdfOptionalContent`.
6. **Interactive form.** `PdfDocument.Form` reads the catalog's `/AcroForm` once, on first access, into a `PdfForm`
   snapshot (never null: a form that is not present, with `IsPresent` false and no fields, when the catalog has no such
   dictionary): an iterative walk of the field tree that enters each
   dictionary once, passes the inheritable attributes down, decodes the values by field type, and gives each terminal
   field its widgets; the page of a widget is resolved on first use. The signing library keeps its own reader of
   signature fields. The rules and the bounds are in the design of `PdfForm`.
7. **Embedded files.** `PdfDocument.EmbeddedFiles` reads the descriptive entries of the embedded files once, on first
   access, into a `PdfEmbeddedFiles` snapshot (never null): the catalog's `/Collection`, the `/Names /EmbeddedFiles`
   name tree (every pair, through `NameTreeReader.ReadAll`), one pass over the pages' `/Annots` arrays that lists the
   file attachment annotations (the page's annotation objects are listed only for pages that have one) and collects the
   pages' `/AF` arrays, then the `/AF` arrays. A file reached twice is listed once, keyed by its embedded file stream.
   No stream is decoded during the read; `PdfEmbeddedFile.GetBytes` decodes through the stream's filters with the
   decoded-size limit. The rules and the bounds are in the design of `PdfEmbeddedFiles`. Files are embedded through
   `PdfDocument.EmbeddedFileBuilder`: each `Add` writes the compressed embedded file stream and the file specification
   (and, for an associated file, the `/AF` entry) at once, and the file is listed in the `/Names /EmbeddedFiles` name
   tree, merged with the attachments the document has, when the document is saved or its `EmbeddedFiles` is read.
8. **Page labels, language, and typed metadata.** `PdfDocument.PageLabels` reads the catalog's `/PageLabels` number tree
   once, on first access, through `NumberTreeReader.ReadAll` into a `PdfPageLabels` snapshot (never null: not present,
   with `IsPresent` false and no ranges, without a tree);
   `GetPageLabel` and `PdfPage.Label` compute a label from the ranges, and `TryGetPageIndex` looks it up in a dictionary
   built lazily over the page count. `PdfDocument.Language` reads the catalog's `/Lang` on each call and writes it when
   set (null removes it). `PdfDocument.GetXmpInfo` decodes and parses the metadata stream with the same safe XML parser
   as the XMP text and document members and gives the result to `PdfXmpInfo.Read`, which never throws for the metadata.
   The rules and the bounds are in the designs of `PdfPageLabels` and `PdfXmpInfo`. The custom XMP properties
   (`FindXmpProperty`, `GetXmpProperties`, and `SetXmpProperty`) read and write the same packet through
   `GetXmpMetadataDocument` and `SetXmpMetadata(XDocument)`, as the `PdfXmpProperties` unit designs. PDF/A-3 output
   (`PdfDocument.EnablePdfA`) is written by the `PdfAOutput` unit: it stores the level, and `CompleteCatalogWriters`
   completes it (the information defaults, the synchronized XMP metadata, the output intent, and the associated files)
   before every save, so that information set after enabling is synchronized; `PdfAChecker` reads the saved document
   back and reports common problems.
9. **Outline.** `PdfDocument.Outline` reads the catalog's `/Outlines` tree once, on first access and under a lock, into
   a `PdfOutline` snapshot (never null): the reader follows `/First` and `/Next`, tracks the dictionaries it has met by
   identity so that a cycle or a shared item ends its list, reads each item's children before its values so that items
   are numbered in document order, and resolves each destination with `PdfDestination.Read` (or that of a go-to action
   read with `PdfAction.Read`). The rules and the bounds are in the design of `PdfOutline`. Outlines are written through
   `PdfDocument.OutlineBuilder`: the builder collects the items, and every save (and every read of `Outline`) writes
   them with their links and counts into the catalog, after the existing outline or in place of it. Named destinations
   are registered through `PdfDocument.NamedDestinationBuilder`, which writes them into the catalog's `/Names /Dests`
   name tree, merged with the names the document has, when the document is saved or a named destination is looked up
   (`FindNamedDestination` completes the builder first); `PdfPage.AddLinkAnnotation` with `PdfDestinationTarget.Named`
   adds links that lead to a name.
10. **Tagged structure.** `PdfDocument.StructureBuilder` creates the `PdfStructureBuilder` on first access, with
   `AddObject` and the tracker's `Set` as its callbacks, and hands it to the resource cache, so that content builders
   and forms tag their content. Every save calls `CompleteStructure` after the fonts are completed (and, for an
   incremental save, after the refusals and before the changes are collected). The completion writes the parent tree
   and the ID tree as number and name trees through `TreeWriter`, the structure tree root, and the page and catalog
   entries; its objects are numbered once and set again by later saves, so repeated saves write the same objects. An
   open element or an unfinished tagged form makes the save fail before anything is written.

Robustness limits: the page tree is walked to a depth of 64 below the root and each node is visited once; reference
chains, `/Prev` chains, and `/Extends` chains are followed with visited sets; object loads nest at most 32 deep, every
recursive walk refuses to go deeper when the stack space left on the calling thread runs low, and loads that failed
because of damage are remembered; the joined content of a page is limited to 64 MiB by default (or the limit the caller
gives) and the cached object streams to 512 MiB
(the object stream cache evicting the least recently used stream), the object stream decodes of a document to 4 GiB in
total, and the parsed objects of a document to 16 Mi units of about 50 bytes; name trees are searched at most 32 levels
deep and 1,048,576 tree entries (the root, each kid entry, and each pair) per lookup, each node once per pass; number
trees are read at most 32 levels deep and 1,048,576 tree entries (the root, each kid entry, and each pair) per read,
each node once, every kid entry charged before it is resolved; number and name trees are written as balanced trees of
at most 32 pairs or kids per node; nesting and decoded sizes are limited by the Parsing and
Filters subsystems. Damage is tolerated where the intent is clear: junk before the header, broken or missing
cross-reference data, wrong offsets, wrong stream lengths, invalid page attributes, invalid kids, cycles in the page
tree, a missing media box (US Letter), and invalid information entries (null).

The following diagram shows how a save is dispatched:

```mermaid
flowchart TD
    S[Save options] --> M{Mode}
    M -- Full --> F[FullSaveInput: document as resolver, trailer, version]
    F --> DW[DocumentWriter]
    M -- Incremental --> R{Created, repaired, or encrypted?}
    R -- yes --> X[Refused]
    R -- no --> C[ChangeTracker.CollectChanges over loaded objects]
    C --> I[IncrementalSaveInput: original bytes, newest section, offset base, trailer, changes, document as resolver]
    I --> IW[IncrementalWriter]
```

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
    H --> K[Mark unmodified, cache, and return]
    J --> K
```
