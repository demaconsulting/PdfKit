### DecryptCommand

#### Verification Approach

`DecryptCommand` is verified with unit tests defined in `DecryptCommandTests.cs`. The tests call
`DecryptCommand.Run` through the `CommandTestSupport` helper, which supplies a `Context` that
writes to a log file in a temporary folder and returns the captured output with the exit code.
The input documents are generated with PdfKit, so no fixture files are needed, and the output is
opened again with `PdfDocument.Open` to check it. No test doubles are used.

#### Test Environment

N/A - standard test environment. Each test creates a unique temporary folder and deletes it
afterward.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A document that is not encrypted is copied with all its pages, the copy is not encrypted, and
  the output says that the document is not encrypted.
- A missing `--output` option and an output equal to the input each cause `ArgumentException`.
- A file that is not a PDF causes `InvalidDataException` with a message that names the file.

#### Test Scenarios

**DecryptCommand_Run_UnencryptedDocument_WritesCopyAndSaysSo**: A plain two-page document is
decrypted with `-o`; the exit code is 0, the output contains "not encrypted", and the written copy
opens with two pages and is not encrypted. This scenario is tested by
`DecryptCommand_Run_UnencryptedDocument_WritesCopyAndSaysSo`.

**DecryptCommand_Run_MissingOrSameOutput_ThrowsArgumentException**: The command is run without
an output, then with the input file as the output; an `ArgumentException` is thrown for each,
confirming the input is never overwritten. This scenario is tested by
`DecryptCommand_Run_MissingOrSameOutput_ThrowsArgumentException`.

**DecryptCommand_Run_NotAPdf_ThrowsInvalidDataException**: A text file named `text.pdf` is
decrypted; an `InvalidDataException` is thrown and its message contains the file name. This
scenario is tested by `DecryptCommand_Run_NotAPdf_ThrowsInvalidDataException`.
