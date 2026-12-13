### SimpleFontEncoding

#### Verification Approach

The `SimpleFontEncoding` unit (`SimpleFontEncoding` and `GlyphNames`) is verified with unit tests in
`Fonts/SimpleFontEncodingTests.cs`. Encodings are built from hand-made `/Encoding` values with the in-memory
`TestObjectResolver` test double; the base encodings and glyph lists come from the `StandardEncodings` unit, a
documented dependency used as it is. Expected glyph names and characters are taken from ISO 32000-2 Annex D and the
Adobe Glyph List.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Each base encoding name selects its encoding, with spot codes giving their Annex D glyph names and characters.
- `/Differences` renames codes over the base, also through references; without an explicit base the default applies.
- Malformed encodings fall back with one warning per kind of defect.
- A `/Differences` glyph name longer than 255 characters is ignored with a warning; one of 255 is used.
- Glyph names follow the Adobe Glyph List algorithm, the producer conventions only when allowed, and the ZapfDingbats
  list only for ZapfDingbats; characters map back to glyph names.

#### Test Scenarios

**SimpleFontEncoding_Create_BaseEncodingName_SelectsEncoding**: StandardEncoding 0x27 `quoteright` and 0xAE `fi`,
MacRomanEncoding 0x80 `Adieresis` and 0xDB `currency`, MacExpertEncoding 0x56 `ff`, WinAnsiEncoding 0x80 `Euro` and 0x41
`A`, and PDFDocEncoding 0xA0 `Euro` and 0x18 `breve` give their texts and record the base. This scenario is tested by
`SimpleFontEncoding_Create_BaseEncodingName_SelectsEncoding`.

**SimpleFontEncoding_Create_Differences_RenameCodesOverBase**: differences naming code 65 `Alpha`, then `f_f_i` and a
referenced `uni20AC`, and code 200 `a.sc`, then `u1F600` and `unknownglyph`, over WinAnsiEncoding give Α, ffi, €
(through a reference), D unchanged, a, 😀, and a named code with no text. This scenario is tested by
`SimpleFontEncoding_Create_Differences_RenameCodesOverBase`.

**SimpleFontEncoding_Create_LongGlyphName_IgnoredWithWarning** (boundary): over WinAnsiEncoding, a 256-character name
at code 65 is ignored (the code keeps `A`) with one warning naming the limit, and a 255-character name at code 66 is
used. This scenario is tested by `SimpleFontEncoding_Create_LongGlyphName_IgnoredWithWarning`.

**SimpleFontEncoding_Create_NoExplicitBase_UsesDefault**: an absent `/Encoding` and a dictionary of differences only use
the default StandardEncoding; no default leaves codes undefined. This scenario is tested by
`SimpleFontEncoding_Create_NoExplicitBase_UsesDefault`.

**SimpleFontEncoding_Create_MalformedEncoding_WarnsAndFallsBack** (error path): an unknown base, a name before any code,
codes 256 and −1, and a real number give three warnings and the default base; an integer `/Encoding` gives one
warning. This scenario is tested by `SimpleFontEncoding_Create_MalformedEncoding_WarnsAndFallsBack`.

**GlyphNames_ToUnicode_AdobeGlyphListAlgorithm** (boundary): `A`, `Adieresis`, `a.sc`, `f_f_i`, `T_h.liga`,
`dalethatafpatah`, `uni0041`, `uni00410042`, `uni0066_uni0069`, `u1F600`, `u0041`, and `_f__i_` map to their texts;
`uni004`, `uni0061a`, `uni00e9`, `uniD800`, `uD800`, `u110000`, `.notdef`, `__`, and `g41` map to nothing. This scenario
is tested by `GlyphNames_ToUnicode_AdobeGlyphListAlgorithm`.

**GlyphNames_ToUnicode_SingleComponentName_AllocatesOnlyTheResult** (regression, not linked to a requirement): 1,000
calls for the name `A` allocate less than 64 bytes each on the current thread, so mapping the glyph names of a font
program does not allocate the delegates and iterators of a LINQ chain. This scenario is tested by
`GlyphNames_ToUnicode_SingleComponentName_AllocatesOnlyTheResult`.

**GlyphNames_ToUnicode_ProducerConventions** (boundary): g41, G4a, c65, C097, and cid66 give A, J, A, a, and B only when
the conventions are allowed; g1F, c300, g1234, and c6 give nothing. This scenario is tested by
`GlyphNames_ToUnicode_ProducerConventions`.

**GlyphNames_ToUnicode_ZapfDingbatsNames_OnlyForZapfDingbats**: a1 is ✁ for ZapfDingbats only; space maps in both. This
scenario is tested by `GlyphNames_ToUnicode_ZapfDingbatsNames_OnlyForZapfDingbats`.

**GlyphNames_ToUnicode_SupplementalSpaceNames_MapToUnicode** (boundary): `thinspace`, `hairspace`, `sixperemspace`,
`figurespace`, `punctuationspace`, `emspace`, `narrownobreakspace`, and `thinspace.alt` map to their Unicode spaces,
while the list's own `enspace` and `space` are unchanged, and the name of U+2009 stays `uni2009`. This scenario is
tested by `GlyphNames_ToUnicode_SupplementalSpaceNames_MapToUnicode`.

**GlyphNames_GetName_AdobeGlyphListOrUniName**: A, Euro, uni4E2D, and u1F600 are the names of their characters. This
scenario is tested by `GlyphNames_GetName_AdobeGlyphListOrUniName`.
