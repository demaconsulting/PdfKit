## Fonts

### Verification Approach

The `Fonts` subsystem is verified with integration tests in `Fonts/FontsSubsystemTests.cs`. Each test drives the
subsystem through its interface, the standard fonts used as `PdfFont` and the font dictionaries they add through a
callback, with the real units and the real embedded data; nothing is mocked. The object model is a documented
dependency used to inspect the font dictionaries, and a list standing in for a document collects the added objects and
assigns references.

The embedded-font tests drive `PdfEmbeddedFont` and the font program units together (reading a face, mapping text
through its character map, subsetting or extracting it, and writing a ToUnicode map) on the real OFL font fixtures Open
Sans Regular (TrueType outlines) and Source Sans 3 Regular (CFF outlines) and on a two-face collection assembled from
them at run time. The font programs written are checked with the independent `SfntTestReader` and the ToUnicode maps
with the independent `ToUnicodeTestParser` test support classes, which share no code with the library; the expected font
values were read from the fixtures with fontTools.

The expected values are taken from the Adobe AFM files themselves (widths, kerning pairs, and global values quoted in
each test) and from the Unicode values of the Symbol and ZapfDingbats glyph names in the Adobe glyph lists.

### Test Environment

N/A - standard test environment; the standard font data is embedded in the library, and the font fixtures are
embedded in the test assembly.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
- All 14 standard fonts load from the embedded data, with the PostScript names their AFM files state.
- Helvetica's metrics and widths equal its AFM values.
- Text encodes with WinAnsiEncoding for a text font and with the built-in encodings for Symbol and ZapfDingbats.
- Characters a font cannot encode become question marks (spaces for ZapfDingbats) or are rejected naming the character.
- Widths scale with the font size, kerning narrows kerned pairs, and line heights follow ascent and descent.
- Each font adds one Type1 font dictionary, with WinAnsiEncoding for the text fonts only.
- Adobe's notice and the glyph list licenses are embedded with the data.
- The font data is stored in at most a third of its size and restores the files byte for byte.
- Real TrueType and CFF fonts and both faces of a collection read with their names, outlines, metrics, and
  permissions.
- Text maps to the glyphs fontTools reports; kerning comes from the `kern` table only.
- A subset of a real font is a valid program holding only the used glyphs and their components; extracted faces are
  valid standalone programs.
- ToUnicode maps map glyphs back to their text, and glyphs that show no text of their own to no text; damaged and
  unsupported fonts are rejected with the documented exceptions.
- An embedded font adds a Type0 font over a CIDFontType2 and completes its subset, widths, and ToUnicode map for the
  glyphs shown; its codes are glyph IDs that address the same glyphs and advances in the subset.
- Restricted and bitmap-only fonts are refused with `PdfFontLicenseException`; fonts that forbid subsetting are
  embedded whole.

### Test Scenarios

**FontsSubsystem_StandardFonts_All14_LoadNamesAndMetrics**: each of the 14 fonts reports the font name of its AFM file,
a positive ascent, a negative descent, a bounding box, and a space width. This scenario is tested by
`FontsSubsystem_StandardFonts_All14_LoadNamesAndMetrics`.

**FontsSubsystem_Metrics_Helvetica_MatchAdobeMetrics**: Helvetica reports cap height 718, x-height 523, ascent 718,
descent −207, and widths 667 (`A`), 722 (`H`), and 278 (space). This scenario is tested by
`FontsSubsystem_Metrics_Helvetica_MatchAdobeMetrics`.

**FontsSubsystem_Encoding_TextAndSymbolicFonts_UseTheirEncodings**: "Café €5" in Courier-Bold, π ≤ ∞ in Symbol, and
two check marks in ZapfDingbats encode to their WinAnsi and built-in codes. This scenario is tested by
`FontsSubsystem_Encoding_TextAndSymbolicFonts_UseTheirEncodings`.

**FontsSubsystem_UnmappableCharacters_SubstituteOrReject** (error path): Hebrew text becomes question marks in
Helvetica and spaces in ZapfDingbats, is reported as not encodable in Times-Roman, and is rejected naming U+05E9. This
scenario is tested by `FontsSubsystem_UnmappableCharacters_SubstituteOrReject`.

**FontsSubsystem_Measurement_KerningAndLineHeight_ScaleWithFontSize**: "AV" in Helvetica at 12 points measures 16.008
points, 15.168 points with kerning, and the line height is 11.1 points. This scenario is tested by
`FontsSubsystem_Measurement_KerningAndLineHeight_ScaleWithFontSize`.

**FontsSubsystem_FontDictionary_EachFont_AddsType1Dictionary**: each of the 14 fonts adds one Type1 dictionary naming
it, with `/Encoding` for the text fonts only, and its resource holds the reference the callback returned. This
scenario is tested by `FontsSubsystem_FontDictionary_EachFont_AddsType1Dictionary`.

**FontsSubsystem_Notices_AdobeNoticeEmbeddedWithMetrics**: the embedded `MustRead.html` holds Adobe's notice
paragraph, and both glyph lists hold their BSD license text. This scenario is tested by
`FontsSubsystem_Notices_AdobeNoticeEmbeddedWithMetrics`.

**FontsSubsystem_FontData_StoredCompressed_RestoredUnmodified**: the stored size of all font data resources is at most
a third of the restored size, the restored `Times-Roman.afm` has the SHA-256 checksum recorded in the provenance
README, and Times-Roman reports the ascender of 683 from it. This scenario is tested by
`FontsSubsystem_FontData_StoredCompressed_RestoredUnmodified`.

**FontsSubsystem_EmbeddedFontLoading_OpenSansAndSourceSans3_ReadNamesAndOutlines**: Open Sans reads as TrueType with
1140 glyphs and 2048 units per em, Source Sans 3 as CFF with 2478 glyphs and 1000 units per em, both with their
PostScript names and embedding permissions 0. This scenario is tested by
`FontsSubsystem_EmbeddedFontLoading_OpenSansAndSourceSans3_ReadNamesAndOutlines`.

**FontsSubsystem_FontCollections_TwoFaceCollection_ReadsEachFace**: the collection has two faces, read with the names
and advances of the standalone fonts. This scenario is tested by
`FontsSubsystem_FontCollections_TwoFaceCollection_ReadsEachFace`.

**FontsSubsystem_EmbeddedMetrics_OpenSans_ReadsFontMetrics**: Open Sans reports its bounding box, `hhea` values,
`OS/2` values (including x-height 1096 and cap height 1462), `post` values, and the advances 1229 (`.notdef`) and 1295
(`A`). This scenario is tested by `FontsSubsystem_EmbeddedMetrics_OpenSans_ReadsFontMetrics`.

**FontsSubsystem_CharacterMap_OpenSans_MapsTextToGlyphs**: A, H, x, é, €, and Ä map to glyphs 36, 43, 91, 171, 539, and
134 in Open Sans, U+1F600 maps to 0, and A and € map to 2 and 2118 in Source Sans 3. This scenario is tested by
`FontsSubsystem_CharacterMap_OpenSans_MapsTextToGlyphs`.

**FontsSubsystem_EmbeddedKerning_KernTable_ReportsPairAdjustments**: the synthetic font's A V pair is kerned, and Open
Sans, which has no `kern` table, has no pairs. This scenario is tested by
`FontsSubsystem_EmbeddedKerning_KernTable_ReportsPairAdjustments`.

**FontsSubsystem_Subsetting_OpenSans_KeepsUsedGlyphsAndComponents**: a subset of "AÄ" is a valid program of 135 glyphs
whose only non-empty glyphs are A, the dieresis (106), and Ä with their original bytes, with no `cmap` table and less
than a tenth of the font's size. This scenario is tested by
`FontsSubsystem_Subsetting_OpenSans_KeepsUsedGlyphsAndComponents`.

**FontsSubsystem_WholeEmbedding_CollectionFaces_StandaloneFontPrograms**: both faces of the collection are extracted
into valid programs holding the original `glyf` and `CFF ` tables, without `DSIG`, readable as the original fonts.
This scenario is tested by `FontsSubsystem_WholeEmbedding_CollectionFaces_StandaloneFontPrograms`.

**FontsSubsystem_ToUnicode_GlyphTexts_MapBackToText**: the Open Sans glyphs of "Hé €" and a ligature glyph map back to
their text through the written ToUnicode map, and the combining ring glyph, given as showing no text, maps to nothing,
so the glyphs followed by the ring still decode to "Hé €". This scenario is tested by
`FontsSubsystem_ToUnicode_GlyphTexts_MapBackToText`.

**FontsSubsystem_MalformedFonts_DamagedOrUnsupported_Rejected** (error path): a truncated Open Sans and one with a
damaged `head` magic number are format errors, a CID-keyed CFF font is unsupported, and a self-referencing composite
glyph is a format error. This scenario is tested by `FontsSubsystem_MalformedFonts_DamagedOrUnsupported_Rejected`.

**FontsSubsystem_CompositeFontDictionary_OpenSans_AddsAndCompletesType0Font**: Open Sans adds five objects for "Hé": a
Type0 font with Identity-H encoding over a CIDFontType2 with an identity CID-to-GID map, whose `/W` lists `.notdef`, H
(43), and é (171), a 172-glyph subset program, and a ToUnicode map from 43 and 171 to H and é and from `.notdef` to
no text. This scenario is tested
by `FontsSubsystem_CompositeFontDictionary_OpenSans_AddsAndCompletesType0Font`.

**FontsSubsystem_EmbeddingPermissions_FsTypeVariants_RefusedOrEmbeddedWhole** (error path): fonts with embedding
permissions 0x0002 and 0x0200 are refused with `PdfFontLicenseException` reporting them, and a font with 0x0104 is
embedded whole (9 glyphs) under its untagged name. This scenario is tested by
`FontsSubsystem_EmbeddingPermissions_FsTypeVariants_RefusedOrEmbeddedWhole`.

**FontsSubsystem_GlyphIdentifiers_OpenSans_CodesAddressSubsetGlyphs**: Ä and € encode to the glyph IDs 134 and 539, and
the subset holds the original outlines and advances of these glyphs at the same IDs. This scenario is tested by
`FontsSubsystem_GlyphIdentifiers_OpenSans_CodesAddressSubsetGlyphs`.
