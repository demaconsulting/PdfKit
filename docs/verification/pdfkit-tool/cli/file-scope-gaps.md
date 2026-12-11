### FileScopeGaps

#### Verification Approach

`FileScopeGaps` is verified with unit tests defined in `FileScopeGapsTests.cs`. The tests use real files in a unique
temporary folder (`TempWorkspace`, `test/DemaConsulting.PdfKit.Tool.Tests/TempWorkspace.cs`, a test helper that owns a
trusted FileScope scope over the folder and creates links where the platform allows), so FileScope and the file system
are used as they are and no mocking or test doubles are required. Tests call the methods directly. The streaming
behavior is observed from inside the `write` callback, where the test lists the folder and reads the destination while
the writer is still running. The failure of `OpenLog` to open is verified through `Context.Create`
(`Context_Create_LogFlag_OpenFails_KeepsPreviousLog`, see the Context verification), where an exclusive handle makes the
open fail.

#### Test Environment

N/A - standard test environment. The scratch-folder scenario creates a junction to a folder outside the scratch folder
where the platform allows, and checks the link target either way.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- `WriteAtomic` streams the content through a temporary file next to the destination, which keeps its old content until
  the replace, and leaves only the destination in the folder.
- A write that fails keeps the destination unchanged and leaves no temporary file; a missing folder of the destination
  is created.
- `OpenLog` creates the missing folder and truncates an existing file.
- `CreateScratchFolder` creates a folder, and `DeleteTree` removes it with everything in it without touching the target
  of a link inside it.

#### Test Scenarios

**FileScopeGaps_WriteAtomic_StreamsToTemporaryFileThenReplaces**: A file `out.bin` holds `OLD`; `WriteAtomic` writes
`NEW`, flushes, and (inside the callback) lists the folder and reads `out.bin`, then writes `-CONTENT`. During the write
the folder holds a `.tmp` file and `out.bin` still holds `OLD`; afterwards `out.bin` holds `NEW-CONTENT` and is the only
entry. This scenario is tested by `FileScopeGaps_WriteAtomic_StreamsToTemporaryFileThenReplaces`.

**FileScopeGaps_WriteAtomic_WriteFails_KeepsDestinationAndLeavesNoTemporaryFile**: The callback writes some bytes and
then throws `InvalidOperationException`; the exception propagates, `out.bin` still holds `OLD`, and the folder holds
only `out.bin`. This scenario is tested by
`FileScopeGaps_WriteAtomic_WriteFails_KeepsDestinationAndLeavesNoTemporaryFile`.

**FileScopeGaps_WriteAtomic_MissingFolders_CreatesThem**: The destination is `a/b/out.bin` below folders that do not
exist; the file is written with its content. This scenario is tested by
`FileScopeGaps_WriteAtomic_MissingFolders_CreatesThem`.

**FileScopeGaps_OpenLog_ExistingFileAndMissingFolder_TruncatesAndCreates**: `OpenLog` opens an existing log with old
content and a log below a missing folder, and one byte is written to each; the first file holds only its new byte and
the second file exists with its byte. This scenario is tested by
`FileScopeGaps_OpenLog_ExistingFileAndMissingFolder_TruncatesAndCreates`.

**FileScopeGaps_ScratchFolder_CreateAndDeleteTree_RemovesTreeButNotLinkTarget**: A scratch folder is created, a nested
file is written, and (where possible) a junction to a folder outside it is added; `DeleteTree` removes the scratch
folder, and the file in the link target is untouched. This scenario is tested by
`FileScopeGaps_ScratchFolder_CreateAndDeleteTree_RemovesTreeButNotLinkTarget`.

#### Requirements Coverage

- **`PdfKitTool-FileScopeGaps-AtomicWrite`**: `FileScopeGaps_WriteAtomic_StreamsToTemporaryFileThenReplaces`,
  `FileScopeGaps_WriteAtomic_WriteFails_KeepsDestinationAndLeavesNoTemporaryFile`, and
  `FileScopeGaps_WriteAtomic_MissingFolders_CreatesThem`
- **`PdfKitTool-FileScopeGaps-LogStream`**: `FileScopeGaps_OpenLog_ExistingFileAndMissingFolder_TruncatesAndCreates`
- **`PdfKitTool-FileScopeGaps-ScratchFolder`**:
  `FileScopeGaps_ScratchFolder_CreateAndDeleteTree_RemovesTreeButNotLinkTarget`
