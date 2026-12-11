## FileScope Verification

This document provides the verification evidence for the FileScope Shared Package. Requirements for this Shared Package
are defined in the FileScope Shared Package Requirements document (`docs/reqstream/shared/file-scope.yaml`).

### Verification Approach

FileScope is verified by its own repository. Here, each advertised feature that the `pdfkit` tool relies on is proven
through tests of PdfKitTool that use the real package, never a mock or test double: unit tests of `PdfFile`, `Context`,
`Validation`, and `Program` (`PdfFileTests.cs`, `ContextTests.cs`, `ValidationTests.cs`, and `ProgramTests.cs`), and
system tests that run the built tool as a process (`PdfKitToolTests.cs` and `PdfKitToolTests.Commands.cs`). The tests
use `TempWorkspace` (`test/DemaConsulting.PdfKit.Tool.Tests/TempWorkspace.cs`), which creates a uniquely named temporary
folder per test with a trusted scope over it and creates symbolic links, junctions, and hard links where the platform
allows. Link scenarios skip where the link cannot be created; every requirement also has tests that run everywhere.

The tests prove that the tool gets what it needs from the package; they do not re-verify the internals of the package
(race safety, link policies, glob matching, and the other features that the tool does not use).

### Test Scenarios

**Base Folder** (`PdfKit-Shared-FileScope-BaseFolder`): Relative paths are resolved against the base folder of the
scope. A relative output `./sub/../a.pdf` is compared with the relative input `a.pdf` through a scope whose base folder
is a temporary folder, which is not the working directory of the test process; a file opens from the folder, and the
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

**Atomic Write** (`PdfKit-Shared-FileScope-AtomicWrite`): A save into a missing folder creates the folder and replaces a
stale file; saving over an existing output leaves only the output in the folder; a hard link at the destination is
replaced and the other file keeps its data; a folder of the output that is a file, or an output that is a folder, makes
the write throw and leaves the existing entries unchanged and no temporary file; text is written as UTF-8 without a byte
order mark; a successful `merge` and `pages` run leaves no temporary file; and the missing folders of the log and
results files are created. Tested by `PdfFile_Save_MissingFolderAndExistingFile_CreatesFolderAndReplacesFile`,
`PdfFile_Save_ExistingOutput_ReplacesAtomicallyAndLeavesNoTemporaryFile`,
`PdfFile_Save_OutputIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile`,
`PdfFile_Save_OutputIsHardLinkToInput_KeepsInputUnchanged`, `PdfFile_Save_FolderOfOutputIsFile_ThrowsAndKeepsFile`,
`PdfFile_WriteText_MissingFolder_WritesUtf8WithoutPreamble`,
`PdfFile_WriteText_OutputIsFolder_ThrowsAndLeavesNoTemporaryFile`,
`PdfKitTool_ModifyCommands_Success_LeaveNoTemporaryFiles`, and `PdfKitTool_OutputFiles_MissingFolder_CreatesFolders`.

**Exclusive Create** (`PdfKit-Shared-FileScope-ExclusiveCreate`): The log file is created exclusively after the old one
is deleted, its missing folders are created, and an existing log is replaced, not appended to. Tested by
`Context_Create_LogFlag_OpensLogFile`, `Context_Create_LogFlag_MissingFolder_CreatesLogFile`,
`Context_Create_LogFlag_ExistingLogFile_ReplacesOldContent`, and `PdfKitTool_LogFlag_Provided_WritesOutputToFile`.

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

- **`PdfKit-Shared-FileScope-BaseFolder`**: Base Folder scenario
- **`PdfKit-Shared-FileScope-ReadFile`**: Read File scenario
- **`PdfKit-Shared-FileScope-AtomicWrite`**: Atomic Write scenario
- **`PdfKit-Shared-FileScope-ExclusiveCreate`**: Exclusive Create scenario
- **`PdfKit-Shared-FileScope-RealPath`**: Real Path scenario
- **`PdfKit-Shared-FileScope-JoinPaths`**: Join Paths scenario
- **`PdfKit-Shared-FileScope-ErrorContract`**: Error Contract scenario
