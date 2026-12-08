### PdfDocumentFont

#### Verification Approach

The `PdfDocumentFont` unit is verified with unit tests in `Fonts/PdfDocumentFontTests.cs`. Fonts are loaded from
hand-built font dictionaries through the in-memory `TestObjectResolver` test double, which stands in for a document and
can hold references and reference cycles; every entry and its expected effect is visible in the test. The CMap parser,
the simple-font encodings, the standard encodings, and the standard fonts are documented dependencies used as they
are; nothing is mocked. Expected values come from ISO 32000-2, the Adobe AFM files (Helvetica, Helvetica-Bold), and the
Adobe Glyph List.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every font and CIDFont subtype yields its kind; unknown subtypes are reported.
- Simple fonts read one-byte codes; Identity-H reads two-byte codes; embedded CMaps read codes of their ranges.
- The ToUnicode map comes before the encoding; used CMaps are followed and cycles cut; producer conventions apply only
  without a ToUnicode map; the default base encodings follow the font type and symbolic flag.
- CIDs come from Identity or embedded CMaps (0 when unmapped), not from unsupported predefined CMaps; glyph IDs come
  from the CIDToGIDMap stream or Identity.
- Widths follow `/Widths`, `/MissingWidth`, the AFM fallback (aliases included), `/W`, and `/DW`; vertical metrics
  follow `/W2` and `/DW2`.
- The descriptor, the program (each `/FontFile` entry), the Type 3 entries, and the fallback font are reported.
- Malformed entries are warnings, never exceptions; null arguments are refused.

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
