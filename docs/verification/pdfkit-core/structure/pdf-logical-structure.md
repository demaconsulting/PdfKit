### PdfLogicalStructure

#### Verification Approach

The `PdfLogicalStructure` unit is verified with unit tests in `Structure/PdfLogicalStructureTests.cs`. Tagged documents
are written by hand with the `TaggedTestFile` helper and opened with the *Document* subsystem; the unit reads them
through `PdfStructureTree` and `PdfStructureContent` (and so the *Extraction* subsystem), its documented dependencies.
Nothing is mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Elements come in tree order across pages, with their pages, depths, parents, and heading levels.
- Content items follow the kids' order with their kinds, values, pages, and sources.
- A single page keeps only the elements with content on it and their ancestors.
- The text rules hold, and the text length limit cuts and reports.
- Usability follows the coverage threshold per page and for the whole, needs some reference to find content when there
  are references, and never holds for a suspect tree.
- Artifacts and unreferenced content are kept only on request; invalid arguments are refused.
- A logical page exposes the extraction issues of its page and its count of glyphs without Unicode text, forms
  included; a page without problems has none.
- A cancelled token stops a read of the document or of a page with `OperationCanceledException`.

#### Test Scenarios

**PdfLogicalStructure_Read_ElementsInTreeOrderAcrossPages**: a heading on page 2 listed before a paragraph on page 1
gives `Document`, `H1`, `P`, the root text "SecondFirst", page indexes 1 and 0, and both pages. This scenario is tested
by `PdfLogicalStructure_Read_ElementsInTreeOrderAcrossPages`.

**PdfLogicalStructure_Read_ContentInKidOrder_TextImagesAnnotations**: a paragraph gives text "a", its `Span`, and text
"c"; a link gives its text and annotation (with its object reference as source); a figure gives one image item without
letters or text. This scenario is tested by `PdfLogicalStructure_Read_ContentInKidOrder_TextImagesAnnotations`.

**PdfLogicalStructure_ReadPage_PrunedToPageWithAncestors**: reading page 2 of two sections on two pages keeps the
document, the second section, and its paragraph "B", with one page. This scenario is tested by
`PdfLogicalStructure_ReadPage_PrunedToPageWithAncestors`.

**PdfLogicalStructure_GetText_ActualTextReplacesSubtreeAltNotSubstituted**: "Dr." with `/ActualText (Doctor)` and a
figure "X" with `/Alt (Chart)` give "DoctorX"; the inner span still gives "Dr.". This scenario is tested by
`PdfLogicalStructure_GetText_ActualTextReplacesSubtreeAltNotSubstituted`.

**PdfLogicalStructure_GetText_MaxTextLength_Truncated** (boundary): "Hello" with limits 3 and 0 gives "Hel" and "",
both reported as truncated; the default gives "Hello". This scenario is tested by
`PdfLogicalStructure_GetText_MaxTextLength_Truncated`.

**PdfLogicalStructure_IsUsable_CoverageThresholdPerPageAndDocument** (boundary): a fully tagged page is usable and a
page with one of three letters tagged is not; the document at 6 of 8 letters is usable only with a threshold of 0.5; a
suspect tree is never usable. This scenario is tested by
`PdfLogicalStructure_IsUsable_CoverageThresholdPerPageAndDocument`.

**PdfLogicalStructure_IsUsable_AllReferencesEmpty_NotUsable** (boundary): a page holding only a page number artifact
whose element references a missing MCID has text coverage 1 but one empty reference of one and is not usable; a fully
tagged page and a blank unreferenced page are usable, and so is the whole; a one-page document of the first page alone
has a usable tree but is not usable. This scenario is tested by
`PdfLogicalStructure_IsUsable_AllReferencesEmpty_NotUsable`.

**PdfLogicalStructure_IsUsable_TruncatedTextExtraction_NotUsable** (boundary): a fully tagged page is usable when read
with the default limits; read with a text length limit of two letters, the page and the document are flagged truncated
and are not usable, although the letters extracted are all covered. This scenario is tested by
`PdfLogicalStructure_IsUsable_TruncatedTextExtraction_NotUsable`.

**PdfLogicalStructure_Read_ArtifactsKeptOnlyWhenRequested**: the page number artifact and five loose letters are kept
only with `IncludeArtifacts`; the coverage is the same either way. This scenario is tested by
`PdfLogicalStructure_Read_ArtifactsKeptOnlyWhenRequested`.

**PdfLogicalStructure_Read_InvalidArguments_Throw** (error path): nulls, a negative text limit, coverages of 1.5 and
NaN, and a depth limit of 0 are refused. This scenario is tested by `PdfLogicalStructure_Read_InvalidArguments_Throw`.

**PdfLogicalStructure_Read_PreCancelledToken_Throws** (error path): with a token that is already cancelled, `Read` and
`ReadPage` throw `OperationCanceledException`, and with a token that is not cancelled they read the text "A". This
scenario is tested by `PdfLogicalStructure_Read_PreCancelledToken_Throws`.

**PdfLogicalStructure_Read_CancelledDuringLaterPage_Throws** (error path): a token cancelled while the second page of a
document is being read (by a predefined CMap provider that the page's CJK font asks, which cancels the token) stops
`Read` with `OperationCanceledException` after one request of the provider, so no result is returned. This scenario is
tested by `PdfLogicalStructure_Read_CancelledDuringLaterPage_Throws`.

**PdfLogicalPage_Issues_ExposesTextIssuesAndUnmappedCount**: a page that shows an unknown operator and draws a form with
two glyphs of a CID font without ToUnicode has `Statistics.UnmappedGlyphCount` 2, a `ContentOperation` issue for page 0,
and one `UnmappedGlyphs` issue with count 2 and font name `CidFont` located in a form scope; a page without problems has
`Statistics.UnmappedGlyphCount` 0 and no issues. This scenario is tested by
`PdfLogicalPage_Issues_ExposesTextIssuesAndUnmappedCount`.

**PdfLogicalPage_HiddenGlyphs_CountedWithReasons**: a page with two invisible glyphs has `Statistics.HiddenGlyphCount` 2
and a count of 2 for the reason invisible rendering mode in `Statistics.HiddenGlyphReasonCounts`; a page without hidden
text has none and an empty breakdown. This
scenario is tested by `PdfLogicalPage_HiddenGlyphs_CountedWithReasons`.
