## GeometricRegions

![PdfKitLayout Structure](PdfKitLayoutView.svg)

### Purpose

The `GeometricRegions` unit finds the tables and lists of a page that no structure declares and reports them as the
`PdfLayoutTable` and `PdfLayoutList` regions the tagged structure already produces, with a `Source` and a `Confidence`.
It is an opt-in extension of the geometry path (`PdfLayoutOptions.RegionDetection`): most real-world PDFs are untagged,
and their tables flatten into words and their lists into lines. Prior art for the approach (not copied): the lattice
(ruled) and stream (whitespace) methods of PDF table extraction tools such as pdfplumber and Camelot, and the
unsupervised document structure analysis of Klampfl et al. (2014) that the other layout units already follow. Nothing is
rasterized: the unit reads the page's path events, words, and lines only.

Source files: `src/DemaConsulting.PdfKit.Layout/RulingCollector.cs`, `RuledTableDetector.cs`, `LineRow` (in
`RegionPlans.cs`), `WhitespaceTableDetector.cs`, `ListDetector.cs`, `GeometricRegions.cs`, `RegionAssembly.cs`,
`RegionPlans.cs`, `PdfGeometricRegionOptions.cs`, and `PdfLayoutRegionDetection.cs`.

### Data Model

**Options.** `PdfLayoutOptions.RegionDetection` (`PdfLayoutRegionDetection`: `Tagged` (default; only the tagged
structure), `TaggedThenGeometric`, `Geometric`) and `PdfLayoutOptions.GeometricRegions` (`PdfGeometricRegionOptions`,
`Default`). Geometric detection runs on the pages laid out by geometry only; `Geometric` also suppresses the tagged
regions (the effective `LayoutSettings.StructuredRegions` is `StructuredRegions && RegionDetection != Geometric`).
Distances are ratios of the page's body font size (the letter-weighted mode of the word sizes):

| Option | Default | Range | Meaning |
| --- | --- | --- | --- |
| `DetectRuledTables`, `DetectWhitespaceTables`, `DetectLists` | true | | Switch each detection |
| `JoinTablesAcrossPages` | true | | Join tables that continue on the next analyzed page |
| `RulingToleranceRatio` | 0.2 | > 0 | Snapping tolerance of rulings (2 points at 10-point text) |
| `MaxRulingThicknessRatio` | 0.3 | > 0 | Thickest filled rectangle that is a ruling |
| `MinRulingLengthRatio` | 1.0 | > 0 | Shortest ruling |
| `MaxRulings` | 5 000 | >= 1 | Ruling candidates read per page |
| `MaxGridCells` | 20 000 | >= 1 | Cells of one ruled grid |
| `MinRuledRows`, `MinRuledColumns` | 2, 2 | >= 1 | Fewest rows and columns of a ruled table |
| `MinRuledFraction` | 0.5 | (0, 1] | Smallest part of the cell edges that must be drawn |
| `WhitespaceMinRows` | 3 | >= 2 | Fewest rows of a whitespace table |
| `WhitespaceMinColumns` | 3 | >= 2 | Fewest columns (that many minus one whitespace channels) |
| `MaxCellWords` | 6 | >= 1 | Most words of a cell |
| `MaxMeanCellWords` | 3.0 | >= 1 | Largest mean words per cell |
| `MaxRowSpacingRatio` | 2.5 | > 0 | Largest baseline distance of consecutive rows |
| `MaxRowSpacingVariation` | 1.75 | >= 1 | Largest ratio of a row spacing to the median spacing |
| `AlignmentToleranceRatio` | 0.5 | > 0 | Largest difference of aligned edges (also list labels, joined columns) |
| `MinAlignedFraction` | 0.75 | (0, 1] | Smallest part of a column's cells that share an edge |
| `MinListItems` | 2 | >= 2 | Fewest items of a list (one more for hyphen, dash, and asterisk markers) |
| `MaxListLineSpacingRatio` | 2.0 | > 0 | Largest baseline distance inside an item |
| `MaxListItemSpacingRatio` | 3.0 | > 0 | Largest baseline distance between items |

Rationale of the defaults: the defaults are conservative because a body paragraph taken for a table costs a reader more
than a table taken for a paragraph. A whitespace table needs three rows and three columns (two columns are
indistinguishable from a two-column text or a term and its definition), cells of at most six words and three on average
(running text in narrow columns has five to eight words per line and far more on average), evenly spaced rows (a table's
rows are, a text block's paragraphs are not), and an edge shared by three quarters of a column (a column header may
differ).

**Region model additions** (`PdfLayoutRegion`): `Source` (`PdfLayoutSource`: `Structure`, `Geometry`) and
`Confidence` (1.0 for tagged), `StructureElement` nullable (null for geometric regions, rows, cells, and list items),
`StructurePath` (`geometric/{page}/{n}` for a geometric region, `n` the position among the geometric regions of the page
in reading order), and `FirstPageIndex`, `LastPageIndex`, `RowCount`, `ColumnCount`, `StructurePath`, and
`PdfLayoutTableRow.Index` settable internally for the join.

**Internal types.** `Ruling` (display-space position, start, end, thickness, filled flag) and `PageRulings` (horizontal,
vertical, truncated flag, page width and height); `RuledCell`, `RuledTable`, and `RuledResult`; `LineRow` (the upright
lines of one baseline, left to right); `RegionPlan` with `TablePlan` (`RowPlan`, `CellPlan`) and `ListPlan`
(`ItemPlan`), the regions before their blocks have reading indexes; `RegionScan` (plans and consumed lines); and
`GeometricLayout` (all blocks, the plans, and the name of the limit reached).

### Key Methods

**RulingCollector.Collect(page, limit, optionalContent, token, maxFilledThickness)**: runs the page through the
PdfKitCore content interpreter (operations not reported) with a `PdfContentDevice` that handles `PaintPath`. Paths in
optional content that is off and paths with an empty clip are skipped. Points are mapped to display space. A stroked
`LineTo` or `ClosePath` segment whose end points differ across the axis by at most 0.25 point is a horizontal or
vertical ruling (thickness = line width scaled by the transformations; width 0 counts 0.5); the four edges of a stroked
`Rectangle` segment are rulings (a rotated or sheared rectangle is ignored); a filled-only rectangle no thicker than
`maxFilledThickness` and at least twice as long as thick is a ruling of its short side's thickness. The analyzer passes
`MaxRulingThicknessRatio` times the body font size, so the option alone decides which filled rectangles are rulings (the
default of the parameter is 6 points, for callers that give none). At most `limit` candidates are kept: the next one
sets the truncated flag and `RequestStop` ends the run. O(path segments).

**RuledTableDetector.Detect(rulings, words, bodySize, options, token)**:

1. `Snap` each direction: drop rulings shorter than `MinRulingLengthRatio` and filled rectangles thicker than
   `MaxRulingThicknessRatio` (times the body size); sort by position; chain rulings whose positions differ by at most
   the tolerance (`RulingToleranceRatio` times the body size) into line clusters; merge the segments of a cluster that
   touch or overlap within the tolerance, placing the segment at the mean position.
2. `Components`: a disjoint-set forest over the segments; each horizontal segment is tested against the vertical
   segments whose position lies in its range (binary search over the sorted positions), connecting those that cross
   within the tolerance. At most `MaxIntersectionTests` (2 000 000) pairs are tested per page; beyond that the
   connecting stops and the limit `RulingIntersections` is reported.
3. For each connected set make a `Grid`: the grid lines are the clustered positions of its vertical and horizontal
   segments; fewer than `MinRuledRows` rows or `MinRuledColumns` columns, or more than `MaxGridCells` cells, is no grid
   (the last is reported as the limit `MaxGridCells`). An edge between two neighboring cells is drawn when a segment of
   the grid line covers it within twice the tolerance (`MarkEdges`, one pass over the segments). A grid of at most four
   cells whose width and height are at least 80 percent of the page's (`PageRulings.PageWidth` and `PageHeight`, set by
   the collector) is a page border with a cross (`Grid.IsPageFrame`) and is dropped. The sets with the most segments are
   made into grids first, and at most 64 grids (`MaxTables`) are made: when another grid is left out the limit
   `MaxTables` is reported.
4. `TakeWords`: each word goes to the smallest grid that contains its center (display bounds), in the cell found by
   binary search; a grid that is not a table (step 5) gives its words to the next larger grid that contains them, and
   the grids are tried again until every grid left is a table; O(words x grids) per round, at most one round per grid.
5. `Grid.ToTable`: the cells are merged (`MergeCells`): a cell extends over the empty, unowned neighbors to its right
   while the vertical edge between them is not drawn, then over whole empty rows below while the horizontal edge above
   each is not drawn and no vertical edge inside the span is drawn; a neighbor with words is never taken, so a grid with
   column rulings and no row rulings keeps its rows. The grid is a table when at least two cells have words and at least
   `MinRuledFraction` of the edges are drawn; its confidence is `min(0.95, 0.5 + 0.3 x drawn fraction + 0.2 x filled
   cells / cells)`. The words of a rejected grid go back to the other detections.

**WhitespaceTableDetector.Detect(rows, options, token)**: `LineRow.Build` groups the upright lines by baseline (a line
joins the row when its baseline differs from the row's first line by at most 0.35 x the size; rotated lines are left to
the block segmentation). A row is a candidate when it has at least two lines, each with one to `MaxCellWords` words. A
run is a series of candidate rows whose baselines are at most `MaxRowSpacingRatio` x size apart; it is cut where a
spacing is above `MaxRowSpacingVariation` x the median spacing, and a part with at least `WhitespaceMinRows` rows is
built (`Build`), or built again without its first row, its last row, or both when it does not qualify. `Columns`: the
horizontal extents of all lines are united (sorted sweep); a gap of at least 0.75 x the size between two unions is a
whitespace channel that no line of any row crosses; the unions are the columns, at least `WhitespaceMinColumns` of them.
`Place` puts each line in the column that holds its center and rejects a row with two lines in one column. `Measure`
rejects the part when the mean words per cell is above `MaxMeanCellWords`, when at least 30 percent of the cells of two
or more words start with a lowercase letter (running text, as the lines of a sentence do; `LooksLikeProse`), when a
column has cells in fewer than half
the rows, or when in a column fewer than `MinAlignedFraction` of the lines are within `AlignmentToleranceRatio` x size
of the median left edge, of the median right edge, or of the median center. A cell is the block of its line. The
confidence is
`min(0.8, 0.3 + 0.25 x alignment + 0.15 x min(1, (rows - minimum rows) / 5) + 0.1 x numeric columns / columns + 0.1 x cells / grid)`,
where alignment is the mean over the columns of the best aligned fraction and a numeric column has at least three
quarters numbers (a regular expression) and as many right-aligned cells as `MinAlignedFraction` asks. Linear in the
lines of a run.

**ListDetector.Detect(rows, lineOptions, options, token)**: a row starts an item when its first non-blank word is a
label and the row has either one line with more words after the label or two lines of which the first is the label
alone. A label is one bullet glyph (the unambiguous
`U+2022 U+25E6 U+25AA U+25AB U+25A0 U+25A1 U+25CF U+25CB U+2023 U+2043 U+2219 U+00B7 U+2020` and the private use area,
and the ambiguous hyphen-minus, en dash, em dash, and asterisk) or an enumerator `(`?`d{1,3}` or `[a-z]` or `[A-Z]` or
two to six roman numeral letters`)`?`.` or `)`; `1.2` is a heading and not a label, and a number followed by the name of
a month (English, and German, French, Spanish, Italian, Dutch, or Portuguese when the runtime has culture data; full or
abbreviated: `12. March`) is a date and not a label (`IsMonth`). `Collect`
follows the rows: a row that starts an item of a compatible kind (equal, or letters of one case) whose label is within
`AlignmentToleranceRatio` x size of the first label and at most `MaxListItemSpacingRatio` x size below the previous row
adds an item; a single-line row at most `MaxListLineSpacingRatio` x size below the previous row whose left edge is
within the tolerance of the item's body start (the hanging indent) is a continuation line; anything else ends the list.
A list needs `MinListItems` items, one more for an ambiguous marker. Each item becomes a label block (the label word as
a line of its own) and one body block (the rest of the first line, the second line of a row with a standalone label, and
the continuation lines), built with `LineGrouper.Build`. The numbering is `Decimal`, `LowerAlpha`, `UpperAlpha`,
`LowerRoman`, `UpperRoman`, `Disc`, `Circle`, `Square`, or `Unordered` (from the first item and, for letters, from
whether a multi-letter numeral occurs). The confidence is
`min(0.9, 0.5 + 0.2 (labels regular: the same bullet, numbers counting up by one) + 0.15 (bodies start at one indent) + 0.1 (three or more items) - 0.1 (ambiguous marker))`.
Linear in the rows.

**GeometricRegions.Detect(words, readRulings, settings, token)**: the order of the detections. The body size is the
weighted mode of the words' font sizes; when ruled tables are on, `readRulings(bodySize)` runs the ruling collection
with the thickness limit `MaxRulingThicknessRatio` times that size (the page's content is read only then). Ruled tables
take the words inside their grids, and each ruled cell's words are grouped into lines and blocks of their own
(`LineGrouper.Group`, `BlockSegmenter.Segment`); the remaining words become lines; whitespace tables take rows of those
lines; lists take rows of the lines left; the lines nothing took are segmented as without the option; all blocks are
ordered as the segmentation orders them (`BlockSegmenter.Order`). A page without a region therefore has exactly the
blocks of the page without the option. The limit reached, if any, is returned and reported by the analyzer as a
`LimitReached` issue (`LayoutIssues. RegionLimit`) that names it.

**RegionAssembly.Apply(plans, ordered, pageIndex)**: called by the analyzer after the reading order. A plan keeps the
blocks still among the items (header and footer detection may have taken some out), drops rows and items left empty (a
list item whose label is gone is dropped, its body staying a block), and is dropped when nothing is left. Each region is
placed where its first block is read: the items are rebuilt with its blocks consecutive (row by row, cell by cell, block
by block; label then body, item by item) and numbered again with `PdfLayoutItem.Number`. The regions are built after the
numbering so that `FirstItemIndex` is final. A table's first row is a header row (cells `IsHeaderCell`) when all its
blocks are bold and those of the second row are not.

**RegionAssembly.JoinTables(pages, options, token)**: for the analyzed pages in page order, the first region of a page
that is a geometric table whose first item is the page's first item (head) and the last region that is a geometric table
whose last item is the page's last item (tail) are found. A chain of tails continues with the head of the next page
(consecutive page indexes) when `ColumnCount` is equal and at least two columns, over the extents of their content,
share a left, right, or center edge within `AlignmentToleranceRatio` x the body size. The parts of a chain are joined
(`PdfLayoutTable.Join`): rows are numbered through the pages, `RowCount` is the sum, `FirstPageIndex` and
`LastPageIndex` span the chain, and the `StructurePath` is the first part's. Header rows repeated on the later page are
rows of their own; a heading, a caption, or a footer that stays in the body keeps the parts apart. Pages analyzed alone
are never joined.

**Figure and table captions and paragraph continuation**: `FigureCaptions.Assign` is given the regions of the page, so
their blocks are not caption candidates, and it also gives each geometric table without a caption its caption (see
*Captions* in the *FigureDetector* design: the same rule with a table label, resolved together with the figures so that
a block is never the caption of both). `BlockContinuation` does not treat a block of a geometric region as a body
paragraph.

**Regions are flat**: the detections run on the page's lines and never inside a region they already built, so a list
inside a table cell and a table inside a list item are not reported as nested regions (the lines of the first stay in
the cell's block; `Regions` of a geometric cell or item is empty). Nested regions exist only for tagged pages.

### Error Handling

Content defects never throw: a path that is not a line is ignored, an interpreter issue of the path pass is dropped (the
text extraction reports the content's issues), and a page without rulings simply has no ruled table. Invalid options
throw `ArgumentOutOfRangeException` naming the option (`PdfGeometricRegionOptions.Validate`; an undefined
`RegionDetection` too) and a null `GeometricRegions` throws `ArgumentNullException`. Limits (`MaxRulings`,
`RulingIntersections`, `MaxTables`, `MaxGridCells`) are reported as `LimitReached` issues of severity information on the
page. `OperationCanceledException` propagates unchanged.

**Cancellation.** The interpreter polls the token while the paths are read, `RuledTableDetector` polls every 256
segments and words and for every grid, and the whitespace and list detections poll every 256 rows.

### Dependencies

- **LayoutGeometry** — `LayoutGeometry` statistics (`Median`, `WeightedMode`), polling and option checks, and
  `PdfLayoutWord`, `PdfLayoutLine`, and `PdfLayoutBlock` with their frames and bounds.
- **WordGrouper**, **LineGrouper**, **BlockSegmenter** — the words are its input; the lines and blocks of cells and
  items are built with `LineGrouper.Group` and `Build` and `BlockSegmenter.Segment` and `Order`.
- **FigureDetector** — `FigureCaptions` takes the regions to leave their blocks out of the caption candidates.
- **StructureLayout** — the public region model (`PdfLayoutRegion`, `PdfLayoutTable`, `PdfLayoutList` and their rows,
  cells, and items) is shared; the unit adds the geometric constructors.
- **PdfKitCore** — `PdfContentDevice` and `PdfContentInterpreter` with `PdfPathEvent`, `PdfPath`, `PdfGraphicsState`,
  and `PdfInterpreterOptions` (PdfContentDevice); `PdfPage.DisplayTransform` (PdfPage); `PdfOptionalContentContext`.
- Tests: the PdfKitCore document and content builder (lines, rectangles, text) build the pages; text and paths are read
  by the real extractor and interpreter.

### Callers

- The analyzer unit of PdfKitLayout reads the rulings of each geometry page when ruled tables are on, calls `Detect`
  instead of the plain grouping, applies the regions after the reading order, joins the tables of the analyzed pages,
  and reports the limit issues.
