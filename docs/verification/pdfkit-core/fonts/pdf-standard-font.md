### PdfStandardFont

#### Verification Approach

The `PdfStandardFont` unit is verified with unit tests in `Fonts/PdfStandardFontTests.cs`, using the real embedded
data and its documented dependencies (AfmParser, StandardEncodings, and the object model); nothing is mocked. The
expected values come from three independent sources: numbers quoted from the Adobe AFM files, the Helvetica and
Helvetica-Bold width tables for the characters 32 to 126 that ReviewCenter (same owner) maintains separately, and the
.NET Windows-1252 code page for the WinAnsi character set. Font dictionaries are collected through a callback that
stands in for a document.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Each font has one instance, its name, and its PostScript name; an undefined name is rejected.
- Metrics equal the AFM values, with the documented derivations for Symbol and ZapfDingbats.
- Widths match the independent tables and are found by glyph name.
- Kerning follows the AFM pairs at every code of a glyph; Courier is not kerned.
- Every text font encodes every Windows-1252 character to its own code with a positive width.
- Symbol encodes Greek letters and their glyph list forms; ZapfDingbats encodes dingbats.
- Substitutes are the question mark and, for ZapfDingbats, the space.
- Font dictionaries are Type1 with WinAnsiEncoding for the text fonts only.
- Whole metric values convert to font units; other values are reported as corrupt data.
- The PostScript names and the common aliases find their fonts; other names find none.
- Widths are found by glyph name, and the built-in encodings are StandardEncoding and the symbolic fonts' own.

#### Test Scenarios

**PdfStandardFont_Get_EveryFont_ReturnsSingleInstanceWithNames**: for each of the 14 names, `Get` returns the same
instance twice with the name and PostScript name. This scenario is tested by
`PdfStandardFont_Get_EveryFont_ReturnsSingleInstanceWithNames`.

**PdfStandardFont_Properties_EveryFont_MatchesGet**: each static property is the instance of its name. This scenario
is tested by `PdfStandardFont_Properties_EveryFont_MatchesGet`.

**PdfStandardFont_Get_UndefinedName_ThrowsArgumentOutOfRangeException** (error path): value 14 is rejected. This
scenario is tested by `PdfStandardFont_Get_UndefinedName_ThrowsArgumentOutOfRangeException`.

**PdfStandardFont_Metrics_Helvetica_MatchAfmValues**: ascent 718, descent −207, cap height 718, x-height 523, bounding
box −166 −225 1000 931, italic angle 0, proportional, underline −100 and 50. This scenario is tested by
`PdfStandardFont_Metrics_Helvetica_MatchAfmValues`.

**PdfStandardFont_Metrics_TimesAndCourier_MatchAfmValues**: Times-Roman's 683, −217, 662, and 450, and Courier's 629,
−157, fixed pitch, and bounding box. This scenario is tested by
`PdfStandardFont_Metrics_TimesAndCourier_MatchAfmValues`.

**PdfStandardFont_Metrics_SymbolicFonts_DerivedFromBoundingBox** (boundary): Symbol's ascent 1010, descent −293, cap
height 1010, and x-height 0, and ZapfDingbats' 820 and −143. This scenario is tested by
`PdfStandardFont_Metrics_SymbolicFonts_DerivedFromBoundingBox`.

**PdfStandardFont_MeasureWidth_HelveticaAsciiRange_MatchesReviewCenterTables**: the widths of the characters 32 to 126
in Helvetica, Helvetica-Oblique, and Helvetica-Bold equal ReviewCenter's tables, including 191 for the apostrophe
where the AFM code 39 is the right quote. This scenario is tested by
`PdfStandardFont_MeasureWidth_HelveticaAsciiRange_MatchesReviewCenterTables`.

**PdfStandardFont_MeasureWidth_GlyphNameLookup_UsesWinAnsiGlyphs**: the apostrophe (191), right quote (222),
unencoded euro sign (556), `A`, `H`, space, and non-breaking space have their AFM widths. This scenario is tested by
`PdfStandardFont_MeasureWidth_GlyphNameLookup_UsesWinAnsiGlyphs`.

**PdfStandardFont_MeasureWidth_KerningPairs_FollowAfm**: "AV" and "To" in Helvetica and "AV" in Times-Roman are kerned
by −70, −120, and −135; Courier is not kerned. This scenario is tested by
`PdfStandardFont_MeasureWidth_KerningPairs_FollowAfm`.

**PdfStandardFont_MeasureWidth_GlyphAtTwoCodes_KernedAtBoth** (boundary): the space and the non-breaking space before
`T` are both kerned by −50. This scenario is tested by `PdfStandardFont_MeasureWidth_GlyphAtTwoCodes_KernedAtBoth`.

**PdfStandardFont_CanEncode_TextFonts_CoverWindows1252**: for each of the 12 text fonts, every defined Windows-1252
character encodes to its own code, with rejection enabled, and has a positive width. This scenario is tested by
`PdfStandardFont_CanEncode_TextFonts_CoverWindows1252`.

**PdfStandardFont_Encode_WinAnsiCharacters_ReturnsCodes**: €, “, —, and é encode to 0x80, 0x93, 0x97, and 0xE9. This
scenario is tested by `PdfStandardFont_Encode_WinAnsiCharacters_ReturnsCodes`.

**PdfStandardFont_Encode_UnmappableCharacters_SubstituteQuestionMarkOrThrow** (error path): a CJK character and an
emoji each become one question mark, rejection names U+4E2D at index 1, and the text is reported as not encodable.
This scenario is tested by `PdfStandardFont_Encode_UnmappableCharacters_SubstituteQuestionMarkOrThrow`.

**PdfStandardFont_Encode_SymbolGreek_ReturnsBuiltInCodes**: α, β, Δ, Ω, μ and ∆, Ω (ohm), µ (micro) encode to Symbol's
codes, alpha measures 631, and `A` is substituted. This scenario is tested by
`PdfStandardFont_Encode_SymbolGreek_ReturnsBuiltInCodes`.

**PdfStandardFont_Encode_ZapfDingbats_MapsDingbatsAndSubstitutesSpace**: U+2701, U+2702, and U+27BE encode to 0x21,
0x22, and 0xFE, `A` becomes the space, and the first dingbat measures 974. This scenario is tested by
`PdfStandardFont_Encode_ZapfDingbats_MapsDingbatsAndSubstitutesSpace`.

**PdfStandardFont_CreateResource_TextFont_AddsWinAnsiType1Dictionary**: Helvetica-Bold adds exactly
`/Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding`, and the resource holds the
returned reference. This scenario is tested by `PdfStandardFont_CreateResource_TextFont_AddsWinAnsiType1Dictionary`.

**PdfStandardFont_CreateResource_SymbolicFonts_OmitEncoding**: the Symbol and ZapfDingbats dictionaries have no
`/Encoding`. This scenario is tested by `PdfStandardFont_CreateResource_SymbolicFonts_OmitEncoding`.

**PdfStandardFont_CreateResource_NullCallback_ThrowsArgumentNullException** (error path): the callback is required.
This scenario is tested by `PdfStandardFont_CreateResource_NullCallback_ThrowsArgumentNullException`.

**PdfStandardFont_ToFontUnits_WholeAndInvalidValues_ConvertOrThrow** (boundary and error path): 667, -120, 32767, and
-32768 convert exactly, while 667.5, 32768, -32769, and NaN throw `PdfFormatException`. This scenario is tested by
`PdfStandardFont_ToFontUnits_WholeAndInvalidValues_ConvertOrThrow`.

**PdfStandardFont_TryGetByName_NamesAndAliases_FindFont**: Helvetica, Times-BoldItalic, ZapfDingbats, Arial, ArialMT,
Arial,Bold, Arial-BoldMT, Arial-ItalicMT, Arial,BoldItalic, Helvetica,Italic, TimesNewRoman, TimesNewRomanPSMT,
TimesNewRomanPS-BoldMT, "Times New Roman,Italic", Times, CourierNew, CourierNewPS-BoldItalicMT, courier,bold,
Symbol,Bold, and Dingbats find their standard fonts. This scenario is tested by
`PdfStandardFont_TryGetByName_NamesAndAliases_FindFont`.

**PdfStandardFont_TryGetByName_OtherNames_NotFound** (error path): Verdana, Arial-Black, Helvetica-Narrow, a
subset-tagged name, and the empty name find nothing; a null name is refused. This scenario is tested by
`PdfStandardFont_TryGetByName_OtherNames_NotFound`.

**PdfStandardFont_TryGetGlyphWidth_ByNameAndBuiltInEncodings**: Helvetica `A` is 667 and Times-Roman `dotlessi` (which
WinAnsiEncoding does not reach) is 278; an unknown name is not found; Courier's built-in encoding has `quoteright` at
0x27, Symbol's `alpha` at 0x61, and ZapfDingbats's `a1` at 0x21. This scenario is tested by
`PdfStandardFont_TryGetGlyphWidth_ByNameAndBuiltInEncodings`.
