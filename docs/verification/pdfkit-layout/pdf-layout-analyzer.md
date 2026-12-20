## PdfLayoutAnalyzer

### Verification Approach

`PdfLayoutAnalyzer` is verified with unit tests in `PdfLayoutAnalyzerTests.cs` (and, for the continuation of paragraphs
across column and page breaks, in `BlockContinuationTests.cs`) through its public methods. Documents
(untagged, tagged with the adapted structure builder, rotated, multi-page) are built with the PdfKitCore document and
content API, saved, and reopened; the analyzer runs on them with its documented dependencies (PdfKitCore extraction and
structure reading, the StructureLayout unit, and the geometric units). Nothing is mocked.

### Test Environment

N/A - standard test environment; the documents are built in memory.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Each page's path follows the mode, the tree, the page's verdict, and the coverage threshold of the reading options.
- Requested pages are analyzed in the requested order on both paths, and one page on its own.
- Text extraction options and the image option apply; headers and footers are found across pages and not on a page
  alone; the letter, extraction, and item limits are reported.
- The page and document results report their documented values and text.
- Caller-extracted letters are analyzed by geometry with artifacts and the letter limit.
- The default options are the documented ones, and invalid arguments and options are rejected naming them.
- Pages and the document report the issues of their extraction, the structure tree's issues attributed to the page that
  has the element (the others once, at the document level, first), the unmapped glyph count with one issue per font,
  and a limit issue that explains every truncation and an approximate reading order.
- A cancelled token, given before or during the analysis, stops every analysis method with
  `OperationCanceledException`, before any work when it is already cancelled.
- The hidden text option keeps, marks, or excludes hidden text on both paths and for caller letters, counts it, and
  reports it by an issue only when marking or excluding.
- The annotation kinds option reports the selected annotations' text as separate items on both paths and for caller
  letters, leaves the body, the structure verdict, and the results unchanged, merges its issues into the page's, and by
  default reads no annotation.
- Regions are reported next to the items (the option, on by default, switches them off); tagged regions, and every page
  with the default region detection, change none of the page's items, whereas geometric regions (opt-in through
  `RegionDetection`) rebuild the blocks of their cells and list items and make the blocks of a region consecutive. The
  words and text under a region or an annotation follow the overlap rule of the words' letters, in
  reading order, with the body first and then the decorations, exactly for rotated text, regions, and pages.
- Mark splits a word where visible letters meet hidden ones on the geometry path as on the others.
- Private use letters are counted per page and document and reported once per font on every path, leaving the text
  unchanged; replacement text reaches the layout's text only when both the word and the text extraction options apply
  it.
- Each page reports its content kind: text, the invisible text layer of a scan (at least half of the letters seen are
  invisible, the rule of the hidden text issue, whatever the handling), a page-sized image without text, or empty, and
  whether it is probably scanned; the issue is still reported.
- The two parts of a paragraph cut by a column or page break are linked both ways with their page indexes (by the
  structure element when tagged, otherwise by an open end and a lowercase start of body-sized, alike blocks), pages
  that are not neighbors and a page analyzed alone are not linked, and a closed end, a capital start, a different size,
  and two different elements are not.
- Blocks of geometry pages get an inferred heading level with the source font statistics when they are short,
  standalone, and either clearly larger than the body text or a bold line introducing text, ranked by size over all
  analyzed pages; page numbers, footers, table cells, captions, list items, paragraphs, and sentences get none, the
  structure's levels are never changed, and the switch turns the inference off.

### Test Scenarios

**PdfLayoutAnalyzer_Analyze_InvalidArguments_Throws**: null documents, pages, letter lists, letters, and images throw
`ArgumentNullException`; null step options name the option; a zero letter limit, an undefined mode, a zero tolerance,
and a NaN figure ratio throw `ArgumentOutOfRangeException` naming the option; an out-of-range or repeated page index
names `PageIndexes`; an invalid page index of `AnalyzePage` throws. This scenario is tested by
`PdfLayoutAnalyzer_Analyze_InvalidArguments_Throws`.

**PdfLayoutAnalyzer_Analyze_DisposedDocument_ThrowsObjectDisposed**: a disposed document throws
`ObjectDisposedException`. This scenario is tested by `PdfLayoutAnalyzer_Analyze_DisposedDocument_ThrowsObjectDisposed`.

**PdfLayoutAnalyzer_Analyze_PathSelection_PerPageVerdict**: a fully tagged page uses the structure and a half-tagged
page geometry (coverage 0.5); with a minimum coverage of 0.4 both use the structure, the second listing its tagged and
missed text; in geometry mode both use geometry without coverage, and the document still reports tagging. This
scenario is tested by `PdfLayoutAnalyzer_Analyze_PathSelection_PerPageVerdict`.

**PdfLayoutAnalyzer_Analyze_PageIndexes_SubsetInRequestedOrder**: pages 2 and 0 of a tagged document are analyzed in
that order from the structure and by geometry, and page 1 alone from the structure, ignoring the page list of the
options. This scenario is tested by `PdfLayoutAnalyzer_Analyze_PageIndexes_SubsetInRequestedOrder`.

**PdfLayoutAnalyzer_Analyze_Extraction_TextOptionsAndImages**: invisible text is analyzed by default and left out with
`IncludeInvisibleText = false`; the image is a figure by default and absent with `IncludeImages = false`. This scenario
is tested by `PdfLayoutAnalyzer_Analyze_Extraction_TextOptionsAndImages`.

**PdfLayoutAnalyzer_Analyze_HeadersFooters_AcrossGeometricPages**: a header repeated on three pages is a header
decoration of each page and not in the body; the same page analyzed alone keeps it as a block. This scenario is tested
by `PdfLayoutAnalyzer_Analyze_HeadersFooters_AcrossGeometricPages`.

**PdfLayoutAnalyzer_Analyze_FigureBetweenBlocks_InterleavedSequenceAndApproximateFlag**: two blocks with an image drawn
last that fits between them give the sequence block, figure, block with reading indexes 0 to 2 and an exact order; an
item limit of 2 keeps all three items and flags the order approximate. This scenario is tested by
`PdfLayoutAnalyzer_Analyze_FigureBetweenBlocks_InterleavedSequenceAndApproximateFlag`.

**PdfLayoutAnalyzer_Analyze_Limits_TruncatedAndApproximate**: a 5-letter limit keeps "first" and flags truncation; a
text length limit of 3 flags truncation; an item limit of 2 flags an approximate order that still reads the blocks top
to bottom; the defaults flag nothing. This scenario is tested by
`PdfLayoutAnalyzer_Analyze_Limits_TruncatedAndApproximate`.

**PdfLayoutAnalyzer_Analyze_Result_PropertiesAndText**: a page rotated by 90 degrees reports its display size 792 by
612, a 10-point body size for the page and the document, blocks and figures filtered from the items, page and document
text with and without line breaks, and its description; an empty page has no items, no body size, and no text. This
scenario is tested by `PdfLayoutAnalyzer_Analyze_Result_PropertiesAndText`.

**PdfLayoutPage_ContentKind_TextAndEmptyPages_TextOrEmpty**: a page of visible text with a figure is `Text`, a blank
page and a page with only a small image are `Empty`, and none is probably scanned. This scenario is tested by
`PdfLayoutPage_ContentKind_TextAndEmptyPages_TextOrEmpty`.

**PdfLayoutPage_ContentKind_PageSizedImageWithoutText_ImageOnly**: a page-sized image without text is `ImageOnly` and
probably scanned although it is not a figure; the same page analyzed without images and a page with an image over less
than half of it are `Empty`. This scenario is tested by `PdfLayoutPage_ContentKind_PageSizedImageWithoutText_ImageOnly`.

**PdfLayoutPage_ContentKind_MostlyInvisibleLetters_OcrLayerLikeTheIssue**: a page image with invisible text is an
`OcrLayer` and probably scanned with each hidden text handling, and marking or excluding keeps the issue with the words
"likely an OCR text layer"; a page of visible text with a few invisible letters is `Text`, and its issue does not call
the hidden letters a text layer. This scenario is tested by
`PdfLayoutPage_ContentKind_MostlyInvisibleLetters_OcrLayerLikeTheIssue`.

**PdfLayoutPage_ContentKind_ExcludedAndDroppedInvisibleText_ConsistentKinds**: with the hidden letters excluded from the
layout (no block) the page is still an `OcrLayer`; with the invisible text dropped by the extraction it is `ImageOnly`;
letters and images a caller extracted give an `OcrLayer`. This scenario is tested by
`PdfLayoutPage_ContentKind_ExcludedAndDroppedInvisibleText_ConsistentKinds`.

**PageContentClassifier_IsOcrTextLayer_HalfOfLettersSeen_Boundary**: 5 of 10 and 1 of 1 invisible letters are a text
layer, 4 of 10 and 0 of 0 are not. This scenario is tested by
`PageContentClassifier_IsOcrTextLayer_HalfOfLettersSeen_Boundary`.

**PageContentClassifier_Coverage_LargestClippedDrawnVisibleImage**: a quarter-page image, a half-page image hanging over
the left edge by half, and a page-sized image give coverage 1 together and 0.25 for the first two; no image and a page
without width give 0. This scenario is tested by `PageContentClassifier_Coverage_LargestClippedDrawnVisibleImage`.

**PdfLayoutAnalyzer_Analyze_PrivateUseLetters_CountAndIssue**: a page with three letters of a symbol font mapped to
U+F0B7 and ordinary text has a page and a document count of 3, one `PrivateUseCharacters` issue of severity information
with count 3, the character still in the page text, and no unmapped glyph; a page without such letters has no count and
no issue. This scenario is tested by `PdfLayoutAnalyzer_Analyze_PrivateUseLetters_CountAndIssue`.

**PdfLayoutAnalyzer_AnalyzeLetters_PrivateUseLetters_CountAndIssue**: letters a caller extracted from a page with two
private use letters and one inside a replacement text count 2 (one issue with count 2) when replacement text is applied
and 3 (one issue with count 3) when the text options do not apply it. This scenario is tested by
`PdfLayoutAnalyzer_AnalyzeLetters_PrivateUseLetters_CountAndIssue`.

**PdfLayoutAnalyzer_Analyze_ActualText_AppliedUnlessTextOptionIsOff**: a span with the replacement text "xy" around
the glyphs "ab" gives the word, the block, and the document text "xy" by default and "ab" when `Text.ApplyActualText` is
false. This scenario is tested by
`PdfLayoutAnalyzer_Analyze_ActualText_AppliedUnlessTextOptionIsOff`.

**BlockContinuation_Link_ParagraphAcrossPageBreak_PartsLinked**: a paragraph that ends without punctuation on page 1 and
its lowercase rest on page 2 are linked both ways (`NextPart`, `PreviousPart`, the two flags, the page indexes) when the
pages are analyzed together, and the page analyzed alone is not linked. This scenario is tested by
`BlockContinuation_Link_ParagraphAcrossPageBreak_PartsLinked`.

**BlockContinuation_Link_PageIndexes_NeighborsOnly**: pages 1 and 0 requested in that order are linked, pages 0 and 2
are not. This scenario is tested by `BlockContinuation_Link_PageIndexes_NeighborsOnly`.

**BlockContinuation_Link_HyphenAndTerminalPunctuation_EndingDecides**: a part ending in a hyphen after a letter
continues into a capitalized word, while a part ending in a full stop, also one followed by a closing quotation mark,
does not continue into lowercase text. This scenario is tested by
`BlockContinuation_Link_HyphenAndTerminalPunctuation_EndingDecides`.

**BlockContinuation_Link_CapitalStartOrDifferentStyle_NotLinked**: an open end followed by a capitalized start, and an
open end followed by text of 14 points against 10, are not linked. This scenario is tested by
`BlockContinuation_Link_CapitalStartOrDifferentStyle_NotLinked`.

**BlockContinuation_Link_ColumnBreak_PartsLinkedByColumns**: in a two-column page, the left column's open end continues
in the right column's first block, and a closed end does not. This scenario is tested by
`BlockContinuation_Link_ColumnBreak_PartsLinkedByColumns`.

**BlockContinuation_Link_TaggedParagraph_StructureDecides**: one `P` element with content on two pages links its two
blocks although the text ends a sentence and the next starts with a capital; two `P` elements whose text reads on are
not linked. This scenario is tested by `BlockContinuation_Link_TaggedParagraph_StructureDecides`.

**HeadingInference_Apply_TitleSectionAndBoldHeading_RankedBySize**: a 24 point bold title, a 16 point heading, a bold
heading of the 11 point body size, and paragraphs of three lines or more give the three headings the levels 1, 2, and 3
with the source `FontStatistics`, and the paragraphs no level and the source `None`. This scenario is tested by
`HeadingInference_Apply_TitleSectionAndBoldHeading_RankedBySize`.

**HeadingInference_Apply_PageNumberFooterAndTableCell_NotHeadings**: a large page number, a large footer, and a large
short cell of a ruled table are no headings, both with the default options (the cell has other cells beside it) and with
geometric regions (the cell is an item of a table). This scenario is tested by
`HeadingInference_Apply_PageNumberFooterAndTableCell_NotHeadings`.

**HeadingInference_Apply_SeveralPages_SameLevelsOnEveryPage**: the heading styles of a second page have the levels of
the two pages together (2 and 3), while the second page analyzed alone ranks its own sizes (1 and 2). This scenario is
tested by `HeadingInference_Apply_SeveralPages_SameLevelsOnEveryPage`.

**HeadingInference_Apply_TaggedPage_StructureLevelsKept**: a small `H2` element keeps level 2 and the source
`Structure`, and a 24 point bold `P` element and a paragraph get no level. This scenario is tested by
`HeadingInference_Apply_TaggedPage_StructureLevelsKept`.

**HeadingInference_Options_InferHeadings_DefaultOnAndOff**: the option is on by default; off, no block has a level or a
source and the texts of the blocks are the same. This scenario is tested by
`HeadingInference_Options_InferHeadings_DefaultOnAndOff`.

**HeadingInference_Apply_LookalikeText_NotHeadings**: a large paragraph of more than two lines, a large line that ends a
sentence, a bullet line, a number alone, two large short blocks side by side, a body-sized regular line, and a bold
start of a paragraph are no headings. This scenario is tested by `HeadingInference_Apply_LookalikeText_NotHeadings`.

**HeadingInference_Apply_Thresholds_BoundariesHonored**: 12.5 point text (1.14 times the body) is no heading and 12.7
point text (1.15) is; a large heading over two lines is a heading and one over three lines is not; a bold line smaller
than 0.95 of the body size is not. This scenario is tested by `HeadingInference_Apply_Thresholds_BoundariesHonored`.

**HeadingInference_Apply_BoldBodyOrNothingAfter_NoBoldHeading**: on a page whose body text is bold no bold line is a
heading, and a bold line with no text after it is not. This scenario is tested by
`HeadingInference_Apply_BoldBodyOrNothingAfter_NoBoldHeading`.

**HeadingInference_AnalyzeLetters_CallerLetters_LevelsInferred**: letters a caller extracted give the levels of the
page, and none with the option off. This scenario is tested by
`HeadingInference_AnalyzeLetters_CallerLetters_LevelsInferred`.

**HeadingInference_Apply_CancelledToken_Throws**: a cancelled token throws `OperationCanceledException` from the pass
and a null page list `ArgumentNullException`. This scenario is tested by `HeadingInference_Apply_CancelledToken_Throws`.

**HeadingInference_Apply_HiddenFillerAndShortVisibleLines_NotHeadings**: a page with four short 12 point lines far apart
(none ends in a period) and 40 lines of white 4 point filler, whose hidden letters far outnumber the visible ones, has
no heading, as the same lines without the filler, on the document and on the caller letters of the page; the visible
lines are the blocks that are not hidden, and every heading source is `None`. Before the body size counted visible
letters only, the 4 point filler made the lines three times the body size and headings. This scenario is tested by
`HeadingInference_Apply_HiddenFillerAndShortVisibleLines_NotHeadings`.

**HeadingInference_Apply_HiddenFillerAndVisibleTitle_TitleStaysHeading**: with the same filler, a visible 24 point title
over a 12 point paragraph is the only heading (level 1, font statistics) and the page body size is 12. This scenario is
tested by `HeadingInference_Apply_HiddenFillerAndVisibleTitle_TitleStaysHeading`.

**HeadingInference_Apply_OnlyHiddenText_NoHeadingsAndFallbackBodySize**: a page with the filler only has hidden blocks,
no heading, and the body size of all its letters (4 points) for the page and the document, the unchanged fallback. This
scenario is tested by `HeadingInference_Apply_OnlyHiddenText_NoHeadingsAndFallbackBodySize`.

**HeadingInference_Apply_SoftMaskedFillerAndShortVisibleLines_NotHeadings** (issue 82): the page of four short 12 point
lines with 40 lines of black 4 point filler under a soft mask (undetermined visibility, not hidden, many times the
visible letters) has the body size 12 on the document and on the caller letters, no heading, as without the filler; the
filler stays as blocks that are `IsVisibilityUndetermined` and not hidden. Before the statistics left undetermined
letters out, the filler pulled the body size to 4 and the lines became headings. This scenario is tested by
`HeadingInference_Apply_SoftMaskedFillerAndShortVisibleLines_NotHeadings`.

**HeadingInference_Apply_SoftMaskedFiller_DocumentBodySizeIsVisibleSize**: for the same page the document's
`BodyFontSize` is 12. This scenario is tested by
`HeadingInference_Apply_SoftMaskedFiller_DocumentBodySizeIsVisibleSize`.

**HeadingInference_Apply_NoCertainlyVisibleLetters_FallsBackToUndeterminedThenAll** (boundary): a page of white 8 point
text (hidden) and soft-masked 4 point text has the body size 4 (the undetermined letters decide before the hidden
ones), a page of soft-masked text only has the body size 4, and neither has a heading. This scenario is tested by
`HeadingInference_Apply_NoCertainlyVisibleLetters_FallsBackToUndeterminedThenAll`.

**PdfLayoutPage_BodyFontSize_HiddenFiller_VisibleLettersOnly**: on the page with the filler, whose hidden letters are
the majority, the page body size is 12 through the document analysis and through caller letters. This scenario is tested
by `PdfLayoutPage_BodyFontSize_HiddenFiller_VisibleLettersOnly`.

**PdfLayoutDocument_BodyFontSize_HiddenFillerOnOnePage_VisibleLettersOnly**: a document of the page with the filler and
the page without it, and one of the page with the filler alone, have the body size 12. This scenario is tested by
`PdfLayoutDocument_BodyFontSize_HiddenFillerOnOnePage_VisibleLettersOnly`.

**PdfLayoutPage_BodyFontSize_OnlyHiddenLetters_FallsBackToAllLetters**: a page of hidden filler only has the body size
4, alone and as the only page of a document; joined with a visible page the document has the visible size 12. This
scenario is tested by `PdfLayoutPage_BodyFontSize_OnlyHiddenLetters_FallsBackToAllLetters`.

**FigureDetector_BodySize_HiddenFiller_VisibleLettersOnly**: the figure detection's body size is 12 for the blocks of
the page with the filler, 4 for the blocks of the filler alone, and the default 10 for no block. This scenario is tested
by `FigureDetector_BodySize_HiddenFiller_VisibleLettersOnly`.

**PdfLayoutBlock_Font_MixedBlock_AllLettersAndVisibleFontSeparate**: a block of 12 point visible text followed by a
longer hidden 11 point white run has the public `Font` size 11 (all letters), the internal visible statistics of size 12
with fewer letters, and the page body size 12. This scenario is tested by
`PdfLayoutBlock_Font_MixedBlock_AllLettersAndVisibleFontSeparate`.

**PdfLayoutAnalyzer_AnalyzeLetters_CallerLetters_GeometryWithArtifacts**: caller letters give the geometry path with
the footer artifact as a decoration and no figure without images, one figure with images, and with a 6-letter limit
and artifacts not honored the text "Caller", truncated, without decorations. This scenario is tested by
`PdfLayoutAnalyzer_AnalyzeLetters_CallerLetters_GeometryWithArtifacts`.

**PdfLayoutAnalyzer_Options_Defaults_Documented**: the default options are automatic mode, all pages, images
included, artifacts honored, 250 000 letters, no text or reading options, and each step's default options. This
scenario is tested by `PdfLayoutAnalyzer_Options_Defaults_Documented`.

Some scenarios use hand-written one-page documents (`RawPdfFile`) because the PdfKitCore writer would not produce their
defects; the cancellation scenarios use `CancelOnReadList`, a read-only list that cancels a token source when its N-th
element is read, so that cancellation happens in the middle of the analysis without any timing.

**PdfLayoutAnalyzer_Analyze_MalformedContent_PageAndDocumentIssues**: a page with text, an unknown operator at operation
5, a `Td` with a name operand, and a stray parenthesis is laid out by geometry with its text intact; its issues hold the
unknown operator once (the image pass does not repeat it) as a content operation warning with page index 0 and the
operation index, the operand mismatch, and a content syntax warning; the document's issues equal the page's, with no
document-level issue. This scenario is tested by `PdfLayoutAnalyzer_Analyze_MalformedContent_PageAndDocumentIssues`.

**PdfLayoutAnalyzer_Analyze_TaggedPage_IssuesAndStructureIssuesOnPage**: a tagged page whose structure has an element
with content and no type (object 7) and an empty element with no type (object 8), and whose content has an unknown
operator, is laid out from the structure; the page has the content issue and the structure defect of object 7 (page 0,
original kind `MissingType`), the document has the defect of object 8 once, first, without a page, and no page issue
names object 8. This scenario is tested by `PdfLayoutAnalyzer_Analyze_TaggedPage_IssuesAndStructureIssuesOnPage`.

**PdfLayoutAnalyzer_Analyze_GeometryMode_TreeIssuesAreDocumentLevel**: the same kind of tree issue in geometry mode is
the document's alone and the page has no issue. This scenario is tested by
`PdfLayoutAnalyzer_Analyze_GeometryMode_TreeIssuesAreDocumentLevel`.

**PdfLayoutAnalyzer_Analyze_BrokenFont_WarningOnLayoutPage**: a font whose widths are names gives font defect warnings
on the page that name the font resource and base font, and the document lists the same ones. This scenario is tested by
`PdfLayoutAnalyzer_Analyze_BrokenFont_WarningOnLayoutPage`.

**PdfLayoutAnalyzer_Analyze_MaxLetters_LimitIssueExplainsTruncation**: with a letter limit of 5, a geometric and a
tagged page with 11 letters are truncated and each has exactly one limit issue that names `MaxLetters`, the value 5,
severity error, and page 0; without the limit there is neither truncation nor limit issue. This scenario is tested by
`PdfLayoutAnalyzer_Analyze_MaxLetters_LimitIssueExplainsTruncation`.

**PdfLayoutAnalyzer_Analyze_LetterLimit_GlyphDiagnosticsCoverAnalyzedLettersOnly**: three known glyphs followed by three
unmapped ones give no unmapped count or issue with a limit of 3 and a count and issue of 1 with a limit of 4; a tagged
page with a visible and an invisible paragraph, analyzed by geometry and by structure with Mark, gives no hidden count,
reason count, hidden-text issue, or OCR layer content kind with a limit of 13 (the visible letters) and a count, reason
count, and issue of 7 with a limit of 20. This scenario is tested by
`PdfLayoutAnalyzer_Analyze_LetterLimit_GlyphDiagnosticsCoverAnalyzedLettersOnly`.

**PdfLayoutAnalyzer_Analyze_MaxTextLength_LimitIssueFromExtraction**: a text length limit of 5 truncates the page and
the document, and PdfKitCore's limit issue naming `MaxTextLength` and 5 is on the page and in the document. This
scenario is tested by `PdfLayoutAnalyzer_Analyze_MaxTextLength_LimitIssueFromExtraction`.

**PdfLayoutAnalyzer_Analyze_GraphLimit_ApproximateOrderIssue**: four separate blocks with a graph limit of 2 give an
approximate, not truncated page whose only issue is a limit issue of severity information that names `MaxGraphItems`
and 2; the default limit gives an exact order and no issue. This scenario is tested by
`PdfLayoutAnalyzer_Analyze_GraphLimit_ApproximateOrderIssue`.

**PdfLayoutAnalyzer_Analyze_CidFontWithoutToUnicode_UnmappedCountAndIssue**: a known glyph, three glyphs of an
Identity-H font without ToUnicode, and a known glyph give page and document counts of 3 and one issue with count 3, font
name, and the message `font F2 (CidFont): 3 glyphs had no Unicode mapping (CID font without ToUnicode)`. This scenario
is tested by `PdfLayoutAnalyzer_Analyze_CidFontWithoutToUnicode_UnmappedCountAndIssue`.

**PdfLayoutAnalyzer_AnalyzeLetters_UnmappedLetters_CountAndIssuePerFont**: caller letters with three unmapped glyphs
give the count 3 and one issue for the font (and none for the content defect, which the analysis of letters cannot see);
letters whose text an `/ActualText` span supplies give 0 with replacement text applied and 3 when it is not applied.
This scenario is tested by `PdfLayoutAnalyzer_AnalyzeLetters_UnmappedLetters_CountAndIssuePerFont`.

**PdfLayoutAnalyzer_AnalyzeLetters_MaxLetters_LimitIssue**: 11 caller letters with a limit of 5 give a truncated page
whose only issue is the limit issue. This scenario is tested by
`PdfLayoutAnalyzer_AnalyzeLetters_MaxLetters_LimitIssue`.

**PdfLayoutDocument_Issues_DocumentLevelFirstThenPagesInOrder**: a document built from two pages with issues and
statistics and one document-level issue lists the document issue, then the first page's issue, then the second
page's two, and sums the statistics (the unmapped, private use, and hidden counts, and the count per hidden reason, here
7, 3, and 5 with 3 and 4 for two reasons) with the page statistics of a page without any being the empty statistics;
without a document issue the list is the pages' issues. This scenario is tested by
`PdfLayoutDocument_Issues_DocumentLevelFirstThenPagesInOrder`.

**PdfLayoutAnalyzer_Analyze_PreCancelledToken_Throws**: with a cancelled token every method (document, page, and
letters, with and without options) throws `OperationCanceledException`, argument validation still comes first, and the
document analyzes normally afterwards. This scenario is tested by `PdfLayoutAnalyzer_Analyze_PreCancelledToken_Throws`.

**PdfLayoutAnalyzer_Analyze_TokenCancelledDuringAnalysis_Throws**: a list of letters that cancels a source at its third
read, and a page list that cancels one at its first read, make the analysis of letters and of the document throw
`OperationCanceledException` instead of completing. This scenario is tested by
`PdfLayoutAnalyzer_Analyze_TokenCancelledDuringAnalysis_Throws`.

**PdfLayoutAnalyzer_Analyze_HiddenTextDefault_IncludedAndCountedWithoutIssue**: a page with a visible line and an
invisible line is read with both lines by default and with `Include`, with no hidden text issue and equal issues; the
page and document count 19 hidden glyphs, the page counts 19 for the invisible render mode only, the second block is
hidden and entirely hidden with 19 hidden letters and that reason, and the words of the page are hidden or not. This
scenario is tested by `PdfLayoutAnalyzer_Analyze_HiddenTextDefault_IncludedAndCountedWithoutIssue`.

**PdfLayoutAnalyzer_Analyze_HiddenTextMarkAndExclude_FlagOrRemoveWithIssue**: with `Mark` both blocks are kept, the
words "Secret" and "instructions" are hidden with the invisible render mode reason, and one warning of kind hidden text
says "page 1 contains 19 invisible characters (likely an OCR text layer)" with count 19, also listed by the document;
with `Exclude` the text is "Visible words", 19 glyphs are still counted, and the issue ends with "; they were
excluded". This scenario is tested by `PdfLayoutAnalyzer_Analyze_HiddenTextMarkAndExclude_FlagOrRemoveWithIssue`.

**PdfLayoutAnalyzer_Analyze_HiddenTextOnStructurePath_MarkedAndExcluded**: a tagged page with a hidden second paragraph
is laid out from its structure; by default both paragraphs are read and counted without an issue; `Mark` flags the
second block and reports the issue through the logical page; `Exclude` removes the text, also with caller-supplied
content options. This scenario is tested by `PdfLayoutAnalyzer_Analyze_HiddenTextOnStructurePath_MarkedAndExcluded`.

**PdfLayoutAnalyzer_Analyze_OptionalContentLayer_HiddenByDefaultVisibleByContext**: text in a layer that is off by
default is read and counted with the reason hidden optional content by default, left out with `Exclude`, and read and
not counted when the layout's optional content context is an alternate configuration that turns the layer on. This
scenario is tested by `PdfLayoutAnalyzer_Analyze_OptionalContentLayer_HiddenByDefaultVisibleByContext`.

**PdfLayoutAnalyzer_Analyze_HiddenTextOptions_FollowTextOptionsAndValidate**: the text options' `Exclude` excludes the
hidden text, `Mark` keeps it, and an undefined handling throws `ArgumentOutOfRangeException` from the text options. This
scenario is tested by `PdfLayoutAnalyzer_Analyze_HiddenTextOptions_FollowTextOptionsAndValidate`.

**PdfLayoutPage_BodyFontSize_UndeterminedBody_NotCountedUnlessNothingElse**: a page whose 12 point body is all of
undetermined visibility (an unknown blend mode) and a certainly visible 24 point heading has the body size 24 and no
heading inferred, because letters of undetermined visibility do not count while a letter is certainly visible; the same
body alone has the body size 12 (the fallback to the undetermined letters). This scenario is tested by
`PdfLayoutPage_BodyFontSize_UndeterminedBody_NotCountedUnlessNothingElse`.

**PdfLayoutBlock_IsVisibilityUndetermined_UndeterminedLetter_FlaggedNotHidden**: a block with one letter of undetermined
visibility is `IsVisibilityUndetermined` and not `IsHidden`, has no hidden letter, and a block of visible letters is
neither. This scenario is tested by `PdfLayoutBlock_IsVisibilityUndetermined_UndeterminedLetter_FlaggedNotHidden`.

**PdfLayoutAnalyzer_AnalyzeLetters_CallerLetters_UndeterminedCountedAndKept**: caller letters with undetermined
reasons are counted in the page's `UndeterminedGlyphCount` and reason counts, kept under every handling (also
`Exclude`), and not named by the hidden text issue. This scenario is tested by
`PdfLayoutAnalyzer_AnalyzeLetters_CallerLetters_UndeterminedCountedAndKept`.

**PdfLayoutAnalyzer_AnalyzeLetters_LetterLimit_UndeterminedRecountedOverKeptLetters** (boundary): with a letter limit
that cuts some letters of undetermined visibility, the undetermined counts are those of the kept letters only, also with
`Exclude`. This scenario is tested by
`PdfLayoutAnalyzer_AnalyzeLetters_LetterLimit_UndeterminedRecountedOverKeptLetters`.

**PdfLayoutAnalyzer_AnalyzeLetters_HiddenLetters_CountedMarkedAndExcluded**: the extracted letters of a page with an
invisible line give, by handling, the full text with the count and no issue (`Include`), the full text with a flagged
block and the issue with the context entry `Mark` (`Mark`), and the visible text with the issue ending "; they were
excluded" (`Exclude`). This scenario is tested by
`PdfLayoutAnalyzer_AnalyzeLetters_HiddenLetters_CountedMarkedAndExcluded`.

**PdfLayoutAnalyzer_AnalyzeLetters_FewHiddenLetters_ReasonsInMessage**: one invisible letter after a long visible line
gives the message "page 1 contains 1 hidden character (invisible render mode: 1)" (no OCR wording, singular). This
scenario is tested by `PdfLayoutAnalyzer_AnalyzeLetters_FewHiddenLetters_ReasonsInMessage`.

**PdfLayoutAnalyzer_Options_Defaults_Documented**: the default `Text` is null (so the default `Text.HiddenText` is
`Include`, the default optional content context is null, and the default `AnnotationAppearances` is `None`), with the
other documented defaults. This scenario is tested by `PdfLayoutAnalyzer_Options_Defaults_Documented`.

**PdfLayoutAnalyzer_AnnotationAppearances_DefaultNone_Unchanged**: a page with a filled text field, analyzed with the
default options and with `None` given, equals the same page content without the annotation in its text, item kinds and
bounds, decoration count, issues, truncation, unmapped and hidden counts, source, body size, and coverage, and has no
annotation text. This scenario is tested by `PdfLayoutAnalyzer_AnnotationAppearances_DefaultNone_Unchanged`.

**PdfLayoutAnalyzer_AnnotationAppearances_GeometryPath_WidgetText_SeparateItems**: with widgets selected the body of a
geometric page is the heading alone, and one item reports the field name, the appearance source, the text "Ada
Lovelace", the annotation index, the words, and the annotation's rectangles; no letter of the body has a source
annotation, and there are no decorations, counts, issues, or truncation. This scenario is tested by
`PdfLayoutAnalyzer_AnnotationAppearances_GeometryPath_WidgetText_SeparateItems`.

**PdfLayoutAnalyzer_AnnotationAppearances_StructurePath_TaggedPage_StaysUsableAndHasItems**: a tagged page with a filled
field stays on the structure path with the same text, coverage, and structure types with all kinds selected as without,
has the item, and is neither truncated nor given an issue. This scenario is tested by
`PdfLayoutAnalyzer_AnnotationAppearances_StructurePath_TaggedPage_StaysUsableAndHasItems`.

**PdfLayoutAnalyzer_AnalyzeLetters_SourceAnnotationLetters_Partitioned**: the letters of a page extracted with all
annotation kinds give a body of the heading only (its letter count equals the letters without a source annotation) and
one item for the field with the default options; letters without annotations give no item. This scenario is tested by
`PdfLayoutAnalyzer_AnalyzeLetters_SourceAnnotationLetters_Partitioned`.

**PdfLayoutAnalyzer_AnnotationAppearances_FormValueItem_WhenNoAppearance**: a filled field without an appearance is an
item with the form value source and no words, a field with neither value nor appearance gives no item, and the items are
in annotation order with their indexes. This scenario is tested by
`PdfLayoutAnalyzer_AnnotationAppearances_FormValueItem_WhenNoAppearance`.

**PdfLayoutAnalyzer_AnnotationAppearances_Items_WordsAndTextBuilt**: a two-line field gives the text with a line feed
and the words in order; each of the widgets, free text, and stamps kinds alone selects its own annotation, all selects
the three in order, and the body is unchanged. This scenario is tested by
`PdfLayoutAnalyzer_AnnotationAppearances_Items_WordsAndTextBuilt`.

**PdfLayoutAnalyzer_AnnotationAppearances_HiddenAnnotation_NoItem**: a field with the hidden flag gives no item and its
text is not reported. This scenario is tested by `PdfLayoutAnalyzer_AnnotationAppearances_HiddenAnnotation_NoItem`.

**PdfLayoutAnalyzer_AnnotationAppearances_IssuesMergedIntoPageIssues**: a widget with neither appearance nor value gives
the one information issue of the skipped annotations on the page, on the geometry and the structure path, with the page
index and no item; with no kind selected the page has no issue. This scenario is tested by
`PdfLayoutAnalyzer_AnnotationAppearances_IssuesMergedIntoPageIssues`.

**PdfLayoutAnalyzer_AnnotationAppearances_TextOptionsValidationAndKinds**: the text options' widgets select the widgets,
text options of another kind select the free text instead, the body is the heading either way, and an undefined flag
throws `ArgumentOutOfRangeException` from the text options. This
scenario is tested by `PdfLayoutAnalyzer_AnnotationAppearances_TextOptionsValidationAndKinds`.

**PdfLayoutAnalyzer_AnnotationAppearances_Cancellation_Throws**: a cancelled token stops an analysis that extracts
annotations with `OperationCanceledException`, and the document analyzes normally afterwards. This scenario is tested by
`PdfLayoutAnalyzer_AnnotationAppearances_Cancellation_Throws`.

**PdfLayoutAnalyzer_Options_StructuredRegions_DefaultOnOffAndGeometry**: a tagged page with a one-row table and a
paragraph reports one table region with the cells "Left" and "Right" by default; with the option off it has no regions
and the same blocks; the outermost region of a cell's block is the table and of the paragraph's block is none;
a page laid out by geometry has no regions. This scenario is tested by
`PdfLayoutAnalyzer_Options_StructuredRegions_DefaultOnOffAndGeometry`.

**PdfLayoutAnalyzer_Analyze_HiddenTextMarkOnGeometryPath_SplitsWordsAtHiddenBoundary**: "Visible" followed without a
gap by the invisible "Hidden" is two words with Mark, the first visible and the second hidden, both from the analyzer's
own extraction and from caller-extracted letters, and one word "VisibleHidden" by default. This scenario is tested by
`PdfLayoutAnalyzer_Analyze_HiddenTextMarkOnGeometryPath_SplitsWordsAtHiddenBoundary`.

**PdfLayoutPage_GetWordsIn_OverlapRules_ApplyToLettersOfWords**: regions over the first two, three, four, and five
letters of "Hello" select it by Center and HalfArea from three letters, by Any from one, and by Contained only from
five; a region off the text selects nothing. This scenario is tested by
`PdfLayoutPage_GetWordsIn_OverlapRules_ApplyToLettersOfWords`.

**PdfLayoutPage_GetWordsInAndGetTextIn_PageAndDisplayRegions_SameWordsInReadingOrder**: the display bounds of "World",
its letters' union in page space, and its quadrilateral all select it and give "World"; the whole page gives the four
words in reading order and "Hello World Next line"; two regions given in the opposite order give "World Next". This
scenario is tested by `PdfLayoutPage_GetWordsInAndGetTextIn_PageAndDisplayRegions_SameWordsInReadingOrder`.

**PdfLayoutPage_GetWordsIn_RotatedPageAndTiltedQuadrilateral_Exact**: on a page rotated 90 degrees the display bounds of
a word find it; on a page with text tilted 45 degrees the quadrilateral of the first word's letters selects it alone by
Contained while the page's box selects both words. This scenario is tested by
`PdfLayoutPage_GetWordsIn_RotatedPageAndTiltedQuadrilateral_Exact`.

**PdfLayoutPage_GetWordsIn_DecorationsAndInvalidArguments**: a footer artifact is found after the body's words, giving
"Body" and "Footer text" separated by a line feed; a null list and an undefined rule are refused. This scenario is
tested by `PdfLayoutPage_GetWordsIn_DecorationsAndInvalidArguments`.

**PdfLayoutAnnotationExtensions_MarkedAndLinkText_FromLayoutPage**: a highlight over "World" (quadrilateral in "Z"
order), a strike-out over "Next" (rectangle only), a link over "Hello", an underline whose two quadrilaterals cover
"World" and "Next" (giving "World Next" across the two lines), and a link over "line" give their words and text from the
layout page; null arguments and an undefined rule are refused. This scenario is tested by
`PdfLayoutAnnotationExtensions_MarkedAndLinkText_FromLayoutPage`.
