### PdfContentInterpreter

#### Verification Approach

The `PdfContentInterpreter` unit is verified with unit tests in `Interpretation/PdfContentInterpreterTests.cs`, and the
budgets and statistics in `Interpretation/PdfInterpreterBudgetTests.cs`, whose content has known counts and whose fonts
have CMaps of known decoded size. Content is written as content-stream text and run through the `ContentTestWorld` test
helper, whose resources (fonts, forms, images, graphics states, color spaces, shadings, and property lists) are
hand-built in PDF syntax and stored in the in-memory `TestObjectResolver`; the events are recorded by
`RecordingContentDevice`. The content parser, decoded fonts, the other Interpretation units, and the page and document
types are documented dependencies used as they are; nothing is mocked. Small devices in the test file throw from, start
a run in, or mirror the saved states from, the glyph and state events, and one starts a second interpreter that shares a
cache from its paint event. Every expected position is computed by hand from ISO 32000-2 §8.3 and §9.4 and written out
in the test. Cancellation tests use a token that is cancelled before the call, or the `CancelAfterContentDevice` test
double, which cancels a `CancellationTokenSource` after it has been shown a given number of operations or glyphs and
counts the operations, glyphs, and content runs begun and ended; they assert counts within the polling interval, never
timing.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every operation is passed through with its location before it executes; unknown operators are reported outside
  compatibility sections. A device that overrides `AfterOperation` also receives each operation after it ran, with
  the resulting state and whether it was executed.
- Operand rules: extra operands use the last ones, missing or mistyped ones skip the operation, each reported; `sc` and
  `SC` take as many numbers as the current color space has components, and report once per run their use with a
  Separation, DeviceN, ICC-based, or Pattern space.
- Graphics state, line style, `gs`, and color operators set the state as ISO 32000-2 defines, with invalid values
  reported and skipped.
- Paths are reported in page space with the right fill, stroke, close, and rule; clips after the painting operator.
- Glyph origins, advances, boxes, and text rendering matrices follow ISO 32000-2 §9.4 for every text operator,
  spacing, scaling, rise, `TJ` adjustment, and vertical writing.
- Fonts are decoded once per cache (the interpreter's own, or one shared); missing fonts use the fallback; a font
  stream several fonts share is decoded once, the font streams of a run count against the font limit of the
  interpreter that loads them, and a font loaded without a stream beyond it is reported naming the limit and loaded
  again in the next run.
- Invisible text is flagged or skipped; clipping text (modes 4 to 7) is reported at `ET` with its estimated boxes and
  its glyphs; other clips have no glyphs.
- A page whose `/Contents` lists a dangling reference or a non-stream value runs its readable streams and reports one
  unreadable-content issue per bad entry, before the content's own issues.
- Every `q` and `Q` is reported as a save or restore event that tells what the interpreter did: stored or not, applied
  or not, the depth, and the cause, also when operations are not reported; saves beyond the depth limit are not stored
  and their restores are not applied, a restore without a save in the same content (also in a form drawn inside a save)
  is not applied, and the states a content stream leaves saved are restored one event each, innermost first, before the
  content run ends; a device that mirrors the events agrees with the interpreter's transformation at every paint of 300
  nested saves, where a mirror derived from the operations does not.
- A second interpreter created in a device callback with the same cache reuses the fonts of the run it was started
  from and the run it was started from reuses its fonts; without a shared cache each loads its own; a nested run cannot
  change the font limit of the run it was started from; a null cache is refused; the constructors of 0.1.0-beta.1 keep
  binding; a run started on the running interpreter is refused with an error that names the cache.
- Marked content nests, resolves property lists, and stays balanced.
- Forms and Type 3 glyph procedures run with their matrices, clips, resources, and scopes; cycles and depth limits are
  refused; the operation limit (counting `TJ` array elements) and the glyph, image, shading, and path segment limits
  stop a fan-out; a stream's parser issues are reported once per run and the issue limit bounds the issues.
- Work proportional to an operand is done once per run and shared: inline image parameters (after the image is
  counted), dash arrays (elements counted), graphics state parameter dictionaries, resource lookups, and form
  parameters; dash arrays over 1,024 elements and name operands over 255 characters are skipped with an issue.
- The decoded bytes and parsed values of every stream of a run count against the content limits; a stream beyond them,
  or that cannot be read, is skipped as unreadable on each execution without being decoded again.
- A device's stop request ends the run without an issue, and the next run starts afresh.
- Images, inline images, and shadings are reported as defined; every abbreviated inline image key, color space name,
  and filter name of ISO 32000-2 Tables 91 and 92 is expanded in the event dictionary.
- A pattern named by `scn` or `SCN` is resolved from the resources active at that operator and kept in the color
  state; an undefined one is reported and leaves the pattern null.
- A soft mask set by `gs` is typed with the CTM of that operator (not the later one), its subtype, group form,
  backdrop, and transfer function, the raw dictionary is unchanged and the same instance, `/None` clears both, and a
  mask without a group form is reported once.
- A transparency group form starts with alpha 1, blend mode Normal, and no soft mask, and the invoking values are
  restored after it and reported as the invoking state of the scope event; other forms and Type 3 glyphs inherit them;
  the options turn the reset off; nested groups each reset.
- Color operators after `d1` in a Type 3 glyph procedure, and in the root form run of an uncolored tiling pattern cell,
  are ignored without an issue; `d0` procedures, colored cells, and ordinary forms keep them.
- Arguments are checked; device exceptions propagate; the interpreter stays usable.
- Every issue has a stable code (the general code of its kind, or a finer one where the reason is known: missing and
  invalid resources with their category and name, text before a font, a line without a current point); an extraction
  issue made from a content issue keeps it.
- Every limit issue names the option and its configured value, and a font defect issue carries the font and its
  resource name, so that a device can report each warning of the font; issues that are not about a limit or a font
  carry neither.
- A cancelled token stops every run method with `OperationCanceledException`: before any event when it is cancelled
  before the call, and within `CancellationCheckInterval` (64) operations, glyphs, or array elements after it is
  cancelled during the run, also inside nested forms and a long `TJ` array; the runs that were open are ended,
  innermost first, with the marked content and saved states each left open closed as for a requested stop, before the
  exception leaves, and the interpreter is left idle and runs again normally.

#### Test Scenarios

**PdfContentInterpreter_Run_Operations_EventsInOrderWithLocations**: `q cm m l S Q xyz` gives one operations scope,
seven passed-through operations (the last unknown) with indexes 0 to 6, the line at (5, 5) to (15, 5) at index 4, and
an `UnknownOperator` issue at index 6 with its offset and scope. This scenario is tested by
`PdfContentInterpreter_Run_Operations_EventsInOrderWithLocations`.

**PdfContentInterpreter_Run_AfterOperation_ReportsResultingStateAfterTheOperation**: a device overriding both
`Operation` and `AfterOperation` runs `/CS0 cs 0.25 g /Fm1 Do xyz /Bad w`: at `cs` the fill color is `/DeviceGray 0`
before and `/CS0 1` after, at `g` `/CS0 1` before and `/DeviceGray 0.25` after, and `Do` is reported after the form's
`rg` and the form's `EndContent` with the invoking color `/DeviceGray 0.25` again; the unknown `xyz` and the `w` with a
name operand are reported with `IsExecuted` false and the state unchanged. A device without the override does not
observe executed operations, and with `ReportOperations` off none is reported. This scenario is tested by
`PdfContentInterpreter_Run_AfterOperation_ReportsResultingStateAfterTheOperation`.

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

**PdfContentInterpreter_Run_ExtGStateAlphaOutOfRange_ClampedWithIssue** (error path): `/CA 2` and `/ca -1` apply as 1
and 0 with one `OperandMismatch` issue each, reported once although the dictionary is applied twice, and in-range
alphas 0 and 1 are untouched. This scenario is tested by
`PdfContentInterpreter_Run_ExtGStateAlphaOutOfRange_ClampedWithIssue`.

**PdfContentInterpreter_Run_SoftMask_TransformIsGsTimeCtm**: a soft mask applied at CTM [0.5 0 0 0.5 10 10] keeps that
matrix as `SoftMask.Transform` for a paint at that CTM and for one after `2 0 0 2 0 0 cm` (whose own CTM is
[1 0 0 1 10 10]), with the same instance for both; applying the same cached dictionary again after the `cm` captures
[1 0 0 1 10 10] with the same group and dictionary; no issues. This scenario is tested by
`PdfContentInterpreter_Run_SoftMask_TransformIsGsTimeCtm`.

**PdfContentInterpreter_Run_SoftMask_SubtypeGroupBackdropTransfer**: an alpha mask gives its subtype, the very group
form, the backdrop [0.5, 1], and `/Identity` as written; a luminosity mask without a backdrop gives a null backdrop and
its function dictionary; an unknown subtype, a backdrop holding a name, and a backdrop of 33 numbers give `Unknown` and
a null backdrop and no transfer function, without issues. This scenario is tested by
`PdfContentInterpreter_Run_SoftMask_SubtypeGroupBackdropTransfer`.

**PdfContentInterpreter_Run_SoftMask_NoneClears**: `/SMask /None` inside `q` clears `RawSoftMask` and `SoftMask`, and
`Q` restores both to the very instance that was set. This scenario is tested by
`PdfContentInterpreter_Run_SoftMask_NoneClears`.

**PdfContentInterpreter_Run_SoftMask_RawDictionaryUnchanged**: `RawSoftMask` is the `/SMask` dictionary of the parameter
dictionary and the typed value's `Dictionary` is that same instance. This scenario is tested by
`PdfContentInterpreter_Run_SoftMask_RawDictionaryUnchanged`.

**PdfContentInterpreter_Run_SoftMask_MissingGroup_Reported** (error path): a mask without `/G` and one whose `/G` is not
a stream are set without a group, each reported once as `MissingResource` however often it is applied. This scenario is
tested by `PdfContentInterpreter_Run_SoftMask_MissingGroup_Reported`.

**PdfContentInterpreter_Run_Colors_PassedThroughWithInitialValues**: ICC-based (N 3), Separation, DeviceN (two
colorants), CMYK, indexed, pattern, and pattern-with-base spaces get their initial colors; components and pattern
names replace them (the two defined patterns are resolved to their dictionaries); device color operators set both; a
missing space is reported with no color space; five `sc` operands in that unknown space are all used; `sc` alone is
skipped. This scenario is tested by
`PdfContentInterpreter_Run_Colors_PassedThroughWithInitialValues`.

**PdfContentInterpreter_Run_SimpleColorOperands_AsManyAsTheSpaceHasComponents**: five `sc` and `SC` operands in a
five-colorant DeviceN space keep all five components (fill and stroke); three in an ICC-based RGB space keep three; four
in `DeviceRGB` use the last three with one `OperandMismatch` ("1 more operands"); 33 in a DeviceN space with 40
colorants keep 32 with one surplus; 33 `sc` operands in a space the resources do not define are all kept, with no
fixed limit; the use of `sc` in a DeviceN or ICC-based space is reported once as
`OperatorOutOfContext`, not once per operator. This scenario is tested by
`PdfContentInterpreter_Run_SimpleColorOperands_AsManyAsTheSpaceHasComponents`.

**PdfContentInterpreter_Run_PatternColor_PatternResolved**: `scn` and `SCN` with a tiling pattern (a stream), a shading
pattern (a dictionary), and a pattern-color-space color with components resolve the named pattern to the very object
the resources define, for filling and stroking; an undefined name keeps `PatternName` with a null `Pattern` and reports
one `MissingResource`; a device color or `sc` drops the pattern; inside a form with its own `/Pattern` resources the
same name resolves to the form's pattern. This scenario is tested by
`PdfContentInterpreter_Run_PatternColor_PatternResolved`.

**PdfContentInterpreter_Run_Type3D1_ColorOperatorsIgnored**: a `d1` glyph whose procedure sets `rg`, `RG`, and `cs`
after the metrics paints with the text's blue fill and the default stroke, a `d0` glyph keeps its own red, the page's
color after the glyphs is still blue, and nothing is reported. This scenario is tested by
`PdfContentInterpreter_Run_Type3D1_ColorOperatorsIgnored`.

**PdfContentInterpreter_Run_Type3D1_LockCoversOwnContentOnly**: in a glyph that sets a color before `d1`, then another
after it and draws a form, the form's own color applies (green) and the glyph's color before `d1` applied (red), with no
issue. This scenario is tested by `PdfContentInterpreter_Run_Type3D1_LockCoversOwnContentOnly`.

**PdfContentInterpreter_Run_RunForm_PaintType2Cell_ColorOperatorsIgnored**: running a pattern cell with `/PatternType 1`
and `/PaintType 2` on its own paints with the initial color, while a `/PaintType 1` cell and an ordinary form run on
their own take the red they set, and none reports an issue. This scenario is tested by
`PdfContentInterpreter_Run_RunForm_PaintType2Cell_ColorOperatorsIgnored`.

**PdfContentInterpreter_Run_PathConstruction_SegmentsInPageSpace**: every construction operator under a translation
gives the expected segments and points (`v` from the current point, `y` to its control point); a line without a
current point becomes a move with an issue. This scenario is tested by
`PdfContentInterpreter_Run_PathConstruction_SegmentsInPageSpace`.

**PdfContentInterpreter_Run_ClosePathWithoutSubpath_ReportedAsOutOfContext** (error path): `h` on an empty path and `h`
after a painted path are each skipped with an `OperatorOutOfContext` issue, and `h` inside a subpath adds its close
segment without an issue. This scenario is tested by
`PdfContentInterpreter_Run_ClosePathWithoutSubpath_ReportedAsOutOfContext`.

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

**PdfContentInterpreter_Run_TextClipModes_ClipEventCarriesGlyphs**: for each of the modes 4, 5, 6, and 7, "A" in one
text object and "BC" in the next give two text clips whose `Glyphs` equal the glyph events shown in their text object
(one, then two), all in that mode, while the path of the second clip holds eight points, the four corners of each
glyph's quad. This scenario is tested by `PdfContentInterpreter_Run_TextClipModes_ClipEventCarriesGlyphs`.

**PdfContentInterpreter_Run_NonTextClip_GlyphsNull**: a `W n` path clip and the bounding box clip of a drawn form
have no glyphs. This scenario is tested by `PdfContentInterpreter_Run_NonTextClip_GlyphsNull`.

**PdfContentInterpreter_Run_SaveRestore_EventsMirrorOperators**: `q 1 0 0 1 5 0 cm q Q Q` gives two stored saves at
depths 1 and 2 and two applied restores at depths 1 and 0, all caused by the operator, at operation indexes 0, 2, 3,
and 4, with the states saved (translation 0, then 5) and restored (5, then 0), and every depth equal to the size of a
mirror kept by the push-when-stored, pop-when-applied rule. This scenario is tested by
`PdfContentInterpreter_Run_SaveRestore_EventsMirrorOperators`.

**PdfContentInterpreter_Run_SaveRestore_UnbalancedRestore_AppliedFalse** (error path): `Q q Q` gives a restore that
applies nothing at depth 0, then a stored save and an applied restore; a page that saves and draws a form whose content
is `Q` gives a restore in the form that applies nothing and leaves the depth at 1, then the page's applied restore. This
scenario is tested by `PdfContentInterpreter_Run_SaveRestore_UnbalancedRestore_AppliedFalse`.

**PdfContentInterpreter_Run_SaveRestore_ExcessSavesBeyondLimit_StoredFalseAndExcessRestoresNotApplied** (boundary): a
paint, then 300 times (`q`, a translation by 1, a paint), then 300 times (`Q`, a paint) give 601 paints; a device that
mirrors only the state events has the interpreter's translation at every paint and a depth equal to the event's at
every event; 256 saves are stored and the other 44 (at depth 256) are not; 256 restores are applied and the 44 first
restores (at depth 256) are not; the maximum depth is 256; a mirror derived from the `q` and `Q` operations differs at
exactly those 44 paints; and the depth limit is reported once as `StateDepthExceeded`. This scenario is tested by
`PdfContentInterpreter_Run_SaveRestore_ExcessSavesBeyondLimit_StoredFalseAndExcessRestoresNotApplied`.

**PdfContentInterpreter_Run_SaveRestore_FrameEnd_UnwindsEachSavedStateOnce**: a form that saves twice with a
translation between, drawn from a page that ends with two saves left, gives the restores of the form's two states
(depths 2 and 1, cause frame end, innermost first, the first holding the state saved by the second `q`, at operation
index -1 of the form) between the form's last operation and its end, and the restores of the page's two states
(depths 1 and 0) before the end of the page; the mirror ends empty. This scenario is tested by
`PdfContentInterpreter_Run_SaveRestore_FrameEnd_UnwindsEachSavedStateOnce`.

**PdfContentInterpreter_Run_SaveRestore_FrameEnd_EndEventCarriesRestoredState** (boundary): root content that
translates by 4, saves, translates by 3 more, and never restores gives an end-of-content event whose state has the
translation 4, the state of the save, the same as the frame-end restore reported. This scenario is tested by
`PdfContentInterpreter_Run_SaveRestore_FrameEnd_EndEventCarriesRestoredState`.

**PdfContentInterpreter_Run_SaveRestore_StateEventsRaisedWithReportOperationsOff**: with `ReportOperations` false, `q Q`
still gives the save and the restore. This scenario is tested by
`PdfContentInterpreter_Run_SaveRestore_StateEventsRaisedWithReportOperationsOff`.

**PdfContentInterpreter_Cache_NestedRun_SharesFontInstance**: an outer run shows F1, paints (which starts a second
interpreter with the same cache that shows F1 and F2), then shows F2; the second run's F1 glyph has the very font
instance of the outer run's, and the outer run's F2 glyph has the instance the second run loaded; no issues. This
scenario is tested by `PdfContentInterpreter_Cache_NestedRun_SharesFontInstance`.

**PdfContentInterpreter_Cache_SeparateInstancesWithoutCache_LoadSeparately**: the same nested run with an interpreter
that has no shared cache decodes its own instance of the font. This scenario is tested by
`PdfContentInterpreter_Cache_SeparateInstancesWithoutCache_LoadSeparately`.

**PdfContentInterpreter_Cache_NestedRun_DoesNotResetOuterFontBudget** (boundary): fonts D1 to D3 each have a
100,000-byte ToUnicode CMap; the outer run has a font limit of 150,000 bytes, loads D1, starts a second interpreter
with the shared cache and the default limit that loads D3 (mapping A to X), then shows D2: the outer run has 50,000
bytes left, so D2 is loaded without its CMap (text "XA") and reported once naming `MaxFontBytes`, and the second run has
no issue. This scenario is tested by `PdfContentInterpreter_Cache_NestedRun_DoesNotResetOuterFontBudget`.

**PdfInterpreterOptions_Limits_NegativeRefusedWhenSetZeroAccepted** (error path): each limit of the interpreter options
refuses a negative value from its `init` accessor, zero is accepted, and the default options are one shared instance.
This scenario is tested by `PdfInterpreterOptions_Limits_NegativeRefusedWhenSetZeroAccepted`.

**PdfContentInterpreter_Cache_NullArgument_PrivateCacheAndNullDeviceThrows** (error path): a null cache gives the
interpreter a cache of its own and a null device is refused with `ArgumentNullException` naming the parameter. This
scenario is tested by `PdfContentInterpreter_Cache_NullArgument_PrivateCacheAndNullDeviceThrows`.

**PdfContentInterpreter_Cache_ExistingConstructorShapes_StillBind**: the device alone, the device with null options, and
the device with options compile and run, with the default options or the ones given. This scenario is tested by
`PdfContentInterpreter_Cache_ExistingConstructorShapes_StillBind`.

**PdfContentInterpreter_Run_SameInstanceFromDevice_ThrowsInvalidOperationNamingCache** (error path): a run started on
the interpreter from its device's glyph event throws `InvalidOperationException` whose message names the cache. This
scenario is tested by `PdfContentInterpreter_Run_SameInstanceFromDevice_ThrowsInvalidOperationNamingCache`.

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

**PdfContentInterpreter_Run_GroupForm_ResetsTransparencyAndExposesInvokingState**: with fill alpha 0.5, stroke alpha
0.4, `/Multiply`, a soft mask, and `/AIS true` set, a transparency group form with matrix [2 0 0 2 0 0] sees alpha 1 and
1, `/Normal`, no soft mask (raw and typed), and `/AIS` still true, under its own matrix; its begin event's invoking
state holds 0.5, 0.4, `/Multiply`, the page's very soft mask, and the identity transformation, and the end event holds
the same invoking state and the restored state; the page's paint after the form sees the original values again; no
issues. This scenario is tested by `PdfContentInterpreter_Run_GroupForm_ResetsTransparencyAndExposesInvokingState`.

**PdfContentInterpreter_Run_NonGroupForm_InheritsTransparency**: a form without `/Group` and one whose group has another
subtype see the invoking alpha, blend mode, and soft mask, are not group scopes (no flags, no color space), and still
report the invoking state. This scenario is tested by `PdfContentInterpreter_Run_NonGroupForm_InheritsTransparency`.

**PdfContentInterpreter_Run_Type3Glyph_InheritsTransparency**: a Type 3 glyph procedure shown with alpha 0.5 and a soft
mask paints with them, its scope is not a group, and its begin event reports the invoking state. This scenario is
tested by `PdfContentInterpreter_Run_Type3Glyph_InheritsTransparency`.

**PdfContentInterpreter_Run_GroupScope_Properties**: forms with a full group (isolated, knockout, an array color space),
a group with only the subtype, and a group whose color space is a reference give the flags and the resolved color space,
false and null for absent entries; a group form run on its own is a group scope with no invoking state and the initial
alpha; the operation-list root scope is not a group. This scenario is tested by
`PdfContentInterpreter_Run_GroupScope_Properties`.

**PdfContentInterpreter_Run_ResetGroupTransparencyOff_KeepsOuterValues**: with `ResetGroupTransparency` false a group
form sees the invoking alpha, blend mode, and soft mask, its scope is still a group, and its events still report the
invoking state; the default options reset. This scenario is tested by
`PdfContentInterpreter_Run_ResetGroupTransparencyOff_KeepsOuterValues`.

**PdfContentInterpreter_Run_NestedGroups_EachResets**: an outer group that sets alpha 0.25 and `/Screen`, draws an inner
group, and paints again gives 0.25 / `/Screen`, 1 / `/Normal` in the inner group, and 0.25 / `/Screen` after it; the
outer group's invoking state holds 0.5 and the inner group's holds 0.25 and `/Screen`. This scenario is tested by
`PdfContentInterpreter_Run_NestedGroups_EachResets`.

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

**PdfContentInterpreter_Run_InlineImageFanOut_CountedFirstAndExpandedOnce** (boundary): a form painting ten inline
images of 103 parameters, drawn ten times, gives 100 images sharing ten expanded dictionaries (one per operation) with
full keys; with an image limit of 0 the run stops naming the image limit before any expansion is counted; the 110
operations and 1,030 parameter entries read once stop the run at an operation limit of 1,139 and fit 1,140. This
scenario is tested by `PdfContentInterpreter_Run_InlineImageFanOut_CountedFirstAndExpandedOnce`.

**PdfContentInterpreter_Run_DashFanOut_ReadOnceCountedAndCapped** (boundary): a form setting five dash arrays of 100
elements and stroking after each, drawn ten times, gives 50 paths sharing five patterns of 100 lengths; the 210
operations and 500 elements read once stop the run at an operation limit of 709 and fit 710; a dash array of 1,025
elements is skipped with an `OperandMismatch` issue naming its length and the line stays solid. This scenario is tested
by `PdfContentInterpreter_Run_DashFanOut_ReadOnceCountedAndCapped`.

**PdfContentInterpreter_Run_ExtGStateFanOut_ReadOnceDashCapped** (boundary): a graphics state with a dash and a line
width and one with a 1,025-element dash and another width, applied in turn and again, give line widths 2, 3, 3, one
dash pattern instance throughout (the long dash ignored), and one `OperandMismatch` issue when the long dictionary is
first read. This scenario is tested by `PdfContentInterpreter_Run_ExtGStateFanOut_ReadOnceDashCapped`.

**PdfContentInterpreter_Run_ContentLimits_StreamsBeyondSkipped** (boundary, error path): with a parsed content limit
of 1,000 units, Flate forms N1 and N2 run on both draws while N3 (beyond the limit) is skipped on each draw with the
same `UnreadableContent` message naming `MaxContentValues`, and a small form drawn afterwards is unreadable because the
limit is spent; with a decoded content limit of 5,000 bytes, a Flate form of 10,000 spaces is skipped on both draws
naming `MaxContentBytes`; a form whose `/Filter` names 17 filters is unreadable; the defaults are 67,108,864 bytes and
8,388,608 units. This scenario is tested by `PdfContentInterpreter_Run_ContentLimits_StreamsBeyondSkipped`.

**PdfContentInterpreter_Run_HostileFlateContent_SkippedWithinDefaultLimit** (error path): a Flate form of 80 MiB of
spaces (about 80 KiB compressed), drawn with the default options, exceeds the 64 MiB default; the run reports exactly
one `UnreadableContent` issue naming `MaxContentBytes` and begins no content for the form. This scenario is tested by
`PdfContentInterpreter_Run_HostileFlateContent_SkippedWithinDefaultLimit`.

**PdfContentInterpreter_Run_FontLimits_SharedStreamsReadOnce** (boundary, error path): with a font limit of 150,000
bytes, three fonts sharing one Flate ToUnicode CMap of 100,000 bytes all show A as X without issues (the CMap decoded
once); three fonts with a copy each, shown twice in one run, give X, A, A, X, A, A with two issues naming
`MaxFontBytes`; in a second run of the same interpreter, the first font is kept, the second loads again within the new
limit, and the third again does not fit, giving XXA and one such issue; the default limit is 268,435,456 bytes. This
scenario is tested by `PdfContentInterpreter_Run_FontLimits_SharedStreamsReadOnce`.

**PdfContentInterpreter_Run_LongNameOperand_Skipped** (boundary): `Do` with a 256-character name is skipped with an
`OperandMismatch` issue that does not repeat the name, and `Do` with a 255-character name is looked up and reported
missing. This scenario is tested by `PdfContentInterpreter_Run_LongNameOperand_Skipped`.

**PdfContentInterpreter_Run_DeviceRequestsStop_RunEnds** (boundary): a device that asks to stop at the 15th glyph of
a form drawn ten times ends the run there with the page and both forms begun and ended and no issue; run again, the
request is cleared and all 100 glyphs are shown. This scenario is tested by
`PdfContentInterpreter_Run_DeviceRequestsStop_RunEnds`.

**PdfContentInterpreter_Run_Images_XObjectAndInline**: an image mask XObject and an inline image are reported with their
stream or operation, dictionary (expanded), name, identifier, data, placement, outline, and bounds; a PostScript XObject
is ignored; a number and an unknown subtype are reported. This scenario is tested by
`PdfContentInterpreter_Run_Images_XObjectAndInline`.

**PdfContentInterpreter_Run_InlineImage_EventDictionaryFullKeysAndNames**: an inline image written with every Table 91
key (`W H BPC CS F D DP IM I L`), an Indexed color space with the abbreviated base (`[/I /RGB …]`), a filter array
(`[/AHx /Fl]`), and the unabbreviated `/Intent` gives one image event whose dictionary has exactly the eleven full keys,
the names inside both arrays expanded, every other value as written, and an operation that still holds the parameters
as written. This scenario is tested by `PdfContentInterpreter_Run_InlineImage_EventDictionaryFullKeysAndNames`.

**PdfContentInterpreter_Run_InlineImage_NameAbbreviationsExpanded**: each color space abbreviation (`G`, `RGB`, `CMYK`,
`I`) and each filter abbreviation (`AHx`, `A85`, `LZW`, `Fl`, `RL`, `CCF`, `DCT`) of Table 92, written as a name and as
the only element of an array, is expanded to its full name in the event dictionary. This scenario is tested by
`PdfContentInterpreter_Run_InlineImage_NameAbbreviationsExpanded`, one theory case per abbreviation.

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

**PdfContentInterpreter_Run_IssueCodes_StableCodesWithResourceDetails**: content that shows text before a font, selects
a missing font, draws an undefined XObject and one that is not a stream, selects a font resource that is not a font,
draws a line without a current point, runs an unknown operator, and uses `sc` in a Separation space gives, in order,
`text.no-font`, `resource.missing` (category `Font`, name `F9`), `resource.missing` (`XObject`, `Nope`),
`resource.invalid` (`XObject`, `NoStream`), `resource.invalid` (`Font`, `NotFont`), `content.no-current-point`,
`content.unknown-operator`, and `content.color-operator-space`; issues that are not about a resource name none; an issue
without a finer code has the general code of its kind; the extraction issue mapped from the undefined XObject keeps
`resource.missing` and names `resourceCategory` and `resourceName` in its context. This scenario is tested by
`PdfContentInterpreter_Run_IssueCodes_StableCodesWithResourceDetails`.

**PdfContentInterpreter_IssueKinds_EveryKindHasCatalogCode**: the default code of every `PdfContentIssueKind` and every
`PdfIssueKind` is a constant of `PdfErrorCodes`; no content kind has `issue.other`, only `Other` among the
extraction kinds has it, and a kind number this version does not know has it. This scenario is tested by
`PdfContentInterpreter_IssueKinds_EveryKindHasCatalogCode`.

**PdfContentInterpreter_Run_ContentDefects_ReportedWithLocation** (error path): a form with an unknown filter is
skipped with an `UnreadableContent` issue at the `Do`; a form's syntax error is located in the form. This scenario is
tested by `PdfContentInterpreter_Run_ContentDefects_ReportedWithLocation`.

**PdfContentInterpreter_Run_DanglingContents_ReportsUnreadableContent** (error path): a page listing a stream, a
dangling reference, and a dictionary in `/Contents` draws the stream's path and reports two `UnreadableContent` issues
with operation index -1 (missing object, then not a stream); the first maps to an unreadable stream of page 0. This
scenario is tested by `PdfContentInterpreter_Run_DanglingContents_ReportsUnreadableContent`.

**PdfContentInterpreter_Run_Page_PageScopeAndInitialTransform**: a page runs in a page scope with the page, its object
identifier, crop box, and the initial scaling, and its rectangle's location precedes the page's `re` operation. This
scenario is tested by `PdfContentInterpreter_Run_Page_PageScopeAndInitialTransform`.

**PdfContentInterpreter_RunForm_FormOnItsOwn_RootScope**: a form run on its own is the root scope, clipped, with both
matrices applied and its location path [2]. This scenario is tested by
`PdfContentInterpreter_RunForm_FormOnItsOwn_RootScope`.

**PdfContentInterpreter_Arguments_Invalid_Throw** (error path): null devices, pages, operations, resolvers, and forms,
negative limits (including negative glyph, image, shading, path segment, issue, content, and font limits), and operation
lists holding null are refused; the default operation, glyph, image, shading, path segment, and issue limits are
50,000,000, 1,000,000, 100,000, 100,000, 10,000,000, and 10,000. This scenario is tested by
`PdfContentInterpreter_Arguments_Invalid_Throw`.

**PdfContentInterpreter_Run_DeviceExceptions_PropagateAndInterpreterReusable** (error path): a device's exception
propagates, a run started from a device is refused, and the interpreter runs again afterwards. This scenario is tested
by `PdfContentInterpreter_Run_DeviceExceptions_PropagateAndInterpreterReusable`.

**PdfContentInterpreter_Run_PreCancelledToken_ThrowsBeforeAnyEvent** (error path): with a token that is already
cancelled, `Run` and `RunForm` throw `OperationCanceledException` without a single event; the same interpreter then
runs the content with a token that is not cancelled and shows its glyph. This scenario is tested by
`PdfContentInterpreter_Run_PreCancelledToken_ThrowsBeforeAnyEvent`.

**PdfContentInterpreter_Run_CancelledInsideForm_ThrowsAndInterpreterReusable** (boundary): four levels of forms, each
drawing the next ten times (10,000 paths), run with a device that cancels the token after 100 operations throw
`OperationCanceledException` after between 100 and 100 plus the polling interval of operations, with as many content
runs ended as begun (the open runs are ended); a simple content run afterwards completes with its two operations and
its end-of-content event. This scenario is tested by
`PdfContentInterpreter_Run_CancelledInsideForm_ThrowsAndInterpreterReusable`.

**PdfContentInterpreter_Run_CancelledAfterPaths_EndsContentScope** (error path): the repro of the issue, 20,000
filled rectangles run with a device that cancels the token at the 100th path, throws `OperationCanceledException` after
between 100 and 100 plus the polling interval of paths, and the device was shown `begin Operations` and `end
Operations`. This scenario is tested by `PdfContentInterpreter_Run_CancelledAfterPaths_EndsContentScope`.

**PdfContentInterpreter_Run_CancelledInsideNestedForms_EndsEveryScopeInnermostFirst** (error path): a page that saves
state and opens marked content and draws a form that does the same and draws a form of 20,000 rectangles, cancelled at
the 100th path, shows the scopes begin Operations, Form, Form and then end Form, Form, Operations in that order, the two
saved states restored, and the two marked content sequences ended; a complete run of the same content shows the same
balanced scopes and all 20,000 paths. This scenario is tested by
`PdfContentInterpreter_Run_CancelledInsideNestedForms_EndsEveryScopeInnermostFirst`.

**PdfContentInterpreter_RunForm_CancelledInsideNestedForm_EndsEveryScope** (error path): a form run on its own that
draws a form of 20,000 rectangles, cancelled at the 100th path, ends both form scopes, innermost first, before
`RunForm` throws. This scenario is tested by `PdfContentInterpreter_RunForm_CancelledInsideNestedForm_EndsEveryScope`.

**PdfContentInterpreter_Run_CancelledInsideLongTjArray_Throws** (boundary): a `TJ` array of 10,000 one-glyph strings run
with a device that cancels the token after the tenth glyph throws `OperationCanceledException` after between 10 and 10
plus the polling interval of glyphs, although the array is one operation. This scenario is tested by
`PdfContentInterpreter_Run_CancelledInsideLongTjArray_Throws`.

**PdfContentInterpreter_Run_LimitIssues_CarryLimitNameAndValue** (boundary): content that exceeds each run limit in turn
gives issues that name their option and configured value: `MaxOperations` 2, `MaxGlyphs` 1, `MaxImages` 1,
`MaxShadings` 1, `MaxPathSegments` 0, and `MaxIssues` 1; an issue that is not about a limit has neither. This scenario
is tested by `PdfContentInterpreter_Run_LimitIssues_CarryLimitNameAndValue`.

**PdfContentInterpreter_Run_FontDefects_IssueCarriesFont** (error path): a Type 3 font without glyph procedures gives a
`FontError` issue that carries the font the glyph is shown in, its resource name, its warnings, and no limit; a font
whose decoded ToUnicode map exceeds a font limit of 50,000 bytes gives an issue that carries the resource name, the
limit name `MaxFontBytes` and value 50,000, and no font. This scenario is tested by
`PdfContentInterpreter_Run_FontDefects_IssueCarriesFont`.

Optional content and clip tests are in `Interpretation/PdfContentInterpreterOptionalContentTests.cs`: optional content
is evaluated against pages of hand-written documents (`OptionalContentTestFile`: object 10 is a layer that is on and
object 11 one that is off, named `/On` and `/Off`), and clips against in-memory content with `ContentTestWorld`.

**PdfContentInterpreter_OptionalContent_HiddenSequence_FlagsEveryEventKind**: a glyph, path, shading, and image in an
`/OC` sequence of the off layer, and a glyph and path in the on layer, are all delivered by default, flagged hidden for
the off layer only, with the sequence nodes flagged. This scenario is tested by
`PdfContentInterpreter_OptionalContent_HiddenSequence_FlagsEveryEventKind`.

**PdfContentInterpreter_OptionalContent_NestedSequences_HiddenInheritedByInnerSequences**: an on sequence inside an off
one stays hidden, an off sequence inside an on one is hidden, and content after both is visible. This scenario is tested
by `PdfContentInterpreter_OptionalContent_NestedSequences_HiddenInheritedByInnerSequences`.

**PdfContentInterpreter_OptionalContent_OtherTagsAndUnknownGroups_NotHidden** (boundary): `/Span` with the off group's
property list, an inline unlisted group, a missing property list name, and `BMC` are not hidden; a named membership
dictionary over the off group is. This scenario is tested by
`PdfContentInterpreter_OptionalContent_OtherTagsAndUnknownGroups_NotHidden`.

**PdfContentInterpreter_OptionalContent_FormWithOffGroup_ScopeAndContentHidden**: a visible form and a form whose `/OC`
is the off layer give scopes, glyphs, and paths flagged for the second only. This scenario is tested by
`PdfContentInterpreter_OptionalContent_FormWithOffGroup_ScopeAndContentHidden`.

**PdfContentInterpreter_OptionalContent_FormInsideHiddenSequence_Hidden**: a visible form drawn inside an off sequence
has a hidden scope and hidden glyphs. This scenario is tested by
`PdfContentInterpreter_OptionalContent_FormInsideHiddenSequence_Hidden`.

**PdfContentInterpreter_OptionalContent_ImageXObjectAndInlineImage_Hidden**: an image whose own `/OC` is off, a plain
image, an inline image in an off sequence, and one outside are flagged in that order true, false, true, false. This
scenario is tested by `PdfContentInterpreter_OptionalContent_ImageXObjectAndInlineImage_Hidden`.

**PdfContentInterpreter_SkipHiddenOptionalContent_DropsPaintsKeepsStateEvents**: with hidden content skipped, the path,
shading, and image of an off sequence and its glyph are not delivered while the sequence events, every operation, and
the clip are, the visible glyph that follows is at the advanced position (105), and it is clipped out by the clip set in
the hidden sequence. This scenario is tested by
`PdfContentInterpreter_SkipHiddenOptionalContent_DropsPaintsKeepsStateEvents`.

**PdfContentInterpreter_SkipHiddenOptionalContent_HiddenForm_NotRun** (error path): a hidden form is not run, by the
page or directly, when skipping is on, and runs flagged when it is off. This scenario is tested by
`PdfContentInterpreter_SkipHiddenOptionalContent_HiddenForm_NotRun`.

**PdfContentInterpreter_OptionalContent_PrintContext_UsesAutoStates**: a layer that is off by default but prints is
hidden for viewing and visible with the print context. This scenario is tested by
`PdfContentInterpreter_OptionalContent_PrintContext_UsesAutoStates`.

**PdfContentInterpreter_OptionalContent_DocumentWithoutLayers_NothingHidden** and
**PdfContentInterpreter_OptionalContent_ResolverIsNotADocument_NothingHidden** (boundary): content that names a group in
a document without optional content, and in a run whose resolver is an in-memory table, is delivered and not hidden even
when skipping is on. These scenarios are tested by the tests of the same names.

**PdfContentInterpreter_ClipTracking_RectangleClip_GlyphsOutsideReported**: a clip to [0 0 100 100] gives the clip event
the bounds, glyphs inside, straddling, and touching the edge are not clipped out, and a glyph at 200 is. This scenario
is tested by `PdfContentInterpreter_ClipTracking_RectangleClip_GlyphsOutsideReported`.

**PdfContentInterpreter_ClipTracking_NestedAndSaved_IntersectedAndRestored**: paths painted before any clip, after one,
after a second (the intersection), inside `q` with a third, and after `Q` have the bounds none, the first, the
intersection, the saved clip's intersection, and the intersection again. This scenario is tested by
`PdfContentInterpreter_ClipTracking_NestedAndSaved_IntersectedAndRestored`.

**PdfContentInterpreter_ClipTracking_EmptyClip_EverythingOutside** (boundary): a zero-area clip and a clip disjoint from
the first make the state empty and everything outside; a clip marked on an empty path changes nothing. This scenario is
tested by `PdfContentInterpreter_ClipTracking_EmptyClip_EverythingOutside`.

**PdfContentInterpreter_ClipTracking_FormBoundingBox_ClipsFormAndIsRestored**: the path of a form with a 10 by 10
bounding box has those bounds and the paths around the form are unclipped. This scenario is tested by
`PdfContentInterpreter_ClipTracking_FormBoundingBox_ClipsFormAndIsRestored`.

**PdfContentInterpreter_ClipTracking_TextClip_UnionOfGlyphBoxes**: two glyphs in rendering mode 7 clip to the union of
their boxes from the end of the text object. This scenario is tested by
`PdfContentInterpreter_ClipTracking_TextClip_UnionOfGlyphBoxes`.

**PdfInterpreterBudget_Create_FromOptionsOrExplicitTotals_StartsUnspent**: a budget made from options has their eight
limits as its totals, everything left and nothing consumed; explicit totals not given are unlimited; a negative total
and null options are refused. This scenario is tested by
`PdfInterpreterBudget_Create_FromOptionsOrExplicitTotals_StartsUnspent`.

**PdfInterpreterBudget_NestedRuns_StopAtSharedTotal**: a budget of 10 operations is shared by an outer run of 8
operations and a nested run of 6 started from its first path painting: the nested run does 6, the outer run 2 and then 2
more, and stops with the operation-limit issue naming `MaxOperations` and the total 10; the budget is spent exactly.
This scenario is tested by `PdfInterpreterBudget_NestedRuns_StopAtSharedTotal`.

**PdfInterpreterBudget_PerRunLimit_StillAppliesAndTakesNothingWhenRefused** (boundary): with a run limit of 3 and a
budget of 1,000, five operations stop the run at its own limit (the issue names 3, not the budget) and only the 3
operations done are taken from the budget. This scenario is tested by
`PdfInterpreterBudget_PerRunLimit_StillAppliesAndTakesNothingWhenRefused`.

**PdfInterpreterBudget_GlyphsPathSegmentsAndImages_StopAtSharedTotals** (error path): budgets of 2 glyphs, 1 path
segment, and 1 image stop runs that show 3 glyphs, paint 2 rectangles, and paint 2 inline images after 2, 1, and 1,
each with the issue naming its limit and the budget's total. This scenario is tested by
`PdfInterpreterBudget_GlyphsPathSegmentsAndImages_StopAtSharedTotals`.

**PdfInterpreterBudget_ContentBytesAndValues_SkipFormsThatDoNotFit** (error path): a 100-byte form fits a budget of 150
content bytes once; the second run skips it with the decoded-size code and `MaxContentBytes`; with a budget of one more
parsed value unit than the form needs, the second run skips it with the exceeded-limit code and `MaxContentValues`. This
scenario is tested by `PdfInterpreterBudget_ContentBytesAndValues_SkipFormsThatDoNotFit`.

**PdfRunStatistics_KnownDocument_EqualsTheWorkDone**: a form of 57 bytes with 9 operations, 2 glyphs, and one rectangle
has statistics equal to the content length, the parser's value units, 9, 2, and the segments of the rectangle and of the
clip of the form's bounding box; they are zero before a run and the second run reports the same, not the sum. This
scenario is tested by `PdfRunStatistics_KnownDocument_EqualsTheWorkDone`.

**PdfInterpreterBudget_FontBytes_ChargedOnceAcrossRunsAndInterpreters**: a font with a 100,000-byte CMap is charged to
the run that loads it, the exact decoded bytes, and to the budget once; later runs of the same interpreter and of
another interpreter that shares the cache are charged nothing. This scenario is tested by
`PdfInterpreterBudget_FontBytes_ChargedOnceAcrossRunsAndInterpreters`.

**PdfInterpreterBudget_FontBytes_RefusedFontIsChargedOnlyWhatWasDecoded** (error path): with a budget of 150,000 font
bytes, a second font with a 100,000-byte CMap loads without it, is reported naming `MaxFontBytes` and 150,000, and is
charged what was left (its decode stops there), so the budget is exactly spent. This scenario is tested by
`PdfInterpreterBudget_FontBytes_RefusedFontIsChargedOnlyWhatWasDecoded`.

**PdfInterpreterBudget_ConcurrentRuns_NeverExceedTotals** (boundary): 16 interpreters on parallel threads, each running
a form of 50 operations in 100 bytes 20 times against a budget of 1,000 operations and 3,000 content bytes, consume
exactly 1,000 operations and at most 3,000 bytes, and what the runs report adds up to what the budget holds. This
scenario is tested by `PdfInterpreterBudget_ConcurrentRuns_NeverExceedTotals`.
