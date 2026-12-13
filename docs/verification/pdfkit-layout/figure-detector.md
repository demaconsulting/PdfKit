## FigureDetector

### Verification Approach

`FigureDetector` is verified with unit tests in `FigureDetectorTests.cs` and, for the captions of figures, in
`FigureCaptionTests.cs`. Figures are tested on real images drawn with
the PdfKitCore content builder (`PdfImage.FromPixels` scaled with `DrawImage`) in saved and reopened synthetic pages,
found by the PdfKitCore image extractor, next to blocks segmented by the BlockSegmenter unit from the extracted
letters, all documented dependencies. The classification of regions and the content keys are also tested on display
rectangles and glyphs stated directly. Nothing is mocked.

### Test Environment

N/A - standard test environment; the synthetic pages are built in memory.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A cancelled token, given before or while images are classified, ends the detection with `OperationCanceledException`.
- A drawn image becomes a figure with its image and its bounds clipped to the page.
- Tiny images, page backgrounds, text backgrounds, artifacts (when honored), undrawn images, and images off the page
  are left out; a chart with a label stays a figure; the limits follow the options.
- Figure content keys interleave with the content order of the text.
- Invalid options and arguments are rejected naming the option or argument.
- A figure is tied to its tagged `/Caption` blocks, or else to the labeled or caption-styled block directly below or
  above it; far, beside, and ordinary blocks give no caption; each block serves one figure; the caption blocks stay
  among the page's blocks.

### Test Scenarios

**FigureDetector_Detect_ImageBetweenParagraphs_FigureWithImage**: a 200 by 100 image between two paragraphs gives one
figure of kind `Figure` with its image, its display bounds, no alternate description or text, and a readable
description. This scenario is tested by `FigureDetector_Detect_ImageBetweenParagraphs_FigureWithImage`.

**FigureDetector_Detect_TinyImages_Excluded**: a 6-point bullet, a 16-point icon, and a 1-point rule beside 10-point
text give no figure. This scenario is tested by `FigureDetector_Detect_TinyImages_Excluded`.

**FigureDetector_Detect_PageBackground_Excluded**: an image covering 90 % of the page under text and a 200 by 150 image
give only the smaller figure. This scenario is tested by `FigureDetector_Detect_PageBackground_Excluded`.

**FigureDetector_Detect_TextBackgroundAndLabeledChart_BackgroundExcludedChartKept**: a shaded box drawn behind a
paragraph and a 300 by 200 chart with one label give only the chart. This scenario is tested by
`FigureDetector_Detect_TextBackgroundAndLabeledChart_BackgroundExcludedChartKept`.

**FigureDetector_Detect_ArtifactImage_ExcludedWhenHonored**: an image drawn inside `/Artifact` marked content gives no
figure when artifacts are honored and one otherwise. This scenario is tested by
`FigureDetector_Detect_ArtifactImage_ExcludedWhenHonored`.

**FigureDetector_Detect_OffPageImages_ClippedOrExcluded**: an image overhanging the left page edge by 100 points gives a
figure clipped to x = 0 and 200 points wide; an image beyond the right edge gives none. This scenario is tested by
`FigureDetector_Detect_OffPageImages_ClippedOrExcluded`.

**FigureDetector_Detect_ContentKeys_InterleaveWithText**: a paragraph, an image, a paragraph, and an image drawn in that
order give keys in that order, the first image keyed to the first letter of the second paragraph and the images ranked
0 and 1. This scenario is tested by `FigureDetector_Detect_ContentKeys_InterleaveWithText`.

**FigureDetector_ContentKeys_NoLettersOrLocations_RankedInOrder**: images without locations are keyed after the last
glyph (slot 0 without glyphs, slot 2 after two glyphs without letters) and ranked in list order. This scenario is tested
by `FigureDetector_ContentKeys_NoLettersOrLocations_RankedInOrder`.

**FigureDetector_ContentKeys_CancelledToken_ThrowsOperationCanceled**: one image is keyed among 3,000 glyphs with a
cancelled token (throws), and with a list that cancels a source at the first glyph read, so during the sort (throws
after about 1,024 comparisons, long before the sort could end). This scenario is tested by
`FigureDetector_ContentKeys_CancelledToken_ThrowsOperationCanceled`.

**FigureDetector_Classify_Regions_ExclusionReasons**: on a 600 by 800 page with a two-line text block, no bounds give
`NotDrawn`, an artifact `Artifact`, a region beyond the page `OffPage`, a 19-point-wide region `TooSmall`, the whole
page `Background`, a region tightly around the text block `TextBackground`, and a large region with the block on it and
a 20-point-wide region `None`. This scenario is tested by `FigureDetector_Classify_Regions_ExclusionReasons`.

**FigureDetector_Classify_ManyBlocksOnImage_AllCountedForCoverage**: with 100 identical small blocks on a tall narrow
image and a coverage limit between the coverage of 64 blocks and of all 100, the image is a text background, so every
block was counted. This scenario is tested by `FigureDetector_Classify_ManyBlocksOnImage_AllCountedForCoverage`.

**FigureDetector_Classify_CustomOptions_LimitsFollowOptions**: a strict option set makes a 150-point region too small
and a 300-point region a background, a lenient set keeps a 2-point region and a whole-page region, and a page without
text uses the default body size. This scenario is tested by `FigureDetector_Classify_CustomOptions_LimitsFollowOptions`.

**FigureDetector_Detect_InvalidArguments_Throws**: each option out of range and a page width or height that is not
finite and positive throw naming the option or argument; null arguments and entries throw; no images give no figures.
This scenario is tested by `FigureDetector_Detect_InvalidArguments_Throws`.

**FigureDetector_Detect_CancelledToken_ThrowsOperationCanceled**: the image of a page is classified with a cancelled
token (throws), and with a list that cancels a source at its first read (throws); a token that is not cancelled finds
the figure. This scenario is tested by `FigureDetector_Detect_CancelledToken_ThrowsOperationCanceled`.

**FigureCaptions_Assign_LabeledBlockBelow_CaptionOfFigure**: a paragraph, a figure, the line "Figure 3: Timing diagram"
5 points below it, and a body paragraph further down give the figure that one block as its caption (text, caption text,
source `Geometry`), and the page still has three blocks. This scenario is tested by
`FigureCaptions_Assign_LabeledBlockBelow_CaptionOfFigure`.

**FigureCaptions_Assign_LabeledBlockAbove_CaptionOfFigure**: the line "Abbildung 2. Zeitdiagramm" above a figure is its
caption. This scenario is tested by `FigureCaptions_Assign_LabeledBlockAbove_CaptionOfFigure`.

**FigureCaptions_Assign_SmallItalicBlock_CaptionOnlyBelow**: an 8-point italic line without a label directly below a
figure is its caption, and the same line directly above it is not. This scenario is tested by
`FigureCaptions_Assign_SmallItalicBlock_CaptionOnlyBelow`.

**FigureCaptions_Assign_NoCandidate_NoCaption**: a labeled block beside the figure, a labeled block far below it, and
an ordinary line directly below it give no caption (empty blocks, null text and source). This scenario is tested by
`FigureCaptions_Assign_NoCandidate_NoCaption`.

**FigureCaptions_Assign_BlockBetweenTwoFigures_CaptionOfTheCloser**: a labeled line within reach of two figures is
the caption of the closer one only. This scenario is tested by
`FigureCaptions_Assign_BlockBetweenTwoFigures_CaptionOfTheCloser`.

**FigureCaptions_Assign_TaggedCaptionChild_CaptionBlockAfterFigure**: a tagged `Figure` element with an image and a
`Caption` child gives a figure and a `Caption` block after it; the block is the figure's caption with source
`Structure`, and the figure's own text and letters are empty. This scenario is tested by
`FigureCaptions_Assign_TaggedCaptionChild_CaptionBlockAfterFigure`.

**FigureCaptions_Assign_TaggedCaptionFirst_CaptionBlockBeforeFigure**: a `Caption` that is the first child of the
figure element is read before the figure and is its caption. This scenario is tested by
`FigureCaptions_Assign_TaggedCaptionFirst_CaptionBlockBeforeFigure`.

**FigureCaptions_Assign_TableBlockNearFigure_NotACaptionWithOrWithoutRegions**: a table cell whose text reads like a
caption, right below a figure, is not the figure's caption, whether `StructuredRegions` is on or off. This scenario is
tested by `FigureCaptions_Assign_TableBlockNearFigure_NotACaptionWithOrWithoutRegions`.
