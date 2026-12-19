# PdfKitTool

## Verification Approach

System-level verification uses end-to-end integration tests that invoke the tool as a real process via the `Runner.Run`
helper in `PdfKitToolTests.cs` and `PdfKitToolTests.Commands.cs`. Each test exercises the full stack — argument parsing,
dispatch, execution, and output — and validates both exit code and combined console output. The tests treat the tool as
a black box and assert only on observable outputs; no internal implementation details are assumed. The PDF commands are
verified on documents that the tests generate with PdfKit (plain, tagged, and signed with a self-signed certificate), in
a temporary working folder, so no fixture files or network access are needed.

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
combinations. Temporary files and directories are created and cleaned up within each test. The tests create their
folders with FileScope's `ScratchDirectory` (`ScratchDirectory.Create("pdfkit_test_")`, which owns a trusted FileScope
scope over its folder for the fixtures, written with its `Write` and `WriteText` helpers); the test helper `LinkGate`
creates the hard links, symbolic links, and junctions of the link scenarios through FileScope (in
`test/DemaConsulting.PdfKit.Tool.Tests/`), which skip, with the reason of FileScope, where the platform or user cannot
create them and fail instead when the run requires them (`FILESCOPE_REQUIRE_LINKS=1`, set in CI).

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
- Each PDF command (`info`, `text`, `structure`, `merge`, `pages`, `metadata`, `decrypt`, `verify`, `check-ua`,
  `check-pdfa`) runs on files generated with PdfKit and gives the report and exit code that its help card states.
- A command that writes a PDF file never overwrites its input.
- `merge` and `pages` carry the bookmarks, form fields, and tag structure of the pages with the pages and leave a
  kind of feature out when its flag is given.
- A failed command prints one `Error:` line and exits with code 1.
- `text --hidden` keeps, marks, or excludes hidden text and warns per page for `mark` and `exclude`, also about text of
  undetermined visibility, which it never drops or marks as hidden; `info` lists the
  layers of a file that has some.
- `info` summarizes the interactive form of a file that has one, and `text --annotations` prints the answers of its
  fields as labeled lines only when asked for.
- `info` reports how a viewer opens a file, whether it is a valid linearized file, its fonts and whether they are
  embedded, and its scripts, each only when the file has the property.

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
scratch folder, into which a three-page `sample.pdf` generated with PdfKit is written first; each run gives the
exit code and output fragment that its card states, and at least one command example exists. This scenario is
tested by `PdfKitTool_HelpExamples_AllCommandExamples_GiveStatedResults`.

**PdfKitTool_InfoCommand_File_PrintsSummary**: A two-page file with a title is generated, and `info a.pdf` is run
in its folder. The output has no banner, shows `Pages: 2` and the title, and the exit code is 0. This scenario is
tested by `PdfKitTool_InfoCommand_File_PrintsSummary`.

**PdfKitTool_InfoCommand_EncryptedFile_PrintsEncryptionDetails**: `info secret.pdf --password owner-secret` is run on an
AES-128 encrypted file, and the file is decrypted and inspected again. The first output has `Encrypted: yes`, the
algorithm `Aes128 (128-bit key)`, and `Opened with: owner password`; the copy shows `Encrypted: no` and no algorithm
line. This scenario is tested by `PdfKitTool_InfoCommand_EncryptedFile_PrintsEncryptionDetails`.
**PdfKitTool_TextCommand_PageRange_PrintsSelectedPages**: `text a.pdf --pages 2-` is run on a three-page file, in
reading order and with `--raw`. Both outputs hold the `--- Page 2 ---` separator and the text of page 3 and not the
text of page 1, and the exit code is 0. This scenario is tested by
`PdfKitTool_TextCommand_PageRange_PrintsSelectedPages`.

**PdfKitTool_TextCommand_ShowIssues_ReportsMalformedPage**: `text issues.pdf` is run with and without `--show-issues` on
a file with an unknown operator and three glyphs without Unicode text. The exit code is 0 both times; the output with
the option has the separator, the text, `page 1: [Warning] ContentOperation:`, and
`page 1: 3 glyphs had no Unicode mapping`; the output without it has no warning. This scenario is tested by
`PdfKitTool_TextCommand_ShowIssues_ReportsMalformedPage`.

**PdfKitTool_TextCommand_CjkPredefinedCMap_DecodesTextWithoutSetup**: `text cjk.pdf --show-issues` is run on a file that
shows 日本語 in Shift-JIS through a Type 0 font naming the predefined CMap `90ms-RKSJ-H` of Adobe-Japan1 without a
ToUnicode map. The exit code is 0, the output holds 日本語, and no glyph is reported without Unicode mapping, because
the tool carries the CJK package, which PdfKitCore discovers by itself. This scenario is tested by
`PdfKitTool_TextCommand_CjkPredefinedCMap_DecodesTextWithoutSetup`.

**PdfKitTool_TextCommand_CjkChineseKoreanAndCollection_DecodesTextWithoutSetup**: `text <file> --show-issues` is run on
a file that shows 中文 in GBK through `GBK-EUC-H` of Adobe-GB1, on one that shows 한국어 in UHC through `KSCms-UHC-H` of
Adobe-Korea1, and on one whose Identity-H font of Adobe-Japan1 shows the CIDs 843 and 845, each without a ToUnicode map.
The exit codes are 0, the outputs hold 中文, 한국어, and あい, and no glyph is reported without Unicode mapping. This
scenario is tested by `PdfKitTool_TextCommand_CjkChineseKoreanAndCollection_DecodesTextWithoutSetup`.

**PdfKitTool_TextCommand_Hidden_IncludesMarksOrExcludesInvisibleText**: `text hidden.pdf` is run on a file with a
visible line and an invisible text layer line by default, with `--hidden mark`, `--hidden exclude`, and `--hidden drop`.
The default output has both lines and no warning; `mark` has `[hidden: Secret instructions]` and the warning
`page 1: 19 hidden glyphs (invisible render mode: 19)`; `exclude` has no trace of the hidden line and the warning;
`drop` exits with code 1 and names the valid values. This scenario is tested by
`PdfKitTool_TextCommand_Hidden_IncludesMarksOrExcludesInvisibleText`.

**PdfKitTool_TextCommand_Hidden_SoftMaskedTextIsUndeterminedNotHidden**: `text` is run on a file with a soft-masked
line with `--hidden mark` and `--hidden exclude`; the line is printed unwrapped in both, the hidden warning is not
written, and the undetermined warning (`render the page to check`) is. This scenario is tested by
`PdfKitTool_TextCommand_Hidden_SoftMaskedTextIsUndeterminedNotHidden`.

**PdfKitTool_InfoCommand_OptionalContent_PrintsLayerSummary**: `info` is run on a file with a layer that is off by
default and on a file without layers; the first output has `Optional content: 2 groups (1 off by default)` and the line
of the hidden layer with its print state, the second no optional content line. This scenario is tested by
`PdfKitTool_InfoCommand_OptionalContent_PrintsLayerSummary`.

**PdfKitTool_Commands_InfoAndTextOnFilledForm_ReportFieldsAndAnnotationText**: `info` is run on a filled form and on a
plain file, and `text` on the form by default, with `--annotations widgets`, and with `--annotations drop`. The form's
summary has `Form: 5 fields (4 filled, 0 signed), NeedAppearances no` and the plain file's none; the default text has no
answer; the text with the option has `[field name] Ada Lovelace` and never the password field's value; the invalid
value exits with code 1 and names the valid kinds. This scenario is tested by
`PdfKitTool_Commands_InfoAndTextOnFilledForm_ReportFieldsAndAnnotationText`.

**PdfKitTool_InfoCommand_DocumentFeatures_PrintsLanguageLabelsAttachmentsAndConformance**: `info` is run on a file with
a language, page labels, an embedded file in the name tree, an attachment annotation, and PDF/A-2b and PDF/UA-1
metadata, and on a plain file; the first output has `Language: en-US`,
`Page labels: page 1 = "i", page 3 = "1", page 5 = "7"`,
`Embedded files: 2 (1 attachment annotation, 1 in the name tree), portfolio no`, `PDF/A: PDF/A-2b`, and
`PDF/UA: PDF/UA-1`; the second has none of these lines. This scenario is tested by
`PdfKitTool_InfoCommand_DocumentFeatures_PrintsLanguageLabelsAttachmentsAndConformance`.

**PdfKitTool_InfoCommand_DocumentProperties_PrintsDisplayLinearizationFontsAndJavaScript**: `info` is run on a
linearized file that asks for two-page layout, the bookmarks, and the title display, uses a font without a font program,
and has an open action script, on a file with an embedded font and Courier, and on a file without text; the first output
has `Display: page layout TwoPageLeft, page mode UseOutlines, display title yes`, `Linearized: yes (valid)`,
`Fonts: 1 (1 not embedded: Helvetica)`, and `JavaScript: 1 script`; the second has `Fonts: 2 (1 not embedded: Courier)`;
the third has none of the four lines. This scenario is tested by
`PdfKitTool_InfoCommand_DocumentProperties_PrintsDisplayLinearizationFontsAndJavaScript`.

**PdfKitTool_StructureCommand_TaggedFile_PrintsTagTree**: `structure tagged.pdf` is run on a tagged file; the output
shows the `H1` element with its text and the exit code is 0. This scenario is tested by
`PdfKitTool_StructureCommand_TaggedFile_PrintsTagTree`.

**PdfKitTool_ModifyCommands_MergeAndPages_WriteNewFiles**: Two files are merged (with a page range on one), a page
is deleted, a page is rotated, and a title is set, each step reading the file that the step before wrote; `info`
on the last file shows three pages, a page with rotation 90, and the title. This scenario is tested by
`PdfKitTool_ModifyCommands_MergeAndPages_WriteNewFiles`.

**PdfKitTool_MergeAndPages_BookmarksFieldsAndStructure_FollowPages**: A two-page file with a bookmark and a form
field per page is merged with itself; pages are then selected from and deleted from the result, and a tagged file is
merged with and without `--no-structure`. Every run exits with 0. The merged file has the four bookmarks and four
fields, the repeated field names with the suffixes `_2`; the selection and the deletion keep exactly the bookmarks and
fields of their pages; the tagged merge has the heading and paragraph in its tag tree and the `--no-structure` merge has
no tag tree. This scenario is tested by `PdfKitTool_MergeAndPages_BookmarksFieldsAndStructure_FollowPages`.

**PdfKitTool_ModifyCommands_OutputIsInput_RefusesAndKeepsInput**: `pages`, `merge`, `metadata`, and `decrypt` are run
with the input file as the output file. Each exits with code 1 and says `is the input file`, and the input file is
unchanged. This scenario is tested by `PdfKitTool_ModifyCommands_OutputIsInput_RefusesAndKeepsInput`.

**PdfKitTool_LogFlag_NamesFileOfCommand_RefusesAndKeepsFile**: Commands are run with `--log` naming a file the command
uses: the input of `merge`, `pages`, `metadata`, `decrypt`, `info`, and `text`, an input with a page range, a
dot-segment spelling of an input, the `--xmp` input file of `metadata`, the `--trust` file of `verify`, and the output
of `decrypt`. Each exits with code 1 with `Error: The log file ...`, and every input is unchanged (not truncated or
replaced by a log) and no output is created. This scenario is tested by
`PdfKitTool_LogFlag_NamesFileOfCommand_RefusesAndKeepsFile`.

**PdfKitTool_DecryptCommand_OutputThroughJunctionToInputFolder_RefusesAndKeepsInput**: `decrypt` is run with an output
path that reaches the folder of the input through a directory link (a junction on Windows). The exit code is 1, the
output says `is the input file`, and the input file is unchanged; the input is in `real/in.pdf` and the link `alias`
points to `real`. The scenario is skipped with the reason where directory links cannot be created, and fails when CI
requires them. This scenario is tested by
`PdfKitTool_DecryptCommand_OutputThroughJunctionToInputFolder_RefusesAndKeepsInput`.

**PdfKitTool_ModifyCommands_Success_LeaveNoTemporaryFiles**: `merge` and then `pages` are run in a folder with relative
file names, so the paths resolve against the working directory of the run; both exit with code 0 and the folder holds
exactly the inputs and the two outputs, so no temporary file of the atomic write remains. This scenario is tested by
`PdfKitTool_ModifyCommands_Success_LeaveNoTemporaryFiles`.

**PdfKitTool_DecryptCommand_File_WritesCopy**: `decrypt a.pdf -o copy.pdf` is run on a file that is not encrypted;
the exit code is 0, the output names the copy, and the copy exists. This scenario is tested by
`PdfKitTool_DecryptCommand_File_WritesCopy`.

**PdfKitTool_VerifyCommand_Signatures_ExitCodeFollowsVerdict**: A document is signed with a self-signed certificate.
`verify` exits with 0 for the signed file, with 0 and `Trusted: yes` when `--trust` names the certificate, and with
1 for a copy with a changed byte and for an unsigned file, each with its verdict in the output. This scenario is
tested by `PdfKitTool_VerifyCommand_Signatures_ExitCodeFollowsVerdict`. Because the packaged tool carries
PdfKitSigning and the Pkcs runtime dependency, this scenario also shows that they work in the built tool.

**PdfKitTool_CheckUaCommand_Files_ExitCodeFollowsIssues**: `check-ua` exits with 1 and reports `NotTagged` for an
untagged file, and with 0 and `No PDF/UA issues found.` for a clean PDF/UA file. This scenario is tested by
`PdfKitTool_CheckUaCommand_Files_ExitCodeFollowsIssues`.

**PdfKitTool_CheckPdfACommand_Files_ExitCodeFollowsIssues**: `check-pdfa` exits with 1 and reports
`MissingIdentification` for a file that is not PDF/A, and with 0 and `No common PDF/A-3b violations found.` for a clean
PDF/A-3b file; both outputs state that the check is not a conformance validator and name veraPDF. This scenario is
tested by `PdfKitTool_CheckPdfACommand_Files_ExitCodeFollowsIssues`.

**PdfKitTool_CheckPdfACommand_Level_ChecksNamedLevelAndNeverPassesUnchecked**: a clean file that claims PDF/A-2b exits 0
without `--level` (`No common PDF/A-2b violations found.`) and with `--level 2b`; with `--level 3b` it exits 1 with
`IdentificationMismatch`; a clean PDF/A-4 file exits 0 with `--level 4`; and a file that claims part 9, a part this
version does not check, exits 1 with `UnsupportedConformance` and never prints the success line. This scenario is tested
by `PdfKitTool_CheckPdfACommand_Level_ChecksNamedLevelAndNeverPassesUnchecked`.

**PdfKitTool_CommandErrors_MissingFileBadRangeUnknownCommand_ReportErrorWithExitCodeOne**: A missing file, a page
range past the end of the file, a file that is not a PDF, and an unknown command each give exit code 1 and an
`Error:` line without a stack trace. A failing command run with `--silent` and `--log` prints nothing and writes
the error to the log. This scenario is tested by
`PdfKitTool_CommandErrors_MissingFileBadRangeUnknownCommand_ReportErrorWithExitCodeOne`.

**PdfKitTool_CommandOutput_NonAsciiText_IsWrittenAsUtf8**: A file whose title holds non-ASCII characters is inspected
with `info` and the redirected standard output is decoded as UTF-8; the title comes back unchanged. This scenario is
tested by `PdfKitTool_CommandOutput_NonAsciiText_IsWrittenAsUtf8`.

**PdfKitTool_CommandOutput_LogOption_WritesReportToLogFile**: `info a.pdf --silent --log info.log` is run; the
console output is empty and the log holds the report. This scenario is tested by
`PdfKitTool_CommandOutput_LogOption_WritesReportToLogFile`.
