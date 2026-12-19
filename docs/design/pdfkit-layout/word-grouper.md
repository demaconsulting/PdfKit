## WordGrouper

![PdfKitLayout Structure](PdfKitLayoutView.svg)

### Purpose

The `WordGrouper` unit groups the projected letters of a page into words. Extracted letters carry no word boundaries:
producers separate words with space letters, with positioning gaps and no space letter, or with both, and they track,
kern, and overprint letters. The unit finds the words a reader sees and gives each its text, bounds, direction, and
font, placing every letter in exactly one word.

Source files: `src/DemaConsulting.PdfKit.Layout/WordGrouper.cs`, `PdfLayoutWord.cs`, `PdfBaselineShift.cs`,
`PdfWordOptions.cs`, `WordTextRules.cs`, and `WordTextPart.cs`.

### Data Model

`PdfWordOptions` (public sealed record, `Default`): `DirectionTolerance` (1 degree, in (0, 45]), `BaselineTolerance`
(0.3), `WordGapRatio` (0.2), `AdaptiveMinGaps` (4, at least 2), `MinWordGapRatio` (0.1), `MaxWordGapRatio` (0.6),
`RemoveDuplicates` (true), `DuplicateTolerance` (0.1), `UnmappedCharacter` (U+FFFD, not null), and `ApplyActualText`
(true). Every distance is a ratio of the font size of the letters compared (the smaller size for baselines and gaps, the
larger for duplicates and combining marks).

`PdfLayoutWord` (public sealed class, immutable): `Letters` (in the order the text is written: each letter followed by
its combining marks and duplicates, row-leading spaces first and trailing spaces last), `Text`, `DisplayBounds`,
`Rotation` (the frame angle), `FontName`, `FontSize`, `IsBold`, `IsItalic`, `IsMonospace` (from its
`PdfFontStatistics`; monospace when more than half of its visible letters are in monospace fonts, see
LayoutGeometry), `BaselineShift` (a `PdfBaselineShift`; `None` until `LineGrouper` places the word in a line and
classifies it, see LineGrouper; an internal setter, so callers see it as read-only), and
`ContentIndex` (the smallest letter index), `IsHidden` (some non-space letter is definitely hidden; a blank word looks
at its spaces), `IsVisibilityUndetermined` (some letter has undetermined visibility; independent of `IsHidden`), and
`HiddenReasons` (the union of those letters' `PdfHiddenReasons`, undetermined ones included). Internal members carry
the glyphs, the
frame, the frame box `U0`, `U1`, `V0`, `V1`, the median `Baseline`, the `Size` used for thresholds (the dominant font
size, at least 0.1), the font statistics, and `IsBlank` (only spaces). The box, baseline, and display bounds come from
the visible (non-space) glyphs, or from the spaces of a blank word.

The unit is a static class; the per-run `RowContext` record holds the options, the first content index of each
replacement span, and `SplitHidden`.

**Hidden split.** `Group` has an optional last parameter `splitHidden` (default false, so beta.1 grouping is unchanged).
When true, `SplitAtGaps` ends the current word when a visible glyph's `IsHidden` differs from the word's first glyph's
(spaces, which attach to the current word, never decide the state), `FindOriginal` does not take a candidate of the
other hidden state as the original of a duplicate, and `FindBase` skips a base of the other hidden state, so a hidden
duplicate or mark stays a hidden glyph of its own instead of vanishing into a visible word. Only the definite state
decides:
a letter of undetermined visibility is not hidden, so no word ends where only the undetermined state changes, and the
word's `IsVisibilityUndetermined` comes from the letters of the word.

### Key Methods

**Group(glyphs, options)**: validates the arguments and options; finds the first content index of each replacement
span (when `ApplyActualText`); partitions the glyphs by frame angle (ascending); splits each direction into rows; splits
each row into words; and sorts the words by content index, then direction, baseline, and `U0`. O(n log n) for n glyphs.

**Rows**: sorts a direction's glyphs by (`Baseline`, `U0`, `ContentIndex`); a glyph joins the current row when its
baseline differs from the row's first baseline by at most `BaselineTolerance` times the smaller of its size and the
row's first size, else it starts a row; the smaller size keeps a large glyph (a drop capital) from widening the row over
the next lines. A superscript raised by more than 0.3 em is its own row and so its own word.

**SplitRow**: sorts the row by (`U0`, `ContentIndex`, `Baseline`); sets combining marks (own text only marks and not in
an applied replacement span) aside; walks the other glyphs and attaches a duplicate to its original when
`RemoveDuplicates` (`FindOriginal`); attaches each mark to the glyph it is drawn over (`FindBase`), or keeps an
unmatched mark as an ordinary glyph; computes the row threshold (`Threshold`); splits the kept glyphs into groups
(`SplitAtGaps`); and builds each word with its glyphs in order, each followed by its attachments, and its text.

**FindOriginal**: spaces, unmapped glyphs, and glyphs in an applied replacement span are never duplicates. Looks back
over at most 8 kept glyphs, stopping when one starts more than `DuplicateTolerance` times the larger size before the
glyph; a kept glyph with the same text (ordinal) whose start and baseline are both within that distance is the
original. **FindBase**: binary-searches the last kept glyph starting at or before the mark's center and checks it and
its two neighbors; the nearest non-space glyph whose extent is within 0.25 times the larger size of the mark's center
(0 when the center lies inside) wins, the earlier on a tie.

**Threshold**: measures the gaps between consecutive visible glyphs (start minus the running end, as a ratio of the
smaller size), keeping those above 0.01 (kerning noise) and noting the smallest gap that holds an explicit space. With
fewer than `AdaptiveMinGaps` gaps the threshold is `WordGapRatio`. Otherwise the exact two-means split (Klampfl et al.
2014 split gaps into two clusters in the same way) gives a low and a high mean; when the high mean is at least twice
the low mean and at least `MinWordGapRatio`, the threshold is their midpoint, lowered to the smallest gap across a space
when that is smaller (a gap at least as wide as one the row fills with a space is a word gap, even when a word set on
another row, such as a superscript, inflates one gap and shifts the clusters), and clamped to [`MinWordGapRatio`,
`MaxWordGapRatio`]; else `WordGapRatio`. Loose tracking at 0.3 em with word gaps of about 0.9 em gives about 0.6 em,
keeping words whole; tight setting with 0.02 em letter gaps and 0.15 em word gaps gives 0.1 em, splitting the words.

**SplitAtGaps**: an explicit space (whitespace own text, not in an applied replacement span) is appended to the
current word and forces the next visible glyph to start a new word; spaces before the row's first word are prepended
to it; a row of spaces only is one blank word. A visible glyph continues the current word when no space came between
and its start minus the word's running end is at most the threshold times the smaller of its size and the previous
glyph's size (so a drop capital does not reach the word next to it); otherwise it starts a new word.
**Text of a glyph** (`RowContext.TextOf`): nothing for a space and for a duplicate; for a glyph in an applied
replacement span, the span's replacement text at the glyph whose content index is the span's first and nothing at the
others; otherwise the glyph's own text (all characters of a ligature), or `UnmappedCharacter` when it has none.

**Glyph texts for other reads.** `BuildWord` also records the text of each glyph (`WordTextPart`: the glyph, the text it
contributed, and whether it is unmapped, that is, has no text of its own, is no space, and is not replaced by a span),
but keeps the list in the word only when the word holds a hidden glyph that gives text or an unmapped glyph (an unmapped
glyph is recorded even when its text is empty, so a read can write it again); every other word has none, because no read
rule can change its text. `PdfLayoutWord.ReadText(WordTextRules)` (internal) then rebuilds the text leaving out the text
of hidden glyphs and replacing the text of unmapped glyphs as the rules say, and `PdfLayoutWord.GetText(options)`
(public) adds the ligature and normalization clean-up (`LayoutTextContext.Clean`, with the layout's values as defaults).
`WordTextRules` (internal record struct: `ExcludeHidden`, `Unmapped`) is built from `PdfBlockTextOptions`. A word with
hidden and unmapped letters only costs one small list; the text of the word, `Text`, is unchanged.

### Error Handling

`ArgumentNullException` for null glyphs, options, glyph entries, or `UnmappedCharacter`; `ArgumentOutOfRangeException`
naming the option for a ratio that is not finite and positive, `MinWordGapRatio` above `MaxWordGapRatio`,
`DirectionTolerance` above 45, or `AdaptiveMinGaps` below 2. Glyph values are already sanitized by the LayoutGeometry
unit, so no glyph can fail the grouping; all loops are bounded (duplicate look-back of 8, three neighbors per mark).

**Cancellation.** `Group` takes an optional `CancellationToken` (default none) and polls it before its work and before
each row of glyphs it splits into words; a row is bounded work, so the polling interval is one row.
`OperationCanceledException` propagates unchanged.

### Dependencies

- **LayoutGeometry** — `LayoutGlyph` and `TextFrame` (frame coordinates and text classes), `LayoutGeometry.TwoMeans`,
  `Median`, `Union`, and the option checks, and `PdfFontStatistics` for the word font.
- **PdfKitCore PdfTextExtractor** — words expose the `PdfLetter` values of their glyphs.
- Tests: the PdfKitCore document, content builder, standard fonts, and text extractor build synthetic pages, projected
  by the LayoutGeometry unit.

### Callers

- **LineGrouper** — groups the words into lines.
- The analyzer and structure units of PdfKitLayout run word grouping on the letters of a page or of a structure
  element.
