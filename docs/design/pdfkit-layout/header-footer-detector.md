## HeaderFooterDetector

![PdfKitLayout Structure](PdfKitLayoutView.svg)

### Purpose

The `HeaderFooterDetector` unit finds page decorations: running headers, footers, page numbers, and margin texts that
repeat across pages, and the content a page marks as `/Artifact`. Decorations are reported apart from the reading
order so they do not interrupt the text flow of every page.

Source files: `src/DemaConsulting.PdfKit.Layout/HeaderFooterDetector.cs`, `HeaderFooterPage.cs`,
`HeaderFooterResult.cs`, `PdfLayoutDecoration.cs`, `PdfLayoutDecorationKind.cs`, and `PdfHeaderFooterOptions.cs`.

### Data Model

`PdfHeaderFooterOptions` (public sealed record, `Default`):

| Option | Default | Range | Meaning |
| --- | --- | --- | --- |
| `CandidatesPerEdge` | 5 | [1, 100] | Blocks taken from each page edge as candidates |
| `Threshold` | 0.5 | `[0, 1)` | Score a candidate must exceed to be a decoration |
| `UseParity` | true | — | Also compare pages two apart in documents of more than three pages |
| `MaxCompareLength` | 64 | [1, 4096] | Leading characters of two texts compared |

The candidate count and parity follow Klampfl et al. (2014). The threshold deviates from the paper's 0.25: the
normalized edit similarity of the first 64 characters of two unrelated English paragraphs is about 0.23 on average (and
higher for text from a shared vocabulary), so with 0.25 body paragraphs that start at the same place on consecutive
pages are taken for decorations (the unit tests show it), while running headers, footers, and page numbers score from
about 0.6 (a page number gaining a digit) to 1.

`PdfLayoutDecorationKind` (public enum): `Header`, `Footer`, `PageNumber`, `Margin`, `Artifact`.

`PdfLayoutDecoration` (public sealed class): `Kind`, `Block` (`PdfLayoutBlock`), `IsArtifact`, `Score` (in [0, 1];
1 for artifacts), and `Text` (the block text).

`HeaderFooterPage` (internal record): the page's display `Height` and its body `Blocks`. `HeaderFooterResult`
(internal record): `Body` (the blocks that are not decorations, in input order) and `Decorations` (top to bottom, then
left to right, then first content index).

### Key Methods

**Detect(pages, options)**: validates. Each page's blocks are ordered four ways — by top ascending, by bottom
descending, by left ascending, by right descending, each with deterministic tie-breaks (the other coordinate, then
first content index) — and the first `CandidatesPerEdge` of each ordering are its candidates. With at least two pages,
each candidate B of ordering *e* on page *p* is scored (`Score`): for each distance *d* in {1} (or {1, 2} with
`UseParity` and more than three pages), with *next* = ordering *e* of page (*p* + *d*) mod *n* and *previous* =
ordering *e* of page (*p* − *d*) mod *n* (circular), score = max over *i* of ½ (sim(B, next[*i*]) + sim(B,
previous[*i*])), a missing *i*-th block counting 0; the larger score over the distances counts. A block keeps its best
score over the orderings; above `Threshold` it is a candidate, and a candidate that passes the position and page-count
tests of `Restrict` (below) is a decoration. Cost per page: 4 orderings × *N* candidates × *N*
positions × 2 neighbors × 2 distances similarity evaluations, each at most `MaxCompareLength²` steps; normalized texts
are cached per block.

**Similarity**: geometric similarity = area of the intersection of the two display bounds / the larger of the two
areas (0 when disjoint or both areas are 0, and then the text is not compared); content similarity = 1 − Levenshtein
distance / longer length of the normalized texts (1 for two empty texts); sim = product. `Normalize` replaces every
digit with `@`, collapses white-space runs into one space, trims, and keeps at most `MaxCompareLength` characters, so
"Page 3" and "Page 4" are equal. `Levenshtein` uses two rows of the dynamic programming table.

**Restrict (position and page-count tests)**: repetition alone does not make a decoration, because a line repeated at
the same place on every page can be body content (the same line on each page of a two-page document, a repeated note, a
form field). After scoring, the candidates above the threshold are filtered per page with these named constants:

- **`MinPagesForRepetition` = 3**: on two pages a block repeats on exactly one other page, which is too little
  evidence to tell page furniture from repeating body text. From three pages a header must repeat on two other pages.
- **`MinPagesForPageNumbers` = 2**: a text that matches the page number pattern in an edge band is unambiguous enough
  for two pages, so a two-page document still loses its page numbers; a two-page running head is kept as body.
- **`EdgeBandFraction` = 0.15**: the top and bottom 15 percent of the page height form the header and footer bands.
  Page margins are usually 6 to 12 percent of the height (1 inch of a letter page, 2 cm of an A4 page), so 15
  percent covers a tall header or a footer set well above the edge and still excludes body text in the middle of
  the page.

A candidate is kept only when all of these hold: (1) the page count is at least `MinPagesForRepetition`, or at least
`MinPagesForPageNumbers` and the text is a page number; (2) it lies outside the body's extent, where the body is the
page's blocks that are not kept: its center is in the top band and its bottom is at or above the top of the body, or its
center is in the bottom band and its top is at or below the bottom of the body, or it lies entirely left or right of the
body (margin text); and (3) the page keeps at least one body block, so a page whose every block would be a decoration
keeps all of them as body (the only content of a page is never page furniture). A rejected candidate joins the body,
which can change the body's extent, so the test is repeated until it is stable; each round rejects at least one
candidate, so it ends. Every test errs toward body: losing body text as a decoration is worse than keeping a decoration
in the text. The page's position inside the band is tested on its display bounds, so rotated pages and text are handled
by their displayed position.

**Kind**: `PageNumber` when the text (lines joined) matches the page number pattern; else `Margin` when the block lies
entirely left of the leftmost or right of the rightmost body block of its page; else `Header` when its center is in the
upper half of the page, `Footer` otherwise. The pattern (`IsPageNumber`, at most 64 characters, case-insensitive, 100 ms
match timeout) is an optional opening dash, en or em dash, parenthesis, or bracket; an optional "page"; a decimal number
or a well-formed Roman numeral (the number must not be empty); an optional "of n" or "/ n"; and an optional closing mark
— "3", "iv", "Page 3", "3 of 10", "- 3 -".

**Artifacts(glyphs, wordOptions, lineOptions)**: groups the glyphs with an artifact sequence by sequence number
(ascending); each sequence's glyphs are grouped into words (WordGrouper) and lines (LineGrouper) and form one
`PdfLayoutBlock`. Kind: `Header` or `Footer` from the artifact's `/Subtype`, else `PageNumber` when its text is a page
number, else `Artifact`. `IsArtifact` is true and the score 1. Non-artifact glyphs are ignored.

### Error Handling

`ArgumentNullException` for null pages, page block lists, glyphs, options, or entries; `ArgumentOutOfRangeException`
naming the option for values outside the ranges above. With fewer than two pages nothing repeats and every block stays
in the body; with two pages only page numbers can be decorations (see `Restrict`).

**Cancellation.** `Detect` and `Artifacts` take an optional `CancellationToken` (default none). `Detect` polls it before
its work and before it scores each page; `Artifacts` polls it before its work and passes it to the word and line
grouping of each artifact sequence, which polls it before each sequence. `OperationCanceledException` propagates
unchanged.

### Dependencies

- **LayoutGeometry** — `LayoutGlyph` (artifact sequence and subtype), `LayoutGeometry.Overlap`, and the option checks.
- **WordGrouper**, **LineGrouper** — group the letters of each artifact sequence.
- **BlockSegmenter** — `PdfLayoutBlock` (bounds, text, first content index) for comparison and for the decoration block.
- Tests: multi-page pages built with the PdfKitCore content builder (including `/Artifact` marked content), segmented
  by the BlockSegmenter unit; hostile pages and similarity checks use glyphs stated directly.

### Callers

- The analyzer unit of PdfKitLayout runs `Detect` over the geometric pages and `Artifacts` over each page's artifact
  glyphs, keeping decorations out of the reading order.
