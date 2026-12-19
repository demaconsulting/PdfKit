### PdfContentBuilder

#### Verification Approach

The `PdfContentBuilder` unit is verified with unit tests in `Content/PdfContentBuilderTests.cs`. Each test builds
content over a `RecordingContentTarget`, a test double for the page or form the builder writes to, and compares the
exact content-stream text (read one character per byte, so font codes above 127 stay visible). The resource registry,
the resource cache (whose added objects go to a `TestImageCollector`), the standard fonts, the embedded synthetic font
(`PdfEmbeddedFont`, for glyph runs), images, `PdfFormXObject` (created with the target's cache), `PdfGlyphRun`, and
`PdfMatrix` are documented dependencies used as they are; nothing is mocked. `PdfSoftMaskDefinition` (and its group,
which the resource cache draws with a second builder) and `PdfShading` (with its color function and the soft mask of its
stop opacities) are documented dependencies used as they are. The shading members (`PaintShading`, `SetFillShading`, and
`SetStrokeShading`) are verified in `Content/PdfContentBuilderShadingTests.cs`, whose tests use the prefix
`PdfContentBuilder_`, an accepted part of the unit's tests like the tagging file; the guard test for `PaintShading` is
in `PdfContentBuilderTaggingTests.cs`. The pattern members (`SetFillPattern` and `SetStrokePattern`) are verified with
the `PdfTilingPattern` unit in `Content/PdfTilingPatternTests.cs` (the `PdfContentBuilder_` tests there) and the guard
test for filling with a pattern in `PdfContentBuilderTaggingTests.cs`; `PdfTilingPattern` (whose cell the resource cache
draws with a second builder) is a documented dependency used as it is. The expected Bézier coordinates and kerning
values are computed by hand from κ = 0.5522847498 and the Adobe AFM files.

The tagging members (`Tag`, `Artifact`, `PdfMarkedContentScope`, and the untagged-content guard) are verified in
`Content/PdfContentBuilderTaggingTests.cs`, whose tests use the prefix `PdfContentBuilderTagging_`; it is an accepted
part of the unit's tests, in addition to the main file `PdfContentBuilderTests.cs`. Artifact tests use the
`RecordingContentTarget`, which stands in for a page. Tag and guard tests need the document's structure builder, which
a test double does not have, and therefore a real `PdfDocument`, with its pages and forms, `PdfStructureBuilder`, and
`PdfStructureElementBuilder`, documented dependencies used as they are. The saved structure tree is not read here; the
StructureWriting subsystem test reads it back.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every operator is written with its operands: graphics state, colors, paths, painting, clipping, text, `Do`, `gs`,
  and marked content.
- Shapes have the documented Bézier control points; rounded rectangles normalize, limit the radius, leave out
  zero-length edges, and fall back to `re`.
- Text is encoded with the font in effect, kerned with the font's values, substituted or rejected as configured;
  glyphs are recorded as used only when every item of the operation is valid.
- Text shown with an embedded font by `Tj`, `TJ`, `'`, or `"` is wrapped whole in an ActualText span holding the
  shown text exactly when the recorded ToUnicode texts of its glyphs, in the order shown, do not give it back (a shared
  glyph, a glyph mapped first by a glyph run, or a `.notdef` substitute); text that maps back, empty text, and text in
  standard fonts are written without a span.
- The font in effect and the text rise follow `q` and `Q`; showing text needs a font.
- Glyph runs are written as their glyph IDs with the layout's adjustments and with `Ts` for vertical offsets, return
  to the rise in effect, record their glyphs and cluster texts, are wrapped in an ActualText span exactly when the
  recorded ToUnicode texts, in the order shown, do not give back the run's text, and are refused without an embedded
  font or with a glyph the font lacks, before anything is recorded or written.
- Images and forms are registered once per name; unfinished and foreign forms are refused.
- A graphics state is applied with `gs` under a name shared by equal states; a state with a soft mask draws the mask's
  group once per document before the name is written, and a refused state (in a path, after `Finish`, or on a disposed
  document) does not run the mask's callback or write anything, and a callback that fails leaves the target's resources
  untouched.
- A shading is painted with `sh` under a name in `/Shading` (`q /GS1 gs /Sh1 sh Q` with the soft mask of its stop
  opacity), at page level only, as drawing for the untagged-content guard, before anything is registered; a shading is a
  fill or stroke color through the pattern color space and `scn` or `SCN` with a pattern per shading and matrix, at page
  level or in a text object, and a shading with stop opacity as a color, a null shading, a path, and a finished builder
  are refused without registering anything.
- A tiling pattern is a fill or stroke color through the pattern color space and `scn` or `SCN` with a pattern stream
  per pattern and matrix, at page level or in a text object; choosing it is not drawing but filling with it is, for the
  untagged-content guard; a null pattern, a path, a clip, and a finished builder are refused without registering
  anything, and a cell that cannot be drawn is refused before anything is written.
- Operators out of place, invalid operands, and incomplete content are refused without writing; the content is stored
  once.
- A tag writes the element's type with the next marked-content identifier of the page or form, numbered per page across
  content builders, and registers the kid in call order (an integer on the element's page, a reference with `/Pg`
  elsewhere, a pending reference on a form); an element of another document or none, an ended element, and a tag in a
  path are refused without registering anything.
- Scopes end their sequence when disposed, once, in the reverse order of beginning only.
- An artifact is written as `BMC`, or as `BDC` with the type, subtype, bounding box, and attached edges; undefined
  values and a subtype without a pagination type are refused before anything is written.
- Under the throwing handling, the painting operators outside any artifact or covering sequence are refused, a clip
  that is only ended with `n` is not drawing, drawing inside an artifact or a sequence with an `/MCID` is allowed, and
  shown text, images, and forms are refused by the same check, an image or form before it is registered.

#### Test Scenarios

**PdfContentBuilder_GraphicsState_AllOperators_WrittenInOrder**: `q`, `cm` from a matrix, a translation, a scaling, and
a 90° rotation, `w`, `J`, `j`, `M`, two dash patterns, and `Q` are written as exact lines. This scenario is tested by
`PdfContentBuilder_GraphicsState_AllOperators_WrittenInOrder`.

**PdfContentBuilder_Colors_EachSpace_WritesFillAndStrokeOperators**: gray, RGB (also from 8-bit components), and CMYK
fill and stroke colors use `g`/`G`, `rg`/`RG`, and `k`/`K`. This scenario is tested by
`PdfContentBuilder_Colors_EachSpace_WritesFillAndStrokeOperators`.

**PdfColor_Factories_ValuesAndValidation**: colors report their space and components, compare by value, default to
black, format as text, and refuse components outside 0 to 1. This scenario is tested by
`PdfColor_Factories_ValuesAndValidation`.

**PdfContentBuilder_Paths_ConstructionPaintingAndClipping_WritesOperators**: `m`, `l`, `c`, `v`, `y`, `h`, `re`, `S`,
`s`, `f`, `f*`, `B`, `B*`, `b`, `b*`, `W` with `n`, and `W*` with `f` are written in order. This scenario is tested by
`PdfContentBuilder_Paths_ConstructionPaintingAndClipping_WritesOperators`.

**PdfContentBuilder_Ellipse_CircleAndEllipse_WritesFourBezierCurves**: a circle of radius 10 and an ellipse of radii 20
and 10 are four curves with control points κ·r from the axes. This scenario is tested by
`PdfContentBuilder_Ellipse_CircleAndEllipse_WritesFourBezierCurves`.

**PdfContentBuilder_RoundedRectangle_RadiusCases_WritesArcsOrRectangle** (boundary): a rectangle given from its
top-right corner is normalized, a radius larger than half the smaller side is limited to it with the vertical edges of
the resulting pill left out, a square with a large radius is four arcs without any line, and radius 0 writes `re`.
This scenario is tested by `PdfContentBuilder_RoundedRectangle_RadiusCases_WritesArcsOrRectangle`.

**PdfContentBuilder_Text_AllOperators_WrittenWithEncodedText**: `BT`, `Tf`, `Tc`, `Tw`, `Tz`, `TL`, `Tr`, `Ts`, `Td`,
`TD`, `Tm`, `T*`, `Tj` with WinAnsi codes and escaped delimiters, `'`, `"`, and `ET` are written, and the font is
`/F1`. This scenario is tested by `PdfContentBuilder_Text_AllOperators_WrittenWithEncodedText`.

**PdfContentBuilder_ShowText_Kerning_WritesAdjustmentsFromFont**: Helvetica "AVA" with kerning is `[(A) 70 (V) 80 (A)]
TJ`; "Hi" with kerning and "AV" without are `Tj`. This scenario is tested by
`PdfContentBuilder_ShowText_Kerning_WritesAdjustmentsFromFont`.

**PdfContentBuilder_ShowText_Kerning_AdjustmentsEqualNegatedGetKerning**: Times-Roman "AVA" at 8 points with kerning is
`[(A) 135 (V) 135 (A)] TJ`, and the 135 is the negated `PdfFont.GetKerning` value for each pair in thousandths of the
font size. This scenario is tested by `PdfContentBuilder_ShowText_Kerning_AdjustmentsEqualNegatedGetKerning`.

**PdfContentBuilder_ShowText_GposKerning_WritesAdjustmentsFromGpos**: with an embedded font whose GPOS kerns A V and
V B, "AVB" with kerning is a `TJ` with 90 and 40 between the glyph codes, "VA" (kerned only by the font's `kern` table)
with kerning and "AVB" without are `Tj`. This scenario is tested by
`PdfContentBuilder_ShowText_GposKerning_WritesAdjustmentsFromGpos`.

**PdfContentBuilder_ShowText_Items_WritesTextArray**: texts and adjustments from conversions and factories are written
as one `TJ` array. This scenario is tested by `PdfContentBuilder_ShowText_Items_WritesTextArray`.

**PdfContentBuilder_ShowText_ItemsWithInvalidLaterItem_RecordsNoGlyphs** (error path): with a test font whose resource
records every use, `TJ` items whose last item is a null text, an unmappable character (with rejection selected), or a
non-finite adjustment are refused without recording any glyph, and a valid call then records each of its texts once
and is the only content written. This scenario is tested by
`PdfContentBuilder_ShowText_ItemsWithInvalidLaterItem_RecordsNoGlyphs`.

**PdfTextItem_Conversions_ReportTextOrAdjustment**: a string and a number convert to a text and an adjustment item; the
default value is a zero adjustment. This scenario is tested by `PdfTextItem_Conversions_ReportTextOrAdjustment`.

**PdfContentBuilder_ShowText_UnmappableAndSymbolic_SubstitutesOrThrows**: α and β in Symbol are `(ab)`, a CJK
character in Helvetica becomes `?`, and with rejection selected it throws naming U+4E2D and writes nothing. This
scenario is tested by `PdfContentBuilder_ShowText_UnmappableAndSymbolic_SubstitutesOrThrows`.

**PdfContentBuilder_ShowText_EmbeddedFontSharedGlyph_WritesActualTextSpan**: with the synthetic embedded font, whose
space and no-break space share one glyph, "A B" is written without a span and records the space for the glyph; "A",
no-break space, "B" with `Tj`, "AV" and a no-break space kerned as a `TJ` with 80 between A and V, the items "A",
-50, and a no-break space as `TJ`, a no-break space with `'`, and one with `"` are each wrapped whole in
`/Span <</ActualText <FEFF…>>> BDC … EMC` holding the shown text in UTF-16BE, and the glyph keeps the space as its
text. This scenario is tested by `PdfContentBuilder_ShowText_EmbeddedFontSharedGlyph_WritesActualTextSpan`.

**PdfContentBuilder_ShowText_EmbeddedFontGlyphMappedByGlyphRun_WritesActualTextSpan**: after a glyph run whose cluster
maps the A glyph to A with a combining dieresis, "A" is wrapped in `/Span <</ActualText (A)>> BDC … EMC`, while "V", an
emoji beyond the Basic Multilingual Plane (one glyph for a surrogate pair), and an empty text are written without a
span, and the completed ToUnicode map keeps the glyph run's text for A. This scenario is tested by
`PdfContentBuilder_ShowText_EmbeddedFontGlyphMappedByGlyphRun_WritesActualTextSpan`.

**PdfContentBuilder_ShowText_EmbeddedFontUnmappable_WritesOriginalTextAsActualText** (error path): "A" with a CJK
character the font lacks and "A" with a lone surrogate are shown as A and `.notdef` and wrapped in spans whose
ActualText is the original text (`<FEFF00414E2D>`) and A with U+FFFD (`<FEFF0041FFFD>`); with rejection selected a CJK
character throws and writes nothing, and `.notdef` has no text in the completed map. This scenario is tested by
`PdfContentBuilder_ShowText_EmbeddedFontUnmappable_WritesOriginalTextAsActualText`.

**PdfContentBuilder_SetFont_RestoredByRestoreState_TracksFontInEffect**: a font set inside `q … Q` is gone after `Q`,
so showing text is refused until a font is set again. This scenario is tested by
`PdfContentBuilder_SetFont_RestoredByRestoreState_TracksFontInEffect`.

**PdfContentBuilder_ShowGlyphs_AdvancesAndOffsets_WritesTjAndRestoresRise**: at 10 points and a rise of 2, A, a
zero-advance dieresis moved left by 450 and up by 120, and V are written as `(A) Tj`, `3.2 Ts`, `[450 (dieresis)] TJ`,
`2 Ts`, and `[-150 (V)] TJ`; a smile lowered by 200 is written at `0 Ts` followed by `2 Ts`; a plain run is one
`Tj`. This scenario is tested by `PdfContentBuilder_ShowGlyphs_AdvancesAndOffsets_WritesTjAndRestoresRise`.

**PdfContentBuilder_ShowGlyphs_Clusters_RecordsGlyphsAndClusterText**: a run of the Z glyph for "AV" and A and the
dieresis for "A" with a combining dieresis records the glyphs 0, 1, 5, and 7, and the completed ToUnicode map gives Z
"AV" and A the two-character cluster, and no text (an empty destination) to the dieresis and `.notdef`; that run is
written inside
`/Span <</ActualText <FEFF0041005600410308>>> BDC` and `EMC`, while a run of the Z glyph alone for "AV" is written
without a span. This scenario is tested by
`PdfContentBuilder_ShowGlyphs_Clusters_RecordsGlyphsAndClusterText`.

**PdfContentBuilder_ShowGlyphs_RightToLeftVisualOrder_WritesActualTextSpan**: a run of V, B, and A for "ABV" with the
decreasing clusters 2, 1, and 0 gives each glyph its own letter in the completed ToUnicode map, which would read the
run as "VBA", so the run is written inside `/Span <</ActualText (ABV)>> BDC` and `EMC`. This scenario is
tested by `PdfContentBuilder_ShowGlyphs_RightToLeftVisualOrder_WritesActualTextSpan`.

**PdfContentBuilder_ShowGlyphs_GlyphMappedToOtherText_WritesActualTextSpan**: a run of the Z glyph for "AV" is written
without a span; a later run of the Z glyph for "VA" is written inside `/Span <</ActualText (VA)>> BDC` and
`EMC`, and the glyph keeps its first text "AV" in the resource and in the completed ToUnicode map. This scenario is
tested by `PdfContentBuilder_ShowGlyphs_GlyphMappedToOtherText_WritesActualTextSpan`.

**PdfContentBuilder_ShowGlyphs_RecordedTextsGiveRunText_WritesNoSpan**: after runs of A for "A" and V for "V", a run of
V and A for "VA" and a run of A and A for "AA" with the decreasing clusters 1 and 0 are each written as one `Tj`
without a span, because the recorded texts in the order shown give back each run's text. This scenario is tested by
`PdfContentBuilder_ShowGlyphs_RecordedTextsGiveRunText_WritesNoSpan`.

**PdfContentBuilder_ShowGlyphs_StandardFontOrUnknownGlyph_ThrowsAndRecordsNothing** (error path): a run outside a text
object and with Helvetica in effect throws `InvalidOperationException`; a null run throws `ArgumentNullException`; a
run whose last glyph ID 9 is not in the 9-glyph font throws `ArgumentException` naming it; nothing but `.notdef` is
recorded and no glyph is written. This scenario is tested by
`PdfContentBuilder_ShowGlyphs_StandardFontOrUnknownGlyph_ThrowsAndRecordsNothing`.

**PdfContentBuilder_SetTextRise_RestoredByRestoreState_TracksRiseInEffect**: after a rise of 1, and a rise of 5 inside
`q … Q`, a glyph raised by 100 units at 10 points is written at `2 Ts` and followed by `1 Ts`, the rise in effect
after `Q`. This scenario is tested by `PdfContentBuilder_SetTextRise_RestoredByRestoreState_TracksRiseInEffect`.

**PdfContentBuilder_DrawImage_UnitSquareAndPlaced_WritesDo**: an image drawn in place and placed twice, and another
image placed once, are `/Im1` and `/Im2` with `q cm Do Q` placements and two image objects. This scenario is tested by
`PdfContentBuilder_DrawImage_UnitSquareAndPlaced_WritesDo`.

**PdfContentBuilder_DrawForm_InPlaceAndPlaced_WritesDo**: a finished form drawn in place and at (30, 40) is `/Fm1`,
referring to the form's reference. This scenario is tested by `PdfContentBuilder_DrawForm_InPlaceAndPlaced_WritesDo`.

**PdfContentBuilder_DrawForm_UnfinishedOrForeign_Throws** (error path): an unfinished form throws
`InvalidOperationException` and a form of another document `ArgumentException`. This scenario is tested by
`PdfContentBuilder_DrawForm_UnfinishedOrForeign_Throws`.

**PdfContentBuilder_SetGraphicsState_EqualStates_ShareOneResource**: two equal states are `/GS1` and one dictionary; a
different state is `/GS2`. This scenario is tested by `PdfContentBuilder_SetGraphicsState_EqualStates_ShareOneResource`.

**PdfContentBuilder_SetGraphicsState_SoftMask_WritesGsAndExtGStateResource**: a state with a soft mask, the same state
again, the mask with an opacity, and the clearing mask are written as `/GS1`, `/GS1`, `/GS2`, and `/GS3`; the document
gets one group form for the mask, both dictionaries refer to it with `/G`, and the clearing state's `/SMask` is the name
`/None`. This scenario is tested by `PdfContentBuilder_SetGraphicsState_SoftMask_WritesGsAndExtGStateResource`.

**PdfContentBuilder_SetGraphicsState_SoftMaskInPathOrAfterFinish_ThrowsBeforeDrawingMask** (error path): applying a
state with a mask inside a path, and after `Finish`, throws `InvalidOperationException` without running the mask's
callback. This scenario is tested by
`PdfContentBuilder_SetGraphicsState_SoftMaskInPathOrAfterFinish_ThrowsBeforeDrawingMask`.

**PdfContentBuilder_SetGraphicsState_SoftMaskDisposedDocument_ThrowsObjectDisposedException** (error path): applying a
state with a mask on a page of a disposed document throws `ObjectDisposedException`. This scenario is tested by
`PdfContentBuilder_SetGraphicsState_SoftMaskDisposedDocument_ThrowsObjectDisposedException`.

**PdfContentBuilder_SetGraphicsState_FailingMaskCallback_LeavesResourcesUntouched** (error path): a mask whose callback
throws propagates the exception, writes nothing, and the target's resources were never requested. This scenario is
tested by `PdfContentBuilder_SetGraphicsState_FailingMaskCallback_LeavesResourcesUntouched`.

**PdfContentBuilder_PaintShading_Opaque_WritesShOperatorAndResources**: an opaque shading is written as `/Sh1 sh`, the
document gets one shading object, and `/Shading` names it `/Sh1`. This scenario is tested by
`PdfContentBuilder_PaintShading_Opaque_WritesShOperatorAndResources`.

**PdfContentBuilder_PaintShading_TwoShadingsAndRepeat_NamedOncePerShading**: two shadings and the first again are
`/Sh1`, `/Sh2`, and `/Sh1`, with two objects. This scenario is tested by
`PdfContentBuilder_PaintShading_TwoShadingsAndRepeat_NamedOncePerShading`.

**PdfContentBuilder_PaintShading_TwoPagesSameShading_OneDocumentObject**: a shading painted on two pages of one document
is one object named in both pages, and an equal shading created separately is another. This scenario is tested by
`PdfContentBuilder_PaintShading_TwoPagesSameShading_OneDocumentObject`.

**PdfContentBuilder_PaintShading_InPathTextOrAfterFinish_ThrowsInvalidOperationException** (error path): a null
shading, a shading in a path, in a text object, and after `Finish` are refused and register nothing. This scenario is
tested by `PdfContentBuilder_PaintShading_InPathTextOrAfterFinish_ThrowsInvalidOperationException`.

**PdfContentBuilder_PaintShading_StopOpacity_WritesQGsShQWithLuminosityMask**: a shading with stop opacity is written as
`q /GS1 gs /Sh1 sh Q`; the document gets the gray shading, the mask group form, a graphics state whose `/SMask` is a
luminosity mask referring to the group, and the shading. This scenario is tested by
`PdfContentBuilder_PaintShading_StopOpacity_WritesQGsShQWithLuminosityMask`.

**PdfContentBuilder_PaintShading_StopOpacityTwice_SharesExtGStateAndMaskForm**: painting it twice, and on a second
target of the document, shares the state, the group form, and the shading. This scenario is tested by
`PdfContentBuilder_PaintShading_StopOpacityTwice_SharesExtGStateAndMaskForm`.

**PdfContentBuilder_PaintShading_ExistingNames_NotOverwritten** (boundary): with `/Sh1` and `/GS1` already in the
resources, the shading is `/Sh2` and the state `/GS2`, and the existing entries are kept. This scenario is tested by
`PdfContentBuilder_PaintShading_ExistingNames_NotOverwritten`.

**PdfContentBuilder_PaintShading_InForm_RegistersInFormResources**: a shading painted in a form is named in the form's
own resources and not in those of the target. This scenario is tested by
`PdfContentBuilder_PaintShading_InForm_RegistersInFormResources`.

**PdfContentBuilder_PaintShading_DisposedDocument_ThrowsObjectDisposedException** (error path): painting a shading on a
page of a disposed document throws `ObjectDisposedException`. This scenario is tested by
`PdfContentBuilder_PaintShading_DisposedDocument_ThrowsObjectDisposedException`.

**PdfContentBuilder_SetFillShading_WritesPatternColorSpaceAndScn**: a shading as fill color is written as `/Pattern cs`
and `/P1 scn`; the pattern dictionary has `/PatternType 2` and refers to the shading, has no matrix for the identity,
and the shading is not named in `/Shading`. This scenario is tested by
`PdfContentBuilder_SetFillShading_WritesPatternColorSpaceAndScn`.

**PdfContentBuilder_SetStrokeShading_WritesUppercaseOperators**: the stroke variant is `/Pattern CS` and `/P1 SCN`. This
scenario is tested by `PdfContentBuilder_SetStrokeShading_WritesUppercaseOperators`.

**PdfContentBuilder_SetFillShading_Matrix_WrittenInPatternDictionary**: the matrix `[100 0 0 50 72 600]` is written as
the pattern's `/Matrix`. This scenario is tested by
`PdfContentBuilder_SetFillShading_Matrix_WrittenInPatternDictionary`.

**PdfContentBuilder_SetFillShading_SameAndDifferentMatrix_PatternsSharedPerMatrix**: fill and stroke with the same
shading and matrix share one pattern (`/P1`), another matrix is `/P2`, and the two patterns share one shading object.
This scenario is tested by `PdfContentBuilder_SetFillShading_SameAndDifferentMatrix_PatternsSharedPerMatrix`.

**PdfContentBuilder_SetFillShading_InTextObject_Allowed**: a shading color set inside a text object is written. This
scenario is tested by `PdfContentBuilder_SetFillShading_InTextObject_Allowed`.

**PdfContentBuilder_SetFillShading_StopOpacity_ThrowsArgumentException** (error path): a shading with stop opacity as
fill or stroke color is refused with `ArgumentException`, null with `ArgumentNullException`, and nothing is written or
registered. This scenario is tested by `PdfContentBuilder_SetFillShading_StopOpacity_ThrowsArgumentException`.

**PdfContentBuilder_SetFillShading_InPath_ThrowsInvalidOperationException** (error path): a shading color in a path,
while a clip is pending, and after `Finish` is refused before anything is registered. This scenario is tested by
`PdfContentBuilder_SetFillShading_InPath_ThrowsInvalidOperationException`.

**PdfContentBuilder_SetStrokePattern_WritesPatternColorSpaceAndSCN**: a pattern as stroke color with a scaling matrix is
written as `/Pattern CS` and `/P1 SCN`; the pattern stream has the matrix, the same pattern in a form with the identity
is a second stream without a matrix, and the form names it in its own resources. This scenario is tested by
`PdfContentBuilder_SetStrokePattern_WritesPatternColorSpaceAndSCN`.

**PdfContentBuilder_SetFillPattern_InvalidStateOrNull_ThrowsAndRegistersNothing** (error path): a null pattern, a
pattern in a path, while a clip is pending, and after `Finish` are refused before anything is registered; inside a text
object the color is written. This scenario is tested by
`PdfContentBuilder_SetFillPattern_InvalidStateOrNull_ThrowsAndRegistersNothing`.

**PdfContentBuilder_MarkedContent_AllForms_WritesBmcBdcEmc**: a property list, a tag, and an MCID inside a text object
are written as `BDC`, `BMC`, `BDC`, and `EMC`. This scenario is tested by
`PdfContentBuilder_MarkedContent_AllForms_WritesBmcBdcEmc`.

**PdfContentBuilder_Validation_OperatorsOutOfPlace_ThrowInvalidOperationException** (error path): page level refuses
`l`, `h`, painting, `W`, `ET`, text positioning and showing, `Q`, and `EMC`; a path refuses state, color, `q`, `BT`,
`cm`, and `BMC`; a pending clip accepts only painting; a text object refuses `BT`, paths, `q`, `cm`, `Do`, showing
without a font, and finishing. This scenario is tested by
`PdfContentBuilder_Validation_OperatorsOutOfPlace_ThrowInvalidOperationException`.

**PdfContentBuilder_Validation_MarkedContentAcrossTextObject_ThrowsInvalidOperationException** (error path): a sequence
begun outside cannot end in a text object, and `ET` is refused while a sequence begun inside is open. This scenario is
tested by `PdfContentBuilder_Validation_MarkedContentAcrossTextObject_ThrowsInvalidOperationException`.

**PdfContentBuilder_Validation_InvalidOperands_ThrowArgumentExceptions** (error path): non-finite numbers, a negative
line width, a miter limit below 1, invalid dash patterns, undefined enumerations, negative radii and MCID, a non-finite
adjustment, null arguments, a null text item, and property lists with a reference or a stream are refused, and nothing
is written. This scenario is tested by `PdfContentBuilder_Validation_InvalidOperands_ThrowArgumentExceptions`.

**PdfContentBuilder_Finish_IncompleteContent_ThrowsAndStoresNothing** (error path): an open path, a pending clip, an
open text object, two open `q`, and an open sequence each refuse `Finish` and store nothing; once completed, the
content is stored once. This scenario is tested by `PdfContentBuilder_Finish_IncompleteContent_ThrowsAndStoresNothing`.

**PdfContentBuilder_Finish_Twice_ThrowsAndLaterCallsRefused** (error path): after `Finish`, finishing again and drawing
are refused and the content is stored once. This scenario is tested by
`PdfContentBuilder_Finish_Twice_ThrowsAndLaterCallsRefused`.

**PdfContentBuilder_Properties_StateDepthAndTextObject_Reported**: two `q` and `BT` give depth 2 and a text object,
substitution is the default, and no resources were requested. This scenario is tested by
`PdfContentBuilder_Properties_StateDepthAndTextObject_Reported`.

**PdfContentBuilderTagging_Artifact_NoProperties_WritesBmcAndEmc**: an artifact without properties around a filled
rectangle is written as `/Artifact BMC` and `EMC`; disposing its scope twice writes one `EMC`. This scenario is tested
by `PdfContentBuilderTagging_Artifact_NoProperties_WritesBmcAndEmc`.

**PdfContentBuilderTagging_Artifact_Properties_WritesPropertyList**: a pagination artifact with the footer subtype, a
bounding box, and the bottom and left edges is written as
`/Artifact <</Type /Pagination /Subtype /Footer /BBox [1 2 3 4] /Attached [/Bottom /Left]>> BDC`, and a background
artifact as `/Artifact <</Type /Background>> BDC`. This scenario is tested by
`PdfContentBuilderTagging_Artifact_Properties_WritesPropertyList`.

**PdfContentBuilderTagging_Artifact_InvalidArguments_Refused** (error path): an undefined type, subtype, or edge flag
throws `ArgumentOutOfRangeException`, and a subtype with a layout type or with no type throws `ArgumentException`;
nothing is written. This scenario is tested by `PdfContentBuilderTagging_Artifact_InvalidArguments_Refused`.

**PdfContentBuilderTagging_Scope_Order_Enforced** (error path): with two nested artifacts, disposing the outer scope
first and finishing with scopes open are refused with `InvalidOperationException`; disposing in reverse order and then
finishing succeeds. This scenario is tested by `PdfContentBuilderTagging_Scope_Order_Enforced`.

**PdfContentBuilderTagging_Tag_ElementOfOtherDocument_Refused** (error path): a null element throws
`ArgumentNullException`, and an element tagged with a builder of a target double without a structure builder, or of
another document, throws `ArgumentException`. This scenario is tested by
`PdfContentBuilderTagging_Tag_ElementOfOtherDocument_Refused`.

**PdfContentBuilderTagging_Tag_NumbersPerPageAndRegistersKids**: on two pages, an element tagged twice on the first
page (across two content builders) and once on the second, and a second element between them, are written as
`/P <</MCID 0>>`, `/H2 <</MCID 1>>`, and `/P <</MCID 2>>` on the first page and `/P <</MCID 0>>` on the second; the
first element's kids are the integers 0 and 2 and a marked-content reference with `/MCID 0` and the second page, and
its `/Pg` is the first page. This scenario is tested by `PdfContentBuilderTagging_Tag_NumbersPerPageAndRegistersKids`.

**PdfContentBuilderTagging_Tag_InvalidState_RefusedWithoutRegistering** (error path): tagging with an ended element
and in a path throws `InvalidOperationException` and the element gets no kid; a tag begun and ended inside a text
object registers one kid. This scenario is tested by
`PdfContentBuilderTagging_Tag_InvalidState_RefusedWithoutRegistering`.

**PdfContentBuilderTagging_Tag_FormTaggedContent_RegistersPendingReference**: tagging through the builder of a form
XObject gives the element one marked-content reference with `/MCID 0` that has neither `/Stm` nor `/Pg` yet (they are
completed when the document is saved), and the element has no `/Pg`. This scenario is tested by
`PdfContentBuilderTagging_Tag_FormTaggedContent_RegistersPendingReference`.

**PdfContentBuilderTagging_Guard_DrawingOutsideTags_ThrowsExceptInsideTags** (error path): under the throwing
handling, a rectangle filled inside an artifact and one stroked inside a sequence with `/MCID 7` are drawn; a fill
inside a sequence without an identifier, and a stroke, a fill, and a fill-and-stroke outside any sequence, throw
`InvalidOperationException`; a rectangle that is only clipped and ended is not drawing. This scenario is tested by
`PdfContentBuilderTagging_Guard_DrawingOutsideTags_ThrowsExceptInsideTags`.

**PdfContentBuilderTagging_Guard_TextImageAndForm_ThrowWithoutSideEffects** (error path): under the throwing handling,
shown text (both overloads), both `DrawImage` overloads, and both `DrawForm` overloads outside any tag throw
`InvalidOperationException`; the page's resources then hold no `/XObject`, and the same builder draws the image and
form inside an artifact, after which two XObjects are named. This scenario is tested by
`PdfContentBuilderTagging_Guard_TextImageAndForm_ThrowWithoutSideEffects`.

**PdfContentBuilderTagging_Guard_PaintShading_ThrowsOutsideTagsAndWithoutSideEffects** (error path): under the throwing
handling, painting a shading, also one with stop opacity, outside any tag throws `InvalidOperationException` and the
page's resources hold no `/Shading` and no `/ExtGState`; setting a shading color is not drawing and is allowed; the same
builder paints shadings inside an artifact and inside a tag, after which two shadings are named. This scenario is
tested by `PdfContentBuilderTagging_Guard_PaintShading_ThrowsOutsideTagsAndWithoutSideEffects`.

**PdfContentBuilderTagging_Guard_FillWithPattern_ThrowsOutsideTagsAndCellCannotTag** (error path): under the throwing
handling, setting a tiling pattern is allowed but filling with it outside any tag throws `InvalidOperationException`;
inside an artifact and inside a tag the fill is written and one pattern is named; and a pattern whose cell calls `Tag`
is refused. This scenario is tested by
`PdfContentBuilderTagging_Guard_FillWithPattern_ThrowsOutsideTagsAndCellCannotTag`.
