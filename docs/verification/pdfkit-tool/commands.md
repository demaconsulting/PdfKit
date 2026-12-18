## Commands

### Verification Approach

The `Commands` subsystem is verified by integration tests defined in `CommandsSubsystemTests.cs`. The tests drive
the subsystem the way the tool does: they parse a command line with `Context.Create` (with `--silent` and `--log`, so
nothing is written to the console), run it through `CommandDispatcher`, and read the log. Input documents are
generated in memory with PdfKit (plain, tagged, and signed with a self-signed certificate created for the test),
so no fixture files, network access, or installed certificates are needed. The units are verified in isolation by
their own unit tests; these tests prove that the commands compose.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All integration tests pass with zero failures.
- The output of one modifying command (`merge`, `pages`, `metadata`) is a valid input of the next command and of
  `info` and `text`.
- `verify`, `check-ua`, and `check-pdfa` give exit code 0 for a good file and 1 for a bad file.
- Every command that writes a PDF file refuses its input as its output, with exit code 1, and leaves the input
  unchanged.
- `decrypt` writes a copy that the other commands can read.
- `merge` and `pages` carry the bookmarks, form fields, and tag structure of the pages with the pages (a deleted page
  takes its features away), and the flags leave a kind of feature out.

### Test Scenarios

**CommandsSubsystem_Workflow_MergeSelectRetitleInspect_ProducesExpectedDocument**: Two generated documents are
merged, two pages are selected from the result in a new order, a title is set, and the result is inspected with `info`
and `text`. The final file has two pages, the new title, and the text of the selected pages in the selected order.
This scenario is tested by `CommandsSubsystem_Workflow_MergeSelectRetitleInspect_ProducesExpectedDocument`.

**CommandsSubsystem_MergeAndPages_CarryFeaturesWithPages**: Two files with a bookmark and a form field per page and a
tagged file are generated. The feature files are merged; pages are selected from and deleted from the merge; they
are merged again with all four switches (`--no-outlines`, `--no-forms`, `--no-structure`, `--no-info`); and the tagged
file is merged with itself with and without `--no-structure`. The merge has all bookmarks and fields with a repeated
field name renamed with a suffix; the selection and the deletion keep the bookmarks and fields of their pages; the
switched-off merge has none; the tagged merge has both copies of the heading and paragraph in its tag tree and the
`--no-structure` merge has none. This scenario is tested by `CommandsSubsystem_MergeAndPages_CarryFeaturesWithPages`.

**CommandsSubsystem_CheckCommands_GoodAndBadFiles_ReturnExpectedExitCodes**: `verify` is run on a signed document and on
a copy with a changed byte, `check-ua` on a PDF/UA document and on an untagged one, and `check-pdfa` on a PDF/A document
and on a plain one, and on documents of PDF/A-1, PDF/A-2, and PDF/A-4 and one of a part that is not checked. The good
files give exit code 0 and the bad files exit code 1; an explicit `--level` that the file does not claim (and any claim
of a part that is not checked) gives exit code 1. This scenario is tested by
`CommandsSubsystem_CheckCommands_GoodAndBadFiles_ReturnExpectedExitCodes`.

**CommandsSubsystem_OutputProtection_InputAsOutput_RefusedByEveryWritingCommand**: `merge`, `pages`, `metadata`, and
`decrypt` are each run with the input file as the output file. Each reports `is the input file` with exit code 1,
and the input file is byte-for-byte unchanged. This scenario is tested by
`CommandsSubsystem_OutputProtection_InputAsOutput_RefusedByEveryWritingCommand`.

**CommandsSubsystem_Decrypt_CopyOfDocument_CanBeInspected**: A document is copied with `decrypt` and the copy is
inspected with `info`; the copy has the pages and the title of the input. This scenario is tested by
`CommandsSubsystem_Decrypt_CopyOfDocument_CanBeInspected`.

**CommandsSubsystem_InfoEncrypted_UserAndOwnerPassword_ReportsCredentialThenDecryptedCopy**: an RC4-40 encrypted file is
inspected with `info` using the user password and then the owner password, decrypted with `decrypt`, and the copy is
inspected. Both inspections show the same algorithm and the credential used; the copy shows `Encrypted: no` and no
details. This scenario is tested by
`CommandsSubsystem_InfoEncrypted_UserAndOwnerPassword_ReportsCredentialThenDecryptedCopy`.

**CommandsSubsystem_HiddenText_LayerSummaryAndExclusion_ReportAndOmitHiddenText**: a file with a layer that is off by
default is summarized with `info` and read with `text` by default and with `--hidden exclude`, and a file with an
invisible text layer is read with `--hidden mark`. The summary lists the layer as off by default and on for printing;
the default text has the text only the layer draws; the excluded text does not and warns `page 1: 20 hidden glyphs
(hidden layer: 20)`; the marked text wraps the invisible line as `[hidden: Secret instructions]`. This scenario is
tested by `CommandsSubsystem_HiddenText_LayerSummaryAndExclusion_ReportAndOmitHiddenText`.

**CommandsSubsystem_InfoAndText_FormFile_SummarizeFormAndPrintFieldText**: a form with five fields (four with a value,
one of them a password field, and an unsigned signature field) is summarized with `info` and read with `text` by default
and with `--annotations widgets`. The summary has `Form: 5 fields (4 filled, 0 signed), NeedAppearances no`; the default
text has no answer; the text with the option has `[field name] Ada Lovelace` and `[field city] London` and never the
password value. This scenario is tested by `CommandsSubsystem_InfoAndText_FormFile_SummarizeFormAndPrintFieldText`.

**CommandsSubsystem_InfoFeatures_DispatchedOnFeaturesDocumentAndItsCopy_ReportsFeatures**: a file with a language, page
labels, two embedded files, and PDF/A and PDF/UA metadata is summarized with `info` through the dispatcher, copied with
`decrypt`, and the copy is summarized; a plain document is summarized too. The first summary has the language, the page
label examples, `Embedded files: 2 `, `PDF/A: PDF/A-2b`, and `PDF/UA: PDF/UA-1`; the copy is read with exit code 0, five
pages, and `PDF/UA: PDF/UA-1`; the plain document's summary has no language, page labels, embedded files, PDF/A, or
PDF/UA line. This scenario is tested by
`CommandsSubsystem_InfoFeatures_DispatchedOnFeaturesDocumentAndItsCopy_ReportsFeatures`.

**CommandsSubsystem_InfoDocumentProperties_DispatchedOnLinearizedFileAndItsCopy_ReportsPropertyLines**: a linearized
file that opens with the bookmarks, uses Courier without a font program, and runs a script is summarized with `info`
through the dispatcher, rewritten in full with `metadata --set Title=Rewritten`, and the copy is summarized; a document
without text is summarized too. The first summary has
`Display: page layout SinglePage, page mode UseOutlines, display title no`, `Linearized: yes (valid)`,
`Fonts: 1 (1 not embedded: Courier)`, and `JavaScript: 1 script`; the copy keeps the display, fonts, and script lines
and has no `Linearized:` line (a full save is not linearized); the plain document's summary has none of the four lines.
This scenario is tested by
`CommandsSubsystem_InfoDocumentProperties_DispatchedOnLinearizedFileAndItsCopy_ReportsPropertyLines`.
