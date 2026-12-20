### PdfDocumentFont

#### Verification Approach

The `PdfDocumentFont` unit is verified with unit tests in `Fonts/PdfDocumentFontTests.cs`. Fonts are loaded from
hand-built font dictionaries through the in-memory `TestObjectResolver` test double, which stands in for a document and
can hold references and reference cycles; every entry and its expected effect is visible in the test. The CMap parser,
the simple-font encodings, the standard encodings, the standard fonts, and the program readers (`Type1FontReader`,
`CffFontReader`, `SfntReader`, `CmapTable`) are documented dependencies used as they are; embedded programs are built
with the `SyntheticFontBuilder` test support class or written as PostScript text, or are the Open Sans fixture, and
nothing is mocked. Compressed font streams are built with the `TestEncoders` test support class, and the font-stream
budget is a `FilterPipeline.DecodeBudget` (Filters subsystem, a documented dependency), whose charged bytes the tests
read. Expected values come from ISO 32000-2, the Adobe AFM files (Helvetica, Helvetica-Bold), the Adobe Glyph List,
and, for program advances, the fixture's own tables read with `SfntReader` and `CmapTable`.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every font and CIDFont subtype yields its kind; unknown subtypes are reported.
- Simple fonts read one-byte codes; Identity-H reads two-byte codes; embedded CMaps read codes of their ranges.
- The ToUnicode map comes before the encoding for the codes it maps, an empty destination in it gives its code no text,
  and codes it does not map (or all codes, when it maps nothing) fall back to the encoding, the program's Unicode
  subtable, and the glyph's `post` name; used CMaps are followed and cycles cut; producer conventions apply only
  without a ToUnicode map; the default base encodings follow the font type and symbolic flag.
- CIDs come from Identity or embedded CMaps (0 when unmapped), not from unsupported predefined CMaps; glyph IDs come
  from the CIDToGIDMap stream or Identity.
- Widths follow `/Widths`, the program advances of a TrueType font without `/Widths`, `/MissingWidth`, the AFM
  fallback (aliases included), `/W`, and `/DW`; vertical metrics follow `/W2` and `/DW2`.
- Font streams beyond their size limits (64 MiB program, 16 MiB CMap, 1 MiB CIDToGIDMap) are ignored with warnings, a
  stream at its limit is read; fonts loaded with one stream cache decode a shared stream once, charging the budget
  once, and a stream beyond what the budget has left is refused with a warning and read under a later budget.
- The descriptor, the program (each `/FontFile` entry), the Type 3 entries, and the fallback font are reported.
- Malformed entries are warnings, never exceptions; null arguments are refused.
- Embedded Type 1 and CFF programs give the default base encoding and the program font matrix; simple TrueType fonts
  select glyphs by the rules of ISO 32000-2 §9.6.5.4, with glyph 0 for a nonsymbolic code whose encoded character the
  character map lacks; the reader of a program follows its data (OTTO, TrueType, Type 1, and CFF signatures) and not
  its label, with a warning and `DetectedProgramKind` when they disagree; CFF programs select glyphs by name and
  CID-keyed CFF charsets
  map CIDs to glyphs; symbolic TrueType codes take their text and glyph names from the program's Unicode subtable or its
  `post` names; a `/BaseFont` string is decoded as the font name; malformed programs
  are warnings, never exceptions.
- The reason a code has no Unicode text is a stable sentence fragment for every font variant, naming the predefined CMap
  and its character collection, or the CID to Unicode map, when it is not available, and suggesting the CJK package
  only while no provider is registered.
- A composite font that names a predefined CMap a provider has gets CIDs and the writing mode from it, and a font of an
  Adobe CJK collection without ToUnicode gets text from the collection map, also with Identity-H, never reading the
  map when a ToUnicode map exists.

#### Test Scenarios

**PdfDocumentFont_Load_Subtypes_YieldKinds**: Type1, MMType1, TrueType, Type3, Type0 over CIDFontType0 and
CIDFontType2 give their kinds; Type0 over CIDFontType9 and the subtype OpenType give `Unknown` with warnings. This
scenario is tested by `PdfDocumentFont_Load_Subtypes_YieldKinds`.

**PdfDocumentFont_ReadCodes_SimpleIdentityAndEmbeddedCMap** (boundary): a simple font reads 41 00 FF as three
one-byte codes; Identity-H reads 0041, 1234, and a trailing odd byte as a one-byte code; an embedded CMap with ranges
00-7F and 8000-FFFF reads 41, 8005 (CID 505), and 42; an empty span is refused by `ReadCode` and gives no codes from
`ReadCodes`. This scenario is tested by `PdfDocumentFont_ReadCodes_SimpleIdentityAndEmbeddedCMap`.

**PdfDocumentFont_GetUnicode_ToUnicodeFirstThenEncoding**: a WinAnsi TrueType font whose ToUnicode map maps A to X and
B to ff decodes A, B as X, ff, and C and 0x80 through WinAnsiEncoding as C and €; an Identity-H font without a
ToUnicode map has no text. This scenario is tested by `PdfDocumentFont_GetUnicode_ToUnicodeFirstThenEncoding`.

**PdfDocumentFont_GetUnicode_EmptyToUnicodeDestination_SuppressesFallbacks** (boundary): in a WinAnsi font whose
ToUnicode map gives 0x41 an empty destination, code 0x41 has no text although the encoding names it A, other codes still
follow the map and then the encoding, and a map of only the empty destination is honored without a warning (it still
suppresses the fallbacks, but `HasToUnicode` is false for it and true for the map with a real mapping). This
scenario is tested by `PdfDocumentFont_GetUnicode_EmptyToUnicodeDestination_SuppressesFallbacks`.

**PdfDocumentFont_GetUnicode_UseCMapParentAndCycle** (error path): a ToUnicode stream whose `/UseCMap` references a
parent stream decodes its own and the parent's codes; two streams using each other decode both levels and report the
cycle. This scenario is tested by `PdfDocumentFont_GetUnicode_UseCMapParentAndCycle`.

**PdfDocumentFont_GetUnicode_ProducerConventionsWithoutToUnicodeOnly**: a code named `g41` decodes to A only for the
font without a ToUnicode map. This scenario is tested by
`PdfDocumentFont_GetUnicode_ProducerConventionsWithoutToUnicodeOnly`.

**PdfDocumentFont_GetUnicode_DefaultBaseEncodings**: without `/Encoding`, Helvetica decodes 0x27 as ’
(StandardEncoding), Verdana (TrueType) as ' (WinAnsiEncoding), Symbol 0x61 as α, ZapfDingbats 0x21 as ✁, and a
symbolic TrueType font decodes nothing. This scenario is tested by `PdfDocumentFont_GetUnicode_DefaultBaseEncodings`.

**PdfDocumentFont_GetCid_IdentityEmbeddedAndUnsupported** (error path): Identity-V maps 1234 to CID 1234 and writes
vertically; an embedded CMap maps 0010 to 77 and the unmapped 0011 to 0; UniGB-UCS2-H reads two-byte codes, maps no
CID, and reports the CMap; a simple font has no CIDs. This scenario is tested by
`PdfDocumentFont_GetCid_IdentityEmbeddedAndUnsupported`.

**PdfDocumentFont_GetGlyphId_CidToGidMapIdentityAndSimple** (boundary): a CIDToGIDMap stream with an odd trailing byte
maps CIDs 1 and 2 to 7 and 0x0102 and CID 3 (past its end) to 0; Identity and CIDFontType0 give the CID; a simple font
gives no glyph ID. This scenario is tested by `PdfDocumentFont_GetGlyphId_CidToGidMapIdentityAndSimple`.

**PdfDocumentFont_GetWidth_SimpleWidthsAndMissingWidth** (boundary): widths 500 and a referenced 250.5 for codes 65 and
66, a name for 67 (missing width with a warning), an entry past `/LastChar` ignored, and the missing width 333 for
codes outside the range. This scenario is tested by `PdfDocumentFont_GetWidth_SimpleWidthsAndMissingWidth`.

**PdfDocumentFont_GetWidth_StandardFontAfmFallback**: Helvetica without widths gives A 0.667; `ABCDEF+Arial,Bold`
with WinAnsiEncoding is Helvetica-Bold and gives € 0.556; an unknown font gives 0. This scenario is tested by
`PdfDocumentFont_GetWidth_StandardFontAfmFallback`.

**PdfDocumentFont_GetWidth_CompositeWAndDw** (error path): `/W [10 [100 200] 20 29 300 /bad]` with `/DW 600` gives 0.1,
0.2, 0.3 over the range, 0.6 elsewhere, and one warning; without `/DW` the width is 1. This scenario is tested by
`PdfDocumentFont_GetWidth_CompositeWAndDw`.

**PdfDocumentFont_GetVerticalMetrics_W2AndDw2**: `/W2` in both forms gives (−0.9, 0.4, 0.8) and (−0.7, 0.25, 0.85);
`/DW2 [900 −1100]` gives (−1.1, half the width, 0.9); the defaults are (−1, 0.5, 0.88). This scenario is tested by
`PdfDocumentFont_GetVerticalMetrics_W2AndDw2`.

**PdfDocumentFont_Descriptor_ReadsEntriesAndFlags** (error path): every descriptor entry and the flags 71 (fixed
pitch, serif, symbolic, italic) are read; a three-number bounding box, a name as ascent, and absent entries take
their defaults. This scenario is tested by `PdfDocumentFont_Descriptor_ReadsEntriesAndFlags`.

**PdfDocumentFont_Program_FontFileEntries**: `/FontFile`, `/FontFile2`, and `/FontFile3` with the subtypes Type1C,
CIDFontType0C, OpenType, and another give their program kinds, and the Flate-compressed data decodes with the font's
or a given resolver. This scenario is tested by `PdfDocumentFont_Program_FontFileEntries`.

**PdfDocumentFont_Type3_MatrixCharProcsResourcesAndWidths**: a Type 3 font with the matrix [0.1 0 0 0.1 0 0] reports
it, finds the glyph procedure of A through `/Differences`, none for B, its resources and bounding box, and the width
10 × 0.1. This scenario is tested by `PdfDocumentFont_Type3_MatrixCharProcsResourcesAndWidths`.

**PdfDocumentFont_Type3_InvalidMatrix_DefaultWithWarning** (error path): a singular matrix and missing glyph
procedures give the default matrix and two warnings; a Type 1 font has the default matrix and no glyph procedures.
This scenario is tested by `PdfDocumentFont_Type3_InvalidMatrix_DefaultWithWarning`.

**PdfDocumentFont_Fallback_HelveticaStandardEncoding**: the fallback is one instance, a Type 1 Helvetica font with
StandardEncoding text, AFM widths, one-byte codes, and no warnings. This scenario is tested by
`PdfDocumentFont_Fallback_HelveticaStandardEncoding`.

**PdfDocumentFont_Load_MalformedEntries_RecordedAsWarnings** (error path): a ToUnicode name, `/Widths` in a reference
cycle, a descriptor of the wrong type, a ToUnicode map with no mappings, a Type0 font without a descendant or usable
encoding, and a CIDToGIDMap of the wrong type each give their warnings while the fonts still decode. This scenario is
tested by `PdfDocumentFont_Load_MalformedEntries_RecordedAsWarnings`.

**PdfDocumentFont_Load_NullArguments_Throw** (error path): a null dictionary and a null resolver are refused. This
scenario is tested by `PdfDocumentFont_Load_NullArguments_Throw`.

**PdfDocumentFont_GetUnicode_Type1ProgramBuiltInEncoding_IsBase**: a symbolic Type 1 font without `/Encoding` takes
`alpha` and `beta` at 65 and 66 from its program (text α), a font with `/Differences [66 /B]` keeps `alpha` at 65 and
gets B at 66, the program matrix [0.002 0 0 0.002 0 0] is reported beside the font matrix, and Type 1 programs give no
glyph IDs. This scenario is tested by `PdfDocumentFont_GetUnicode_Type1ProgramBuiltInEncoding_IsBase`.

**PdfDocumentFont_GetGlyphId_Type1CProgram_SelectsGlyphsByName**: a CFF program with `A` and `B` at built-in codes
0x61 and 0x62 selects glyphs 1 and 2 for them (text A) and .notdef for 0x41; with WinAnsiEncoding, 0x41 and 0x42 select
glyphs 1 and 2 by name and 0x43 .notdef; the CFF default matrix is reported. This scenario is tested by
`PdfDocumentFont_GetGlyphId_Type1CProgram_SelectsGlyphsByName`.

**PdfDocumentFont_Load_WronglyLabeledPrograms_ReadByTheirData**: a bare CFF program with glyphs A and B is loaded as an
OpenType font declared `/Type1C` and `/CIDFontType0C`, as a bare CFF program declared `/OpenType`, in `/FontFile2`, and
with no `/Subtype`, and under its right label: every font selects glyphs 1 and 2 for A and B through WinAnsiEncoding; a
TrueType program declared `/Type1C` selects its A glyph; `DetectedProgramKind` is OpenType, OpenType, CFF, CFF, and
TrueType; each disagreement gives exactly one warning naming the declared and the detected format, the right label
gives none, and no warning mentions the CFF "major version". This scenario is tested by
`PdfDocumentFont_Load_WronglyLabeledPrograms_ReadByTheirData`.

**PdfDocumentFont_Load_ProgramSignatures_RecognizedFromData** (boundary): `OTTO`, `00 01 00 00`, `true`, `%!`, the PFB
marker `80 01`, and a CFF header are recognized as OpenType, TrueType (twice), Type 1 (twice), and CFF; a CFF header
whose header size lies beyond the data, a CFF2 header, garbage, and empty data are not recognized; the two CFF kinds are
one format and TrueType and OpenType are not. This scenario is tested by
`PdfDocumentFont_Load_ProgramSignatures_RecognizedFromData`.

**PdfDocumentFont_GetGlyphId_SimpleTrueType_Iso32000Rules**: a nonsymbolic font selects A and Ä (0xC4) through (3, 1)
and .notdef for C; `/Differences` renaming 0x41 `B` selects B; a symbolic font with a (3, 0) subtable selects V for
0x41 through 0xF041; (1, 0) subtables select by byte for a symbolic font and by Mac OS Roman code (Ä at 0x80) for a
nonsymbolic one; a symbolic font with only Unicode subtables selects Z by its code; a font without a program has no
glyph IDs. This scenario is tested by `PdfDocumentFont_GetGlyphId_SimpleTrueType_Iso32000Rules`.

**PdfDocumentFont_GetUnicode_SymbolicTrueType_ReverseUnicodeMap**: a symbolic code whose glyph only the (3, 0)
subtable maps has no text; with a (3, 1) mapping of U+0056 to the same glyph its text is V. This scenario is tested by
`PdfDocumentFont_GetUnicode_SymbolicTrueType_ReverseUnicodeMap`.

**PdfDocumentFont_GetUnicode_SymbolicTrueTypeWithoutEncoding_PostNamesThroughMacRomanCmap**: the font of pdf.js
issue1350.pdf in miniature — a symbolic TrueType font without `/Encoding`, an empty ToUnicode CMap, a program whose only
character map is a (1, 0) format 0 subtable and whose `post` table is version 2.0 with standard Macintosh indices (and
one stored name `uni263A`), and a `/BaseFont` hex string with a byte order mark and embedded NULs. Codes 0x41, 0x56,
0x20, and 0x7E have the text A, V, a space, and ☺ and the glyph names `A`, `V`, `space`, and `uni263A`; an unmapped code
has neither; `HasToUnicode` is false; `BaseFontName` is `ABCDEF+Arial-BoldMT`; and the empty CMap and the string
`/BaseFont` are both reported. This scenario is tested by
`PdfDocumentFont_GetUnicode_SymbolicTrueTypeWithoutEncoding_PostNamesThroughMacRomanCmap`.

**PdfDocumentFont_GetUnicode_SymbolicTrueTypeSymbolCmap_PostNames**: a symbolic font whose only character map is the
(3, 0) subtable under 0xF000 gives the glyph IDs, names, and text A and V through the `post` table, and none for an
unmapped code. This scenario is tested by `PdfDocumentFont_GetUnicode_SymbolicTrueTypeSymbolCmap_PostNames`.

**PdfDocumentFont_GetUnicode_SymbolicTrueTypePostFormat1_StandardNamesByGlyphId**: with a version 1.0 `post` table, the
code that selects glyph 4 has the glyph name `exclam` and the text !. This scenario is tested by
`PdfDocumentFont_GetUnicode_SymbolicTrueTypePostFormat1_StandardNamesByGlyphId`.

**PdfDocumentFont_GetUnicode_PartialToUnicode_OverridesOnlyItsCodes** (boundary): precedence of the Unicode sources. In
a symbolic font whose ToUnicode CMap maps 0x41 to X and 0x5A to an empty destination, code 0x41 is X, code 0x5A has no
text (the program would give Z), codes 0x56, 0x42, and 0x7E fall back to the program's names (V, B, ☺), the glyph names
are unaffected (`A`, `Z`), and the font has no issues. This scenario is tested by
`PdfDocumentFont_GetUnicode_PartialToUnicode_OverridesOnlyItsCodes`.

**PdfDocumentFont_GetUnicode_NonsymbolicTrueTypeWithoutEncoding_EncodingFirstThenProgram**: in a nonsymbolic TrueType
font without `/Encoding`, code 0x41 keeps the WinAnsiEncoding name and text A (not the `post` name B of the glyph the
program selects), and code 0x01, which WinAnsiEncoding leaves undefined, takes its text ☺ and name `uni263A` from the
program. This scenario is tested by
`PdfDocumentFont_GetUnicode_NonsymbolicTrueTypeWithoutEncoding_EncodingFirstThenProgram`.

**PdfDocumentFont_Load_BaseFontString_DecodedWithFallback** (boundary, error path): a PDFDocEncoding `/BaseFont` string
`Helvetica` names the font and identifies the standard font; a UTF-16BE string of only NULs gives an empty name, so the
descriptor's `/FontName` is used; an empty string with no descriptor leaves the name empty; each is reported as a font
defect. This scenario is tested by `PdfDocumentFont_Load_BaseFontString_DecodedWithFallback`.

**PdfDocumentFont_Load_BaseFontStringDescriptorNameIsStandardFont_UsesAfmWidths**: a Type 1 font without `/Widths`
whose `/BaseFont` string is empty and whose descriptor `/FontName` is `Helvetica` takes that name, identifies the
standard font Helvetica, and gives the Helvetica AFM width 0.667 for `A`. This scenario is tested by
`PdfDocumentFont_Load_BaseFontStringDescriptorNameIsStandardFont_UsesAfmWidths`.

**PdfDocumentFont_GetGlyphId_MacRomanCodeTheCmapLacks_GlyphZero**: a nonsymbolic font whose only subtable is (3, 1)
mapping U+00E0 (glyph A) and U+0041 (glyph B) gives glyph 0 for code 0xE0 under MacRomanEncoding (the encoding says
U+2021, the font lacks it, and the code's own value must not select U+00E0) and B for 0x41; under WinAnsiEncoding and
with no `/Encoding` code 0xE0 selects A; with an added (1, 0) subtable mapping 0xE0 to V, MacRomanEncoding selects V;
a `/Differences` name `g23` without a Unicode value still falls back to the code and selects A. This scenario is
tested by `PdfDocumentFont_GetGlyphId_MacRomanCodeTheCmapLacks_GlyphZero`.

**PdfDocumentFont_GetGlyphId_SymbolicMacRomanCodeTheCmapLacks_CodeAsUnicode**: the same (3, 1)-only font marked symbolic
with MacRomanEncoding still selects A for code 0xE0 by the code's own value. This scenario is tested by
`PdfDocumentFont_GetGlyphId_SymbolicMacRomanCodeTheCmapLacks_CodeAsUnicode`.

**PdfDocumentFont_GetGlyphId_CidKeyedCff_CharsetMapsCids**: a CIDFontType0 font with a CID-keyed CFF program (bare, and
as the `CFF ` table of an OpenType program) maps CIDs 101 and 102 to glyphs 2 and 3 and CID 5 to glyph 0, with no
names or text. This scenario is tested by `PdfDocumentFont_GetGlyphId_CidKeyedCff_CharsetMapsCids`.

**PdfDocumentFont_GetUnicode_NameKeyedCffComposite_GlyphNames**: a CIDFontType0 font with a name-keyed CFF program
names CID 1 `A` (text A) and CID 2 `uni20AC` (text €), and CID 7 beyond the glyph count selects glyph 0 with no text.
This scenario is tested by `PdfDocumentFont_GetUnicode_NameKeyedCffComposite_GlyphNames`.

**PdfDocumentFont_Load_MalformedPrograms_NeverThrow** (error path): for every program key and `/FontFile3` subtype,
garbage, empty data, and twelve truncations each of a CFF and a TrueType program load as simple and composite fonts
whose lookups never throw, and a program stream with an unknown filter is reported as unreadable. This scenario is
tested by `PdfDocumentFont_Load_MalformedPrograms_NeverThrow`.

**PdfDocumentFont_Load_FontStreamsBeyondLimits_IgnoredWithWarnings** (boundary, error path): a TrueType font whose Flate
ToUnicode CMap decodes to just over 16 MiB and whose Flate program decodes to just over 64 MiB loads with a warning for
each, decodes code 0x41 to A through its encoding, and its `Program.GetData` throws `PdfFormatException`; a
CIDFontType2 font whose CIDToGIDMap decodes to 1 MiB + 2 bytes is reported and uses Identity, and one whose map
decodes to exactly 1 MiB is read without warnings. This scenario is tested by
`PdfDocumentFont_Load_FontStreamsBeyondLimits_IgnoredWithWarnings`.

**PdfDocumentFont_Load_SharedStreams_ReadOnceWithinBudget** (boundary): three fonts loaded with one stream cache and a
budget of 150,000 bytes share a Flate ToUnicode CMap of 100,000 bytes and all map 0x41 to X, the budget charged
exactly 100,000 bytes; a fourth font with its own copy does not fit what is left, maps 0x41 to A through its encoding
with a warning naming the font data limit, and the cache counts one refusal; under a new budget the copy is read. This
scenario is tested by `PdfDocumentFont_Load_SharedStreams_ReadOnceWithinBudget`.

**PdfDocumentFont_GetWidth_TrueTypeWithoutWidths_ProgramAdvances** (boundary): Open Sans embedded in a TrueType font
without `/Widths` gives A, W, and i the advances of their glyphs divided by the 2,048 units per em (W wider than i), a
code that selects no glyph width 0, and no warnings; the same program with `/Widths` for code 0x41 only gives 0.7 for
it and 0 for 0x42. This scenario is tested by `PdfDocumentFont_GetWidth_TrueTypeWithoutWidths_ProgramAdvances`.

**PdfDocumentFont_GetUnmappedReason_Variants**: the reason a code has no Unicode text is a stable sentence fragment: a
simple font without a ToUnicode map and without a program says that the encoding gives no text, one with a ToUnicode
map says that the map has no entry and that the encoding gives no text, an Identity-H font says "CID font without
ToUnicode", a font with an unavailable predefined
CMap adds that the CMap is not available and names it with its character collection (`UniJIS-UCS2-H`, Adobe-Japan1) or
without one (`UniKS-UCS2-H`), both followed by the suggestion to reference `DemaConsulting.PdfKit.CJK` because no
provider is registered, and the fallback font has a non-empty reason. This scenario is tested by
`PdfDocumentFont_GetUnmappedReason_Variants`.

**PdfDocumentFont_GetUnmappedReason_TrueTypeProgram_NamesConsultedSources**: a symbolic TrueType font whose program has
a character map and `post` names says that the encoding, and the character map and glyph names of the font program,
give no text; one whose program has a character map but a version 3.0 `post` table says only that the encoding and the
character map of the font program give no text. This scenario is tested by
`PdfDocumentFont_GetUnmappedReason_TrueTypeProgram_NamesConsultedSources`.

**PdfDocumentFont_GetUnmappedReason_PostNamesWithoutCmap_NamesNoProgramSources** (boundary): a program with `post` names
but no `cmap` table selects no glyphs, so its codes have no text or glyph name and the reason names only the encoding.
This scenario is tested by `PdfDocumentFont_GetUnmappedReason_PostNamesWithoutCmap_NamesNoProgramSources`.

**PredefinedCMaps_GetUnmappedReason_SuggestsPackageOnlyWithoutProviders**: without a provider, an unavailable encoding
CMap (`GBK-EUC-H` of Adobe-GB1) and an unavailable collection map (`Adobe-Korea1-UCS2` for an Identity-H font) are named
with the suggestion, their codes have no CID or text; once a provider that has neither is registered the same reasons
carry no suggestion. This scenario is tested by `PredefinedCMaps_GetUnmappedReason_SuggestsPackageOnlyWithoutProviders`.

**PredefinedCMaps_FontDecoding_PredefinedCMapAndCollection_MapsCidsAndText**: a provider with a horizontal and a
vertical predefined CMap and an `Adobe-Japan1-UCS2` map gives fonts that name them CIDs 100 and 101 for the codes A and
B, the hiragana text of those CIDs, the vertical writing mode, and no text for a code without CID or for a CID the map
lacks. This scenario is tested by `PredefinedCMaps_FontDecoding_PredefinedCMapAndCollection_MapsCidsAndText`.

**PredefinedCMaps_FontDecoding_IdentityEncodingInCollection_UsesCollectionMapOnlyWithoutToUnicode**: an Identity-H font
of Adobe-GB1 takes the text of CID 100 from the collection map; a font with a ToUnicode map keeps its own text and the
provider is never asked for the collection map; a font of another collection (Identity) has no text and asks for
nothing. This scenario is tested by
`PredefinedCMaps_FontDecoding_IdentityEncodingInCollection_UsesCollectionMapOnlyWithoutToUnicode`.

**GlyphOutlineProbe_IsGlyphEmpty_TrueTypeGlyphs_EmptyOnlyWithoutData** (boundary, a theory over short and long `loca`):
of five glyphs, those without data and with a header that states no contours are empty; a glyph with an outline, a
composite glyph, a glyph past the last one, and a negative glyph ID are not. This scenario is tested by
`GlyphOutlineProbe_IsGlyphEmpty_TrueTypeGlyphs_EmptyOnlyWithoutData`.

**GlyphOutlineProbe_Create_WithoutGlyfTable_ReturnsNull**: a font program without a `glyf` table has no probe. This
scenario is tested by `GlyphOutlineProbe_Create_WithoutGlyfTable_ReturnsNull`.

**GlyphOutlineProbe_IsCharStringEmpty_Charstrings_EmptyOnlyWhenProvablyBlank** (a theory of 19 charstrings): the end
operator alone, with a width, with numbers of every size, with stems, moves, and a hint mask are empty; a line, a curve,
a subroutine call (local and global), a flex, an accent composition, an odd number of operands, a missing end operator,
a truncated mask or number, and an empty array are not. This scenario is tested by
`GlyphOutlineProbe_IsCharStringEmpty_Charstrings_EmptyOnlyWhenProvablyBlank`.

**GlyphOutlineProbe_IsCharStringEmpty_VeryLongCharstring_NotWalkedToTheEnd** (boundary): a charstring of more numbers
than the step limit before its end operator is not reported as empty. This scenario is tested by
`GlyphOutlineProbe_IsCharStringEmpty_VeryLongCharstring_NotWalkedToTheEnd`.
