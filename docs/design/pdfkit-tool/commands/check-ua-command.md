### CheckUaCommand

#### Purpose

`CheckUaCommand` implements the `check-ua` command. Its responsibility is to check a PDF file for
PDF/UA accessibility issues with `PdfUaChecker` and report each issue, so that a user or a
pipeline can see whether the document is accessible.

#### Data Model

`CheckUaCommand` holds no instance state. The class is `internal static` with two members: the
constant `Name` (`"check-ua"`), which is the command name as the user types it, and the private
read-only array `ValueOptions` (`--password`), which lists the options that take a value. The
command has no flags.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — the context for output; `IReadOnlyList<string> args` — the
  arguments that follow the command name.
- *Returns*: `void`.
- *Preconditions*: `context` is non-null; `args` holds one input file and optionally `--password`.
- *Postconditions*: One line per issue and a closing line were written through the context.

Steps: (1) reject a null context; (2) parse the arguments with `ArgumentReader.Parse`; (3) read
the single input path with `RequireSingleInput`; (4) open the file with `PdfFile.Open` and the
`--password` value; (5) call `PdfUaChecker.Check`; (6) write one line per issue as
`{Kind} (page {n}): {Message} ({Code})`, where the page part is left out for an issue that has no page and
the page number is the zero-based page index plus one; (7) write `No PDF/UA issues found.` when
there are none, otherwise write `PDF/UA check failed: {count} issue(s) found.` with
`Context.WriteError`, which sets exit code 1.

#### Error Handling

`Run` throws `ArgumentNullException` for a null context. It propagates `ArgumentException` for
invalid arguments or a missing file, and `InvalidDataException` from `PdfFile.Open` when the file
cannot be read as a PDF document. Found issues are not exceptions: they are written with
`Context.WriteError`. The caller turns exceptions into an `Error:` message and exit code 1.

#### Dependencies

- **ArgumentReader** — parses the options and returns the single input path.
- **PdfFile** — opens the document.
- **Context** — receives the issue lines and the result.
- **PdfKitCore** — `PdfUaChecker.Check` and its issue type.

#### Callers

- **CommandDispatcher** — dispatches the `check-ua` command to `CheckUaCommand.Run`.
