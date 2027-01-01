### PdfStructureContent

![Structure Structure](StructureView.svg)

#### Purpose

The `PdfStructureContent` unit links a structure tree to one page's content: it tells which letters, images, and
annotations each element and content reference refers to, which element each piece of content belongs to, which
content is an artifact, and what the structure misses. It is how a consumer gets from the logical structure to the text
and images to convert, and how it measures whether the structure describes the page.

Source files: `src/DemaConsulting.PdfKit.Core/Structure/PdfStructureContent.cs` (with the internal `ContentGroup`,
`StructureTextRules`, and `StructureTextBuilder`), `PdfStructureContentOptions.cs`, `PdfArtifact.cs`, and
`PdfStructureCoverage.cs`.

#### Data Model

`PdfStructureContent` (public sealed class, created by `Link`): the tree, page, page index, extracted text, images,
annotations, text rules, the tree's references to the page (in tree order), and the results `Artifacts`,
`UnreferencedLetters`, `UnreferencedImages`, `UnreferencedAnnotations`, `EmptyReferences`, `Coverage`, and `Issues`
(`IReadOnlyList<PdfIssue>`: the issues of the page's content). Internal
maps: the `ContentGroup` of each marked-content key (`ContentOwnerKey`), of each form XObject's content without MCIDs
(by object identifier), and owned by each owning reference; the owning reference of each key, of each form or image
XObject, and of each annotation (and the annotation of each owning object reference); the elements with content on the
page; and the memoized classification of each marked-content sequence and the innermost form of each content scope.

`ContentGroup` (internal sealed class): the page index, the letters and drawn images in content order (lists shared by
every reference to the content), and its text, computed once. `StructureTextRules` (internal record struct): the
unmapped-character text, whether marked-content replacement text applies, and the text length limit, from the text
extraction options. `StructureTextBuilder` (internal sealed class): a `StringBuilder` cut at the limit, with the
replacement spans written, by page and span number.

`PdfStructureContentOptions` (public sealed record): `Text` and `Images` extraction options (null for the defaults);
`Default`. The text options' `ContentKinds` apply to the letters that are linked: letters of a kind that is not chosen
are not extracted, so they are in no element and in no `PdfArtifact` (the extractor's kind of a letter and the
artifact's `Type` and `Subtype` agree for the letters of an artifact that has no tagged content inside it).

`PdfArtifact` (public sealed class): `Sequence`, `Type`, `Subtype`, `BoundingBox`, `Attached` (the distinct edges
`/Top`, `/Bottom`, `/Left`, `/Right` among the first 16 entries of `/Attached`, in the order first written, at most 4),
`Letters`, `Images`, and `Text` (computed at creation). The edges of each `/Attached` array are read once per link and
shared by every artifact whose property list names that array (a cache by array identity in the constructor of
`PdfStructureContent`).

`PdfStructureCoverage` (public record struct): the letter, image, reference, and empty reference counts, `TextCoverage`
(referenced over referenced plus unreferenced letters; 1 when both are 0), and `+`. Invariants: letters = referenced +
artifact + unreferenced; images (drawn) likewise.

#### Key Methods

**Link(tree, page, options = null, cancellationToken = default)**: null options mean the defaults; polls the token
before it touches the page, checks that the page is a page of the tree's document (`FindPageIndex` of its dictionary,
and the same document), polls the token, extracts the text with the options and the token (the text pass:
`PdfTextExtractor.Extract(page, options.Text, cancellationToken)`) and the images with an own `PdfImageExtractor` run by
a `PdfContentInterpreter` with the token (the image pass, so that the extractor's `Issues` can be read, and with the
optional content context of `options.Images` when it sets one, as `PdfImageExtractor.Extract` does), polls the token
again, reads the annotations, and links; the constructor keeps the token while it runs and every loop that groups the
content and matches the references polls it, so cancellation throws `OperationCanceledException` at any of these points
and no partial link is returned. **LinkExtracted(tree, page, text, images, annotations, cancellationToken = default)**:
links the caller's results with the default text rules; its `Issues` are those of the given text (no image pass ran). It
has its own name because it does not extract; the token is polled in the grouping and matching.

**CombineIssues(textIssues, imageIssues)** (internal static): the `Issues` of a link. The text pass and the image pass
run the same content, so the text pass's issues already describe every content defect; the result is the text issues
plus the `LimitReached` issues of the image pass whose `LimitName` the text pass did not report (for example
`MaxImages`, which only the image pass can reach). Structure-tree issues are not included: they belong to the document
(`PdfStructureTree.Issues`).

Linking:

1. *Group.* Each letter and drawn image is classified by its marked content: `Classify` walks from the innermost
   sequence outward to the first that is an `/Artifact` or has an MCID in a page or form scope
   (`ContentOwnerKey.Decide`), memoizing every sequence on the way. Artifacts are grouped by where their sequence begins
   (the operation path, since the text and image extractions run the page separately and report different sequence
   objects); keyed content by its key; other content by the innermost form XObject it is in (memoized per scope).
2. *Marked-content references*, in tree order: the key is the MCID with the form's identifier (or stream) for
   `/Stm`, else the MCID alone; a reference whose key has content found content, and the first such reference of a key
   owns it.
3. *Object references*, in tree order: an annotation of the page by identifier or dictionary identity; else the draws
   of the image XObject with that identifier that are not artifacts and not owned through marked content; else the
   form XObject's content without MCIDs. The first reference to an object owns it.
4. *Results.* The elements with content on the page are marked (each found reference's ancestors, stopping at the
   first already marked). Letters and images that are neither artifacts nor owned (by key, by image identifier, or by
   their form) are unreferenced; annotations no reference owns are unreferenced; references that found nothing are
   empty. Artifacts are built in content order (sorted by path), each `/Attached` array read once. The coverage counts
   follow.

**GetLetters / GetImages (reference)**: the shared lists of the reference's key (for marked-content references on this
page) or of the content it owns (object references). **GetAnnotation**: the owned annotation.

**GetLetters / GetImages / GetAnnotations / GetText (element)**: walk the element's subtree with an explicit stack,
visiting only elements with content on the page and references to the page, and use the owning references only, so
content referenced twice is counted once. `GetText` applies the rules: an element with `/ActualText` gives it and its
subtree is skipped; owned letters give their text (unmapped-character text for unknown letters; each marked-content
replacement span once, at its first letter, when the options apply it); nothing is inserted between kids; artifacts
never contribute; the text is cut at the options' `MaxTextLength` and `out isTruncated` says so.

**FindElement(letter | image | annotation)**: the owning reference's parent (by key; for images also by image
identifier; by form), else the tree's parent tree lookup; artifacts give null; annotations by their owning object
reference, else `/StructParent`.

#### Error Handling

Linking never throws for malformed structure or content: references that find nothing are reported as empty, and
unresolvable artifact properties are absent. Null arguments throw `ArgumentNullException`, a page of another document
throws `ArgumentException`, and invalid text options throw the extractor's `ArgumentException` or
`ArgumentOutOfRangeException`; `ObjectDisposedException` propagates; `OperationCanceledException` propagates when the
token is cancelled (not an issue, and no partial link is returned). Not thread-safe (texts are cached on first use).

Work is bounded by the extraction limits and the tree's node limit: grouping costs the letters and images once
(classification memoized per sequence and scope); matching costs the references once each (dictionary lookups); a
fan-out of references to one sequence shares one list; element aggregates cost the subtree and the content returned;
text is cut at the length limit. Artifact properties cost a fixed amount per artifact: `/Type`, `/Subtype`, and `/BBox`
are single values, and `/Attached` is read once per array object and at most 16 entries, stopping when all four edges
are found, so thousands of artifacts sharing one huge `/Attached` array (through one named property list or through
separate inline property lists naming one indirect array) cost no more than small arrays; entries that are not edges
are skipped.

#### Dependencies

- **PdfStructureTree** and **PdfStructureElement** — the tree, its references by page, the classification of content,
  and the parent tree lookups.
- **PdfTextExtractor**, **PdfImageExtractor** (Extraction subsystem) and **PdfContentDevice** (Interpretation
  subsystem) — the letters and images with their marked content, scopes, and locations, the extraction issues of both
  passes (`PdfIssue`), and the cancellation token of the passes; **PdfContentInterpreter** runs the image
  pass.
- **PdfAnnotation**, **PdfPage**, **PdfDocument**, **NameTreeReader** (Document subsystem) and the **Objects
  subsystem**.

#### Callers

- Applications.
- **PdfLogicalStructure** — links each page and reads the owned groups and the elements with content on the page.
