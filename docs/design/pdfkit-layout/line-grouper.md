## LineGrouper

![PdfKitLayout Structure](PdfKitLayoutView.svg)

### Purpose

The `LineGrouper` unit groups the words of a page into lines: words of one text direction that share a band across the
baseline and follow each other without a column gap, ordered along the baseline. Lines are the input of block
segmentation and are reported to consumers with their text, bounds, and font statistics.

Source files: `src/DemaConsulting.PdfKit.Layout/LineGrouper.cs`, `LineGrouper.Scripts.cs`, `PdfLayoutLine.cs`, and
`PdfLineOptions.cs`.

### Data Model

`PdfLineOptions` (public sealed record, `Default`): `VerticalOverlap` (0.5, in (0, 1]) and `MaxWordGap` (1.0, finite and
positive), both ratios of the font size; `DetectBaselineShift` (true), `ScriptMaxSizeRatio` (0.85, finite and in
(0, 1)), and `ScriptMinShiftRatio` (0.15, finite and in (0, 1)), the script classification described below.

`PdfLayoutLine` (public sealed class, immutable): `Words` (ordered along the baseline), `Letters` (the words' letters,
word by word), `Text`, `DisplayBounds`, `Rotation` (the frame angle), and `Font` (`PdfFontStatistics` of all its
glyphs). Internal members carry the content index (smallest of its words), the glyphs, the frame, the frame box `U0`,
`U1`, `V0`, `V1`, the median word `Baseline`, and `Size` (the median word size, at least 0.1). The box, baseline,
size, and display bounds come from the words with visible text, or from all words of a line of blank words.
`TouchingGapRatio` (0.05) is the largest gap at which two words are joined without a space.

The unit is a static class; `MinBandRatio` (0.5) is the smallest band height of a word as a ratio of its size, and
`TallBandRatio` (2) the band height, as a ratio of the direction's median, above which a word is tall.

### Key Methods

**Group(words, options)**: validates the arguments and options; partitions the words by frame angle (ascending); splits
each direction into rows and each row into lines; and sorts the lines by direction, baseline, `U0`, and content index.
O(n log n) for n words.

**Rows**: the band of a word is its `V0`–`V1` interval around its center, at least `MinBandRatio` times its size high
(so a degenerate box still has a band). Words are sorted by band center, then `U0`, then content index. A word joins the
current row when its band overlaps the row's main band by at least `VerticalOverlap` times the smaller of the two
heights; otherwise the word starts a row. The main band is the band of the row's tallest word that is not tall, a word
being tall when its band is more than `TallBandRatio` (2) times the direction's median band height; while a row holds
only tall words, the tallest of them. A drop capital spanning three lines therefore joins one of them but never becomes
the main band, so it cannot pull the next line into the row. Measuring the overlap against the smaller height keeps a
smaller raised or lowered word (a superscript or subscript) in its line, while two lines of a paragraph, even with
leading below the font size, overlap far less than half a line.

**SplitRow**: sorts the row by (`U0`, content index) and starts a new line wherever a word starts more than
`MaxWordGap` times the row's median word size after the running end of the current line. This is the split step of
Klampfl et al. (2014) for the gaps between columns and between table cells; justified word gaps stay well below one em.

**Scripts** (`LineGrouper.Scripts.cs`, called for each line before it is built, so the tagged-structure and geometry
paths and caller-extracted letters are all covered): `PdfLayoutWord.BaselineShift` (a `PdfBaselineShift`:
`None`, `Superscript`, `Subscript`; internal setter) is reset to `None` for every word, and then, when
`DetectBaselineShift` is on and the line has at least two words, set from a comparison with the line's reference text:

1. The dominant size `R` is the size most visible glyphs of the line have (rounded to 0.1 point; the larger size on a
   tie, so a one-letter base word is not outvoted by its script).
2. The reference words are the words with visible text and `Size ≥ 0.9 R`; the reference baseline `B` is their median
   baseline (frame `v`, which grows downward).
3. A word with visible text is a script when `Size ≤ ScriptMaxSizeRatio · R` (default 0.85) **and**
   `|Baseline − B| ≥ ScriptMinShiftRatio · R` (default 0.15): `Superscript` when `Baseline < B` (raised), `Subscript`
   when `Baseline > B`. Every other word stays `None`: same-size raised text (a table cell offset), words of equal
   size, small capitals, and a line made of small text only (a footnote line is its own reference).

The numbers follow typesetting practice: scripts are 58 to 75 percent of the base size, raised by 0.3 to 0.45 em
(superscript) or lowered by 0.1 to 0.25 em (subscript); 0.85 admits the usual 2/3 and 0.7 script sizes and excludes
90-percent variants, and the default word grouping tolerance (0.3 of the smaller size, about 0.2 `R`) already makes
scripts words of their own, so 0.15 `R` leaves a margin below it. A text rise and a matrix offset both move a letter's
origin, so the baseline offset already holds the text-rise signal in any direction. Limitations: a script shifted by
less than the word tolerance stays inside the word of its base text, which then reports `None`; and a line whose
smaller-size glyphs outnumber its larger ones takes the smaller size as its own reference. The line text is not
changed (touching words are already joined without a space).

**Text** (`PdfLayoutLine.JoinText`): the texts of the words with text, in order; a space separates two words unless the
later word touches the earlier one — no space glyph of the earlier word lies between them (its spaces at or after its
start and before the later word's start) and the gap is at most `TouchingGapRatio` times the larger size — as for a
superscript set on its own baseline. Text is not reordered for right-to-left scripts (no bidirectional processing).

### Error Handling

`ArgumentNullException` for null words, options, or word entries; `ArgumentOutOfRangeException` naming the option for
a `VerticalOverlap` outside (0, 1], a `MaxWordGap` that is not finite and positive, or a `ScriptMaxSizeRatio` or
`ScriptMinShiftRatio` that is not finite and in (0, 1). Word values come from sanitized
glyphs, so no word can fail the grouping.

**Cancellation.** `Group` takes an optional `CancellationToken` (default none) and polls it before its work and before
each row of words it splits into lines. `OperationCanceledException` propagates unchanged.

### Dependencies

- **LayoutGeometry** — `TextFrame`, `LayoutGeometry.Overlap`, `Median`, `Union`, the option checks, and
  `PdfFontStatistics` for the line font.
- **WordGrouper** — `PdfLayoutWord` with its frame box, baseline, size, glyphs, and text, and the `PdfBaselineShift`
  value it exposes (set by this unit).
- Tests: the PdfKitCore document, content builder, standard fonts, and text extractor build synthetic pages, projected
  by the LayoutGeometry unit and grouped by the WordGrouper unit.

### Callers

- The block segmentation, structure, and analyzer units of PdfKitLayout group words into lines before forming blocks.
- The GeometricRegions unit groups the words of table cells with `Group` and builds the line of a list label and of the
  rest of an item from words that already belong together with `Build`, which classifies their scripts like `Group`.
