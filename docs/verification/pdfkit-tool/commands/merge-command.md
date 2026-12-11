### MergeCommand

#### Verification Approach

`MergeCommand` is verified with unit tests defined in `MergeCommandTests.cs`. The tests call
`MergeCommand.Run` through the shared test support helpers, which run the command with a `Context`
that logs to a file and return the output text and exit code. The input PDF files are generated with
PdfKit by `CommandTestSupport` and written to a unique temporary folder that each test deletes
afterward; no fixture files are used. Tests assert on the text of the pages in the written output,
the result line, and the thrown exception. `SplitRanges` is tested directly with argument strings.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The pages of the inputs appear in the output in the order the inputs are given, and a `:ranges`
  suffix limits an input to those pages.
- Only a trailing range list is split off an input argument; drive letters, other trailing text, and
  an existing file whose name ends in a colon and digits stay paths, while a folder with such a name is split.
- An output equal to an input, a missing output, no input, and a range past the end of an input each
  cause `ArgumentException`, and an output equal to an input leaves that input unchanged.
- The bookmarks, form fields (a repeated name renamed with a suffix), and tag structure of the copied pages come
  with them, the document information is that of the first input, and `--no-outlines`, `--no-forms`,
  `--no-structure`, and `--no-info` each leave their feature out.

#### Test Scenarios

**MergeCommand_Run_TwoFiles_ConcatenatesPages**: A two-page file and a one-page file are merged
with the one-page file named first. The command exits with 0, reports `3 pages from 2 files`, and
the output pages are the one-page file's page followed by the two pages of the other file. This
scenario is tested by `MergeCommand_Run_TwoFiles_ConcatenatesPages`.

**MergeCommand_Run_InputWithRange_TakesOnlyThosePages**: A four-page file is named with the suffix
`:2-3,4` followed by a one-page file. The output holds pages 2, 3, and 4 of the first file, then the
page of the second. This scenario is tested by `MergeCommand_Run_InputWithRange_TakesOnlyThosePages`.

**MergeCommand_SplitRanges_Argument_SplitsOnlyRanges**: Arguments with a drive-style colon, a
trailing range list, a single page number, no colon, and non-range text after the colon are split.
Only a trailing range list is separated from the path. This scenario is tested by
`MergeCommand_SplitRanges_Argument_SplitsOnlyRanges`.

**MergeCommand_SplitRanges_ExistingFile_IsNotSplit**: An existing file whose name ends
in a colon and digits is passed to `SplitRanges`; the whole argument is returned as the path with no
ranges. On Windows, where a colon is not valid in a file name, the file has a plain name and the
scenario only shows that an existing file is never split. This scenario is tested
by `MergeCommand_SplitRanges_ExistingFile_IsNotSplit`.

**MergeCommand_SplitRanges_ExistingFolder_IsSplit**: A folder named `folder:1` is passed to `SplitRanges`; because a
folder is not a file, the range `1` is split off and the path is `folder`. The scenario is skipped on Windows, where a
colon is not valid in a folder name. This scenario is tested by `MergeCommand_SplitRanges_ExistingFolder_IsSplit`.

**MergeCommand_Run_BookmarksAndFields_FollowPagesUnlessSwitchedOff**: A two-page and a one-page file, each page with a
bookmark and a form field, are merged by default and with `--no-outlines --no-forms`. The default output has the
bookmarks `Chapter 1`, `Chapter 2`, `Chapter 1` and the fields `Field 1`, `Field 2`, `Field 1_2`; the other has
neither. This scenario is tested by `MergeCommand_Run_BookmarksAndFields_FollowPagesUnlessSwitchedOff`.

**MergeCommand_Run_DocumentInfo_FromFirstInputUnlessSwitchedOff**: Two files with different titles are merged by
default and with `--no-info`. The default output has the title of the first input; the other has no title. This
scenario is tested by `MergeCommand_Run_DocumentInfo_FromFirstInputUnlessSwitchedOff`.

**MergeCommand_Run_Structure_KeptUnlessSwitchedOff**: A tagged file is named twice and merged by default and with
`--no-structure`. The default output's tag tree holds the heading and paragraph text twice; the other output has no
tag tree. This scenario is tested by `MergeCommand_Run_Structure_KeptUnlessSwitchedOff`.

**MergeCommand_Run_OutputIsInput_ThrowsArgumentException**: The output is the input file. An
`ArgumentException` mentioning the input file is thrown and the input is byte-for-byte unchanged.
This scenario is tested by `MergeCommand_Run_OutputIsInput_ThrowsArgumentException`.

**MergeCommand_Run_MissingOutputOrInputs_ThrowsArgumentException**: The command is run with an input
and no output, then with an output and no input. An `ArgumentException` stating that an output file
is required, and one stating that at least one input is required, are thrown. This scenario is tested
by `MergeCommand_Run_MissingOutputOrInputs_ThrowsArgumentException`.

**MergeCommand_Run_RangeOutOfRange_ThrowsArgumentException**: A one-page input is named with the
range `:2`. An `ArgumentException` is thrown because page 2 does not exist. This scenario is tested
by `MergeCommand_Run_RangeOutOfRange_ThrowsArgumentException`.
