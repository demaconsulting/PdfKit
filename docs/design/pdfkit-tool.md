# PdfKitTool

![PdfKitTool Structure](PdfKitToolView.svg)

## Architecture

The PdfKit Tool is the `pdfkit` command-line application built on .NET, the companion of the
PdfKitCore, PdfKitLayout, and PdfKitSigning libraries. It provides the PDF commands `info`, `text`, `structure`,
`merge`, `pages`, `metadata`, `decrypt`, `verify`, and `check-ua`, the standard options, self-validation, and built-in
help. It is structured as one system containing one top-level unit (`Program`) and four subsystems (`Cli`,
`Commands`, `SelfTest`, `Utilities`):

```mermaid
flowchart TD
    Program
    subgraph Cli
        Context
        HelpCommand
    end
    subgraph Commands
        CommandDispatcher
        ArgumentReader
        PageRangeParser
        PdfFile
        InfoCommand
        TextCommand
        StructureCommand
        MergeCommand
        PagesCommand
        MetadataCommand
        DecryptCommand
        VerifyCommand
        CheckUaCommand
    end
    subgraph SelfTest
        Validation
    end
    subgraph Utilities
        PathHelpers
    end
    Program --> HelpCommand
    Program --> Context
    Program --> CommandDispatcher
    Program --> Validation
    Validation --> Program
    Validation --> PathHelpers
    Context --> PathHelpers
    CommandDispatcher --> InfoCommand
    CommandDispatcher --> TextCommand
    CommandDispatcher --> StructureCommand
    CommandDispatcher --> MergeCommand
    CommandDispatcher --> PagesCommand
    CommandDispatcher --> MetadataCommand
    CommandDispatcher --> DecryptCommand
    CommandDispatcher --> VerifyCommand
    CommandDispatcher --> CheckUaCommand
    InfoCommand --> PdfFile
    TextCommand --> PdfFile
    StructureCommand --> PdfFile
    MergeCommand --> PdfFile
    PagesCommand --> PdfFile
    MetadataCommand --> PdfFile
    DecryptCommand --> PdfFile
    VerifyCommand --> PdfFile
    CheckUaCommand --> PdfFile
    PdfFile --> PathHelpers
```

`Program` is the entry point. It first offers the arguments to `HelpCommand`, which answers the
`help` command from the built-in help cards; otherwise it creates a `Context` from the `Cli`
subsystem, dispatches to `Validation` when `--validate` is passed, to `CommandDispatcher` when the context names a
PDF command, and returns the exit code from `Context`. `CommandDispatcher` runs the command unit; each command reads
its arguments with `ArgumentReader`, opens and saves files through `PdfFile`, parses page ranges with
`PageRangeParser`, and calls the public API of the PdfKit libraries for the PDF work. `Validation` calls
`Program.Run` recursively to exercise the tool during self-testing (including every command), and uses `PathHelpers`
to construct safe temporary file paths. `Context`, `Validation`, and `PdfFile` use `PathHelpers` to create the
folder of an output file before writing it. For readability the diagram omits the uses of `ArgumentReader`,
`PageRangeParser`, and `Context` by the command units.

## External Interfaces

**Command-Line Interface**: The primary input interface for tool invocation.

- *Type*: CLI.
- *Role*: Consumer (the host environment invokes the system with command-line arguments).
- *Contract*: Accepts the `help` command as the first argument (see Help Command below), a PDF command
  (`info`, `text`, `structure`, `merge`, `pages`, `metadata`, `decrypt`, `verify`, or `check-ua`: the first argument
  that is not an option) with the arguments listed in the Commands design, or the
  arguments `-v`/`--version`, `-?`/`-h`/`--help`, `--silent`, `--validate`,
  `--results <file>`, `--result <file>` (legacy alias for `--results`), `--depth <n>`, and
  `--log <file>`; the global options are accepted before and after a command. Returns exit code 0 for success and 1
  for failures, including a `verify` or `check-ua` check that did not pass.
- *Constraints*: Unknown arguments before a command cause exit code 1 and an error message on stderr; an unknown
  option after a command is rejected by the command in the same way.
  *Error reporting and `--silent`/`--log`*: argument errors, and a log file that cannot be
  opened, are found while the `Context` is being created, before `--silent` and `--log` take
  effect, so they are always printed to stderr and never logged. Every error found after that
  (including every failure of a PDF command) is reported through `Context.WriteError`: `--silent` hides it from the
  console, `--log` records it, and the exit code is 1 either way. An exception that escapes to `Program.Main` is
  printed to stderr like an argument error.

**Help Command**: Built-in help, answered from help cards embedded in the tool assembly.

- *Type*: CLI.
- *Role*: Provider.
- *Contract*: `pdfkit help` prints the topic index and `pdfkit help <topic>` prints a
  topic card with its examples; HelpCards adds `--example`, `--search`, and `--json`. Returns exit
  code 0 for success, 2 for a wrong help argument or an unknown topic, and 70 for a defective card
  catalog.
- *Constraints*: `help` must be the first argument. It is answered before the options are parsed,
  so `--silent` and `--log` do not apply and no banner is printed.

**Standard Output**: Normal program output written to `Console.Out`.

- *Type*: Standard I/O.
- *Role*: Provider.
- *Contract*: Writes version, banner, help text, validation summary, the report of a PDF command, or the "no
  command" message depending on the flags provided. A PDF command prints no banner, so its output can be piped.
  Suppressed when `--silent` is active; the log file still receives all output.
- *Constraints*: Human-readable text; no machine-parseable format contract. The `text` command writes Unicode text; the
  dispatcher sets the console output encoding to UTF-8 without a byte order mark before a command runs, so it also
  shows\n correctly on a Windows console. The `--log` file is always UTF-8.

**Standard Error**: Error message output written to `Console.Error`.

- *Type*: Standard I/O.
- *Role*: Provider.
- *Contract*: Writes error messages in red when a failure occurs. Errors reported through the
  context are suppressed when `--silent` is active, but the exit code is still set to 1;
  argument errors are always written (see *Error reporting* under Command-Line Interface).
- *Constraints*: Color output requires a terminal that supports `ConsoleColor`.

**Log File**: Optional persistent output file.

- *Type*: File.
- *Role*: Provider.
- *Contract*: When `--log <file>` is supplied, all `Context.WriteLine` and `Context.WriteError`
  output is written to the file regardless of `--silent`. The file is truncated at open, and its
  folder is created when it does not exist.
- *Constraints*: The path must be writable; failure to create the folder or open the file raises
  an `InvalidOperationException` and causes exit code 1.

**Results File**: Optional self-validation results file.

- *Type*: File.
- *Role*: Provider.
- *Contract*: When `--results <file>` is supplied alongside `--validate`, self-validation results
  are serialized to the file. Extension `.trx` selects MSTest TRX format; `.xml` selects JUnit
  XML format. The folder of the file is created when it does not exist.
- *Constraints*: Any other extension causes an error message and exit code 1; no file is written.
  A folder that cannot be created, or a file that cannot be written, is reported through
  `Context.WriteError` and causes exit code 1.

**PDF Files**: The input and output files of the PDF commands.

- *Type*: File.
- *Role*: Consumer (input) and Provider (output).
- *Contract*: Every command reads the PDF file that it is given (with `--password` for an encrypted file). A command
  that writes a PDF file (`merge`, `pages`, `metadata`, `decrypt`) takes `-o <file>`, creates its folder when it does
  not exist, and replaces an existing file. `metadata` also reads an XMP file (`--xmp`) and writes one
  (`--xmp-out`), and `verify` reads certificate files (`--trust`).
- *Constraints*: A command never overwrites its input: an output that is the same file as an input (also through a
  symbolic link) is an error (exit code 1), checked by full path (ignoring case on Windows and macOS). A missing file, a
  file that is not a readable PDF document, and a missing or wrong password are errors with exit code 1.

## Dependencies

- **PdfKitCore**: the tool project references the `DemaConsulting.PdfKit.Core` project (the SysML2 model has the
  dependency). The Commands units use its public API: `PdfDocument` (open, save with `RemoveEncryption`,
  `ImportPages`, `RemovePage`, `Info`, XMP methods), `PdfPage`, `PdfLogicalStructure`, `PdfStructureTree`,
  `PdfTextExtractor`, and `PdfUaChecker`.
- **PdfKitLayout**: the tool project references the `DemaConsulting.PdfKit.Layout` project; `text` uses
  `PdfLayoutAnalyzer` for reading-order text.
- **PdfKitSigning**: the tool project references the `DemaConsulting.PdfKit.Signing` project; `verify` and `info` use
  `PdfSignatureVerifier`, and the self-validation uses `PdfDocumentSigner` to create a signed test document. Its
  runtime OTS dependency `System.Security.Cryptography.Pkcs` (see *CryptographyPkcs*, the OTS integration design)
  is not part of the shared framework, so it is copied with the tool into the tool package.
- **PdfKitCore, PdfKitLayout, and PdfKitSigning are built with the tool and ship inside the tool package**; they
  are sibling systems of this repository, not OTS items.
- **DemaConsulting.TestResults**: provides `TestResults`, `TestResult`, and `TestOutcome` for
  accumulating self-validation results, and `TrxSerializer` and `JUnitSerializer`
  (`DemaConsulting.TestResults.IO`) for writing results files (see *TestResults*, the OTS
  integration design).
- **DemaConsulting.HelpCards**: loads, validates, and serves the built-in help cards for the
  `help` command (see *HelpCards*, the OTS integration design).

## Risk Control Measures

N/A - not a safety-classified software item.

## Data Flow

1. The host environment starts the tool process and passes command-line arguments to
   `Program.Main`.
2. `Program.Main` offers the arguments to `HelpCommand.TryRun`. When the first argument is
   `help`, the help command builds the card catalog, writes its answer to the console, and
   `Program.Main` returns its exit code. Any other first argument returns at once without
   building the catalog.
3. `Program.Main` calls `Context.Create(args)`, which parses the arguments and opens the log
   file if `--log` was specified. An `ArgumentException` or `InvalidOperationException` at
   this point is caught, written to stderr, and causes exit code 1.
4. `Program.Run(context)` inspects the parsed flags and dispatches to one handler:
   - `--version` flag → `context.WriteLine(Version)`, then return.
   - `--help` flag → `PrintBanner`, then `PrintHelp(context)`, which lists the commands, options, and exit codes
     and ends with the pointer to the help command, then return.
   - `--validate` flag → `PrintBanner`, then `Validation.Run(context)`.
   - A command named in the context → `CommandDispatcher.Run(context)`, with no banner. The dispatcher finds the
     command unit and runs it; the unit reads its arguments with `ArgumentReader`, opens its input with
     `PdfFile.Open`, calls the PdfKit libraries, writes its report through `context.WriteLine`, and, when it writes a
     PDF file, saves it through `PdfFile.Save` after `PdfFile.RequireOutput` checked the output path. An expected
     failure is caught by the dispatcher and written with `context.WriteError` as `Error: {message}`.
   - No flags and no command → `PrintBanner`, then `RunToolLogic(context)`, which reports that no command was
     given and points to `--help`.
5. `Program.Main` returns `context.ExitCode` (0 if no errors were reported, 1 otherwise). An
   expected failure that escapes to `Program.Main` (an argument, operation, file-system, or
   bad-data exception) is written to stderr as `Error: {message}` and causes exit code 1; any
   other exception is written as `Unexpected error: {message}` and re-thrown.

## Design Constraints

- Platform: multi-targets net10.0 and net11.0 framework compatibility specifications on Windows, Linux, and macOS.
- Threading: single-threaded console application; no shared mutable state between invocations.
- Immutability: `Context` properties are set once at construction via `init` accessors and are
  read-only thereafter.
- Resource lifecycle: `Context` implements `IDisposable`; callers must dispose it to flush and
  close any open log file handle.
- Path safety: fixed, known-relative path pieces are joined with `Path.Join` (never `Path.Combine`), and a
  caller-supplied path component joined under a base directory is validated by `PathHelpers.SafePathCombine`.
- Output folders: every output file path is passed to `PathHelpers.CreateParentDirectory`
  before the file is written, so a missing folder is created the same way for every output. Each
  caller reports the failures of that call and of the write (`IOException`,
  `UnauthorizedAccessException`, `NotSupportedException`, and `ArgumentException` for a malformed
  path, such as one with a NUL character) as an expected `Error:` with exit code 1.
- Thin command layer: the Commands subsystem contains no PDF logic; a command that needs a capability that a
  PdfKit library lacks is reported as a library gap instead of being implemented in the tool.
- Input protection: no command overwrites an input file; every command that writes a PDF file requires an
  output that differs from its inputs.
