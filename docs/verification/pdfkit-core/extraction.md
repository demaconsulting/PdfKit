## Extraction

### Verification Approach

The `Extraction` subsystem is verified with integration tests in `Extraction/ExtractionSubsystemTests.cs`. Each test
drives the subsystem through its public interface, `PdfTextExtractor.Extract` and `PdfImageExtractor.Extract`, with the
real units (PdfTextExtractor and PdfImageExtractor); nothing is mocked. Pages are built with the *Content* subsystem's
builder, the *Fonts* subsystem's standard and embedded fonts, and the *Images* subsystem's images, saved, and reopened
with the *Document* subsystem, or written by the independent `PdfTestFileBuilder` (through the `ExtractionTestFile`
helper); the *Interpretation* subsystem runs them. These are the subsystem's documented dependencies and are used as
they are. Cancellation is tested with a token that is cancelled before the call and with the `ForwardingContentDevice`
test double, which forwards the events a `PdfTextExtractor` needs to the extractor that is its target (so one
interpreter can run several pages into one extractor each) and cancels a `CancellationTokenSource` after it has been
shown a given number of operations; the tests assert operation counts within the polling interval, never timing.

### Test Environment

N/A - standard test environment; all inputs are created in memory, with the Open Sans font fixture, the synthetic fonts
of the `SyntheticFontBuilder` test helper, and JPEG data from the `TestJpegBuilder` test helper.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
- Images whose compressed data needs no decoding (a PNG predictor, JPEG, JPEG 2000, and CCITT data) are exported as
  files with the stream data unchanged; images that need decoding or would lose a mask are refused with an `export.*`
  code.
- A built page's text in a standard and an embedded subset font extracts in content order without inserted spaces,
  with the standard font's AFM positions, and its images with the soft mask and the JPEG's bytes.
- A shaped glyph run that does not map back extracts as its text once, its glyphs still letters in one span.
- On a rotated, cropped page, letters and images report display-space bounds and directions that agree with the page's
  display transformation.
- Text and images inside a form drawn twice are extracted at each draw; invisible text and inline images of another
  producer's content are extracted; an undrawn image is listed on request.
- A small hostile file that repeats long glyph text, a long replacement text, and an image through a fan-out of forms
  is extracted within the default limits: each letter's text cut to 256 characters, the text truncated at the default
  text length limit and marked, and the image list stopped at the default image limit.
- A small hostile file that repeats an image XObject with a long filter chain and an inline image with many
  parameters through a fan-out of forms is listed with the default limits, each image's parameters read once and
  shared by all its draws, and the long chain refused when decoded.
- Damaged content never fails extraction: a page with an unknown operator, an image resource that is not defined, and
  glyphs of a CID font without ToUnicode extracts its readable text and reports typed issues, the unmapped glyphs
  counted and summarized once for the font, and the image pass describes the same content defects the same way as the
  text pass.
- A cancelled token stops the text and the image extraction with `OperationCanceledException`, and one cancelled during
  the run of a long page ends it within the polling interval, leaving the extractor with only what was shown before.
- Annotation text is extracted only on request: the default result of a page with filled form fields is its own text;
  with widgets selected the appearance text is tagged by annotation and field, a field without an appearance reports its
  value, and a hidden field is skipped and counted.
- Letters under a region are selected by the overlap rule exactly for tilted text and rotated pages, and hidden letters
  stay selectable with their reasons.
- Text is extracted by content kind: a page written with header, footer, watermark, layout, and background artifacts
  gives the body alone, each kind alone, or all of it by default, and a region on the header band combines with the
  kinds.
- An image gives its decode array as stored, its component count, and its intent, and an image whose decode array has
  the wrong length is listed without it and reported once as an image defect.
- An image gives its color space and its soft mask, stencil mask, matte, and color-key ranges as typed values that a
  decoder can use without reading the raw objects.

### Test Scenarios

**ExtractionSubsystem_BuiltPage_TextAndImages**: a saved page with Helvetica "Hello", Open Sans text with U+00FC and
U+00DF, transparent pixels, and a JPEG extracts as "Hello" followed by that text in ten letters, the second at
x 72 + 0.722 × 12, the Open Sans letters in a subset font with glyph IDs at y 680; the images are the pixels at
(72, 500)–(172, 550) with a soft mask and the JPEG, whose decoded data is its bytes with `DCTDecode` remaining. This
scenario is tested by `ExtractionSubsystem_BuiltPage_TextAndImages`.

**ExtractionSubsystem_GlyphRunWithActualText_ReplacementOnce**: a run of a ligature glyph for "AV" and two glyphs for
"A" with a combining dieresis extracts as "AVÄ" (decomposed) once, with three letters in span 0 and the second at
x 72 + 0.55 × 12. This scenario is tested by `ExtractionSubsystem_GlyphRunWithActualText_ReplacementOnce`.

**ExtractionSubsystem_RotatedCroppedPage_DisplaySpaceConsistent** (boundary): on a page cropped to (50, 100, 550, 700)
and rotated by 270 degrees, the letter's baseline direction is 270 degrees and its display bounds are those of its
glyph box through the page's transformation; the image placed at (300, 200) with size 60 by 30 has display bounds
(470, 190, 30, 60); the page displays 600 by 500. This scenario is tested by
`ExtractionSubsystem_RotatedCroppedPage_DisplaySpaceConsistent`.

**ExtractionSubsystem_ForeignFormsAndInlineImages_ExtractedPerDraw**: a hand-written page that draws a form with text
and an image twice, then invisible text and an inline image, with an undrawn image in its resources, extracts as "ffi"
(two form letters 100 points apart in form scopes, then an invisible page letter) and lists the form's image twice,
the inline image, and the undrawn image last; each image carries the resources of the content it came from (the form's
own, the page's for the inline and undrawn images). This scenario is tested by
`ExtractionSubsystem_ForeignFormsAndInlineImages_ExtractedPerDraw`.

**ExtractionSubsystem_HostileRepeatedText_DefaultLimitsBound** (boundary): a hand-written page draws three levels of
forms that each draw the next ten times (1,000 leaf runs); the leaf shows 100 glyphs of a font whose ToUnicode CMap
maps their code to 1,000 characters, holds an empty span with a 2,000-character replacement, and paints an image 101
times. With the default options, every letter's text is 256 characters, the text is marked truncated with a length
within 2,000 of `MaxTextLength` (16,000,000) and holds the replacement, and the image list holds exactly `MaxImages`
(100,000) images. This scenario is tested by `ExtractionSubsystem_HostileRepeatedText_DefaultLimitsBound`.

**ExtractionSubsystem_HostileImageFanOut_ParametersShared** (boundary): a hand-written page draws three levels of
forms that each draw the next ten times (1,000 leaf runs); the leaf paints an image XObject whose `/Filter` names 1,000
filters 50 times and an inline image of 1,003 parameters 50 times (49 of them through a second form). With the default
options exactly `MaxImages` (100,000) images are listed, 50,000 of each source; the XObject draws share one filter list
and decoding one is refused; the inline draws share the two parameter dictionaries of the two inline image operations,
each of 1,003 entries. This scenario is tested by `ExtractionSubsystem_HostileImageFanOut_ParametersShared`.

**ExtractionSubsystem_MalformedPage_IssuesAndUnmappedReported** (error path): a page with a known glyph, three glyphs of
an Identity-H font without ToUnicode, an unknown operator, and an image the resources do not define extracts with an
unmapped count of 3 and the issues `ContentOperation`, `MissingResource`, and `UnmappedGlyphs`; the image pass with an
interpreter of its own reports the same content defects with the same kinds, messages, and page index, has no font
issue, and lists no image. This scenario is tested by `ExtractionSubsystem_MalformedPage_IssuesAndUnmappedReported`.

**ExtractionSubsystem_LigatureFontPage_NormalizedTextAndPrivateUseReported**: a page with the codes A, B, and C twice,
of a font whose ToUnicode map gives a ligature, a private use character, and a decomposed letter, has a private use
count of 2 and one issue with count 2 by default, the same letters with ligature expansion and form C, and the text
rewritten as asked ("fi", the private use character, and the composed letter, twice). This scenario is tested by
`ExtractionSubsystem_LigatureFontPage_NormalizedTextAndPrivateUseReported`.

**ExtractionSubsystem_Cancellation_TextAndImages** (boundary, error path): with a token that is already cancelled, the
text and the image extraction both throw `OperationCanceledException`; a page of 10,000 text-showing operations run
into a text extractor through a device that cancels the token after 200 operations throws, the device having been shown
between 200 and 200 plus the polling interval of operations and the extractor holding between 198 and 200 plus the
polling interval of letters. This scenario is tested by `ExtractionSubsystem_Cancellation_TextAndImages`.

**ExtractionSubsystem_HiddenText_FlaggedCountedMarkedAndExcluded**: a page with visible text, an invisible glyph, a
glyph clipped out, a glyph in the off layer, and a glyph outside the crop box has each hidden glyph flagged with its own
reason and four hidden glyphs counted, with the full text and no issue by default; marking keeps the text and adds one
`HiddenText` issue with the count 4; excluding keeps only the two visible letters, still counts four, and reports the
issue. This scenario is tested by `ExtractionSubsystem_HiddenText_FlaggedCountedMarkedAndExcluded`.

**ExtractionSubsystem_HiddenImages_FlaggedByReason**: five images drawn by a page (visible, in the off layer, clipped
out, outside the crop box, and flattened to a line) have the reasons none, optional content, clipped out, outside the
crop box, and zero size. This scenario is tested by `ExtractionSubsystem_HiddenImages_FlaggedByReason`.

**ExtractionSubsystem_HiddenHeuristics_FlaggedCountedMarkedAndExcluded**: a page with visible text, white text on the
white page, text under a later white rectangle, text of half a point, text under a soft mask, a letter half outside the
crop box, white text on a black band, and an image under a later opaque rectangle has the reasons none,
`SameColorAsBackground`, `Occluded`, `BelowMinimumSize`, `SoftMasked`, none (visible fraction 0.4), and none, with three
hidden glyphs and one glyph of undetermined visibility (the soft-masked one, `UndeterminedGlyphCount` 1) and no issue by
default; marking keeps the text and names the three reasons in the issue ("page 1 contains 3 hidden characters (same
color as the background: 1, covered by later content: 1, below the minimum size: 1)"), without the soft mask; excluding
keeps "AspB", the soft-masked letter included; the image has the reason `Occluded`. This scenario is tested by
`ExtractionSubsystem_HiddenHeuristics_FlaggedCountedMarkedAndExcluded`.

**ExtractionSubsystem_BlendModesAndSqueezedText_ReasonsReported**: a page with visible text, white text under Multiply,
black text under Screen, white text crossed by a 0.5-point rule, black text under an unknown blend mode, and 12-point
text at 10 Tz is extracted with a minimum visible size of 3 points: the letters have the reasons none,
`SameColorAsBackground` (three times), `BlendModeUnevaluated` (not hidden, `IsVisibilityUndetermined`), and
`BelowMinimumSize` for each squeezed letter, ten hidden glyphs are counted and one glyph of undetermined visibility
with one unevaluated blend mode, and excluding keeps "Au". This scenario is tested by
`ExtractionSubsystem_BlendModesAndSqueezedText_ReasonsReported`.

**ExtractionSubsystem_AnnotationText_FilledForm_OptInTaggedLetters**: a page with the text "Form", a text field whose
appearance shows "AnnLee", a text field with a value and no appearance, and a hidden text field extracts as "Form" with
no annotation text by default; with widgets selected it extracts as "Form", "AnnLee", and "Oslo" on separate lines, ten
letters of which six are tagged with the field "name", two entries with the sources Appearance and FormValue, and one
information issue counting the hidden field. This scenario is tested by
`ExtractionSubsystem_AnnotationText_FilledForm_OptInTaggedLetters`.

**ExtractionSubsystem_RegionText_TiltedAndRotated_SelectedByRule**: two letters on a 45 degree baseline are selected by
their own quadrilaterals alone by every rule, their axis-aligned bounds also reach the second letter by Any and Center
but not by Contained; on a page rotated 90 degrees the display bounds of a letter select it and two quadrilaterals give
both. This scenario is tested by `ExtractionSubsystem_RegionText_TiltedAndRotated_SelectedByRule`.

**ExtractionSubsystem_RegionText_HiddenLetters_StillSelected**: a visible letter and an invisible one beside it are both
selected by a region over the page, the second still reporting the invisible render mode as its reason. This scenario is
tested by `ExtractionSubsystem_RegionText_HiddenLetters_StillSelected`.

**ExtractionSubsystem_ContentKinds_HeaderFooterWatermarkPage_SeparatedByKind**: a page written by the content builder
with a header, body text, a watermark, a layout artifact, a background artifact, and a footer, saved and reopened,
extracts by default as all six pieces in content order; each kind's text is its piece; the body alone is the body
text; the header and footer together are the two pieces; every letter of an artifact kind carries the `/Artifact` tag;
and the top band of the displayed page gives the header with everything extracted and nothing with the body only. This
scenario is tested by `ExtractionSubsystem_ContentKinds_HeaderFooterWatermarkPage_SeparatedByKind`.

**ExtractionSubsystem_ImageParameters_DecodeComponentsAndIntent_TypedAndInvalidReported**: a hand-written page draws a
CMYK image with the inverted decode array `[1 0 1 0 1 0 1 0]` and the intent `Saturation`, and an RGB image whose decode
array has two values; the first gives the array as stored, four components, and the intent, the second is listed with
three components and no decode array, and the extractor reports one `ImageDefect` issue for page 0. This scenario is
tested by `ExtractionSubsystem_ImageParameters_DecodeComponentsAndIntent_TypedAndInvalidReported`.

**ExtractionSubsystem_ImageModel_ColorSpaceAndMasks_Typed**: a hand-written page draws an indexed image whose base is
the page's named ICC based space, and an RGB image with a soft mask that has a matte; the first gives its highest index,
its palette bytes, and an ICC based base of three components, the second a soft mask image of 1 by 1 samples with the
matte `[0 0 0]` while the image itself has none. This scenario is tested by
`ExtractionSubsystem_ImageModel_ColorSpaceAndMasks_Typed`.

**ExtractionSubsystem_SeparationIndexedAndIccImages_ConvertedToAlternate**: a hand-written page draws a separation image
(exponential tint transform to CMYK), an indexed RGB image, and an ICC based image; the separation space gives a typed
function of type 2, and a 50 % tint, the index 1, and an ICC sample convert to the expected CMYK, RGB, and ICC
components. This scenario is tested by `ExtractionSubsystem_SeparationIndexedAndIccImages_ConvertedToAlternate`.

**ExtractionSubsystem_ImageExport_BuiltImages_FilesOrReasons**: a built and saved page draws a PNG, a JPEG, a pixel
image (Flate without a predictor), and a pixel image with an alpha channel; after opening the saved file and extracting,
the PNG and JPEG export as files with the original data inside, the pixel image is refused with `export.needs-decode`,
and the one with alpha with `export.soft-mask`. This scenario is tested by
`ExtractionSubsystem_ImageExport_BuiltImages_FilesOrReasons`.
