### CheckPdfACommand

#### Verification Approach

`CheckPdfACommand` is verified with unit tests defined in `CheckPdfACommandTests.cs`. The tests call
`CheckPdfACommand.Run` through the `CommandTestSupport` helper, which supplies a `Context` that writes to a log file
in a temporary folder and returns the captured output with the exit code. The documents (a plain document, a clean
PDF/A-3b document, and a PDF/A-3b document with a standard font) are generated with PdfKit, so no fixture files are
needed. The tests assert on the printed lines and the exit code. No test doubles are used.

#### Test Environment

N/A - standard test environment. Each test creates a unique temporary folder and deletes it afterward.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Each issue is printed with its kind, its message, and its code.
- A document with issues gives exit code 1 and a failure summary with the issue count; a document without issues
  gives exit code 0 and a success line.
- The output states that the check is not a conformance validator and names veraPDF, whatever the result.
- A missing input file causes `ArgumentException`.

#### Test Scenarios

**CheckPdfACommand_Run_NotPdfADocument_PrintsIssuesAndFails**: A plain document without the PDF/A identification is
checked; the exit code is 1 and the output contains `MissingIdentification:` and `PDF/A check failed`. This scenario
is tested by `CheckPdfACommand_Run_NotPdfADocument_PrintsIssuesAndFails`.

**CheckPdfACommand_Run_CleanPdfADocument_PassesWithExitCodeZero**: A PDF/A-3b document without text is checked; the
exit code is 0 and the output contains `No common PDF/A-3 violations found.`. This scenario is tested by
`CheckPdfACommand_Run_CleanPdfADocument_PassesWithExitCodeZero`.

**CheckPdfACommand_Run_StandardFont_ReportsOnlyFontIssue**: A PDF/A-3b document that shows text in Helvetica is
checked; the exit code is 1, the output contains the singular summary `PDF/A check failed: 1 issue found.`, and
exactly one issue line is printed, which starts with `FontNotEmbedded:`. This scenario is tested by
`CheckPdfACommand_Run_StandardFont_ReportsOnlyFontIssue`.

**CheckPdfACommand_Run_AnyResult_StatesLimitationAndRecommendsVeraPdf**: A clean and a failing document are checked;
both outputs contain `not a conformance validator` and `veraPDF`. This scenario is tested by
`CheckPdfACommand_Run_AnyResult_StatesLimitationAndRecommendsVeraPdf`.

**CheckPdfACommand_Run_NoFile_ThrowsArgumentException**: The command is run without an input file; an
`ArgumentException` is thrown. This scenario is tested by `CheckPdfACommand_Run_NoFile_ThrowsArgumentException`.
