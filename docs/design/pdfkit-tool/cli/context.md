### Context

![Cli Structure](CliView.svg)

#### Purpose

`Context` handles command-line argument parsing and program output for one tool invocation. Its
single responsibility is to parse the argument list, expose the parsed flags as read-only
properties, own the two output channels (console and log file), and derive the exit code from
whether any errors were reported.

#### Data Model

**_logWriter**: `StreamWriter?` — Log file writer; `null` when logging is not active.

**Files**: `Scope` — The FileScope scope through which the run reads its inputs and writes its outputs: a trusted
scope (`Scope.Trusted()`: links are followed, no roots are enforced, which is how the tool behaves for the person who
runs it) whose base folder is the working directory at the time the context was created. Every relative path of the
command line is resolved against that folder. The context owns the scope and disposes it.

**_hasErrors**: `bool` — Set to `true` on the first `WriteError` call; once set, cannot return
to `false` within the same invocation.

**Version**: `bool` — `true` when `-v` or `--version` was present in the argument list.

**Help**: `bool` — `true` when `-?`, `-h`, or `--help` was present in the argument list.

**Silent**: `bool` — `true` when `--silent` was present in the argument list.

**Validate**: `bool` — `true` when `--validate` was present in the argument list.

**ResultsFile**: `string?` — Path supplied after `--results` or `--result`, or `null` if
neither flag was present.

**HeadingDepth**: `int` — Heading depth for markdown output; valid range 1–6, default 1;
supplied via `--depth`.

**Command**: `string?` — Name of the PDF command, the first argument that is not an option; `null`
when no command was given.

**CommandArguments**: `IReadOnlyList<string>` — The arguments after the command name, in order,
other than the global options; empty when there is no command.

**ExitCode**: `int` (derived) — Returns 1 if `_hasErrors` is true; returns 0 otherwise.

#### Key Methods

**Create**: Factory method that parses arguments and returns a fully initialized `Context`.

- *Parameters*: `string[] args` — raw command-line argument array.
- *Returns*: `Context` — a new instance with all flags set.
- *Preconditions*: `args` is not null.
- *Postconditions*: All flag properties reflect the parsed argument state; the log file is open
  if `--log` was supplied.

Delegates to the private `ArgumentParser` helper to parse flags, then opens the log file by calling `OpenLogFile` if
`--log` was present. `OpenLogFile` opens the log with `Scope.CreateOrReplace` (FileScope feature FS-FEAT-027): the file
scope resolves the path, creates the missing folder, and replaces an existing log with a new, empty file when the stream
is opened. The old log is therefore replaced, not appended to, and only when the new one opens, so a log that cannot be
opened, for example because the folder is read-only or, on Windows, another process holds the previous log open, keeps
the previous one. A link or hard link at the path is replaced as a name and never written through, so the file it points
to is not changed. The log is also held to the rule that the tool never overwrites an input: before opening it, `Create`
checks the log path against every argument that follows the command name (and against the `--results` file) with
`PdfFile.NamesSameFile`, the same file-identity rule as `PdfFile.RequireOutput` (real paths, so links, junctions, and
other spellings, and the identity of hard links), and also against the text before a trailing page range such as
`report.pdf:1-3`. It cannot rely on what a command declares, because the log is created before the command parses its
arguments. An argument that is not a path names no file and is skipped (a malformed path raises `PathException`, which
is treated as naming no file). When a candidate is the log, `Create` throws `ArgumentException` ("The log file '{log}'
is the file '{argument}' that the command uses; choose a different log file") without creating or replacing anything.
The stream is wrapped in a `StreamWriter` (UTF-8 without a byte order mark, `AutoFlush`), so that every entry written
before a crash survives; the tool needs no stream of its own and no suppression of the banned-API rule. On Windows the
open log cannot be read by another process that does not share delete access, because the handle holds delete access (a
known platform note of FileScope); the tool reads the log only after it was closed. Throws `ArgumentException` for
unknown options before the command and for malformed arguments; throws `InvalidOperationException` if the folder cannot
be created or the log file cannot be opened. When opening the log file fails, `Create` disposes the context, so the
scope is not leaked.

**WriteLine**: Writes a message to standard output and to the log file.

- *Parameters*: `string message` — the message to write.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: Message is on stdout (unless `Silent`) and in the log file (if open).

**WriteError**: Writes an error message, sets the error state, and records to the log file.

- *Parameters*: `string message` — the error message.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: `_hasErrors` is true; message is on stderr in red (unless `Silent`) and in
  the log file (if open).

**WriteWarning**: Writes a warning message to standard error and the log file without setting the error state.

- *Parameters*: `string message` — the warning message.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: `_hasErrors` and `ExitCode` are unchanged; message is on stderr in yellow (unless `Silent`, and
  never on stdout) and in the log file (if open). It is meant for diagnostics about the input that do not stop the
  command, such as the extraction issues `TextCommand` reports with `--show-issues`.

**Dispose**: Disposes the log file writer and the file scope.

- *Parameters*: None.
- *Returns*: `void`.
- *Preconditions*: None.
- *Postconditions*: `_logWriter` is disposed and set to null; any buffered log content is
  flushed; the scope is released.

**Command parsing**: The parser tries each argument against the known global options first.
Anything else goes to `ParseOther`: when no command has been seen and the argument does not start
with `-`, it is the command name; once a command is known, every other argument (including an
option the parser does not know) is appended to `CommandArguments` in order; an unknown option
before any command is an error. Global options therefore work before and after the command and
never reach `CommandArguments`, while the command validates its own arguments.

#### Error Handling

`Create` throws `ArgumentException` for any unrecognized option before the command
("Unsupported argument '{arg}'"; an unrecognized option after the command is left to the command)
or missing required value ("{option} requires {description}"). A token that is one of the
tool's own option names (an exact match against the parser's list of known options) is treated
as a missing value, so `--log --silent` is an error rather than a log file named `--silent`;
any other value, including one that starts with `-`, is accepted. The exception is created
without a parameter name, so its message is exactly the text above with no
`(Parameter 'args')` suffix. It throws `InvalidOperationException`
("Failed to open log file '{path}': {detail}") when the folder of the `--log` file cannot be
created or the file cannot be opened; a malformed path (for example with a NUL character) raises FileScope's
`PathException`, an `ArgumentException`, which is wrapped in the same way, as are access and file-system failures. Both
exceptions propagate to `Program.Main`.

`WriteLine`, `WriteWarning`, and `WriteError` do not throw; they write to whichever output channels are
available.

`Dispose` does not throw; any disposal errors are silently ignored.

#### Dependencies

- **FileScope** (Shared Package) — `Scope.Trusted()` creates the scope, and `Scope.CreateOrReplace` opens the log.
- **.NET BCL** — `Console`, `StreamWriter`, and `UTF8Encoding`.

#### Callers

- **Program** — creates `Context` via `Context.Create`, reads `Command`, and calls `WriteLine`
  and `WriteError`.
- **CommandDispatcher** and the command units — read `Command` and `CommandArguments`, pass `Files` to `PdfFile`, and
  call `WriteLine`, `WriteWarning`, and `WriteError`.
- **Validation** — receives `Context` from `Program`, calls `WriteLine` and `WriteError`, and writes the results file
  through `Files`.
