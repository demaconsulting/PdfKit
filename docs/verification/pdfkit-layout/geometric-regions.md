## GeometricRegions

### Verification Approach

`GeometricRegions` is verified with unit tests in `RuledTableDetectorTests.cs` (the ruling collector and the ruled
tables), `WhitespaceTableDetectorTests.cs` (the rows of lines and the whitespace tables), `ListDetectorTests.cs`, and
`RegionAssemblyTests.cs` (the order of the items, the join across pages, the captions), and with system tests in
`PdfKitLayoutTests.GeometricRegions.cs` (the default, the modes, the options). The pages are synthetic documents built
with the PdfKitCore content builder (stroked lines, stroked and filled rectangles, text) and saved and reopened, so the
paths and letters come from the real interpreter and text extractor; the words, lines, and blocks come from the
WordGrouper, LineGrouper, and BlockSegmenter units, all documented dependencies. The ruled detection is also tested on
rulings stated directly. Nothing is mocked.

### Test Environment

N/A - standard test environment; the synthetic pages are built in memory.

### Acceptance Criteria

- All unit and system tests pass with zero failures on every target framework.
- Ruling lines (stroked lines, stroked rectangles, thin filled rectangles) are collected in display space; curves,
  slanted lines, and large filled rectangles are not; candidates beyond the limit are dropped and flagged.
- A ruled grid is one table with rows, cells, texts, and a confidence below 1, whether it is drawn with lines,
  rectangles, or bars; a box, a divided box, and a grid with one filled cell are not tables.
- A cell with no drawn edge to an empty neighbor spans it; rows without content are skipped; a bold first row is the
  header.
- Short texts in aligned columns (three rows, three columns) are a whitespace table; two columns or two rows, body text
  in columns, ragged columns, and uneven row spacing are not (or are split).
- Lines that start with bullets or enumerators at one edge with a hanging indent are a list with labels, bodies, and the
  numbering; one item, numbered headings, misaligned continuation lines, and two hyphen lines are not.
- The blocks of a region are consecutive in reading order; a table at the foot of a page and one at the head of the next
  with the same columns are one table; other pairs, pages analyzed alone, and a disabled join are not joined.
- A figure never takes a block of a region as its caption; no block of a region continues a paragraph.
- Limits are reported by name; a dense page is bounded; invalid options are rejected naming the option; a cancelled
  token stops the work.
- By default nothing changes, tagged regions keep source tagged and confidence 1, and the modes treat tagged and
  untagged pages as documented.

### Test Scenarios

**RulingCollector_Collect_RectangleStrokeAndBar_DisplaySpaceRulings**: a stroked rectangle 2 points wide, a 1-point-high
filled bar, and a large filled rectangle give two horizontal and two vertical stroked edges of thickness 2, one filled
bar with its extent and thickness, and no ruling for the large fill; the bar's position is in display space. This
scenario is tested by `RulingCollector_Collect_RectangleStrokeAndBar_DisplaySpaceRulings`.

**RulingCollector_Collect_BeyondLimit_Truncated**: 50 horizontal lines give 50 rulings and no flag with a limit of 1
000, and 10 rulings and the flag with a limit of 10. This scenario is tested by
`RulingCollector_Collect_BeyondLimit_Truncated`.

**RuledTableDetector_Detect_ThickBarsWithLargeFont_RatioDecidesThickness**: a 3 by 3 grid drawn with filled bars 8 points
thick and 30-point text is the one table of 3 rows and 3 columns with the default `MaxRulingThicknessRatio` (0.3, 9
points) and no region when the ratio is 0.2 (6 points). This scenario is tested by
`RuledTableDetector_Detect_ThickBarsWithLargeFont_RatioDecidesThickness`.

**RuledTableDetector_Detect_TicksAndSlantedLines_Ignored**: a 3 by 3 grid with a slanted line across it, a curve, and
short ticks beside it is the one table of 3 rows and 3 columns. This scenario is tested by
`RuledTableDetector_Detect_TicksAndSlantedLines_Ignored`.

**RuledTableDetector_Detect_StrokedLines_TableWithRowsAndCells**: a paragraph, a ruled 3 by 3 grid with texts, and a
paragraph give one geometric table with source geometric, a confidence in 0.5 to 0.95, no structure element, the path
`geometric/0/0`, three rows of three cells with the texts, the row indexes 0 to 2, and cell columns 0 to 2; the page has
eleven items, the nine cell blocks consecutive at reading indexes 1 to 9 between the paragraphs, and `GetRegionOf` gives
the table for a cell block and nothing for a paragraph. This scenario is tested by
`RuledTableDetector_Detect_StrokedLines_TableWithRowsAndCells`.

**RuledTableDetector_Detect_RectanglesAndBars_SameTable**: the same grid drawn as nine stroked rectangles (every shared
edge twice) and as thin filled bars is the same table. This scenario is tested by
`RuledTableDetector_Detect_RectanglesAndBars_SameTable`.

**RuledTableDetector_Detect_BoxesAndEmptyGrids_NoTable**: a box with text, a box with one divider, and a grid with text
in one cell give no region and ordinary blocks. This scenario is tested by
`RuledTableDetector_Detect_BoxesAndEmptyGrids_NoTable`.

**RuledTableDetector_Detect_RejectedNestedGrid_WordsStayInOuterTable**: a ruled grid whose first cell holds a small 2x2
box with text in one cell of the box is one table of the outer grid, and the first cell holds the word of the box and
its own text. This scenario is tested by `RuledTableDetector_Detect_RejectedNestedGrid_WordsStayInOuterTable`.

**RuledTableDetector_Detect_PageBorderWithCross_NoTable**: a border that spans at least 80 percent of the page width
and height with one interior vertical and one horizontal rule and text in two cells gives no region, while a small
box of the same shape and texts is a table. This scenario is tested by
`RuledTableDetector_Detect_PageBorderWithCross_NoTable`.

**RuledTableDetector_Detect_MissingRuling_HeaderSpansEmptyColumns**: a header row without vertical rulings inside it
above two ruled rows gives a header cell with a column span of 3 and rows of three cells. This scenario is tested by
`RuledTableDetector_Detect_MissingRuling_HeaderSpansEmptyColumns`.

**RuledTableDetector_Detect_EmptyRowAndCells_RowSkippedCellsKept**: a grid whose second row is empty and whose last row
has an empty cell gives two rows, the last with three cells of which the middle has no items and no bounds. This
scenario is tested by `RuledTableDetector_Detect_EmptyRowAndCells_RowSkippedCellsKept`.

**RuledTableDetector_Detect_BoldFirstRow_HeaderRow**: a grid whose first row is bold has a header first row of header
cells and a body row that is not. This scenario is tested by `RuledTableDetector_Detect_BoldFirstRow_HeaderRow`.

**RuledTableDetector_Detect_RuledTablesOff_NoRuledTable**: with ruled tables and whitespace tables off the ruled grid
gives no region. This scenario is tested by `RuledTableDetector_Detect_RuledTablesOff_NoRuledTable`.

**RuledTableDetector_Detect_LimitsReached_IssuesReported**: a ruling limit of 3 gives no table and a `LimitReached`
issue naming `MaxRulings` with the value 3; a cell limit of 4 gives no table and an issue naming `MaxGridCells`. This
scenario is tested by `RuledTableDetector_Detect_LimitsReached_IssuesReported`.

**RuledTableDetector_Detect_BeyondTableLimit_StopsAndReportsLimit**: 72 separate 2 by 2 grids with text in two cells
of each give exactly 64 tables, and the page has a `LimitReached` issue naming `MaxTables` with the value 64. This
scenario is tested by `RuledTableDetector_Detect_BeyondTableLimit_StopsAndReportsLimit`.

**RuledTableDetector_Detect_AtTableLimit_NoLimitReported**: exactly 64 separate grids give no limit. This scenario is
tested by `RuledTableDetector_Detect_AtTableLimit_NoLimitReported`.

**RuledTableDetector_Detect_DenseRulings_IntersectionTestsBounded**: 3 000 horizontal and 3 000 vertical rulings that
all cross (9 million pairs) end at the crossing-test limit, which is reported by name, and give no table. This scenario
is tested by `RuledTableDetector_Detect_DenseRulings_IntersectionTestsBounded`.

**WhitespaceTableDetector_Detect_AlignedColumns_Table**: four rows of three short texts in three columns above a
paragraph give one table of 4 rows and 3 columns with the cell texts, a confidence between 0.3 and the whitespace
maximum, twelve consecutive cell blocks at reading indexes 0 to 11, and a paragraph that is not in the region. This
scenario is tested by `WhitespaceTableDetector_Detect_AlignedColumns_Table`.

**WhitespaceTableDetector_Detect_RightAlignedNumbers_HigherConfidence**: the same table whose third column holds numbers
aligned on their right edge has a higher confidence than with the numbers aligned on their left edge. This scenario is
tested by `WhitespaceTableDetector_Detect_RightAlignedNumbers_HigherConfidence`.

**WhitespaceTableDetector_Detect_BodyTextColumns_NoTable**: three narrow columns of running text and a wide paragraph
give no region. This scenario is tested by `WhitespaceTableDetector_Detect_BodyTextColumns_NoTable`.

**WhitespaceTableDetector_Detect_NarrowProseColumns_NoTable**: three rows of three columns of three-word cells that
start in lower case, as the lines of a sentence do, give no region, while the same shape with capitalized cells is a
table. This scenario is tested by `WhitespaceTableDetector_Detect_NarrowProseColumns_NoTable`.

**WhitespaceTableDetector_Detect_TwoColumns_TableOnlyWhenAllowed**: four rows of two texts are no table by default and a
table of two columns with a minimum of two columns. This scenario is tested by
`WhitespaceTableDetector_Detect_TwoColumns_TableOnlyWhenAllowed`.

**WhitespaceTableDetector_Detect_TwoRows_NoTable**: two rows of three columns are no table. This scenario is tested by
`WhitespaceTableDetector_Detect_TwoRows_NoTable`.

**WhitespaceTableDetector_Detect_SpacingJump_TwoTables**: three rows, a gap of 36 points, and three rows (spacing 14)
are two tables of three rows with the paths `geometric/0/0` and `geometric/0/1`. This scenario is tested by
`WhitespaceTableDetector_Detect_SpacingJump_TwoTables`.

**WhitespaceTableDetector_Detect_RaggedLastRow_TableWithoutIt**: a table whose last row has a note across two columns is
a table of the four rows above it, the note's two blocks staying outside the region. This scenario is tested by
`WhitespaceTableDetector_Detect_RaggedLastRow_TableWithoutIt`.

**WhitespaceTableDetector_Detect_RaggedColumns_NoTable**: rows whose second and third columns start at different places
in every row give no region. This scenario is tested by `WhitespaceTableDetector_Detect_RaggedColumns_NoTable`.

**WhitespaceTableDetector_Detect_Disabled_NoTable**: with the detection off the aligned rows give no region. This
scenario is tested by `WhitespaceTableDetector_Detect_Disabled_NoTable`.

**LineRow_Build_SameBaseline_OneRowLeftToRight**: lines drawn right to left on one baseline are one row ordered left to
right, the line below is the next row, and a rotated line is left out. This scenario is tested by
`LineRow_Build_SameBaseline_OneRowLeftToRight`.

**ListDetector_Detect_NumberedItemsWithHangingIndent_List**: a paragraph, three numbered items (the second wrapped at
the hanging indent), and a paragraph give one list with numbering Decimal, labels "1." to "3.", bodies including the
wrapped line joined by a line feed, a confidence in 0.5 to 0.9, no structure element, eight items on the page of which
the six list blocks are consecutive at reading indexes 1 to 6, and label then body per item. This scenario is tested by
`ListDetector_Detect_NumberedItemsWithHangingIndent_List`.

**ListDetector_Detect_Bullets_ListWithBulletNumbering**: three bulleted lines, with the bullet in the text run, set
apart by a wide gap, or an en dash, give a list of three items with the bullet as label and the numbering Disc
(Unordered for the dash). This scenario is tested by `ListDetector_Detect_Bullets_ListWithBulletNumbering`.

**ListDetector_Detect_LettersAndNumerals_ListWithNumbering**: the labels a) b) c), (A) (B) (C), i. ii. iii.,
and I. II. III. give lists with the numbering LowerAlpha, UpperAlpha, LowerRoman, and UpperRoman. This scenario is
tested by `ListDetector_Detect_LettersAndNumerals_ListWithNumbering`.

**ListDetector_Detect_HyphenMarkers_NeedThreeItems**: two lines that start with a hyphen are no list and three are a
list with the numbering Unordered. This scenario is tested by `ListDetector_Detect_HyphenMarkers_NeedThreeItems`.

**ListDetector_Detect_SingleItemAndHeadings_NoList**: one bulleted line, numbered headings with paragraphs between them,
and a lone number give no region. This scenario is tested by `ListDetector_Detect_SingleItemAndHeadings_NoList`.

**ListDetector_Detect_DateLines_NoList**: three lines that start with a day number, a period, and a month name give no
region, while three numbered items counting up from 12 are a list. This scenario is tested by
`ListDetector_Detect_DateLines_NoList`.

**ListDetector_Detect_NestedIndent_SeparateLists**: two bullets, two bullets at a deeper indent, and two bullets give
three lists of two items. This scenario is tested by `ListDetector_Detect_NestedIndent_SeparateLists`.

**ListDetector_Detect_FarApartOrMisalignedContinuation_EndsList**: items whose wrapped line is at the margin instead of
the indent, and items 60 points apart, give no list. This scenario is tested by
`ListDetector_Detect_FarApartOrMisalignedContinuation_EndsList`.

**ListDetector_Detect_Disabled_NoList**: with the detection off the bulleted lines give no region. This scenario is
tested by `ListDetector_Detect_Disabled_NoList`.

**RegionAssembly_JoinTables_ContinuedTable_OneTableAcrossPages**: a table at the foot of page 0, a table filling the top
of page 1, and a table at the top of page 2 are one table of nine rows reported on each page with its three rows
(indexes 0 to 2, 3 to 5, 6 to 8), the path `geometric/0/0`, three columns, and the pages 0 to 2; page 1 analyzed alone
is a table of three rows on page 1 with the path `geometric/1/0`. This scenario is tested by
`RegionAssembly_JoinTables_ContinuedTable_OneTableAcrossPages`.

**RegionAssembly_JoinTables_DifferentColumnsOrPositions_NotJoined**: a table followed by a table with two columns, by a
table below a heading, or a table that is followed by a line at the foot of its page, are not joined (three rows each),
a table followed by one that starts the next page is joined (six rows), and with joining off it is not. This scenario is
tested by `RegionAssembly_JoinTables_DifferentColumnsOrPositions_NotJoined`.

**RegionAssembly_Apply_FigureAboveTable_CellIsNotACaption**: a figure with a ruled table directly below whose first cell
reads "Figure 1. Timing" has no caption block, while the same page without region detection takes the cell for the
caption. This scenario is tested by `RegionAssembly_Apply_FigureAboveTable_CellIsNotACaption`.

**RegionAssembly_Apply_LabeledBlockAboveOrBelowTable_CaptionOfTable**: a ruled table with "Table 2. Parts list" directly
above it, and one with "Tabelle 4: Teileliste" directly below it, are given that block as `CaptionBlocks`,
`CaptionText`, and `CaptionSource` `Geometry` (the block stays among the page's blocks and outside the table's items); a
table with an unlabeled paragraph below it and a labeled block far away has no caption (`CaptionSource` null). This
scenario is tested by `RegionAssembly_Apply_LabeledBlockAboveOrBelowTable_CaptionOfTable`.

**RegionAssembly_Apply_FigureAndTable_EachTakesItsOwnCaption**: a figure with "Figure 1. Timing" below it, and a table
further down with "Table 1. Parts list" above it, each take their own caption. This scenario is tested by
`RegionAssembly_Apply_FigureAndTable_EachTakesItsOwnCaption`.

**RegionAssembly_Apply_TableLabelBelowFigure_NotAFigureCaption**: a block labeled "Table 1" directly below a figure is
not the figure's caption, with and without region detection. This scenario is tested by
`RegionAssembly_Apply_TableLabelBelowFigure_NotAFigureCaption`.

**RegionAssembly_Apply_ListInTableCell_RegionsAreFlat**: bulleted lines drawn in a cell of a ruled table do not make a
region of their own, and no cell has nested regions. This scenario is tested by
`RegionAssembly_Apply_ListInTableCell_RegionsAreFlat`.

**RegionAssembly_Apply_BreakAfterTable_CellsNotContinued**: the last cell of a page and a lowercase line at the start of
the next page are not parts of one paragraph. This scenario is tested by
`RegionAssembly_Apply_BreakAfterTable_CellsNotContinued`.

**PdfKitLayout_GeometricRegions_Default_NoRegionsAndItemsUnchanged**: a page with a ruled table, a table of aligned
columns, and a bulleted list has no region and the same blocks by default and with `Tagged`, and three geometric regions
(two tables and a list, in reading order, with a confidence between 0.3 and 0.95) with `TaggedThenGeometric`. This
scenario is tested by `PdfKitLayout_GeometricRegions_Default_NoRegionsAndItemsUnchanged`.

**PdfKitLayout_GeometricRegions_TaggedPage_RegionSourceAndMode**: a tagged page with a three by three table has one
tagged region (source tagged, confidence 1, with a structure element and nine items) by default and with
`TaggedThenGeometric`, none with `Geometric`, and with `Geometric` and the geometry mode one geometric table of three
rows and three columns whose cell texts are read. This scenario is tested by
`PdfKitLayout_GeometricRegions_TaggedPage_RegionSourceAndMode`.

**PdfKitLayout_GeometricRegions_AnalyzeLetters_RuledTableFound**: the letters of a page with a ruled table analyzed
apart find the table when region detection is on (the paths are read from the page) and no region by default. This
scenario is tested by `PdfKitLayout_GeometricRegions_AnalyzeLetters_RuledTableFound`.

**PdfKitLayout_GeometricRegions_InvalidOptions_Throw**: each of twenty options out of its range (every threshold of the
region options and the detection mode) throws naming the
option, and a null region options record throws. This scenario is tested by
`PdfKitLayout_GeometricRegions_InvalidOptions_Throw`.

**PdfKitLayout_GeometricRegions_CancelledToken_Throws**: the analysis of a page with a ruled table and the ruling
collector throw `OperationCanceledException` for a token that is cancelled. This scenario is tested by
`PdfKitLayout_GeometricRegions_CancelledToken_Throws`.
