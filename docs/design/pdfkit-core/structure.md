## Structure

![Structure Structure](StructureView.svg)

### Overview

The `Structure` subsystem reads the logical structure of tagged PDF documents (ISO 32000-2 §14.7 and §14.8): the mark
information, the structure tree of elements (headings, paragraphs, lists, tables, figures, links) in logical order,
their standard types resolved through the role maps, their properties and attributes, and the lookups between elements
and the content they refer to. Its consumers, DocDown above all, use it to convert tagged documents by their declared
structure instead of guessing the structure from the layout.

The subsystem lives in the `Structure/` source folder. Its public types are in the root namespace
`DemaConsulting.PdfKit`; its internal helpers are in `DemaConsulting.PdfKit.Structure`. It contains these units:

- **PdfStructureTree** — the public entry point (`PdfStructureTree.Read`): the mark information (`PdfMarkInfo`), the
  bounded walk of the tree (the internal `StructureTreeReader`), the role map, namespaces, and parent tree key, the
  enumeration of elements, the ID tree and parent tree lookups, the usability verdict, the read's options
  (`PdfStructureReadOptions`) and issues (shared `PdfIssue` values created by the internal `StructureIssueMapper` from
  the reader's `StructureIssueKind`), and the classification of extracted content by its marked content (the internal
  `ContentOwnerKey`).
- **PdfStructureElement** — the nodes of the tree: the element (`PdfStructureElement`) with its kids, types,
  properties, inherited values, and attributes, and its content kids (`PdfStructureNode`,
  `PdfMarkedContentReference`, `PdfObjectReference`).
- **PdfStructureAttribute** — the attribute objects of elements (`PdfStructureAttribute`), and the internal reader of
  own attributes, classes, and the standard table, list, and layout attributes (`StructureAttributeReader`,
  `StructureClass`).
- **StructureRoleMap** — the internal resolution of structure types to standard types through the role map and the
  PDF 2.0 namespaces, and the public namespace type (`PdfStructureNamespace`).
- **PdfStructureContent** — the linking of the tree to one page's extracted letters, images, and annotations in both
  directions (`PdfStructureContent`, `PdfStructureContentOptions`), the page's artifacts (`PdfArtifact`), and its
  coverage (`PdfStructureCoverage`).
- **PdfLogicalStructure** — the logical reading order of a document or page (`PdfLogicalStructure`,
  `PdfLogicalElement`, `PdfLogicalContent`, `PdfLogicalContentKind`, `PdfLogicalPage`, `PdfLogicalReadingOptions`)
  with element text and the usability verdict per page and for the whole.

**Boundary.** The tree is read only: no structure is written or edited. No geometric grouping, header and footer
detection, or reading-order inference for untagged documents is done here; that is layout analysis, a later step that
consumers fall back to when the structure is not usable. Schemas of PDF 2.0 namespaces are exposed, not modeled.

### Interfaces

**PdfStructureTree**: reads and queries the structure tree.

- *Type*: Public sealed class.
- *Role*: Provider, consumed by applications.
- *Contract*: `Read(PdfDocument, PdfStructureReadOptions?)` returns the tree; `Read(PdfDocument,
  PdfStructureReadOptions?, CancellationToken)` honors a cancellation token.
  Properties: `Document`, `MarkInfo`
  (`PdfMarkInfo`: `IsPresent`, `IsMarked`, `HasSuspects`, `HasUserProperties`), `IsPresent`, `IsTagged`, `Dictionary`,
  `Children`, `RoleMap`, `Namespaces`, `ParentTreeNextKey`, `ElementCount`, `ContentReferenceCount`, `IsTruncated`,
  `Issues`, and `IsUsable`. Methods: `EnumerateElements()`, `GetStandardType(PdfName, PdfStructureNamespace?)`,
  `GetClassAttributes(PdfName)`, `FindById(ReadOnlySpan<byte>)`, `FindById(string)`, and `FindElement` for a page and
  MCID, a form stream and MCID, an annotation, a letter, and an image. `PdfStructureReadOptions` has `MaxDepth` (256)
  and `MaxNodes` (1,048,576).
- *Constraints*: Never throws for a malformed tree (problems become issues); `ArgumentNullException` and
  `ArgumentOutOfRangeException` for invalid arguments, `ObjectDisposedException` when the document is disposed,
  `OperationCanceledException` (no tree) when the token is cancelled, and
  `PdfFormatException` only when the catalog or the page tree cannot be loaded. Not thread-safe (lookups load objects
  and fill caches), like the document.

**PdfStructureElement**, **PdfMarkedContentReference**, **PdfObjectReference**: the nodes.

- *Type*: Public sealed classes deriving from the public abstract `PdfStructureNode` (`Parent`, `IndexInParent`,
  `Page`).
- *Role*: Data, produced by `PdfStructureTree.Read`.
- *Contract*: `PdfStructureElement` has `Dictionary`, `ObjectId`, `Type`, `StandardType`, `HeadingLevel`, `Namespace`,
  `Depth`, `Kids`, `EnumerateElements()`, `Id`, `Title`, `Language`, `EffectiveLanguage`, `AlternateDescription`,
  `ActualText`, `Expansion`, `Classes`, `Attributes`, `GetAttribute(owner, key)`, and the typed attributes `RowSpan`,
  `ColSpan`, `TableHeaders`, `TableScope`, `TableSummary`, `ListNumbering`, `Placement`, and `BoundingBox`.
  `PdfMarkedContentReference` has `Mcid`, `Dictionary`, `Stream`, `StreamId`, `StreamOwner`, and `IsInPageContent`;
  `PdfObjectReference` has `Dictionary`, `ObjectId`, and `Object`.
- *Constraints*: Immutable after the read; `GetAttribute` loads objects, so it follows the document's thread-safety
  rules.

**PdfStructureAttribute** and **PdfStructureNamespace**: attribute objects and PDF 2.0 namespaces.

- *Type*: Public sealed classes.
- *Role*: Data, produced by `PdfStructureTree.Read`.
- *Contract*: `PdfStructureAttribute` has `Owner`, `Namespace`, `Dictionary`, `Revision`, `ClassName`, and
  `Get(key)`; `PdfStructureNamespace` has `Uri`, `Dictionary`, and `IsStandard`.

**PdfStructureContent**: the tree linked to one page's content.

- *Type*: Public sealed class.
- *Role*: Provider, consumed by applications.
- *Contract*: `Link(PdfStructureTree, PdfPage, PdfStructureContentOptions?)` extracts the page and links it;
  `Link(PdfStructureTree, PdfPage, PdfStructureContentOptions?, CancellationToken)` honors a cancellation token;
  `Link(tree, page, PdfPageText, images, annotations)` links the caller's results. Properties: `Tree`, `Page`, `Text`,
  `Images`, `Annotations`, `Artifacts` (`PdfArtifact`: `Sequence`, `Type`, `Subtype`, `BoundingBox`, `Attached`,
  `Letters`, `Images`, `Text`), `UnreferencedLetters`, `UnreferencedImages`, `UnreferencedAnnotations`,
  `EmptyReferences`, `Coverage` (`PdfStructureCoverage`: the counts and `TextCoverage`), and `Issues` (the page's
  `PdfIssue` values: the text pass's issues plus the image pass's issues the text pass did not report;
  structure-tree issues are not included, see `PdfStructureTree.Issues`). Methods: `GetLetters` and
  `GetImages` of a marked-content reference, an object reference, or an element; `GetAnnotation` of an object
  reference; `GetAnnotations` and `GetText` of an element (with an overload telling truncation); and `FindElement` of a
  letter, image, or annotation. `PdfStructureContentOptions` has `Text` and `Images` extraction options.
- *Constraints*: `ArgumentNullException` for null arguments, `ArgumentException` for a page of another document and
  invalid text options, `ArgumentOutOfRangeException` for a negative text limit, `ObjectDisposedException` when the
  document is disposed, `OperationCanceledException` when the token is cancelled; never throws for malformed structure
  or content. Not thread-safe.

**PdfLogicalStructure**: the logical reading order.

- *Type*: Public sealed class.
- *Role*: Provider, consumed by applications.
- *Contract*: `Read(PdfDocument, PdfLogicalReadingOptions? = null, CancellationToken = default)` and
  `ReadPage(PdfPage, PdfLogicalReadingOptions? = null, CancellationToken = default)`.
  Properties: `Tree`, `Elements`, `Pages` (`PdfLogicalPage`: `PageIndex`, `Coverage`, `IsUsable`, `IsTruncated`,
  `Issues`, `Statistics` (a `PdfTextStatistics`: the unmapped, private use, and hidden glyph counts and the count per
  reason), and on
  request `Artifacts` and the unreferenced letters, images, and annotations), `Coverage`, `IsTagged`, `IsUsable`, and
  `IsTruncated`; `EnumerateElements()`. `PdfLogicalElement` has `Element`, `Type`, `StandardType`, `HeadingLevel`,
  `Depth`, `Parent`, `Children`, `Content`, `PageIndexes`, `AlternateDescription`, `ActualText`, `Language`, and
  `GetText()` (with an overload telling truncation). `PdfLogicalContent` has `Kind` (`PdfLogicalContentKind`),
  `Element`, `Letters`, `Text`, `Image`, `Annotation`, `PageIndex`, and `Source`. `PdfLogicalReadingOptions` has
  `Structure`, `Content`, `MaxTextLength` (16,000,000), `MinimumCoverage` (0.9), and `IncludeArtifacts` (false).
- *Constraints*: `ArgumentNullException`, `ArgumentException` (a page without a document, invalid text options), and
  `ArgumentOutOfRangeException` (options out of range); `ObjectDisposedException` and the document's
  `PdfFormatException` propagate; `OperationCanceledException` (no result) when the token is cancelled. Reading is not
  thread-safe; the result may be read from several threads.

**Consumed interfaces**:

- `PdfDocument` (`Catalog`, `Pages`, `Resolve`, the internal `FindPageIndex`), `PdfPage`, `PdfAnnotation`,
  `PdfRectangle`, `NameTreeReader` (the ID tree and tolerant resolution), and `NumberTreeReader` (the parent tree)
  from the *Document* subsystem.
- `PdfLetter`, `PdfPageText`, `PdfPageImage`, `PdfIssue`, `PdfTextExtractor`, and `PdfImageExtractor`
  (*Extraction* subsystem), and `PdfMarkedContent`, `PdfContentScope`, `PdfContentLocation`, and
  `PdfContentInterpreter` (*Interpretation* subsystem), to extract a page and classify its content by its marked
  content.
- The object model (*Objects* subsystem).

### Design

**Tree walk.** `PdfStructureTree.Read` reads the catalog's `/MarkInfo` and `/Lang`, and, when `/StructTreeRoot` is a
dictionary, lets a `StructureTreeReader` walk it once:

1. The walk is depth first in kid order with an explicit stack of frames (an element, its `/K` kids as written, and
   the position of the next kid); `/K` may be an array or a single kid.
2. A kid is an integer MCID (under an element), a marked-content reference (`/Type /MCR`, or `/MCID` without `/S`),
   an object reference (`/Type /OBJR`, or `/Obj`), or an element (`/S`, or `/Type /StructElem` without `/S`, read as
   `/NonStruct` with a `MissingType` issue); anything else is an `InvalidKid` issue.
3. Element dictionaries are tracked by identity (objects keep their identity because the document caches them): one on
   the current chain of ancestors is a `CyclicElement`, one already read elsewhere a `SharedElement`; both are skipped.
4. The page (`/Pg`, mapped to the document's page list with `FindPageIndex`) and the language are inherited from the
   parent when each node is built, the catalog's `/Lang` being the last fallback; each content reference is also
   indexed by its page for the content linking.
5. Text entries are decoded once per string object, so a string shared by many elements is held once.

**Roles.** `StructureRoleMap` follows `/RoleMap` (and, for elements of a non-standard PDF 2.0 namespace, the
namespace's `/RoleMapNS`) until it reaches a standard type of a standard namespace; a type with no namespace is in the
PDF 1.7 namespace. A repeated (type, namespace) pair or a chain longer than 32 mappings is a cycle: no standard type and
one `RoleMapCycle` issue per type. Results are memoized per (type, namespace).

**Attributes.** `StructureAttributeReader` reads `/A` (a dictionary, a stream, or an array whose integers are the
revisions of the objects before them) and `/C` (a name or an array of names and revisions). Each class is read from
`/ClassMap` once, when first used, and shared by every element naming it, with an index by (owner, key);
`PdfStructureElement.Attributes` is a view over the element's own list and the shared class lists. `GetAttribute`
searches the own objects first, then the classes in order. The standard attributes are read once per element that has
attributes, with their defaults, and one `InvalidAttribute` issue names every malformed one.

**Reverse lookups.** The parent tree is read once, on the first lookup, with `NumberTreeReader` (bounded by the node
limit, a cut reported as a `NodeLimitReached` issue); a page's or form's `/StructParents` key gives an array indexed by
MCID, an annotation's `/StructParent` key an element. The ID tree is searched with `NameTreeReader`. Both map element
dictionaries back to the elements read by identity, so elements not reached by the walk are not returned. A letter's or
image's element is found from the innermost enclosing marked-content sequence that is an `/Artifact` (no element) or has
an MCID in a page or form content stream (`ContentOwnerKey`).

**Content linking.** `PdfStructureContent.Link` extracts the page (two interpreter passes: the text pass through
`PdfTextExtractor.Extract` and an image pass through its own `PdfImageExtractor`, so that the image pass's issues can be
read) and matches its content with
the tree's references to the page, which the tree indexed by page while it was read:

1. Each letter and drawn image is classified by the innermost enclosing marked-content sequence that is an `/Artifact`
   or has an MCID in the page's content or a form XObject's content (memoized per sequence). MCIDs are unique only per
   content stream, so the key of keyed content is the MCID with the form's identifier (none for the page). Content is
   grouped in shared lists per key, per artifact sequence, and, for content without an MCID, per form XObject.
2. Marked-content references own the group of their key; object references own an annotation, the draws of an image
   XObject, or a form's content without MCIDs. The first reference in tree order owns content; later ones share the
   same list but contribute nothing to element aggregates, so a fan-out of references costs no copies.
3. What is left is reported: unreferenced letters, images, and annotations, and references that found nothing (also
   those into annotation appearance streams, which page extraction does not run, a documented limitation).
4. Reverse lookups go through the owning reference first and the parent tree second.

**Diagnostics.** The issues of a page's content (content and font defects, glyphs without Unicode text, limits) are not
lost in the linking: `PdfStructureContent.Issues` holds the text pass's extraction issues plus the image pass's issues
the text pass did not report (the two passes run the same content, so most issues would only repeat, but the text pass
can stop early at its text limit while the image pass runs on, so a later defect is found by the image pass alone; a
limit is the same issue by its name, any other by its kind, message, location, font, and object), and
`PdfLogicalPage.Issues` and `PdfLogicalPage.Statistics` (`UnmappedGlyphCount`) expose them per page. Defects of the
structure tree itself are the document's, in `PdfStructureTree.Issues`, and are not repeated per page.

**Cancellation.** The `Read`, `ReadPage`, and `Link` methods pass their `CancellationToken` down: the tree reader
polls it before the walk and every 256 nodes charged while it walks; `Link` polls it and passes it to the text and image
passes (see *PdfContentInterpreter* for their poll sites); the logical reading polls it between pages. A cancelled call
throws `OperationCanceledException`, with no partial result and no issue.

The following diagram shows how extracted content reaches an element:

```mermaid
flowchart LR
    Letter[Letter or image] -->|innermost sequence| Decide{Artifact or MCID?}
    Decide -->|artifact| Artifact[PdfArtifact]
    Decide -->|MCID in page or form| Key[Key: MCID + stream]
    Decide -->|neither, in a form| Form[Form group]
    Decide -->|neither| Unreferenced[Unreferenced]
    Key --> MCR[First marked-content reference]
    Form --> OBJR[First object reference]
    MCR --> Element[Structure element]
    OBJR --> Element
```

**Logical reading.** `PdfLogicalStructure.Read` reads the tree, then extracts and links every page exactly once, in
page order (not in tree order, which a hostile tree could make alternate between pages), and mirrors the tree as
logical elements, without recursion. Each element's content follows its kids: child elements, and for each reference
the content it owns on its page (one text item with its letters, one item per image, or the annotation). Content owned
by an earlier reference appears only there, so memory grows with references plus content, not their product.
`ReadPage` keeps only the elements with content on the page and their ancestors. Element text is computed on demand:
an element's `/ActualText` replaces its subtree, marked-content replacement spans are written once, `/Alt` and `/E` are
never substituted, nothing is inserted between elements, artifacts never contribute, and the text is cut at
`MaxTextLength`.

**Work bound.** Hostile files repeat structure cheaply; every cost is bounded by a limit or by the size of the file:

| Input | Bound |
| --- | --- |
| Kids, attribute objects, class names, header identifiers | `MaxNodes` (1,048,576) nodes in total |
| Nesting | `MaxDepth` (256) levels; deeper subtrees skipped |
| Cycles and shared elements | each element dictionary read once |
| Role map chains | 32 mappings, memoized per type and namespace |
| Class attributes | read once per class, shared; added once per element however often named |
| Class attribute lookups | standard attributes indexed per class, a fixed cost per attribute object |
| Shared strings and header arrays | read once per object (each header identifier a node) |
| Parent tree | read once, `MaxNodes` entries (root, kid entries, pairs); a cut reported |
| Issues | at most 1,024 kept |
| Page content | the extractors' limits; each letter and image classified once (memoized per sequence) |
| References to one sequence | one shared list; only the first reference contributes to aggregates |
| Artifact `/Attached` arrays | read once per array per page; at most 16 entries, 4 distinct edges kept |
| Element text | cut at the text length limit |
| Logical reading | each page extracted once in page order; items grow with references plus content |

**Usability.** `IsUsable` is true when the tree is present, `/Suspects` is not true, it has at least one element and one
content reference, and it was not truncated. `IsTagged` (present and `/Marked true`) is reported separately and not
required, because some producers omit `/MarkInfo`. Per page, `PdfStructureCoverage.TextCoverage` gives the share of the
page's non-artifact letters that the tree references; a page is usable (`PdfLogicalPage.IsUsable`) when the tree is
usable, its text extraction was not cut short by a limit, that share is at least `MinimumCoverage` (0.9 by default),
and, when the tree has references to the page, at least one of them found content; the whole
(`PdfLogicalStructure.IsUsable`) by the same rule over the pages' summed coverage. The last condition catches pages
without real text (image-only or artifact-only pages, whose coverage is 1) whose references all miss. A consumer falls
back to layout analysis where it is not. The rule is a deliberately simple heuristic; the counts are exposed so callers
can apply their own.
