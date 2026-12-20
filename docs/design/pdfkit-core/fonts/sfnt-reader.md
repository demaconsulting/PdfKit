### SfntReader

![Fonts Structure](FontsView.svg)

#### Purpose

The `SfntReader` unit reads one face of a TrueType or OpenType font file (the sfnt container format, ISO/IEC 14496-22)
or collection and validates its structure. Its single responsibility is to turn untrusted font bytes into a validated
`SfntFace`: the table map of the face and the values PdfKit needs to embed it (glyph count, metrics, advance widths,
embedding permissions, PostScript name, and kerning from the `kern` table or the `GPOS` kern feature). For the font
programs embedded in existing documents it also reads a table directory leniently, without requiring any table. It never
interprets glyph outlines; the character map is read by *CmapTable* and the glyph data by *TrueTypeSubsetter*.

Source files: `src/DemaConsulting.PdfKit.Core/Fonts/SfntReader.cs`, `SfntFace.cs`, `SfntKernTable.cs`,
`SfntGposKerning.cs`, and `SfntPostNames.cs`.

#### Data Model

- **SfntTable** (internal record struct): `Offset` and `Length` of one table in the font data. Invariant: the range
  lies inside the data and overlaps no other non-empty table of the same face.
- **SfntOs2** (internal sealed record): `Version`, `EmbeddingPermissions` (the raw `fsType`), `WeightClass`,
  `Selection` (`fsSelection`), `FamilyClass`, the nullable `TypoAscender`, `TypoDescender`, and `TypoLineGap` (null
  when the table is shorter than 74 bytes), and the nullable `XHeight` and `CapHeight` (null below version 2).
- **SfntFace** (internal sealed class, immutable): `Data` (the whole font data, shared, not copied), `Tables`
  (`IReadOnlyDictionary<string, SfntTable>` by tag), `IsCff`, `GlyphCount`, `UnitsPerEm` (16 to 16384), `XMin`, `YMin`,
  `XMax`, `YMax`, `MacStyle`, `IndexToLocFormat`, `Ascender`, `Descender`, `LineGap`, `NumberOfHMetrics` (1 to
  `GlyphCount`), `Os2` (`SfntOs2?`), `ItalicAngle`, `IsFixedPitch`, `UnderlinePosition`, `UnderlineThickness`,
  `PostScriptName` (never empty, at most 120 characters), `Kerning` (`SfntKernTable`), the lazily parsed
  `GposKerning` (`SfntGposKerning`), and `GetKerning(left, right)`, which uses `GposKerning` when it `HasKerning` and
  the `kern` table otherwise, never both. A private `int[]` holds the
  advance width of every glyph, and a private thread-safe `Lazy<SfntGposKerning>` (execution and publication) parses the
  `GPOS` table on first use, once per face. All values are in font units.
- **SfntTableDirectory** (internal sealed record): `Data` (the program bytes, shared), `Tables` (by tag; every range
  inside the data, but possibly overlapping), and `GlyphCount` (`int?`, the `maxp` glyph count when the table holds at
  least 6 bytes).
- **SfntKernTable** (internal sealed class, immutable): the pair keys (`left << 16 | right`) sorted ascending, as a
  `uint[]`, and the parallel adjustments as a `short[]`; `Empty` is the shared table without pairs.
- **SfntGposKerning** (internal sealed class, immutable): the `GPOS` table bytes (shared, not copied) and, per kern
  lookup in lookup list order, the validated headers of its PairPos subtables (format 1 or 2, position, coverage
  position, first value format, record size, counts, and for format 2 the ClassDef positions). The pair data stays in
  the table bytes and is read with bounds-checked 16-bit reads that report -1 for a cut-off read; `Empty` is the shared
  instance without kerning, and `HasKerning`, `LookupCount`, and `SubtableCount` describe what was found. Limits:
  `MaxLookups` (64), `MaxSubtables` (1024), and `MaxClassPairs` (2^22).
- **SfntPostNames** (internal sealed class, immutable): the glyph name index of each glyph (`ushort[]`; null for a
  version 1.0 table, where the glyph ID is the index) and the names stored in a version 2.0 table; `MacintoshGlyphCount`
  (258) and the static `GetMacintoshName(index)` give the standard Macintosh names.

#### Key Methods

**GetFaceCount(ReadOnlySpan&lt;byte&gt; data)**: returns 1 for a single font and the stated face count for a
collection (`ttcf`), after checking the signature and the collection header.

**ReadFace(byte[] data, int faceIndex)**: reads and validates one face.

- *Algorithm*:
  1. Find the face: a single font is its own face (index 0); a collection header (`ttcf` version 1 or 2) lists the
     offset of each face. The face's signature must be `0x00010000`, `true`, or `OTTO`.
  2. Read the table directory: every record's range must lie inside the data, tags must not repeat, and non-empty
     tables must not overlap (checked after sorting by offset).
  3. Check the required tables (`head`, `hhea`, `maxp`, `hmtx`, `cmap`) and determine the outlines: `glyf` with
     `loca` is TrueType, otherwise `CFF ` is CFF; `CFF2` alone, or no outline table, is unsupported.
  4. Validate `head` (length 54, magic number, units per em, and an `indexToLocFormat` of 0 or 1 for TrueType),
     `maxp` (glyph count at least 1), and `hhea` (`numberOfHMetrics` from 1 to the glyph count), then read the advance
     widths from `hmtx`; glyphs after the full metrics repeat the last advance.
  5. For CFF outlines, probe the `CFF ` table: header (major version 1, a header size of at least 4), the Name INDEX
     (skipped), and the first Top DICT, scanned operand by operand for the `ROS` operator (12 30) of a CID-keyed font.
     A face that is not CID-keyed is then validated with `CffFontReader.ValidateStructure`: the Name, Top DICT, String,
     and global subroutine INDEXes and the CharStrings INDEX the Top DICT locates (offset size, non-decreasing offsets,
     data range) must be sound, and the CharStrings INDEX must hold at least one glyph. Charsets and encodings are not
     required: the decoder tolerates their defects with warnings.
  6. Read the optional `OS/2` (at least 68 bytes) and `post` (at least 32 bytes) tables, the PostScript name, and the
     `kern` table.
- *Preconditions*: `data` is not null and does not change while the face is in use; `faceIndex` is not negative.
- *Postconditions*: every member of the face describes validated data; reads in later units only need the table
  ranges recorded here.

**TryReadTableDirectory(byte[] data)**: reads the directory of an embedded program leniently.

- *Algorithm*: data shorter than 12 bytes is not a font; a collection leads to its first face; the face signature
  must be `0x00010000`, `true`, or `OTTO`. Each record that fits in the data is kept when its table starts at or before
  the end of the data, cut to the data's end; the first record of a repeated tag wins; the directory stops at the first
  record the data cuts. No table is required and overlaps are not checked, because subset fonts in documents often
  lack `name`, `OS/2`, `post`, or `cmap`, and a reader only uses the tables it needs.
- *Postconditions*: never throws for malformed data; returns null for data that is not a TrueType or OpenType font or
  collection (including web fonts and sfnt-wrapped Type 1 fonts).

**SanitizeName(string?)**: keeps printable ASCII (U+0021 to U+007E) except the delimiters `[](){}<>/%`, truncated to 120
characters. The PostScript name is name ID 6, else name ID 4, else `EmbeddedFont`. Name records are ranked Windows
English (3, 1, 0x409), other Windows Unicode records, Unicode platform records, then Macintosh Roman; records outside
the table are skipped. Windows and Unicode strings are UTF-16BE; Macintosh Roman bytes above 127 become the Unicode
replacement character, which sanitizing removes.

**SfntKernTable.Read(ReadOnlySpan&lt;byte&gt; table)**: reads a version 0 `kern` table. The subtables are walked to
the first one that is format 0, horizontal, and neither minimum values nor cross-stream. The pair count is bounded by
the bytes of that subtable: up to its declared length, except for the last subtable, which may run to the end of the
table (some fonts state a 16-bit subtable length that overflowed and no subtable follows to be confused with), so the
bytes of a following subtable are never read as pairs; pairs are sorted
stably, and the first of duplicate pairs is kept. **GetKerning(left, right)** is a binary search that returns font
units, or 0.

**SfntGposKerning.Read(ReadOnlyMemory&lt;byte&gt; table)**: reads the `kern` feature of a `GPOS` table without shaping.

- *Algorithm*: check the version (1.x) and the three list offsets. Find the `DFLT` script's default language system and
  collect the lookup indices of its `kern` features (including the required feature); when that gives no lookup, do the
  same for the `latn` script. Sort the indices, drop duplicates, and read each lookup: type 2 subtables directly, type 9
  Extension subtables (format 1, wrapped type 2, 32-bit offset) resolved to their PairPos subtable, other types skipped.
  Each PairPos subtable header is validated (format 1 or 2, a Coverage table of format 1 or 2 inside the table, reserved
  value format bits clear, format 1 pair set offsets inside the table, format 2 ClassDef tables of format 1 or 2 and a
  class matrix inside the table and not above `MaxClassPairs`); the ranges of a format 2 Coverage or ClassDef table must
  be sorted by start and must not overlap (`AreRangesOrdered`), because the lookup binary-searches them; an invalid
  subtable is skipped.
- *Postconditions*: never throws; returns `Empty` when the table is missing, too short, of another version, has a
  damaged script, feature, or lookup list, exceeds `MaxLookups` or `MaxSubtables`, or has no usable kern subtable.

**SfntGposKerning.GetKerning(left, right)**: for each kern lookup in order, the first subtable that applies to the
pair decides the lookup's value, and the values of the lookups add up. Format 1 looks the first glyph up in the
Coverage (binary search of the glyph array or ranges), then binary-searches the pair set (bounded by the bytes
present) for the second glyph; a pair set without the pair does not apply, so the next subtable is tried. Format 2
gets both glyphs' classes from the ClassDefs (class 0 for unlisted glyphs) and reads the matrix cell, which applies even
when 0. The value is the `XAdvance` of the first glyph's value record, found after the placement values the value
format states; the second value record, placement, device tables, and `YAdvance` are ignored. IDs outside 16 bits give
0.

**Not implemented, by design**: PdfKit does not shape text, so `GSUB` substitution, mark and cursive attachment,
contextual and chaining positioning (types 7 and 8), other scripts and language systems, the lookup flags (ignored
classes, mark filtering sets, right-to-left), device and variation tables, and the second glyph's value record are not
applied; glyphs that a lookup flag would skip are treated as ordinary neighbors, and a pair adjustment never consumes
the second glyph. A font whose `kern` feature uses only such lookups has no GPOS kerning and uses its `kern` table.

**SfntPostNames.Read(byte[] data, SfntTable table)** (internal, in `SfntPostNames.cs`): reads the glyph names of a
`post` table, for the embedded programs of existing documents.

- *Algorithm*: a table shorter than its 32-byte header or outside the data has no names. Version 1.0 (`0x00010000`)
  names glyph IDs 0 to 257 by the 258 standard Macintosh glyph names (the Apple TrueType Reference Manual's
  "Macintosh standard order": `.notdef`, `.null`, `nonmarkingreturn`, `space`, ..., `dcroat`; index 21 is `two`).
  Version 2.0 (`0x00020000`) reads `numGlyphs` and the glyph name index of each glyph; an index below 258 selects a
  standard Macintosh name, and an index from 258 on selects the Pascal string (a length byte and that many Latin-1
  characters) of that position among the strings that follow, read up to the highest index a glyph uses; a string cut
  off by the end of the table ends the list. Version 3.0 (no names), the deprecated 2.5, and other versions give no
  names.
- *Postconditions*: never throws for malformed data; `GetName(glyphId)` returns null for negative glyph IDs, glyphs
  beyond the table, indices without a stored name, and empty names. Nothing is allocated beyond `numGlyphs` indices and
  the stored names the glyphs use. The result is immutable.

**ReadUInt16, ReadInt16, ReadUInt32, Malformed**: big-endian readers over spans whose range the caller has validated,
and the factory of the `PdfFormatException` with the byte offset of a defect, shared with the other font units.

#### Error Handling

All offset arithmetic is done in 64 bits and every read is preceded by a range check against the table or the data.

- `PdfFormatException` (with `Offset`) for data that is too short or not a font, an empty or truncated directory, a
  table outside the data, duplicate or overlapping tables, a missing required table, only one of `glyf` and `loca`, a
  truncated `head`, `hhea`, `maxp`, `OS/2`, or `post`, a wrong magic number, units per em outside 16 to 16384, an
  invalid `indexToLocFormat`, no glyphs, an invalid `numberOfHMetrics`, a short `hmtx`, a malformed CFF header, INDEX
  (including a truncated, missing, or empty CharStrings INDEX), or Top DICT, and an invalid collection header or face
  offset. A truncated `OS/2` is an error rather than absent, because it could hide the embedding permissions.
- `PdfUnsupportedFeatureException` for CFF2 outlines (a `CFF2` table, or a `CFF ` table of major version 2), a
  CID-keyed CFF font, a face without TrueType or CFF outlines, WOFF and WOFF2 web fonts, and sfnt-wrapped Type 1 fonts.
- `ArgumentNullException` for null data and `ArgumentOutOfRangeException` for a face index outside the font.

`TryReadTableDirectory` throws only `ArgumentNullException`: its tolerance is the point of the method, because a
decoded font must use what an embedded program offers.

The `name`, `kern`, and `GPOS` tables are read leniently: they only affect the descriptive name and the spacing, so a
damaged record is skipped, a damaged `kern` table gives no kerning, and a damaged `GPOS` table (or damaged subtable) is
treated as having no GPOS kerning, so the face falls back to its `kern` table. Bounds-checked reads and the limits make
hostile counts and offsets harmless.

#### Dependencies

- **PdfException** — `PdfFormatException` and `PdfUnsupportedFeatureException`.

#### Callers

- **CmapTable** — reads the `cmap` table of a face.
- **TrueTypeSubsetter** — reads the glyph data and tables of a face and shares the big-endian readers.
- **PdfDocumentFont** — reads the directory of embedded TrueType and OpenType programs leniently.
