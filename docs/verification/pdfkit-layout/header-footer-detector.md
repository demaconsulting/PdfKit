## HeaderFooterDetector

### Verification Approach

`HeaderFooterDetector` is verified with unit tests in `HeaderFooterDetectorTests.cs`. Decorations are tested on blocks
segmented by the BlockSegmenter unit from multi-page synthetic documents built with the PdfKitCore content builder,
saved, reopened, and extracted with the PdfKitCore text extractor, and on artifact glyphs (from `/Artifact` marked
content) grouped by the WordGrouper and LineGrouper units, all documented dependencies. Similarity, page-number
patterns, and limits are also tested on glyphs and strings stated directly. Nothing is mocked.

### Test Environment

N/A - standard test environment; the synthetic pages are built in memory.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A cancelled token, given before or while pages are scored or artifacts grouped, ends the call with
  `OperationCanceledException`.
- Repeating headers, footers, page numbers, odd and even headers (with parity only), and margin texts are found with
  their kinds, and body paragraphs at the same place with different text stay in the body.
- A single page has no repeating decorations; artifacts become decorations by subtype or text.
- A repeated block is body, not a decoration, when the document has only two pages (page numbers excepted), when it is
  not in the top or bottom margin band beyond the body, or when it is the only content of its page.
- Similarity treats digits as equal and needs overlapping bounds; page-number patterns are recognized as specified.
- Work is bounded on many long blocks, the result does not depend on the block order, and invalid options are rejected
  naming the option.

### Test Scenarios

**HeaderFooterDetector_Detect_RepeatingHeaderFooterAndPageNumbers_Detected**: five pages with a running header, a
running footer, "Page n", and different body paragraphs give a header, a footer, and a page number on every page, each
scored above 0.5, and keep the two paragraphs of every page as the body. This scenario is tested by
`HeaderFooterDetector_Detect_RepeatingHeaderFooterAndPageNumbers_Detected`.

**HeaderFooterDetector_Detect_AlternatingOddEvenHeaders_DetectedWithParity**: six pages with the book title on the left
of even pages and the chapter on the right of odd pages give one header per page with parity and none without. This
scenario is tested by `HeaderFooterDetector_Detect_AlternatingOddEvenHeaders_DetectedWithParity`.

**HeaderFooterDetector_Detect_AlignedBodyParagraphs_NotDecorations**: four pages with two paragraphs at the same places
and different text give no decoration. This scenario is tested by
`HeaderFooterDetector_Detect_AlignedBodyParagraphs_NotDecorations`.

**HeaderFooterDetector_Detect_RotatedMarginStamp_MarginKind**: four pages with an identifier running up the left margin
give one margin decoration per page. This scenario is tested by
`HeaderFooterDetector_Detect_RotatedMarginStamp_MarginKind`.

**HeaderFooterDetector_Detect_TwoPagesSameSingleLine_StaysBody**: two pages with the same single line near the top give
no decoration and keep the line as the body of both pages. This scenario is tested by
`HeaderFooterDetector_Detect_TwoPagesSameSingleLine_StaysBody`.

**HeaderFooterDetector_Detect_TwoPagesPageNumbers_OnlyPageNumbersFound**: two pages with a repeated running head, a
paragraph, and "Page n" at the foot give one page number per page and keep the head and the paragraph in the body. This
scenario is tested by `HeaderFooterDetector_Detect_TwoPagesPageNumbers_OnlyPageNumbersFound`.

**HeaderFooterDetector_Detect_RepeatedMidPageLine_StaysBody**: four pages with the same line in the middle between two
different paragraphs give no decoration and keep all three blocks. This scenario is tested by
`HeaderFooterDetector_Detect_RepeatedMidPageLine_StaysBody`.

**HeaderFooterDetector_Detect_RepeatedLineBelowBodyStart_StaysBody**: four pages whose first line differs and whose
second line, still in the top band, repeats give no decoration, because other body starts above the repeated line. This
scenario is tested by `HeaderFooterDetector_Detect_RepeatedLineBelowBodyStart_StaysBody`.

**HeaderFooterDetector_Detect_PageOnlyRepeatedLine_KeepsItAsBody**: four pages with a running head, where page three
holds the head only, give a header on the other pages and keep the head as the only body block of page three. This
scenario is tested by `HeaderFooterDetector_Detect_PageOnlyRepeatedLine_KeepsItAsBody`.

**HeaderFooterDetector_Detect_SinglePage_NoDecorations**: one page with a header and a body gives no decoration and
keeps every block. This scenario is tested by `HeaderFooterDetector_Detect_SinglePage_NoDecorations`.

**HeaderFooterDetector_Detect_ShuffledBlocks_SameResult**: three pages with a running head and a page number, and the
same pages with their blocks reversed, give the same two decorations per page with the same scores. This scenario is
tested by `HeaderFooterDetector_Detect_ShuffledBlocks_SameResult`.

**HeaderFooterDetector_Detect_ManyLongBlocks_Bounded**: three pages of 100 blocks of 300 characters complete with at
most four edges of candidates as decorations and every block accounted for. This scenario is tested by
`HeaderFooterDetector_Detect_ManyLongBlocks_Bounded`.

**HeaderFooterDetector_Artifacts_SubtypesAndPageNumbers_Classified**: artifacts with subtype Header and Footer, a
pagination artifact "12", and an artifact "DRAFT" give a header, a footer, a page number, and an artifact, in content
order, each with score 1, holding all artifact letters and not the body line. This scenario is tested by
`HeaderFooterDetector_Artifacts_SubtypesAndPageNumbers_Classified`.

**HeaderFooterDetector_IsPageNumber_Patterns**: "3", "iv", "XII", "Page 3", "page 3 of 10", "3 / 10", "- 3 -", "(12)",
"[7]", an en-dash form, and a padded number are page numbers; an empty text, "Chapter 3", "Introduction",
"3.2 Methods", "abc", "Page", and a 65-digit text are not. This scenario is tested by
`HeaderFooterDetector_IsPageNumber_Patterns`.

**HeaderFooterDetector_Similarity_DigitsNormalizedAndGeometryGated**: normalization replaces digits and collapses and
cuts white space, the Levenshtein distance of "kitten" and "sitting" is 3, "Page 3" and "Page 4" at one place are fully
similar, and blocks at different places are not similar. This scenario is tested by
`HeaderFooterDetector_Similarity_DigitsNormalizedAndGeometryGated`.

**HeaderFooterDetector_Detect_InvalidOptions_Throws**: each option out of range throws naming the option; null arguments
and entries throw for detection and artifacts; no pages give no results. This scenario is tested by
`HeaderFooterDetector_Detect_InvalidOptions_Throws`.

**HeaderFooterDetector_Detect_CancelledToken_ThrowsOperationCanceled**: three pages with a repeating header, and the
glyphs of an artifact, are processed with a cancelled token (detection and artifact grouping throw), and with lists that
cancel a source at their second read (both throw); tokens that are not cancelled give three results and one artifact
decoration. This scenario is tested by `HeaderFooterDetector_Detect_CancelledToken_ThrowsOperationCanceled`.
