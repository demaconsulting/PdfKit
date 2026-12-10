### PdfFile

![Commands Structure](CommandsView.svg)

#### Purpose

`PdfFile` is the one place where the PDF commands touch a PDF file. It reads and opens input files,
checks and prepares output files, saves documents, and describes the document information. Because the
commands share it, the messages for a missing file, a wrong password, and a malformed file are the same
for every command, and every output file is checked and prepared the same way.

#### Data Model

`PdfFile` holds no instance state. The class is `internal static`. **StandardInfoKeys**: `string[]`
constant — the document information entries that `DescribeInfo` lists first, in the order `Title`,
`Author`, `Subject`, `Keywords`, `Creator`, `Producer`, `CreationDate`, `ModDate`. **ImportFlags**:
`string[]` constant — the flags `--no-outlines`, `--no-forms`, and `--no-structure` of the commands that
import pages.

#### Key Methods

**ReadImportOptions**: Reads the import options that the flags of a command select.

- *Parameters*: `ArgumentReader reader` — the parsed arguments; `bool copyDocumentInfo` — whether the
  target takes the document information of the first source.
- *Returns*: `PdfImportOptions` — with `ImportOutlines`, `ImportFormFields`, and `ImportStructure` on
  unless `--no-outlines`, `--no-forms`, or `--no-structure` was given, and `CopyDocumentInfo` as passed.
- *Preconditions*: `reader` was parsed with `ImportFlags` as flag options.

**ReadAllBytes**: Reads the bytes of an input file.

- *Parameters*: `string path`.
- *Returns*: `byte[]` — the file content.
- *Preconditions*: `path` is not null, empty, or blank.
- *Postconditions*: The file existed and was read completely.

**Open** (path): Opens a PDF file by reading its bytes with `ReadAllBytes` and calling the byte
overload.

- *Parameters*: `string path`; `string? password` — the password of an encrypted file, or `null`.
- *Returns*: `PdfDocument` — the opened document; the caller disposes it.

**Open** (bytes): Opens a PDF document from bytes already read from a file.

- *Parameters*: `byte[] data`; `string path` — for error messages; `string? password`.
- *Returns*: `PdfDocument`.
- *Postconditions*: A `PdfException` of the library is translated by `ReadFailure`.

**ReadFailure**: Turns a library exception raised while reading a file into the error the tool reports.

- *Parameters*: `PdfException exception`; `string path`.
- *Returns*: `InvalidDataException` — for a `PdfPasswordException`, the message
  `Cannot open '{path}': the document is encrypted and the password is missing or wrong (use
  --password)`; otherwise `Cannot read '{path}': {library message}`. The library exception is the
  inner exception.
- *Preconditions*: `exception` is not null.

**RequireOutput**: Requires an output path that is present and differs from every input path.

- *Parameters*: `string? output` — the output path, or `null` when the option was not given;
  `IEnumerable<string> inputs`.
- *Returns*: `string` — the output path.
- *Preconditions*: `inputs` is not null.
- *Postconditions*: The output names none of the inputs.

Both sides are resolved with `Path.GetFullPath`, so a different spelling of the same path is
recognized. The comparison ignores case on Windows and macOS and is ordinal elsewhere. The file name and the folder
of each path are also resolved through symbolic links and junctions (`FileSystemInfo.ResolveLinkTarget`), so an output
that reaches an input through a link is refused with the same message. A path that cannot be resolved is compared as
written. A hard link cannot be recognized by name; `Save` and `WriteFile` make it harmless (see below).

**Save**: Saves a document to a file.

- *Parameters*: `PdfDocument document`; `string output`; `PdfSaveOptions? options` — `null` for the
  defaults.
- *Returns*: `void`.
- *Preconditions*: `document` is not null.
- *Postconditions*: The folder of `output` exists and the file holds the document; an existing file is
  replaced.

Writes through `WriteFile`: the document is saved to a temporary file in the folder of `output` and the temporary
file is then moved over `output` (`File.Move` with overwrite). The destination is never opened for writing, so an output
that is a symbolic or hard link to another file (such as an input) replaces the link and never truncates the file it
points to, and a failed save leaves no partial output.

**WriteFile**: Writes an output file through a temporary file.

- *Parameters*: `string output`; `Action<string> write` — writes the content to the temporary path it is given.
- *Returns*: `void`.
- *Postconditions*: The folder of `output` exists; `output` holds the written content, or is unchanged when anything
  failed; no temporary file (`.{name}.{guid}.tmp`) remains.

**WriteText**: Writes text as UTF-8 without a byte order mark through `WriteFile`; used for the `--xmp-out` file.

**DescribeInfo**: Describes a document information dictionary as `Key: value` lines.

- *Parameters*: `PdfDocumentInfo info`.
- *Returns*: `IReadOnlyList<string>` — the standard entries that are present in the order of
  `StandardInfoKeys` (dates formatted by `FormatDate`), then the other entries that hold text in file
  order; the single line `(no document information)` when there are none.
- *Preconditions*: `info` is not null.

**FormatDate**: Formats a `DateTimeOffset` as ISO 8601 with the offset, such as
`2026-12-10T10:46:49+00:00`, using the invariant culture.

#### Error Handling

`ReadAllBytes` throws `ArgumentException` for a null, empty, or blank path and `FileNotFoundException`
(`"File not found: '{path}'"`) for a missing file. `Open` throws `InvalidDataException` (see
`ReadFailure`) for a file that is not a readable PDF document or a missing or wrong password.
`RequireOutput` throws `ArgumentNullException` for null inputs and `ArgumentException` when the output
is missing (`"An output file is required (-o|--output)"`) or names an input (`"The output file
'{output}' is the input file; choose a different output file"`). `Save` throws
`ArgumentNullException` for a null document and `InvalidDataException` (`"Cannot write '{output}':
{message}"`) when the library cannot write the document; exceptions of `CreateParentDirectory` and
file writing propagate. `DescribeInfo` and `ReadFailure` throw `ArgumentNullException` for a null
parameter. `PdfFile` does not report errors itself; the `CommandDispatcher` turns these exceptions
into an `Error:` message and exit code 1.

#### Dependencies

- **PathHelpers** (Utilities) — `Save` calls `PathHelpers.CreateParentDirectory`.
- **DemaConsulting.PdfKit** library — `PdfDocument`, `PdfDocumentInfo`, `PdfSaveOptions`, `PdfImportOptions`,
  `PdfException`, `PdfPasswordException`, and `PdfString`.
- **.NET BCL** — `File`, `Path`, `DateTimeOffset`, and `CultureInfo`.

#### Callers

- **InfoCommand**, **TextCommand**, **StructureCommand**, **MergeCommand**, **PagesCommand**,
  **MetadataCommand**, **DecryptCommand**, **VerifyCommand**, and **CheckUaCommand** — open input
  files with `Open` or `ReadAllBytes` and `ReadFailure`.
- **MergeCommand**, **PagesCommand**, **MetadataCommand**, and **DecryptCommand** — call
  `RequireOutput` and `Save` for the output file.
- **MergeCommand** and **PagesCommand** — call `ReadImportOptions` with `ImportFlags`.
- **InfoCommand** and **MetadataCommand** — call `DescribeInfo`.
- **VerifyCommand** — calls `FormatDate`.
