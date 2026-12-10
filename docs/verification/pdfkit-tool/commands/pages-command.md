### PagesCommand

#### Verification Approach

`PagesCommand` is verified with unit tests defined in `PagesCommandTests.cs`. The tests call
`PagesCommand.Run` through the shared test support helpers, which run the command with a `Context`
that logs to a file and return the output text and exit code. The input PDF files are generated with
PdfKit by `CommandTestSupport` and written to a unique temporary folder that each test deletes
afterward; no fixture files are used. Tests assert on the text, count, and rotation of the pages in
the written output, the document information, and the thrown exception.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- `--select` keeps the listed pages in the listed order, including repeats, and keeps the document
  information of the input.
- `--delete` removes exactly the listed pages and refuses to remove every page.
- `--rotate` adds the angle to the rotation each page already has.
- A selection keeps the bookmarks, form fields, and tag structure of the selected pages, a deletion removes those of
  the deleted pages, the `--no-outlines`, `--no-forms`, and `--no-structure` flags leave a kind of feature out of a
  selection, and the merge-only `--no-info` is an unsupported option.
- No operation, or more than one, an output equal to the input, and an invalid range each cause
  `ArgumentException`; the input is unchanged and no output is written.

#### Test Scenarios

**PagesCommand_Run_Select_KeepsListedPagesInOrder**: Pages `3,1-2,3` are selected from a four-page
document with a title. The command exits with 0, reports `4 pages`, the output pages are 3, 1, 2,
and 3 in that order, and the output keeps the title of the input. This scenario is tested by
`PagesCommand_Run_Select_KeepsListedPagesInOrder`.

**PagesCommand_Run_BookmarksAndFields_FollowThePages**: A three-page file with a bookmark and a field per page is
selected with `3,1`, reduced with `--delete 2`, and selected with `1 --no-outlines --no-forms`. The selection and the
deletion hold the bookmarks `Chapter 1`, `Chapter 3` and the fields `Field 1`, `Field 3`; the last output has none. This
scenario is tested by `PagesCommand_Run_BookmarksAndFields_FollowThePages`.

**PagesCommand_Run_Structure_FollowsSelectionUnlessSwitchedOff**: The page of a tagged file is selected by default and
with `--no-structure`. The first output's tag tree holds the heading and paragraph text; the other has no tag tree.
This scenario is tested by `PagesCommand_Run_Structure_FollowsSelectionUnlessSwitchedOff`.

**PagesCommand_Run_NoInfoFlag_ThrowsArgumentException**: A page is selected with the merge-only `--no-info`. An
`ArgumentException` stating `Unsupported option '--no-info'` is thrown and no output is written. This scenario is
tested by `PagesCommand_Run_NoInfoFlag_ThrowsArgumentException`.

**PagesCommand_Run_Delete_RemovesListedPages**: Pages `2,4-5` are deleted from a five-page
document. Pages 1 and 3 remain. This scenario is tested by
`PagesCommand_Run_Delete_RemovesListedPages`.

**PagesCommand_Run_DeleteEveryPage_ThrowsArgumentException**: Pages `1-` are deleted from a
two-page document. An `ArgumentException` stating that at least one page must remain is thrown. This
scenario is tested by `PagesCommand_Run_DeleteEveryPage_ThrowsArgumentException`.

**PagesCommand_Run_Rotate_AddsAngleToPages**: Pages 1-2 are rotated by 90 degrees and page 3 by 180
degrees in a three-page document whose page 3 is already rotated by 90 degrees. The output rotations
are 90, 90, and 270. This scenario is tested by `PagesCommand_Run_Rotate_AddsAngleToPages`.

**PagesCommand_Run_NoOperationOrTwo_ThrowsArgumentException**: The command is run with no operation,
then with both `--select` and `--delete`. An `ArgumentException` stating that exactly one operation
is required is thrown for each. This scenario is tested by
`PagesCommand_Run_NoOperationOrTwo_ThrowsArgumentException`.

**PagesCommand_Run_OutputIsInput_ThrowsArgumentException**: The output is the input file. An
`ArgumentException` is thrown and the input is byte-for-byte unchanged. This scenario is tested by
`PagesCommand_Run_OutputIsInput_ThrowsArgumentException`.

**PagesCommand_Run_InvalidRange_ThrowsArgumentExceptionAndWritesNothing**: Page 9 is selected from a
two-page document. An `ArgumentException` is thrown and the output file does not exist. This
scenario is tested by `PagesCommand_Run_InvalidRange_ThrowsArgumentExceptionAndWritesNothing`.
