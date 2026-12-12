### PdfAnnotation

#### Verification Approach

The `PdfAnnotation` unit is verified with unit tests in `Document/PdfAnnotationTests.cs`. Annotations are written as
low-level objects (with the `AnnotationTestFile` helper) into pages of a document created with `PdfDocument.Create`,
which supplies the resolver, the page geometry, and the destination lookups; nothing is mocked, because the unit's
purpose is to interpret those real objects. Malformed entries are produced directly: values of the wrong type, missing
and short rectangles, references to missing objects, and an object that is a reference to itself.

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
- Malformed entries and `/Annots` values are skipped and reported in order without exceptions; a disposed document
  throws `ObjectDisposedException`.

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

**PdfAnnotation_UnknownSubtype_ExposedGenerically**: a vendor subtype and a missing subtype, written directly in
`/Annots`, are base annotations with their dictionary. This scenario is tested by
`PdfAnnotation_UnknownSubtype_ExposedGenerically`.

**PdfAnnotation_MalformedEntries_SkippedAndReported** (error path): a string, a missing object, a missing, short, and
non-numeric rectangle, and a reference cycle are skipped with ordered issues; the valid annotation keeps its index.
This scenario is tested by `PdfAnnotation_MalformedEntries_SkippedAndReported`.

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
