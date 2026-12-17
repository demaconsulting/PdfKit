## BlockSegmenter

### Verification Approach

`BlockSegmenter` is verified with unit tests in `BlockSegmenterTests.cs` (and, for the ligature and normalization
options of the block text, `BlockTextNormalizationTests.cs`, whose pages use a font with a ToUnicode map that gives some
codes the text of ligatures and of a letter with a combining accent; for the line-end rules, `HyphenatedBreakTests.cs`;
for the word evidence, `WordEvidenceTests.cs`; and for hidden letters and unmapped glyphs, `BlockTextOptionsTests.cs`).
Blocks are tested on lines grouped by the
LineGrouper and WordGrouper units from letters of synthetic pages built with the PdfKitCore content builder, saved,
reopened, extracted with the PdfKitCore text extractor, and projected by the LayoutGeometry unit, all documented
dependencies. Soft hyphens, dashes and hyphens at line ends, hidden letters, unmapped glyphs, hostile input, the
content-order key, and item numbering also use glyphs stated with the test factory. The blocks of the line-end tests
belong to no analysis result, so only the compound prefixes decide; the document evidence and the layout-level
clean-up need a result and are verified by system tests (`PdfKitLayoutTests.TextJoining.cs`) that are listed with the
requirements. Nothing is mocked.

### Test Environment

N/A - standard test environment; the synthetic pages are built in memory.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A cancelled token, given before or while lines are segmented or columns detected, ends the call with
  `OperationCanceledException`.
- Paragraph lines (also tightly leaded) form one block; paragraph gaps, indented starts, headings of another size,
  column boundaries, full-width lines above and below columns, and other directions separate blocks.
- Block properties, columns (with spanning blocks in none), the column limit, block text with line breaks, joined
  text, soft-hyphen removal, joining across hyphens and dashes between letters and digits, de-hyphenation that keeps
  the hyphen of a compound (by the document's own spelling, then by the compound prefixes), visible-only text, and the
  replacement of unmapped glyphs behave as specified; ligature expansion and normalization apply to the
  joined text on request, or as the layout options say.
- Content keys order images before the text drawn after them, and numbering sets reading and content indexes.
- Every line lands in exactly one block, also on hostile input; shuffled input gives the same blocks; invalid options
  are rejected naming the option.

### Test Scenarios

**BlockSegmenter_Segment_ParagraphLines_OneBlock**: a paragraph wrapped to 300 points gives one block of kind `Block`
holding every line in order, its text the lines joined with line feeds. This scenario is tested by
`BlockSegmenter_Segment_ParagraphLines_OneBlock`.

**BlockSegmenter_Segment_ParagraphGap_SeparateBlocks**: two paragraphs with 6 points of extra space between them give
two blocks, top first. This scenario is tested by `BlockSegmenter_Segment_ParagraphGap_SeparateBlocks`.

**BlockSegmenter_Segment_ShortParagraphsWithGap_SeparateBlocks**: a three-line paragraph and two one-line paragraphs,
each 8 points further down than the ordinary leading, give three blocks. This scenario is tested by
`BlockSegmenter_Segment_ShortParagraphsWithGap_SeparateBlocks`.

**BlockSegmenter_Segment_IndentedParagraphStart_SeparateBlocks**: two paragraphs set solid, the second's first line
indented 2 em after a short last line, give two blocks split before the indented line. This scenario is tested by
`BlockSegmenter_Segment_IndentedParagraphStart_SeparateBlocks`.

**BlockSegmenter_Segment_HeadingLargerFont_SeparateBlock**: a 16-point bold heading directly above a 10-point paragraph
gives a heading block with a 16-point bold font and a paragraph block with a 10-point regular font. This scenario is
tested by `BlockSegmenter_Segment_HeadingLargerFont_SeparateBlock`.

**BlockSegmenter_Segment_TightLeading_OneBlock**: 10-point lines with 9 points of leading give one block. This scenario
is tested by `BlockSegmenter_Segment_TightLeading_OneBlock`.

**BlockSegmenter_Segment_TwoColumns_BlockPerColumn**: two columns of wrapped text on the same baselines give one block
per column, each within its column. This scenario is tested by `BlockSegmenter_Segment_TwoColumns_BlockPerColumn`.

**BlockSegmenter_Segment_FullWidthAboveColumns_SeparateBlocks**: a full-width line one leading above two columns, in the
same font, gives three blocks. This scenario is tested by `BlockSegmenter_Segment_FullWidthAboveColumns_SeparateBlocks`.

**BlockSegmenter_Segment_FullWidthBelowColumns_SeparateBlocks**: a full-width line one leading below a four-line column
whose neighbor column has three lines gives its own block, the four-line column staying whole. This scenario is tested
by `BlockSegmenter_Segment_FullWidthBelowColumns_SeparateBlocks`.

**BlockSegmenter_Segment_BlockProperties_FontSpacingAndLetters**: a three-line 11-point Times-Roman paragraph with 14
points of leading reports a line spacing of 14, direction 0, Times-Roman at 11 points, the letters of its lines, its
left edge, no reading index, no structure properties, and no column; a one-line block has no line spacing. This
scenario is tested by `BlockSegmenter_Segment_BlockProperties_FontSpacingAndLetters`.

**BlockSegmenter_Segment_RotatedText_SeparateBlocksPerDirection**: an upright paragraph and two lines running up the
page give one upright block and one two-line block with direction 270. This scenario is tested by
`BlockSegmenter_Segment_RotatedText_SeparateBlocksPerDirection`.

**BlockSegmenter_Segment_ShuffledInput_SameBlocks**: the lines of a titled two-column page and the same lines shuffled
give the same blocks in the same order. This scenario is tested by `BlockSegmenter_Segment_ShuffledInput_SameBlocks`.

**BlockSegmenter_Segment_TableGrid_DeterministicAndComplete**: a ten-row, four-column grid of cells puts every line in
exactly one block, never joins cells of different columns, and gives the same blocks twice. This scenario is tested by
`BlockSegmenter_Segment_TableGrid_DeterministicAndComplete`.

**BlockSegmenter_Segment_HostileLines_CompleteAndBounded**: 2000 glyphs at one point, a 90 000-point glyph, a tiny
glyph, and a glyph at NaN and infinite coordinates complete with every line and glyph in exactly one block. This
scenario is tested by `BlockSegmenter_Segment_HostileLines_CompleteAndBounded`.

**BlockSegmenter_Segment_InvalidOptions_Throws**: each option out of range throws naming the option; null arguments and
entries throw; no lines give no blocks and no columns. This scenario is tested by
`BlockSegmenter_Segment_InvalidOptions_Throws`.

**BlockSegmenter_DetectColumns_TwoColumnsWithTitle_TwoColumns**: a title over two columns of two paragraphs gives two
columns left to right, the title in none and each paragraph in its column. This scenario is tested by
`BlockSegmenter_DetectColumns_TwoColumnsWithTitle_TwoColumns`.

**BlockSegmenter_DetectColumns_ThreeColumns_ThreeColumns**: three columns of text give three columns, each block in its
own. This scenario is tested by `BlockSegmenter_DetectColumns_ThreeColumns_ThreeColumns`.

**BlockSegmenter_DetectColumns_SingleColumn_OneColumn**: a heading and two paragraphs give one column holding every
block. This scenario is tested by `BlockSegmenter_DetectColumns_SingleColumn_OneColumn`.

**BlockSegmenter_DetectColumns_TooManyBlocks_NoColumns**: a column block limit of 2 on a five-block page gives no
columns and no block a column. This scenario is tested by `BlockSegmenter_DetectColumns_TooManyBlocks_NoColumns`.

**PdfLayoutBlock_GetText_LineBreaksOrJoined_AsRequested**: a three-line block gives its lines joined with line feeds by
default and with single spaces when line breaks are off. This scenario is tested by
`PdfLayoutBlock_GetText_LineBreaksOrJoined_AsRequested`.

**PdfLayoutBlock_GetText_HyphenatedLines_JoinedAndDehyphenated**: lines ending in "under-", "well-", and a free-standing
dash give "under-standing" and "well-Known" without de-hyphenation, "understanding" but still "well-Known" with it, a
space after the free-standing dash, and the lines as drawn while line breaks are kept. This scenario is tested by
`PdfLayoutBlock_GetText_HyphenatedLines_JoinedAndDehyphenated`.

**PdfLayoutBlock_GetText_SoftHyphen_RemovedWhenJoined**: a line ending in a soft hyphen followed by "ation done" joins
to "hyphenation done" and keeps the soft hyphen with line breaks. This scenario is tested by
`PdfLayoutBlock_GetText_SoftHyphen_RemovedWhenJoined`.

**PdfLayoutBlock_GetText_SoftHyphenBeforeDigit_RemovedWithoutSpace**: a line ending in a soft hyphen followed by a line
starting with digits joins without the soft hyphen and without a space. This scenario is tested by
`PdfLayoutBlock_GetText_SoftHyphenBeforeDigit_RemovedWithoutSpace`.

**PdfLayoutBlock_GetText_DashAtLineEnd_JoinedBetweenAlphanumericsOnly**: the lines "pages 10-" and "20", "ISO-" and
"9001", "REQ-" and "042", "2026-" and "12-17", and "10" with an en dash and "20" join without a space, with and without
de-hyphenation, as do U+2010, U+2011, and U+2012 between digits, "COVID-" and "19", and "Smith" with an en dash and
"Jones"; a dash after a space, a hyphen before a punctuation mark, the minus sign, the em dash, and a full stop keep one
space. This scenario is tested by `PdfLayoutBlock_GetText_DashAtLineEnd_JoinedBetweenAlphanumericsOnly`.

**PdfLayoutBlock_GetText_DehyphenateCompoundOrBreak_KeepsCompoundHyphen**: with de-hyphenation "under-" and "standing"
give "understanding", "co-" and "operate" give "cooperate", and "well-" and "known", "self-" and "contained", "Self-"
and "contained", "state-" and "of-the-art", and "state-of-the-" and "art" keep their hyphens; without it every hyphen
stays. This scenario is tested by `PdfLayoutBlock_GetText_DehyphenateCompoundOrBreak_KeepsCompoundHyphen`.

**PdfLayoutBlock_GetText_DehyphenateHyphenKinds_OnlyLowercaseHyphenRemoved**: U+2010 and U+2011 break a word like the
hyphen-minus; a hyphen before an uppercase letter and an en dash are kept. This scenario is tested by
`PdfLayoutBlock_GetText_DehyphenateHyphenKinds_OnlyLowercaseHyphenRemoved`.

**PdfBlockTextOptions_CompoundPrefixes_ConfigurableAndCaseInsensitive**: an empty prefix list gives "wellknown", a list
with "CO" keeps "co-operate" and no longer "well-known", and the default keeps "well-known". This scenario is tested by
`PdfBlockTextOptions_CompoundPrefixes_ConfigurableAndCaseInsensitive`.

**PdfBlockTextOptions_CompoundPrefixes_DefaultCopiedAndValidated**: the default list is the documented one, a list that
is changed after it is set does not change the options, and a null list or word throws `ArgumentNullException`. This
scenario is tested by `PdfBlockTextOptions_CompoundPrefixes_DefaultCopiedAndValidated`.

**WordEvidence_Build_CountsUnbrokenWordsByForm**: a block with unbroken and hyphenated words (case and punctuation
ignored), a word broken at a hyphen, a suspended hyphen, a range, a code, and a path counts only the unbroken words, by
form, and none of the fragments or non-words. This scenario is tested by `WordEvidence_Build_CountsUnbrokenWordsByForm`.

**WordEvidence_Normalize_LowercaseUnifiedHyphensNoSoftHyphen**: the counted form is lowercase, with U+2010 and U+2011 as
the hyphen-minus and no soft hyphen. This scenario is tested by
`WordEvidence_Normalize_LowercaseUnifiedHyphensNoSoftHyphen`.

**PdfLayoutBlock_GetText_ExcludeHiddenText_DropsHiddenLettersAndLines**: a block of a visible line, a hidden line, and a
line whose word ends in hidden letters keeps all its text by default, and with `ExcludeHiddenText` gives the visible
line and "sun end" (the hidden line leaves no empty line), joined or not; the word of hidden letters gives nothing and
the mixed word its visible letters, while `Text` stays complete. This scenario is tested by
`PdfLayoutBlock_GetText_ExcludeHiddenText_DropsHiddenLettersAndLines`.

**PdfLayoutBlock_GetText_UnmappedCharacter_KeptDroppedOrReplaced**: a word with a glyph without text reads with U+FFFD
by default, without the glyph with an empty replacement, and with a caller's string, for the block and the word; a
layout that dropped the glyph when it built the words still lets a read write it. This scenario is tested by
`PdfLayoutBlock_GetText_UnmappedCharacter_KeptDroppedOrReplaced`.

**PdfBlockTextOptions_Default_CleanUpValuesFollowTheLayout**: the default options have no hidden-text exclusion and null
ligature, normalization, and unmapped-character values. This scenario is tested by
`PdfBlockTextOptions_Default_CleanUpValuesFollowTheLayout`.

**PdfKitLayout_BlockText_DehyphenateWithDocumentEvidence_FollowsTheDocumentSpelling**,
**PdfKitLayout_BlockText_DehyphenateWithoutOtherOccurrence_UsesCompoundPrefixes**,
**PdfKitLayout_BlockText_BrokenRangesAndCodes_JoinedWithoutSpace**,
**PdfKitLayout_BlockText_ExcludeHiddenText_LeavesOutWhiteOnWhiteText**, and
**PdfKitLayout_BlockText_LigatureAndUnmappedGlyph_FollowLayoutOptionsAndBlockOptions** are system tests of the
requirements above, described in the PdfKitLayout system verification.

**PdfLayoutBlock_GetText_LigatureOptions_ExpandedOnRequestOnly**: a block of the lines "o", the ligature ff, "ice" and
the ligature fi, "xed" has by default (and in `Text`) the ligatures; `ExpandLigatures` and form KC give "office" and
"fixed" on two lines, form C keeps the ligatures; joined into one paragraph the expansion gives "office fixed"; the page
and the document texts follow the options. This scenario is tested by
`PdfLayoutBlock_GetText_LigatureOptions_ExpandedOnRequestOnly`.

**PdfLayoutBlock_GetText_NormalizationForm_ComposesAndRefusesUndefined**: a block with a letter e and a combining accent
keeps the two code points by default, gives the composed letter with form C and form KC, and an undefined form throws
`ArgumentOutOfRangeException`. This scenario is tested by
`PdfLayoutBlock_GetText_NormalizationForm_ComposesAndRefusesUndefined`.

**LayoutContentKey_CompareTo_ImageBeforeTextAtSameSlot**: two image keys before letter 5 sort by rank before the text
starting at letter 5, which sorts before the text at letter 6, with consistent comparison operators. This scenario is
tested by `LayoutContentKey_CompareTo_ImageBeforeTextAtSameSlot`.

**PdfLayoutItem_Number_ReadingAndContentIndexes**: three blocks numbered top to bottom whose content order is reversed
get reading indexes 0, 1, 2 and content indexes 2, 1, 0; a null list throws. This scenario is tested by
`PdfLayoutItem_Number_ReadingAndContentIndexes`.

**BlockSegmenter_Segment_CancelledToken_ThrowsOperationCanceled**: 300 lines (more than the 256-line polling interval)
are segmented and their blocks searched for columns with a cancelled token (both throw), and with lists that cancel a
source while the lines (at the tenth read) and the blocks (at the first) are read (both throw); tokens that are not
cancelled give the blocks and the columns. This scenario is tested by
`BlockSegmenter_Segment_CancelledToken_ThrowsOperationCanceled`.
