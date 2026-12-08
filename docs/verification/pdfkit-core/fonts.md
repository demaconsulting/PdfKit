## Fonts

### Verification Approach

The `Fonts` subsystem is verified with integration tests in `Fonts/FontsSubsystemTests.cs`. Each test drives the
subsystem through its interface, the standard fonts used as `PdfFont` and the font dictionaries they add through a
callback, with the real units and the real embedded data; nothing is mocked. The object model is a documented
dependency used to inspect the font dictionaries, and a list standing in for a document collects the added objects and
assigns references.

The expected values are taken from the Adobe AFM files themselves (widths, kerning pairs, and global values quoted in
each test) and from the Unicode values of the Symbol and ZapfDingbats glyph names in the Adobe glyph lists.

### Test Environment

N/A - standard test environment; the font data is embedded in the library.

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
