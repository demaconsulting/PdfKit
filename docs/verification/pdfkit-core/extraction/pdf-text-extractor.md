### PdfTextExtractor

#### Verification Approach

The `PdfTextExtractor` unit is verified with unit tests in `Extraction/PdfTextExtractorTests.cs`. Each test opens a
hand-written one-page document from the `ExtractionTestFile` helper (written with the independent `PdfTestFileBuilder`)
whose content states the case directly, with a test font of WinAnsiEncoding, width 500 for every code, and descent and
ascent of −200 and 800, so every expected position is computed by hand. The extractor runs with its documented
dependencies, the content interpreter and the page; nothing is mocked.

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
