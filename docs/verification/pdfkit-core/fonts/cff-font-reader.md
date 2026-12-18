### CffFontReader

#### Verification Approach

The `CffFontReader` unit (`CffFontReader` and `CffStandardStrings`) is verified with unit tests in
`Fonts/CffFontReaderTests.cs`. The programs are built byte by byte with the `SyntheticFontBuilder` test support class
(`CffProgram` with its charset, encoding, and real-number helpers), so every SID, CID, code, and offset is visible in
the test, and damaged variants are produced by patching bytes or truncating. The standard encodings are a documented
dependency used as they are; nothing is mocked. Expected standard strings come from Appendix A of Adobe Technical Note
#5176.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The standard strings are indexed by SID from 0 to 390.
- The ISOAdobe charset and charsets in formats 0, 1, and 2 name glyphs by standard strings and String INDEX entries.
- The Standard encoding and custom encodings in formats 0 and 1, with supplements, give codes their glyphs and names.
- CID-keyed programs map CIDs to glyphs through their charset (formats 0 and 2), with glyph 0 for absent CIDs.
- The font matrix is read from real-number operands.
- The predefined Expert charsets and encoding are reported as unsupported; malformed parts are warnings; unusable
  programs are null with one warning; truncated programs never throw; DICT operands and names are bounded.

#### Test Scenarios

**CffFontReader_StandardStrings_IndexedBySid** (boundary): SID 0 is `.notdef`, 34 `A`, 66 `a`, 228 `zcaron`, 390
`Semibold`; 391 and −1 are not standard strings. This scenario is tested by
`CffFontReader_StandardStrings_IndexedBySid`.

**CffFontReader_Read_PredefinedCharsetAndStandardEncoding_MapsByName**: a four-glyph program without charset or
encoding entries names its glyphs `space`, `exclam`, and `quotedbl`, selects glyphs 1 and 2 for codes 0x20 and 0x21
and none for 0x41, and reports its name and glyph count. This scenario is tested by
`CffFontReader_Read_PredefinedCharsetAndStandardEncoding_MapsByName`.

**CffFontReader_Read_CustomCharsetFormats_NameGlyphs**: in each of formats 0, 1, and 2 the glyphs are named `A`, `B`,
and the String INDEX entries `alpha` and `beta`, and found again by name. This scenario is tested by
`CffFontReader_Read_CustomCharsetFormats_NameGlyphs`.

**CffFontReader_Read_EncodingFormat0WithSupplements_MapsCodes**: codes 0x61 and 0x62 select `A` and `B`, the supplement
0x41 selects `B`, and other codes nothing. This scenario is tested by
`CffFontReader_Read_EncodingFormat0WithSupplements_MapsCodes`.

**CffFontReader_Read_EncodingFormat1_MapsRanges**: ranges 0x30-0x31 and 0x40 select glyphs 1, 2, and 3 (`c`), and 0x32
nothing. This scenario is tested by `CffFontReader_Read_EncodingFormat1_MapsRanges`.

**CffFontReader_Read_ExpertCharsetAndEncoding_Unsupported** (error path): the Expert and ExpertSubset charsets leave the
names unknown and the Expert encoding gives no built-in encoding, each with a warning naming Expert. This scenario is
tested by `CffFontReader_Read_ExpertCharsetAndEncoding_Unsupported`.

**CffFontReader_Read_CidKeyed_MapsCidsThroughCharset**: with charsets in formats 0 and 2, CIDs 100 to 102 select glyphs
1 to 3, CIDs 5 and 0 select glyph 0, and the program has no names or encoding. This scenario is tested by
`CffFontReader_Read_CidKeyed_MapsCidsThroughCharset`.

**CffFontReader_IsCharStringEmpty_EndOnlyCharstrings_EmptyOthersNot**: in a program of three glyphs whose charstrings
are the end operator, glyphs 0 and 2 are empty (asked twice); glyph 3, glyph −1, and any glyph of a program with a
truncated CharStrings INDEX are not. This scenario is tested by
`CffFontReader_IsCharStringEmpty_EndOnlyCharstrings_EmptyOthersNot`.

**CffFontReader_IsCharStringEmpty_MalformedIndex_ParsedOnce** (error path): in a program whose CharStrings INDEX is
damaged after the read, 64 queries from several threads all answer "not empty" without an exception, and the INDEX is
parsed once (`CharStringParseCount` is 1, also after later queries), like the INDEX of a sound program. This scenario is
tested by `CffFontReader_IsCharStringEmpty_MalformedIndex_ParsedOnce`.

**CffFontReader_Read_FontMatrix_ReadsRealNumbers**: the matrix [0.0005 0 −0.25 1E−3 12.5 0] is read. This scenario is
tested by `CffFontReader_Read_FontMatrix_ReadsRealNumbers`.

**CffFontReader_Read_MalformedParts_IgnoredWithWarnings** (error path): a five-number matrix, a charset and an encoding
beyond the data, and a charset of format 7 leave those parts unknown, with one warning each, while the programs stay
usable. This scenario is tested by `CffFontReader_Read_MalformedParts_IgnoredWithWarnings`.

**CffFontReader_Read_TruncatedCharStringsIndex_GlyphCountZeroWithWarning** (error path): a program whose last glyph
program is cut off has a glyph count of 0, no charset, and a warning naming the CharStrings INDEX, instead of the
count stored in the INDEX. This scenario is tested by
`CffFontReader_Read_TruncatedCharStringsIndex_GlyphCountZeroWithWarning`.

**CffFontReader_Read_HostilePrograms_NeverThrow** (error path): a CFF2 header, decreasing Name INDEX offsets, a reserved
DICT byte, and empty data are null with one warning each; every truncation of a valid program is read without an
exception; a null warnings collection is rejected. This scenario is tested by
`CffFontReader_Read_HostilePrograms_NeverThrow`.

**CffFontReader_Read_Limits_OperandsAndNamesBounded** (boundary): a FontMatrix entry with 60 operands keeps 48 (so it
is reported as not six numbers) and a 300-byte font name is cut to 255 bytes. This scenario is tested by
`CffFontReader_Read_Limits_OperandsAndNamesBounded`.
