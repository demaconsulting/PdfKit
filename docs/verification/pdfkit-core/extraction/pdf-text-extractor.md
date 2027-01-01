### PdfTextExtractor

#### Verification Approach

The `PdfTextExtractor` unit is verified with unit tests in `Extraction/PdfTextExtractorTests.cs` (and, for the text
normalization and the private use glyphs, `Extraction/PdfTextNormalizationTests.cs`, which opens a page whose font has a
ToUnicode map giving the codes A, B, and C a ligature, a private use character, and a decomposed letter). The glyph
counts (`PdfTextStatistics`) are verified directly, with a page built by the document API, in
`Extraction/PdfTextStatisticsTests.cs`. The content kinds are verified in
`Extraction/PdfTextExtractorContentKindsTests.cs` with hand-written pages whose content states each artifact directly
(the independent `PdfTestFileBuilder`), plus the untagged `canvasnet` fixture and a document written by PdfKit's
structure writer. Every other test opens a hand-written one-page document from the `ExtractionTestFile` helper (written
with the independent `PdfTestFileBuilder`) whose content states the case directly, with a test font of WinAnsiEncoding,
width 500 for every code, and descent and ascent of −200 and 800, so every expected position is computed by hand. The
extractor runs with its documented dependencies, the content interpreter and the page; nothing is mocked. Damaged
content, broken fonts, and CID fonts without a ToUnicode map are written directly in the content and resources of the
test document. Tests that run one interpreter over several pages use the `ForwardingContentDevice` test double, which
forwards the interpreter's events to a `PdfTextExtractor` that the test can replace between runs. Cancellation tests
never depend on timing: they use a token that is cancelled before the call, or the `CancelAfterContentDevice` test
double, which cancels a `CancellationTokenSource` after it has been shown a given number of operations or glyphs and
counts the operations, glyphs, and content runs it was shown, so the tests assert counts within the polling interval of
the interpreter.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Letters have their text, codes, font, sizes, origin, end point, page-space box, display-space box and direction, and
  location; the plain text concatenates them.
- Colors, rendering mode, marked-content identifier, and tags are reported.
- The outermost replacement-text span is written once; empty spans write at their end; non-string replacements are
  ignored; replacement can be turned off.
- Unknown text gives null letters and the configurable unmapped text; invisible text is included or excluded.
- Rotated pages and text report display-space geometry; form text is located in the form's scope; Type 3 procedure text
  is not extracted, and replacement text inside a Type 3 procedure is ignored.
- The text kept is bounded by the text length limit, counting letters and replacement texts; text beyond it and a run
  stopped by an interpreter limit mark the result truncated.
- Once the text is truncated the extractor asks the interpreter to stop the run; replacement text nested deep in
  marked content is found without walking the open sequences.
- The extractor works with an interpreter of the caller's and refuses invalid arguments.
- Damaged content never fails the extraction: the readable text is still extracted and each defect is a typed
  `PdfIssue` in `PdfPageText.Issues` with its kind, severity, message, page index, and, where known, the
  operation location, the font names, and the original issue kind as context.
- Every truncation is explained by at least one limit issue that names the limit and its configured value: the text
  length limit and the interpreter limits alike. Text that is complete has no issue.
- The warnings of a font are reported once per font and page, with the resource name and base font name of the font,
  also when a shared interpreter loads the font only on its first page; the interpreter's summary of the font is not
  reported on top of them.
- Glyphs without Unicode text are counted in `PdfPageText.Statistics.UnmappedGlyphCount` and flagged on their letters; a
  glyph whose text an applied `/ActualText` supplies is not counted. Each font with unmapped glyphs has one issue with
  the count, the location of the first glyph, and the reason, which names the predefined CMap when it is not available.
- The issue limit (`MaxIssues`, 1,000 by default) bounds the issues kept; the issue that says so is added once, the
  limit issue that explains a stopped run is kept, and the text is not marked truncated by the issue limit.
- Private use glyphs (U+E000 to U+F8FF and the supplementary planes) are counted in
  `PdfPageText.Statistics.PrivateUseCount`,
  flagged on their letters, and reported once per font with an information issue that counts against the issue
  budget; a glyph whose text an applied `/ActualText` supplies is not counted.
- The glyph counts of a page are one immutable `PdfTextStatistics` value (`PdfPageText.Statistics`), never null, that
  counts nothing for a page with plain visible text, and refuses a negative count or a null reason breakdown when a
  value is created.
- Hidden reasons are definite (the glyph is not visible whatever a renderer does) or undetermined (`SoftMasked`,
  `BlendModeUnevaluated`, and `BackdropUnknown`: PdfKit cannot decide from the content alone; render the page to
  check). `IsHidden` is true for definite reasons only, `IsVisibilityUndetermined` for undetermined reasons without a
  definite one; undetermined letters are kept by `Exclude`, add no issue, and are counted in
  `Statistics.UndeterminedGlyphCount` and `UndeterminedGlyphReasonCounts`, a glyph with both kinds is hidden and
  counted once, and `BackdropUnknown` is given only to white or black text over an unknown backdrop. These are verified
  in `Extraction/PdfTextExtractorUndeterminedTests.cs`.
- By default the text is exactly as the fonts map it. `ExpandLigatures` turns the ligature characters into letters and
  `UnicodeNormalization` applies form C or KC to the plain text only (the letters keep their text, the ligatures are
  expanded first, text that is not valid Unicode is kept, an undefined form is refused); `PdfTextNormalizer` expands
  the Latin and Armenian ligatures, returns the same instance when nothing changes, and finds private use code points at
  the ends of the BMP range and in the supplementary planes but not their neighbors.
- A cancelled token stops extraction with `OperationCanceledException`: a token cancelled before the call, before any
  event is delivered; a token cancelled during the run, within `CancellationCheckInterval` (64) units of work after the
  cancellation, with the end-of-content event of the open run delivered before the exception; the interpreter is not
  left running and runs again normally.
- The issue type needs only kind, severity, and message, its optional context members are empty by default and can be
  set on a copy, and its enumeration values are explicit; a negative issue limit is refused.
- Annotation text is opt-in: by default the result is exactly the page's own, with no tag and no annotation text. With
  kinds selected, the appearances of those annotations are extracted in `/Annots` order after the page, placed in the
  rectangles, with letters tagged by annotation and field and one entry and one line of text per annotation; popups,
  hidden and no-view annotations, and annotations in layers that are off are skipped and counted in one information
  issue; the value of a text or choice field replaces a missing or stale appearance and a password's value never
  appears.
- The annotation pass shares the text and issue limits with the page, examines at most 10,000 annotations, ends a
  recursive appearance, reports a defect of one appearance with the annotation named while reading the rest, refuses
  undefined kinds, and honors the cancellation token.
- Letters under a region are selected by each overlap rule exactly (the boundary included, half area exactly, touching
  edges not overlapping), for rotated letters, tilted and clockwise or dented regions, and display-space regions on a
  rotated page; a region without area selects nothing; the text of a selection has spaces at gaps and line breaks only;
  an undefined rule and a null list are refused.
- The embedded file, metadata, and image defect kinds have the values 20, 21, and 22 and are created as warnings; the
  shared issue log of the snapshots of document data keeps each message once in order, at most 100 defects followed by
  the one that says so, always keeps the limit issues and marks itself truncated by them, and returns copies.
- Every letter has a content kind (`PdfLetter.ContentKind`, one single defined value) from the innermost `/Artifact`
  sequence that encloses it (body when there is none; header, footer, watermark, other pagination, layout, background,
  or other artifact by `/Type` and `/Subtype`, a subtype alone accepted), across forms and for indirect entries of a
  named property list, independent of MCIDs and the structure tree. The default options (`ContentKinds` all) give the
  same letters and text as before; a restricted choice drops the other kinds from the letters, the text, the text length
  limit, the statistics, and the issues, does not apply their replacement text or bring them back through an enclosing
  replacement, and still lets their paint cover earlier text; `None` and undefined bits are refused.
  `PdfPageText.GetLetters` and `GetText` view one extraction by kind and combine with region selection. A file without
  artifacts has only body letters, with no issue. These are verified in
  `Extraction/PdfTextExtractorContentKindsTests.cs`.

#### Test Scenarios

**PdfTextExtractor_Extract_ShownText_LettersWithGeometry**: "Hi" at 10 points at (72, 700) gives letters "H" (code 72,
TestFont, size 10) at (72, 700) to (77, 700) with box (72, 698)–(77, 708), display box (72, 84, 5, 10), direction 0,
operation 3, and glyph indexes 0 and 1. This scenario is tested by
`PdfTextExtractor_Extract_ShownText_LettersWithGeometry`.

**PdfTextExtractor_Extract_ColorsAndMarkedContent_Reported**: a letter inside `/P` with MCID 5 and `/Span`, red fill,
blue stroke, and rendering mode 2 reports them; a letter outside has no MCID and no tags. This scenario is tested by
`PdfTextExtractor_Extract_ColorsAndMarkedContent_Reported`.

**PdfTextExtractor_Extract_NestedActualText_OutermostReplacesOnce**: an outer span "fi" with a nested span, then a
space, then a UTF-16BE span "é", extracts as "fi é"; the letters keep "f", "i", " ", "e", report "fi", "fi", none, "é",
and spans 0, 0, none, 1. This scenario is tested by `PdfTextExtractor_Extract_NestedActualText_OutermostReplacesOnce`.

**PdfTextExtractor_Extract_EmptyAndInvalidActualText_EndOrIgnored** (boundary): an empty span "-" followed by "a" and a
span whose replacement is a number around "b" extracts as "-ab" with no replacement on the letters. This scenario is
tested by `PdfTextExtractor_Extract_EmptyAndInvalidActualText_EndOrIgnored`.

**PdfTextExtractor_Extract_ApplyActualTextOff_LettersText**: without applying replacement text, a span "X" around "ab"
and an empty span "Y" extract as "ab", the letters still reporting "X". This scenario is tested by
`PdfTextExtractor_Extract_ApplyActualTextOff_LettersText`.

**PdfTextExtractor_Extract_UnmappedCode_ReplacementCharacterOrOption** (boundary): CID 7 of an Identity-H font without
ToUnicode between "a" and "b" gives "a", U+FFFD, "b" by default and "ab" with an empty unmapped text; the letter has
null text, code and CID 7, and the font name. This scenario is tested by
`PdfTextExtractor_Extract_UnmappedCode_ReplacementCharacterOrOption`.

**PdfTextExtractor_Extract_InvisibleText_IncludedUnlessExcluded**: an invisible "a" and a visible "b" give "ab" with
the first flagged, and "b" alone when invisible text is excluded. This scenario is tested by
`PdfTextExtractor_Extract_InvisibleText_IncludedUnlessExcluded`.

**PdfTextExtractor_Extract_RotatedPageAndText_DisplayGeometry**: on a page rotated by 90 degrees, upright "a" at
(100, 200) runs at 90 degrees with display box (198, 100, 10, 5); "b" turned a quarter turn counterclockwise and scaled
by 2 runs at 0 degrees with size 20 on the page and font size 10. This scenario is tested by
`PdfTextExtractor_Extract_RotatedPageAndText_DisplayGeometry`.

**PdfTextExtractor_Extract_FormText_LocatedInFormScope**: a form showing "x" drawn by operations 0 and 2 gives two
letters in form scopes with paths [0, 2] and [2, 2], 50 points apart. This scenario is tested by
`PdfTextExtractor_Extract_FormText_LocatedInFormScope`.

**PdfTextExtractor_Extract_Type3GlyphProcedureText_NotExtracted**: a Type 3 glyph "a" whose procedure shows "z" gives
the text "a" and one letter. This scenario is tested by `PdfTextExtractor_Extract_Type3GlyphProcedureText_NotExtracted`.

**PdfTextExtractor_Extract_Type3GlyphProcedureActualText_Ignored**: a Type 3 glyph "a" whose procedure marks its
drawing with `/ActualText` (X), shown three times, gives the text "aaa" and three letters without replacement text.
This scenario is tested by `PdfTextExtractor_Extract_Type3GlyphProcedureActualText_Ignored`.

**PdfTextExtractor_GetResult_OwnInterpreter_SnapshotOfRun**: the result before a run is empty; after the caller's
interpreter runs the page it equals `Extract`'s, and its letter list cannot be changed through the list interface. This
scenario is tested by `PdfTextExtractor_GetResult_OwnInterpreter_SnapshotOfRun`.

**PdfTextExtractor_Extract_TextLengthLimit_TruncatedAndMarked** (boundary): ten one-character glyphs extract in full
and unmarked with the default limit (16,000,000); with a text length limit of 4 they give "abcd", four letters, and
the truncated mark; with a limit of 0, no text, no letters, and the mark. This scenario is tested by
`PdfTextExtractor_Extract_TextLengthLimit_TruncatedAndMarked`.

**PdfTextExtractor_Extract_RepeatedActualText_BoundedByTextLengthLimit** (boundary): 100 empty spans with the
replacement "XYZ" give ten replacements and the truncated mark at a text length limit of 31. This scenario is tested by
`PdfTextExtractor_Extract_RepeatedActualText_BoundedByTextLengthLimit`.

**PdfTextExtractor_Run_InterpreterLimitReached_Truncated** (boundary): an extractor run by an interpreter with a glyph
limit of 3 over five glyphs gives "abc" and the truncated mark. This scenario is tested by
`PdfTextExtractor_Run_InterpreterLimitReached_Truncated`.

**PdfTextExtractor_Run_TextLengthLimit_StopsRun** (boundary): five glyphs followed by 1,000 unknown operators, run
with an operation limit of 500, give "abc" truncated with the stop requested for a text length limit of 3 (the run
ended before the operation limit), and "abcde" truncated by the operation limit without a stop request for the default
text length limit. This scenario is tested by `PdfTextExtractor_Run_TextLengthLimit_StopsRun`.

**PdfTextExtractor_Extract_DeepMarkedContent_OutermostSpanFound**: a glyph inside a span "XY" nested between 200 and
100 sequences without replacement text extracts as "XY" with span 0, and a glyph after the span as itself, giving
"XYb". This scenario is tested by `PdfTextExtractor_Extract_DeepMarkedContent_OutermostSpanFound`.

**PdfTextExtractor_Constructor_InvalidArguments_Throw** (error path): a null page is refused by the constructor and by
`Extract` (`ArgumentNullException`), a null unmapped text by the constructor (`ArgumentException`), and a negative
text length limit by the constructor (`ArgumentOutOfRangeException`). This scenario is tested by
`PdfTextExtractor_Constructor_InvalidArguments_Throw`.

**PdfTextExtractor_Extract_MalformedContent_IssuesOnPageText** (error path): text followed by an unknown operator
(operation 4), a `Td` with a name operand (operation 5), and a stray closing parenthesis extracts as "Hi", not
truncated, without unmapped glyphs, with every issue naming page 0; the unknown operator is a `ContentOperation` warning
at operation 4 in the page scope that names the operator and has its original kind as context, the operand mismatch a
`ContentOperation` issue at operation 5, and the stray parenthesis a `ContentSyntax` warning. This scenario is tested by
`PdfTextExtractor_Extract_MalformedContent_IssuesOnPageText`.

**PdfTextExtractor_Extract_BrokenFont_WarningsOncePerFont** (error path): a font whose `/Widths` holds names, selected
three times on the page, gives one `FontDefect` warning per warning of the font, in order and each once, with the
resource name `F1`, the base font name `ABCDEF+Broken`, and page 0, and no issue for the interpreter's summary of the
font. With one interpreter running the page twice, which loads the font only the first time, both extractors report the
same warnings. This scenario is tested by `PdfTextExtractor_Extract_BrokenFont_WarningsOncePerFont`.

**PdfTextExtractor_Extract_MaxTextLength_LimitIssueExplainsTruncation** (boundary): ten glyphs shown by operation 2
with a text length limit of 4 give the truncated mark and one error `LimitReached` issue that names `MaxTextLength`, the
value 4, page 0, and operation 2; with the default limit the text is complete and has no issue. This scenario is tested
by `PdfTextExtractor_Extract_MaxTextLength_LimitIssueExplainsTruncation`.

**PdfTextExtractor_Run_InterpreterLimit_LimitIssueNamesLimit** (boundary): five glyphs run with an operation limit of 2
and with a glyph limit of 3 are each truncated and explained by one error `LimitReached` issue, naming `MaxOperations`
with the value 2 and `MaxGlyphs` with the value 3. This scenario is tested by
`PdfTextExtractor_Run_InterpreterLimit_LimitIssueNamesLimit`.

**PdfTextExtractor_Extract_CidFontWithoutToUnicode_UnmappedCountAndIssue**: "a", three glyphs (CIDs 7, 8, 9) of an
Identity-H font without ToUnicode, and "b" give an unmapped count of 3, the letters flagged as having Unicode only for
"a" and "b", and the text "a", three U+FFFD, "b"; the page has one `UnmappedGlyphs` warning with count 3, resource name
`F2`, font name `CidFont`, page 0, the location of operation 4, and the message "font F2 (CidFont): 3 glyphs had no
Unicode mapping (CID font without ToUnicode)". This scenario is tested by
`PdfTextExtractor_Extract_CidFontWithoutToUnicode_UnmappedCountAndIssue`.

**PdfTextExtractor_Extract_SymbolicTrueTypeWithoutEncoding_TextFromProgramNames**: a symbolic TrueType font without
`/Encoding`, with an empty ToUnicode CMap, an embedded program that has only a (1, 0) character map and a version 2.0
`post` table, and a `/BaseFont` hex string (the structure of pdf.js issue1350.pdf), shows "A V": the page text is
"A V", every letter has Unicode, the glyph names are `A`, `space`, and `V`, the font name is the decoded
`ABCDEF+Arial-BoldMT`, the unmapped count is 0, and there is no `UnmappedGlyphs` issue. This scenario is tested by
`PdfTextExtractor_Extract_SymbolicTrueTypeWithoutEncoding_TextFromProgramNames`.

**PdfTextExtractor_Extract_PredefinedCMapMissing_ReasonNamesCMap** (error path): one glyph of a font that uses the
predefined CMap `UniJIS-UCS2-H` of the character collection Adobe-Japan1, which is not available, gives an unmapped
count of 1, a letter without CID, and one `UnmappedGlyphs` issue with count 1 whose message says "1 glyph had no Unicode
mapping" and names the CMap and its character collection as not available, with the suggestion to reference
`DemaConsulting.PdfKit.CJK` (the test registers no provider). This scenario is tested by
`PdfTextExtractor_Extract_PredefinedCMapMissing_ReasonNamesCMap`.

**PdfTextExtractor_Extract_ActualTextCoversUnmapped_NotCounted** (boundary): an unmapped glyph inside a span whose
`/ActualText` is "A" extracts as "A" with an unmapped count of 0 and no issue while the letter still has no Unicode of
its own; with replacement text not applied, the glyph counts as 1 unmapped and has an `UnmappedGlyphs` issue. This
scenario is tested by `PdfTextExtractor_Extract_ActualTextCoversUnmapped_NotCounted`.

**PdfTextStatistics_Empty_CountsNothing**: `PdfTextStatistics.Empty` has zero unmapped, private use, and hidden counts
and an empty reason breakdown that is not null; statistics with the same counts are equal and statistics with another
count are not. This scenario is tested by `PdfTextStatistics_Empty_CountsNothing`.

**PdfTextStatistics_Init_NegativeCountOrNullReasons_Throws** (error path): a negative unmapped, private use, or hidden
count throws `ArgumentOutOfRangeException` and a null reason breakdown throws `ArgumentNullException` where the value
is set. This scenario is tested by `PdfTextStatistics_Init_NegativeCountOrNullReasons_Throws`.

**PdfTextStatistics_PageText_PageWithoutHiddenOrUnmappedGlyphs_IsEmpty**: a page that shows "Hello" in a standard font
extracts to a page text whose statistics have no unmapped, private use, or hidden glyphs and no reasons. This scenario
is tested by `PdfTextStatistics_PageText_PageWithoutHiddenOrUnmappedGlyphs_IsEmpty`.

**PdfTextExtractor_Extract_IssueLimit_StopsAddingAndNotTruncated** (boundary): ten unknown operators after one glyph
extract with an issue limit of 3 as three `ContentOperation` issues followed by one `IssueLimitReached` issue that names
`MaxIssues` with the value 3, the text "a", and no truncated mark; the default is 1,000. With an issue limit of 0 and a
stopping operation limit of 8, the result is truncated and holds the `LimitReached` issue followed by the
`IssueLimitReached` issue. This scenario is tested by `PdfTextExtractor_Extract_IssueLimit_StopsAddingAndNotTruncated`.

**PdfTextExtractor_Extract_PrivateUseGlyph_CountedFlaggedAndReported**: a page showing the codes A, B, and C of a font
that maps them to the ligature U+FB01, the private use character U+F0B7, and an e with a combining accent has, with the
default options, exactly that text, one private use glyph (the second letter only is `IsPrivateUse`), no unmapped
glyph, and one `PrivateUseCharacters` issue of severity information with count 1, page 0, and the message
`font F (Helvetica): 1 glyph maps to private use characters, which have no standard meaning`; the kind has the value 24.
This scenario is tested by `PdfTextExtractor_Extract_PrivateUseGlyph_CountedFlaggedAndReported`.

**PdfTextExtractor_Extract_ExpandLigatures_TextExpandedLettersKept**: with `ExpandLigatures` the text is "fi", the
private use character, and the decomposed letter, while the first letter still has the ligature as its text and the
private use glyph is still counted. This scenario is tested by
`PdfTextExtractor_Extract_ExpandLigatures_TextExpandedLettersKept`.

**PdfTextExtractor_Extract_UnicodeNormalization_NfcComposesNfkcExpands**: form C composes the letter and its accent and
keeps the ligature; form KC and form C with `ExpandLigatures` give "fi" and the composed letter; the private use
character and its count are the same in all. This scenario is tested by
`PdfTextExtractor_Extract_UnicodeNormalization_NfcComposesNfkcExpands`.

**PdfTextExtractor_Extract_ActualTextCoversPrivateUse_NotCounted** (boundary): a private use glyph inside a span whose
replacement text is "-" gives the text "-", no count, and no issue when replacement text is applied; without it the
text is the private use character, the count is 1, and the issue is there. This scenario is tested by
`PdfTextExtractor_Extract_ActualTextCoversPrivateUse_NotCounted`.

**PdfTextExtractor_Extract_PrivateUseIssue_CountsAgainstIssueLimit** (boundary): with an issue limit of 0 the private
use glyph is counted, its issue is dropped, and the one `IssueLimitReached` issue says so. This scenario is tested by
`PdfTextExtractor_Extract_PrivateUseIssue_CountsAgainstIssueLimit`.

**PdfTextExtractor_Constructor_UndefinedNormalization_Throws** (error path): a normalization form that is not defined is
refused by the constructor with `ArgumentOutOfRangeException`. This scenario is tested by
`PdfTextExtractor_Constructor_UndefinedNormalization_Throws`.

**PdfTextNormalizer_ExpandLigatures_LatinAndArmenian_Letters**: U+FB00 to U+FB06 become `ff`, `fi`, `fl`, `ffi`, `ffl`,
`st`, `st`, the five Armenian ligatures their two letters, a text without ligatures comes back as the same instance, and
null is refused. This scenario is tested by `PdfTextNormalizer_ExpandLigatures_LatinAndArmenian_Letters`.

**PdfTextNormalizer_Normalize_FormsAndInvalidText_Applied**: with no form and no expansion the same instance comes back;
form C composes and keeps a ligature; form KC expands it; form C after the expansion does both; text with an unpaired
surrogate is returned as it is; null and an undefined form are refused. This scenario is tested by
`PdfTextNormalizer_Normalize_FormsAndInvalidText_Applied`.

**PdfTextNormalizer_ContainsPrivateUse_RangesAndNeighbors**: U+E000, U+F8FF, U+F0000, and U+10FFFD are private use;
U+F900, a ligature, an emoji, an unpaired surrogate, and the empty text are not; null is refused. This scenario is
tested by `PdfTextNormalizer_ContainsPrivateUse_RangesAndNeighbors`.

**PdfTextExtractor_Extract_PreCancelledToken_ThrowsWithoutEvents** (error path): with a token that is already cancelled,
`Extract`, an interpreter running the page into an extractor, and an interpreter running it into a counting device all
throw `OperationCanceledException`; the extractor has no letters and the device was shown no operation and no
end-of-content event. This scenario is tested by `PdfTextExtractor_Extract_PreCancelledToken_ThrowsWithoutEvents`.

**PdfTextExtractor_Extract_CancelledFromDeviceAfterNOperations_ThrowsOperationCanceled** (boundary): a page of 50,000
text-showing operations run with a device that cancels the token after 100 operations throws
`OperationCanceledException`, the device having been shown between 100 and 100 plus the polling interval of operations
and one end-of-content event, and after the cancellation the device has been shown the end-of-content event of the
page; running the same interpreter again without cancellation shows all the operations and a second
end-of-content event. This scenario is tested by
`PdfTextExtractor_Extract_CancelledFromDeviceAfterNOperations_ThrowsOperationCanceled`.

**PdfIssue_Construct_OptionalContextDefaultsAndExtensible**: an issue made from kind, severity, and message
has no page index, location, resource name, object identifier, limit name, or count and an empty context; a copy with a
page index, count, and context entry carries them next to the typed members and leaves the original unchanged; the
enumeration values are explicit (`Other` is 0, `LimitReached` is 7, `StructureDefect` is 10, and the severities are 0,
1, and 2). This scenario is tested by `PdfIssue_Construct_OptionalContextDefaultsAndExtensible`.

**PdfTextExtractor_Constructor_NegativeIssueLimit_Throws** (error path): a negative issue limit is refused by the
constructor (`ArgumentOutOfRangeException`). This scenario is tested by
`PdfTextExtractor_Constructor_NegativeIssueLimit_Throws`.

Hidden text tests are in `Extraction/PdfTextExtractorHiddenTextTests.cs`; each opens a hand-written page from the
`OptionalContentTestFile` helper (object 10 a layer that is on, object 11 one that is off, named `/On` and `/Off`) whose
content states the case, and the 5-wide, 10-high glyph boxes of the test font make the geometry checkable by hand.

**PdfTextExtractor_Extract_InvisibleRenderModes_FlaggedAndCounted**: glyphs in modes 3, 3, 7, and 0 are hidden by render
mode for the first three, counted as 3 (`IsInvisible` is true for mode 3 only), the text is complete, and there is no
issue. This scenario is tested by `PdfTextExtractor_Extract_InvisibleRenderModes_FlaggedAndCounted`.

**PdfTextExtractor_Extract_ZeroAlpha_TransparentWhenEveryPaintedChannelIsZero**: with fill alpha 0, then stroke alpha 0
too, only glyphs whose every painted channel has alpha zero are transparent (four of six). This scenario is tested by
`PdfTextExtractor_Extract_ZeroAlpha_TransparentWhenEveryPaintedChannelIsZero`.

**PdfTextExtractor_Extract_ClippedText_EntirelyOutsideOnly**: glyphs inside, straddling the edge of, and far outside a
clip, a glyph under a clip with no area, and a glyph after the clip is restored are clipped out for the far and the
empty-clip glyphs only. This scenario is tested by `PdfTextExtractor_Extract_ClippedText_EntirelyOutsideOnly`.

**PdfTextExtractor_Extract_OffCropBoxText_FlaggedOutsideOnly**: with a crop box of [0 0 200 200], on an unrotated and on
a rotated page, a glyph inside and one straddling the edge are not outside, and one beyond is. This scenario is tested
by `PdfTextExtractor_Extract_OffCropBoxText_FlaggedOutsideOnly`.

**PdfTextExtractor_Extract_OptionalContent_HiddenByLayerAndContext**: text in the off layer is hidden for viewing and
visible with the print context when the layer prints; text in the on layer never is. This scenario is tested by
`PdfTextExtractor_Extract_OptionalContent_HiddenByLayerAndContext`.

**PdfTextExtractor_Extract_ZeroFontSize_FlaggedZeroSize** (boundary): a glyph at font size 0 is zero-sized and one at 10
is not. This scenario is tested by `PdfTextExtractor_Extract_ZeroFontSize_FlaggedZeroSize`.

**PdfTextExtractor_Extract_WhiteOnWhitePage_FlaggedSameColor**: a white glyph on the unpainted page is hidden for the
reason `SameColorAsBackground`; a black glyph and a white glyph on a black rectangle are not. This scenario is tested by
`PdfTextExtractor_Extract_WhiteOnWhitePage_FlaggedSameColor`.

**PdfTextExtractor_Extract_OverFills_SameColorOnlyOverACoveringOpaqueRectangle** (boundary): black text on a black
rectangle and white text on a white rectangle painted over it match; text on a rectangle that covers 40 percent of the
glyph (the page is the larger share, and its white is not the text's color), on a curve, on a half transparent fill, on
an image, and under a thin stroked line is not the color of its background. This
scenario is tested by `PdfTextExtractor_Extract_OverFills_SameColorOnlyOverACoveringOpaqueRectangle`.

**PdfTextExtractor_Extract_ColorSpaces_ReducedWithTolerance** (boundary): text of 0.98 gray (0.02 from white) matches
and 0.96 (0.04) does not; RGB, CMYK, CalGray, indexed white, and the gold spot color at tint 0 (no ink) match, black at
half alpha over white is mid gray and does not match, white at half alpha does. This scenario is tested by
`PdfTextExtractor_Extract_ColorSpaces_ReducedWithTolerance`.

**PdfTextExtractor_Extract_WhiteTextInsideStrokeOnlyShapes_SameColorAsPage** (the repro of issue 61): white text inside
a white hairline box (`1 1 1 RG 0 w ... re S`), inside a ruled cell (a black rectangle stroke and three black line
strokes), and white text that a 1-point rule crosses (a thin stroke does not change the background) are the same color
as the white page; white text on a gray fill with a white stroked border is not; white text with a stroke painted over
it later is still flagged and not occluded, because a stroke is never a cover. This scenario is tested by
`PdfTextExtractor_Extract_WhiteTextInsideStrokeOnlyShapes_SameColorAsPage`.

**PdfTextExtractor_Extract_HairlineCrossingWhiteText_SameColorAsPage** (the repro of issue 72, item 2): on a white page,
`0 0 0 RG 0.5 w 50 75 m 300 75 l S` and then white `PAYLOAD` at 12 points, whose boxes the line crosses, is
`SameColorAsBackground` for every letter. This scenario is tested by
`PdfTextExtractor_Extract_HairlineCrossingWhiteText_SameColorAsPage`.

**PdfTextExtractor_Extract_StraightStroke_BackgroundUnknownOnlyAboveHalfTheBox** (a theory, boundary): a black line
through the middle of the 12-point glyph box with a width of 0.5, 1, or 5 points (up to 42 percent of the box) leaves
white text the color of the page; a width of 7 (58 percent), 12, or 30 makes the background unknown, so the white text
gets no definite reason, only the undetermined `BackdropUnknown`.
This scenario is tested by `PdfTextExtractor_Extract_StraightStroke_BackgroundUnknownOnlyAboveHalfTheBox`.

**PdfTextExtractor_Extract_SeveralHairlines_SummedAgainstHalfTheBox** (a theory, boundary): four and six hairlines of
1 point across the glyph box (a third, and exactly half) are ignored; seven (58 percent) make the background unknown
(white text is `BackdropUnknown`, not `SameColorAsBackground`).
This scenario is tested by `PdfTextExtractor_Extract_SeveralHairlines_SummedAgainstHalfTheBox`.

**PdfTextExtractor_Extract_DiagonalAndCurvedStroke_EstimatedAgainstHalfTheBox** (a theory): a thin diagonal line and a
thin curve through the glyph box are ignored; a diagonal line and a curve 14 points wide through its middle make the
background unknown (the estimate is the line width times the length of the path inside the box; white text there is
`BackdropUnknown`). This scenario is
tested by `PdfTextExtractor_Extract_DiagonalAndCurvedStroke_EstimatedAgainstHalfTheBox`.

**PdfTextExtractor_Extract_PartialFill_BackgroundIsTheLargestShare** (a theory, boundary): a black rectangle over a
third of the glyph box leaves the page as the background (white text is flagged, black text is not); over three
quarters it is the background (black text is flagged, white text is not); over exactly half the background is unknown
(black or white text is `BackdropUnknown`, never `SameColorAsBackground`).
This scenario is tested by `PdfTextExtractor_Extract_PartialFill_BackgroundIsTheLargestShare`.

**PdfTextExtractor_Extract_CurvedFillOverGlyph_UnknownOnlyAboveATenth**: a curved fill (unknown color) over 80 percent
of a glyph box makes the background unknown (white text is `BackdropUnknown`); one over under 2 percent is ignored and
the white text is the color of the
page. This scenario is tested by `PdfTextExtractor_Extract_CurvedFillOverGlyph_UnknownOnlyAboveATenth`.

**PdfTextExtractor_Extract_ThickStrokeUnderOpaqueFill_DoesNotCount**: white text on a white rectangle that covers a
thick black line is the color of the rectangle, because the stroke lies beneath it. This scenario is tested by
`PdfTextExtractor_Extract_ThickStrokeUnderOpaqueFill_DoesNotCount`.

**PdfTextExtractor_Extract_GlyphUnderManyHairlines_ProbesStayBounded** (boundary): 500 hairlines through one glyph box
and 50 glyphs there are extracted whole and the tracker examined no more than its constant number of records per glyph
and lookup. This scenario is tested by `PdfTextExtractor_Extract_GlyphUnderManyHairlines_ProbesStayBounded`.

**PdfTextExtractor_Extract_BlendModeOnWhitePage_CompositeComparedWithPage** (a theory of 32 cases, the repros of
issue 73): over the white page, white text under Multiply, Darken, HardLight, and Hue, Saturation, Color, and
Luminosity (and every other mode that leaves white) and black text under Screen, Overlay, Lighten, ColorDodge,
ColorBurn, SoftLight, Difference, Exclusion, Hue, Saturation, and Color are `SameColorAsBackground`; black text under
Normal, Multiply, Darken, HardLight, and Luminosity, and white text under Difference and Exclusion (which show black),
are not hidden. This scenario is tested by `PdfTextExtractor_Extract_BlendModeOnWhitePage_CompositeComparedWithPage`.

**PdfTextExtractor_Extract_BlendModeOnBlackFill_CompositeComparedWithFill** (a theory of 21 cases): over a black
rectangle, the composite is compared with the fill: white text under Multiply, Overlay, Darken, ColorDodge, ColorBurn,
SoftLight, Hue, Saturation, and Color, and black text under Screen, HardLight, Difference, and Exclusion, is the color
of the fill; white text under Screen, Lighten, HardLight, Difference, Exclusion, and Luminosity is not. This scenario
is tested by `PdfTextExtractor_Extract_BlendModeOnBlackFill_CompositeComparedWithFill`.

**PdfTextExtractor_Extract_ColoredTextUnderMultiply_Visible**: red and dark gray text under Multiply on white is not
hidden; white text under Compatible is the color of the page and black text is not. This scenario is tested by
`PdfTextExtractor_Extract_ColoredTextUnderMultiply_Visible`.

**PdfTextExtractor_Extract_ConstantAlphaWithBlendMode_CompositedBeforeComparing** (boundary): black text under Multiply
with a fill alpha of 0.01 shows 0.99 on white (the page's color), with 0.5 shows 0.5 gray, with 1 shows black; black
text under Difference with alpha 0.5 shows white. This scenario is tested by
`PdfTextExtractor_Extract_ConstantAlphaWithBlendMode_CompositedBeforeComparing`.

**PdfTextExtractor_Extract_ConstantAlphaByRenderMode_FillStrokeOrBoth**: under Multiply with a stroke alpha of 0.01,
stroke-only black text is the color of the page, fill-only black text is not, and fill-and-stroke text is not (both
channels must match). This scenario is tested by `PdfTextExtractor_Extract_ConstantAlphaByRenderMode_FillStrokeOrBoth`.

**PdfTextExtractor_Extract_BlendModeLightComposite_LowContrast**: 0.04 gray under Difference on white shows 0.96 and is
`LowContrast`, 0.01 gray shows 0.99 and is the same color (never both), 0.2 gray shows 0.8 and is not hidden. This
scenario is tested by `PdfTextExtractor_Extract_BlendModeLightComposite_LowContrast`.

**PdfTextExtractor_Extract_BlendModeArray_FirstRecognizedNameWins**: `[/Foo 7 /Screen /Multiply]` is Screen (black text
on white is the page's color); `[/Foo /Bar]` is not recognized and gives `BlendModeUnevaluated`. This scenario is tested
by `PdfTextExtractor_Extract_BlendModeArray_FirstRecognizedNameWins`.

**PdfTextExtractor_Extract_BlendModeArrayFill_SolidBackdropOnlyWhenNormal** (a theory): red text over a red fill painted
under `[/Normal]`, `[/Unknown /Normal]`, and `[/Foo /Normal /Multiply]` is `SameColorAsBackground` (the fill is an
opaque solid backdrop, as under the name Normal); over a fill painted under `[/Foo /Multiply]`, `[/Foo]` (not
recognized), or `/Multiply` it has no reason (the fill is a paint of unknown color). This scenario is tested by
`PdfTextExtractor_Extract_BlendModeArrayFill_SolidBackdropOnlyWhenNormal`.

**PdfTextExtractor_Extract_BlendModeArrayCover_OccludesOnlyWhenNormal** (a theory): black text followed by a rectangle
or an image painted under `[/Normal]` or `[/Unknown /Normal]` is `Occluded`; under `[/Foo /Multiply]` it is not. This
scenario is tested by `PdfTextExtractor_Extract_BlendModeArrayCover_OccludesOnlyWhenNormal`.

**PdfTextExtractor_Extract_UnknownBlendModeName_BlendModeUnevaluatedIsUndetermined** (error path): text under `/Bogus`
has `BlendModeUnevaluated`, is not hidden (`IsHidden` false, `IsVisibilityUndetermined` true), is counted in the
undetermined statistics and not in `HiddenGlyphCount`, adds no issue when marking, and is kept by excluding; normal text
is not flagged. This scenario is tested by
`PdfTextExtractor_Extract_UnknownBlendModeName_BlendModeUnevaluatedIsUndetermined`.

**PdfTextExtractor_Extract_BlendModeOverUnknownBackdrop_BlendModeUnevaluated**: black text under Multiply over a curved
fill is `BlendModeUnevaluated`; under Normal it is `BackdropUnknown` (black is an extreme color over a backdrop that is
not known), and both are undetermined, not hidden; invisible text under Multiply has only
`InvisibleRenderMode`. This scenario is tested by
`PdfTextExtractor_Extract_BlendModeOverUnknownBackdrop_BlendModeUnevaluated`.

**PdfTextExtractor_Extract_PatternColorUnderBlendMode_NoReason**: text in a pattern color space under Multiply on white
has no reason, as under Normal. This scenario is tested by
`PdfTextExtractor_Extract_PatternColorUnderBlendMode_NoReason`.

**PdfTextExtractor_Extract_WhiteTextInMultiplyGroupOnWhite_SameColorAsBackground** (issue 82): white text in a form
with `/Group << /S /Transparency >>` painted under Multiply on the white page is `SameColorAsBackground` and hidden.
Before the group's blend mode reached its letters it was visible with no reason. This scenario is tested by
`PdfTextExtractor_Extract_WhiteTextInMultiplyGroupOnWhite_SameColorAsBackground`.

**PdfTextExtractor_Extract_GroupUnderBlendMode_CompositeComparedWithBackdrop**: a group's blend mode is the mode of the
letters inside it: red and black text in a Multiply group stay visible; black and red text under Screen, and white under
Multiply over a black rectangle, are the color of the backdrop; white under Screen over black is visible; an isolated
group, and a Normal group inside a Multiply group, are evaluated. This scenario is tested by
`PdfTextExtractor_Extract_GroupUnderBlendMode_CompositeComparedWithBackdrop`.

**PdfTextExtractor_Extract_GroupUnderNormalOrNoGroup_Unchanged**: a group painted under Normal or no mode, and a form
that is not a transparency group under Multiply, give the same reasons as direct text (white hidden, black visible).
This scenario is tested by `PdfTextExtractor_Extract_GroupUnderNormalOrNoGroup_Unchanged`.

**PdfTextExtractor_Extract_GroupUnderConstantAlpha_AlphaAppliedToLetters**: the constant alpha a group is painted with
is applied to its letters: black text under alpha 0.01 (alone or with Multiply) shows the color of the page, text in a
group of alpha 0 is the color of the page, and alpha 0.5 shows a gray that stands out; nothing is undetermined. This
scenario is tested by `PdfTextExtractor_Extract_GroupUnderConstantAlpha_AlphaAppliedToLetters`.

**PdfTextExtractor_Extract_NestedAndSpecialGroups_EvaluatedOrUnevaluated** (boundary): a Multiply group inside a
Multiply group, a Multiply group inside an isolated group, a knockout group under Multiply, and a group whose letters
set Multiply under a Multiply group are `BlendModeUnevaluated` (undetermined, not hidden); a Multiply group inside a
Normal group that is not isolated, and a Normal group inside a Normal group, are evaluated; text with an unrecognized
mode of its own is `BlendModeUnevaluated` in a group of alpha 0.5 and `SameColorAsBackground` in a group of alpha 0
(nothing is painted, so the mode does not matter). This scenario is tested by
`PdfTextExtractor_Extract_NestedAndSpecialGroups_EvaluatedOrUnevaluated`.

**PdfTextExtractor_Extract_GroupBlendModeUnknownBackdropOrName_BlendModeUnevaluated** (error path): a group under
Multiply over a translucent rectangle, and a group under a mode with no known name, give `BlendModeUnevaluated`, flagged
as undetermined and counted in the statistics. This scenario is tested by
`PdfTextExtractor_Extract_GroupBlendModeUnknownBackdropOrName_BlendModeUnevaluated`.

**PdfTextExtractor_Extract_TextAfterGroup_NotAffectedByGroup**: after a Multiply group the page's own text is judged on
its own state, and the group's letters stay visible. This scenario is tested by
`PdfTextExtractor_Extract_TextAfterGroup_NotAffectedByGroup`.

**BlendModes_BlendChannel_SeparableModes_FollowTheStandard** (a theory of 26 cases): each separable mode at known
points, including the edges of ColorDodge and ColorBurn and both branches of Overlay, HardLight, and SoftLight. This
scenario is tested by `BlendModes_BlendChannel_SeparableModes_FollowTheStandard`.

**BlendModes_NonSeparableHelpers_FollowTheStandard** and **BlendModes_Blend_NonSeparableModes_FollowTheStandard**:
`Lum`, `Sat`, `SetSat` (also for a gray), `SetLum`, and `ClipColor` below, above, and inside the gamut, and Hue,
Saturation, Color, and Luminosity on a known pair of colors. These scenarios are tested by
`BlendModes_NonSeparableHelpers_FollowTheStandard` and `BlendModes_Blend_NonSeparableModes_FollowTheStandard`.

**BlendModes_Blend_EveryModeAtTheCorners_StaysInGamut** (boundary): every mode over every pair of corners of the color
cube gives channels from 0 to 1 (no division by zero), and Normal gives the source. This scenario is tested by
`BlendModes_Blend_EveryModeAtTheCorners_StaysInGamut`.

**BlendModes_Composite_ConstantAlpha_MixesBackdropAndBlend**: alpha 0 gives the backdrop, 1 the blend, 0.5 their mean,
and Normal gives the same result as the plain alpha composite of a resolved color. This scenario is tested by
`BlendModes_Composite_ConstantAlpha_MixesBackdropAndBlend`.

**BlendModes_TryResolve_NamesArraysAndOthers_ResolvedOrNot**: the sixteen names and Compatible resolve, names are
case-sensitive, an array uses its first recognized name, and an unknown name, an array without a known name, null, and
another object are not recognized. This scenario is tested by
`BlendModes_TryResolve_NamesArraysAndOthers_ResolvedOrNot`.

**BlendModes_TryResolve_ArraysAgreeWithPaintTrackerNormalTest**: `[/Foo /Normal /Multiply]` resolves to Normal and
`[/Foo /Multiply]` to Multiply, and the paint tracker's Normal test (`IsNormalBlend`) is true for exactly the values
that resolve to Normal: the names Normal and Compatible, `[/Normal]`, `[/Foo /Normal]`, and
`[/Foo /Normal /Multiply]`, and false for `/Multiply`, `[/Foo /Multiply]`, `[/Foo]`, and `/Bogus`. This scenario is
tested by `BlendModes_TryResolve_ArraysAgreeWithPaintTrackerNormalTest`.

**PdfTextExtractor_Extract_FilledBoxWithBorder_FillIsTheBackground**: gray text in a gray box with a black border is the
color of the fill; black text in the same box is not. This scenario is tested by
`PdfTextExtractor_Extract_FilledBoxWithBorder_FillIsTheBackground`.

**PdfTextExtractor_Extract_ColorSpaces_ConvertedToSrgbBeforeComparing** (a theory of 16 cases): Lab with L = 100, a
separation at tint 0, the `None` colorant, DeviceN with all tints 0 (through a PostScript tint transform), an ICC based
space with three components and white, an indexed space over Lab whose entry 0 is white, calibrated RGB 1 1 1, and CMYK
0 0 0 0 match the white page; Lab with L = 50 and with a saturated a and b, the separation at tint 1, DeviceN 1 0, ICC
black, indexed entry 1, calibrated 0.2 gray, and CMYK black do not. This scenario is tested by
`PdfTextExtractor_Extract_ColorSpaces_ConvertedToSrgbBeforeComparing`.

**PdfTextExtractor_Extract_NoneColorantAndUnusableTransform_PaintsNothingOrNoInk**: text in the `None` colorant over
a black fill is the color of the fill (nothing is painted); a separation whose tint transform cannot be loaded is the
paper's white at tint 0 and unknown at tint 1. This scenario is tested by
`PdfTextExtractor_Extract_NoneColorantAndUnusableTransform_PaintsNothingOrNoInk`.

**PdfTextExtractor_Extract_NoneColorantFill_LeavesTheBackgroundAsItWas**: white text over a fill in the `None`
colorant on the white page, and gray text over such a fill on a gray fill, are still the color of what is behind the
fill; white text that a `None` stroke crosses is too. This scenario is tested by
`PdfTextExtractor_Extract_NoneColorantFill_LeavesTheBackgroundAsItWas`.

**PdfTextExtractor_Extract_DefaultMinimumContrast_FlagsOnlyAlmostInvisibleText** (boundary): on the white page, 0.99 and
0.97 gray are `SameColorAsBackground` only, 0.96 gray (contrast 1.09) is `LowContrast` only, and 0.95 gray (1.12), 0.85
gray (1.42), and black are not hidden; the counts are 3 hidden glyphs and 1 for `LowContrast`. This scenario is tested
by `PdfTextExtractor_Extract_DefaultMinimumContrast_FlagsOnlyAlmostInvisibleText`.

**PdfTextExtractor_Extract_MinimumContrastOption_MovesTheThreshold**: 0.85 gray on the page is not low contrast by
default and is with a minimum of 1.5; 0.865 gray on a 0.9 gray fill (contrast 1.09) is low contrast by default; a
minimum of 1 flags nothing; text over an oval has an unknown background and is never flagged. This scenario is tested by
`PdfTextExtractor_Extract_MinimumContrastOption_MovesTheThreshold`.

**PdfTextExtractor_Extract_LowContrastFillAndStroke_NeedsBothChannels**: text with a light gray fill and a black stroke
is not low contrast, with a light gray fill and stroke it is, and excluding drops it. This scenario is tested by
`PdfTextExtractor_Extract_LowContrastFillAndStroke_NeedsBothChannels`.

**PdfTextExtractionOptions_MinimumContrast_OutOfRange_ThrowsArgumentOutOfRangeException** (error path): a minimum
contrast of 0.99, 21.5, NaN, or negative infinity is refused; the default is 1.1 and 21 is accepted. This scenario is
tested by `PdfTextExtractionOptions_MinimumContrast_OutOfRange_ThrowsArgumentOutOfRangeException`.

**PdfTextExtractor_Extract_StrokeModes_UsePaintedChannels**: stroke-only text uses the stroke color, and fill-and-stroke
text needs both colors to match. This scenario is tested by `PdfTextExtractor_Extract_StrokeModes_UsePaintedChannels`.

**PdfTextExtractor_Extract_LaterRectangle_OccludesOnlyWhenOpaqueAndCovering** (boundary): a glyph under a later
rectangle that contains its box is occluded; one under a rectangle that covers only part of it, one over a rectangle
painted before it, and ones under a half transparent rectangle, a Multiply rectangle, a rotated rectangle, and a
rectangle with a soft mask are not. This scenario is tested by
`PdfTextExtractor_Extract_LaterRectangle_OccludesOnlyWhenOpaqueAndCovering`.

**PdfTextExtractor_Extract_LaterRectangleInClip_RegionIsTheClipBounds**: a full-page fill inside a rectangular clip that
contains the glyph occludes it; inside a clip that cuts the glyph, or an oval clip, it does not, and the clip is
restored by `Q`. This scenario is tested by `PdfTextExtractor_Extract_LaterRectangleInClip_RegionIsTheClipBounds`.

**PdfTextExtractor_Extract_LaterRectangleFromLines_OccludesOtherShapesDoNot** (boundary): a rectangle drawn as a move,
three lines, and a close, and one drawn as four lines back to the start, occlude; a triangle, a trapezoid, and a path of
two rectangles do not. This scenario is tested by
`PdfTextExtractor_Extract_LaterRectangleFromLines_OccludesOtherShapesDoNot`.

**PdfTextExtractor_Extract_LaterImage_OccludesOnlyWhenOpaque**: a glyph under a later opaque image is occluded; one
under an image with a soft mask is not. This scenario is tested by
`PdfTextExtractor_Extract_LaterImage_OccludesOnlyWhenOpaque`.

**PdfTextExtractor_Extract_FillInTranslucentGroup_NotOpaque**: a form that fills a black rectangle and is drawn with
alpha 0.5 does not occlude and is an unknown background for a white glyph; the same form drawn opaque occludes. This
scenario is tested by `PdfTextExtractor_Extract_FillInTranslucentGroup_NotOpaque`.

**PdfTextExtractor_Extract_ExcludeWithOccludedText_LettersAndTextRebuilt**: with four occluded letters (one plain, both
of one replacement-text span, and one of another span that keeps a visible letter), included and marked keep all text,
and excluded drops the four letters and the replacement text of the span whose letters are gone, keeps the other
replacement; the hidden count is 4, the reason count 4, and the issue says "covered by later content: 4; they were
excluded". This scenario is tested by `PdfTextExtractor_Extract_ExcludeWithOccludedText_LettersAndTextRebuilt`.

**PdfTextExtractor_GetResult_BeforeAndAfterCoveringContent_SnapshotsDiffer**: a result read before the page ran is
empty; after the run the covered glyph is occluded and counted, and reading again gives the same result. This scenario
is tested by `PdfTextExtractor_GetResult_BeforeAndAfterCoveringContent_SnapshotsDiffer`.

**PdfTextExtractor_Extract_SoftMask_FlagsUndetermined**: glyphs painted with a soft mask in the graphics state are
`SoftMasked`, are not hidden (`IsHidden` false, `IsVisibilityUndetermined` true), and are counted as undetermined
(`UndeterminedGlyphCount` 2, `HiddenGlyphCount` 0); those before it and after the restore are not flagged. This scenario
is tested by `PdfTextExtractor_Extract_SoftMask_FlagsUndetermined`.

**PdfTextExtractor_Extract_FormDrawnWithSoftMask_TextInsideIsSoftMasked**: text inside a transparency group form drawn
with a soft mask is `SoftMasked` (and not hidden) although the group starts without one; drawn after the mask is cleared
it is not. This scenario is tested by `PdfTextExtractor_Extract_FormDrawnWithSoftMask_TextInsideIsSoftMasked`.

**PdfTextExtractor_Extract_SoftMask_UndeterminedNotHidden**: soft-masked text has only the reason `SoftMasked`, is
kept by `HiddenText = Exclude`, adds no `HiddenText` issue under `Mark`, and is counted in `UndeterminedGlyphCount` and
`UndeterminedGlyphReasonCounts` (never in the hidden counts). This scenario is tested by
`PdfTextExtractor_Extract_SoftMask_UndeterminedNotHidden`.

**PdfTextExtractor_Extract_MultiplyOverImage_UndeterminedAndKeptByExclude**: black and white text under `/Multiply` over
an opaque image has the reason `BlendModeUnevaluated`, is not hidden, is flagged `IsVisibilityUndetermined`, is kept by
`Exclude`, adds no issue under `Mark`, and is counted only in the undetermined statistics. This scenario is tested by
`PdfTextExtractor_Extract_MultiplyOverImage_UndeterminedAndKeptByExclude`.

**PdfTextExtractor_Extract_WhiteOnWhite_StillDefinitelyHidden**: white text on the white page keeps the definite reason
`SameColorAsBackground`, is `IsHidden` and not undetermined, is excluded, and is counted as hidden. This scenario is
tested by `PdfTextExtractor_Extract_WhiteOnWhite_StillDefinitelyHidden`.

**PdfTextExtractor_Extract_DefiniteAndUndetermined_HiddenWithBothFlagsCountedOnce**: white text on white under a soft
mask has both flags in `HiddenReasons`, `IsHidden` true, `IsVisibilityUndetermined` false, `HiddenGlyphCount` 1,
`UndeterminedGlyphCount` 0, and both flags in `HiddenGlyphReasonCounts`; tiny text over an image has only
`BelowMinimumSize` (no `BackdropUnknown`). This scenario is tested by
`PdfTextExtractor_Extract_DefiniteAndUndetermined_HiddenWithBothFlagsCountedOnce`.

**PdfTextExtractor_Extract_BackdropUnknownCauses_ReportedForWhiteAndBlackText** (a theory): white and black text over
an image, a curved fill, a shading, a half transparent fill, a stroke over more than half of the box, and a split
(tie) fill have the reason `BackdropUnknown` and `IsVisibilityUndetermined`. This scenario is tested by
`PdfTextExtractor_Extract_BackdropUnknownCauses_ReportedForWhiteAndBlackText`.

**PdfTextExtractor_Extract_BackdropUnknownColorRule_OnlyExtremeColorsReported** (a theory, boundary): near white (0.9)
and near black (0.1) text over an unknown backdrop is flagged; 0.89 and 0.11, red, blue, and mid gray are not; fill and
stroke text needs both channels extreme (white fill with a red stroke is not flagged); a pattern color is not; a sliver
of an image under a tenth of the box leaves the known backdrop, so white text is still `SameColorAsBackground`. This
scenario is tested by `PdfTextExtractor_Extract_BackdropUnknownColorRule_OnlyExtremeColorsReported`.

**ExtractionVisibility_IsExtremeColor_BoundariesAndUnresolvedColors** (boundary): the extreme-color test is true at the
edges of both bands (0.9 and 0.1 per channel) and the `None` colorant, and false just outside them (0.89 and 0.11), for
a mix of near white and near black, and for a color that is not known or cannot be converted. This scenario is tested by
`ExtractionVisibility_IsExtremeColor_BoundariesAndUnresolvedColors`.

**PdfTextExtractor_Extract_OverflowedTracker_ExtremeTextBackdropUnknown** (boundary): after more than 4,096 paints,
white text has `BackdropUnknown` (the overflow no longer lets white on white pass as "no reason") and colored text has
none. This scenario is tested by `PdfTextExtractor_Extract_OverflowedTracker_ExtremeTextBackdropUnknown`.

**PdfTextExtractor_Extract_OverflowedTracker_EarlierFillIsNotTheBackdrop** (boundary): a red fill is painted, then more
than 4,096 small fills, then a white rectangle over the red fill (dropped by the tracker), then red and black text over
the red fill. The earlier red fill is not taken as the backdrop: red text has no reason (it is not the same color as a
backdrop that is unknown), and black text has `BackdropUnknown`; nothing is hidden. This scenario is tested by
`PdfTextExtractor_Extract_OverflowedTracker_EarlierFillIsNotTheBackdrop`.

**PdfTextExtractor_Extract_LateOcclusion_UndeterminedBecomesHidden**: soft-masked text that a later opaque rectangle
covers is read as undetermined before the cover and, after it, as occluded and hidden: `HiddenGlyphCount` 1,
`UndeterminedGlyphCount` 0 for that letter, the flags of both reasons in `HiddenGlyphReasonCounts`, and the letter
dropped by `Exclude`. This scenario is tested by `PdfTextExtractor_Extract_LateOcclusion_UndeterminedBecomesHidden`.

**PdfTextExtractor_Extract_LateOcclusion_BackdropUnknownDroppedWithDefiniteReason**: white and black text over an image
is `BackdropUnknown` before a later rectangle covers two of three letters; after it the two covered letters have only
`Occluded` (no `BackdropUnknown`), are hidden, and are counted as hidden (2) and not as undetermined, the third letter
stays `BackdropUnknown` (undetermined 1), and `Exclude` leaves only the third letter. This scenario is tested by
`PdfTextExtractor_Extract_LateOcclusion_BackdropUnknownDroppedWithDefiniteReason`.

**PdfTextExtractor_Extract_LateOcclusion_BlendModeUnevaluatedDroppedSoftMaskedKept**: text under Multiply over an image
and soft-masked text, both covered later by an opaque rectangle: the first ends with `Occluded` only (no
`BlendModeUnevaluated`), the second with `SoftMasked | Occluded` (the flag that is kept next to a definite reason, as
when the definite reason is found at once); both are hidden and none is undetermined. This scenario is tested by
`PdfTextExtractor_Extract_LateOcclusion_BlendModeUnevaluatedDroppedSoftMaskedKept`.

**PdfTextExtractor_Extract_TwoPages_UndeterminedSignalPerPage**: of two tagged pages, the first (clean) has
`Statistics.UndeterminedGlyphCount` 0 and the second (white text over a curved fill, so `BackdropUnknown`) a count of 1,
so a consumer routes only the second page to rendering; the logical pages of the structure read from the document pass
the same statistics through. This scenario is tested by `PdfTextExtractor_Extract_TwoPages_UndeterminedSignalPerPage`.

**PdfHiddenReasons_Masks_PartitionEverySingleReason**: every single-bit member of `PdfHiddenReasons` (found by
reflection) is in exactly one of the masks `Definite` and `Undetermined`, `None` is in neither, and the masks are
disjoint. This scenario is tested by `PdfHiddenReasons_Masks_PartitionEverySingleReason`.

**PdfLetter_IsVisibilityUndetermined_TruthTable**: over every single reason, one pair of a definite with an undetermined
reason, and the mask of all undetermined reasons, `IsHidden` is true exactly for a definite reason,
`IsVisibilityUndetermined` exactly for undetermined reasons without a definite one, and never both. This scenario is
tested by `PdfLetter_IsVisibilityUndetermined_TruthTable`.

**PdfTextStatistics_UndeterminedCounts_DefaultsAndValidation**: the undetermined count is 0 and its breakdown empty and
never null by default and in `Empty`; a negative count or a null breakdown is refused when a value is created. This
scenario is tested by `PdfTextStatistics_UndeterminedCounts_DefaultsAndValidation`.

**PdfTextExtractor_Extract_Type3GlyphsThatPaintNothing_GlyphDrawsNothing**: in a Type 3 font, glyphs whose procedure has
no paint operator, fills a rectangle with no area and a line, fills with alpha 0, or fills inside an empty clip are
`GlyphDrawsNothing`; glyphs that fill a square or stroke a line, and a space whose procedure paints nothing, are not;
four glyphs are hidden and counted. This scenario is tested by
`PdfTextExtractor_Extract_Type3GlyphsThatPaintNothing_GlyphDrawsNothing`.

**PdfTextExtractor_Extract_RepeatedEmptyType3Glyph_EveryOccurrenceHidden**: an empty Type 3 glyph shown twice is hidden
both times, also the first, which is known only when its procedure ran; excluding leaves only the other glyphs, and
marking keeps the text and gives the issue "glyph draws nothing: 2". This scenario is tested by
`PdfTextExtractor_Extract_RepeatedEmptyType3Glyph_EveryOccurrenceHidden`.

**PdfTextExtractor_Extract_Type3GlyphsThatPaintTextImageShading_NotHidden**: Type 3 glyphs whose procedure shows text,
paints an image, or paints a shading are not hidden, and a glyph shown in rendering mode 3 (whose procedure does not
run) is hidden only for its mode. This scenario is tested by
`PdfTextExtractor_Extract_Type3GlyphsThatPaintTextImageShading_NotHidden`.

**PdfTextExtractor_Extract_Type3GlyphFirstShownWhereHidden_LaterVisibleOccurrenceNotHidden**: a Type 3 glyph that fills
a square, shown first inside an empty clip, inside a clip far from it, and in hidden optional content, and then in plain
view, is never hidden for drawing nothing, and the last occurrence is not hidden at all. This scenario is tested by
`PdfTextExtractor_Extract_Type3GlyphFirstShownWhereHidden_LaterVisibleOccurrenceNotHidden`.

**PdfTextExtractor_Extract_Type3InnerWhitespaceGlyphAndDiagonalFill_PaintOnlyWhenItCanShow**: a Type 3 glyph whose
procedure shows a space in the test font is not hidden; one whose procedure fills a diagonal line (bounds with an area,
no filled area) is `GlyphDrawsNothing`. This scenario is tested by
`PdfTextExtractor_Extract_Type3InnerWhitespaceGlyphAndDiagonalFill_PaintOnlyWhenItCanShow`.

**PdfTextExtractor_Extract_EmptyType3GlyphInAnnotationAppearance_LateExclusionKeepsTextInStep**: with page text and
three stamps whose appearances show an empty Type 3 glyph alone, that glyph around two others, and plain text, marking
keeps the text, the annotation texts, and the three marked letters; excluding leaves "Page", "bb", and "Shown" in the
text, the annotation texts of the two remaining stamps equal to their letters, the stamp left without letters has no
entry and no line, and three hidden glyphs are counted. This scenario is tested by
`PdfTextExtractor_Extract_EmptyType3GlyphInAnnotationAppearance_LateExclusionKeepsTextInStep`.

**PdfTextExtractor_Extract_EmptyGlyphOfWhitespaceFormatOrCombiningMark_NotHidden**: in an embedded TrueType font whose
codes all have empty glyphs, those whose text is a combining acute accent, a spacing combining mark, an enclosing
circle, a no-break space, and a zero-width joiner are not hidden; the one whose text is a letter is
`GlyphDrawsNothing`. This scenario is tested by
`PdfTextExtractor_Extract_EmptyGlyphOfWhitespaceFormatOrCombiningMark_NotHidden`.

**PdfTextExtractor_Extract_EmptyTrueTypeGlyph_GlyphDrawsNothing**: in an embedded TrueType font, glyphs without data and
with a header of no contours are `GlyphDrawsNothing`; a glyph with an outline is not, and neither is a space whose glyph
is empty. This scenario is tested by `PdfTextExtractor_Extract_EmptyTrueTypeGlyph_GlyphDrawsNothing`.

**PdfTextExtractor_Extract_EmptyCffGlyph_GlyphDrawsNothing**: in an embedded bare CFF font, a glyph whose charstring is
only the end operator is `GlyphDrawsNothing`. This scenario is tested by
`PdfTextExtractor_Extract_EmptyCffGlyph_GlyphDrawsNothing`.

**PdfTextExtractor_Extract_SmallText_BelowMinimumSizeByThreshold** (boundary): glyphs of 0.5 points, 0.99 points, and
0.5 points by a text matrix are `BelowMinimumSize`; exactly 1 point is not; zero is `ZeroSize`; a threshold of 1.5 flags
four and a threshold of 0 flags none. This scenario is tested by
`PdfTextExtractor_Extract_SmallText_BelowMinimumSizeByThreshold`.

**PdfTextExtractor_Extract_HorizontalScaling_SliverIsBelowMinimumSize** (boundary): with the default minimum of 1 point,
12-point text at 1 Tz (0.12 points), 4 Tz, 5 Tz (0.6), and 8 Tz (0.96) is `BelowMinimumSize`; at 9 Tz (1.08) and 100 Tz
it is not; character and word spacing of 100 and 50 points do not change the size; a threshold of 0 flags nothing; the
letter's `PointSize` stays 12. This scenario is tested by
`PdfTextExtractor_Extract_HorizontalScaling_SliverIsBelowMinimumSize`.

**PdfTextExtractor_Extract_TzSqueezedText_BelowMinimumSizeWithThreePointMinimum** (a theory of 7 cases, the repro of
issue 72, item 1): with a minimum of 3 points, every letter of `PAYLOAD TEXT` at 12 points is `BelowMinimumSize` at 10,
20, and 24 Tz, and none is at 25 Tz (exactly 3 points), 30, 80, or 100 Tz. This scenario is tested by
`PdfTextExtractor_Extract_TzSqueezedText_BelowMinimumSizeWithThreePointMinimum`.

**PdfTextExtractor_Extract_FullMatrix_CondensedAndSheared_NotFlaggedUnlessSmall**: 12-point text in a text matrix that
condenses x to 6 points and in a current transformation matrix that scales x to 2.4 points is not flagged by default;
text squeezed to 0.6 points is; with a minimum of 3 the 2.4-point text is too, the 6-point text never. This scenario is
tested by `PdfTextExtractor_Extract_FullMatrix_CondensedAndSheared_NotFlaggedUnlessSmall`.

**PdfTextExtractor_Extract_ZeroTz_FlaggedBelowMinimumSize** (boundary): 12-point text at 0 Tz (a horizontal size of
zero) is flagged by default and not when the check is off. This scenario is tested by
`PdfTextExtractor_Extract_ZeroTz_FlaggedBelowMinimumSize`.

**PdfTextExtractor_Extract_RotatedText_MeasuredAlongItsAxes**: 12-point text rotated 90 and 45 degrees is not small;
half-point text rotated 90 degrees, 12-point text rotated 90 degrees at 1 Tz, and 12-point text in a matrix scaled 0.03
across are. This scenario is tested by `PdfTextExtractor_Extract_RotatedText_MeasuredAlongItsAxes`.

**PdfTextExtractor_Constructor_InvalidMinimumVisibleFontSize_ThrowsArgumentOutOfRangeException** (error path): a
negative, infinite, or NaN minimum is refused by the constructor and by `Extract`. This scenario is tested by
`PdfTextExtractor_Constructor_InvalidMinimumVisibleFontSize_ThrowsArgumentOutOfRangeException`.

**PdfTextExtractor_Extract_PartlyClippedText_ReportsVisibleFraction** (boundary): glyphs inside have the fraction 1, one
with 2 of 5 units inside the crop box 0.4, one with 6 of 10 inside a clip 0.6, and glyphs wholly outside 0; only the
glyphs wholly outside are hidden. This scenario is tested by
`PdfTextExtractor_Extract_PartlyClippedText_ReportsVisibleFraction`.

**PdfTextExtractor_Extract_OrdinaryPage_NoHeuristicReasons**: a page with a shaded box and dark text on it, a table
rule, white text on a black band, and body text has no hidden reason, no undetermined reason (the false-positive guard
of the `BackdropUnknown` rule), and no issue in each handling. This scenario is tested by
`PdfTextExtractor_Extract_OrdinaryPage_NoHeuristicReasons`.

**PdfTextExtractor_Extract_ManyFillsAndGlyphs_WorkStaysBounded** (boundary): a page with 3,000 fills and 6,000 glyphs
under a final covering rectangle extracts whole, every glyph is occluded, and the paint tracker examined no more than a
constant number of records per glyph and lookup. This scenario is tested by
`PdfTextExtractor_Extract_ManyFillsAndGlyphs_WorkStaysBounded`.

**PdfTextExtractor_Extract_ThousandsOfStrokedCells_WorkStaysBounded** (boundary): a page of 3,000 hairline-ruled cells
(one record each) with white text in 600 of them extracts whole, every glyph is the white of the page, and the tracker
examined no more than its constant number of records per glyph and lookup. This scenario is tested by
`PdfTextExtractor_Extract_ThousandsOfStrokedCells_WorkStaysBounded`.

**PdfTextExtractor_Extract_MoreThanTheTrackedPaints_LaterCoverMissed** (boundary): a glyph under a rectangle painted
within the first 4,096 paints is occluded; a second glyph followed by 4,100 small fills and then a covering rectangle
is not, because the cover is past the cap and is missed rather than guessed (its white or black text gets only the
undetermined `BackdropUnknown`, because the tracker overflowed). This scenario is tested by
`PdfTextExtractor_Extract_MoreThanTheTrackedPaints_LaterCoverMissed`.

**PdfTextExtractor_Extract_ExcludeWithTextLimit_OccludedTextChargedAndLaterCoverNotSeen** (boundary): with
`HiddenText` set to `Exclude` and a small `MaxTextLength`, text a later rectangle covers is charged against the limit
as it is read, and a covering rectangle that follows the stop at the limit is never seen, so the text is truncated
and the covered text is not reported as occluded. This scenario is tested by
`PdfTextExtractor_Extract_ExcludeWithTextLimit_OccludedTextChargedAndLaterCoverNotSeen`.

**PdfTextExtractor_Extract_SeveralReasons_CountedOncePerReason**: a glyph in mode 3 inside the off layer has two
reasons, a glyph outside the crop box one, and visible text none; two glyphs are hidden and the reasons add up to three.
This scenario is tested by `PdfTextExtractor_Extract_SeveralReasons_CountedOncePerReason`.

**PdfTextExtractor_Extract_VisibleText_NoReasonsOrIssues**: visible text has no reasons, no counts, and no issue in each
of the three handlings. This scenario is tested by `PdfTextExtractor_Extract_VisibleText_NoReasonsOrIssues`.

**PdfTextExtractor_Extract_MarkWithTextLayer_IssueNamesOcrLayer**: four invisible glyphs ("ocr " with its space) and a
visible one, marked, keep all text and give one warning of kind `HiddenText` with count 4, page index 0, the context
entries, and the message "page 1 contains 4 invisible characters (likely an OCR text layer)". This scenario is tested by
`PdfTextExtractor_Extract_MarkWithTextLayer_IssueNamesOcrLayer`.

**PdfTextExtractor_Extract_MarkWithOtherReasons_IssueListsReasons**: one glyph outside the crop box among four gives the
message "page 1 contains 1 hidden character (outside the crop box: 1)". This scenario is tested by
`PdfTextExtractor_Extract_MarkWithOtherReasons_IssueListsReasons`.

**PdfTextExtractor_Extract_Exclude_HiddenLettersDroppedButCounted**: invisible and off-layer glyphs are left out of the
letters and the text, counted (3), and the issue ends with "; they were excluded". This scenario is tested by
`PdfTextExtractor_Extract_Exclude_HiddenLettersDroppedButCounted`.

**PdfTextExtractor_Extract_ExcludedText_NotChargedToTextLimit** (boundary): 50 invisible glyphs and two visible ones
with a text limit of 5 truncate the page when included and not when excluded. This scenario is tested by
`PdfTextExtractor_Extract_ExcludedText_NotChargedToTextLimit`.

**PdfTextExtractor_Extract_ExcludeWithHiddenActualText_NotChargedToTextLimit** (boundary): an invisible span and an
off-layer span whose replacement texts are 50 characters each, followed by two visible letters, with a text limit of 5,
truncate the page when included and not when excluded, which keeps "ab" and counts two hidden glyphs. This scenario is
tested by `PdfTextExtractor_Extract_ExcludeWithHiddenActualText_NotChargedToTextLimit`.

**PdfTextExtractor_Extract_IncludeInvisibleTextFalse_DroppedBeforeCounting**: glyphs dropped by `IncludeInvisibleText`
are neither counted nor reported. This scenario is tested by
`PdfTextExtractor_Extract_IncludeInvisibleTextFalse_DroppedBeforeCounting`.

**PdfTextExtractor_Extract_ExcludeWithActualText_ReplacementOfHiddenSpanNotWritten**: replacement text of a span whose
letter is invisible and of a span in the off layer is applied when included and not written when excluded. This scenario
is tested by `PdfTextExtractor_Extract_ExcludeWithActualText_ReplacementOfHiddenSpanNotWritten`.

**PdfTextExtractor_Constructor_UndefinedHiddenTextHandling_ThrowsArgumentOutOfRangeException** (error path): an
undefined handling is refused by the constructor and by `Extract`. This scenario is tested by
`PdfTextExtractor_Constructor_UndefinedHiddenTextHandling_ThrowsArgumentOutOfRangeException`.

**PdfTextExtractor_OwnInterpreter_HiddenReasonsReported**: a page run by the caller's own interpreter reports the
reasons for an off-layer glyph and an invisible glyph. This scenario is tested by
`PdfTextExtractor_OwnInterpreter_HiddenReasonsReported`.

Annotation text tests are in `Extraction/PdfTextExtractorAnnotationTests.cs`; each opens a hand-written one-page file
from the `AppearanceTestFile` helper (the test font as object 5; annotations and their appearance streams from object
10, each appearance a 100 by 12 box that shows its text at the lower left, so the glyph boxes are 5 wide and 10 high at
computable places in the annotation's rectangle).

**PdfTextExtractor_AnnotationAppearances_DefaultNone_MatchesPageWithoutAnnotations**: a page with text and a filled
widget, extracted with no options, the default instance, and None chosen, gives the text, letters (text, bounds,
origin), and issues of the same page without annotations, no annotation texts, and no tag on any letter. This scenario
is tested by `PdfTextExtractor_AnnotationAppearances_DefaultNone_MatchesPageWithoutAnnotations`.

**PdfTextExtractor_AnnotationAppearances_Widgets_TextFieldAppearance_LettersTaggedWithAnnotationAndField**: with widgets
selected, "Page" is followed by a line break and "Hello", the nine letters' last five are tagged with the annotation,
its index 0, and the field name, lie at the hand-computed boxes in the widget's rectangle, and one entry has the field,
the rectangles, and the source Appearance. This scenario is tested by
`PdfTextExtractor_AnnotationAppearances_Widgets_TextFieldAppearance_LettersTaggedWithAnnotationAndField`.

**PdfTextExtractor_AnnotationAppearances_FreeText_Included_WidgetsExcluded_ByKind**: a widget, a free text note, a
stamp, a square, and a popup, each kind alone, a combination, All, and None give exactly the texts of the selected
kinds, and never the popup. This scenario is tested by
`PdfTextExtractor_AnnotationAppearances_FreeText_Included_WidgetsExcluded_ByKind`.

**PdfTextExtractor_AnnotationAppearances_Stamp_And_Others_ByKind**: the stamp and the square are annotations 2 and 3,
their letters carry those indexes and no field name, and the entries have no field. This scenario is tested by
`PdfTextExtractor_AnnotationAppearances_Stamp_And_Others_ByKind`.

**PdfTextExtractor_AnnotationAppearances_PopupNeverIncluded**: a popup with an appearance gives nothing for every kind,
and no skip issue. This scenario is tested by `PdfTextExtractor_AnnotationAppearances_PopupNeverIncluded`.

**PdfTextExtractor_AnnotationAppearances_LettersInRectViaFitMatrix_RotatedMatrix**: a stamp whose form is turned 90
degrees puts "a" and "b" at the hand-computed boxes running up its rectangle, with a letter direction of 270 degrees.
This scenario is tested by `PdfTextExtractor_AnnotationAppearances_LettersInRectViaFitMatrix_RotatedMatrix`.

**PdfTextExtractor_AnnotationAppearances_OrderIsAnnotsOrder_AfterPageText**: with the stamp listed before the widget in
`/Annots`, the text is the page, the stamp, then the widget, and the letters follow. This scenario is tested by
`PdfTextExtractor_AnnotationAppearances_OrderIsAnnotsOrder_AfterPageText`.

**PdfTextExtractor_AnnotationAppearances_HiddenFlag_Skipped**, **_NoViewFlag_Skipped**, and
**_PrintOnlyFlags_NoViewPlusPrint_Skipped**: annotations with the hidden flag, the no-view flag, print plus no-view, and
print plus hidden are not extracted, and one with the print flag alone is. These scenarios are tested by
`PdfTextExtractor_AnnotationAppearances_HiddenFlag_Skipped`,
`PdfTextExtractor_AnnotationAppearances_NoViewFlag_Skipped`, and
`PdfTextExtractor_AnnotationAppearances_PrintOnlyFlags_NoViewPlusPrint_Skipped`.

**PdfTextExtractor_AnnotationAppearances_OptionalContentOff_Skipped** and
**_OptionalContentPrintContext_Included**: a stamp in a layer that is off and prints is skipped and counted under
`optionalContentOff` for viewing, and extracted, with no issue, with the print context. These scenarios are tested by
`PdfTextExtractor_AnnotationAppearances_OptionalContentOff_Skipped` and
`PdfTextExtractor_AnnotationAppearances_OptionalContentPrintContext_Included`.

**PdfTextExtractor_AnnotationAppearances_SkippedAnnotations_ReportedAsOneInfoIssue**: two annotations hidden by flags,
one without an appearance, and one visible give one issue of kind `AnnotationAppearance`, severity information, count 3,
page index 0, and the counts 2, 0, and 1 in its context. This scenario is tested by
`PdfTextExtractor_AnnotationAppearances_SkippedAnnotations_ReportedAsOneInfoIssue`.

**PdfTextExtractor_AnnotationAppearances_HiddenTextExclude_AppliesToAppearanceLetters**: an appearance that shows
invisible text and then visible text gives all of it with hidden letters flagged when included, and only the visible
text, the entry, and the hidden count of four when excluded. This scenario is tested by
`PdfTextExtractor_AnnotationAppearances_HiddenTextExclude_AppliesToAppearanceLetters`.

**PdfTextExtractor_AnnotationAppearances_NeedAppearancesTrue_UsesFormValueEntry**: a text field with a stored appearance
"Old" and the value "Hello" gives "Hello" with the source FormValue and no letters when the form sets `NeedAppearances`,
and "Old" with the source Appearance when it does not. This scenario is tested by
`PdfTextExtractor_AnnotationAppearances_NeedAppearancesTrue_UsesFormValueEntry`.

**PdfTextExtractor_AnnotationAppearances_WidgetWithoutAppearance_FormValueEntry**: a text field with a value and no
appearance gives its value on a line after the page's text, no extra letters, and no issue. This scenario is tested by
`PdfTextExtractor_AnnotationAppearances_WidgetWithoutAppearance_FormValueEntry`.

**PdfTextExtractor_AnnotationAppearances_CheckboxAndPushButton_NoFormValueEntry**: a checked box and a push button
without appearances give no text and are counted as two skipped. This scenario is tested by
`PdfTextExtractor_AnnotationAppearances_CheckboxAndPushButton_NoFormValueEntry`.

**PdfTextExtractor_AnnotationAppearances_ChoiceField_DisplayTextEntry**: a combo box with an export value that differs
from its display name and a multiple selection list give the display texts "Norway" and "Art, Sport". This scenario is
tested by `PdfTextExtractor_AnnotationAppearances_ChoiceField_DisplayTextEntry`.

**PdfTextExtractor_AnnotationAppearances_PasswordField_ValueNotExtracted** (error path): a password field with a value
and no appearance, in a form that sets `NeedAppearances`, gives no text and its value is nowhere in the result. This
scenario is tested by `PdfTextExtractor_AnnotationAppearances_PasswordField_ValueNotExtracted`.

**PdfTextExtractor_AnnotationAppearances_MaxTextLength_SharedAndTruncated** (boundary): a limit of 7 with page text of 4
and a widget of 5 keeps "Page", the line break, and "He", marks the page truncated, and names `MaxTextLength` and 7.
This scenario is tested by `PdfTextExtractor_AnnotationAppearances_MaxTextLength_SharedAndTruncated`.

**PdfTextExtractor_AnnotationAppearances_MaxIssues_Shared** (boundary): four stamps with unusable appearances and an
issue limit of 2 give two defects, the issue limit issue, and no summary. This scenario is tested by
`PdfTextExtractor_AnnotationAppearances_MaxIssues_Shared`.

**PdfTextExtractor_AnnotationAppearances_AnnotationCountLimit_Reported** (boundary): one more widget than the annotation
limit truncates the page and gives a limit issue that names `MaxAnnotations` and 10,000. This scenario is tested by
`PdfTextExtractor_AnnotationAppearances_AnnotationCountLimit_Reported`.

**PdfTextExtractor_AnnotationAppearances_RecursiveAppearanceForm_ReportedNotHung** (error path): an appearance that
draws itself terminates, keeps its text, and reports the recursion with the annotation's index and identifier. This
scenario is tested by `PdfTextExtractor_AnnotationAppearances_RecursiveAppearanceForm_ReportedNotHung`.

**PdfTextExtractor_AnnotationAppearances_BrokenAppearanceStream_IssueAndOtherAnnotationsRead** (error path): a stamp
whose appearance has no bounding box gives a warning of kind `AnnotationAppearance` that names the annotation and
`/BBox`, the next stamp is read, and the summary counts one. This scenario is tested by
`PdfTextExtractor_AnnotationAppearances_BrokenAppearanceStream_IssueAndOtherAnnotationsRead`.

**PdfTextExtractor_AnnotationAppearances_InterpreterIssue_NamesAnnotation** (error path): an appearance that selects a
missing font gives a missing-resource issue with the annotation's index in its context and its identifier. This scenario
is tested by `PdfTextExtractor_AnnotationAppearances_InterpreterIssue_NamesAnnotation`.

**PdfTextExtractor_AnnotationAppearances_UndefinedKindBits_ThrowsArgumentOutOfRange** (error path): a kind with an
undefined bit is refused by the constructor, `Extract`, and `ExtractAnnotationAppearances`. This scenario is tested by
`PdfTextExtractor_AnnotationAppearances_UndefinedKindBits_ThrowsArgumentOutOfRange`.

**PdfTextExtractor_AnnotationAppearances_Cancellation_ThrowsOperationCanceled** (error path): a token cancelled before
the call stops `ExtractAnnotationAppearances` and `Extract` with `OperationCanceledException`. This scenario is tested
by `PdfTextExtractor_AnnotationAppearances_Cancellation_ThrowsOperationCanceled`.

**PdfTextExtractor_ExtractAnnotationAppearances_OnlyAnnotationLetters**: the annotation-only extraction gives the
widget's letters and text without the page's, and an empty result when no kind is selected. This scenario is tested by
`PdfTextExtractor_ExtractAnnotationAppearances_OnlyAnnotationLetters`.

**PdfTextExtractor_AddAnnotationAppearances_CustomInterpreter**: a caller's interpreter that runs the page and then the
annotation pass into one extractor gives the result of the static method, and a null interpreter is refused (the pass is
internal and the test reaches it through the library's own test access). This scenario is tested by
`PdfTextExtractor_AddAnnotationAppearances_CustomInterpreter`.

**PdfOverlapRule_AllRules_SelectByCenterAreaAnyAndContainment**: the letters ABCD of 5 points each from x = 100; a
region from 102.6 to 112.4 selects B by Center, HalfArea, and Contained and ABC by Any; a region from 102.5 to 112.5
(exactly half of A and C) selects ABC by Center (center on the boundary) and by HalfArea and B by Contained; a region
from 105 to 110 selects only B by every rule, since touching an edge is not an overlap. This scenario is tested by
`PdfOverlapRule_AllRules_SelectByCenterAreaAnyAndContainment`.

**PdfPageText_GetLettersIn_EmptyAndMultipleRegions_AndInvalidArguments** (error path): a region without width selects
nothing; two regions given out of order (and one twice) select A and D once each in content order; a region off the
text and an empty list select nothing and give empty text; a null list is refused with `ArgumentNullException` and an
undefined rule with `ArgumentOutOfRangeException`, for the page text and for the letter. This scenario is tested by
`PdfPageText_GetLettersIn_EmptyAndMultipleRegions_AndInvalidArguments`.

**PdfPageText_GetLettersIn_RotatedLettersAndQuadrilaterals_ExactGeometry**: two letters on a 45 degree baseline; the
quadrilateral of the first letter's box selects only that letter by every rule, while its axis-aligned bounds also
select the second by Center and Any and only the first by Contained, and the second letter does not overlap the first's
quadrilateral. This scenario is tested by `PdfPageText_GetLettersIn_RotatedLettersAndQuadrilaterals_ExactGeometry`.

**PdfLetter_IsIn_ClockwiseAndNonConvexRegions_Normalized**: a region listed clockwise contains the letter, a bow tie
around it is replaced by its bounds and contains it, a bow tie elsewhere and a flat region do not. This scenario is
tested by `PdfLetter_IsIn_ClockwiseAndNonConvexRegions_Normalized`.

**PdfPageText_GetLettersIn_DisplayRegionOnRotatedPage_SameAsPageSpace**: on a page rotated 90 degrees the display
bounds of each letter select that letter (Center and HalfArea), a display box around both selects both, and the
page-space bounds and quadrilaterals of the letters give the same text. This scenario is tested by
`PdfPageText_GetLettersIn_DisplayRegionOnRotatedPage_SameAsPageSpace`.

**PdfPageText_GetTextIn_GapsAndLineBreaks_InsertSpaces**: "Hel" and "lo" shown separately but adjacent, "World" after a
gap of 5 points, and "Next" on the next line give "Hello World Next" for the whole page, and a region over the end of
"World" gives "rld". This scenario is tested by `PdfPageText_GetTextIn_GapsAndLineBreaks_InsertSpaces`.

**PdfTextExtractor_Extract_EveryArtifactKind_ClassifiedByTypeAndSubtype**: one page with body text and one piece for
each way of writing an artifact (header, footer, watermark, page number, pagination without subtype, layout,
background, page, an artifact without properties, and an unknown type) gives each letter exactly the kind of its piece,
always a single defined value that is one flag and never `None`, and no issue. This scenario is tested by
`PdfTextExtractor_Extract_EveryArtifactKind_ClassifiedByTypeAndSubtype`.

**PdfTextExtractor_Extract_OutsideEveryArtifact_LetterIsBody**: plain text, text in tagged content, and text in another
marked-content sequence are all body. This scenario is tested by
`PdfTextExtractor_Extract_OutsideEveryArtifact_LetterIsBody`.

**PdfTextExtractor_Extract_PaginationArtifacts_ClassifiedBySubtype**,
**PdfTextExtractor_Extract_LayoutAndBackgroundArtifacts_ClassifiedByType**,
**PdfTextExtractor_Extract_OtherArtifacts_ClassifiedAsOtherArtifact** (boundary): pagination artifacts with the
subtypes header, footer, and watermark, an unknown subtype, and none give header, footer, watermark, and other
pagination twice; layout and background types give layout and background; an artifact marked by a tag alone, with an
empty property list, of type page, inline, or an unknown type, or with an unknown subtype and no type is another
artifact. These scenarios are tested by the tests of the same names.

**PdfTextExtractor_Extract_SubtypeWithoutType_Accepted**,
**PdfTextExtractor_Extract_TypeOtherThanPagination_WinsOverSubtype** (boundary): a header, footer, and watermark subtype
without a type give those kinds; a layout type with a header subtype, a background type with a footer subtype, and an
unknown type with a footer subtype give layout, background, and another artifact. These scenarios are tested by the
tests of the same names.

**PdfTextExtractor_Extract_NestedArtifacts_InnermostDecides**,
**PdfTextExtractor_Extract_NamedPropertyListWithIndirectType_Classified**,
**PdfTextExtractor_Extract_FormXObjects_ArtifactKindSpansForms**,
**PdfTextExtractor_Extract_DocumentWithoutStructureTree_ArtifactsClassified**,
**PdfTextExtractor_Extract_ArtifactMixedWithMcidAndOtherTags_StaysArtifact** (boundary): a layout artifact inside a
header artifact gives its own kind and the outer text keeps the header kind; a property list named as a page resource
with an indirect type and a direct subtype is a footer; an artifact inside a form drawn by body content and a form drawn
inside an artifact both carry their kinds; a document whose catalog has no structure tree classifies the all-kinds
page; an artifact with an MCID, body marked content inside an artifact, and an artifact inside tagged content are
artifacts, and tagged content with no artifact is body. These scenarios are tested by the tests of the same names.

**PdfTextExtractor_Extract_DefaultOptions_AllTextAsBefore** (golden): the all-kinds page extracted with the default
options and with `All` chosen gives the same 41 letters and the text of the eleven pieces one after the other, and
the default is `All`. This scenario is tested by `PdfTextExtractor_Extract_DefaultOptions_AllTextAsBefore`.

**PdfTextExtractor_Extract_ChosenKinds_OnlyThoseLettersAndText** (theory): choosing the body, the header and footer,
one kind, a combination, all artifacts, and everything but watermarks gives exactly the letters and text of those
pieces in content order, with no issue. This scenario is tested by
`PdfTextExtractor_Extract_ChosenKinds_OnlyThoseLettersAndText`.

**PdfTextExtractionOptions_ContentKinds_InvalidValues_Throw** (error path): `None`, a bit that no kind has, and a
combination with such a bit are refused with `ArgumentOutOfRangeException`; the default is `All`, and a copy made with
`with` keeps the choice. This scenario is tested by `PdfTextExtractionOptions_ContentKinds_InvalidValues_Throw`.

**PdfTextExtractor_Extract_ActualText_ExcludedArtifactWritesNoReplacement**,
**PdfTextExtractor_Extract_ActualText_EnclosingSpanDoesNotRestoreExcludedText**: a footer with replacement text writes
it only when the footer is extracted, and a body span keeps its replacement; a body span that holds an excluded footer
letter writes its replacement once at its first body letter and nothing of the footer; a body span that holds only an
excluded footer writes nothing. These scenarios are tested by the tests of the same names.

**PdfTextExtractor_Extract_ExcludedKinds_NotChargedAgainstTextLimit**,
**PdfTextExtractor_Extract_ExcludedKinds_NotCountedAsHidden**,
**PdfTextExtractor_Extract_ExcludedKinds_ReportNoIssue**,
**PdfTextExtractor_Extract_ExcludedArtifactPaint_StillCoversBodyText** (boundary): a 50-letter invisible footer does not
count against a text limit of 5 when only the body (3 letters) is extracted, while the whole page is truncated; it is
not counted as hidden when the body is extracted and counts 50 hidden glyphs when the footer alone is chosen; it gives
no issue for the body alone while the whole page reports the limit; and an opaque rectangle in a background artifact
still hides the body text under it as occluded whether the artifact is extracted or not. These scenarios are tested by
the tests of the same names.

**PdfTextExtractor_Extract_UntaggedFixture_EveryLetterIsBody**,
**PdfTextExtractor_Extract_UntaggedFixture_ArtifactChoiceGivesNothing**: a file from another producer without marked
content (`canvasnet.text-embedded-truetype-font.pdf`) has only body letters and the body choice gives the text and
letters of the default; the footer choice and the artifact choice give no text, no letter, and no issue. These
scenarios are tested by the tests of the same names.

**PdfPageText_GetLetters_ByKind_AgreeWithExtractionTimeChoice**,
**PdfPageText_GetText_ByKind_JoinedLikeRegionText**,
**PdfPageText_GetLettersAndGetText_NoKind_SelectsNothing**,
**PdfPageText_GetLettersAndGetText_UndefinedFlag_Throws**,
**PdfPageText_GetTextIn_HeaderBand_ComposesWithContentKinds**: the letters of the complete extraction by kind are those
of the extraction-time choice and a view of a restricted extraction has only its letters; the text joins like the text
of a region; `None` selects nothing and gives empty text; an undefined bit is refused with
`ArgumentOutOfRangeException`; the top band of the displayed page gives the header text with everything extracted and
nothing with the body only, and the body region gives the body. These scenarios are tested by the tests of the same
names.

**PdfStructureContent_Link_ContentKinds_ArtifactsAgreeWithLetterKinds**: a document written by the structure writer
with a header, a layout, and a footer artifact and a tagged paragraph is linked with everything extracted (three
artifacts whose type and subtype agree with the kind of their letters, an independent check of the classifier) and with
the body only (no artifact, the paragraph's text linked). This scenario is a regression check of the
`PdfStructureContent` unit and the classifier together and is tested by
`PdfStructureContent_Link_ContentKinds_ArtifactsAgreeWithLetterKinds`.

**IssueLog_Add_DuplicateMessages_KeptOnceInOrder**,
**IssueLog_Add_MoreThanMaxIssues_CappedWithLimitKept**,
**IssueLog_Snapshot_IsCopy_AndFactoriesCreateKinds** (boundary): a log of embedded file defects keeps a
repeated message once in order and sets its truncated flag only when a limit is reported; 150 distinct defects keep 100,
then the defect that says more were found, and a limit reported afterwards is still kept; a snapshot taken before a
later addition is unchanged, and the factories of the three new kinds give warnings of their kinds with the values 20,
21, and 22. These scenarios are tested by the tests of the same names in `Extraction/IssueLogTests.cs`.
