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

#### Test Scenarios

**TextCommand_Run_ShowIssues_WritesIssuesToStderrNotStdout**: A document with readable text, an unknown operator, and
three glyphs of a CID font without ToUnicode is read with `--show-issues` while the console is captured; standard output
holds the separator and the text and no issue, standard error holds `page 1: [Warning] ContentOperation:`, the
unmapped-glyph warning for font `F2 (CidFont)`, and `page 1: 3 glyphs had no Unicode mapping`, and the exit code is 0.
This scenario is tested by `TextCommand_Run_ShowIssues_WritesIssuesToStderrNotStdout`.

**TextCommand_Run_ShowIssues_Raw_ReportsUnmappedCount**: The same document is read with `--raw --show-issues`; the
output has the text, the unmapped-glyph and content operation warnings, and the glyph count, and the exit code is 0.
This scenario is tested by `TextCommand_Run_ShowIssues_Raw_ReportsUnmappedCount`.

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
