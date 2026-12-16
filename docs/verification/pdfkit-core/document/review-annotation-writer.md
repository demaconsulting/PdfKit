### ReviewAnnotationWriter

#### Verification Approach

The `ReviewAnnotationWriter` unit is verified with unit tests in `Document/ReviewAnnotationWriterTests.cs`, and, for the
annotations it writes through the page methods, with the tests of `Document/PdfPageReviewTests.cs` (see the *PdfPage*
unit). The writer is used with pages of real documents created with `AnnotationTestFile.CreateDocument` (the page, its
document, and the content builder are documented dependencies); the tests call the internal writer, options validation,
and text wrapping directly and inspect the dictionaries and appearance streams they produce. The appearance streams are
read with the content parser, and the text of a free text appearance is read with the text extractor. The typed readers
of the *PdfAnnotation* unit read the annotations back from saved and reopened documents. Nothing is mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The common entries have the values of the options; the creation date defaults to the time of the call and the
  modification date to the creation date; the name is generated unless given; `/CA` is written only below 1; the color
  of the options wins over the default color.
- A popup is added after its parent at the given or the default rectangle with a back link and the open state, and none
  is added without the option.
- Every appearance is a form with the annotation rectangle as its box that the content parser reads: the note icons, the
  highlight fill with the Multiply blend, the stroked lines, the zigzag, and the free text with its clip and wrapped
  lines; a zigzag over a quadrilateral without a height draws nothing.
- Text is broken at spaces and line breaks, a word wider than the line is broken between characters, and an empty
  paragraph is an empty line.
- Options check dependent values when used, derive the state model, and are copied independently.

#### Test Scenarios

**ReviewAnnotationWriter_CreateMarkup_CommonEntries_WrittenWithDefaults**: two writers create the common entries: one
with only a creation date and a default color gives equal creation and modification dates in PDF date format, a
generated GUID name, the print flag, the page reference, the default gray color, and none of `/CA`, `/T`, `/Subj`,
`/Contents`, `/IRT`, or `/RT`; the other with a name, author, subject, opacity 0.25, and a color, and a text, gives
those values and the color of the options. This scenario is tested by
`ReviewAnnotationWriter_CreateMarkup_CommonEntries_WrittenWithDefaults`.

**ReviewAnnotationWriter_Append_Popup_PlacedAfterParentWithBackLink**: an annotation with a popup option is appended at
position 0 and its popup at position 1; the popup has the subtype `Popup`, the parent reference, the open state, and the
default rectangle (200 by 100 points, 4 points to the right of the annotation and top aligned); the annotation refers to
the popup; an annotation without the option follows at position 2 with no popup. This scenario is tested by
`ReviewAnnotationWriter_Append_Popup_PlacedAfterParentWithBackLink`.

**ReviewAnnotationWriter_Wrap_BreaksAtSpacesLineFeedsAndLongWords**: in a width of two four-letter words, three words
give two lines; a text with carriage return and line feed combinations and an empty paragraph gives four lines with an
empty one between; a twelve-letter word in a width of four letters gives three lines; an empty text gives one empty
line. This scenario is tested by `ReviewAnnotationWriter_Wrap_BreaksAtSpacesLineFeedsAndLongWords`.

**ReviewAnnotationWriter_Options_Validate_ChecksDependentValuesAndDerivesStateModel** (error path): a group without a
target and a state without a target or in the wrong model are refused, while a group with its target and a valid state
pass; the model of `None` is `Review`, of `Unmarked` is `Marked`, a given model is kept, and the default options have
none; a `with` copy changes the copy and not the default. This scenario is tested by
`ReviewAnnotationWriter_Options_Validate_ChecksDependentValuesAndDerivesStateModel`.

**ReviewAnnotationWriter_Appearance_DegenerateQuadrilateral_DrawsNoLines** (boundary): a quadrilateral that is a point
is refused for a highlight; one along a diagonal, which has no height of its own, gives a squiggly annotation whose
appearance has no stroke or line, and an underline that is written; the page has both annotations. This scenario is
tested by `ReviewAnnotationWriter_Appearance_DegenerateQuadrilateral_DrawsNoLines`.

The appearances, the replies, the review states, and the conformance of the annotations are verified through the page
methods by the scenarios of the *PdfPage* unit (`PdfPage_AddTextAnnotation_Appearance_IsFormWithParseableIcon`,
`PdfPage_AddTextMarkupAnnotation_EachKind_RoundTripsQuadPointsAndAppearance`,
`PdfPage_AddHighlightAnnotation_Appearance_UsesMultiplyBlendAndOpacity`,
`PdfPage_AddFreeTextAnnotation_Appearance_ShowsWrappedTextInEmbeddedFont`,
`PdfPage_AddTextAnnotation_Popup_RoundTripsParentLink`, `PdfPage_AddTextAnnotation_InvalidReplyTarget_Throws`,
`PdfPage_AddTextAnnotation_ReplyTargetOfOtherDocument_Throws`,
`PdfPage_AddTextAnnotation_InvalidState_Throws`, and `PdfPage_AddAnnotation_InvalidArguments_Throw`).
