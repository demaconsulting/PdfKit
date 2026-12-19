### TextCommand

#### Verification Approach

`TextCommand` is verified with unit tests defined in `TextCommandTests.cs`. Each test generates a
PDF document with PdfKit through `CommandTestSupport` (a document with several pages of sample
text, or a tagged document), writes it to a temporary folder, and runs `TextCommand.Run` with a
`Context` that writes to a log file. The tests assert on the captured output, the exit code, or the
thrown exception. The scenario that tells standard output from standard error captures the console streams instead of
the log (so the class belongs to the sequential test collection). No PDF fixture files are used and no test double is
needed.

#### Test Environment

N/A - standard test environment. Each test creates its own uniquely named folder below the system
temporary folder and deletes it afterward.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Each selected page is printed after a `--- Page N ---` separator line, followed by its text.
- The default output is in reading order, and a tagged document is read through its structure.
- With `--raw` the output is in content order.
- Running headers, footers, and page numbers are omitted by default and kept in their reading position with
  `--include-decorations`.
- With `--pages` only the listed pages are printed, with their own page numbers.
- With `--show-issues` the issues and the unmapped glyph count of each printed page (and of the document) are written
  to standard error as warnings, in reading order and with `--raw`; standard output and the exit code are unchanged;
  without the option nothing is reported.
- A page range that names a page the document does not have causes `ArgumentException`.
- With `--hidden`, `include` (the default) prints everything as before, `mark` wraps the hidden words (also in a line
  that mixes hidden and visible words) in the reading-order text, `exclude` leaves them out, `mark` and `exclude` warn
  on standard error once per page with hidden glyphs whether or not `--show-issues` is given, and any other value
  causes `ArgumentException` that lists the valid values.
- Text of undetermined visibility (soft masked, blend mode not evaluated, or white or black text over a backdrop PdfKit
  cannot see) is never wrapped or left out; `mark` and `exclude` write one more warning on standard error for each page
  that has some (`page N: K glyphs with undetermined visibility (reasons); render the page to check`), after the hidden
  warning of the page when it has both, and the default `include` writes nothing about it.
- With `--annotations` (a comma-separated list of kinds), the text of the selected annotations follows the text of each
  page as labeled lines (`[field NAME] text`), with control characters of the file shown as spaces and the value of a
  password field never printed; with `--raw` it follows as plain lines; without the option nothing is added; an invalid
  value causes `ArgumentException` that lists the valid kinds.

#### Test Scenarios

**TextCommand_Run_AnnotationsDefault_PrintsNoAnnotationText**: A filled form is read in reading order and raw without
the option; the reading-order output is exactly the separator, the page text, and an empty line, and neither output has
a field value. This scenario is tested by `TextCommand_Run_AnnotationsDefault_PrintsNoAnnotationText`.

**TextCommand_Run_AnnotationsWidgets_PrintsLabeledFieldLines**: The form is read with `--annotations Widgets`; the
output is the page text, a blank line, then `[field name] Ada Lovelace`, `[field city] London`, and
`[field note name] first second` (the line feeds of the name and the value shown as spaces), and never the value of the
password field. This scenario is tested by `TextCommand_Run_AnnotationsWidgets_PrintsLabeledFieldLines`.

**TextCommand_Run_AnnotationsKinds_SelectByKind**: The form is read with `freetext,stamps,others`, with `stamps,
widgets`, and with `all`; the first has no field line, the second and the third have the same field lines. This scenario
is tested by `TextCommand_Run_AnnotationsKinds_SelectByKind`.

**TextCommand_Run_AnnotationsFreeTextStampsOthers_PrintsLabeledLinesByKind**: A document with a two-line free text
annotation, a stamp, and a sticky note, each with an appearance that shows its text, is read with `all` (the lines
`[FreeText] first second`, `[Stamp] APPROVED`, and `[Text] Sticky` after the page text, the line break shown as a
space), with each of `freetext`, `stamps`, and `others` alone (only that line), and with `--raw --annotations all` (the
plain texts, no labels). This scenario is tested by
`TextCommand_Run_AnnotationsFreeTextStampsOthers_PrintsLabeledLinesByKind`.

**TextCommand_Run_AnnotationsRaw_UsesTextOption**: The form is read with `--raw --annotations widgets`; the page text is
followed by the field values as plain lines, without labels and without the password value. This scenario is tested by
`TextCommand_Run_AnnotationsRaw_UsesTextOption`.

**TextCommand_Run_AnnotationsInvalidValue_ThrowsArgumentException**: `--annotations widgets,bogus` throws
`ArgumentException` naming the value and listing `widgets, freetext, stamps, others, or all`, and so does a trailing
comma. This scenario is tested by `TextCommand_Run_AnnotationsInvalidValue_ThrowsArgumentException`.

**TextCommand_Run_HiddenDefault_PrintsHiddenTextWithoutWarning**: A page with a visible line and an invisible line is
read without the option, with `--hidden include`, and with `--raw`; the output has both lines, no `[hidden:`, and no
warning, and equals the output with `include`. This scenario is tested by
`TextCommand_Run_HiddenDefault_PrintsHiddenTextWithoutWarning`.

**TextCommand_Run_HiddenMark_WrapsHiddenTextAndWarns**: The same page is read with `--hidden Mark`; the invisible line
is `[hidden: Secret instructions]`, the visible line is not wrapped, and `page 1: 19 hidden glyphs (invisible render
mode: 19)` is written. This scenario is tested by `TextCommand_Run_HiddenMark_WrapsHiddenTextAndWarns`.

**TextCommand_Run_HiddenMark_MixedLine_WrapsOnlyHiddenWords**: A line whose last two words are invisible is read with
`--hidden mark`; the line is `Visible words [hidden: secret plan]`. This scenario is tested by
`TextCommand_Run_HiddenMark_MixedLine_WrapsOnlyHiddenWords`.

**TextCommand_Run_HiddenExclude_OmitsHiddenTextAndWarns**: The page is read with `--hidden exclude` in reading order
and raw; the invisible line is absent and the warning is written. This scenario is tested by
`TextCommand_Run_HiddenExclude_OmitsHiddenTextAndWarns`.

**TextCommand_Run_HiddenMark_Raw_KeepsPlainTextAndWarns**: The page is read with `--raw --hidden mark`; the text is not
wrapped and the warning is written. This scenario is tested by `TextCommand_Run_HiddenMark_Raw_KeepsPlainTextAndWarns`.

**TextCommand_Run_HiddenWarning_StderrWithoutShowIssuesAndCanBeSilenced**: With the console captured, `--hidden exclude`
without `--show-issues` writes the warning to standard error once and none to standard output, and a silent context
writes nothing more. This scenario is tested by `TextCommand_Run_HiddenWarning_StderrWithoutShowIssuesAndCanBeSilenced`.

**TextCommand_Run_HiddenInvalidValue_ThrowsArgumentException**: `--hidden drop` throws `ArgumentException` naming the
value and listing `include, mark, or exclude`. This scenario is tested by
`TextCommand_Run_HiddenInvalidValue_ThrowsArgumentException`.

**TextCommand_Run_UndeterminedMark_KeepsTextAndWarnsOnStderr**: a page with soft-masked text is read with
`--hidden mark`
while the console is captured; the text is printed without `[hidden:`, and standard error has one line
`page 1: K glyphs with undetermined visibility (soft masked: K); render the page to check` and no hidden warning. This
scenario is tested by `TextCommand_Run_UndeterminedMark_KeepsTextAndWarnsOnStderr`.

**TextCommand_Run_UndeterminedExclude_KeepsTextAndWarnsOnStderr**: the same page is read with `--hidden exclude`; the
text is still printed and the same line is written. This scenario is tested by
`TextCommand_Run_UndeterminedExclude_KeepsTextAndWarnsOnStderr`.

**TextCommand_Run_UndeterminedDefault_WritesNothing**: the same page is read with the default handling and with
`--hidden include`; the text is printed and nothing is written about undetermined visibility. This scenario is tested by
`TextCommand_Run_UndeterminedDefault_WritesNothing`.

**TextCommand_Run_UndeterminedAndHidden_WritesBothLines**: a page with white text on the white page and soft-masked text
is read with `--hidden mark`; standard error has the hidden line and then the undetermined line, the white text is
wrapped as hidden, and the soft-masked text is not. This scenario is tested by
`TextCommand_Run_UndeterminedAndHidden_WritesBothLines`.

**TextCommand_Run_ShowIssues_WritesIssuesToStderrNotStdout**: A document with readable text, an unknown operator, and
three glyphs of a CID font without ToUnicode is read with `--show-issues` while the console is captured; standard output
holds the separator and the text and no issue, standard error holds `page 1: [Warning] ContentOperation:`, the
unmapped-glyph warning for font `F2 (CidFont)`, and `page 1: 3 glyphs had no Unicode mapping`, and the exit code is 0.
This scenario is tested by `TextCommand_Run_ShowIssues_WritesIssuesToStderrNotStdout`.

**TextCommand_Run_ShowIssues_Raw_ReportsUnmappedCount**: The same document is read with `--raw --show-issues`; the
output has the text, the unmapped-glyph and content operation warnings, and the glyph count, and the exit code is 0.
This scenario is tested by `TextCommand_Run_ShowIssues_Raw_ReportsUnmappedCount`.

**TextCommand_Run_ShowIssues_Raw_ReportsDocumentIssuesBeforePagesOnce**: A document whose page tree lists a kid that
does not exist is read with `--show-issues`, with and without `--raw`; the surviving page is printed and the line
`document: [Warning] SkippedPageTreeNode: ...` is written once, before the first page, in both modes. This scenario is
tested by `TextCommand_Run_ShowIssues_Raw_ReportsDocumentIssuesBeforePagesOnce`.

**TextCommand_Run_ShowIssuesAbsent_NoIssueOutput**: The same document is read without the option, in reading order and
raw; the output has the text and neither a warning nor a glyph count, and the exit code is 0. This scenario is tested by
`TextCommand_Run_ShowIssuesAbsent_NoIssueOutput`.

**TextCommand_Run_AllPages_PrintsEachPageAfterSeparator**: A three-page document is read without
options; the exit code is 0, the first line is `--- Page 1 ---`, the next line is the text of
page 1, and the separator of page 2 and the text of page 3 are present. This scenario is tested by
`TextCommand_Run_AllPages_PrintsEachPageAfterSeparator`.

**TextCommand_Run_PageRange_PrintsOnlyThosePages**: A four-page document is read with
`--pages 2,4`; the separators of pages 2 and 4 are present, and the separator of page 1 and the
text of page 3 are absent. This scenario is tested by `TextCommand_Run_PageRange_PrintsOnlyThosePages`.

**TextCommand_Run_RawOption_PrintsContentOrderText**: A two-page document is read with `--raw`;
the exit code is 0 and the output has the first separator and the text of both pages. This
scenario is tested by `TextCommand_Run_RawOption_PrintsContentOrderText`.

**TextCommand_Run_IncludeDecorations_KeepsDecorationsInPosition**: A four-page document with a running header, a
footer, and a page number on every page is read without and with `--include-decorations`. Page 2 of the first output has
the body line and none of the three decorations; page 2 of the second has the header, the body line, the footer, and the
page number, in that order. This scenario is tested by `TextCommand_Run_IncludeDecorations_KeepsDecorationsInPosition`.

**TextCommand_Run_TaggedDocument_PrintsStructureText**: A tagged document is read; the heading
text appears before the paragraph text, confirming the text follows the structure. This scenario is
tested by `TextCommand_Run_TaggedDocument_PrintsStructureText`.

**TextCommand_Run_PageOutOfRange_ThrowsArgumentException**: A one-page document is read with
`--pages 2`; an `ArgumentException` whose message contains "out of range" is thrown. This scenario
is tested by `TextCommand_Run_PageOutOfRange_ThrowsArgumentException`.
