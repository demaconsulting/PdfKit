### PdfFile

#### Verification Approach

`PdfFile` is verified with unit tests defined in `PdfFileTests.cs`. The tests use real files in a
scratch folder that each test creates with a unique name and deletes afterward (FileScope's `ScratchDirectory`, which
owns a trusted FileScope scope over the folder and writes the fixtures with `Write` and `WriteText`; the test helper
`LinkGate` in `test/DemaConsulting.PdfKit.Tool.Tests/` creates the hard links, symbolic links, and junctions through
FileScope), and documents that the
tests generate with the PdfKit library, so no mocking or test doubles are required. FileScope is used as it is. Tests
call the methods directly with the scope of the workspace and assert on the returned values, the files written, or the
thrown exception type and message. A link scenario is skipped, with the reason of FileScope, on a machine that cannot
create the kind of link, and fails instead when the run requires it (`FILESCOPE_REQUIRE_LINKS=1`, set in CI). The
refusal of an output that is a hard link to an input, and the replacement of a hard link, need no privilege and are
the evidence that always runs.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A valid file opens; a missing file causes `FileNotFoundException` and a file that is not a PDF causes
  `InvalidDataException`, with messages that name the file.
- A library password failure is translated into a message that points to `--password`; other library
  failures keep the library message and name the file.
- An output that is missing, or that names an input in any spelling (including a hard link to it), is refused; a
  different output is returned.
- `Save` creates a missing output folder and replaces an existing file in one step through the streaming atomic write
  of FileScope, leaves no temporary file, and replaces a link at the output instead of writing through it.
- `IsFile` is true only for an existing regular file; a folder, a missing path, and a refused path are false, without
  an exception.
- `DescribeInfo` lists the standard entries in a fixed order with ISO 8601 dates, then the custom text
  entries, or a single line when there are none.
- `ImportFlags` holds the three feature flags, and `ReadImportOptions` imports every feature unless its flag is given
  and passes the document-information choice of the command through.

#### Test Scenarios

**PdfFile_IsFile_FileFolderMissingAndInvalid_OnlyFileIsTrue**: A file, a folder, a missing path, and a path with a NUL
character are checked through the scope; only the file is reported as a file and none of them throws. This scenario is
tested by `PdfFile_IsFile_FileFolderMissingAndInvalid_OnlyFileIsTrue`.

**PdfFile_Open_MissingFile_ThrowsFileNotFoundException**: A path that does not exist is opened; a
`FileNotFoundException` is thrown whose message contains "File not found" and the file name. This
scenario is tested by `PdfFile_Open_MissingFile_ThrowsFileNotFoundException`.

**PdfFile_Open_NotAPdf_ThrowsInvalidDataException**: A text file is opened; an `InvalidDataException`
is thrown whose message starts with `Cannot read '{path}':`. This scenario is tested by
`PdfFile_Open_NotAPdf_ThrowsInvalidDataException`.

**PdfFile_Open_ValidFile_ReturnsDocument**: A two-page file is opened; the document has two pages. This
scenario is tested by `PdfFile_Open_ValidFile_ReturnsDocument`.

**PdfFile_ReadFailure_PasswordException_PointsToPasswordOption**: A password failure and a format
failure of the library are translated; the first message contains `--password` and the second is
`Cannot read 'b.pdf': bad xref`. This scenario is tested by
`PdfFile_ReadFailure_PasswordException_PointsToPasswordOption`.

**PdfFile_RequireOutput_SameAsInput_ThrowsArgumentException**: An output that names the input through
a parent segment (`sub/../a.pdf`) is required; an `ArgumentException` whose message contains "is the
input file" is thrown. This scenario is tested by
`PdfFile_RequireOutput_SameAsInput_ThrowsArgumentException`.

**PdfFile_ReadAllBytes_MissingFile_ThrowsFileNotFoundExceptionWithPath**: A missing file is read through the scope; a
`FileNotFoundException` is thrown whose message names the path. This scenario is tested by
`PdfFile_ReadAllBytes_MissingFile_ThrowsFileNotFoundExceptionWithPath`.

**PdfFile_RequireOutput_RelativeDotSegmentSpelling_ThrowsArgumentException**: A relative output `./sub/../a.pdf` and the
relative input `a.pdf` are required against a scope whose base folder holds the input, so the paths are resolved against
the base folder and not the working directory; the output is refused as the input file. This scenario is tested by
`PdfFile_RequireOutput_RelativeDotSegmentSpelling_ThrowsArgumentException`.

**PdfFile_RequireOutput_CaseVariantOfInput_ThrowsArgumentExceptionOnCaseInsensitivePlatforms**: An output that differs
from the input only in letter case is refused on Windows and macOS, whose file systems ignore case; the scenario is
skipped elsewhere. This scenario is tested by
`PdfFile_RequireOutput_CaseVariantOfInput_ThrowsArgumentExceptionOnCaseInsensitivePlatforms`.

**PdfFile_RequireOutput_MissingOrDifferent_RefusesOrReturns**: A `null` output is required; an
`ArgumentException` whose message contains "output file is required" is thrown. A different output is
required; it is returned. This scenario is tested by
`PdfFile_RequireOutput_MissingOrDifferent_RefusesOrReturns`.

**PdfFile_OutputIsSymbolicLinkToInput_RefusedAndSaveKeepsTarget**: An output that is a symbolic link to an input is
refused with the "is the input file" message, and saving a document over the link replaces the link with a regular file
and leaves the input byte-for-byte unchanged. The scenario is skipped with the reason where symbolic links cannot be
created (for example Windows without the privilege), and fails when CI requires them. This scenario is tested by
`PdfFile_OutputIsSymbolicLinkToInput_RefusedAndSaveKeepsTarget`.

**PdfFile_RequireOutput_FolderIsSymbolicLinkToInputFolder_ThrowsArgumentException**: An output reached through a
directory link (a junction on Windows) to the folder of the input is refused. The scenario is skipped with the reason
where directory links cannot be created, and fails when CI requires them. This scenario is tested by
`PdfFile_RequireOutput_FolderIsSymbolicLinkToInputFolder_ThrowsArgumentException`.

**PdfFile_Save_ExistingOutput_ReplacesAtomicallyAndLeavesNoTemporaryFile**: A document is saved over an existing output;
the folder then holds only the output, which is the new document. This scenario is tested by
`PdfFile_Save_ExistingOutput_ReplacesAtomicallyAndLeavesNoTemporaryFile`.

**PdfFile_Save_OutputIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile**: A document is saved over a hard link to
another file that is not an input; the other file keeps its data and the link name holds the new document. The scenario
is skipped with the reason where hard links cannot be created (it fails when CI requires them). This scenario is tested
by `PdfFile_Save_OutputIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile`.

**PdfFile_Save_OutputIsHardLinkToInput_KeepsInputUnchanged**: A document is saved over a hard link to the input; the
input keeps its data and the link name holds the new document, because the destination is replaced by a move and never
written through. The scenario is skipped with the reason where hard links cannot be created (it fails when CI requires
them). This scenario is tested by `PdfFile_Save_OutputIsHardLinkToInput_KeepsInputUnchanged`.

**PdfFile_RequireOutput_OutputIsHardLinkToInput_ThrowsArgumentException**: A hard link to the input is created (no
privilege is needed, so the scenario always runs) and required as the output; its real path differs from the input,
but the file identity is the same, so an `ArgumentException` whose message contains "is the input file" is thrown. This
scenario is tested by `PdfFile_RequireOutput_OutputIsHardLinkToInput_ThrowsArgumentException`.

**PdfFile_Save_FolderOfOutputIsFile_ThrowsAndKeepsFile**: The folder of the output is an existing file; the save throws
and the file is unchanged. This scenario is tested by `PdfFile_Save_FolderOfOutputIsFile_ThrowsAndKeepsFile`.

**PdfFile_WriteText_OutputIsFolder_ThrowsAndLeavesNoTemporaryFile**: Text is written to a path that is an existing
folder; the write throws, the folder is unchanged, and no temporary file remains. This scenario is tested by
`PdfFile_WriteText_OutputIsFolder_ThrowsAndLeavesNoTemporaryFile`.

**PdfFile_WriteText_MissingFolder_WritesUtf8WithoutPreamble**: Text with a non-ASCII character is written into a folder
that does not exist; the file holds UTF-8 bytes without a byte order mark. This scenario is tested by
`PdfFile_WriteText_MissingFolder_WritesUtf8WithoutPreamble`.

**PdfFile_Save_MissingFolderAndExistingFile_CreatesFolderAndReplacesFile**: A document is saved to a
file in a folder that does not exist, the file is overwritten with text, and the document is saved
again; the file opens as a one-page PDF. This scenario is tested by
`PdfFile_Save_MissingFolderAndExistingFile_CreatesFolderAndReplacesFile`.

**PdfFile_DescribeInfo_StandardAndCustomEntries_ListsThemInOrder**: A document with a title, an author,
a creation date, a trapping state, and a custom entry is described; the lines are `Title: Report`, `Author: Ada`,
`CreationDate: 2026-12-10T10:46:49+00:00`, `Trapped: False`, and `Project: Apollo`. This scenario is tested by
`PdfFile_DescribeInfo_StandardAndCustomEntries_ListsThemInOrder`.

**PdfFile_DescribeInfo_NoEntries_ReportsNone**: A new document is described; the only line is
`(no document information)`. This scenario is tested by `PdfFile_DescribeInfo_NoEntries_ReportsNone`.

**PdfFile_ImportFlags_Names_AreTheThreeFeatureSwitches**: The flag list is read; it is `--no-outlines`, `--no-forms`,
`--no-structure`. This scenario is tested by `PdfFile_ImportFlags_Names_AreTheThreeFeatureSwitches`.

**PdfFile_ReadImportOptions_NoFlags_ImportsEveryFeature**: Arguments without a feature flag are read with the
document-information choice off and on. Outlines, form fields, and structure are imported, and `CopyDocumentInfo`
equals the choice. This scenario is tested by `PdfFile_ReadImportOptions_NoFlags_ImportsEveryFeature`.

**PdfFile_ReadImportOptions_Flag_LeavesOutOnlyThatFeature**: Each of the three flags is read alone. Only the feature of
that flag is switched off. This scenario is tested by `PdfFile_ReadImportOptions_Flag_LeavesOutOnlyThatFeature`.
