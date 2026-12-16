## RevisionChangeAnalyzer

![PdfKitSigning Structure](PdfKitSigningView.svg)

### Purpose

The `RevisionChangeAnalyzer` unit determines what each incremental update after a signature changed and classifies the
changes by the kinds that the DocMDP permission levels distinguish (ISO 32000-2 §12.8.2.2): document security,
signatures, form filling, annotations, and other changes. It also provides the public result types of the analysis.

Source files: `src/DemaConsulting.PdfKit.Signing/RevisionChangeAnalyzer.cs`, `PdfRevisionChanges.cs`, and
`PdfModificationLevel.cs`.

### Data Model

`PdfModificationLevel` (public enum, ordered): `None`, `DocumentSecurity`, `Signatures`, `FormFilling`, `Annotations`,
`Other`.

`PdfRevisionChanges` (public sealed class, immutable): `RevisionIndex`, `AddedObjects`, `ModifiedObjects`,
`FreedObjectNumbers`, `Level`, `AddedSignatureFields`, `CreatedSignatureFields` (signature fields or widgets the
revision created, as opposed to signing an existing empty field; document timestamps excluded), `ChangedFields`, and
`IsTruncated`.

The analyzer is a static class with a private `ClassificationContext` per revision that maps the identities of the new
revision's fields and widgets (from the SignatureFieldReader unit), pages, indirect annotation arrays, catalog,
interactive form and its field array, permissions, and document security store. `MaxDepth` (64) bounds comparisons and
reference walks.

### Key Methods

**Analyze(data, revisions, coveredIndex, password, maxRevisions, maxObjects, cache)**: analyzes each revision after the
covered one, oldest first, reusing the cache shared by the signatures of a document; past `maxRevisions` one truncated
entry stands for the rest.

**AnalyzeRevision(data, revisions, index, password, maxObjects, maxValues)**: opens the file twice, ending at the
previous and at this revision's `EndOffset`; a missing boundary, a repaired slice, more than `maxObjects` defined
objects, a page tree that `PdfDocument.Issues` reports as damaged at the end of the revision (`PageTreeCycle`,
`SkippedPageTreeNode`, `PageAccessFailure`, `PagesNotRecoverable`, `LimitReached` for `PageTreeDepth`, or more tree
issues than are recorded: reading the pages of such a tree no longer throws, and the partial page list must not be
analyzed), or a `PdfException` gives a truncated result. A per-revision work budget (`maxValues`, 4 000 000 values by
default) is shared by every structural comparison and reference traversal of the revision, so one object holding a huge
array or dictionary cannot consume unbounded time; when it is used up the revision is truncated. For every object in
`PdfRevision.DefinedObjects` (skipping cross-reference and object streams): absent before means added, a structural
difference means modified, an object that existed and is redefined as null is modified (a deletion of its content,
classified as other), otherwise ignored. Freed numbers that held an object are deleted objects; the object is probed
with the generation its latest earlier definition had (`PreviousGeneration`), so frees of objects with generation 1 or
more are detected.

Classification by role in the new revision:

1. The catalog may only change `/AcroForm` (a new form, or an indirect form judged by the form rule), `/Perms` (see
   below), and `/DSS`, `/Version`, and `/Extensions` (document security).
2. The interactive form may change `/Fields` (only appended items, judged by the list rule), `/SigFlags` (signatures),
   and `/DR` or `/NeedAppearances` (form filling).
3. Field arrays and annotation arrays may only append items (the existing items keep their relative order and come
   first; a reorder is other) and remove annotations other than widgets: signature fields
   and widgets are signatures (document security for document timestamps), annotations are annotations, and anything
   else is other. Direct items that cannot be tracked by identity must be unchanged.
4. Pages may only change `/Annots` (list rule).
5. A new signature field is signatures (document security for a document timestamp) and is recorded in
   `CreatedSignatureFields`; an existing signature field may gain `/V` once (the empty-to-signed transition is the only
   change that counts as a new signature) and change `/AP`. An appearance-only rewrite of an already-signed signature
   field is other (it could disguise what was signed), of an empty one form filling. Another field may change `/V`,
   `/AS`, and `/AP` (form filling, its name recorded);
   any other field change, and any new non-signature field, is other. A new or newly signed signature field must be
   empty or hold its own signature: a value object the revision defines whose byte range ends with this revision
   (`SignatureByteRange.FindRevision` on the revision's bytes); a field whose value copies or reuses an earlier
   signature is other.
6. A new `/Sig` or `/DocTimeStamp` dictionary whose byte range ends with this revision is signatures or document
   security; one whose byte range ends elsewhere (a copy of another signature) is other, and so is changing an existing
   one; added or changed annotations other than widgets are annotations.
7. Catalog permissions (a newly added catalog `/Perms` entry, or a newly added indirect permissions object) are
   signatures only when they belong to the document's first certification made by this revision (checked once per
   revision, `IsFirstCertification`). Four conditions must hold. `/Perms /DocMDP` refers to a dictionary that this
   revision defines and that did not exist before. That dictionary is not a document timestamp, its byte range ends
   with this revision, and it declares a DocMDP transform with a valid level
   (`SignatureFieldReader.GetDeclaredCertificationLevel`). A signature field of the new revision holds it. No signature
   field held a signature in the previous revision. Otherwise they are other changes: permissions naming an earlier
   approval signature, a certification after another signature, or permissions whose signature declares no DocMDP
   transform. A first certification may also add `/DocMDP` to permissions that already exist (a direct dictionary, or
   an indirect one changed in place) when it changes nothing else there; any other change to or removal of existing
   permissions is other.
   This keeps an unsigned update from turning an earlier approval signature into a certification, or from removing or
   redirecting a certification, while the earlier signatures are still reported intact.

Classified changes then pass their class to the added objects they refer to, transitively (appearance streams, fonts,
font programs, images). Remaining changes (added objects nothing changed refers to, changed objects without a role) and
deletions are other. The revision's level is the highest class.

**DeepEquals(left, right, depth)**: references by identity, names, strings by bytes, integers and reals by exact value
(bit pattern for reals), booleans, null, arrays element by element, dictionaries by key set and values, and streams by
encoded data and dictionary except `/Length`; deeper than 64 levels is different.

### Error Handling

Never throws for document content: unreadable or unbounded revisions become truncated results classified as other.

### Dependencies

- **SignatureFieldReader** — the fields and widgets of the new revision and the form names.
- **SignatureByteRange** — the revision boundary search for the byte range of an added signature.
- **PdfSigningTypes** — the certification levels the modification levels are documented against.
- PdfKitCore: `PdfDocument` (opening the revision slices, `Revisions`, `GetObject`, `Pages`, `Catalog`), `PdfRevision`
  (`DefinedObjects`, `FreedObjectNumbers`), and the object model (`PdfObject`, `PdfDictionary`, `PdfArray`,
  `PdfStream`).

### Callers

- The PdfSignatureVerifier unit analyzes the revisions after each signature.
