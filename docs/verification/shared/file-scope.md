## FileScope Verification

This document provides the verification evidence for the FileScope Shared Package. Requirements for this Shared Package
are defined in the FileScope Shared Package Requirements document (`docs/reqstream/shared/file-scope.yaml`).

### Verification Approach

FileScope is verified by its own repository. Here, each advertised feature that the `pdfkit` tool relies on is proven
through tests of PdfKitTool that use the real package, never a mock or test double: unit tests of `PdfFile`, `Context`,
`Validation`, and `Program` (`PdfFileTests.cs`, `ContextTests.cs`, `ValidationTests.cs`, and `ProgramTests.cs`), and
system tests that run the built tool as a process (`PdfKitToolTests.cs` and `PdfKitToolTests.Commands.cs`). The tests
create their temporary folders with `ScratchDirectory.Create("pdfkit_test_")` of FileScope (a uniquely named folder per
test with a trusted scope over it). The fixtures are written with its `Write`, `WriteText`, and `CreateFolder` helpers,
and
links are created through FileScope as well: the tool tests have one small helper, `LinkGate`
(`test/DemaConsulting.PdfKit.Tool.Tests/LinkGate.cs`), which creates a hard link, junction, or symbolic link with
`ScratchDirectory.TryCreateLink`. It first calls `ScratchDirectory.RequireLink`: when the machine cannot create the
kind, the test is skipped with the reason of FileScope (the helper maps `LinkUnavailableException` to a skip), unless
the run requires the kind (the environment variable `FILESCOPE_REQUIRE_LINKS=1`, which the CI test step sets on every
operating system), in which case `RequireLink` throws `InvalidOperationException` and the test fails. The tests of the
Core library that need temporary files use `ScratchDirectory` in the same way. A hard link needs no privilege, so the
tests that back a requirement through a hard link always run; the symbolic link and junction tests are additional
evidence, and every requirement has tests that run everywhere.

The tests prove that the tool gets what it needs from the package; they do not re-verify the internals of the package
(race safety, link policies, glob matching, and the other features that the tool does not use). The banned-API list
(FS-FEAT-023) has no test: the build fails with RS0030 when the tool uses a banned API, so it is verified by every build
of the tool.

### Test Scenarios

**Trusted Scope** (`PdfKit-Shared-FileScope-TrustedScope`): The scope of the run is `Scope.Trusted()`: a log in a
folder that does not exist yet is created through it, an output that is the input is refused and a junction to the
folder of the input is followed (so a link cannot hide an input), and the output folders of a system run are created.
Tested by `Context_Create_LogFlag_MissingFolder_CreatesLogFile`,
`PdfKitTool_DecryptCommand_OutputThroughJunctionToInputFolder_RefusesAndKeepsInput`,
`PdfKitTool_ModifyCommands_OutputIsInput_RefusesAndKeepsInput`, and
`PdfKitTool_OutputFiles_MissingFolder_CreatesFolders`.

**Base Folder** (`PdfKit-Shared-FileScope-BaseFolder`): Relative paths are resolved against the base folder of the
scope. A relative output `./sub/../a.pdf` is compared with the relative input `a.pdf` through a scope whose base folder
is a scratch folder, which is not the working directory of the test process; a file opens from the folder, and the
system test runs `merge` and `pages` in a folder with relative names. Tested by
`PdfFile_RequireOutput_RelativeDotSegmentSpelling_ThrowsArgumentException`,
`PdfFile_RequireOutput_MissingOrDifferent_RefusesOrReturns`, `PdfFile_Open_ValidFile_ReturnsDocument`, and
`PdfKitTool_ModifyCommands_Success_LeaveNoTemporaryFiles`.

**Read File** (`PdfKit-Shared-FileScope-ReadFile`): A file is read whole, as bytes (PDF files and certificates) or as
text; a missing file raises `FileNotFoundException` with the path, and a command that names a missing file reports an
`Error:` line with exit code 1. Tested by `PdfFile_Open_ValidFile_ReturnsDocument`,
`PdfFile_Open_MissingFile_ThrowsFileNotFoundException`,
`PdfFile_ReadAllBytes_MissingFile_ThrowsFileNotFoundExceptionWithPath`,
`VerifyCommand_Run_TrustRootIsSigner_ReportsTrusted`, and
`PdfKitTool_CommandErrors_MissingFileBadRangeUnknownCommand_ReportErrorWithExitCodeOne`.

**Atomic Write** (`PdfKit-Shared-FileScope-AtomicWrite`): A saved PDF file is streamed through the streaming write: it
is saved into a folder that does not exist yet and replaces an existing file, a saved output that is a hard link to
another file is replaced and the other file keeps its content, a save into a folder that is a file throws and keeps the
file, and a successful `merge` and `pages` run leaves no temporary file. Text is written as UTF-8 without a byte order
mark into a folder that does not exist yet; a text output that is an existing folder makes the write throw and leaves
the folder unchanged and no temporary file; the results file of the self-validation is written into a missing folder,
and a results folder that is a file is reported as an error. Tested by
`PdfFile_Save_MissingFolderAndExistingFile_CreatesFolderAndReplacesFile`,
`PdfFile_Save_ExistingOutput_ReplacesAtomicallyAndLeavesNoTemporaryFile`,
`PdfFile_Save_OutputIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile`,
`PdfFile_Save_FolderOfOutputIsFile_ThrowsAndKeepsFile`,
`PdfFile_WriteText_MissingFolder_WritesUtf8WithoutPreamble`,
`PdfFile_WriteText_OutputIsFolder_ThrowsAndLeavesNoTemporaryFile`,
`Validation_Run_WithResultsFileInMissingFolder_WritesFile`,
`Validation_Run_WithResultsFolderBlockedByFile_ReportsError`, `PdfKitTool_OutputFiles_MissingFolder_CreatesFolders`, and
`PdfKitTool_ModifyCommands_Success_LeaveNoTemporaryFiles`.

**Existence Check** (`PdfKit-Shared-FileScope-ExistenceCheck`): `PdfFile.IsFile` uses the non-throwing
`Scope.TryFileExists` (FS-FEAT-028) and is true for a file only, and false for a folder, a missing path, and a path that
the scope refuses (a NUL character), without an exception; `MergeCommand.SplitRanges` does not split the name of an
existing file. Tested by `PdfFile_IsFile_FileFolderMissingAndInvalid_OnlyFileIsTrue` and
`MergeCommand_SplitRanges_ExistingFile_IsNotSplit`.

**Crash-Safe Log** (`PdfKit-Shared-FileScope-CrashSafeLog`): The log of the run is opened with `Scope.CreateOrReplace`
(FS-FEAT-027). A log in a folder that does not exist yet is created with its folder; an existing log is replaced by the
new one (the old content is not appended to); a log path that is a hard link to another file is replaced as a name and
the other file keeps its content (a hard link needs no privilege, so the scenario always runs); a log that cannot be
opened keeps the previous content; and a folder that is a file is reported as `Failed to open log file`. Platform note:
on Windows an open log cannot be read by another process that does not share delete access, so the tests read the log
after the context was disposed. Tested by `Context_Create_LogFlag_MissingFolder_CreatesLogFile`,
`Context_Create_LogFlag_ExistingLogFile_ReplacesOldContent`,
`Context_Create_LogFlag_LogIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile`,
`Context_Create_LogFlag_OpenFails_KeepsPreviousLog`, and
`Context_Create_LogFlag_FolderCannotBeCreated_ThrowsInvalidOperationException`.

**Real Path** (`PdfKit-Shared-FileScope-RealPath`): An output that is the input through a parent-segment spelling, a
relative dot-segment spelling, a letter-case variant (Windows and macOS), a symbolic link to the input, a link to the
folder of the input, or a junction to it is refused, and the input stays unchanged; a different output is accepted.
Tested by `PdfFile_RequireOutput_SameAsInput_ThrowsArgumentException`,
`PdfFile_RequireOutput_RelativeDotSegmentSpelling_ThrowsArgumentException`,
`PdfFile_RequireOutput_CaseVariantOfInput_ThrowsArgumentExceptionOnCaseInsensitivePlatforms`,
`PdfFile_OutputIsSymbolicLinkToInput_RefusedAndSaveKeepsTarget`,
`PdfFile_RequireOutput_FolderIsSymbolicLinkToInputFolder_ThrowsArgumentException`,
`PdfKitTool_DecryptCommand_OutputThroughJunctionToInputFolder_RefusesAndKeepsInput`, and
`PdfKitTool_ModifyCommands_OutputIsInput_RefusesAndKeepsInput`.

**File Identity** (`PdfKit-Shared-FileScope-FileIdentity`): An output that is a hard link to the input has a real path
of its own, so it is refused by the file identity comparison, on every platform, and a save that ignores the refusal
still replaces the link and leaves the input unchanged. Tested by
`PdfFile_RequireOutput_OutputIsHardLinkToInput_ThrowsArgumentException` and
`PdfFile_Save_OutputIsHardLinkToInput_KeepsInputUnchanged`.

**Scratch Workspace** (`PdfKit-Shared-FileScope-ScratchWorkspace`): Every command self-test and the version and help
self-tests run in a `ScratchDirectory` that holds their documents and logs, and every test of the tool and of the Core
library keeps its fixtures in one; a successful `merge` and `pages` run leaves no file behind next to its output. The
link-safe tree deletion (never entering a link or touching its target) is a behavior of the package itself, which its
own repository verifies. Tested by `Validation_Run_PdfCommands_EveryCommandHasPassingSelfTest`,
`Validation_Run_WithSilentContext_ExitCodeIsZero`, and `PdfKitTool_ModifyCommands_Success_LeaveNoTemporaryFiles`.

**Scratch Fixtures** (`PdfKit-Shared-FileScope-ScratchFixtures`): The tests write their fixtures (bytes, text, and
folders, below a missing folder when needed) with `ScratchDirectory.Write`, `WriteText`, and `CreateFolder`
(FS-FEAT-029)
and hand the returned full path to the code under test; the scenarios that rely on them are those below, which would
fail if the fixture were not where the path says. Tested by
`PdfFile_Save_MissingFolderAndExistingFile_CreatesFolderAndReplacesFile`,
`Context_Create_LogFlag_ExistingLogFile_ReplacesOldContent`,
`Program_Main_WithBlockedLogFolder_ReportsErrorAndReturnsOne`, and `MergeCommand_SplitRanges_ExistingFile_IsNotSplit`.

**Native Path** (`PdfKit-Shared-FileScope-NativePath`): Two merge tests create a file or folder whose name has a colon
(`a.pdf:2`, `folder:1`), which Linux and macOS allow and the portable rules of `PathOf` refuse, through `Write` and
`CreateFolder`, which follow the naming rules of the platform (FS-FEAT-030; `NativePathOf`); the existing file is not
split and the existing folder is. On Windows the file has a plain name, and the folder scenario runs on Linux and macOS
only. Tested by `MergeCommand_SplitRanges_ExistingFile_IsNotSplit` and
`MergeCommand_SplitRanges_ExistingFolder_IsSplit`.

**Link Creation** (`PdfKit-Shared-FileScope-LinkCreation`): Links are created through FileScope (FS-FEAT-031). The
scenarios that need no privilege always run: an output that is a hard link to the input is refused and the input stays
unchanged, a save over a hard link to another file replaces the link and keeps the other file, a log that is a hard link
is replaced as a name, and the self-validation test `PdfKitTool_OutputIsInputRefusal` creates a hard link with
`TryCreateLink` and expects the refusal (it is reported as skipped with the reason where the machine cannot create the
link). The symbolic link and junction scenarios are additional evidence. Tested by
`PdfFile_RequireOutput_OutputIsHardLinkToInput_ThrowsArgumentException`,
`PdfFile_Save_OutputIsHardLinkToInput_KeepsInputUnchanged`,
`PdfFile_Save_OutputIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile`,
`Context_Create_LogFlag_LogIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile`,
`Validation_Run_PdfCommands_EveryCommandHasPassingSelfTest`,
`PdfFile_OutputIsSymbolicLinkToInput_RefusedAndSaveKeepsTarget`,
`PdfFile_RequireOutput_FolderIsSymbolicLinkToInputFolder_ThrowsArgumentException`, and
`PdfKitTool_DecryptCommand_OutputThroughJunctionToInputFolder_RefusesAndKeepsInput`.

**Required Links** (`PdfKit-Shared-FileScope-RequiredLinks`): The CI test step sets `FILESCOPE_REQUIRE_LINKS=1` on every
operating system (FS-FEAT-032), so `LinkGate` fails, instead of skipping, a test whose link kind the runner can create
but did not; on a developer machine without the privilege the same test is skipped with the reason. The symbolic link
and junction scenarios therefore cannot disappear silently from a pipeline run, and the hard link scenarios, which
always run, back the requirements. This evidence exists only in a run with the variable set. Tested by
`PdfFile_OutputIsSymbolicLinkToInput_RefusedAndSaveKeepsTarget`,
`PdfFile_RequireOutput_FolderIsSymbolicLinkToInputFolder_ThrowsArgumentException`,
`PdfKitTool_DecryptCommand_OutputThroughJunctionToInputFolder_RefusesAndKeepsInput`, and
`PdfFile_RequireOutput_OutputIsHardLinkToInput_ThrowsArgumentException`.

**Join Paths** (`PdfKit-Shared-FileScope-JoinPaths`): The paths of the scratch folder of the self-test and of the test
workspace are built with `FsPath.Join`, and every command self-test and save into a nested folder works on them. The
refusal of a rooted later segment is a behavior of the package itself, which its own repository verifies. Tested by
`Validation_Run_PdfCommands_EveryCommandHasPassingSelfTest` and
`PdfFile_Save_MissingFolderAndExistingFile_CreatesFolderAndReplacesFile`.

**Error Contract** (`PdfKit-Shared-FileScope-ErrorContract`): A malformed (NUL character) log or results path, a log
folder that is a file, a results folder that is a file, and a missing input are each reported as one `Error:` line with
exit code 1, with no `Unexpected error`. Tested by `Program_Main_LogPathWithNulCharacter_ReportsErrorAndReturnsOne`,
`Program_Main_ResultsPathWithNulCharacter_ReportsErrorAndReturnsOne`,
`Program_Main_WithBlockedLogFolder_ReportsErrorAndReturnsOne`,
`Program_Main_CommandFails_ReturnsOneAndWritesError`, and
`Validation_Run_WithResultsFolderBlockedByFile_ReportsError`.

### Requirements Coverage

- **`PdfKit-Shared-FileScope-TrustedScope`**: Trusted Scope scenario
- **`PdfKit-Shared-FileScope-BaseFolder`**: Base Folder scenario
- **`PdfKit-Shared-FileScope-ReadFile`**: Read File scenario
- **`PdfKit-Shared-FileScope-AtomicWrite`**: Atomic Write scenario
- **`PdfKit-Shared-FileScope-ExistenceCheck`**: Existence Check scenario
- **`PdfKit-Shared-FileScope-CrashSafeLog`**: Crash-Safe Log scenario
- **`PdfKit-Shared-FileScope-RealPath`**: Real Path scenario
- **`PdfKit-Shared-FileScope-FileIdentity`**: File Identity scenario
- **`PdfKit-Shared-FileScope-ScratchWorkspace`**: Scratch Workspace scenario
- **`PdfKit-Shared-FileScope-ScratchFixtures`**: Scratch Fixtures scenario
- **`PdfKit-Shared-FileScope-NativePath`**: Native Path scenario
- **`PdfKit-Shared-FileScope-LinkCreation`**: Link Creation scenario
- **`PdfKit-Shared-FileScope-RequiredLinks`**: Required Links scenario
- **`PdfKit-Shared-FileScope-JoinPaths`**: Join Paths scenario
- **`PdfKit-Shared-FileScope-ErrorContract`**: Error Contract scenario
