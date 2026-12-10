### ObjectImporter

![Document Structure](DocumentView.svg)

#### Purpose

The `ObjectImporter` unit copies pages, and every object they use, from one document into another, renumbering them
into the target, so that documents can be merged and pages assembled from several sources. It copies what the pages
need and nothing of the source's page tree, article threads, or crypt filters, and copies objects shared by imported
pages once. It also keeps the mappings from the source pages and annotations to their copies after the import, and
copies the values of document-level features (actions, resources, form field nodes) with the same mapping, so that
`PageFeatureEditor` can bring the outline items, form fields, and structure of the imported pages and share their fonts
and resources with the copied pages. A signature that a copied field holds does not survive: the copy is an empty
signature field. New in PdfKit.

Source file: `src/DemaConsulting.PdfKit.Core/Document/ObjectImporter.cs`.

#### Data Model

An internal sealed class used for one import call, created by the static `Create` method (or, for a call that needs
nothing after it, run by the static `Import` method). It holds:

- the source resolver, the target resolver, and the target's `ChangeTracker`;
- the shared mapping from source identities to target references, owned by the target document per source document
  instance (a `ConditionalWeakTable` in `PdfDocument`) and updated by every import from that source;
- a local mapping for the objects copied fresh for the page copy being made (its annotations), so every copy of a page
  has annotations of its own, with `/P` and other references to the page leading to that copy; the mappings are kept
  per copy (`ImportedOccurrences`), and the annotations of the first copy of each page are exposed as
  `ImportedAnnotations`;
- the mapping of the imported source pages to their copies (the first copy when a page is imported twice), exposed as
  `ImportedPages`;
- the identities of every page and page tree node of the source, from the source's page list and ancestry;
- a queue of source objects that have a target number but are not copied yet.

#### Key Methods

**Create(source, sourcePages, target, tracker, shared)**: creates the importer, whose state stays available after
`Run`. **Import(source, sourcePages, pages, target, tracker, shared)** creates one and runs it.

**Run(pages)**: runs one import and returns the copied pages (their
references and dictionaries, without `/Parent`), in order:

1. Reserve a target number for each imported page, so references between imported pages map to their copies.
2. Copy each page dictionary, leaving out `/Parent`, `/StructParents`, `/StructParent`, and `/B`; its `/Annots` items
   are copied fresh; then `PageEditor.Materialize` copies, with the importer's copier, the attributes the page
   inherits in the source.
3. Copy the queued objects until the queue is empty.
4. Remove from each copied page's `/Annots` the link annotations whose explicit destination (`/Dest`, or the `/D` of a
   `/GoTo` action) is an array whose first element became null.

**CopyValue(value)**: copies a source value of a document-level feature (an action, a resource, an attribute) with
every object it reaches, using the importer's mapping, so that references lead to copies shared with the imported
pages, and returns the copy.

**CopyFieldNode(node)**: copies a form field dictionary that is not a widget annotation (a non-terminal field, or a
terminal field whose widgets are separate annotations) without its `/Kids` and `/Parent`; the caller links the copy
to the kids it imports. A signature field that holds a signature loses its `/V` and `/AP`.

**Copy(value, depth)**: arrays and dictionaries are copied (dictionaries without `/Parent`, `/StructParent`, and
`/StructParents`, and a signed signature field without `/V` and `/AP`), streams are copied by `CopyStream`,
references are mapped, and other values are shared because they are immutable. A value nested deeper than
`ObjectParser.MaxNestingDepth` is refused. A signed signature field is a dictionary of type `/Sig` (own or inherited
through `/Parent`, at most 64 levels) with a non-null value (own or inherited): a signature cannot survive a merge, so
the copy is an empty signature field, and the target never claims a valid signature.

**CopyStream(stream, depth)** (private): copies a stream's dictionary without `/Parent`, `/StructParent`,
`/StructParents`, and `/Length`, and keeps the same encoded data (the memory is shared with the source and never
written). Before anything is copied, it calls `FilterPipeline.TryRemoveCryptFilters` on the **source** `/Filter` and
`/DecodeParms` with the source resolver, so a `/Filter` or `/DecodeParms` given as an indirect reference, or a filter
array element given as one, is followed. When a crypt filter was removed, the remaining entries are copied in their
stored key positions as direct values (deep-copied, so references inside them are mapped), and an omitted entry is
left out; a removed entry is never copied, so no target object is reserved for an object that only the removed entry
referred to (an incremental save writes every new object, reachable or not). Entries without a crypt filter are copied
as they are, references mapped like any other. The stream data is not changed: the source holds it already decrypted,
and the target has no `/Encrypt` that could define the crypt filter the source named (for example `/StdCF`), so the
copy must not name it. This applies whether or not the source is encrypted, because a crypt filter is meaningless in
any document PdfKit can write. A copy left with no filter (a lone `/Crypt`) becomes eligible for compression on a save
with `CompressStreams`.

**MapReference(reference, fresh)**: an imported page maps to its copy; any other page or node of the source page tree,
a missing object, and an object that is a `/Page` or `/Pages` dictionary map to the null object; an object already in
the local mapping, or (when not fresh) in the shared mapping, maps to its copy; otherwise a target number is reserved
(`ChangeTracker.Add` of the null object), recorded in the local or shared mapping, and the object is queued. Numbering
before copying is what ends reference cycles.

#### Error Handling

`PdfFormatException` (or `PdfUnsupportedFeatureException`) propagates when a source object cannot be loaded;
`InvalidOperationException` is thrown for a direct value nested too deeply. Nothing is caught; the source is never
changed, so a failed import leaves only unreferenced objects in the target, which a full save leaves out. Not
thread-safe.

#### Dependencies

- **ChangeTracker** — reserves target numbers and stores the copies.
- **PageEditor** — `Materialize` for the inherited attributes.
- **PdfPage** and **PageTree** — the source pages, their dictionaries, identities, and ancestry (`PageTreeNode`).
- **PdfDictionary**, **PdfArray**, **PdfStream**, **PdfReference**, **PdfName**, and **PdfObject** — the copied values.
- **ObjectParser** — the `MaxNestingDepth` bound.
- **FilterPipeline** — `TryRemoveCryptFilters`, the rule that removes crypt filters with their aligned decode
  parameters (see *Filters*).

#### Callers

- **PdfDocument** — `ImportPages` and `AppendDocument` create the importer and run it.
- **PageFeatureEditor** — reads `ImportedPages` and `ImportedAnnotations`, and calls `CopyValue` and `CopyFieldNode`.
