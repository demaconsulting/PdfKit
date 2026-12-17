### Validation

![SelfTest Structure](SelfTestView.svg)

#### Purpose

`Validation` orchestrates the self-validation test suite. Its single responsibility is to run a
fixed set of internal tests that exercise the tool's own functionality, print a summary to the
provided `Context`, and optionally serialize the results to a file. It does not define the
tool's requirements; it verifies that the tool behaves correctly in the deployment environment.

#### Data Model

`Validation` holds no instance state. The class is `internal static`; all state is local to
`Run` and the private test methods. **MinimumNameWidth**: `int` constant (19) — the minimum
width of the name column of the information table. **MinimumValueWidth**: `int` constant (50) —
the minimum width of the value column of the information table.

#### Key Methods

**Run**: Entry point for the self-validation suite.

- *Parameters*: `Context context` — the output channel and results configuration.
- *Returns*: `void`.
- *Preconditions*: `context` is not null.
- *Postconditions*: A summary has been printed; if `context.ResultsFile` was set, a results
  file has been written or an error has been recorded for an unsupported extension.

Calls `PrintValidationHeader`, constructs a `TestResults` object named
`"PdfKit Tool Self-Validation"`, calls `RunVersionTest`, `RunHelpTest`, and `RunCommandTests`, prints
totals (using `WriteError` if any tests failed), and calls `WriteResultsFile` if
`context.ResultsFile` is set.

**PrintValidationHeader**: Writes the report heading and the information table.

- *Parameters*: `Context context` — the output channel and heading depth.
- *Returns*: `void`.

Writes a heading at `context.HeadingDepth`, then the lines that `FormatInformationTable` returns
for the tool version, machine name, OS version, .NET runtime, and UTC time stamp.

**FormatInformationTable**: Formats the information table as Markdown lines of one width.

- *Parameters*: `IReadOnlyList<(string Name, string Value)> rows` — the name and value of each row.
- *Returns*: `IReadOnlyList<string>` — the header line, the separator line, and one line per row.
- *Preconditions*: `rows` is not null (`ArgumentNullException` otherwise).

Computes the two column widths once: the name column is `MinimumNameWidth` (19) characters wide
and the value column `MinimumValueWidth` (50), or as wide as the longest entry of that column
(including its header text, `Information` or `Value`) when one is longer. The header, the
separator, and every row are padded from these same widths, so every line of the table has the
same width. The method is `internal` so that the tests can format a table with long entries.

**RunVersionTest**: Verifies that `--version` produces a version string.

- *Parameters*: `Context context`, `DemaConsulting.TestResults.TestResults testResults`.
- *Returns*: `void`.

Creates a `ScratchDirectory`, builds a log path with `ScratchDirectory.PathOf`,
invokes `Program.Run` with `["--silent", "--log", logFile, "--version"]`, reads the log through the scope of the
directory, and
asserts the content matches a semver-like regex (`\b\d+\.\d+\.\d+`). Records pass or fail.
Any exception is caught by a broad `catch (Exception)` and recorded via `HandleTestException`.

**RunHelpTest**: Verifies that `--help` produces usage text.

- *Parameters*: `Context context`, `DemaConsulting.TestResults.TestResults testResults`.
- *Returns*: `void`.

Creates a `ScratchDirectory`, builds a log path with `ScratchDirectory.PathOf`,
invokes `Program.Run` with `["--silent", "--log", logFile, "--help"]`, reads the log through the scope of the
directory, and
asserts the content contains both `"Usage:"` and `"Options:"`. Records pass or fail. Any
exception is caught by a broad `catch (Exception)` and recorded via `HandleTestException`.

**RunCommandTests**: Runs one self-test for each PDF command and the self-test of the protection of an input.

- *Parameters*: `Context context`, `DemaConsulting.TestResults.TestResults testResults`.
- *Returns*: `void`.

Holds a table of eleven (name, check) pairs: `PdfKitTool_InfoCommand`, `PdfKitTool_TextCommand`,
`PdfKitTool_StructureCommand`, `PdfKitTool_MergeCommand`, `PdfKitTool_PagesCommand`, `PdfKitTool_MetadataCommand`,
`PdfKitTool_DecryptCommand`, `PdfKitTool_VerifyCommand`, `PdfKitTool_CheckUaCommand`, `PdfKitTool_CheckPdfACommand`, and
`PdfKitTool_OutputIsInputRefusal`. For each pair it calls `RunSelfTest`, which creates a `ScratchDirectory`, calls the
check (`CheckInfoCommand`, `CheckTextCommand`, and so on) with it, records a pass, writes `✓ {name} - Passed`, and
records any exception via `HandleTestException`, so that one failing command does not stop the others. A check has the
signature `Func<ScratchDirectory, string?>`: it returns `null` when it passed, returns a reason when the machine cannot
provide what the self-test needs, and throws for every failure (the checks without anything to skip are adapted by
`Passing`). Each check follows the same pattern: it generates its input documents, runs the command with `RunCommand`,
and calls `Expect` on the exit code and a fragment of the report; the checks of `merge`, `pages`, `metadata`, and
`decrypt` also run `info` (or `metadata`) on the output file to prove what was written.

`CheckHardLinkOutputRefusal` (`PdfKitTool_OutputIsInputRefusal`) writes a document, creates a hard link to it with
`ScratchDirectory.TryCreateLink(LinkKind.HardLink, ...)`, runs `decrypt` with the link as the output (through
`RunCommand`), and expects exit code 1, the message `is the input file`, and an input that is byte for byte unchanged.
Only when the hard link cannot be created does the check return the reason of FileScope; `RunSelfTest` then records the
outcome `Inconclusive` with the reason as the error message and writes `- {name} - Skipped: {reason}`. Every other
failure of the check, including a `NotSupportedException` from the command, is an exception and fails the self-test. The
overload that takes the link creator exists so that tests can prove both paths. `Run` counts an `Inconclusive` test in
`Total Tests:` and neither in `Passed:` nor in `Failed:`, so a skipped test does not fail the validation.

**RunCommand**: Runs the tool with a command line and returns the exit code and the report.

- *Parameters*: `ScratchDirectory dir`, `params string[] args` — the command and its arguments.
- *Returns*: `(int ExitCode, string Output)` — the exit code of the run and the text of the log.

Creates a log path in `dir`, creates a `Context` from `["--silent", "--log", logFile, ...args]`,
invokes `Program.Run`, takes the exit code, disposes the context to flush the log, and reads the
log. `Expect` throws `InvalidOperationException` with a message when a condition does not hold.

**Generated documents**: `WriteDocument` creates a document of a number of Letter pages with PdfKit (`PdfKitCore`); page
`n` shows `Self-test page n` at a different height on each page, so that no page text is taken for a repeated header or
footer, and the document can have a title. `CreateTaggedDocument` creates a one-page tagged PDF/UA document with a
heading and a paragraph for `structure`. The `verify` check creates a self-signed RSA certificate, exports it as the
trusted root, signs a generated document with `PdfDocumentSigner` and `PdfCertificateSigner` (`PdfKitSigning`), and also
writes a copy whose header byte is changed, so the digest no longer matches. The `check-ua` check runs on an untagged
document and expects exit code 1, and the `check-pdfa` check runs on a document that is not PDF/A and expects exit code
1 and `MissingIdentification`. No fixture file, network access, or installed certificate is needed.

**WriteResultsFile**: Serializes `testResults` to `context.ResultsFile`.

- *Parameters*: `Context context`, `DemaConsulting.TestResults.TestResults testResults`.
- *Returns*: `void`.

Determines the format from the file extension: `.trx` uses `TrxSerializer.Serialize`; `.xml`
uses `JUnitSerializer.Serialize`. Any other extension calls `context.WriteError` with a
descriptive message and returns without writing. Otherwise it writes the file with `context.Files.WriteAllText`, which
creates the folder of the results file when it does not exist and replaces an existing file in one step. Failures of the
write (including FileScope's `PathException` for a malformed path) are caught by a broad
`catch (Exception)` and reported via `context.WriteError`.

**CreateTestResult**: Creates a `TestResult` pre-populated with class and code-base metadata.

- *Parameters*: `string testName`.
- *Returns*: `DemaConsulting.TestResults.TestResult` with `ClassName = "Validation"` and
  `CodeBase = "PdfKitTool"`.

**FinalizeTestResult**: Sets elapsed duration and appends the result to the collection.

- *Parameters*: `DemaConsulting.TestResults.TestResult test`, `DateTime startTime`,
  `DemaConsulting.TestResults.TestResults testResults`.
- *Returns*: `void`.

**HandleTestException**: Records a test failure from a caught exception.

- *Parameters*: `DemaConsulting.TestResults.TestResult test`, `Context context`,
  `string testName`, `Exception ex`.
- *Returns*: `void`.

Sets `test.Outcome` to `Failed`, records `ex.Message` as `test.ErrorMessage`, and calls
`context.WriteError` with a failure message.

**Scratch directory**: Each self-test creates its own `ScratchDirectory`
(`ScratchDirectory.Create("pdfkit_validation_")`,
the scratch workspace of FileScope). It is a
uniquely named folder in the system temporary folder with a trusted `Scope` over it (`Scope`), and `PathOf` builds the
path of an entry in it, refusing a rooted name. Every file inside the folder is read and written through `Scope`.
`Dispose` deletes the folder with everything in it through the link-safe tree deletion of FileScope, which never enters
a link or touches its target. A failure to create the folder is caught by the broad `catch (Exception)` of the test
runner and recorded as a test failure.

#### Error Handling

`Run` throws `ArgumentNullException` if `context` is null. Each test runner wraps its body in
a broad `catch (Exception)` to ensure test-suite robustness: any unexpected exception is
recorded as a test failure via `HandleTestException` and execution continues with the next test;
a command self-test also fails when `Expect` finds an unexpected exit code or report.
`WriteResultsFile` catches file-write exceptions and reports them via `context.WriteError`.

An unsupported `context.ResultsFile` extension is treated as a user error: `WriteError` is
called with a descriptive message
(e.g., `"Error: Unsupported results file format '.json'. Use .trx or .xml extension."`) and
the method returns without writing a file, causing `context.ExitCode` to return 1.

#### Dependencies

- **Context** — output channel for header lines, test result lines, and summary totals.
- **Program** — `Program.Run` is called within each test runner to exercise the tool, including
  each PDF command.
- **FileScope** (Shared Package) — `Scope.WriteAllText` writes the results file and creates its folder;
  `ScratchDirectory` creates and deletes the scratch folder of each self-test, and its scope reads and writes the test
  files; `FsPath.Join` builds their paths.
- **PdfKitCore** — `PdfDocument` and the content builder generate the documents that the command
  self-tests read.
- **PdfKitSigning** — `PdfDocumentSigner` and `PdfCertificateSigner` sign the document of the
  `verify` self-test with a self-signed certificate.
- **TestResults** (OTS) — `TestResults`, `TestResult`, and `TestOutcome` types for accumulating and
  representing self-validation results, and `TrxSerializer` and `JUnitSerializer`
  (`DemaConsulting.TestResults.IO`) for serializing them to `.trx` and `.xml` files; see
  *TestResults*, the OTS integration design.

#### Callers

- **Program** — calls `Validation.Run(context)` when the `--validate` flag is set.
