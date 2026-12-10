### CheckUaCommand

#### Verification Approach

`CheckUaCommand` is verified with unit tests defined in `CheckUaCommandTests.cs`. The tests call
`CheckUaCommand.Run` through the `CommandTestSupport` helper, which supplies a `Context` that
writes to a log file in a temporary folder and returns the captured output with the exit code.
The documents (untagged, tagged with a standard font, and a clean PDF/UA document) are generated
with PdfKit, so no fixture files are needed. The tests assert on the printed lines and the exit
code. No test doubles are used.

#### Test Environment

N/A - standard test environment. Each test creates a unique temporary folder and deletes it
afterward.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Each issue is printed with its kind, its page when it has one, and its message.
- A document with issues gives exit code 1 and a failure summary with the issue count; a document
  without issues gives exit code 0 and a success line.
- A missing input file causes `ArgumentException`.

#### Test Scenarios

**CheckUaCommand_Run_UntaggedDocument_PrintsIssuesAndFails**: A plain document without tags is
checked; the exit code is 1 and the output contains `NotTagged` and `PDF/UA check failed`. This
scenario is tested by `CheckUaCommand_Run_UntaggedDocument_PrintsIssuesAndFails`.

**CheckUaCommand_Run_CleanPdfUaDocument_PassesWithExitCodeZero**: A tagged document that
identifies itself as PDF/UA and has no text is checked; the exit code is 0 and the output contains
`No PDF/UA issues found.`. This scenario is tested by
`CheckUaCommand_Run_CleanPdfUaDocument_PassesWithExitCodeZero`.

**CheckUaCommand_Run_StandardFont_ReportsOnlyFontIssueWithPage**: A tagged document that shows
text in Helvetica is checked; the exit code is 1 and the output contains
`FontNotEmbedded (page 1):` and the singular summary `PDF/UA check failed: 1 issue found.`. This
scenario is tested by `CheckUaCommand_Run_StandardFont_ReportsOnlyFontIssueWithPage`.

**CheckUaCommand_Run_NoFile_ThrowsArgumentException**: The command is run without an input file;
an `ArgumentException` is thrown. This scenario is tested by
`CheckUaCommand_Run_NoFile_ThrowsArgumentException`.
