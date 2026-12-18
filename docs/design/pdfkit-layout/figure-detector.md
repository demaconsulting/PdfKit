## FigureDetector

![PdfKitLayout Structure](PdfKitLayoutView.svg)

### Purpose

The `FigureDetector` unit turns the images drawn on a page into figure regions of the reading order. Images take part
in reading order as first-class regions, ordered among the text blocks by their position rather than appended after
the text. This is an extension beyond the published methods: Aiello et al. (2002) and Klampfl et al. (2014) order text
blocks only. The unit decides which images are content, clips them to the page, and gives each a content-order key
comparable with the keys of text blocks, so the reading order can treat a figure exactly like a block.

Source files: `src/DemaConsulting.PdfKit.Layout/FigureDetector.cs`, `FigureExclusion.cs`, `FigureCaptions.cs`,
`PdfLayoutFigure.cs`, and `PdfFigureOptions.cs`.

### Data Model

`PdfFigureOptions` (public sealed record, `Default`):

| Option | Default | Range | Meaning |
| --- | --- | --- | --- |
| `MinSizeRatio` | 2.0 | > 0 | Smallest width and height of a figure, of the body font size |
| `MaxPageAreaRatio` | 0.8 | (0, 1] | Largest part of the page area a figure may cover |
| `MaxTextCoverage` | 0.5 | (0, 1] | Largest part of a figure's area text blocks lying on it may cover |

Rationale of the defaults: a figure's smaller side must be at least two body lines (twice the body size, 20 points at
10-point text), which leaves out bullets, inline icons, and rules (thin in one direction) while keeping small diagrams;
an image covering more than 80 % of the page is a page background (a scanned page image, a watermark, a colored page);
an image more than half covered by text blocks lying on it is a background behind that text (a shaded box, a sidebar),
while a chart with a few labels stays a figure. Sizes are ratios of the body size, so the defaults work at any scale.

`FigureExclusion` (internal enum): `None`, `NotDrawn`, `Artifact`, `OffPage`, `TooSmall`, `Background`,
`TextBackground`.

`PdfLayoutFigure` (public sealed class, `PdfLayoutItem` of kind `Figure`): `Image` (`PdfPageImage?`),
`AlternateDescription`, `Text`, and `Letters` (`internal init`, set by the structure path for tagged figures;
`Letters` is empty for a figure found from a drawn image), and `CaptionBlocks` (empty by default), `CaptionText`
(computed), and `CaptionSource` (`internal set` by `FigureCaptions`). Its
`DisplayBounds` are the image bounds clipped to the page.

`ContainedRatio` (0.9) is the part of a block's area that must lie inside an image for the block to count as text on
it.

### Key Methods

**Detect(images, glyphs, blocks, pageWidth, pageHeight, honorArtifacts, options)**: validates; computes the body size
(`BodySize`: `LayoutGeometry.BodySize`, the letter-weighted mode of the block sizes of the visible letters (all letters
when none is visible), or `ReadingOrderDetector.DefaultBodySize` (10) without text); indexes the blocks in display space
(`BlockGrid`, cell size = median block extent, at least the body size); classifies each image with `Classify` (its
display bounds when drawn, artifact when `honorArtifacts` and its marked content has an outermost `/Artifact`); keys the
kept images with `ContentKeys`; and returns the figures in content order.

**Classify(bounds, isArtifact, pageWidth, pageHeight, bodySize, blockGrid, options)**: the tests, in order:

1. No bounds (not drawn) → `NotDrawn`.
2. Artifact → `Artifact`.
3. Clip to [0, width] × [0, height]; nothing left → `OffPage`.
4. Clipped width or height below `MinSizeRatio × bodySize` → `TooSmall`.
5. Clipped area above `MaxPageAreaRatio × page area` → `Background`.
6. Sum the intersection areas of every block of the page (queried from the grid with a candidate limit above the
   block count, so none is sampled away) that lie at least `ContainedRatio` inside the image; above
   `MaxTextCoverage × image area` → `TextBackground`. When even that query is cut short by the grid's work bound, the
   image is too dense with text to examine and is a `TextBackground`.
7. Otherwise `None`, with the clipped bounds.

**ContentKeys(locations, glyphs)**: letters are numbered in content order by their glyph content index, and an image
operation is drawn between two letters. Core reports the content location of both (`PdfContentLocation`: the scope
path of forms and glyph procedures plus the operation index); `GetPath()` gives an integer path that orders content
lexicographically, a prefix first. The images are sorted by path (then list position) and get their rank; one merge
pass over the glyphs sorted by content index advances past every glyph whose letter path is at or before the image
path (a glyph without a letter counts as before), and the image's slot is the content index of the first glyph left,
or one past the last content index. Key = `(slot, rank)`. O(g log g + i log i) for g glyphs and i images. The glyphs
must be all glyphs of the page (artifacts included), whose content indexes the blocks use.

**Overlap with text**: an image that text blocks lie on is either a background (left out, so it cannot sit under the
text in the reading order) or a figure whose labels are separate blocks. A label inside a figure is related to it by no
reading rule (its intervals lie inside the figure's on both axes), so the overlap never creates an edge in either
direction and cannot cause a cycle; the content order places the label after the figure it is drawn on.

**Captions** (`FigureCaptions.Assign(items, regions)`, internal, called once per page after the items are numbered):
`PdfLayoutFigure.CaptionBlocks`, `CaptionText`, and `CaptionSource` (`PdfLayoutSource?`) tie a figure to its caption
blocks, which stay among the page's items (as the caption blocks of a table do). Two sources:

1. *Tagged* (`CaptionSource = Structure`): on the structure path a `Figure`, `Formula`, or `Form` element's `/Caption`
   children are not collected into the figure; each becomes a block of its own (a `Caption` block, read before the
   figure when it is the first content of the element and after it otherwise), so the figure's `Text` and `Letters`
   no longer hold the caption and every letter is still in exactly one item. The figure's caption blocks are the
   blocks whose element is a `Caption` and whose parent element is the figure's element. A tagged caption is
   authoritative: such a figure is never given a geometric caption.
2. *Geometric* (`CaptionSource = Geometry`), for every other figure on both paths. A candidate block is upright
   (within 1 degree), not entirely hidden, has text, is in no table or list region of the page, and is not the caption
   of another figure. Let `gap` be the distance from the figure's bottom edge to the block's top (block below) or from
   the block's bottom edge to the figure's top (block above) in display space, and `size` the block's line size. The
   pair qualifies when `-0.5 × size ≤ gap ≤ 1.5 × size`, the horizontal overlap of the two is positive and at least
   half of the narrower width, and either the block has at most four lines and its text matches
   `^\s*(figure|fig|figura|figur|figuur|abbildung|abb|illustration)\.?\s*[A-Za-z]?[-.]?\d` (case ignored; also `图`,
   `圖`, `図` followed by a number), or the block is below the figure and has at most three lines, a dominant font size
   of at most 0.92 × the page's body size, and a bold or italic dominant style. Qualifying pairs are resolved
   greedily by label first, then by smaller gap (then reading index), each block and each figure used once, so a line
   between two figures belongs to the closer one. The candidate blocks are sorted once by top edge and by bottom edge
   and each figure examines only the blocks in the window beside it (binary search), so the work is
   O((f + b) log b + matches).

The rule is deliberately conservative and documented as a heuristic: a body paragraph that starts "Figure 3 shows" right
below a figure is taken for its caption, and a caption in an unusual style without a label is missed.

*Geometric tables.* `Assign` also captions the geometric tables of the page that have no caption (`PdfLayoutTable` with
`Source = Geometric`; `PdfLayoutTable.CaptionBlocks` is `internal set`, `CaptionText` is computed, and `CaptionSource`
is `internal set`; a tagged table's `CaptionSource` is `Structure` when it has caption blocks). Figures and tables are
private `Target` records (display bounds, reading index, whether a table, and a claim action) so that one candidate
search serves both. The rule is the one above with the table's `DisplayBounds` (the union of its cell blocks) and the
label `^\s*(table|tab|tabelle|tabla|tableau|tabela|tabella|tabell|tabel|tabulka)\.?\s*[A-Za-z]?[-.]?\d` (case ignored;
also `表` followed by a number); the caption style (below only) is the same. All pairs of figures and tables compete in
one resolution (label first, then gap, then reading index), so a block is never the caption of both, and a block with
a table label can never be paired with a figure, nor a figure label with a table.

### Error Handling

`ArgumentNullException` for null images, glyphs, blocks, options, or image entries; `ArgumentOutOfRangeException` naming
the option for values outside the ranges above and for a page width or height that is not finite and positive.
`PdfDisplayRectangle` values are always finite, so the clipping arithmetic is defined.

**Cancellation.** `Detect` takes an optional `CancellationToken` (default none) and polls it before its work and before
it classifies each image. `OperationCanceledException` propagates unchanged.

### Dependencies

- **LayoutGeometry** — `LayoutGlyph` (letter, content index, `FindArtifact`), `SpatialGrid`, `LayoutGeometry.Median`,
  `WeightedMode`, `Overlap`, and the option checks.
- **BlockSegmenter** — `PdfLayoutItem`, `PdfLayoutBlock` (bounds and font statistics), and `LayoutContentKey`.
- **ReadingOrderDetector** — `DefaultBodySize` for pages without text.
- **PdfKitCore** — `PdfPageImage` (PdfImageExtractor) with its display bounds, location, and marked content;
  `PdfContentLocation` and `PdfMarkedContent` (PdfContentDevice); `PdfDisplayRectangle` (PdfPage).
- Tests: the PdfKitCore document, content builder, image embedding (`PdfImage.FromPixels`, `DrawImage`), image
  extractor, and text extractor build pages with real drawn images; blocks come from the BlockSegmenter unit.

### Callers

- The analyzer unit of PdfKitLayout passes each geometric page's extracted images, glyphs, and blocks and orders the
  figures with the blocks, then assigns the captions (`FigureCaptions.Assign`).
- The StructureLayout unit lays out the `/Caption` children of tagged figures as blocks and assigns the captions of
  its page's figures once the page's regions are known.
