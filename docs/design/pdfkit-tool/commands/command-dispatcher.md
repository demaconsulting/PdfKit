### CommandDispatcher

![Commands Structure](CommandsView.svg)

#### Purpose

`CommandDispatcher` dispatches the PDF command named on the command line to the unit that implements
it, and reports an expected failure of a command through the context so that the output options and
exit code apply the same way for every command.

#### Data Model

`CommandDispatcher` holds no instance state. The class is `internal static`.

- **Commands**: array of `(string Name, Action<Context, IReadOnlyList<string>> Run)` — the commands by
  name, in the order `info`, `text`, `structure`, `merge`, `pages`, `metadata`, `decrypt`, `verify`,
  `check-ua`, `check-pdfa`. Each entry takes its name and `Run` method from the command unit.
- **CommandNames**: `IReadOnlyList<string>` — the names of the commands in that order.

#### Key Methods

**Run**: Runs the command that the context names.

- *Parameters*: `Context context` — the context with the command name and its arguments.
- *Returns*: `void`.
- *Preconditions*: `context` is not null and `context.Command` is not null.
- *Postconditions*: The command has run, or its expected failure has been written as an error through
  `context.WriteError`, which sets the exit code to 1.

Steps: (1) reject a null context and a context without a command; (1a) set `Console.OutputEncoding` to UTF-8 without a
byte order mark (ignoring an `IOException` from a host without a console), so document text is shown correctly on a
Windows console and in redirected output; (2) find the command by name, and throw an `ArgumentException` listing the
command names when there is none; (3) call the command with `context.CommandArguments`; (4) catch an exception for which
`Program.IsExpectedError` is true and write `Error: {message}` through `context.WriteError`. Any other exception
propagates.

#### Error Handling

`Run` throws `ArgumentNullException` for a null context and `InvalidOperationException` when the
context names no command; both are errors of the caller. An unknown command is reported as
`Error: Unknown command '{name}'; the commands are {list}`. Expected failures of a command
(`ArgumentException`, `InvalidOperationException`, `IOException`, `UnauthorizedAccessException`,
`NotSupportedException`, `FormatException`, `InvalidDataException`, and `PdfException`) are written
through `Context.WriteError`, so `--silent` and `--log` apply and the exit code is 1.

#### Dependencies

- **Context** (Cli) — the source of the command name and arguments, and the channel for errors.
- **Program** (Program) — `Program.IsExpectedError` decides which exceptions are expected failures.
- **InfoCommand**, **TextCommand**, **StructureCommand**, **MergeCommand**, **PagesCommand**, **MetadataCommand**,
  **DecryptCommand**, **VerifyCommand**, **CheckUaCommand**, and **CheckPdfACommand** — the commands that are
  dispatched.

#### Callers

- **Program** — calls `CommandDispatcher.Run` when the context names a command.
