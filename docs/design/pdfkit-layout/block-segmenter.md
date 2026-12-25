## BlockSegmenter

![PdfKitLayout Structure](PdfKitLayoutView.svg)

### Purpose

The `BlockSegmenter` unit segments the lines of a page into text blocks — paragraphs, headings, captions — and detects
the page's columns. Blocks are the text items of the reading order and the paragraphs consumers convert to text or
markdown. The unit also owns the public item model shared by text blocks and figures (`PdfLayoutItem` and its kind),
the content-order key that makes text and images comparable, and the block text rules (line breaks, joined
paragraphs, soft hyphens, and optional de-hyphenation).

Source files: `src/DemaConsulting.PdfKit.Layout/BlockSegmenter.cs`, `BlockSegmenter.Columns.cs`,
`LayoutContentKey.cs`, `PdfLayoutItem.cs`, `PdfLayoutItemKind.cs`, `PdfLayoutBlock.cs`, `PdfLayoutColumn.cs`,
`PdfBlockOptions.cs`, `PdfBlockTextOptions.cs`, `HyphenatedBreak.cs`, `WordEvidence.cs`, and `LayoutTextContext.cs`.

### Data Model

`PdfBlockOptions` (public sealed record, `Default`), all distances ratios of the font size:

| Option | Default | Range | Meaning |
| --- | --- | --- | --- |
| `MaxLineGap` | 1.0 | > 0 | Largest empty space between two lines of a block, of the larger size |
| `MinHorizontalOverlap` | 0.3 | (0, 1] | Smallest horizontal overlap of consecutive lines, of the narrower line |
| `FontSizeTolerance` | 0.2 | `[0, 1)` | Largest size difference of consecutive lines, of the larger size |
| `ParagraphSpacing` | 0.5 | > 0 | Extra baseline distance, beyond the ordinary one, that separates paragraphs |
| `SplitAtIndent` | true | — | Split before an indented line after a short line |
| `IndentRatio` | 1.0 | > 0 | Smallest indent and shortfall for the indent split |
| `MinColumnGap` | 1.0 | > 0 | Smallest column gutter, of the body font size |
| `MaxColumnBlocks` | 400 | ≥ 1 | Largest block count for which columns are detected |

`PdfBlockTextOptions` (public sealed record, `Default`): `LineBreaks` (true), `Dehyphenate` (false), `CompoundPrefixes`
(`IReadOnlyList<string>`, copied when set into a case-insensitive frozen set; default
`self well non all half cross multi semi anti quasi pseudo vice`; null or a null word throws `ArgumentNullException`;
empty disables), `ExcludeHiddenText` (false), and the three clean-up values that are null by default, meaning "as the
layout's `PdfLayoutOptions.Text` says": `ExpandLigatures` (`bool?`), `UnicodeNormalization` (`PdfUnicodeNormalization?`,
a type of PdfKitCore), and `UnmappedCharacter` (`string?`, null keeps the text the analysis wrote, empty drops the
glyph, any other text replaces it).

`PdfLayoutItemKind` (public enum): `Block`, `Figure`.

`PdfLayoutItem` (public abstract class, `private protected` constructor so only this library derives from it): `Kind`,
`DisplayBounds`, `ReadingIndex` and `ContentIndex` (both -1 until numbered), and `StructureType`, `HeadingLevel`,
`StructureElement` (`internal init`, null on pages analyzed by geometry; set by the structure path). Internal
`ContentKey` (`LayoutContentKey`) and the static `Number(ordered)`, which sets `ReadingIndex` to the position in the
given order and `ContentIndex` to the rank by `ContentKey` (ties by reading position).

`LayoutContentKey` (internal record struct, comparable): `Slot` and `Rank`. A text item has `(first letter's content
index, int.MaxValue)`; an image has `(content index of the first letter drawn after it, its rank among the page's
images)`. So an image drawn just before a letter sorts before the text starting with that letter, and images between
the same two letters keep their content order.

`PdfLayoutBlock` (public sealed class, `PdfLayoutItem` of kind `Block`): `Lines` (top to bottom), `Letters`, `Text`
(`GetText` with the default options: lines joined with line feeds, cleaned as the layout options say; `private set`,
refreshed once by `Attach`), `Font` (`PdfFontStatistics` of all glyphs), `LineSpacing` (median baseline distance,
null for one line), `Rotation`, and `Column` (`int?`, set by column detection). Internal: the glyphs, frame, frame box
`U0`, `U1`, `V0`, `V1`, `Size` (median line size, at least 0.1), `FirstContentIndex`, and `Attach(LayoutTextContext)`,
which the analyzer calls once per block of a result (body and decoration blocks) before the result is returned.

The aggregate texts built from block text (`PdfLayoutTableCell.Text`, `PdfLayoutListItem.LabelText` and `BodyText`,
`PdfLayoutFigure.CaptionText`, `PdfLayoutTable.CaptionText`, `PdfLayoutDecoration.Text`) are not snapshots: each is
joined from the blocks' `Text` when read, so it always equals the cleaned text of its blocks even though `Attach`
refreshes the block text after the cells, items, and figures are built (a stored copy would keep the pre-clean-up glyph
text). The join is cheap and stateless, hence thread-safe without a cache. `PdfLayoutPage.GetTextIn` reads each selected
word with `PdfLayoutWord.GetText()` for the same reason.

`LayoutTextContext` (internal sealed class, one per analysis result, shared by its pages, blocks, and words): the
`ExpandLigatures` and `UnicodeNormalization` of the result's `PdfLayoutOptions.Text`, `HasCleanUp`, the lazily built
`Evidence` (`Lazy<WordEvidence>` over the body blocks of the result's pages), the static `Attach(pages, text)`, and the
static `Clean(text, options, context)` that applies the ligature and normalization values (options first, then the
context, then none) with `PdfTextNormalizer.Normalize`. Attaching mutates only internal state while the result is built;
the public result stays immutable.

`WordEvidence` (internal sealed class): two case-insensitive counts of the unbroken words of a result, those without a
hyphen and those with hyphens between letters (U+2010 and U+2011 count as the hyphen-minus; soft hyphens are dropped). A
word is the text between spaces with the punctuation around it removed; words with a digit or another character inside,
words that start or end with a hyphen, hidden words, and the two fragments of a word broken at a line end (the last word
of a line ending in a hyphen, the first of the next line) are not counted. `Build(blocks)` is one pass over the words,
in memory proportional to the distinct words; the counts are read-only afterwards.

`HyphenatedBreak` (internal static class): `IsHyphen` (U+002D, U+2010, U+2011), `IsDash` (a hyphen, U+2012, U+2013),
`IsWordLetter`, and `AppendSeparator`, the line-end rules.

`PdfLayoutColumn` (public sealed record): `Index` and `DisplayBounds` (union of its blocks).

### Key Methods

**Segment(lines, options)**: validates; partitions the lines by frame angle (ascending); segments each direction; sorts
the blocks by direction, `V0`, `U0`, and first content index. Every line lands in exactly one block.

**SegmentDirection**: sorts the lines by (baseline, `U0`, content index) and indexes their frame boxes in a
`SpatialGrid` (cell size = median line size). For each line A it finds `Candidate(A, down)`; when that is B and
`Candidate(B, up)` is A, the two are linked. Every line has at most one link down and one up, and links go strictly
down, so the links form chains without cycles. Each chain, followed from its first line, is split into blocks.

**Candidate(line, direction)**: queries the grid over the line's horizontal extent and the reach below (or above) it of
`(MaxLineGap + 3) × size / (1 − FontSizeTolerance)`. A *neighbor* is a line that overlaps it horizontally, whose
baseline is at least half the smaller size further down (or up), and whose empty gap is at most
`(MaxLineGap + 3) × larger size`. A neighbor is *compatible* when its gap is at most `MaxLineGap × larger size`, the
sizes differ by at most `FontSizeTolerance × larger size`, and the overlap is at least `MinHorizontalOverlap ×
narrower length`. The candidate is the nearest compatible neighbor (smallest baseline step, first in line order on a
tie), but only when every other neighbor also overlaps the candidate horizontally — that is, all neighbors lie in the
candidate's column. Consequences: a full-width line above two column starts has neighbors in both columns that do not
overlap each other, so it has no candidate; a full-width line below two columns has neighbors in both (the three extra
font sizes of reach see a column that ends a few lines higher), so it is nobody's candidate above; a heading of another
size is never compatible. The extra reach applies to the column check only, never to linking.

**Split(chain)**: the ordinary line distance is the smallest baseline distance of the chain (as a ratio of the larger
size), or the median ratio of all links of the direction when that is smaller (so a two-line chain with one paragraph
gap is still split). A new block starts before line *k* when its distance exceeds the ordinary one by at least
`ParagraphSpacing`, or, with `SplitAtIndent`, when line *k* starts at least `IndentRatio × size` right of the chain's
median left edge, line *k − 1* ends at least that far short of the chain's median right edge, and line *k − 1* starts
within half a size of the median left edge (it is a left-aligned last line, not centered text). This is the split step
of Klampfl et al. (2014).

**DetectColumns(blocks, options)**: clears every block's column; with no block or more than `MaxColumnBlocks` blocks,
returns no columns. Otherwise takes the dominant direction (`DominantFrame`: the frame angle with the most letters, the
smaller angle on a tie) and its blocks sorted by (`U0`, `U1`, first content index). A block is *spanning* when, among
the other blocks overlapping it along the baseline, the smallest end lies before the largest start (two of them are
disjoint). The other blocks are swept left to right and merged into an extent while they start less than
`MinColumnGap × body size` after its end (body size = letter-weighted mode of the block sizes). Each extent is a column,
numbered from 0; its blocks get its index; spanning blocks and other directions get none. O(b²) for b blocks.

**GetText(options)**: with `LineBreaks`, the non-empty line texts joined with `\n`. Otherwise joined into one paragraph
by `HyphenatedBreak.AppendSeparator`, at each line end: a trailing soft hyphen (U+00AD) is removed and the next line
joined without a space; a trailing hyphen or dash (`IsDash`) with a letter or digit before it, followed by a line
starting with a letter or a digit, is joined without a space (ranges, codes, and identifiers: "10-" and "20", "ISO-" and
"9001"); only a hyphen (`IsHyphen`) after a letter, before a lowercase letter, with `Dehyphenate`, can be removed, and
only when it is the break of a word (below); any other line end gets one space, so the minus sign (U+2212), the em dash
(U+2014), and a dash after a space or punctuation keep their space. A hyphen next to a digit is never removed.
`Dehyphenate` has no effect with `LineBreaks`.

*Typesetter break or compound.* For a candidate hyphen the left fragment (the letters and hyphens before it) and the
right fragment (the letters and hyphens that start the next line) are read, and: (1) with a result
(`LayoutTextContext`), the count of the joined form (left + right) and of the hyphenated form (left + "-" + right) in
`WordEvidence` decide when they differ (more frequent wins) and a tie above zero keeps the hyphen; (2) with no evidence
the hyphen is kept when either fragment already holds a hyphen or the left fragment is in `CompoundPrefixes`; (3)
otherwise it is removed. The evidence is built on the first candidate only (a call without `Dehyphenate`, or a text
without such a line end, never builds it).

*Cleaning.* Before joining, `ExcludeHiddenText` and `UnmappedCharacter` select how each line reads
(`PdfLayoutLine.GetText(WordTextRules)`, which joins `PdfLayoutWord.ReadText(rules)` of its words with the touching
rule of `Text`; a line that gives no text is skipped). After joining, `LayoutTextContext.Clean` expands ligatures and
normalizes, so hyphens and spaces are decided on the text as the fonts map it, and with nothing set the text is the
joined string itself. The words, lines, and letters are not changed. An undefined `UnicodeNormalization` makes `GetText`
throw `ArgumentOutOfRangeException`.

**Alternatives considered**: Docstrum (O'Gorman 1993) clusters connected components by nearest-neighbor angles and
distances, which suits skewed scans but needs page-wide neighbor statistics and merges columns separated by narrow
gutters; the recursive XY-cut fails on non-rectangular layouts and on paragraph gaps aligned across columns. Line
chaining with the mutual candidate rule is simpler, bounded, and column-aware.

### Error Handling

`ArgumentNullException` for null lines, blocks, options, or entries; `ArgumentOutOfRangeException` naming the option for
values outside the ranges above. Line values come from sanitized glyphs, so no input can fail the segmentation; neighbor
queries are capped by the grid (64 candidates, bounded scan), so hostile pages (many lines at one point) stay
near-linear. A capped query cannot confirm what lies near a line, so such a line gets no candidate (it is not joined),
which splits blocks rather than risking a merge across a neighbor that was not examined.

**Cancellation.** `Segment` and `DetectColumns` take an optional `CancellationToken` (default none). `Segment` polls it
before its work and then after every 256 lines in each of the two passes over the lines of a direction (linking each
line to its candidates, and following the chains); `DetectColumns` polls it before its work and before each block it
tests for spanning columns (each test is linear in the blocks). `OperationCanceledException` propagates unchanged.

### Dependencies

- **LayoutGeometry** — `TextFrame`, `SpatialGrid`, `LayoutGeometry.Median`, `WeightedMode`, `Overlap`, `Union`, the
  option checks, `LayoutGlyph.MinSize`, and `PdfFontStatistics`.
- **LineGrouper** — `PdfLayoutLine` with its frame box, baseline, size, glyphs, letters, and text; **WordGrouper** —
  the words of those lines.
- **PdfKitCore** — `PdfLetter` (PdfTextExtractor) for the block letters, `PdfDisplayRectangle` (PdfPage), `PdfName`,
  and `PdfLogicalElement` (PdfLogicalStructure) for the structure properties of items.
- Tests: the PdfKitCore document, content builder, standard fonts, and text extractor build synthetic pages, projected
  by the LayoutGeometry unit and grouped by the WordGrouper and LineGrouper units.

### Callers

- The FigureDetector, ReadingOrderDetector, and HeaderFooterDetector units use blocks, items, and content keys.
- The structure and analyzer units of PdfKitLayout segment lines into blocks, detect columns, and number items.
- The GeometricRegions unit segments the lines of a table cell and of the text no region took with `Segment`, and merges
  the blocks it made itself with them in the same order with `Order` (direction, top, start along the baseline, content
  index).
