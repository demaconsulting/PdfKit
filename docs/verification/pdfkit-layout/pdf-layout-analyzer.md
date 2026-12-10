## PdfLayoutAnalyzer

### Verification Approach

`PdfLayoutAnalyzer` is verified with unit tests in `PdfLayoutAnalyzerTests.cs` through its public methods. Documents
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

**PdfLayoutAnalyzer_AnalyzeLetters_CallerLetters_GeometryWithArtifacts**: caller letters give the geometry path with
the footer artifact as a decoration and no figure without images, one figure with images, and with a 6-letter limit
and artifacts not honored the text "Caller", truncated, without decorations. This scenario is tested by
`PdfLayoutAnalyzer_AnalyzeLetters_CallerLetters_GeometryWithArtifacts`.

**PdfLayoutAnalyzer_Options_Defaults_Documented**: the default options are automatic mode, all pages, images
included, artifacts honored, 250 000 letters, no text or reading options, and each step's default options. This
scenario is tested by `PdfLayoutAnalyzer_Options_Defaults_Documented`.
