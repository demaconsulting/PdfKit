### PdfPage

#### Verification Approach

The `PdfPage` unit is verified with unit tests in `Document/PdfPageTests.cs`. Pages are constructed directly, with their
content objects supplied by the `TestObjectResolver` double, so the content access is tested without the page tree, the
parser, or the object store; pages that build content also get a `TrackingTestResolver` tracker and a real
`DocumentResourceCache` (Content subsystem, a documented dependency); a private resolver double that refuses every
request stands in for a disposed document. `PdfStream` decoding and the filters are real, and so are the content
parser and content operation (Content subsystem, documented dependencies) behind the content operation methods.
`PdfRectangle` is tested directly in `Foundation/PdfRectangleTests.cs` (the construction from a corner and a size), and
`PdfPoint` in `Foundation/PdfPointTests.cs`.

The link annotation members are verified with unit tests in `Document/PdfPageLinkTests.cs`. Their pages belong to real
documents created with `PdfDocument.Create` (the owning document is a documented dependency of the page), and the
tests inspect the annotation dictionaries and read them back with the annotation reader after saving and reopening.

The review annotation members (notes, free text, text markups, replies, review states, popups) are verified with unit
tests in `Document/PdfPageReviewTests.cs`. Their pages belong to real documents created with `PdfDocument.Create`; each
test adds annotations, saves, opens the bytes again, and compares what the typed readers (`PdfTextAnnotation`,
`PdfFreeTextAnnotation`, `PdfTextMarkupAnnotation`, `PdfAnnotation.Replies`, and `GetReviewState`) report with what was
added, parses the appearance streams with the content parser, extracts the text of a free text appearance with the text
extractor, and runs the PDF/UA and PDF/A checkers (Document and StructureWriting subsystems, documented dependencies).
The incremental save test opens a saved document and adds annotations to it. Nothing is mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The page exposes the values it was created with.
- A quadrilateral keeps the transformed corners of a rectangle in their own order with their bounds, and refuses
  coordinates that are not finite.
- The display transformation of every rotation maps the crop box to the display rectangle from the origin, with the
  displayed size swapped for quarter turns, follows edits of the geometry, and maps points, rectangles, and
  quadrilaterals; display rectangles refuse invalid values.
- Content streams are returned in order for a single stream and an indirect array, skipping non-streams; a blank page
  has none.
- Content data is decoded and joined with a line feed between parts.
- Joined content is limited, separators and unfiltered parts included, and decoding stops at the limit.
- Content access fails with `ObjectDisposedException` when the document is disposed, while the geometry stays
  readable.
- Rectangles are normalized, reject non-finite coordinates, are read only from four numbers, intersect correctly, and
  can be created from a corner and a size (a negative size extends the other way; a value that is not finite names its
  parameter).
- A point has value equality, deconstructs, converts implicitly from and to the coordinate tuple, formats with the
  invariant culture, and is what the matrix transformation and the quadrilateral corners give and accept.
- Setting the media box and crop box writes the page's own entries (whole coordinates as integers) and keeps the crop
  box limited to the media box; setting the rotation writes the normalized value and refuses non-multiples of 90.
- Replacing and appending content adds new stream objects through the tracker for every form of `/Contents`, and is
  refused for a page outside a document; the standard paper sizes have their documented dimensions.
- Content builders append content wrapped after `q`/`Q` isolation or replace it, give the page its own resources (a copy
  of inherited ones) before registering, and are refused outside a document; prepending works for every form of
  `/Contents`.
- Repeated appends wrap the existing content once and isolate each appended part, so the `q` nesting stays at one
  level; raw content appended in between makes the next append wrap again.
- Appending or prepending to a page whose indirect `/Contents` array is shared leaves the array and the other pages
  unchanged.
- Content operations are parsed from the joined content, with an operation split over two streams read as one and
  issues reported with offsets into the joined content; a blank page has none.
- Storing operations writes one new stream holding their serialized bytes, and is refused (leaving the page unchanged)
  outside a document, for a null list, and for a list holding null.
- Annotations are listed from `/Annots` in order with display rectangles for the page's rotation and the skipped
  entries reported; a page without `/Annots` has none; a disposed document refuses.
- A URI link annotation has the rectangle, the action, the description, the print flag, and no border, is appended to
  the page's annotations, and reads back as a link with a URI action; quad points are written in the order viewers use
  and read back as the same areas, and an existing annotations array, direct or indirect, gains the link.
- A go-to link names the target page with a position or the whole page, reads back with its page index and view, and
  a target of another document, a null target, a non-finite position, and an empty, null, or non-ASCII URI are refused.
- A note reads back through the typed reader with its text, author, subject, dates, name, icon, open state, flags,
  color, opacity, and page; its defaults are the time of the call, a generated unique name, and a yellow icon; its
  appearance is a form with the rectangle as its box that the content parser reads, with a different drawing for
  `Comment`.
- A reply and a grouped annotation read back with the annotation replied to, the reply type, and the replies of the
  target; an annotation to reply to that is not on the page, has no identity, or a group without a target is refused
  before anything is added; review-state changes (hidden and printable, with the state and model) resolve through
  `GetReviewState` by date and model, and an invalid state or model is refused; a popup follows its parent, links back
  to it, and has the default or the given rectangle.
- A free text annotation reads back with its text, justification, and a default appearance string with the font size and
  the gray, RGB, or CMYK color, a border, and a background; its appearance holds the wrapped text in the given font.
- Each text markup kind reads back with its quadrilaterals (rotated ones too), bounds, color, text, and author, with a
  filled Multiply blend for a highlight and stroked lines or a zigzag for the others; annotations are appended after
  those the page has, in order, to a direct or an indirect `/Annots` array.
- A tagged PDF/UA document with every kind of annotation attached to its structure passes the PDF/UA checker, and an
  annotation outside the structure or without a description is still reported; a PDF/A document with an embedded font
  passes the PDF/A checker while a standard font in free text is reported; annotations added to an opened document are
  written by an incremental save that keeps the original bytes.
- Null or empty quadrilaterals, a null free text, a rectangle without an area, and out-of-range option values are
  refused.
- `ReadContentStreams` (the content streams with issues) reports each skipped entry (dangling reference, non-stream
  value, entry that cannot be loaded) with page, object, and position, reports nothing for a blank page, and leaves
  `GetContentStreams` skipping silently and throwing for an entry that cannot be loaded.
- The user unit is the page's positive number or 1.0, is not inherited, and stays readable after disposal; the
  display transformation stays in default units and the scaled variant multiplies every display coordinate by it.

#### Test Scenarios

**PdfPage_Constructor_Values_AreExposed**: every property and the diagnostic text. This scenario is tested by
`PdfPage_Constructor_Values_AreExposed`.

**PdfPage_GetContentStreams_SingleStream_ReturnsStream**: an indirect single stream. This scenario is tested by
`PdfPage_GetContentStreams_SingleStream_ReturnsStream`.

**PdfPage_GetContentStreams_ArrayOfStreams_ReturnsStreamsInOrder**: an indirect array with two streams, a number, and a
dangling reference gives the two streams. This scenario is tested by
`PdfPage_GetContentStreams_ArrayOfStreams_ReturnsStreamsInOrder`.

**PdfPage_GetContentStreams_WithIssues_ReportsDanglingEntries** (error path): an array with a stream, a dangling
reference, a number, a direct null, an entry in a reference cycle, and a second stream gives the two streams and four
`InvalidPageContents` warnings with page index 0, entry positions 1 to 4, the objects of the references, and messages
that say missing object, not a stream, and cannot be loaded. This scenario is tested by
`PdfPage_GetContentStreams_WithIssues_ReportsDanglingEntries`.

**PdfPage_GetContentStreams_SingleInvalidContents_ReportedUnlessBlank** (error path): a `/Contents` that is a dangling
reference, a dictionary, or a reference that cannot be loaded gives one issue at entry 0 each; a direct null and an
absent `/Contents` give none. This scenario is tested by
`PdfPage_GetContentStreams_SingleInvalidContents_ReportedUnlessBlank`.

**PdfPage_ReadContentStreams_IssuesListChangedAfterwards_ResultKeepsSnapshot**: a result built from an issue list that
is changed afterwards keeps the issues it was created with, and a null list gives no issues. This scenario is tested by
`PdfPage_ReadContentStreams_IssuesListChangedAfterwards_ResultKeepsSnapshot`.

**PdfPage_GetContentStreams_WithoutIssues_KeepsSilentSkippingAndThrowsOnLoadFailure** (error path): the overload
without issues returns nothing for an array of a dangling reference and a number, and throws `PdfFormatException` for a
`/Contents` that cannot be loaded, as before. This scenario is tested by
`PdfPage_GetContentStreams_WithoutIssues_KeepsSilentSkippingAndThrowsOnLoadFailure`.

**PdfPage_GetContentData_NoContents_ReturnsEmpty** (boundary): a page without `/Contents` has no streams and no data.
This scenario is tested by `PdfPage_GetContentData_NoContents_ReturnsEmpty`.

**PdfPage_GetContentData_SeveralStreams_DecodesAndJoinsParts**: a plain, an ASCIIHex-encoded, an empty, and a final
part are decoded and joined by line feeds. This scenario is tested by
`PdfPage_GetContentData_SeveralStreams_DecodesAndJoinsParts`.

**PdfPage_GetContentData_ContentBeyondLimit_ThrowsPdfFormatException** (boundary): a Flate stream of 1000 bytes named
ten times joins exactly at a limit of 10,009 bytes and is refused at 10,008; two plain parts join at 7 bytes and are
refused at 6; a part with an unknown filter after the limit is reached is never decoded, so `PdfFormatException` is
reported rather than `PdfUnsupportedFeatureException`; a negative limit is refused. The limit overload, now public,
keeps the test small. This scenario is tested by `PdfPage_GetContentData_ContentBeyondLimit_ThrowsPdfFormatException`.

**PdfPage_GetContentData_BombBeyondLimit_AllocatesNearLimit** (regression, not linked to a requirement): refusing a
Flate stream of 32 MiB of zeros at an 8 MiB limit allocates less than 1.5 times the limit plus 256 KiB on the current
thread, and a stream of 2 MiB is still returned. This scenario is tested by
`PdfPage_GetContentData_BombBeyondLimit_AllocatesNearLimit`.

**PdfPage_GetContentOperations_BombBeyondExplicitLimit_ThrowsPdfFormatException** (error path): a Flate stream that
inflates to 8 MiB of spaces ending in `q` and `Q` is refused with a 1 MiB limit by `GetContentData(long)`,
`GetContentOperations(long)`, and `ReadContentOperations(long)`, each message naming the limit and the code
`limit.decoded-size`, and is read as the two operations with a 16 MiB limit; a negative limit is refused. This scenario
is tested by `PdfPage_GetContentOperations_BombBeyondExplicitLimit_ThrowsPdfFormatException`.

**PdfPage_GetContentData_DefaultLimit_Is64MiBLikeTheInterpreter** (boundary): a Flate stream of exactly 64 MiB of
spaces is returned by `GetContentData()` and equals `PdfInterpreterOptions.Default.MaxContentBytes`, while one of 64 MiB
plus one byte is refused by `GetContentData()` and `GetContentOperations()`. This scenario is tested by
`PdfPage_GetContentData_DefaultLimit_Is64MiBLikeTheInterpreter`.

**PdfPage_GetContentData_ResolverDisposed_ThrowsObjectDisposedException** (error path): both content methods throw
while the media box is still readable. This scenario is tested by
`PdfPage_GetContentData_ResolverDisposed_ThrowsObjectDisposedException`.

**PdfRectangle_Constructor_ReversedCorners_Normalizes**: reversed corners give ordered coordinates, positive size,
value equality, and the diagnostic text. This scenario is tested by
`PdfRectangle_Constructor_ReversedCorners_Normalizes`.

**PdfRectangle_Constructor_NonFiniteCoordinate_ThrowsArgumentOutOfRangeException** (error path): NaN and both
infinities are refused in every position. This scenario is tested by
`PdfRectangle_Constructor_NonFiniteCoordinate_ThrowsArgumentOutOfRangeException`.

**PdfRectangle_TryRead_Values_AcceptsOnlyFourNumbers**: an indirect array with an indirect real is read; three
numbers, a name, and null are rejected. This scenario is tested by `PdfRectangle_TryRead_Values_AcceptsOnlyFourNumbers`.

**PdfRectangle_Intersect_Rectangles_ReturnsOverlap** (boundary): an overlap is computed; touching and distant
rectangles have none. This scenario is tested by `PdfRectangle_Intersect_Rectangles_ReturnsOverlap`.

**PdfRectangle_FromSize_CornerAndSize_MatchesEdges**: `FromSize(10, 20, 100, 50)` equals the rectangle with the edges
(10, 20) and (110, 70) and has width 100 and height 50; `FromSize(110, 70, -100, -50)` gives the same rectangle. This
scenario is tested by `PdfRectangle_FromSize_CornerAndSize_MatchesEdges`.

**PdfRectangle_FromSize_NotFinite_ThrowsArgumentOutOfRange** (error path): a NaN `x`, an infinite `y`, a NaN `width`,
and an infinite `height` are each refused with `ArgumentOutOfRangeException` that names the parameter. This scenario is
tested by `PdfRectangle_FromSize_NotFinite_ThrowsArgumentOutOfRange`.

**PdfPoint_Equality_SameCoordinates_EqualAndDeconstructs**: a point equals one with the same coordinates and not one
with another, deconstructs into its two coordinates, and the default value is the origin. This scenario is tested by
`PdfPoint_Equality_SameCoordinates_EqualAndDeconstructs`.

**PdfPoint_TupleConversion_BothDirections_KeepsCoordinates**: a tuple converts implicitly to a point and a point to a
tuple with the same coordinates. This scenario is tested by
`PdfPoint_TupleConversion_BothDirections_KeepsCoordinates`.

**PdfPoint_ToString_AnyCulture_UsesInvariantFormat** (boundary): under a culture with a decimal comma, the point
(1.5, -2.25) still formats as `(1.5, -2.25)`. This scenario is tested by
`PdfPoint_ToString_AnyCulture_UsesInvariantFormat`.

**PdfPoint_PublicMembers_ReturnAndAcceptPoints**: a quadrilateral built from tuples equals one built from points, its
corners are points, and the transformation of a matrix gives the point (3, 4) for (1, 1) under a translation by (2, 3).
This scenario is tested by `PdfPoint_PublicMembers_ReturnAndAcceptPoints`.

**PdfPage_MediaBox_Set_WritesEntryAndLimitsCropBox**: a Letter page with an inset crop box gets a 300 by 400.5 media
box; the entry has an integer and a real coordinate, and the crop box is limited to the new media box. This scenario
is tested by `PdfPage_MediaBox_Set_WritesEntryAndLimitsCropBox`.

**PdfPage_CropBox_Set_WritesEntryLimitedToMediaBox** (boundary): a crop box reaching beyond the media box is written as
given and reported limited. This scenario is tested by `PdfPage_CropBox_Set_WritesEntryLimitedToMediaBox`.

**PdfPage_Rotation_Set_WritesNormalizedValue** (boundary): -90, 450, 0, and -720 are written as 270, 90, 0, and 0, and
45 is refused. This scenario is tested by `PdfPage_Rotation_Set_WritesNormalizedValue`.

**PdfPage_SetContent_ExistingContent_ReplacedByNewStream**: the content is replaced by a reference to new object 1000
whose data reads back. This scenario is tested by `PdfPage_SetContent_ExistingContent_ReplacedByNewStream`.

**PdfPage_AppendContent_ContentForms_JoinsAfterExisting**: for no content, a referenced stream, a direct stream, a
direct array, and an indirect array, the appended bytes follow the existing content and every part is a reference.
This scenario is tested by `PdfPage_AppendContent_ContentForms_JoinsAfterExisting`.

**PdfPage_SetContent_NoDocument_ThrowsInvalidOperationException** (error path): both content methods are refused for a
page without a tracker. This scenario is tested by `PdfPage_SetContent_NoDocument_ThrowsInvalidOperationException`.

**PdfPage_GetContentOperations_TwoContentParts_IndexedAcrossParts**: a page whose `cm` operands are in its first
content stream and its operator in the second (indirect) stream gives `q`, `cm` with six operands, `m`, and `Q`
without issues; a blank page gives none. This scenario is tested by
`PdfPage_GetContentOperations_TwoContentParts_IndexedAcrossParts`.

**PdfPage_GetContentOperations_MalformedContent_ReportsIssues** (error path): a stray parenthesis in the second stream
is reported as a syntax error at offset 4 of the joined content `q\n1 ) w Q`, and all three operations are read. This
scenario is tested by `PdfPage_GetContentOperations_MalformedContent_ReportsIssues`.

**PdfPage_SetContent_Operations_StoredAsSerializedStream**: the operations of `q 0 0 m Q` with `m` replaced by a
rectangle are stored as a new object holding `q\n0 0 10.5 5 re\nQ\n`. This scenario is tested by
`PdfPage_SetContent_Operations_StoredAsSerializedStream`.

**PdfPage_SetContent_OperationsNoDocument_ThrowsInvalidOperationException** (error path): operations are refused for a
page without a tracker, and a null list and a list holding null are refused for a tracked page, which keeps no
`/Contents`. This scenario is tested by `PdfPage_SetContent_OperationsNoDocument_ThrowsInvalidOperationException`.

**PdfPageSize_StandardSizes_HaveDocumentedDimensions**: the five sizes equal their documented rectangles. This
scenario is tested by `PdfPageSize_StandardSizes_HaveDocumentedDimensions`.

**PdfPage_BeginContent_Append_WrapsExistingContentInSaveRestore**: a rectangle appended with a builder to a page with
content reads `q`, the existing content, `Q`, and the rectangle in its own `q` … `Q`; on a blank page it reads only the
rectangle. This scenario is tested by `PdfPage_BeginContent_Append_WrapsExistingContentInSaveRestore`.

**PdfPage_BeginContent_ManyAppends_NestOneLevel** (boundary): 30 rectangles appended to a page whose content sets the
line width wrap that content once, isolate every rectangle in its own `q` … `Q`, and reach a deepest `q` level of 1
that returns to 0; on a blank page the first content is wrapped by the second append. This scenario is tested by
`PdfPage_BeginContent_ManyAppends_NestOneLevel`.

**PdfPage_BeginContent_AppendAfterRawContent_WrapsAgain**: after two built appends and a raw `AppendContent` that sets a
color, the third built append wraps all the content before it once more, giving the exact expected text. This scenario
is tested by `PdfPage_BeginContent_AppendAfterRawContent_WrapsAgain`.

**PdfPage_BeginContent_Replace_ReplacesExistingContent**: a line built with the replace placement is the page's only
content. This scenario is tested by `PdfPage_BeginContent_Replace_ReplacesExistingContent`.

**PdfPage_BeginContent_NoDocumentOrUndefinedPlacement_Throws** (error path): a page without a tracker refuses a
builder with `InvalidOperationException`, and an undefined placement is refused with `ArgumentOutOfRangeException`.
This scenario is tested by `PdfPage_BeginContent_NoDocumentOrUndefinedPlacement_Throws`.

**PdfPage_BeginContent_InheritedResources_CopiedIntoPage**: a font registered on a page that inherits resources with
an indirect `/Font` holding `/F1` and a procedure set gives the page its own direct dictionary with `/F1` and `/F2` and
the same procedure set, reported by `Resources`, while the inherited `/Font` still holds only `/F1`. This scenario is
tested by `PdfPage_BeginContent_InheritedResources_CopiedIntoPage`.

**PdfPage_BeginContent_DetachedAndIndirectResources_BecomeDirect** (boundary): a page without resources gets its
dictionary as `/Resources`, and a page whose own `/Resources` is an indirect dictionary gets a direct copy that gains
`/ExtGState`, while the indirect dictionary stays empty. This scenario is tested by
`PdfPage_BeginContent_DetachedAndIndirectResources_BecomeDirect`.

**PdfPage_BeginContent_SharedIndirectResources_OtherPageUnchanged**: a font and a graphics state registered on one of
two pages sharing an indirect `/Resources` with an indirect `/Font` holding `/F1` give that page a direct copy with
`/F1`, `/F2`, and `/ExtGState`; a font registered on a page whose direct `/Resources` names the same `/Font` keeps that
direct dictionary with a direct `/Font` copy; the shared dictionaries and the other page's reference are unchanged.
This scenario is tested by `PdfPage_BeginContent_SharedIndirectResources_OtherPageUnchanged`.

**PdfPage_PrependContent_ContentForms_JoinsBeforeExisting**: for no content, a referenced stream, a direct stream, a
direct array, and an indirect array, the prepended bytes precede the existing content and every part is a reference.
This scenario is tested by `PdfPage_PrependContent_ContentForms_JoinsBeforeExisting`.

**PdfPage_AppendContent_SharedContentsArray_OtherPageUnchanged**: appending to one of two pages whose `/Contents` name
the same indirect array gives that page a new direct array with both parts, while the shared array keeps one part and
the other page keeps its reference and content. This scenario is tested by
`PdfPage_AppendContent_SharedContentsArray_OtherPageUnchanged`.

**PdfPage_PrependContent_SharedContentsArray_OtherPageUnchanged**: prepending to one page and building content on a
second page that share an indirect `/Contents` array with a third page gives each its own content, while the shared
array keeps one part and the third page's content is unchanged. This scenario is tested by
`PdfPage_PrependContent_SharedContentsArray_OtherPageUnchanged`.

**PdfQuadrilateral_FromRectangle_RotatedCornersAndBounds**: a 4 by 2 rectangle at (1, 1) turned by 90 degrees and moved
by (10, 0) has corners (9, 1), (9, 5), (7, 5), and (7, 1), bounds (7, 1) to (9, 5), and its description. This scenario
is tested by `PdfQuadrilateral_FromRectangle_RotatedCornersAndBounds`.

**PdfQuadrilateral_NonFiniteCorners_ThrowArgumentOutOfRangeException** (error path): a NaN corner and an overflowing
transformation are refused, and the internal form reports the overflow without throwing. This scenario is tested by
`PdfQuadrilateral_NonFiniteCorners_ThrowArgumentOutOfRangeException`.

**PdfPage_DisplayTransform_Rotations_CropBoxToTopLeftOrigin** (boundary): for rotations 0, 90, 180, and 270 of a 100 by
300 crop box at (10, 20), the display transformation is the documented matrix, the displayed size is 100 by 300 (300 by
100 for quarter turns), the crop box maps to the display rectangle from the origin, and the corner shown at the top left
((10, 320), (10, 20), (110, 20), and (110, 320)) maps to the origin. This scenario is tested by
`PdfPage_DisplayTransform_Rotations_CropBoxToTopLeftOrigin`.

**PdfPage_ToDisplay_PointAndQuadrilateral_YDownBounds**: on an unrotated Letter page, (72, 720) maps to (72, 72), and a
quadrilateral turned by 90 degrees at (100, 700) maps to the display rectangle (80, 82, 20, 10) with right edge 100 and
bottom edge 92. This scenario is tested by `PdfPage_ToDisplay_PointAndQuadrilateral_YDownBounds`.

**PdfPage_DisplayTransform_EditedGeometry_Recomputed**: after setting the crop box to (50, 0, 150, 100) and the rotation
to 90, the transformation is `[0 1 1 0 0 −50]` and (50, 0) maps to the origin. This scenario is tested by
`PdfPage_DisplayTransform_EditedGeometry_Recomputed`.

**PdfPage_UserUnit_ValuesAndDefault** (boundary): a page's own `/UserUnit` of 2.5, 3, or a reference to 4 is the
value; none, 0, -2, a name, and a reference that cannot be loaded give 1.0; a page tree node's `/UserUnit` of 9 is not
inherited; the value stays readable after the document is disposed. This scenario is tested by
`PdfPage_UserUnit_ValuesAndDefault`.

**PdfPage_GetDisplayTransform_ApplyUserUnit_Scales**: for a page rotated by 90 degrees with a crop box (10, 20, 110,
320) and a user unit of 2, `DisplayTransform` and the unscaled variant are `[0 1 1 0 −20 −10]`, the scaled variant is
`[0 2 2 0 −40 −20]` (the crop box corner (110, 320) maps to (600, 200)), and the displayed width stays 300. This
scenario is tested by `PdfPage_GetDisplayTransform_ApplyUserUnit_Scales`.

**PdfPage_GetDisplayTransform_NoUserUnit_SameBothWays**: a page without `/UserUnit` has a user unit of 1 and the same
matrix with and without scaling. This scenario is tested by `PdfPage_GetDisplayTransform_NoUserUnit_SameBothWays`.

**PdfDisplayRectangle_Values_ValidatedAndExposed** (error path, boundary): a display rectangle keeps its values, gives
its right and bottom edges and its description, and refuses NaN and infinite values and negative sizes; the internal
form refuses a quadrilateral whose width overflows. This scenario is tested by
`PdfDisplayRectangle_Values_ValidatedAndExposed`.

**PdfPage_GetAnnotations_AnnotsArray_ListedWithIssues**: an indirect link and a direct note on a page rotated by 90
degrees are listed with their identifier, index, and display rectangle, and the number entry is reported; each call
returns a new list. This scenario is tested by `PdfPage_GetAnnotations_AnnotsArray_ListedWithIssues`.

**PdfPage_GetAnnotations_NoAnnots_Empty** (boundary): a blank page has no annotations and no issues. This scenario is
tested by `PdfPage_GetAnnotations_NoAnnots_Empty`.

**PdfPage_GetAnnotations_Disposed_ThrowsObjectDisposedException** (error path): a resolver that refuses every request
makes the call throw. This scenario is tested by `PdfPage_GetAnnotations_Disposed_ThrowsObjectDisposedException`.

**PdfPage_AddLinkAnnotation_Uri_WritesLinkAndAppendsToAnnots**: two links with and without a description are added to a
page; the first is an annotation of subtype `Link` with the print flag 4 and a three-element border, the page's
`/Annots` holds both references in order, and after saving and reopening the annotations read as two links, the first
with the URI `https://example.com/a?b=1`, the description `Example`, and the rectangle (10, 20, 110, 40), the second
without a description. This scenario is tested by `PdfPage_AddLinkAnnotation_Uri_WritesLinkAndAppendsToAnnots`.

**PdfPage_AddLinkAnnotation_QuadPointsAndExistingAnnots_Appended** (boundary): a page whose `/Annots` is an indirect
empty array gets a link with two quadrilaterals; the reference is appended to the indirect array, `/QuadPoints` holds 16
numbers, and the bounds of the two areas read back unchanged. This scenario is tested by
`PdfPage_AddLinkAnnotation_QuadPointsAndExistingAnnots_Appended`.

**PdfPage_AddLinkAnnotation_PageDestination_WritesDestinationAndRefusesInvalid** (error path): a link to the second page
at (12, 700) reads back as a go-to action with page index 1, kind `XYZ`, and that left and top, and a link without
coordinates as kind `Fit`; the two annotations are different objects. A page of another document, a null page, a NaN
left, an infinite top, a null URI, an empty URI, and a URI with a non-ASCII character are refused with the documented
exceptions. This scenario is tested by `PdfPage_AddLinkAnnotation_PageDestination_WritesDestinationAndRefusesInvalid`.

**PdfPage_AddLinkAnnotation_NamedDestination_WritesGoToActionWithNameString**: a plain link and one with a description,
a non-ASCII name, and quad points are added next to a URI link; the plain link has the `GoTo` action with the name as a
string, the `Link` subtype, the print flag, three border zeros, and no description, and the three annotations are in the
page's `/Annots` in order. After saving and reopening, the described link reads back as a go-to action whose destination
has the name `Café`, with the description and one quadrilateral, and the URI link is still a URI action. An empty and a
null name are refused. This scenario is tested by
`PdfPage_AddLinkAnnotation_NamedDestination_WritesGoToActionWithNameString`.

**PdfPage_AddTextAnnotation_AllOptions_RoundTripsThroughTypedReader**: a `Comment` note with an accented text, author,
subject, creation and modification dates (with non-zero offsets), name, color, opacity 0.5, and open state is added and
read back from the returned object and from a reopened document: the same text, author, subject, dates, name, icon, open
state, the flags print, no zoom, and no rotate, no reply, state, or popup; `/C` is the three color components, `/CA` is
0.5, and `/P` is the page. This scenario is tested by
`PdfPage_AddTextAnnotation_AllOptions_RoundTripsThroughTypedReader`.

**PdfPage_AddTextAnnotation_Defaults_UseNowGeneratedNameAndYellow**: two notes without options: the creation date is
within seconds of the call and equals the modification date, the names are generated and differ, the icon is `Note`,
closed, `/C` is yellow, and no `/CA` is written. This scenario is tested by
`PdfPage_AddTextAnnotation_Defaults_UseNowGeneratedNameAndYellow`.

**PdfPage_AddTextAnnotation_Appearance_IsFormWithParseableIcon**: notes with the icons `Note`, `Comment`, and `Help`
have a normal appearance that is a form with the rectangle as its box, not a fallback; the content parser reads it; the
`Note` icon with opacity 0.8 sets a graphics state and the `Comment` icon has a closed path and a different number of
operators; `Help` draws the same as `Note`. This scenario is tested by
`PdfPage_AddTextAnnotation_Appearance_IsFormWithParseableIcon`.

**PdfPage_AddTextAnnotation_Reply_RoundTripsInReplyToAndReplyType**: a note, a reply, and a free text annotation grouped
with the note: the returned reply refers to the note object, the reopened ones to the note, with the reply types `R` and
`Group`, and the note lists both as replies in order. This scenario is tested by
`PdfPage_AddTextAnnotation_Reply_RoundTripsInReplyToAndReplyType`.

**PdfPage_AddTextAnnotation_InvalidReplyTarget_Throws** (error path): an annotation of another page, an annotation read
without an object identity, and a group without a target throw `ArgumentException`, leaving the first page with its one
annotation and the document unchanged. This scenario is tested by
`PdfPage_AddTextAnnotation_InvalidReplyTarget_Throws`.

**PdfPage_AddTextAnnotation_ReplyTargetOfOtherDocument_Throws** (error path): an annotation of another document whose
object identifier equals that of an annotation of the page is refused with `ArgumentException` (object numbers are
scoped to a document), the page and the document are unchanged, and a reply to the page's own annotation is written.
This scenario is tested by `PdfPage_AddTextAnnotation_ReplyTargetOfOtherDocument_Throws`.

**PdfPage_AddTextAnnotation_StateReplies_RoundTripThroughGetReviewState**: a comment gets four state changes (Accepted
and Completed of the Review model at later days, Marked, and an earlier Rejected added last): the state changes are
hidden and printable with their state and model, and `GetReviewState` of the comment reads back `Completed` by the
author of the latest, a marked state by the author of the marked change, and four replies; an annotation without replies
has no state. This scenario is tested by `PdfPage_AddTextAnnotation_StateReplies_RoundTripThroughGetReviewState`.

**PdfPage_AddTextAnnotation_InvalidState_Throws** (error path): a state without a target, an unknown state, a `Marked`
state in the `Review` model, a state in an unknown model, and a model without a state throw `ArgumentException`; the
state `Unmarked` takes the `Marked` model; only the target and the valid change were added. This scenario is tested by
`PdfPage_AddTextAnnotation_InvalidState_Throws`.

**PdfPage_AddTextAnnotation_Popup_RoundTripsParentLink**: an open note with a popup at the default place (right of the
note, top aligned, 200 by 100), a highlight with a popup at a given rectangle, and a note without one: five annotations
in `/Annots` (parent, popup, parent, popup, plain); each popup has its parent, the open state, and its rectangle, and
the parents link to the popups, in the returned objects and after reopening. This scenario is tested by
`PdfPage_AddTextAnnotation_Popup_RoundTripsParentLink`.

**PdfPage_AddFreeTextAnnotation_AllOptions_RoundTripsThroughTypedReader**: free text in Times with size 10.5, red text,
centered, a border of 2, a gray background, author, and creation date reads back with the text, author, date,
justification, the default appearance `/F1 10.5 Tf 1 0 0 rg`, intent `FreeText`, and the print flag; `/C` is the gray
and `/BS` has the width. This scenario is tested by
`PdfPage_AddFreeTextAnnotation_AllOptions_RoundTripsThroughTypedReader`.

**PdfPage_AddFreeTextAnnotation_Defaults_WriteGrayAppearanceString**: an empty text with the default options gives the
default appearance `/F1 12 Tf 0 g`, left justification, and no color entry. This scenario is tested by
`PdfPage_AddFreeTextAnnotation_Defaults_WriteGrayAppearanceString`.

**PdfPage_AddFreeTextAnnotation_Appearance_ShowsWrappedTextInEmbeddedFont**: free text with CMYK text, an RGB
background, and opacity 0.9 in an embedded font: the default appearance is `/F1 12 Tf 0 0 0 1 k`; the text extractor
with annotation appearances finds `Alpha`, `epsilon`, and `Zeta`; the content has a clip, a rectangle, and at least
three shown lines. This scenario is tested by `PdfPage_AddFreeTextAnnotation_Appearance_ShowsWrappedTextInEmbeddedFont`.

**PdfPage_AddTextMarkupAnnotation_EachKind_RoundTripsQuadPointsAndAppearance**: for each of the four kinds, two lines
and a rotated run: the returned and the reread annotations have the subtype, text, author, subject, date, the print
flag, three quadrilaterals with the same bounds, the bounds as the rectangle, the corner of the rotated one, the default
color, and an appearance whose box is the rectangle, with a fill and a graphics state only for the highlight, strokes
for the other kinds, and many line segments only for the squiggly underline. This scenario is tested by
`PdfPage_AddTextMarkupAnnotation_EachKind_RoundTripsQuadPointsAndAppearance`.

**PdfPage_AddHighlightAnnotation_Appearance_UsesMultiplyBlendAndOpacity**: a highlight with opacity 0.4 and a green
color has a graphics state with the blend mode `Multiply` and `ca` and `CA` of 0.4, `/CA` 0.4 and the color in the
annotation; an underline with opacity 0.4 has a graphics state without a blend mode. This scenario is tested by
`PdfPage_AddHighlightAnnotation_Appearance_UsesMultiplyBlendAndOpacity`.

**PdfPage_AddAnnotation_InvalidArguments_Throw** (error path): a null and an empty list of quadrilaterals, a rectangle
without a height, a null free text, an opacity of 1.5 and NaN, an undefined reply type and justification, a null markup,
font, and icon, an empty icon, a zero and infinite font size, and a negative border width throw the documented
exceptions, and the page has no annotations. This scenario is tested by `PdfPage_AddAnnotation_InvalidArguments_Throw`.

**PdfPage_AddTextAnnotation_ExistingAnnots_AppendsInOrder** (boundary): a page with an indirect empty `/Annots` array
and a link gains a note and a highlight in that array; the positions returned are 1 and 2 and the reread annotations are
a link, a note, and a text markup in order. This scenario is tested by
`PdfPage_AddTextAnnotation_ExistingAnnots_AppendsInOrder`.

**PdfPage_AddTextAnnotation_IncrementalSave_AppendsRevisionWithAnnotations**: in a saved document with one note, a popup
reply, a highlight, and free text are added and the document is saved incrementally: the bytes start with the original,
there are two revisions, five annotations are read (the note, the reply with its popup after it, the highlight, and the
free text), the reply refers to the note, every annotation but the popup has an appearance, and the free text and the
highlight appearances hold a shown line and a fill. This scenario is tested by
`PdfPage_AddTextAnnotation_IncrementalSave_AppendsRevisionWithAnnotations`.

**PdfPage_AddAnnotation_TaggedDocument_PassesPdfUaChecker**: a tagged PDF/UA page with a paragraph in an embedded font
gets a note with a popup, a hidden state change, free text in the embedded font, and the four text markups, each added
to an `Annot` element; the saved document has eight annotations and the PDF/UA checker reports nothing. This scenario is
tested by `PdfPage_AddAnnotation_TaggedDocument_PassesPdfUaChecker`.

**PdfPage_AddAnnotation_UntaggedAnnotation_IsReportedByPdfUaChecker** (error path): a note without text that is in the
structure and a highlight that is not: the checker reports the missing description and the annotation outside the
structure. This scenario is tested by `PdfPage_AddAnnotation_UntaggedAnnotation_IsReportedByPdfUaChecker`.

**PdfPage_AddAnnotation_PdfADocument_PassesPdfAChecker**: a PDF/A-3b document with a note, a reply, free text, a
highlight, and a squiggly underline: with an embedded font in the free text the checker reports nothing and every
annotation but the popup has the print flag, no hidden flag, and an appearance; with a standard font the checker reports
a font that is not embedded. This scenario is tested by `PdfPage_AddAnnotation_PdfADocument_PassesPdfAChecker`.

**PdfPage_Label_DocumentLabels_FromDocumentOrDecimal**: a page constructed without a document has the decimal page
number as its label; the pages of a document with Roman labels from the first page and prefixed decimal labels from the
second are labeled `i`, `p1`, and `p2`; the pages of a document without labels are `1` and `2`; and a page removed from
its document has its decimal page number again. This scenario is tested by
`PdfPage_Label_DocumentLabels_FromDocumentOrDecimal`.
