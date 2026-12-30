## HelpCards Verification

This document provides the verification evidence for the HelpCards OTS software item.
Requirements for this OTS item are defined in the HelpCards OTS Software Requirements document.

### Required Functionality

HelpCards (`PdfKit-OTS-HelpCards-Cli` and `PdfKit-OTS-HelpCards-Testing`) shall answer the
help command of the tool from the cards embedded in the tool assembly, and report card defects and
example results to the tests of the tool.

### Verification Approach

HelpCards is a runtime library with no self-validation mode, so it is verified by integration tests
in `test/OtsSoftwareTests/HelpCardsTests.cs`, the repository-level project for runtime OTS evidence.
The project references the package directly, at the version that the tool references, and not through
the tool, so the evidence stays separate from the tests of PdfKitTool. The package build targets
embed a small set of sample cards (`test/OtsSoftwareTests/Help/`) in the test assembly, and the
tests compose them with the same options that the tool uses: a tool name and version, a closed tag
vocabulary, expected root topics, usage lines, and an index preamble. The package is not mocked.

The tests of PdfKitTool separately verify that the tool answers `pdfkit help` from its own cards
and that those cards are valid; they are evidence for the PdfKitTool requirements, not for this
item.

### Test Scenarios

**Help Command**: The help verb is answered from the cards embedded in the assembly with exit
code 0, and its topic index prints the `Help topics (sample help <topic>):` header with an
`id  description` row for every root topic; a topic prints its card with the tool-name token
expanded; an unknown topic is answered with exit code 2 and a message that names it; and
arguments without the help verb are left to the option parser of the tool, whose usage footer
names the help command. This scenario is tested by
`HelpCards_HelpCli_HelpVerb_PrintsTopicIndexFromEmbeddedCards`,
`HelpCards_HelpCli_HelpVerbWithTopic_PrintsEmbeddedCard`,
`HelpCards_HelpCli_UnknownTopic_ReturnsUsageError`, and
`HelpCards_HelpCli_NonHelpArguments_LeavesThemToTheTool`.

**Test Helpers**: The validator accepts the embedded cards in the composition the helper ships,
with warnings treated as errors, and reports a card with a broken link as an error that fails the
assertion. The example runner runs every command example and reports success when each gives the
exit code and output its card states, and reports a wrong exit code and missing output otherwise.
This scenario is tested by `HelpCards_HelpCardValidator_EmbeddedCards_PassesValidation`,
`HelpCards_HelpCardValidator_DefectiveCard_ReportsProblem`,
`HelpCards_HelpExampleRunner_StatedResults_Succeeds`, and
`HelpCards_HelpExampleRunner_DifferentResults_ReportsProblems`.
