### CheckPdfACommand

#### Verification Approach

`CheckPdfACommand` is verified with unit tests defined in `CheckPdfACommandTests.cs`. The tests call
`CheckPdfACommand.Run` through the `CommandTestSupport` helper, which supplies a `Context` that writes to a log file in
a temporary folder and returns the captured output with the exit code. The documents (a plain document, a clean PDF/A-3b
document, a PDF/A-3b document with a standard font, and clean documents whose XMP identification claims PDF/A-1b,
PDF/A-2b, PDF/A-4 (also 4e and 4f, made with a PDF 2.0 header and no information dictionary), part 5, and part 9) are
generated with PdfKit, so no fixture files are needed; PdfKit writes PDF/A-3 only, so
a document of another part is the PDF/A-3b document with the identification in its XMP metadata changed. The tests
assert on the printed lines and the exit code. No test doubles are used.

#### Test Environment

N/A - standard test environment. Each test creates a unique temporary folder and deletes it afterward.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Each issue is printed with its kind, its message, and its code.
- Without `--level` the level the XMP metadata claims is checked and named (`Checked as PDF/A-2b (claimed by the XMP
  metadata)`); a file without a claim is reported and named as checked as PDF/A-3b.
- `--level` accepts the level with or without the `A` or `PDF/A-` prefix and in any case, checks that level, and names
  it (`requested with --level`); a value that is not a level is rejected with a message that lists the levels.
- A claim of a part that is not checked gives the unsupported issue with its code, exit code 1, and neither a checked
  level nor a success line.
- A document with issues gives exit code 1 and a failure summary with the issue count; a document without issues
  gives exit code 0 and a success line that names the checked level.
- The output states that the check is not a conformance validator and names veraPDF, whatever the result.
- A missing input file causes `ArgumentException`.

#### Test Scenarios

**CheckPdfACommand_Run_NotPdfADocument_PrintsIssuesAndFails**: A plain document without the PDF/A identification is
checked; the exit code is 1 and the output contains `MissingIdentification:` and `PDF/A check failed`. This scenario
is tested by `CheckPdfACommand_Run_NotPdfADocument_PrintsIssuesAndFails`.

**CheckPdfACommand_Run_CleanPdfADocument_PassesWithExitCodeZero**: A PDF/A-3b document without text is checked; the
exit code is 0 and the output contains `Checked as PDF/A-3b (claimed by the XMP metadata)` and
`No common PDF/A-3b violations found.`. This scenario is tested by
`CheckPdfACommand_Run_CleanPdfADocument_PassesWithExitCodeZero`.

**CheckPdfACommand_Run_ClaimedPart2_ChecksClaimedLevel**: A clean document that claims PDF/A-2b is checked without a
level; the exit code is 0 and the output names PDF/A-2b as claimed and in the success line. This scenario is tested by
`CheckPdfACommand_Run_ClaimedPart2_ChecksClaimedLevel`.

**CheckPdfACommand_Run_LevelOptionForms_AllNameTheSameLevel**: The same document is checked with `--level` set to `2b`,
`A2b`, `PDF/A-2b`, `pdf/a-2B`, and `2B`; each gives exit code 0 and `Checked as PDF/A-2b (requested with --level)`.
This scenario is tested by `CheckPdfACommand_Run_LevelOptionForms_AllNameTheSameLevel`.

**CheckPdfACommand_Run_InvalidLevel_ThrowsArgumentException** (error path): The values `5`, `2`, `1u`, `b`, and the
empty text give an `ArgumentException` with the message
`Invalid --level value '{value}'; use 1a, 1b, 2a, 2b, 2u, 3a, 3b, 3u, 4, 4e, or 4f`. This scenario is tested by
`CheckPdfACommand_Run_InvalidLevel_ThrowsArgumentException`.

**CheckPdfACommand_Run_LevelOtherThanClaim_ReportsMismatch**: A clean PDF/A-3b document is checked with `--level 2b`;
the exit code is 1, the output names PDF/A-2b as requested, contains the mismatch line with its code, and has no success
line. This scenario is tested by `CheckPdfACommand_Run_LevelOtherThanClaim_ReportsMismatch`.

**CheckPdfACommand_Run_UnsupportedClaim_ReportedNotClean** (error path): Documents that claim part 5 and part 9 each
give exit code 1, one issue line `UnsupportedConformance:` that names the checked parts (PDF/A-1 to PDF/A-4) with
`(pdfa.unsupported-conformance)`, the summary `PDF/A check failed: 1 issue found.`, and neither `Checked as` nor
`No common`. This scenario is tested by `CheckPdfACommand_Run_UnsupportedClaim_ReportedNotClean`.

**CheckPdfACommand_Run_Part4_ChecksClaimedLevelAndReportsViolations**: A clean document for each of PDF/A-4, PDF/A-4e,
and PDF/A-4f (PDF 2.0, `pdfaid:rev` 2020, no information dictionary; level F with an attached file) is checked without a
level and gives exit code 0, `Checked as {level} (claimed by the XMP metadata)`, and the success line of the level; the
same document with an information dictionary gives exit code 1 and the `ForbiddenFeature` line that names it; a file
that claims PDF/A-4f without an embedded file gives exit code 1 and the `EmbeddedFileNotAssociated` line. This scenario
is tested by `CheckPdfACommand_Run_Part4_ChecksClaimedLevelAndReportsViolations`.

**CheckPdfACommand_Run_Part1_ChecksClaimedLevelAndReportsViolations**: A clean document that claims PDF/A-1b is checked
without a level and gives exit code 0, `Checked as PDF/A-1b (claimed by the XMP metadata)`, and the success line of
PDF/A-1b; the same file checked with `--level 1a` gives exit code 1, `Checked as PDF/A-1a (requested with --level)`, and
the mismatch line; the same document saved with a cross-reference stream gives exit code 1 and the `ForbiddenFeature`
line that names the cross-reference stream. This scenario is tested by
`CheckPdfACommand_Run_Part1_ChecksClaimedLevelAndReportsViolations`.

**CheckPdfACommand_Run_NoClaim_ChecksAsPdfA3b**: A plain document is checked; the output contains `Checked as PDF/A-3b
(the file claims no PDF/A level)` and `MissingIdentification:`. This scenario is tested by
`CheckPdfACommand_Run_NoClaim_ChecksAsPdfA3b`.

**CheckPdfACommand_Run_StandardFont_ReportsOnlyFontIssue**: A PDF/A-3b document that shows text in Helvetica is
checked; the exit code is 1, the output contains the singular summary `PDF/A check failed: 1 issue found.`, and
exactly one issue line is printed, which starts with `FontNotEmbedded:`. This scenario is tested by
`CheckPdfACommand_Run_StandardFont_ReportsOnlyFontIssue`.

**CheckPdfACommand_Run_AnyResult_StatesLimitationAndRecommendsVeraPdf**: A clean and a failing document are checked;
both outputs contain `not a conformance validator` and `veraPDF`. This scenario is tested by
`CheckPdfACommand_Run_AnyResult_StatesLimitationAndRecommendsVeraPdf`.

**CheckPdfACommand_Run_NoFile_ThrowsArgumentException**: The command is run without an input file; an
`ArgumentException` is thrown. This scenario is tested by `CheckPdfACommand_Run_NoFile_ThrowsArgumentException`.
