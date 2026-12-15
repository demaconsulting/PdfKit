### PdfAnnotation

#### Verification Approach

The `PdfAnnotation` unit is verified with unit tests in `Document/PdfAnnotationTests.cs`,
`Document/PdfAnnotationReviewTests.cs` (text and free text annotations, creation dates, replies, and the review state)
and, for the appearance helper, `Document/PdfAnnotationAppearanceTests.cs`. Annotations are written as low-level objects
(with the `AnnotationTestFile` helper) into pages of a document created with `PdfDocument.Create`, which supplies the
resolver, the page geometry, and the destination lookups; nothing is mocked, because the unit's purpose is to interpret
those real objects. Malformed entries are produced directly: values of the wrong type, missing and short rectangles,
references to missing objects, and an object that is a reference to itself. The appearance tests open hand-written
one-page files from the `AppearanceTestFile` helper (written in PDF syntax by the independent `PdfTestFileBuilder`), so
the annotation, its states, and its form's box and matrix are visible in each test, and the expected geometry is
computed by hand from them.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The common and markup entries are read; entries of the wrong type read as absent; flags keep undefined bits.
- Each subtype is read by its class; unknown and missing subtypes are read generically with their dictionary.
- QuadPoints are oriented the same for both point orders and for rotated text; malformed and partial groups are
  skipped.
- Display rectangles equal the page's display mapping of the rectangle for every rotation of a cropped page.
- Popup, parent, and reply relationships link annotations on the same page and keep only identifiers otherwise.
- Text annotations read their open flag, icon, state, and state model (implied from the state when absent); free text
  reads its default appearance, rich text (string or stream), intent, and justification, with defaults for absent or
  malformed entries; the creation date is parsed or kept as text.
- The review state is the latest `Review` and `Marked` state of the replies, chosen by date and else by position, with
  author and date; other replies and state models are ignored; a page with many comments is resolved from one reply
  index.
- Malformed entries and `/Annots` values are skipped and reported in order without exceptions; a disposed document
  throws `ObjectDisposedException`.
- The appearance of an annotation is selected by kind and state (stream, `/AS`, field value, Off, fallback to normal),
  a missing state is a reason and Off without a stream is not, and an undefined kind and a disposed document throw.
- The appearance is mapped into the rectangle by the standard's algorithm for identity, offset, scaling, 90 and 45
  degree turned, and flipping matrices (the form-to-page map equals the matrix followed by the fit, and running the form
  with the fit matrix puts its glyphs in the rectangle), and degenerate or overflowing geometry gives no appearance and
  a reason, never an exception.
- The text under a highlight, strike-out, or link follows its quadrilaterals or else its rectangle, by the chosen rule,
  without the letters of annotation appearances; a null text and an undefined rule are refused.

#### Test Scenarios

**PdfAnnotation_CommonEntries_Read**: a text note with every common and markup entry reads each value, its identifier,
index, and markup status. This scenario is tested by `PdfAnnotation_CommonEntries_Read`.

**PdfAnnotation_InvalidEntryTypes_ReadAsNull** (error path): a free-text date keeps the raw text without a date;
wrongly typed text and flags read as absent. This scenario is tested by `PdfAnnotation_InvalidEntryTypes_ReadAsNull`.

**PdfAnnotation_Flags_UndefinedBitsKept** (boundary): a defined bit, an undefined bit, the largest unsigned 32-bit
value, and an out-of-range value. This scenario is tested by `PdfAnnotation_Flags_UndefinedBitsKept`.

**PdfAnnotation_DisplayRectangle_RotatedCroppedPage_TopLeftOrigin**: rotations 0, 90, 180, and 270 of a cropped page
give the expected display rectangles, equal to `PdfPage.ToDisplay`. This scenario is tested by
`PdfAnnotation_DisplayRectangle_RotatedCroppedPage_TopLeftOrigin`.

**PdfAnnotation_Rectangle_SwappedCorners_Normalized** (boundary): a rectangle written upper right first is normalized.
This scenario is tested by `PdfAnnotation_Rectangle_SwappedCorners_Normalized`.

**PdfAnnotation_TextMarkup_Subtypes_QuadPointsRead**: Highlight, Underline, Squiggly, and StrikeOut are text markup
with oriented quadrilaterals. This scenario is tested by `PdfAnnotation_TextMarkup_Subtypes_QuadPointsRead`.

**PdfAnnotation_QuadPoints_BothOrdersAndMalformedGroups**: counterclockwise, "Z" order, and vertical text give oriented
corners; a group with a name and a partial group are dropped. This scenario is tested by
`PdfAnnotation_QuadPoints_BothOrdersAndMalformedGroups`.

**PdfAnnotation_QuadPoints_NoTextDirection_WrittenOrder** (boundary): coinciding first points keep the written order.
This scenario is tested by `PdfAnnotation_QuadPoints_NoTextDirection_WrittenOrder`.

**PdfAnnotation_Link_ActionDestinationAndQuadPoints**: a link reads its URI action, resolved destination, and area.
This scenario is tested by `PdfAnnotation_Link_ActionDestinationAndQuadPoints`.

**PdfAnnotation_Link_NoTarget_NullActionAndDestination** (error path): a link without targets and one whose action is
a string. This scenario is tested by `PdfAnnotation_Link_NoTarget_NullActionAndDestination`.

**PdfAnnotation_PopupAndReply_RelationshipsLinked**: a note, its popup (open, with parent), and a reply are linked.
This scenario is tested by `PdfAnnotation_PopupAndReply_RelationshipsLinked`.

**PdfAnnotation_RelationshipsOffPageOrSelf_IdentifiersOnly** (boundary): a reply to another page, a popup that is its
own parent, and a popup reference to a non-popup keep identifiers only. This scenario is tested by
`PdfAnnotation_RelationshipsOffPageOrSelf_IdentifiersOnly`.

**PdfAnnotation_Text_EntriesAndDefaults_Read**: a note with `/Open`, `/Name`, `/State`, `/StateModel`, and
`/CreationDate` reads each; a bare note is closed, has the icon `Note`, and no state. This scenario is tested by
`PdfAnnotation_Text_EntriesAndDefaults_Read`.

**PdfAnnotation_Text_StateWithoutModel_ModelImplied** (boundary): `Marked` and `Unmarked` imply the model `Marked`;
`Accepted`, `Rejected`, and a vendor state imply `Review`. This scenario is tested by
`PdfAnnotation_Text_StateWithoutModel_ModelImplied`.

**PdfAnnotation_FreeText_Entries_Read**: `/DA`, `/IT`, `/Q`, and a rich text written as a string, as UTF-8 with a
non-ASCII letter, and as UTF-16 with a byte order mark are read; a bare annotation has the defaults. This scenario is
tested by `PdfAnnotation_FreeText_Entries_Read`.

**PdfAnnotation_FreeText_MalformedEntries_Defaults** (error path): a justification of 7, a rich text that is a number,
and a stream of invalid data read as the defaults or an empty text without throwing. This scenario is tested by
`PdfAnnotation_FreeText_MalformedEntries_Defaults`.

**PdfAnnotation_CreationDate_ParsedOrKeptAsText**: a PDF date with an offset is parsed, free text is kept as text only,
and a missing date is null, for annotations of three subtypes. This scenario is tested by
`PdfAnnotation_CreationDate_ParsedOrKeptAsText`.

**PdfAnnotation_GetReviewState_LatestPerModelByDate_Resolved**: a comment with six state replies written out of date
order, a chat reply, and a reply of another model resolves to the later `Review` state, the later `Marked` state, their
authors and dates, and the later change overall; `Replies` lists all seven replies. This scenario is tested by
`PdfAnnotation_GetReviewState_LatestPerModelByDate_Resolved`.

**PdfAnnotation_GetReviewState_NoDatesOrTies_LaterReplyWins** (boundary): without dates the later reply wins; a creation
date stands in for a missing modification date; equal dates fall back to position. This scenario is tested by
`PdfAnnotation_GetReviewState_NoDatesOrTies_LaterReplyWins`.

**PdfAnnotation_GetReviewState_OneModelDated_DatedChangeIsOverall** (boundary): when only one of the two models has a
dated change, that change gives the overall author and date, whichever model it is. This scenario is tested by
`PdfAnnotation_GetReviewState_OneModelDated_DatedChangeIsOverall`.

**PdfAnnotation_GetReviewState_NoStateReplies_Empty** (error path): an annotation without replies, one with only a
stateless reply, and one with a reply of another state model have the same empty state. This scenario is tested by
`PdfAnnotation_GetReviewState_NoStateReplies_Empty`.

**PdfAnnotation_GetReviewState_ManyAnnotations_RepliesIndexedOncePerPage** (boundary): 300 comments with one state reply
each on one page resolve to their own replies' states. This scenario is tested by
`PdfAnnotation_GetReviewState_ManyAnnotations_RepliesIndexedOncePerPage`.

**PdfAnnotation_UnknownSubtype_ExposedGenerically**: a vendor subtype and a missing subtype, written directly in
`/Annots`, are base annotations with their dictionary. This scenario is tested by
`PdfAnnotation_UnknownSubtype_ExposedGenerically`.

**PdfAnnotation_MalformedEntries_SkippedAndReported** (error path): a string, a missing object, a missing, short, and
non-numeric rectangle, and a reference cycle are skipped with ordered issues; the valid annotation keeps its index.
This scenario is tested by `PdfAnnotation_MalformedEntries_SkippedAndReported`.

**PdfAnnotation_SkippedEntry_IssueContextNamesSubtype** (error path): a text annotation and a link without a
rectangle (the link reached through a reference) are skipped with their subtype in the issue context as
`annotationSubtype`; a string and a dictionary without a subtype are skipped with no such key. This scenario is tested
by `PdfAnnotation_SkippedEntry_IssueContextNamesSubtype`.

**PdfAnnotation_AnnotsNotArray_NoAnnotationsAndIssue** (error path): a dictionary as `/Annots` gives one issue; a page
without `/Annots` gives none. This scenario is tested by `PdfAnnotation_AnnotsNotArray_NoAnnotationsAndIssue`.

**PdfAnnotation_AnnotsCannotBeLoaded_Reported** (error path): an `/Annots` reference cycle is reported with its
identifier. This scenario is tested by `PdfAnnotation_AnnotsCannotBeLoaded_Reported`.

**PdfAnnotation_DisposedDocument_ThrowsObjectDisposedException** (error path): reading after disposal throws. This
scenario is tested by `PdfAnnotation_DisposedDocument_ThrowsObjectDisposedException`.

**PdfAnnotation_OptionalContent_EvaluatedAgainstDocument**: a document with a layer that is on and one that is off, and
three notes (in the first, in the second, and in neither), keeps each `/OC` reference as stored, and the notes are
visible, hidden, and visible for viewing and for printing. This scenario is tested by
`PdfAnnotation_OptionalContent_EvaluatedAgainstDocument`.

**PdfAnnotation_OptionalContent_DocumentWithoutLayers_Visible** (boundary): a note that names a group in a document
without optional content is visible. This scenario is tested by
`PdfAnnotation_OptionalContent_DocumentWithoutLayers_Visible`.

**PdfAnnotation_GetAppearance_NoAp_Null** (boundary): an annotation without `/AP` has no appearance and no problem, with
either overload. This scenario is tested by `PdfAnnotation_GetAppearance_NoAp_Null`.

**PdfAnnotation_GetAppearance_NormalStream_Selected**: a stamp whose `/N` is a stream gives that stream, its identifier,
no state, and the bounding box and rectangle. This scenario is tested by
`PdfAnnotation_GetAppearance_NormalStream_Selected`.

**PdfAnnotation_GetAppearance_StateDictionary_SelectedByAs**: a check box in the state Yes gives the stream of Yes, not
that of Off. This scenario is tested by `PdfAnnotation_GetAppearance_StateDictionary_SelectedByAs`.

**PdfAnnotation_GetAppearance_StateDictionary_NoAs_UsesFieldValueThenOff**: without `/AS`, a widget whose field value is
`/Yes` gets Yes, one whose value names no state gets Off, and a stamp with neither gets none and a reason that says
there is no `/AS`. This scenario is tested by `PdfAnnotation_GetAppearance_StateDictionary_NoAs_UsesFieldValueThenOff`.

**PdfAnnotation_GetAppearance_DownAndRollover_FallBackToNormal_Flagged**: the missing rollover is the normal stream
flagged as a fallback; the existing down appearance is its own and is not a fallback. This scenario is tested by
`PdfAnnotation_GetAppearance_DownAndRollover_FallBackToNormal_Flagged`.

**PdfAnnotation_GetAppearance_DownDictionary_SelectedByAs**: a dictionary of down states is indexed by `/AS`, and a
state it lacks falls back to the normal stream. This scenario is tested by
`PdfAnnotation_GetAppearance_DownDictionary_SelectedByAs`.

**PdfAnnotation_GetAppearance_AsNamesMissingState_Null** (error path): a state without a stream gives none with a reason
that names it; the state Off without a stream gives none and no reason. This scenario is tested by
`PdfAnnotation_GetAppearance_AsNamesMissingState_Null`.

**PdfAnnotation_GetAppearance_UndefinedKind_ThrowsArgumentOutOfRangeException** (error path): an undefined kind is
refused by both overloads. This scenario is tested by
`PdfAnnotation_GetAppearance_UndefinedKind_ThrowsArgumentOutOfRangeException`.

**PdfAnnotation_GetAppearance_DisposedDocument_ThrowsObjectDisposedException** (error path): selecting after disposal
throws. This scenario is tested by `PdfAnnotation_GetAppearance_DisposedDocument_ThrowsObjectDisposedException`.

**PdfAnnotation_Appearance_IdentityMatrix_FitsBBoxToRect**: a box of the size of the rectangle and no matrix give a
pure translation, and the page map is the fit. This scenario is tested by
`PdfAnnotation_Appearance_IdentityMatrix_FitsBBoxToRect`.

**PdfAnnotation_Appearance_ScaleAndTranslate_BBoxOffset**: a box away from the origin shown in a smaller rectangle gives
the hand-computed scale and translation, and the box corners map to the rectangle corners. This scenario is tested by
`PdfAnnotation_Appearance_ScaleAndTranslate_BBoxOffset`.

**PdfAnnotation_Appearance_RotatedMatrix90_BoundingBoxMapped**: a 100 by 20 box turned 90 degrees has the bounds
(-20, 0, 0, 100), the fit has scale 2, the form's right end is at the top of the rectangle. This scenario is tested by
`PdfAnnotation_Appearance_RotatedMatrix90_BoundingBoxMapped`.

**PdfAnnotation_Appearance_RotatedMatrix45_UprightBoundingBoxMapped**: a box turned 45 degrees is a tilted quadrilateral
whose upright bounds are fitted; the four corners land on the four sides of the rectangle. This scenario is tested by
`PdfAnnotation_Appearance_RotatedMatrix45_UprightBoundingBoxMapped`.

**PdfAnnotation_Appearance_FlippingMatrix_Mapped**: a vertical flip about the box's middle gives the identity fit and
the flip as the page map. This scenario is tested by `PdfAnnotation_Appearance_FlippingMatrix_Mapped`.

**PdfAnnotation_Appearance_ZeroSizeOrDegenerateBoxes_NullWithProblem** (boundary, error path): a box with zero width or
height, a rectangle with zero width or height, a box of three numbers, a null box, a matrix of zeros, and a matrix that
collapses the box give no appearance and a reason. This scenario is tested by
`PdfAnnotation_Appearance_ZeroSizeOrDegenerateBoxes_NullWithProblem`.

**PdfAnnotation_Appearance_NonFiniteValues_NullWithProblem** (boundary): a matrix element of 1e300 with a large box
overflows and gives no appearance and a reason. This scenario is tested by
`PdfAnnotation_Appearance_NonFiniteValues_NullWithProblem`.

**PdfAnnotation_Appearance_FitMatrixWithRunForm_PlacesGlyphsInRect**: running a turned form with the fit matrix as the
initial transformation places the glyphs "a" and "b" at the hand-computed boxes inside the rectangle. This scenario is
tested by `PdfAnnotation_Appearance_FitMatrixWithRunForm_PlacesGlyphsInRect`.

**PdfAnnotation_Appearance_FormToPageMatrix_EqualsMatrixTimesFit**: the page map equals the form's matrix followed by
the fit. This scenario is tested by `PdfAnnotation_Appearance_FormToPageMatrix_EqualsMatrixTimesFit`.

**PdfAnnotation_Appearance_MalformedMatrix_Identity** (error path): a matrix of five numbers reads as the identity. This
scenario is tested by `PdfAnnotation_Appearance_MalformedMatrix_Identity`.

**PdfTextMarkupAndLinkAnnotation_GetMarkedAndLinkText_UseQuadPointsThenRectangle**: on a page with "Hello" and "World"
on two lines, a highlight with quadrilaterals in "Z" order over "Hello", a strike-out with only a rectangle over
"World", a link with a rectangle over "Hello", and a link whose rectangle is the whole page but whose quadrilateral is
over "World" give "Hello", "World", "Hello", and "World" (the last by Contained, the strike-out by HalfArea), with their
letters; a null text and an undefined rule are refused. This scenario is tested by
`PdfTextMarkupAndLinkAnnotation_GetMarkedAndLinkText_UseQuadPointsThenRectangle`.
