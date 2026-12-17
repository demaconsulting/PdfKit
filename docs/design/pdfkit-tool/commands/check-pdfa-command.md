### CheckPdfACommand

#### Purpose

`CheckPdfACommand` implements the `check-pdfa` command. Its responsibility is to check a PDF file for common
PDF/A-3 violations with `PdfAChecker` and report each issue, so that a user or a pipeline can see whether the
document breaks any of the rules that PdfKit tests. It is not a conformance validator, and its output says so and
recommends veraPDF.

#### Data Model

`CheckPdfACommand` holds no instance state. The class is `internal static` with two members: the constant `Name`
(`"check-pdfa"`), which is the command name as the user types it, and the private read-only array `ValueOptions`
(`--password`), which lists the options that take a value. The command has no flags.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — the context for output; `IReadOnlyList<string> args` — the arguments that
  follow the command name.
- *Returns*: `void`.
- *Preconditions*: `context` is non-null; `args` holds one input file and optionally `--password`.
- *Postconditions*: One line per issue, a closing line, and the note about the limits of the check were written
  through the context.

Steps: (1) reject a null context; (2) parse the arguments with `ArgumentReader.Parse`; (3) read the single input
path with `RequireSingleInput`; (4) open the file with `PdfFile.Open` and the `--password` value; (5) call
`PdfAChecker.Check`; (6) write one line per issue as `{Kind}: {Message} ({Code})`, because a PDF/A issue has no
page; (7) write `No common PDF/A-3 violations found.` when there are none, otherwise write
`PDF/A check failed: {count} issue(s) found.` with `Context.WriteError`, which sets exit code 1; (8) write the note
that the check covers common PDF/A-3 violations only, is not a conformance validator, and that veraPDF is the way
to certify conformance.

#### Error Handling

`Run` throws `ArgumentNullException` for a null context. It propagates `ArgumentException` for invalid arguments or
a missing file, and `InvalidDataException` from `PdfFile.Open` when the file cannot be read as a PDF document.
Found issues are not exceptions: they are written with `Context.WriteError`. The caller turns exceptions into an
`Error:` message and exit code 1.

#### Dependencies

- **ArgumentReader** — parses the options and returns the single input path.
- **PdfFile** — opens the document.
- **Context** — receives the issue lines and the result.
- **PdfKitCore** — `PdfAChecker.Check` and its issue type.

#### Callers

- **CommandDispatcher** — dispatches the `check-pdfa` command to `CheckPdfACommand.Run`.
