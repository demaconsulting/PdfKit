### PdfStructureContent

#### Verification Approach

The `PdfStructureContent` unit is verified with unit tests in `Structure/PdfStructureContentTests.cs`. Tagged pages are
written by hand with the `TaggedTestFile` helper (a test font, a 1 by 1 image XObject, a form XObject, and a link
annotation available to every page), opened with the *Document* subsystem, their tree read with `PdfStructureTree`, and
their content extracted by the *Extraction* subsystem. These are the unit's documented dependencies; nothing is mocked.
The hostile fan-out is a small file whose element lists the same MCID 100,000 times, and the hostile artifacts are
2,000 artifacts sharing one 100,000-entry `/Attached` array; the tests assert results, never timing.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Page MCIDs give each element its letters and images in logical order; references to other pages are linked there.
- Form MCIDs are scoped to their form and every draw; a form without MCIDs inside a page MCID belongs to it.
- Object references link annotations, image XObjects, and forms.
- Letters, images, and annotations find their elements forward, then through the parent tree; artifacts find none.
- Artifacts are listed in content order with their properties; the innermost artifact or MCID decides.
- An artifact's attached edges are the distinct valid edges among the first 16 `/Attached` entries, however long the
  array and however many artifacts share it.
- Unreferenced content, empty references, and coverage counts are exact.
- The text rules hold, including replacement text, spans, and the length limit.
- Caller results are used as given; a fan-out of references shares one list; invalid arguments are refused.
- The issues of a linked page are those of its text, extended by the issues of the image pass that the text pass
  lacks; a cancelled token stops linking with `OperationCanceledException`.

#### Test Scenarios

**PdfStructureContent_Link_PageMcids_LettersAndImagesPerElement**: two paragraphs listed in reverse order and a figure
give "Hello", "World", "WorldHello" for the root, and the image; a reference's letters are one shared list. This
scenario is tested by `PdfStructureContent_Link_PageMcids_LettersAndImagesPerElement`.

**PdfStructureContent_Link_McrOnOtherPage_NotLinkedHere** (boundary): a paragraph with MCID 0 of two pages gives "A" on
page 1 and "B" on page 2; its page-2 reference gives nothing on page 1. This scenario is tested by
`PdfStructureContent_Link_McrOnOtherPage_NotLinkedHere`.

**PdfStructureContent_Link_FormMcr_ScopedToStream**: page MCID 0 "Page" and the form's MCID 0 "Form" are told apart;
the form drawn twice gives "FormForm"; nothing is unreferenced. This scenario is tested by
`PdfStructureContent_Link_FormMcr_ScopedToStream`.

**PdfStructureContent_Link_PageMcidAroundForm_FormContentToPageMcid**: a form without marked content drawn in page MCID
0 gives its text "Inner" to the paragraph; coverage is 1. This scenario is tested by
`PdfStructureContent_Link_PageMcidAroundForm_FormContentToPageMcid`.

**PdfStructureContent_Link_ObjrAnnotationAndImage_Linked**: a link's annotation, a figure's image, and a note's form
text are linked through object references; nothing is unreferenced or empty. This scenario is tested by
`PdfStructureContent_Link_ObjrAnnotationAndImage_Linked`.

**PdfStructureContent_FindElement_LetterImageAnnotation_ForwardThenParentTree**: a referenced letter finds its
paragraph; a letter whose MCID only the parent tree maps finds that element (and is still unreferenced); an artifact
letter finds none; the image finds its figure; an annotation without object reference finds its element through
`/StructParent`. This scenario is tested by
`PdfStructureContent_FindElement_LetterImageAnnotation_ForwardThenParentTree`.

**PdfStructureContent_Artifacts_TypeSubtypeBBoxAttached**: a `/Pagination /Header` artifact with box and `/Top`
attachment and the text "Page 1", then a bare artifact with an image and "x"; the paragraph between them is "Body". This
scenario is tested by `PdfStructureContent_Artifacts_TypeSubtypeBBoxAttached`.

**PdfStructureContent_Artifacts_InnermostOfArtifactAndMcidDecides** (boundary): "A" in an MCID, "B" in an artifact
inside it, "C" in an MCID inside an artifact give "A", the artifact "B", and "C". This scenario is tested by
`PdfStructureContent_Artifacts_InnermostOfArtifactAndMcidDecides`.

**PdfStructureContent_Artifacts_SharedHugeAttached_Bounded** (boundary): 2,000 artifacts, each with its own inline
property list naming one indirect `/Attached` array of 100,000 entries (starting `/Left /Left /Middle 7 /Top` and
ending with `/Bottom`), each give the edges `Left` and `Top` only and their text "x"; an artifact whose array lists
`/Right /Bottom /Right /Top /Left /Bottom` gives the four edges once each in that order; the tagged paragraph is still
"Body". This scenario is tested by `PdfStructureContent_Artifacts_SharedHugeAttached_Bounded`.

**PdfStructureContent_Unreferenced_LettersImagesAnnotationsAndEmptyReferences** (error path): "B" (an MCID nobody
references) and "C" (no marked content), the image, and the annotation are unreferenced; MCID 5 and an object reference
to a plain dictionary are empty, in tree order. This scenario is tested by
`PdfStructureContent_Unreferenced_LettersImagesAnnotationsAndEmptyReferences`.

**PdfStructureContent_Coverage_CountsAndRatio**: the same page counts 4 letters (1 referenced, 1 artifact, 2
unreferenced), 1 unreferenced image, 3 references (2 empty), text coverage one third; a page without text has coverage
1; coverages add. This scenario is tested by `PdfStructureContent_Coverage_CountsAndRatio`.

**PdfStructureContent_GetText_ElementAndMarkedContentActualText**: `/ActualText (Doctor)` replaces "Dr.", the span's
`/ActualText (FI)` replaces "fi" once (not when the options turn it off), the figure's `/Alt` is not substituted
("DoctorFIX"); a limit of 3 gives "Doc" and reports truncation. This scenario is tested by
`PdfStructureContent_GetText_ElementAndMarkedContentActualText`.

**PdfStructureContent_Link_CallerExtractionResults_Used**: the caller's text, images, and annotations are the content's
own, and its letters are linked. This scenario is tested by `PdfStructureContent_Link_CallerExtractionResults_Used`.

**PdfStructureContent_Link_HostileSharedMcidFanOut_ListsShared** (boundary): 100,000 references to MCID 0 share one
list, the paragraph's letters and text count it once ("Shared"), no reference is empty, and 100,000 references are
counted. This scenario is tested by `PdfStructureContent_Link_HostileSharedMcidFanOut_ListsShared`.

**PdfStructureContent_Link_InvalidArguments_Throw** (error path): null arguments, a page of another document, and a
negative text limit are refused. This scenario is tested by `PdfStructureContent_Link_InvalidArguments_Throw`.

**PdfStructureContent_Issues_PageIssuesAndCancellation** (error path): the issues of a page whose content shows text and
an unknown operator are the issues of its text, with a `ContentOperation` issue among them; with a token that is already
cancelled, `Link` throws `OperationCanceledException`. Combining the text issues with the issues of the image pass adds
only what the text pass lacks (a second limit, and a defect it never reached), not the same limit again and not a defect
it already reported. This scenario is tested by `PdfStructureContent_Issues_PageIssuesAndCancellation`.

**PdfStructureContent_Link_TextLimitStopsEarly_KeepsLaterImagePassIssues** (error path): a page whose text passes a text
limit of 2 and is followed by an unknown operator is linked; the text pass is truncated and never reaches the operator,
but the linked issues name it once and name the text limit once. This scenario is tested by
`PdfStructureContent_Link_TextLimitStopsEarly_KeepsLaterImagePassIssues`.

**PdfStructureContent_LinkExtracted_CancelledToken_ThrowsInLinkingPhases** (error path): with the extraction results
already in hand and a token that is already cancelled, the grouping of the content and the matching of the references
throw `OperationCanceledException` (the internal entry point that takes a token with extracted results), and a live
token links the same results. This scenario is tested by
`PdfStructureContent_LinkExtracted_CancelledToken_ThrowsInLinkingPhases`.
