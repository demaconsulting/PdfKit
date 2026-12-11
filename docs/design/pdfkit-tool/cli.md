## Cli

![Cli Structure](CliView.svg)

### Overview

The `Cli` subsystem is the boundary between the host environment's command-line invocation and
the tool's internal logic. It owns argument parsing, output channel management, and exit-code
tracking. All other subsystems receive a `Context` object from this subsystem to read parsed
flags and write output. It also answers the built-in `help` command. The `Cli` subsystem
contains three units: `Context`, `FileScopeGaps`, and `HelpCommand`.

### Interfaces

**Context.Create**: Factory method that constructs a `Context` from a command-line argument array.

- *Type*: In-process .NET static method.
- *Role*: Provider.
- *Contract*: Parses `string[] args` into flag properties and opens the log file if `--log` is
  present, creating the folder of the log file when it does not exist; an existing log file is overwritten and is kept
  when the new one cannot be opened. Returns a fully
  initialized `Context`. Accepts `--result` as a legacy alias for `--results`. The first argument
  that is not an option is the PDF command (`Context.Command`); the arguments after it, other than
  the global options, are `Context.CommandArguments`, which the `Commands` subsystem validates.
- *Constraints*: Throws `ArgumentException` for unknown options before the command and for
  malformed arguments; throws
  `InvalidOperationException` when the folder of the log file cannot be created or the log file
  cannot be opened.

**Context.WriteLine**: Writes a message to stdout and to the log file.

- *Type*: In-process .NET instance method.
- *Role*: Provider.
- *Contract*: Writes `message` to `Console.Out` and to the log file if one is open. Stdout
  output is suppressed when `Silent` is true; the log file always receives the message.
- *Constraints*: None.

**Context.WriteError**: Writes an error message and sets the error exit code.

- *Type*: In-process .NET instance method.
- *Role*: Provider.
- *Contract*: Sets `_hasErrors` to true, writes `message` in red to `Console.Error`, and writes
  to the log file if one is open. Stderr output is suppressed when `Silent` is true, but
  `ExitCode` is set to 1 regardless.
- *Constraints*: Once set, `ExitCode` cannot return to 0 within the same invocation.

**Context.ExitCode**: Derived property returning 0 or 1.

- *Type*: In-process .NET property.
- *Role*: Provider.
- *Contract*: Returns 1 if `WriteError` has been called at least once; returns 0 otherwise.
- *Constraints*: Read-only.

**Context.Dispose**: Releases the log file `StreamWriter` and the file scope.

- *Type*: In-process .NET method (`IDisposable`).
- *Role*: Provider.
- *Contract*: Disposes `_logWriter` and sets it to null; flushes any buffered content. Callers
  must use a `using` statement to guarantee disposal.
- *Constraints*: Safe to call multiple times (idempotent after first call).

**HelpCommand.TryRun**: Answers the `help` command from the built-in help cards.

- *Type*: In-process .NET instance method (on the shared `HelpCommand.Default` instance).
- *Role*: Provider.
- *Contract*: Returns `false`, writing nothing, when the first argument is not `help`. Otherwise
  writes the answer to the console, returns `true`, and sets the exit code (see *Help Command* in
  the system design).
- *Constraints*: Does not throw for user input; does not use `Context`.

**HelpCommand.Footer**: The sentence that points a reader of the usage text to the help command.

- *Type*: In-process .NET property.
- *Role*: Provider.
- *Contract*: Returns the one-line pointer that HelpCards supplies.
- *Constraints*: Reading it never builds the help catalog.

### Design

The `Cli` subsystem has no subsystem-level code of its own; its behavior is provided by the
`Context` and `HelpCommand` units, which do not call each other. `Program.Main` offers the
arguments to `HelpCommand.TryRun` first. When the help command answers, the invocation ends
with its exit code and no `Context` is created. Otherwise `Program` creates a `Context` and
passes it to all other units that produce output.

`HelpCommand` writes its answers to the console itself. It is the one exception to `Context`
owning all output, because the `help` command is answered before a `Context` exists.

The subsystem depends on the Shared Package FileScope (see *FileScope*, the Shared Package integration design):
`Context` owns the file scope of the run and opens the log file through `FileScopeGaps`, which resolves the path with
the scope and creates the folder of the log file. `FileScopeGaps` is the one unit that uses the System.IO types banned
by `BannedSymbols.txt` (a streaming atomic writer, an overwrite stream for the log, and a scratch folder with tree
deletion, none of which FileScope offers yet); `Context`, `PdfFile`, and `Validation` call it, and it calls nothing of
the tool.
Otherwise `Context` uses only .NET BCL types (`Console`, `StreamWriter`); `HelpCommand` uses
the HelpCards OTS library and reads the tool version from `Program.Version`.

`Context` only parses the command name and its arguments; it does not know the commands. The
global options (`--silent`, `--log`, and the others) are accepted before and after the command and
are never command arguments, so a command's output follows `--silent` and `--log` like any other
output. `Program` runs the command through the `Commands` subsystem with this `Context`.

Error handling flows from `Context.Create` to `Program.Main`: argument parsing errors propagate
as `ArgumentException`; log-file errors propagate as `InvalidOperationException`. Both are
caught and handled in `Program.Main`, which writes the error to stderr and returns exit code 1.

When `--log` is active, `Context` holds an open `StreamWriter` for the duration of the
invocation. The `Program.Main` call site wraps the `Context` in a `using` statement to ensure
the file handle is released and buffered content is flushed on exit.
