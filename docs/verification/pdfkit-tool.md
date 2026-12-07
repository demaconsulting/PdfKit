# PdfKitTool

## Verification Approach

System-level verification uses end-to-end integration tests that invoke the tool as a real
process via the `Runner.Run` helper in `PdfKitToolTests.cs`. Each test exercises the full
stack — argument parsing, dispatch, execution, and output — and validates both exit code and
combined console output. The tests treat the tool as a black box and assert only on observable
outputs; no internal implementation details are assumed.

`Runner.Run` merges stdout and stderr into a single combined output string. Per-stream assertions
(e.g., "standard error is empty") are not possible at this level; all assertions are made
against the combined output.

The help examples are verified with the example runner of HelpCards. It saves the source
examples of each help card to a fresh scratch folder and calls a delegate for each command
example; the delegate runs the built tool in that folder with `Runner.RunInDirectory`, and the
runner compares the exit code and the output with the `exit` and `expect` values of the example.

## Test Environment

Integration tests run on .NET 10.0 and .NET 11.0 across Windows, Linux, and macOS.
All scenarios are expected to produce identical results on all supported runtime and platform
combinations. Temporary files and directories are created and cleaned up within each test.

## Acceptance Criteria

- All integration tests pass with zero failures across all supported runtimes and platforms.
- Exit code 0 is returned for all valid invocations.
- Exit code non-zero is returned for all invalid argument combinations.
- Results files are created at the specified paths when `--results` is used with `--validate`.
- Missing folders of `--log` and `--results` files are created.
- Silent mode (`--silent`) produces empty combined output.
- The `help` command lists the topics with exit code 0, and exits with code 2 for an unknown
  topic.
- Every command example in the help cards gives the exit code and output that its card states.

## Test Scenarios

**PdfKitTool_VersionFlag_Provided_OutputsVersion**: The `--version` flag is passed as
the sole argument; the tool outputs the version string and exits with code 0. This scenario is
tested by `PdfKitTool_VersionFlag_Provided_OutputsVersion`.

**PdfKitTool_HelpFlag_Provided_OutputsUsageInformation**: The `--help` flag is passed
as the sole argument; the combined output contains "Usage" and "Options" and the tool exits
with code 0. This scenario is tested by
`PdfKitTool_HelpFlag_Provided_OutputsUsageInformation`.

**PdfKitTool_ValidateFlag_Provided_RunsValidation**: The `--validate` flag is passed as
the sole argument; the combined output contains "Total Tests:" and the tool exits with code 0,
confirming the self-validation suite runs and completes successfully. This scenario is tested by
`PdfKitTool_ValidateFlag_Provided_RunsValidation`.

**PdfKitTool_ValidateWithTrxResults_Requested_GeneratesTrxFile**: The `--validate` flag
is combined with `--results <path>.trx`; a TRX file containing a `<TestRun` XML element is
created at the specified path and the tool exits with code 0. This scenario is tested by
`PdfKitTool_ValidateWithTrxResults_Requested_GeneratesTrxFile`.

**PdfKitTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile**: The `--validate` flag
is combined with `--results <path>.xml`; a JUnit XML file containing a `<testsuites` XML element
is created at the specified path and the tool exits with code 0. This scenario is tested by
`PdfKitTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile`.

**PdfKitTool_SilentFlag_Provided_SuppressesOutput**: The `--version` and `--silent`
flags are passed together; the combined output is empty or whitespace-only while the tool exits
with code 0, confirming silent mode suppresses all console output. This scenario is tested by
`PdfKitTool_SilentFlag_Provided_SuppressesOutput`.

**PdfKitTool_LogFlag_Provided_WritesOutputToFile**: The `--log <path>` flag is passed
pointing to a temporary file; the tool exits with code 0 and the log file is created containing
output that also appears in the combined console output. This scenario is tested by
`PdfKitTool_LogFlag_Provided_WritesOutputToFile`.

**PdfKitTool_UnknownArgument_Provided_ReturnsError**: An unrecognized argument
(`--unknown`) is passed; the tool exits with a non-zero code and the combined output contains
an error message identifying the unknown argument. This scenario is tested by
`PdfKitTool_UnknownArgument_Provided_ReturnsError`.

**PdfKitTool_OutputFiles_MissingFolder_CreatesFolders**: The `--validate` flag is
combined with `--log` and `--results` paths below folders that do not exist; the tool exits
with code 0, and the log file and the TRX file are written into the newly created folders. This
scenario is tested by `PdfKitTool_OutputFiles_MissingFolder_CreatesFolders`.

**PdfKitTool_LogFlag_FolderCannotBeCreated_ReportsError**: The `--log` path names a
folder that is an existing file; the tool exits with code 1 and the combined output is a single
`Error: Failed to open log file ...` line with no `Unexpected error`. This scenario is tested by
`PdfKitTool_LogFlag_FolderCannotBeCreated_ReportsError`.

**PdfKitTool_ResultsFlag_FolderCannotBeCreated_ReportsError**: The `--validate` flag is
combined with a `--results` path whose folder is an existing file; the self-tests run, the
combined output contains `Error: Failed to write results file:` and no `Unexpected error`, and
the tool exits with code 1. This scenario is tested by
`PdfKitTool_ResultsFlag_FolderCannotBeCreated_ReportsError`.

**PdfKitTool_LogFlag_FollowedByOption_ReportsMissingValue**: The arguments
`--log --silent` are passed in an empty working folder; the tool exits with code 1, the
combined output is exactly `Error: --log requires a filename argument` (no parameter-name
suffix), and no file is created. This scenario is tested by
`PdfKitTool_LogFlag_FollowedByOption_ReportsMissingValue`.

**PdfKitTool_ValidateWithDepth_DepthThree_OutputsCorrectHeadingLevel**: The `--validate`
flag is combined with `--depth 3`; the combined output contains `###` (heading at depth 3) and
the tool exits with code 0. This scenario is tested by
`PdfKitTool_ValidateWithDepth_DepthThree_OutputsCorrectHeadingLevel`.

**PdfKitTool_NoArguments_Invoked_DisplaysBanner**: The tool is invoked with no
arguments; the combined output contains the tool name and copyright notice and the exit code is
0. This scenario is tested by `PdfKitTool_NoArguments_Invoked_DisplaysBanner`.

**PdfKitTool_ResultAlias_LegacyFlag_WritesResultsFile**: The `--validate` flag is
combined with `--result <path>.trx` (the legacy alias); a TRX file is created at the specified
path and the tool exits with code 0. This scenario is tested by
`PdfKitTool_ResultAlias_LegacyFlag_WritesResultsFile`.

**PdfKitTool_ValidateWithBadExtension_ExtensionInvalid_ReturnsNonZero**: The `--validate`
flag is combined with `--results <path>.bad` (unsupported extension); the tool exits with a
non-zero code and no file is created at the specified path. This scenario is tested by
`PdfKitTool_ValidateWithBadExtension_ExtensionInvalid_ReturnsNonZero`.

**PdfKitTool_HelpTopics_HelpVerb_ListsTopics**: The `help` command is passed as the
sole argument; the combined output has the `Help topics (pdfkit help <topic>):` header and an
`id  description` row for every root topic, contains no banner, and
the tool exits with code 0. This scenario is tested by
`PdfKitTool_HelpTopics_HelpVerb_ListsTopics`.

**PdfKitTool_HelpTopics_UnknownTopic_ReturnsUsageError**: The arguments
`help no-such-topic` name a topic that does not exist; the tool exits with code 2 and the
combined output names the topic. This scenario is tested by
`PdfKitTool_HelpTopics_UnknownTopic_ReturnsUsageError`.

**PdfKitTool_HelpExamples_AllCommandExamples_GiveStatedResults**: The catalog that the
tool ships is built, and every command example of every card is run against the built tool in a
scratch folder; each run gives the exit code and output fragment that its card states, and at
least one command example exists. This scenario is tested by
`PdfKitTool_HelpExamples_AllCommandExamples_GiveStatedResults`.
