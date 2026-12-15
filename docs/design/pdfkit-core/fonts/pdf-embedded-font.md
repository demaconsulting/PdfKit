### PdfEmbeddedFont

![Fonts Structure](FontsView.svg)

#### Purpose

The `PdfEmbeddedFont` unit is the public embedded TrueType or OpenType font. It loads and validates one face of font
data, honors the face's embedding permissions, encodes and measures text with it through the `PdfFont` abstraction,
and forms the composite font that each document embeds, completing its font program, widths, and ToUnicode map when
the document is saved. It does not shape text, discover system fonts, or interpret glyph outlines.

Source files:

- `src/DemaConsulting.PdfKit.Core/Fonts/PdfEmbeddedFont.cs`: the public font class.
- `src/DemaConsulting.PdfKit.Core/Fonts/PdfFontOutlineFormat.cs`: the public enumeration `TrueType` and `Cff`.
- `src/DemaConsulting.PdfKit.Core/Fonts/EmbeddedFontResource.cs`: the internal per-document composite font.

#### Data Model

**PdfEmbeddedFont** (public sealed class, derives from `PdfFont`, immutable and thread-safe):

- `_face` (`SfntFace`): the validated face, which refers to the font's own copy of the data.
- `_cmap` (`CmapTable`): the face's Unicode character map.
- `_scale` (`double`): 1000 / units per em, the factor from font units to glyph space units.
- `Glyphs` (`GlyfTable?`, internal): the validated glyph table of a TrueType face; null for CFF outlines.
- `EmbeddingPermissions` (`int`, internal): the raw `OS/2.fsType`, 0 when the face has no `OS/2` table.
- `BaseFontName`, `Metrics`, `OutlineFormat`, `GlyphCount`, `UnitsPerEm`, `Weight`, `IsSubsettable` (public), and
  `SubstituteGlyph` (internal, glyph 0 without text).

Invariants: every value is fixed at load; `IsSubsettable` is true exactly for fonts (TrueType or CFF outlines) without
the No subsetting bit; the face, glyph table, and character map were validated before the instance exists.

**EmbeddedFontResource** (internal sealed class, derives from `PdfFontResource`, one per font and document, not
thread-safe):

- `_type0`, `_cidFont`, `_descriptor` (`PdfDictionary`): the three dictionaries, completed in place.
- `_fontFile`, `_toUnicode` (`PdfObjectId`): the reserved identities of the two streams, replaced on completion.
- `_usedGlyphs` (`SortedSet<int>`): the glyph IDs shown, always including 0.
- `_texts` (`Dictionary<int, string>`): the first text recorded per glyph ID.
- `_isDirty` (`bool`): whether glyphs or texts were recorded since the last completion; true initially.

#### Key Methods

**Load(ReadOnlySpan&lt;byte&gt; / Stream / string path, int faceIndex = 0)**: loads one face (a `byte[]` converts
implicitly to the span; a null array is an empty span, which is a `PdfFormatException`).

- *Algorithm*: copy the data (read the stream to its end, or read the whole file); `SfntReader.ReadFace`;
  `CmapTable.Read`; `GlyfTable.Read` for TrueType outlines (this walks every composite glyph); check the license;
  construct.
- *License check*: Bitmap embedding only (0x0200) refuses. Restricted License embedding (0x0002) refuses unless
  Preview and Print (0x0004) or Editable (0x0008) embedding is also set, because the least restrictive usage bit
  applies. No subsetting (0x0100) only makes `IsSubsettable` false.
- *Postconditions*: the font holds its own copy of the data; later drawing and saving cannot fail on font data.

**GetFaceCount(ReadOnlySpan&lt;byte&gt;)**: delegates to `SfntReader.GetFaceCount`.

**Metrics (computed at load)**: ascent and descent are `OS/2` `sTypoAscender` and `sTypoDescender` when
`fsSelection` bit 7 (`USE_TYPO_METRICS`) is set, else the `hhea` values; cap height and x-height are `OS/2` values of
version 2 and later when positive, else the `yMax` of the glyphs of `H` and `x` (TrueType outlines), else the ascent
and 0; the bounding box comes from `head`, the italic angle, fixed pitch flag, and underline values from `post`. Every
length is multiplied by `_scale` without rounding.

**TryGetGlyphId(int codePoint, out int glyphId)**: the `cmap` glyph ID; surrogate code points and values outside
Unicode never map, and glyph 0 counts as unmapped.

**GetAdvanceWidth(int glyphId)**: `round(advance × 1000 / unitsPerEm)`, halves away from zero; these are the `/W`
values.

**GetGlyphKerning(int leftGlyphId, int rightGlyphId, double fontSize)**: validates both glyph IDs against `GlyphCount`
and the size, and returns `SfntFace.GetKerning(left, right) × _scale × fontSize / 1000`, the same value
`PdfFont.GetKerning` gives for the characters that map to the glyphs.

**GetGlyph(int glyphId, string? text)** (internal): the single factory of the font's glyphs: code = glyph ID, code
length 2, width = `GetAdvanceWidth`, `Text` = the text. Used by `TryMapCodePoint`, `SubstituteGlyph`, and the glyph
runs of the content builder.

**TryMapCodePoint / GetKerning / CreateResource** (internal overrides): map through `TryGetGlyphId` with the character
as text; kerning from `SfntFace.GetKerning` (the GPOS kern feature when the face has a usable one, else the `kern`
table, never both) times `_scale`, not rounded; `EmbeddedFontResource.Create`.

**EmbeddedFontResource.Create(font, addObject)**: adds, in order, the Type0 font (`/Encoding /Identity-H`,
`/DescendantFonts`, `/ToUnicode`), the CIDFont (`CIDFontType2` with `/CIDToGIDMap /Identity`, or `CIDFontType0`; the
`/CIDSystemInfo` Adobe-Identity-0), the font descriptor, and two empty placeholder streams. The descriptor states:

- `/Flags`: Symbolic (4) always; FixedPitch (1) from `post`; Serif (2) for the `OS/2` IBM font classes 1 to 5 and 7;
  Italic (64) for a non-zero italic angle or the `OS/2` italic selection bit;
- `/FontBBox`, `/Ascent`, `/Descent`, `/CapHeight`, and `/XHeight` (when positive) rounded to whole units, and
  `/ItalicAngle`;
- `/StemV` estimated as `max(10, round(10 + 220 × (weight − 50) / 900))`, since fonts do not state it;
- `/FontFile2` or `/FontFile3` referring to the font program placeholder.

**EmbeddedFontResource.RecordUse(glyphs)**: adds each glyph ID and the first non-empty text of at most 256 UTF-16 code
units per glyph ID; sets `_isDirty` when anything is new.

**EmbeddedFontResource.TryGetText(glyphId, out text)** (internal): looks the glyph ID up in `_texts` and gives the text
recorded for it, which is the text the ToUnicode map gives back for the glyph. A recorded text is the first one and
never changes; false means no text has been recorded, so the glyph has an empty ToUnicode entry that a later text can
replace. The content builder uses it to decide whether a glyph run or a shown text maps back to its text.

**EmbeddedFontResource.Complete(setObject)**: returns at once unless `_isDirty`; otherwise:

1. Builds the font program (`BuildProgram`): when subsettable, `TrueTypeSubsetter.Subset` with the used glyph IDs for
   TrueType outlines, or `CffSubsetter.Subset` over the `CFF ` table with the used glyph IDs and the tagged name for CFF
   outlines; else, and when `CffSubsetter` throws `PdfFormatException` (charstrings are only checked while a subset is
   built, so a damaged CFF font must not fail the save), `TrueTypeSubsetter.ExtractFace` with an untagged name. The save
   path has no diagnostics channel, so the fallback is silent.
2. Names the font: `TAG+PostScriptName` for a subset, where the six letters are `'A' + byte % 26` of the first six
   bytes of SHA-256 over the used glyph IDs (two bytes each, ascending), else the PostScript name; the Type0 name adds
   `-Identity-H` over a `CIDFontType0` (ISO 32000-2 Table 119). A CFF subset carries the same tagged name in its Name
   INDEX.
3. Writes `/W` compactly: runs of three or more consecutive glyph IDs with equal widths as `first last width`, other
   consecutive glyph IDs as `first [widths]`.
4. Replaces the font program stream (Flate-compressed, with `/Length1` for `/FontFile2`, `/Subtype /CIDFontType0C` for
   a CFF subset, or `/Subtype /OpenType` for a whole CFF face in `/FontFile3`) and the ToUnicode stream through
   `setObject`. The ToUnicode stream is `ToUnicodeCMapWriter.Write`
   of the recorded texts, with every used glyph ID that has no recorded text (the other glyphs of multi-glyph
   clusters, glyphs of runs without text, and `.notdef`) as a code without text, written as an empty destination.
   This set is computed at every completion, so a glyph that receives a text later loses its empty entry. Readers
   extract a code without an entry as an arbitrary character (pypdf and MuPDF produce the glyph ID as a character),
   and extract nothing for an empty destination.

#### Error Handling

`Load` throws `ArgumentNullException` for null input, `ArgumentException` for an unreadable stream or an empty path,
`ArgumentOutOfRangeException` for a face index outside the font, `PdfFormatException` for malformed data,
`PdfUnsupportedFeatureException` for CFF2, CID-keyed CFF, outline-less, and web fonts, `PdfFontLicenseException` with
the permissions for license refusals, and the file system exceptions of `File.ReadAllBytes` for the path overload.
`GetAdvanceWidth` and `GetGlyph` throw `ArgumentOutOfRangeException` for glyph IDs outside the font. `Complete` and
`Create` throw `ArgumentNullException` for null callbacks; whatever the callbacks throw (for example
`ObjectDisposedException`) propagates. Completion itself raises no font errors: TrueType data was validated at load, and
a CFF subset that cannot be built (`PdfFormatException` from `CffSubsetter`) falls back to the whole face.
Texts a ToUnicode map cannot hold are not recorded rather than failing a later save.

#### Dependencies

- *PdfFont* (same subsystem): the base class, `PdfGlyph`, `PdfFontMetrics`, and `PdfFontResource`.
- *SfntReader*, *CmapTable*, *TrueTypeSubsetter*, *CffSubsetter*, and *ToUnicodeCMapWriter* (same subsystem): reading,
  mapping, validating, font programs, and ToUnicode maps.
- *Objects* subsystem: `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfInteger`, `PdfReal`, `PdfStream`,
  `PdfReference`, and `PdfObjectId` for the composite font's objects.
- *PdfPage* unit: `PdfRectangle` for the bounding box.
- *PdfException* unit: `PdfFormatException`, `PdfUnsupportedFeatureException`, and `PdfFontLicenseException`.
- .NET: `System.Security.Cryptography.SHA256` for the subset tag.

#### Callers

- Applications, which load fonts and draw, encode, and measure text with them.
- The *ResourceRegistry* unit of the Content subsystem, which calls `CreateResource` once per document and completes
  the resources through `DocumentResourceCache.CompleteFonts`.
- The *PdfContentBuilder* unit, which maps text through `PdfFont` and records the glyphs shown, and makes the glyphs of
  glyph runs with `GetGlyph` after checking them against `GlyphCount`.
