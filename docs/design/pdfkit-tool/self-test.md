## SelfTest

![SelfTest Structure](SelfTestView.svg)

### Overview

The `SelfTest` subsystem provides the self-validation framework for the PdfKit Tool.
It is invoked when the user passes `--validate` on the command line. The subsystem runs a
built-in suite of tests that exercise the tool's own capabilities, prints a pass/fail summary,
and optionally writes the results to a TRX or JUnit XML file for CI/CD integration. The
`SelfTest` subsystem contains one unit: `Validation`.

### Interfaces

**Validation.Run**: Runs all self-validation tests, prints a summary, and optionally writes a
results file.

- *Type*: In-process .NET static method.
- *Role*: Provider.
- *Contract*: Accepts a `Context` argument. Prints a Markdown-formatted heading (depth
  controlled by `context.HeadingDepth`) and a table of environment metadata, executes each test
  runner (`RunVersionTest`, `RunHelpTest`, `RunCommandTests`), prints aggregate totals
  (`Total Tests:`, `Passed:`, `Failed:`), and writes a results file if `context.ResultsFile` is set. Calls
  `context.WriteError` for each failed test and for unsupported results file extensions,
  causing `context.ExitCode` to return 1.
- *Constraints*: Throws `ArgumentNullException` if `context` is null. Each test runner wraps
  its execution in a broad `catch (Exception)` handler so that one test failure does not prevent
  remaining tests from running.

### Design

The `SelfTest` subsystem contains only the `Validation` unit. When `Program.Run` detects the
`--validate` flag, it calls `Validation.Run(context)`. The flow within `Validation.Run` is:

1. `PrintValidationHeader` writes a Markdown heading and a table containing tool version,
   machine name, OS description, .NET runtime description, and timestamp.
2. A `DemaConsulting.TestResults.TestResults` object is constructed to accumulate results.
3. Each test runner (`RunVersionTest`, `RunHelpTest`) creates a `ScratchDirectory`, builds
   a log file path with `ScratchDirectory.PathOf`, invokes `Program.Run` with controlled
   arguments (capturing output to the log file via `--log`), reads the log, and asserts the
   expected content is present. Pass or fail is recorded; any exception is caught and recorded
   via `HandleTestException` so execution continues with the next test.
4. Totals are printed; `WriteError` is used for the failed count if any tests failed.
5. If `context.ResultsFile` is set, `WriteResultsFile` serializes the results. An unsupported
   file extension causes `WriteError` to be called and no file is written.

Besides the version and help tests, `RunCommandTests` runs one self-test for each PDF command (`PdfKitTool_InfoCommand`,
`_TextCommand`, `_StructureCommand`, `_MergeCommand`, `_PagesCommand`, `_MetadataCommand`, `_DecryptCommand`,
`_VerifyCommand`, `_CheckUaCommand`, and `_CheckPdfACommand`), so `--validate` proves every command in the deployment
environment, and one self-test of the protection of an input, `PdfKitTool_OutputIsInputRefusal` (thirteen self-tests in
all). The tests need no fixture files, network, or installed certificates: each generates small documents in memory with
PdfKit (`PdfKitCore`) and writes them into its own `ScratchDirectory` through the file scope of that directory
(FileScope); the `verify` test signs a document with a self-signed certificate that it creates, using
`PdfDocumentSigner` and `PdfCertificateSigner` of `PdfKitSigning`. Each test runs its command through `Program.Run` with
`--silent` and `--log`, reads the log, and checks the exit code and a fragment of the report.

`PdfKitTool_OutputIsInputRefusal` shows that the protection of an input holds on the installed machine: it writes a
document, creates a hard link to it in the scratch folder with `ScratchDirectory.TryCreateLink` (FileScope feature
FS-FEAT-031; a hard link needs no privilege), runs `decrypt` with the hard link as the output, and expects exit code 1,
the message `is the input file`, and an unchanged input. A machine whose file system cannot create a hard link cannot
run the test, so it is the one self-test that can be skipped: it is reported as a `- ... - Skipped: {reason}` line
with the outcome `Inconclusive`, counted in `Total Tests:` and neither in `Passed:` nor in
`Failed:`, so a skipped test never fails the validation and is never claimed as passed.

Each self-test creates a `ScratchDirectory`, the scratch workspace of FileScope: a uniquely named folder with a
trusted scope over it, deleted with everything in it (never entering a link) when the test ends. The self-tests need no
suppression of the banned-API rule (see *PdfKitTool*, Design Constraints). A failure
to create the folder is recorded as a test failure by the broad `catch (Exception)` of the test runner.
