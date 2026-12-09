### PdfContentInterpreter

#### Verification Approach

The `PdfContentInterpreter` unit is verified with unit tests in `Interpretation/PdfContentInterpreterTests.cs`. Content
is written as content-stream text and run through the `ContentTestWorld` test helper, whose resources (fonts, forms,
images, graphics states, color spaces, shadings, and property lists) are hand-built in PDF syntax and stored in the
in-memory `TestObjectResolver`; the events are recorded by `RecordingContentDevice`. The content parser, decoded fonts,
the other Interpretation units, and the page and document types are documented dependencies used as they are; nothing
is mocked. Two small devices in the test file throw from, or start a run in, the glyph event. Every expected position
is computed by hand from ISO 32000-2 §8.3 and §9.4 and written out in the test.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every operation is passed through with its location before it executes; unknown operators are reported outside
  compatibility sections.
- Operand rules: extra operands use the last ones, missing or mistyped ones skip the operation, each reported.
- Graphics state, line style, `gs`, and color operators set the state as ISO 32000-2 defines, with invalid values
  reported and skipped.
- Paths are reported in page space with the right fill, stroke, close, and rule; clips after the painting operator.
- Glyph origins, advances, boxes, and text rendering matrices follow ISO 32000-2 §9.4 for every text operator,
  spacing, scaling, rise, `TJ` adjustment, and vertical writing.
- Fonts are decoded once per interpreter; missing fonts use the fallback.
- Invisible text is flagged or skipped; clipping text is reported at `ET`.
- Marked content nests, resolves property lists, and stays balanced.
- Forms and Type 3 glyph procedures run with their matrices, clips, resources, and scopes; cycles and depth limits are
  refused; the operation limit (counting `TJ` array elements) and the glyph, image, shading, and path segment limits
  stop a fan-out; a stream's parser issues are reported once per run and the issue limit bounds the issues.
- Images, inline images, and shadings are reported as defined.
- Arguments are checked; device exceptions propagate; the interpreter stays usable.

#### Test Scenarios

**PdfContentInterpreter_Run_Operations_EventsInOrderWithLocations**: `q cm m l S Q xyz` gives one operations scope,
seven passed-through operations (the last unknown) with indexes 0 to 6, the line at (5, 5) to (15, 5) at index 4, and
an `UnknownOperator` issue at index 6 with its offset and scope. This scenario is tested by
`PdfContentInterpreter_Run_Operations_EventsInOrderWithLocations`.

**PdfContentInterpreter_Run_CompatibilitySection_UnknownOperatorsSilent**: unknown operators inside nested `BX`/`EX`
are silent; an extra `EX` and an unknown operator after the sections are reported at indexes 7 and 8. This scenario is
tested by `PdfContentInterpreter_Run_CompatibilitySection_UnknownOperatorsSilent`.

**PdfContentInterpreter_Run_OperandRules_ExtraIgnoredMissingSkipped** (error path): `cm` with seven numbers uses the
last six (doubling the scale), `cm` with one and `w` with a name are skipped; three mismatches at indexes 0 to 2. This
scenario is tested by `PdfContentInterpreter_Run_OperandRules_ExtraIgnoredMissingSkipped`.

**PdfContentInterpreter_Run_SaveRestore_StateRestoredUnderflowIgnored** (boundary): nested saves restore widths 5 and
2; an extra `Q` is reported and changes nothing. This scenario is tested by
`PdfContentInterpreter_Run_SaveRestore_StateRestoredUnderflowIgnored`.

**PdfContentInterpreter_Run_StateDepthLimit_CountedAndReportedOnce** (boundary): with a limit of 1, three saves keep
their restores balanced (widths 7, 7, 1) and the limit is reported once. This scenario is tested by
`PdfContentInterpreter_Run_StateDepthLimit_CountedAndReportedOnce`.

**PdfContentInterpreter_Run_Concatenate_MatrixTimesCtm**: `[1 0 0 1 5 5] × [2 0 0 3 10 20]` gives
`[2 0 0 3 20 35]`; a product of two scaling matrices of 1e300 is reported and skipped. This scenario is tested by
`PdfContentInterpreter_Run_Concatenate_MatrixTimesCtm`.

**PdfContentInterpreter_Run_LineStyle_StateSetInvalidSkipped**: width, cap, join, miter limit, dash, intent, and
flatness are set; cap 9, join 0.5, and a dash array with a string are reported. This scenario is tested by
`PdfContentInterpreter_Run_LineStyle_StateSetInvalidSkipped`.

**PdfContentInterpreter_Run_ExtGState_TrackedEntriesApplied**: every tracked entry of a parameter dictionary is applied
(the font from `/Font` with no resource name, fill overprint from `/OP`), the dictionary is kept, a missing one is
reported, and a second dictionary sets a soft mask, a separate fill overprint, and a blend mode array. This scenario
is tested by `PdfContentInterpreter_Run_ExtGState_TrackedEntriesApplied`.

**PdfContentInterpreter_Run_Colors_PassedThroughWithInitialValues**: ICC-based (N 3), Separation, DeviceN (two
colorants), CMYK, indexed, pattern, and pattern-with-base spaces get their initial colors; components and pattern
names replace them; device color operators set both; a missing space is reported with no color space; five `sc`
operands use the last four; `sc` alone is skipped. This scenario is tested by
`PdfContentInterpreter_Run_Colors_PassedThroughWithInitialValues`.

**PdfContentInterpreter_Run_PathConstruction_SegmentsInPageSpace**: every construction operator under a translation
gives the expected segments and points (`v` from the current point, `y` to its control point); a line without a
current point becomes a move with an issue. This scenario is tested by
`PdfContentInterpreter_Run_PathConstruction_SegmentsInPageSpace`.

**PdfContentInterpreter_Run_PathPainting_EachOperatorReported**: the nine painting operators report their fill,
stroke, close, and rule (closing ones add a close segment); `n` and painting with no path report nothing. This
scenario is tested by `PdfContentInterpreter_Run_PathPainting_EachOperatorReported`.

**PdfContentInterpreter_Run_Clipping_AppliedAtNextPaintingOperator**: a `W n` clip and a `W* f` clip are reported
after their painting operators with their rules. This scenario is tested by
`PdfContentInterpreter_Run_Clipping_AppliedAtNextPaintingOperator`.

**PdfContentInterpreter_Run_ShowText_GlyphsPositioned**: "AB" at (100, 200) in 10 point with a 0.5 em font gives
origins 100 and 105, advance (5, 0), box (100, 198) to (105, 208), the text rendering matrix, and the decoded code,
name, size, and width. This scenario is tested by `PdfContentInterpreter_Run_ShowText_GlyphsPositioned`.

**PdfContentInterpreter_Run_TextSpacing_CharacterWordAndScaling**: "A B" with `Tc` 2, `Tw` 3, and `Tz` 50 gives
origins 0, 3.5, and 8.5 (word spacing only for the space). This scenario is tested by
`PdfContentInterpreter_Run_TextSpacing_CharacterWordAndScaling`.

**PdfContentInterpreter_Run_TextLines_LeadingAndQuoteOperators**: `TL`, `T*`, `TD`, `'`, and `"` give line origins
100, 88, 68, 48, and 28, with `"` setting word and character spacing. This scenario is tested by
`PdfContentInterpreter_Run_TextLines_LeadingAndQuoteOperators`.

**PdfContentInterpreter_Run_TextMatrixAdjustmentsAndRise_Applied**: `Tm` and `[(A) -1000 (B) 500 (C)] TJ` give origins
50, 65, and 65; rise 5 raises the next glyph; a text matrix scaled by 2 doubles the advance. This scenario is tested by
`PdfContentInterpreter_Run_TextMatrixAdjustmentsAndRise_Applied`.

**PdfContentInterpreter_Run_CompositeFont_NoWordSpacingForTwoByteCodes**: two-byte codes 0x0020 of an Identity-H font
advance without word spacing and report CID and glyph ID 32. This scenario is tested by
`PdfContentInterpreter_Run_CompositeFont_NoWordSpacingForTwoByteCodes`.

**PdfContentInterpreter_Run_VerticalFont_MovesDownWithShiftedBoxes**: Identity-V glyphs move down by 10 and their box
is centered on x (95 to 105) and hangs from 189.2 to 199.2. This scenario is tested by
`PdfContentInterpreter_Run_VerticalFont_MovesDownWithShiftedBoxes`.

**PdfContentInterpreter_Run_TextOutsideTextObject_ExecutedAndReported** (error path): text shown and moved before
`BT`, `ET` without `BT`, and a nested `BT` are reported and executed. This scenario is tested by
`PdfContentInterpreter_Run_TextOutsideTextObject_ExecutedAndReported`.

**PdfContentInterpreter_Run_MissingFont_FallbackUsed** (error path): text with no font, a missing font, and a number as
font decodes with the fallback font, with three issues. This scenario is tested by
`PdfContentInterpreter_Run_MissingFont_FallbackUsed`.

**PdfContentInterpreter_Run_FontCache_LoadedOncePerInterpreter**: two runs of one interpreter share the decoded
indirect, direct, and defective fonts, whose defect is reported once. This scenario is tested by
`PdfContentInterpreter_Run_FontCache_LoadedOncePerInterpreter`.

**PdfContentInterpreter_Run_InvisibleText_FlaggedOrSkipped**: an invisible glyph is flagged, or skipped with the next
glyph still at 5. This scenario is tested by `PdfContentInterpreter_Run_InvisibleText_FlaggedOrSkipped`.

**PdfContentInterpreter_Run_TextClip_ReportedAtEndOfText**: a glyph in mode 7 is followed at `ET` by a text clip of its
box; mode 9 is reported. This scenario is tested by `PdfContentInterpreter_Run_TextClip_ReportedAtEndOfText`.

**PdfContentInterpreter_Run_MarkedContent_NestedWithProperties**: nested sequences begin and end in order, inline and
named property lists are resolved, a missing name is reported, glyphs carry Span inside P with MCID 3, and points are
reported inside P. This scenario is tested by `PdfContentInterpreter_Run_MarkedContent_NestedWithProperties`.

**PdfContentInterpreter_Run_UnbalancedMarkedContent_ReportedAndClosed** (error path): an `EMC` first and a `BMC`
never ended are reported; the open sequence ends at index -1. This scenario is tested by
`PdfContentInterpreter_Run_UnbalancedMarkedContent_ReportedAndClosed`.

**PdfContentInterpreter_Run_MarkedContentDepthLimit_CountedAndReportedOnce** (boundary): with a limit of 1 only the
outer sequence is tracked, the `EMC`s stay balanced, and the limit is reported once. This scenario is tested by
`PdfContentInterpreter_Run_MarkedContentDepthLimit_CountedAndReportedOnce`.

**PdfContentInterpreter_Run_FormXObject_MatrixBoundingBoxAndScope**: a form with matrix [2 0 0 2 10 10] drawn under a
translation by 100 runs in its own scope with its matrix, bounding box clip (110, 10) to (120, 20), path in page space
located at [2, 4], and cannot change the page's line width. This scenario is tested by
`PdfContentInterpreter_Run_FormXObject_MatrixBoundingBoxAndScope`.

**PdfContentInterpreter_Run_FormXObject_OwnOrInvokingResources**: a form finds its own font and a form without
resources the page's, and both glyphs carry the page's marked content. This scenario is tested by
`PdfContentInterpreter_Run_FormXObject_OwnOrInvokingResources`.

**PdfContentInterpreter_Run_FormCycle_ReportedNotRepeated** (error path): a self-drawing form and a pair drawing each
other each run once with a cycle issue, and every begun run ends. This scenario is tested by
`PdfContentInterpreter_Run_FormCycle_ReportedNotRepeated`.

**PdfContentInterpreter_Run_FormDepthLimit_DeeperFormsSkipped** (boundary): with a limit of 2 the third form of a chain
is refused. This scenario is tested by `PdfContentInterpreter_Run_FormDepthLimit_DeeperFormsSkipped`.

**PdfContentInterpreter_Run_OperationLimit_FanOutStopped** (boundary): forms fanning out to 10,000 paths stop at 500
operations with one issue, and every begun run ends. This scenario is tested by
`PdfContentInterpreter_Run_OperationLimit_FanOutStopped`.

**PdfContentInterpreter_Run_GlyphFanOut_Stopped** (boundary): three levels of forms fanning out to 1,000 leaf runs
that each show 2,000 glyphs stop at a glyph limit of 5,000 with exactly 5,000 glyphs, one `OperationLimitReached`
issue naming the glyph limit, every begun run ended, and fewer than 100 operations. This scenario is tested by
`PdfContentInterpreter_Run_GlyphFanOut_Stopped`.

**PdfContentInterpreter_Run_TextArrayElements_CountedAgainstLimits** (boundary): a `TJ` array of 100 adjustments and
100 one-glyph strings stops after 50 elements (25 glyphs) at an operation limit of 53, and after 30 glyphs at a glyph
limit of 30, each with one `OperationLimitReached` issue and `ET` never run. This scenario is tested by
`PdfContentInterpreter_Run_TextArrayElements_CountedAgainstLimits`.

**PdfContentInterpreter_Run_ImageFanOut_Stopped** (boundary): two levels of forms fanning out to 100 leaf runs that
each paint an image XObject and an inline image stop at an image limit of 50 with exactly 50 images (25 inline), one
`OperationLimitReached` issue naming the image limit, and every begun run ended. This scenario is tested by
`PdfContentInterpreter_Run_ImageFanOut_Stopped`.

**PdfContentInterpreter_Run_ShadingFanOut_Stopped** (boundary): a form painting a shading ten times, drawn ten times,
stops at a shading limit of 20 with exactly 20 shadings and one `OperationLimitReached` issue naming the shading limit.
This scenario is tested by `PdfContentInterpreter_Run_ShadingFanOut_Stopped`.

**PdfContentInterpreter_Run_PathSegmentFanOut_Stopped** (boundary): a form painting a path of 100 rectangles ten
times, drawn ten times, stops at a path segment limit of 1,000 after the form's bounding box clip and nine paths (901
segments), with one `OperationLimitReached` issue naming the limit and every begun run ended; a clip of two
rectangles uses a limit of 2, so the following paint stops the run. This scenario is tested by
`PdfContentInterpreter_Run_PathSegmentFanOut_Stopped`.

**PdfContentInterpreter_Run_IssueFanOut_ReportedOnceAndLimited** (boundary): a form with two stray parentheses and an
unknown operator, drawn 100 times, reports the two syntax errors once and the unknown operator 100 times by default
(issue limit 10,000); with an issue limit of 10 it reports ten issues and one `IssueLimitReached` while all 100 paths
are still painted; with an issue limit of 0 and an operation limit of 50 it reports `IssueLimitReached` and then
`OperationLimitReached`. This scenario is tested by `PdfContentInterpreter_Run_IssueFanOut_ReportedOnceAndLimited`.

**PdfContentInterpreter_Run_Images_XObjectAndInline**: an image mask XObject and an inline image are reported with
their stream or operation, dictionary (expanded), name, identifier, data, placement, and outline; a PostScript XObject
is ignored; a number and an unknown subtype are reported. This scenario is tested by
`PdfContentInterpreter_Run_Images_XObjectAndInline`.

**PdfContentInterpreter_Run_Shading_ReportedWithResource**: `sh` reports the shading dictionary and name; a missing one
is reported. This scenario is tested by `PdfContentInterpreter_Run_Shading_ReportedWithResource`.

**PdfContentInterpreter_Run_Type3Glyph_ProcedureRunWithFontMatrix**: glyph a is reported, then its procedure runs in a
Type 3 glyph scope with matrix scale 0.01 and fills (100, 100) to (105, 105); glyph b follows at 105. This scenario is
tested by `PdfContentInterpreter_Run_Type3Glyph_ProcedureRunWithFontMatrix`.

**PdfContentInterpreter_Run_Type3Recursion_CycleAndDepthBounded** (error path, boundary): a glyph procedure that shows
itself is not run again; with a depth of 1 a glyph shown by a procedure is not interpreted. This scenario is tested by
`PdfContentInterpreter_Run_Type3Recursion_CycleAndDepthBounded`.

**PdfContentInterpreter_Run_Type3Options_ProceduresSkipped**: procedures do not run with interpretation off or in
modes 3 and 7; a code without a procedure and `d0` on the page are reported. This scenario is tested by
`PdfContentInterpreter_Run_Type3Options_ProceduresSkipped`.

**PdfContentInterpreter_Run_ContentDefects_ReportedWithLocation** (error path): a form with an unknown filter is
skipped with an `UnreadableContent` issue at the `Do`; a form's syntax error is located in the form. This scenario is
tested by `PdfContentInterpreter_Run_ContentDefects_ReportedWithLocation`.

**PdfContentInterpreter_Run_Page_PageScopeAndInitialTransform**: a page runs in a page scope with the page, its object
identifier, crop box, and the initial scaling, and its rectangle's location precedes the page's `re` operation. This
scenario is tested by `PdfContentInterpreter_Run_Page_PageScopeAndInitialTransform`.

**PdfContentInterpreter_RunForm_FormOnItsOwn_RootScope**: a form run on its own is the root scope, clipped, with both
matrices applied and its location path [2]. This scenario is tested by
`PdfContentInterpreter_RunForm_FormOnItsOwn_RootScope`.

**PdfContentInterpreter_Arguments_Invalid_Throw** (error path): null devices, pages, operations, resolvers, and forms,
negative limits (including negative glyph, image, shading, path segment, and issue limits), and operation lists holding
null are refused; the default operation, glyph, image, shading, path segment, and issue limits are 50,000,000,
1,000,000, 100,000, 100,000, 10,000,000, and 10,000. This scenario is tested by
`PdfContentInterpreter_Arguments_Invalid_Throw`.

**PdfContentInterpreter_Run_DeviceExceptions_PropagateAndInterpreterReusable** (error path): a device's exception
propagates, a run started from a device is refused, and the interpreter runs again afterwards. This scenario is tested
by `PdfContentInterpreter_Run_DeviceExceptions_PropagateAndInterpreterReusable`.
