### InfoCommand

#### Verification Approach

`InfoCommand` is verified with unit tests defined in `InfoCommandTests.cs`. Each test generates a
PDF document with PdfKit through `CommandTestSupport` (a plain document, a document with pages of
different sizes, a tagged document, and a signed document with a tampered copy), writes it to a
temporary folder, and runs `InfoCommand.Run` with a `Context` that writes to a log file. The tests
assert on the captured output and the exit code. No PDF fixture files are used and no test double
is needed; the signing library runs for real against a throwaway certificate.

#### Test Environment

N/A - standard test environment. Each test creates its own uniquely named folder below the system
temporary folder and deletes it afterward.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The summary shows the file path, the PDF version, the page count, the page sizes, `Encrypted:`,
  `Revisions:`, `Tagged:`, `Signatures:`, and the document information.
- Pages with the same MediaBox, CropBox, and rotation share one line, even when not adjacent.
- A tagged document is reported as tagged with a usable structure.
- A signed document reports its signature as intact, and a tampered copy reports it as not intact.
- Invalid arguments cause `ArgumentException` and a missing file causes `FileNotFoundException`.

#### Test Scenarios

**InfoCommand_Run_PlainDocument_PrintsSummary**: A two-page document with a title is summarized;
the exit code is 0 and the output has the file path, the PDF version, `Pages: 2`, one collapsed
line `pages 1-2: MediaBox 612 x 792 pt, CropBox 612 x 792 pt, rotation 0`, `Encrypted: no`,
`Revisions: 1`, `Tagged: no`, `Signatures: none`, and the title. This scenario is tested by
`InfoCommand_Run_PlainDocument_PrintsSummary`.

**InfoCommand_Run_MixedPageSizes_PrintsOneLinePerSize**: A document with a Letter page, a rotated
A4 page, and a second Letter page is summarized; the Letter pages share the line `pages 1,3` and
the A4 page has its own line `page 2` with rotation 90. This scenario is tested by
`InfoCommand_Run_MixedPageSizes_PrintsOneLinePerSize`.

**InfoCommand_Run_BoxesDifferInOriginOrFraction_PrintsOneLineEach**: Four pages have the same displayed size, but page 2
has a shifted origin and page 3 is 0.001 points wider. Pages 1 and 4 share one line and pages 2 and 3 each get their
own, because pages are grouped by the exact boxes and the sizes are rounded only for display. This scenario is tested by
`InfoCommand_Run_BoxesDifferInOriginOrFraction_PrintsOneLineEach`.

**InfoCommand_Run_TaggedDocument_ReportsTagged**: A tagged document is summarized; the output has
`Tagged: yes (structure usable: yes`. This scenario is tested by
`InfoCommand_Run_TaggedDocument_ReportsTagged`.

**InfoCommand_Run_SignedAndTamperedDocuments_SummarizesSignatures**: A signed document and a copy
with a changed byte are summarized; the first shows `Signatures: 1 (intact: 1, not intact: 0)` and
the second shows `Signatures: 1 (intact: 0, not intact: 1)`. This scenario is tested by
`InfoCommand_Run_SignedAndTamperedDocuments_SummarizesSignatures`.

**InfoCommand_Run_InvalidArguments_ThrowsArgumentException**: The command is run with no file,
with two files, and with an unknown option; an `ArgumentException` is thrown for each. This
scenario is tested by `InfoCommand_Run_InvalidArguments_ThrowsArgumentException`.

**InfoCommand_Run_MissingFile_ThrowsFileNotFoundException**: The command is run on a path that
does not exist; a `FileNotFoundException` is thrown, so the caller can report the failure. This
scenario is tested by `InfoCommand_Run_MissingFile_ThrowsFileNotFoundException`.
