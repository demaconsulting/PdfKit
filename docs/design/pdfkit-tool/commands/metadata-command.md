### MetadataCommand

#### Purpose

`MetadataCommand` implements the `metadata` command. Its responsibility is to show or change the
document information and the XMP metadata of a PDF file. Without a modification it only prints; with
a modification it writes a new file. It is a thin layer over the PdfKitCore library.

#### Data Model

`MetadataCommand` holds no instance state. The class is `internal static`. It has the constant
`Name` (`"metadata"`) and the private array `ValueOptions` (`--output|-o`, `--set`, `--remove`,
`--xmp`, `--xmp-out`, `--password`) that lists the options taking a value. `--set` and `--remove` may
repeat. The entries `Title`, `Author`, `Subject`, `Keywords`, `Creator`, `Producer`, `CreationDate`,
`ModDate` (or `ModificationDate`), and `Trapped` are matched without regard to case; any other key is a custom
text entry of the information dictionary. `Trapped` takes `True`, `False`, or `Unknown` in any case.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — the context for output; `IReadOnlyList<string> args` — the
  arguments that follow the command name.
- *Returns*: `void`.
- *Preconditions*: `context` is non-null.
- *Postconditions*: Without a modification, the document information and the XMP status are written
  to the context. With a modification, the output file holds the changed document and the line
  `Wrote {output}` is written.

Steps: (1) parse the arguments with `ArgumentReader.Parse` and take the single input with
`RequireSingleInput`; (2) a modification is any `--set`, `--remove`, or `--xmp`; reject `--output`
without a modification; (3) for a modification validate the output with `PdfFile.RequireOutput` against the input and the
`--xmp` file, and parse every `--set` value with `ParseAssignment`, before any file is read; (4) open the input with
`PdfFile.Open`; (5) apply the `--remove` keys, then the `--set` entries (so a key in both ends with
the new value), then replace the XMP metadata with `PdfDocument.SetXmpMetadata` using the text of the
`--xmp` file; (6) when `--xmp-out` is given, write the XMP metadata of the document to that file (the path was checked in step 3
against the input, the `--xmp` file, and the output with `PdfFile.RequireOutput`, so it can never be one of them);
(7) when there is an output, write it with `PdfFile.Save` and return; otherwise print the
`PdfFile.DescribeInfo` lines indented by two spaces and `XMP metadata: present` or
`XMP metadata: none` from `PdfDocument.GetXmpMetadata`.

**ParseAssignment**: Splits a `Key=Value` argument at its first equals sign.

- *Parameters*: `string text` — the argument.
- *Returns*: `(string Key, string Value)`.
- *Preconditions*: `text` is non-null.
- *Postconditions*: The key is the text before the first equals sign and the value is the text after
  it, which may itself contain equals signs.

**WriteXmp**: Writes the XMP metadata of the document to a file, with `PdfFile.WriteText` (UTF-8 without a byte order
mark, replacing the file in one step).

**Set** and **Remove**: Change or clear one `PdfDocumentInfo` entry. The standard keys map to the
`Title`, `Author`, `Subject`, `Keywords`, `Creator`, `Producer`, `CreationDate`, and
`ModificationDate` properties, and `Trapped` to the `Trapped` property (`ParseTrapped` accepts `True`, `False`, or
`Unknown` in any case and otherwise throws `ArgumentException`; `--remove Trapped` sets it to null); any other key is
stored in or removed from the document information with
`PdfDocumentInfo.SetCustomEntry` as a text entry, and the listing of the custom entries is `GetCustomEntries`.

**ParseDate**: Parses a date with `DateTimeOffset.TryParseExact`, the invariant culture, and an explicit set of ISO 8601
formats: `yyyy-MM-dd`, or `yyyy-MM-ddTHH:mm`, `yyyy-MM-ddTHH:mm:ss`, or `yyyy-MM-ddTHH:mm:ss.FFFFFFF`, each with no zone
(read as UTC), `Z`, or an offset such as `+01:00`. Any other text (for example `12/10/2026`, a space instead of `T`, or
a month name) is rejected, so the result never depends on the current culture.

#### Error Handling

`Run` throws `ArgumentException` for invalid arguments: no input or more than one, `--output`
without a modification, a modification without an output, an output equal to the input, a `--set`
value without a key or an equals sign, a date that is not ISO 8601, and a `Trapped` value that is not `True`, `False`,
or `Unknown`. It throws
`InvalidOperationException` when `--xmp-out` is requested for a document without XMP metadata. It
propagates `InvalidDataException` when a file cannot be read or written as a PDF document, and the
BCL exceptions of reading the `--xmp` file or writing the `--xmp-out` file. `MetadataCommand` does
not catch these exceptions; the caller turns them into an `Error:` message and exit code 1.

#### Dependencies

- **ArgumentReader** — parses the command line and provides the input, option values, and repeated
  values.
- **PdfFile** — validates the output path, opens the input, reads the `--xmp` file, writes the `--xmp-out` file, saves
  the document, and describes the document information, all through the file scope of the context (`Context.Files`,
  FileScope), which also creates the folders of the output files.
- **Context** — receives the printed information and result lines and provides the file scope.
- **PdfKitCore library** — `PdfDocument.Info`, `PdfDocumentInfo`, `PdfDocument.GetXmpMetadata`, and
  `PdfDocument.SetXmpMetadata` read and change the metadata.

#### Callers

- **CommandDispatcher** — dispatches the `metadata` command to `MetadataCommand.Run`.
