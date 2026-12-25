## LayoutGeometry

![PdfKitLayout Structure](PdfKitLayoutView.svg)

### Purpose

The `LayoutGeometry` unit is the shared geometric base of layout analysis. It projects each letter PdfKitCore
extracts into the frame of its text direction, so that every later unit groups text of any direction with the same
interval comparisons; it bounds the work of neighbor searches with a uniform grid; and it provides the robust
statistics, option checks, and font statistics the other units share.

Source files: `src/DemaConsulting.PdfKit.Layout/LayoutGeometry.cs`, `LayoutGlyph.cs`, `TextFrame.cs`,
`SpatialGrid.cs`, and `PdfFontStatistics.cs`.

### Data Model

`TextFrame` (internal readonly record struct): `Angle` (display degrees clockwise, in `[0, 360)`), `Cos`, and `Sin`. In
a frame, `u` runs along the baseline in the writing direction and `v` across it towards the next line:
`u = x·cos + y·sin`, `v = y·cos − x·sin`, and back `x = u·cos − v·sin`, `y = u·sin + v·cos`. Frames of multiples of 90
degrees use exact cosine and sine values; angles are rounded to 9 decimal digits and wrapped, so 359.9999999999
becomes 0. `Horizontal` is the frame of angle 0, whose coordinates are display coordinates.

`LayoutGlyph` (internal sealed class, immutable): `Letter` (the source `PdfLetter`, or null for a glyph built from
frame values), `ContentIndex` (position in content order), `Text` (null when unmapped), `ActualText` and
`ActualTextSpan` (the outermost replacement span), `Direction` (exact angle), `Frame` (the direction bucket), the frame
box `U0` ≤ `U1` and `V0` ≤ `V1`, `Baseline`, `Size`, `FontName` (subset tag removed), `IsBold`, `IsItalic`,
`ArtifactSequence` (number of the outermost `/Artifact` sequence, in content order) and `ArtifactSubtype`,
`DisplayBounds`, `IsWhitespace` (own text non-empty and all whitespace), `IsCombiningMark` (own text non-empty and all
Unicode non-spacing or enclosing marks), `IsMonospace` (the font is monospace, see below), and the derived
`IsArtifact`, `Width`, and `Height`.

Invariants of every glyph: coordinates are finite and within ±`MaxCoordinate` (10,000,000 display units); the box is
ordered; `Size` is within [`MinSize`, `MaxSize`] = [0.1, 100,000] points.

`SpatialGrid<T>` (internal sealed class): the cell size; a dictionary from cell `(x, y)` to the entry indexes in that
cell in insertion order; the entries (item and ordered box) in insertion order; the oversize list (entries whose box
covers more than `MaxCellsPerItem` = 64 cells); and the occupied cells sorted by row then column, computed on demand.
`DefaultMaxCandidates` is 64 and `ScanBudgetFactor` is 16.

`PdfFontStatistics` (public sealed record): `FontName`, `FontSize` (most common size rounded to 0.1 point),
`AverageFontSize`, `BoldRatio`, `ItalicRatio`, `LetterCount`, an init property `MonospaceRatio` (default 0; an init
property rather than a constructor parameter, so the published positional constructor is unchanged), and the derived
`IsBold`, `IsItalic`, and `IsMonospace` (ratio above 0.5); `Empty` for no letters.

`LayoutGeometry` (internal static class) holds no state; `ModeDigits` (1) is the rounding of the weighted mode.

### Key Methods

**TextFrame.FromDirection(degrees, tolerance)**: rejects a tolerance that is not finite and positive, normalizes the
direction (non-finite as 0), rounds it to the nearest multiple of the tolerance (midpoint away from zero), and returns
`FromAngle` of the result, so 360 wraps to 0. **ToFrame** and **ToDisplay** are exact inverses;
**ToDisplayRectangle(u0, v0, u1, v1)** maps the four corners and returns their bounding display rectangle.

**LayoutGlyph.Project(page, letters, tolerance)**: numbers the outermost `/Artifact` sequences by reference identity
in content order, finds the fonts of the page that are monospace only by letter widths (`FindMonospaceByWidth`), and
calls `From` for each letter with its list index as content index.

**Monospace** (`LayoutGlyph.IsMonospaceFont` and `FindMonospaceByWidth`): a glyph is monospace when, in this order,
(1) the font descriptor's FixedPitch flag (bit 1) is set; (2) the font is one of the four Courier standard fonts;
(3) the font name, with its subset tag, its spaces, and the foundry name `Monotype` removed, contains (ignoring case)
`Courier`, `Mono`, `Consolas`, `Menlo`, `Typewriter`, `Inconsolata`, `LucidaConsole`, `SourceCode`, `FiraCode`,
`Cousine`, `Andale`, or `LetterGothic`; or (4) as a fallback decided once per font (by reference) per page for fonts
rules 1 to 3 do not recognize: the font's letters with one visible character and a positive advance (the distance from
origin to end point divided by the point size, so scaling, character spacing, and horizontal scaling cancel) number at
least 16 (`MonospaceMinLetters`), have at least 5 distinct characters (`MonospaceMinDistinct`), include at least one
narrow character (`i l j I 1 . , : ; ' |` and `!`) and at least one wide character (`m w M W @`), and
`(max − min) / median ≤ 0.02` (`MonospaceMaxSpread`). A font without both a narrow and a wide sample is never
promoted, so a run of digits (tabular figures) or of full-width text is not guessed. Rules 1 to 3 need no page context;
rule 4 only adds fonts. A glyph built without a letter is not monospace unless `Create` is given `isMonospace`. The
thresholds are constants, not options: there is nothing to turn off, and the cost is one pass over the letters.

**LayoutGlyph.From(letter, contentIndex, display, tolerance, artifactSequence, monospaceByWidth)**: maps the origin and
end point through
the page's display transformation; the direction is `ResolveDirection(dx, dy, size, letter.Rotation)`, which takes
`atan2(dy, dx)` of the display advance when its length exceeds `MinAdvanceRatio` (10⁻⁶) times the size and the letter's
rotation otherwise (a zero-width glyph). The frame is `FromDirection(direction, tolerance)`; the box is the frame
bounding box of the four quadrilateral corners; the baseline is the frame `v` of the origin; the style comes from
`IsBoldFont` (descriptor weight ≥ 600, ForceBold flag bit 19, or a name containing Bold, Black, Heavy, or Demi) and
`IsItalicFont` (descriptor italic flag, a finite italic angle other than 0, or a name containing Italic or Oblique),
names compared ignoring case; the subtype is the `/Subtype` name of the outermost artifact's property list. The
letter's own `DisplayBounds` are kept, bounded to ±`MaxCoordinate`.

**LayoutGlyph.Create(...)**: sanitizes and builds a glyph: NaN coordinates become 0, others are clamped to
±`MaxCoordinate`, a reversed box is reordered, a size that is not finite or below `MinSize` falls back to the box height
and then to `MinSize`, and a size above `MaxSize` is clamped; display bounds default to the frame box mapped to display
space, and display bounds that are given (a letter's own) are bounded the same way: every edge is clamped to
±`MaxCoordinate` and reordered, so enormous finite bounds cannot overflow later arithmetic. **StripSubsetTag** removes
six uppercase ASCII letters and a plus sign at the start of a name. **FindArtifact** walks the marked-content parents
and returns the outermost sequence tagged `Artifact`.

**SpatialGrid.Add(item, box)**: orders the box (NaN as 0); a box covering more than `MaxCellsPerItem` cells goes to the
oversize list; otherwise the entry index is appended to each covered cell. Cell indexes are `floor(coordinate / cell)`,
saturated far outside the range of a long. **Query(box, maxCandidates)**: scans the oversize list, then the covered
cells row by row (or, when the query covers more cells than are occupied, the sorted occupied cells inside it); each
cell visited and each entry tested spends one unit of a budget of `maxCandidates × ScanBudgetFactor`; entries are tested
once (touching edges intersect); the search stops at `maxCandidates` hits or an empty budget (which the overload with an
`isTruncated` output reports, so a caller can tell a search cut short from a complete one); hits are returned in
insertion order. Work per query is therefore O(`maxCandidates`), and a page with every item at one point stays near
linear.

**LayoutGeometry.Median(values)**: sorts a copy of the finite values; the middle value or the mean of the two middle
values; 0 for none. **WeightedMode(samples)**: rounds each finite value to 0.1, sums positive finite weights per value
in ascending order, and returns the heaviest value, the smaller on a tie; 0 for none. **BodySize(blocks)** (internal):
the body font size of a set of blocks, the `WeightedMode` of the dominant size of the letters chosen by
**StatisticsOf(blocks)** (internal), weighted by their letter count: the `CertainFont` of the blocks (letters with no
hidden and no undetermined reason) when any block has such a letter; else their `VisibleFont` (visible or undetermined
letters); else the all-letter `Font` (a page of hidden text only); chosen once for the whole set, so tiers never mix; 0
for no letters; it throws `ArgumentNullException` for null. The page, the document, the heading inference, and the
figure detection take their body size from it (the last adds the default of 10 points without text).
**TwoMeans(values)**: the exact one-dimensional two-means (k = 2) split: sorts a copy of the finite values, builds
prefix sums of values and squares, and evaluates every cut in O(1) as the sum of both sides' squared errors, keeping the
first cut with the smallest error; returns both cluster means (the single value twice for fewer than two values).
**Overlap** is the length of the intersection of two intervals; **Union** is the bounding display rectangle of a set (an
empty rectangle at the origin for none); **RequirePositive** and **RequireOption** throw `ArgumentOutOfRangeException`
naming the option.

**PdfFontStatistics.From(glyphs)**: counts the non-whitespace glyphs (all glyphs when there are only spaces); the font
name with the highest count (the first in ordinal order on a tie), the weighted mode of the sizes with weight 1, the
mean size, and the fractions of bold, italic, and monospace glyphs.

### Error Handling

Arguments that break a method contract throw: `ArgumentNullException` for null letters, pages, value sets, or a null
letter in a projected list; `ArgumentOutOfRangeException` for a direction tolerance or cell size that is not finite and
positive, a candidate limit below 1, and invalid options. Letter values are never rejected: hostile coordinates and
sizes are sanitized as described, so a crafted letter cannot fail the analysis. No exception from PdfKitCore is caught;
the unit reads only properties of already extracted letters, which do not throw.

**Cancellation.** `LayoutGlyph.Project` takes an optional `CancellationToken` (default none) and polls it before its
work and after every 1,024 letters (letter indexes 1,023, 2,047, and so on), so a token cancelled while a page of
hundreds of thousands of letters is projected ends the projection at the next check and throws
`OperationCanceledException` without projecting the rest; the width test of monospace fonts polls at the same interval.

### Dependencies

- **PdfKitCore PdfTextExtractor** — `PdfLetter` is the input of the projection.
- **PdfKitCore PdfPage** — the page's `DisplayTransform` and the `PdfDisplayRectangle` and `PdfQuadrilateral` types.
- **PdfKitCore PdfMatrix** — maps page-space points to display space.
- **PdfKitCore PdfDocumentFont** — `BaseFontName` and the `PdfFontDescriptor` weight, flags, and italic angle.
- **PdfKitCore PdfContentDevice** — `PdfMarkedContent` (tag, parent, and property list) for artifact membership.
- **PdfKitCore PdfName** — the artifact `/Subtype` value.
- Tests: the PdfKitCore document, content builder, standard fonts, and text extractor build and read synthetic pages.

PdfKitLayout uses only the public API of these PdfKitCore units.

### Callers

- **WordGrouper** — groups `LayoutGlyph` values using the frame coordinates, statistics, and font statistics.
- **LineGrouper** — uses the frame geometry, statistics, and font statistics of words and lines.
- The block, reading-order, header and footer, structure, and analyzer units of PdfKitLayout use the projection, the
  grid, and the statistics in the same way.
