### InfoCommand

#### Verification Approach

`InfoCommand` is verified with unit tests defined in `InfoCommandTests.cs`. Each test generates a
PDF document with PdfKit through `CommandTestSupport` (a plain document, a document with pages of
different sizes, a tagged document, and a signed document with a tampered copy), writes it to a
temporary folder, and runs `InfoCommand.Run` with a `Context` that writes to a log file. The tests
assert on the captured output and the exit code. Encrypted documents come from the pypdf fixtures of the Core test
project (RC4-40, AES-128, and AES-256 with an empty user password), which the test project embeds as resources. No
test double is needed; the signing library runs for real against a throwaway certificate.

#### Test Environment

N/A - standard test environment. Each test creates its own uniquely named folder below the system
temporary folder and deletes it afterward.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The summary shows the file path, the PDF version, the page count, the page sizes, `Encrypted:` (with the encryption
  details for an encrypted document),
  `Revisions:`, `Tagged:`, `Signatures:`, and the document information.
- Pages with the same MediaBox, CropBox, and rotation share one line, even when not adjacent.
- A tagged document is reported as tagged with a usable structure.
- A signed document reports its signature as intact, and a tampered copy reports it as not intact.
- Invalid arguments cause `ArgumentException` and a missing file causes `FileNotFoundException`.
- An encrypted document lists its security handler, algorithm and key length, crypt filters, metadata flag,
  permissions with the raw value, and the credential that opened it, below the `Encrypted: yes` line; a document that is
  not encrypted has no such lines.
- A document with optional content lists the number of layers and how many are off by default and, for each of at most
  50 layers, its default view state, intent, and print state, with control characters of a name replaced; a document
  without optional content has no such lines.
- A document with an interactive form prints the number of fields, how many are filled, how many are signed, and
  whether it sets NeedAppearances, between the layers and the signatures; a document without a form has no such line.
- A document with a language, page labels, embedded files, or PDF/A or PDF/UA metadata prints a line for each, after the
  form line and before the signatures, and a plain document prints none of them; page label examples are at most four
  and end with the last page; metadata that cannot be read does not fail the command.
- A document with an outline prints the number of items and top-level items after the page labels line and before the
  embedded files line; a document without one prints no such line.
- A document that sets the page layout, the page mode, or the title display prints one `Display` line, a linearized
  file prints whether the linearization is valid, a document with fonts prints how many and which are not embedded (at
  most five names, with control characters replaced), and a document with scripts prints how many (incomplete past the
  limit), after the embedded files line and before the signatures, in that order; a document that leaves these at their
  defaults or does not have them prints none of the lines.

#### Test Scenarios

**InfoCommand_Run_FeaturesDocument_PrintsLanguageLabelsEmbeddedFilesAndConformance**: a file with a language, page
labels (roman numerals, then decimal numbers, then decimal numbers from 7), an embedded file in the name tree, an
attachment annotation, and PDF/A-2b and PDF/UA-1 metadata is summarized, and a copy that is also a portfolio; the output
has `Language: en-US`, `Page labels: page 1 = "i", page 3 = "1", page 5 = "7"`,
`Embedded files: 2 (1 attachment annotation, 1 in the name tree), portfolio no` (`yes` for the portfolio),
`PDF/A: PDF/A-2b`, and `PDF/UA: PDF/UA-1`, in that order between `Tagged:` and `Signatures:`. This scenario is tested by
`InfoCommand_Run_FeaturesDocument_PrintsLanguageLabelsEmbeddedFilesAndConformance`.

**InfoCommand_Run_AdversarialLanguageAndAssociatedFiles_SanitizedCountedAndIncomplete** (boundary, error path): a
language that holds a line feed and a bell is one line, `Language: en GB ` with the controls shown as spaces; a catalog
that lists the second attachment once as an associated file gives
`Embedded files: 2 (1 attachment annotation, 1 in the name tree, 1 associated), portfolio no`; one that lists it 1,001
times (one over the limit of the associated files array) gives the same line followed by `, incomplete`. This scenario
is tested by `InfoCommand_Run_AdversarialLanguageAndAssociatedFiles_SanitizedCountedAndIncomplete`.

**InfoCommand_Run_PlainDocument_PrintsNoFeatureLines**: a plain document is summarized; the output has no `Language:`,
`Page labels:`, `Outline:`, `Embedded files:`, `PDF/A:`, or `PDF/UA:` line. This scenario is tested by
`InfoCommand_Run_PlainDocument_PrintsNoFeatureLines`.

**InfoCommand_Run_ManyLabelRanges_ListsFourExamplesEndingWithLastPage**: eight pages with six label ranges give the
examples of pages 1, 2, and 3 and of the last page, `Page labels: page 1 = "i", page 2 = "1", page 3 = "A",
page 8 = "III"`. This scenario is tested by `InfoCommand_Run_ManyLabelRanges_ListsFourExamplesEndingWithLastPage`.

**InfoCommand_Run_OutlineDocument_PrintsOutlineSummary**: a document whose outline has three items, two at the top
level, prints `Outline: 3 items (2 top-level)` after the `Page labels:` line and before the `Embedded files:` line; a
plain document prints no `Outline:` line. This scenario is tested by
`InfoCommand_Run_OutlineDocument_PrintsOutlineSummary`.

**InfoCommand_Run_DisplayDocument_PrintsLayoutModeAndTitle**: documents made with PdfKit that set a one-column layout,
the bookmarks mode, and the title display; that set only the full-screen mode (with an explicit false title display);
and that set the defaults, and a plain document, are summarized. The first output has
`Display: page layout OneColumn, page mode UseOutlines, display title yes`, the second
`Display: page layout SinglePage, page mode FullScreen, display title no`, and the other two have no `Display:` line.
This scenario is tested by `InfoCommand_Run_DisplayDocument_PrintsLayoutModeAndTitle`.

**InfoCommand_Run_LinearizedDocument_PrintsValidThenNotValid**: a linearized file written in PDF syntax by the
`CommandTestSupport` helper (the parameter dictionary first, a first-page cross-reference section, and a main section
whose `startxref` points at the first) is summarized and has `Linearized: yes (valid)` and two revisions; a copy with an
incremental update appended by PdfKit has `Linearized: yes (not valid)`; a plain document has no `Linearized:` line.
This scenario is tested by `InfoCommand_Run_LinearizedDocument_PrintsValidThenNotValid`.

**InfoCommand_Run_FontDocument_PrintsEmbeddingSummary**: a file whose only font is an embedded TrueType subset (a font
descriptor with a font file stream) has `Fonts: 1 (all embedded)`; the same file with Helvetica added has
`Fonts: 2 (1 not embedded: Helvetica)`; a document made with PdfKit in Helvetica has
`Fonts: 1 (1 not embedded: Helvetica)`; a document without text has no `Fonts:` line. This scenario is tested by
`InfoCommand_Run_FontDocument_PrintsEmbeddingSummary`.

**InfoCommand_Run_ManyFontsWithoutProgram_NamesFiveAndSanitizes** (boundary, error path): a file with an embedded font
and seven fonts without a font file, the first named with a line feed, has one line
`Fonts: 8 (7 not embedded: Bad Name, Helvetica, Courier, Times-Roman, Symbol, and 2 more)`. This scenario is tested by
`InfoCommand_Run_ManyFontsWithoutProgram_NamesFiveAndSanitizes`.

**InfoCommand_Run_JavaScriptDocument_PrintsScriptCount** (boundary): documents whose open action runs one script, two
chained scripts, and 1,001 chained scripts (one over the limit of the inventory) have `JavaScript: 1 script`,
`JavaScript: 2 scripts`, and `JavaScript: 1000 scripts, incomplete`; a plain document has no `JavaScript:` line. This
scenario is tested by `InfoCommand_Run_JavaScriptDocument_PrintsScriptCount`.

**InfoCommand_Run_DocumentPropertyLines_InDocumentedOrder**: a linearized file that opens with the bookmarks and the
title display, uses Helvetica without a font program, and has an open action script prints `Display:`, `Linearized:`,
`Fonts:`, and `JavaScript:` lines with the values written, in this order between `Tagged:` and `Signatures:`. This
scenario is tested by `InfoCommand_Run_DocumentPropertyLines_InDocumentedOrder`.

**InfoCommand_Run_UnreadableOrSilentMetadata_PrintsNoConformanceAndSucceeds**: a file whose metadata is not XML prints
no `PDF/A:` or `PDF/UA:` line and still prints `Signatures: none` with exit code 0; a file whose metadata declares only
PDF/UA part 2 prints `PDF/UA: PDF/UA-2` and no `PDF/A:` line. This scenario is tested by
`InfoCommand_Run_UnreadableOrSilentMetadata_PrintsNoConformanceAndSucceeds`.

**InfoCommand_Run_FormDocument_PrintsFormSummary**: a form with five fields, four with a value, and an unsigned
signature field is summarized, with and without NeedAppearances; the output has `Form: 5 fields (4 filled, 0 signed),
NeedAppearances no` or `yes`, between the `Tagged:` and `Signatures:` lines. This scenario is tested by
`InfoCommand_Run_FormDocument_PrintsFormSummary`.

**InfoCommand_Run_NoForm_PrintsNoFormLine**: a plain document is summarized; the output has no `Form:` line. This
scenario is tested by `InfoCommand_Run_NoForm_PrintsNoFormLine`.

**InfoCommand_Run_NoOptionalContent_PrintsNoOptionalContentLine**: a plain document is summarized; the output has no
`Optional content` line. This scenario is tested by `InfoCommand_Run_NoOptionalContent_PrintsNoOptionalContentLine`.

**InfoCommand_Run_OptionalContent_PrintsGroupSummaryWithViewAndPrintState**: a document with a layer that is on and a
layer that is off for viewing and on for printing is summarized; the output has `Optional content: 2 groups (1 off by
default)` and the two layer lines with their states, between the `Tagged:` and `Signatures:` lines. This scenario is
tested by `InfoCommand_Run_OptionalContent_PrintsGroupSummaryWithViewAndPrintState`.

**InfoCommand_Run_ManyOptionalContentGroups_ListsFiftyAndSanitizesNames**: a document with sixty layers, one named with
a line feed, is summarized; fifty layer lines and `... and 10 more` are written and the name is on one line. This
scenario is tested by `InfoCommand_Run_ManyOptionalContentGroups_ListsFiftyAndSanitizesNames`.

**InfoCommand_Run_PlainDocument_PrintsSummary**: A two-page document with a title is summarized;
the exit code is 0 and the output has the file path, the PDF version, `Pages: 2`, one collapsed
line `pages 1-2: MediaBox 612 x 792 pt, CropBox 612 x 792 pt, rotation 0`, `Encrypted: no`,
`Revisions: 1`, `Tagged: no`, `Signatures: none`, and the title. This scenario is tested by
`InfoCommand_Run_PlainDocument_PrintsSummary`.

**InfoCommand_Run_MixedPageSizes_PrintsOneLinePerSize**: A document with a Letter page, a rotated
A4 page, and a second Letter page is summarized; the Letter pages share the line `pages 1,3` and
the A4 page has its own line `page 2` with rotation 90. This scenario is tested by
`InfoCommand_Run_MixedPageSizes_PrintsOneLinePerSize`.

**InfoCommand_Run_BoxesDifferInOriginOrFraction_PrintsOneLineEach**: Four pages have the same displayed size, but page 2
has a shifted origin and page 3 is 0.001 points wider. Pages 1 and 4 share one line and pages 2 and 3 each get their
own, because pages are grouped by the exact boxes and the sizes are rounded only for display. This scenario is tested by
`InfoCommand_Run_BoxesDifferInOriginOrFraction_PrintsOneLineEach`.

**InfoCommand_Run_TaggedDocument_ReportsTagged**: A tagged document is summarized; the output has
`Tagged: yes (structure usable: yes`. This scenario is tested by
`InfoCommand_Run_TaggedDocument_ReportsTagged`.

**InfoCommand_Run_SignedAndTamperedDocuments_SummarizesSignatures**: A signed document and a copy
with a changed byte are summarized; the first shows `Signatures: 1 (intact: 1, not intact: 0)` and
the second shows `Signatures: 1 (intact: 0, not intact: 1)`. This scenario is tested by
`InfoCommand_Run_SignedAndTamperedDocuments_SummarizesSignatures`.

**InfoCommand_Run_InvalidArguments_ThrowsArgumentException**: The command is run with no file,
with two files, and with an unknown option; an `ArgumentException` is thrown for each. This
scenario is tested by `InfoCommand_Run_InvalidArguments_ThrowsArgumentException`.

**InfoCommand_Run_MissingFile_ThrowsFileNotFoundException**: The command is run on a path that
does not exist; a `FileNotFoundException` is thrown, so the caller can report the failure. This
scenario is tested by `InfoCommand_Run_MissingFile_ThrowsFileNotFoundException`.

**InfoCommand_Run_EncryptedDocument_PrintsEncryptionDetails**: an RC4-40 fixture opened with its user password, an
AES-128 fixture opened with its owner password, and an AES-256 fixture with an empty user password are summarized; below
`Encrypted: yes` the output has the security handler with its version and revision, the algorithm with its key length,
the crypt filters, the metadata flag, the permissions with the raw value, and the credential, and the revision count
follows. This scenario is tested by `InfoCommand_Run_EncryptedDocument_PrintsEncryptionDetails`.

**InfoCommand_Run_EfOpenDocument_ReportsNoCredential**: a small document whose encryption dictionary has password
values that no password matches, whose strings and streams use `/Identity`, and whose embedded-file crypt filter has
`/AuthEvent /EFOpen`, is summarized without a password; the output has one page, `Encrypted: yes`, the credential line
`none (only the embedded files are encrypted; their contents need the password)`, and not `empty user password`. This
scenario is tested by `InfoCommand_Run_EfOpenDocument_ReportsNoCredential`.

**InfoCommand_Run_PlainDocument_PrintsNoEncryptionDetails**: a plain document is summarized; `Encrypted: no` is
followed directly by `Revisions: 1`, with no algorithm or credential lines. This scenario is tested by
`InfoCommand_Run_PlainDocument_PrintsNoEncryptionDetails`.
