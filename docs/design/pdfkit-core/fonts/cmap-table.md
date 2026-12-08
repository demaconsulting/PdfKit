### CmapTable

![Fonts Structure](FontsView.svg)

#### Purpose

The `CmapTable` unit maps Unicode code points to the glyph IDs of a font face through the face's `cmap` table. Its
single responsibility is to choose the best usable Unicode subtable and to look code points up in it. It is ported and
restricted from the CanvasNet `CmapTable` (DEMA Consulting, MIT license).

Source file: `src/DemaConsulting.PdfKit.Core/Fonts/CmapTable.cs`.

#### Data Model

- **CmapTable** (internal sealed class, immutable): the lookup of the selected subtable (`Func<int, int>?`, null when
  no subtable is usable) and the glyph count of the face. `HasMappings` reports whether a subtable was selected.
- **Format4Segment** (private record struct): `Start`, `End`, `IdDelta`, `IdRangeOffset`, and the absolute position
  of the segment's range offset record. Invariant: segments are ordered, do not overlap, and end with the `0xFFFF`
  terminator.
- **Format12Group** (private record struct): `Start`, `End`, and `StartGlyphId`. Invariant: groups are ordered, do not
  overlap, and end at or below U+10FFFF; at most `MaxFormat12Groups` (65,536) groups.

#### Key Methods

**Read(SfntFace face)**: selects a subtable.

- *Algorithm*:
  1. Check that the table header and the encoding records fit in the `cmap` table.
  2. Collect each record whose subtable format field lies inside the table, with its priority: (3, 10) format 12,
     (0, 4) or (0, 6) format 12, (3, 1) format 4, (0, 3) format 4, other (0, x) format 4, and (3, 0) format 4 (the
     Windows Symbol encoding). Other records are ignored.
  3. In priority order (stable for equal priorities), bound each candidate by its declared length and by the table,
     then parse it; the first candidate that parses is used.
  4. A format 4 subtable needs an even, non-zero `segCountX2`, all four arrays inside its length, ordered and
     non-overlapping segments, and the terminator. A format 12 subtable needs at most 65,536 groups inside its length,
     ordered, non-overlapping, and ending at or below U+10FFFF.
  5. A symbol subtable's lookup is wrapped: a code point from U+0020 to U+00FF without a direct mapping is looked up
     again at U+F000 plus the code.
- *Postconditions*: the table never throws on font data; without a usable subtable it maps nothing.

**GetGlyphId(int codePoint)**: returns the glyph ID, or 0 when the code point is outside U+0000 to U+10FFFF, unmapped,
or mapped to a glyph ID at or above the glyph count. Format 4 lookups scan the segments; a zero range offset adds the
delta to the code, otherwise the glyph ID array entry (when inside the subtable and non-zero) gets the delta. Format 12
lookups are a binary search, computed in 64 bits so that a huge start glyph ID cannot wrap.

#### Error Handling

The unit is lenient by design: PdfKit only needs some usable subtable, so a malformed candidate is skipped rather than
reported, and a font without any usable subtable maps every character to `.notdef`, which the embedding code reports
as an unmappable character. All offsets are computed in 64 bits and bounded by the subtable's declared length and the
table, so no lookup can read outside the font data. `ArgumentNullException` is thrown for a null face.

#### Dependencies

- **SfntReader** — `SfntFace` (the table position and the glyph count) and the big-endian readers.

#### Callers

- The Fonts subsystem's embedded-font code, which maps text to glyphs.
