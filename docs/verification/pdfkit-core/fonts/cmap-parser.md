### CMapParser

#### Verification Approach

The `CMapParser` unit (`CMapParser`, `CMap`, and `CodespaceRange`) is verified with unit tests in
`Fonts/CMapParserTests.cs`. Each test parses a small hand-written CMap program, wrapped in the usual PostScript
boilerplate, in the syntax of Adobe Technical Note #5014 and ISO 32000-2 §9.10.3, so the expected codes, CIDs, and
texts can be read from the test. The lexer and the glyph-name lookup are documented dependencies used as they are;
nothing is mocked.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Codes split byte by byte by mixed-length codespace ranges; unmatched bytes take the shortest partially matching
  length; without ranges codes are two bytes.
- CID and notdef mappings, the Identity CMaps, and the stand-in for unknown predefined CMaps map as specified.
- bfchar and bfrange give texts with surrogate pairs, ligatures, single bytes, glyph names, incremented ranges, and
  arrays; empty destinations map nothing.
- usecmap, CMapName, and WMode are read; a parent supplies what the child lacks and the child wins.
- Oversized ranges and mappings beyond the limit are refused and reported; texts longer than 256 UTF-16 code units are
  cut and reported; malformed data never throws.
- A block of millions of operands is read to its end keyword, keeping the valid entries among them, and once the CMap
  is full the rest of the block is dropped, the parse continuing after it.

#### Test Scenarios

**CMapParser_Parse_MixedCodespaceRanges_SplitsCodesByteByByte**: with ranges 00-80 and 8140-9FFC, 41 is a one-byte code
and 8150 a two-byte code, both matched. This scenario is tested by
`CMapParser_Parse_MixedCodespaceRanges_SplitsCodesByteByByte`.

**CMapParser_Parse_UnmatchedBytes_TakeShortestPartialMatchLength** (boundary): 9030 (numerically inside 8140-9FFC but
with a second byte below 40) is an unmatched two-byte code, FF an unmatched one-byte code, and a lone 90 at the end a
one-byte code. This scenario is tested by `CMapParser_Parse_UnmatchedBytes_TakeShortestPartialMatchLength`.

**CMap_ReadCode_NoCodespaceRanges_ReadsTwoBytes** (boundary, error path): a CMap without ranges reads two-byte unmatched
codes, and an empty span is refused. This scenario is tested by `CMap_ReadCode_NoCodespaceRanges_ReadsTwoBytes`.

**CMapParser_Parse_CidMappings_MapCodesToCids**: cidchar 0005 → 100, cidrange 0010-001F → 200-215, notdefchar 0030 →
1, notdefrange 0000-00FF → 2 for other codes, and no CID for 0100. This scenario is tested by
`CMapParser_Parse_CidMappings_MapCodesToCids`.

**CMapParser_Parse_BfChar_MapsTextSurrogatesLigaturesAndNames**: destinations 0041, D83DDE00, 00660069, 42, `/fi`, and
`<>` give A, 😀, fi, B, ﬁ, and nothing. This scenario is tested by
`CMapParser_Parse_BfChar_MapsTextSurrogatesLigaturesAndNames`.

**CMapParser_Parse_BfRange_IncrementsStringsAndMapsArrays**: 0020-0022 from 0041 give A, B, C; 0030-0031 from
D835DC00 give U+1D400 and U+1D401; 0040-0043 with a three-element array give fl, X, 😀, and nothing for the fourth
code. This scenario is tested by `CMapParser_Parse_BfRange_IncrementsStringsAndMapsArrays`.

**CMapParser_Parse_UseCMapNameAndWMode_AreRead**: `/CMapName /Custom-V def`, `/WMode 1 def`, and `/Base-V usecmap` are
read; `/WMode 0` is horizontal. This scenario is tested by `CMapParser_Parse_UseCMapNameAndWMode_AreRead`.

**CMap_AttachParent_ChildWinsParentFillsIn**: a child overriding one CID and one text keeps its own mappings, takes the
parent's for the others, reads codes with the parent's one-byte range, and inherits its vertical writing mode. This
scenario is tested by `CMap_AttachParent_ChildWinsParentFillsIn`.

**CMap_PredefinedCMaps_IdentityAndUnknown**: Identity-H reads 1234 as CID 1234, Identity-V is vertical, and
UniJIS-UCS2-V has a two-byte range, no CIDs, vertical writing, and one warning naming it. This scenario is tested by
`CMap_PredefinedCMaps_IdentityAndUnknown`.

**CMapParser_Parse_OversizedRange_IgnoredWithWarning** (boundary): a range of 65,537 codes is ignored with a warning
naming 65536 and the next range is kept. This scenario is tested by
`CMapParser_Parse_OversizedRange_IgnoredWithWarning`.

**CMapParser_Parse_ReversedBfRange_IgnoredWithWarning** (error path): a reversed `bfrange` with an array destination
and one with a string destination map nothing and are each reported as reversed, while the valid range after them is
kept. This scenario is tested by `CMapParser_Parse_ReversedBfRange_IgnoredWithWarning`.

**CMapParser_Parse_LongUnicodeDestination_CutWithWarning** (boundary): a 300-character bfchar destination, a bfchar
destination whose 256th code unit begins a surrogate pair, and a 300-character array bfrange destination give 256, 255,
and 256 characters, each with a warning; a string bfrange starting from 255 characters and U+FFFF maps its first code
and leaves the second, whose last character would become a surrogate pair (257 code units), unmapped. This scenario is
tested by `CMapParser_Parse_LongUnicodeDestination_CutWithWarning`.

**CMapParser_Parse_TooManyMappings_StopsAtLimit** (boundary): of 17 ranges of 65,536 codes, 16 are kept (1,048,576
mappings) and the 17th is refused with a warning. This scenario is tested by
`CMapParser_Parse_TooManyMappings_StopsAtLimit`.

**CMapParser_Parse_OperandFloodInBlock_ValidEntriesKept** (boundary, hostile input): a bfchar block whose two mappings
surround 2,000,000 integer operands keeps both mappings (and only them), reports the malformed entries, and the
`/CMapName` definition after the block is still read. This scenario is tested by
`CMapParser_Parse_OperandFloodInBlock_ValidEntriesKept`.

**CMapParser_Parse_FullCMap_RestOfBlockSkipped** (boundary, hostile input): a cidrange block of 1,016 ranges of 65,536
codes followed by 1,000,000 operands keeps 1,048,576 mappings, reports the limit once, ends at its own end keyword, and
the `/CMapName` definition after it is still read. This scenario is tested by
`CMapParser_Parse_FullCMap_RestOfBlockSkipped`.

**CMapParser_Parse_MalformedEntries_SkippedWithWarnings** (error path): a five-byte code, an integer destination, a
stray parenthesis, a reversed range, an odd-length destination, and a block ended by another block's keyword are
skipped or repaired with warnings, and the valid mappings around them are kept. This scenario is tested by
`CMapParser_Parse_MalformedEntries_SkippedWithWarnings`.

**CMapParser_Parse_UnterminatedStringAndGarbage_NeverThrows** (error path): an unterminated literal string ends the
CMap after the mapping before it, and binary garbage gives an empty CMap. This scenario is tested by
`CMapParser_Parse_UnterminatedStringAndGarbage_NeverThrows`.

**CodespaceRange_Contains_ChecksEachByte** (boundary): 8140-9FFC holds 9050 but not 9030, A050, or a single byte, and
its first-byte test accepts 81 and refuses 80. This scenario is tested by `CodespaceRange_Contains_ChecksEachByte`.
