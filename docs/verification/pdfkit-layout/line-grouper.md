## LineGrouper

### Verification Approach

`LineGrouper` is verified with unit tests in `LineGrouperTests.cs`. Lines are tested on words grouped by the
WordGrouper unit from letters of synthetic pages built with the PdfKitCore content builder, saved, reopened, extracted
with the PdfKitCore text extractor, and projected by the LayoutGeometry unit, all documented dependencies. Text joining,
determinism, and option checks also use words built from glyphs stated with the test factory. Nothing is mocked.

### Test Environment

N/A - standard test environment; the synthetic pages are built in memory.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A cancelled token, given before or while words are grouped, ends the grouping with `OperationCanceledException`.
- Paragraph lines, tightly leaded lines, lines beside a drop capital, column lines on one baseline, and rotated lines
  are separate lines; justified word gaps, superscripts, and subscripts stay in their line.
- Words are ordered along the baseline and the line text is joined as specified.
- Shuffled input gives the same lines, and invalid options are rejected naming the option.
- A smaller word raised or lowered far enough is a superscript or subscript, in upright and rotated lines; same-size
  words, words that are only slightly smaller, small shifts, and lines of small text only are not; the thresholds and
  the switch are options that change the classification.

### Test Scenarios

**LineGrouper_Group_ParagraphLines_OneLinePerBaseline**: three lines with 12 points of leading give three lines with
their texts, top to bottom. This scenario is tested by `LineGrouper_Group_ParagraphLines_OneLinePerBaseline`.

**LineGrouper_Group_TightLeading_SeparateLines**: two 10-point lines 8 points apart give two lines. This scenario is
tested by `LineGrouper_Group_TightLeading_SeparateLines`.

**LineGrouper_Group_TwoColumnsSameBaseline_TwoLines**: a left and a right column line on one baseline, 3 em apart, give
two lines, left first. This scenario is tested by `LineGrouper_Group_TwoColumnsSameBaseline_TwoLines`.

**LineGrouper_Group_WideWordGap_StaysOneLine**: words with 0.5 em of extra word spacing stay one line. This scenario is
tested by `LineGrouper_Group_WideWordGap_StaysOneLine`.

**LineGrouper_Group_SuperscriptAndSubscript_SameLine**: "E = mc" with a raised 6-point "2" and "H" with a lowered
6-point "2" and "O" give one line "E = mc2 and H2O", the raised and lowered digits words of their own joined without a
space. This scenario is tested by
`LineGrouper_Group_SuperscriptAndSubscript_SameLine`.

**LineGrouper_Group_DropCapital_LinesStayApart**: a 36-point "T" on the third baseline beside three 10-point lines gives
three lines, each ending with its own body line, the capital in exactly one of them. This scenario is tested by
`LineGrouper_Group_DropCapital_LinesStayApart`.

**LineGrouper_Group_ContentOutOfOrder_WordsAlongBaseline**: "second" drawn before "first" to its left gives
"first second" with the words in that order. This scenario is tested by
`LineGrouper_Group_ContentOutOfOrder_WordsAlongBaseline`.

**LineGrouper_Group_RotatedText_SeparateLinesPerDirection**: an upright line and a line running up the page across it
give two lines with directions 0 and 270, the rotated one read bottom to top. This scenario is tested by
`LineGrouper_Group_RotatedText_SeparateLinesPerDirection`.

**LineGrouper_Group_LineProperties_LettersBoundsAndFont**: a line with a bold word and two regular words holds fifteen
letters, starts at x = 72, ends at its last word, has direction 0, and reports Helvetica, 10 points, thirteen counted
letters, and a bold ratio of 5/13. This scenario is tested by `LineGrouper_Group_LineProperties_LettersBoundsAndFont`.

**LineGrouper_Group_EmptyWords_NoDoubledSpaces**: three words, the middle one without text, give "a b". This scenario
is tested by `LineGrouper_Group_EmptyWords_NoDoubledSpaces`.

**LineGrouper_Group_ShuffledInput_SameLines**: words of four lines in two columns and the same words shuffled give the
same lines, top to bottom and left to right. This scenario is tested by `LineGrouper_Group_ShuffledInput_SameLines`.

**LineGrouper_Group_RaisedAndLoweredSmallWords_SuperscriptAndSubscript**: the line "E = mc2 and H2O" with a 6-point
digit raised 4 points and another lowered 2 points on a 10-point line has the raised digit as `Superscript`, the lowered
digit as `Subscript`, every other word `None`, and the line text unchanged. This scenario is tested by
`LineGrouper_Group_RaisedAndLoweredSmallWords_SuperscriptAndSubscript`.

**LineGrouper_Group_SameSizeOrSlightlySmallerRaisedWord_NoShift**: a 10-point word raised 4 points and a 9-point word
(0.9 of the size) raised 4 points are in their line and both `None`. This scenario is tested by
`LineGrouper_Group_SameSizeOrSlightlySmallerRaisedWord_NoShift`.

**LineGrouper_Group_SmallTextLineAndSmallShift_NoShift**: a line of 7-point footnote text is all `None` (it is its own
reference), and so is a 6-point word raised only 1 point on a 10-point line. This scenario is tested by
`LineGrouper_Group_SmallTextLineAndSmallShift_NoShift`.

**LineGrouper_Group_ScriptOptions_ChangeClassification**: the same words of "mc" with a raised 6-point "2" give a
`Superscript` with the default options and none with a size ratio of 0.5, a shift ratio of 0.5, or the switch off;
script ratios of 0 or 1 and a NaN ratio throw naming the option. This scenario is tested by
`LineGrouper_Group_ScriptOptions_ChangeClassification`.

**LineGrouper_Group_RotatedLine_ScriptClassified**: the line of the first script scenario drawn running up the page has
direction 270 and the same superscript and subscript. This scenario is tested by
`LineGrouper_Group_RotatedLine_ScriptClassified`.

**LineGrouper_Group_InvalidOptions_Throws**: a vertical overlap of 0 or 1.5 and a NaN word gap throw naming the option;
null arguments and a null word throw; no word gives no line. This scenario is tested by
`LineGrouper_Group_InvalidOptions_Throws`.

**LineGrouper_Group_CancelledToken_ThrowsOperationCanceled**: the words of two lines are grouped with a cancelled token
(throws), and with a list that cancels a source at its third read (throws); a token that is not cancelled gives the two
lines. This scenario is tested by `LineGrouper_Group_CancelledToken_ThrowsOperationCanceled`.
