### HelpCommand

#### Verification Approach

`HelpCommand` is verified with unit tests defined in `HelpCommandTests.cs`. Each test creates a
help command with `HelpCommand.Create`, which writes to in-memory writers instead of the console.
No mocking is applied: the tests use the real help cards embedded in the tool assembly and the
real HelpCards library, a documented dependency of the unit.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The help verb prints the topic index.
- The shipped catalog passes validation with warnings treated as errors.
- The shipped catalog has a card for every PDF command, the `commands` overview, and `page-ranges`.
- Every card prints in lines of at most 120 characters.

#### Test Scenarios

**HelpCommand_TryRun_HelpVerb_PrintsTopicIndexAndReturnsZero**: `TryRun` is called with
`["help"]`; it answers with exit code 0 and the output has the `Help topics (pdfkit help <topic>):`
header followed by an `id  description` row for every root topic.
This scenario is tested by `HelpCommand_TryRun_HelpVerb_PrintsTopicIndexAndReturnsZero`.

**HelpCommand_CreateOptions_ShippedCatalog_PassesValidation**: The catalog configuration from
`CreateOptions` is validated with warnings treated as errors; no defect is reported, which proves
that the root cards are exactly `RootCardIds`, that every card carries one purpose tag, and that
every command example parses as a command line of the tool. This scenario is tested by
`HelpCommand_CreateOptions_ShippedCatalog_PassesValidation`.

**HelpCommand_CreateOptions_ShippedCatalog_HasCardForEveryCommand**: The card ids of the shipped
catalog are read; every name in `CommandDispatcher.CommandNames`, `commands`, and `page-ranges`
is among them. This scenario is tested by
`HelpCommand_CreateOptions_ShippedCatalog_HasCardForEveryCommand`.

**HelpCommand_RunExamples_ShippedCatalog_EveryCommandExampleGivesStatedResult**: Every command example of the shipped
catalog (the `kind: command` examples of the command cards, the overview, the page-range syntax, and the other cards)
is run in process through `Program.Main` in a scratch folder that holds a generated three-page `sample.pdf`, with the
console captured; the exit code of each equals the `exit` its card states (0 when none) and its output contains the
`expect` fragment. This scenario is tested by `HelpCommand_RunExamples_ShippedCatalog_EveryCommandExampleGivesStatedResult`;
the same examples are also run against the built tool by the system test
`PdfKitTool_HelpExamples_AllCommandExamples_GiveStatedResults`.

**HelpCommand_TryRun_EveryCard_FitsMaximumLineWidth**: Every card of the shipped catalog is
printed with its links and tokens expanded and a fixed, long prerelease version in place of the
build's version; each exits with code 0 and has no line longer than 120 characters. This scenario
is tested by `HelpCommand_TryRun_EveryCard_FitsMaximumLineWidth`.
