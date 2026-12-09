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
- Repeating headers, footers, page numbers, odd and even headers (with parity only), and margin texts are found with
  their kinds, and body paragraphs at the same place with different text stay in the body.
- A single page has no repeating decorations; artifacts become decorations by subtype or text.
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
