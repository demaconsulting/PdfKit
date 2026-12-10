### DecryptCommand

#### Purpose

`DecryptCommand` implements the `decrypt` command. Its responsibility is to open an encrypted PDF
file with the password and write an unencrypted copy of it. A file that is not encrypted is copied
as it is, and the command says so.

#### Data Model

`DecryptCommand` holds no instance state. The class is `internal static` with two members: the
constant `Name` (`"decrypt"`), which is the command name as the user types it, and the private
read-only array `ValueOptions` (`--output|-o`, `--password`), which lists the options that take a
value. The command has no flags.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — the context for output; `IReadOnlyList<string> args` — the
  arguments that follow the command name.
- *Returns*: `void`.
- *Preconditions*: `context` is non-null; `args` holds one input file and the `--output` option,
  and optionally `--password`.
- *Postconditions*: The output file holds the document without encryption and one line naming the
  output was written through the context.

Steps: (1) reject a null context; (2) parse the arguments with `ArgumentReader.Parse`; (3) read
the single input path with `RequireSingleInput`; (4) resolve the output path with
`PdfFile.RequireOutput`, which requires a value and rejects a path equal to the input; (5) open
the input with `PdfFile.Open` and the `--password` value; (6) remember `PdfDocument.IsEncrypted`;
(7) save with `PdfFile.Save` using `PdfSaveOptions { RemoveEncryption = true }`, which writes the
whole document without encryption; (8) write `Wrote unencrypted copy {output}` when the input was
encrypted, or `The document is not encrypted; wrote a copy {output}` when it was not.

#### Error Handling

`Run` throws `ArgumentNullException` for a null context. It propagates `ArgumentException` from
`ArgumentReader` and `PdfFile.RequireOutput` for invalid arguments, a missing output, or an output
equal to the input. `PdfFile.Open` and `PdfFile.Save` propagate `InvalidDataException` when the file
cannot be read, the password is wrong, or the output cannot be written; the message names the file.
The command writes no error itself; the caller turns each exception into an `Error:` message and
exit code 1.

#### Dependencies

- **ArgumentReader** — parses the options and returns the single input path.
- **PdfFile** — checks the output path, opens the input, and saves the copy.
- **Context** — receives the result line.
- **PdfKitCore** — `PdfDocument.IsEncrypted` and `PdfSaveOptions.RemoveEncryption`, through
  `PdfFile`.

#### Callers

- **CommandDispatcher** — dispatches the `decrypt` command to `DecryptCommand.Run`.
