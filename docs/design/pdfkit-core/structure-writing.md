## StructureWriting

![StructureWriting Structure](StructureWritingView.svg)

### Overview

The `StructureWriting` subsystem writes the logical structure of tagged PDF documents (ISO 32000-2 §14.7 and §14.8):
the structure tree root and its elements (headings, paragraphs, lists, tables, figures, links), the marked-content
identifiers and parent tree that tie page and form content to its elements, the annotations that belong to elements,
the identifiers of the ID tree, and the catalog entries that mark a document as tagged. It also writes the PDF/UA
identification and checks a document for common accessibility problems. Its consumers, the future MarkPrint compiler
above all, use it to produce documents that a reader such as DocDown reads back by their declared structure.

The subsystem lives in the `StructureWriting/` source folder. Its public types are in the root namespace
`DemaConsulting.PdfKit`; its internal helpers are in `DemaConsulting.PdfKit.StructureWriting`. It contains these units:

- **PdfStructureBuilder** — the public entry point (`PdfDocument.StructureBuilder`): the structure tree root, the
  elements it begins, the role map and class map, the marked-content allocation for tagged content, the identifiers and
  ID tree, the settings, the handling of untagged content, the PDF/UA identification, and the completion at every save;
  with the standard structure types (`PdfStandardStructureType`) and the enumerations `PdfStructurePlacement`,
  `PdfStructureTableScope`, `PdfStructureListNumbering`, and `PdfUntaggedContentHandling`.
- **PdfStructureElementBuilder** — the element being written (`PdfStructureElementBuilder`): its type, properties,
  attributes, classes, kids, and annotations, and its lifecycle from `BeginChild` to `End`.
- **StructureBookkeeper** — the internal bookkeeping of parent tree keys and marked-content identifiers per page, form,
  and annotation, and the writing of the parent tree.
- **PdfUaChecker** — the checker for common PDF/UA problems (`PdfUaChecker`, `PdfUaIssue`, `PdfUaIssueKind`) and the
  internal XMP helper (`PdfUaMetadata`) that writes and reads the identification and the title.

**Boundary.** PdfKit lays nothing out and infers no structure: the caller, the future MarkPrint compiler, says what each
piece of content belongs to, where a table continues on the next page, and which running headers, footers, and repeated
header rows are artifacts. PdfKit guarantees valid Tagged PDF bookkeeping, so that a reader (DocDown,
`PdfLogicalStructure`, the Layout system) reads the structure back exactly: headers and footers excluded as artifacts, a
table across pages as one `Table`, a repeated header row as an artifact. PDF 2.0 namespaces are out of scope; the
document's version is raised to 1.4 when it is lower, because tagged PDF needs 1.4. The subsystem also supports the
Document subsystem's import and removal of pages: it opens the tree for appending whole elements, hands out parent tree
keys for imported pages and annotations, and forgets removed pages and annotations.

### Interfaces

**PdfStructureBuilder**: begins elements and completes the structure.

- *Type*: Public sealed class.
- *Role*: Provider, consumed by applications and by the document's save.
- *Contract*: Obtained from `PdfDocument.StructureBuilder`. Properties: `UntaggedContent`
  (`PdfUntaggedContentHandling`: `Allow`, `Report`, `Throw`), `UntaggedContentIssues` (`PdfUaIssue` list),
  `DisplayDocumentTitle` (true), `TabOrderFollowsStructure` (true), `IsStarted`, and `OpenElementCount`. Methods:
  `BeginElement(PdfStandardStructureType, PdfStructureElementBuilder?)`,
  `BeginElement(string customType, PdfStandardStructureType mapsTo, PdfStructureElementBuilder?)`,
  `DefineClass(string, PdfName owner, IEnumerable<KeyValuePair<PdfName, PdfObject>>)`, and `EnablePdfUa(string title)`.
  Internally, the document calls `Complete()`, and the content builders and elements call `AllocateMarkedContent`,
  `NoteFormPainted`, `NoteUntaggedDrawing`, `RegisterId`, `RequireClass`, `AddAnnotation`, and `ElementEnded`; the
  page feature import of the *Document* subsystem calls `OpenForEditing`, `GetMap`, `AddElementObject`, and `NotePage`
  (the `PdfStructureBuilder.Import.cs` part of the class).
- *Constraints*: `ArgumentNullException`, `ArgumentException`, and `ArgumentOutOfRangeException` for invalid arguments;
  `InvalidOperationException` for an ended parent, a conflicting role, a save with open elements, a tagged form that is
  not finished or not painted exactly once on a page, and what cannot be appended to (see Design);
  `PdfFormatException` when existing XMP metadata cannot be read; `ObjectDisposedException` when the document is
  disposed. Not thread-safe, like the document.

**PdfStandardStructureType** and the enumerations: the vocabulary of the builder.

- *Type*: Public enumerations.
- *Role*: Data, supplied by applications.
- *Contract*: `PdfStandardStructureType` has the 50 standard types of PDF 1.7 (`Document`, `Part`, `Art`, `Sect`,
  `Div`, `BlockQuote`, `Caption`, `TOC`, `TOCI`, `Index`, `NonStruct`, `Private`, `P`, `H`, `H1` to `H6`, `L`, `LI`,
  `Lbl`, `LBody`, `Table`, `TR`, `TH`, `TD`, `THead`, `TBody`, `TFoot`, `Span`, `Quote`, `Note`, `Reference`,
  `BibEntry`, `Code`, `Link`, `Annot`, `Ruby`, `RB`, `RT`, `RP`, `Warichu`, `WT`, `WP`, `Figure`, `Formula`, `Form`),
  each named like its type. `PdfStructurePlacement` has `Block`, `Inline`, `Before`, `Start`, and `End`;
  `PdfStructureTableScope` has `Row`, `Column`, and `Both`; `PdfStructureListNumbering` has `None`, `Unordered`,
  `Ordered`, `Disc`, `Circle`, `Square`, `Decimal`, `UpperRoman`, `LowerRoman`, `UpperAlpha`, and `LowerAlpha`.
- *Constraints*: An undefined value is refused with `ArgumentOutOfRangeException` where it is used.

**PdfStructureElementBuilder**: one element being written.

- *Type*: Public sealed class, `IDisposable`.
- *Role*: Provider, consumed by applications and by `PdfContentBuilder.Tag`.
- *Contract*: Properties: `Parent`, `Type` (`PdfName` as written), `StandardType`, `IsOpen`, `ObjectId`, `Title`,
  `Language`, `AlternateDescription`, `ActualText`, `Expansion`, and `Id`. Methods: `BeginChild` (a standard type, or a
  custom type with the standard type it maps to), `End()`, `Dispose()` (ends the element), `AddClass(string)`,
  `SetAttribute(PdfName owner, PdfName key, PdfObject)`, `SetCellSpan(int rowSpan, int colSpan)`,
  `SetTableHeaders(IEnumerable<string>)`, and `AddAnnotation` of a page with a `PdfReference` or a `PdfAnnotation`. The
  single-valued typed attributes are properties (`null` removes the attribute): `BoundingBox`, `Placement`,
  `TableScope`, `TableSummary`, and `ListNumbering`.
- *Constraints*: `ArgumentNullException`, `ArgumentException` (the owner key `/O` as an attribute, a duplicate
  identifier or class), `ArgumentOutOfRangeException` (undefined values, spans below 1), and
  `InvalidOperationException` (ending with open children, an ended element getting kids or annotations, an undefined
  class, an identifier while a foreign ID tree exists). Not thread-safe.

**PdfUaChecker**, **PdfUaIssue**, **PdfUaIssueKind**: the PDF/UA helpers.

- *Type*: Public static class, public sealed record, and public enumeration.
- *Role*: Provider, consumed by applications; the issue record is also produced by the builder.
- *Contract*: `PdfUaChecker.Check(PdfDocument)` returns the problems found, document-level first, then in page order.
  `PdfUaIssue` has `Kind`, `Message`, and `PageIndex` (null for the document). `PdfUaIssueKind` has `NotTagged`,
  `UntaggedContent`, `MissingAlternateDescription`, `MissingLanguage`, `MissingTitle`, `DisplayTitleNotSet`,
  `MissingPdfUaIdentification`, `TableStructure`, `UnreferencedAnnotation`, `TabOrderNotStructure`,
  `UnreliableStructure`, `ListStructure`, `HeadingStructure`, `FontNotEmbedded`, `NotdefGlyph`, and
  `MissingAnnotationDescription`.
- *Constraints*: `ArgumentNullException` for a null document, `ObjectDisposedException` when it is disposed,
  `PdfFormatException` only when the catalog or the page tree cannot be loaded. A checker, not a validator: an empty
  result does not mean that the document conforms. Never changes the document.

**StructureBookkeeper** (internal): keys, identifiers, and the parent tree.

- *Type*: Internal sealed class with the record `ContentOwnerEntry`.
- *Role*: Provider, consumed by `PdfStructureBuilder`.
- *Contract*: `GetOrAdd(ownerKey, owner)`, `Find(ownerKey)`, `AddAnnotation(PdfReference)`,
  `AddPageEntry(elements)` (a new key for an imported page's elements), `RemoveKey(key)`, `RemoveOwner(ownerKey)`,
  `WriteParentTree(add, set)`, `NextKey`, and `Owners`.
- *Constraints*: No validation of its own; the builder checks. Not thread-safe.

**Consumed interfaces**:

- `PdfContentBuilder.Tag(PdfStructureElementBuilder)` and `PdfContentBuilder.Artifact(type, subtype, boundingBox,
  attached)` with `PdfMarkedContentScope`, `PdfArtifactType`, `PdfArtifactSubtype`, and `PdfArtifactEdges`, and the
  untagged content guard of the drawing methods (*Content* subsystem): the way content is tagged and the callers of the
  builder's internal members.
- `PdfPage.AddLinkAnnotation` (an address, or a page target) and `PdfPage.Dictionary`, `ObjectId`, and `Index`;
  `PdfDocument` (`Catalog`, `Resolve`, `AddObject`, `GetObject`, `Info`, `SetXmpMetadata`, `GetXmpMetadataDocument`,
  `CreateFormXObject`, the save methods that call the completion); `PdfAnnotation`; `NumberTreeReader` and
  `TreeWriter` (the balanced number tree and name tree writer); `ObjectStore` and `ChangeTracker` (the objects the
  builder adds and replaces, and the changes an incremental save writes) from the *Document* subsystem.
- `PdfFormXObject` (its reference and stream) from the *Content* subsystem.
- `PdfStructureTree` and `PdfStructureContent` (*Structure* subsystem), which the checker uses to read a document the
  way any consumer would.
- The object model (*Objects* subsystem).

### Design

**Collaboration.** The caller begins elements and tags content; the builder gives every piece of content a number and
the bookkeeper remembers what the numbers mean until the document is saved, when the builder writes the bookkeeping:

1. `BeginElement` creates the element dictionary at once, as the next kid of its parent (or of the root), so the
   caller's calls in order are the document's logical order, and an element can stay open across pages.
2. `PdfContentBuilder.Tag(element)` asks the builder for the next marked-content identifier (MCID) of the page or form
   the content builder draws on and writes `BDC` with the element's type and the MCID. The element gets a kid: its
   integer MCID when the content is on the element's own page (`/Pg`), otherwise a marked-content reference with `/Pg`.
3. The `StructureBookkeeper` keys each page and form by the order of its first MCID, records the element of every MCID
   by position, and keys each annotation added to an element. All keys come from one counter, so they never collide
   with each other or with the keys of an existing parent tree.
4. At save, `PdfDocument` calls `PdfStructureBuilder.Complete()`, which finishes the form references, writes the parent
   tree through `TreeWriter` (the keys to the element arrays and annotation elements), the ID tree, the root, page, and
   catalog entries (mark information, title preference, tab order), and then the document is written. The version of
   the document is raised to 1.4 first when it is lower, because tagged PDF needs 1.4. The language is the caller's:
   `PdfDocument.Language` owns the catalog's `/Lang`, which the save keeps as set.

```mermaid
flowchart LR
    Caller[Caller] -->|BeginElement| Builder[PdfStructureBuilder]
    Caller -->|Tag, Artifact| Content[PdfContentBuilder]
    Content -->|AllocateMarkedContent| Builder
    Builder -->|GetOrAdd, AddAnnotation| Book[StructureBookkeeper]
    Save[PdfDocument save] -->|Complete| Builder
    Builder -->|WriteParentTree| Book
    Book -->|WriteNumberTree| TW[TreeWriter]
    Builder -->|WriteNameTree| TW
    Builder -->|Root, MarkInfo, Lang, Tabs| Doc[Catalog and pages]
    Check[PdfUaChecker] -.->|reads the saved document| Doc
```

**Content in forms.** A form XObject is its own content stream, so its MCIDs count from 0 on their own and it has its
own parent tree key (its stream's `/StructParents`). Tagging in the form's own content builder creates a marked-content
reference dictionary (`/Type /MCR` and `/MCID`) that is completed at save with `/Stm` (the form stream) and `/Pg` (the
page that paints it). The form is painted by a page's content builder, which reports it to the builder; a tagged form
must be finished, painted exactly once, and directly on a page (not inside another form), else saving or painting it
throws `InvalidOperationException`.

**Save and reuse.** Saving requires that every element has ended (`OpenElementCount` is 0). The save-time objects, the
nodes of the parent tree and the ID tree, are produced by `TreeWriter` in a fixed order and kept by the writer that
produced them: a later save replaces the same objects through the document's change tracking, so saving twice does not
grow the file. The parent tree only grows, so none of its nodes is left over; the ID tree can shrink when identifiers
are removed, and the nodes no longer needed are replaced by null. Properties and attributes are written to the element's
dictionary as they are set and can change until the save; `PdfDocument.Language`, `DisplayDocumentTitle`, and
`TabOrderFollowsStructure` decide what the save writes to the catalog and the pages. The title preference is written
into the dictionary that `PdfDocument.ViewerPreferences` views, so it reads back through `DisplayDocTitle` after a save.

**Incremental append.** The first call of `BeginElement` or `DefineClass` opens the document's existing structure tree
instead of creating one. New top-level elements become further kids of the root's `/K`; the existing parent tree pairs
are kept and new keys start after the highest existing key or `/ParentTreeNextKey`, whichever is higher; role map and
class map entries are added to the existing maps. An incremental save then writes the new objects and the changed root,
catalog, and pages, keeping the original bytes and existing signatures valid. The builder refuses with
`InvalidOperationException` what it cannot merge safely:

| Case | Reason |
| --- | --- |
| Structure tree root that is not an indirect object | The change could not be an object update |
| Parent tree that cannot be read completely | Its keys could not be continued without clashes |
| A page that already has `/StructParents` getting more tagged content | Its MCIDs would need its content read |
| A role the existing role map maps to another standard type | The earlier elements would change meaning |
| Identifiers when an `/IDTree` exists | The existing name tree is not merged |

**Import support.** When pages are imported, `PageFeatureEditor` (*Document* subsystem) writes the imported structure
elements itself, because it knows the source's structure, and uses the builder for the bookkeeping only.
`OpenForEditing` opens the tree like `BeginElement` does (creating it and marking the document tagged, or appending to
the existing one with the refusals of the table above) and returns the root, its `/K` array, and the bookkeeper;
`GetMap` returns the role map or class map of the root, creating it; `AddElementObject` adds an element object to the
document; `NotePage` records a page that has structure so that its tab order follows it at save. The bookkeeper's
`AddPageEntry` gives an imported page a new parent tree key whose entry is the array of the elements of its MCIDs, and
`AddAnnotation` does the same for an annotation, so the keys never collide with the existing ones. When a page is
removed, `RemoveKey` drops the entry of a key and `RemoveOwner` forgets a page the bookkeeper numbered (and its
entry), so the next save writes a parent tree without them.

**Untagged content.** The page content builders (not forms, which are normally painted inside a tag of the page) ask
the builder, once per drawing outside a tag or artifact, what to do. The painting operators (all except `n`), text
showing, images, and forms (a form with tagged content is exempt) count as drawing. Under `Allow` nothing happens;
under `Report` one `PdfUaIssue` of kind `UntaggedContent` is recorded per content builder; under `Throw` the drawing
method throws before anything is written.

**PDF/UA.** `EnablePdfUa(title)` adds `pdfuaid:part` 1 and `dc:title` to the document's XMP metadata (keeping its other
properties and creating a packet when there is none), sets the information dictionary's title, and switches on the title
preference. `PdfUaChecker.Check` reads the document with the *Structure* subsystem's readers and reports the document
level entries (language, title, title preference, identification) one by one, then whether the document is tagged
and its structure reliable, then the elements (figures and formulas without a description, table, list, and heading
structure), then each page (untagged text and images, annotations outside the structure, fonts that are not embedded
and `.notdef` glyphs, annotations without a description, and the tab order).

**Work bound.** The costs are bounded by the size of the document being built:

| Input | Bound |
| --- | --- |
| Element, kid, and attribute writes | one dictionary or array entry per call |
| MCID allocation | constant per tagged sequence; one entry per page or form |
| Tree nodes | at most 32 pairs per leaf and 32 kids per node (`TreeWriter`), depth growing logarithmically |
| Save | linear in the elements, MCIDs, and identifiers; the nodes are rewritten, not added |
| Append | the existing parent tree is read once, within the number tree reader's node budget; a cut is refused |
| Checker | each element once and each page extracted once, within the Structure subsystem's limits |
