## WordGrouper

### Verification Approach

`WordGrouper` is verified with unit tests in `WordGrouperTests.cs`. Spacing that a content stream states (explicit
spaces, TJ adjustments, character spacing, overprinting, rotated text, fonts) is tested on letters extracted from
synthetic pages built with the PdfKitCore content builder, saved, reopened, extracted with the PdfKitCore text
extractor, and projected by the LayoutGeometry unit, all documented dependencies. Cases a content stream cannot state
directly (ligature text, combining marks, replacement spans, unmapped glyphs, hostile values) use glyphs built from
frame values with the test factory. Nothing is mocked.

### Test Environment

N/A - standard test environment; the synthetic pages are built in memory.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A cancelled token, given before or while glyphs are grouped, ends the grouping with `OperationCanceledException`.
- Words split at explicit spaces and at gaps above the row threshold, and not inside kerned, tracked, or tightly set
  words.
- Directions, ligatures, combining marks, duplicates, replacement spans, and unmapped letters give the specified text.
- Every glyph lands in exactly one word, also on hostile input, and shuffled input gives the same words.
- Invalid options are rejected naming the option.
- With the split request, a hidden letter never joins a visible word and word hidden state is reported.
- A word of Courier letters reports `IsMonospace` and a monospace ratio of 1, a word of Helvetica letters does not, and
  no word has a baseline shift before it is placed in a line.

### Test Scenarios

**WordGrouper_Group_ExplicitSpaces_SplitsAndKeepsSpaceLetters**: "Hello world" gives "Hello" and "world"; the first word
holds six letters ending with the space, its width is the measured width of "Hello", it ends before the second word,
and the content indexes are 0 and 6. This scenario is tested by
`WordGrouper_Group_ExplicitSpaces_SplitsAndKeepsSpaceLetters`.

**WordGrouper_Group_TjKernedWordsWithoutSpaces_SplitsAtGaps**: one TJ operation with a 0.3 em gap, a 0.04 em
tightening, and a 0.1 em gap gives "Hello" and "world". This scenario is tested by
`WordGrouper_Group_TjKernedWordsWithoutSpaces_SplitsAtGaps`.

**WordGrouper_Group_LooseTracking_KeepsWordsWhole**: text with 0.3 em character spacing gives its four words with the
defaults and more than four pieces with the row-derived threshold disabled. This scenario is tested by
`WordGrouper_Group_LooseTracking_KeepsWordsWhole`.

**WordGrouper_Group_TightSpacing_NoFalseSplits**: Times text with −0.08 em character spacing gives its three words.
This scenario is tested by `WordGrouper_Group_TightSpacing_NoFalseSplits`.

**WordGrouper_Group_TightlySetRow_SplitsAtSmallWordGaps**: five two-letter words with 0.02 em letter gaps and 0.15 em
word gaps (below the default threshold) give five words. This scenario is tested by
`WordGrouper_Group_TightlySetRow_SplitsAtSmallWordGaps`.

**WordGrouper_Group_GapWiderThanSpacedGap_SplitsWord**: a row with 0.28 em gaps across two spaces, a 0.6 em gap, and a
0.33 em gap without a space gives "ab", "cd", "ef", "gh", and "i": the 0.33 em gap splits because it is wider than the
gaps the row fills with spaces, although the gap clusters alone would keep it. This scenario is tested by
`WordGrouper_Group_GapWiderThanSpacedGap_SplitsWord`.

**WordGrouper_Group_RotatedText_SeparateWordsPerDirection**: upright, upward, and downward text gives "Across" (0),
"Up" and "text" (270), and "Down" (90). This scenario is tested by
`WordGrouper_Group_RotatedText_SeparateWordsPerDirection`.

**WordGrouper_Group_OverlappingDirections_NeverShareWord**: an upright and a quarter-turned glyph with adjacent frame
coordinates give two words. This scenario is tested by `WordGrouper_Group_OverlappingDirections_NeverShareWord`.

**WordGrouper_Group_LigatureGlyph_ContributesAllCharacters**: an "fi" glyph followed by "n" and "d" gives "find". This
scenario is tested by `WordGrouper_Group_LigatureGlyph_ContributesAllCharacters`.

**WordGrouper_Group_CombiningMark_AfterBase**: an acute accent drawn before the "e" it sits over gives "e" + U+0301 +
"t" with the glyphs in that order and content index 0; a mark over nothing is a word of its own. This scenario is
tested by `WordGrouper_Group_CombiningMark_AfterBase`.

**WordGrouper_Group_LoneMarksBeforeWord_LaterMarkFindsBase**: two marks over nothing drawn ahead of "abcde", then an
acute accent starting just before the "d", give "abcd" + U+0301 + "e" with the accent after the "d", and each lone mark
as a word of its own, keeping all eight glyphs. This scenario is tested by
`WordGrouper_Group_LoneMarksBeforeWord_LaterMarkFindsBase`.

**WordGrouper_Group_FakeBoldDuplicates_Suppressed**: "Bold" drawn twice 0.3 points apart gives one word "Bold" with
eight letters, and every letter written twice with duplicate removal off. This scenario is tested by
`WordGrouper_Group_FakeBoldDuplicates_Suppressed`.

**WordGrouper_Group_ActualTextSpan_WrittenOnce**: two glyphs of a span replaced by "Z", drawn right to left, then "c"
give "Zc", and "ABc" with replacement off. This scenario is tested by `WordGrouper_Group_ActualTextSpan_WrittenOnce`.

**WordGrouper_Group_UnmappedGlyph_UnmappedCharacter**: "a", an unmapped glyph, an empty glyph, and "b" give
"a" + U+FFFD + "b", and "a?b" with "?" as the unmapped text. This scenario is tested by
`WordGrouper_Group_UnmappedGlyph_UnmappedCharacter`.

**WordGrouper_Group_WordProperties_BoundsFontAndContentIndex**: a 12-point Helvetica-Bold word and a 9-point
Times-Italic word report their fonts, sizes, styles, content indexes 0 and 4, display bounds around display baseline 92
with the measured width, and direction 0. This scenario is tested by
`WordGrouper_Group_WordProperties_BoundsFontAndContentIndex`.

**WordGrouper_Group_CourierWord_IsMonospace**: a Courier word, a Helvetica word, and a Courier-Bold word report
`IsMonospace` true, false, and true with ratios 1, 0, and 1, and every word has the baseline shift `None`. This scenario
is tested by `WordGrouper_Group_CourierWord_IsMonospace`.

**WordGrouper_Group_LeadingSpacesAndBlankRow_KeptInWords**: a row starting with a space gives "ab" holding the space
first; a row of two spaces gives one blank word of two glyphs. This scenario is tested by
`WordGrouper_Group_LeadingSpacesAndBlankRow_KeptInWords`.

**WordGrouper_Group_ShuffledInput_SameWords**: three rows of words and the same glyphs in a shuffled order give the
same seven words with the same glyphs. This scenario is tested by `WordGrouper_Group_ShuffledInput_SameWords`.

**WordGrouper_Group_HostileSizes_EveryGlyphOnce**: 5,000 glyphs at one point plus glyphs with huge, zero, and
non-finite values complete with every content index exactly once. This scenario is tested by
`WordGrouper_Group_HostileSizes_EveryGlyphOnce`.

**WordGrouper_Group_InvalidOptions_Throws**: eight options each out of range throw naming the option; a null unmapped
text, null arguments, and a null glyph throw; no glyph gives no word. This scenario is tested by
`WordGrouper_Group_InvalidOptions_Throws`.

**WordGrouper_Group_CancelledToken_ThrowsOperationCanceled**: the glyphs of a line are grouped with a cancelled token
(throws), and with a list that cancels a source at its fifth read (throws); a token that is not cancelled gives the
words "Some", "words", "to", and "group". This scenario is tested by
`WordGrouper_Group_CancelledToken_ThrowsOperationCanceled`.

**WordGrouper_Group_SplitHidden_HiddenRunSplitsFromVisibleNeighbor**: "ab" visible, "cd" hidden (touching), a space,
and "ef" visible give "ab", "cd", "ef" with the split (the hidden word has the union of its letters' reasons and the
others none) and "abcd", "ef" without it, where the first word still reports a hidden letter. This scenario is tested
by `WordGrouper_Group_SplitHidden_HiddenRunSplitsFromVisibleNeighbor`.

**WordGrouper_Group_SplitHidden_HiddenDuplicateAndMark_NotAttachedToVisible**: a hidden duplicate of a visible "a" and
a hidden accent over a visible "e" stay hidden words of their own with the split (four glyphs, two hidden words), and
join the visible letters without it ("a" and "é"). This scenario is tested by
`WordGrouper_Group_SplitHidden_HiddenDuplicateAndMark_NotAttachedToVisible`.

**WordGrouper_Group_SplitHidden_SpacesDoNotDecideWordState**: a hidden space between two visible words leaves both
words visible. This scenario is tested by `WordGrouper_Group_SplitHidden_SpacesDoNotDecideWordState`.

**WordGrouper_Group_UndeterminedState_NoSplitAndWordFlag**: letters of undetermined visibility next to plain letters
are grouped into one word with the split at hidden state as without it, the word reports `IsVisibilityUndetermined`
and not `IsHidden`, and a definitely hidden neighbor still splits. This scenario is tested by
`WordGrouper_Group_UndeterminedState_NoSplitAndWordFlag`.
