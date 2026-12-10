### PagesCommand

#### Purpose

`PagesCommand` implements the `pages` command. Its responsibility is to select, delete, or rotate
the pages of one PDF file and write the result to a new file. Exactly one operation is allowed per
run, so page numbers always refer to the pages of the input file; to combine operations, the user runs
the command again on its output. It is a thin layer over the PdfKitCore library.

#### Data Model

`PagesCommand` holds no instance state. The class is `internal static`. It has the constant `Name`
(`"pages"`) and the private array `ValueOptions` (`--output|-o`, `--select`, `--delete`, `--rotate`,
`--password`) that lists the options taking a value. The flags it accepts are `PdfFile.ImportFlags`
(`--no-outlines`, `--no-forms`, `--no-structure`); the merge-only `--no-info` is an unsupported option.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — the context for output; `IReadOnlyList<string> args` — the
  arguments that follow the command name.
- *Returns*: `void`.
- *Preconditions*: `context` is non-null.
- *Postconditions*: The output file holds the input with the operation applied, and a line
  `Wrote {output}: {pages} pages` is written to the context.

Steps: (1) parse the arguments with `ArgumentReader.Parse` and take the single input with
`RequireSingleInput`; (2) require exactly one of `--select`, `--delete`, and `--rotate`; (3)
validate the output with `PdfFile.RequireOutput`, which requires `--output` and refuses a path equal
to the input; (4) open the input with `PdfFile.Open`; (5) resolve the page specification with
`PageRangeParser.Parse` (`--select`, `--delete`) or `PageRangeParser.ParseRotations` (`--rotate`)
and apply the operation; (6) write the document with `PdfFile.Save` and report it. Page
specifications are resolved before the output is written, so an invalid range writes nothing.

**Select**: Keeps the listed pages in the listed order, repeats allowed.

- *Parameters*: the document, its path, the password, the zero-based indexes to keep, and the
  `PdfImportOptions` read from the flags (with `CopyDocumentInfo` off, because the document keeps its own
  information).
- *Postconditions*: The document holds exactly the listed pages, and its document information and
  catalog are those of the input; the bookmarks, form fields, and tag structure of the listed pages are
  kept unless a flag leaves a kind out.

A document cannot import from itself, so the input is opened a second time as the source. The original
pages are removed first, from the end with `PdfDocument.RemovePage`, which takes their bookmarks, form
fields, and structure content with them; the listed pages are then imported with `PdfDocument.ImportPages`
and the options. The imported features therefore meet an empty outline, form, and structure tree, so no
field is renamed. Signature fields are imported empty.

**Delete**: Removes the listed pages.

- *Parameters*: the document and the zero-based indexes to remove.
- *Postconditions*: The listed pages are removed, with the bookmarks, form fields, and structure content
  that belong to them; duplicate indexes are ignored.
- *Preconditions*: At least one page remains after the removal.

The distinct indexes are removed from the highest to the lowest with `PdfDocument.RemovePage`, so the
remaining indexes stay valid.

**Rotate**: Turns the listed pages clockwise.

- *Parameters*: the document and the list of page index and angle pairs.
- *Postconditions*: Each listed page has its `PdfPage.Rotation` set to the existing rotation plus
  the angle, modulo 360.

#### Error Handling

`Run` throws `ArgumentException` for invalid arguments: no input or more than one, a missing output,
an output equal to the input, none or more than one of the operations, an invalid or out-of-range
page specification or rotation (raised by `PageRangeParser`), and a deletion that names every page.
It propagates `InvalidDataException` when the input cannot be read or the output cannot be written
(raised by `PdfFile`). `PagesCommand` does not catch these exceptions; the caller turns them into an
`Error:` message and exit code 1.

#### Dependencies

- **ArgumentReader** — parses the command line and provides the input and option values.
- **PdfFile** — validates the output path, opens the input, saves the document, and reads the import options
  from the flags.
- **PageRangeParser** — resolves page lists and rotation specifications to page indexes and angles.
- **Context** — receives the result line.
- **PdfKitCore library** — `PdfDocument.ImportPages`, `PdfImportOptions`, `PdfDocument.RemovePage`,
  `PdfDocument.Pages`, and `PdfPage.Rotation` perform the operations.

#### Callers

- **CommandDispatcher** — dispatches the `pages` command to `PagesCommand.Run`.
