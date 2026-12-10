### StructureCommand

#### Purpose

`StructureCommand` implements the `structure` command. Its responsibility is to print the tag tree
of a tagged PDF file as an indented dump followed by a summary of the artifacts, and to report a
document without a tag tree with a message.

#### Data Model

`StructureCommand` holds no instance state. The class is `internal static` with the following
members:

- `Name` — the public constant `"structure"`, the command name as the user types it.
- `SnippetLength` — the private constant `60`, the longest text snippet printed, in characters.
- `ValueOptions` — the private array `["--password"]`. The command has no flag options.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — the context for output; `IReadOnlyList<string> args` — the
  arguments that follow the command name.
- *Returns*: `void`.
- *Preconditions*: `context` is non-null.
- *Postconditions*: The tree and the artifacts summary, or the not-tagged message, have been
  written through `Context.WriteLine`; the file is unchanged.

Steps: (1) parse the arguments with `ArgumentReader.Parse` and take the single input path with
`RequireSingleInput`; (2) open the document with `PdfFile.Open` and the `--password` value; (3)
read the structure with `PdfLogicalStructure.Read` (PdfKitCore); (4) when the document is not
tagged, write `The document is not tagged: it has no structure tree.` and return, so the exit code
stays 0; (5) otherwise write the `Tagged: yes (structure usable: ..., N elements)` line and the
`Structure:` heading, write each top-level element with `WriteElement`, and then call
`WriteArtifacts`.

**WriteElement**: Writes one element line and then its children recursively. The line is indented
by two spaces per depth level plus two, and has the structure type, `->` and the role-mapped
standard type when it differs from the type, the `Lang`, `Alt`, and `ActualText` attributes when
present, and a quoted snippet of the text the element holds directly. Text of child elements is
shown on their own lines.

**AppendAttribute** and **Snippet**: A snippet collapses white space and is cut to
`SnippetLength` characters, with `...` appended when it was shortened. Attributes are written as
` [Name="value"]` with the same shortening.

**WriteArtifacts**: Counts the artifacts of all pages grouped by type and subtype (`Type/Subtype`), sorted by name with
an ordinal comparison, and writes `Artifacts: none` or `Artifacts: N` followed by one indented line per group. When
letters or images lie outside the structure, it adds a `Content outside the structure: N letters, M images` line.

#### Error Handling

`Run` throws `ArgumentNullException` for a null context and `ArgumentException` for invalid
arguments (from `ArgumentReader`). A missing file surfaces as `FileNotFoundException` and a file
that cannot be read as a PDF document as `InvalidDataException`, both from `PdfFile.Open`. The
command does not catch these; `CommandDispatcher` and `Program` turn them into an `Error:` message
and exit code 1. A document without a tag tree is not an error.

#### Dependencies

- **ArgumentReader** — parses the arguments and supplies the input path and option values.
- **PdfFile** — opens the document.
- **Context** — receives every output line through `WriteLine`.
- **PdfKitCore** — `PdfDocument`, `PdfLogicalStructure`, `PdfLogicalElement`, and the logical
  content and artifact types.
- **.NET BCL** — `StringBuilder` and `System.Linq`.

#### Callers

- **CommandDispatcher** — calls `StructureCommand.Run` when the command name is `structure`.
