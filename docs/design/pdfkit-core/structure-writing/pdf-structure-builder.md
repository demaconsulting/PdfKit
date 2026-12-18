### PdfStructureBuilder

![StructureWriting Structure](StructureWritingView.svg)

#### Purpose

The public `PdfStructureBuilder` unit is the entry point of structure writing, obtained from
`PdfDocument.StructureBuilder`. It creates the structure tree root and the structure elements of a tagged PDF (ISO
32000-2 §14.7 and §14.8) as the caller begins them, hands out the marked-content identifiers of tagged content, and
completes the bookkeeping that ties content to elements and marks the document as tagged whenever the document is
saved. PdfKit lays nothing out and infers no structure: the caller decides what each piece of content belongs to, and
the builder guarantees valid Tagged PDF bookkeeping. It also appends to the structure tree of a document opened from a
file, enforces the painting rules of tagged form XObjects, applies the handling of untagged content, and writes the
PDF/UA identification. New in PdfKit.

Source files: `src/DemaConsulting.PdfKit.Core/StructureWriting/PdfStructureBuilder.cs`,
`src/DemaConsulting.PdfKit.Core/StructureWriting/PdfStructureBuilder.Import.cs`,
`src/DemaConsulting.PdfKit.Core/StructureWriting/PdfStandardStructureType.cs`, and
`src/DemaConsulting.PdfKit.Core/StructureWriting/PdfStructureWritingEnums.cs`.

#### Data Model

A sealed class with one instance per document, created on first access of the document's `StructureBuilder` property
and also registered in the document's resource cache, through which content builders reach it. It holds:

- The root: the structure tree root dictionary, its reference, and its `/K` array, null until the first element is
  begun (`IsStarted`).
- The `StructureBookkeeper`, created with the root, with the parent tree pairs of an existing tree and the first key to
  hand out.
- The identifiers in use (a map from identifier to element), the names of the classes defined through the builder, the
  pages that have structure (by dictionary identity, for their tab order), the objects of the ID tree written so far
  (reused by later writes), whether an ID tree the builder did not write exists (`_foreignIdTree`), the number of open
  elements (`OpenElementCount`), and the untagged content issues recorded so far.
- The settings: `UntaggedContent` (`PdfUntaggedContentHandling`, default `Allow`), `DisplayDocumentTitle` (default
  true), and `TabOrderFollowsStructure` (default true).
- The delegates of the document that add an indirect object and replace one, so the builder adds elements as they are
  begun and replaces the tree nodes of earlier saves.

The enumeration `PdfStandardStructureType` has the 50 standard structure types of PDF 1.7, each named exactly like its
type, so the name written to the file is the member name. `PdfStructurePlacement`, `PdfStructureTableScope`,
`PdfStructureListNumbering`, and `PdfUntaggedContentHandling` are the other enumerations of the unit. Constants: the
structure tree root, kids, mark information, role map, class map, parent tree, next key, ID tree, page, and tab order
keys.

#### Key Methods

**BeginElement(type, parent)** and **BeginElement(customType, mapsTo, parent)**: begin an element of a standard type, or
of a type of the caller's own that is mapped to a standard type in the role map.

1. Check the arguments (a defined type, a non-empty custom name that is not a standard type name) and the parent (of
   this builder and open).
2. Create the root on the first call, or open the existing one for appending (see **EnsureRoot**).
3. For a custom type, add the name to the role map first, refusing a conflicting earlier mapping before anything is
   added.
4. Add the element dictionary (`/Type /StructElem`, `/S`, and `/P`) to the document, append its reference to the kids
   of the parent or of the root, count it as open, and return the element builder.

**EnsureRoot**: creates `/StructTreeRoot` in the catalog, or opens an existing one. For an existing tree, the root must
be an indirect object (the change is an object update); the parent tree is read completely with `NumberTreeReader` (a
truncated read is refused); the next key is the larger of the highest key plus one and `/ParentTreeNextKey` (kept at
`Int64.MaxValue` when the highest key is that large, after which no key is handed out and tagging more content is
refused); the root's
`/K` becomes an array of its own (a single kid, direct or indirect, is its first entry); an existing `/IDTree` is
noted. In both cases the catalog's `/MarkInfo` gets `/Marked true`.

**DefineClass(className, owner, attributes)**: adds a class dictionary (`/O` from the `owner` argument and the
attributes; an attribute named `O` is ignored) to the class map,
creating the map when missing, refusing a class that exists.

**AllocateMarkedContent(element, owner)**: called by `PdfContentBuilder.Tag`. For a page, the entry of the page in the
bookkeeper is found or created (giving the page its `/StructParents` key; a page that already has `/StructParents` and
no entry is refused), the MCID is the number of elements recorded for the page, and the element gets a kid: the integer
MCID when the page is the element's own page (the first page its content is on becomes its `/Pg`), otherwise a
marked-content reference dictionary with `/Pg`. For a form XObject, the form's entry gets the next MCID and the element
a marked-content reference dictionary (`/MCR` with `/MCID`) that is completed at save.

**NoteFormPainted(form, paintedIn)**: called when a form is drawn; for a form with tagged content records the page it is
painted on and refuses a second painting and a painting anywhere but directly on a page. **NoteUntaggedDrawing(owner)**:
called by a page's content builder that draws outside any tag or artifact; under `Report` adds a
`PdfUaIssueKind.UntaggedContent` issue with the page index to `UntaggedContentIssues`, under `Throw` throws before the
drawing is written.

**RegisterId(element, old, value)**: keeps identifiers unique (the old one is released, the new one set in the
element's `/ID`); **RequireClass(name)** checks a class is defined; **AddAnnotation(element, page, annotation)** gives
the annotation a key from the bookkeeper (`/StructParent`) and the element an `/OBJR` kid with `/Pg` and `/Obj`.

**Complete()**: called before every save of the document; does nothing when no element was begun.

1. Refuse the save when any element is still open.
2. For each tagged form XObject of the bookkeeper: require that it is finished and painted on a page, complete its
   marked-content references with `/Stm` and `/Pg`, and give the form stream its `/StructParents` key.
3. Write the parent tree with the bookkeeper and set `/ParentTree` and `/ParentTreeNextKey` on the root.
4. Write the ID tree of the identifiers in use with `TreeWriter`, in the byte order of their keys (the bytes of
   `PdfString.FromText` of the identifier, equal to the element's `/ID` string), reusing the
   objects of the earlier write and emptying (replacing with null) the ones no longer needed; nothing is written when
   no identifier is in use. When none is left after an earlier write, the `/IDTree` the builder wrote is removed from
   the root and its objects are retired; an ID tree the builder did not write is never touched.
5. Set `/Tabs /S` on the pages that have structure when `TabOrderFollowsStructure` is on, remembering the value each
   page had; when it is off, give the pages the builder changed their earlier value back (or remove `/Tabs`).
6. Set `/ViewerPreferences` `/DisplayDocTitle true` when `DisplayDocumentTitle` is on, remembering the earlier value;
   when it is off, restore or remove only the entry the builder wrote, keeping the other preferences, and remove a
   preferences dictionary the builder created once it is empty. The builder keeps writing the dictionary raw (the
   exact restore and the removal of an owned empty dictionary are not expressible through the typed view); because
   `PdfViewerPreferences` is a live view of the same dictionary, the value is read through
   `PdfDocument.ViewerPreferences.DisplayDocTitle` as soon as it is written (at completion, before every save). An
   explicit `false` that the caller set through that member is replaced by `true` at completion while
   `DisplayDocumentTitle` is on (a documented behavior, pinned by a test); a caller who owns the value turns
   `DisplayDocumentTitle` off.

**EnablePdfUa(title)**: writes the PDF/UA identification and the title with the unit's metadata helper and sets
`DisplayDocumentTitle`. **Language** reads and writes the catalog's `/Lang`.

**OpenForEditing()**, **GetMap(key)**, **AddElementObject(value)**, and **NotePage(page)** (internal, in
`PdfStructureBuilder.Import.cs`): the members with which `PageFeatureEditor` imports the structure of whole pages.
`OpenForEditing` runs `EnsureRoot` (creating the tree and marking the document tagged, or opening the existing tree for
appending, with the same refusals) and returns the reference to the root, its `/K` array, and the bookkeeper.
`GetMap` returns the root's role map or class map (`EnsureMap`), creating it when missing, for a tree that has been
opened. `AddElementObject` adds an element to the document with the document's add delegate and returns its reference.
`NotePage` records a page in the pages that have structure, so that `Complete` gives it its tab order.

#### Error Handling

Invalid arguments throw `ArgumentNullException`, `ArgumentException` (an empty custom name or title, a standard type
name used as a custom type, an element or parent of another document's builder, a class defined twice, a duplicate
identifier), or `ArgumentOutOfRangeException` (an undefined enumeration value). State errors throw
`InvalidOperationException`: a parent or element that has ended, a role mapped to another standard type, a page of
another document, a save with open elements, and the append refusals (a root that is not an indirect object or not a
dictionary, a parent
tree that cannot be read completely, a page that already has `/StructParents`, an identifier while an ID tree not
written by the builder exists), the untagged drawing under `Throw`, and a tagged form that is not finished, not painted,
painted more than once, or painted inside another form. `PdfFormatException` is thrown when existing XMP metadata
cannot be read, and `ObjectDisposedException` when the document is disposed. Not thread-safe, like its document.

#### Dependencies

- **PdfStructureElementBuilder** (same subsystem) — the elements it creates and adds kids to.
- **StructureBookkeeper** (same subsystem) — the keys, MCIDs, and the parent tree.
- **PdfUaChecker** (same subsystem) — the `PdfUaIssue` records and the metadata helper that writes the identification.
- **TreeWriter** and **NumberTreeReader** (Document subsystem) — the ID tree written as a balanced name tree, and the
  existing parent tree read completely before it is appended to.
- **PdfDocument**, **PdfPage**, **PdfContentBuilder**, and **PdfFormXObject** — the document's catalog, object
  creation, and resolution; the pages and forms that content is tagged on; the content builders that call it.
- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfInteger`, `PdfBoolean`, and
  `PdfReference`.

#### Callers

- **PdfDocument** (Document subsystem) — creates it on first access of `StructureBuilder` and completes it before every
  save.
- **PageFeatureEditor** (Document subsystem) — opens the tree for editing and writes the imported elements, through the
  internal members above.
- **PdfContentBuilder** (Content subsystem) — `Tag` allocates marked-content identifiers; drawing methods apply the
  untagged content handling and report painted forms.
- **PdfStructureElementBuilder** — begins child elements, registers identifiers, checks classes, and adds annotations
  through it.
- Applications, such as the MarkPrint compiler — begin elements, define classes, set the options, and enable PDF/UA.
