### PdfEmbeddedFont

#### Verification Approach

The `PdfEmbeddedFont` unit is verified with unit tests in `Fonts/PdfEmbeddedFontTests.cs`. Most tests use synthetic
fonts from the `SyntheticFontBuilder` test support class, whose glyphs, advances, kerning pairs, metrics, and embedding
permissions are chosen so that every expected value is known; individual tables are replaced to reach each branch (for
example a `head` table with 2048 units per em, an `OS/2` table of version 1, or no `OS/2` table). The real OFL fixtures
are used for collections. The documented dependencies (the *SfntReader*, *CmapTable*, *TrueTypeSubsetter*,
*CffSubsetter*, and
*ToUnicodeCMapWriter* units and the object model) are used as they are, not mocked.

The composite font is exercised through `CreateResource`, `RecordUse`, and `Complete`, with a `TestImageCollector`
standing in for a document: it numbers the added objects, and the completion callback replaces them in place. Font
program streams are inflated with the .NET decompressor and checked with the independent `SfntTestReader` (and, for CFF
subsets, the independent `CffTestReader`), and
ToUnicode streams with the independent `ToUnicodeTestParser`; neither shares code with the library.

#### Test Environment

N/A - standard test environment; the path overload writes a temporary file in a FileScope `ScratchDirectory`, which
deletes it.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every load overload reads the same font, keeps its own copy of the data, and leaves a stream open; invalid arguments
  and face indexes are refused.
- Names, outline formats, glyph counts, units per em, weights, and the subsetting choice are reported.
- Metrics follow the typographic values only when the font requests them, scale with the units per em, and fall back
  to measured or default heights.
- Embedding permissions refuse exactly the restricted and bitmap-only fonts and make no-subsetting fonts whole.
- Text encodes to two-byte glyph IDs, surrogate pairs as one character; missing characters become `.notdef` or are
  rejected.
- Widths are rounded scaled advances; kerning comes from the `kern` table.
- The composite font's dictionaries, descriptor values and flags, `/W` array, font program, names, and ToUnicode map are
  as specified for TrueType, CFF subset, and whole (no-subsetting or damaged CFF) fonts; tags are deterministic;
  completion is repeatable under the same identities.
- Malformed and unsupported fonts are rejected when loaded.

#### Test Scenarios

**PdfEmbeddedFont_Load_BytesSpanStreamAndPath_LoadSameFont**: the synthetic font loaded from an array, a span, a stream,
and a temporary file has the same name, glyph count, and codes; the stream stays open; after the array is cleared, the
first font still writes a valid subset. This scenario is tested by
`PdfEmbeddedFont_Load_BytesSpanStreamAndPath_LoadSameFont`.

**PdfEmbeddedFont_Load_InvalidArguments_Throw** (error path): null array, stream, and path, an empty path, a disposed
stream, face indexes −1 and 1 of a single font, and a missing file throw the documented exceptions. This scenario is
tested by `PdfEmbeddedFont_Load_InvalidArguments_Throw`.

**PdfEmbeddedFont_Load_CollectionFaceIndex_LoadsSelectedFace**: the two-face collection counts two faces, face 0 loads
as TrueType Open Sans and face 1 as CFF Source Sans 3, face 2 is refused, and a single font counts one face. This
scenario is tested by `PdfEmbeddedFont_Load_CollectionFaceIndex_LoadsSelectedFace`.

**PdfEmbeddedFont_Properties_SyntheticFonts_ReportFaceValues**: a TrueType font of weight 700 and the CFF font report
their names, outline formats, glyph counts, units per em, weight, and whether they are subset. This scenario is
tested by `PdfEmbeddedFont_Properties_SyntheticFonts_ReportFaceValues`.

**PdfEmbeddedFont_Metrics_TypoMetricsFlag_UsesTypoOrHheaValues**: without `USE_TYPO_METRICS` the ascent and descent
are the `hhea` values 800 and −200, with it the typographic values 750 and −250; the bounding box, heights, and `post`
values are reported, and at 2000 units per em every value is halved. This scenario is tested by
`PdfEmbeddedFont_Metrics_TypoMetricsFlag_UsesTypoOrHheaValues`.

**PdfEmbeddedFont_Metrics_HeightsNotStated_MeasuredOrDefaulted** (boundary): with an `OS/2` table of version 1, the
cap height and x-height are the tops of the glyphs mapped to H (700) and x (800); without an `OS/2` table they are the
ascent and 0, the weight is 400, and the font is subsettable. This scenario is tested by
`PdfEmbeddedFont_Metrics_HeightsNotStated_MeasuredOrDefaulted`.

**PdfEmbeddedFont_Load_ForbiddenEmbedding_ThrowsLicenseException** (error path): permissions 0x0002, 0x0102, 0x0200,
and 0x0208 throw `PdfFontLicenseException` with the permissions and the font name. This scenario is tested by
`PdfEmbeddedFont_Load_ForbiddenEmbedding_ThrowsLicenseException`.

**PdfEmbeddedFont_Load_PermittedEmbedding_Loads** (boundary): permissions 0, 0x0004, 0x0006, 0x0008, and 0x000A load
as subsettable fonts, and 0x0100 and 0x0104 load as fonts embedded whole. This scenario is tested by
`PdfEmbeddedFont_Load_PermittedEmbedding_Loads`.

**PdfEmbeddedFont_Encode_BmpAndSurrogatePair_WritesGlyphIds**: "AVÄ" and an emoji encode to the big-endian glyph IDs
1, 3, 4, and 6; coverage is reported per text and per character, and surrogate code points and values outside Unicode
do not map. This scenario is tested by `PdfEmbeddedFont_Encode_BmpAndSurrogatePair_WritesGlyphIds`.

**PdfEmbeddedFont_Encode_Unmappable_NotdefOrThrow** (error path): an unmapped letter and an unpaired surrogate become
glyph 0, and rejection names U+0071. This scenario is tested by `PdfEmbeddedFont_Encode_Unmappable_NotdefOrThrow`.

**PdfEmbeddedFont_GetAdvanceWidth_NonThousandUnitsPerEm_RoundsScaledAdvance** (boundary): at 2048 units per em an
advance of 128 (exactly 62.5) gives 63 and 620 gives 303, text measures with these widths, and glyph IDs −1 and 9 are
refused. This scenario is tested by `PdfEmbeddedFont_GetAdvanceWidth_NonThousandUnitsPerEm_RoundsScaledAdvance`.

**PdfEmbeddedFont_MeasureWidth_KernTable_AppliesPairAdjustments**: "AVA" is narrower by both pair adjustments when
kerned, not kerned without a `kern` table, and the adjustment halves at 2000 units per em. This scenario is tested by
`PdfEmbeddedFont_MeasureWidth_KernTable_AppliesPairAdjustments`.

**PdfEmbeddedFont_GetGlyphKerning_GlyphPair_MatchesCharacterPair**: the kern table value of A V scales with the font
size and with 1000 / units per em (halved at 2000 units per em), equals the value `GetKerning` gives for the characters,
a pair that is not kerned gives 0, and glyph IDs −1 and 9 and a NaN size are rejected. This scenario is tested by
`PdfEmbeddedFont_GetGlyphKerning_GlyphPair_MatchesCharacterPair`.

**PdfEmbeddedFont_MeasureWidth_GposKern_AppliesPairAdjustmentsInsteadOfKernTable**: with a GPOS table (A V in format 1,
V B in format 2) "AVB" is narrower by both adjustments only when kerning is requested, "VA" is not kerned although the
`kern` table kerns it, and the adjustment halves at 2000 units per em. This scenario is tested by
`PdfEmbeddedFont_MeasureWidth_GposKern_AppliesPairAdjustmentsInsteadOfKernTable`.

**PdfEmbeddedFont_Complete_TrueType_WritesCompositeFontAndSubset**: showing "AÄ" adds the Type0 font (Identity-H,
descendant 2, ToUnicode 5, a tagged name), the CIDFontType2 (identity map, Adobe-Identity-0, `/W` `[0 [500 600] 4
[600]]`), the descriptor (flags 4, bounding box, ascent 800, descent −200, cap height 700, x-height 500, stem 96,
`/FontFile2`), a valid 6-glyph subset with `/Length1` and no `cmap`, and a ToUnicode map of A and Ä with no text for
`.notdef`. This scenario is tested by `PdfEmbeddedFont_Complete_TrueType_WritesCompositeFontAndSubset`.

**PdfEmbeddedFont_Complete_WidthRuns_CompactWidthArray** (boundary): glyphs 0 to 3 of equal width are written as the
range `0 3 500`, followed by the lists `4 [600]` and `6 [900 550 250]`. This scenario is tested by
`PdfEmbeddedFont_Complete_WidthRuns_CompactWidthArray`.

**PdfEmbeddedFont_Complete_GlyphSets_DeterministicTags**: "AB" and "BAB" give the same subset name, "AV" another, and
the tag equals the tag of the glyph set {0, 1, 2}. This scenario is tested by
`PdfEmbeddedFont_Complete_GlyphSets_DeterministicTags`.

**PdfEmbeddedFont_Complete_ConflictingTexts_FirstTextKept** (boundary): A recorded with "A" and then "X" maps to "A";
glyphs without text, with an empty text, or with a text of 257 code units, and the `.notdef` substitute are mapped to
no text (an empty destination) and are in the `/W` array. This scenario is tested by
`PdfEmbeddedFont_Complete_ConflictingTexts_FirstTextKept`.

**PdfEmbeddedFont_Complete_TextRecordedLater_EmptyMappingReplaced** (boundary): the dieresis recorded without a text
(the second glyph of a cluster) maps to no text after the first completion, and to its own text after a text is
recorded for it and the font is completed again. This scenario is tested by
`PdfEmbeddedFont_Complete_TextRecordedLater_EmptyMappingReplaced`.

**PdfEmbeddedFont_Complete_Repeated_RewritesOnlyAfterNewGlyphs**: completing again without new glyphs, or after a
glyph seen before, replaces nothing; after a new glyph, both streams are replaced under objects 4 and 5 and the name
changes; no object is added, and a null callback is refused. This scenario is tested by
`PdfEmbeddedFont_Complete_Repeated_RewritesOnlyAfterNewGlyphs`.

**PdfEmbeddedFont_Complete_Cff_EmbedsCidKeyedSubset**: the CFF font's Type0 font is named
`TAG+SyntheticCff-Regular-Identity-H`, its CIDFontType0 has no CID-to-GID map, and its `/FontFile3` of subtype
CIDFontType0C is a bare CID-keyed CFF program (read with the independent `CffTestReader`) named like the CIDFont, with
`.notdef` and A. This scenario is tested by `PdfEmbeddedFont_Complete_Cff_EmbedsCidKeyedSubset`.

**PdfEmbeddedFont_Complete_CffNoSubsettingFlag_EmbedsWholeOpenTypeProgram**: a CFF font with permissions 0x0100 has the
untagged Type0 name `SyntheticCff-Regular-Identity-H`, a CIDFontType0 without a CID-to-GID map, and a `/FontFile3` of
subtype OpenType that is an `OTTO` program holding the original `CFF ` and `cmap` tables. This scenario is tested by
`PdfEmbeddedFont_Complete_CffNoSubsettingFlag_EmbedsWholeOpenTypeProgram`.

**PdfEmbeddedFont_Complete_CffWithDamagedCharString_FallsBackToWholeFace** (error path): a subsettable CFF font
whose glyph for A holds a reserved operator is saved whole, untagged, as an OpenType program with its original `CFF `
table, instead of failing. This scenario is tested by
`PdfEmbeddedFont_Complete_CffWithDamagedCharString_FallsBackToWholeFace`.

**PdfEmbeddedFont_Complete_CffWithTruncatedCharString_FallsBackToWholeFace** (error path): a subsettable CFF font whose
glyph for A runs out of data without `endchar` is saved whole, untagged, as an OpenType program with its original
`CFF ` table. This scenario is tested by `PdfEmbeddedFont_Complete_CffWithTruncatedCharString_FallsBackToWholeFace`.

**PdfEmbeddedFont_Complete_NoSubsettingFlag_EmbedsWholeFace**: a font with permissions 0x0100 is a CIDFontType2 named
without a tag whose program holds all 9 glyphs and the `cmap` table. This scenario is tested by
`PdfEmbeddedFont_Complete_NoSubsettingFlag_EmbedsWholeFace`.

**PdfEmbeddedFont_CreateResource_StyleValues_SetDescriptorFlags**: a fixed-pitch serif font with an italic angle of −12
gets flags 71 and the angle; a font italic only by its `OS/2` selection gets flags 68; a null callback is refused. This
scenario is tested by `PdfEmbeddedFont_CreateResource_StyleValues_SetDescriptorFlags`.

**PdfEmbeddedFont_Load_MalformedOrUnsupported_ThrowsPdfExceptions** (error path): a truncated font, a
self-referencing composite glyph, a CFF font whose CharStrings INDEX is cut short, and a TrueType font with a truncated
simple glyph throw `PdfFormatException`; CFF2 data, a CID-keyed CFF font, and a WOFF font throw
`PdfUnsupportedFeatureException`; data that is not a font has no face count. This scenario is tested by
`PdfEmbeddedFont_Load_MalformedOrUnsupported_ThrowsPdfExceptions`.
