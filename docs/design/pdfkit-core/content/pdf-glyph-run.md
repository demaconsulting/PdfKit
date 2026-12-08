### PdfGlyphRun

![Content Structure](ContentView.svg)

#### Purpose

The `PdfGlyphRun` unit is the public, validated description of shaped text: the glyph IDs a caller's shaping engine
chose, where each glyph goes, and which Unicode text each cluster of glyphs stands for. Its single responsibility is to
check such a run once, keep it immutable, give each glyph the text it carries for the ToUnicode map, and lay the run
out as `TJ` elements relative to the font's widths. PdfKit does not shape text itself (no `GSUB`, `GPOS`, or
bidirectional processing); the run is the interface through which callers such as CanvasNet and MarkPrint, which have
already shaped their text, draw the result with `PdfContentBuilder.ShowGlyphs`.

Source files: `src/DemaConsulting.PdfKit.Core/Content/PdfGlyphRun.cs`, `PdfGlyphOffset.cs`, and `GlyphRunSegment.cs`
(the internal `GlyphRunSegment` and `GlyphRunElement`).

#### Data Model

`PdfGlyphRun` (public sealed class) holds read-only copies of what it was created with:

- `GlyphIds` (`IReadOnlyList<int>`): the glyph IDs in drawing order, each from 0 to 65535 (two-byte Identity-H codes).
- `Text` (`string?`): the Unicode text the glyphs stand for, or none.
- `Clusters` (`IReadOnlyList<int>?`): per glyph, the UTF-16 index in `Text` where its cluster starts, or none.
- `Advances` (`IReadOnlyList<double>?`): per glyph, the advance in glyph space units (1/1000 em), or none (the font's
  widths).
- `Offsets` (`IReadOnlyList<PdfGlyphOffset>?`): per glyph, the displacement in glyph space units, or none.
- `_glyphTexts` (`string?[]`, read-only): the text each glyph carries, computed when the run is created.
- `Count` and the constant `MaxClusterTextLength` (256 UTF-16 code units, the ToUnicode destination limit of
  ISO 32000-2 §9.10.3).

`PdfGlyphOffset` is a public readonly record struct of two `double` values, `X` (right) and `Y` (up), in glyph space
units; its default is no displacement. `GlyphRunElement` is an internal readonly record struct of a glyph index (−1
for an adjustment) and a `TJ` adjustment, with the factories `Glyph(index)` and `Adjust(value)`; `GlyphRunSegment` is
an internal record of a vertical offset `Y` and its elements.

Invariants: every per-glyph list has `Count` entries; every number is finite; the text, when present, has no unpaired
surrogates; clusters, when present, point into the text, run in one direction, start at index 0, and never split a
surrogate pair; no glyph's text is longer than 256 UTF-16 code units. The run is immutable and thread-safe.

#### Key Methods

**Constructor(glyphIds, text, clusters, advances, offsets)**: copies every list, then checks the glyph IDs, the lengths
and finiteness of the advances and offsets, and the text and clusters, and computes the glyph texts:

- Without text, every glyph carries no text, and clusters are refused.
- A text with an unpaired surrogate (a high surrogate not followed by a low one, or a low surrogate not preceded by a
  high one) is refused, with or without clusters: it is not a character, and the cluster texts are written to the
  ToUnicode map and the run's text to `/ActualText`, where it would be UTF-16 that readers cannot decode.
- With text and without clusters, the text must have one Unicode scalar value per glyph (a surrogate pair is one
  value), and glyph *i* carries the *i*-th value (1:1).
- With clusters, each cluster start must lie in the text and not between the halves of a surrogate pair; the starts
  must be non-decreasing (left-to-right) or non-increasing (right-to-left, in visual order), and the smallest must be 0
  so every character belongs to a cluster. The text of a cluster runs from its start to the next greater start among
  all clusters, or to the end of the text. The first glyph of each cluster in run order (a glyph whose predecessor has a
  different cluster) carries that text; the other glyphs of the cluster carry none. This covers one to one, ligatures
  (several characters, one glyph), decompositions (one character, several glyphs), and many to many.

**GetGlyphTexts()** (internal): returns the computed texts, one per glyph.

**Layout(fontWidths)** (internal, pure): turns the run into segments of `TJ` elements, given each glyph's width in the
font (the `/W` value readers advance by). Readers move the text position by each glyph's width; the run wants glyph
*i* at `pen + offset.X`, where the pen moves by the glyph's advance (its width when no advances are given):

1. Start with the pen and the text position at 0, and an empty segment list.
2. For each glyph, start a new segment when it is the first glyph or its `offset.Y` differs from the current
   segment's (by more than 1e-9).
3. Compute `desired = pen + offset.X`; when it differs from the text position by more than 1e-9, add the adjustment
   `position − desired` (a `TJ` number is subtracted from the position, so a positive value moves left).
4. Add the glyph; the position becomes `desired + width`, and the pen advances by the glyph's advance.
5. After the last glyph, when the position differs from the pen, add the adjustment `position − pen` to the last
   segment, so the text position ends at the sum of the advances and text shown next follows the run.

For example, A (width 600), a combining dieresis (width 300, advance 0, offset −450, 120), and V (width 580) lay out
as `[A]`, then `[450, dieresis]` at `Y` 120, then `[−150, V]`.

#### Error Handling

The constructor throws `ArgumentNullException` for null glyph IDs, `ArgumentOutOfRangeException` for a glyph ID
outside 0 to 65535 and for an advance or offset that is not finite, and `ArgumentException` for every other invalid
combination (list lengths, text and clusters, unpaired surrogates, cluster text length), each naming the parameter and
the problem.
`Layout` throws `ArgumentException` when the number of widths differs from `Count`. Nothing is handled locally.

#### Dependencies

None beyond the .NET base class library.

#### Callers

- **PdfContentBuilder** — `ShowGlyphs` reads the glyph IDs and glyph texts, lays the run out with the font's widths,
  and writes the segments.
- Applications create runs from the output of their shaping engine.
