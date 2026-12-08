### StandardEncodings

#### Verification Approach

The `StandardEncodings` unit is verified with unit tests in `Fonts/StandardEncodingsTests.cs`. WinAnsiEncoding is
checked against the .NET Windows-1252 code page (`CodePagesEncodingProvider`), an independent implementation of the
same character set, and against the glyph names of ISO 32000-2 Annex D. The built-in encodings are built from small
hand-written glyph name tables, so each expected code follows from the table and the Unicode values the Adobe glyph
lists assign. The embedded data files are read directly; no mocking is used.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- All 218 defined WinAnsi codes map back from their Windows-1252 characters, with the Annex D glyph names.
- Undefined codes and control characters have no glyph and no character.
- Symbol maps the glyph list values and the Greek aliases; ZapfDingbats maps the dingbats and the space.
- The lowest code wins for duplicate characters, and aliases of unencoded glyphs are ignored.
- Glyph lists are parsed with comments, sequences, and duplicates handled, and malformed lines rejected.
- The embedded glyph lists, AFM files, and notice are readable; a missing file is reported.
- Every embedded file is stored as gzip data smaller than the file and decompresses to bytes whose SHA-256 checksum
  equals the one recorded in the provenance README.
- StandardEncoding has the 149 codes of the Helvetica AFM file with the Adobe standard glyph names; MacRomanEncoding
  and MacExpertEncoding have the Annex D glyph names at their spot codes.
- The multi-character glyph list entries are read as text, including supplementary characters, and invalid values are
  rejected.

#### Test Scenarios

**StandardEncodings_WinAnsi_DefinedCodes_MatchWindows1252**: each code from 0x20 to 0xFF, except the six undefined
ones, maps back from its Windows-1252 character and has a glyph name; 218 codes are defined. This scenario is tested by
`StandardEncodings_WinAnsi_DefinedCodes_MatchWindows1252`.

**StandardEncodings_WinAnsi_GlyphNames_FollowAnnexD**: nine codes have their Annex D names, including the apostrophe
(0x27), the grave accent (0x60), the space (0xA0), and the hyphen (0xAD). This scenario is tested by
`StandardEncodings_WinAnsi_GlyphNames_FollowAnnexD`.

**StandardEncodings_WinAnsi_UndefinedCodes_AreNotMapped** (boundary): the undefined codes, line feed, 0x1F, codes −1
and 256, and a CJK character have no glyph or code. This scenario is tested by
`StandardEncodings_WinAnsi_UndefinedCodes_AreNotMapped`.

**StandardEncodings_CreateSymbol_GlyphListAndGreekAliases_MapToCodes**: Alpha and alpha map through the Adobe Glyph
List, and Delta, Omega, and mu are reached both from the increment, ohm, and micro signs and from the Greek letters.
This scenario is tested by `StandardEncodings_CreateSymbol_GlyphListAndGreekAliases_MapToCodes`.

**StandardEncodings_CreateZapfDingbats_DingbatsAndSpace_MapToCodes**: `a1` and `a2` map through the Zapf Dingbats list
and `space` through the Adobe Glyph List. This scenario is tested by
`StandardEncodings_CreateZapfDingbats_DingbatsAndSpace_MapToCodes`.

**StandardEncodings_CreateBuiltIn_DuplicateCharacterAndUnencodedAlias_LowestCodeWins** (boundary): a glyph at 0x40 and
0x50 encodes to 0x40, a code of 300 is ignored, and an alias of a missing glyph adds nothing. This scenario is tested
by `StandardEncodings_CreateBuiltIn_DuplicateCharacterAndUnencodedAlias_LowestCodeWins`.

**StandardEncodings_ParseGlyphList_CommentsSequencesAndDuplicates_KeepsSingleCharacters**: a list with a comment, a
blank line, a CR LF line, a sequence, and a duplicate gives two entries, keeping the first. This scenario is tested by
`StandardEncodings_ParseGlyphList_CommentsSequencesAndDuplicates_KeepsSingleCharacters`.

**StandardEncodings_ParseGlyphList_MalformedLine_ThrowsPdfFormatException** (error path): a line without a semicolon,
with a non-hexadecimal value, without a name, or without a value is rejected. This scenario is tested by
`StandardEncodings_ParseGlyphList_MalformedLine_ThrowsPdfFormatException`.

**StandardEncodings_GlyphLists_EmbeddedData_HoldKnownEntries**: the embedded Adobe Glyph List maps `A`, `Euro`, and
`Delta` and has more than 4000 entries, and the Zapf Dingbats list has 201 entries with `a1` at U+2701. This scenario
is tested by `StandardEncodings_GlyphLists_EmbeddedData_HoldKnownEntries`.

**FontDataResources_ReadText_AdobeNotice_ReturnsLicenseParagraph**: the embedded notice holds the paragraph that
requires it to accompany the AFM files. This scenario is tested by
`FontDataResources_ReadText_AdobeNotice_ReturnsLicenseParagraph`.

**FontDataResources_ReadText_EveryAfmFile_IsEmbedded**: each of the 14 AFM files is embedded, starts with
`StartFontMetrics 4.1`, and retains Adobe's copyright. This scenario is tested by
`FontDataResources_ReadText_EveryAfmFile_IsEmbedded`.

**FontDataResources_ReadText_UnknownFile_ThrowsInvalidOperationException** (error path): a file that is not embedded
is reported. This scenario is tested by `FontDataResources_ReadText_UnknownFile_ThrowsInvalidOperationException`.

**FontDataResources_ReadBytes_EveryFile_MatchesProvenanceChecksum**: each of the 17 data files (14 AFM files,
`MustRead.html`, and the two glyph lists) decompresses to bytes whose SHA-256 checksum equals the checksum recorded in
`Fonts/thirdparty/README.md` at import, which proves that the data the library uses is unmodified. This scenario is
tested by `FontDataResources_ReadBytes_EveryFile_MatchesProvenanceChecksum`.

**FontDataResources_Resources_EveryFile_StoredCompressed**: the library holds exactly 17 font data resources, each named
with the `.gz` suffix, starting with the gzip signature `1F 8B`, and smaller than the file it restores. This scenario is
tested by `FontDataResources_Resources_EveryFile_StoredCompressed`.

**StandardEncodings_ParseGlyphListSequences_MultiCharacterEntries_ReadAsText** (error path): a small list keeps its two
sequence entries (the first of a duplicate name; a supplementary character as a surrogate pair) and skips the
single-character entry; the embedded list holds its 81 sequences, among them `dalethatafpatah`; a surrogate value is
rejected. This scenario is tested by `StandardEncodings_ParseGlyphListSequences_MultiCharacterEntries_ReadAsText`.

**StandardEncodings_Standard_KnownCodes_FollowAdobeStandardEncoding**: codes 0x27 `quoteright`, 0x60 `quoteleft`, 0xA4
`fraction`, 0xAE `fi`, 0xE1 `AE`, and 0xFB `germandbls`; 149 codes in all; 0x80 undefined. This scenario is tested by
`StandardEncodings_Standard_KnownCodes_FollowAdobeStandardEncoding`.

**StandardEncodings_MacRoman_SpotCodes_FollowAnnexD** (boundary): 0x27 `quotesingle`, 0x80 `Adieresis`, 0xA5 `bullet`,
0xAD `notequal`, 0xCA `space`, 0xDB `currency`, 0xDE `fi`, and 0xFF `caron`; 0xF0 and 0x7F undefined. This scenario is
tested by `StandardEncodings_MacRoman_SpotCodes_FollowAnnexD`.

**StandardEncodings_MacExpert_SpotCodes_FollowAnnexD** (boundary): 0x21 `exclamsmall`, 0x44 `Ethsmall`, 0x56 `ff`, 0x61
`Asmall`, 0xCF `OEsmall`, and 0xFB `Ringsmall`; 0x40 undefined. This scenario is tested by
`StandardEncodings_MacExpert_SpotCodes_FollowAnnexD`.
