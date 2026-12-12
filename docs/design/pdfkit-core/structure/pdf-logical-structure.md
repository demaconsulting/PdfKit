### PdfLogicalStructure

![Structure Structure](StructureView.svg)

#### Purpose

The `PdfLogicalStructure` unit gives the logical reading order of a tagged document, or of one page: the structure
elements in tree order, each with its content resolved from the pages (child elements, text, images, and annotations)
in its kids' order, its text by documented rules, and a verdict per page and for the whole on whether the structure is
worth using. It is the API a converter such as DocDown walks to write a tagged document, and the place it decides to
fall back to layout analysis.

Source files: `src/DemaConsulting.PdfKit.Core/Structure/PdfLogicalStructure.cs`, `PdfLogicalElement.cs`,
`PdfLogicalContent.cs`, `PdfLogicalContentKind.cs`, `PdfLogicalPage.cs`, and `PdfLogicalReadingOptions.cs`.

#### Data Model

`PdfLogicalStructure` (public sealed class, created by `Read` and `ReadPage`): `Tree`, `Elements` (the roots), `Pages`,
`Coverage` (the pages' coverages summed), `IsTagged` (the tree's), `IsUsable` (`Tree.IsUsable`, no page truncated,
`Coverage.TextCoverage >= MinimumCoverage`, and `ReferenceCount` 0 or `EmptyReferenceCount < ReferenceCount`), and
`IsTruncated` (the tree, or a page's text extraction, was cut short).

`PdfLogicalElement` (public sealed class, internal constructor): the `PdfStructureElement` and, from it, `Type`,
`StandardType`, `HeadingLevel`, `Depth`, `AlternateDescription`, `ActualText`, and `Language` (effective); `Parent`;
`Children` and `Content` (read-only views of lists filled while building); `PageIndexes` (the distinct pages of its own
content items, ascending, computed once complete); and the text rules (the content's rules with the reading's
`MaxTextLength`).

`PdfLogicalContent` (public sealed class, internal factories): `Kind` (`PdfLogicalContentKind`: `Element`, `Text`,
`Image`, `Annotation`), `Element`, `Letters` and `Text` (of the shared content group; the text is computed once by the
group), `Image`, `Annotation`, `PageIndex` (-1 for elements), and `Source` (the reference).

`PdfLogicalPage` (public sealed class): `PageIndex`, `Coverage`, `IsUsable` (`Tree.IsUsable`, the page's text
extraction not truncated, the page's text
coverage at least `MinimumCoverage`, and, when the page has references, at least one that found content; the internal
`IsCovered` applies the last two to a page or to the summed coverage), `IsTruncated` (the page's text extraction),
`Issues` (the extraction issues of the page's content: `PdfStructureContent.Issues`; structure-tree issues are the
document's, in `Tree.Issues`), `UnmappedGlyphCount` (the page's text extraction's, `PdfPageText.UnmappedGlyphCount`),
and,
only with `IncludeArtifacts`,
`Artifacts`, `UnreferencedLetters`, `UnreferencedImages`, and `UnreferencedAnnotations`.

`PdfLogicalReadingOptions` (public sealed record): `Structure`, `Content`, `MaxTextLength` (16,000,000, at least 0),
`MinimumCoverage` (0.9, from 0 to 1), `IncludeArtifacts` (false), and `Default`.

#### Key Methods

**Read(document, options)** and **ReadPage(page, options)**: run the overloads with `CancellationToken.None`;
**Read(document, cancellationToken)** and **ReadPage(page, cancellationToken)** run them with null options. The
overloads **Read(document, options, cancellationToken)** and **ReadPage(page, options, cancellationToken)** validate
the options, read the tree with the token (`PdfStructureTree.Read(document, options.Structure, cancellationToken)`),
and build, polling the token between pages and passing it to each `Link`:

1. Link each page read with `PdfStructureContent.Link` (with the token), in page order, exactly once (never in the
   tree's order, which a hostile tree could make alternate between pages), and create its `PdfLogicalPage`.
2. Mirror the tree with an explicit stack. A root element, and each element kid, is created when its parent is
   processed, its `Element` item added to the parent's content in kid order; when it comes off the stack its kids are
   read: element kids become items and are pushed; a reference kid whose page was read adds the content it owns on that
   page: an annotation item for an owned annotation, else one text item (when the owned group has letters) followed by
   one image item per image. References that own nothing (another reference owns their content) add nothing, so
   content appears once.
3. `ReadPage` keeps only the elements the page's linked content marks as having content (with their ancestors).

**PdfLogicalElement.GetText()** and **GetText(out isTruncated)**: an explicit stack of elements and text groups in
logical order; an element with `/ActualText` gives it and is not expanded; a text group's letters give their text with
each marked-content replacement span written once (by page and span number) and the unmapped-character text for
unknown letters; nothing is inserted; the text is cut at `MaxTextLength`.

**EnumerateElements()**: depth first, an explicit stack, lazy.

**Hidden glyph counts.** The `PdfLogicalPage` constructor copies `HiddenGlyphCount` and `HiddenGlyphReasonCounts` from
the page's `PdfPageText`, as it does the unmapped glyph count; the structure reading uses the default hidden text
handling, so letters are kept and the counts say how many were hidden.

#### Error Handling

Never throws for malformed structure or content (the tree and the linking report and skip it). Null arguments throw
`ArgumentNullException`; a negative text limit, a minimum coverage outside 0 to 1 (or NaN), and out-of-range structure
options throw `ArgumentOutOfRangeException`; invalid text options throw the extractor's `ArgumentException`; a page that
belongs to no document throws `ArgumentException`; `ObjectDisposedException` and the `PdfFormatException` of a catalog
or page tree that cannot be loaded propagate; `OperationCanceledException` propagates when the token is cancelled
(before the tree is read, while it is read, between pages, or while a page is extracted), with no partial result and no
issue. Reading is not thread-safe (it loads objects); the result may be read from
several threads.

Work is bounded: each page is extracted once within the extractors' limits; the tree is read within its limits; the
logical elements and items grow with the elements, the owning references, and the images, never with references times
content, because content groups are shared and appear once; text is cut at the length limit.

#### Dependencies

- **PdfStructureTree**, **PdfStructureElement**, and **PdfStructureContent** — the tree, its elements, and each page's
  linked content (owned groups, annotations, coverage, artifacts).
- **PdfTextExtractor**, **PdfImageExtractor** (Extraction subsystem) — the letters and images of the items, and the
  extraction options.
- **PdfDocument**, **PdfPage**, **PdfAnnotation** (Document subsystem) and the **Objects subsystem**.

#### Callers

- Applications (DocDown).
