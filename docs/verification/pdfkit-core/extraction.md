## Extraction

### Verification Approach

The `Extraction` subsystem is verified with integration tests in `Extraction/ExtractionSubsystemTests.cs`. Each test
drives the subsystem through its public interface, `PdfTextExtractor.Extract` and `PdfImageExtractor.Extract`, with the
real units (PdfTextExtractor and PdfImageExtractor); nothing is mocked. Pages are built with the *Content* subsystem's
builder, the *Fonts* subsystem's standard and embedded fonts, and the *Images* subsystem's images, saved, and reopened
with the *Document* subsystem, or written by the independent `PdfTestFileBuilder` (through the `ExtractionTestFile`
helper); the *Interpretation* subsystem runs them. These are the subsystem's documented dependencies and are used as
they are.

### Test Environment

N/A - standard test environment; all inputs are created in memory, with the Open Sans font fixture, the synthetic fonts
of the `SyntheticFontBuilder` test helper, and JPEG data from the `TestJpegBuilder` test helper.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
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
the inline image, and the undrawn image last. This scenario is tested by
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
