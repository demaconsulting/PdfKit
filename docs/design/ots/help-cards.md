## HelpCards

This document describes the integration and usage design for the `HelpCards` OTS software item
(the `DemaConsulting.HelpCards` NuGet package).

### Purpose

HelpCards provides the built-in help of the tool. It turns Markdown help cards embedded in the
tool assembly into a validated catalog, serves `pdfkit help` from that catalog for people
and AI agents, and supplies the test helpers that prove the cards are valid and that their
examples work. Like the other DEMA Consulting tools that this repository uses, it is produced by
another repository and is treated as an OTS item.

### Features Used

- **`HelpSource.FromAssembly`** — exposes the `Help` folder that the package build targets embed
  in the tool assembly.
- **`HelpCli`** and **`HelpCliOptions`** — the command-line helper that answers the `help` command,
  and the pointer sentence (`Footer`) for the usage text. `GetCatalogConfiguration` gives the tests
  the composition that the tool ships.
- **`HelpCatalogBuilder`** — `AddSource`, `TagVocabulary`, and `ExpectedRoots` fix the cards, the
  allowed tags, and the set of topics.
- **`HelpCardValidator`** and **`HelpExampleRunner`** — test helpers that validate the cards and
  run every command example against the built tool.
- **MSBuild targets** shipped in the package — embed `Help/**` as resources of the tool assembly.

### Integration Pattern

`HelpCommand` is the only unit that uses the package in the shipped tool; creating its `HelpSource`
and `HelpCli` performs no I/O and needs no disposal. `Program.Main` calls `HelpCommand.Default.TryRun`
before `Context.Create`, and the package builds the catalog only when the first argument is `help`.

The tool project references the package directly, because only a project with its own package
reference embeds cards; the tool test project receives the test helpers through its project
reference to the tool. The OTS integration tests (`test/OtsSoftwareTests/`) reference the package
directly at the same version and embed their own sample cards. The project files reference the package as a
plain (minimum) version, not an exact pin; upgrading it keeps both references at the same version, re-runs
the help and OTS tests, and needs a review of this design.

The root topic index prints the header `Help topics (pdfkit help <topic>):` followed by one
`id  description` row per root topic, so the help tests assert the header and match each root
topic id at the start of a row, not a `pdfkit help <id>` line.
