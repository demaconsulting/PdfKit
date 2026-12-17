### Validation

#### Verification Approach

`Validation` is verified with unit tests defined in `ValidationTests.cs`. Tests supply a real
`Context` object (not mocked) with controlled arguments and assert on exit codes, output
content, and result files. `Program` and FileScope also execute their real implementations;
no test doubles are introduced. The command self-tests generate their documents in memory with
the real PdfKit libraries, so no fixture files are needed. The tests use FileScope's `ScratchDirectory`
(`ScratchDirectory.Create("pdfkit_test_")`, a uniquely named folder with a trusted FileScope scope over it) for result
file paths, to keep tests isolated.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- `Validation.Run` throws `ArgumentNullException` for a null context argument.
- The validation summary output contains "Total Tests:", "Passed:", and "Failed:".
- Every line of the validation information table (header, separator, and rows) has the same
  width, including when a name or value is longer than its column minimum.
- `context.ExitCode` is 0 when all sub-tests pass.
- Every PDF command has a self-test (`PdfKitTool_{Name}Command`) that passes and is reported.
- `PdfKitTool_OutputIsInputRefusal` passes, or is reported as skipped with a reason when the machine cannot create a
  hard link; a skipped test is counted in the total and neither as passed nor as failed.
- TRX and JUnit XML result files are created with the correct XML root elements.
- An unsupported result file extension produces no file and an error message on the context.

#### Test Scenarios

**Validation_Run_NullContext_ThrowsArgumentNullException**: `Validation.Run` is called with a
null context argument; an `ArgumentNullException` is thrown, confirming the null guard at the
unit boundary. This scenario is tested by
`Validation_Run_NullContext_ThrowsArgumentNullException`.

**Validation_Run_WithSilentContext_PrintsSummary**: `Validation.Run` is called with a silent
context (output captured separately); the summary contains "Total Tests:", "Passed:", and
"Failed:", confirming the summary is always produced. This scenario is tested by
`Validation_Run_WithSilentContext_PrintsSummary`.

**Validation_Run_InformationTable_AllRowsHaveSameWidth**: `Validation.Run` is called with a silent
context and a log file; the information table in the log has seven rows (header, separator, and
five values, including the time stamp), and every row has the same width. This scenario is tested
by `Validation_Run_InformationTable_AllRowsHaveSameWidth`.

**Validation_FormatInformationTable_LongEntries_AllLinesHaveSameWidth**:
`Validation.FormatInformationTable` is called with a name longer than the 19-character name
minimum and an 80-character value, longer than the 50-character value minimum; the header,
separator, and both rows have the same width and contain the long entries in full, confirming
that the header and separator widen with the rows. This scenario is tested by
`Validation_FormatInformationTable_LongEntries_AllLinesHaveSameWidth`.

**Validation_Run_WithSilentContext_ExitCodeIsZero**: `Validation.Run` is called with a silent
context; `context.ExitCode` is 0 after the run, confirming all sub-tests pass in the standard
environment. This scenario is tested by `Validation_Run_WithSilentContext_ExitCodeIsZero`.

**Validation_Run_PdfCommands_EveryCommandHasPassingSelfTest**: `Validation.Run` is called with a
silent context and a log file; `context.ExitCode` is 0 and the log contains a
`PdfKitTool_{Name}Command - Passed` line for each of `Info`, `Text`, `Structure`, `Merge`,
`Pages`, `Metadata`, `Decrypt`, `Verify`, `CheckUa`, and `CheckPdfA`, confirming that every command is
exercised on generated documents and passes. The log also contains either
`PdfKitTool_OutputIsInputRefusal - Passed` or `PdfKitTool_OutputIsInputRefusal - Skipped:` followed by a reason, which
is the hard-link self-test: it passes where the machine can create a hard link and is reported as skipped, neither
passed nor failed, where it cannot, and the exit code stays 0. This scenario is tested by
`Validation_Run_PdfCommands_EveryCommandHasPassingSelfTest`.

**Validation_RunSelfTest_HardLinkUnavailable_IsSkippedWithReason**: The hard-link self-test runs with a link creator
that always refuses with the reason `no privilege`; the outcome is `Inconclusive` with that reason, the log has the line
`PdfKitTool_OutputIsInputRefusal - Skipped: a hard link cannot be created here: no privilege`, and the exit code is 0.
This scenario is tested by `Validation_RunSelfTest_HardLinkUnavailable_IsSkippedWithReason`.

**Validation_RunSelfTest_UnrelatedNotSupportedException_FailsTheSelfTest**: A check throws a `NotSupportedException`
that has nothing to do with links; the self-test is recorded as `Failed`, the exit code is 1, and nothing is reported as
skipped, so only the failed creation of a link is ever a skip. This scenario is tested by
`Validation_RunSelfTest_UnrelatedNotSupportedException_FailsTheSelfTest`.

**Validation_Run_WithTrxResultsFile_WritesTrxFile**: `Validation.Run` is called with a context
whose `ResultsFile` points to a temporary `.trx` path; a file is created at the specified path
and it contains a `<TestRun` XML element. This scenario is tested by
`Validation_Run_WithTrxResultsFile_WritesTrxFile`.

**Validation_Run_WithResultsFileInMissingFolder_WritesFile**: `Validation.Run` is called with a
context whose `ResultsFile` is a `.trx` path below a folder that does not exist; the folder is
created, the file contains a `<TestRun` XML element, and `context.ExitCode` is 0. This scenario
is tested by `Validation_Run_WithResultsFileInMissingFolder_WritesFile`.

**Validation_Run_WithResultsFolderBlockedByFile_ReportsError**: `Validation.Run` is called with
a silent context, a log file, and a `.trx` results path whose folder name is taken by an
existing file; `context.ExitCode` is 1 and the log contains
`Error: Failed to write results file:`. This scenario is tested by
`Validation_Run_WithResultsFolderBlockedByFile_ReportsError`.

**Validation_Run_WithXmlResultsFile_WritesXmlFile**: `Validation.Run` is called with a context
whose `ResultsFile` points to a temporary `.xml` path; a file is created at the specified path
and it contains a `<testsuites` XML element. This scenario is tested by
`Validation_Run_WithXmlResultsFile_WritesXmlFile`.

**Validation_Run_WithUnsupportedResultsFormat_DoesNotWriteFile**: `Validation.Run` is called
with a context whose `ResultsFile` has a `.json` extension (unsupported); no file is created,
no exception is thrown, and an error message indicating the unsupported format is written to
the context. This scenario is tested by
`Validation_Run_WithUnsupportedResultsFormat_DoesNotWriteFile`.
