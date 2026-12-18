### TrueTypeSubsetter

![Fonts Structure](FontsView.svg)

#### Purpose

The `TrueTypeSubsetter` unit builds the font programs PdfKit embeds. Its responsibility is the byte-level assembly of
sfnt font programs: TrueType subsets that keep glyph IDs stable, standalone copies of whole faces, and the table
directory with its checksums. It validates the glyph data of TrueType faces up front so that building a program can
never fail on font data. Glyph outlines are copied, never interpreted; a simple glyph's payload is only bounds-checked.

Source files: `src/DemaConsulting.PdfKit.Core/Fonts/TrueTypeSubsetter.cs`, `GlyfTable.cs`, and `SfntWriter.cs`.

#### Data Model

- **GlyfTable** (internal sealed class, immutable): `Glyf` (the `SfntTable` position of `glyf`), the `loca` offsets as
  a `long[]` of glyph count plus one entries relative to `glyf`, the direct component glyph IDs of each glyph as
  `int[][]` (empty for simple and empty glyphs), and the `yMax` of each glyph header as `short?[]` (null for an empty
  glyph). Invariants: offsets never decrease and stay inside `glyf`; every non-empty glyph holds its 10-byte header;
  every simple glyph's end points, instructions, flags, and coordinates lie inside the glyph;
  every component ID is below the glyph count; the composite graph is acyclic and at most `MaxCompositeDepth` (16)
  levels deep.
- **TrueTypeSubsetter** and **SfntWriter** are stateless static classes.

#### Key Methods

**GlyfTable.Read(SfntFace face)**: validates the glyph data of a TrueType face.

- *Algorithm*: read the `loca` offsets (halved 16-bit or 32-bit by `indexToLocFormat`) and check them; read each
  glyph's header and, for a non-negative contour count above 0, bounds-check the simple glyph (the contour end points,
  which must not decrease, the instruction length and bytes, the flags with their repeat counts, which must describe
  exactly the points the last end point implies, and the x and y coordinate bytes the flags announce); for a negative
  contour count, walk its component records (flags, glyph index, word or byte
  arguments, and an optional scale, x and y scales, or 2 by 2 matrix) inside the glyph's range. Then an iterative
  depth-first walk colors glyphs on the stack: reaching a glyph on the stack is a cycle, and a finished composite's
  depth is one more than its deepest component.
- *Postconditions*: `GetGlyphRange`, `GetComponents`, and `TryGetYMax` answer from validated arrays.

**TrueTypeSubsetter.Subset(SfntFace face, GlyfTable glyf, IReadOnlyCollection&lt;int&gt; usedGlyphIds)**: builds a
subset.

- *Algorithm*:
  1. Validate every used ID (below the glyph count), then collect glyph 0, the used glyphs, and their components
     transitively with a set and a stack.
  2. The subset's glyph count is the highest kept ID plus one. Each kept glyph's bytes are copied at its ID, padded to
     4 bytes; other glyphs get zero-length `loca` entries.
  3. `loca` is short (offset ÷ 2 in 16 bits) when the last offset is at most 0x1FFFE, long otherwise; `head` is copied
     with the matching `indexToLocFormat`.
  4. `hhea.numberOfHMetrics` and `maxp.numGlyphs` are set to the new glyph count; `hmtx` gets a full metric for every
     glyph, taking bearings after the source's full metrics from its bearing array (0 if the source omits them).
  5. `post` becomes version 3.0 with bytes 4 to 15 (italic angle, underline position and thickness, fixed pitch)
     copied; `cvt `, `fpgm`, `prep`, and `OS/2` are copied when present, and `name` when at most 64 KB. `cmap`,
     `kern`, and all other tables are dropped.
  6. `SfntWriter.Write` assembles the program.
- *Rationale*: content streams are written before the glyph set is known, so glyph IDs must not change; keeping them
  also keeps composite records valid without rewriting them. The tables are the ones ISO 32000-2 §9.9 requires of a
  TrueType program in a CIDFontType2 font plus the identification tables.

**TrueTypeSubsetter.ExtractFace(SfntFace face)**: copies every table of a face except `DSIG` into a standalone
program, for fonts embedded whole and faces of collections (whose offsets are relative to the collection). `DSIG` is
dropped because the signature no longer matches the reassembled file. A table whose tag has a byte above 0x7F is dropped
as well: the reader accepts any four bytes as a tag, but `SfntWriter.Write` only writes ASCII tags.

**SfntWriter.Write(IReadOnlyList&lt;(string Tag, byte[] Data)&gt; tables)**: validates the tags (four ASCII
characters, distinct) and the `head` length, sorts the tables by tag (ordinal), writes the offset table with
`searchRange` = 16 × the highest power of two at most the table count, `entrySelector` = its base-2 logarithm, and
`rangeShift` = 16 × count − `searchRange`, then each table on a 4-byte boundary with its checksum (computed with
`head.checkSumAdjustment` zeroed), and finally sets `checkSumAdjustment` to `0xB1B0AFBA` minus the file sum. The sfnt
version is `OTTO` when a `CFF ` table is present. Input arrays are not modified.

**SfntWriter.Checksum(ReadOnlySpan&lt;byte&gt;)**: the sum of big-endian 32-bit words, the last word zero-padded.

#### Error Handling

- `GlyfTable.Read` throws `PdfFormatException` (with the offset) for a `loca` table that is too short, a decreasing
  offset or one past `glyf`, a glyph shorter than its header, a truncated component record, a component ID at or above
  the glyph count, a cycle, or nesting deeper than 16; `ArgumentException` for a CFF face.
- `Subset` throws `ArgumentOutOfRangeException` for a used ID outside the font (before any work),
  `ArgumentException` for a CFF face or a glyph table of another face, and `ArgumentNullException` for null arguments.
- `SfntWriter.Write` throws `ArgumentException` for no tables, an invalid or repeated tag, or a short `head`, and
  `ArgumentNullException` for null input.

Because the font data was validated when it was read, building a program raises only argument errors; it never fails
on font data.

#### Dependencies

- **SfntReader** — `SfntFace`, `SfntTable`, the big-endian readers, and `Malformed`.
- **PdfException** — `PdfFormatException`.

#### Callers

- The Fonts subsystem's embedded-font code, which builds the font program of each embedded font when a document is
  saved.
