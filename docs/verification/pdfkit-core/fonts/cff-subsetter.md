### CffSubsetter

#### Verification Approach

The `CffSubsetter` unit (`CffSubsetter`, `CffCharStringScanner`, and `CffWriter`) is verified with unit tests in
`Fonts/CffSubsetterTests.cs`. The inputs are a nine-glyph name-keyed CFF program built byte by byte with the
`CffTestBuilder` test support class (four global and five local subroutines, hint masks, every number encoding,
computed subroutine numbers, and an accented glyph), the minimal program of `SyntheticFontBuilder`, and the Source
Sans 3 fixture font (SIL Open Font License; see `Fixtures/Fonts/SourceSans3.LICENSE`), whose 2,478 charstrings are all
scanned. Every program the unit writes is parsed with the independent `CffTestReader` test support class, which shares
no code with the library, and read back with `CffFontReader`, a documented dependency. No mocking is used.

Outside the automated tests, the subset of Source Sans 3 (and the subset of all its glyphs) was loaded with fontTools
(`fontTools.cffLib`), and the outlines and widths of every kept glyph were compared with those of the whole font
through a recording pen; this manual check adds no dependency to the repository.

#### Test Environment

N/A - standard test environment; all inputs are created in memory or loaded from the test fixtures.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A subset holds the unchanged charstrings of the used glyphs, glyph 0, and the components of accented glyphs at their
  original IDs, a lone `endchar` for every other glyph, and a glyph count of the highest kept ID plus one; the same
  glyph set and font name give the same bytes.
- A subset is a CID-keyed program with the Adobe-Identity-0 ROS, an identity charset, one Font DICT with the Private
  DICT, an FDSelect selecting it, the kept identification strings and font box, and valid offsets; the library's reader
  reads it as CID-keyed with CID *i* at glyph *i*.
- Only the subroutines the kept charstrings reach, through hint masks, every number encoding, and computed numbers, are
  kept; the others are a lone `return`; trailing unused ones are removed within the bias class.
- A subset of one line of Source Sans 3 is under 10 percent of the size of the whole CFF table.
- Malformed programs and charstrings that cannot be followed safely are `PdfFormatException`; invalid arguments are
  argument errors.

#### Test Scenarios

**CffSubsetter_Subset_UsedGlyphs_KeepsOnlyThoseCharStrings**: a subset of glyph 5 keeps glyphs 0 and 5 with their bytes,
makes glyphs 1 to 4 a lone `endchar`, and ends at glyph 5. This scenario is tested by
`CffSubsetter_Subset_UsedGlyphs_KeepsOnlyThoseCharStrings`.

**CffSubsetter_Subset_EmptyGlyphSet_KeepsNotdefOnly** (boundary): no glyphs give one glyph, a one-entry charset, and a
program the reader accepts. This scenario is tested by `CffSubsetter_Subset_EmptyGlyphSet_KeepsNotdefOnly`.

**CffSubsetter_Subset_SameGlyphs_IdenticalOutput**: the same glyph set in another order and with a duplicate gives
identical bytes. This scenario is tested by `CffSubsetter_Subset_SameGlyphs_IdenticalOutput`.

**CffSubsetter_Subset_InvalidArguments_Throw** (error path): null arguments and glyph IDs 9 and −1 of a nine-glyph font
are rejected. This scenario is tested by `CffSubsetter_Subset_InvalidArguments_Throw`.

**CffSubsetter_Subset_Output_CidKeyedStructure**: the name, the ROS 391 392 0, the strings `Adobe`, `Identity`, and the
notice, the renumbered notice SID, the font box, `CIDCount`, the absence of Encoding and Top DICT Private entries, the
identity charset, the FDSelect, the Private DICT widths, the local subroutines, and the reader's CID-keyed view. This
scenario is tested by `CffSubsetter_Subset_Output_CidKeyedStructure`.

**CffSubsetter_Subset_Output_RosIsFirstTopDictOperator**: the raw Top DICT of a subset starts with the `ROS` operator
(the first entry of the split DICT) whose operands are the compact bytes 248 27, 248 28, and 139, followed by the
operator 12 30, `ROS` appears once, and the ROS and `CIDCount` values read back. This scenario is tested by
`CffSubsetter_Subset_Output_RosIsFirstTopDictOperator`.

**CffFontReader_Read_RosNotFirst_StillCidKeyed**: a subset whose Top DICT is rewritten with `ROS` at the end is still
read as CID-keyed with CIDs equal to glyph IDs, so the reader tolerates both orders. This scenario is tested by
`CffFontReader_Read_RosNotFirst_StillCidKeyed`.

**CffWriter_AppendCompactInteger_Ranges_UseShortestForm** (boundary): −107, 107, 108, 1131, −108, −1131, and zero give
one- and two-byte forms and 1132 and −1132 the five-byte form. This scenario is tested by
`CffWriter_AppendCompactInteger_Ranges_UseShortestForm`.

**CffSubsetter_Subset_NoPrivateDict_WritesEmptyPrivateDict** (boundary): a program without Private DICT, subroutines,
or strings gives an empty Private DICT, no subroutines, and only the two ROS strings. This scenario is tested by
`CffSubsetter_Subset_NoPrivateDict_WritesEmptyPrivateDict`.

**CffSubsetter_Subset_Subroutines_KeepsReachableOnly**: glyphs 1, 2, and 3 keep local subroutines 0 (which calls global
0), 2, and 3, make local 1 a `return`, and drop the trailing ones; glyph 5 keeps global 1 behind a `return` in place of
global 0. This scenario is tested by `CffSubsetter_Subset_Subroutines_KeepsReachableOnly`.

**CffSubsetter_Subset_HintMaskAndComputedNumbers_FollowsSubroutines**: a hint mask byte equal to the `callsubr`
operator is skipped, glyph 7 (28, 255, and 247 to 254 number forms) reaches nothing, and glyph 8 reaches local
subroutines 2 and 3 through `add` and `sub`. This scenario is tested by
`CffSubsetter_Subset_HintMaskAndComputedNumbers_FollowsSubroutines`.

**CffSubsetter_Subset_StackOperators_FollowsSubroutines**: `neg`, `dup`, `drop`, `exch`, `mul`, `and`, and a flex
operator are followed so that the computed number selects local subroutine 1. This scenario is tested by
`CffSubsetter_Subset_StackOperators_FollowsSubroutines`.

**CffSubsetter_Subset_AccentedGlyph_KeepsComponents**: a subset of the four-argument `endchar` glyph keeps A and acute,
their subroutines, and leaves B a lone `endchar`. This scenario is tested by
`CffSubsetter_Subset_AccentedGlyph_KeepsComponents`.

**CffSubsetter_Subset_LargeSubroutineCount_KeepsBiasClass** (boundary): of 1,300 local subroutines (bias 1131), a call
to number 5 keeps 1,240 and a call to number 1250 keeps 1,251. This scenario is tested by
`CffSubsetter_Subset_LargeSubroutineCount_KeepsBiasClass`.

**CffSubsetter_Subset_MalformedInput_ThrowsPdfFormatException** (error path): a program with a truncated end, cut inside
an INDEX, with major version 2, CID-keyed, or without glyphs is rejected. This scenario is tested by
`CffSubsetter_Subset_MalformedInput_ThrowsPdfFormatException`.

**CffSubsetter_Subset_MalformedPrivateDict_ThrowsPdfFormatException** (error path): a Private operator without its size,
a Subrs operator with two operands, and a Subrs offset inside the Private DICT are rejected, while the valid program is
subset. This scenario is tested by `CffSubsetter_Subset_MalformedPrivateDict_ThrowsPdfFormatException`.

**CffSubsetter_Subset_DamagedCharStrings_ThrowPdfFormatException** (error path): a reserved operator, a computed,
out-of-range, or missing subroutine number, a recursive subroutine, a truncated hint mask, number, or escaped operator,
an unsupported escaped operator, a 100-deep stack, unknown accent components, arithmetic on an empty stack, and
charstrings that run out of data, return, or call a subroutine that returns, all without `endchar`, are each
rejected. This scenario is tested by `CffSubsetter_Subset_DamagedCharStrings_ThrowPdfFormatException`.

**CffSubsetter_Subset_EndCharOperandCount_OnlyValidCountsAccepted** (boundary, error path): glyphs ending with `endchar`
after two and after three operands are rejected, while glyphs with none and with one (the width) are subset with their
charstrings kept. This scenario is tested by `CffSubsetter_Subset_EndCharOperandCount_OnlyValidCountsAccepted`.

**CffSubsetter_Subset_EndCharInSubroutine_IsAcceptedAndTruncationRejected**: glyphs that end with `endchar` inside a
local subroutine, or inside a nested subroutine reached through a global one, are kept with their subroutines, while a
charstring that runs out of data without `endchar` is rejected. This scenario is tested by
`CffSubsetter_Subset_EndCharInSubroutine_IsAcceptedAndTruncationRejected`.

**CffSubsetter_Subset_ExponentialCalls_ThrowsPdfFormatException** (boundary): 30 glyphs each calling a ten-level tree of
subroutines that call the next level three times exceed the step budget, while one glyph does not. This scenario is
tested by `CffSubsetter_Subset_ExponentialCalls_ThrowsPdfFormatException`.

**CffSubsetter_Subset_SourceSans3_KeepsUsedGlyphsAndShrinks**: a subset of a line of text keeps the used charstrings,
the Private DICT values, the font box, and the identification strings of Source Sans 3, keeps subroutines unchanged or
as a `return`, is under a tenth of the CFF table, and is read back by the reader as CID-keyed. This scenario is tested
by `CffSubsetter_Subset_SourceSans3_KeepsUsedGlyphsAndShrinks`.

**CffSubsetter_Subset_SourceSans3AllGlyphs_ScansEveryCharString**: subsetting all 2,478 glyphs scans every charstring
without error and keeps every charstring unchanged. This scenario is tested by
`CffSubsetter_Subset_SourceSans3AllGlyphs_ScansEveryCharString`.

**CffWriter_WriteIndex_Sizes_UseSmallestOffsetSize** (boundary): an empty INDEX, and INDEXes whose end offset needs one,
two, and three bytes, are written with the smallest offset size; 65,536 entries and null are rejected. This scenario is
tested by `CffWriter_WriteIndex_Sizes_UseSmallestOffsetSize`.

**CffWriter_SplitDict_OperandForms_SplitsEntriesAndRejectsMalformed**: operands in every encoding and an escaped
operator are split into entries with their ranges; a reserved byte, truncated operands, a truncated escape, and
trailing operands are rejected. This scenario is tested by
`CffWriter_SplitDict_OperandForms_SplitsEntriesAndRejectsMalformed`.
