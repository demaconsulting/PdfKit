## Interpretation

### Verification Approach

The `Interpretation` subsystem is verified with integration tests in `Interpretation/InterpretationSubsystemTests.cs`.
Each test drives the subsystem through its public interface, `PdfContentInterpreter` with a device, with the real units
(PdfContentInterpreter, PdfContentDevice, PdfGraphicsState, PdfPath, and TextPositioner); nothing is mocked. The
`RecordingContentDevice` test double records every event in its own list and as a line in an ordered log, so tests can
check both the events and their order. Pages are built with the *Content* subsystem's builder, saved, and reopened with
the *Document* subsystem, or written by the independent `PdfTestFileBuilder`; fonts are decoded by the *Fonts*
subsystem. These are the subsystem's documented dependencies and are used as they are. Cancellation is tested with the
`CancelAfterContentDevice` test double, which cancels a `CancellationTokenSource` after it has been shown a given number
of operations and counts the operations and the content runs begun and ended; the test asserts counts within the polling
interval, never timing.

### Test Environment

N/A - standard test environment; all inputs are created in memory, with the Open Sans font fixture and the synthetic
fonts of the `SyntheticFontBuilder` test helper.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
- Standard font text decodes with page-space origins from the AFM widths and boxes from the AFM ascender and descender,
  located at the page's `Tj` operation.
- Embedded font text decodes through its ToUnicode map with CIDs and glyph IDs, and a shaped glyph run's glyphs are
  inside marked content carrying its replacement text.
- Vertical-writing glyphs move down with boxes hanging from the vertical origin, and horizontal glyphs of the same page
  move right.
- Forms run at each placement with their clip and the page's color and alpha; images are placed in page space; marked
  content carries its MCID.
- Shadings, inline images, and Type 3 glyph procedures of foreign content are reported in content order and page space.
- A device finds the active resources of every event from its scope: the pattern a color names resolves to the same
  object the color state carries, on the page and in a form with its own resources.
- A device reads transparency groups and soft masks without tracking anything: the page scope is an isolated group, the
  soft mask keeps the matrix of its `gs` operator while the CTM moves on, a group form starts reset, and its scope event
  holds the page's alpha and soft mask.
- A device mirrors the saved states of a page from the state events alone, including the states a form leaves saved,
  and a second interpreter that shares a cache, started from the device's paint callback, reuses the fonts of the first.
- Invisible text is flagged, or skipped on request.
- A device overriding only the glyph event receives the glyphs and nothing fails.
- Hostile content (1,000 saves, a self-drawing form, a missing font, short operands, a stray token, an unknown
  operator, an extra `EMC`, an extra `Q`) is interpreted without an exception, with every defect reported.
- A fan-out of forms that multiplies one long string into more glyphs than the default glyph limit stops at that
  limit, from only a few thousand operations, with the limit reported once.
- Fan-outs of forms that paint images or shadings stop at the default image and shading limits, and one that repeats
  defects reports the parser's issue once and the others up to the default issue limit, then the limit once.
- A fan-out of forms that repeats an inline image of many parameters and long dash arrays runs within the default
  limits, the parameters and the dash elements read once and the over-long dash array skipped on each run.
- Nested compressed forms beyond the parsed content limit, and a page whose compressed content exceeds the decoded
  content limit, are skipped as unreadable while the content within the limits runs.
- Fifty fonts sharing a compressed ToUnicode CMap decode it once within the font limit, while fonts with copies of
  their own beyond the limit are reported naming it and show their text through their encoding.
- The location of a glyph addresses the operation to remove from the page's operations.
- A cancelled token ends the run of a page of nested forms with `OperationCanceledException` within the polling
  interval of operations, with the open runs ended, and the same interpreter then runs every operation of the page.
- The issues of a run carry their context for a device: the issue of a font with defects carries the font and its
  resource name, and the issue that stops a run at a limit names the limit and its configured value.

### Test Scenarios

**InterpretationSubsystem_StandardFontPage_GlyphsDecodedAndPositioned**: "Hi" in 12-point Helvetica at (72, 700) gives
glyphs at x 72 and 72 + 0.722 × 12, boxes from 700 − 0.207 × 12 to 700 + 0.718 × 12, the standard font Helvetica, a
page scope, and a location at the `Tj` of the page's operations. This scenario is tested by
`InterpretationSubsystem_StandardFontPage_GlyphsDecodedAndPositioned`.

**InterpretationSubsystem_EmbeddedFontPage_UnicodeGlyphIdsAndActualText**: Open Sans "Hi" decodes to H and i with
two-byte codes, CIDs, and glyph IDs; the glyphs of a shaped glyph run whose glyphs do not map back are inside marked
content whose properties hold `/ActualText`; marked content is balanced; no issues. This scenario is tested by
`InterpretationSubsystem_EmbeddedFontPage_UnicodeGlyphIdsAndActualText`.

**InterpretationSubsystem_VerticalWritingPage_GlyphsMoveDownAndHorizontalMoveRight**: a hand-written page shows two
glyphs with an Identity-V font and two with an Identity-H font; the vertical glyphs are flagged vertical, at (100, 200)
and (100, 190) with advance (0, −10) and a box hanging 0.88 em below the origin, and the horizontal glyphs are at
(100, 150) and (110, 150). This scenario is tested by
`InterpretationSubsystem_VerticalWritingPage_GlyphsMoveDownAndHorizontalMoveRight`.

**InterpretationSubsystem_FormsImagesAndState_ReportedInPageSpace**: a form drawn at (100, 100) and (200, 100) runs
twice with those translations, filled at (100, 100) to (110, 110) and clipped at (200, 100) to (210, 110), with fill
alpha 0.5 and red fill color; the image's outline is (50, 50) to (70, 60) with width 2; the marked rectangle has MCID 7.
This scenario is tested by `InterpretationSubsystem_FormsImagesAndState_ReportedInPageSpace`.

**InterpretationSubsystem_ForeignContent_ShadingInlineImageAndType3**: a hand-written page reports a shading, an
inline image with its expanded color space in a 10 by 10 box at (50, 50), and a Type 3 glyph whose procedure's square is
scaled by the CTM and font size to (50, 50) to (100, 100), in that order, with no issues. This scenario is tested by
`InterpretationSubsystem_ForeignContent_ShadingInlineImageAndType3`.

**InterpretationSubsystem_ScopeResources_DeviceFindsActiveResourcesAndPatterns**: a hand-written page and a form with
its own `/Pattern` resources each fill with a pattern named `/P1`, defined differently in the page's and the form's
resources; the two fills carry different pattern objects in their color state, and for each the scope of the event
(page, then form) resolves `GetResource("Pattern", /P1)` to the very object the color state carries; no issues. This
scenario is tested by `InterpretationSubsystem_ScopeResources_DeviceFindsActiveResourcesAndPatterns`.

**InterpretationSubsystem_Transparency_DeviceSeesGroupsAndMasksWithoutTracking**: a hand-written page with an isolated
`/Group` sets `/ca 0.5`, `/Multiply`, and a luminosity soft mask with backdrop [0] under a scaling by 0.5, scales by 2,
fills, and draws a group form: the page scope is an isolated group with `/DeviceRGB` and no invoking state; the fill's
soft mask is a luminosity mask with the group form and backdrop, and its transformation is the scaling of the `gs`
operator [0.5 0 0 0.5 10 10] while the fill's CTM is [1 0 0 1 10 10]; the form is a knockout group scope whose fill sees
alpha 1, `/Normal`, and no soft mask, and whose scope event holds alpha 0.5 and the very soft mask; no issues. This
scenario is tested by `InterpretationSubsystem_Transparency_DeviceSeesGroupsAndMasksWithoutTracking`.

**InterpretationSubsystem_InvisibleTextLayer_FlaggedOrSkipped**: "Seen" and invisible "Hidden" give all ten glyphs
with six flagged invisible, or only "Seen" when invisible text is skipped. This scenario is tested by
`InterpretationSubsystem_InvisibleTextLayer_FlaggedOrSkipped`.

**InterpretationSubsystem_StateEventsAndSharedCache_DeviceMirrorsStackAndNestedRunSharesFonts**: a hand-written page
saves, draws a form whose content saves twice and paints without restoring, restores, shows "A" in a Type 1 font, and
paints; a device that counts the saved states from the events alone holds 3 at the form's paint and 0 at the page's, and
0 at the end (the form's two states unwound); at the page's paint the device runs the page again with a second
interpreter that shares the cache of the first: it paints twice, and its glyph has the very font instance of the first
run's; no issues. This scenario is tested by
`InterpretationSubsystem_StateEventsAndSharedCache_DeviceMirrorsStackAndNestedRunSharesFonts`.

**InterpretationSubsystem_CustomDevice_OnlyOverriddenEventsReceived**: a device overriding only the glyph event
receives the three glyphs of a page that also has marked content, a clip, and an image, without an exception. This
scenario is tested by `InterpretationSubsystem_CustomDevice_OnlyOverriddenEventsReceived`.

**InterpretationSubsystem_HostileContent_ReportedNeverThrows** (error path, boundary): a hand-written page with 1,000
saves, a self-drawing form, a missing font, `re` with three operands, a stray `]`, an unknown operator, an extra `EMC`,
and 1,001 restores is interpreted without an exception; the unknown operator is passed through; the form runs once and
the text uses the fallback font; the issues are, in order, the stray token, the state depth, the recursive form, the
missing font, the operand mismatch, the unknown operator, the unbalanced marked content, and the unbalanced restore.
This scenario is tested by `InterpretationSubsystem_HostileContent_ReportedNeverThrows`.

**InterpretationSubsystem_GlyphFanOut_DefaultLimitStopsRun** (boundary): a hand-written page draws three levels of
forms that each draw the next ten times, the leaf showing 3,000 glyphs (3,000,000 glyphs from about 5,000 operations);
with the default options, into a device that only counts, exactly `MaxGlyphs` (1,000,000) glyphs are shown, the only
issue is `OperationLimitReached`, and fewer than 5,000 operations run. This scenario is tested by
`InterpretationSubsystem_GlyphFanOut_DefaultLimitStopsRun`.

**InterpretationSubsystem_PaintAndIssueFanOut_DefaultLimitsBound** (boundary): three hand-written pages draw three
levels of forms that each draw the next ten times (1,000 leaf runs); the leaves paint an image 101 times, paint a
shading 101 times, and hold a stray parenthesis and 11 unknown operators. With the default options, into a device that
only counts, exactly `MaxImages` (100,000) images and `MaxShadings` (100,000) shadings are painted, each run's only
issue being `OperationLimitReached`; the defects give the syntax error once, then unknown operators up to `MaxIssues`
(10,000) issues, then `IssueLimitReached`, while all 12,110 operations run. This scenario is tested by
`InterpretationSubsystem_PaintAndIssueFanOut_DefaultLimitsBound`.

**InterpretationSubsystem_OperandFanOut_ReadOnceDefaultLimitsBound** (boundary): a hand-written page draws three
levels of forms that each draw the next ten times; the leaf paints an inline image of 1,003 parameters, sets a dash
array of 1,024 elements, and sets one of 2,000. With the default options all 1,000 inline images are painted and all
4,110 operations run, with exactly 1,000 `OperandMismatch` issues (the long dash array on each run) and no limit
reached; an operation limit one below the operations plus the 1,003 parameters and 1,024 dash elements, each read once,
stops the run. This scenario is tested by `InterpretationSubsystem_OperandFanOut_ReadOnceDefaultLimitsBound`.

**InterpretationSubsystem_CompressedContent_ContentLimitsBound** (boundary): a hand-written page draws Flate form F1,
which draws F2, which draws F3, each holding 1,000 moves; another page's Flate content decodes to 100,000 spaces. With a
parsed content limit of 10,000 units F1 and F2 run (2,003 operations) and F3 is skipped with one `UnreadableContent`
issue; with a decoded content limit of 50,000 bytes the second page's content is skipped with one `UnreadableContent`
issue and no operation runs; with the defaults all 3,003 operations run without issues. This scenario is tested by
`InterpretationSubsystem_CompressedContent_ContentLimitsBound`.

**InterpretationSubsystem_SharedFontStreams_FontLimitBound** (boundary): a hand-written page shows A with 50 distinct
Helvetica font dictionaries sharing one Flate ToUnicode CMap (A to X, 1,000,000 bytes decoded) and with three fonts
each holding a copy of it. With a font limit of 2,500,000 bytes the 50 sharing fonts and the first copy show X and the
other two copies show A, with two issues naming `MaxFontBytes`; with the defaults all 53 show X without issues. This
scenario is tested by `InterpretationSubsystem_SharedFontStreams_FontLimitBound`.

**InterpretationSubsystem_Location_AddressesEditableOperation**: removing the operation at the location of glyph B
from the page's operations and storing them leaves only A, at the same origin. This scenario is tested by
`InterpretationSubsystem_Location_AddressesEditableOperation`.

**InterpretationSubsystem_Cancellation_AcrossForms** (boundary, error path): a page that draws a form ten times, each
drawing a second form ten times whose content is a line of three operations (410 operations in all), run with a device
that cancels the token after 50 operations throws `OperationCanceledException` after between 50 and 50 plus the polling
interval of operations, with every content run that began also ended (the page and the forms that were open); the same
interpreter run again without cancellation
shows all 410 operations. This scenario is tested by `InterpretationSubsystem_Cancellation_AcrossForms`.

**InterpretationSubsystem_IssueContext_LimitAndFontReported** (error path): a page showing three glyphs of a font whose
`/Widths` holds names, interpreted with a glyph limit of 2, reports a font issue that carries the font the glyphs are
shown in and its resource name `F1`, and a limit issue that names `MaxGlyphs` and the value 2. This scenario is tested
by `InterpretationSubsystem_IssueContext_LimitAndFontReported`.

**InterpretationSubsystem_OptionalContentAndClips_FlaggedSkippedAndTracked**: a page with a glyph in the off layer, a
clip to a box set inside that layer, a glyph inside and one outside the clip in the on layer, and a form in the off
layer is run by default and with hidden content skipped. By default all four glyphs arrive, the glyph of the off layer
and the form's glyph flagged hidden, only the far glyph clipped out (the clip set in the hidden layer applies to what
follows), and the hidden form scope flagged; skipping delivers only the two visible glyphs, the clip event, and no
hidden form scope. This scenario is tested by
`InterpretationSubsystem_OptionalContentAndClips_FlaggedSkippedAndTracked`.
