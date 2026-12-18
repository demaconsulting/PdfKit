### PdfStructureTree

![Structure Structure](StructureView.svg)

#### Purpose

The `PdfStructureTree` unit is the entry point of the `Structure` subsystem: it reads a tagged document's mark
information and structure tree into an immutable snapshot, within limits that keep hostile trees from exhausting the
reader, and answers the questions consumers ask of it: which elements in which order, what standard type a type is,
which element owns a piece of content, which element has an identifier, and whether the tree is worth using.

Source files: `src/DemaConsulting.PdfKit.Core/Structure/PdfStructureTree.cs`, `StructureTreeReader.cs`,
`ContentOwnerKey.cs`, `PdfMarkInfo.cs`, `PdfStructureReadOptions.cs`, `StructureIssueKind.cs`, and
`StructureIssueMapper.cs` (the mapping of the reader's defects to `PdfIssue` values).

#### Data Model

`PdfStructureTree` (public sealed class, created only by `Read`): the document, the options, the mark information, the
root dictionary (null when absent), the root's elements, the issues, the element and content reference counts, the
truncation flag, the role map's name entries, the namespaces, `/ParentTreeNextKey`, the completed `StructureTreeReader`
(which holds the elements and the caches later lookups share), and the parent tree's pairs, read with the tree.
Invariants: `IsPresent` equals `Dictionary is not null`; `IsTagged` implies `IsPresent`; `IsUsable` is
`IsPresent && !MarkInfo.Suspects && ElementCount > 0 && ContentReferenceCount > 0 && !IsTruncated`.

`PdfMarkInfo` (public record struct): `IsPresent`, `IsMarked`, `HasSuspects`, `HasUserProperties`.

`PdfStructureReadOptions` (public sealed record): `MaxDepth` (256) and `MaxNodes` (1,048,576), both at least 1;
`Default`.

The defects of the tree are `PdfIssue` values (there is no type of their own). The reader's internal
`StructureIssueKind` (`CyclicElement`, `SharedElement`, `DepthExceeded`, `NodeLimitReached`, `InvalidKid`,
`MissingType`, `RoleMapCycle`, `MissingPage`, `InvalidAttribute`, `UnresolvedObject`) is mapped by
`StructureIssueMapper.FromStructure` (an internal static class of the `Structure` folder, separate from the extraction
mapper because the mapping is specific to the structure reader): `NodeLimitReached` and `DepthExceeded` become
`LimitReached` warnings with the code `limit.exceeded` that name `MaxNodes` or `MaxDepth` and carry the value of the
options; `SharedElement` and `CyclicElement` become `StructureDefect` information; every other kind becomes a
`StructureDefect` warning. Each kind has its own code (`structure.cyclic-element`, `structure.shared-element`,
`structure.invalid-kid`, `structure.missing-type`, `structure.role-map-cycle`, `structure.missing-page`,
`structure.invalid-attribute`, `structure.unresolved-object`); the context entry `source` holds the kind name, and
`ObjectId` and `Message` are set. The page index is null; the layout analysis attributes an issue to the pages that show
its element.

`StructureTreeReader` (internal sealed class): the document, root, options, catalog language, page list, class map; the
issues (at most `MaxIssues` = 1,024), the root's elements, the element of each element dictionary (by identity), the
content references of each page index in tree order, the classes read (by name), the namespaces (by dictionary
identity), the decoded text of each string object (by identity), the header identifiers of each `/Headers` array (by
identity), the role-map cycles reported, the remaining node budget, whether the walk is running (only then are nodes
charged), the content reference count, the truncation flag, and the `StructureRoleMap`.

`ContentOwnerKey` (internal record struct): the form's object identifier (or the form stream when it has none; both
null for the page's content) and the MCID. `ContentOwner` (internal record struct): the deciding key or `/Artifact`
sequence and the deciding sequence.

#### Key Methods

**Read(document, options)**: runs `Read(document, options, CancellationToken.None)`; **Read(document,
cancellationToken)** is the same with null options. **Read(document, options, cancellationToken)**: validates the
arguments; polls the token before the document is touched (a token that is already cancelled throws at once); reads the
catalog's `/MarkInfo` (booleans; anything else false)
and `/Lang`; when `/StructTreeRoot` is a dictionary, creates a `StructureTreeReader` and walks it with the token; builds
the tree with
the role map's name entries, the namespaces of `/Namespaces` (one instance per dictionary), and `/ParentTreeNextKey`.

**StructureTreeReader.Walk(cancellationToken)**: depth first with an explicit stack of frames (element, kids as written,
next position), the element dictionaries on the current path in a set. The reader stores the token for the walk (and
clears it when the walk ends) and polls it before the first node and then every 256 nodes
(`CancellationCheckInterval`, counted in `TryCharge`, so every charged node, attribute object, class name, and header
identifier counts); a cancelled walk throws `OperationCanceledException`. For each kid, charge one node (`TryCharge`;
when the
budget is spent, report `NodeLimitReached` once, mark truncated, and stop), resolve it (an object that cannot be loaded
is reported as `UnresolvedObject`), and classify it:

1. an integer of at least 0 under an element: a `PdfMarkedContentReference` with the parent's page;
2. a marked-content reference dictionary: its `/MCID` (else `InvalidKid`), `/Stm` (a stream, else `InvalidKid`) with
   its identifier, `/StmOwn`, and page;
3. an object reference dictionary: its `/Obj` (else `InvalidKid`) with its identifier, and page;
4. an element dictionary: skipped as `CyclicElement` when on the path, as `SharedElement` when read before, and as
   `DepthExceeded` (truncating) when deeper than `MaxDepth`; otherwise built with its type (`/NonStruct` and
   `MissingType` when `/S` is not a name), namespace, standard type (a `RoleMapCycle` issue once per type and
   namespace), page, identifier, title, language, effective language, alternate description, replacement text, and
   expansion; joined to its parent; its attributes read by `StructureAttributeReader` (own attribute objects, class
   names, class attribute objects, and `/Headers` identifier entries each charged a node, so this may also end the
   walk); and pushed as a new frame;
5. anything else: `InvalidKid`.

Each content reference is added to its parent and to its page's list; one without a page is a `MissingPage` issue. A
`/Pg` that is not a page of the document is a `MissingPage` issue and gives no page.

**EnumerateElements()**: depth first with an explicit stack; lazy.

**GetStandardType(type, ns)**: the role map's memoized resolution; without a tree, a standard type resolves to itself.

**GetClassAttributes(className)**: the class read by the reader (once), or empty. A class first read here, after the
walk, is read on request without charging the node budget. A class first read during the walk when the node limit ran
out stays cut short (only the attribute objects read before the limit), and later calls return that cut list; this
only happens in a tree whose `IsTruncated` is true.

**FindById(id)**: `NameTreeReader.Find` in `/IDTree`, then the element of the dictionary found (string identifiers as
the bytes of a PDF text string, `PdfString.FromText`, the same bytes the structure builder writes as an element's `/ID`
and as the ID tree key).

**FindElement(page | form, mcid)**: the parent tree value of the dictionary's `/StructParents`, an array; its entry at
the MCID, resolved, mapped to the element read. **FindElement(annotation)**: the value of `/StructParent`, an element
dictionary. The parent tree is read once, by `Read`, with `NumberTreeReader.ReadAll` and the node limit; when the
limit cuts it short, a `NodeLimitReached` issue is part of `Issues`, and when the tree is nested deeper than the reader
follows (32 levels), a `ParentTreeDepthExceeded` issue (a `LimitReached` issue with `LimitName` `ParentTreeDepth`, limit
value 32, and code `limit.nesting-depth`) is part of `Issues` (the tree's `IsTruncated` describes the walk and is
not changed). `Issues` is a snapshot that never changes after `Read`. **FindElement(letter |
image)**: `ContentOwnerKey.Classify` of the marked content walks outward to the first `/Artifact` sequence (no element)
or sequence with an MCID in a page or form scope, then looks up the page (the scope's page) or form (the scope's
stream).

#### Error Handling

Malformed trees never throw: every defect becomes an issue and the walk goes on, so a damaged element only loses its
own damaged part. Null arguments throw `ArgumentNullException`; limits below 1 throw `ArgumentOutOfRangeException`;
`ObjectDisposedException` and the `PdfFormatException` of a catalog or page tree that cannot be loaded propagate from
the document. Cancellation is not a defect of the tree: `OperationCanceledException` propagates from `Read` when the
token is cancelled, and no tree and no issue is produced. Not thread-safe: lookups load objects and fill caches
(a token may be cancelled from another thread).

#### Dependencies

- **PdfStructureElement**, **PdfStructureAttribute**, **StructureRoleMap** — the nodes, attributes, and roles it
  builds.
- **NumberTreeReader**, **NameTreeReader**, **PdfDocument**, **PdfPage**, **PdfAnnotation** (Document subsystem) —
  the parent tree, the ID tree and tolerant resolution, the catalog and page list, and annotations' keys.
- **PdfTextExtractor**, **PdfImageExtractor** (Extraction subsystem) and **PdfContentDevice** (Interpretation
  subsystem) — the letters and images classified by their marked content and its content scope.
- **Objects subsystem** and **PdfException**.

#### Callers

- Applications.
- **PdfStructureContent** and **PdfLogicalStructure** (this subsystem) — the tree they link to content and read in
  logical order, its references by page, and its reverse lookups.
