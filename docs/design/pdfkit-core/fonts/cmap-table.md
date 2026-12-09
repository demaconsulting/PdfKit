### CmapTable

![Fonts Structure](FontsView.svg)

#### Purpose

The `CmapTable` unit maps Unicode code points (or, for one exact subtable, character codes) to the glyph IDs of a
font face through the face's `cmap` table. Its single responsibility is to choose a usable subtable and to look codes
up in it, and back from a glyph to its lowest code. It is ported and restricted from the CanvasNet `CmapTable` (DEMA
Consulting, MIT license); the exact subtable reads, formats 0 and 6, and the reverse lookup were added for the fonts of
existing documents, whose simple TrueType fonts select glyphs through the (3, 0), (1, 0), and (3, 1) subtables by the
rules of ISO 32000-2 §9.6.5.4.

Source file: `src/DemaConsulting.PdfKit.Core/Fonts/CmapTable.cs`.

#### Data Model

- **CmapTable** (internal sealed class, immutable): the lookup of the selected subtable (`Func<int, int>?`, null when
  no subtable is usable), the glyph count of the face, and the reverse map (`Lazy<Dictionary<int, int>>`, glyph to
  lowest code, built on first use from the subtable's mappings). `HasMappings` reports whether a subtable was selected.
- **EncodingRecord** (private record struct): `PlatformId`, `EncodingId`, the absolute subtable `Offset`, and its
  `Format`; `IsSymbol` for (3, 0).
- **ParsedSubtable** (private record): the subtable's `Lookup` (code to glyph ID) and `Mappings` (every covered code
  with its glyph ID, in ascending code order).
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

**ReadUnicode(byte[] data, SfntTable table, int glyphCount)**: the same selection from a raw table position (an
embedded program read with `SfntReader.TryReadTableDirectory`), leaving out the (3, 0) candidate and its retry.

**ReadSubtable(byte[] data, SfntTable table, int platformId, int encodingId, int glyphCount)**: uses the first record
with exactly these IDs whose subtable parses in format 0 (a 256-byte glyph array after the 6-byte header), 4, 6 (first
code, entry count, and two-byte glyph IDs), or 12, with no symbol retry, so a caller can try the (3, 0) code ranges
0xF000, 0xF100, and 0xF200 itself. A table too short for its records, or absent IDs, give a table that maps nothing.

**TryGetCode(int glyphId, out int code)**: the lowest code of the selected subtable that maps to the glyph; glyph 0
and glyphs at or above the glyph count have none. The reverse map is built once, by enumerating each segment, group, or
array of the subtable (format 12 groups are within U+0000 to U+10FFFF, so at most 1,114,112 codes).

**GetGlyphId(int codePoint)**: returns the glyph ID, or 0 when the code point is outside U+0000 to U+10FFFF, unmapped,
or mapped to a glyph ID at or above the glyph count. Format 4 lookups scan the segments; a zero range offset adds the
delta to the code, otherwise the glyph ID array entry (when inside the subtable and non-zero) gets the delta. Format 12
lookups are a binary search, computed in 64 bits so that a huge start glyph ID cannot wrap.

#### Error Handling

The unit is lenient by design: PdfKit only needs some usable subtable, so a malformed candidate is skipped rather than
reported, and a font without any usable subtable maps every character to `.notdef`, which the embedding code reports
as an unmappable character. All offsets are computed in 64 bits and bounded by the subtable's declared length and the
table, so no lookup can read outside the font data. `ArgumentNullException` is thrown for a null face or null data;
raw table positions outside the data give a table that maps nothing.

#### Dependencies

- **SfntReader** — `SfntFace` and `SfntTable` (the table position and the glyph count) and the big-endian readers.

#### Callers

- The Fonts subsystem's embedded-font code, which maps text to glyphs.
- **PdfDocumentFont** — selects the glyphs of simple TrueType fonts and maps symbolic codes' glyphs back to Unicode.
