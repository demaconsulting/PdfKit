## Program

![PdfKitTool Structure](PdfKitToolView.svg)

### Purpose

`Program` is the entry point and execution orchestrator for the PdfKit Tool. Its single
responsibility is to hand the `help` command to `HelpCommand`, otherwise create a `Context`
from the command-line arguments, dispatch to the appropriate handler (including the PDF command
of the `Commands` subsystem) based on the parsed flags, and return the exit code.

### Data Model

**Version**: `string` (static property) — The tool version read from
`AssemblyInformationalVersionAttribute` on every access, falling back to `AssemblyVersion`, then
`"0.0.0"`. No caching is applied; callers that need the value more than once should store it
locally.

### Key Methods

**Main**: Entry point for the tool process.

- *Parameters*: `string[] args` — command-line arguments from the host environment.
- *Returns*: `int` — exit code; 0 for success, 1 for expected errors; for the `help` command,
  the exit code of `HelpCommand` (see *Help Command* in the system design).
- *Preconditions*: None.
- *Postconditions*: Exit code reflects whether any errors were reported during execution.

First calls `HelpCommand.Default.TryRun(args, out exitCode)`. The `help` command is not an
option, so `Context.Create` would reject it; when the help command answers, `Main` returns its
exit code. Otherwise creates a `Context` using `Context.Create(args)`, calls `Run(context)`,
and returns `context.ExitCode`. Catches any exception for which `IsExpectedError` returns true
— writes `"Error: {message}"` to stderr and returns 1. Catches any other `Exception` — writes
`"Unexpected error: {message}"` to stderr and re-throws so the runtime can record it.

**IsExpectedError**: Classifies an exception that reached `Main`.

- *Parameters*: `Exception ex` — the exception; not null.
- *Returns*: `bool` — true for `ArgumentException`, `InvalidOperationException`, `IOException`
  (and its subclasses, such as `FileNotFoundException`), `UnauthorizedAccessException`,
  `NotSupportedException` (an unsupported path format), `FormatException`, and
  `InvalidDataException`, and `PdfException` (an error the PDF library reports about a file); false otherwise.
- *Preconditions*: None.
- *Postconditions*: None; the method has no side effects.

The listed failures are caused by what the user supplied (arguments, files, or data), so they
are reported as a plain error rather than as a defect. The tool parses no JSON, XML, or
YAML and has no network code; a tool that does adds the parser exceptions it uses and
`HttpRequestException` to this single list.

**Run**: Dispatches execution based on parsed flags.

- *Parameters*: `Context context` — the parsed context.
- *Returns*: `void`.
- *Preconditions*: `context` is not null.
- *Postconditions*: Exactly one handler has been called.

Inspects flags in priority order: (1) if `context.Version` is true, calls
`context.WriteLine(Version)` and returns; (2) if `context.Help` is true, calls `PrintBanner` and
`PrintHelp` and returns; (3) if `context.Validate` is true, calls `PrintBanner` and
`Validation.Run(context)` and returns; (4) if `context.Command` is not null, calls
`CommandDispatcher.Run(context)` and returns; (5) otherwise calls `PrintBanner` and
`RunToolLogic(context)`. The banner is therefore printed for every run except a version query or
a PDF command, so that the output of a command (such as the text of a file) can be piped without
it. `Main` ends up with exit code 1 when the command reports an error through `Context`.

**PrintBanner**: Writes the tool name, version, and copyright line to `context`.

- *Parameters*: `Context context` — output target.
- *Returns*: `void`.

**PrintHelp**: Writes the usage synopsis (the command form, the options-only form, and
`pdfkit help [topic]`), the list of the nine PDF commands with a one-line description each, the
options table, and the exit codes (0 success; 1 error or failed check) to `context`, and ends with
`HelpCommand.Default.Footer`, the pointer to the help command.

- *Parameters*: `Context context` — output target.
- *Returns*: `void`.

**RunToolLogic**: Handles a run without a command; writes `No command was given.` to `context`
followed by a pointer to `--help` for the available commands and options.

- *Parameters*: `Context context` — output target.
- *Returns*: `void`.

### Error Handling

`Main` handles errors at two levels. Expected errors (those for which `IsExpectedError` returns
true: argument, operation, file-system, bad-data, and PDF-library exceptions) are written to stderr as
`"Error: {message}"` and cause exit code 1 without a stack trace. Unexpected errors
(`Exception`) are written to stderr as `"Unexpected error: {message}"` and re-thrown so the
runtime can record them in event logs. A PDF command catches the expected errors of its own work
in `CommandDispatcher.Run` and reports them through `Context.WriteError`, so they follow
`--silent` and `--log`.
`Run`, `PrintBanner`, `PrintHelp`, and `RunToolLogic` do not catch exceptions; all errors
propagate to `Main`.

### Dependencies

- **HelpCommand** — `Program.Main` offers the arguments to `HelpCommand.Default.TryRun` before
  the options are parsed, and `PrintHelp` writes `HelpCommand.Default.Footer`.
- **Context** — `Program` reads parsed flags from `Context` and calls `Context.WriteLine` and
  `Context.WriteError` for all output.
- **Validation** — `Program.Run` calls `Validation.Run(context)` when the `--validate` flag is
  set.
- **CommandDispatcher** — `Program.Run` calls `CommandDispatcher.Run(context)` when the context
  names a PDF command (see *Commands*).

### Callers

N/A - entry point, called by the host environment.
