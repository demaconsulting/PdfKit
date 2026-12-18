### CffFontReader

![Fonts Structure](FontsView.svg)

#### Purpose

The `CffFontReader` unit reads a CFF font program embedded in a document (`/FontFile3` with subtype `Type1C` or
`CIDFontType0C`, or the `CFF ` table of an OpenType program; Adobe Technical Note #5176). Its single responsibility is
to read the structures that map codes, glyph names, and CIDs to glyph IDs: the Top DICT's `ROS`, `FontMatrix`,
`charset`, `Encoding`, and `CharStrings` entries, the charset, and the built-in encoding. Charstrings, subroutines, and
private dictionaries are never interpreted. The INDEX and charset reading is ported from the CanvasNet `CffTable` (DEMA
Consulting, MIT license); the encoding reader is new.

Source files (in `src/DemaConsulting.PdfKit.Core/Fonts/`): `CffFontReader.cs` and `CffStandardStrings.cs` (the 391
standard strings, data only).

#### Data Model

- **CffFontReader** (internal sealed class, immutable): `FontName` (`string?`, the first Name INDEX entry),
  `IsCidKeyed` (the Top DICT has `ROS`), `FontMatrix` (`double[]?`, six finite numbers), `GlyphCount` (the CharStrings
  INDEX count, 0 when unreadable), `HasCharset`, and `BuiltInEncoding` (`StandardEncoding?`, name-keyed programs
  only). Private state: the charset (`int[]`, the SID or CID of each glyph, −1 when a truncated charset leaves it
  unknown), the glyph names (`string?[]`), the name-to-glyph and CID-to-glyph dictionaries (lowest glyph first), and
  the glyph of each built-in code (`int[256]?`).
- **CffStandardStrings** (internal static class): `Count` (391), `Names` (the strings in SID order, separated by
  spaces), and `Get(int sid)`.
- Constants: `MaxDictOperands` (48, the format's argument stack limit) and `MaxNameLength` (255 bytes).

#### Key Methods

**Read(ReadOnlyMemory&lt;byte&gt; data, ICollection&lt;string&gt; warnings)**: reads the program.

- *Algorithm*:
  1. The header must be at least 4 bytes with major version 1 (CFF2 data is reported and not read). The Name, Top DICT,
     and String INDEXes follow at the header size; each INDEX has a count, an offset size of 1 to 4, and count + 1
     non-decreasing offsets ending inside the data.
  2. The first Top DICT is read into operators and operands: bytes 0 to 21 are operators (12 escapes to 1200 plus the
     next byte), 28 and 29 two- and four-byte integers, 30 a real number (nibbles: digits, `.`, `E`, `E-`, `-`, ended
     by 15), 32 to 254 short integers; other bytes are reserved. At most 48 operands are kept per operator.
  3. The glyph count is the entry count of the CharStrings INDEX at the `CharStrings` offset, read as a whole INDEX
     (offset size, offsets, and data range); an INDEX that cannot be read gives a count of 0 and a warning.
  4. The charset (`charset`, default 0): 0 is ISOAdobe (glyph *i* has SID *i*); 1 and 2 (Expert, ExpertSubset) are
     reported as unsupported; larger values are offsets of a format 0 (one SID per glyph), 1 (ranges with one-byte
     counts), or 2 (ranges with two-byte counts) charset, read from glyph 1 up to the glyph count. In a CID-keyed
     program the values are CIDs; in a name-keyed program each SID is named by a standard string (0 to 390) or a String
     INDEX entry (SID − 391).
  5. The encoding (`Encoding`, default 0, name-keyed programs only): 0 is the Standard encoding, whose names select
     glyphs through the charset names; 1 (Expert) is reported as unsupported; larger values are offsets of a format 0
     (one code per glyph from glyph 1) or format 1 (ranges of codes for consecutive glyphs) encoding whose format byte's
     high bit announces supplements (a code and the SID of the glyph it selects). Codes take the names of their glyphs.
- *Postconditions*: never throws for malformed data; returns null (with a warning) when the header, an INDEX, or the
  Top DICT is unusable.

**GetGlyphName(glyphId)**, **GetGlyphId(name)**: name-keyed lookups (null when unknown). **GetGlyphIdForCid(cid)**: the
glyph of a CID in a CID-keyed program, 0 when absent. **GetBuiltInGlyphId(code)**: the glyph of a built-in code, 0 when
none. **IsCharStringEmpty(glyphId)**: whether the glyph's charstring draws nothing: the reader keeps the program bytes
and the position of the CharStrings INDEX, reads the INDEX once on first use through a `Lazy` with
`ExecutionAndPublication` (so it is thread-safe and parsed at most once, counted by the internal
`CharStringParseCount`), and passes the charstring to `GlyphOutlineProbe.IsCharStringEmpty`; an INDEX that cannot be
read is remembered as having no charstrings, so it is never parsed again; false for a glyph outside the font, a program
whose CharStrings INDEX could not be read, and an INDEX that cannot be read when first used.

#### Error Handling

Every offset is checked against the data in 64-bit arithmetic; the charset and encoding loops are bounded by the glyph
count and their one-byte counts. Structural defects (`PdfFormatException` from a truncated header, INDEX, or DICT, a
reserved DICT byte, or decreasing INDEX offsets) are caught in `Read` and reported as one warning with a null result. A
charset or encoding outside the data or of an unknown format, the predefined Expert charsets and encoding, a font matrix
that is not six finite numbers, and a missing or unreadable CharStrings INDEX are warnings with the part left unknown.
`ArgumentNullException` is thrown for a null warnings collection. **ValidateStructure(data)** is the strict counterpart
used by `SfntReader` for CFF outlines of an OpenType face: it reads the Name, Top DICT, String, and global subroutine
INDEXes and the CharStrings INDEX and throws `PdfFormatException` when one is malformed or the CharStrings INDEX is
missing or empty.

#### Dependencies

- **StandardEncodings** — the Standard encoding's glyph names and the `StandardEncoding` type of the built-in
  encoding.
- **PdfException** — `PdfFormatException`, raised internally for structural defects and caught.

#### Callers

- **PdfDocumentFont** — reads `Type1C`, `CIDFontType0C`, and OpenType `CFF ` programs for glyph selection, built-in
  encodings, glyph names, and the font matrix.
- **CffSubsetter** — reuses the INDEX and DICT readers (`ReadIndex`, `ReadDict`, internal) and reads the glyph names of
  a program's charset to find the components of accented glyphs.
