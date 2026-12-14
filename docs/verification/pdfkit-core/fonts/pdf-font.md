### PdfFont

#### Verification Approach

The `PdfFont` unit is verified with unit tests in `Fonts/PdfFontTests.cs`. The abstract class is exercised through a
test double that derives from it, as the library's font kinds do: it maps `A` and `B` to one-byte codes with widths 500
and 600, an emoji to the two-byte code 0x0102 with width 1000, kerns the pair A-B by −50, substitutes code 0x3F with
width 250, and has ascent 800 and descent −200. Every expected code and width is therefore computed by hand, and the
two-byte code covers the composite fonts of embedded fonts. `PdfFontResource` and `PdfGlyph` are tested directly.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Text encodes per Unicode scalar value, with two-byte codes written most significant byte first.
- Characters the font cannot encode, unpaired surrogates included, are substituted or rejected with the character and
  its index.
- Whether text can be encoded is reported for mapped, unmapped, and empty text.
- Widths sum the glyph widths (with kerning when requested) scaled by the font size; characters the font cannot encode
  measure as the substitute.
- Line heights are the ascent minus the descent scaled by the font size.
- Invalid arguments are rejected with the documented exceptions.
- A font resource keeps its reference and accepts glyph records; the base resource completes without replacing any
  object.
- A glyph carries no text unless one is given.

#### Test Scenarios

**PdfFont_Encode_MappedText_ReturnsCodes**: "AB" encodes to 0x41 0x42. This scenario is tested by
`PdfFont_Encode_MappedText_ReturnsCodes`.

**PdfFont_Encode_SurrogatePair_WritesTwoByteCodeBigEndian**: "A" and an emoji encode to 0x41 0x01 0x02. This scenario
is tested by `PdfFont_Encode_SurrogatePair_WritesTwoByteCodeBigEndian`.

**PdfFont_Encode_UnmappableWithSubstitute_UsesSubstituteGlyph**: an unmapped letter and an unpaired surrogate each
become 0x3F. This scenario is tested by `PdfFont_Encode_UnmappableWithSubstitute_UsesSubstituteGlyph`.

**PdfFont_Encode_UnmappableWithThrow_ThrowsNamingCharacterAndIndex** (error path): an unmapped `x` after a surrogate
pair is reported as U+0078 at index 3 for parameter `text`. This scenario is tested by
`PdfFont_Encode_UnmappableWithThrow_ThrowsNamingCharacterAndIndex`.

**PdfFont_Encode_InvalidArguments_Throw** (error path): a null text and an undefined handling value are rejected. This
scenario is tested by `PdfFont_Encode_InvalidArguments_Throw`.

**PdfFont_CanEncode_MappedAndUnmappedText_ReportsWhetherAllMap** (boundary): mapped text with a surrogate pair and the
empty text can be encoded; text with an unmapped letter or an unpaired surrogate cannot; null is rejected. This scenario
is tested by `PdfFont_CanEncode_MappedAndUnmappedText_ReportsWhetherAllMap`.

**PdfFont_MeasureWidth_WithoutKerning_SumsGlyphWidths**: "AB" at 10 points measures 11 points. This scenario is
tested by `PdfFont_MeasureWidth_WithoutKerning_SumsGlyphWidths`.

**PdfFont_MeasureWidth_WithKerning_AddsPairAdjustments**: with kerning, "AB" measures 10.5 points and "BA", which is
not kerned, 11 points. This scenario is tested by `PdfFont_MeasureWidth_WithKerning_AddsPairAdjustments`.

**PdfFont_MeasureWidth_UnmappableCharacter_MeasuresSubstitute**: an unmapped letter at 10 points measures 2.5 points.
This scenario is tested by `PdfFont_MeasureWidth_UnmappableCharacter_MeasuresSubstitute`.

**PdfFont_MeasureWidth_InvalidArguments_Throw** (error path): a null text, NaN, and infinity are rejected. This
scenario is tested by `PdfFont_MeasureWidth_InvalidArguments_Throw`.

**PdfFont_GetKerning_CharacterPair_ScalesAdjustmentBySize**: the pair "AB" kerned by −50 gives −0.5 at 10 points and −1
at 20; "BA", an unmapped second character, and an unpaired surrogate give 0. This scenario is tested by
`PdfFont_GetKerning_CharacterPair_ScalesAdjustmentBySize`.

**PdfFont_GetKerning_Pair_MatchesMeasureWidth**: the pair value equals the difference between the kerned and plain
widths of the pair, and a NaN or infinite size is rejected. This scenario is tested by
`PdfFont_GetKerning_Pair_MatchesMeasureWidth`.

**PdfFont_GetAdvances_Text_OnePerCharacterWithKerningAfterFirst**: "ABA" gives 4.5, 6, and 5 with kerning and 5, 6, and
5 without, a surrogate pair is one element, unmappable characters are the substitute, the sums equal the measured
widths, and the empty text gives an empty array. This scenario is tested by
`PdfFont_GetAdvances_Text_OnePerCharacterWithKerningAfterFirst`.

**PdfFont_GetAdvances_InvalidArguments_Throw** (error path): a null text, NaN, and infinity are rejected. This scenario
is tested by `PdfFont_GetAdvances_InvalidArguments_Throw`.

**PdfFont_GetLineHeight_FontSize_ScalesAscentMinusDescent**: the line height at 12 points is 12 points; NaN is
rejected. This scenario is tested by `PdfFont_GetLineHeight_FontSize_ScalesAscentMinusDescent`.

**PdfFont_ToString_ReturnsBaseFontName**: the font describes itself by its PostScript name. This scenario is tested by
`PdfFont_ToString_ReturnsBaseFontName`.

**PdfFontResource_Constructor_Reference_KeptAndRequired**: a resource keeps its reference, accepts a glyph record, and
rejects a null reference. This scenario is tested by `PdfFontResource_Constructor_Reference_KeptAndRequired`.

**PdfFontResource_Complete_BaseResource_ReplacesNothing** (boundary): completing a base resource after a recorded use
calls the replacement callback for no object, and a null callback is rejected. This scenario is tested by
`PdfFontResource_Complete_BaseResource_ReplacesNothing`.

**PdfGlyph_Text_DefaultAndInitialized_NullOrKept**: a glyph created without a text has none, a glyph given an emoji
keeps it, and the text takes part in equality. This scenario is tested by
`PdfGlyph_Text_DefaultAndInitialized_NullOrKept`.
