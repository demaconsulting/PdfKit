## Commands

![Commands Structure](CommandsView.svg)

### Overview

The `Commands` subsystem implements the PDF commands of the `pdfkit` tool. It is a thin command-line layer: every
command reads its arguments, calls the public API of the PdfKit libraries (PdfKitCore, PdfKitLayout, and PdfKitSigning)
to do the PDF work, and prints a report through the `Cli` subsystem's `Context`. The subsystem contains no PDF logic of
its own; when a library lacks something a command needs, the gap is reported instead of being implemented here. It has
fourteen units: `CommandDispatcher`, the shared helpers `ArgumentReader`, `PageRangeParser`, and `PdfFile`, and one unit
for each command: `InfoCommand`, `TextCommand`, `StructureCommand`, `MergeCommand`, `PagesCommand`, `MetadataCommand`,
`DecryptCommand`, `VerifyCommand`, `CheckUaCommand`, and `CheckPdfACommand`.

### Interfaces

**CommandDispatcher.Run**: Runs the command that the context names.

- *Type*: In-process .NET static method.
- *Role*: Provider (to `Program`).
- *Contract*: Accepts a `Context` whose `Command` is not null. Runs the command with `Context.CommandArguments`. An
  expected failure (see `Program.IsExpectedError`) is written through `Context.WriteError` as `Error: {message}`, which
  sets exit code 1.
- *Constraints*: Throws `InvalidOperationException` when the context names no command. An unexpected exception
  propagates to `Program.Main`.

**{Command}.Run**: The entry point of every command unit.

- *Type*: In-process .NET static method `Run(Context context, IReadOnlyList<string> args)`.
- *Role*: Provider (to `CommandDispatcher`).
- *Contract*: Reads the arguments with `ArgumentReader`, does its work, and writes its report with
  `Context.WriteLine`. A check that did not pass (`verify`, `check-ua`, `check-pdfa`) reports its verdict through
  `Context.WriteError`.
- *Constraints*: Throws `ArgumentException` for invalid arguments or page ranges, `FileNotFoundException` for a
  missing file, and `InvalidDataException` for a file that is not a readable PDF document, a wrong password, or an
  output that cannot be written. The dispatcher turns all of them into an error with exit code 1.

**Command-line contract**: The commands, their arguments, and their reports are listed below. Every command that
reads a file also accepts `--password <text>` for an encrypted file.

| Command | Arguments | Report |
| --- | --- | --- |
| `info` | `<file>` | Pages, encryption, tags, layers, form, language, labels, files, display, fonts, JS, signatures |
| `text` | `<file> [--pages r] [--raw] [--include-decorations] [--hidden h] [--annotations k]` | Text of each page |
| `structure` | `<file>` | Indented tag tree and artifacts summary |
| `merge` | `-o <out> <file>[:ranges]... [--no-*]` | `Wrote {out}: N pages from M files` |
| `pages` | `<file> -o <out> --select r`, `--delete r`, or `--rotate a:r` | `Wrote {out}: N pages` |
| `metadata` | `<file> [-o <out>] [--set K=V] [--remove K] [--xmp f] [--xmp-out f]` | Information, or `Wrote {out}` |
| `decrypt` | `<file> -o <out>` | `Wrote unencrypted copy {out}` |
| `verify` | `<file> [--trust cert]...` | One block per signature, verdict |
| `check-ua` | `<file>` | One line per issue, verdict |
| `check-pdfa` | `<file>` | One line per issue, verdict, and the note that it is not a conformance validator |

The `--no-*` switches of `merge` are `--no-outlines`, `--no-forms`, `--no-structure`, and `--no-info`;
`pages --select` accepts the first three. Each leaves one kind of document-level feature out of the imported pages.

**Exit codes**: 0 for success; 1 for every failure, including a failed check. Errors are written as
`Error: {message}`.

### Design

`CommandDispatcher` holds the table of command names and `Run` methods and is the only unit that knows all
commands. Each command unit is a static class with a `Name` constant and a `Run` method; the units do not call each
other. They share three helpers:

- `ArgumentReader` parses the arguments of one command against the options that the command declares, so that every
  command rejects an unknown option and a missing value the same way, and a mistyped option is never read as a file.
- `PageRangeParser` parses and formats the page-range syntax (`N`, `N-M`, `N-`, comma lists; rotation lists
  `angle:range`) and validates it against the page count of the document.
- `PdfFile` is the one place where commands open, save, and describe PDF files. It turns library exceptions into
  messages that name the file, requires an output path that differs from every input path (the tool never
  overwrites an input), and formats the document information. It reads and writes every file through the FileScope scope
  of the run (`Context.Files`), which also creates the folders of an output file.

**Same-path policy.** A command that writes a PDF file requires `-o` and refuses an output that is the same file as an
input, comparing real paths (case-insensitively on Windows and macOS) so that symbolic links and junctions are followed,
and comparing the identity of the files so that a hard link to an input is refused too. The `--xmp-out` file of
`metadata` follows the same rule, and the PDF output of `metadata` is also checked against its `--xmp` input file. The
`--log` file is held to the rule as well: because the log is created while the command line is read, before the command
opens any file, `Context.Create` refuses a `--log` path that names any argument of the command (or the `--results` file)
under the same file identity rule. Every output is written to a temporary file in its folder and then moved over the
destination (by FileScope), so an output is replaced rather than written through, and a failed write leaves no partial
file. Users replace the input themselves after checking the output. An existing output file that is not an input is
replaced.

**One operation for `pages`.** The `pages` command takes exactly one of `--select`, `--delete`, and `--rotate`, so
every page number refers to the input file. To combine operations, run the command again on its output.

**Features follow the pages.** `merge` and `pages` import pages with a `PdfImportOptions` value, so the bookmarks,
form fields, and tag structure that belong to the pages come with them (`pages --delete` removes them with the pages),
and `merge` also takes the document information of its first input. `PdfFile.ImportFlags` and
`PdfFile.ReadImportOptions` define the `--no-outlines`, `--no-forms`, and `--no-structure` flags once for both commands;
`--no-info` belongs to `merge` only, because `pages` keeps the information of its input. A form field whose name is
already used gets a numeric suffix, a signature field is copied empty, and named destinations and links on pages that
were not copied are not adjusted.

**Exit codes.** Failures and failed checks share exit code 1; the report on the standard output tells a check that
failed (`Verification failed: ...`, `PDF/UA check failed: ...`) from an error (`Error: ...` on the standard error).

**Library use.** `info` reads pages, boxes, rotation, revisions, the structure tree, the language, the page labels, the
embedded files, the XMP identification, the page layout, the page mode, the viewer preferences, the linearization, the
font inventory, and the JavaScript inventory with PdfKitCore and the signature summary with `PdfSignatureVerifier`;
`text` uses `PdfLayoutAnalyzer` and `PdfTextExtractor`; `structure` uses `PdfLogicalStructure`; `merge` and `pages` use
`PdfDocument.ImportPages` with `PdfImportOptions`, `RemovePage`, and `PdfPage.Rotation`; `metadata` uses
`PdfDocumentInfo` and the XMP methods of `PdfDocument`; `decrypt` saves with `PdfSaveOptions.RemoveEncryption`; `verify`
uses `PdfSignatureVerifier` with an `X509ChainPolicy` that trusts only the given roots; `check-ua` uses `PdfUaChecker`;
and `check-pdfa` uses `PdfAChecker`.
