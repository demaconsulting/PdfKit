### CommandDispatcher

#### Verification Approach

`CommandDispatcher` is verified with unit tests defined in `CommandDispatcherTests.cs`. Each test
creates a `Context` with `--silent` and `--log` so that the output is written to a log file in a
temporary folder, runs the dispatcher, and asserts on the log content and the exit code. The commands
run for real against PDF files that the tests generate, so no mocking or test doubles are required. The
temporary folder is created with a unique name and deleted afterward.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- A known command runs and its output reaches the log with exit code 0.
- An unknown command is reported as an error that names the command and lists the commands, with exit
  code 1.
- An expected failure of a command, including an unsupported option, is written as `Error: {message}`
  through the context with exit code 1.
- A context without a command causes `InvalidOperationException`.
- The command names are the ten commands in the documented order.

#### Test Scenarios

**CommandDispatcher_Run_KnownCommand_RunsIt**: The `info` command is dispatched for a two-page
document; the exit code is 0 and the log contains `Pages: 2`. This scenario is tested by
`CommandDispatcher_Run_KnownCommand_RunsIt`.

**CommandDispatcher_Run_Command_SetsConsoleOutputEncodingToUtf8**: A command is dispatched; afterwards the console
output encoding is UTF-8 without a byte order mark. The original encoding is restored by the test. This scenario is
tested by `CommandDispatcher_Run_Command_SetsConsoleOutputEncodingToUtf8`.

**CommandDispatcher_Run_UnknownCommand_WritesErrorWithCommandList**: The command `bogus` is
dispatched; the exit code is 1 and the log contains `Error: Unknown command 'bogus'` and the
command list, including `check-ua`. This scenario is tested by
`CommandDispatcher_Run_UnknownCommand_WritesErrorWithCommandList`.

**CommandDispatcher_Run_ExpectedFailure_WritesErrorLine**: The `info` command is dispatched for a file
that does not exist; the exit code is 1 and the log contains `Error: File not found`. This scenario is
tested by `CommandDispatcher_Run_ExpectedFailure_WritesErrorLine`.

**CommandDispatcher_Run_UnsupportedCommandOption_WritesErrorLine**: The `info` command is dispatched
with `--bogus`; the exit code is 1 and the log contains `Error: Unsupported option '--bogus' for
command 'info'`. This scenario is tested by
`CommandDispatcher_Run_UnsupportedCommandOption_WritesErrorLine`.

**CommandDispatcher_Run_NoCommand_ThrowsInvalidOperationException**: A context without a command is
dispatched; an `InvalidOperationException` is thrown. This scenario is tested by
`CommandDispatcher_Run_NoCommand_ThrowsInvalidOperationException`.

**CommandDispatcher_CommandNames_Listed_AreTheTenCommands**: The command names are read; they are
`info`, `text`, `structure`, `merge`, `pages`, `metadata`, `decrypt`, `verify`, `check-ua`, and `check-pdfa`, in that
order. This scenario is tested by `CommandDispatcher_CommandNames_Listed_AreTheTenCommands`.
