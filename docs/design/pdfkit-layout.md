# System Design

This document provides the system-level design for PdfKitLayout, the `DemaConsulting.PdfKit.Layout` library.

![PdfKitLayout Structure](PdfKitLayoutView.svg)

## Architecture

PdfKitLayout is the layout analysis library of PdfKit. It turns the positioned letters and drawn images PdfKitCore
extracts from a page into the structure a reader sees: words, lines, and blocks (paragraphs, headings, captions),
columns, figures, running headers, footers, and page numbers, and one reading order in which text blocks and figures
follow each other as a person reads them. A page of a tagged document whose structure PdfKitCore reports usable is laid
out from that structure instead, keeping its structure types; every other page is laid out by geometry, and each page
states which path produced it. The system is built only on the public API of PdfKitCore and consists of ten units, all
directly under the system:

- **LayoutGeometry**: projects letters into the frame of their text direction (`LayoutGlyph`, `TextFrame`), finds font
  styles and artifact sequences, and provides the robust statistics (median, weighted mode, two-means), the bounded
  neighbor grid (`SpatialGrid`), font statistics, and the option checks the other units share
- **WordGrouper**: groups glyphs into words at explicit spaces and at gaps large relative to the font size, keeping
  ligatures, combining marks, and repeated (fake bold) glyphs with their words, and applying replacement text once
- **LineGrouper**: groups words into lines of one direction, splitting rows at column gutters
- **BlockSegmenter**: chains lines into blocks with a mutual unique-neighbor rule, splits paragraphs at spacing and
  indentation, detects columns, and gives block text with line breaks, joined, or de-hyphenated; it owns the common item
  model (`PdfLayoutItem`, `PdfLayoutBlock`) and the content-order key shared by text and images
- **FigureDetector**: decides which drawn images are figures (not decorations, page or text backgrounds, artifacts, or
  off the page) and keys them into the content order of the letters
- **ReadingOrderDetector**: orders blocks and figures together with Allen's interval relations and a topological sort
- **HeaderFooterDetector**: finds blocks repeating near the page edges across pages and turns artifact marked content
  into decorations
- **StructureLayout**: lays out a page from the tagged structure: logical elements become blocks and figures in logical
  order with their structure types
- **GeometricRegions**: the opt-in detection of tables (ruled, whitespace-aligned) and lists (bullets, enumerators) on
  pages laid out by geometry, reported as regions with a source and a confidence
- **PdfLayoutAnalyzer**: the public facade; chooses the path per page, extracts what the geometry path needs, chains the
  units, and reports the result

The geometry path is a pipeline; the structure path reuses its grouping units for the text of each element and its
ordering units for content the structure misses:

```mermaid
flowchart TD
    Doc[PdfDocument] --> Analyzer[PdfLayoutAnalyzer]
    Analyzer -->|tree usable, page usable| Structure[StructureLayout]
    Analyzer -->|otherwise| Extract[PdfKitCore text and image extraction]
    Extract --> Geometry[LayoutGeometry: glyphs per direction]
    Geometry --> Words[WordGrouper]
    Words --> Lines[LineGrouper]
    Words -.->|opt-in| Regions[GeometricRegions: tables and lists]
    Regions -.-> Blocks
    Lines --> Blocks[BlockSegmenter: blocks and columns]
    Blocks --> HeadersFooters[HeaderFooterDetector: across pages]
    HeadersFooters --> Figures[FigureDetector]
    Figures --> Order[ReadingOrderDetector]
    Structure --> Words
    Structure --> Order
    Order --> Result[PdfLayoutDocument / PdfLayoutPage]
    Structure --> Result
```

## External Interfaces

The system exposes the following public API to external consumers (namespace `DemaConsulting.PdfKit.Layout`):

- **PdfLayoutAnalyzer**: `Analyze(PdfDocument, PdfLayoutOptions? = null, CancellationToken = default)`,
  `AnalyzePage(PdfDocument, int, PdfLayoutOptions? = null, CancellationToken = default)`, and
  `AnalyzeLetters(PdfPage, IReadOnlyList<PdfLetter>, IReadOnlyList<PdfPageImage>? = null, PdfLayoutOptions? = null, CancellationToken = default)`
- **Options**: `PdfLayoutOptions` (`Mode`, `PageIndexes`, `Text`, `Reading`, `IncludeImages`, `HonorArtifacts`,
  `MaxLettersPerPage`, `HiddenText`, `OptionalContent`, `AnnotationAppearances`, `StructuredRegions`, `RegionDetection`,
  `GeometricRegions`, and the step options `Words`, `Lines`, `Blocks`, `Figures`, `ReadingOrder`, `HeadersFooters`),
  `PdfLayoutMode` (`Automatic`, `Geometry`), `PdfLayoutRegionDetection` (`Tagged`, `TaggedThenGeometric`, `Geometric`),
  `PdfGeometricRegionOptions`, `PdfWordOptions`, `PdfLineOptions`, `PdfBlockOptions`, `PdfFigureOptions`,
  `PdfReadingOrderOptions`, `PdfHeaderFooterOptions`, and `PdfBlockTextOptions` (`LineBreaks`, `Dehyphenate`,
  `CompoundPrefixes`, `ExcludeHiddenText`, `ExpandLigatures`, `UnicodeNormalization`, `UnmappedCharacter`);
  `PdfLineOptions` also takes `DetectBaselineShift`, `ScriptMaxSizeRatio`, and `ScriptMinShiftRatio`; the hidden text
  types `PdfHiddenTextHandling`, `PdfHiddenReasons`, and `PdfOptionalContentContext`, and the annotation types
  `PdfAnnotationAppearanceKinds` and `PdfAnnotationTextSource`, belong to PdfKitCore
- **Results**: `PdfLayoutDocument` (`Pages`, `IsTagged`, `UsedStructure`, `BodyFontSize`, `IsTruncated`, `Issues`,
  `Statistics`, `GetText`), `PdfLayoutPage` (`PageIndex`, `Source`, `DisplayWidth`, `DisplayHeight`, `Items`, `Blocks`,
  `Figures`, `Decorations`, `AnnotationTexts`, `Columns`, `Coverage`, `BodyFontSize`, `IsTruncated`,
  `IsReadingOrderApproximate`, `Issues`, `Statistics`, `ContentKind`, `IsLikelyScanned`, `GetText`), `PdfTextStatistics`
  of PdfKitCore (`UnmappedGlyphCount`, `PrivateUseCount`, `HiddenGlyphCount`, `HiddenGlyphReasonCounts`,
  `UndeterminedGlyphCount`, `UndeterminedGlyphReasonCounts`; the document's
  are the sums over its pages), `PdfLayoutAnnotationText` (`Annotation`, `AnnotationIndex`, `FieldName`, `Source`,
  `Text`, `Words`, `Rectangle`, `DisplayRectangle`), with the `PdfIssue` type of PdfKitCore for the issues,
  `PdfLayoutSource` (`Structure`, `Geometry`), `PdfLayoutContentKind` (`Empty`, `Text`, `ImageOnly`, `OcrLayer`),
  `PdfLayoutItem` (`Kind`, `DisplayBounds`, `ReadingIndex`, `ContentIndex`, `PageIndex`, `StructureType`,
  `HeadingLevel`, `StructureElement`), `PdfLayoutItemKind` (`Block`, `Figure`), `PdfLayoutBlock` (`Lines`, `Letters`,
  `Text`, `GetText`, `Font`, `LineSpacing`, `Rotation`, `Column`, `HiddenLetterCount`, `HiddenReasons`, `IsHidden`,
  `IsEntirelyHidden`, `IsVisibilityUndetermined`, `PreviousPart`, `NextPart`, `ContinuesFromPrevious`,
  `ContinuesOnNext`), `PdfLayoutFigure`
  (`Image`, `AlternateDescription`, `Text`, `Letters`, `CaptionBlocks`, `CaptionText`, `CaptionSource`), `PdfLayoutLine`
  (`Words`, `Letters`, `Text`, `DisplayBounds`, `Rotation`, `Font`), `PdfLayoutWord` (`Letters`, `Text`,
  `DisplayBounds`, `Rotation`, `FontName`, `FontSize`, `IsBold`, `IsItalic`, `IsMonospace`, `BaselineShift`, `IsHidden`,
  `IsVisibilityUndetermined`, `HiddenReasons`), `PdfBaselineShift` (`None`, `Superscript`, `Subscript`),
  `PdfFontStatistics` (with `MonospaceRatio`,
  `IsMonospace`), `PdfLayoutColumn` (`Index`, `DisplayBounds`), `PdfLayoutDecoration` (`Kind`, `Block`, `IsArtifact`,
  `Score`, `Text`), and `PdfLayoutDecorationKind` (`Header`, `Footer`, `PageNumber`, `Margin`, `Artifact`), and the
  regions `PdfLayoutRegion` (`Kind`, `Source`, `Confidence`, `StructureElement`, `StructurePath`, `ContentItems`,
  `FirstItemIndex`), `PdfLayoutTable`, `PdfLayoutList`, and `PdfLayoutRegionKind`

| Interface | Direction | Format | Constraints |
| --- | --- | --- | --- |
| `PdfLayoutAnalyzer.Analyze` | Inbound | A `PdfDocument`, options, optional token | Document not used concurrently |
| `PdfLayoutAnalyzer.AnalyzePage` | Inbound | A `PdfDocument`, a page index, options, optional token | Index in range |
| `PdfLayoutAnalyzer.AnalyzeLetters` | Inbound | A page with letters (and images), optional token | Not null |
| `PdfLayoutDocument`, `PdfLayoutPage` | Outbound | Immutable result model, with issues | Thread-safe to read |
| Exceptions | Outbound | Argument exceptions, PdfKitCore's, `OperationCanceledException` | Name the option |

All geometry of the results is in display space (`PdfDisplayRectangle`: origin at the top-left of the page as shown,
y down), so results are independent of page rotation. Letters and images in the results are the PdfKitCore
`PdfLetter` and `PdfPageImage` instances, so a consumer can go back to fonts, colors, marked content, and image data.

## Dependencies

PdfKitLayout uses only the public API of the PdfKitCore system of this repository (documents and pages, text and image
extraction, the structure tree and logical structure, and the object model's names), through a project reference that
becomes a NuGet dependency on `DemaConsulting.PdfKit.Core` of the same version. PdfKitCore is neither an OTS item nor a
Shared Package: it is a sibling system of the same repository and is shipped as its own package. Each unit's design
names the PdfKitCore units it uses; in the SysML2 model they appear as dependencies on those units, never as parts of
PdfKitLayout. PdfKitLayout has no runtime OTS items and no Shared Packages; it is implemented against the .NET Base
Class Library, and its package references (analyzers, SourceLink, SBOM generation, and API documentation) are private
build-time assets. The OTS tools that build, test, and document it are described in *OTS Integration Design*.

The algorithms are implemented from their published descriptions; no code of other PDF libraries (in particular
PdfPig, whose pipeline DocDown uses today) was copied or ported.

## Risk Control Measures

N/A - PdfKitLayout is a general-purpose library with no safety-critical behavior requiring segregation for risk control
(IEC 62304 §5.3.3). Its security-relevant behavior is bounded work on untrusted documents (see *Limits* below) and the
rule that only documented argument exceptions and PdfKitCore's documented exceptions escape; content defects never
throw. These are design measures within the library, not segregated items.

## Data Flow

**Geometry path (per page, `PdfLayoutAnalyzer` with the geometric units):**

1. **Input**: the page's letters in content order (`PdfTextExtractor`) and drawn images (`PdfImageExtractor`), or the
   letters and images a caller extracted
2. **Projection**: the first `MaxLettersPerPage` letters become glyphs in the frame of their text direction with their
   content index, font style, and artifact sequence
3. **Artifacts**: glyphs inside `/Artifact` marked content become one decoration per sequence and leave the body
4. **Grouping**: words (WordGrouper); with geometric region detection on, the words are searched for ruled tables, and
   the lines of the others for whitespace tables and lists (GeometricRegions), which group their own lines and blocks;
   the lines that remain are grouped into blocks (LineGrouper, BlockSegmenter)
5. **Repetition**: across the analyzed geometric pages, blocks repeating near the page edges become header, footer,
   page number, or margin decorations (HeaderFooterDetector)
6. **Columns and figures**: columns of the body blocks; figures among the images (FigureDetector)
7. **Order**: blocks and figures in one reading order (ReadingOrderDetector), numbered; with geometric region detection
   on, the blocks of each region are made consecutive and numbered again, and the regions are built (GeometricRegions);
   the figures get their caption blocks (FigureDetector), never taking a block of a region
8. **Output**: a `PdfLayoutPage` with source `Geometry`, its issues (PdfKitCore's extraction issues with the image
   pass's limit issues not already reported, then the layout's own limits), and its unmapped, hidden, and
   undetermined-visibility glyph counts.
   With `HiddenText` `Exclude` the extraction leaves definitely hidden letters out before step 1's letters reach the
   layout (letters of undetermined visibility stay); with
   `Mark` the word grouping splits at definite hidden/visible boundaries
9. **Annotation text (opt-in)**: with `AnnotationAppearances` set, the page's annotations are extracted by a separate
   PdfKitCore pass (`PdfTextExtractor.ExtractAnnotationAppearances`), grouped per annotation into words and lines by the
   same units, and reported as `PdfLayoutPage.AnnotationTexts`, apart from the body (see *Annotation text* below)

**Structure path (per page whose structure is usable, `StructureLayout`):**

1. **Input**: the logical structure (PdfKitCore `PdfLogicalStructure`, read with artifacts) and the page
2. **Walk**: logical elements with content on the page, in logical order, into pending blocks and figures
3. **Projection**: all letters of the page put back into content order and projected
4. **Items**: blocks (words and lines by geometry, lines in logical order) and figures with structure types, heading
   levels, elements, and descriptions
5. **Missed content**: unreferenced letters and images grouped, ordered by geometry, and appended
6. **Output**: a `PdfLayoutPage` with source `Structure`, its artifacts as decorations, its coverage, its columns, and
   its issues (the logical page's extraction issues, the structure tree's issues attributed to the page, then the
   layout's own limits)

**Document level (`PdfLayoutAnalyzer`):** the structure tree is read once; its issues carry no page, so each one that
names an indirect element with content of its own on a page laid out from the structure is attributed to that page
(`StructureLayout.PagesOf`), and every other tree issue is a document issue, reported once. Once every page is laid
out, the blocks of paragraphs that a column or page break cuts are linked (`BlockContinuation`, see the
PdfLayoutAnalyzer design). `PdfLayoutDocument.Issues`
lists the document issues first and then the pages' issues in ascending page index order (`Pages` stays in the
requested order). A cancellation token given to an analysis
method is polled between pages and stages and inside the bulk loops of every unit, and ends the analysis with
`OperationCanceledException`.

## Design Constraints

- **Robustness**: Untrusted input must never hang, exhaust memory, or raise undocumented exceptions; every limit that
  cuts analysis short is reported on the page, both as a flag and as an issue of kind `LimitReached` that names the
  limit and its value, so a truncated page always has an explanation
- **Diagnostics**: Defects the analysis tolerates are reported as `PdfIssue` values on the page or the
  document, never thrown; the unmapped glyphs of a page are counted and explained per font; the issue kinds are
  not exhaustive and consumers handle unknown values
- **Cancellation**: A `CancellationToken` is polled between pages and stages and every 256 to 1,024 items in the bulk
  loops, so cancellation takes effect promptly except inside a single stream decode or font parse of PdfKitCore; it
  throws `OperationCanceledException` and is never converted to an issue; tokens are thread-safe, the analysis is
  not
- **Determinism**: The same document and options give the same result: every sort ends with the content index, no
  iteration depends on hash order, and nothing runs in parallel
- **Scale independence**: Every distance threshold is a ratio of the local font size (of a glyph, line, or block, or the
  page's body size), never an absolute number of points
- **Completeness**: Every analyzed letter is in exactly one block, figure, or decoration (the letters of annotations,
  which are opt-in, are in the items of `AnnotationTexts` instead)
- **Compliance**: All functionality must be traceable to requirements
- **Quality**: Zero warnings, full test coverage, complete documentation
- **Portability**: Compatible across supported .NET platforms

### Algorithm Choices

The geometric analysis follows the unsupervised, rule-based approach of Klampfl et al. (2014), which needs no training
data and works on the positioned letters a PDF provides, adapted where noted:

- **Words**: letters are merged into rows by baseline and the rows split at gaps above a threshold (Klampfl et al.
  2014, merge and split), implemented as an O(n log n) sweep instead of clustering. The threshold is 0.2 em, or the
  midpoint of an exact one-dimensional two-means split of the row's gaps when the row is loosely tracked.
- **Lines**: words of one direction are merged by vertical overlap and split at gaps above 1 em (Klampfl et al. 2014,
  split of inter-column spaces).
- **Blocks**: lines are chained with a mutual unique-neighbor rule and split at paragraph spacing and indentation
  (Klampfl et al. 2014, merge and split of lines); the unique-neighbor rule keeps chains inside a column, so no
  separate column cut is needed.
- **Columns**: the horizontal extents of the blocks that span no others are merged; spanning blocks belong to no
  column.
- **Reading order**: Allen (1983) interval relations on both axes with the column-wise BeforeInReading rule of Aiello et
  al. (2002), the separator constraint of Breuel (2003), and the topological sort of Klampfl et al. (2014), using the
  content order only to break ties so that the producer's drawing order never overrides the geometry; cycles are
  broken by the fewest unread predecessors.
- **Headers and footers**: the first five blocks from each page edge are scored against the neighboring pages by
  geometric overlap times edit similarity with digits treated as equal, with parity for odd and even pages (Déjean and
  Meunier 2006, as adapted by Klampfl et al. 2014). A repeating block is a decoration only in the top or bottom 15
  percent of the page beyond the body, in documents of three or more pages (two for page numbers), and never when it
  would leave the page without body; see the HeaderFooterDetector design for the rationale.
- **Structure first**: the tagged logical structure (ISO 32000-2, sections 14.7 and 14.8) is used where PdfKitCore
  reports it usable for the page.

Alternatives considered: the Docstrum method of O'Gorman (1993) groups components by their nearest-neighbor angles and
distances, which suits skewed scans but needs per-page neighbor statistics and merges columns separated by narrow
gutters; recursive XY-cut fails on layouts that are not Manhattan and on paragraph gaps aligned across columns. Chaining
lines into blocks is simpler, bounded, and column-aware.

**Images as reading-order regions (extension).** The published methods order text blocks only. PdfKitLayout extends
them: drawn images that are content (FigureDetector) take part in the interval relations exactly like blocks, so an
image is read between the paragraphs above and below it in its column, or between two bands of columns when it spans
them, instead of being appended after the text of the page. Text and images share one content-order key, so the
tie-breaker interleaves them as the content draws them. An item lying inside another on both axes (a label on a chart)
is related to it by no rule, so overlaps cannot create cycles. This extension is beyond the cited papers and is
verified by the system tests for figures.

**Deviation: header and footer threshold.** Klampfl et al. (2014) use a score threshold of 0.25. With it, body
paragraphs at the same position on consecutive pages were taken for headers: the median edit similarity of unrelated
English 64-character prefixes is about 0.23, and with near-identical geometry the score of two unrelated paragraphs
exceeds 0.25. PdfKitLayout's default is 0.5 (`PdfHeaderFooterOptions.Threshold`), which still finds running headers,
footers, and page numbers (their score is close to 1).

**De-hyphenation: the document's spelling first, then the shape of the word (decision).** A hyphen at a line end before
a lowercase continuation is removed only on request (`PdfBlockTextOptions.Dehyphenate`), and only when it is the break
of a word. Without a dictionary no rule is exact, so the decision is made in a fixed order, language independent: (1)
the words of the analysis result (`WordEvidence`, built once on first use) say how the document spells the word unbroken
elsewhere, the joined or the hyphenated form, the more frequent wins and a tie keeps the hyphen (the safer error: the
text still contains the word's letters in order); (2) otherwise the hyphen is kept after a configurable list of compound
prefixes (`CompoundPrefixes`, default `self well non all half cross multi semi anti quasi pseudo vice`, chosen to
minimize false keeps: prefixes such as `pre`, `co`, `ex`, `re`, `over`, `under`, and `inter` are also the first syllable
of many words, so they are left out), when the line end already holds a hyphen of its own, or when the next line goes on
with a hyphenated segment; (3) otherwise it is removed. Hyphenation patterns (as TeX uses) were rejected for now because
they need a language and a pattern table. Ranges, codes, and identifiers (a hyphen or dash with a letter or digit on
each side) are always joined without a space, and a hyphen next to a digit is never removed.

**Text normalization and unmapped glyphs: block options over layout options (decision).** Ligature expansion and Unicode
normalization (`PdfBlockTextOptions.ExpandLigatures`, `UnicodeNormalization`) are applied by `PdfLayoutBlock.GetText` to
the joined text and by `PdfLayoutWord.GetText` to a word, not to the lines or letters: normalization such as form C
composes across letters (a base letter and its accent are two glyphs), so it only makes sense on the text a reader sees,
and the words keep the glyph text that positions and `PdfLetter` refer to. The three clean-up values (these two and
`UnmappedCharacter`) are nullable: a value set in the block options wins, a null takes the value of the same name in
`PdfLayoutOptions.Text`, which the analysis hands to every block and word through one shared `LayoutTextContext`;
`PdfLayoutBlock.Text` is the default read and follows it. A block of no result uses the built-in defaults. The
unmapped-glyph text of `PdfLayoutOptions.Text` is baked into the words when they are built (as before); a word that
holds an unmapped or a hidden glyph also keeps the text of each glyph so that a read can drop hidden letters
(`ExcludeHiddenText`) or write another text for an unmapped glyph (`UnmappedCharacter`) without a new analysis. The
extraction's own options (`PdfTextExtractionOptions`) rewrite only the plain text of PdfKitCore.

**Paragraph continuation: links, not merged blocks (decision).** A paragraph cut by a column or page break stays two
blocks, each with the text of its column or page, linked by `PreviousPart` and `NextPart`. Merging them would make a
block span two pages and break the invariants that a block has one set of display bounds, one column, and one page; a
link keeps the data of both and lets the consumer join the text. The decision rule is conservative on purpose (the
structure when both blocks are tagged, otherwise an open end followed by a lowercase start of alike body blocks),
because a wrongly joined paragraph misleads more than a missed link.

**Untagged heading levels: font statistics ranked over the analyzed pages (decision).** Pages laid out by geometry have
no heading tags, so `HeadingInference` gives a block a level when it looks like a heading, conservatively: false
headings misread a document more than missed ones. A block qualifies when it is a visible, horizontal, non-monospace
body block that is not part of a continued paragraph, a table or list region, or a caption, is not in the outer 7
percent of the page height, has at most 2 lines and 20 words, at least 2 letters, no sentence end (`.`, `,`, `;`, `:`)
and no bullet or dash start, and has no other short block (at most 2 lines) beside it in the same row (the cells of a
table whose ruling was not detected); and when its style says heading by one of two rules: its dominant size is at least
1.15 times the body size (any weight), or it is one bold line (90 percent bold letters, at most 12 words) of 0.95 times
the body size or more on a regular body (under half of the body-sized letters bold) followed by a regular text block.
The body size is the size most certainly visible letters have among the blocks of all analyzed pages (hidden letters and
letters of undetermined visibility do not count, unless no page has a certainly visible letter: then the visible or
undetermined letters do, then all; tagged pages count, they are never changed), so one style has one level on every
page; a page analyzed alone ranks its own sizes. The distinct heading sizes are grouped (a size within 3 percent of the
largest of its group joins it), and the styles (a group, bold or regular) are ranked from the largest group down, bold
before regular: rank 1 is level 1, and levels beyond 6 are 6. The ranking is relative on purpose, so any scale of
document gets levels 1 to 3 from a title, section headings, and bold run-in headings, but a one-off cover title pushes
the real headings one level down. The structure always wins: only items without a structure level are ever given one
(`PdfLayoutItem.InferHeading`), and `HeadingSource` says which. `PdfLayoutOptions.InferHeadings` (default on) switches
the pass off; it only adds a value that was null, so existing results are unchanged except for the new level.

**Annotation text: separate items, not reading order (decision).** With `PdfLayoutOptions.Text.AnnotationAppearances`
the text of annotations (form field values, free text, stamps) is reported as `PdfLayoutPage.AnnotationTexts`, one item
per annotation, instead of being placed in the reading order. Where a form answer belongs in the reading order depends
on the form's semantics (a field's label may be a distant block, and the answer's position in the form says little about
reading order); placing the letters in the body would also lower the structure coverage of a tagged page and could flip
its usable verdict, because the letters of an appearance have no marked content on the page; and the consumer wants to
label each answer with the field name anyway. The analyzer therefore calls PdfKitCore twice per page when asked: the
page's own extraction (on both paths) always runs with no annotation selected (`PdfLayoutOptions.EffectiveText` strips
the kinds, also in caller-supplied logical reading content options), and `PdfTextExtractor.ExtractAnnotationAppearances`
runs the appearances alone. Each annotation's letters are projected, grouped into words and lines by the units of the
body, and become the item's `Words` and `Text`; a form-value entry (a widget without a usable or current appearance)
becomes an item without words. The page keeps its coverage, body, decorations, and glyph counts exactly as without the
option; the pass's issues join the page's issues, and a limit that cut it short sets `IsTruncated`. `AnalyzeLetters`
takes the letters that have a `SourceAnnotation` out of the body before the geometry path and reports them the same way.
Placing the items in the reading order is a possible follow-up.

**Structured regions: a collection next to the items (decision).** Tables and lists a tagged page declares are
reported as `PdfLayoutPage.Regions` (`PdfLayoutTable`, `PdfLayoutList`), built by the StructureLayout unit from the
items and their structure elements. They are not additional item kinds because the items are the unit of reading order
and of every existing consumer: a new `PdfLayoutItemKind` or a table item among `Items` would break a consumer that
switches on the kind or sums the blocks, while a table that is one item would hide its cells' blocks from `GetText`.
A separate collection changes none of the items, blocks, or text (it only groups items that are already there), so the
default is on; `PdfLayoutOptions.StructuredRegions` skips the work. The reading-order placement is stated by
`FirstItemIndex`, the item where the region's first content is read, and `GetRegionOf(item)` tells a consumer that walks
`Items` which items to skip once it emitted the region. A table that continues on another page is one `PdfLayoutTable`
per page with that page's rows and the same `StructureElementId` and `StructurePath`, the same page range, and rows
that know their index in the whole table; this is exact when the document's pages are analyzed together, and a page
analyzed alone counts only what its own reading holds. Tables that producers tag as separate tables per page cannot be
joined by the structure. Tables found by geometry (untagged ruled or aligned text) are the opt-in extension described
below (*Geometric regions*); pages laid out by geometry have no regions unless it is asked for, and the geometric
detector adds regions of the same types.

**Geometric regions (decision).** The GeometricRegions unit finds ruled tables, whitespace-aligned tables, and bullet
and numbered lists on pages laid out by geometry and reports them as the same `PdfLayoutTable` and `PdfLayoutList`
regions, with `Source` (`Tagged` or `Geometric`) and `Confidence` (1 for tagged, below 1 for geometric) on every region.
It is opt-in (`PdfLayoutOptions.RegionDetection`, default `Tagged`, which uses only the tagged structure) because it is
heuristic and, unlike the tagged regions, it cannot only group items that are there: a table cell's words must be
grouped per cell (a row of cells with small gaps would otherwise be one block, and the rows of a table with tight
leading would chain into one paragraph), and a list item's label and body must be blocks of their own, as the tagged
`/Lbl` and `/LBody` are. The unit therefore runs inside the geometry path, between the word grouping and the block
segmentation: ruled tables take the words inside their grids, whitespace tables and lists take lines, and the lines
that remain are segmented as before, so that a page without a region is segmented exactly as without the option. The
blocks of a region are made consecutive in the reading order and `FirstItemIndex` states where it is read, so a
consumer reads geometric and tagged regions the same way. Pages laid out from the structure keep their tagged regions
and are never re-analyzed by geometry (a producer that tags a table as paragraphs is not corrected); combine
`PdfLayoutMode.Geometry` with `RegionDetection.Geometric` to analyze a tagged document by geometry. A geometric region
has no structure element, which makes the `StructureElement` of regions, rows, cells, and list items nullable (it was
never null for the tagged regions that existed before), and a synthetic `StructurePath` of the form
`geometric/{page}/{n}` that is shared by the parts of a table that is joined across pages. A geometric table is given
a caption by the figure caption rule with a table label (`PdfLayoutTable.CaptionSource` `Geometry`). Geometric regions
are flat by decision: the detections run on the page's lines, each line is claimed by at most one region, and nesting
(a list inside a table cell, a table inside a list item) is left to the tagged structure, because a second pass inside
a region would need the cell's geometry again and has no reliable signal that a bullet in a cell is a list.

**Text under a region (decision).** `PdfLayoutPage.GetWordsIn` and `GetTextIn` and the annotation extensions apply
PdfKitCore's overlap rule to the letters of each word instead of defining a word-level geometry, so one rule and one set
of edge cases (rotation, boundary, half area) hold for letters and words; the word is selected when at least half of its
letters are for `Center` and `HalfArea` (a highlight that mostly covers a word quotes it whole and one that grazes it
does not), when one is for `Any`, and when all are for `Contained`. The body is searched first and the decorations
after, because links and highlights also lie on running headers and footers, and hidden words are included because the
caller decides about them with `IsHidden` (or excludes them with the hidden text option).

**Scripts and monospace text (decision).** A word's `BaselineShift` (superscript, subscript, or none) and its
`IsMonospace` are properties of the existing words, not new items or text markup: `PdfLayoutLine.Text`, `GetText`, and
every result without the word properties stay unchanged, and a converter marks the text up from the word properties.
Scripts are classified by `LineGrouper` because a script is defined against the other words of its line (smaller than
the line's dominant size, and clearly above or below its reference baseline: at most 0.85 and at least 0.15 of that size
by default, adjustable in `PdfLineOptions`), and both analysis paths end in `LineGrouper`, so the tagged-structure path,
the geometry path, and caller-extracted letters are covered by one rule. There is no text-rise property: the rise
already moves the letter's origin and so the glyph baseline, and a rise alone cannot tell a script from a same-size
raised word. Monospace is decided per glyph from the font (descriptor FixedPitch flag, Courier standard fonts, name
marks, and, for other fonts, the uniformity of the letter widths on the page, which needs at least 16 letters of at
least 5 distinct characters, a narrow and a wide sample, and a spread of at most 2 percent), and word, line, and block
report the fraction (`PdfFontStatistics.MonospaceRatio`, an init property so the published constructor is unchanged).
Both are additive: no existing member changes its value or signature. Details and limits are in the LineGrouper and
LayoutGeometry designs.

### Limits

| Limit | Default | Effect when reached |
| --- | --- | --- |
| `PdfLayoutOptions.MaxLettersPerPage` | 250 000 | First letters analyzed; `IsTruncated`; issue `MaxLetters` |
| PdfKitCore extraction limits (text length; 1 000 000 glyphs per run) | PdfKitCore | Extraction stops; `IsTruncated` |
| Neighbor candidates per grid query (`SpatialGrid`) | 64 | Degenerate pages stay near-linear |
| `PdfReadingOrderOptions.MaxGraphItems` | 400 | Order by rows; `IsReadingOrderApproximate`; issue `MaxGraphItems` |
| `PdfBlockOptions.MaxColumnBlocks` | 400 | No columns detected for the page |
| `PdfHeaderFooterOptions.CandidatesPerEdge`, `MaxCompareLength` | 5, 64 | Bounded comparison work per page |
| `PdfLogicalReadingOptions` limits | PdfKitCore | Tree limits and truncation; issues `MaxNodes`, `MaxDepth` |

Tests assert completion and the flags, never wall-clock time. Every limit that sets a flag also gives a `LimitReached`
issue (information for the approximate order) that names the limit and its value.

### Platform Support

The library targets the following frameworks, covering the supported modern .NET runtimes:

| Target Framework | Runtime / Environment |
| --- | --- |
| `net10.0` | .NET 10 LTS |
| `net11.0` | .NET 11 |

The library is supported on Windows, Linux, and macOS. Portability is achieved by restricting the implementation to
Base Class Library APIs available across all target frameworks and to the public API of PdfKitCore.

### Integration Patterns

- **NuGet Packaging**: `DemaConsulting.PdfKit.Layout`, depending on `DemaConsulting.PdfKit.Core` of the same version
- **Thread Safety**: Analysis loads document objects, so a document must not be analyzed from several threads at once;
  results are immutable and safe to share; a `CancellationToken` may be cancelled from any thread
- **Requirements Traceability**: All features linked to passing tests
- **Review Management**: Systematic file review using ReviewMark patterns
