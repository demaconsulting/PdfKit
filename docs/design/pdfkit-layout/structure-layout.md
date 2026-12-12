## StructureLayout

![PdfKitLayout Structure](PdfKitLayoutView.svg)

### Purpose

The `StructureLayout` unit lays out a page from the tagged structure of its document. Producers that tag their
documents state the reading order and the role of each piece of content, which is more reliable than any geometric
inference, so a page whose structure PdfKitCore reports usable is laid out from it: the logical elements with content
on the page become blocks and figures in logical order, carrying their structure types, heading levels, and elements.
The content the structure misses and the artifacts are accounted for so that no letter is lost.

Source files: `src/DemaConsulting.PdfKit.Layout/StructureLayout.cs`, `StructurePage.cs`, and `LayoutSettings.cs`.

### Data Model

`StructureLayout` (internal sealed class) holds the root elements of one logical structure
(`PdfLogicalStructure.Elements`), the analysis settings, and a dictionary (by reference) from each element to the first
and last page index its subtree has content on; elements without content have no entry. An instance is built once per
logical structure and lays out any of its pages.

`LayoutSettings` (internal sealed record) is the validated form of the public layout options shared by both analysis
paths: `Words`, `Lines`, `Blocks`, `Figures`, `ReadingOrder` (the step option records), `IncludeImages`,
`HonorArtifacts`, and `MaxLetters` (at least 1).

`StructurePage` (internal sealed record) is the result for one page: `Items` (numbered, in reading order),
`Decorations` (from the artifacts), `IsTruncated`, and `IsReadingOrderApproximate`.

`StructureRole` (internal nested enum): `Container`, `Block`, `Figure`. Private nested types: `Pending` (an item found
by the walk with its kind, element, letters, and images, before the letters are projected), `PendingKind` (`Block`,
`Figure`, `Image`), `ContainerFrame` (an open container: element, next content position, current run of text), and
`PageBuilder` (the per-page glyph map, the set of glyphs already taken, and the items built so far).

Element roles by standard type (`PdfLogicalElement.StandardType`, after role mapping):

- **Block** (one block of all text on the page under the element): `P`, `H`, `H1`–`Hn` (any heading level), `Title`,
  `Caption`, `Lbl`, `LBody`, `TH`, `TD`, `TOCI`, `BlockQuote`, `Note`, and `FENote`.
- **Figure** (one figure of the element's images and text): `Figure`, `Formula`, and `Form`.
- **Container** (walked through): all other types, and a Block-role element with a block-level child.
Block-level children (which turn a paragraph-like element into a container): headings and `Document`,
`DocumentFragment`, `Part`, `Sect`, `Div`, `Art`, `Aside`, `BlockQuote`, `L`, `LI`, `LBody`, `Table`, `TR`, `THead`,
`TBody`, `TFoot`, `TOC`, `TOCI`, `Index`, `P`, `H`, `Title`, `Caption`, `TH`, `TD`. Inline types (`Span`, `Link`, `Em`,
`Strong`, `Code`, `Quote`, `Reference`, `Note` inside a paragraph, unknown types) and figure-like children do not:
their text stays in the paragraph, and their images become figures after it.

### Key Methods

**StructureLayout(roots, settings)**: lists the elements depth first with an explicit stack (parents before children),
then walks that list backwards so every child's page range is known before its parent's; an element's range is the
union of the page indexes of its own text, image, and annotation content and of its children's ranges. O(e + c) for e
elements and c content items.

**Layout(page, logicalPage)**: the logical page must belong to the page and should be read with
`PdfLogicalReadingOptions.IncludeArtifacts`.

1. *Walk.* Each root is walked in logical order (`WalkTree`). `Visit` skips an element whose subtree range does not
   cover the page; a Block-role element is collected whole (`CollectSubtree`: its text letters and images on the page,
   in logical order, explicit stack) into a pending block followed by one pending image per image; a Figure-role
   element is collected whole into a pending figure; a container is pushed as a frame. A frame reads its content in
   order: text on the page joins its current run; an image on the page ends the run and adds a pending image; a child
   element ends the run and is visited; when the content is exhausted the run is ended and the frame popped.
   Annotations and content of other pages are skipped.
2. *Content order.* The letters of the pending items, of the artifacts, and the unreferenced letters are put into
   content order (`InContentOrder`: by content location path (`PdfContentLocation.GetPath`) element by element, a prefix
   first, then `PdfLetter.IndexInOperation`, then input position; duplicates by reference removed). The first
   `MaxLetters` are kept and projected with `LayoutGlyph.Project`, so their content indexes are comparable with the
   content keys of images (`FigureDetector.ContentKeys`), which are computed once for all drawn images of the page
   (structured and missed), so that images of different figures in the same slot get distinct ranks. The page is
   truncated when the logical page reports a text extraction limit or letters were dropped.
3. *Items.* Each pending item takes the glyphs of its letters that were kept and not yet taken by another item (so
   every glyph lands once). A block groups its glyphs (in content order) with `WordGrouper` and `LineGrouper`, orders
   the lines by the smallest logical position of their glyphs (so a paragraph continued from one column into the next
   reads in logical order), and becomes a `PdfLayoutBlock` with `StructureType` (`StandardType`, or the element's own
   `Type` when it has no standard role), `HeadingLevel`, and `StructureElement`. A figure covers the union of its
   drawn images' display bounds and its glyphs' bounds clipped to the page, takes its first drawn image, the element's
   alternate description, the text of its lines, and their letters, and is keyed by the earliest of its letters and
   images in content order; without letters and drawn images (or with images left out) it is dropped. An image under
   another element becomes such a figure of that element.
4. *Missed content.* The unreferenced letters (and, when artifacts are not honored, the artifact letters) are segmented
   into blocks by `WordGrouper`, `LineGrouper`, and `BlockSegmenter`; the unreferenced images (and the artifact images
   when artifacts are not honored) go through `FigureDetector.Detect` against all text blocks of the page (only when
   images are included and the page has a finite positive display area); the resulting blocks and figures are ordered
   by `ReadingOrderDetector.Order` and appended after the structured items.
5. *Decorations.* When artifacts are honored, `HeaderFooterDetector.Artifacts` turns the artifact glyphs into one
   decoration per artifact sequence. Finally `PdfLayoutItem.Number` numbers the items in their final order.

**RoleOf(element)**, **TypeOf(element)**, **InContentOrder(letters)**, **ComparePaths(first, second)**, and
**HasArea(page)** are internal helpers used by the steps above and by the analyzer (`HasArea` guards figure detection
against degenerate page boxes).

Complexity: the walk visits only elements whose subtree reaches the page; collecting and sorting the page's letters is
O(n log n); grouping and ordering are the bounded geometric units. Memory is O(e) per structure plus O(n) per page.

### Error Handling

`ArgumentNullException` for null roots, root entries, settings, page, or logical page; `ArgumentException` when the
logical page's index is not the page's index. Content defects never throw: missing images, images without display
bounds, and letters beyond the limit are skipped; elements without content on the page give no item. Exceptions of
the geometric units (invalid options) cannot occur because the settings are validated by the analyzer.

**Cancellation.** The constructor and `Layout` take an optional `CancellationToken` (default none): the constructor
polls it before its work and every 256 elements while it lists the elements and computes the page ranges; `Layout`
polls it before its work, every 256 steps of the structure walk, and before each pending item it builds, and passes it
to the projection, grouping, segmentation, figure, reading order, and artifact units. `OperationCanceledException`
propagates unchanged. The constructor also records the pages each indirect element object has content of its own on
(`PagesOf(objectId)`, empty for an unknown or empty element), which the analyzer uses to attribute structure tree
issues to pages, and `Layout` reports in `StructurePage.IsLetterLimitReached` that the letter limit cut the page, which
the analyzer turns into a limit issue.

### Dependencies

- **LayoutGeometry** — `LayoutGlyph.Project` (content indexes, artifact sequences), `LayoutGeometry.Union`,
  `LayoutGlyph` display bounds.
- **WordGrouper**, **LineGrouper** — words and lines of each structured item and of the missed content.
- **BlockSegmenter** — `PdfLayoutBlock`, `PdfLayoutItem.Number`, `LayoutContentKey`, and the segmentation of missed
  content.
- **FigureDetector** — `PdfLayoutFigure`, `ContentKeys`, and `Detect` for missed images.
- **ReadingOrderDetector** — the order of the missed content.
- **HeaderFooterDetector** — `Artifacts` for the decorations.
- **PdfKitCore** — `PdfLogicalElement`, `PdfLogicalContent`, `PdfLogicalPage` (PdfLogicalStructure); `PdfArtifact`
  (PdfStructureContent); `PdfLetter` (PdfTextExtractor); `PdfPageImage` (PdfImageExtractor); `PdfContentLocation`
  (PdfContentDevice); `PdfPage` display transformation and size; `PdfName`.
- Tests: tagged pages are built with the PdfKitCore document, content builder (marked content with MCIDs and
  artifacts), and object model (structure elements added with an adapted structure builder), and read with
  `PdfLogicalStructure`.

### Callers

- The PdfLayoutAnalyzer unit builds one instance per logical structure and lays out each page whose structure verdict
  is usable.
