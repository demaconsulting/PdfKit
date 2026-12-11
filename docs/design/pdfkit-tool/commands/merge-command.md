### MergeCommand

#### Purpose

`MergeCommand` implements the `merge` command. Its responsibility is to combine the pages of several
PDF files into a new file, in the order the inputs are given, optionally taking only some pages of an
input. It is a thin layer over the PdfKitCore library: the page copying is done by the library.

#### Data Model

`MergeCommand` holds no instance state. The class is `internal static`. It has the constant `Name`
(`"merge"`), the command name as the user types it, and the private array `ValueOptions`
(`--output|-o`, `--password`) that lists the options taking a value. The flags it accepts are
`PdfFile.ImportFlags` (`--no-outlines`, `--no-forms`, `--no-structure`) and `--no-info`.
`SplitRanges` returns a tuple of the file path and the optional page-range text.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — the context for output; `IReadOnlyList<string> args` — the
  arguments that follow the command name.
- *Returns*: `void`.
- *Preconditions*: `context` is non-null.
- *Postconditions*: The output file holds the selected pages of every input in input order, and a
  line `Wrote {output}: {pages} pages from {count} files` is written to the context.

Steps: (1) parse the arguments with `ArgumentReader.Parse`, accepting `PdfFile.ImportFlags` and `--no-info` as
flags; (2) reject an empty list of positional
inputs; (3) split each positional with `SplitRanges`; (4) validate the output with
`PdfFile.RequireOutput`, which requires `--output` and refuses a path equal to an input; (5) read the
import options with `PdfFile.ReadImportOptions` (the document information is copied unless `--no-info` is
given) and create a new document with `PdfDocument.Create`; (6) for each input, open it with `PdfFile.Open`,
take all page indexes or the indexes from `PageRangeParser.Parse` for its range text, and copy them with
`PdfDocument.ImportPages` and the import options; (7) write the result with `PdfFile.Save` and report it.
The output is written only after every input is read and every range is resolved, so an error leaves nothing
written.

The library import carries what belongs to the copied pages: the bookmarks that lead to them, the form
fields of their widgets (a top-level field name already used gets a numeric suffix, and a signature field is
copied empty because a signature cannot survive a merge), and the tag structure of their content. The document
information is taken from the first input only. Named destinations and links on pages that were not copied
are not adjusted, and tag structure inside form XObjects is not carried.

**SplitRanges**: Splits an input argument into its file path and its optional page-range list.

- *Parameters*: `Scope files` — the file scope that decides whether the whole argument names an existing regular file;
  `string argument` — the argument, such as `report.pdf:1-3`.
- *Returns*: `(string Path, string? Ranges)` — the path and the range list, with `null` ranges when
  none were given.
- *Preconditions*: `files` and `argument` are non-null.
- *Postconditions*: The text after the last colon is split off only when the colon is not the first
  character, `PageRangeParser.LooksLikeRange` accepts that text, and the whole argument is not an
  regular file (`PdfFile.IsFile`, which is `false` for a missing path, a folder, and a path the scope refuses);
  otherwise the argument is returned unchanged as the path.

This keeps a drive letter (`C:\files\a.pdf`), a name such as `a.pdf:x`, and an existing file whose
name ends in a colon and digits as plain paths. A folder is never an input file, so an argument that names a folder
whose name ends in a colon and digits is split, and the later open reports the missing file.

#### Error Handling

`Run` throws `ArgumentException` for invalid arguments: no input file, a missing output, an output
equal to an input, an unknown option, or a page range that is invalid or past the end of an input
(raised by `PageRangeParser`). It propagates `InvalidDataException` when an input cannot be read as a
PDF document or the output cannot be written (raised by `PdfFile`). `MergeCommand` does not catch
these exceptions; the caller turns them into an `Error:` message and exit code 1.

#### Dependencies

- **ArgumentReader** — parses the command line and provides the positional inputs and option values.
- **PdfFile** — validates the output path, opens the inputs, saves the merged document, and reads the import
  options from the flags (`ImportFlags`, `ReadImportOptions`).
- **PageRangeParser** — resolves the page-range text of an input to page indexes.
- **Context** — receives the result line.
- **PdfKitCore library** — `PdfDocument.Create` and `PdfDocument.ImportPages` copy the pages, and
  `PdfImportOptions` selects the features that come with them.

#### Callers

- **CommandDispatcher** — dispatches the `merge` command to `MergeCommand.Run`.
