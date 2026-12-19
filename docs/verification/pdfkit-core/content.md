## Content

### Verification Approach

The `Content` subsystem is verified with integration tests in `Content/ContentSubsystemTests.cs`. Each test drives the
subsystem through its interface, content builders over content targets and form XObjects, with the real units
(PdfContentBuilder, PdfMatrix, ContentWriter, ResourceRegistry with DocumentResourceCache and StreamContentTarget,
PdfExtGState, PdfSoftMaskDefinition, PdfShading, PdfTilingPattern, PdfFormXObject,
PdfGlyphRun, PdfContentOperation, and PdfContentParser); nothing is mocked. The `RecordingContentTarget` test double
stands in for the pages of one document: it records the finished content, keeps its resources in memory, and gives the
resource cache a `TestImageCollector` as the "add object" callback, so several targets can share one cache like the
pages of one document. The *Fonts* and *Images* subsystems are documented dependencies used as they are, as is the
*Parsing* subsystem's lexer and object parser, which the content parser reads with; the *Document* subsystem, which
calls this subsystem, is not involved. Parsed operations are compared value by value (operator, operand types and
values, inline image parameters and data) with the `ContentOperationText` test helper. The tagging, artifact, and
untagged-content tests use a real document, because tagging and the guard need the document's structure builder; the
*Document* subsystem and the StructureWriting subsystem, which owns that builder, are then documented dependencies used
as they are.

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
- Alpha and luminosity soft masks and the clearing mask are written as `/SMask` entries of graphics state dictionaries;
  each mask's group form is drawn once for the document, has resources of its own, and is shared by the states and
  targets that use the mask, also when a mask group uses another mask.
- Axial and radial shadings are painted with `sh` or used as pattern colors, each shading and each shading pattern is
  one object for the document however many targets use it, and a shading with stop opacity is painted through one
  luminosity mask group that paints a gray shading of the opacities.
- Colored tiling patterns are used as fill and stroke colors; the cell is drawn once for the document however many
  targets and matrices use the pattern, has resources of its own, and is one pattern stream per matrix.
- Marked-content sequences nest at page level and inside a text object.
- Tagged content of a page and of a form is numbered per page and form and registered as the kids of the elements; the
  StructureWriting subsystem test additionally reads the tagged content back from a saved document.
- Artifacts are written with their type, subtype, bounding box, and attached edges.
- Under the throwing handling, shown text, images, and forms outside a tag or artifact are refused, a refused image
  registers nothing, and the same drawing inside an artifact is allowed.
- Content tagged as one element on two pages and in a form is numbered per page and form, and a reader of the saved
  document finds each element's content.
- An artifact with a type, subtype, and bounding box is written with its property list and left out of the structure the
  reader finds.
- Drawing outside any tag or artifact is allowed, reported once per content builder, or refused as the document chooses,
  and tagged content and artifacts are accepted under every handling.
- Misuse is refused and incomplete content is not stored; completed content is stored once.
- Builder content parses into its operators with typed operands and, written again, gives the identical bytes.
- Hand-written content with comments, irregular white space, every operand kind, unknown operators, and inline images
  reads the same after being written and read again.
- Inline images whose data holds `EI`, ASCII data, and JPEG data read back unchanged with their parameters as written.
- Malformed content yields its valid operations and one issue per defect, without an exception.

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

**ContentSubsystem_SoftMasks_AlphaLuminosityAndNone_WrittenAsExtGState**: a luminosity mask whose group applies an alpha
mask is used on two targets of one document, and the alpha mask and the clearing mask on one of them; the document holds
two group forms (the alpha mask's first, then the luminosity mask's), the luminosity group's own resources hold the
`/ExtGState` of the alpha mask, both targets name the luminosity state `/GS1`, and three states are named in all, one
of them with `/SMask /None`. This scenario is tested by
`ContentSubsystem_SoftMasks_AlphaLuminosityAndNone_WrittenAsExtGState`.

**ContentSubsystem_Shadings_AxialAndRadialOnTwoTargets_SharedShadingObject**: an axial and a radial shading painted on
two targets of one document, and the axial one set as fill color with a matrix on the second, are two shading objects
and one pattern object for the document; each target names what it uses (`/Sh1`, `/Sh2`, `/P1`), the pattern refers to
the axial shading, and the content is the exact `sh`, `cs`, and `scn` text. This scenario is tested by
`ContentSubsystem_Shadings_AxialAndRadialOnTwoTargets_SharedShadingObject`.

**ContentSubsystem_Shadings_StopOpacity_MaskGroupGrayShadingAndExtGState**: a radial shading that fades out, painted on
two targets, is written as `q /GS1 gs /Sh1 sh Q`; the document holds the gray shading, one mask group form with the
bounding box `[-32767 -32767 32767 32767]` that paints it, the graphics state, and the shading, shared by both targets.
This scenario is tested by `ContentSubsystem_Shadings_StopOpacity_MaskGroupGrayShadingAndExtGState`.

**ContentSubsystem_TilingPatterns_UsedByFillAndStroke_SharedPatternAndResources**: a pattern whose cell shows text,
used for fill and stroke on one target and with a translation on a second target of the document, is drawn once and is
two pattern streams (identity and translation) for the document; each target names what it uses (`/P1`, `/P2`), the
content is the exact `cs`, `scn`, `CS`, and `SCN` text, and the font is registered in the pattern's resources and not in
the targets'. This scenario is tested by
`ContentSubsystem_TilingPatterns_UsedByFillAndStroke_SharedPatternAndResources`.

**ContentSubsystem_MarkedContent_NestedSequences_Written**: an artifact around a line and a paragraph with MCID 0
inside a text object are written as the exact `BMC`, `BDC`, and `EMC` sequences. This scenario is tested by
`ContentSubsystem_MarkedContent_NestedSequences_Written`.

**ContentSubsystem_Tagging_PageAndFormContent_TaggedAsElementContent**: text tagged as a heading and a rectangle tagged
as a figure on a page, and a rectangle tagged as the same figure in a form, are written with marked-content identifiers
0 and 1 on the page; the heading has one integer kid, and the figure an integer kid and a pending reference from the
form. This scenario is tested by `ContentSubsystem_Tagging_PageAndFormContent_TaggedAsElementContent`; the
StructureWriting subsystem test `StructureWritingSubsystem_BuiltDocument_ReaderFindsElementsContentAndLinks` also
tags content on a page and in a form, saves the document, and reads the structure back with the reader.

**ContentSubsystem_Artifacts_TypedArtifactsOnTargets_Written**: a footer artifact with a bounding box and an attached
edge is written as `/Artifact <<…>> BDC … EMC`, and a background artifact in a form needs no structure element. This
scenario is tested by `ContentSubsystem_Artifacts_TypedArtifactsOnTargets_Written`.

**ContentSubsystem_UntaggedGuard_ThrowHandling_RefusesTextImagesAndForms** (error path): under the throwing handling a
placed image, a form, and shown text outside any tag are refused, the page's resources hold no XObject afterwards, and
the same image and form inside an artifact are drawn and registered. This scenario is tested by
`ContentSubsystem_UntaggedGuard_ThrowHandling_RefusesTextImagesAndForms`.
**ContentSubsystem_Tagging_ElementOnTwoPagesAndForm_NumberedPerPageAndFound**: a paragraph tagged on two pages and a
note tagged in a form drawn on the first page, saved and reopened: the marked-content identifier restarts at 0 on each
page, and the reader finds "First" and "Second" as the paragraph's text on the two pages and "Form note" as the note's.
This scenario is tested by `ContentSubsystem_Tagging_ElementOnTwoPagesAndForm_NumberedPerPageAndFound`.

**ContentSubsystem_Artifacts_PaginationHeader_WrittenAndLeftOutOfStructure**: a pagination header artifact with a
bounding box and a tagged paragraph on one page, saved and reopened: the page holds
`/Artifact <</Type /Pagination /Subtype /Header /BBox [0 800 600 842]>> BDC`, and the structure holds only the
paragraph, with one content reference and the text "Body". This scenario is tested by
`ContentSubsystem_Artifacts_PaginationHeader_WrittenAndLeftOutOfStructure`.

**ContentSubsystem_UntaggedGuard_AllowReportThrow_AppliedToDrawing**: text drawn outside any tag under the allow
handling is recorded nowhere; under the report handling it is recorded once for the content builder, with the page
index; under the throw handling it is refused, while text inside a tag and inside an artifact is drawn. This scenario is
tested by `ContentSubsystem_UntaggedGuard_AllowReportThrow_AppliedToDrawing`.
**ContentSubsystem_Validation_MisuseAndIncompleteContent_Refused** (error path): in a text object a rectangle, text
without a font, a non-finite offset, and finishing are refused with nothing stored; after `ET` the content finishes once
and later calls are refused. This scenario is tested by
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

**ContentSubsystem_ParseOperations_BuilderOutput_SameOperatorsAndOperands**: content built with graphics state,
shapes, marked content, kerned text, and an image parses into the 29 expected operators, with `cm` holding integers and
the reals 3000000000.0 and 0.25 and `BDC` holding its MCID property list; writing the operations gives the builder's
bytes exactly. This scenario is tested by `ContentSubsystem_ParseOperations_BuilderOutput_SameOperatorsAndOperands`.

**ContentSubsystem_ScanOperations_BuilderOutput_ToldApartAsTheOperationsRead**: the content of the parse scenario above
read in the scan mode gives 29 operations, as many as the parse, with `RG` and `k` told apart as flat colors, `Tf`,
`TJ`, `Do`, `q`, and `Q` told apart with the font and image names the parse has, every other operator as a plain
operation, and no issue. This scenario is tested by
`ContentSubsystem_ScanOperations_BuilderOutput_ToldApartAsTheOperationsRead`.

**ContentSubsystem_SerializeOperations_ParseSerializeParse_Equal**: content with a comment, CR LF and tab separators,
operators directly followed by names and arrays, a real with twelve decimals, nested dictionaries, operand keywords, an
unknown operator, an unfiltered inline image holding `EI`, and an ASCIIHex inline image ending with `>EI` parses into 11
operations without issues, and parsing the written operations gives the same operations. This scenario is tested by
`ContentSubsystem_SerializeOperations_ParseSerializeParse_Equal`.

**ContentSubsystem_InlineImages_BinaryAndAsciiData_RoundTrip** (boundary): an unfiltered image whose data is
`\nEI Q\n`, an ASCII85 image, and a JPEG image whose data holds `\nEI ` before its end marker are written between `q`
and `Q` and read back identical, with the expanded filter name `ASCII85Decode`. This scenario is tested by
`ContentSubsystem_InlineImages_BinaryAndAsciiData_RoundTrip`.

**ContentSubsystem_MalformedContent_DefectsReportedAndSkipped** (error path): content with a stray parenthesis, a
stray bracket, an array cut by an operator, an operator of 70 bytes, and an inline image without an end yields `q`,
`w`, `Tj`, `TJ`, and `BI`, and six issues of the expected kinds in order. This scenario is tested by
`ContentSubsystem_MalformedContent_DefectsReportedAndSkipped`.
