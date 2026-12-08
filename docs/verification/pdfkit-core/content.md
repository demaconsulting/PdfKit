## Content

### Verification Approach

The `Content` subsystem is verified with integration tests in `Content/ContentSubsystemTests.cs`. Each test drives the
subsystem through its interface, content builders over content targets and form XObjects, with the real units
(PdfContentBuilder, PdfMatrix, ContentWriter, ResourceRegistry with DocumentResourceCache, PdfExtGState, PdfFormXObject,
and PdfGlyphRun); nothing is mocked. The `RecordingContentTarget` test double stands in for the pages of one document:
it records the finished content, keeps its resources in memory, and gives the resource cache a `TestImageCollector` as
the "add object" callback, so several targets can share one cache like the pages of one document. The *Fonts* and
*Images* subsystems are documented dependencies used as they are; the *Document* subsystem, which calls this subsystem,
is not involved.

### Test Environment

N/A - standard test environment; all inputs are created in memory.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
- Graphics state, colors, transformations (including matrix products), and shapes are written as exact operators.
- Text in Times-Roman, Symbol, and ZapfDingbats is encoded with each font, kerned with the font's values, and each
  font registered under its own name.
- Text shown with an embedded font is written in an ActualText span holding the shown text when the ToUnicode map
  would not give it back, and without a span when it would.
- A font, an image, and a graphics state used by two targets of one document are one object each, named in both.
- An embedded font shown on two targets of one document is one resource whose completion covers the glyphs of both.
- A shaped glyph run with an embedded font is written with its adjustments and text rise, in an ActualText span when
  the ToUnicode map would not give back the run's text, and its cluster texts map back through the completed
  ToUnicode map.
- Existing resource names are not overwritten.
- A form with a transparency group is built with the builder, saved once, and named by two targets.
- Opacity and blend mode are written as `gs` with the parameter dictionary.
- Marked-content sequences nest at page level and inside a text object.
- Misuse is refused and incomplete content is not stored; completed content is stored once.

### Test Scenarios

**ContentSubsystem_GraphicsOperators_StateColorsAndShapes_Written**: a dashed blue rectangle drawn under
`q`, the product of a translation and a scaling as `2 0 0 2 20 20 cm`, and `Q`, and a CMYK circle filled with the
even-odd rule, are written as the exact operators. This scenario is tested by
`ContentSubsystem_GraphicsOperators_StateColorsAndShapes_Written`.

**ContentSubsystem_TextOperators_StandardFontsKerned_EncodedAndRegistered**: kerned Times-Roman "AV" is written as
`[(A) 135 (V)] TJ`, π in Symbol as `(p)`, and a check mark in ZapfDingbats as `(3)`, with the fonts named `/F1` to
`/F3`. This scenario is tested by `ContentSubsystem_TextOperators_StandardFontsKerned_EncodedAndRegistered`.

**ContentSubsystem_TextOperators_EmbeddedFontTextNotMappedBack_WrittenInActualTextSpan**: with the synthetic embedded
font, whose space and no-break space share one glyph, "A B" is written as a bare `Tj`, and "A", no-break space, "B" is
written in `/Span <</ActualText <FEFF004100A00042>>> BDC … EMC`, because the completed ToUnicode map gives the shared
glyph the space recorded first. This scenario is tested by
`ContentSubsystem_TextOperators_EmbeddedFontTextNotMappedBack_WrittenInActualTextSpan`.

**ContentSubsystem_Resources_SharedAcrossTargets_OneObjectPerResource**: two targets sharing a cache each use the same
graphics state, image, and font; the document holds three objects and both targets name them `/GS1`, `/Im1`, and
`/F1`. This scenario is tested by `ContentSubsystem_Resources_SharedAcrossTargets_OneObjectPerResource`.

**ContentSubsystem_Resources_ExistingNames_NotOverwritten** (boundary): a target whose resources hold `/F1` and `/Im1`
names a new image `/Im2` and a new font `/F2`, and the existing entries are unchanged. This scenario is tested by
`ContentSubsystem_Resources_ExistingNames_NotOverwritten`.

**ContentSubsystem_Forms_GroupedFormDrawnOnTwoTargets_SharedFormObject**: an isolated group form with an opacity, a
rectangle, and text is drawn placed on one target and in place on another; one form stream holds its own font and
graphics state resources and its group, and both targets name it `/Fm1`. This scenario is tested by
`ContentSubsystem_Forms_GroupedFormDrawnOnTwoTargets_SharedFormObject`.

**ContentSubsystem_Transparency_OpacityAndBlendMode_WrittenAsExtGState**: a state with fill opacity 0.3, stroke opacity
0.6, and the Screen blend mode is written as `/GS1 gs` before the shape, and its dictionary holds `/ca`, `/CA`, and
`/BM`. This scenario is tested by `ContentSubsystem_Transparency_OpacityAndBlendMode_WrittenAsExtGState`.

**ContentSubsystem_MarkedContent_NestedSequences_Written**: an artifact around a line and a paragraph with MCID 0
inside a text object are written as the exact `BMC`, `BDC`, and `EMC` sequences. This scenario is tested by
`ContentSubsystem_MarkedContent_NestedSequences_Written`.

**ContentSubsystem_Validation_MisuseAndIncompleteContent_Refused** (error path): in a text object a rectangle, text
without a font, a non-finite offset, and finishing are refused with nothing stored; after `ET` the content finishes
once and later calls are refused. This scenario is tested by
`ContentSubsystem_Validation_MisuseAndIncompleteContent_Refused`.

**ContentSubsystem_FontCompletion_EmbeddedFontOnTwoTargets_CompletesSharedFont**: the synthetic embedded font shows A
on one target and V on another target of one document; both name the same font, the two-byte code of A is written with
`Tj`, and completing the document's fonts writes a ToUnicode map with both glyphs. This scenario is tested by
`ContentSubsystem_FontCompletion_EmbeddedFontOnTwoTargets_CompletesSharedFont`.

**ContentSubsystem_GlyphRuns_ShapedRunWithEmbeddedFont_PositionedAndMappedBack**: the synthetic embedded font at 20
points shows "AV" as the Z glyph advanced 520 (30 less than its width) and "A" with a combining dieresis moved left by
450 and raised by 50 units; the content is a `/Span <</ActualText …>> BDC` span holding `[(Z) 30 (A)] TJ`, `1 Ts`,
`[450 (dieresis) -150] TJ`, and `0 Ts`, and the completed ToUnicode map gives the Z glyph "AV" and A "A" with the
combining dieresis, and an empty destination (no text) to the dieresis glyph and `.notdef`. This scenario is tested by
`ContentSubsystem_GlyphRuns_ShapedRunWithEmbeddedFont_PositionedAndMappedBack`.
