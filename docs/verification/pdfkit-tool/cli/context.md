### Context

#### Verification Approach

`Context` is verified with unit tests defined in `ContextTests.cs`. `Context` depends on .NET
BCL types (`Console`, `StreamWriter`) and on the Shared Package FileScope for the file scope and the log file
(`PdfKitTool-Context-Files` and `PdfKitTool-Context-LogFolder`); these
are used as they are, so no mocking or test doubles are required. The tests that need files use FileScope's
`ScratchDirectory` (`ScratchDirectory.Create("pdfkit_test_")`, a uniquely named folder per test with a trusted FileScope
scope over it) with its `Write`, `WriteText`, and `CreateFolder` helpers (fixtures) and the test helper `LinkGate`
(creates links through FileScope; skips with the reason of FileScope when the machine cannot create the kind, and fails
when CI requires it) in `test/DemaConsulting.PdfKit.Tool.Tests/`, so tests run in parallel and never change the working
directory.
Tests call `Context.Create` with controlled argument arrays, inspect the resulting properties
and exit codes, and verify output written to captured streams.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- All flag properties are correctly set for each recognized argument.
- `Command` and `CommandArguments` hold the command and its arguments, without the global
  options, wherever those stand; both are empty when no command is given.
- `ArgumentException` is thrown for all unknown options before the command and malformed
  arguments, including an option of
  the tool given in place of a required value, and its message has no parameter-name suffix.
- `ExitCode` is 1 after `WriteError` is called and 0 otherwise; `WriteWarning` does not change it and writes to standard
  error (never standard output) and the log file.
- Silent mode suppresses console output but does not affect the log file.
- An existing log file is replaced (never appended to) only once the new log is open, so it is kept when the new log
  cannot be opened; a link or hard link at the log path is replaced as a name and the file it points to is not changed.

#### Test Scenarios

**Context_Create_NoArguments_ReturnsDefaultContext**: `Context.Create` is called with an empty
argument array; all boolean flags are false, `ResultsFile` is null, `HeadingDepth` is 1, and
exit code is 0. This scenario is tested by `Context_Create_NoArguments_ReturnsDefaultContext`.

**Context_Create_VersionFlag_SetsVersionTrue**: `Context.Create` is called with `["--version"]`;
the `Version` property is true. This scenario is tested by
`Context_Create_VersionFlag_SetsVersionTrue`.

**Context_Create_ShortVersionFlag_SetsVersionTrue**: `Context.Create` is called with `["-v"]`;
the `Version` property is true. This scenario is tested by
`Context_Create_ShortVersionFlag_SetsVersionTrue`.

**Context_Create_HelpFlag_SetsHelpTrue**: `Context.Create` is called with `["--help"]`; the
`Help` property is true. This scenario is tested by `Context_Create_HelpFlag_SetsHelpTrue`.

**Context_Create_ShortHelpFlag_H_SetsHelpTrue**: `Context.Create` is called with `["-h"]`; the
`Help` property is true. This scenario is tested by
`Context_Create_ShortHelpFlag_H_SetsHelpTrue`.

**Context_Create_ShortHelpFlag_Question_SetsHelpTrue**: `Context.Create` is called with `["-?"]`;
the `Help` property is true. This scenario is tested by
`Context_Create_ShortHelpFlag_Question_SetsHelpTrue`.

**Context_Create_SilentFlag_SetsSilentTrue**: `Context.Create` is called with `["--silent"]`;
the `Silent` property is true. This scenario is tested by
`Context_Create_SilentFlag_SetsSilentTrue`.

**Context_Create_ValidateFlag_SetsValidateTrue**: `Context.Create` is called with
`["--validate"]`; the `Validate` property is true. This scenario is tested by
`Context_Create_ValidateFlag_SetsValidateTrue`.

**Context_Create_ResultsFlag_SetsResultsFile**: `Context.Create` is called with
`["--results", "output.trx"]`; `ResultsFile` equals `"output.trx"`. This scenario is tested by
`Context_Create_ResultsFlag_SetsResultsFile`.

**Context_Create_LogFlag_OpensLogFile**: `Context.Create` is called with
`["--log", "<tmp>.log"]` and then `WriteLine` is called with a test message; the log file is
created and contains the test message. This scenario is tested by
`Context_Create_LogFlag_OpensLogFile`.

**Context_Create_UnknownArgument_ThrowsArgumentException**: `Context.Create` is called with
`["--unknown"]`; an `ArgumentException` containing "Unsupported argument" is thrown. This
scenario is tested by `Context_Create_UnknownArgument_ThrowsArgumentException`.

**Context_Create_UnknownArgument_MessageHasNoParameterName**: `Context.Create` is called with
`["--unknown"]`; the `ArgumentException` message is exactly `Unsupported argument '--unknown'`,
with no `(Parameter 'args')` suffix. This scenario is tested by
`Context_Create_UnknownArgument_MessageHasNoParameterName`.

**Context_Create_LogFlag_FollowedByOption_ThrowsArgumentException**: `Context.Create` is called
with `["--log", "--silent"]`; the option `--silent` is not taken as the file name, and an
`ArgumentException` with the message `--log requires a filename argument` is thrown. This
scenario is tested by `Context_Create_LogFlag_FollowedByOption_ThrowsArgumentException`.

**Context_Create_ResultsFlag_FollowedByOption_ThrowsArgumentException**: `Context.Create` is
called with `["--results", "--validate"]`; an `ArgumentException` with the message
`--results requires a results filename argument` is thrown. This scenario is tested by
`Context_Create_ResultsFlag_FollowedByOption_ThrowsArgumentException`.

**Context_Create_ResultsFlag_DashPrefixedValue_SetsResultsFile**: `Context.Create` is called
with `["--results", "-results.trx"]`; a value that starts with `-` but is not an option of the
tool is accepted, and `ResultsFile` equals `"-results.trx"`. This scenario is tested by
`Context_Create_ResultsFlag_DashPrefixedValue_SetsResultsFile`.

**Context_Create_LogFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is called
with `["--log"]` (value missing); an `ArgumentException` is thrown. This scenario is tested by
`Context_Create_LogFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_ResultsFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is called
with `["--results"]` (value missing); an `ArgumentException` is thrown. This scenario is tested
by `Context_Create_ResultsFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_ResultAliasFlag_SetsResultsFile**: `Context.Create` is called with
`["--result", "output.trx"]` (legacy alias); `ResultsFile` equals `"output.trx"`, identical to
the `--results` flag behavior. This scenario is tested by
`Context_Create_ResultAliasFlag_SetsResultsFile`.

**Context_Create_ResultAliasFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is
called with `["--result"]` (value missing); an `ArgumentException` is thrown. This scenario is
tested by `Context_Create_ResultAliasFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_SetsHeadingDepth**: `Context.Create` is called with
`["--depth", "3"]`; `HeadingDepth` equals 3. This scenario is tested by
`Context_Create_DepthFlag_SetsHeadingDepth`.

**Context_Create_NoDepthFlag_ReturnsDefaultHeadingDepth**: `Context.Create` is called with an
empty argument array; `HeadingDepth` equals 1 (the default; valid range is 1–6). This scenario
is tested by `Context_Create_NoDepthFlag_ReturnsDefaultHeadingDepth`.

**Context_Create_DepthFlag_WithoutValue_ThrowsArgumentException**: `Context.Create` is called
with `["--depth"]` (value missing); an `ArgumentException` is thrown. This scenario is tested
by `Context_Create_DepthFlag_WithoutValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_NonIntegerValue_ThrowsArgumentException**: `Context.Create` is
called with `["--depth", "abc"]`; an `ArgumentException` is thrown. This scenario is tested by
`Context_Create_DepthFlag_NonIntegerValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_ZeroValue_ThrowsArgumentException**: `Context.Create` is called with
`["--depth", "0"]` (below the minimum of 1); an `ArgumentException` is thrown. This scenario
is tested by `Context_Create_DepthFlag_ZeroValue_ThrowsArgumentException`.

**Context_Create_DepthFlag_ExceedsMaxValue_ThrowsArgumentException**: `Context.Create` is
called with `["--depth", "7"]` (above the maximum of 6); an `ArgumentException` is thrown.
This scenario is tested by `Context_Create_DepthFlag_ExceedsMaxValue_ThrowsArgumentException`.

**Context_Create_Command_ParsesCommandAndArguments**: `Context.Create` is called with
`["merge", "-o", "out.pdf", "a.pdf:1-2", "--password", "p"]`; `Command` equals `"merge"` and
`CommandArguments` holds the five arguments after it, in order. This scenario is tested by
`Context_Create_Command_ParsesCommandAndArguments`.

**Context_Create_GlobalOptionsAroundCommand_AreNotCommandArguments**: `Context.Create` is called
with `["--silent", "info", "a.pdf", "--depth", "2"]`; `Silent` is true, `HeadingDepth` is 2,
`Command` equals `"info"`, and `CommandArguments` holds only `a.pdf`. This scenario is tested by
`Context_Create_GlobalOptionsAroundCommand_AreNotCommandArguments`.

**Context_Create_NoCommand_CommandIsNull**: `Context.Create` is called with `["--validate"]`;
`Command` is null and `CommandArguments` is empty. This scenario is tested by
`Context_Create_NoCommand_CommandIsNull`.

**Context_Create_UnknownOptionBeforeCommand_ThrowsButAfterCommandIsKept**: `Context.Create` is
called with `["--bogus", "info"]`, which throws `ArgumentException`, and with `["info", "--bogus"]`,
which succeeds and keeps `--bogus` as the only command argument. This scenario is tested by
`Context_Create_UnknownOptionBeforeCommand_ThrowsButAfterCommandIsKept`.

**Context_WriteLine_NotSilent_WritesToConsole**: A non-silent `Context` calls `WriteLine` with
a test message; the message appears on standard output. This scenario is tested by
`Context_WriteLine_NotSilent_WritesToConsole`.

**Context_WriteLine_Silent_DoesNotWriteToConsole**: A silent `Context` (created with
`["--silent"]`) calls `WriteLine`; standard output receives nothing, confirming `--silent`
suppresses normal output. This scenario is tested by
`Context_WriteLine_Silent_DoesNotWriteToConsole`.

**Context_WriteError_Silent_DoesNotWriteToConsole**: A silent `Context` calls `WriteError`;
standard error receives nothing, confirming `--silent` also suppresses error output. This
scenario is tested by `Context_WriteError_Silent_DoesNotWriteToConsole`.

**Context_WriteError_SetsErrorExitCode**: A `Context` calls `WriteError`; `ExitCode` is 1
after the call. This scenario is tested by `Context_WriteError_SetsErrorExitCode`.

**Context_WriteError_NotSilent_WritesToConsole**: A non-silent `Context` calls `WriteError`
with a test message; the message appears on standard error. This scenario is tested by
`Context_WriteError_NotSilent_WritesToConsole`.

**Context_WriteWarning_StderrWithoutErrorExitCode**: A `Context` created with `["--log", "<tmp>.log"]` calls
`WriteWarning` with a test message; the message appears on standard error and in the log file and not on standard
output, and `ExitCode` is still 0; a following `WriteError` sets it to 1. This scenario is tested by
`Context_WriteWarning_StderrWithoutErrorExitCode`.

**Context_WriteWarning_Silent_LogOnly**: A silent `Context` with a log file calls `WriteWarning`; standard error
receives nothing, the log file holds the message, and `ExitCode` is 0. This scenario is tested by
`Context_WriteWarning_Silent_LogOnly`.

**Context_WriteError_WritesToLogFile**: A `Context` created with
`["--silent", "--log", "<tmp>.log"]` calls `WriteError` with a test message; the message appears
in the log file, confirming errors are always written to the log regardless of `--silent`. This
scenario is tested by `Context_WriteError_WritesToLogFile`.

**Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException**:
`Context.Create` is called with `["--log", "/invalid/\x00path.log"]`; an
`InvalidOperationException` is thrown because the log file cannot be opened. This
scenario is tested by `Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException`.

**Context_Create_LogFlag_MissingFolder_CreatesLogFile**: `Context.Create` is called with a
`--log` path below a folder that does not exist, and `WriteLine` is called; the folder is
created and the log file contains the message. This scenario is tested by
`Context_Create_LogFlag_MissingFolder_CreatesLogFile`.

**Context_Create_LogFlag_FolderCannotBeCreated_ThrowsInvalidOperationException**:
`Context.Create` is called with a `--log` path whose folder name is taken by an existing file;
an `InvalidOperationException` whose message starts with `Failed to open log file` is thrown.
This scenario is tested by
`Context_Create_LogFlag_FolderCannotBeCreated_ThrowsInvalidOperationException`.

**Context_Create_LogFlag_ExistingLogFile_ReplacesOldContent**: `Context.Create` is called with a `--log` path of an
existing file that holds longer old content, and `WriteLine` is called; the log file holds only the new message and the
folder holds nothing else, because the old content is replaced, never appended to. This scenario is tested by
`Context_Create_LogFlag_ExistingLogFile_ReplacesOldContent`.

**Context_Create_LogFlag_LogIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile**: A file and a hard link to it are
created (a hard link needs no privilege, so the scenario runs on every platform); `Context.Create` is called with
`--log` for the hard link and `WriteLine` is called; the other file keeps its content and the log name holds the new
message, because the link is replaced as a name and never written through. This scenario is tested by
`Context_Create_LogFlag_LogIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile`.

**Context_Create_LogFlag_OpenFails_KeepsPreviousLog**: A log file with old content cannot be replaced: on Windows
another handle holds it exclusively, elsewhere its folder is read-only (the scenario skips when the process ignores
folder permissions, for example as root); `Context.Create` is called with `--log` for it and throws an
`InvalidOperationException` whose message contains `Failed to open log file`, and the previous content is still in the
file, because the log is replaced only when the new one opens. This scenario is tested by
`Context_Create_LogFlag_OpenFails_KeepsPreviousLog`.

**Context_Create_LogFlag_NamesFileOfCommand_ThrowsArgumentExceptionAndKeepsFile**: `Context.Create` is called with a
`--log` path that is an input, an output, an input with a page range, a spelling with a dot segment, a hard link to an
input, or the `--results` file of the command line. Each throws an `ArgumentException` that says the log file is a file
the command uses, the file keeps its content, and no log is created. This scenario is tested by
`Context_Create_LogFlag_NamesFileOfCommand_ThrowsArgumentExceptionAndKeepsFile`.

**Context_Create_LogFlag_DifferentFromFilesOfCommand_OpensLog**: `Context.Create` is called with a command line whose
arguments include text that is not a path (`Title=a:b`) and a log path that differs from every file; the log opens and
holds the message. This scenario is tested by `Context_Create_LogFlag_DifferentFromFilesOfCommand_OpensLog`.

**Crash-safe log** (`PdfKit-Shared-FileScope-CrashSafeLog`, FileScope feature FS-FEAT-027): the log is opened with
`Scope.CreateOrReplace`, which creates the missing folder, replaces the log when it opens, keeps the previous log when
the open fails, never writes through a link, and returns a stream that is flushed after every entry. This requirement is
tested by `Context_Create_LogFlag_MissingFolder_CreatesLogFile`,
`Context_Create_LogFlag_ExistingLogFile_ReplacesOldContent`,
`Context_Create_LogFlag_LogIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile`,
`Context_Create_LogFlag_OpenFails_KeepsPreviousLog`, and
`Context_Create_LogFlag_FolderCannotBeCreated_ThrowsInvalidOperationException`. Platform note: on Windows an open log
cannot be read by another process that does not share delete access (the handle of `CreateOrReplace` holds delete
access), so the tests read the log only after the context was disposed.

**Trusted file scope** (`PdfKitTool-Context-Files`): The scope of the run is a trusted scope over the working
directory: the log folder that
does not exist is created through it (`Context_Create_LogFlag_MissingFolder_CreatesLogFile`), and an output that is the
input, or that is reached through a junction to the folder of the input, is refused through it, so links are followed
and cannot hide an input. This requirement is tested by `Context_Create_LogFlag_MissingFolder_CreatesLogFile`,
`PdfKitTool_ModifyCommands_OutputIsInput_RefusesAndKeepsInput`, and
`PdfKitTool_DecryptCommand_OutputThroughJunctionToInputFolder_RefusesAndKeepsInput`.
