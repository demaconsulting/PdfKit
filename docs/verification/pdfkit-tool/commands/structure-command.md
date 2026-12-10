### StructureCommand

#### Verification Approach

`StructureCommand` is verified with unit tests defined in `StructureCommandTests.cs`. Each test
generates a PDF document with PdfKit through `CommandTestSupport` (a tagged document or a plain
document), writes it to a temporary folder, and runs `StructureCommand.Run` with a `Context` that
writes to a log file. The tests assert on the captured output, the exit code, or the thrown
exception. No PDF fixture files are used and no test double is needed.

#### Test Environment

N/A - standard test environment. Each test creates its own uniquely named folder below the system
temporary folder and deletes it afterward.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The tag tree is printed with one line per element, indented by depth, with the type and a text
  snippet, followed by the artifacts summary.
- A document without a structure tree gets a message and exit code 0.
- A missing file argument causes `ArgumentException`.

#### Test Scenarios

**StructureCommand_Run_TaggedDocument_PrintsIndentedTree**: A tagged document with a heading and a
paragraph under a `Document` element is dumped; the exit code is 0, the `H1` and `P` lines are
indented two spaces deeper than the `Document` line and carry their text in quotes, and the output
has `Artifacts: none`. This scenario is tested by
`StructureCommand_Run_TaggedDocument_PrintsIndentedTree`.

**StructureCommand_Run_UntaggedDocument_ReportsNotTagged**: A plain document is dumped; the exit
code is 0 and the output has a message that the document is not tagged. This scenario is tested by
`StructureCommand_Run_UntaggedDocument_ReportsNotTagged`.

**StructureCommand_Run_NoFile_ThrowsArgumentException**: The command is run without a file; an
`ArgumentException` is thrown. This scenario is tested by
`StructureCommand_Run_NoFile_ThrowsArgumentException`.
