## ReadingOrderDetector

![PdfKitLayout Structure](PdfKitLayoutView.svg)

### Purpose

The `ReadingOrderDetector` unit orders the items of a page — text blocks and image figures — for reading. The content
order of a PDF is the producer's drawing order, which often differs from the reading order (columns drawn right to
left, headers drawn last, images drawn after the text); the unit derives the order from the geometry and uses the
content order only to break ties.

Source files: `src/DemaConsulting.PdfKit.Layout/ReadingOrderDetector.cs`, `IntervalRelation.cs`, `IntervalRelations.cs`,
and `PdfReadingOrderOptions.cs`.

### Data Model

`PdfReadingOrderOptions` (public sealed record, `Default`): `Tolerance` (0.5, finite and positive, a ratio of the body
font size: 5 points at 10-point text, the tolerance Klampfl et al. 2014 use) and `MaxGraphItems` (400, at least 1).

`IntervalRelation` (internal enum): Allen's (1983) thirteen relations in inverse-symmetric order — `Precedes`, `Meets`,
`Overlaps`, `Starts`, `During`, `Finishes`, `EqualTo`, `FinishedBy`, `Contains`, `StartedBy`, `OverlappedBy`, `MetBy`,
`PrecededBy` — so `Inverse(r) = 12 − r`.

`DefaultBodySize` (10 points) is the body size assumed for a page without text blocks. The internal `Box` holds an
item's box in the reading frame.

### Key Methods

**IntervalRelations.Of(a0, a1, b0, b1, tolerance)**: orders each interval's ends (NaN as 0) and treats a negative or
non-finite tolerance as 0. Tests in order, the first that holds wins: both ends coincide (within the tolerance) →
`EqualTo`; `a1 < b0 − t` → `Precedes`, `b1 < a0 − t` → `PrecededBy`; end of one coincides with the start of the other →
`Meets` or `MetBy` (when both hold, the interval whose center comes first meets the other); starts coincide → `Starts`
(shorter) or `StartedBy`; ends coincide → `Finishes` (later start) or `FinishedBy`; otherwise the signs of the start
and end differences give `During`, `Contains`, `Overlaps`, or `OverlappedBy`. Each relation and its inverse are tested
at the same step with mirrored conditions, so `Of(b, a) = Inverse(Of(a, b))` and every pair has exactly one relation.
`IsBefore(r)` is {Precedes, Meets, Overlaps}; `IsApart(r)` is {Precedes, Meets, MetBy, PrecededBy}.

**Order(items, options)**: validates. The reading frame (`ReadingFrame`) is the dominant direction of the blocks
(`BlockSegmenter.DominantFrame`) rounded to a quarter turn, or upright without blocks. The body size is the
letter-weighted mode of the block sizes (or `DefaultBodySize`), and the tolerance `T = Tolerance × body size`. Each
item's display bounds become a box in the frame (the four corners converted). With more than `MaxGraphItems` items the
order is approximate — by `floor(top / T)`, then left, content key, and input position — and flagged. Otherwise the
graph is built and sorted. The result is numbered with `PdfLayoutItem.Number`.

**Graph**: the x and y relations of every ordered pair are computed once (O(n²)). For each pair at most one edge is
added, A → B when:

- **Rule 1** (same column band, Aiello et al. 2002): `IsBefore(Y(A, B))` and not `IsApart(X(A, B))` — A is above B and
  they overlap horizontally;
- **Rule 2** (columns left to right): `X(A, B)` is `Precedes` or `Meets`, unless a separator exists (Breuel 2003): a
  third item C with `X(C, A)` and `X(C, B)` not apart, lying between the upper and the lower of A and B
  (`IsBefore(Y(upper, C))` and `IsBefore(Y(C, lower))`); with no upper and lower (they overlap vertically) there is no
  separator.

The rules can never give edges both ways for one pair: rule 1 needs overlapping x intervals and rule 2 apart ones, and
the inverse of a "before" relation is never "before". So a cycle needs at least three items. The separator rule stops
the edge from the bottom of a left column to the top of a right column above a full-width paragraph (the cycle
Klampfl et al. describe). O(n³) separator tests in the worst case, bounded by `MaxGraphItems` (about 6.4 × 10⁷ tests).

**Sort**: Kahn's algorithm with a priority queue keyed by the item's rank in the tie-break order (content key, top,
left, input position), so among the ready items the first drawn is read first (Klampfl's content order as a
tie-breaker rather than as edges, so it never overrides the geometry). When no item is ready (a cycle), `CycleBreaker`
takes the unqueued item with the fewest unread predecessors, then the topmost, leftmost, first drawn, and first in the
input, and continues; every item is read exactly once.

**Images as regions (extension)**: figures are items like blocks; their boxes take part in both rules and in separator
tests, and their content keys (see the FigureDetector unit) interleave with those of the text. An image between two
paragraphs of a column is therefore read between them, an image in a column with that column, and a full-width image
between two bands of columns separates them like a full-width paragraph. A label lying inside a figure relates to it
by `During`/`Contains` on both axes, which neither rule uses, so overlaps add no edges and cannot form a two-item
cycle. The published methods (Aiello et al. 2002; Klampfl et al. 2014) order text blocks only; ordering figures by the
same relations is this library's extension.

### Error Handling

`ArgumentNullException` for null items, options, or item entries; `ArgumentOutOfRangeException` naming the option for a
`Tolerance` that is not finite and positive or a `MaxGraphItems` below 1. Item bounds are always finite display
rectangles.

**Cancellation.** `Order` takes an optional `CancellationToken` (default none) and polls it before its work, once per
item in each of the two quadratic passes that build the relation graph (so at most one linear pass of work follows a
cancellation), and after every 256 items read in the topological sort. The approximate path (more items than
`MaxGraphItems`) is a single sort and is not polled. `OperationCanceledException` propagates unchanged.

### Dependencies

- **LayoutGeometry** — `TextFrame`, `LayoutGeometry.WeightedMode`, and the option checks.
- **BlockSegmenter** — `PdfLayoutItem` (bounds, content key, numbering), `PdfLayoutBlock` (font statistics), and
  `BlockSegmenter.DominantFrame`.
- **PdfKitCore** — `PdfDisplayRectangle` (PdfPage).
- Tests: pages built with the PdfKitCore content builder (text and drawn images), segmented by the BlockSegmenter unit,
  with figures from the FigureDetector unit; region figures for cycles and limits are stated directly.

### Callers

- The FigureDetector unit uses `DefaultBodySize`; the analyzer unit of PdfKitLayout orders the blocks and figures of
  every geometric page.
