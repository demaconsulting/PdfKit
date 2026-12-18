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
`Author`, `Subject`, `Keywords`, `Creator`, `Producer`, `CreationDate`, `ModDate`, `Trapped`. **ImportFlags**:
`string[]` constant — the flags `--no-outlines`, `--no-forms`, and `--no-structure` of the commands that
import pages.

#### Key Methods

**ReadImportOptions**: Reads the import options that the flags of a command select.

- *Parameters*: `ArgumentReader reader` — the parsed arguments; `bool copyDocumentInfo` — whether the
  target takes the document information of the first source.
- *Returns*: `PdfImportOptions` — with `ImportOutlines`, `ImportFormFields`, and `ImportStructure` on
  unless `--no-outlines`, `--no-forms`, or `--no-structure` was given, and `CopyDocumentInfo` as passed.
- *Preconditions*: `reader` was parsed with `ImportFlags` as flag options.

**ReadAllBytes**: Reads the bytes of an input file through a scope.

- *Parameters*: `Scope files` — the file scope of the run; `string path` — the path as the user wrote it.
- *Returns*: `byte[]` — the file content.
- *Preconditions*: `files` is not null; `path` is not null, empty, or blank.
- *Postconditions*: The file existed and was read completely.

**ReadAllText**: Reads the text of an input file as UTF-8 through a scope (the `--xmp` file); the parameters,
preconditions, and failures are those of `ReadAllBytes`.

**IsFile**: Decides whether a path names an existing regular file through `Scope.TryFileExists` (FileScope feature
FS-FEAT-028; a link to a file counts), which answers `false` together with the fault, instead of throwing, for a path
that the scope refuses, so `IsFile` needs no exception handling. It is also `false` for a missing path, a folder, and
another kind of entry. `merge` uses it to decide whether `file.pdf:1-3` names a file, so a folder never holds back
the split of a range.

**Open** (path): Opens a PDF file by reading its bytes with `ReadAllBytes` and calling the byte
overload.

- *Parameters*: `Scope files`; `string path`; `string? password` — the password of an encrypted file, or `null`.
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

- *Parameters*: `Scope files`; `string? output` — the output path, or `null` when the option was not given;
  `IEnumerable<string> inputs`.
- *Returns*: `string` — the output path.
- *Preconditions*: `files` and `inputs` are not null.
- *Postconditions*: The output names none of the inputs.

Each path is reduced to its real path (the private `RealPath`): `Scope.TryGetRealPath` reports the real path of an
existing entry, or of a missing entry below an existing folder, with symbolic links, junctions, and the on-disk letter
case resolved, and when it cannot, the path resolved lexically with `Scope.Resolve` is used. Real paths are compared
with `PathIdentity.Comparer`, which follows the case rules of the platform, so a different spelling of the same path
(dot segments, a link to the file, a junction on the folder, or another letter case on Windows and macOS) is
recognized. A hard link has a real path of its own, so the output is also compared with each input by file identity
(`Scope.TryIsSameFile`), which recognizes two hard links of one file: an output that is a hard link to an input is
refused. `Save` and `WriteText` still replace an output and never write through it (see below), as a second safeguard.

**NamesSameFile**: Decides whether two paths name the same file, by the rule above (equal real paths, or the same file
identity). `RequireOutput` uses it for each input, and `Context.Create` uses it to keep the `--log` file apart from
every file of the command line. Neither file has to exist.

- *Parameters*: `Scope files`; `string first`; `string second`.
- *Returns*: `bool`.
- *Preconditions*: none of the arguments is null; a malformed path raises FileScope's `PathException`.

**Save**: Saves a document to a file.

- *Parameters*: `Scope files`; `PdfDocument document`; `string output`; `PdfSaveOptions? options` — `null` for the
  defaults.
- *Returns*: `void`.
- *Preconditions*: `files` and `document` are not null.
- *Postconditions*: The folder of `output` exists and the file holds the document; an existing file is
  replaced.

Streams the document into the output with `PdfDocument.Save(Stream, options)` through
`Scope.Write(output, Action<Stream>)`, the streaming atomic write of FileScope, which creates a temporary file next to
the output (creating the missing folders) and moves it over `output` in one step when the callback returns. No PDF is
held in memory twice (the document is not copied to an array first). The destination is never opened for writing, so an
output that is a symbolic or hard link to another file replaces the link and never truncates the file it points to, and
a failed save leaves the existing output in place and no temporary file.

**WriteText**: Writes text as UTF-8 without a byte order mark with `Scope.WriteAllText`, which FileScope itself writes
to a temporary file and moves over the destination, so it has the same safeguards as `Save`; used for the `--xmp-out`
file.

**DescribeInfo**: Describes a document information dictionary as `Key: value` lines.

- *Parameters*: `PdfDocumentInfo info`.
- *Returns*: `IReadOnlyList<string>` — the standard entries that are present in the order of
  `StandardInfoKeys` (dates formatted by `FormatDate`), then the other entries that hold text in file
  order; the single line `(no document information)` when there are none.
- *Preconditions*: `info` is not null.

**FormatDate**: Formats a `DateTimeOffset` as ISO 8601 with the offset, such as
`2026-12-10T10:46:49+00:00`, using the invariant culture.

#### Error Handling

`ReadAllBytes` and `ReadAllText` throw `ArgumentNullException` for a null scope, `ArgumentException` for a null, empty,
or blank path, and `FileNotFoundException` (`"File not found: '{path}'"`) for a missing file; FileScope's own refusals
(`PathException`, an `ArgumentException`, for a malformed path; `PathAccessException`, an `UnauthorizedAccessException`;
and a refusal to read a folder) propagate. `Open` throws `InvalidDataException` (see `ReadFailure`) for a file that is
not a readable PDF document or a missing or wrong password. `RequireOutput` throws `ArgumentNullException` for a null
scope or null inputs and `ArgumentException` when the output is missing (`"An output file is required (-o|--output)"`)
or names an input (`"The output file '{output}' is the input file; choose a different output file"`). `Save` throws
`ArgumentNullException` for a null scope or document and `InvalidDataException` (`"Cannot write '{output}': {message}"`)
when the library cannot write the document; exceptions of FileScope writing (a folder on the way that is a file, access
refusals, and `IOException`) propagate, and FileScope removes the temporary file first. `DescribeInfo` and
`ReadFailure` throw
`ArgumentNullException` for a null parameter. `PdfFile` does not report errors itself; the `CommandDispatcher` turns
these exceptions into an `Error:` message and exit code 1.

#### Dependencies

- **FileScope** (Shared Package) — `Scope.ReadAllBytes`, `ReadAllText`, `Resolve`, `TryFileExists`, `TryGetRealPath`,
  `TryIsSameFile`, `Write` (streaming), and `WriteAllText`, and `PathIdentity.Comparer`.
- **DemaConsulting.PdfKit** library — `PdfDocument`, `PdfDocumentInfo`, `PdfSaveOptions`, `PdfImportOptions`,
  `PdfException`, `PdfPasswordException`, and `PdfString`.
- **.NET BCL** — `Path.GetDirectoryName` and `Path.GetFileName` (not banned, they do not touch the file system),
  `DateTimeOffset`, and `CultureInfo`.

#### Callers

- **InfoCommand**, **TextCommand**, **StructureCommand**, **MergeCommand**, **PagesCommand**,
  **MetadataCommand**, **DecryptCommand**, **VerifyCommand**, **CheckUaCommand**, and **CheckPdfACommand** — open input
  files with `Open` or `ReadAllBytes` and `ReadFailure`.
- **MergeCommand**, **PagesCommand**, **MetadataCommand**, and **DecryptCommand** — call
  `RequireOutput` and `Save` for the output file, passing `Context.Files`.
- **MergeCommand** and **PagesCommand** — call `ReadImportOptions` with `ImportFlags`; **MergeCommand** also calls
  `IsFile` to split `file.pdf:1-3`.
- **MetadataCommand** — also calls `ReadAllText` and `WriteText`; **VerifyCommand** — also calls `ReadAllBytes` for the
  `--trust` certificate files.
- **InfoCommand** and **MetadataCommand** — call `DescribeInfo`.
- **VerifyCommand** — calls `FormatDate`.
