# System Verification Design

This document describes the system-level verification strategy for PdfKitLayout, the
`DemaConsulting.PdfKit.Layout` library.

## Verification Approach

The PdfKitLayout system is verified through system-level tests that exercise the library as a whole from the
perspective of a consumer. Each test uses only the public API of the library: it builds a synthetic PDF with the public
PdfKitCore document, content, font, and image API (tagged documents get their structure elements through the
PdfKitCore object model with the `TestStructureBuilder` test helper, adapted from the PdfKitCore tests), saves it, opens
the saved bytes, and analyzes it with `PdfLayoutAnalyzer`. The letters and images therefore come from the same parsing,
interpretation, and extraction path as any PDF file. No mocking or stubbing is used: the entire integrated system (all
nine units) runs on PdfKitCore as a real caller would use it. Expected values are stated from the drawing: the text
written, the positions given to the content builder, and the order a person reads the page in.

System tests reside in the `DemaConsulting.PdfKit.Layout.Tests` project and are grouped by path:

- `PdfKitLayoutTests.cs`: the geometry path for text (words, lines, blocks, columns, reading order, rotated text,
  block text, headers and footers, artifacts, completeness, limits, determinism, page selection, and options)
- `PdfKitLayoutTests.Figures.cs`: images as figures in the reading order
- `PdfKitLayoutTests.Structure.cs`: the tagged-structure path, its fallback to geometry, and caller-extracted letters
- `PdfKitLayoutTests.Diagnostics.cs`: the issues and the unmapped glyph count of pages and documents, and cancellation
- `PdfKitLayoutTests.PublicSurface.cs`: the public types are all in the one layout namespace

The shared builders of the synthetic pages (`LayoutTestDocuments`, `TestStructureBuilder`, `TestGlyphs`, and
`TestPageLayout`) reside in `TestSupport/`, with `RawPdfFile` (hand-written one-page documents whose content, fonts,
or structure are deliberately malformed, which the PdfKitCore writer would not produce) and `CancelOnReadList` (a
read-only list that cancels a `CancellationTokenSource` when its N-th element is read, so that a token is cancelled in
the middle of an analysis, deterministically and without any timing). Unit tests of each unit reside in
`{UnitName}Tests.cs` of the same project.

Outside the suite, the reading order of generated pages and PdfKitCore fixture files was compared by hand with PyMuPDF
(`get_text("blocks", sort=True)`, a top-left sort) and pdfplumber; agreements and the expected differences (column
order, where the top-left sort interleaves columns) are recorded in the implementation report.

## Test Environment

The tests run on the standard xUnit test runner with no external services, files, or configuration: every document is
built in memory. They run on every target framework (`net10.0` and `net11.0`) and, in CI, on Windows, Linux, and macOS.

## Acceptance Criteria

- All system tests pass with zero failures on every target framework and operating system.
- Words, lines, and blocks carry the drawn text, bounds, and font; columns are read column by column and bands of
  columns band by band; the reading order does not depend on the content order.
- Figures are read where they appear among the text; decorative and background images are not figures.
- Repeating headers, footers, and page numbers, and artifacts, are decorations apart from the reading order.
- Tagged pages with a usable structure are laid out from it with structure types; other pages fall back to geometry,
  and each page states its path.
- Every letter is accounted for exactly once; hostile pages complete and report their limits; results are
  deterministic.
- A page with malformed content, a font without Unicode mapping, or a limit reports typed issues and its unmapped glyph
  count, and every truncated page has an issue that names the limit.
- A cancelled token, given before or during the analysis, stops it with `OperationCanceledException` and no result, and
  the document analyzes normally afterwards.
- Text a reader cannot see is read as before by default, and with the hidden text option is marked (with words and
  blocks flagged) or left out, counted per page and document, and reported by one issue per page when marked or left
  out.
- The text of annotations is not read by default; with the annotation kinds option the answers of a filled form and the
  text of free text and stamps are reported as separate items with their field names, apart from the body, whose text,
  structure verdict, and issues do not change.
- The tables and lists of tagged pages are reported as regions next to the items (rows, cells with grid columns, spans,
  and header flags, list items with labels, bodies, and nested lists), a table on two pages is reported on each with the
  same identity and its rows' positions in the whole table, and the items do not change.
- The words and text under a region, a highlight, or a link follow the documented overlap rule, in reading order.
- When asked, the tables (ruled, whitespace-aligned) and lists (bullets, enumerators) of pages laid out by geometry are
  reported as regions with a source and a confidence below 1, their blocks consecutive in reading order, a table that
  continues on the next page joined with its first part; by default nothing changes and tagged regions state source
  tagged and confidence 1.

## Test Scenarios

### Words, Lines, and Blocks: Single Column

Two paragraphs of two lines each give two blocks with their lines, words, bounds, font, line spacing, and body size,
and the document text joins them with a blank line. This scenario is tested by
`PdfKitLayout_Analyze_SingleColumnPage_WordsLinesAndBlocks`.

### Words: Kerned and Tracked Text

Words positioned by TJ gaps (with kerning inside words) are split at the gaps, and loosely tracked letters stay in
their words. This scenario is tested by `PdfKitLayout_Analyze_KernedAndTrackedText_WordsSplitAtGaps`.

### Words: Kerned Text Keeps Its Words

A line drawn with `ShowText(text, kerning: true)` in Helvetica and in Times-Roman keeps its four words intact: kerning
splits no word and adds no space. This scenario is tested by `PdfKitLayout_Analyze_KerningShowText_WordsStayIntact`.

### Rotated Text: Grouped per Direction

A label rotated a quarter turn crossing an upright paragraph is its own block with rotation 270, and the upright text
is not mixed with it. This scenario is tested by `PdfKitLayout_Analyze_RotatedText_GroupedPerDirection`.

### Artifacts: Footer Decoration

A footer marked as an artifact is a footer decoration when artifacts are honored and a block otherwise. This scenario is
tested by `PdfKitLayout_Analyze_ArtifactFooter_ReportedAsDecoration`.

### Completeness: Every Letter Once

On a busy geometric page (heading, columns, rotated text, letters at one point, an artifact) and on a tagged page with
a figure label and an untagged line, the letters of the blocks, figures, and decorations are the extracted letters,
each exactly once. This scenario is tested by `PdfKitLayout_Analyze_AnyPage_EveryLetterAccountedOnce`.

### Limits: Hostile Pages

3000 letters at one point, extreme sizes, and far-away coordinates complete with every letter kept; a letter limit of
100 keeps 100 letters and flags truncation; 48 blocks with an item limit of 10 give an approximate order. This scenario
is tested by `PdfKitLayout_Analyze_HostilePages_BoundedAndFlagged`.

### Limits: Table Grid

A grid of 90 cells completes with every cell found once, the same way twice. This scenario is tested by
`PdfKitLayout_Analyze_TableGrid_CompletesDeterministically`.

### Determinism: Identical Results

The same three-page document with columns, a figure, and running headers, opened twice, gives identical descriptions
of every item and decoration. This scenario is tested by `PdfKitLayout_Analyze_Twice_IdenticalResults`.

### Blocks: Heading and Paragraphs

A bold 18-point heading over two 10-point paragraphs gives three blocks, the heading first with its size and weight.
This scenario is tested by `PdfKitLayout_Analyze_HeadingAndParagraphs_SeparateBlocksWithFontStatistics`.

### Columns: Two Columns

Two paragraphs in each of two columns are read left column first, with column indexes 0 and 1. This scenario is tested
by `PdfKitLayout_Analyze_TwoColumnPage_ReadsColumnByColumn`.

### Columns: Three Columns

Three columns drawn right to left are read left to right. This scenario is tested by
`PdfKitLayout_Analyze_ThreeColumnPage_ReadsColumnByColumn`.

### Reading Order: Bands of Columns

A title, two columns, a full-width paragraph, and two more columns are read band by band, the full-width paragraph in
no column. This scenario is tested by `PdfKitLayout_Analyze_TitleColumnsAndFullWidthMiddle_ReadsBandsInOrder`.

### Reading Order: Content Order Independent

The same two-column page drawn forward and backward is read in the same order, while the content indexes differ. This
scenario is tested by `PdfKitLayout_Analyze_SameLayoutDifferentContentOrder_SameReadingOrder`.

### Block Text: Hyphenation

A paragraph with lines ending in hyphens gives its lines as drawn, joined with hyphenated words joined, and, with
de-hyphenation, the lowercase continuation joined without its hyphen. This scenario is tested by
`PdfKitLayout_BlockText_HyphenatedParagraph_JoinedAndDehyphenated`.

### Block Text: Document Spelling

Two pages with four words broken at a line end on the first ("cross-" and "over", "re-" and "entry", "co-" and
"operate", "semi-" and "final") and their unbroken spellings on the second give, with de-hyphenation, "crossover"
(joined form only), "re-entry" (hyphenated form only), "co-operate" (a tie keeps the hyphen), and "semifinal" (twice
joined, once hyphenated), whatever the compound prefixes say; the first page analyzed alone, with no other occurrence,
gives "cross-over", "reentry", "cooperate", and "semi-final" by the prefixes. This scenario is tested by
`PdfKitLayout_BlockText_DehyphenateWithDocumentEvidence_FollowsTheDocumentSpelling`. A paragraph with "under-" and
"standing" and "well-" and "known" once each gives "understanding" and "well-known"; this scenario is tested by
`PdfKitLayout_BlockText_DehyphenateWithoutOtherOccurrence_UsesCompoundPrefixes`.

### Block Text: Ranges and Codes

A paragraph whose lines end in "10-", "ISO-", "REQ-", "2026-", and "10" with an en dash joins them to "10-20",
"ISO-9001", "REQ-042", "2026-12-17", and "10" with an en dash and "20" without a space, with and without
de-hyphenation. This scenario is tested by `PdfKitLayout_BlockText_BrokenRangesAndCodes_JoinedWithoutSpace`.

### Block Text: Hidden Text

A page with a visible line and a white-on-white line in one block, and a word whose last letters are white, gives all
the text by default and in the marked mode, only the visible text with `ExcludeHiddenText` (block, page, and document,
and the visible letters of the mixed word), and the same with hidden text excluded by the layout. This scenario is
tested by `PdfKitLayout_BlockText_ExcludeHiddenText_LeavesOutWhiteOnWhiteText`.

### Block Text: Ligatures and Unmapped Glyphs

A word with the ligature fi, "n", "e", and a glyph without Unicode text keeps both by default (the unmapped-character
option of the layout already reached the text; the ligature options did not). The layout options now clean the default
block, page, document, and word text, the unmapped-character text is dropped or replaced by a read with a block option,
and an explicit block option wins over the layout's. This scenario is tested by
`PdfKitLayout_BlockText_LigatureAndUnmappedGlyph_FollowLayoutOptionsAndBlockOptions`.

### Headers and Footers: Repeating Across Pages

Four pages with a header alternating sides, a footer, a page number, and different body text report a header, a footer,
and a page number on every page, none of them in the body. This scenario is tested by
`PdfKitLayout_Analyze_RepeatingHeadersFootersPageNumbers_ReportedAsDecorations`.

### Pages: Selection and Order

All pages are analyzed in page order, pages 2 and 0 in that order, and page 1 on its own, each with its own text. This
scenario is tested by `PdfKitLayout_Analyze_PageSelection_RequestedPagesInOrder`.

### Options: Defaults and Rejection

The default options give a layout; a negative word gap ratio, a zero letter limit, an out-of-range page index, and a
null document are rejected naming the option or argument. This scenario is tested by
`PdfKitLayout_Analyze_InvalidOptions_RejectedNamingTheOption`.

### Figures: Image Between Paragraphs

An image between two paragraphs, drawn last, is read between them with its image data and bounds. This scenario is
tested by `PdfKitLayout_Analyze_ImageBetweenParagraphs_FigureInReadingOrder`.

### Figures: Image in the Second Column

An image between two paragraphs of the second column, drawn first, is read in that column after the whole first column.
This scenario is tested by `PdfKitLayout_Analyze_ImagesInColumns_FiguresOrderedByPosition`.

### Figures: Full-Width Figure Across Columns

A figure spanning both columns between two bands of columns is read after the upper band and before the lower band.
This scenario is tested by `PdfKitLayout_Analyze_FullWidthFigureAcrossColumns_SeparatesColumnBands`.

### Figures: Decorative and Background Images

A page background, a bullet, a rule, and a shaded box behind a paragraph are not figures, while a real figure is read
between the paragraphs. This scenario is tested by `PdfKitLayout_Analyze_DecorativeAndBackgroundImages_NotFigures`.

### Figures: Caption

A figure with the line "Fig. 7 Block diagram" 5 points below it, between two paragraphs, has that line as its caption
(text and source `Geometry`), and the line stays among the blocks, the page text, and the reading sequence. This
scenario is tested by `PdfKitLayout_Analyze_FigureWithCaption_CaptionBlocksTiedAndKept`.

### Text Quality: Ligatures, Private Use Characters

A page with the word "office" drawn with a ligature glyph and a symbol-font bullet reads "o", the ligature U+FB00, "ice"
and the bullet U+F0B7 by default, reads "office" and the bullet with normalization form KC, and has one private use
letter on the page and in the document with one `PrivateUseCharacters` issue. This scenario is tested by
`PdfKitLayout_Analyze_LigatureAndPrivateUseText_NormalizedOnRequestAndReported`.

### Text Quality: Aggregate Text Follows the Cleaned Blocks

With the layout options expanding ligatures and applying form KC, a table cell "Part™", the labels and bodies of a list
of three items "Take ½ cup", and a figure caption "Fig. 7 Block™ diagram" expose the cleaned text ("PartTM", "Take 1⁄2
cup", "Fig. 7 BlockTM diagram"): the cell text, the list label and body text, and the caption text equal the joined text
of their blocks, and `GetTextIn` of the caption's bounds gives the cleaned caption, while the default analysis keeps the
trade mark sign. This scenario is tested by `PdfKitLayout_Analyze_CleanedLayoutText_AggregatesEqualCleanedBlockText`.

### Scanned Pages: Content Kind

A page of visible text is `Text` and not probably scanned; a page whose only text is invisible (rendering mode 3) is an
`OcrLayer` and probably scanned, and its hidden text issue still says "likely an OCR text layer". This scenario is
tested by `PdfKitLayout_Analyze_ScannedAndTextPages_ContentKindAndIssue`.

### Block Continuation: Paragraph Across Pages

A paragraph that ends in the middle of a sentence on page 1, and its lowercase rest on page 2, are linked both ways with
the partner's page index, and each block keeps its own text. This scenario is tested by
`PdfKitLayout_Analyze_ParagraphAcrossPages_BlocksLinked`.

### Untagged Headings: Levels From Font Statistics

Two untagged pages, the first with a 24 point bold title, a 16 point heading, a bold heading of the body size (11
point), paragraphs, and a large page number, the second with the last two headings, give the title level 1, the 16 point
heading level 2, and the bold heading level 3 on both pages, with the source `FontStatistics` and no level for the
paragraphs and the page numbers; a tagged document keeps the level and the source `Structure` of its heading and gives
its paragraphs none. This scenario is tested by `PdfKitLayout_Analyze_UntaggedHeadings_LevelsFromFontStatistics`.

### Tagged Structure: Types and Logical Order

A tagged article drawn in another order than its structure (heading, paragraph with a span, figure with a description
and a label, two table cells, closing paragraph, footer artifact) is laid out from the structure in logical order with
the types `H1`, `P`, `Figure`, `TD`, `TD`, `P`, the heading level, the elements, the figure's description, text, and
image, the coverage, and the footer decoration. This scenario is tested by
`PdfKitLayout_Analyze_TaggedDocument_UsesStructureWithTypes`.

### Tagged Structure: Document Written With the Structure Builder

A two-page document written with the core library's structure builder, a table that continues on the second page with
its header row repeated there as an artifact, and running header and footer artifacts on both pages, is laid out from
its structure on every page: the table reads as one table of the three cells `Item`, `Row 1`, and `Row 2` without a
second `Item`, and each page has the running header and its page number footer as decorations. This scenario is tested
by `PdfKitLayout_Analyze_DocumentWrittenWithStructureBuilder_UsesStructureAndSkipsArtifacts`.

### Fallback: Untagged and Poorly Tagged Pages

An untagged page, the mostly untagged page of a tagged document (coverage below 0.9), every page in geometry mode, a
single page analyzed on its own, and a document with suspect tags are laid out by geometry and say so, while the tagged
page uses the structure. This scenario is tested by
`PdfKitLayout_Analyze_UntaggedAndPoorlyTaggedPages_FallBackToGeometry`.

### Caller Letters: Same as Analyze

Letters and images extracted by the caller give the same items, text, decorations, and letter instances as the
analyzer's geometry path, and no figures without images. This scenario is tested by
`PdfKitLayout_AnalyzeLetters_ExtractedLetters_SameAsAnalyze`.

### Diagnostics: Issues and Unmapped Glyphs

A hand-written page with readable text, an unknown operator, and three glyphs of a CID font without a ToUnicode map is
laid out with its text, and the page and the document report the same issues: a content operation warning and one
unmapped-glyph warning that names the font and counts three, with the page and document unmapped counts equal to 3. The
same page with a letter limit of 4 is truncated and reports a limit issue that names `MaxLetters` and the value 4. This
scenario is tested by `PdfKitLayout_Diagnostics_Page_IssuesAndUnmappedReported`.

A page with text, followed by an unknown operator, analyzed with a text limit of 3 is truncated; the text pass never
reaches the operator, but the page reports it once, next to the limit issue that names `MaxTextLength`, and combining
issues of the two passes keeps a later defect once. This scenario is tested by
`PdfKitLayout_Diagnostics_TextLimitStopsEarly_LaterContentIssueKept`.

Three pages with more letters than a limit of 5, requested as pages 2, 0, and 1, are laid out in that order, and the
document's limit issues are in the order of pages 0, 1, and 2. This scenario is tested by
`PdfKitLayout_Diagnostics_RequestedPageOrder_IssuesInPageIndexOrder`.

### Hidden Text: OCR Text Layer

A hand-written page with a visible heading and a two-line text layer drawn in the invisible render mode (46 glyphs) is
analyzed with each hidden text handling. By default all the text is read, the page and document count 46 hidden
glyphs, and no issue is reported. With `Mark` the page's blocks are flagged (the visible heading is not hidden, the
others are entirely hidden), and one issue says "page 1 contains 46 invisible characters (likely an OCR text layer)"
with the count. With `Exclude` the page text is the heading alone and the 46 glyphs are still counted. This scenario is
tested by `PdfKitLayout_HiddenText_OcrLayer_CountedMarkedAndExcluded`.

A page with a heading, white text on the white page (28 glyphs), and text under a later white rectangle (12 glyphs) is
analyzed the same way. By default all text is read and the page counts 40 hidden glyphs without an issue; with `Mark`
the two blocks are flagged with the reasons `SameColorAsBackground` and `Occluded`, and one issue says "page 1 contains
40 hidden characters (same color as the background: 28, covered by later content: 12)"; with `Exclude` the page text is
the heading. This scenario is tested by `PdfKitLayout_HiddenText_SameColorAndOccludedText_CountedMarkedAndExcluded`.

A page with a heading, light gray text of 0.96 on the white page (9 glyphs), a line squeezed to a sliver by a horizontal
scaling of 1 (8 glyphs), and two glyphs of a Type 3 font whose procedure paints nothing is analyzed the same way. By
default all text is read and the page counts 19 hidden glyphs without an issue; with `Mark` the three blocks are flagged
with the reasons `LowContrast`, `BelowMinimumSize`, and `GlyphDrawsNothing`, and one issue says "page 1 contains 19
hidden characters (below the minimum size: 8, low contrast with the background: 9, glyph draws nothing: 2)"; with
`Exclude` and with the option that leaves hidden text out of the block text, the text is the heading. This scenario is
tested by `PdfKitLayout_HiddenText_LowContrastSliverAndEmptyGlyphs_CountedMarkedAndExcluded`.

A page with a heading, white text under the Multiply blend mode on the white page (15 glyphs), and black text under a
blend mode name that is not one of the sixteen (12 glyphs, the block "Maybe hidden") is analyzed the same way. By
default all text is read and the page counts 15 hidden glyphs and 12 glyphs of undetermined visibility without an issue;
with `Mark` the block of white text is flagged hidden with the reason `SameColorAsBackground`, the block "Maybe hidden"
is flagged `IsVisibilityUndetermined` (reason `BlendModeUnevaluated`) and is not hidden, and one issue says "page 1
contains 15 hidden characters (same color as the background: 15)"; with `Exclude` the page text is the heading and
"Maybe hidden", which is kept because its visibility is undetermined. This scenario is tested by
`PdfKitLayout_HiddenText_BlendModes_CountedMarkedAndExcluded`.

### Hidden Text: Soft-Masked Text Is Undetermined, Not Hidden

A page with a heading, white text on the white page, and soft-masked text is analyzed with `Mark` and with `Exclude`.
The soft-masked words and block are flagged `IsVisibilityUndetermined` and are not `IsHidden`, and the hidden text issue
(with `Mark`) names only the white text. Both `Exclude` and the option that leaves hidden text out of the block text
keep the soft-masked text and drop the white text, and the statistics count 11 undetermined and 12 hidden glyphs. The
page and document statistics of the default analysis count the undetermined glyphs (the document the sum over its
pages), and a page of ordinary text counts none. This scenario is tested by
`PdfKitLayout_HiddenText_SoftMasked_UndeterminedKeptAndFlagged` and
`PdfKitLayout_HiddenText_UndeterminedCounts_PageAndDocumentSum`.

### Hidden Text: Filler Does Not Change the Visible Structure

A page with four short 12 point visible lines and 40 lines of white 4 point filler is analyzed with each hidden text
handling, as one page, and without the filler. No block of any result has a heading level, and the body font size of the
page and of the document is 12 points in every case (the hidden letters do not count), the same as the page without the
filler. This scenario is tested by `PdfKitLayout_HiddenText_FillerAndShortVisibleLines_NoHeadingsAndVisibleBodySize`.

### Annotation Text: Filled Form

A hand-written registration form with a filled text field (appearance stream), a filled field without an appearance, and
a stamp is analyzed with the defaults, with widgets, and with every kind. By default there are no annotation items and
the body is the heading. With widgets the page has two items in page order: the first field's text from its appearance
(source appearance) and the second's value (source form value), each with its field name; with every kind the stamp's
text follows, with no field name. The body text, the number of items, the tagged verdict, and the issues of the document
are the same for every selection. This scenario is tested by `PdfKitLayout_AnnotationText_FilledForm_SeparateItems`.

### Structured Regions: Table With Spans and Headers

A document written with the structure builder has a table with a caption, a header row of two `TH` cells (one with a
column scope), a body whose first cell spans two rows through an attribute class, a cell that names its header, and a
last cell spanning two columns. It is analyzed with the defaults, without regions, and by geometry. The page has one
table region whose content items are all seven blocks, read first at index 0, with the caption and summary, four rows
(the first in the head), grid columns 0 and 1 (the cell after the tall one is pushed right), the spans, the scope, the
identifiers and the header names, and the text of each cell; without regions, and by geometry, there are none and the
blocks are the same. This scenario is tested by `PdfKitLayout_Regions_TaggedTable_RowsCellsSpansAndHeaders`.

### Structured Regions: Table Across Two Pages

One table has two rows on the first page and one on the second. Each page reports its own rows (indexes 0 and 1, and 2)
of the same table (equal element identifier and path, three rows in all, pages 0 to 1); the second page analyzed alone
has the same identifier and path. This scenario is tested by
`PdfKitLayout_Regions_TableAcrossTwoPages_JoinedByElementIdentity`.

### Structured Regions: Nested Lists and Cells

A decimal list of two items, the second with a paragraph and a bulleted list of two items, gives one outer list whose
eight blocks are all its content items, items with label and body, and the bulleted list as a region of the second item
that is not part of its body; a list inside a table cell is the cell's region and not part of its text; a list written
directly in a list is an item of its own. These scenarios are tested by
`PdfKitLayout_Regions_NestedList_LabelsBodiesAndNestedRegion` and
`PdfKitLayout_Regions_ListInTableCellAndListInList_NestedRegions`.

### Structured Regions: Builder Output, and Why Regions Can Be Empty

A page written the way the structure builder documentation shows (a document element holding a table of a head and a
body section, with a header row and two data rows, and a decimal list of two items with labels and bodies, all text
tagged on the cell, label, and body elements) is analyzed with the defaults, with `TaggedThenGeometric`, with
`Geometric`, and with the structured regions switched off. The first two report the table (three rows, two columns, the
first row a header, the texts of the cells) and the list (decimal numbering, labels `1.` and `2.`, the bodies); the last
two report no region although the same ten blocks are read. A page whose tags cover little of its text, and the same
tagged page analyzed with the geometry mode, are laid out by geometry and have no tagged region. A table with a `Div`
between it and its row is reported without rows, and one whose text is tagged on the row has a row without cells. These
scenarios are tested by `PdfKitLayout_Regions_BuilderTableAndList_ReportedUnlessGeometricOnlyOrSwitchedOff`,
`PdfKitLayout_Regions_TagsCoverLittleOfThePage_GeometryPageHasNoTaggedRegions`, and
`PdfKitLayout_Regions_ShapeTheReaderDoesNotKnow_TableWithoutRowsOrCells`.

### Geometric Regions: Default, Modes, and Letters

A page with a ruled table, a table of aligned columns, and a bulleted list is analyzed by default, with `Tagged`, and
with `TaggedThenGeometric`: the first two report no region and the same blocks, the third reports two tables and a list
with source geometric and a confidence below 1, in reading order. A tagged page with a table keeps its tagged region
(source tagged, confidence 1) with `TaggedThenGeometric`, has none with `Geometric`, and has one geometric table with
`Geometric` and the geometry mode. The letters of a page with a ruled table analyzed apart find the table when asked.
Invalid thresholds are rejected by name and a cancelled token stops the analysis. These scenarios are tested by
`PdfKitLayout_GeometricRegions_Default_NoRegionsAndItemsUnchanged`,
`PdfKitLayout_GeometricRegions_TaggedPage_RegionSourceAndMode`,
`PdfKitLayout_GeometricRegions_AnalyzeLetters_RuledTableFound`, `PdfKitLayout_GeometricRegions_InvalidOptions_Throw`,
and `PdfKitLayout_GeometricRegions_CancelledToken_Throws`; the detections are verified by the unit scenarios of
GeometricRegions.

The input a geometric list needs is tested with three numbered lines of 12 point text: 18 points apart they are a
decimal list of three items with the confidence 0.9; 40 points apart (more than three times the font size) they are not,
until the spacing limit is raised to 4; a bullet followed by two numbers is not one list (the bullet alone is not a
list, and with the limit raised the numbers are a list of two items); and labels glued to their texts are no labels.
This scenario is tested by `PdfKitLayout_GeometricRegions_ListInputContract_LabelsKindSpacingAndSeparation`.

### Text Under a Region: Highlight and Link

A line of text with a highlight over "brown fox" (quadrilateral) and a link over "jumps" is analyzed; the highlight
quotes "brown fox", the link gives the Markdown link `[jumps](https://example.com/jump)`, and a display-space region
over the whole page gives the whole sentence. This scenario is tested by
`PdfKitLayout_TextUnderRegion_HighlightAndLink_QuotedFromLayout`.

### Scripts and Monospace Text

A line with a footnote marker (a raised 6-point digit) and a chemical formula (a lowered 6-point digit) on 10-point text
is analyzed untagged and inside a tagged paragraph: both paths report the marker as `Superscript` and the index as
`Subscript` and no other shifted word, the page text reads "See note1 about H2O" either way, and with
`DetectBaselineShift` off every word is `None` and the text is the same. A page with a Courier code block, a
Helvetica paragraph, and a Helvetica line with an inline Courier word has blocks with monospace ratios 1 and 0, the
code block's lines and words monospace, the inline word monospace and the rest of its line not, the line's ratio 0.5,
and the tagged page agrees on its words. These scenarios are tested by
`PdfKitLayout_Scripts_FootnoteMarker_Superscript` and `PdfKitLayout_Monospace_CourierBlock_FractionOne`.

### Cancellation: Analyze Honored

A token that is already cancelled stops the analysis of a three-page document and of one page with
`OperationCanceledException`; a token cancelled while the analysis reads its page list (a list that cancels a source at
its second read) stops it too; afterwards the same document analyzes normally to three pages with no issues. This
scenario is tested by `PdfKitLayout_Cancellation_Analyze_Honored`.

### Public Namespace: Every Public Type Is in the Layout Namespace

A scan of the exported types of the assembly finds no public type outside `DemaConsulting.PdfKit.Layout`. This scenario
is tested by `PdfKitLayout_PublicNamespaces_AllPublicTypes_InTheLayoutNamespace`.

### No Experimental Tier: No Public Member Carries a Tier Mark

A scan of the exported types of the assembly and of their public members finds none that carries the experimental or the
obsolete attribute. This scenario is tested by `PdfKitLayout_PublicApi_NoExperimentalOrObsoleteTier_Found`.

### Platform Support

The single-column and two-column scenarios also provide the platform evidence (`windows@`, `ubuntu@`, `macos@`, and
`net10.0@` and `net11.0@` source filters) for the platform requirements.
