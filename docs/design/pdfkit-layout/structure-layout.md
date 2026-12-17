## StructureLayout

![PdfKitLayout Structure](PdfKitLayoutView.svg)

### Purpose

The `StructureLayout` unit lays out a page from the tagged structure of its document. Producers that tag their
documents state the reading order and the role of each piece of content, which is more reliable than any geometric
inference, so a page whose structure PdfKitCore reports usable is laid out from it: the logical elements with content
on the page become blocks and figures in logical order, carrying their structure types, heading levels, and elements.
The content the structure misses and the artifacts are accounted for so that no letter is lost.

Source files: `src/DemaConsulting.PdfKit.Layout/StructureLayout.cs`, `StructureRegions.cs`, `StructurePage.cs`,
`LayoutSettings.cs`, and the region result types `PdfLayoutRegion.cs`, `PdfLayoutRegionKind.cs`, `PdfLayoutTable.cs`,
`PdfLayoutTableRow.cs`, `PdfLayoutTableCell.cs`, `PdfLayoutList.cs`, and `PdfLayoutListItem.cs`.

### Data Model

`StructureLayout` (internal sealed class) holds the root elements of one logical structure
(`PdfLogicalStructure.Elements`), the analysis settings, and a dictionary (by reference) from each element to the first
and last page index its subtree has content on; elements without content have no entry. An instance is built once per
logical structure and lays out any of its pages.

`LayoutSettings` (internal sealed record) is the validated form of the public layout options shared by both analysis
paths: `Words`, `Lines`, `Blocks`, `Figures`, `ReadingOrder` (the step option records), `IncludeImages`,
`HonorArtifacts`, `MaxLetters` (at least 1), and `StructuredRegions` (default true).

`StructurePage` (internal sealed record) is the result for one page: `Items` (numbered, in reading order),
`Decorations` (from the artifacts), `IsTruncated`, `IsReadingOrderApproximate`, and `Regions` (the outermost tables and
lists in reading order).

The region result types are public immutable classes: `PdfLayoutRegion` (abstract; `Kind`, `StructureElement`,
`StructureElementId`, `StructurePath`, `DisplayBounds`, `FirstItemIndex`, `FirstPageIndex`, `LastPageIndex`,
`ContentItems`) with `PdfLayoutTable` (`Rows`, `RowCount`, `ColumnCount`, `CaptionBlocks`, `CaptionText`,
`CaptionSource`, `Summary`, `FindCellById`) of `PdfLayoutTableRow` (`Index`, `Section`, `IsHeader`, `Cells`,
`DisplayBounds`) of `PdfLayoutTableCell` (`Column`, `RowSpan`, `ColSpan`, `IsHeaderCell`, `IsInHead`, `IsHeader`,
`Scope`, `Id`, `HeaderIds`, `Items`, `Blocks`, `Text` (joined from the blocks' cleaned text when read), `Regions`,
`DisplayBounds`), and `PdfLayoutList` (`ListNumbering`, `ListItems`, `ItemCount`) of `PdfLayoutListItem` (`Index`,
`LabelBlocks`, `LabelText`, `BodyItems`, `BodyBlocks`, `BodyText` (both joined from the blocks' cleaned text when read),
`Regions`, `DisplayBounds`). Every region also reports `Source` (`PdfLayoutSource.Structure` here, confidence 1.0) and
`Confidence`; the `StructureElement` of regions, rows, cells, and list items is nullable because the GeometricRegions
unit (see *GeometricRegions*) builds the same types for regions detected by geometry, which have no element. Regions are
a collection next to the items, not item kinds: the items, `Blocks`, and `GetText` of a page are unchanged, which is the
compatibility decision (an additional `Kind` among the items would break consumers that switch on it; the option
`StructuredRegions` only saves the work).

`StructureRole` (internal nested enum): `Container`, `Block`, `Figure`. Private nested types: `Pending` (an item found
by the walk with its kind, element, letters, and images, before the letters are projected), `PendingKind` (`Block`,
`Figure`, `Image`), `ContainerFrame` (an open container: element, next content position, current run of text), and
`PageBuilder` (the per-page glyph map, the set of glyphs already taken, and the items built so far).

Element roles by standard type (`PdfLogicalElement.StandardType`, after role mapping):

- **Block** (one block of all text on the page under the element): `P`, `H`, `H1`–`Hn` (any heading level), `Title`,
  `Caption`, `Lbl`, `LBody`, `TH`, `TD`, `TOCI`, `BlockQuote`, `Note`, and `FENote`.
- **Figure** (one figure of the element's images and text): `Figure`, `Formula`, and `Form`; the text of the element's
  direct `Caption` children is not collected into the figure but laid out as blocks of its own beside it (before the
  figure when the caption is the element's first content on the page, after it otherwise), and
  `FigureCaptions.Assign` (see FigureDetector) ties them to the figure after the page's regions are built.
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
6. *Regions.* `StructureRegions` groups the numbered items into tables and lists (see below) and
   `StructurePage.Regions` carries the outermost ones in reading order. When `LayoutSettings.StructuredRegions` is
   off the regions are not reported, and they are built only for a page with figures, so `FigureCaptions.Assign`
   still excludes the blocks of tables and lists from the caption candidates.

**StructureRegions(ranges, pageIndex, items, token).Build(roots)** (`StructureRegions.cs`, one instance per page).
An index maps each structure element to its items (every item carries its element). `FindRegions` walks the elements
with an explicit stack in logical order, skipping those whose subtree does not reach the page, and builds a region at
each `Table` or `L` it reaches without descending into it (`Collect` gathers the items of a subtree the same way, in
reading-index order, optionally leaving out nested regions and named subtrees such as a label).

- *Table.* The rows of the whole table are its `TR` children and the `TR` children of its `THead`, `TBody`, and `TFoot`
  children, in order, with the section; `Caption` children give the caption blocks. A grid is computed over all rows
  (not only those on the page) with a per-column count of rows still occupied by a row span: a cell is placed at the
  next free column, its column span (cut at 1,024 columns) occupies the columns for its row span, and at the end of each
  row every count falls by one, so `Column` is right for rows on any page and `ColumnCount` is the right edge.
  `RowSpan`, `ColSpan`, `/Scope`, `/ID`, and `/Headers` are read by PdfKitCore's `PdfStructureElement` from the
  element's own table attributes and its classes (`/A` and `/C`). Only rows whose subtree has content on the page are
  built; a row's cells are all its `TH`/`TD` children, those without content on the page with no items. A cell's items
  are those of its subtree without nested regions; the regions inside it are `FindRegions` of its children at the next
  level. A row whose whole subtree has no content on any page is placed in the grid (its cells still occupy columns) but
  is neither counted in `RowCount` nor numbered: `RowCount` is the number of rows with content, and `Index` is a row's
  position among them.
- *List.* The items of the whole list are its `LI` children and `L` children (an `L` written directly in an `L` becomes
  an item of its own with no label and no body). For an `LI`: the label blocks are those of its `Lbl` children, the body
  items those of the rest of the item (its `LBody`, or the item's own content when it has none) without nested regions,
  and the nested regions are `FindRegions` of its children. Only items with something on the page are built.
- *Common.* A region is built only when it has items on the page (`ContentItems`, all items under the element, nested
  regions included, in reading order); `FirstItemIndex` is the smallest reading index, `DisplayBounds` the union of the
  items' bounds, `StructureElementId` the element's object identifier and `StructurePath` the indexes from the root, and
  `FirstPageIndex`/`LastPageIndex` the element's page range, so the parts of a table on several pages carry the same
  identity. Nesting is cut at `MaxNesting` (8) levels: deeper tables and lists are plain content of the region above, so
  the only recursion (a region inside a cell inside a region) is bounded. All walks poll the token every 256 elements.
  Tables detected from geometry (no tags) are out of scope: untagged pages have no regions.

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
