### CheckPdfACommand

#### Purpose

`CheckPdfACommand` implements the `check-pdfa` command. Its responsibility is to check a PDF file for common violations
of the PDF/A level it claims, or of a level the user names with `--level`, with `PdfAChecker`, and report each issue, so
that a user or a pipeline can see whether the document breaks any of the rules that PdfKit tests. It is not a
conformance validator, and its output says so and recommends veraPDF. It never reports a file that was not checked as
clean: a claim of a part that the checker does not check comes back from the checker as an issue, and the command then
names no checked level and prints no success line.

#### Data Model

`CheckPdfACommand` holds no instance state. The class is `internal static` with the constant `Name` (`"check-pdfa"`),
the command name as the user types it, the private read-only array `ValueOptions` (`--level` and `--password`), which
lists the options that take a value, and the array `Levels` of the accepted values (`1A`, `1B`, `2A`, `2B`, `2U`, `3A`,
`3B`, `3U`, `4`, `4E`, `4F`). The command has no flags.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — the context for output; `IReadOnlyList<string> args` — the arguments that
  follow the command name.
- *Returns*: `void`.
- *Preconditions*: `context` is non-null; `args` holds one input file and optionally `--level` and `--password`.
- *Postconditions*: The line that names the checked level (when there is one), one line per issue, a closing line, and
  the note about the limits of the check were written through the context.

Steps: (1) reject a null context; (2) parse the arguments with `ArgumentReader.Parse`; (3) read the single input path
with `RequireSingleInput`; (4) read `--level` with `ParseLevel`; (5) open the file with `PdfFile.Open` and the
`--password` value; (6) call `PdfAChecker.Check(document, level)`; (7) find the level that was checked with
`DescribeCheckedLevel` and write `Checked as {level} ({reason})`; (8) write one line per issue as
`{Kind}: {Message} ({Code})`, because a PDF/A issue has no page; (9) write `No common {level} violations found.` when
there are none, otherwise write `PDF/A check failed: {count} issue(s) found.` with `Context.WriteError`, which sets exit
code 1; (10) write the note that the check covers common violations of the checked level only, is not a conformance
validator, and that veraPDF is the way to certify conformance.

**ParseLevel**: Reads the value of `--level`: trims it, upper-cases it, removes the prefix `PDF/A-`, `PDF/A`, or `A`,
and accepts the result when it is one of `Levels`; the member of `PdfAConformance` is then the text `A` and the value.
`2b`, `A2b`, `PDF/A-2b`, and `pdf/a-2B` are the same level. Another value throws `ArgumentException` with the message
`Invalid --level value '{value}'; use 1a, 1b, 2a, 2b, 2u, 3a, 3b, 3u, 4, 4e, or 4f`, as `--hidden` of `text` does.

**DescribeCheckedLevel**: Gives the level and the reason for the first line. When the checker reported an
`UnsupportedConformance` issue the level is null (no level was checked). Otherwise a requested level is
`requested with --level`; a document without a claim is PDF/A-3b (the level `PdfDocument.PdfA` chose, or PDF/A-3b) and
`the file claims no PDF/A level`; a claim that `PdfAIdentification.TryGetConformance` maps is that level and `claimed by
the XMP metadata`; and a claim that is not a valid level gives no level (the checker reported the mismatch).

#### Error Handling

`Run` throws `ArgumentNullException` for a null context. It propagates `ArgumentException` for invalid arguments (a
missing file, an invalid `--level`), and `InvalidDataException` from `PdfFile.Open` when the file cannot be read as a
PDF document. Found issues are not exceptions: they are written with `Context.WriteError`. The caller turns exceptions
into an `Error:` message and exit code 1.

#### Dependencies

- **ArgumentReader** — parses the options and returns the single input path.
- **PdfFile** — opens the document.
- **Context** — receives the issue lines and the result.
- **PdfKitCore** — `PdfAChecker.Check`, its issue type, `PdfAConformance`, and `PdfAIdentification.TryGetConformance`.

#### Callers

- **CommandDispatcher** — dispatches the `check-pdfa` command to `CheckPdfACommand.Run`.
