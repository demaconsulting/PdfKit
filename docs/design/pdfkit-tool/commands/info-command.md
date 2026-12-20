### InfoCommand

#### Purpose

`InfoCommand` implements the `info` command. Its responsibility is to print a read-only summary of one PDF file: the PDF
version, the page count with the page sizes, the encryption status with its details for an encrypted file, the revision
count, the tagged status, the optional content summary (for a file with layers), the form summary (for a file with an
interactive form), the language, page label examples, embedded file summary, and PDF/A and PDF/UA identification (each
only for a file that has the feature), how a viewer opens the document, whether it is linearized, the fonts it uses
and whether each is embedded, the number of scripts it carries (each only for a file that has the property), the
signature summary, and the document
information.

#### Data Model

`InfoCommand` holds no instance state. The class is `internal static` with the following members:

- `Name` — the public constant `"info"`, the command name as the user types it.
- `ValueOptions` — the private array `["--password"]`, the only option the command accepts. The
  command has no flag options.
- `MaxLabelExamples` — the private constant 4, the most page label examples printed.
- `MaxFontNames` — the private constant 5, the most fonts named on the `Fonts` line.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — the context for output; `IReadOnlyList<string> args` — the
  arguments that follow the command name.
- *Returns*: `void`.
- *Preconditions*: `context` is non-null.
- *Postconditions*: The summary has been written through `Context.WriteLine`; the file is
  unchanged.

Steps: (1) parse the arguments with `ArgumentReader.Parse` and take the single input path with `RequireSingleInput`; (2)
read the `--password` value; (3) read the bytes with `PdfFile.ReadAllBytes` and open the document with
`PdfFile.Open`; (4) write `File:` and `PDF version:` lines, plus a `Repaired:` line when `PdfDocument.IsRepaired` is
set; (5) write the pages and `Encrypted:` lines, then the encryption details with `WriteEncryption`, then the
`Revisions:` line; (6) write the tagged line, the optional content summary (`WriteOptionalContent`), the form summary
(`WriteForm`), the language (`WriteLanguage`), the page label examples (`WritePageLabels`), the embedded files
(`WriteEmbeddedFiles`), how a viewer opens the document (`WriteDisplay`), the linearization (`WriteLinearization`), the
fonts (`WriteFonts`), the scripts (`WriteJavaScript`), the PDF/A and PDF/UA identification (`WriteConformance`), and the
signature line; (7) write the `Document information:` heading followed by each line of `PdfFile.DescribeInfo`, indented
by two spaces.

**WritePages**: Writes the `Pages:` line and the page sizes. The pages are grouped with LINQ by the key (`MediaBox`,
`CropBox`, `Rotation`) with all four coordinates of each box, in order of first appearance; the sizes are rounded only
when a line is printed, so pages that differ by a fraction of a point or in the origin of a box are never merged. Pages
that share the key are collapsed into one line even when they are not adjacent. Each line is `pages {range}: {key}` (or
`page {n}` for a single page); the range is formatted by `PageRangeParser.Format` from the zero-based page indexes. A
size is `width x height pt` with at most two decimals, formatted with the invariant culture.

**WriteEncryption**: Writes nothing when `PdfDocument.Encryption` is null, so the output for a document that is not
encrypted is unchanged. Otherwise it writes, indented by two spaces below `Encrypted: yes`: `Security handler:
{Filter} (V {n}, R {n}[, sub-filter {name}])`; `Algorithm: {Algorithm} ({bits}-bit key)`; `Crypt filters: strings {m},
streams {m}, embedded files {m}` with the `PdfCryptMethod` names; `Metadata encrypted: yes|no`; `Permissions:
{PdfPermissions flags} (P = {signed raw value})`, where `None` means no permission flag is set; and `Opened with: owner
password|user password|empty user password|none (only the embedded files are encrypted; their contents need the
password)`, the last for the credential `NotAuthenticated` of a document whose embedded-file crypt filter has the
authorization event `/EFOpen`.

**WriteTagged**: Reads the structure with `PdfStructureTree.Read` (PdfKitCore) and writes
`Tagged: yes (structure usable: yes|no, N elements)` or `Tagged: no`.

**WriteOptionalContent**: Writes nothing when `PdfDocument.OptionalContent` is null. Otherwise it writes
`Optional content: N group(s) (M off by default)` (M counts the groups for which `IsOn` with
`PdfOptionalContentContext.Default` is false), then one line per group, at most `MaxGroupLines` (50), in the form
`  {name} ({on|off} by default; intent {intents}; print {ON|OFF})` (the print state is `IsOn` with
`PdfOptionalContentContext.ForPrint`), and `  ... and K more` for the rest. `Printable` replaces each control
character of a name or intent, read from the file, with a space, so a hostile name cannot start another line or move
the cursor.

**WriteForm**: Writes nothing when `PdfDocument.Form` is null (no `/AcroForm`), so the output for a document without a
form is unchanged. Otherwise it writes `Form: N field(s) (M filled, K signed), NeedAppearances yes|no`, with
`, incomplete` appended when `PdfForm.IsTruncated` says a limit cut the reading short: N is `TerminalFields.Count` (the
fields that hold values, not the non-terminal nodes of the field tree), M is `FilledFieldCount` (text and choice fields
with a value and buttons that are on; push buttons and signature fields are not counted), K is `SignedFieldCount`
(signature fields holding a signature dictionary), and the last part is `NeedAppearances`. The line sits after the
optional content summary and before the signature line. Reading the form never throws for damage (PdfKitCore reports it
as form issues, which the summary does not list), so the line cannot fail the command; only a disposed document would
throw, and the document is open. A command that prints the fields themselves (`pdfkit form`) is a follow-up, not part of
this design.

**WriteLanguage**: Writes `Language: {value}` when `PdfDocument.Language` (the catalog `/Lang`) is not null, and nothing
otherwise.

**WritePageLabels**: Writes nothing when `PdfDocument.PageLabels` is null. Otherwise it picks the example pages — page
1, the first page of each later label range, and the last page, in page order without repeats, at most
`MaxLabelExamples` (when there are more, the first three and the last page) — and writes
`Page labels: page 1 = "i", page 4 = "1", page 10 = "7"` with the one-based page positions and the labels from
`PdfPageLabels.GetLabel` (through `Printable`). A `PdfException` while reading the labels is caught and the line is
skipped, so the summary never fails on them.

**WriteOutline**: Reads `PdfDocument.Outline` (PdfKitCore's snapshot, which does not throw for damage) and writes
nothing when it has no top-level item. Otherwise it writes `Outline: N items (M top-level)` (`1 item` for a single
item), where N is `PdfOutline.TotalCount` and M is `PdfOutline.Count`, and appends `, incomplete` when `IsTruncated`
says a limit cut the reading short. The line sits after the page labels and before the embedded files. Only counts are
printed; a command that prints the titles with their levels and pages (`pdfkit outline`) is a follow-up, not part of
this design.

**WriteEmbeddedFiles**: Reads `PdfDocument.EmbeddedFiles` (PdfKitCore's snapshot, which does not throw for damage) and
writes nothing when it has no file and no portfolio description. Otherwise it writes
`Embedded files: N (A attachment annotation(s), B in the name tree, C associated), portfolio yes|no`, where each
place counts the files whose `Source` has that flag (a file reached from several places counts in each; a place with no
file is left out) and `, incomplete` is appended when `IsTruncated` says a limit cut the reading short. Only counts are
printed; names and sizes are not, and nothing is extracted. (A command that extracts attachments, `pdfkit attachments`,
is a follow-up and not part of this design.)

**WriteDisplay**: Reads `PdfDocument.PageLayout`, `PdfDocument.PageMode`, and
`PdfDocument.ViewerPreferences.DisplayDocTitle` (PdfKitCore; none of them throws for damage) and writes nothing when the
layout is `SinglePage`, the mode is `UseNone`, and the title display is not `true`, so the output for an ordinary file
is unchanged. Otherwise it writes
`Display: page layout {PdfPageLayout name}, page mode {PdfPageMode name}, display title yes|no`, where `yes` means the
viewer preferences say `/DisplayDocTitle true` (null and false are `no`).

**WriteLinearization**: Writes `Linearized: yes (valid)` or `Linearized: yes (not valid)` from
`PdfLinearization.IsValid` when `PdfDocument.Linearization` is not null, and nothing otherwise. Only the verdict is
printed; the library gives the reasons (`HasMatchingFileLength`, `HasLaterRevisions`).

**WriteFonts**: Reads `PdfFontInventory.Read(document)` with the default options (the fonts of the page resources,
forms, patterns, annotation appearances, and Type 3 fonts, without reading content) and writes nothing when there is no
font and the inventory is not truncated. Otherwise it writes `Fonts: N (all embedded)` or
`Fonts: N (M not embedded: name, name)` where the names are those of the fonts whose `IsEmbedded` is false (a standard
14 font without a font file is not embedded), in the order the inventory lists them, at most `MaxFontNames` (5),
followed by `, and K more` for the rest; an empty name is shown as `(unnamed)` and `Printable` replaces each control
character of a name read from the file, so a hostile name cannot start another line. `, incomplete` is appended when
`IsTruncated` says a limit cut the reading short. A `PdfException` is caught and the line is skipped, so the summary
never fails on fonts. The command is the one user of the inventory that reads every page's resources, so its cost grows
with the number of distinct resource dictionaries and is bounded by the inventory's `MaxFonts` and `MaxNodes` limits.

**WriteJavaScript**: Reads `PdfJavaScriptInventory.Read(document)` with the default options and writes nothing when it
is empty and not truncated (the assertion "no JavaScript"). Otherwise it writes `JavaScript: N scripts` (`1 script` for
one), with `, incomplete` appended when `IsTruncated` says a limit cut the reading short (so that a count is never
presented as complete when it is not). The scripts are only counted: their text is never printed and nothing is run. A
`PdfException` is caught and the line is skipped.

**WriteConformance**: Reads `PdfDocument.GetXmpInfo()` (which does not throw for unreadable metadata) and writes
`PDF/A: {identification}` (for example `PDF/A-2b`, from `PdfAIdentification.ToString`) when `PdfA` is declared and
`PDF/UA: PDF/UA-{part}` when `PdfUaPart` is declared, each through `Printable`. The lines report the claim in the
metadata; they do not validate it.

**WriteSignatures**: Calls `PdfSignatureVerifier.Verify` (PdfKitSigning) with the password and
writes `Signatures: none` or `Signatures: N (intact: I, not intact: M)` from the
`IsIntact` property of each signature. The verification only reads the bytes.

#### Error Handling

`Run` throws `ArgumentNullException` for a null context and `ArgumentException` for invalid
arguments (no input, more than one input, an unknown option, or a missing option value), both from
`ArgumentReader`. A missing file surfaces as `FileNotFoundException` from `PdfFile.ReadAllBytes`,
and a file that cannot be read as a PDF document surfaces as `InvalidDataException` from
`PdfFile.Open`. The command does not catch these; `CommandDispatcher` and `Program` turn them into
an `Error:` message and exit code 1. A `PdfException` from the signature verification is caught
and reported as `Signatures: could not be read (...)`, because the summary is informational and an
unreadable signature structure does not fail the command.

#### Dependencies

- **ArgumentReader** — parses the arguments and supplies the input path and option values.
- **PdfFile** — reads the file bytes, opens the document, and describes the document information.
- **PageRangeParser** — formats the page indexes of a group as a range list.
- **Context** — receives every output line through `WriteLine`.
- **PdfKitCore** — `PdfDocument` (`Version`, `IsRepaired`, `PageCount`, `Pages`, `IsEncrypted`, `Revisions`, `Info`,
  `Encryption` with `PdfEncryptionInfo`), `PdfStructureTree.Read`, `PdfDocument.OptionalContent` with
  `PdfOptionalContent.Groups`, `IsOn`, and `PdfOptionalContentContext`, `PdfDocument.Form` with `PdfForm`
  (`TerminalFields`, `FilledFieldCount`, `SignedFieldCount`, `NeedAppearances`, `IsTruncated`), and the `Language`,
  `PageLabels` (`PdfPageLabels`), `EmbeddedFiles` (`PdfEmbeddedFiles`, `PdfEmbeddedFileSources`), and `GetXmpInfo()`
  (`PdfXmpInfo`, `PdfAIdentification`) members of `PdfDocument`, and `PdfDocument.PageLayout`, `PageMode`,
  `ViewerPreferences` (`PdfViewerPreferences.DisplayDocTitle`), `Linearization` (`PdfLinearization.IsValid`),
  `PdfFontInventory.Read`, and `PdfJavaScriptInventory.Read` for the document property lines.
- **PdfKitSigning** — `PdfSignatureVerifier.Verify` and `PdfVerificationOptions`.
- **.NET BCL** — `System.Linq` and `CultureInfo`.

#### Callers

- **CommandDispatcher** — calls `InfoCommand.Run` when the command name is `info`.
